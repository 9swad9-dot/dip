using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using Kii.Core;

if (args is ["--pp-demo", var destination]) { PracticeDemo.Run(destination); return; }
if(args.FirstOrDefault()=="--verify-workflow-restart"){UsabilityTests.VerifyRestart(args[1]);return;}
if(args.FirstOrDefault()=="--verify-history-restart"){ComplianceHistoryReviewTests.VerifyRestart(args[1]);return;}
if(args.FirstOrDefault()=="--verify-systems-restart"){InformationSystemsTests.VerifyRestart(args[1]);return;}
if(args.FirstOrDefault()=="--verify-industry360-restart"){Industry360Tests.VerifyRestart(args[1]);return;}
if(args.FirstOrDefault()=="--audit-workspace") { WorkspaceAudit.Run(args[1],args[2]);return; }
var root = Path.GetFullPath(args.FirstOrDefault() ?? "test-results");
Directory.CreateDirectory(root);
var run = Path.Combine(root, "run-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N")[..6]);
var store = new Store(Path.Combine(run, "workspace"));
store.Author = "Тестировщик"; store.SetSetting("organization", "Тестовая организация");
var results = new List<string>();
void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
void Reject(Action action, string message) { try { action(); } catch (Exception ex) when (ex is InvalidOperationException or InvalidDataException or IOException) { return; } throw new Exception("Ожидался отказ: " + message); }
void Test(string name, Action action) { try { action(); results.Add("PASS " + name); Console.WriteLine(results[^1]); } catch (Exception ex) { results.Add("FAIL " + name + ": " + ex); Console.WriteLine(results[^1]); } }
if(args.Skip(1).Contains("--solution-audit-only")){
    SecuritySolutionEligibilityTests.Run(run,Test,Check,Reject);File.WriteAllLines(Path.Combine(root,"results.txt"),results);Environment.ExitCode=results.Any(r=>r.StartsWith("FAIL"))?1:0;return;
}
if(args.Skip(1).Contains("--protection-only")){
    SecuritySolutionEligibilityTests.Run(run,Test,Check,Reject);RemediationAdviceTests.Run(run,Test,Check,Reject);ComplianceTests.Run(run,Test,Check,Reject);AutomaticComplianceTests.Run(run,Test,Check,Reject);
    File.WriteAllLines(Path.Combine(root,"results.txt"),results);Environment.ExitCode=results.Any(r=>r.StartsWith("FAIL"))?1:0;return;
}
if(args.Skip(1).Contains("--normative-only")){
    NormativeLibraryTests.Run(run,Test,Check,Reject);ReferenceTests.Run(run,Test,Check,Reject);ComplianceTests.Run(run,Test,Check,Reject);
    File.WriteAllLines(Path.Combine(root,"results.txt"),results);Environment.ExitCode=results.Any(r=>r.StartsWith("FAIL"))?1:0;return;
}
if(args.Skip(1).Contains("--navigation-only")){
    WorkspaceNavigationTests.Run(run,Test,Check,Reject);UsabilityTests.Run(run,Test,Check,Reject);OrganizationTests.Run(run,Test,Check,Reject);InformationSystemsTests.Run(run,Test,Check,Reject);PublicationTests.Run(run,Test,Check,Reject);
    File.WriteAllLines(Path.Combine(root,"results.txt"),results);Environment.ExitCode=results.Any(r=>r.StartsWith("FAIL"))?1:0;return;
}
if(args.Skip(1).Contains("--usability-only")){UsabilityTests.Run(run,Test,Check,Reject);File.WriteAllLines(Path.Combine(root,"results.txt"),results);Environment.ExitCode=results.Any(r=>r.StartsWith("FAIL"))?1:0;return;}
if(args.Skip(1).Contains("--industry360-only")){
    Industry360Tests.Run(run,Test,Check,Reject);File.WriteAllLines(Path.Combine(root,"results.txt"),results);Environment.ExitCode=results.Any(r=>r.StartsWith("FAIL"))?1:0;return;
}
if(args.Skip(1).Contains("--organizations-only")){OrganizationTests.Run(run,Test,Check,Reject);File.WriteAllLines(Path.Combine(root,"results.txt"),results);Environment.ExitCode=results.Any(r=>r.StartsWith("FAIL"))?1:0;return;}
if(args.Skip(1).Contains("--publication-only")){
    PublicationTests.Run(run,Test,Check,Reject);File.WriteAllLines(Path.Combine(root,"results.txt"),results);Environment.ExitCode=results.Any(r=>r.StartsWith("FAIL"))?1:0;return;
}
if(args.Skip(1).Contains("--systems-only")){
    InformationSystemsTests.Run(run,Test,Check,Reject);File.WriteAllLines(Path.Combine(root,"results.txt"),results);Environment.ExitCode=results.Any(r=>r.StartsWith("FAIL"))?1:0;return;
}
if(args.Skip(1).Contains("--changes-only")){
    ComplianceChangeTests.Run(run,Test,Check,Reject);ComplianceHistoryReviewTests.Run(run,Test,Check,Reject);File.WriteAllLines(Path.Combine(root,"results.txt"),results);Environment.ExitCode=results.Any(r=>r.StartsWith("FAIL"))?1:0;return;
}
if(args.Skip(1).Contains("--automatic-edge-only")){
    AutomaticComplianceMatrixTests.Run(run,(name,action)=>{if(name.StartsWith("Incomplete contradictory"))Test(name,action);},Check,Reject);
    File.WriteAllLines(Path.Combine(root,"results.txt"),results);Environment.ExitCode=results.Any(r=>r.StartsWith("FAIL"))?1:0;return;
}
if(args.Skip(1).Contains("--compliance-only")){
    ComplianceTests.Run(run,Test,Check,Reject);
    AutomaticComplianceTests.Run(run,Test,Check,Reject);
    AutomaticComplianceMatrixTests.Run(run,Test,Check,Reject);
    File.WriteAllLines(Path.Combine(root,"results.txt"),results);
    Console.WriteLine($"\n{results.Count(r=>r.StartsWith("PASS"))}/{results.Count} passed. Artifacts: {run}");
    Environment.ExitCode=results.Any(r=>r.StartsWith("FAIL"))?1:0;return;
}
if(args.Skip(1).Contains("--sector-only")){SectorCategorizationTests.Run(run,Test,Check,Reject);File.WriteAllLines(Path.Combine(root,"results.txt"),results);Environment.ExitCode=results.Any(r=>r.StartsWith("FAIL"))?1:0;return;}
if(args.Skip(1).Contains("--categorization-only")){CategorizationRulesTests.Run(run,Test,Check,Reject);File.WriteAllLines(Path.Combine(root,"results.txt"),results);Environment.ExitCode=results.Any(r=>r.StartsWith("FAIL"))?1:0;return;}
UsabilityTests.Run(run,Test,Check,Reject);
SectorCategorizationTests.Run(run,Test,Check,Reject);
CategorizationRulesTests.Run(run,Test,Check,Reject);
var obj = Workflow.New("objects", store); obj.Name = "АСУ «К5»; '); DROP TABLE records; --";
Test("SQLite CRUD, Unicode and parameter binding", () => { Workflow.Save(store, obj); Check(store.Find(obj.Id)?.Name == obj.Name, "Unicode roundtrip"); var again = new Store(store.Root); Check(again.Find(obj.Id) != null, "Persistence after reopen"); obj.Description = "Изменение"; Workflow.Save(store, obj); Check(store.History(obj.Id).Count == 2, "History snapshots"); });
Test("Reject empty object and unresolved references", () => { Reject(() => Workflow.Save(store, new Record { Module = "objects", Name = "", Organization = "Тест" }), "empty name"); var broken = Workflow.New("tasks", store, "missing"); broken.Name = "X"; Reject(() => Workflow.Save(store, broken), "missing object"); });
store.SaveMany(Templates.Catalogs(), "Тестовый справочник");
var cat = CategoryTestData.New( store, obj.Id);
cat.Questions.ForEach(q=>{q.Value="Тестовое значение по критерию комиссии";q.OverrideRationale="Тестовая имитация отраслевого основания для проверки агрегации";});
Test("Categorization cannot finish without commission and evidence", () => { Reject(() => Workflow.Save(store, cat, complete: true), "empty questionnaire"); cat.Fields["chair"] = "Председатель"; cat.Fields["members"] = "Член комиссии"; cat.Fields["orderNumber"] = "1"; cat.Fields["orderDate"] = "2026-01-01"; cat.Questions.ForEach(q => { q.Answer = "Не применимо"; q.Rationale = "Обосновано"; }); cat.Questions[0].Rationale = ""; Reject(() => Workflow.Save(store, cat, complete: true), "missing rationale"); cat.Questions[0].Rationale = "Обосновано"; });
Test("Category aggregation I > II > III, atomic object synchronization", () => { cat.Questions[0].Answer = "III"; cat.Questions[1].Answer = "II"; Check(Workflow.SuggestedCategory(cat) == "II", "II priority"); cat.Questions[2].Answer = "I"; Check(Workflow.SuggestedCategory(cat) == "I", "I priority"); cat.Questions[2].Answer = "Не применимо"; Workflow.Save(store, cat, complete: true); Check(store.Find(obj.Id)?.Category == "II", "Object category sync"); Check(store.Find(cat.Id)?.Status == "Завершено", "Completed state"); Check(store.Find(obj.Id)?.Get("categoryProcessId") == cat.Id, "Source link"); });
Test("Do not delete records referenced by another process", () => { Reject(() => store.Delete(store.Find(obj.Id)!), "object dependencies"); Reject(() => store.Delete(store.Find(cat.Id)!), "assigned category dependency"); });
var asset = Workflow.New("assets", store, obj.Id); asset.Name = "SRV-01"; Workflow.Save(store, asset);
var model = Workflow.New("threats", store, obj.Id);
Test("Scenario generator uses BDU relationships and is idempotent", () => { Reject(()=>Workflow.GenerateScenarios(store,model),"Asset mapping and scope required");asset.Fields["bduObjectCode"]="О.2";asset.Fields["bduComponentCodes"]="К.1.2.1";asset.Fields["bduMethodCodes"]="СП.1.1";Workflow.Save(store,asset);model.Fields["adversaryCodes"]="В.1";model.Fields["consequenceCodes"]="Н.2";model.Fields["threatCodes"]="УБИ.2";Check(Workflow.GenerateScenarios(store, model)>0, "Related scenarios");Check(Workflow.GenerateScenarios(store, model) == 0, "No duplicates");Check(model.Scenarios.All(s => s.AssetId == asset.Id&&s.ComponentCode=="К.1.2.1"&&s.ThreatCode=="УБИ.2"&&s.MethodCode.StartsWith("СП.")), "Explicit graph path"); Reject(() => Workflow.Save(store, model, complete: true), "Unrated scenarios"); model.Fields["adversary"] = "Нарушитель"; model.Fields["consequences"] = "Простой"; model.Scenarios.ForEach(s => { s.Relevance = "Актуальна"; s.Rationale = "Есть техническая возможность";if(s.Measure.Length==0)s.Measure="Дополнительная мера выбрана экспертом для теста"; }); Workflow.Save(store, model, complete: true); Check(store.Find(model.Id)?.Status == "Завершено", "Model completion"); Reject(() => store.Delete(asset), "Referenced asset"); });
var assessment = Workflow.New("compliance",store,obj.Id,automaticCompliance:false);
Test("Scenario generation rejects unknown scope without partial mutation",()=>{var extra=Workflow.New("assets",store,obj.Id);extra.Name="Неописанный актив";Workflow.Save(store,extra);var candidate=Workflow.New("threats",store,obj.Id);candidate.Fields=new(model.Fields);Reject(()=>Workflow.GenerateScenarios(store,candidate),"Unknown asset scope");Check(candidate.Scenarios.Count==0,"No partially generated scenarios");store.Delete(extra);candidate.Fields["threatCodes"]="УБИ.999";Reject(()=>Workflow.GenerateScenarios(store,candidate),"Unknown threat");Check(candidate.Scenarios.Count==0,"No invented threat");});
Test("Normative questionnaire cannot lose or replace a required criterion",()=>{var c=cat.Clone();c.Questions.RemoveAt(0);Reject(()=>Workflow.ValidateCompletion(c),"Missing required indicator");c=cat.Clone();c.Questions[0].CriterionI="Новый порог";Reject(()=>Workflow.ValidateCompletion(c),"Altered criterion");});
Test("Compliance calculation excludes NA and weights partial controls", () => { assessment.Controls = [new() { Code = "A", Name = "A", State = "Реализовано", Evidence = "Акт" }, new() { Code = "B", Name = "B", State = "Частично", Evidence = "Не полностью", Recommendation = "Внедрить" }, new() { Code = "C", Name = "C", State = "Не реализовано", Evidence = "Нет" }, new() { Code = "D", Name = "D", State = "Не применимо", Evidence = "Обосновано" }]; Check(Workflow.CompliancePercent(assessment) == 50, "Expected 50%"); Workflow.Save(store, assessment); });
Test("Remediation task creation is atomic and duplicate-safe", () => { Check(Workflow.CreateRemediationTasks(store, assessment) == 2, "Two gaps"); Check(Workflow.CreateRemediationTasks(store, assessment) == 0, "No duplicate tasks"); Check(store.All("tasks").Count == 2, "Two persisted tasks"); Check(store.All("tasks").All(t => t.ObjectId == obj.Id && t.Get("sourceId") == assessment.Id), "Task relations"); });
Test("Tasks require completion result, completion does not rewrite assessment", () => { var task = store.All("tasks")[0]; Reject(() => Workflow.Save(store, task, complete: true), "Missing result"); task.Fields["result"] = "Исправлено, требуется повторная проверка"; Workflow.Save(store, task, complete: true); Check(store.Find(task.Id)?.Status == "Выполнена", "Task state"); Check(store.Find(assessment.Id)!.Controls.Count(c => c.State == "Реализовано") == 1, "Assessment remains expert controlled"); });
Test("Assessment cannot finish with missing evidence", () => { Workflow.ApplyBaseline(store,assessment,"II");assessment.Controls.ForEach(c=>{c.State="Реализовано";c.Evidence="Акт проверки";});assessment.Controls[0].Evidence = ""; Reject(() => Workflow.Save(store, assessment, complete: true), "Missing evidence"); assessment.Controls[0].Evidence = "Акт 1"; Workflow.Save(store, assessment, complete: true); Check(store.Find(assessment.Id)?.Status == "Завершено", "Finished assessment"); });
var attachmentPath = Path.Combine(run, "Протокол.txt"); File.WriteAllText(attachmentPath, "Содержимое вложения ✓", Encoding.UTF8);
Test("Attachments are copied, hashed and protected from path traversal", () => { var a = store.AddFile(attachmentPath); store.VerifyFile(a); obj = store.Find(obj.Id)!; obj.Attachments.Add(a); Workflow.Save(store, obj); Check(a.Size > 0 && a.Hash.Length == 64, "SHA256"); Reject(() => store.ResolveFile(new Attachment { RelativePath = "../escape.txt" }), "Traversal path"); File.AppendAllText(store.ResolveFile(a), "tamper"); Reject(() => store.VerifyFile(a), "Hash mismatch"); File.Copy(attachmentPath, store.ResolveFile(a), true); });
Test("CSV supports Cyrillic, delimiters, quotes, multiline and safe formulas", () => { var csv = "Наименование;Описание\r\n\"АСУ;К5\";\"Строка 1\nСтрока \"\"2\"\"\"\r\n"; var rows = Transfer.ParseCsv(csv); Check(rows.Count == 2 && rows[1][0] == "АСУ;К5" && rows[1][1].Contains("\"2\""), "Multiline parsing"); Check(Transfer.CsvCell("  =HYPERLINK(1)").StartsWith("\"'"), "Formula neutralization"); Reject(() => Transfer.ParseCsv("A;B\n\"unclosed"), "Unclosed quote"); var file = Path.Combine(run, "tasks.csv"); Transfer.Export(file, store.All("tasks"), store); var imported = Transfer.ReadCsv(file, "tasks", store); Check(imported.Count == 2, "CSV reimport"); Check(imported.All(t => t.ObjectId == obj.Id), "CSV object relations"); });
Test("DOCX reports contain valid OOXML, Unicode, category, threats and gaps", () => { foreach (var type in Reports.Types) { var data = Reports.Build(store, store.Find(obj.Id), type); var path = Path.Combine(run, type + ".docx"); Reports.Docx(path, data); using var zip = ZipFile.OpenRead(path); Check(zip.GetEntry("[Content_Types].xml") != null, "Content types"); using var reader = new StreamReader(zip.GetEntry("word/document.xml")!.Open()); var xml = XDocument.Parse(reader.ReadToEnd()); Check(xml.ToString().Contains(obj.Name.Replace("&", "&amp;")) || xml.Root!.Value.Contains(obj.Name), "Cyrillic object name"); Check(zip.GetEntry("word/styles.xml") != null, "Styles"); } });
var backup = Path.Combine(run, "backup.zip");
Test("Backup/restore preserves records and attachments and saves recovery archive", () => { Transfer.Backup(store, backup); int count = store.All().Count; var changed = store.Find(obj.Id)!; changed.Name = "Повреждённое имя для теста"; Workflow.Save(store, changed); Transfer.Restore(store, backup); Check(store.Find(obj.Id)?.Name == obj.Name, "Restore record"); Check(store.All().Count == count, "Record count"); store.VerifyFile(store.Find(obj.Id)!.Attachments[0]); Check(Directory.GetFiles(store.Root, "before-restore-*.zip").Length == 1, "Recovery backup"); });
Test("Corrupt / malicious archives fail without modifying active records", () => { var before = store.Find(obj.Id)!.Name; var corrupt = Path.Combine(run, "bad.zip"); using (var z = ZipFile.Open(corrupt, ZipArchiveMode.Create)) { using var w = new StreamWriter(z.CreateEntry("manifest.json").Open()); w.Write("{\"Application\":\"Kii.Desktop\",\"Version\":1}"); } Reject(() => Transfer.Restore(store, corrupt), "Missing database"); Check(store.Find(obj.Id)?.Name == before, "Unmodified data"); var traversal = Path.Combine(run, "traversal.zip"); using (var z = ZipFile.Open(traversal, ZipArchiveMode.Create)) { using (var w = new StreamWriter(z.CreateEntry("manifest.json").Open())) w.Write("{\"Application\":\"Kii.Desktop\",\"Version\":1}"); using var x = new StreamWriter(z.CreateEntry("../escape.txt").Open()); x.Write("bad"); } Reject(() => Transfer.Restore(store, traversal), "Traversal archive"); Check(!File.Exists(Path.Combine(store.Root, "escape.txt")), "No escaped file"); });
Test("Deadline state respects completion and current date", () => { var t = new Record { Due = DateTime.Today.AddDays(-1), Status = "В работе" }; Check(t.IsOverdue, "Overdue"); t.Status = "Выполнена"; Check(!t.IsOverdue, "Completed not overdue"); t.Due = DateTime.Today; t.Status = "Новая"; Check(!t.IsOverdue, "Today not overdue"); });
NormativeLibraryTests.Run(run,Test,Check,Reject);
WorkspaceNavigationTests.Run(run,Test,Check,Reject);
SecuritySolutionEligibilityTests.Run(run,Test,Check,Reject);
RemediationAdviceTests.Run(run,Test,Check,Reject);
ReferenceTests.Run(run,Test,Check,Reject);
ComplianceTests.Run(run,Test,Check,Reject);
AutomaticComplianceTests.Run(run,Test,Check,Reject);
AutomaticComplianceMatrixTests.Run(run,Test,Check,Reject);
ComplianceChangeTests.Run(run,Test,Check,Reject);if(!args.Skip(1).Contains("--skip-history-review"))ComplianceHistoryReviewTests.Run(run,Test,Check,Reject);
OrganizationTests.Run(run,Test,Check,Reject);
PublicationTests.Run(run,Test,Check,Reject);
AssetTests.Run(run,Test,Check,Reject);
InformationSystemsTests.Run(run,Test,Check,Reject);
Industry360Tests.Run(run,Test,Check,Reject);
File.WriteAllLines(Path.Combine(root, "results.txt"), results);
Console.WriteLine($"\n{results.Count(r => r.StartsWith("PASS"))}/{results.Count} passed. Artifacts: {run}");
Environment.ExitCode = results.Any(r => r.StartsWith("FAIL")) ? 1 : 0;
