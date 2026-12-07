using Kii.Core;

static class CategoryTestData
{
    public static Record New(Store store,string objectId="")=>Fill(Workflow.New("categories",store,objectId));
    public static Record Fill(Record r)
    {
        foreach(var (key,value) in new Dictionary<string,string>{
            ["catSubjectKind"]="Российское юридическое лицо",["catBasis"]=CategorizationRules.Bases[1],["catTypicalList"]="Перечень отраслевых объектов для контрольной конфигурации",["catTypicalItem"]="1",["catTypicalType"]="Информационная система управления",["catTypicalBasis"]="Обследование подтвердило выполнение функций типового объекта",["catSectorStatus"]=CategorizationRules.SectorStatuses[2],["catIndustryAbsence"]="По результатам проверки применимых отраслевых документов отдельные особенности для контрольного объекта не установлены",["catSourceData"]="Паспорт, состав информации и схема взаимодействий контрольной конфигурации",["catWorstScenario"]="Полное прекращение функционирования объекта вследствие целенаправленной атаки, максимально возможные последствия по расчёту",["catDependencies"]="Отказ взаимодействующих объектов учтён в расчёте; резервные службы не предполагаются доступными без обоснования",["catSafetyDocuments"]="В контрольной конфигурации нет ОПО, ГТС и объекта ТЭК, требующих указанных деклараций и паспорта",["catExternalEquipment"]="Нет",["catCommissionCoverage"]="Руководитель, профильный специалист, ИТ / эксплуатация и ИБ",["catCivilDefence"]="Член комиссии по ГО и ЧС",["catStateSecret"]="Нет",["actNumber"]="АКТ-1",["actDate"]=DateTime.Today.ToString("yyyy-MM-dd"),["decisionRationale"]="Решение принято по наиболее высокой категории нормативных показателей",["nextReview"]=DateTime.Today.AddYears(1).ToString("yyyy-MM-dd")})r.Fields[key]=value;
        return r;
    }
}
