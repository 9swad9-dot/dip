using System.IO.Compression;
using System.Text.Json;
using System.Xml.Linq;
using Kii.Core;

static class AutomaticComplianceMatrixTests
{
    static readonly string[] Kinds=["ИС","АСУ","ИТКС"];
    static readonly string[] Categories=["I","II","III","Без категории","Вне КИИ"];
    static readonly string[] Gis=["Нет","ГИС","Иная государственная ИС","Муниципальная ИС","Получатель ограниченной информации из ГИС"];
    // Independent decision oracle: explicit scope sets; it does not call selection/build helpers.
    static HashSet<string> Expected(string category,string gis,int pd,bool crypto,bool asu,bool attestation,bool tools){
        var ids=new HashSet<string>();var significant=category is "I" or "II" or "III";
        if(significant)ids.UnionWith(["239","235"]);
        if(gis!="Нет")ids.UnionWith(["117","method-2026"]);
        if(pd>0){ids.Add("1119");if(gis!="ГИС")ids.Add("21");if(crypto)ids.Add("378-annex");}
        if(asu&&!significant)ids.Add("31-current");
        if(gis is "ГИС" or "Иная государственная ИС"){ids.UnionWith(["297","547","548"]);if(crypto)ids.Add("321");}
        if(gis=="ГИС"||attestation)ids.Add("77");
        if(category!="Вне КИИ")ids.Add("547");if(significant)ids.Add("548");
        if(tools)ids.UnionWith(["553-1","553-2"]);return ids;
    }
    static void Facts(Record o,string kind,string category,string gis,int pd,bool crypto,bool asu,bool attestation,bool tools,int cls){
        o.Type=kind;o.Category=category=="Вне КИИ"?"Без категории":category;o.Fields["isKii"]=category=="Вне КИИ"?"Нет":"Да";
        o.Fields["regGis"]=gis;o.Fields["regGisClass"]=cls.ToString();o.Fields["regPd"]=pd>0?"Да":"Нет";o.Fields["regPdLevel"]=pd>0?pd.ToString():"";
        o.Fields["regCrypto"]=crypto?"Да":"Нет";o.Fields["regAsutp"]=asu?"Да":"Нет";o.Fields["regAsutpClass"]=cls.ToString();o.Fields["regAttestation"]=attestation?"Да":"Нет";o.Fields["regSopkaTools"]=tools?"Да":"Нет";
        o.Fields["regRationale"]="Утверждённое решение о применимости и классах №24";o.Fields["regAdditionalScope"]="Специальные основания проверены комиссией, дополнительных условий нет";
    }
    public static void Run(string root,Action<string,Action> test,Action<bool,string> check,Action<Action,string> reject){
        Store S(string suffix){var s=new Store(Path.Combine(root,"matrix-"+suffix));ReferenceCatalogs.Ensure(s);s.Author="Специалист";var org=Workflow.New("organizations",s);org.Name="Матрица "+suffix;org.Fields["headName"]="Богдан Колодезный";org.Fields["headPosition"]="Директор";Workflow.Save(s,org);Organizations.Select(s,org.Id);return s;}
        Record Obj(Store s){var o=Workflow.New("objects",s);o.Name="Совпадающее имя объекта";o.Owner="Ответственный";Facts(o,"ИС","III","Нет",0,false,false,false,false,3);Workflow.Save(s,o);return o;}
        string Json(Record a)=>JsonSerializer.Serialize(a);
        void Verify(Record o,Record a,HashSet<string> expected,string label){
            var ds=ComplianceSelection.Snapshot(o,a);var refs=a.Controls.SelectMany(c=>c.Requirements).ToList();var actual=refs.Select(r=>r.SourceId).ToHashSet();
            check(actual.SetEquals(expected),label+": exact sources "+string.Join(",",actual));
            check(refs.Count==refs.Select(r=>r.Id).Distinct().Count(),label+": unique clauses");
            check(a.Controls.Count==a.Controls.Select(c=>c.RequirementKey).Distinct().Count()&&a.Controls.Count==a.Controls.Select(c=>c.Id).Distinct().Count(),label+": unique shared checks");
            check(ds.Where(d=>d.Selected).Select(d=>d.SourceId).ToHashSet().SetEquals(expected),label+": explained selection");
            foreach(var d in ds){check(d.Ready&&d.Clauses==refs.Count(r=>r.SourceId==d.SourceId)&&d.Checks==a.Controls.Count(c=>c.Requirements.Any(r=>r.SourceId==d.SourceId)),label+": accurate coverage "+d.SourceId);check(d.Reason.Length>20&&d.Basis.Length>10&&d.Facts.Length>10,label+": explanation "+d.SourceId);}
            check(refs.All(r=>r.Text.Length>0&&r.Sha256.Length==64&&r.Url.StartsWith("https://")),label+": source wording and provenance");
            check(!actual.Contains("31-current")||!actual.Contains("239"),label+": no second ASU baseline");check(!actual.Contains("21")||a.Get("regGis")!="ГИС",label+": no second GIS PD baseline");
        }
        test("Automatic decision matrix covers 6000 IS ASU ITKS combinations with independent expected sources",()=>{
            var o=new Record{Module="objects",Id="matrix-object",OrganizationId="matrix-org"};var a=new Record{Module="compliance",ObjectId=o.Id,OrganizationId=o.OrganizationId};var frequency=new Dictionary<string,int>();int count=0;
            foreach(var kind in Kinds)foreach(var category in Categories)foreach(var gis in Gis)foreach(var pd in Enumerable.Range(0,5))foreach(var bits in Enumerable.Range(0,16)){
                bool crypto=(bits&1)!=0,asu=(bits&2)!=0,att=(bits&4)!=0,tools=(bits&8)!=0;Facts(o,kind,category,gis,pd,crypto,asu,att,tools,1+count%3);ComplianceProfiles.CopySettings(o,a);
                var expected=Expected(category,gis,pd,crypto,asu,att,tools);var ds=ComplianceSelection.Explain(o,a);string label=$"{kind}/{category}/{gis}/PD{pd}/{bits}";
                check(ds.Count==15&&ds.All(d=>d.Ready),label+": complete decisions");check(ds.Where(d=>d.Selected).Select(d=>d.SourceId).ToHashSet().SetEquals(expected),label+": decision mismatch");
                check(ds.All(d=>d.Status==(d.Selected?"Применяется":"Не применяется")),label+": correct displayed status");
                if(!asu)check(!ds.Single(d=>d.SourceId=="31-current").Reason.Contains("Для значимой АСУ ТП"),label+": no false ASU claim");
                if(gis=="Иная государственная ИС"&&!att)check(!ds.Single(d=>d.SourceId=="77").Reason.Contains("негосударственной"),label+": government status not contradicted");
                foreach(var id in expected)frequency[id]=frequency.GetValueOrDefault(id)+1;count++;
            }
            check(count==6000&&frequency.Count==15,"Full dimensions and all source groups");File.WriteAllText(Path.Combine(root,"automatic-matrix-decisions.json"),JsonSerializer.Serialize(new{Combinations=count,Types=Kinds,CategoryStates=Categories,GisStatuses=Gis,PdLevels=new[]{0,1,2,3,4},FlagCombinations=16,Coverage=frequency},new JsonSerializerOptions{WriteIndented=true}));
        });
        test("Automatic full requirement matrix verifies 375 sets with all classes levels and no duplicate obligations",()=>{
            var s=S("full");var o=Obj(s);var scenarios=new List<object>();var allIds=new HashSet<string>();
            foreach(var kind in Kinds)foreach(var category in Categories)foreach(var gis in Gis)foreach(var variant in Enumerable.Range(0,5)){
                bool crypto=variant%2==1,asu=variant>1,att=variant==4,tools=variant==3;int cls=1+(scenarios.Count+variant)%3;
                Facts(o,kind,category,gis,variant,crypto,asu,att,tools,cls);s.Save(o);var a=Workflow.New("compliance",s,o.Id);var expected=Expected(category,gis,variant,crypto,asu,att,tools);
                Verify(o,a,expected,kind+"/"+category+"/"+gis+"/"+variant);check(a.Get("regAutoPending")=="","No missing facts");ComplianceProfiles.Validate(s,a);
                var refs=a.Controls.SelectMany(c=>c.Requirements).ToList();allIds.UnionWith(refs.Select(r=>r.SourceId));
                if(expected.Contains("239")){var actual=refs.Where(r=>r.SourceId=="239").Select(r=>r.Id).ToHashSet();var wanted=ReferenceCatalogs.Pack.Records.Where(r=>r.Get("namespace")=="LAW239"||r.Get("namespace")=="FSTEC239"&&r.Get("baselineCategories").Split(',').Contains(category)).Select(r=>"239:"+r.Code).ToHashSet();check(actual.SetEquals(wanted),"Exact 239 category baseline and lifecycle clauses");}
                if(expected.Contains("21")){var actual=refs.Where(r=>r.SourceId=="21").Select(r=>r.Id).ToHashSet();var wanted=ComplianceProfiles.Pack.Requirements.Where(r=>r.SourceId=="21"&&(r.Code.StartsWith("п.")||r.Levels.Contains(variant.ToString()))).Select(r=>r.Id).ToHashSet();check(actual.SetEquals(wanted),"Exact PD baseline level");}
                if(expected.Contains("method-2026")){var actual=refs.Where(r=>r.SourceId=="method-2026").Select(r=>r.Id).ToHashSet();var wanted=ComplianceProfiles.Pack.Requirements.Where(r=>r.SourceId=="method-2026"&&(r.Code.StartsWith("3.")||r.Levels.Contains(cls.ToString()))).Select(r=>r.Id).ToHashSet();check(actual.SetEquals(wanted),"Exact modern class baseline");}
                if(expected.Contains("31-current")){var actual=refs.Where(r=>r.SourceId=="31-current").Select(r=>r.Id).ToHashSet();var wanted=ComplianceProfiles.Pack.Requirements.Where(r=>r.SourceId=="31-current"&&(r.Code.StartsWith("п.")||r.Levels.Contains(cls.ToString()))).Select(r=>r.Id).ToHashSet();check(actual.SetEquals(wanted),"Exact ASU class baseline");}
                check(!refs.Any(r=>r.SourceId=="1119"&&r.Code=="п.16")||variant==1,"1119 level conditions");check(!refs.Any(r=>r.SourceId=="378-annex"&&r.Code=="п.26")||variant==1,"378 level conditions");
                scenarios.Add(new{kind,category,gis,PdLevel=variant,crypto,asu,att,tools,Class=cls,Checks=a.Controls.Count,Clauses=refs.Count,Merged=refs.Count-a.Controls.Count,Sources=expected.Order().ToArray()});
                if(scenarios.Count%75==0)Console.WriteLine("Matrix sets checked: "+scenarios.Count+"/375");
            }
            check(scenarios.Count==375&&allIds.Count==15,"Every kind and all source groups covered");File.WriteAllText(Path.Combine(root,"automatic-matrix-requirements.json"),JsonSerializer.Serialize(new{Sets=scenarios.Count,Scenarios=scenarios},new JsonSerializerOptions{WriteIndented=true}));
        });
        test("Incomplete contradictory and obsolete automatic selections cannot hide missing facts",()=>{
            var s=S("incomplete");var o=Obj(s);int count=0;
            foreach(var kind in Kinds){
                foreach(var key in new[]{"regGis","regPd","regCrypto","regAsutp","regAttestation","regSopkaTools"}){
                    Facts(o,kind,"Без категории","Нет",0,false,false,false,false,3);o.Fields[key]="Не определено";s.Save(o);var a=Workflow.New("compliance",s,o.Id);check(a.Get("regAutoPending").Length>0,"Unknown "+kind+"/"+key);reject(()=>ComplianceProfiles.Validate(s,a),"unknown facts");count++;
                }
                foreach(var (gis,pd,asu,key) in new[]{("ГИС",0,false,"regGisClass"),("Нет",2,false,"regPdLevel"),("Нет",0,true,"regAsutpClass")})foreach(var value in new[]{"","0","5"}){
                    Facts(o,kind,"Без категории",gis,pd,true,asu,false,false,3);o.Fields[key]=value;s.Save(o);var a=Workflow.New("compliance",s,o.Id);check(a.Get("regAutoPending").Length>0,"Missing valid class/level");reject(()=>ComplianceProfiles.Validate(s,a),"invalid class/level");
                    var ds=ComplianceSelection.Snapshot(o,a);var target=key=="regGisClass"?"method-2026":key=="regAsutpClass"?"31-current":"21";var d=ds.Single(d=>d.SourceId==target);check(d.Status=="Нужны сведения"&&d.Clauses==0&&!d.Reason.Contains("выбран базовый набор")&&!d.Reason.Contains("применяется базовый набор класса"),"No claim that unresolved baseline is selected");check(ds.Where(x=>x.Selected&&!x.Ready).All(x=>!x.Reason.Contains("Включены требования")&&!x.Reason.Contains("выбран базовый набор")&&!x.Reason.Contains("применяется базовый набор класса")),"Pending sources do not claim requirements already included");count++;
                }
                Facts(o,kind,"III","Нет",0,false,false,false,false,3);o.Fields["isKii"]="Нет";s.Save(o);var conflict=Workflow.New("compliance",s,o.Id);check(conflict.Get("regAutoPending").Contains("противоречащие"),"Contradictory KII category detected");reject(()=>ComplianceProfiles.Validate(s,conflict),"contradictory card");count++;
            }
            Facts(o,"ИС","III","Нет",0,false,false,false,false,3);s.Save(o);var old=Workflow.New("compliance",s,o.Id);old.Fields.Remove("regSelectionRuleVersion");check(ComplianceSelection.Sync(s,old)&&old.Get("regSelectionRuleVersion")==ComplianceSelection.RuleVersion,"Old open decisions refreshed");old.Fields["compliancePackVersion"]="obsolete";check(ComplianceSelection.Sync(s,old)&&old.Get("compliancePackVersion")==ComplianceProfiles.Pack.Version,"Pack change invalidates sync cache");
            var historical=old.Clone();historical.Status="Завершено";historical.ObjectId="missing-object";var frozen=Json(historical);check(!ComplianceSelection.Sync(s,historical)&&Json(historical)==frozen,"Closed snapshot unchanged even when object link is missing");
            File.WriteAllText(Path.Combine(root,"automatic-matrix-missing.json"),JsonSerializer.Serialize(new{Cases=count,RefreshedRuleAndPackCache=true}));
        });
        test("Automatic assessments tasks explanations and signing documents remain isolated for IS ASU ITKS in two organizations",()=>{
            var s=S("organizations");var orgA=Organizations.ActiveId(s);var b=Workflow.New("organizations",s);b.Name="Другая организация";b.Fields["headName"]="Дмитрий Пучков";b.Fields["headPosition"]="Директор";Workflow.Save(s,b);var saved=new List<(Record Obj,Record Assessment,string Marker)>();
            foreach(var (org,marker) in new[]{(orgA,"A_ONLY"),(b.Id,"B_ONLY")})foreach(var kind in Kinds){
                Organizations.Select(s,org);var o=Obj(s);Facts(o,kind,marker=="A_ONLY"?"III":"Вне КИИ",marker=="A_ONLY"?"Нет":"ГИС",marker=="A_ONLY"?1:4,true,kind=="АСУ",false,marker=="B_ONLY",marker=="A_ONLY"?1:3);o.Fields["regRationale"]=marker+" решение";o.Fields["regAdditionalScope"]=marker+" специальные условия проверены";o.Fields["address"]=marker+" площадка";o.Fields["purpose"]=marker+" назначение";Workflow.Save(s,o);
                var a=Workflow.New("compliance",s,o.Id);a.Fields["docNumber"]=marker+"-"+kind;a.Fields["docDate"]="2026-12-04";foreach(var key in new[]{"basis","scope","method","adaptationRationale","reviewers","conclusion"})a.Fields[key]=marker+" утверждённые сведения";
                a.Controls.ForEach(c=>{c.State="Реализовано";c.Evidence=marker+" протокол";});a.Controls[0].State="Частично";a.Controls[0].Recommendation=marker+" устранить несоответствие";Workflow.Save(s,a);check(Workflow.CreateRemediationTasks(s,a)==1&&Workflow.CreateRemediationTasks(s,a)==0,"One own task without duplication");Workflow.Save(s,a,complete:true);saved.Add((o,a,marker));
            }
            var findings=new List<object>();foreach(var item in saved){
                Organizations.Select(s,item.Obj.OrganizationId);var foreign=saved.First(x=>x.Marker!=item.Marker);var broken=item.Assessment.Clone();broken.ObjectId=foreign.Obj.Id;string before=Json(broken);
                reject(()=>ComplianceSelection.Sync(s,broken),"closed foreign historical link");reject(()=>ComplianceSelection.Explain(foreign.Obj,broken),"foreign explanation");reject(()=>ComplianceSelection.Snapshot(foreign.Obj,broken),"foreign saved explanation");check(Json(broken)==before,"Foreign links rejected without mutation");
                broken.Id=Guid.NewGuid().ToString("N");broken.OrganizationId=foreign.Obj.OrganizationId;broken.ObjectId=item.Obj.Id;s.Save(broken);
                foreach(var type in new[]{"Оценка соответствия","План устранения несоответствий"}){
                    var report=Reports.Build(s,item.Obj,type,true);check(report.OrganizationId==item.Obj.OrganizationId,"Own legal entity");var body=string.Join("\n",report.Sections.SelectMany(x=>x.Rows).SelectMany(x=>x));check(body.Contains(item.Marker)&&!body.Contains(foreign.Marker),"Own facts and evidence only");
                    if(type=="Оценка соответствия"){var why=report.Sections.Single(x=>x.Heading=="Почему применяются нормативные документы");var ds=ComplianceSelection.Snapshot(item.Obj,item.Assessment);foreach(var d in ds)check(why.Rows.Any(row=>row[0]==d.Title&&row[1]==d.Status+". "+d.Reason&&row[2]==d.Facts+"\n"+d.Basis),"Report matches saved decisions");}
                    var path=Path.Combine(root,"matrix-"+item.Marker+"-"+item.Obj.Type+"-"+type+".docx");Reports.Docx(path,report);using var z=ZipFile.OpenRead(path);using var reader=new StreamReader(z.GetEntry("word/document.xml")!.Open());var xml=XDocument.Parse(reader.ReadToEnd());check(xml.Root!.Value.Contains(item.Marker)&&!xml.Root.Value.Contains(foreign.Marker),"Printed docx no foreign facts");
                }
                check(s.Visible("tasks").All(t=>t.OrganizationId==item.Obj.OrganizationId&&!t.Description.Contains(foreign.Marker)),"Own task scope");findings.Add(new{Type=item.Obj.Type,Organization=item.Marker,SigningDocuments=2,ForeignSnapshotsBlocked=true});
            }
            var intactB=saved.Where(x=>x.Marker=="B_ONLY").ToDictionary(x=>x.Assessment.Id,x=>Json(s.Find(x.Assessment.Id)!));var changed=saved.First(x=>x.Marker=="A_ONLY").Obj;Organizations.Select(s,changed.OrganizationId);changed.Fields["regPdLevel"]="4";Workflow.Save(s,changed);check(intactB.All(kv=>Json(s.Find(kv.Key)!)==kv.Value),"Card change cannot affect foreign completed assessments");
            File.WriteAllText(Path.Combine(root,"automatic-matrix-organizations.json"),JsonSerializer.Serialize(findings,new JsonSerializerOptions{WriteIndented=true}));
        });
    }
}
