namespace Kii.Core;

public sealed record WorkStep(string Name,string State,string Detail,List<WorkIssue> Actions){public override string ToString()=>Name+" · "+State;}
public static class WorkRoute
{
    public static List<WorkStep> Build(Store store,Record obj)
    {
        if(obj.Module!="objects"||store.Find(obj.Id)?.OrganizationId!=obj.OrganizationId)throw new InvalidOperationException("Выберите сохранённую систему");
        var result=new List<WorkStep>();var org=store.Find(obj.OrganizationId);
        var orgFields=new[]{("inn","ИНН"),("phone","телефон"),("headName","ФИО руководителя"),("headPosition","должность руководителя"),("securityName","ФИО ответственного за безопасность"),("securityContact","контакт специалиста ИБ")};
        var orgIssues=org==null?new List<WorkIssue>{new("Выберите организацию системы",obj.Id,"objects","Основное")}:orgFields.Where(f=>org.Get(f.Item1).Length==0).Select(f=>WorkIssues.Field(org,f.Item1,"Организация: заполните "+f.Item2)).ToList();
        result.Add(new("1. Организация",orgIssues.Count==0?"Готово":"Нужны сведения",org?.Name??"Не выбрана",orgIssues.Count>0?orgIssues:[new("Открыть реквизиты организации",org?.Id??"","organizations","Реквизиты документов")]));
        var systemIssues=new[]{("address","адрес размещения"),("purpose","назначение"),("architecture","архитектура")}.Where(f=>obj.Get(f.Item1).Length==0).Select(f=>WorkIssues.Field(obj,f.Item1,"Система: заполните "+f.Item2)).ToList();
        result.Add(new("2. Описание системы",systemIssues.Count==0?"Готово":"Нужны сведения",obj.Type+" · "+obj.Name,systemIssues.Count>0?systemIssues:[new("Открыть карточку системы",obj.Id,"objects","Основное")]));
        var assets=store.All("assets").Where(a=>a.ObjectId==obj.Id&&a.OrganizationId==obj.OrganizationId&&a.Status!="Архив").ToList();
        result.Add(new("3. Состав и активы",assets.Count>0?"Внесён состав":"Не начато","Активов: "+assets.Count,[new("Добавить актив этой системы",CreateModule:"assets",ObjectId:obj.Id,OrganizationId:obj.OrganizationId),..assets.Take(12).Select(a=>new WorkIssue(a.Name,a.Id,"assets","Основное"))]));
        var kii=InformationSystems.IsKii(store,obj);var reasons=InformationSystems.Reasons(obj,store.All("processes"));
        result.Add(new("4. Основания отнесения к КИИ",kii?"Есть основания":obj.Get("isKii")=="Нет"?"Не отнесена":"Требует определения",string.Join("; ",reasons),[new("Уточнить критические процессы",obj.Id,"objects","Связи и состав"),new("Уточнить соответствие перечню №360-р",obj.Id,"objects","Характеристики системы","industryObjectType")]));
        if(kii){var cat=ObjectCategorization.SelectedProcess(store,obj);if(ObjectCategorization.Manual(obj))result.Add(new("5. Категорирование","Указано вручную",obj.CategoryText+" · "+obj.Get("manualCategoryBasis"),[new("Проверить основание и источник категории",obj.Id,"objects","Категория значимости")]));else AddProcess("5. Категорирование","categories",cat);}
        else result.Add(new("5. Категорирование","Не назначено","При отсутствии оснований КИИ процесс категорирования не запускается",[new("Проверить решение по системе",obj.Id,"objects","Основное")]));
        AddProcess("6. Модель угроз","threats",Form236.Process(store,obj,"threats"));AddProcess("7. Оценка соответствия","compliance",Form236.Process(store,obj,"compliance"));
        var gaps=store.All("tasks").Where(t=>t.ObjectId==obj.Id&&t.OrganizationId==obj.OrganizationId&&!Modules.IsClosed(t.Status)).OrderBy(t=>t.Due).ToList();result.Add(new("8. Устранение замечаний",gaps.Count==0?"Нет открытых задач":"В работе","Открытых задач: "+gaps.Count+"; просрочено: "+gaps.Count(t=>t.IsOverdue),gaps.Take(30).Select(t=>new WorkIssue(t.Name,t.Id,"tasks","Основное")).ToList()));
        var types=kii?new[]{"Сведения об объекте КИИ","Модель угроз","Оценка соответствия"}:new[]{"Модель угроз","Оценка соответствия"};var documentIssues=new List<WorkIssue>();foreach(var type in types)documentIssues.AddRange(Reports.Build(store,obj,type).NavigationIssues);
        var docs=store.All("documents").Where(d=>d.OrganizationId==obj.OrganizationId&&d.ObjectId==obj.Id).ToList();result.Add(new("9. Документы и направление",documentIssues.Count==0?"Можно формировать":"Нужны сведения","Сохранённых файлов: "+docs.Count+"; направлено: "+docs.Count(d=>DocumentFlow.State(d) is DocumentFlow.Sent or DocumentFlow.Accepted),documentIssues.DistinctBy(i=>(i.RecordId,i.Field,i.ControlId,i.QuestionCode,i.Message)).ToList()));
        return result;
        void AddProcess(string title,string module,Record? process){
            if(process==null){result.Add(new(title,"Не начато","Процесс ещё не создан",[new("Создать процесс «"+Modules.Of(module).Title+"»",CreateModule:module,ObjectId:obj.Id,OrganizationId:obj.OrganizationId)]));return;}
            var issues=new List<string>();try{Workflow.Validate(process,store);if(module=="categories")CategorizationRules.Validate(process,obj);if(module=="compliance")EvidenceLibrary.ValidateAssessment(store,process);Workflow.ValidateCompletion(process);}catch(InvalidOperationException e){issues.Add(e.Message);}
            result.Add(new(title,process.Status=="Завершено"&&issues.Count==0?"Завершено":"В работе",issues.Count>0?issues[0]:process.Status,[new("Открыть процесс",process.Id,module,"Основное"),new("Перейти к "+(module=="categories"?"опросному листу":module=="compliance"?"мерам защиты":"сценариям угроз"),process.Id,module,module=="categories"?"Опросный лист":module=="compliance"?"Проверка мер":"Сценарии угроз")]));
        }
    }
}
