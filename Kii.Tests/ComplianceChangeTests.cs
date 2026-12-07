using System.Text.Json;
using Kii.Core;

static class ComplianceChangeTests
{
    public static void Run(string root,Action<string,Action> test,Action<bool,string> check,Action<Action,string> reject){
        Store S(string suffix){var s=new Store(Path.Combine(root,"changes-"+suffix));ReferenceCatalogs.Ensure(s);s.Author="Специалист";var org=Workflow.New("organizations",s);org.Name="Организация "+suffix;Workflow.Save(s,org);Organizations.Select(s,org.Id);return s;}
        Record Obj(Store s){var o=Workflow.New("objects",s);o.Name="Объект изменения требований";o.Owner="Богдан Колодезный";o.Category="III";foreach(var key in new[]{"regPd","regAsutp","regCrypto","regAttestation","regSopkaTools"})o.Fields[key]="Нет";o.Fields["regGis"]="Нет";o.Fields["regRationale"]="Решение комиссии №19";o.Fields["regAdditionalScope"]="Специальные условия проверены";Workflow.Save(s,o);return o;}
        void Fill(Record a,string marker="Подтверждение"){foreach(var c in a.Controls){c.State="Реализовано";c.Evidence=marker+" · "+c.Code;c.Recommendation="Мероприятие · "+c.Code;}}
        string Json(object o)=>JsonSerializer.Serialize(o);
        test("Change history compares individual clauses and documents and retains filled shared checks",()=>{
            var s=S("added");var o=Obj(s);var a=Workflow.New("compliance",s,o.Id);Fill(a);Workflow.Save(s,a);check(a.ComplianceHistory.Count==0,"Initial selection is starting point");var before=a.Controls.ToDictionary(c=>c.RequirementKey);
            o.Fields["regPd"]="Да";o.Fields["regPdLevel"]="1";Workflow.Save(s,o);a=s.Find(a.Id)!;var h=ComplianceChanges.History(a).Single();
            check(h.Inputs.Any(i=>i.Name=="Обработка ПДн"&&i.Before=="Нет"&&i.After=="Да"),"Card field before and after");check(h.Sources.Any(x=>x.SourceId=="21"&&x.Kind=="Добавлен")&&h.Sources.Any(x=>x.SourceId=="1119"&&x.Kind=="Добавлен"),"New documents identified");
            check(h.Requirements.Any(x=>x.SourceId=="21"&&x.Kind=="Добавлено"),"Added source clauses");var common=a.Controls.Single(c=>c.RequirementKey=="239:ИАФ.1");var old=before[common.RequirementKey];
            check(common.Id==old.Id&&common.Evidence==old.Evidence&&common.Recommendation==old.Recommendation&&common.State=="Не оценено","Shared proof retained, result requires review");check(h.Requirements.Any(x=>x.SourceId=="239"&&x.Code=="ИАФ.1"&&x.Kind=="Повторная проверка"&&x.PreviousEvidence==old.Evidence),"Affected retained obligation explained");
            var stable=a.Controls.First(c=>c.Requirements.All(r=>r.SourceId=="239")&&ComplianceProfiles.Fingerprint(c)==ComplianceProfiles.Fingerprint(before[c.RequirementKey]));check(stable.State=="Реализовано","Unchanged filled check retained");
            int count=a.ComplianceHistory.Count;ComplianceSelection.Sync(s,a,force:true);ComplianceSelection.Sync(s,a,force:true);check(a.ComplianceHistory.Count==count,"Repeated refresh does not erase or duplicate changes");Workflow.Save(s,a);ComplianceProfiles.Validate(s,a);
        });
        (Store Store, Record Object, Record Assessment, Record Document) ArchiveDocument(string suffix)
        {
            var s = S(suffix);
            var obj = Obj(s);
            obj.Fields["regPd"] = "Да";
            obj.Fields["regPdLevel"] = "2";
            Workflow.Save(s, obj);
            var assessment = Workflow.New("compliance", s, obj.Id);
            var control = assessment.Controls.First(c => c.Requirements.All(r => r.SourceId == "21"));
            var document = Workflow.New("evidence", s);
            Organizations.Assign(s, document, obj.OrganizationId);
            document.Name = "Синтетический протокол";
            document.Status = "Действует";
            var path = Path.Combine(s.Root, "synthetic.txt");
            File.WriteAllText(path, "Учебный документ");
            document.Attachments.Add(s.AddFile(path));
            Workflow.Save(s, document);
            EvidenceLibrary.Link(s, assessment, [control], document);
            Workflow.Save(s, assessment);
            obj.Fields["regPd"] = "Нет";
            Workflow.Save(s, obj);
            var saved = s.Find(assessment.Id)!;
            check(saved.Controls.All(c => c.EvidenceFiles.Count == 0), "No active links");
            check(saved.ComplianceArchive.Any(h => h.Control.EvidenceFiles.Any(e => e.EvidenceId == document.Id)), "Archived link exists");
            return (s, obj, saved, document);
        }
        test("An archived control protects its evidence document from deletion", () => {
            var (s, obj, assessment, document) = ArchiveDocument("delete-proof");
            reject(() => s.Delete(document), "Archived evidence remains in the library");
            obj.Fields["regPd"] = "Да";
            Workflow.Save(s, obj);
            var restored = s.Find(assessment.Id)!;
            var control = restored.Controls.Single(c => c.EvidenceFiles.Any(e => e.EvidenceId == document.Id));
            check(control.State == "Не оценено" && EvidenceLibrary.Issues(s, restored, control).Count == 0, "Restored file is available for review");
        });
        test("Changing organization preserves the original assessment and its history on refusal", () => {
            var (s, obj, assessment, _) = ArchiveDocument("move-proof");
            var other = Workflow.New("organizations", s);
            other.Name = "Другая учебная организация";
            Workflow.Save(s, other);
            var original = Json(assessment);
            reject(() => Organizations.MoveObject(s, obj.Id, other.Id), "Assessment archive belongs to the source organization");
            check(s.Find(obj.Id)!.OrganizationId == obj.OrganizationId && Json(s.Find(assessment.Id)!) == original, "Object and assessment unchanged");
        });
        test("Excluded requirements keep results and proof and restore them without automatic approval",()=>{
            var s=S("restore");var o=Obj(s);o.Fields["regPd"]="Да";o.Fields["regPdLevel"]="2";Workflow.Save(s,o);var a=Workflow.New("compliance",s,o.Id);Fill(a);Workflow.Save(s,a);var retired=a.Controls.First(c=>c.Requirements.All(r=>r.SourceId=="21"));var id=retired.Requirements[0].Id;
            o.Fields["regPd"]="Нет";Workflow.Save(s,o);a=s.Find(a.Id)!;var removed=ComplianceChanges.History(a).Last();var row=removed.Requirements.Single(r=>r.RequirementId==id);
            check(row.Kind=="Исключено"&&row.PreviousState=="Реализовано"&&row.PreviousEvidence==retired.Evidence&&row.Before?.Text==retired.Requirements[0].Text&&row.After==null,"Removed requirement has full prior result and wording");check(removed.Sources.Any(x=>x.SourceId=="21"&&x.Kind=="Исключён"),"Removed document");check(a.ComplianceArchive.Any(x=>x.Control.Id==retired.Id),"Proof archive retained");var frozen=Json(removed);
            o.Fields["regRationale"]="Уточнённое решение комиссии №20";Workflow.Save(s,o);a=s.Find(a.Id)!;check(Json(a.ComplianceHistory.Single(h=>h.Id==removed.Id))==frozen,"Subsequent update keeps previous evidence history");
            o.Fields["regPd"]="Да";Workflow.Save(s,o);a=s.Find(a.Id)!;var back=a.Controls.Single(c=>c.Requirements.Any(r=>r.Id==id));check(back.Id==retired.Id&&back.Evidence==retired.Evidence&&back.Recommendation==retired.Recommendation&&back.State=="Не оценено","Returning requirement restores ID and proof, requires reassessment");var returned=a.ComplianceHistory.Last().Requirements.Single(r=>r.RequirementId==id);check(returned.Kind=="Добавлено"&&returned.PreviousEvidence==retired.Evidence&&returned.Reason.Contains("повторно",StringComparison.OrdinalIgnoreCase),"Return explicitly described");
            check(a.Controls.Select(c=>c.Id).Distinct().Count()==a.Controls.Count&&a.Controls.SelectMany(c=>c.Requirements).Select(r=>r.Id).Distinct().Count()==a.Controls.Sum(c=>c.Requirements.Count),"No duplicate controls or clauses after return");ComplianceProfiles.Validate(s,a);
            // Prepare a portable, isolated UI fixture with several real changes.
            var artifacts=Path.Combine(root,"changes-ui");Directory.CreateDirectory(artifacts);Transfer.Backup(s,Path.Combine(artifacts,"workspace.zip"));File.WriteAllText(Path.Combine(artifacts,"assessment-id.txt"),a.Id);
        });
        test("Changed class category and unknown facts are distinguished from loss of applicability",()=>{
            var s=S("scope");var o=Obj(s);o.Fields["regGis"]="ГИС";o.Fields["regGisClass"]="3";Workflow.Save(s,o);var a=Workflow.New("compliance",s,o.Id);Fill(a);Workflow.Save(s,a);
            o.Fields["regGisClass"]="1";Workflow.Save(s,o);a=s.Find(a.Id)!;var changed=a.ComplianceHistory.Last();check(changed.Inputs.Any(x=>x.Name=="Класс ИС"&&x.Before=="3"&&x.After=="1"),"Class change visible");check(changed.Requirements.Any(x=>x.SourceId=="method-2026"&&x.Kind=="Повторная проверка"&&x.PreviousEvidence.Length>0),"Class changes preserve proof and require verification");check(changed.Sources.Any(x=>x.SourceId=="117"&&x.Kind=="Повторная проверка"),"Document-level recheck visible");
            o.Fields["regGisClass"]="";Workflow.Save(s,o);a=s.Find(a.Id)!;var pending=a.ComplianceHistory.Last();check(pending.Sources.Any(x=>x.SourceId=="117"&&x.Kind=="Нужны сведения"),"Missing class is not claimed to be legal inapplicability");check(pending.Requirements.Where(x=>x.SourceId=="117").All(x=>x.Kind=="Нужны сведения"),"Suspended requirements distinct from exclusion");reject(()=>ComplianceProfiles.Validate(s,a),"incomplete selection blocked");
            o.Fields["regGisClass"]="1";o.Category="II";Workflow.Save(s,o);a=s.Find(a.Id)!;check(a.ComplianceHistory.Last().Inputs.Any(x=>x.Name=="Категория КИИ"&&x.Before=="III"&&x.After=="II"),"Category change visible");check(a.ComplianceHistory.Last().Requirements.Any(x=>x.SourceId=="239"&&x.Kind=="Повторная проверка"),"Category requires recheck");ComplianceProfiles.Validate(s,a);
        });
        test("History survives backup and review edits while irrelevant card changes preserve results",()=>{
            var s=S("persistence");var o=Obj(s);var a=Workflow.New("compliance",s,o.Id);Fill(a);Workflow.Save(s,a);o.Fields["regPd"]="Да";o.Fields["regPdLevel"]="4";Workflow.Save(s,o);a=s.Find(a.Id)!;var history=Json(a.ComplianceHistory);var originalEvidence=a.ComplianceHistory.Last().Requirements.First(x=>x.PreviousEvidence.Length>0).PreviousEvidence;
            Fill(a,"Новый протокол");Workflow.Save(s,a);check(Json(a.ComplianceHistory)==history&&a.ComplianceHistory.Last().Requirements.Any(x=>x.PreviousEvidence==originalEvidence),"Review does not rewrite frozen proof");int count=a.ComplianceHistory.Count;o.Fields["address"]="Новый адрес площадки";Workflow.Save(s,o);a=s.Find(a.Id)!;check(a.ComplianceHistory.Count==count&&a.Controls.All(c=>c.State=="Реализовано"),"Unrelated fields do not reset compliance");
            var zip=Path.Combine(root,"changes-backup.zip");Transfer.Backup(s,zip);var prior=Json(s.Find(a.Id)!);Transfer.Restore(s,zip);check(Json(s.Find(a.Id)!)==prior,"Roundtrip preserves full history and proof");
        });
        test("Changes and archived proof cannot leak across organizations or completed assessments",()=>{
            var s=S("isolation");var o=Obj(s);o.Fields["regPd"]="Да";o.Fields["regPdLevel"]="1";Workflow.Save(s,o);var a=Workflow.New("compliance",s,o.Id);Fill(a,"A_ONLY");Workflow.Save(s,a);o.Fields["regPd"]="Нет";Workflow.Save(s,o);a=s.Find(a.Id)!;
            var completed=a.Clone();completed.Id=Guid.NewGuid().ToString("N");completed.Status="Завершено";s.Save(completed);var frozen=Json(s.Find(completed.Id)!);
            var org=Workflow.New("organizations",s);org.Name="Вторая организация истории";Workflow.Save(s,org);Organizations.Select(s,org.Id);var b=Obj(s);b.Name=o.Name;Workflow.Save(s,b);var other=Workflow.New("compliance",s,b.Id);other.ComplianceArchive=a.ComplianceArchive;other.ComplianceHistory=a.ComplianceHistory;Workflow.Save(s,other);var bFrozen=Json(s.Find(other.Id)!);check(ComplianceChanges.History(other).Count==0,"Foreign history hidden");
            b.Fields["regPd"]="Да";b.Fields["regPdLevel"]="1";Workflow.Save(s,b);other=s.Find(other.Id)!;check(other.Controls.All(c=>!c.Evidence.Contains("A_ONLY")),"Foreign archive cannot restore proof");var ownHistory=ComplianceChanges.History(other);check(ownHistory.Count==1&&!Json(ownHistory).Contains("A_ONLY"),"Own history clean");var otherBefore=Json(other);
            Organizations.Select(s,o.OrganizationId);o.Fields["regPd"]="Да";Workflow.Save(s,o);check(Json(s.Find(completed.Id)!)==frozen&&Json(s.Find(other.Id)!)==otherBefore,"Completed and other-company records unchanged");var wrong=s.Find(a.Id)!.Clone();reject(()=>ComplianceSelection.Sync(s,wrong,b,true),"foreign object history update");
        });
        test("Source adaptation preserves all previous confirmations when a shared requirement is removed",()=>{
            var s=S("partial-group");var o=Obj(s);var a=Workflow.New("compliance",s,o.Id);var extra=ComplianceProfiles.Pack.Requirements.First(r=>r.SourceId=="21"&&r.Canonical=="239:ИАФ.1");a.Fields["regAdditionalRequirements"]=JsonSerializer.Serialize(new[]{extra.Id});ComplianceSelection.Sync(s,a,force:true);Fill(a);Workflow.Save(s,a);var old=a.Controls.Single(c=>c.RequirementKey=="239:ИАФ.1");
            a.Fields["regAdditionalRequirements"]="[]";ComplianceSelection.Sync(s,a,force:true);Workflow.Save(s,a);var now=a.Controls.Single(c=>c.RequirementKey==old.RequirementKey);check(now.Id==old.Id&&now.Evidence==old.Evidence&&now.State=="Не оценено","Remaining shared check preserves proof and resets result");var h=a.ComplianceHistory.Last();check(h.Requirements.Any(x=>x.RequirementId==extra.Id&&x.Kind=="Исключено"&&x.PreviousEvidence==old.Evidence),"Removed obligation retained even though shared check survives");check(h.Requirements.Any(x=>x.SourceId=="239"&&x.Kind=="Повторная проверка"),"Retained common obligation also requires review");check(a.ComplianceArchive.Any(x=>x.Control.Requirements.Any(r=>r.Id==extra.Id)),"Partial-group evidence archived");
        });
    }
}
