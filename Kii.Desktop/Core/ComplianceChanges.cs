using System.Text.Json;
using System.Text.Json.Serialization;

namespace Kii.Core;

public sealed class ComplianceInputChange
{
    public string Name {get;set;}="";
    public string Before {get;set;}="";
    public string After {get;set;}="";
}
public sealed class ComplianceSourceChange
{
    public string SourceId {get;set;}="";
    public string Title {get;set;}="";
    public string Kind {get;set;}="";
    public string Before {get;set;}="";
    public string After {get;set;}="";
    public string BeforeFacts {get;set;}="";
    public string AfterFacts {get;set;}="";
    public string Reason {get;set;}="";
}
public sealed class ComplianceRequirementChange
{
    public string Kind {get;set;}="";
    public string SourceId {get;set;}="";
    public string SourceTitle {get;set;}="";
    public string Code {get;set;}="";
    public string CheckCode {get;set;}="";
    public string CheckName {get;set;}="";
    public string PreviousControlId {get;set;}="";
    public string CurrentControlId {get;set;}="";
    public string PreviousState {get;set;}="";
    public string StateAfterRefresh {get;set;}="";
    public string PreviousEvidence {get;set;}="";
    public string RetainedEvidence {get;set;}="";
    public string PreviousRecommendation {get;set;}="";
    public string Reason {get;set;}="";
    public RequirementReference? Before {get;set;}
    public RequirementReference? After {get;set;}
    [JsonIgnore] public string RequirementId=>(After??Before)?.Id??"";
    [JsonIgnore] public string EvidenceText=>PreviousEvidence.Length>0||RetainedEvidence.Length>0?"Сохранено":"Не заполнено";
}
public sealed class ComplianceRevision
{
    public string Id {get;set;}=Guid.NewGuid().ToString("N");
    public DateTime Date {get;set;}=DateTime.Now;
    public string OrganizationId {get;set;}="";
    public string ObjectId {get;set;}="";
    public List<ComplianceInputChange> Inputs {get;set;}=new();
    public List<ComplianceSourceChange> Sources {get;set;}=new();
    public List<ComplianceRequirementChange> Requirements {get;set;}=new();
    [JsonIgnore] public string Summary=>$"Добавлено: {Requirements.Count(r=>r.Kind=="Добавлено")} · исключено: {Requirements.Count(r=>r.Kind=="Исключено")} · повторная проверка: {Requirements.Count(r=>r.Kind=="Повторная проверка")} · нужны сведения: {Requirements.Count(r=>r.Kind=="Нужны сведения")}";
    [JsonIgnore] public string Label=>Date.ToString("dd.MM.yyyy HH:mm:ss")+" · "+Summary;
}
public sealed class ComplianceArchivedControl
{
    public DateTime Date {get;set;}=DateTime.Now;
    public string OrganizationId {get;set;}="";
    public string ObjectId {get;set;}="";
    public Control Control {get;set;}=new();
}

