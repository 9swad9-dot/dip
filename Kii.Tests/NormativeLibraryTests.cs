using Kii.Core;

static class NormativeLibraryTests
{
    public static void Run(string root,Action<string,Action> test,Action<bool,string> check,Action<Action,string> reject)
    {
        test("Normative library covers every bundled regulatory source and every application workflow",()=>{
            var docs=NormativeLibrary.Documents;var sources=docs.SelectMany(d=>d.Sources).Select(s=>s.Key).ToHashSet();
            foreach(var s in ReferenceCatalogs.Pack.Sources.Where(s=>s.Nature=="LegalReproduction"))check(sources.Contains("reference:"+s.Id),"Reference source "+s.Id);
            foreach(var s in ComplianceProfiles.Pack.Sources)check(sources.Contains("compliance:"+s.Id),"Compliance source "+s.Id);
            foreach(var a in SectorCategorization.Pack.Acts)check(docs.Any(d=>d.SectorId==a.Id&&d.Text==a.Text),"Complete sector text "+a.Id);
            foreach(var id in new[]{"fz187","pp127","fstec239","pp1762","fz58-current","calendar2026","calendar2027","tk112","form236","form236-amendment","threat-method-2021","industry360","industry1237"})check(docs.Any(d=>d.Id==id),"Additional workflow source "+id);
            foreach(var url in new[]{Form236.Publication,Industry360Catalog.Pack.PublicationUrl,Industry360Catalog.Pack.AmendmentUrl})check(docs.SelectMany(d=>d.Sources).Any(s=>s.Url==url||s.OriginalUrl==url),"Publication "+url);
            check(docs.Select(d=>d.Id).Distinct().Count()==docs.Count&&docs.All(d=>d.Text.Length>100&&d.Usage.Length>0&&d.Areas.Count>0),"Unique usable documents");
            check(docs.Single(d=>d.Id=="compliance-553").Sources.Count>=2&&docs.Single(d=>d.Id=="compliance-method-2026").Sources.Any(s=>s.RelativePath.EndsWith(".pdf")),"Annexes and official PDF retained");
            check(docs.Single(d=>d.Id=="pp1762").Text.Contains("Правительство Российской Федерации постановляет"),"Operative clauses outside publisher table markup retained");
            foreach(var row in Form236.Items)check(docs.Single(d=>d.Id=="form236").Text.Contains(row.Code),"Form text retains row "+row.Code);
        });
        test("All normative documents have complete offline text or every page of the original",()=>{
            var docs=NormativeLibrary.Documents;check(docs.All(d=>d.FullOffline),"No online-only records remain");
            check(docs.Single(d=>d.Id=="tk112").Text.Contains("Нерабочими праздничными днями"),"Complete statutory article included");
            foreach(var (id,count) in new[]{("industry360",176),("industry1237",2),("form236-amendment",5),("compliance-method-2026",187)}){
                var d=docs.Single(d=>d.Id==id);check(d.Pages.Count==count,"All original pages "+id);
                foreach(var page in d.Pages)check(File.Exists(NormativeLibrary.VerifiedSnapshot(new(){RelativePath=page.RelativePath,Sha256=page.Sha256})),"Verified offline page "+page.RelativePath);
            }
        });
        test("Every offline normative original is shipped unchanged and paths cannot escape the library",()=>{
            var sources=NormativeLibrary.Documents.SelectMany(d=>d.Sources).Where(s=>s.RelativePath.Length>0).ToList();
            check(sources.Count>50,"All source fragments retained");foreach(var s in sources)check(File.Exists(NormativeLibrary.VerifiedSnapshot(s)),"Verified source "+s.Key);
            foreach(var path in new[]{"../escape.html","normative-originals/../escape.html","normative-originals/..\\escape.html"})reject(()=>NormativeLibrary.SnapshotPath(new(){RelativePath=path}),"Unsafe source path");
            var original=sources.First();reject(()=>NormativeLibrary.VerifiedSnapshot(new(){RelativePath=original.RelativePath,Sha256=new string('0',64)}),"Altered source cannot open as original");
        });
        test("Document search supports numbers issuer areas full text and merged assessment references",()=>{
            var docs=NormativeLibrary.Documents;
            check(docs.Where(d=>NormativeLibrary.Matches(d,"ФСТЭК №21")).Select(d=>d.Id).SequenceEqual(new[]{"compliance-21"}),"Search by issuer and exact number");
            check(NormativeLibrary.Matches(docs.Single(d=>d.Id=="fstec239"),"239","Оценка соответствия"),"Scope filter");
            check(!NormativeLibrary.Matches(docs.Single(d=>d.Id=="fz187"),"187","Отраслевые особенности"),"Other scope excluded");
            var pd=docs.Single(d=>d.Id=="compliance-21");check(!NormativeLibrary.Matches(pd,"антивирус")&&NormativeLibrary.Matches(pd,"антивирус",fullText:true),"Full-text search is explicit");
            var assessment=new Record{Module="compliance",Controls=[new(){Requirements=[new(){SourceId="553-1"},new(){SourceId="553-2"},new(){SourceId="239"}]}]};
            check(NormativeLibrary.AssessmentReferences(docs.Single(d=>d.Id=="compliance-553"),assessment)==2&&NormativeLibrary.AssessmentReferences(docs.Single(d=>d.Id=="fstec239"),assessment)==1,"All merged references counted");
        });
    }
}
