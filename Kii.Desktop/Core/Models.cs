using System.Text.Json.Serialization;

namespace Kii.Core;

public sealed class Record
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Module { get; set; } = "objects";
    public string Name { get; set; } = "";
    public string Status { get; set; } = "Черновик";
    public string Organization { get; set; } = "";
    public string OrganizationId { get; set; } = "";
    public string Owner { get; set; } = "";
    public string ObjectId { get; set; } = "";
    public string Category { get; set; } = "";
    public string Type { get; set; } = "";
    public string Description { get; set; } = "";
    public DateTime? Due { get; set; }
    public DateTime Created { get; set; } = DateTime.Now;
    public DateTime Updated { get; set; } = DateTime.Now;
    public Dictionary<string, string> Fields { get; set; } = new();
    [JsonIgnore] public string KiiReasonsText {get;set;}="";
    [JsonIgnore] public string SystemName {get;set;}="";
    [JsonIgnore] public bool HasCriticalProcess {get;set;}
    public List<CatalogLink> Links { get; set; } = new();
    public List<Question> Questions { get; set; } = new();
    public List<Scenario> Scenarios { get; set; } = new();
    public List<Control> Controls { get; set; } = new();
    public List<ComplianceRevision> ComplianceHistory { get; set; } = new();
    public List<ComplianceArchivedControl> ComplianceArchive { get; set; } = new();
    public Dictionary<string,string> ComplianceInputs { get; set; } = new();
    public List<Attachment> Attachments { get; set; } = new();
    public List<Comment> Comments { get; set; } = new();
    [JsonIgnore] public string ShortId => Id[..8].ToUpperInvariant();
    [JsonIgnore] public string DueText => Due?.ToString("dd.MM.yyyy") ?? "—";
    [JsonIgnore] public string UpdatedText => Updated.ToString("dd.MM.yyyy HH:mm");
    [JsonIgnore] public bool IsOverdue => Due?.Date < DateTime.Today && !Modules.IsClosed(Status);
    [JsonIgnore] public string Deadline => IsOverdue ? "Просрочено · " + DueText : DueText;
    [JsonIgnore] public string CategoryText => string.IsNullOrEmpty(Category) ? "Не определена" : Category;
    [JsonIgnore] public string ProgressText => Module switch {
        "categories" => $"{CategoryText} · {Questions.Count(q => q.Answer != "Не оценено")}/{Questions.Count}",
        "threats" => $"{Scenarios.Count(s => s.Relevance == "Актуальна")} актуальных",
        "compliance" when ComplianceSelection.Automatic(this)&&Get("regAutoPending").Length>0 => "Нужны сведения",
        "compliance" => Controls.Count == 0 ? "Нет мер" : $"{Workflow.CompliancePercent(this):0}%",
        _ => "—"
    };
    public string Get(string key, string fallback = "") => Fields.GetValueOrDefault(key, fallback);
    [JsonIgnore] public string Code => Get("code");
    [JsonIgnore] public string Edition => Get("edition");
    [JsonIgnore] public string Provenance => Get("sourceNature") switch { "OfficialExport"=>"Официальная выгрузка", "LegalReproduction"=>"Текст НПА · публикация копии", "BDUPublicCopy"=>"Копия БДУ · требуется сверка", _=>"Локальная запись" };
    public override string ToString() => Name;
    public Record Clone() {var copy=System.Text.Json.JsonSerializer.Deserialize<Record>(System.Text.Json.JsonSerializer.Serialize(this))!;copy.HasCriticalProcess=HasCriticalProcess;return copy;}
}
public sealed class Question
{
    public CalculationTrace? Calculation {get;set;}
    public List<CalculationTrace> CalculationHistory {get;set;}=[];
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Group { get; set; } = "";
    public string Indicator { get; set; } = "";
    public string Value { get; set; } = "";
    public string Answer { get; set; } = "Не оценено";
    public string Rationale { get; set; } = "";
    public string Code { get; set; } = "";
    public string CriterionIII { get; set; } = "";
    public string CriterionII { get; set; } = "";
    public string CriterionI { get; set; } = "";
    public string SourceId { get; set; } = "";
    public string Edition { get; set; } = "";
    public string Notes { get; set; } = "";
    public string NumericIII { get; set; } = "";
    public string NumericII { get; set; } = "";
    public string NumericI { get; set; } = "";
    public string OverrideRationale { get; set; } = "";
    public string SourceUrl { get; set; } = "";
    public string SourceSha256 { get; set; } = "";
    public string SectorBasis {get;set;}="";
    public string SectorDisposition {get;set;}="";
    public string SectorCalculation {get;set;}="";
    public string SectorData {get;set;}="";
    public string SectorExclusionBasis {get;set;}="";
    public bool SectorNeedsReview {get;set;}
    public bool SectorAutoExcluded {get;set;}
    [JsonIgnore] public string SectorReviewText=>SectorNeedsReview?"Требуется":"Не требуется";
    [JsonIgnore] public string CriteriaText => $"III: {CriterionIII}\nII: {CriterionII}\nI: {CriterionI}";
}
public sealed class Scenario
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string AssetId { get; set; } = "";
    public string Asset { get; set; } = "";
    public string Component { get; set; } = "";
    public string ThreatCode { get; set; } = "";
    public string Threat { get; set; } = "";
    public string Group { get; set; } = "";
    public string Method { get; set; } = "";
    public string Consequence { get; set; } = "";
    public string Measure { get; set; } = "";
    public string Relevance { get; set; } = "Не оценено";
    public string Rationale { get; set; } = "";
    public string ComponentCode { get; set; } = "";
    public string MethodCode { get; set; } = "";
    public string AdversaryCode { get; set; } = "";
    public string ConsequenceCode { get; set; } = "";
    public string MeasureCodes { get; set; } = "";
    public string CatalogVersion { get; set; } = "";
    public string CatalogSha256 { get; set; } = "";
    public string Provenance { get; set; } = "";
}
public sealed class Control
{
    public List<EvidenceReference> EvidenceFiles {get;set;}=[];
    [JsonIgnore] public string EvidenceSummary=>string.Join("\n",EvidenceFiles.Select(e=>e.Name+" · "+e.Version));
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Code { get; set; } = "";
    public string Domain { get; set; } = "";
    public string Name { get; set; } = "";
    public string State { get; set; } = "Не оценено";
    public string Evidence { get; set; } = "";
    public string Recommendation { get; set; } = "";
    public string SourceId { get; set; } = "";
    public string Edition { get; set; } = "";
    public string BaselineCategories { get; set; } = "";
    public string SourceUrl { get; set; } = "";
    public string SourceSha256 { get; set; } = "";
    public string RequirementKey { get; set; } = "";
    public List<RequirementReference> Requirements { get; set; } = new();
    [JsonIgnore] public string NormativeSources => string.Join("; ", Requirements.Select(r=>r.SourceTitle+" · "+r.Code));
    [JsonIgnore] public string NormativeText => string.Join("\n\n",Requirements.Select(r=>r.SourceTitle+" · "+r.Code+" · "+r.Edition+"\n"+r.Text+"\n"+r.Url));
}
public sealed class CatalogLink
{
    public string Relation { get; set; } = "";
    public string TargetId { get; set; } = "";
    public string Code { get; set; } = "";
    public string SourceId { get; set; } = "";
    public string TargetUrl { get; set; } = "";
}
public sealed class Attachment
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    public string RelativePath { get; set; } = "";
    public string Hash { get; set; } = "";
    public long Size { get; set; }
    public DateTime Added { get; set; } = DateTime.Now;
    [JsonIgnore] public string SizeText => Size > 1048576 ? $"{Size / 1048576d:0.0} МБ" : $"{Math.Max(1, Size / 1024d):0} КБ";
}
public sealed class Comment
{
    public DateTime Date { get; set; } = DateTime.Now;
    public string Author { get; set; } = "";
    public string Text { get; set; } = "";
}
public sealed record Audit(long Id, string RecordId, string Module, string Name, string Action, string Author, string Date, string Details);
public sealed record ModuleDef(string Key, string Title, string Icon, string Description);
public static class Modules
{
    public static readonly ModuleDef[] All = [
        new("dashboard", "Обзор", "\uE80F", "Рабочее пространство управления КИИ"),
        new("organizations", "Организации", "\uE821", "Организации, реквизиты и связанные объекты КИИ"),
        new("systems", "Информационные системы", "\uE772", "Все ИС, АСУ и ИТКС организации, их состав, назначение и требования защиты"),
        new("objects", "Объекты КИИ", "\uE7F4", "Перечень объектов критической информационной инфраструктуры"),
        new("processes", "Критические процессы", "\uE8AB", "Бизнес-процессы и их связь с объектами инфраструктуры"),
        new("assets", "Активы", "\uE950", "Оборудование, программы, сети, информация, сервисы и другие ресурсы"),
        new("categories", "Категорирование", "\uE9D9", "Основание, комиссия, расчёт последствий, решение и направление сведений"),
        new("threats", "Моделирование угроз", "\uE83D", "Область оценки, сценарии угроз и меры защиты"),
        new("compliance", "Оценка соответствия", "\uE9D5", "Проверка мер безопасности и план устранения несоответствий"),
        new("tasks", "Задачи", "\uE73A", "Сроки, ответственные и результаты выполнения"),
        new("evidence", "Библиотека документов", "\uE8B7", "Подтверждающие документы организации, версии, сроки действия и применение к системам"),
        new("reports", "Формирование документов", "\uE8A5", "Формирование документов по данным рабочего пространства"),
        new("catalogs", "Справочники", "\uE82D", "Нормативные тексты, критерии, меры и классификаторы БДУ с происхождением данных"),
        new("audit", "Журнал событий", "\uE81C", "История изменений локального рабочего пространства"),
        new("settings", "Настройки", "\uE713", "Профиль, резервные копии и сведения о приложении")
    ];
    public static bool Available(string key)=>key=="documents"||All.Any(m=>m.Key==key);
    public static ModuleDef Of(string key) => All.FirstOrDefault(m => m.Key == key) ?? new(key, "Поиск", "\uE721", "Результаты поиска по всем реестрам");
    public static bool IsClosed(string s) => s is "Завершено" or "Закрыт" or "Выполнена" or "Отменена" or "Архив";
    public static string[] Statuses(string module) => module switch {
        "objects" or "systems" or "assets" or "processes" => ["Активен", "Планируется", "На обслуживании", "Архив"],
        "organizations" => ["Активен", "Архив"],
        "evidence" => ["Черновик", "Действует", "Архив"],
        "categories" => ["Черновик", "В работе", "Завершено"],
        "threats" => ["Черновик", "Моделирование", "Завершено"],
        "compliance" => ["Черновик", "Оценка", "Устранение несоответствий", "Завершено"],
        "tasks" => ["Новая", "В работе", "На проверке", "Выполнена", "Отменена"],
        _ => ["Активен", "Архив"]
    };
    public static readonly string[] AssetTypes = ["Сервер", "Рабочая станция", "Ноутбук", "Виртуальная машина", "Контейнер", "Сетевое устройство", "Принтер / МФУ", "Телефон / VoIP", "Мобильное устройство", "Система хранения данных", "Съёмный носитель", "Интерфейс удалённого управления", "Устройство интернета вещей", "Обеспечивающая система", "Линия связи", "ПЛК", "Датчик / исполнительное устройство", "Промышленное оборудование", "Операционная система", "Системное ПО", "Гипервизор", "СУБД", "Приложение", "Прикладное ПО", "Микросервис", "Информационная система", "Средство защиты", "Информационный ресурс", "База данных", "Набор данных", "Документ / архив", "Облачный сервис", "Услуга", "Помещение / площадка", "Должность / роль", "Другое"];
    public static readonly string[] Sectors = ["Транспорт", "Энергетика", "Здравоохранение", "Наука", "Связь", "Банковская сфера", "Финансовый рынок", "ТЭК", "Атомная энергетика", "Оборонная промышленность", "Ракетно-космическая промышленность", "Горнодобывающая промышленность", "Металлургическая промышленность", "Химическая промышленность", "Государственная регистрация прав на недвижимость", "Иная сфера"];
    public static readonly string[] Answers = ["Не оценено", "Не применимо", "Без категории", "III", "II", "I",CategorizationRules.Skipped];
    public static readonly string[] ControlStates = ["Не оценено", "Реализовано", "Частично", "Не реализовано", "Не применимо"];
    public static readonly string[] Relevances = ["Не оценено", "Актуальна", "Неактуальна"];
}
