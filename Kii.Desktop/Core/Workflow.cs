namespace Kii.Core;

public static class Workflow
{
    public static Record New(string module, Store store, string objectId = "",bool automaticCompliance=true)
    {
        if(!Modules.Available(module))throw new InvalidOperationException("Раздел недоступен.");
        bool generalSystem=module=="systems";if(generalSystem)module="objects";
        Organizations.Ensure(store);
        var r = new Record { Module = module, ObjectId = objectId, Owner = store.Author, Organization = store.Setting("organization", ""), Status = Modules.Statuses(module)[0] };
        if (store.Find(objectId) is { } obj) { r.Organization = obj.Organization; r.Owner = obj.Owner; }
        if(Organizations.IsBusiness(r))Organizations.Assign(store,r,store.Find(objectId)?.OrganizationId??Organizations.DefaultId(store));
        switch (module) {
            case "organizations":r.Organization="";r.Status="Активен";break;
            case "objects": r.Type = "ИС"; r.Fields["isKii"] = generalSystem?"Требует определения":"Да"; r.Fields["sector"] = generalSystem?"":"Транспорт"; break;
            case "assets": r.Type = "Сервер"; break;
            case "evidence":r.Type="Организационно-распорядительный документ";r.Status="Черновик";r.Fields["version"]="1";r.Fields["evidenceScope"]="Вся организация";break;
            case "processes": r.Category = "Критический"; break;
            case "categories":
                r.Name = "Категорирование";
                r.Questions = store.All("catalogs").Where(c => c.Type == "Показатель" && c.Status == "Активен"&&c.Get("namespace")=="PP127").OrderBy(c => c.Get("paragraph"),NaturalCodeComparer.Instance).Select(ReferenceCatalogs.QuestionFrom).ToList();
                if (r.Questions.Count == 0) r.Questions = Templates.Questions();
                r.Due = null; r.Fields["nextReview"] = DateTime.Today.AddYears(5).ToString("yyyy-MM-dd");CategorizationRules.Initialize(r,store.Find(objectId));break;
            case "threats": r.Name = "Модель угроз"; r.Due = DateTime.Today.AddDays(30); break;
            case "compliance":
                r.Name = "Оценка соответствия";
                r.Due = DateTime.Today.AddDays(30); r.Fields["profile"] = "Приказ ФСТЭК №239 · ред. 28.08.2024";
                if(automaticCompliance){r.Fields["regSelectionMode"]="Object";ComplianceSelection.Sync(store,r);}
                else {r.Fields["regSelectionMode"]="Manual";if(store.Find(objectId) is {} profileObject)ComplianceProfiles.CopySettings(profileObject,r);if(store.Find(objectId) is {Category:"I" or "II" or "III"} categorized) ApplyBaseline(store,r,categorized.Category);}
                break;
            case "tasks": r.Due = DateTime.Today.AddDays(14); r.Category = "Средняя"; r.Type = "Поручение"; break;
            case "catalogs": r.Type = "Мера защиты"; break;
        }
        if (!string.IsNullOrEmpty(objectId) && module is "categories" or "threats" or "compliance") r.Name += " · " + store.NameOf(objectId);
        if(module is "categories" or "threats" or "compliance")r.Fields["referencePackVersion"]=ReferenceCatalogs.Pack.Version;
        return r;
    }
    public static void ApplyBaseline(Store store,Record assessment,string category)
    {
        if(ComplianceProfiles.IsUnified(assessment))throw new InvalidOperationException("Обновите общий набор на вкладке «Применимость норм».");
        var old=assessment.Controls.GroupBy(c=>c.Code).ToDictionary(g=>g.Key,g=>g.First());
        var controls=ReferenceCatalogs.Baseline(store,category);
        foreach(var c in controls)if(old.TryGetValue(c.Code,out var before)){c.Id=before.Id;if(assessment.Get("baselineCategory")==category&&before.Name==c.Name&&before.Domain==c.Domain&&before.SourceSha256==c.SourceSha256&&before.Edition==c.Edition)c.State=before.State;c.Evidence=before.Evidence;c.EvidenceFiles=before.EvidenceFiles;c.Recommendation=before.Recommendation;}
        assessment.Controls=controls;
        assessment.Fields["baselineCodes"]=string.Join(',',controls.Select(c=>c.Code));
        assessment.Fields["baselineCategory"]=category;
        assessment.Fields["profile"]="Базовый набор №239 · категория "+category+" · ред. 28.08.2024";
        assessment.Fields["referencePackVersion"]=ReferenceCatalogs.Pack.Version;
    }
    public static double CompliancePercent(Record r)
    {
        var applicable = r.Controls.Where(c => c.State != "Не применимо").ToList();
        return applicable.Count == 0 ? 0 : applicable.Sum(c => c.State == "Реализовано" ? 1d : c.State == "Частично" ? .5 : 0) / applicable.Count * 100;
    }
    public static string SuggestedCategory(Record r)
    {
        if(CategorizationRules.Highest(r))return "I";
        if (r.Questions.Count == 0 || r.Questions.Any(q => q.Answer is "Не оценено" or CategorizationRules.Skipped)) return "Не определена";
        foreach (var rank in new[] { "I", "II", "III" }) if (r.Questions.Any(q => q.Answer == rank)||SectorCategorization.Floor(r)==rank) return rank;
        return "Без категории";
    }
    public static void Validate(Record r, Store store)
    {
        if(!Modules.Available(r.Module))throw new InvalidOperationException("Раздел недоступен.");
        if (string.IsNullOrWhiteSpace(r.Name)) throw new InvalidOperationException("Укажите наименование.");
        Organizations.Validate(r,store);
        if(r.Module=="assets")AssetSchema.Validate(r);
        if(r.Module=="evidence")EvidenceLibrary.Validate(store,r);
        if(r.Module=="objects")InformationSystems.Validate(r);
        if(r.Module=="categories")CategorizationRules.ValidateReferences(store,r);
        if(r.Module=="compliance")ValidateControlIds(r);
        if (r.Name.Length > 4000) throw new InvalidOperationException("Наименование должно содержать не более 4000 символов.");
        if (!Modules.Statuses(r.Module).Contains(r.Status) && r.Module!="documents") throw new InvalidOperationException("Выберите допустимый статус записи.");
        if (r.ObjectId.Length > 0 && store.Find(r.ObjectId)?.Module != "objects") throw new InvalidOperationException("Связанный объект КИИ не найден.");
        if (r.Module is "categories" or "threats" or "compliance") {
            if (r.ObjectId.Length == 0) throw new InvalidOperationException("Выберите объект КИИ.");
            if (string.IsNullOrWhiteSpace(r.Owner)) throw new InvalidOperationException("Укажите ответственного за процесс.");
        }
        if (r.Module is "tasks") {
            if (r.Due == null) throw new InvalidOperationException("Укажите срок исполнения.");
            if (string.IsNullOrWhiteSpace(r.Owner)) throw new InvalidOperationException("Укажите ответственного.");
        }
        if (r.Module == "objects" && string.IsNullOrWhiteSpace(r.Organization)) throw new InvalidOperationException("Укажите организацию — владельца объекта.");
        if (r.Module=="catalogs" && r.Type is "Угроза" or "Мера защиты" or "Показатель") {
            if(string.IsNullOrWhiteSpace(r.Get("code"))) throw new InvalidOperationException("Укажите уникальный код элемента справочника.");
            if(store.All("catalogs").Any(c=>c.Id!=r.Id && c.Type==r.Type && c.Get("code").Equals(r.Get("code"),StringComparison.OrdinalIgnoreCase)))throw new InvalidOperationException("Элемент такого вида с этим кодом уже существует.");
        }
    }
    public static void ValidateCompletion(Record r)
    {
        if((r.Module=="threats"&&r.Get("referencePackVersion")!=ReferenceCatalogs.Pack.Version)|| (r.Module is "categories" or "compliance"&&r.Get("referencePackVersion") is not "2026.12.03"&&r.Get("referencePackVersion")!=ReferenceCatalogs.Pack.Version))throw new InvalidOperationException("Этот процесс создан по прежнему шаблону. Создайте новый процесс по текущему нормативному пакету; прежние результаты сохраняются в истории.");
        switch (r.Module) {
            case "categories":
                foreach(var question in r.Questions)IndicatorCalculations.Validate(question);
                if(r.Questions.Any(q=>q.Answer==CategorizationRules.Skipped)&&!CategorizationRules.Highest(r))throw new InvalidOperationException("Пропуск расчёта остальных показателей допускается только после установления I категории по нормативному показателю (п.6 ПП №127).");
                if(CategorizationRules.Current(r)&&r.Questions.Count!=Templates.Questions().Count)throw new InvalidOperationException("Сохраните все 30 нормативных строк; дополнительные отраслевые расчёты укажите в исходных данных и обоснованиях");
                foreach(var indicator in Templates.Questions()) {
                    var entries=r.Questions.Where(q=>q.Code==indicator.Code).ToList();
                    if(entries.Count!=1||entries[0].Indicator!=indicator.Indicator||entries[0].CriteriaText!=indicator.CriteriaText||entries[0].NumericIII!=indicator.NumericIII||entries[0].NumericII!=indicator.NumericII||entries[0].NumericI!=indicator.NumericI||entries[0].SourceSha256!=indicator.SourceSha256)throw new InvalidOperationException("Показатель "+indicator.Code+" отсутствует, повторяется или изменён. Верните нормативный показатель; неприменимость оформляйте ответом с обоснованием.");
                }
                if (r.Get("chair").Trim().Length == 0 || r.Get("members").Trim().Length == 0 || r.Get("orderNumber").Trim().Length == 0 || !DateTime.TryParse(r.Get("orderDate"), out _)) throw new InvalidOperationException("Заполните состав комиссии, номер и дату приказа.");
                if (r.Questions.Count == 0 || r.Questions.Any(q => q.Answer == "Не оценено" || q.Rationale.Trim().Length == 0 || string.IsNullOrWhiteSpace(q.Indicator) || string.IsNullOrWhiteSpace(q.Group))) throw new InvalidOperationException("Оцените все показатели и приведите обоснование для каждого, включая неприменимые. Группа и наименование показателя обязательны.");
                if (r.Questions.Any(q => !Modules.Answers.Contains(q.Answer))) throw new InvalidOperationException("Недопустимое значение категории.");
                if(r.Questions.Any(q=>q.Answer is "I" or "II" or "III" && string.IsNullOrWhiteSpace(q.Value)))throw new InvalidOperationException("Для показателей, определяющих категорию, укажите фактическое значение и применимый критерий.");
                foreach(var q in r.Questions.Where(q=>q.NumericIII.Length>0&&q.Answer is not "Не применимо" and not CategorizationRules.Skipped)){
                    var calculated=CategoryCalculator.Suggest(q);
                    if(calculated==null&&q.OverrideRationale.Trim().Length==0)throw new InvalidOperationException(q.Code+": укажите числовое значение в единицах показателя или обоснуйте применение отраслевого критерия.");
                    if(calculated!=null&&calculated!=q.Answer&&q.OverrideRationale.Trim().Length==0)throw new InvalidOperationException(q.Code+": по числовому критерию получается «"+calculated+"». Для иного решения укажите отраслевое основание в подробной форме.");
                }
                if (!DateTime.TryParse(r.Get("nextReview"), out _)) throw new InvalidOperationException("Укажите дату следующего пересмотра категории.");
                break;
            case "threats":
                if (r.Get("adversary").Trim().Length == 0 || r.Get("consequences").Trim().Length == 0) throw new InvalidOperationException("Определите нарушителей и негативные последствия.");
                if (r.Scenarios.Count == 0 || r.Scenarios.Any(s => s.Relevance == "Не оценено" || string.IsNullOrWhiteSpace(s.Rationale))) throw new InvalidOperationException("Оцените актуальность каждого сценария и укажите обоснование.");
                if (r.Scenarios.Any(s => string.IsNullOrWhiteSpace(s.Asset) || string.IsNullOrWhiteSpace(s.Threat) || (s.Relevance == "Актуальна" && string.IsNullOrWhiteSpace(s.Measure)))) throw new InvalidOperationException("Для сценариев нужны актив и угроза, для актуальных — меры защиты.");
                if(r.Scenarios.Any(s=>!Modules.Relevances.Contains(s.Relevance)||string.IsNullOrWhiteSpace(s.Method)||string.IsNullOrWhiteSpace(s.Consequence)))throw new InvalidOperationException("Укажите допустимую актуальность, способ реализации и последствия каждого сценария.");
                break;
            case "compliance":
                if (r.Controls.Count == 0 || r.Controls.Any(c => c.State == "Не оценено" || string.IsNullOrWhiteSpace(c.Evidence))) throw new InvalidOperationException("Оцените все меры и укажите подтверждение либо обоснование неприменимости / невыполнения.");
                ValidateControlIds(r);
                if(r.Controls.GroupBy(c=>c.RequirementKey.Length>0?c.RequirementKey:c.Code).Any(g=>g.Count()>1))throw new InvalidOperationException("Проверки в оценке не должны повторяться.");
                if(r.Controls.Any(c=>!Modules.ControlStates.Contains(c.State)||string.IsNullOrWhiteSpace(c.Code)||string.IsNullOrWhiteSpace(c.Name)))throw new InvalidOperationException("Укажите код, наименование и допустимое состояние каждой меры.");
                var required=r.Get("baselineCodes").Split(',',StringSplitOptions.RemoveEmptyEntries);
                if(required.Any(code=>!r.Controls.Any(c=>c.Code==code)))throw new InvalidOperationException("Из оценки удалены меры базового набора. Верните их; неприменимость оформляйте состоянием «Не применимо» с обоснованием адаптации.");
                break;
            case "tasks":
                if (string.IsNullOrWhiteSpace(r.Get("result"))) throw new InvalidOperationException("Укажите результат выполнения задачи.");
                break;
        }
    }
    public static void Save(Store store, Record r, string action = "Изменено", bool complete = false)
    {
        if(r.Module=="objects"){ObjectCategorization.Resolve(store,r);InformationSystems.Refresh(r,store.All("processes"));}
        if(ComplianceSelection.Automatic(r))ComplianceSelection.Sync(store,r);
        Validate(r, store);
        if(r.Module=="organizations"){Organizations.Save(store,r,action);return;}
        var changes = new List<Record>();
        if (complete) {
            if(r.Module=="categories")CategorizationRules.Validate(r,store.Find(r.ObjectId));
            if(r.Module=="compliance"&&ComplianceProfiles.IsUnified(r))ComplianceProfiles.Validate(store,r);
            else if(r.Module=="compliance") {
                var category=store.Find(r.ObjectId)!.Category;
                if(category is not "I" and not "II" and not "III")throw new InvalidOperationException("Оценка по №239 требует категории значимого объекта I, II или III.");
                var baseline=ReferenceCatalogs.Baseline(store,category);
                if(r.Get("baselineCategory")!=category||baseline.Any(b=>r.Controls.Count(c=>c.Code==b.Code&&c.Name==b.Name&&c.Domain==b.Domain)!=1))throw new InvalidOperationException("Категория объекта или базовый набор изменились. Загрузите базовый набор №239 для текущей категории.");
            }
            if(r.Module=="compliance")EvidenceLibrary.ValidateAssessment(store,r);
            ValidateCompletion(r);
            r.Status = r.Module switch { "tasks" => "Выполнена", _ => "Завершено" };
            r.Fields["completedAt"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
            if(r.Module=="categories")r.Fields["catDecisionUpdated"]=DateTime.Now.ToString("O",System.Globalization.CultureInfo.InvariantCulture);
            action = "Завершён процесс";
        }
        if (r.Module == "categories") {
            r.Category = SuggestedCategory(r);
            if (complete) {
                var obj = store.Find(r.ObjectId)!;
                ObjectCategorization.OnCompleted(obj,r);
                changes.Add(obj);
            }
        }
        changes.Add(r);
        if(r.Module=="processes"){
            var processes=store.All("processes").Where(p=>p.Id!=r.Id).Append(r).ToList();
            foreach(var system in store.All("objects").Where(o=>o.OrganizationId==r.OrganizationId&&o.Get("processIds").Split(',').Contains(r.Id))){InformationSystems.Refresh(system,processes);changes.Add(system);}
        }
        foreach(var changedObject in changes.Where(x=>x.Module=="objects").ToList())
            foreach(var assessment in store.All("compliance").Where(a=>a.ObjectId==changedObject.Id&&a.OrganizationId==changedObject.OrganizationId&&ComplianceSelection.Automatic(a)&&!Modules.IsClosed(a.Status)))
                if(ComplianceSelection.Sync(store,assessment,changedObject))changes.Add(assessment);
        store.SaveMany(changes, action);
    }
    public static int GenerateScenarios(Store store, Record r)
    {
        return ThreatBuilder.Generate(store,r);
    }
    static void ValidateControlIds(Record r)
    {
        if(r.Controls.Any(c=>string.IsNullOrWhiteSpace(c.Id))||r.Controls.GroupBy(c=>c.Id).Any(g=>g.Count()>1))throw new InvalidOperationException("Идентификаторы проверок отсутствуют или повторяются. Восстановите корректный набор проверок.");
    }
    public static int CreateRemediationTasks(Store store, Record assessment)
    {
        Validate(assessment, store);
        if(ComplianceProfiles.IsUnified(assessment))ComplianceProfiles.Validate(store,assessment);
        var gaps = assessment.Controls.Where(c => c.State is "Не реализовано" or "Частично").ToList();
        var tasks = store.All("tasks").Where(t=>t.OrganizationId==assessment.OrganizationId).ToList();
        var changes = new List<Record>();
        foreach (var gap in gaps) {
            if (tasks.Any(t => t.Get("sourceId") == assessment.Id && t.Get("controlId") == gap.Id)) continue;
            var task = New("tasks", store, assessment.ObjectId);
            task.Name = $"{gap.Code} · {gap.Name}";
            task.Owner = assessment.Owner; task.Type = "Устранение несоответствий";
            task.Description = $"Источник: {assessment.Name}\n\nНесоответствие: {gap.Evidence}\n\nМероприятия: {gap.Recommendation}";
            task.Fields["sourceId"] = assessment.Id; task.Fields["controlId"] = gap.Id;
            task.Fields["remediationPlan"] = gap.Recommendation;
            changes.Add(task);
        }
        assessment.Status = "Устранение несоответствий";
        changes.Add(assessment);
        store.SaveMany(changes, "Сформирован план устранения несоответствий");
        return changes.Count - 1;
    }
    public static int UpdateRemediationTasks(Store store,Record assessment)
    {
        Validate(assessment,store);
        var changes=new List<Record>();
        foreach(var task in store.All("tasks").Where(t=>t.OrganizationId==assessment.OrganizationId&&t.ObjectId==assessment.ObjectId&&t.Get("sourceId")==assessment.Id&&!Modules.IsClosed(t.Status))){
            var gap=assessment.Controls.FirstOrDefault(c=>c.Id==task.Get("controlId")&&RemediationAdvice.IsGap(c));
            if(gap==null||string.IsNullOrWhiteSpace(gap.Recommendation)||task.Get("remediationPlan")==gap.Recommendation)continue;
            // Append a revision: user-written task content and previous decisions remain intact.
            if(!task.Description.Contains(gap.Recommendation,StringComparison.Ordinal))task.Description+="\n\nУточнённые мероприятия по оценке:\n"+gap.Recommendation;
            task.Fields["remediationPlan"]=gap.Recommendation;changes.Add(task);
        }
        if(changes.Count>0)store.SaveMany(changes,"Обновлены мероприятия по оценке без изменения результатов проверок");
        return changes.Count;
    }
}
