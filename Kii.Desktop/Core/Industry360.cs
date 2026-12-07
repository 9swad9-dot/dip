using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Kii.Core;

public sealed record Industry360Entry
{
    public int Number {get;init;}
    public string Sector {get;init;}="";
    public int SectorOrder {get;init;}
    public string Subsector {get;init;}="";
    public string Name {get;init;}="";
    public string Functions {get;init;}="";
    public string Activities {get;init;}="";
    public bool IsActive {get;init;}
    public string Edition {get;init;}="";
    public string ContentSha256 {get;init;}="";
    public override string ToString()=>Number+". "+Name;
}
public sealed class Industry360Pack
{
    public string Version {get;set;}="";
    public string Edition {get;set;}="";
    public string CheckedOn {get;set;}="";
    public string Title {get;set;}="";
    public string OfficialTextUrl {get;set;}="";
    public string PublicationUrl {get;set;}="";
    public string AmendmentUrl {get;set;}="";
    public string OfficialTextSha256 {get;set;}="";
    public string RetrievedAt {get;set;}="";
    public string Footnote {get;set;}="";
    public List<Industry360Entry> Entries {get;set;}=[];
}
public static class Industry360Catalog
{
    static readonly Lazy<Industry360Pack> loaded=new(Load);
    public static Industry360Pack Pack=>loaded.Value;
    public static IReadOnlyList<Industry360Entry> Entries=>Pack.Entries.AsReadOnly();
    public static string Sha256 {get;private set;}="";
    static Industry360Pack Load()
    {
        using var stream=typeof(Industry360Catalog).Assembly.GetManifestResourceStream("Kii.ReferenceData.industry360.json")??throw new IOException("Отсутствует встроенный перечень №360-р.");
        using var buffer=new MemoryStream();stream.CopyTo(buffer);var bytes=buffer.ToArray();
        Sha256=Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        var pack=JsonSerializer.Deserialize<Industry360Pack>(bytes)??throw new InvalidDataException("Неверный формат перечня №360-р.");ValidatePack(pack);return pack;
    }
    public static void ValidatePack(Industry360Pack pack)
    {
        if(pack.Version.Length==0||pack.Edition!="27.05.2026"||pack.Entries.Count!=397||!pack.Entries.Select(e=>e.Number).SequenceEqual(Enumerable.Range(1,397))||pack.Entries.Count(e=>e.IsActive)!=396||pack.Entries.Single(e=>e.Number==99).IsActive||pack.Entries.Select(e=>e.Sector).Distinct().Count()!=14)throw new InvalidDataException("Нарушена полнота или редакция встроенного перечня №360-р.");
        foreach(var entry in pack.Entries)if(entry.Name.Length==0||entry.Sector.Length==0||entry.Edition!=pack.Edition||entry.ContentSha256.Length!=64||entry.IsActive&&(entry.Functions.Length==0||entry.Activities.Length==0))throw new InvalidDataException("В перечне №360-р отсутствуют обязательные сведения: пункт "+entry.Number);
        if(pack.OfficialTextSha256.Length!=64||pack.Footnote.Length==0||pack.PublicationUrl!=InformationSystems.Publication360||pack.AmendmentUrl!=InformationSystems.Amendment360)throw new InvalidDataException("Отсутствуют сведения об официальном источнике №360-р.");
    }
    public static Industry360Entry? Find(int number)=>Pack.Entries.FirstOrDefault(e=>e.Number==number&&e.IsActive);
    static string Normalize(string value)=>value.ToLowerInvariant().Replace('ё','е');
    public static List<Industry360Entry> Search(string query="",string sector="",bool includeExcluded=false)
    {
        var all=Pack.Entries.Where(e=>(includeExcluded||e.IsActive)&&(sector.Length==0||e.Sector==sector));
        var term=Normalize(query.Trim());var number=Regex.Match(term,@"^(?:п(?:ункт)?\.?\s*|№\s*)?(\d+)\.?$");
        if(number.Success&&int.TryParse(number.Groups[1].Value,out var n))return all.Where(e=>e.Number==n).ToList();
        var words=term.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries);
        return all.Where(e=>{var text=Normalize(e.Number+" "+e.Sector+" "+e.Subsector+" "+e.Name+" "+e.Functions+" "+e.Activities+" "+e.Name.Replace("ВРМ","BPM").Replace("IоТ","IoT"));return words.All(text.Contains);}).ToList();
    }
    static readonly string[] selectionKeys=["industry360Item","industryObjectType","industry360SelectionNumber","industry360CatalogVersion","industry360SourceSha256","industry360EntrySha256","industry360Functions","industry360Activities","industry360Sector","industry360Subsector"];
    public static void Select(Record record,int number)
    {
        if(record.Module!="objects")throw new InvalidOperationException("Типовой объект выбирается в карточке информационной системы.");
        var entry=Find(number)??throw new InvalidOperationException("Выберите действующий пункт перечня №360-р. Пункт 99 исключён.");
        var value=number.ToString(CultureInfo.InvariantCulture);
        if(record.Get("industry360Item")!=value||record.Get("industryObjectType")!=entry.Name)record.Fields["industry360Match"]="Требует определения";
        var values=new[]{value,entry.Name,value,Pack.Version,Pack.OfficialTextSha256,entry.ContentSha256,entry.Functions,entry.Activities,entry.Sector,entry.Subsector};
        for(int i=0;i<selectionKeys.Length;i++)record.Fields[selectionKeys[i]]=values[i];
    }
    public static void Clear(Record record){foreach(var key in selectionKeys)record.Fields.Remove(key);record.Fields["industry360Match"]="Требует определения";}
    public static string AddReference(string basis,int number)
    {
        var entry=Find(number)??throw new InvalidOperationException("Сначала выберите действующий типовой объект.");
        var reference=$"Пункт {number} перечня №360-р (ред. {Pack.Edition}).\nТиповые процессы и функции:\n{entry.Functions}\nВиды деятельности:\n{entry.Activities}";
        return basis.Contains(reference,StringComparison.Ordinal)?basis:basis.Trim().Length==0?reference:basis.TrimEnd()+"\n\n"+reference;
    }
    public static void ValidateSelection(Record record)
    {
        if(record.Get("industry360SelectionNumber").Length==0)return; // Preserve older hand-entered cards.
        if(!int.TryParse(record.Get("industry360SelectionNumber"),out var n)||Find(n) is not {} entry||record.Get("industry360Item")!=n.ToString(CultureInfo.InvariantCulture)||record.Get("industryObjectType")!=entry.Name||record.Get("industry360EntrySha256")!=entry.ContentSha256||record.Get("industry360CatalogVersion")!=Pack.Version||record.Get("industry360SourceSha256")!=Pack.OfficialTextSha256||record.Get("industry360Functions")!=entry.Functions||record.Get("industry360Activities")!=entry.Activities||record.Get("industry360Sector")!=entry.Sector||record.Get("industry360Subsector")!=entry.Subsector)throw new InvalidOperationException("Выбранный пункт №360-р изменён или устарел. Повторно выберите типовой объект из встроенного перечня.");
    }
}
