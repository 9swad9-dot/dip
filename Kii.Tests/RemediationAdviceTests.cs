using System.Text.Json;
using Kii.Core;

static class RemediationAdviceTests
{
    public static void Run(string root,Action<string,Action> test,Action<bool,string> check,Action<Action,string> reject)
    {
        var date=new DateTime(2026,12,7);var obj=new Record{Category="II",Fields=new(){{"regCrypto","Нет"},{"regGis","Нет"},{"regPd","Нет"},{"regAsutp","Нет"},{"regProtectionOs","Windows"}}};
        var a=new Record{Module="compliance",ObjectId=obj.Id,Fields=new(){{"regCrypto","Да"},{"regCryptoClass","КС3"},{"regPdLevel","2"},{"regGis","Нет"},{"regPd","Нет"},{"regAsutp","Нет"}}};
        Control Gap(string code,string name="Проверка")=>new(){Code=code,Name=name,State="Не реализовано"};
        test("Advice follows technical domains and keeps product roles explicit",()=>{
            foreach(var code in new[]{"ИАФ.1","УПД.2","ОПС.1","ЗНИ.1","ОЦЛ.1","АВЗ.1","АУД.1","РСБ.1","СОВ.1","МСЭ.1","АНЗ.1","ОПО.1","ОДТ.1","ДНС.1","ЗТС.1","ИНЦ.1","ЗСВ.1","ЗКО.1","ЗПИ.1","ЗБД.1","ЗМУ.1","ЗОО.1"}){
                var options=RemediationAdvice.For(a,obj,Gap(code));
                check(options.Any(x=>x.Kind=="Основная мера")&&options.Any(x=>x.Kind=="Компенсирующая мера"),"Domain covered "+code);
                check(options.All(x=>x.Proof.Length>0&&x.Reason.Contains(code)),"Trace and verification "+code);
            }
            var av=RemediationAdvice.For(a,obj,Gap("АВЗ.1"));check(av.Any(x=>x.Solution?.Id=="drweb")&&!av.Any(x=>x.Solution?.Id=="csp"),"Antivirus maps to antivirus");
            check(RemediationAdvice.For(a,obj,Gap("ОДТ.1")).All(x=>x.Solution?.Id!="cyber-backup"),"Expired backup excluded");
        });
        test("Advice never prescribes a product for a regulation-only measure or mandatory procedure",()=>{
            var procedure=Gap("АВЗ.0","Регламентация правил и процедур антивирусной защиты");procedure.Domain="Антивирусная защита (АВЗ)";
            check(RemediationAdvice.For(a,obj,procedure).All(x=>x.Solution==null&&x.Kind=="Организационная мера"),"Regulation requires documents");
            foreach(var source in new[]{"235","77","1119","547","548","553","297"}){
                var c=Gap("Особый пункт");c.Requirements.Add(new(){SourceId=source,Code="п.1",Text="Уведомление об инциденте",SourceTitle=source});
                check(RemediationAdvice.For(a,obj,c).All(x=>x.Kind=="Организационная мера"),"Mandatory procedure "+source);
            }
        });
        test("Unknown special requirements receive a conservative actionable fallback",()=>{
            var options=RemediationAdvice.For(a,obj,Gap("ДОП-1","Согласовать специальную методику"));
            check(options.Count>0&&options.All(x=>x.Solution==null)&&options[0].Steps.Contains("Согласовать специальную методику"),"No fabricated suitable product");
        });
        test("Advice matches every reference of a merged check without leaking the first domain",()=>{
            var c=Gap("АВЗ.1");c.Domain="VI. Антивирусная защита (АВЗ)";
            c.Requirements=[new(){SourceId="239",Code="АВЗ.1",SourceTitle="№239",Text="Антивирусная защита"},new(){SourceId="21",Code="ОДТ.1",SourceTitle="№21",Text="Резервирование"},new(){SourceId="custom",Code="п.1",SourceTitle="Специальное основание",Text="Проверить специальную процедуру"}];
            var options=RemediationAdvice.For(a,obj,c);check(options.Any(x=>x.Solution?.Id=="drweb")&&options.Any(x=>x.Id.StartsWith("availability:direct")),"Both references covered");
            check(options.Where(x=>x.Reason.StartsWith("Специальное")).All(x=>x.Solution==null),"No first-domain leakage");
        });
        test("Advice incorporates FSB crypto and manual or automatic object context",()=>{
            var c=Gap("КРИПТО");c.Requirements=[new(){SourceId="321",Code="п.8",Text="Применение криптографической защиты",SourceTitle="ФСБ №321"}];
            var options=RemediationAdvice.For(a,obj,c);check(options.Any(x=>x.Solution?.Id=="csp")&&options.Any(x=>x.Solution?.Id=="vipnet"),"Crypto candidates");
            check(options.All(x=>x.Conditions.Contains("КИИ — II")),"Category context");
            check(options.First().Conditions.Contains("СКЗИ — Да"),"Manual assessment settings take precedence");
            var automatic=a.Clone();automatic.Fields["regSelectionMode"]="Object";
            check(RemediationAdvice.For(automatic,obj,c).First().Conditions.Contains("СКЗИ — Нет"),"Automatic settings use object");
        });
        test("Certificate status remains unverified and expired snapshots are marked",()=>{
            check(RemediationAdvice.Solutions.All(s=>Uri.TryCreate(s.SourceUrl,UriKind.Absolute,out var url)&&url.Scheme=="https"),"Primary source links");
            var csp=RemediationAdvice.Solutions.Single(s=>s.Id=="csp");check(csp.Status(date).Contains("Подтверждены по срезу"),"Dated registry verification is explicit");
            check(csp.Status(new DateTime(2027,5,2)).Contains("истёк"),"Expired certificate");
            check(RemediationAdvice.CompensationRule.Contains("аттестацию")&&RemediationAdvice.CompensationRule.Contains("нейтрализуемые угрозы"),"Compensation conditions");
        });
        test("Strict catalog keeps compensation choices without padding recommendations with unconfirmed vendors",()=>{
            check(RemediationAdvice.Solutions.Count==38,"38 catalog entries");
            check(RemediationAdvice.Solutions.Select(s=>s.Id).Distinct().Count()==RemediationAdvice.Solutions.Count,"Unique solution IDs");
            check(RemediationAdvice.Solutions.All(s=>s.Manufacturer.Length>0&&s.Role.Length>0&&s.Certification.Length>0),"Every candidate identifies its manufacturer, role and evidence");
            foreach(var code in new[]{"ИАФ.1","УПД.2","ОПС.1","ЗНИ.1","ОЦЛ.1","ЗКУ.1","АВЗ.1","АУД.1","РСБ.1","МСЭ.1","СОВ.1","ЗИС.1","ЗКС.1","АНЗ.1","ОПО.1","УКФ.1","ОДТ.1","ДНС.1","ЗТС.1","ИНЦ.1","ЗБД.1","ЗМУ.1","ЗОО.1","ЗСВ.1","ЗКО.1","ЗИВ.1","ЗЭП.1","ЗВТ.1","ЗПИ.1"}){
                var options=RemediationAdvice.For(a,obj,Gap(code),date);
                var vendors=options.Where(o=>o.Solution!=null).Select(o=>o.Solution!.Manufacturer).Distinct().ToList();
                check(options.Where(o=>o.Solution!=null).All(o=>o.Kind=="Подтверждённые СЗИ"),"No forced vendor quota admits unconfirmed products "+code);
                check(options.Count(o=>o.Kind=="Компенсирующая мера")>=2,"Compensation alternatives "+code);
                check(options.Select(o=>o.Id).Distinct().Count()==options.Count,"Unique options "+code);
            }
        });
        test("Specialized protection does not leak unrelated products between technologies",()=>{
            foreach(var (code,expected) in new[]{("ЗСВ.1",new[]{"vgate","dallas-vi"}),("ЗКО.1",new[]{"luntry","kcs"}),("ЗЭП.1",new[]{"drweb-mail","ksmg"}),("ЗПИ.1",new[]{"garda-waf","ug-waf","dallas-waf"})}){
                var c=Gap(code,"Контроль целостности и уязвимостей");c.Domain="Несвязанный домен (АВЗ)";
                var ids=RemediationAdvice.For(a,obj,c,date).Where(o=>o.Solution!=null).Select(o=>o.Solution!.Id).ToHashSet();
                check(ids.IsSubsetOf(expected.ToHashSet()),"Code determines appropriate technology "+code);
            }
        });
        test("Every real regulatory measure preserves obligations and excludes unconfirmed products",()=>{
            var technical=ComplianceProfiles.Pack.Requirements.Where(r=>System.Text.RegularExpressions.Regex.IsMatch(r.Code,@"^[А-ЯЁ]{2,5}\.[1-9]")&&!r.Code.StartsWith("ИПО.")&&!r.Code.StartsWith("ПЛН."));
            var legacy=ReferenceCatalogs.Pack.Records.Where(r=>r.Get("namespace")=="FSTEC239"&&!r.Code.EndsWith(".0")&&!r.Code.StartsWith("ИПО.")&&!r.Code.StartsWith("ПЛН."));
            var controls=technical.Select(r=>new Control{Code=r.Code,Name=r.Name,Domain=r.Domain,State="Частично",Requirements=[new(){Id=r.Id,Code=r.Code,SourceId=r.SourceId,SourceTitle=r.SourceId,Text=r.Text}]}).Concat(legacy.Select(r=>new Control{Code=r.Code,Name=r.Name,Domain=r.Category,State="Частично"})).ToList();
            check(controls.Count>200,"Actual regulatory measures exercised");
            int technicalCount=0;foreach(var c in controls){var options=RemediationAdvice.For(a,obj,c,date);
                if(options.All(o=>o.Kind=="Организационная мера")){check(options.Count>=2,"Procedure execution alternatives "+c.Code);continue;}technicalCount++;
                check(options.Where(o=>o.Solution!=null).All(o=>o.Kind=="Подтверждённые СЗИ"&&SecuritySolutionEligibility.Check(o.Solution!,a,obj,o.Id.Split(':')[0],date).CanUseInAdvice),"Only confirmed suitable editions for "+c.Code);
                check(options.Count(o=>o.Kind=="Компенсирующая мера")>=2,"Actual compensation "+c.Code);
            }
            check(technicalCount>200,"Technical coverage cannot silently degrade to generic procedures");
            Console.WriteLine($"Catalog: {RemediationAdvice.Solutions.Count} entries; {RemediationAdvice.Solutions.Select(s=>s.Manufacturer).Distinct().Count()} manufacturers; {technicalCount} technical measures checked.");
        });
        test("Gateway and cryptoprovider alternatives have the same functional role",()=>{
            var channels=RemediationAdvice.For(a,obj,Gap("СКЗИ.1","Криптографическая защита каналов связи"),date).Where(o=>o.Solution!=null).Select(o=>o.Solution!.Id).ToHashSet();
            var signatures=RemediationAdvice.For(a,obj,Gap("СКЗИ.2","Создание электронной подписи"),date).Where(o=>o.Solution!=null).Select(o=>o.Solution!.Id).ToHashSet();
            check(channels.SetEquals(new[]{"vipnet","sterra"}),"Gateways only for channels");
            check(signatures.SetEquals(new[]{"csp","vip-csp"}),"Cryptoproviders only for signing");
        });
        test("Expired and unconfirmed certification is excluded from all advice",()=>{
            var options=RemediationAdvice.For(a,obj,Gap("ОДТ.1"),date);
            check(!options.Any(o=>o.Solution?.Id=="cyber-backup")&&options.All(o=>o.Kind is not ("Проверка сертификации" or "Проверка применимости")),"Expired and unconfirmed products are absent, including verification tabs");
            var expired=RemediationAdvice.For(a,obj,Gap("СКЗИ.1","Электронная подпись"),new DateTime(2027,5,2));
            check(!expired.Any(o=>o.Solution?.Id=="csp"),"Clock-sensitive expiry removes candidate entirely");
            var unknown=RemediationAdvice.Solutions[0] with {Evidence=CertificationEvidence.NotConfirmed};
            check(unknown.NeedsCertificateReview(date)&&unknown.Status(date).Contains("не подтверждена"),"Unconfirmed evidence cannot appear certified");
            check(RemediationAdvice.Solutions.Single(s=>s.Id=="solar-ddos").Evidence==CertificationEvidence.Service&&RemediationAdvice.Solutions.Single(s=>s.Id=="orion").Evidence==CertificationEvidence.ProjectSpecific,"Service and physical protection have explicit evidence types");
        });
        test("Selection preserves expert text, state and evidence and is idempotent after reload",()=>{
            var c=Gap("АВЗ.1");c.Evidence="Не охвачены два сервера";c.Recommendation="Ручное мероприятие";
            var chosen=RemediationAdvice.For(a,obj,c).Where(x=>x.Solution!=null).Take(1).ToList();
            check(RemediationAdvice.AddToPlan(c,chosen,date,a,obj),"Added");var loaded=JsonSerializer.Deserialize<Control>(JsonSerializer.Serialize(c))!;
            check(!RemediationAdvice.AddToPlan(loaded,chosen,date,a,obj)&&loaded.Recommendation==c.Recommendation,"No duplicate after restart");
            check(c.Recommendation.StartsWith("Ручное мероприятие")&&c.Recommendation.Contains("Источник разработчика")&&c.State=="Не реализовано"&&c.Evidence=="Не охвачены два сервера","Expert decision preserved");
            foreach(var state in new[]{"Реализовано","Не применимо","Не оценено"}){c.State=state;check(RemediationAdvice.For(a,obj,c).Count==0,"No gap "+state);reject(()=>RemediationAdvice.AddToPlan(c,chosen,date,a,obj),"No change "+state);}
        });
        test("Selected recommendations persist in tasks and reports; updates preserve ownership and closed tasks",()=>{
            var store=new Store(Path.Combine(root,"remediation-plan"));ReferenceCatalogs.Ensure(store);Organizations.Ensure(store);
            var org=Workflow.New("organizations",store);org.Name="Проверка рекомендаций";Workflow.Save(store,org);Organizations.Select(store,org.Id);
            var o=Workflow.New("objects",store);o.Name="Объект";o.Category="III";
            foreach(var key in new[]{"regPd","regAsutp","regCrypto","regAttestation","regSopkaTools"})o.Fields[key]="Нет";
            o.Fields["regGis"]="Нет";o.Fields["regRationale"]="Решение";o.Fields["regAdditionalScope"]="Проверено";Workflow.Save(store,o);
            var assessment=Workflow.New("compliance",store,o.Id);var c=assessment.Controls.First(c=>c.Code=="АВЗ.1");c.State="Частично";c.Evidence="Недостаточный охват";
            var chosen=RemediationAdvice.For(assessment,o,c).First(x=>x.Solution?.Id=="drweb");RemediationAdvice.AddToPlan(c,[chosen],date,assessment,o);Workflow.Save(store,assessment);
            check(Workflow.CreateRemediationTasks(store,assessment)==1,"One task");var task=store.All("tasks").Single(t=>t.Get("sourceId")==assessment.Id);var due=task.Due;var owner=task.Owner;
            check(task.Description.Contains("Dr.Web")&&task.Description.Contains(chosen.Solution!.SourceUrl),"Chosen plan in task");
            var report=Reports.Build(store,o,"План устранения несоответствий");
            check(report.Sections.SelectMany(s=>s.Rows).SelectMany(r=>r).Any(v=>v.Contains("Dr.Web")),"Chosen plan in report");
            task.Description+="\nРучное дополнение исполнителя";store.Save(task,"Дополнение");c.Recommendation+="\nНовое решение эксперта";Workflow.Save(store,assessment);
            check(Workflow.UpdateRemediationTasks(store,assessment)==1,"Update open task");task=store.Find(task.Id)!;
            check(task.Description.Contains("Ручное дополнение исполнителя")&&task.Description.Contains("Новое решение эксперта")&&task.Owner==owner&&task.Due==due,"Preserves task edits, owner and due date");
            check(Workflow.UpdateRemediationTasks(store,assessment)==0&&Workflow.CreateRemediationTasks(store,assessment)==0,"Idempotent updates and generation");
            task.Status="Выполнена";store.Save(task,"Закрытие");var before=JsonSerializer.Serialize(store.Find(task.Id));c.Recommendation+="\nПозднее уточнение";Workflow.Save(store,assessment);
            check(Workflow.UpdateRemediationTasks(store,assessment)==0&&before==JsonSerializer.Serialize(store.Find(task.Id)),"Closed task snapshot preserved");
            check(store.Find(assessment.Id)!.Controls.Single(x=>x.Id==c.Id).State=="Частично","Tasks never close the finding");
        });
    }
}
