using Kii.Core;

static class ReferenceTests
{
    public static void Run(string root,Action<string,Action> test,Action<bool,string> check,Action<Action,string> reject)
    {
        var pack=ReferenceCatalogs.Pack;
        test("Normative pack counts, editions, hashes and reference closure",()=>{
            ReferenceCatalogs.ValidatePack(pack);
            foreach(var (type,count) in new[]{("Мера защиты",152),("Показатель",30),("Угроза УБИ",248),("Компонент",104),("Последствие",52),("Объект воздействия",12),("Способ реализации",214),("Нарушитель",4),("Мера БДУ",507),("Угроза",11)})check(pack.Records.Count(r=>r.Type==type)==count,type);
            check(pack.Records.Where(r=>r.Type=="Мера защиты").Select(r=>r.Category).Distinct().Count()==17,"17 domains");
            check(pack.Records.Where(r=>r.Type=="Показатель").All(r=>r.Edition=="07.11.2025"&&r.Get("notes").Length>0),"PP127 edition and notes");
            check(pack.Sources.All(s=>s.Sha256.Length==64&&s.Bytes>0&&s.DownloadUrl.StartsWith("https://")),"Source provenance");
            check(pack.Records.Where(r=>r.Get("namespace")=="BDU2").All(r=>r.Get("sourceNature")=="OfficialExport"&&r.Get("downloadUrl").StartsWith("https://bdu.fstec.ru/")),"Only direct official sources");
            check(pack.Records.Where(r=>r.Get("namespace")=="BDU2").Sum(r=>r.Links.Count)==14047,"Full official directed graph");
            check(pack.Sources.Count(s=>s.Method=="POST"&&s.RequestBody.Length>0)==52,"Public API source requests preserved");
            check(pack.Records.Count(r=>r.Get("namespace")=="FZ187")==15,"All law articles");
            check(pack.Records.Count(r=>r.Get("namespace")=="LAW239")==10,"239 lifecycle and adaptation text");
            check(pack.Records.Any(r=>r.Code=="УБИ.001")&&pack.Records.Any(r=>r.Code=="УБИ.1"),"Separate UBI namespaces");
        });
        test("PP127 inclusive boundaries, decimal comma and inverse duration",()=>{
            Question Q(string code)=>ReferenceCatalogs.QuestionFrom(pack.Records.Single(r=>r.Get("namespace")=="PP127"&&r.Code==code));
            var q=Q("127.1");
            foreach(var (value,expected) in new[]{("0","Без категории"),("1","III"),("50","III"),("50,01","II"),("500","II"),("501","I")}){q.Value=value;check(CategoryCalculator.Suggest(q)==expected,value);}
            q=Q("127.9");foreach(var (value,expected) in new[]{("0,0003","Без категории"),("0,00031","III"),("0,0006","III"),("0,00061","II"),("0,001","II"),("0,00101","I")}){q.Value=value;check(CategoryCalculator.Suggest(q)==expected,value);}
            q=Q("127.5.а");foreach(var (value,expected) in new[]{("25","Без категории"),("24","III"),("12","II"),("6","I")}){q.Value=value;check(CategoryCalculator.Suggest(q)==expected,value);}
            q.Value="неизвестно";check(CategoryCalculator.Suggest(q)==null,"Unknown is not zero");q.Value="-1";check(CategoryCalculator.Suggest(q)==null,"Negative rejected");
            var qualitative=pack.Records.First(r=>r.Type=="Показатель"&&r.Get("numeric")=="no");check(CategoryCalculator.Suggest(ReferenceCatalogs.QuestionFrom(qualitative))==null,"No guessed qualitative calculation");
        });
        test("Migration backs up and archives only unchanged examples; idempotent",()=>{
            var s=new Store(Path.Combine(root,"migration"));var examples=LegacyExamples.Catalogs();s.SaveMany(examples,"Legacy fixture");
            var customized=examples[1];customized.Description+=" Локальное изменение";s.Save(customized);
            var obj=new Record{Module="objects",Name="Существующий объект",Organization="Организация",Status="Активен"};s.Save(obj);
            var process=new Record{Module="categories",Name="Старый процесс",ObjectId=obj.Id,Questions=[new(){Indicator="Старое значение",Answer="III"}]};s.Save(process);
            ReferenceCatalogs.Ensure(s);
            check(s.Find(examples[0].Id)!.Status=="Архив","Archive exact template");check(s.Find(customized.Id)!.Status=="Активен"&&s.Find(customized.Id)!.Description==customized.Description,"Keep customized data");
            check(s.Find(process.Id)!.Questions[0].Indicator=="Старое значение"&&s.Find(obj.Id)!.Name==obj.Name,"Keep user snapshots");reject(()=>Workflow.ValidateCompletion(process),"No silent conversion of old process");
            check(Directory.GetFiles(Path.Combine(s.Root,"reference-backups"),"*.zip").Length==1,"Migration backup");var count=s.History().Count;ReferenceCatalogs.Ensure(s);check(s.History().Count==count,"Idempotent migration");
        });
        test("239 baseline category flags, preservation and removed-control protection",()=>{
            var s=new Store(Path.Combine(root,"baseline"));ReferenceCatalogs.Ensure(s);s.Author="Эксперт";s.SetSetting("organization","Организация");
            check(ReferenceCatalogs.Baseline(s,"III").Count==90&&ReferenceCatalogs.Baseline(s,"II").Count==108&&ReferenceCatalogs.Baseline(s,"I").Count==117,"Exact applicability flags");reject(()=>ReferenceCatalogs.Baseline(s,"Без категории"),"No automatic baseline for non-significant object");
            var obj=Workflow.New("objects",s);obj.Name="Объект";obj.Category="III";Workflow.Save(s,obj);var a=Workflow.New("compliance",s,obj.Id,automaticCompliance:false);
            a.Controls[0].Evidence="Акт проверки";var code=a.Controls[0].Code;Workflow.ApplyBaseline(s,a,"II");check(a.Controls.Single(c=>c.Code==code).Evidence=="Акт проверки","Preserve result");
            a.Controls.ForEach(c=>{c.State="Реализовано";c.Evidence="Подтверждение";});a.Controls.RemoveAt(0);reject(()=>Workflow.Save(s,a,complete:true),"Removed baseline control");
            Workflow.ApplyBaseline(s,a,"II");a.Controls.ForEach(c=>{c.State="Реализовано";c.Evidence="Подтверждение";});reject(()=>Workflow.Save(s,a,complete:true),"Object category mismatch");
            var q=CategoryTestData.New(s,obj.Id).Questions[0];check(q.SourceSha256.Length==64&&q.SourceUrl.StartsWith("https://"),"Immutable source snapshot");
        });
        test("Official BDU migration preserves IDs and historical process snapshots",()=>{
            var s=new Store(Path.Combine(root,"official-migration"));
            var canonical=pack.Records.First(r=>r.Get("namespace")=="BDU2"&&r.Code=="СП.1.1");var previous=canonical.Clone();previous.Fields["sourceNature"]="BDUPublicCopy";previous.Fields["packVersion"]="2026.12.03";previous.Name="Снимок публичной копии";s.Save(previous);
            var historic=new Record{Module="threats",Name="Историческая модель",Scenarios=[new(){ThreatCode="УБИ.2",CatalogVersion="2026.12.03",Provenance="Публичная копия"}]};historic.Fields["referencePackVersion"]="2026.12.03";s.Save(historic);var before=System.Text.Json.JsonSerializer.Serialize(s.Find(historic.Id));
            ReferenceCatalogs.Ensure(s);check(s.Find(canonical.Id)!.Name==canonical.Name&&s.Find(canonical.Id)!.Get("sourceNature")=="OfficialExport","Same ID receives official data");check(before==System.Text.Json.JsonSerializer.Serialize(s.Find(historic.Id)),"Historical snapshot unchanged");reject(()=>Workflow.ValidateCompletion(historic),"Historical copy cannot be declared official");check(s.All("catalogs").Count(r=>r.Get("namespace")=="BDU2"&&r.Status=="Активен")==904,"All official records installed");
        });
        test("Official scenario graph filters component, consequence and exact potential",()=>{
            var s=new Store(Path.Combine(root,"official-graph"));ReferenceCatalogs.Ensure(s);s.SetSetting("organization","Организация");s.Author="Эксперт";var obj=Workflow.New("objects",s);obj.Name="Объект";Workflow.Save(s,obj);
            var asset=Workflow.New("assets",s,obj.Id);asset.Name="Сервер";asset.Fields["bduObjectCode"]="О.2";asset.Fields["bduComponentCodes"]="К.1.2.1";asset.Fields["bduMethodCodes"]="СП.1.1";Workflow.Save(s,asset);
            var model=Workflow.New("threats",s,obj.Id);model.Fields["adversaryCodes"]="В.1";model.Fields["consequenceCodes"]="Н.2";model.Fields["threatCodes"]="УБИ.2";check(Workflow.GenerateScenarios(s,model)==1,"One explicit official path");check(model.Scenarios[0].CatalogSha256.Length==64&&model.Scenarios[0].Provenance.Contains("Официальные"),"Source snapshot frozen");
            var unrelated=model.Clone();unrelated.Scenarios.Clear();unrelated.Fields["consequenceCodes"]="Н.1";check(Workflow.GenerateScenarios(s,unrelated)==0,"No unrelated consequence inferred");unrelated.Fields["consequenceCodes"]="Н.2";unrelated.Fields["adversaryCodes"]="В.4";check(Workflow.GenerateScenarios(s,unrelated)==0,"No invented potential edge");
            var method=pack.Records.Single(r=>r.Get("namespace")=="BDU2"&&r.Code=="СП.1.1");var unlinked=pack.Records.First(r=>r.Type=="Компонент"&&r.Get("isGroup")!="yes"&&!method.Links.Any(l=>l.TargetId==r.Id)&&r.Links.Any(l=>pack.Records.Any(t=>t.Id==l.TargetId&&t.Type=="Объект воздействия")));var target=pack.Records.First(r=>unlinked.Links.Any(l=>l.TargetId==r.Id)&&r.Type=="Объект воздействия");asset.Fields["bduComponentCodes"]=unlinked.Code;asset.Fields["bduObjectCode"]=target.Code;Workflow.Save(s,asset);unrelated.Fields["adversaryCodes"]="В.1";check(Workflow.GenerateScenarios(s,unrelated)==0,"No unlinked method-component path");
        });
    }
}
