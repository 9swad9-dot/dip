namespace Kii.Core;

public static class WorkingViews
{
    public static bool ControlMatches(Store store,Record assessment,Control c,string query,string state,string domain="",string source="")
    {
        if(domain.Length>0&&c.Domain!=domain||source.Length>0&&!c.Requirements.Any(r=>r.SourceTitle==source))return false;
        if(query.Trim().Length>0&&!string.Join(" ",c.Code,c.Name,c.Evidence,c.EvidenceSummary,c.Recommendation,c.NormativeText).Contains(query.Trim(),StringComparison.OrdinalIgnoreCase))return false;
        return state switch{
            "Нет подтверждения"=>string.IsNullOrWhiteSpace(c.Evidence)&&c.EvidenceFiles.Count==0,
            "Нужна повторная проверка"=>EvidenceLibrary.Issues(store,assessment,c).Count>0||c.State=="Не оценено"&&(c.Evidence.Length>0||c.EvidenceFiles.Count>0),
            "" or "Все состояния"=>true,
            _=>c.State==state};
    }
}
