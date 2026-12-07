using System.Text.Json;
namespace Kii.Core;

public sealed record Form236Item(string Code,string Label);
public static class Form236
{
    public const string Edition="11.07.2025";
    public const string Publication="https://publication.pravo.gov.ru/document/0001202508210016";
    public static readonly string[] Sections=["Сведения об объекте критической информационной инфраструктуры","Сведения о субъекте критической информационной инфраструктуры","Сведения о взаимодействии объекта критической информационной инфраструктуры и сетей электросвязи","Сведения о лице, эксплуатирующем объект критической информационной инфраструктуры","Сведения о программных и программно-аппаратных средствах, используемых на объекте критической информационной инфраструктуры","Сведения об угрозах безопасности информации и категориях нарушителей в отношении объекта критической информационной инфраструктуры","Возможные последствия в случае возникновения компьютерных инцидентов","Категория значимости, которая присвоена объекту критической информационной инфраструктуры, или сведения об отсутствии необходимости присвоения одной из категорий значимости, а также сведения о результатах оценки показателей критериев значимости","Организационные и технические меры, применяемые для обеспечения безопасности значимого объекта критической информационной инфраструктуры"];
    public static readonly IReadOnlyList<Form236Item> Items=Load();
    static IReadOnlyList<Form236Item> Load(){using var stream=typeof(Form236).Assembly.GetManifestResourceStream("Kii.ReferenceData.form236.json")??throw new InvalidOperationException("Отсутствует форма №236.");var rows=JsonSerializer.Deserialize<string[][]>(stream)!;if(rows.Length!=34)throw new InvalidOperationException("Неверный состав формы №236.");return rows.Select(r=>new Form236Item(r[0],r[1])).ToList();}
    public static Record? Process(Store store,Record obj,string module)=>module=="categories"?ObjectCategorization.SelectedProcess(store,obj):store.All(module).FirstOrDefault(r=>r.ObjectId==obj.Id&&r.OrganizationId==obj.OrganizationId);
    public static bool Automatic(string code,Record? obj=null)=>obj!=null&&ObjectCategorization.Manual(obj)&&code is "8.2" or "8.3"?false:code.StartsWith("2.")||code is "1.1" or "1.2" or "1.3" or "1.4" or "1.5" or "1.6" or "1.7" or "8.1" or "8.2" or "8.3";
    public static Dictionary<string,string> Values(Store store,Record obj)
    {
        var org=store.Find(obj.OrganizationId);var cat=Process(store,obj,"categories");var model=Process(store,obj,"threats");var assets=store.All("assets").Where(a=>a.ObjectId==obj.Id&&a.OrganizationId==obj.OrganizationId&&a.Status!="Архив").ToList();
        string O(string key)=>org?.Get(key)??"";
        string Questions(bool rationale)=>cat==null?"":string.Join("\n",cat.Questions.Select(q=>$"{(q.Code.Length>0?q.Code+" · "+q.Indicator:q.Indicator)}. {(rationale?q.Rationale+SectorCategorization.Evidence(q):CategorizationRules.Value(q))}"));
        string Inventory()=>string.Join("\n",assets.Where(a=>AssetSchema.Role(a)=="Оборудование").GroupBy(a=>new{Product=a.Type+" · "+AssetSchema.Product(a),Unit=a.Get("unit").Length>0?a.Get("unit"):"шт."}).Select(g=>$"{g.Key.Product} — {g.Sum(AssetSchema.Quantity).ToString(System.Globalization.CultureInfo.GetCultureInfo("ru-RU"))} {g.Key.Unit}; {string.Join(", ",g.Select(a=>a.Name))}"));
        string Software(Record a)=>string.Join(" · ",new[]{a.Name,AssetSchema.Software(a),a.Get("purpose")}.Where(v=>v.Length>0));
        var values=new Dictionary<string,string>{
            ["1.1"]=obj.Name,["1.2"]=obj.Get("address"),["1.3"]=obj.Get("sector"),["1.4"]=obj.Get("purpose"),["1.5"]=obj.Type switch{"ИС"=>"Информационная система","АСУ"=>"Автоматизированная система управления","ИТКС"=>"Информационно-телекоммуникационная сеть",_=>obj.Type},["1.6"]=obj.Get("architecture"),["1.7"]=obj.Get("industryObjectType"),["1.8"]=obj.Get("externalResources"),
            ["2.1"]=org?.Name??"",["2.2"]=O("address").Length>0?O("address"):O("legalAddress"),["2.3"]=string.Join(" · ",new[]{O("headPosition"),O("headName")}.Where(s=>s.Length>0)),["2.4"]=string.Join(" · ",new[]{O("securityPosition"),O("securityName")}.Where(s=>s.Length>0)),["2.5"]=string.Join("; ",new[]{O("securityUnit"),O("securityContact"),O("phone"),O("email")}.Where(s=>s.Length>0)),["2.6"]=string.Join("; ",new[]{O("inn").Length>0?"ИНН "+O("inn"):"",O("kpp").Length>0?"КПП "+O("kpp"):"",O("branchTaxIds")}.Where(s=>s.Length>0)),
            ["3.1"]=obj.Get("network"),["3.2"]=obj.Get("networkProvider"),["3.3"]=obj.Get("networkPurpose"),["3.4"]=obj.Get("networkProtocols"),
            ["4.1"]=obj.Get("external")=="Нет"?org?.Name??"":obj.Get("operator"),["4.2"]=obj.Get("external")=="Нет"?(O("address").Length>0?O("address"):O("legalAddress")):obj.Get("operatorAddress"),["4.3"]=obj.Get("external")=="Нет"?"Объект в целом":obj.Get("operatorComponents"),["4.4"]=obj.Get("external")=="Нет"?string.Join("; ",new[]{O("inn"),O("kpp"),O("branchTaxIds")}.Where(s=>s.Length>0)):obj.Get("operatorTaxIds"),
            ["5.1"]=Inventory(),["5.2"]=string.Join("\n",assets.Where(a=>AssetSchema.Role(a)=="Общесистемное ПО").Select(Software).Concat(assets.Where(a=>AssetSchema.Role(a)!="Не включать в технический состав"&&a.Get("os").Length>0).Select(a=>a.Name+": "+a.Get("os")))),["5.3"]=string.Join("\n",assets.Where(a=>AssetSchema.Role(a)=="Прикладное ПО").Select(Software)),["5.4"]=string.Join("\n",assets.Where(a=>AssetSchema.Role(a)=="Средство защиты").Select(a=>Software(a)+"; "+a.Get("certification"))),
            ["6.1"]=model?.Get("adversary")??"",["6.2"]=model==null?"":string.Join("\n",model.Scenarios.Select(s=>$"{s.ThreatCode} {s.Threat} — {s.Relevance}. {s.Rationale}")),["7.1"]=obj.Get("incidentTypes"),["8.1"]=obj.Category=="Без категории"?"Не присвоена ни одна из категорий значимости":obj.Category,["8.2"]=Questions(false),["8.3"]=Questions(true),["9.1"]=obj.Get("organizationalMeasures"),["9.2"]=obj.Get("technicalMeasures")};
        foreach(var item in Items.Where(i=>!Automatic(i.Code,obj)))if(obj.Fields.TryGetValue("form236."+item.Code,out var value))values[item.Code]=value;
        return values;
    }
}
