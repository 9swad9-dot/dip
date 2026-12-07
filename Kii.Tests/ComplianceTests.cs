using System.IO.Compression;
using System.Text.Json;
using System.Xml.Linq;
using Kii.Core;

static class ComplianceTests
{
    public static void Run(string root,Action<string,Action> test,Action<bool,string> check,Action<Action,string> reject)
    {
        Store S(string name){var s=new Store(Path.Combine(root,name));ReferenceCatalogs.Ensure(s);s.Author="Специалист проверки";var org=Workflow.New("organizations",s);org.Name="Организация проверки "+name;Workflow.Save(s,org);Organizations.Select(s,org.Id);return s;}
        Record Obj(Store s,string cat="III"){var o=Workflow.New("objects",s);o.Name="Объект единой оценки";o.Category=cat;Workflow.Save(s,o);return o;}
        Record A(Store s,Record o){var a=Workflow.New("compliance",s,o.Id,automaticCompliance:false);foreach(var key in new[]{"regPd","regAsutp","regCrypto","regAttestation","regSopkaTools"})a.Fields[key]="Нет";a.Fields["regGis"]="Нет";a.Fields["regRationale"]="Утверждённое решение о применимости и классификации №12";a.Fields["regAdditionalScope"]="Дополнительных отраслевых требований по результатам проверки не установлено";return a;}
        void Evaluated(Record a){a.Controls.ForEach(c=>{c.State="Реализовано";c.Evidence="Протокол проверки всех связанных оснований №10";});}
        test("Unified pack contains complete independent sources, current dates and strengthening",()=>{
            var p=ComplianceProfiles.Pack;
            check(p.Requirements.Count>=730,"Full checklists");check(p.Requirements.Select(r=>r.Id).Distinct().Count()==p.Requirements.Count,"Namespaced identity");
            check(p.Sources.All(s=>s.Sha256.Length==64&&s.Bytes>0),"Hashes and preserved sources");
            check(p.Requirements.Count(r=>r.SourceId=="21"&&!r.Code.StartsWith("п."))==109,"109 PD measures");
            check(p.Requirements.Count(r=>r.SourceId=="method-2026"&&!r.Code.StartsWith("3."))==96,"96 modern measures");
            check(p.Requirements.Any(r=>r.SourceId=="117"&&r.Code=="п.62"),"Final base-measures paragraph retained");
            check(p.Requirements.Single(r=>r.SourceId=="117"&&r.Code=="п.32").Text.Contains("оператором")&&!p.Requirements.Single(r=>r.SourceId=="117"&&r.Code=="п.32").Text.Contains("подрядной организацией"),"Future March 2027 paragraph excluded");
            check(p.Requirements.Any(r=>r.SourceId=="method-2026"&&r.Strengthening.Values.Any(v=>v.Length>0)),"Strengthening flags retained");
            check(p.Requirements.Single(r=>r.SourceId=="21"&&r.Code=="ОПС.3").Canonical=="239:УКФ.3","Allowed software must not merge with temporary files merely by code");
            check(p.Requirements.Single(r=>r.SourceId=="method-2026"&&r.Code=="УПД.3").Canonical=="239:УПД.1","Modern account management mapped by operation");
        });
        test("KII plus PD merges overlap by wording and preserves all obligations, not equal codes",()=>{
            var s=S("unified-overlap");var o=Obj(s);var a=A(s,o);a.Fields["regPd"]="Да";a.Fields["regPdLevel"]="1";ComplianceProfiles.Apply(s,a);
            var auth=a.Controls.Single(c=>c.RequirementKey=="239:ИАФ.1");check(auth.Requirements.Any(r=>r.SourceId=="239")&&auth.Requirements.Any(r=>r.SourceId=="21"&&r.Code=="ИАФ.1"),"One auth check, two references");
            check(a.Controls.Any(c=>c.Requirements.Any(r=>r.SourceId=="21"&&r.Code=="ИАФ.5")&&c.RequirementKey!="239:ИАФ.5"),"Same code, different meaning remains distinct");
            check(a.Controls.Single(c=>c.RequirementKey=="239:ЗИС.19").Requirements.Any(r=>r.SourceId=="21"&&r.Code=="ЗИС.3"),"Channel protection mapped to correct operation");
            var expected=ComplianceProfiles.Build(s,o,a).SelectMany(c=>c.Requirements).Select(r=>r.Id).Order().ToArray();check(expected.SequenceEqual(a.Controls.SelectMany(c=>c.Requirements).Select(r=>r.Id).Order()),"Every obligation retained exactly once");
            check(a.Controls.Count<a.Controls.Sum(c=>c.Requirements.Count),"Shared verification removes duplicates");
        });
        test("GIS redirects PD measures and uses 117, PP1119, modern baseline and FSB321",()=>{
            var s=S("unified-gis");var o=Obj(s,"Без категории");o.Fields["isKii"]="Нет";Workflow.Save(s,o);var a=A(s,o);a.Fields["regGis"]="ГИС";a.Fields["regGisClass"]="2";a.Fields["regPd"]="Да";a.Fields["regPdLevel"]="3";a.Fields["regCrypto"]="Да";a.Fields["regAttestation"]="Да";ComplianceProfiles.Apply(s,a);
            var ids=a.Controls.SelectMany(c=>c.Requirements).Select(r=>r.SourceId).ToHashSet();
            check(new[]{"117","method-2026","1119","321","378-annex","77","297","547","548"}.All(ids.Contains),"Conditional regulations");check(!ids.Contains("239")&&!ids.Contains("21")&&!ids.Contains("31-current"),"No invalid significant/PD/ASU baseline");
            check(!a.Controls.SelectMany(c=>c.Requirements).Any(r=>r.SourceId=="1119"&&r.Code=="п.16"),"Level 1 obligations not required for level 3");
            Evaluated(a);Workflow.Save(s,a,complete:true);check(s.Find(a.Id)!.Status=="Завершено","Can complete non-KII GIS assessment");
        });
        test("ASU scope replaces 31 by 239 for significant objects and respects class",()=>{
            var s=S("unified-asu");var o=Obj(s,"Без категории");var a=A(s,o);a.Fields["regAsutp"]="Да";a.Fields["regAsutpClass"]="3";ComplianceProfiles.Apply(s,a);
            check(a.Controls.Any(c=>c.Requirements.Any(r=>r.SourceId=="31-current")),"ASU baseline");var count=a.Controls.Count;
            a.Fields["regAsutpClass"]="1";ComplianceProfiles.Apply(s,a);check(a.Controls.Count>count,"Stricter class adds controls");
            o.Category="III";Workflow.Save(s,o);ComplianceProfiles.Apply(s,a);check(!a.Controls.Any(c=>c.Requirements.Any(r=>r.SourceId=="31-current")),"No double ASU/KII baseline");
            a.Fields["regAdditionalRequirements"]=JsonSerializer.Serialize(new[]{"method-2026:ЗКС.4"});ComplianceProfiles.Apply(s,a);
            check(a.Controls.SelectMany(c=>c.Requirements).Single(r=>r.Id=="method-2026:ЗКС.4").Text.StartsWith("Дополнительная мера выбрана экспертом"),"Additional method measure must not invent a GIS class");
            a.Fields["regAdditionalRequirements"]="[\"unknown:clause\"]";reject(()=>ComplianceProfiles.Apply(s,a),"Unknown additional clause rejected");
        });
        test("Private recipient of GIS information does not inherit government operator duties",()=>{
            var s=S("unified-recipient");var o=Obj(s,"Без категории");o.Fields["isKii"]="Нет";Workflow.Save(s,o);var a=A(s,o);a.Fields["regGis"]="Получатель ограниченной информации из ГИС";a.Fields["regGisClass"]="3";a.Fields["regCrypto"]="Да";ComplianceProfiles.Apply(s,a);
            var ids=a.Controls.SelectMany(c=>c.Requirements).Select(r=>r.SourceId).ToHashSet();check(ids.Contains("117")&&!new[]{"321","297","547","548"}.Any(ids.Contains),"No unwarranted state agency duties");
        });
        test("Refresh keeps IDs, evidence, unchanged results and task identity; added scope resets result",()=>{
            var s=S("unified-refresh");var o=Obj(s);var a=A(s,o);ComplianceProfiles.Apply(s,a);Evaluated(a);var c=a.Controls.Single(c=>c.RequirementKey=="239:ИАФ.1");c.State="Частично";c.Recommendation="Исправить";var id=c.Id;
            Workflow.Save(s,a);check(Workflow.CreateRemediationTasks(s,a)==1,"One task");ComplianceProfiles.Apply(s,a);check(a.Controls.Single(c=>c.Id==id).State=="Частично","Unchanged result");check(Workflow.CreateRemediationTasks(s,a)==0,"No duplicate task after refresh");
            a.Fields["regPd"]="Да";a.Fields["regPdLevel"]="4";ComplianceProfiles.Apply(s,a);var updated=a.Controls.Single(c=>c.RequirementKey=="239:ИАФ.1");check(updated.Id==id&&updated.Evidence.Length>0&&updated.State=="Не оценено","Added obligation demands recheck while preserving evidence and task ID");
        });
        test("Unknown applicability, altered text, removed clause and changed category cannot be signed",()=>{
            var s=S("unified-integrity");var o=Obj(s);var a=A(s,o);a.Fields.Remove("regPd");reject(()=>ComplianceProfiles.Apply(s,a),"Unknown status");a.Fields["regPd"]="Нет";ComplianceProfiles.Apply(s,a);Evaluated(a);
            var copy=a.Clone();copy.Controls[0].Requirements[0].Text="Заменённый текст";reject(()=>Workflow.Save(s,copy,complete:true),"Tamper");copy=a.Clone();copy.Controls.RemoveAt(0);reject(()=>Workflow.Save(s,copy,complete:true),"Missing requirement");
            copy=a.Clone();copy.Controls[0].Code="Изменённый код";reject(()=>Workflow.Save(s,copy,complete:true),"Altered printed code");
            copy=a.Clone();copy.Controls[1].Id=copy.Controls[0].Id;reject(()=>Workflow.Save(s,copy,complete:true),"Duplicate task-linked verification identity");
            reject(()=>Workflow.CreateRemediationTasks(s,copy),"Duplicate verification identity cannot create an ambiguous plan");
            o.Category="I";Workflow.Save(s,o);reject(()=>Workflow.Save(s,a,complete:true),"Stale object category");
        });
        test("Manual group keeps all clauses and invalidates previous result",()=>{
            var s=S("unified-manual");var o=Obj(s);var a=A(s,o);ComplianceProfiles.Apply(s,a);Evaluated(a);var before=a.Controls.Sum(c=>c.Requirements.Count);var count=a.Controls.Count;
            ComplianceProfiles.Merge(s,a,a.Controls[0],a.Controls[1],"Совместная проверка двумя тестами с сохранением обоих оснований");
            check(a.Controls.Count==count-1&&a.Controls.Sum(c=>c.Requirements.Count)==before,"No obligation lost");check(a.Controls.Any(c=>c.Requirements.Count==2&&c.State=="Не оценено"),"Recheck merged operation");ComplianceProfiles.Validate(s,a);
        });
        test("Changed category, GIS class, PD level or ASU class requires reassessment of affected clauses",()=>{
            var s=S("unified-changed-levels");var o=Obj(s);
            void LevelChange(string gis,string beforeClass,string afterClass,string beforePd,string afterPd,string beforeAsu,string afterAsu,string source){
                o.Category="Без категории";o.Fields["isKii"]="Нет";Workflow.Save(s,o);var a=A(s,o);a.Fields["regGis"]=gis;a.Fields["regGisClass"]=beforeClass;a.Fields["regPd"]="Да";a.Fields["regPdLevel"]=beforePd;a.Fields["regCrypto"]="Да";a.Fields["regAttestation"]="Да";a.Fields["regAsutp"]=beforeAsu.Length>0?"Да":"Нет";a.Fields["regAsutpClass"]=beforeAsu;ComplianceProfiles.Apply(s,a);Evaluated(a);
                var previous=a.Controls.Where(c=>c.Requirements.Any(r=>r.SourceId==source)).ToDictionary(c=>c.RequirementKey,c=>c.Id);
                a.Fields["regGisClass"]=afterClass;a.Fields["regPdLevel"]=afterPd;a.Fields["regAsutpClass"]=afterAsu;ComplianceProfiles.Apply(s,a);
                var shared=a.Controls.Where(c=>previous.ContainsKey(c.RequirementKey)&&c.Requirements.Any(r=>r.SourceId==source)).ToList();check(shared.Count>0&&shared.All(c=>c.State=="Не оценено"&&c.Id==previous[c.RequirementKey]&&c.Evidence.Length>0),"Changed applicability resets result, preserves identity and evidence: "+source);
                reject(()=>Workflow.Save(s,a,complete:true),"Recheck required: "+source);
            }
            LevelChange("ГИС","3","2","4","4","","","117");
            LevelChange("Нет","","","4","3","","","21");
            LevelChange("Нет","","","4","3","","","378-annex");
            LevelChange("Нет","","","4","4","3","2","31-current");
            o.Category="III";o.Fields["isKii"]="Да";Workflow.Save(s,o);var kii=A(s,o);ComplianceProfiles.Apply(s,kii);Evaluated(kii);o.Category="II";Workflow.Save(s,o);ComplianceProfiles.Apply(s,kii);check(kii.Controls.Where(c=>c.Requirements.Any(r=>r.SourceId=="239")).All(c=>c.State=="Не оценено"),"KII category changed");
            var legacy=Workflow.New("compliance",s,o.Id,automaticCompliance:false);Evaluated(legacy);o.Category="I";Workflow.Save(s,o);Workflow.ApplyBaseline(s,legacy,"I");check(legacy.Controls.All(c=>c.State=="Не оценено"),"Legacy 239 category change cannot retain approvals");
        });
        test("Unified reports and backups preserve coverage; organization boundary cannot be crossed",()=>{
            var s=S("unified-reports");var o=Obj(s);o.Fields["address"]="Площадка объекта";o.Fields["purpose"]="Управление технологическим процессом";Workflow.Save(s,o);
            var own=s.Find(o.OrganizationId)!;own.Fields["headName"]="Богдан Колодезный";own.Fields["headPosition"]="Генеральный директор";Workflow.Save(s,own);
            var a=A(s,o);a.Fields["regPd"]="Да";a.Fields["regPdLevel"]="4";
            foreach(var pair in new Dictionary<string,string>{{"docNumber","ОС-12"},{"docDate","2026-12-03"},{"basis","Приказ о проведении проверки №12"},{"scope","Все компоненты объекта и обработка ПДн"},{"method","Изучение документов, осмотр, контрольные испытания"},{"adaptationRationale","Выбран базовый набор по категории и уровню; дополнительные условия проверяются по каждому основанию"},{"reviewers","Александр Губанов"},{"conclusion","Проверены все связанные нормативные основания согласно протоколу №10"}})a.Fields[pair.Key]=pair.Value;
            ComplianceProfiles.Apply(s,a);Evaluated(a);Workflow.Save(s,a,complete:true);
            var report=Reports.Build(s,o,"Оценка соответствия",true);var rows=report.Sections.Single(x=>x.Heading=="Матрица покрытия нормативных требований").Rows;
            check(rows.Count-1==a.Controls.Sum(c=>c.Requirements.Count),"All sources in report matrix");check(report.Introduction.Any(x=>x.Contains("Кзи")),"No misleading regulatory metric");
            var path=Path.Combine(root,"Общая оценка соответствия.docx");Reports.Docx(path,report);using(var z=ZipFile.OpenRead(path)){using var reader=new StreamReader(z.GetEntry("word/document.xml")!.Open());var xml=reader.ReadToEnd();check(xml.Contains("ФСТЭК №21")&&xml.Contains("ФСТЭК №239"),"Both sources exported");XNamespace w="http://schemas.openxmlformats.org/wordprocessingml/2006/main";var document=XDocument.Parse(xml);var coverage=document.Descendants(w+"tbl").Single(t=>t.Descendants(w+"t").First().Value=="Нормативный документ / пункт");check(coverage.Element(w+"tr")!.Descendants(w+"tblHeader").Any(),"Coverage header repeats on every printed page");}
            var intact=a.Clone();a.Controls[0].Requirements.RemoveAt(0);s.Save(a);reject(()=>Reports.Build(s,o,"Оценка соответствия",true),"Signing refuses changed source matrix");a=intact;s.Save(a);
            var foreign=Workflow.New("organizations",s);foreign.Name="Чужая организация";Workflow.Save(s,foreign);var other=o.Clone();other.Id=Guid.NewGuid().ToString("N");Organizations.Assign(s,other,foreign.Id);Workflow.Save(s,other);
            var wrong=a.Clone();wrong.ObjectId=other.Id;reject(()=>ComplianceProfiles.Apply(s,wrong),"Cross organization object");reject(()=>Reports.Build(s,other,"Оценка соответствия"),"Cross organization report");
            var zip=Path.Combine(root,"unified-backup.zip");Transfer.Backup(s,zip);var saved=JsonSerializer.Serialize(s.Find(a.Id)!.Controls);Transfer.Restore(s,zip);check(saved==JsonSerializer.Serialize(s.Find(a.Id)!.Controls),"References survive backup");
        });
        test("All added regulations, system kinds and baseline levels retain each obligation once",()=>{
            var s=S("unified-all-orders");var o=Obj(s);var covered=new HashSet<string>();var scenarios=new List<object>();
            void Scenario(string kind,string category,string gis,string gisClass,string pdLevel,string asuClass,bool tools){
                o.Type=kind;o.Category=category;o.Fields["isKii"]=category=="Без категории"?"Нет":"Да";Workflow.Save(s,o);
                var a=A(s,o);a.Fields["regGis"]=gis;a.Fields["regGisClass"]=gisClass;a.Fields["regPd"]="Да";a.Fields["regPdLevel"]=pdLevel;a.Fields["regCrypto"]="Да";a.Fields["regAttestation"]="Да";a.Fields["regAsutp"]=asuClass.Length>0?"Да":"Нет";a.Fields["regAsutpClass"]=asuClass;a.Fields["regSopkaTools"]=tools?"Да":"Нет";
                ComplianceProfiles.Apply(s,a);var refs=a.Controls.SelectMany(c=>c.Requirements).ToList();var ids=refs.Select(r=>r.SourceId).ToHashSet();covered.UnionWith(ids);
                check(refs.Select(r=>r.Id).Distinct().Count()==refs.Count,"No repeated source clauses");check(a.Controls.Select(c=>c.RequirementKey).Distinct().Count()==a.Controls.Count,"One verification per group");
                check(refs.All(r=>r.Sha256.Length==64&&r.Url.StartsWith("https://")&&r.Text.Length>0),"Every clause has preserved text and source");
                check(!ids.Contains("31-current")||category=="Без категории","No double 31/239 baseline");check(!ids.Contains("21")||gis!="ГИС","GIS PD exemption");
                check(tools?new[]{"553-1","553-2"}.All(ids.Contains):!ids.Contains("553-1")&&!ids.Contains("553-2"),"Both 553 annexes selected only when necessary");
                check(!refs.Any(r=>r.SourceId=="1119"&&r.Code=="п.16")||pdLevel=="1","PD level 1 condition");
                check(!refs.Any(r=>r.SourceId=="378-annex"&&r.Code=="п.26")||pdLevel=="1","Crypto level 1 condition");
                Evaluated(a);Workflow.Save(s,a,complete:true);scenarios.Add(new{kind,category,gis,gisClass,pdLevel,asuClass,tools,Verifications=a.Controls.Count,Clauses=refs.Count,Merged=refs.Count-a.Controls.Count});
            }
            foreach(var kind in new[]{"ИС","АСУ","ИТКС"}){
                foreach(var category in new[]{"I","II","III"})Scenario(kind,category,"Нет","","1","",false);
                foreach(var level in new[]{"1","2","3","4"})Scenario(kind,"Без категории","Нет","",level,"",false);
                foreach(var cls in new[]{"1","2","3"}){
                    Scenario(kind,"Без категории","ГИС",cls,"2","",false);
                    Scenario(kind,"Без категории","Нет","","3",cls,false);
                }
            }
            Scenario("АСУ","I","ГИС","1","1","1",true);
            var expected=new[]{"239","235","117","21","31-current","1119","378-annex","77","321","297","547","548","553-1","553-2","method-2026"};check(expected.All(covered.Contains),"All added order families exercised");
            File.WriteAllText(Path.Combine(root,"compliance-all-orders.json"),JsonSerializer.Serialize(new{Sources=covered.Order().ToArray(),Scenarios=scenarios},new JsonSerializerOptions{WriteIndented=true}));
        });
        test("Same-named objects in two organizations isolate unified assessments, tasks and signing reports",()=>{
            var s=S("unified-two-organizations");var firstOrg=Organizations.ActiveId(s);var reports=new List<object>();
            Record Setup(string orgId,string marker){
                Organizations.Select(s,orgId);var org=s.Find(orgId)!;org.Fields["headName"]=marker+" подписант";org.Fields["headPosition"]="Директор";Workflow.Save(s,org);
                var o=Obj(s);o.Owner=marker+" ответственный";o.Fields["address"]=marker+" площадка";o.Fields["purpose"]=marker+" назначение";Workflow.Save(s,o);
                var a=A(s,o);a.Fields["regGis"]="Иная государственная ИС";a.Fields["regGisClass"]="1";a.Fields["regPd"]="Да";a.Fields["regPdLevel"]="1";a.Fields["regCrypto"]="Да";a.Fields["regAttestation"]="Да";a.Fields["regSopkaTools"]="Да";
                foreach(var key in new[]{"basis","scope","method","adaptationRationale","reviewers","conclusion"})a.Fields[key]=marker+" фактические сведения";
                a.Fields["docNumber"]=marker+"-1";a.Fields["docDate"]="2026-12-04";ComplianceProfiles.Apply(s,a);Evaluated(a);a.Controls.ForEach(c=>c.Evidence=marker+" протокол");a.Controls[0].State="Частично";a.Controls[0].Recommendation=marker+" мероприятие";Workflow.Save(s,a);check(Workflow.CreateRemediationTasks(s,a)==1,"One scoped remediation task");Workflow.Save(s,a,complete:true);return o;
            }
            var first=Setup(firstOrg,"A_ONLY");var secondOrg=Workflow.New("organizations",s);secondOrg.Name="Вторая организация проверки";Workflow.Save(s,secondOrg);var second=Setup(secondOrg.Id,"B_ONLY");
            // Simulate an inconsistent historical row; it must not replace the first company's process.
            var foreign=s.All("compliance").Single(a=>a.ObjectId==second.Id).Clone();foreign.Id=Guid.NewGuid().ToString("N");foreign.ObjectId=first.Id;s.Save(foreign);
            foreach(var (obj,own,other) in new[]{(first,"A_ONLY","B_ONLY"),(second,"B_ONLY","A_ONLY")}){
                Organizations.Select(s,obj.OrganizationId);
                foreach(var type in new[]{"Оценка соответствия","План устранения несоответствий"}){
                    var report=Reports.Build(s,obj,type,true);var path=Path.Combine(root,own+"-"+type+".docx");Reports.Docx(path,report);
                    using var z=ZipFile.OpenRead(path);using var reader=new StreamReader(z.GetEntry("word/document.xml")!.Open());var body=XDocument.Parse(reader.ReadToEnd()).Root!.Value;
                    check(body.Contains(own)&&!body.Contains(other),"Own cards, proof, signer and tasks only");check(report.OrganizationId==obj.OrganizationId,"Own report scope");reports.Add(new{Company=own,Type=type,CorrectScope=true});
                }
                check(s.Visible("tasks").All(t=>t.OrganizationId==obj.OrganizationId&&t.Description.Contains(own)&&!t.Description.Contains(other)),"Scoped task contents");
            }
            Organizations.Select(s,firstOrg);reject(()=>Reports.Build(s,second,"Оценка соответствия",true),"Foreign object report blocked");
            File.WriteAllText(Path.Combine(root,"compliance-organizations.json"),JsonSerializer.Serialize(reports,new JsonSerializerOptions{WriteIndented=true}));
        });
    }
}
