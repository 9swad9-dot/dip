using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Kii.Core;

public sealed record DocumentEvent(string Date,string User,string Login,string From,string To,string Note);
public static class DocumentFlow
{
    public const string Draft="Черновик",Prepared="Подготовлен",Review="На согласовании",Approved="Согласован",Signed="Подписан",Sent="Направлен",Accepted="Принят",Returned="Возвращён";
    public static readonly string[] States=[Draft,Prepared,Review,Approved,Signed,Sent,Accepted,Returned];
    static readonly HashSet<string> Metadata=["reviewNote","signedDate","signedBy","recipient","channel","outgoingNumber","sentDate","receiptNumber","receivedDate","returnReason"];
    public static string State(Record r)=>r.Status=="Для подписания"?Prepared:r.Status;
    public static string SourceFingerprint(Store store,string objectId,string type,string organizationId="")
    {
        if(type=="Перечень объектов КИИ")return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new{Org=store.Find(organizationId),Objects=store.All("objects").Where(o=>o.OrganizationId==organizationId&&InformationSystems.IsKii(store,o)).OrderBy(o=>o.Id)}))));
        var report=Reports.Build(store,store.Find(objectId),type);return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(report,new JsonSerializerOptions{IncludeFields=true}))));
    }
    public static Record Register(Store store,ReportData report,Attachment file,string kind)
    {
        if(!store.CanEdit)throw new InvalidOperationException("Документ подготавливает специалист или администратор");
        if(!Reports.Types.Contains(report.Type))throw new InvalidOperationException("Неизвестный вид документа");
        var current=Reports.Build(store,store.Find(report.ObjectId),report.Type,report.ForSigning);
        if(current.OrganizationId!=report.OrganizationId||current.ObjectId!=report.ObjectId)throw new InvalidOperationException("Область документа отличается от выбранной организации");
        store.VerifyFile(file);
        var r=new Record{Module="documents",Name=kind+(report.ObjectId.Length==0?"":" · "+store.NameOf(report.ObjectId)),Type=kind,Status=report.ForSigning?Prepared:Draft,Organization=report.OrganizationName,OrganizationId=report.OrganizationId,Owner=store.Author,ObjectId=report.ObjectId,Fields=new(){["documentForm"]=report.Form,["documentNumber"]=report.Number,["documentDate"]=report.Date,["signer"]=report.SignerName,["sourceType"]=report.Type,["preparedById"]=store.Session?.Id??"",["preparedBy"]=store.Author,["sourceFingerprint"]=SourceFingerprint(store,report.ObjectId,report.Type)},Attachments=[file]};
        r.Fields["sourceFingerprint"]=SourceFingerprint(store,report.ObjectId,report.Type,report.OrganizationId);
        r.Fields["documentEvents"]=JsonSerializer.Serialize(new[]{new DocumentEvent(DateTime.Now.ToString("O"),store.Author,store.Session?.Login??"","",r.Status,"Сформирован файл · SHA-256 "+file.Hash)});
        store.Save(r,"Подготовлен документ");return r;
    }
    public static string SourceStatus(Store store,Record doc)
    {
        if(doc.Get("sourceFingerprint").Length==0)return "Исторический файл: состав исходных данных не зафиксирован";
        try{return SourceFingerprint(store,doc.ObjectId,doc.Get("sourceType"),doc.OrganizationId)==doc.Get("sourceFingerprint")?"Исходные данные соответствуют файлу":"Исходные данные изменились — сформируйте новый документ";}
        catch{return "Исходные данные недоступны — проверьте документ";}
    }
    public static List<DocumentEvent> Events(Record doc)=>JsonSerializer.Deserialize<List<DocumentEvent>>(doc.Get("documentEvents","[]"))??[];
    public static bool Current(Store store,Record doc)=>doc.Get("sourceFingerprint").Length>0&&SourceStatus(store,doc)=="Исходные данные соответствуют файлу";
    public static List<string> Next(Store store,Record doc)=>State(doc) switch{
        Prepared when store.CanEdit=>[Review],
        Review when store.CanReview=>[Approved,Returned],
        Approved when store.CanEdit=>[Signed],
        Signed when store.CanEdit=>[Sent],
        Sent when store.CanEdit=>[Accepted,Returned],
        _=>[]};
    public static Record Change(Store store,string id,string next,Dictionary<string,string> values,Attachment? signed=null,Attachment? receipt=null)
    {
        var doc=store.Find(id)??throw new InvalidOperationException("Документ не найден");if(doc.Module!="documents"||!Next(store,doc).Contains(next))throw new InvalidOperationException("Недопустимый этап или недостаточно прав для перехода");
        if(values.Keys.Any(k=>!Metadata.Contains(k)))throw new InvalidOperationException("Неизвестный реквизит направления");
        foreach(var p in values)doc.Fields[p.Key]=p.Value.Trim();var old=State(doc);
        if(next is Review or Approved or Signed or Sent&&!Current(store,doc))throw new InvalidOperationException(SourceStatus(store,doc));
        if(next==Approved&&store.AccountsEnabled&&store.Session?.Id==doc.Get("preparedById"))throw new InvalidOperationException("Подготовивший документ сотрудник не может согласовать свой документ. Войдите под отдельной учётной записью согласующего");
        void Need(string key,string label){if(doc.Get(key).Length==0)throw new InvalidOperationException("Заполните: "+label);}
        DateTime Date(string key,string label){Need(key,label);if(!DateTime.TryParseExact(doc.Get(key),"yyyy-MM-dd",null,System.Globalization.DateTimeStyles.None,out var date)||date.Date>DateTime.Today)throw new InvalidOperationException("Укажите действительную дату: "+label);return date;}
        if(next==Approved){Need("reviewNote","заключение согласующего");doc.Fields["approvedById"]=store.Session?.Id??"";doc.Fields["approvedBy"]=store.Author;doc.Fields["approvedAt"]=DateTime.Now.ToString("O");}
        if(next==Returned)Need("returnReason","причина возврата");
        if(next==Signed){Date("signedDate","дата подписания");Need("signedBy","подписант");if(signed==null)throw new InvalidOperationException("Приложите подписанный экземпляр документа");store.VerifyFile(signed);doc.Fields["signedFileId"]=signed.Id;doc.Attachments.Add(signed);}
        if(next==Sent){var date=Date("sentDate","дата направления");Need("outgoingNumber","исходящий номер");Need("recipient","получатель");Need("channel","канал направления");if(!DateTime.TryParse(doc.Get("signedDate"),out var signDate)||date<signDate)throw new InvalidOperationException("Направление не может предшествовать подписанию");if(!doc.Attachments.Any(a=>a.Id==doc.Get("signedFileId")))throw new InvalidOperationException("Не найден подписанный файл");}
        if(next==Accepted){var date=Date("receivedDate","дата получения регулятором");Need("receiptNumber","номер регистрации / подтверждения");if(!DateTime.TryParse(doc.Get("sentDate"),out var sendDate)||date<sendDate)throw new InvalidOperationException("Получение не может предшествовать направлению");if(receipt==null)throw new InvalidOperationException("Приложите подтверждение получения");store.VerifyFile(receipt);doc.Fields["receiptFileId"]=receipt.Id;doc.Attachments.Add(receipt);}
        var note=next switch{Returned=>doc.Get("returnReason"),Approved=>doc.Get("reviewNote"),Signed=>doc.Get("signedBy")+" · "+doc.Get("signedDate"),Sent=>doc.Get("outgoingNumber")+" · "+doc.Get("recipient")+" · "+doc.Get("sentDate"),Accepted=>doc.Get("receiptNumber")+" · "+doc.Get("receivedDate"),_=>""};
        var history=Events(doc);history.Add(new(DateTime.Now.ToString("O"),store.Author,store.Session?.Login??"",old,next,note));doc.Fields["documentEvents"]=JsonSerializer.Serialize(history);doc.Status=next;
        using(store.DocumentWork())store.Save(doc,"Документ: "+old+" → "+next);return doc;
    }
    internal static void ValidateSave(Store store,Record? before,Record after,bool documentWork)
    {
        if(before==null){if(!store.CanEdit)throw new InvalidOperationException("Создание документа недоступно");return;}
        if(!documentWork)throw new InvalidOperationException("Сформированные документы неизменяемы. Используйте действия согласования и направления");
        if(before.Name!=after.Name||before.Type!=after.Type||before.ObjectId!=after.ObjectId||before.OrganizationId!=after.OrganizationId)throw new InvalidOperationException("Исходный снимок документа неизменяем");
        if(before.Attachments.Any(a=>!after.Attachments.Any(n=>n.Id==a.Id&&n.Hash==a.Hash&&n.RelativePath==a.RelativePath)))throw new InvalidOperationException("Исходные и подписанные файлы сохраняются для истории");
    }
}
public sealed partial class Store
{
    int documentWork;
    internal IDisposable DocumentWork(){documentWork++;return new OnDispose(()=>documentWork--);}
}
