using System.Text.Json;
namespace Kii.Core;

public sealed class RegistryView
{
    public string Query {get;set;}="";
    public string Status {get;set;}="";
    public string Type {get;set;}="";
    public string SystemId {get;set;}="";
    public string SelectedId {get;set;}="";
    public bool Preview {get;set;}
    public List<RegistryColumn> Columns {get;set;}=[];
    public static string Key(Store store,string module)=>"view:"+module+":"+Organizations.ActiveId(store);
    public static RegistryView Read(Store store,string module){try{return JsonSerializer.Deserialize<RegistryView>(store.Setting(Key(store,module),"{}"))??new();}catch(JsonException){return new();}}
    public void Save(Store store,string module)=>store.SetSetting(Key(store,module),JsonSerializer.Serialize(this));
}
public sealed record RegistryColumn(string Heading,double Width,int Order,string Sort);
