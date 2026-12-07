using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Kii.Core;

static class WorkspaceAudit
{
    static readonly Regex Obsolete=new(@"\b(\u041c\u043e\u0440\u043e\u0437\u043e\u0432|\u0412\u043e\u043b\u043a\u043e\u0432|\u0421\u043e\u043a\u043e\u043b\u043e\u0432)[а-яё]*\b|демонстрац|\bдемо(?:\b|[-_])|для знакомства",RegexOptions.IgnoreCase);
    static void Check(bool condition,string message){if(!condition)throw new InvalidDataException(message);}
    static string Hash(string path)=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
    static void Text(string text,string location)
    {
        Check(!Obsolete.IsMatch(text),"Устаревший текст: "+location);
        if(text.TrimStart().StartsWith('{')||text.TrimStart().StartsWith('[')||text.TrimStart().StartsWith('"')){
            try{using var doc=JsonDocument.Parse(text);Json(doc.RootElement,location);}catch(JsonException){}
        }
    }
    static void Json(JsonElement value,string location)
    {
        if(value.ValueKind==JsonValueKind.Object)foreach(var p in value.EnumerateObject())Json(p.Value,location+"/"+p.Name);
        else if(value.ValueKind==JsonValueKind.Array)foreach(var item in value.EnumerateArray())Json(item,location);
        else if(value.ValueKind==JsonValueKind.String)Text(value.GetString()??"",location);
    }
    static void Docx(string path,string location)
    {
        using var zip=ZipFile.OpenRead(path);
        Check(zip.GetEntry("word/document.xml")!=null,"Отсутствует содержимое DOCX: "+location);
        foreach(var entry in zip.Entries.Where(e=>e.FullName.EndsWith(".xml"))){using var stream=entry.Open();var xml=XDocument.Load(stream);Text(xml.Root?.Value??"",location+"/"+entry.FullName);}
    }
    public static void Run(string source,string output)
    {
        source=Path.GetFullPath(source);output=Path.GetFullPath(output);
        Check(!Directory.Exists(output),"Для проверки нужна новая папка.");
        Directory.CreateDirectory(output);var copy=Path.Combine(output,"workspace");Directory.CreateDirectory(copy);Directory.CreateDirectory(Path.Combine(copy,"files"));
        var sourceFiles=Directory.GetFiles(source,"*",SearchOption.AllDirectories).ToDictionary(p=>p,Hash);
        File.Copy(Path.Combine(source,"workspace.db"),Path.Combine(copy,"workspace.db"));
        foreach(var file in Directory.GetFiles(Path.Combine(source,"files")))File.Copy(file,Path.Combine(copy,"files",Path.GetFileName(file)));
        var store=new Store(copy);var records=store.All();var byId=records.ToDictionary(r=>r.Id);var companies=Organizations.List(store);var business=records.Where(Organizations.IsBusiness).ToList();
        using(var sql=new Sqlite(store.DatabasePath)){
            foreach(var row in sql.Query("SELECT payload FROM records"))Text(row[0],"Карточка");
            foreach(var row in sql.Query("SELECT key,value FROM settings"))Text(row[1],"Настройки/"+row[0]);
            foreach(var row in sql.Query("SELECT name,action,author,details FROM audit"))foreach(var value in row)Text(value,"Журнал");
        }
        int links=0,attachments=0;
        foreach(var record in business){
            Check(byId.GetValueOrDefault(record.OrganizationId) is {Module:"organizations"},"Не задана организация: "+record.Id);
            Check(record.Organization==byId[record.OrganizationId].Name,"Устаревшее название организации: "+record.Id);
            void Link(string id,string? module=null){if(id.Length==0)return;Check(byId.TryGetValue(id,out var target)&&target.OrganizationId==record.OrganizationId&&(module==null||target.Module==module),"Неверная связь: "+record.Id);links++;}
            Link(record.ObjectId,"objects");Link(record.Get("sourceId"));
            foreach(var id in record.Get("processIds").Split(',',StringSplitOptions.RemoveEmptyEntries))Link(id,"processes");
            foreach(var scenario in record.Scenarios.Where(s=>s.AssetId.Length>0)){Link(scenario.AssetId,"assets");Check(byId[scenario.AssetId].ObjectId==record.ObjectId,"Актив другого объекта: "+record.Id);}
        }
        foreach(var record in records)foreach(var attachment in record.Attachments){store.VerifyFile(attachment);var path=store.ResolveFile(attachment);Check(new FileInfo(path).Length==attachment.Size,"Размер вложения: "+record.Id);if(attachment.Name.EndsWith(".docx",StringComparison.OrdinalIgnoreCase))Docx(path,"Сохранённый документ");attachments++;}
        int exports=0,unavailable=0,scopes=0,partitions=0;var manifest=new List<object>();
        foreach(var scope in companies.Select(c=>c.Id).Append("")){
            Organizations.Select(store,scope);scopes++;
            foreach(var module in business.Select(r=>r.Module).Distinct()){
                var expected=business.Where(r=>r.Module==module&&(scope.Length==0||r.OrganizationId==scope)).Select(r=>r.Id).ToHashSet();
                Check(expected.SetEquals(store.Visible(module).Select(r=>r.Id)),"Смешан реестр: "+module);partitions++;
            }
            Check(store.Visible("catalogs").Count==records.Count(r=>r.Module=="catalogs"),"Скрыт общий справочник");
            var folder=Path.Combine(output,scope.Length==0?"all":scope);Directory.CreateDirectory(folder);
            void Export(Record? obj,string type){
                var report=Reports.Build(store,obj,type);foreach(var section in report.Sections){Text(section.Heading,type);foreach(var value in section.Rows.SelectMany(row=>row))Text(value,type);}
                if(obj!=null){var header=report.Sections.First().Rows.First(row=>row[0]=="Организация");Check(header[1]==obj.Organization,"Организация в документе");}
                var path=Path.Combine(folder,(obj?.Id??"list")+"-"+Array.IndexOf(Reports.Types,type)+".docx");Reports.Docx(path,report);Docx(path,type);exports++;manifest.Add(new{Scope=scope,Object=obj?.Id??"",Type=type,File=Path.GetRelativePath(output,path)});
            }
            Export(null,"Перечень объектов КИИ");
            foreach(var obj in store.Visible("objects"))foreach(var type in Reports.Types.Where(t=>t!="Перечень объектов КИИ")){
                var module=type=="Акт категорирования"?"categories":type=="Модель угроз"?"threats":type is "Оценка соответствия" or "План устранения несоответствий"?"compliance":"";
                if(module.Length>0&&!records.Any(r=>r.Module==module&&r.ObjectId==obj.Id&&r.OrganizationId==obj.OrganizationId)){unavailable++;continue;}
                Export(obj,type);
            }
        }
        foreach(var file in sourceFiles)Check(Hash(file.Key)==file.Value,"Изменён исходный файл: "+file.Key);
        var summary=new{Cards=records.Count,BusinessCards=business.Count,Organizations=companies.Count,Scopes=scopes,RegistryPartitions=partitions,Links=links,Attachments=attachments,GeneratedDocuments=exports,UnavailableWithoutSourceProcess=unavailable,OldNamesOrLabels=0,CrossOrganizationLinks=0,SourceUnchanged=true};
        File.WriteAllText(Path.Combine(output,"summary.json"),JsonSerializer.Serialize(summary,new JsonSerializerOptions{WriteIndented=true}));
        File.WriteAllText(Path.Combine(output,"documents.json"),JsonSerializer.Serialize(manifest,new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine(JsonSerializer.Serialize(summary));
    }
}
