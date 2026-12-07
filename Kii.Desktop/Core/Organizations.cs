using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace Kii.Core;

public static class Organizations
{
    // Retired request records keep their organization scope in historical databases and backups.
    public static bool IsBusiness(Record r)=>r.Module is "objects" or "systems" or "assets" or "processes" or "categories" or "threats" or "compliance" or "tasks" or "requests" or "documents" or "evidence";
    public static string Key(string value)=>Regex.Replace(value.Trim(),@"\s+"," ").ToUpperInvariant();
    public static List<Record> List(Store store)=>store.All("organizations").OrderBy(r=>r.Status=="Архив").ThenBy(r=>r.Name,StringComparer.CurrentCultureIgnoreCase).ToList();
    public static string ActiveId(Store store)=>store.Setting("activeOrganizationId");
    public static void Select(Store store,string id){if(id.Length>0&&store.Find(id)?.Module!="organizations")throw new InvalidOperationException("Организация не найдена.");store.SetSetting("activeOrganizationId",id);}
    public static string ScopeName(Store store)=>store.Find(ActiveId(store))?.Name??"Все организации";
    public static bool InScope(Store store,Record r)=>!IsBusiness(r)||ActiveId(store).Length==0||r.OrganizationId==ActiveId(store);
    public static string DefaultId(Store store)
    {
        var active=ActiveId(store);if(active.Length>0&&store.Find(active)?.Module=="organizations")return active;
        var fallback=store.Setting("defaultOrganizationId");if(store.Find(fallback) is {Module:"organizations",Status:"Активен"})return fallback;
        var list=List(store).Where(r=>r.Status=="Активен").ToList();return list.Count==1?list[0].Id:"";
    }
    public static void Ensure(Store store)
    {
        if(store.Setting("organizationSchemaVersion")=="1")return;
        var all=store.All();var business=all.Where(IsBusiness).ToList();var companies=all.Where(r=>r.Module=="organizations").ToList();
        if(business.Count>0){var dir=Path.Combine(store.Root,"organization-backups");Directory.CreateDirectory(dir);Transfer.Backup(store,Path.Combine(dir,"before-organizations-"+Guid.NewGuid().ToString("N")[..8]+".zip"));}
        var byName=companies.GroupBy(r=>Key(r.Name)).ToDictionary(g=>g.Key,g=>g.First());var changes=new List<Record>();
        Record Get(string name){name=Regex.Replace(name.Trim(),@"\s+"," ");if(name.Length==0)name="Основная организация";var key=Key(name);if(byName.TryGetValue(key,out var existing))return existing;var org=new Record{Module="organizations",Name=name,Status="Активен",Owner=store.Author};byName[key]=org;companies.Add(org);changes.Add(org);return org;}
        var defaultName=store.Setting("organization");var defaultOrg=defaultName.Length>0?Get(defaultName):null;
        var byId=all.ToDictionary(r=>r.Id);var resolved=new Dictionary<string,Record>();
        Record Resolve(Record r,HashSet<string> path){
            if(resolved.TryGetValue(r.Id,out var done))return done;
            if(!path.Add(r.Id))return Get(r.Organization.Length>0?r.Organization:defaultOrg?.Name??"");
            Record org;
            if(r.OrganizationId.Length>0&&companies.FirstOrDefault(c=>c.Id==r.OrganizationId) is {} known)org=known;
            else if(r.ObjectId.Length>0&&byId.TryGetValue(r.ObjectId,out var parent)&&IsBusiness(parent))org=Resolve(parent,path);
            else if(r.Get("sourceId").Length>0&&byId.TryGetValue(r.Get("sourceId"),out var source)&&IsBusiness(source))org=Resolve(source,path);
            else org=Get(r.Organization.Length>0?r.Organization:defaultOrg?.Name??"");
            path.Remove(r.Id);resolved[r.Id]=org;return org;
        }
        foreach(var r in business){var org=Resolve(r,new());r.OrganizationId=org.Id;r.Organization=org.Name;changes.Add(r);}
        defaultOrg??=companies.Count==1?companies[0]:null;
        store.SaveManyAndSettings(changes,"Подключена организация к рабочим данным",new(){["organizationSchemaVersion"]="1",["defaultOrganizationId"]=defaultOrg?.Id??"",["activeOrganizationId"]=defaultOrg?.Id??""},preserveUpdated:true);
    }
    public static void Assign(Store store,Record r,string id){r.OrganizationId=id;r.Organization=store.Find(id)?.Name??"";}
    public static void Validate(Record r,Store store)
    {
        if(r.Module=="organizations"){
            if(List(store).Any(c=>c.Id!=r.Id&&Key(c.Name)==Key(r.Name)))throw new InvalidOperationException("Организация с таким наименованием уже существует.");
            var inn=r.Get("inn").Trim();if(inn.Length>0&&List(store).Any(c=>c.Id!=r.Id&&c.Get("inn").Trim()==inn))throw new InvalidOperationException("Организация с таким ИНН уже существует.");return;
        }
        if(!IsBusiness(r))return;
        if(r.OrganizationId.Length==0&&r.Organization.Length>0){var org=List(store).FirstOrDefault(c=>Key(c.Name)==Key(r.Organization));if(org!=null)r.OrganizationId=org.Id;}
        var company=store.Find(r.OrganizationId);
        if(company?.Module!="organizations")throw new InvalidOperationException("Выберите организацию из списка или сначала создайте её карточку.");
        if(company.Status=="Архив")throw new InvalidOperationException("Организация находится в архиве. Восстановите её перед изменением рабочих данных.");
        if(store.Find(r.Id) is {} before&&before.OrganizationId.Length>0&&before.OrganizationId!=r.OrganizationId)throw new InvalidOperationException("Для существующего объекта используйте действие «Сменить организацию». Организация связанных записей меняется вместе с объектом.");
        r.Organization=company.Name;
        void Check(string id,string label){if(id.Length==0)return;var linked=store.Find(id)??throw new InvalidOperationException(label+" не найден.");if(linked.OrganizationId!=r.OrganizationId)throw new InvalidOperationException(label+" относится к другой организации.");}
        Check(r.ObjectId,"Объект КИИ");Check(r.Get("sourceId"),"Источник записи");
        foreach(var id in r.Get("processIds").Split(',',StringSplitOptions.RemoveEmptyEntries))Check(id,"Критический процесс");
        foreach(var scenario in r.Scenarios)if(scenario.AssetId.Length>0){Check(scenario.AssetId,"Актив сценария");if(store.Find(scenario.AssetId)?.ObjectId!=r.ObjectId)throw new InvalidOperationException("Актив сценария относится к другому объекту КИИ.");}
    }
    public static void Save(Store store,Record org,string action)
    {
        store.RequireAdministrator();
        org.Updated=DateTime.Now;
        var changes=new List<Record>{org};
        foreach(var r in store.All().Where(r=>IsBusiness(r)&&r.OrganizationId==org.Id&&r.Organization!=org.Name)){if(r.Module=="documents"&&r.Get("snapshotOrganization").Length==0)r.Fields["snapshotOrganization"]=r.Organization;r.Organization=org.Name;changes.Add(r);}
        var settings=new Dictionary<string,string>();if(store.Setting("defaultOrganizationId")==org.Id)settings["organization"]=org.Name;
        using(store.SystemWork())store.SaveManyAndSettings(changes,action,settings,preserveUpdated:true);
    }
    public static int MoveObject(Store store,string objectId,string targetId)
    {
        store.RequireAdministrator();
        var obj=store.Find(objectId)??throw new InvalidOperationException("Объект не найден.");var target=store.Find(targetId);
        if(obj.Module!="objects"||target?.Module!="organizations"||target.Status!="Активен")throw new InvalidOperationException("Выберите действующую организацию для объекта КИИ.");
        if(obj.OrganizationId==targetId)return 0;
        var all=store.All().Where(IsBusiness).ToList();var moved=all.Where(r=>r.Id==objectId||r.ObjectId==objectId).ToList();var ids=moved.Select(r=>r.Id).ToHashSet();
        bool more;do{more=false;foreach(var r in all.Where(r=>!ids.Contains(r.Id)&&ids.Contains(r.Get("sourceId"))).ToList()){moved.Add(r);ids.Add(r.Id);more=true;}}while(more);
        if (moved.Any(r => r.ComplianceHistory.Count > 0 || r.ComplianceArchive.Count > 0))
            throw new InvalidOperationException("История оценки и архив проверок относятся к исходной организации. Создайте объект в принимающей организации.");
        if(moved.Any(r=>r.Controls.Any(c=>c.EvidenceFiles.Count>0))||store.All("evidence").Any(e=>e.OrganizationId==obj.OrganizationId&&e.Get("systemIds").Split(',').Contains(objectId)))throw new InvalidOperationException("Перед переносом проверьте связи с подтверждающими документами исходной организации. Снимите эти связи либо создайте новый объект в принимающей организации.");
        foreach(var r in moved){if(r.Module=="documents"&&r.Get("snapshotOrganization").Length==0)r.Fields["snapshotOrganization"]=r.Organization;r.OrganizationId=targetId;r.Organization=target.Name;}
        moved.Single(r=>r.Id==objectId).Fields["processIds"]="";
        moved.Single(r=>r.Id==objectId).Updated=DateTime.Now;
        using(store.SystemWork())store.SaveManyAndSettings(moved,"Объект и связанные записи перенесены в организацию «"+target.Name+"»",new(),preserveUpdated:true);return moved.Count;
    }
    public static List<Audit> History(Store store)
    {
        var active=ActiveId(store);if(active.Length==0)return store.History();
        var records=store.All().ToDictionary(r=>r.Id);var name=Key(store.NameOf(active));
        return store.History().Where(a=>{
            if(a.Module is "system" or "catalogs")return true;
            if(a.Module=="organizations")return a.RecordId==active;
            try{using var doc=JsonDocument.Parse(a.Details);var snapshot=doc.RootElement;if(snapshot.TryGetProperty("Change",out var change))snapshot=change;if(snapshot.TryGetProperty("After",out var after))snapshot=after;
                if(snapshot.TryGetProperty("OrganizationId",out var id)&&id.GetString() is {Length:>0} value)return value==active;
                if(snapshot.TryGetProperty("Organization",out var org)&&org.GetString() is {Length:>0} text)return Key(text)==name;
            }catch(JsonException){}
            return records.GetValueOrDefault(a.RecordId)?.OrganizationId==active;
        }).ToList();
    }
}
