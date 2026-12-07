using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Kii.Core;

public sealed class RequirementReference
{
    public string Id {get;set;}="";
    public string SourceId {get;set;}="";
    public string SourceTitle {get;set;}="";
    public string Code {get;set;}="";
    public string Text {get;set;}="";
    public string Edition {get;set;}="";
    public string Url {get;set;}="";
    public string Sha256 {get;set;}="";
    public string ApplicabilityKey {get;set;}="";
}
public sealed class ComplianceSource
{
    public string Id {get;set;}="";
    public string Title {get;set;}="";
    public string Edition {get;set;}="";
    public string File {get;set;}="";
    public string Url {get;set;}="";
    public string OfficialUrl {get;set;}="";
    public string Nature {get;set;}="";
    public string Sha256 {get;set;}="";
    public long Bytes {get;set;}
}
public sealed class ComplianceRequirement
{
    public string Id {get;set;}="";
    public string SourceId {get;set;}="";
    public string Code {get;set;}="";
    public string Name {get;set;}="";
    public string Text {get;set;}="";
    public string Domain {get;set;}="";
    public List<string> Levels {get;set;}=new();
    public string Canonical {get;set;}="";
    public Dictionary<string,string> Strengthening {get;set;}=new();
}
public sealed class CompliancePack
{
    public string Version {get;set;}="";
    public string AsOf {get;set;}="";
    public string GroupingRule {get;set;}="";
    public List<ComplianceSource> Sources {get;set;}=new();
    public List<ComplianceRequirement> Requirements {get;set;}=new();
}
public static class ComplianceProfiles
{
    static readonly Lazy<CompliancePack> Data=new(()=>{
        using var s=typeof(ComplianceProfiles).Assembly.GetManifestResourceStream("Kii.ReferenceData.compliance-pack.json")!;
        return JsonSerializer.Deserialize<CompliancePack>(s)!;
    });
    public static CompliancePack Pack=>Data.Value;
    public static readonly string[] Keys=["regGis","regPd","regPdLevel","regAsutp","regAsutpClass","regGisClass","regCrypto","regAttestation","regSopkaTools","regRationale","regAdditionalScope"];
    public static readonly string[] YesNo=["Не определено","Да","Нет"];
    public static readonly string[] GisKinds=["Не определено","Нет","ГИС","Иная государственная ИС","Муниципальная ИС","Получатель ограниченной информации из ГИС"];
    public static bool IsUnified(Record r)=>r.Get("compliancePackVersion").Length>0;
    public static void CopySettings(Record from,Record to){foreach(var key in Keys.Concat(new[]{"regCryptoClass","regProtectionOs"}))if(from.Fields.TryGetValue(key,out var v))to.Fields[key]=v;}
    public static bool Significant(Record obj)=>obj.Category is "I" or "II" or "III";
    static bool Gis(Record r)=>GisKinds.Skip(2).Contains(r.Get("regGis"));
    static bool Government(Record r)=>r.Get("regGis") is "ГИС" or "Иная государственная ИС";
    static string Hash(string s)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s))).ToLowerInvariant();
    static string Key(Control c)=>c.RequirementKey.Length>0?c.RequirementKey:"239:"+c.Code;
    static string ScopeKey(Record obj,Record a,string sourceId)
    {
        var scope=sourceId switch {
            "239" or "235" => obj.Type+"|"+obj.Category,
            "21" or "1119" or "378-annex" => obj.Type+"|"+a.Get("regPdLevel"),
            "117" or "method-2026" or "321" => obj.Type+"|"+a.Get("regGis")+"|"+a.Get("regGisClass"),
            "31-current" => obj.Type+"|"+a.Get("regAsutpClass"),
            _ => obj.Type+"|"+Significant(obj)+"|"+InformationSystems.EffectiveMark(obj)+"|"+a.Get("regGis")+"|"+a.Get("regSopkaTools")
        };
        return Hash(JsonSerializer.Serialize(new[]{obj.Id,obj.OrganizationId,scope}));
    }
    public static string Fingerprint(Control c)=>Hash(JsonSerializer.Serialize(c.Requirements.OrderBy(x=>x.Id)));
    public static List<string> ProfileIssues(Record obj,Record assessment)
    {
        var issues=new List<string>();
        if(Significant(obj)&&InformationSystems.EffectiveMark(obj)=="Нет")issues.Add("В карточке одновременно указаны категория значимости КИИ и отсутствие необходимости категорирования. Уточните противоречащие признаки объекта");
        if(!GisKinds.Contains(assessment.Get("regGis"))||assessment.Get("regGis")=="Не определено")issues.Add("Определите статус государственной / муниципальной ИС");
        foreach(var (key,title) in new[]{("regPd","обработку персональных данных"),("regAsutp","применимость №31 к АСУ ТП"),("regCrypto","необходимость СКЗИ"),("regAttestation","необходимость аттестации"),("regSopkaTools","установку средств ГосСОПКА")})
            if(assessment.Get(key) is not "Да" and not "Нет")issues.Add("Определите "+title);
        if(assessment.Get("regPd")=="Да"&&!new[]{"1","2","3","4"}.Contains(assessment.Get("regPdLevel")))issues.Add("Укажите уровень защищённости ПДн 1–4");
        if(Gis(assessment)&&!new[]{"1","2","3"}.Contains(assessment.Get("regGisClass")))issues.Add("Укажите класс защищённости ИС по №117");
        if(assessment.Get("regGis")=="ГИС"&&assessment.Get("regAttestation")!="Да")issues.Add("Для ГИС предусмотрена обязательная аттестация по п.65 №117. Выберите аттестацию");
        if(assessment.Get("regAsutp")=="Да"&&!Significant(obj)&&!new[]{"1","2","3"}.Contains(assessment.Get("regAsutpClass")))issues.Add("Укажите класс защищённости АСУ ТП по №31");
        if(string.IsNullOrWhiteSpace(assessment.Get("regRationale")))issues.Add("Обоснуйте применимость норм, классы, уровень ПДн и решение о СКЗИ / аттестации");
        if(string.IsNullOrWhiteSpace(assessment.Get("regAdditionalScope")))issues.Add("Укажите результат проверки отраслевых и специальных требований (либо их отсутствие)");
        return issues;
    }
    public static string Configuration(Record obj,Record a){var fields=new[]{obj.Id,obj.OrganizationId,obj.Type,obj.Category,InformationSystems.EffectiveMark(obj)}.Concat(Keys.Select(k=>a.Get(k))).Concat(Keys.Select(k=>obj.Get(k))).Concat(new[]{a.Get("regAdditionalRequirements"),a.Get("regMerge"),a.Get("regMergeRationale"),Pack.Version});if(a.Get("regSelectionMode").Length>0||a.Get("regDecisionSnapshot").Length>0)fields=fields.Concat(new[]{a.Get("regSelectionMode"),a.Get("regDecisionSnapshot")});if(a.Get("regSelectionRuleVersion").Length>0)fields=fields.Append(a.Get("regSelectionRuleVersion"));return Hash(JsonSerializer.Serialize(fields));}
    public static List<string> SelectedSources(Record obj,Record a)
    {
        return ComplianceSelection.Explain(obj,a).Where(d=>d.Selected).Select(d=>d.SourceId).ToList();
    }
    public static string SourceTitle(string id)=>id=="239"?"ФСТЭК №239 · значимые объекты КИИ":Pack.Sources.FirstOrDefault(s=>s.Id==id)?.Title??id;
    static bool Applies(ComplianceRequirement r,Record a)
    {
        if(r.SourceId=="21")return r.Code.StartsWith("п.")||r.Levels.Contains(a.Get("regPdLevel"));
        if(r.SourceId=="31-current"&&!r.Code.StartsWith("п."))return r.Levels.Contains(a.Get("regAsutpClass"));
        if(r.SourceId=="method-2026"&&!r.Code.StartsWith("3."))return r.Levels.Contains(a.Get("regGisClass"));
        if(r.SourceId=="1119"&&int.TryParse(r.Code[2..],out var p)&&p is >=14 and <=16)return int.TryParse(a.Get("regPdLevel"),out var n)&&n<=17-p;
        if(r.SourceId=="378-annex"&&int.TryParse(r.Code[2..],out var q)&&q>=16){var level=int.TryParse(a.Get("regPdLevel"),out var n)?n:0;return q<=18?level<=3:q<=21?level<=2:level==1;}
        return true;
    }
    public static List<Control> Build(Store store,Record obj,Record a,IReadOnlySet<string>? sourceFilter=null)
    {
        Organizations.Validate(a,store);
        if(obj.Id!=a.ObjectId||obj.OrganizationId!=a.OrganizationId)throw new InvalidOperationException("Объект относится к другой организации.");
        var ids=sourceFilter??SelectedSources(obj,a).ToHashSet();var candidates=new List<Control>();
        var extra=JsonSerializer.Deserialize<List<string>>(a.Get("regAdditionalRequirements","[]"))??new();
        var known=Pack.Requirements.Select(r=>r.Id).Concat(ReferenceCatalogs.Pack.Records.Where(r=>r.Get("namespace")=="FSTEC239").Select(r=>"239:"+r.Code)).ToHashSet();
        if(extra.Any(id=>!known.Contains(id)))throw new InvalidOperationException("Неизвестное дополнительное нормативное требование.");
        var base239=ids.Contains("239")?ReferenceCatalogs.Baseline(store,obj.Category):new List<Control>();
        base239.AddRange(ReferenceCatalogs.Pack.Records.Where(r=>r.Get("namespace")=="FSTEC239"&&extra.Contains("239:"+r.Code)&&!base239.Any(c=>c.Code==r.Code)).Select(ReferenceCatalogs.ControlFrom));
        foreach(var c in base239){
            c.RequirementKey="239:"+c.Code;
            c.Requirements.Add(new(){Id=c.RequirementKey,SourceId="239",SourceTitle=SourceTitle("239"),Code=c.Code,Text=c.Name,Edition=c.Edition,Url=c.SourceUrl,Sha256=c.SourceSha256,ApplicabilityKey=ScopeKey(obj,a,"239")});candidates.Add(c);
        }
        // The entire lifecycle/adaptation/software requirements of 239 are retained too.
        if(ids.Contains("239"))foreach(var r in ReferenceCatalogs.Pack.Records.Where(r=>r.Get("namespace")=="LAW239")){
            candidates.Add(new(){RequirementKey="239:"+r.Code,Code="239 · "+r.Code,Name=r.Name,Domain="№239 · общие требования",SourceId=r.Get("sourceId"),Requirements=[new(){Id="239:"+r.Code,SourceId="239",SourceTitle=SourceTitle("239"),Code=r.Code,Text=r.Description,Edition=r.Edition,Url=r.Get("downloadUrl"),Sha256=r.Get("sourceSha256"),ApplicabilityKey=ScopeKey(obj,a,"239")}]});
        }
        foreach(var r in Pack.Requirements.Where(r=>(ids.Contains(r.SourceId)&&Applies(r,a))||extra.Contains(r.Id))){
            var s=Pack.Sources.Single(s=>s.Id==r.SourceId);var body=r.Text;
            if(r.SourceId=="method-2026"&&!r.Code.StartsWith("3."))body=(Gis(a)?"Для класса К"+a.Get("regGisClass")+" обязательны мера и усиления: "+r.Strengthening.GetValueOrDefault(a.Get("regGisClass"),"нет")+". Другие усиления выбираются при адаптации.":"Дополнительная мера выбрана экспертом. Применимые усиления определяются по модели угроз и основаниям адаптации.")+"\n"+body;
            candidates.Add(new(){RequirementKey=r.Canonical,Code=(r.Canonical.StartsWith("239:")?r.Canonical[4..]:s.Title.Split('·')[0].Trim()+" · "+r.Code),Name=r.Name,Domain=r.Domain,SourceId=s.Id,Edition=s.Edition,SourceUrl=s.Url,SourceSha256=s.Sha256,Requirements=[new(){Id=r.Id,SourceId=s.Id,SourceTitle=s.Title,Code=r.Code,Text=body,Edition=s.Edition,Url=s.Url,Sha256=s.Sha256,ApplicabilityKey=ScopeKey(obj,a,s.Id)}]});
        }
        var manual=JsonSerializer.Deserialize<Dictionary<string,string>>(a.Get("regMerge","{}"))??new();
        foreach(var c in candidates)if(manual.TryGetValue(c.Requirements[0].Id,out var target))c.RequirementKey=target;
        return candidates.GroupBy(Key).Select(g=>{
            var c=g.First();c.Requirements=g.SelectMany(x=>x.Requirements).OrderBy(x=>x.Id).ToList();
            if(c.RequirementKey.StartsWith("239:")&&ReferenceCatalogs.Pack.Records.FirstOrDefault(r=>r.Get("namespace")=="FSTEC239"&&r.Code==c.RequirementKey[4..]) is {} operation){c.Code=operation.Code;c.Name=operation.Name;c.Domain=operation.Category;}
            if(c.Requirements.Select(r=>r.Id).Distinct().Count()!=c.Requirements.Count)throw new InvalidOperationException("Повтор нормативного основания.");
            return c;
        }).ToList();
    }
    public static void Apply(Store store,Record assessment)
    {
        if(ComplianceSelection.Automatic(assessment)){ComplianceSelection.Sync(store,assessment,force:true);return;}
        var obj=store.Find(assessment.ObjectId)??throw new InvalidOperationException("Выберите объект.");
        var issues=ProfileIssues(obj,assessment);if(issues.Count>0)throw new InvalidOperationException(string.Join("\n",issues));
        Rebuild(store,obj,assessment);
    }
    internal static void Rebuild(Store store,Record obj,Record assessment,IReadOnlySet<string>? sourceFilter=null,bool allowEmpty=false)
    {
        var next=Build(store,obj,assessment,sourceFilter);if(!allowEmpty&&next.Count==0)throw new InvalidOperationException("Не определены применимые требования. Добавьте специальные требования или уточните признаки объекта.");
        var beforeControls=assessment.Controls;var initialized=IsUnified(assessment);
        var previousDecisions=JsonSerializer.Deserialize<List<ComplianceDecision>>(assessment.Get("regDecisionSnapshot","[]"))??new();
        var old=assessment.Controls.GroupBy(Key).ToDictionary(g=>g.Key,g=>g.First());
        foreach(var c in next){
            var active=old.TryGetValue(Key(c),out var before);before??=ComplianceChanges.Retired(assessment,Key(c));
            if(before==null)continue;
            c.Id=before.Id;c.Evidence=before.Evidence;c.EvidenceFiles=JsonSerializer.Deserialize<List<EvidenceReference>>(JsonSerializer.Serialize(before.EvidenceFiles))!;c.Recommendation=before.Recommendation;
            // Legacy evidence is preserved; only an identical, already verified scope keeps its state.
            if(active&&before.Requirements.Count>0&&Fingerprint(c)==Fingerprint(before))c.State=before.State;
        }
        var custom=assessment.Controls.Where(c=>c.Requirements.Count==0&&c.SourceId.Length==0).ToList();
        assessment.Fields["previousComplianceControls"]=JsonSerializer.Serialize(assessment.Controls);
        assessment.Controls=next.Concat(custom).ToList();
        assessment.Fields["compliancePackVersion"]=Pack.Version;
        assessment.Fields["regDecisionSnapshot"]=JsonSerializer.Serialize(ComplianceSelection.Explain(obj,assessment));
        ComplianceChanges.Track(obj,assessment,beforeControls,previousDecisions,initialized);
        assessment.Fields["complianceConfiguration"]=Configuration(obj,assessment);
        assessment.Fields["profile"]=string.Join("; ",assessment.Controls.SelectMany(c=>c.Requirements).Select(r=>r.SourceTitle).Distinct());
        assessment.Fields["baselineCodes"]="";
        assessment.Fields["baselineCategory"]=obj.Category;
        assessment.Fields["referencePackVersion"]=ReferenceCatalogs.Pack.Version;
    }
    public static void Validate(Store store,Record a)
    {
        if(!IsUnified(a))return;
        var obj=store.Find(a.ObjectId)??throw new InvalidOperationException("Объект не найден.");
        ComplianceSelection.ValidateSource(obj,a);
        var issues=ProfileIssues(obj,a);
        if(a.Get("compliancePackVersion")!=Pack.Version||a.Get("complianceConfiguration")!=Configuration(obj,a))issues.Add("Признаки объекта, профиль или редакция изменились. Обновите набор требований");
        var expected=Build(store,obj,a);
        foreach(var c in expected)if(a.Controls.Count(x=>Key(x)==Key(c)&&x.Code==c.Code&&x.Name==c.Name&&x.Domain==c.Domain&&Fingerprint(x)==Fingerprint(c))!=1)issues.Add("Отсутствует или изменена проверка: "+c.Code);
        var expectedKeys=expected.Select(Key).ToHashSet();
        if(a.Controls.Any(c=>c.Requirements.Count>0&&!expectedKeys.Contains(Key(c))))issues.Add("В оценке остались нормативные проверки вне выбранного профиля");
        if(a.Get("regMerge","{}")=="{}"?false:string.IsNullOrWhiteSpace(a.Get("regMergeRationale")))issues.Add("Обоснуйте ручное объединение проверок");
        if(issues.Count>0)throw new InvalidOperationException(string.Join("\n",issues.Distinct()));
    }
    public static void Merge(Store store,Record a,Control from,Control to,string rationale)
    {
        if(from==to||from.Requirements.Count==0||to.Requirements.Count==0)throw new InvalidOperationException("Выберите две разные нормативные проверки.");
        if(string.IsNullOrWhiteSpace(rationale))throw new InvalidOperationException("Обоснуйте общую проверку всех формулировок.");
        var mapping=JsonSerializer.Deserialize<Dictionary<string,string>>(a.Get("regMerge","{}"))??new();
        foreach(var r in from.Requirements.Concat(to.Requirements))mapping[r.Id]=Key(to);
        var candidate=a.Clone();candidate.Fields["regMerge"]=JsonSerializer.Serialize(mapping);candidate.Fields["regMergeRationale"]=a.Get("regMergeRationale")+rationale+"\n";
        Apply(store,candidate);var merged=candidate.Controls.Single(c=>Key(c)==Key(to));
        merged.Evidence=string.Join("\n\n",new[]{to.Evidence,from.Evidence}.Where(v=>v.Length>0).Distinct());
        merged.Recommendation=string.Join("\n\n",new[]{to.Recommendation,from.Recommendation}.Where(v=>v.Length>0).Distinct());
        merged.EvidenceFiles=JsonSerializer.Deserialize<List<EvidenceReference>>(JsonSerializer.Serialize(to.EvidenceFiles.Concat(from.EvidenceFiles).DistinctBy(e=>(e.EvidenceId,e.Fingerprint))))!;merged.State="Не оценено";
        a.Fields=candidate.Fields;a.Controls=candidate.Controls;a.ComplianceHistory=candidate.ComplianceHistory;a.ComplianceArchive=candidate.ComplianceArchive;a.ComplianceInputs=candidate.ComplianceInputs;
    }
}
