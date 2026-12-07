using System.IO;
using System.IO.Compression;
using System.Text;
using System.Xml.Linq;

namespace Kii.Core;

public sealed class ReportData
{
    public string Title { get; set; } = "";
    public string Type { get; set; } = "";
    public string Form { get; set; } = "";
    public string OrganizationId { get; set; } = "";
    public string OrganizationName { get; set; } = "";
    public string ObjectId { get; set; } = "";
    public string Number { get; set; } = "";
    public string Date { get; set; } = "";
    public string SignerName { get; set; } = "";
    public string SignerPosition { get; set; } = "";
    public string Restriction { get; set; } = "";
    public bool ForSigning { get; set; }
    public bool Landscape { get; set; }
    public List<string> Issues { get; set; } = new();
    public List<WorkIssue> NavigationIssues {get;set;}=[];
    public List<string> Introduction { get; set; } = new();
    public List<string> Signatures { get; set; } = new();
    public List<(string Heading, List<string[]> Rows)> Sections { get; set; } = new();
    public void Add(string heading, params string[][] rows) => Sections.Add((heading, rows.ToList()));
}
public static partial class Reports
{
    public static double[] ColumnWeights(string[] row) => row.Length switch {
        2 => [30,70],
        3 => [8,46,46],
        4 when row[0]=="Показатель" => [28,16,12,44],
        4 => [40,24,16,20],
        5 when row[0]=="Код" => [10,25,15,25,25],
        5 => [36,8,19,12,25],
        _ => Enumerable.Repeat(100d/row.Length,row.Length).ToArray()
    };
    public static readonly string[] Types = ["Сведения об объекте КИИ", "Акт категорирования", "Модель угроз", "Оценка соответствия", "План устранения несоответствий", "Перечень объектов КИИ", "Сопроводительное письмо"];
    public static Record Latest(Store store, string module, string objectId)
    {
        var obj=store.Find(objectId);
        if(obj?.Module!="objects")throw new InvalidOperationException("Объект КИИ не найден.");
        if(!Organizations.InScope(store,obj))throw new InvalidOperationException("Объект относится к другой организации. Переключите организацию.");
        return store.All(module).FirstOrDefault(r=>r.ObjectId==objectId&&r.OrganizationId==obj.OrganizationId)??throw new InvalidOperationException("Для объекта ещё не создан процесс «"+Modules.Of(module).Title+"».");
    }
}
