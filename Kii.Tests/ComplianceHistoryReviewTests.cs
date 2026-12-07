using System.Diagnostics;
using System.Text.Json;
using Kii.Core;

sealed class HistoryRestartManifest
{
    public string Root {get;set;}="";
    public Dictionary<string,string> Snapshots {get;set;}=new();
}
static class ComplianceHistoryReviewTests
{
    static string Json(object value)=>JsonSerializer.Serialize(value);
    public static void VerifyRestart(string path){
        var manifest=JsonSerializer.Deserialize<HistoryRestartManifest>(File.ReadAllText(path))!;var s=new Store(manifest.Root);ReferenceCatalogs.Ensure(s);Organizations.Ensure(s);
        foreach(var pair in manifest.Snapshots){
            var a=s.Find(pair.Key)??throw new InvalidOperationException("Assessment missing after restart");
            if(Json(a)!=pair.Value)throw new InvalidOperationException("History, archive, inputs or evidence changed after restart");
            if(ComplianceSelection.Sync(s,a))throw new InvalidOperationException("Unchanged card produced an update after restart");
            if(Json(a)!=pair.Value)throw new InvalidOperationException("Opening assessment rewrote its history");
        }
        Console.WriteLine("RESTART PASS "+manifest.Snapshots.Count+" assessments; process "+Environment.ProcessId);
    }
    public static void Run(string root,Action<string,Action> test,Action<bool,string> check,Action<Action,string> reject){
        Store S(string suffix){var s=new Store(Path.Combine(root,"history-review-"+suffix));ReferenceCatalogs.Ensure(s);s.Author="Специалист";var org=Workflow.New("organizations",s);org.Name="Проверка истории "+suffix;Workflow.Save(s,org);Organizations.Select(s,org.Id);return s;}
        Record Obj(Store s,string kind="ИС"){var o=Workflow.New("objects",s);o.Name="Объект с одинаковым именем";o.Type=kind;o.Owner="Богдан Колодезный";Card(o,0);Workflow.Save(s,o);return o;}
        void Card(Record o,int phase){
            o.Category=phase is 1 or 2 or 3?"III":"Без категории";o.Fields["isKii"]=phase is 1 or 2 or 3?"Да":"Нет";
            o.Fields["regGis"]=phase==3?"ГИС":"Нет";o.Fields["regGisClass"]="2";o.Fields["regPd"]=phase is 2 or 3?"Да":"Нет";o.Fields["regPdLevel"]="1";
            o.Fields["regAsutp"]=phase==4?"Да":"Нет";o.Fields["regAsutpClass"]="2";o.Fields["regCrypto"]=phase is 2 or 3?"Да":"Нет";o.Fields["regAttestation"]="Нет";o.Fields["regSopkaTools"]=phase==3?"Да":"Нет";
            o.Fields["regRationale"]="Решение комиссии о применимости №29";o.Fields["regAdditionalScope"]="Специальные основания проверены";
        }
        void Fill(Record a,string marker){foreach(var c in a.Controls){c.State="Реализовано";c.Evidence=marker+" · "+c.Code;c.Recommendation=marker+" · мероприятие";}}
        void Restart(Store s,string name,IEnumerable<Record> records){
            var manifest=new HistoryRestartManifest{Root=s.Root,Snapshots=records.ToDictionary(a=>a.Id,Json)};var path=Path.Combine(root,name+".json");File.WriteAllText(path,Json(manifest));
            var executable=Environment.ProcessPath??throw new InvalidOperationException("Process path unavailable");var info=new ProcessStartInfo(executable){UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardError=true};
            if(Path.GetFileNameWithoutExtension(executable).Equals("dotnet",StringComparison.OrdinalIgnoreCase))info.ArgumentList.Add(typeof(Store).Assembly.Location);
            info.ArgumentList.Add("--verify-history-restart");info.ArgumentList.Add(path);
            using var child=Process.Start(info)??throw new InvalidOperationException("Restart verifier did not start");var output=child.StandardOutput.ReadToEndAsync();var errors=child.StandardError.ReadToEndAsync();
            if(!child.WaitForExit(60000)){child.Kill();throw new InvalidOperationException("Restart verification timed out");}
            var text=output.GetAwaiter().GetResult();var error=errors.GetAwaiter().GetResult();check(child.Id!=Environment.ProcessId&&child.ExitCode==0&&text.Contains("RESTART PASS"),"Independent restart process: "+error);Console.WriteLine(text.Trim());
        }
        test("History records resolution of unknown applicability even when both sets have no clauses",()=>{
            var s=S("resolution");var o=Obj(s);o.Fields["regPd"]="Не определено";Workflow.Save(s,o);var a=Workflow.New("compliance",s,o.Id);Workflow.Save(s,a);
            o.Fields["regPd"]="Нет";Workflow.Save(s,o);a=s.Find(a.Id)!;var revision=ComplianceChanges.History(a).Single();
            foreach(var id in new[]{"21","1119","378-annex"}){
                var before=revision.Sources.FirstOrDefault(x=>x.SourceId==id);if(id=="378-annex")continue; // No crypto: this source was already excluded.
                check(before!=null&&before.Before=="Нужны сведения"&&before.After=="Не применяется"&&before.Kind=="Изменена применимость","Resolved decision recorded: "+id);
            }
            check(revision.Requirements.Count==0&&a.Get("regAutoPending")=="","Resolution is not a fabricated requirement addition");int count=a.ComplianceHistory.Count;ComplianceSelection.Sync(s,a,force:true);check(a.ComplianceHistory.Count==count,"Resolution not duplicated on refresh");
        });
        test("History covers add exclude and return of all 15 regulation groups for IS ASU ITKS",()=>{
            var s=S("all-regulations");var coverage=new HashSet<string>();var details=new List<object>();var assessments=new List<Record>();
            foreach(var kind in new[]{"ИС","АСУ","ИТКС"}){
                var o=Obj(s,kind);var a=Workflow.New("compliance",s,o.Id);Workflow.Save(s,a);var seen=new HashSet<string>();var added=new HashSet<string>();var removed=new HashSet<string>();var returned=new HashSet<string>();var frozen=new Dictionary<string,string>();int step=0;
                foreach(var phase in new[]{1,2,3,4,0,3,2,4,0}){
                    var old=s.Find(a.Id)!;var oldClauses=old.Controls.SelectMany(c=>c.Requirements).Select(r=>r.Id).ToHashSet();var oldSources=old.Controls.SelectMany(c=>c.Requirements).Select(r=>r.SourceId).ToHashSet();
                    Card(o,phase);Workflow.Save(s,o);a=s.Find(a.Id)!;var h=ComplianceChanges.History(a).Last();
                    check(old.ComplianceHistory.Count+1==a.ComplianceHistory.Count,"One revision per transition");check(frozen.All(pair=>Json(a.ComplianceHistory.Single(r=>r.Id==pair.Key))==pair.Value),"Previous snapshots immutable");
                    foreach(var id in a.Controls.SelectMany(c=>c.Requirements).Select(r=>r.SourceId).Distinct()){
                        coverage.Add(id);if(!oldSources.Contains(id)){check(h.Sources.Any(x=>x.SourceId==id&&x.Kind=="Добавлен"),"Document addition recorded: "+id);added.Add(id);if(seen.Contains(id))returned.Add(id);}seen.Add(id);
                    }
                    foreach(var id in oldSources.Where(id=>!a.Controls.SelectMany(c=>c.Requirements).Any(r=>r.SourceId==id))){check(h.Sources.Any(x=>x.SourceId==id&&x.Kind=="Исключён"),"Document exclusion recorded: "+id);removed.Add(id);}
                    foreach(var c in a.Controls)foreach(var reference in c.Requirements.Where(r=>!oldClauses.Contains(r.Id))){
                        var row=h.Requirements.Single(x=>x.RequirementId==reference.Id);check(row.Kind=="Добавлено","New or returning clause added exactly once");
                        if(row.Reason.Contains("повторно",StringComparison.OrdinalIgnoreCase)){check(c.Evidence.Length>0&&row.PreviousEvidence.Length>0&&c.State=="Не оценено","Returning proof is retained but never approved automatically");}
                    }
                    check(a.Controls.Select(c=>c.Id).Distinct().Count()==a.Controls.Count&&a.Controls.SelectMany(c=>c.Requirements).Select(r=>r.Id).Distinct().Count()==a.Controls.Sum(c=>c.Requirements.Count),"No repeated IDs or normative clauses");
                    ComplianceProfiles.Validate(s,a);frozen=h is null?frozen:a.ComplianceHistory.ToDictionary(x=>x.Id,Json);Fill(a,kind+" шаг "+(++step));Workflow.Save(s,a);
                    // Read fresh objects through a new connection after every persisted change.
                    var reopened=new Store(s.Root).Find(a.Id)!;check(Json(reopened.ComplianceHistory)==Json(a.ComplianceHistory)&&Json(reopened.Controls)==Json(a.Controls)&&Json(reopened.ComplianceArchive)==Json(a.ComplianceArchive),"Fresh read retains all proof and snapshots");a=reopened;
                }
                check(added.Count==15&&removed.Count==15&&returned.Count==15,"Every regulation added, excluded and returned: "+kind);details.Add(new{Type=kind,Transitions=9,Added=added.Count,Excluded=removed.Count,Returned=returned.Count,Revisions=a.ComplianceHistory.Count});assessments.Add(a);
            }
            check(coverage.Count==15,"Full regulation coverage");Restart(s,"history-all-types-restart",assessments);File.WriteAllText(Path.Combine(root,"history-regulation-cycle.json"),JsonSerializer.Serialize(details,new JsonSerializerOptions{WriteIndented=true}));
        });
        test("History and proof archives enforce object and organization scope independently",()=>{
            var s=S("scope-predicates");var o=Obj(s);Card(o,2);Workflow.Save(s,o);var a=Workflow.New("compliance",s,o.Id);Fill(a,"A_ONLY");Workflow.Save(s,a);Card(o,0);Workflow.Save(s,o);a=s.Find(a.Id)!;check(a.ComplianceArchive.Count>0&&a.ComplianceHistory.Count>0,"Archive fixture");
            var sameOrg=Obj(s);var other=Workflow.New("compliance",s,sameOrg.Id);other.ComplianceHistory=a.ComplianceHistory;other.ComplianceArchive=a.ComplianceArchive;
            check(ComplianceChanges.History(other).Count==0&&ComplianceChanges.Retired(other,ComplianceChanges.Key(a.ComplianceArchive[0].Control))==null,"Same organization but different object is isolated");
            var wrongOrg=a.Clone();wrongOrg.OrganizationId=Guid.NewGuid().ToString("N");check(ComplianceChanges.History(wrongOrg).Count==0&&ComplianceChanges.Retired(wrongOrg,ComplianceChanges.Key(a.ComplianceArchive[0].Control))==null,"Same object ID but different organization is isolated");
            Workflow.Save(s,other);Card(sameOrg,2);Workflow.Save(s,sameOrg);other=s.Find(other.Id)!;check(other.Controls.All(c=>!c.Evidence.Contains("A_ONLY")),"Wrong-object proof not restored");check(!Json(ComplianceChanges.History(other)).Contains("A_ONLY"),"Wrong-object proof not shown in history");
        });
        test("History and archived confirmations survive two independent process restarts in two organizations",()=>{
            var s=S("restart");var orgA=Organizations.ActiveId(s);var orgB=Workflow.New("organizations",s);orgB.Name="Вторая организация перезапуска";Workflow.Save(s,orgB);var assessments=new List<Record>();
            foreach(var (org,marker) in new[]{(orgA,"A_ONLY"),(orgB.Id,"B_ONLY")}){
                Organizations.Select(s,org);var o=Obj(s);Card(o,2);Workflow.Save(s,o);var a=Workflow.New("compliance",s,o.Id);Fill(a,marker);Workflow.Save(s,a);Card(o,0);Workflow.Save(s,o);a=s.Find(a.Id)!;assessments.Add(a);
            }
            Restart(s,"history-restart-first",assessments);
            var again=new Store(s.Root);foreach(var a in assessments){var o=again.Find(a.ObjectId)!;Card(o,2);Workflow.Save(again,o);var current=again.Find(a.Id)!;check(current.Controls.Where(c=>c.Requirements.Any(r=>r.SourceId=="21")).All(c=>c.Evidence.Contains(a.OrganizationId==orgA?"A_ONLY":"B_ONLY")&&c.State=="Не оценено"),"Correct proof restored after process restart");check(!Json(ComplianceChanges.History(current)).Contains(a.OrganizationId==orgA?"B_ONLY":"A_ONLY"),"No organization mix after restart");}
            var final=assessments.Select(a=>again.Find(a.Id)!).ToList();Restart(again,"history-restart-second",final);File.WriteAllText(Path.Combine(root,"history-process-restarts.json"),JsonSerializer.Serialize(new{IndependentProcesses=3,Organizations=2,HistoryRetained=true,ArchiveRetained=true,ProofRestoredWithoutApproval=true}));
        });
    }
}
