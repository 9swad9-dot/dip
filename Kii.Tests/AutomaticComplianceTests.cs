using System.Text.Json;
using Kii.Core;

static class AutomaticComplianceTests
{
    public static void Run(string root,Action<string,Action> test,Action<bool,string> check,Action<Action,string> reject)
    {
        Store S(string name){var s=new Store(Path.Combine(root,"auto-"+name));ReferenceCatalogs.Ensure(s);s.Author="Специалист";var org=Workflow.New("organizations",s);org.Name="Организация А "+name;Workflow.Save(s,org);Organizations.Select(s,org.Id);return s;}
        Record Obj(Store s,string name="Объект А"){
            var o=Workflow.New("objects",s);o.Name=name;o.Category="III";o.Owner="Богдан Колодезный";
            foreach(var key in new[]{"regPd","regAsutp","regCrypto","regAttestation","regSopkaTools"})o.Fields[key]="Нет";
            o.Fields["regGis"]="Нет";o.Fields["regRationale"]="Решение комиссии о применимости и классификации №12";o.Fields["regAdditionalScope"]="Специальные требования проверены, дополнительных оснований не установлено";Workflow.Save(s,o);return o;
        }
        HashSet<string> Sources(Record a)=>a.Controls.SelectMany(c=>c.Requirements).Select(r=>r.SourceId).ToHashSet();
        string Json(Record a)=>JsonSerializer.Serialize(a);
        void Assessed(Record a){a.Controls.ForEach(c=>{c.State="Реализовано";c.Evidence="Протокол фактической проверки №15";});}
        test("Automatic selection creates a complete merged set and explains every regulation",()=>{
            var s=S("complete");var o=Obj(s);o.Fields["regGis"]="ГИС";o.Fields["regGisClass"]="2";o.Fields["regPd"]="Да";o.Fields["regPdLevel"]="3";o.Fields["regCrypto"]="Да";o.Fields["regAsutp"]="Да";o.Fields["regSopkaTools"]="Да";Workflow.Save(s,o);
            var a=Workflow.New("compliance",s,o.Id);Workflow.Save(s,a);ComplianceProfiles.Validate(s,a);
            check(ComplianceSelection.Automatic(a)&&a.Get("regAutoPending")=="","Automatic complete card");
            check(Sources(a).SetEquals(new[]{"239","235","117","method-2026","1119","378-annex","321","77","297","547","548","553-1","553-2"}),"Exact source set");
            check(a.Get("regAttestation")=="Да"&&o.Get("regAttestation")=="Нет","Mandatory GIS attestation derived without modifying card");
            var ds=ComplianceSelection.Snapshot(o,a);check(ds.Count==15&&ds.All(d=>d.Reason.Length>20&&d.Basis.Length>10&&d.Facts.Length>10),"All decisions have facts and basis");
            check(ds.Single(d=>d.SourceId=="21").Reason.Contains("п.7")&&ds.Single(d=>d.SourceId=="31-current").Reason.Contains("239"),"Excluded duplicate baselines explained");
            check(ds.Where(d=>d.Selected).All(d=>d.Clauses>0&&d.Checks>0),"Selected sources backed by requirements");
            check(a.Controls.Any(c=>c.Requirements.Select(r=>r.SourceId).Distinct().Count()>1),"Shared controls merged");
            var refs=a.Controls.SelectMany(c=>c.Requirements).ToList();check(refs.Count==refs.Select(r=>r.Id).Distinct().Count(),"No repeated normative requirements");
            var report=Reports.Build(s,o,"Оценка соответствия");var why=report.Sections.Single(x=>x.Heading=="Почему применяются нормативные документы");
            check(why.Rows.Count==16&&why.Rows.Any(row=>row.Any(v=>v.Contains("аттестация обязательна"))),"Report explains selection");
            check(!JsonSerializer.Serialize(report).Contains("Организация Б"),"Report belongs to object organization");
            File.WriteAllText(Path.Combine(root,"automatic-decisions.json"),JsonSerializer.Serialize(ds,new JsonSerializerOptions{WriteIndented=true}));
            Reports.Docx(Path.Combine(root,"automatic-explanations.docx"),report);
            File.WriteAllText(Path.Combine(root,"automatic-explanations.json"),JsonSerializer.Serialize(report,new JsonSerializerOptions{IncludeFields=true}));
            File.WriteAllText(Path.Combine(root,"automatic-ui-assessment-id.txt"),a.Id);
        });
        test("Incomplete cards remain drafts and never silently treat unknown facts as no",()=>{
            var s=S("missing");var o=Obj(s);o.Category="";o.Fields.Remove("regGis");o.Fields["regPd"]="Да";o.Fields.Remove("regPdLevel");Workflow.Save(s,o);
            var a=Workflow.New("compliance",s,o.Id);Workflow.Save(s,a);
            check(a.Get("regAutoPending").Contains("уровень")&&a.Get("regAutoPending").Contains("категорию"),"Specific missing facts");
            check(a.ProgressText=="Нужны сведения"&&!Sources(a).Contains("21")&&!Sources(a).Contains("239"),"Partial set clearly pending");
            check(ComplianceSelection.Snapshot(o,a).Single(d=>d.SourceId=="117").Status=="Нужны сведения","Unknown status not excluded");
            reject(()=>ComplianceProfiles.Validate(s,a),"incomplete selection");reject(()=>Workflow.Save(s,a,complete:true),"cannot complete incomplete selection");
            var unbound=Workflow.New("compliance",s);check(unbound.Get("regAutoPending").Contains("Выберите объект"),"Unbound new assessment");unbound.ObjectId=o.Id;ComplianceSelection.Sync(s,unbound);check(ComplianceProfiles.IsUnified(unbound),"Selecting object generates set");
            o.Category="III";o.Fields["regGis"]="Нет";o.Fields["regPdLevel"]="4";Workflow.Save(s,o);
            var refreshed=s.Find(a.Id)!;check(refreshed.Get("regAutoPending")==""&&Sources(refreshed).Contains("21"),"Saving card completes existing draft automatically");ComplianceProfiles.Validate(s,refreshed);
        });
        test("Object changes update only open assessments of that object and organization",()=>{
            var s=S("isolation");var o=Obj(s);o.Fields["regPd"]="Да";o.Fields["regPdLevel"]="4";Workflow.Save(s,o);
            var a=Workflow.New("compliance",s,o.Id);Assessed(a);Workflow.Save(s,a);
            var closed=a.Clone();closed.Id=Guid.NewGuid().ToString("N");closed.Status="Завершено";s.Save(closed);var closedBefore=Json(s.Find(closed.Id)!);
            var second=Obj(s,"Объект А2");var other=Workflow.New("compliance",s,second.Id);Workflow.Save(s,other);var otherBefore=Json(s.Find(other.Id)!);
            var b=Workflow.New("organizations",s);b.Name="Организация Б";Workflow.Save(s,b);Organizations.Select(s,b.Id);var foreignObj=Obj(s,"Объект Б");var foreign=Workflow.New("compliance",s,foreignObj.Id);Workflow.Save(s,foreign);var foreignBefore=Json(s.Find(foreign.Id)!);
            Organizations.Select(s,o.OrganizationId);
            var stable=a.Controls.First(c=>c.Requirements.All(r=>r.SourceId=="239"));var changed=a.Controls.First(c=>c.Requirements.Any(r=>r.SourceId=="1119"));
            o.Fields["regPdLevel"]="1";Workflow.Save(s,o);var next=s.Find(a.Id)!;
            check(next.Controls.Single(c=>c.Id==stable.Id).State=="Реализовано","Unchanged checks keep state");
            check(next.Controls.Single(c=>c.Id==changed.Id).State=="Не оценено"&&next.Controls.Single(c=>c.Id==changed.Id).Evidence==changed.Evidence,"Changed scope resets result, preserves evidence and identity");
            check(Json(s.Find(closed.Id)!)==closedBefore&&Json(s.Find(other.Id)!)==otherBefore&&Json(s.Find(foreign.Id)!)==foreignBefore,"Completed, unrelated and foreign assessments byte-equivalent");
            check(next.Controls.All(c=>c.Id.Length>0)&&next.Controls.Select(c=>c.Id).Distinct().Count()==next.Controls.Count,"Stable unique control identities");ComplianceProfiles.Validate(s,next);
            var before=Json(next);reject(()=>ComplianceSelection.Sync(s,next,foreignObj,true),"foreign override");check(Json(next)==before,"Foreign object rejected before mutation");
            var preview=Reports.Build(s,o,"Оценка соответствия");check(preview.OrganizationId==o.OrganizationId&&!preview.Sections.SelectMany(x=>x.Rows).SelectMany(x=>x).Any(v=>v.Contains("Объект Б")||v.Contains("Организация Б")),"Report no foreign facts");
        });
        test("Changed category and cleared card flags refresh selection without stale values",()=>{
            var s=S("clear");var o=Obj(s);o.Fields["regGis"]="Муниципальная ИС";o.Fields["regGisClass"]="3";Workflow.Save(s,o);var a=Workflow.New("compliance",s,o.Id);Workflow.Save(s,a);
            o.Fields.Remove("regGis");o.Fields.Remove("regGisClass");o.Category="Без категории";o.Fields["regAsutp"]="Да";o.Fields["regAsutpClass"]="2";Workflow.Save(s,o);var next=s.Find(a.Id)!;
            check(next.Get("regGis")==""&&!Sources(next).Contains("117")&&!Sources(next).Contains("239")&&Sources(next).Contains("31-current"),"No stale GIS flags or former category baseline");
            check(next.Get("regAutoPending").Length>0,"Cleared fact requires clarification");o.Fields["regGis"]="Нет";Workflow.Save(s,o);ComplianceProfiles.Validate(s,s.Find(a.Id)!);
        });
        test("Automatic assessment cannot override its card and historical decisions stay stable",()=>{
            var s=S("tamper");var o=Obj(s);var a=Workflow.New("compliance",s,o.Id);a.Fields["regPd"]="Да";a.Fields["regPdLevel"]="1";
            reject(()=>ComplianceProfiles.Validate(s,a),"automatic flags mismatch");Workflow.Save(s,a);check(a.Get("regPd")=="Нет"&&!Sources(a).Contains("21"),"Save restores authoritative card facts");
            a.Status="Завершено";s.Save(a);var snapshot=a.Get("regDecisionSnapshot");o.Fields["regPd"]="Да";o.Fields["regPdLevel"]="2";Workflow.Save(s,o);var closed=s.Find(a.Id)!;
            check(closed.Get("regDecisionSnapshot")==snapshot&&!Sources(closed).Contains("21"),"Closed decision snapshot retained");
            reject(()=>ComplianceProfiles.Validate(s,closed),"stale closed assessment cannot be signed as current");
            var report=Reports.Build(s,o,"Оценка соответствия");check(report.Issues.Any(v=>v.Contains("Карточка объекта изменилась")),"Report detects stale basis");
            closed.Status="Оценка";ComplianceSelection.Sync(s,closed);check(Sources(closed).Contains("21"),"Returning to work refreshes card facts");
        });
        test("Existing manual assessments keep their scope until explicitly switched to automatic",()=>{
            var s=S("legacy");var o=Obj(s);var legacy=Workflow.New("compliance",s,o.Id,automaticCompliance:false);Assessed(legacy);Workflow.Save(s,legacy);var before=Json(s.Find(legacy.Id)!);
            o.Fields["regPd"]="Да";o.Fields["regPdLevel"]="2";Workflow.Save(s,o);check(Json(s.Find(legacy.Id)!)==before,"Legacy not silently reinterpreted");
            var proof=legacy.Controls[0];legacy.Fields["regSelectionMode"]="Object";ComplianceSelection.Sync(s,legacy,force:true);Workflow.Save(s,legacy);
            var preserved=legacy.Controls.Single(c=>c.Id==proof.Id);check(preserved.Evidence==proof.Evidence&&preserved.State=="Не оценено","Adoption preserves proof but requires verification of unified scope");check(Sources(legacy).Contains("21"),"Explicitly switched assessment uses card");
        });
        test("Adaptation supplements remain distinct from the automatic base applicability",()=>{
            var s=S("extra");var o=Obj(s);var a=Workflow.New("compliance",s,o.Id);var extra=ComplianceProfiles.Pack.Requirements.First(r=>r.SourceId=="77");a.Fields["regAdditionalRequirements"]=JsonSerializer.Serialize(new[]{extra.Id});ComplianceSelection.Sync(s,a,force:true);Workflow.Save(s,a);ComplianceProfiles.Validate(s,a);
            var d=ComplianceSelection.Snapshot(o,a).Single(d=>d.SourceId=="77");check(!d.Selected&&d.Status=="Дополнение"&&d.Clauses==1&&d.Reason.Contains("вручную"),"Expert supplement explained separately");
            o.Fields["regPd"]="Да";o.Fields["regPdLevel"]="4";Workflow.Save(s,o);check(Sources(s.Find(a.Id)!).Contains("77"),"Supplements survive object refresh");
        });
        test("Non-KII private systems select PD and crypto requirements without government duties",()=>{
            var s=S("private");var o=Obj(s);o.Category="Без категории";o.Fields["isKii"]="Нет";o.Fields["regPd"]="Да";o.Fields["regPdLevel"]="4";o.Fields["regCrypto"]="Да";Workflow.Save(s,o);var a=Workflow.New("compliance",s,o.Id);ComplianceProfiles.Validate(s,a);
            check(Sources(a).SetEquals(new[]{"21","1119","378-annex"}),"Exact PD crypto non-government set");
            o.Fields["regGis"]="Получатель ограниченной информации из ГИС";o.Fields["regGisClass"]="3";Workflow.Save(s,o);a=Workflow.New("compliance",s,o.Id);ComplianceProfiles.Validate(s,a);
            check(Sources(a).SetEquals(new[]{"21","1119","378-annex","117","method-2026"}),"Private recipient no government duties");
            var ds=ComplianceSelection.Snapshot(o,a);check(ds.Where(d=>d.SourceId is "321" or "297" or "547" or "548").All(d=>!d.Selected&&d.Ready),"Government duties explicitly excluded with reasons");
        });
    }
}