public static class ComplianceChanges
{
    public static string Key(Control c)=>c.RequirementKey.Length>0?c.RequirementKey:"239:"+c.Code;
    static T Copy<T>(T value)=>JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(value))!;
    public static List<ComplianceRevision> History(Record a)=>a.ComplianceHistory.Where(h=>h.ObjectId==a.ObjectId&&h.OrganizationId==a.OrganizationId).ToList();
    static IEnumerable<ComplianceArchivedControl> Archive(Record a)=>a.ComplianceArchive.Where(h=>h.ObjectId==a.ObjectId&&h.OrganizationId==a.OrganizationId);
    public static Control? Retired(Record a,string key)=>Archive(a).OrderByDescending(h=>h.Date).FirstOrDefault(h=>Key(h.Control)==key)?.Control;
    static Control? RetiredRequirement(Record a,string id)=>Archive(a).OrderByDescending(h=>h.Date).FirstOrDefault(h=>References(h.Control).Any(r=>r.Id==id))?.Control;
    static List<RequirementReference> References(Control c)
    {
        if(c.Requirements.Count>0)return c.Requirements;
        if(c.SourceId.Length==0)return new();
        // Earlier assessments used the separate 239 baseline without linked references.
        return [new(){Id="239:"+c.Code,SourceId="239",SourceTitle=ComplianceProfiles.SourceTitle("239"),Code=c.Code,Text=c.Name,Edition=c.Edition,Url=c.SourceUrl,Sha256=c.SourceSha256}];
    }
    static Dictionary<string,(Control Control,RequirementReference Ref)> Index(IEnumerable<Control> controls)=>controls.SelectMany(c=>References(c).Select(r=>(Control:c,Ref:r))).GroupBy(x=>x.Ref.Id).ToDictionary(g=>g.Key,g=>g.First());
    static string Value(string s)=>s.Length>0?s:"Не указано";
    static Dictionary<string,string> Inputs(Record obj,Record a)
    {
        var result=new Dictionary<string,string>{{"Тип объекта",obj.Type},{"Категория КИИ",obj.Category},{"Подлежит категорированию",InformationSystems.EffectiveMark(obj)},{"Режим подбора",ComplianceSelection.Automatic(a)?"По карточке объекта":"По признакам оценки"},{"Нормативный набор",ComplianceProfiles.Pack.Version}};
        if(obj.Get("categorySource").Length>0){result["Источник категории"]=ObjectCategorization.SourceText(obj);result["Процесс категорирования"]=obj.Get("categoryProcessId");result["Основание ручной категории"]=obj.Get("manualCategoryBasis");result["Дата ручного решения"]=obj.Get("manualCategoryDate");}
        var source=ComplianceSelection.Automatic(a)?obj:a;
        foreach(var (key,name) in new[]{("regGis","Статус ИС"),("regGisClass","Класс ИС"),("regPd","Обработка ПДн"),("regPdLevel","Уровень защищённости ПДн"),("regAsutp","Применимость №31 к АСУ ТП"),("regAsutpClass","Класс АСУ ТП"),("regCrypto","Необходимость СКЗИ"),("regAttestation","Решение об аттестации"),("regSopkaTools","Средства ГосСОПКА"),("regRationale","Основания применимости"),("regAdditionalScope","Специальные требования")})result[name]=source.Get(key);
        return result;
    }
    static bool Same(RequirementReference a,RequirementReference b)=>JsonSerializer.Serialize(a)==JsonSerializer.Serialize(b);
    public static void Track(Record obj,Record a,List<Control> before,List<ComplianceDecision> previousDecisions,bool wasInitialized)
    {
        if(obj.Id!=a.ObjectId||obj.OrganizationId!=a.OrganizationId)throw new InvalidOperationException("История изменений должна относиться к объекту той же организации.");
        var inputs=Inputs(obj,a);var change=new ComplianceRevision{OrganizationId=a.OrganizationId,ObjectId=a.ObjectId};
        if(a.ComplianceInputs.Count>0)foreach(var pair in inputs)if(a.ComplianceInputs.GetValueOrDefault(pair.Key,"")!=pair.Value)change.Inputs.Add(new(){Name=pair.Key,Before=Value(a.ComplianceInputs.GetValueOrDefault(pair.Key,"")),After=Value(pair.Value)});
        a.ComplianceInputs=inputs;
        if(!wasInitialized&&before.Count==0)return; // Initial selection is the starting point, not a card change.
        var old=Index(before);var next=Index(a.Controls);var decisions=ComplianceSelection.Explain(obj,a).ToDictionary(d=>d.SourceId);
        foreach(var id in old.Keys.Union(next.Keys)){
            old.TryGetValue(id,out var was);next.TryGetValue(id,out var now);var reference=now.Ref??was.Ref;var kind="";var reason="";Control? proof=was.Control;
            if(was.Ref==null){kind="Добавлено";proof=RetiredRequirement(a,id);reason=proof==null?"Требование впервые включено в набор.":"Требование повторно включено. Прежнее подтверждение сохранено; результат необходимо проверить заново.";}
            else if(now.Ref==null){var pending=decisions.TryGetValue(was.Ref.SourceId,out var decision)&&!decision.Ready;kind=pending?"Нужны сведения":"Исключено";reason=pending?"Включение требования приостановлено: не хватает сведений для подбора. Прежние подтверждения сохранены.":"Требование больше не входит в выбранный набор. Прежний результат и подтверждение сохранены в истории.";}
            else if(!Same(was.Ref,now.Ref)||Key(was.Control)!=Key(now.Control)||ComplianceProfiles.Fingerprint(was.Control)!=ComplianceProfiles.Fingerprint(now.Control)){
                kind="Повторная проверка";
                reason=was.Ref.Text!=now.Ref.Text||was.Ref.Sha256!=now.Ref.Sha256||was.Ref.Edition!=now.Ref.Edition?"Изменились формулировка, усиления или редакция требования.":was.Ref.ApplicabilityKey!=now.Ref.ApplicabilityKey?"Изменились параметры объекта, класс, уровень или область применения требования.":"Изменился состав общей проверки или объединение нормативных оснований.";
                reason+=" Подтверждение сохранено; прежний результат требует повторной проверки.";
            }
            if(kind.Length==0)continue;
            change.Requirements.Add(new(){Kind=kind,SourceId=reference.SourceId,SourceTitle=reference.SourceTitle,Code=reference.Code,CheckCode=(now.Control??was.Control).Code,CheckName=(now.Control??was.Control).Name,PreviousControlId=proof?.Id??"",CurrentControlId=now.Control?.Id??"",PreviousState=proof?.State??"",StateAfterRefresh=now.Control?.State??"Вне текущего набора",PreviousEvidence=proof?.Evidence??"",RetainedEvidence=now.Control?.Evidence??"",PreviousRecommendation=proof?.Recommendation??"",Before=was.Ref==null?null:Copy(was.Ref),After=now.Ref==null?null:Copy(now.Ref),Reason=reason});
        }
        var previous=previousDecisions.ToDictionary(d=>d.SourceId);
        foreach(var id in old.Values.Select(v=>v.Ref.SourceId).Union(next.Values.Select(v=>v.Ref.SourceId)).Union(previous.Keys)){
            previous.TryGetValue(id,out var was);decisions.TryGetValue(id,out var now);if(now==null)continue;
            bool oldIncluded=old.Values.Any(v=>v.Ref.SourceId==id),included=next.Values.Any(v=>v.Ref.SourceId==id);
            var affected=change.Requirements.Where(r=>r.SourceId==id).ToList();string kind=!now.Ready?"Нужны сведения":!oldIncluded&&included?"Добавлен":oldIncluded&&!included?"Исключён":was!=null&&(was.Selected!=now.Selected||was.Status!=now.Status)?"Изменена применимость":affected.Any(r=>r.Kind=="Повторная проверка")?"Повторная проверка":affected.Count>0?"Набор изменён":"";
            if(kind.Length==0||!oldIncluded&&!included&&was?.Status==now.Status)continue;
            var recheck=string.Join(" ",affected.Where(r=>r.Kind=="Повторная проверка").Select(r=>r.Reason).Distinct());
            change.Sources.Add(new(){SourceId=id,Title=now.Title,Kind=kind,Before=was?.Status??(oldIncluded?"Применяется":"Не применяется"),After=now.Status,BeforeFacts=was?.Facts??"Начальные признаки не сохранены",AfterFacts=now.Facts,Reason=now.Reason+(recheck.Length>0?"\n"+recheck:"")});
        }
        // Keep removed obligations even when their shared verification remains active.
        foreach(var c in before.Where(c=>References(c).Any(r=>!next.ContainsKey(r.Id)))){
            if(!Archive(a).Any(h=>Key(h.Control)==Key(c)&&JsonSerializer.Serialize(h.Control)==JsonSerializer.Serialize(c)))a.ComplianceArchive.Add(new(){OrganizationId=a.OrganizationId,ObjectId=a.ObjectId,Control=Copy(c)});
        }
        if(change.Inputs.Count>0||change.Requirements.Count>0||change.Sources.Count>0)a.ComplianceHistory.Add(change);
    }
}
