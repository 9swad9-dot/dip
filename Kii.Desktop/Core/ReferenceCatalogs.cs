using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Kii.Core;

public sealed class ReferenceSource
{
    public string Id { get; set; }="";
    public string File { get; set; }="";
    public string DownloadUrl { get; set; }="";
    public string OriginalUrl { get; set; }="";
    public string Nature { get; set; }="";
    public string Method { get; set; }="GET";
    public string RequestBody { get; set; }="";
    [System.Text.Json.Serialization.JsonIgnore] public string NatureText=>Nature switch{"OfficialExport"=>"Официальная выгрузка","LegalReproduction"=>"Публикация текста НПА","BDUPublicCopy"=>"Копия БДУ · сверить",_=>Nature};
    public string Edition { get; set; }="";
    public string RetrievedAt { get; set; }="";
    public string Sha256 { get; set; }="";
    public long Bytes { get; set; }
}
public sealed class ReferencePack
{
    public string Version { get; set; }="";
    public string BuiltAt { get; set; }="";
    public string OriginVerification { get; set; }="";
    public List<ReferenceSource> Sources { get; set; }=new();
    public List<Record> Records { get; set; }=new();
}
public static class ReferenceCatalogs
{
    static readonly Lazy<ReferencePack> loaded=new(Load);
    public static ReferencePack Pack=>loaded.Value;
    public static string Sha256 {get;private set;}="";
    static ReferencePack Load()
    {
        using var stream=typeof(ReferenceCatalogs).Assembly.GetManifestResourceStream("Kii.ReferenceData.reference-pack.json") ?? throw new IOException("Отсутствует пакет нормативных справочников.");
        using var buffer=new MemoryStream();stream.CopyTo(buffer);
        Sha256=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(buffer.ToArray())).ToLowerInvariant();buffer.Position=0;
        var pack=JsonSerializer.Deserialize<ReferencePack>(buffer) ?? throw new IOException("Неверный пакет справочников.");
        ValidatePack(pack);return pack;
    }
    public static void ValidatePack(ReferencePack pack)
    {
        if(pack.Version.Length==0||pack.Records.Count==0)throw new InvalidDataException("Пустой пакет справочников.");
        var ids=pack.Records.Select(r=>r.Id).ToHashSet();var sources=pack.Sources.Select(s=>s.Id).ToHashSet();
        if(ids.Count!=pack.Records.Count||sources.Count!=pack.Sources.Count)throw new InvalidDataException("Повторяющиеся идентификаторы пакета.");
        foreach(var r in pack.Records){
            if(r.Module!="catalogs"||r.Code.Length==0||r.Name.Length==0||!sources.Contains(r.Get("sourceId")))throw new InvalidDataException("Недопустимая запись справочника.");
            if(r.Links.Any(l=>!ids.Contains(l.TargetId)))throw new InvalidDataException("Неразрешённая связь справочника: "+r.Code);
        }
    }
    public static void Ensure(Store store)
    {
        if(store.Setting("referencePackVersion")==Pack.Version&&store.Setting("referencePackSha256")==Sha256)return;
        var existing=store.All();
        if(existing.Count>0){var directory=Path.Combine(store.Root,"reference-backups");Directory.CreateDirectory(directory);Transfer.Backup(store,Path.Combine(directory,"before-"+Pack.Version+"-"+Guid.NewGuid().ToString("N")[..8]+".zip"));}
        var updates=Pack.Records.Select(r=>r.Clone()).ToList();
        var legacy=LegacyExamples.Catalogs();
        foreach(var r in existing.Where(r=>r.Module=="catalogs"&&r.Get("namespace")==""&&r.Status=="Активен")){
            bool unchanged=legacy.Any(old=>old.Name==r.Name&&old.Type==r.Type&&old.Category==r.Category&&old.Description==r.Description&&old.Fields.Count==r.Fields.Count&&old.Fields.All(p=>r.Get(p.Key)==p.Value))&&r.Attachments.Count==0&&r.Comments.Count==0&&r.Owner.Length==0;
            if(!unchanged)continue;
            r.Status="Архив";r.Fields["migration"]="Шаблон заменён нормативным пакетом "+Pack.Version;updates.Add(r);
        }
        store.SaveManyAndSettings(updates,"Обновлены нормативные справочники",new(){["referencePackVersion"]=Pack.Version,["referencePackBuiltAt"]=Pack.BuiltAt,["referencePackSha256"]=Sha256});
    }
    public static Question QuestionFrom(Record c)=>new(){Code=c.Code,Group=c.Category,Indicator=c.Name,CriterionIII=c.Get("criterionIII"),CriterionII=c.Get("criterionII"),CriterionI=c.Get("criterionI"),SourceId=c.Get("sourceId"),SourceUrl=c.Get("downloadUrl"),SourceSha256=c.Get("sourceSha256"),Edition=c.Edition,Notes=c.Get("notes"),NumericIII=c.Get("rangeIII"),NumericII=c.Get("rangeII"),NumericI=c.Get("rangeI")};
    public static Control ControlFrom(Record c)=>new(){Code=c.Code,Domain=c.Category,Name=c.Name,Recommendation=c.Get("recommendation"),SourceId=c.Get("sourceId"),SourceUrl=c.Get("downloadUrl"),SourceSha256=c.Get("sourceSha256"),Edition=c.Edition,BaselineCategories=c.Get("baselineCategories")};
    public static List<Control> Baseline(Store store,string category)
    {
        if(category is not "I" and not "II" and not "III")throw new InvalidOperationException("Для базового набора №239 нужна присвоенная категория I, II или III. Для объекта без категории этот набор автоматически не назначается.");
        return store.All("catalogs").Where(c=>c.Type=="Мера защиты"&&c.Status=="Активен"&&c.Get("namespace")=="FSTEC239"&&c.Get("baselineCategories").Split(',').Contains(category)).OrderBy(c=>c.Code,NaturalCodeComparer.Instance).Select(ControlFrom).ToList();
    }
    public static readonly string[] CatalogTypes=["Мера защиты","Показатель","Нормативный документ","Угроза УБИ","Угроза","Объект воздействия","Компонент","Способ реализации","Нарушитель","Последствие","Мера БДУ"];
    public static List<Record> Choices(Store store,string type)=>store.All("catalogs").Where(r=>r.Status=="Активен"&&r.Type==type&&r.Get("isGroup")!="yes").OrderBy(r=>r.Code,NaturalCodeComparer.Instance).ToList();
    public static string Describe(Record r)=>r.Code+" · "+r.Name;
}
public sealed class NaturalCodeComparer:IComparer<string>
{
    public static readonly NaturalCodeComparer Instance=new();
    public int Compare(string? x,string? y)
    {
        var a=Regex.Split(x??"",@"(\d+)");var b=Regex.Split(y??"",@"(\d+)");
        for(int i=0;i<Math.Min(a.Length,b.Length);i++){int c=int.TryParse(a[i],out var n)&&int.TryParse(b[i],out var m)?n.CompareTo(m):StringComparer.Ordinal.Compare(a[i],b[i]);if(c!=0)return c;}return a.Length.CompareTo(b.Length);
    }
}
public sealed class NumericBound { public string Operator {get;set;}="";public string Value {get;set;}=""; }
public static class CategoryCalculator
{
    public static string? Suggest(Question question)
    {
        if(question.NumericIII.Length==0||question.NumericII.Length==0||question.NumericI.Length==0)return null;
        if(!decimal.TryParse(question.Value.Replace(" ","").Replace(',','.'),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var actual)||actual<0)return null;
        bool Match(string json)=>JsonSerializer.Deserialize<List<NumericBound>>(json)!.All(b=>{var threshold=decimal.Parse(b.Value,CultureInfo.InvariantCulture);return b.Operator switch{">="=>actual>=threshold,">"=>actual>threshold,"<="=>actual<=threshold,"<"=>actual<threshold,_=>throw new InvalidDataException("Неверная граница критерия.")};});
        if(Match(question.NumericI))return "I";if(Match(question.NumericII))return "II";if(Match(question.NumericIII))return "III";return "Без категории";
    }
}
