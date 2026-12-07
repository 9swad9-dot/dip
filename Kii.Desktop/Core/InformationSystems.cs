namespace Kii.Core;

// Both registries use the same persistent record and identifiers.
public static class InformationSystems
{
    public const string Publication360="https://publication.pravo.gov.ru/document/0001202602260020";
    public const string Amendment360="https://publication.pravo.gov.ru/document/0001202605290092";
    public static bool Matches360(Record o)=>o.Get("industry360Match")=="Да"&&int.TryParse(o.Get("industry360Item"),out var n)&&n is >=1 and <=397&&n!=99&&!string.IsNullOrWhiteSpace(o.Get("industryObjectType"))&&!string.IsNullOrWhiteSpace(o.Get("industry360Basis"));
    public static List<string> Reasons(Record o,IEnumerable<Record> processes)
    {
        var reasons=new List<string>();if(o.Module!="objects")return reasons;
        if(o.Get("isKii")=="Да")reasons.Add("Отмечено пользователем как подлежащее категорированию");
        var ids=o.Get("processIds").Split(',',StringSplitOptions.RemoveEmptyEntries).ToHashSet();
        reasons.AddRange(processes.Where(p=>p.Module=="processes"&&p.OrganizationId==o.OrganizationId&&p.Category=="Критический"&&p.Status!="Архив"&&ids.Contains(p.Id)).Select(p=>"Критический процесс: "+p.Name));
        if(Matches360(o))reasons.Add("Типовой объект №360-р, пункт "+o.Get("industry360Item"));return reasons;
    }
    public static bool IsKii(Store store,Record o)=>Reasons(o,store.All("processes")).Count>0;
    public static void Refresh(Record o,IEnumerable<Record> processes){var ids=o.Get("processIds").Split(',',StringSplitOptions.RemoveEmptyEntries).ToHashSet();o.HasCriticalProcess=processes.Any(p=>p.Module=="processes"&&p.OrganizationId==o.OrganizationId&&p.Category=="Критический"&&p.Status!="Архив"&&ids.Contains(p.Id));}
    public static string EffectiveMark(Record o)=>o.Get("isKii")=="Да"||o.HasCriticalProcess||Matches360(o)?"Да":o.Get("isKii");
    public static void Validate(Record o)
    {
        Industry360Catalog.ValidateSelection(o);
        if(o.Get("industry360Match")=="Да"&&!Matches360(o))throw new InvalidOperationException("Для соответствия №360-р укажите действующий пункт перечня, наименование типового объекта и основание соответствия. Пункт 99 исключён изменениями №1237-р.");
        foreach(var key in new[]{"systemUsersCount","systemNodesCount"})if(o.Get(key).Length>0&&(!int.TryParse(o.Get(key),out var n)||n<0))throw new InvalidOperationException("Количество пользователей и узлов укажите целым неотрицательным числом.");
    }
}

public static class ObjectCategorization
{
    public static readonly string[] Categories=["I","II","III","Без категории"];
    public static bool Manual(Record o)=>o.Get("categorySource")=="Manual";
    public static string SourceText(Record o)=>o.Get("categorySource") switch{"Manual"=>"Вручную","Process"=>"Завершённое категорирование",_=>o.Get("categoryProcessId").Length>0?"Завершённое категорирование":o.Category.Length>0?"Ранее указанная категория":"Не определён"};
    public static List<Record> Completed(Store store,Record o)=>store.All("categories").Where(p=>p.ObjectId==o.Id&&p.OrganizationId==o.OrganizationId&&p.Status=="Завершено"&&Categories.Contains(p.Category)).OrderByDescending(p=>p.Get("completedAt")).ThenByDescending(p=>DateTime.TryParse(p.Get("catDecisionUpdated"),System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.RoundtripKind,out var decision)?decision:p.Updated).ToList();
    public static Record? SelectedProcess(Store store,Record o)
    {
        if(Manual(o))return null;
        if(o.Get("categorySource")=="Process"){
            var list=Completed(store,o);return o.Get("categoryProcessPinned")=="Да"?list.FirstOrDefault(p=>p.Id==o.Get("categoryProcessId")):list.FirstOrDefault();
        }
        var id=o.Get("categoryProcessId");return id.Length>0?store.Find(id) is {} p&&p.Module=="categories"&&p.ObjectId==o.Id&&p.OrganizationId==o.OrganizationId?p:null:store.All("categories").FirstOrDefault(p=>p.ObjectId==o.Id&&p.OrganizationId==o.OrganizationId);
    }
    public static void Resolve(Store store,Record o)
    {
        if(o.Module!="objects"||o.Get("categorySource").Length==0)return; // Existing records retain their confirmed value.
        if(Manual(o)){
            var value=o.Get("manualCategory");if(value.Length>0&&!Categories.Contains(value))throw new InvalidOperationException("Выберите I, II, III, «Без категории» или оставьте категорию неопределённой.");
            o.Category=value;o.Fields.Remove("categoryProcessId");o.Fields.Remove("categoryProcessPinned");if(value.Length>0)o.Fields["isKii"]="Да";return;
        }
        if(o.Get("categorySource")!="Process")throw new InvalidOperationException("Выберите источник категории значимости.");
        var process=SelectedProcess(store,o);
        if(process==null){if(o.Get("categoryProcessPinned")=="Да")throw new InvalidOperationException("Выберите завершённое категорирование этого объекта в той же организации.");o.Category="";o.Fields.Remove("categoryProcessId");return;}
        ApplyProcess(o,process);
    }
    static void ApplyProcess(Record o,Record p){o.Category=p.Category;o.Fields["categorySource"]="Process";o.Fields["categoryProcessId"]=p.Id;o.Fields["nextReview"]=p.Get("nextReview");o.Fields["isKii"]="Да";}
    public static void OnCompleted(Record o,Record process)
    {
        o.Fields["latestCompletedCategoryId"]=process.Id;
        if(Manual(o)||o.Get("categoryProcessPinned")=="Да"&&o.Get("categoryProcessId")!=process.Id)return;
        ApplyProcess(o,process);
    }
}
