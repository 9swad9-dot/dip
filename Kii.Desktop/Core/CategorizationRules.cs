using System.Globalization;

namespace Kii.Core;

public static class CategorizationRules
{
    public const string Version="2026.12.05";
    public const string Skipped="Не рассчитывается (I категория)";
    public const string LegalBasis="187-ФЗ с изменениями №58-ФЗ от 07.04.2025; ПП РФ №127 в редакции ПП №1762 от 07.11.2025";
    public static readonly string[] Bases=["Не определено","Типовой отраслевой объект","Новый объект вне перечня — п.22 ПП №127","Объект вне перечня — п.8 ПП №246"];
    public static readonly string[] Stages=["Действующий объект","Создаваемый объект","Создаваемый объект введён в эксплуатацию"];
    public static readonly string[] SectorStatuses=["Не проверено","Применяются","Не установлены для рассматриваемого объекта"];
    public static readonly string[] ReviewReasons=["Первичное категорирование","Плановый пересмотр","Изменение показателей или их значений","Изменение отраслевых особенностей","Изменение объекта или исходных данных","Требование ФСТЭК России"];
    public static readonly string[] SubmissionStatuses=["Не направлено","Подготовлено","Направлено","Возвращено","Принято"];
    public static readonly string[] SubmissionFields=["catSubmissionStatus","catActApproval","catRequirementsApproval","catCommissioning","catInformationChanged","catSentDate","catSentNumber","catReceivedDate","catReturnedDate","catRegulatorDeadline","catSubmissionNote","catManualSubmissionDue","catManualDueBasis","catSectorRegulatorConfirmationDate","catSectorDeliveryStatus","catSectorDeliveryNote"];
    public static bool Current(Record r)=>r.Get("catRulesVersion")==Version;
    public static bool Highest(Record r)=>r.Questions.Any(q=>q.Answer=="I"&&q.Code.StartsWith("127."));
    public static string Value(Question q)=>q.Answer==Skipped?"Расчёт не проводится: установлена I категория (п.6 ПП №127)":q.Answer=="Не применимо"?"Не применимо":q.Value;
    public static void Initialize(Record r,Record? obj)
    {
        r.Fields["catRulesVersion"]=Version;
        void Default(string key,string value){if(r.Get(key).Length==0)r.Fields[key]=value;}
        Default("catBasis","Не определено");Default("catStage",Stages[0]);Default("catSectorStatus",SectorStatuses[0]);Default("catReviewReason",ReviewReasons[0]);Default("catReviewIntervalMonths","60");Default("catSubmissionStatus",SubmissionStatuses[0]);Default("catStateSecret","Не определено");
        if(obj==null)return;
        Default("catSectorObjectSpheres",string.Join('|',SectorCategorization.ObjectSpheres(obj)));
        if(InformationSystems.Matches360(obj)){
            Default("catBasis",Bases[1]);
            if(r.Get("catBasis")=="Не определено")r.Fields["catBasis"]=Bases[1];
            Default("catTypicalList","Распоряжение Правительства РФ №360-р от 26.02.2026, редакция 27.05.2026");Default("catTypicalItem",obj.Get("industry360Item"));Default("catTypicalType",obj.Get("industryObjectType"));Default("catTypicalBasis",obj.Get("industry360Basis"));
        }
        Default("catSourceData",string.Join("\n",new[]{obj.Get("systemNumber").Length>0?"Паспорт системы: "+obj.Get("systemNumber"):"",obj.Get("purpose"),obj.Get("architecture"),obj.Get("systemDocumentation")}.Where(v=>v.Length>0)));
    }
    public static int SkipRemaining(Record r)
    {
        if(!Highest(r))throw new InvalidOperationException("Сначала установите I категорию по нормативному показателю и обоснуйте её.");
        int count=0;foreach(var q in r.Questions.Where(q=>q.Answer=="Не оценено")){q.Answer=Skipped;q.Rationale="Расчёт по остальным показателям не проводится после установления I категории по "+r.Questions.First(q=>q.Answer=="I"&&q.Code.StartsWith("127.")).Code+" — п.6 ПП №127.";count++;}return count;
    }
    public static void Upgrade(Record r,Record? obj)
    {
        var old=r.Questions.GroupBy(q=>q.Code).ToDictionary(g=>g.Key,g=>g.ToList());var fresh=Templates.Questions();
        foreach(var q in fresh)if(old.TryGetValue(q.Code,out var rows)&&rows.Count==1){var before=rows[0];q.Value=before.Value;q.Rationale=before.Rationale;q.OverrideRationale=before.OverrideRationale;q.SectorBasis=before.SectorBasis;q.SectorDisposition=before.SectorDisposition;q.SectorCalculation=before.SectorCalculation;q.SectorData=before.SectorData;q.SectorExclusionBasis=before.SectorExclusionBasis;q.SectorNeedsReview=before.SectorNeedsReview;q.SectorAutoExcluded=before.SectorAutoExcluded;q.Answer=before.Indicator==q.Indicator&&before.CriteriaText==q.CriteriaText?before.Answer:"Не оценено";if(q.Answer=="Не оценено"&&before.Answer!="Не оценено")q.Rationale+="\nПредыдущий результат: "+before.Answer+". Нормативный показатель изменился; оценка требует повторной проверки.";}
        r.Questions=fresh.Concat(r.Questions.Where(q=>q.Code.Length==0)).ToList();r.Fields["referencePackVersion"]=ReferenceCatalogs.Pack.Version;Initialize(r,obj);
    }
    public static List<string> Issues(Record r,Record? obj)
    {
        var issues=new List<string>();
        if(!Current(r)){issues.Add("Порядок категорирования не актуализирован: для открытого процесса обновите порядок, для завершённого создайте пересмотр. Исторический акт сохранится.");return issues;}
        void Need(string key,string label){if(string.IsNullOrWhiteSpace(r.Get(key)))issues.Add(label);}
        if(obj==null||obj.Module!="objects"||obj.OrganizationId!=r.OrganizationId||obj.Id!=r.ObjectId){issues.Add("Выберите систему этой организации");return issues;}
        if(r.Get("catSubjectKind") is not "Российское юридическое лицо" and not "Государственный орган")issues.Add("Подтвердите вид субъекта: российское юридическое лицо или государственный орган. ИП исключены из субъектов КИИ изменениями №58-ФЗ");
        if(!Stages.Contains(r.Get("catStage")))issues.Add("Укажите стадию жизненного цикла объекта");
        if(r.Get("catBasis")==Bases[1]){Need("catTypicalList","Укажите реквизиты перечня типовых отраслевых объектов");Need("catTypicalItem","Укажите пункт перечня");Need("catTypicalType","Укажите типовой отраслевой объект");Need("catTypicalBasis","Обоснуйте соответствие типовому объекту");
            if(r.Get("catTypicalList").Contains("360")&&(!int.TryParse(r.Get("catTypicalItem"),out var number)||Industry360Catalog.Find(number) is not {} entry||entry.Name!=r.Get("catTypicalType")))issues.Add("Пункт и наименование №360-р должны соответствовать действующему встроенному перечню; подставьте типовой объект из карточки");
        }
        else if(r.Get("catBasis")==Bases[2]){
            if(InformationSystems.Matches360(obj))issues.Add("В карточке подтверждено соответствие №360-р: основание «вне перечня» противоречит сведениям об объекте");
            if(r.Get("catStage")==Stages[0])issues.Add("Пункт 22 ПП №127 относится к вновь создаваемому объекту вне перечня");
            if(Workflow.SuggestedCategory(r) is not "I" and not "II" and not "III")issues.Add("По п.22 ПП №127 необходимо установить категорию I, II или III по масштабу последствий");
            Need("catOutsideBasis","Обоснуйте отсутствие типа объекта в перечне и соответствие критериям значимости");Need("catProposal","Подготовьте предложение о дополнении перечня типовых отраслевых объектов");
        }else if(r.Get("catBasis")==Bases[3]){if(InformationSystems.Matches360(obj))issues.Add("В карточке подтверждено соответствие №360-р: основание научного объекта вне перечня противоречит карточке");if(!SectorCategorization.Has(r,"246"))issues.Add("Основание п.8 ПП №246 требует применимого отраслевого профиля науки и подтверждённого вида субъекта");if(Workflow.SuggestedCategory(r) is not "I" and not "II" and not "III")issues.Add("По п.8 ПП №246 необходимо установить значимую категорию");Need("catOutsideBasis","Обоснуйте выявленный научный объект вне перечня");Need("catProposal","Подготовьте предложение о дополнении перечня по п.8 ПП №246");}
        else issues.Add("Определите основание категорирования по типовому перечню либо п.22 ПП №127");
        if(r.Get("catSectorStatus")==SectorStatuses[1]){Need("catIndustryAct","Укажите отраслевой нормативный акт и применимые положения");Need("catIndustryMethod","Опишите отраслевые признаки и порядок расчёта показателей");Need("catIndustryData","Укажите иные исходные данные по отраслевым особенностям");}
        else if(r.Get("catSectorStatus")==SectorStatuses[2])Need("catIndustryAbsence","Укажите результат проверки и основание отсутствия установленных отраслевых особенностей");
        else issues.Add("Проверьте применимые отраслевые особенности категорирования");
        Need("catSourceData","Укажите исходные данные по п.10 ПП №127");Need("catWorstScenario","Опишите наихудший сценарий прекращения / нарушения функционирования и максимально возможный ущерб");Need("catDependencies","Оцените зависимости от других объектов и последствия их отказа либо обоснуйте отсутствие зависимостей");
        Need("catSafetyDocuments","Укажите декларации промышленной / гидротехнической безопасности и паспорт ТЭК либо обоснование неприменимости (п.10г)");
        if(r.Get("catExternalEquipment")=="Да")Need("catEquipmentOwnerData","Укажите исходные данные владельца технологического оборудования другого субъекта (п.9 ПП №127)");else if(r.Get("catExternalEquipment")!="Нет")issues.Add("Определите, управляет ли объект технологическим оборудованием другого субъекта");
        Need("catCommissionCoverage","Подтвердите состав постоянно действующей комиссии: руководитель / уполномоченное лицо, профильные, ИТ и эксплуатационные специалисты, ИБ");Need("catCivilDefence","Укажите члена комиссии по ГО и защите от ЧС (п.11д)");
        if(r.Get("catStateSecret")=="Да")Need("catSecretSpecialist","Укажите представителя подразделения по защите государственной тайны в комиссии");else if(r.Get("catStateSecret")!="Нет")issues.Add("Укажите, обрабатывается ли государственная тайна");
        if(r.Get("catAdditionalMembers").Length>0)Need("catAdditionalMembersBasis","Укажите решение руководителя и отраслевое основание включения иных лиц в комиссию");
        if(!ReviewReasons.Contains(r.Get("catReviewReason")))issues.Add("Укажите основание проведения категорирования / пересмотра");
        if(r.Get("catReviewOf").Length>0&&r.Get("catAnswersReviewed")!="Да")issues.Add("Подтвердите повторную проверку перенесённых расчётов и обоснований");
        Need("actNumber","Укажите номер акта");Need("decisionRationale","Укажите обоснование итогового решения комиссии");
        if(!TryDate(r.Get("actDate"),out var date)||date.Date>DateTime.Today)issues.Add("Укажите действительную дату акта, не позднее сегодняшней");
        else if(TryDate(r.Get("orderDate"),out var order)&&order>date)issues.Add("Дата приказа о комиссии не может быть позже даты акта");
        if(!int.TryParse(r.Get("catReviewIntervalMonths"),out var months)||months<1||months>1200)issues.Add("Период пересмотра укажите в месяцах (положительное целое число)");
        else if(months>60&&r.Get("catSectorStatus")!=SectorStatuses[1])issues.Add("Иной период пересмотра свыше пяти лет требует установленного отраслевого основания");
        else if(TryDate(r.Get("actDate"),out date)&&(!TryDate(r.Get("nextReview"),out var next)||next<=date||next>date.AddMonths(months)))issues.Add("Дата пересмотра должна быть после акта и не позже установленного периода; общий период — не реже одного раза в пять лет");
        if(r.Questions.Any(q=>q.Answer==Skipped)&&!Highest(r))issues.Add("Нельзя пропускать расчёт остальных показателей без установленной I категории");
        issues.AddRange(SectorCategorization.Issues(r,obj));
        return issues;
    }
    public static void ValidateReferences(Store store,Record r)
    {
        if(r.Get("catReviewOf").Length==0)return;var before=store.Find(r.Get("catReviewOf"));
        if(before?.Module!="categories"||before.Status!="Завершено"||before.ObjectId!=r.ObjectId||before.OrganizationId!=r.OrganizationId)throw new InvalidOperationException("Предыдущее решение должно быть завершённым категорированием этого объекта в той же организации");
    }
    public static void Validate(Record r,Record? obj){var issues=Issues(r,obj);if(issues.Count>0)throw new InvalidOperationException(string.Join("\n• ",issues));}
    public static Record Revision(Store store,Record original)
    {
        if(original.Module!="categories"||original.Status!="Завершено")throw new InvalidOperationException("Пересмотр создаётся на основе завершённого категорирования.");
        var obj=store.Find(original.ObjectId)??throw new InvalidOperationException("Объект не найден.");if(obj.OrganizationId!=original.OrganizationId||!Organizations.InScope(store,obj))throw new InvalidOperationException("Переключите организацию объекта.");
        var r=Workflow.New("categories",store,obj.Id);r.Name="Пересмотр · "+obj.Name;
        foreach(var p in original.Fields.Where(p=>!SubmissionFields.Contains(p.Key)&&!new[]{"completedAt","actNumber","actDate","catRulesVersion","catReviewOf","sourceId"}.Contains(p.Key)))r.Fields[p.Key]=p.Value;
        var old=original.Questions.GroupBy(q=>q.Code).ToDictionary(g=>g.Key,g=>g.First());foreach(var q in r.Questions)if(old.TryGetValue(q.Code,out var before)){q.Value=before.Value;q.Answer=before.Answer;q.Rationale=before.Rationale;q.OverrideRationale=before.OverrideRationale;q.SectorBasis=before.SectorBasis;q.SectorDisposition=before.SectorDisposition;q.SectorCalculation=before.SectorCalculation;q.SectorData=before.SectorData;q.SectorExclusionBasis=before.SectorExclusionBasis;q.SectorNeedsReview=before.SectorNeedsReview;q.SectorAutoExcluded=before.SectorAutoExcluded;}
        r.Fields["sourceId"]=original.Id;r.Fields["catReviewOf"]=original.Id;r.Fields["catReviewReason"]=ReviewReasons[1];r.Fields["catAnswersReviewed"]="Нет";Initialize(r,obj);return r;
    }
    public static bool TryDate(string value,out DateTime date)=>DateTime.TryParseExact(value,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out date);
    public static IReadOnlyList<(string Label,string Value)> Description(Record r)=>[
        ("Нормативный порядок",Current(r)?LegalBasis:"Историческое решение; порядок №58-ФЗ / №1762 не подтверждён в карточке"),("Вид субъекта",r.Get("catSubjectKind")),("Стадия объекта",r.Get("catStage")),("Основание",r.Get("catBasis")),("Типовой объект и пункт перечня",r.Get("catTypicalList")+"; п. "+r.Get("catTypicalItem")+"; "+r.Get("catTypicalType")),("Соответствие типу / объект вне перечня",r.Get("catTypicalBasis")+r.Get("catOutsideBasis")),("Предложение о дополнении перечня",r.Get("catProposal")),("Отраслевые особенности",r.Get("catSectorStatus")+"; "+r.Get("catIndustryAct")+r.Get("catIndustryAbsence")),("Отраслевой расчёт и исходные данные",r.Get("catIndustryMethod")+"\n"+r.Get("catIndustryData")),("Исходные данные по п.10",r.Get("catSourceData")),("Декларации и паспорт безопасности / неприменимость",r.Get("catSafetyDocuments")),("Оборудование другого субъекта / его исходные данные",r.Get("catExternalEquipment")+"; "+r.Get("catEquipmentOwnerData")),("Наихудший сценарий и максимальный ущерб",r.Get("catWorstScenario")),("Зависимости и последствия отказа",r.Get("catDependencies")),("Постоянно действующая комиссия",r.Get("catCommissionCoverage")),("Член комиссии по ГО и ЧС",r.Get("catCivilDefence")),("Государственная тайна / представитель ЗГТ",r.Get("catStateSecret")+"; "+r.Get("catSecretSpecialist")),("Иные члены комиссии и основание",r.Get("catAdditionalMembers")+"; "+r.Get("catAdditionalMembersBasis")),("Основание пересмотра",r.Get("catReviewReason")),("Следующий пересмотр",r.Get("nextReview"))];
    public static void SaveSubmission(Store store,string id,Dictionary<string,string> values)
    {
        var r=store.Find(id)??throw new InvalidOperationException("Процесс не найден.");if(r.Module!="categories"||!Organizations.InScope(store,r))throw new InvalidOperationException("Выберите процесс текущей организации.");
        if(values.Keys.Any(k=>!SubmissionFields.Contains(k)))throw new InvalidOperationException("Недопустимое поле направления сведений");
        foreach(var (key,value) in values){bool isDate=key.EndsWith("Date")||new[]{"catActApproval","catRequirementsApproval","catCommissioning","catInformationChanged","catRegulatorDeadline","catManualSubmissionDue"}.Contains(key);if(value.Length>0&&isDate){if(!TryDate(value,out var date))throw new InvalidOperationException("Укажите дату в формате ГГГГ-ММ-ДД");if(key is not "catRegulatorDeadline" and not "catManualSubmissionDue"&&date>DateTime.Today)throw new InvalidOperationException("Дата фактического события не может быть позже сегодняшней");}r.Fields[key]=value;}
        if(!SubmissionStatuses.Contains(r.Get("catSubmissionStatus")))throw new InvalidOperationException("Выберите статус направления");
        if(r.Get("catSubmissionStatus") is "Направлено" or "Возвращено" or "Принято"&&(r.Get("catSentDate").Length==0||r.Get("catSentNumber").Length==0))throw new InvalidOperationException("Для направленных сведений укажите дату и исходящий номер");
        if(r.Get("catManualSubmissionDue").Length>0&&r.Get("catManualDueBasis").Trim().Length==0)throw new InvalidOperationException("Обоснуйте ручную дату с учётом применимого календаря рабочих дней");
        if(TryDate(r.Get("catSentDate"),out var sent)&&TryDate(r.Get("catReceivedDate"),out var received)&&received<sent)throw new InvalidOperationException("Дата получения не может предшествовать направлению");
        if(r.Get("catSubmissionStatus")=="Возвращено"&&r.Get("catReturnedDate").Length==0)throw new InvalidOperationException("Укажите дату возврата сведений");
        if(r.Status=="Завершено"&&r.Get("catDecisionUpdated").Length==0)r.Fields["catDecisionUpdated"]=r.Updated.ToString("O",CultureInfo.InvariantCulture);
        Organizations.Validate(r,store);store.Save(r,"Обновлён контроль направления сведений о категорировании");
    }
    public static List<(string Event,string Due,string Basis)> Deadlines(Record r)
    {
        var result=new List<(string,string,string)>();
        void Add(string key,int days,string label,string basis,bool working=true){if(!TryDate(r.Get(key),out var date))return;string due;try{due=(working?CategorizationCalendar.AddWorking(date,days):date.AddDays(days)).ToString("dd.MM.yyyy");}catch(InvalidOperationException){due="Укажите вручную: календарь этого года не включён";}result.Add((label,due,basis));}
        if(r.Get("catStage",Stages[0])==Stages[0])Add("catActApproval",10,"Первичное направление результатов","П.17 ПП №127: 10 рабочих дней со дня утверждения акта");
        Add("catRequirementsApproval",10,"Сведения а–в и з для создаваемого объекта","П.18 ПП №127: 10 рабочих дней после утверждения требований");Add("catCommissioning",10,"Сведения г–ж, и, к после ввода","П.18 ПП №127: 10 рабочих дней после ввода в эксплуатацию / принятия на снабжение");
        Add("catInformationChanged",20,"Обновление изменившихся сведений","П.19¹ ПП №127: не позднее 20 рабочих дней со дня изменения");Add("catReceivedDate",30,"Проверка ФСТЭК России","Ч.6 ст.7 187-ФЗ: 30 дней со дня получения",false);
        if(TryDate(r.Get("catRegulatorDeadline"),out var prescribed))result.Add(("Срок по требованию ФСТЭК России",prescribed.ToString("dd.MM.yyyy"),"Ч.11 ст.7 187-ФЗ: срок указан в требовании; он не подменяется общим сроком"));
        if(TryDate(r.Get("catManualSubmissionDue"),out var manual))result.Add(("Уточнённая дата направления",manual.ToString("dd.MM.yyyy"),r.Get("catManualDueBasis")));
        result.AddRange(SectorCategorization.Deadlines(r));return result;
    }
}

public static class CategorizationCalendar
{
    // Five-day federal working calendar. Regional holidays and special working modes require an explicit adjustment.
    public static DateTime AddWorking(DateTime from,int days){var date=from.Date;while(days>0){date=date.AddDays(1);if(IsWorking(date))days--;}return date;}
    public static bool IsWorking(DateTime date)
    {
        if(date.Year is not 2026 and not 2027)throw new InvalidOperationException("Календарь не включён");
        if(date.Year==2027&&date.Month==2&&date.Day==20)return true;
        if(date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)return false;
        string md=date.ToString("MM-dd",CultureInfo.InvariantCulture);
        if(date.Month==1&&date.Day<=8)return false;
        if(new[]{"02-23","03-08","05-01","05-09","06-12","11-04"}.Contains(md))return false;
        return !(date.Year==2026?new[]{"01-09","03-09","05-11","12-31"}:new[]{"02-22","05-03","05-10","06-14","11-05","12-31"}).Contains(md);
    }
}
