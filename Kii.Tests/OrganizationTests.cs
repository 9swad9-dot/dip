using System.Text.Json;
using Kii.Core;

static class OrganizationTests
{
    public static void Run(string root,Action<string,Action> test,Action<bool,string> check,Action<Action,string> reject)
    {
        int index=0;
        (Store s,Record a,Record b) Setup(){var s=new Store(Path.Combine(root,"organizations-"+(index++)));s.Author="Тестировщик";Organizations.Ensure(s);Record Add(string name,string inn){var c=Workflow.New("organizations",s);c.Name=name;c.Fields["inn"]=inn;Workflow.Save(s,c);return c;}return(s,Add("ООО Альфа","1111111111"),Add("АО Бета","2222222222"));}
        Record Add(Store s,string org,string module,string name,string objectId=""){Organizations.Select(s,org);var r=Workflow.New(module,s,objectId);r.Name=name;Workflow.Save(s,r);return r;}
        test("Organization migration groups legacy names and inherits parent scope atomically",()=>{
            var s=new Store(Path.Combine(root,"organization-migration"));s.SetSetting("organization","ООО Альфа");var obj=new Record{Module="objects",Name="Серверная",Organization="ООО Альфа",Status="Активен"};var asset=new Record{Module="assets",Name="Сервер",ObjectId=obj.Id,Organization="Ошибочное старое имя",Status="Активен"};var other=new Record{Module="objects",Name="Серверная",Organization="АО Бета",Status="Активен"};s.SaveMany([obj,asset,other],"Legacy fixture");
            Organizations.Ensure(s);check(Organizations.List(s).Count==2,"Only two legal entities");check(s.Find(obj.Id)!.OrganizationId==s.Find(asset.Id)!.OrganizationId,"Child inherits object scope");check(s.Find(other.Id)!.OrganizationId!=s.Find(obj.Id)!.OrganizationId,"Separate company IDs");check(s.Find(asset.Id)!.ObjectId==obj.Id,"Stable references");check(Directory.GetFiles(Path.Combine(s.Root,"organization-backups"),"*.zip").Length==1,"Migration backup");var events=s.History().Count;Organizations.Ensure(s);check(s.History().Count==events,"Idempotent migration");
        });
        test("Organization selection filters data, persists, and keeps common catalogs visible",()=>{
            var(s,a,b)=Setup();var oa=Add(s,a.Id,"objects","Одинаковое имя");var ob=Add(s,b.Id,"objects","Одинаковое имя");Add(s,a.Id,"assets","Актив А",oa.Id);Add(s,b.Id,"assets","Актив Б",ob.Id);s.Save(new(){Module="catalogs",Name="Общий справочник",Status="Активен"});
            Organizations.Select(s,a.Id);check(s.Visible("objects").Single().Id==oa.Id,"A object only");check(s.Visible("assets").Single().Name=="Актив А","A asset only");check(s.Visible("catalogs").Count==1,"Shared catalog");check(Organizations.ActiveId(new Store(s.Root))==a.Id,"Selection persisted");Organizations.Select(s,"");check(s.Visible("objects").Count==2,"All companies");
        });
        test("Cross-organization object, process, task-source and scenario links are rejected",()=>{
            var(s,a,b)=Setup();var oa=Add(s,a.Id,"objects","А");var ob=Add(s,b.Id,"objects","Б");var process=Add(s,b.Id,"processes","Процесс Б");var asset=Add(s,b.Id,"assets","Актив Б",ob.Id);Organizations.Select(s,a.Id);
            var task=Workflow.New("tasks",s,oa.Id);task.Name="Задача";task.ObjectId=ob.Id;reject(()=>Workflow.Save(s,task),"Foreign object");oa.Fields["processIds"]=process.Id;reject(()=>Workflow.Save(s,oa),"Foreign process");task.ObjectId=oa.Id;task.Fields["sourceId"]=process.Id;reject(()=>Workflow.Save(s,task),"Foreign source");var model=Workflow.New("threats",s,oa.Id);model.Scenarios.Add(new(){AssetId=asset.Id});reject(()=>Workflow.Save(s,model),"Foreign scenario asset");check(s.All("tasks").Count==0,"No partial save");
        });
        test("Organization rename retains IDs, synchronizes labels and preserves document bytes",()=>{
            var(s,a,b)=Setup();var obj=Add(s,a.Id,"objects","Объект");var doc=Add(s,a.Id,"documents","Документ",obj.Id);var file=Path.Combine(s.Root,"Исходный.txt");File.WriteAllText(file,"Утверждённый снимок ООО Альфа");doc.Attachments.Add(s.AddFile(file));using(s.SystemWork())s.Save(doc);s.SetSetting("defaultOrganizationId",a.Id);a.Name="ООО Альфа Новое";Workflow.Save(s,a);
            check(s.Find(obj.Id)!.OrganizationId==a.Id&&s.Find(obj.Id)!.Organization==a.Name,"Stable ID, current label");check(s.Setting("organization")==a.Name,"Default label synchronized");var saved=s.Find(doc.Id)!;check(saved.Get("snapshotOrganization")=="ООО Альфа","Historical label retained");s.VerifyFile(saved.Attachments[0]);check(File.ReadAllText(s.ResolveFile(saved.Attachments[0])).Contains("ООО Альфа"),"Document untouched");
        });
        test("Moving an object transfers descendants and detaches former-company processes",()=>{
            var(s,a,b)=Setup();var obj=Add(s,a.Id,"objects","Переносимый объект");var other=Add(s,a.Id,"objects","Остающийся объект");var p=Add(s,a.Id,"processes","Критический процесс");obj.Fields["processIds"]=p.Id;Workflow.Save(s,obj);var asset=Add(s,a.Id,"assets","Актив",obj.Id);var assessment=Add(s,a.Id,"compliance","Оценка",obj.Id);var task=Add(s,a.Id,"tasks","Связанная задача");task.Fields["sourceId"]=assessment.Id;Workflow.Save(s,task);
            check(Organizations.MoveObject(s,obj.Id,b.Id)==4,"Object, asset, assessment and indirect task");foreach(var id in new[]{obj.Id,asset.Id,assessment.Id,task.Id})check(s.Find(id)!.OrganizationId==b.Id,"Transferred "+id);check(s.Find(other.Id)!.OrganizationId==a.Id&&s.Find(p.Id)!.OrganizationId==a.Id,"Unrelated data stays");check(s.Find(obj.Id)!.Get("processIds")=="","Former organization relationship detached");reject(()=>Organizations.MoveObject(s,obj.Id,"missing"),"Unknown target");
        });
        test("Organization deletion, duplicate names and archival protect working data",()=>{
            var(s,a,b)=Setup();Add(s,a.Id,"objects","Объект");reject(()=>s.Delete(a),"Company referenced by object");var duplicate=Workflow.New("organizations",s);duplicate.Name="  ООО   Альфа ";reject(()=>Workflow.Save(s,duplicate),"Duplicate normalized name");duplicate.Name="Другая";duplicate.Fields["inn"]=b.Get("inn");reject(()=>Workflow.Save(s,duplicate),"Duplicate tax ID");a.Status="Архив";Workflow.Save(s,a);Organizations.Select(s,a.Id);var task=Workflow.New("tasks",s);task.Name="Новая задача";reject(()=>Workflow.Save(s,task),"Archived company");check(s.Visible("objects").Count==1,"History still viewable");
        });
        test("Reports and CSV distinguish same-named objects in separate organizations",()=>{
            var(s,a,b)=Setup();var oa=Add(s,a.Id,"objects","Общее имя");var ob=Add(s,b.Id,"objects","Общее имя");Organizations.Select(s,a.Id);var report=Reports.Build(s,null,"Перечень объектов КИИ");var rows=report.Sections.Single(x=>x.Heading=="Перечень объектов").Rows;check(rows.Count==2&&rows[1][0]==a.Name,"A-only report");reject(()=>Reports.Build(s,ob,"Сведения об объекте КИИ"),"Foreign report object");
            var path=Path.Combine(s.Root,"import.csv");Transfer.WriteCsv(path,[new[]{"Наименование","Организация","Объект КИИ"},new[]{"Новая задача",a.Name,"Общее имя"}]);var imported=Transfer.ReadCsv(path,"tasks",s);check(imported.Single().ObjectId==oa.Id&&imported[0].OrganizationId==a.Id,"Name resolves within organization");Transfer.WriteCsv(path,[new[]{"Наименование","Организация","Объект КИИ"},new[]{"Чужая задача",b.Name,"Общее имя"}]);reject(()=>Transfer.ReadCsv(path,"tasks",s),"Foreign scope import");Organizations.Select(s,"");check(Transfer.ReadCsv(path,"tasks",s).Single().ObjectId==ob.Id,"All-company import resolves B");check(Reports.Build(s,null,"Перечень объектов КИИ").Sections.Single(x=>x.Heading=="Перечень объектов").Rows.Count==3,"Combined report");
        });
        test("Organization audit excludes events from other organizations",()=>{
            var(s,a,b)=Setup();var oa=Add(s,a.Id,"objects","Событие А");var ob=Add(s,b.Id,"objects","Событие Б");Organizations.Select(s,a.Id);var history=Organizations.History(s);check(history.Any(e=>e.RecordId==oa.Id)&&history.All(e=>e.RecordId!=ob.Id),"Tenant audit scope");
        });
        test("Organization migration and rename preserve process chronology",()=>{
            var s=new Store(Path.Combine(root,"organization-timestamps"));s.SetSetting("organization","АО Хронология");var obj=new Record{Module="objects",Name="Объект",Organization="АО Хронология",Status="Активен"};var old=new Record{Module="compliance",Name="Ранняя оценка",ObjectId=obj.Id,Organization=obj.Organization,Updated=new DateTime(2020,1,1)};var recent=new Record{Module="compliance",Name="Поздняя оценка",ObjectId=obj.Id,Organization=obj.Organization,Updated=new DateTime(2021,1,1)};s.SaveManyAndSettings([obj,old,recent],"Fixture",new(),preserveUpdated:true);
            Organizations.Ensure(s);check(Reports.Latest(s,"compliance",obj.Id).Id==recent.Id,"Migration does not reorder assessments");check(s.Find(old.Id)!.Updated==new DateTime(2020,1,1),"Original timestamp retained");var org=Organizations.List(s).Single();org.Name="АО Новое имя";Workflow.Save(s,org);check(Reports.Latest(s,"compliance",obj.Id).Id==recent.Id&&s.Find(old.Id)!.Updated==new DateTime(2020,1,1),"Rename preserves chronology");
        });
        test("All business registries and all six DOCX report types isolate same-named objects",()=>{
            var(s,a,b)=Setup();
            Record Graph(Record company,string marker){
                var obj=Add(s,company.Id,"objects","Одинаковое название объекта");
                var asset=Add(s,company.Id,"assets",marker+" asset",obj.Id);
                var process=Add(s,company.Id,"processes",marker+" process");obj.Fields["processIds"]=process.Id;Workflow.Save(s,obj);
                var cat=CategoryTestData.New(s,obj.Id);cat.Name=marker+" category";cat.Fields["chair"]=marker+" chair";Workflow.Save(s,cat);
                var model=Workflow.New("threats",s,obj.Id);model.Name=marker+" model";model.Scenarios.Add(new(){AssetId=asset.Id,Asset=asset.Name,Threat=marker+" threat",Rationale=marker+" rationale"});Workflow.Save(s,model);
                var assessment=Workflow.New("compliance",s,obj.Id,automaticCompliance:false);assessment.Name=marker+" assessment";assessment.Controls.Add(new(){Code="LOCAL.1",Domain="Local",Name=marker+" control",State="Не реализовано",Evidence=marker+" evidence"});Workflow.Save(s,assessment);
                var task=Workflow.New("tasks",s,obj.Id);task.Name=marker+" task";task.Fields["sourceId"]=assessment.Id;Workflow.Save(s,task);
                Add(s,company.Id,"documents",marker+" document",obj.Id);return obj;
            }
            var oa=Graph(a,"A_ONLY");var ob=Graph(b,"B_ONLY");
            foreach(var pair in new[]{(Company:a,Object:oa,Own:"A_ONLY",Foreign:"B_ONLY"),(Company:b,Object:ob,Own:"B_ONLY",Foreign:"A_ONLY")}){
                Organizations.Select(s,pair.Company.Id);
                foreach(var module in new[]{"objects","assets","processes","categories","threats","compliance","tasks","documents"})check(s.Visible(module).All(r=>r.OrganizationId==pair.Company.Id),"Registry isolated: "+module);
                foreach(var type in Reports.Types){
                    var report=Reports.Build(s,type=="Перечень объектов КИИ"?null:pair.Object,type);
                    var text=string.Join("\n",report.Sections.SelectMany(section=>section.Rows).SelectMany(row=>row));
                    check(!text.Contains(pair.Foreign),"Foreign data absent: "+type);check(text.Contains(pair.Company.Name),"Correct company: "+type);
                    var path=Path.Combine(s.Root,pair.Company.Id+"-"+Array.IndexOf(Reports.Types,type)+".docx");Reports.Docx(path,report);
                    using var zip=System.IO.Compression.ZipFile.OpenRead(path);using var reader=new StreamReader(zip.GetEntry("word/document.xml")!.Open());var xml=System.Xml.Linq.XDocument.Parse(reader.ReadToEnd());check(!xml.Root!.Value.Contains(pair.Foreign),"DOCX isolated: "+type);
                }
                reject(()=>Reports.Build(s,pair.Object.Id==oa.Id?ob:oa,"Модель угроз"),"Foreign object report blocked");
            }
            Organizations.Select(s,"");check(s.Visible("objects").Count==2,"Combined view");var combined=Reports.Build(s,null,"Перечень объектов КИИ");var list=combined.Sections.Single(x=>x.Heading=="Перечень объектов").Rows;check(list.Count==3&&list.Skip(1).Select(row=>row[0]).ToHashSet().SetEquals(new[]{a.Name,b.Name}),"Explicit company per combined row");
        });
        test("Reports ignore historical foreign-company rows with inconsistent object references",()=>{
            var(s,a,b)=Setup();var oa=Add(s,a.Id,"objects","Объект А");var ob=Add(s,b.Id,"objects","Объект Б");var assessment=Add(s,a.Id,"compliance","Оценка А",oa.Id);
            var badAssessment=new Record{Module="compliance",Name="FOREIGN_INJECTED assessment",OrganizationId=b.Id,Organization=b.Name,ObjectId=oa.Id};
            var badAsset=new Record{Module="assets",Name="FOREIGN_INJECTED asset",OrganizationId=b.Id,Organization=b.Name,ObjectId=oa.Id};
            var badTask=new Record{Module="tasks",Name="FOREIGN_INJECTED task",OrganizationId=b.Id,Organization=b.Name,ObjectId=ob.Id,Fields=new(){["sourceId"]=assessment.Id}};
            s.SaveMany([badAssessment,badAsset,badTask],"Inconsistent historical fixture");Organizations.Select(s,a.Id);
            check(Reports.Latest(s,"compliance",oa.Id).Id==assessment.Id,"Foreign newer assessment excluded");
            foreach(var type in new[]{"Сведения об объекте КИИ","Оценка соответствия","План устранения несоответствий"})check(!string.Join("\n",Reports.Build(s,oa,type).Sections.SelectMany(section=>section.Rows).SelectMany(row=>row)).Contains("FOREIGN_INJECTED"),"Foreign historical row absent: "+type);
        });
    }
}
