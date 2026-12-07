using System.Text.Json;
using Kii.Core;

static class WorkspaceNavigationTests
{
    public static void Run(string root,Action<string,Action> test,Action<bool,string> check,Action<Action,string> reject)
    {
        test("Removed regulator registry cannot be created or saved through workflows",()=>{
            var store=new Store(Path.Combine(root,"retired-registry"));Organizations.Ensure(store);
            check(!Modules.Available("requests")&&!Modules.All.Any(m=>m.Title=="Запросы регулятора"),"Registry removed");
            reject(()=>Workflow.New("requests",store),"No request creation");
            reject(()=>Workflow.Save(store,new Record{Module="requests",Name="Старый запрос",Status="Новый"}),"No request workflow");
        });
        test("Historical requests stay out of registries while backups and organization boundaries remain intact",()=>{
            var store=new Store(Path.Combine(root,"retired-history"));Organizations.Ensure(store);
            var org=Workflow.New("organizations",store);org.Name="Исторические сведения";Workflow.Save(store,org);Organizations.Select(store,org.Id);
            var legacy=new Record{Module="requests",Name="Исторический запрос",Status="Новый",OrganizationId=org.Id,Organization=org.Name};
            var input=Path.Combine(root,"legacy-request.txt");File.WriteAllText(input,"Сохранённое вложение");legacy.Attachments.Add(store.AddFile(input));store.Save(legacy);
            var snapshot=JsonSerializer.Serialize(store.Find(legacy.Id));
            check(store.Visible().All(r=>r.Id!=legacy.Id)&&store.Visible("requests").Count==0,"Hidden from all registries");
            var archive=Path.Combine(root,"retired-history.zip");Transfer.Backup(store,archive);Transfer.Restore(store,archive);
            check(JsonSerializer.Serialize(store.Find(legacy.Id))==snapshot,"Historical payload retained");store.VerifyFile(store.Find(legacy.Id)!.Attachments.Single());
            store.EnableAccounts("admin-retired","Администратор","Длинный пароль 2026!");
            var other=Workflow.New("organizations",store);other.Name="Другая организация";Workflow.Save(store,other);
            store.SaveUser(null,"viewer-retired","Наблюдатель",Roles.Viewer,[other.Id],"Другой пароль 2026!",true);store.SignOut();store.SignIn("viewer-retired","Другой пароль 2026!");
            check(store.Find(legacy.Id)==null&&!store.All().Any(r=>r.Id==legacy.Id),"Historical data keeps organization access control");
        });
    }
}
