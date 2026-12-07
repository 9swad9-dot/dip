namespace Kii.Core;
public static class Templates
{
    public static List<Record> Catalogs() => ReferenceCatalogs.Pack.Records.Select(r=>r.Clone()).ToList();
    public static List<Question> Questions() => ReferenceCatalogs.Pack.Records.Where(r=>r.Type=="Показатель").OrderBy(r=>r.Get("paragraph"),NaturalCodeComparer.Instance).Select(ReferenceCatalogs.QuestionFrom).ToList();
    public static List<Control> Controls() => ReferenceCatalogs.Pack.Records.Where(r=>r.Type=="Мера защиты").Select(ReferenceCatalogs.ControlFrom).ToList();
}
