using System.Text.Json;
using Kii.Core;

static class SecuritySolutionEligibilityTests
{
    public static void Run(string root,Action<string,Action> test,Action<bool,string> check,Action<Action,string> reject)
    {
        var date=new DateTime(2026,12,7);
        (Record A,Record O) Context(string category="I"){
            var o=new Record{Module="objects",OrganizationId="org",Category=category,Type="ИС",Fields=new(){{"regGis","Нет"},{"regPd","Нет"},{"regAsutp","Нет"},{"regCrypto","Нет"},{"regProtectionOs","Windows"}}};
            return(new Record{Module="compliance",OrganizationId=o.OrganizationId,ObjectId=o.Id,Fields=new(){{"regSelectionMode","Object"}}},o);
        }
        SecuritySolution Product(string id)=>RemediationAdvice.Solutions.Single(s=>s.Id==id);
        test("All recommended products have distinct offline audit cards and provenance",()=>{
            var pack=SecuritySolutionEligibility.Audit;
            check(pack.Products.Count==38&&pack.RegistersReviewed,"Whole catalog reviewed against dated primary register snapshots");
            check(pack.Products.Select(p=>p.Id).ToHashSet().SetEquals(RemediationAdvice.Solutions.Select(s=>s.Id)),"No missing or extra cards");
            check(pack.Products.All(p=>p.CheckedOn=="2026-12-07"&&p.SourceUrl.StartsWith("https://")&&p.AuditNote.Length>0),"Every fact has date, source and limitations");
            check(pack.Products.Where(p=>p.SourceAvailable).All(p=>p.SourceSha256.Length==64),"Saved publication hashes");
        });
        test("KII category I II III enforces class and trust 4 5 6 with stronger numeric classes accepted",()=>{
            foreach(var (category,max) in new[]{("I",4),("II",5),("III",6)}){
                var (a,o)=Context(category);var r=SecuritySolutionEligibility.Requirements(a,o);
                check(r.MaxProtectionClass==max&&r.MaxTrustLevel==max&&r.MaxSvtClass==5,"Category thresholds "+category);
                bool Match(int c,int t)=>SecuritySolutionEligibility.NumericMatch(r,new(){Scheme="САВЗ",ProtectionClass=c,TrustLevel=t});
                check(Match(max,max)&&Match(2,2)&&!Match(max+1,max)&&!Match(max,max+1)&&!Match(0,max)&&!Match(max,0),"Both parameters of same certificate required "+category);
                check(SecuritySolutionEligibility.NumericMatch(r,new(){Scheme="СВТ",ProtectionClass=5,TrustLevel=max}),"SVT has its own class scale");
                check(!SecuritySolutionEligibility.NumericMatch(r,new(){Scheme="СВТ",ProtectionClass=6,TrustLevel=max}),"SVT6 cannot satisfy significant KII");
            }
        });
        test("Strictest applicable GIS PD and industrial rules combine without treating SVT as SZI",()=>{
            var (a,o)=Context("III");o.Fields["regGis"]="ГИС";o.Fields["regGisClass"]="1";o.Fields["regPd"]="Да";o.Fields["regPdLevel"]="4";
            var r=SecuritySolutionEligibility.Requirements(a,o);check(r.MaxProtectionClass==4&&r.MaxSvtClass==5&&!r.Basis.Any(b=>b.Contains("№21")),"GIS1 stricter and PD in GIS follows GIS rules");
            o.Category="Без категории";o.Fields["regPd"]="Нет";r=SecuritySolutionEligibility.Requirements(a,o);
            check(r.MaxSvtClass==0&&!SecuritySolutionEligibility.NumericMatch(r,new(){Scheme="СВТ",ProtectionClass=5,TrustLevel=4}),"GIS72 does not invent an SVT threshold");
            o.Fields["regPd"]="Да";o.Fields["regGis"]="Нет";
            r=SecuritySolutionEligibility.Requirements(a,o);check(r.MaxProtectionClass==6&&r.MaxSvtClass==6,"PD4 SVT6 only when no stricter rule applies");
            o.Fields["regAsutp"]="Да";o.Fields["regAsutpClass"]="1";r=SecuritySolutionEligibility.Requirements(a,o);
            check(r.MaxProtectionClass==4&&r.MaxSvtClass==5,"Non-significant ASU class1");
        });
        test("Manual applicability and automatic object settings are distinct and copying does not alter baseline fingerprints",()=>{
            var (a,o)=Context();a.Fields["regSelectionMode"]="Manual";a.Fields["regGis"]="ГИС";a.Fields["regGisClass"]="1";
            check(SecuritySolutionEligibility.Requirements(a,o).Basis.Any(b=>b.Contains("№117")),"Manual scope");
            a.Fields["regSelectionMode"]="Object";check(!SecuritySolutionEligibility.Requirements(a,o).Basis.Any(b=>b.Contains("№117")),"Object scope");
            var before=ComplianceSelection.ObjectFingerprint(o);o.Fields["regCryptoClass"]="КС3";o.Fields["regProtectionOs"]="Linux";
            check(before==ComplianceSelection.ObjectFingerprint(o),"Product-selection metadata must not invalidate normative assessments");
            ComplianceProfiles.CopySettings(o,a);check(a.Get("regCryptoClass")=="КС3"&&a.Get("regProtectionOs")=="Linux","Manual copy keeps product settings");
        });
        test("Wrong object or organization is rejected and absent scope never proves applicability",()=>{
            var (a,o)=Context();var wrong=o.Clone();wrong.Id="wrong";reject(()=>SecuritySolutionEligibility.Check(Product("kcs"),a,wrong,"containers",date),"Different object");
            wrong=o.Clone();wrong.OrganizationId="other";reject(()=>SecuritySolutionEligibility.Check(Product("kcs"),a,wrong,"containers",date),"Different company");
            check(SecuritySolutionEligibility.Check(Product("kcs"),a,null,"containers",date).Decision!=SolutionDecision.Candidate,"No object");
            a.ObjectId="";check(SecuritySolutionEligibility.Check(Product("kcs"),a,o,"containers",date).Decision!=SolutionDecision.Candidate,"Unlinked assessment");
            a.ObjectId=o.Id;o.Fields["regGis"]="Неизвестный статус";check(SecuritySolutionEligibility.Check(Product("kcs"),a,o,"containers",date).Decision!=SolutionDecision.Candidate,"Invalid GIS value cannot erase uncertainty");
        });
        test("Known platform mismatch is excluded while unknown certification remains an explicit verification action",()=>{
            var (a,o)=Context();o.Fields["regProtectionOs"]="Linux";
            foreach(var id in new[]{"kes","secret-net"})check(SecuritySolutionEligibility.Check(Product(id),a,o,date:date).Decision==SolutionDecision.Excluded,"Windows endpoint excluded on Linux "+id);
            o.Fields["regProtectionOs"]="Windows";
            check(SecuritySolutionEligibility.Check(Product("kes"),a,o,"antivirus",date).Decision==SolutionDecision.Candidate,"Registry confirms trust2 for exact Windows antivirus");
            check(SecuritySolutionEligibility.Check(Product("scaner"),a,o,"vulnerability",date).Decision==SolutionDecision.VerifyApplicability,"TU certification cannot silently become a generic class4 certificate");
            check(SecuritySolutionEligibility.Check(Product("cyber-backup"),a,o,"availability",date).Decision==SolutionDecision.VerifyCertificate,"Unconfirmed renewal");
            foreach(var id in new[]{"solar-ddos","orion","strazh"})check(SecuritySolutionEligibility.Check(Product(id),a,o,date:date).Decision==SolutionDecision.Engineering,"Services and engineering separate "+id);
        });
        test("Crypto is selected by explicit FSB class rather than KII category or FSTEC number",()=>{
            var (a,o)=Context();o.Fields["regCrypto"]="Да";
            check(SecuritySolutionEligibility.Check(Product("csp"),a,o,"crypto",date).Decision==SolutionDecision.VerifyApplicability,"No class inferred from category I");
            o.Fields["regCryptoClass"]="КС3";check(SecuritySolutionEligibility.Check(Product("sterra"),a,o,"crypto",date).Certificate?.Number=="СФ/124-5054","Exact KS3 gateway certificate replaces aggregate group");
            o.Fields["regCryptoClass"]="КС3";
            check(SecuritySolutionEligibility.Check(Product("csp"),a,o,"crypto",date).Decision==SolutionDecision.Candidate,"Documented 3-Base candidate with stated class");
            o.Fields["regCryptoClass"]="КВ";
            check(SecuritySolutionEligibility.Check(Product("csp"),a,o,"crypto",date).Decision!=SolutionDecision.Candidate,"No unsupported KV edition");
            o.Fields["regCryptoClass"]="КС3";o.Fields["regCrypto"]="Нет";
            check(SecuritySolutionEligibility.Check(Product("csp"),a,o,"crypto",date).Decision!=SolutionDecision.Candidate,"Contradictory crypto scope");
            check(SecuritySolutionEligibility.Check(Product("csp"),a,o,"network",date).Decision!=SolutionDecision.Candidate,"FSB certificate cannot replace firewall certification");
        });
        test("Certificate expiry industrial constraints and unrelated functional profiles prevent automatic suitability",()=>{
            var (a,o)=Context();var s=Product("kcs");
            var valid=SecuritySolutionEligibility.Check(s,a,o,"containers",date);
            check(valid.Decision==SolutionDecision.Candidate&&valid.Certificate?.Number=="5122","Known class4 trust4 candidate");
            check(SecuritySolutionEligibility.Check(s,a,o,"access",date).Decision!=SolutionDecision.Candidate,"Container certificate not host access certificate");
            check(SecuritySolutionEligibility.Check(s,a,o,"containers",new DateTime(2031,10,24)).Decision!=SolutionDecision.Candidate,"Expired certificate");
            o.Fields["regAsutp"]="Да";check(SecuritySolutionEligibility.Check(s,a,o,"containers",date).Decision!=SolutionDecision.Candidate,"Industrial compatibility needs validation even if type is IS");
        });
        test("Every one of 38 products receives a category-specific audit with explicit unresolved conditions",()=>{
            var audit=new List<object>();
            foreach(var category in new[]{"I","II","III"}){
                var (a,o)=Context(category);o.Fields["regCrypto"]="Да";o.Fields["regCryptoClass"]="КС3";
                foreach(var product in RemediationAdvice.Solutions){
                    var result=SecuritySolutionEligibility.Check(product,a,o,date:date);
                    check(result.Summary.Length>0&&result.Requirements.MaxTrustLevel>0,"Explicit result for "+product.Id);
                    if(result.Decision==SolutionDecision.Candidate){
                        check(result.Certificate!=null&&DateTime.TryParse(result.Certificate.Until,out var until)&&until>=date,"Exact unexpired certificate facts for "+product.Id);
                        if(result.Certificate!.Authority=="ФСТЭК")check(SecuritySolutionEligibility.NumericMatch(result.Requirements,result.Certificate),"Class and trust match for "+product.Id);
                        else check(result.Certificate.CryptoClasses.Contains("КС3"),"Explicit crypto execution for "+product.Id);
                    }
                    audit.Add(new{product.Id,product.Name,Category=category,Result=result.Label,result.Summary,Certificate=result.Certificate?.Number,Source=product.SourceUrl,CheckedOn="2026-12-07",RegisterSnapshotsReviewed=true});
                }
            }
            check(audit.Count==114,"Every catalog card in all three KII categories");
            File.WriteAllText(Path.Combine(root,"security-solution-check.json"),JsonSerializer.Serialize(audit,new JsonSerializerOptions{WriteIndented=true}));
        });
        test("Recommendation matrix excludes incompatible products and all candidates meet their own certificate requirements",()=>{
            var rows=new List<object>();
            foreach(var category in new[]{"I","II","III"})foreach(var os in new[]{"Windows","Linux"}){
                var (a,o)=Context(category);o.Fields["regProtectionOs"]=os;
                foreach(var code in new[]{"ИАФ.1","АВЗ.1","МСЭ.1","СОВ.1","АНЗ.1","ОДТ.1","ЗКО.1","ЗПИ.1","ЗБД.1","ЗМУ.1"}){
                    var c=new Control{Code=code,Name="Техническая проверка",State="Частично"};
                    foreach(var option in RemediationAdvice.For(a,o,c,date).Where(x=>x.Solution!=null)){
                        var result=SecuritySolutionEligibility.Check(option.Solution!,a,o,option.Id.Split(':')[0],date);
                        check(result.CanUseInAdvice&&result.OptionKind==option.Kind,"Advice respects eligibility: "+option.Id);
                        if(result.Decision==SolutionDecision.Candidate)check(result.Certificate!=null&&SecuritySolutionEligibility.NumericMatch(result.Requirements,result.Certificate),"Candidate meets exact certificate");
                        if(os=="Linux")check(option.Solution!.Id is not ("kes" or "secret-net"),"Incompatible endpoints filtered");
                        rows.Add(new{category,os,code,product=option.Solution!.Id,result=result.Label});
                    }
                }
            }
            File.WriteAllText(Path.Combine(root,"protection-matrix.json"),JsonSerializer.Serialize(rows,new JsonSerializerOptions{WriteIndented=true}));
        });
        test("Expired unconfirmed suspended future and tampered certificates cannot enter recommendations",()=>{
            var (a,o)=Context();var fact=SecuritySolutionEligibility.Facts("kcs");var original=fact.Profiles.Single();
            foreach(var mutate in new Action<SolutionCertificate>[] {p=>p.RegistryStatus="Не найден",p=>p.RegistryStatus="Приостановлен",p=>p.Until="2026-12-06",p=>p.ValidFrom="2026-12-08",p=>p.RegistryCheckedOn="2026-12-08",p=>p.RegistrySha256="",p=>p.RegistrySourceUrl="https://example.com/",p=>p.SupportUntil="2026-12-06"}){
                var changed=JsonSerializer.Deserialize<SolutionCertificate>(JsonSerializer.Serialize(original))!;mutate(changed);fact.Profiles=[changed];
                try{var c=new Control{Code="ЗКО.1",Name="Защита контейнеров",State="Частично"};
                    check(!SecuritySolutionEligibility.Check(Product("kcs"),a,o,"containers",date).CanUseInAdvice,"Certificate gate");
                    check(!RemediationAdvice.For(a,o,c,date).Any(x=>x.Solution?.Id=="kcs"),"No verification-option loophole");
                }finally{fact.Profiles=[original];}
            }
            var access=new Control{Code="ИАФ.1",Name="Управление доступом",State="Частично"};var advice=RemediationAdvice.For(a,o,access,date);
            var dallas=advice.Single(x=>x.Solution?.Id=="dallas");check(dallas.Solution!.Certification.Contains("2945")&&!dallas.Solution.Certification.Contains("2720")&&!dallas.Title.Contains("8.0-К"),"Only valid Dallas C edition");
            check(!RemediationAdvice.For(a,o,new(){Code="ЗСВ.1",Name="Виртуализация",State="Частично"},date).Any(x=>x.Solution?.Id=="dallas-vi"),"Expired Dallas VI excluded");
            o.Fields["regCrypto"]="Да";o.Fields["regCryptoClass"]="КС3";var crypto=RemediationAdvice.For(a,o,new(){Code="СКЗИ.1",Name="Электронная подпись",State="Частично"},date);
            check(crypto.Single(x=>x.Solution?.Id=="vip-csp").Solution!.Certification.Contains("4702")&&crypto.All(x=>!x.Conditions.Contains("5651")),"Unlisted new certificate cannot supersede confirmed edition");
            check(crypto.Single(x=>x.Solution?.Id=="vip-csp").Title.Contains("КС3 · исполнения 3, 6"),"Only KS3 executions for a KS3 object");
        });
        test("Stale recommendation selection cannot bypass changed category platform scope or control",()=>{
            foreach(var change in new Action<Record,Record,Control>[] {(a,o,c)=>o.Category="III",(a,o,c)=>o.Fields["regProtectionOs"]="Linux",(a,o,c)=>o.Fields["regCryptoClass"]="КС3",(a,o,c)=>c.Name="Другой смысл"}){
                var (a,o)=Context();var c=new Control{Code="АВЗ.1",Name="Антивирус",State="Частично",Recommendation="Эксперт",Evidence="Акт"};
                var option=RemediationAdvice.For(a,o,c,date).First(x=>x.Solution!=null);change(a,o,c);
                reject(()=>RemediationAdvice.AddToPlan(c,[option],date,a,o),"Stale context");
                check(c.Recommendation=="Эксперт"&&c.Evidence=="Акт"&&c.State=="Частично","No partial mutation");
            }
            var (freshA,freshO)=Context();var gap=new Control{Code="АВЗ.1",Name="Антивирус",State="Частично"};var original=RemediationAdvice.For(freshA,freshO,gap,date).First(x=>x.Solution!=null);
            reject(()=>RemediationAdvice.AddToPlan(gap,[original],date),"Context is mandatory");
            RemediationAdvice.AddToPlan(gap,[original with{Steps="Покупать без проверки"}],date,freshA,freshO);
            check(!gap.Recommendation.Contains("Покупать без проверки"),"Only recalculated current action is persisted");
        });
    }
}
