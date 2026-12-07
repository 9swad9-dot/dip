using System.Text.Json;

namespace Kii.Core;

public static class Editing
{
    public static string Snapshot(Record source)
    {
        var r=source.Clone();r.Updated=DateTime.MinValue;
        r.Fields=r.Fields.Where(p=>p.Value.Length>0).OrderBy(p=>p.Key).ToDictionary(p=>p.Key,p=>p.Value);
        return JsonSerializer.Serialize(r);
    }
    public static bool Changed(Record record,string saved)=>Snapshot(record)!=saved;
}
