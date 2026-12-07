using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Kii.Core;

public sealed class NormativeSource
{
    public string Key {get;set;}="";
    public string Title {get;set;}="";
    public string Url {get;set;}="";
    public string OriginalUrl {get;set;}="";
    public string RelativePath {get;set;}="";
    public string Sha256 {get;set;}="";
    public string RetrievedAt {get;set;}="";
    public string Nature {get;set;}="";
}
public sealed class NormativePage
{
    public string RelativePath {get;set;}="";
    public string Sha256 {get;set;}="";
    public int Width {get;set;}
    public int Height {get;set;}
}
public sealed class NormativeDocument
{
    public string Id {get;set;}="";
    public string Number {get;set;}="";
    public string Title {get;set;}="";
    public List<string> Areas {get;set;}=[];
    public string Edition {get;set;}="";
    public string Usage {get;set;}="";
    public string Text {get;set;}="";
    public string TextScope {get;set;}="";
    public string SectorId {get;set;}="";
    public bool FullOffline {get;set;}
    public bool OriginalOnly {get;set;}
    public List<NormativePage> Pages {get;set;}=[];
    public List<string> RequirementSourceIds {get;set;}=[];
    public List<NormativeSource> Sources {get;set;}=[];
    public string ListLabel=>Title+"\n"+Edition;
    public override string ToString()=>Title;
}
public sealed class NormativeLibraryPack
{
    public string Version {get;set;}="";
    public List<NormativeDocument> Documents {get;set;}=[];
}
public static class NormativeLibrary
{
    static readonly Lazy<NormativeLibraryPack> loaded=new(()=>{
        using var stream=typeof(NormativeLibrary).Assembly.GetManifestResourceStream("Kii.ReferenceData.normative-library.json")??throw new InvalidDataException("Отсутствует нормативная библиотека.");
        var pack=JsonSerializer.Deserialize<NormativeLibraryPack>(stream)??throw new InvalidDataException("Неверный формат нормативной библиотеки.");
        if(pack.Documents.Count==0||pack.Documents.Select(d=>d.Id).Distinct().Count()!=pack.Documents.Count||pack.Documents.Any(d=>d.Title.Length==0||d.Text.Length==0||d.Sources.Count==0))throw new InvalidDataException("Нарушена полнота нормативной библиотеки.");
        foreach(var source in pack.Documents.SelectMany(d=>d.Sources)){
            if(source.RelativePath.Length>0)SnapshotPath(source);
            if(!Uri.TryCreate(source.Url,UriKind.Absolute,out var uri)||uri.Scheme!="https")throw new InvalidDataException("Неверная ссылка нормативного источника.");
        }
        return pack;
    });
    public static NormativeLibraryPack Pack=>loaded.Value;
    public static IReadOnlyList<NormativeDocument> Documents=>Pack.Documents;
    public static string[] Areas=>Documents.SelectMany(d=>d.Areas).Distinct().Order().ToArray();
    static string Normalize(string value)=>Regex.Replace(value.ToUpperInvariant().Replace('Ё','Е'),@"[^\p{L}\p{N}]+"," ").Trim();
    public static bool Matches(NormativeDocument document,string query,string area="",bool fullText=false)
    {
        if(area.Length>0&&!document.Areas.Contains(area))return false;
        var text=Normalize(document.Number+" "+document.Title+" "+document.Edition+" "+document.Usage+" "+string.Join(" ",document.Areas)+(fullText?" "+document.Text:""));
        return Normalize(query).Split(' ',StringSplitOptions.RemoveEmptyEntries).All(term=>term.All(char.IsDigit)?Regex.IsMatch(text,@"(?<!\d)"+term+@"(?!\d)"):text.Contains(term,StringComparison.Ordinal));
    }
    public static int AssessmentReferences(NormativeDocument document,Record assessment)=>assessment.Controls.Sum(c=>c.Requirements.Count(r=>document.RequirementSourceIds.Contains(r.SourceId)));
    public static string SnapshotPath(NormativeSource source)
    {
        var root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"normative-originals"))+Path.DirectorySeparatorChar;
        if(!source.RelativePath.StartsWith("normative-originals/",StringComparison.Ordinal)||source.RelativePath.Split('/','\\').Any(p=>p is ".." or "."))throw new InvalidDataException("Неверный путь нормативного файла.");
        var path=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,source.RelativePath));
        if(!path.StartsWith(root,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Нормативный файл вне библиотеки.");
        return path;
    }
    public static string VerifiedSnapshot(NormativeSource source)
    {
        var path=SnapshotPath(source);
        using var stream=File.OpenRead(path);
        if(!Convert.ToHexString(SHA256.HashData(stream)).Equals(source.Sha256,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Контрольная сумма нормативного файла не совпадает. Восстановите файл из поставки приложения.");
        return path;
    }
}
