using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Kii.Core;

public sealed class EvidenceReference
{
    public string EvidenceId {get;set;}="";
    public string Name {get;set;}="";
    public string Version {get;set;}="";
    public string Fingerprint {get;set;}="";
    public DateTime Reviewed {get;set;}=DateTime.Now;
    public string Reviewer {get;set;}="";
    public List<Attachment> Files {get;set;}=[];
}
public static class EvidenceLibrary
{
    public static string Fingerprint(Record e)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new{e.Name,e.Status,e.OrganizationId,e.Type,e.Description,Fields=e.Fields.OrderBy(p=>p.Key),Files=e.Attachments.Select(a=>new{a.Id,a.Hash,a.Name})}))));
    public static bool Covers(Record e,Record assessment)=>e.OrganizationId==assessment.OrganizationId&&(e.Get("evidenceScope")=="Вся организация"||e.Get("systemIds").Split(',').Contains(assessment.ObjectId));
    public static void Validate(Store store,Record e)
    {
        if(e.Get("version").Trim().Length==0)throw new InvalidOperationException("Укажите версию подтверждающего документа");
        foreach(var key in new[]{"validFrom","validUntil"})if(e.Get(key).Length>0&&!DateTime.TryParseExact(e.Get(key),"yyyy-MM-dd",null,System.Globalization.DateTimeStyles.None,out _))throw new InvalidOperationException("Неверная дата действия документа");
        if(DateTime.TryParse(e.Get("validFrom"),out var from)&&DateTime.TryParse(e.Get("validUntil"),out var until)&&until<from)throw new InvalidOperationException("Окончание действия раньше начала");
        if(e.Get("evidenceScope") is not "Вся организация" and not "Выбранные системы")throw new InvalidOperationException("Укажите область действия подтверждения");
        if(e.Get("evidenceScope")=="Выбранные системы"&&e.Get("systemIds").Length==0)throw new InvalidOperationException("Выберите системы, к которым относится документ");
        foreach(var id in e.Get("systemIds").Split(',',StringSplitOptions.RemoveEmptyEntries))if(store.Find(id) is not {Module:"objects"} o||o.OrganizationId!=e.OrganizationId)throw new InvalidOperationException("Система подтверждения относится к другой организации или не найдена");
        if(e.Status=="Действует"&&e.Attachments.Count==0)throw new InvalidOperationException("К действующему подтверждению приложите файл документа");
        foreach(var a in e.Attachments)store.VerifyFile(a);
        var old=store.Find(e.Id);if(old is {}&&old.Status!="Черновик"){
            if(old.Attachments.Any(a=>!e.Attachments.Any(n=>n.Id==a.Id&&n.Hash==a.Hash)))throw new InvalidOperationException("Файлы действовавших подтверждений сохраняются для истории. Новую версию добавьте отдельным вложением");
            if(Fingerprint(old)!=Fingerprint(e)&&e.Get("version")==old.Get("version"))throw new InvalidOperationException("Изменены сведения подтверждения. Укажите новую версию; связанные меры потребуют повторной проверки");
        }
    }
    public static List<string> Issues(Store store,Record assessment,Control c)
    {
        var issues=new List<string>();foreach(var reference in c.EvidenceFiles){
            var e=store.Find(reference.EvidenceId);var label=reference.Name+" · версия "+reference.Version;
            if(e?.Module!="evidence"||!Covers(e,assessment)){issues.Add(label+": недоступно для этой системы и организации");continue;}
            if(e.Status!="Действует")issues.Add(label+": документ не действует");
            if(DateTime.TryParse(e.Get("validFrom"),out var start)&&start.Date>DateTime.Today)issues.Add(label+": срок действия ещё не начался");
            if(DateTime.TryParse(e.Get("validUntil"),out var end)&&end.Date<DateTime.Today)issues.Add(label+": срок действия истёк");
            if(reference.Fingerprint!=Fingerprint(e))issues.Add(label+": версия или область действия изменились — проверьте повторно");
            foreach(var file in reference.Files){try{store.VerifyFile(file);}catch(Exception){issues.Add(label+": файл отсутствует или изменён");}}
            if(reference.Files.Count==0)issues.Add(label+": нет зафиксированного файла");
        }return issues;
    }
    public static void Link(Store store,Record assessment,IEnumerable<Control> controls,Record evidence)
    {
        if(evidence.Module!="evidence"||!Covers(evidence,assessment))throw new InvalidOperationException("Подтверждение не относится к системе или организации оценки");
        var reference=new EvidenceReference{EvidenceId=evidence.Id,Name=evidence.Name,Version=evidence.Get("version"),Fingerprint=Fingerprint(evidence),Reviewer=store.Author,Files=JsonSerializer.Deserialize<List<Attachment>>(JsonSerializer.Serialize(evidence.Attachments))!};
        var probe=new Control{EvidenceFiles=[reference]};var issues=Issues(store,assessment,probe);if(issues.Count>0)throw new InvalidOperationException(string.Join("\n",issues));
        var selected = controls.ToList();
        if (selected.Any(c => !assessment.Controls.Contains(c)))
            throw new InvalidOperationException("Проверка не принадлежит этой оценке");
        foreach (var c in selected)
        {
            c.EvidenceFiles.RemoveAll(r => r.EvidenceId == evidence.Id);
            c.EvidenceFiles.Add(JsonSerializer.Deserialize<EvidenceReference>(JsonSerializer.Serialize(reference))!);
        }
    }
    public static string Describe(Control c)=>c.Evidence+string.Concat(c.EvidenceFiles.Select(r=>"\nДокумент: "+r.Name+" · версия "+r.Version+" · проверено "+r.Reviewed.ToString("dd.MM.yyyy")+" · "+r.Reviewer+string.Concat(r.Files.Select(f=>"\nФайл: "+f.Name+" · SHA-256 "+f.Hash))));
    public static void ValidateAssessment(Store store,Record assessment){foreach(var c in assessment.Controls){var issues=Issues(store,assessment,c);if(issues.Count>0)throw new InvalidOperationException(c.Code+": "+string.Join("\n",issues));}}
}
