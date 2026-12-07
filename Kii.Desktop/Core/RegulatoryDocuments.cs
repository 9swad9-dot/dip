using System.Globalization;
using System.Text.RegularExpressions;
namespace Kii.Core;

public static partial class Reports
{
    public static ReportData Build(Store store,Record? obj,string type,bool forSigning=false)=>RegulatoryDocuments.Build(store,obj,type,forSigning);
    public static void Docx(string path,ReportData data)=>DocumentWriter.Docx(path,data);
    public static void Ods(string path,ReportData data)=>DocumentWriter.Ods(path,data);
}
public static class RegulatoryDocuments
{
    public const string FormTitle="Сведения о результатах присвоения объекту критической информационной инфраструктуры одной из категорий значимости либо об отсутствии необходимости присвоения ему одной из таких категорий";
    public static string Date(string value)=>DateTime.TryParse(value,CultureInfo.InvariantCulture,DateTimeStyles.None,out var date)?date.ToString("dd.MM.yyyy"):value;
    public static bool Placeholder(string value)=>Regex.IsMatch(value,@"Требуется\s+(обоснование|подтверждение)|Уточните\s+мероприятия|Не оценено|\[заполнить\]",RegexOptions.IgnoreCase);
    public static ReportData Build(Store store,Record? obj,string type,bool forSigning=false)
    {
        if(!Reports.Types.Contains(type))throw new InvalidOperationException("Неизвестный вид документа.");
        if(type!="Перечень объектов КИИ"&&(obj?.Module!="objects"||!Organizations.InScope(store,obj)))throw new InvalidOperationException("Выберите объект текущей организации.");
        if(obj!=null&&type!="Перечень объектов КИИ"){obj=store.Find(obj.Id)??throw new InvalidOperationException("Объект не найден.");if(!Organizations.InScope(store,obj))throw new InvalidOperationException("Объект относится к другой организации.");}
        var orgId=type=="Перечень объектов КИИ"?Organizations.ActiveId(store):obj!.OrganizationId;var org=store.Find(orgId);
        string O(string key)=>org?.Get(key)??"";
        var data=new ReportData{Type=type,Title=type,OrganizationId=orgId,OrganizationName=org?.Name??Organizations.ScopeName(store),ObjectId=type=="Перечень объектов КИИ"?"":obj!.Id,SignerName=O("signerName").Length>0?O("signerName"):O("headName"),SignerPosition=O("signerPosition").Length>0?O("signerPosition"):O("headPosition"),Restriction=obj?.Get("restriction")??"",ForSigning=forSigning};
        void Need(string value,string label){if(string.IsNullOrWhiteSpace(value))data.Issues.Add(label);else if(Placeholder(value))data.Issues.Add(label+": замените незаполненное обоснование фактическими сведениями");}
        void Required(Record? source,string key,string label){var count=data.Issues.Count;Need(source?.Get(key)??"",label);if(source!=null&&data.Issues.Count>count)data.NavigationIssues.Add(WorkIssues.Field(source,key,data.Issues[^1]));}
        Record? Process(string module){var r=obj==null?null:Form236.Process(store,obj,module);if(r==null){data.Issues.Add("Создайте процесс «"+Modules.Of(module).Title+"»");return null;}if(r.Status!="Завершено")data.Issues.Add("Завершите процесс «"+Modules.Of(module).Title+"»");try{Workflow.Validate(r,store);Workflow.ValidateCompletion(r);}catch(InvalidOperationException ex){data.Issues.Add(ex.Message);}return r;}
        if(org==null)data.Issues.Add("Выберите одну организацию для документа на подпись");
        Need(data.SignerName,"Организация: ФИО подписанта");Need(data.SignerPosition,"Организация: должность подписанта");
        if(O("signerName").Length>0&&O("signerName")!=O("headName"))Required(org,"signerBasis","Организация: основание полномочий подписанта");
        if(O("signerName").Length>0||O("signerPosition").Length>0){Required(org,"signerName","Организация: ФИО уполномоченного подписанта");Required(org,"signerPosition","Организация: должность уполномоченного подписанта");}
        data.Add("Реквизиты документа",["Организация",data.OrganizationName]);
        var assets=obj==null?new List<Record>():store.All("assets").Where(a=>a.ObjectId==obj.Id&&a.OrganizationId==orgId&&a.Status!="Архив").OrderBy(a=>a.Name).ToList();
        if(type is "Сведения об объекте КИИ" or "Сопроводительное письмо"){
            data.Form=type=="Сведения об объекте КИИ"?"236":"letter";data.Title=type=="Сведения об объекте КИИ"?FormTitle:"О направлении сведений о результатах категорирования объекта КИИ";
            data.Number=obj!.Get("outgoingNumber");data.Date=Date(obj.Get("outgoingDate"));Need(data.Number,"Объект: исходящий номер");Required(obj,"outgoingDate","Объект: дата исходящего документа");
            Required(org,"headName","Организация: ФИО руководителя");Required(org,"headPosition","Организация: должность руководителя");Required(org,"securityName","Организация: ФИО ответственного за безопасность");Required(org,"securityPosition","Организация: должность ответственного за безопасность");Required(org,"securityContact","Организация: подразделение и контакт ответственного специалиста");Required(org,"phone","Организация: телефон");Required(org,"inn","Организация: ИНН");if(Form236.Process(store,obj,"categories")?.Get("catStage")!=CategorizationRules.Stages[1])Required(obj,"external","Объект: укажите, эксплуатируется ли он сторонним лицом");
            if(!Regex.IsMatch(O("inn"),@"^\d{10}(\d{2})?$"))data.Issues.Add("Организация: ИНН должен содержать 10 или 12 цифр");
            if(O("inn").Length==10&&!Regex.IsMatch(O("kpp"),@"^\d{9}$"))data.Issues.Add("Организация: укажите КПП юридического лица (9 цифр)");
            if(ObjectCategorization.Manual(obj)){
                Need(obj.Category,"Ручная категория: укажите категорию значимости");Required(obj,"manualCategoryBasis","Ручная категория: основание / номер решения или акта");Required(obj,"manualCategoryDate","Ручная категория: дата решения");
                if(!DateTime.TryParse(obj.Get("manualCategoryDate"),out var decisionDate)||decisionDate.Date>DateTime.Today)data.Issues.Add("Ручная категория: укажите действительную дату принятого решения");
            }else{var cat=Process("categories");CategoryCheck(store,obj,cat,data);}
            var decision=Form236.Process(store,obj,"categories");
            bool initialPhase=decision?.Get("catStage")==CategorizationRules.Stages[1]&&decision.Get("catCommissioning").Length==0;
            var values=Form236.Values(store,obj);
            foreach(var item in Form236.Items){bool required=!initialPhase||item.Code.StartsWith("1.")||item.Code.StartsWith("2.")||item.Code.StartsWith("3.")||item.Code.StartsWith("8.");if(required)Need(values[item.Code],"Форма №236, пункт "+item.Code+": "+item.Label);else if(values[item.Code].Length==0)values[item.Code]="Будут представлены после ввода в эксплуатацию в соответствии с п.18 ПП №127";}
            if(initialPhase)data.Introduction.Add("Создаваемый объект: представляются сведения по подпунктам а–в и з пункта 17 ПП №127 после утверждения требований к объекту. Сведения г–ж, и, к представляются после ввода в эксплуатацию / принятия на снабжение (п.18 ПП №127).");
            if(ObjectCategorization.Manual(obj)&&values["8.3"].Length>0)values["8.3"]="Основание решения: "+obj.Get("manualCategoryBasis")+" от "+Date(obj.Get("manualCategoryDate"))+".\n"+values["8.3"];
            if(!initialPhase&&!obj.Fields.ContainsKey("form236.5.1")&&assets.Any(a=>AssetSchema.Role(a)=="Оборудование"&&AssetSchema.Product(a).Length==0))data.Issues.Add("Форма №236, пункт 5.1: укажите производителей и модели оборудования в активах или в сводных сведениях");
            if(!initialPhase&&!obj.Fields.ContainsKey("form236.5.4")&&assets.Any(a=>AssetSchema.Role(a)=="Средство защиты"&&(AssetSchema.Product(a).Length==0||a.Get("certification").Length==0)))data.Issues.Add("Форма №236, пункт 5.4: заполните модели, производителей и сведения об оценке соответствия СЗИ");
            if(type=="Сведения об объекте КИИ"){
                for(int section=1;section<=9;section++)data.Sections.Add(($"{section}. {Form236.Sections[section-1]}",Form236.Items.Where(i=>i.Code.StartsWith(section+".")).Select(i=>new[]{i.Code+".",i.Label,values[i.Code]}).ToList()));
                if(!initialPhase){
                    var publicNetwork=obj.Get("publicNetworkConnection");if(publicNetwork is not "Да" and not "Нет")data.Issues.Add("П.17к ПП №127: укажите взаимодействие с сетями общего пользования в карточке объекта");
                    if(publicNetwork=="Да"){Required(obj,"publicDomainNames","П.17к ПП №127: укажите доменные имена либо обоснованное отсутствие доменных имён");Required(obj,"publicNetworkAddresses","П.17к ПП №127: укажите сетевые адреса объекта");}else if(publicNetwork=="Нет")Required(obj,"publicNetworkRationale","П.17к ПП №127: обоснуйте отсутствие взаимодействия с сетями общего пользования");
                    data.Add("Дополнительные сведения по подпункту к пункта 17 ПП №127 (изменения №1762)",["Взаимодействие с сетями общего пользования",publicNetwork],["Доменные имена",obj.Get("publicDomainNames")],["Сетевые адреса",obj.Get("publicNetworkAddresses")],["Обоснование отсутствия взаимодействия",obj.Get("publicNetworkRationale")]);
                }
            }else{
                data.Introduction.Add("В Федеральную службу по техническому и экспортному контролю");
                data.Introduction.Add($"Направляем сведения о результатах категорирования объекта «{obj.Name}», принадлежащего {data.OrganizationName}, по форме, утверждённой приказом ФСТЭК России от 22 декабря 2017 г. №236 (в редакции от 11 июля 2025 г.).");
                data.Introduction.Add("Сведения представлены на бумажном носителе и в электронной копии формата ODS. Состав приложений и реквизиты носителя приведены ниже.");
                Required(obj,"enclosures","Сопроводительное письмо: состав приложений, количество листов и реквизиты носителя");data.Add("Приложения",["Состав",obj.Get("enclosures")]);
            }
        }else if(type=="Перечень объектов КИИ"){
            data.Title="Перечень объектов критической информационной инфраструктуры";data.Date=Date(O("listDate"));data.Number=O("listNumber");Need(data.Number,"Организация: номер перечня");Need(data.Date,"Организация: дата перечня");
            data.Sections.Add(("Перечень объектов",new[]{new[]{"Организация","Наименование","Тип","Сфера","Категория","Ответственный"}}.Concat(store.Visible("objects").Select(o=>new[]{o.Organization,o.Name,o.Type,o.Get("sector"),o.CategoryText,o.Owner})).ToList()));
        }else{
            var module=type=="Акт категорирования"?"categories":type=="Модель угроз"?"threats":"compliance";var process=Process(module);
            data.Number=type=="Акт категорирования"?process?.Get("actNumber")??"":process?.Get("docNumber")??"";data.Date=Date(type=="Акт категорирования"?process?.Get("actDate")??"":process?.Get("docDate")??"");Need(data.Number,"Процесс: номер документа");Need(data.Date,"Процесс: дата документа");
            bool generalSystem=module=="compliance"&&process!=null&&ComplianceProfiles.IsUnified(process)&&!InformationSystems.IsKii(store,obj!);
            data.Title=type+(generalSystem?" объекта «":" объекта критической информационной инфраструктуры «")+obj!.Name+"»";
            data.Add(generalSystem?"Объект оценки":"Объект КИИ",["Наименование",obj.Name],["Тип",obj.Type],["Адрес",obj.Get("address")],["Сфера",obj.Get("sector")],["Назначение",obj.Get("purpose")],["Архитектура",obj.Get("architecture")],["Категория значимости",obj.CategoryText]);
            Need(obj.Get("address"),"Объект: адрес размещения");Need(obj.Get("purpose"),"Объект: назначение");
            if(type=="Акт категорирования"){
                data.Landscape=true;CategoryCheck(store,obj,process,data);
                data.Introduction.Add($"Комиссия {data.OrganizationName}, назначенная приказом №{process?.Get("orderNumber")} от {Date(process?.Get("orderDate")??"")}, рассмотрела сведения об объекте, его критических процессах и последствиях компьютерных инцидентов и выполнила оценку показателей критериев значимости.");
                data.Add("1. Основание и состав комиссии",["Приказ",(process?.Get("orderNumber")??"")+" от "+Date(process?.Get("orderDate")??"")],["Председатель",process?.Get("chair")??""],["Члены комиссии",process?.Get("members")??""]);
                if(process!=null)data.Add("2. Основание категорирования и исходные данные",CategorizationRules.Description(process).Concat(SectorCategorization.Description(process)).Select(p=>new[]{p.Label,p.Value}).ToArray());
                data.Add("Связанные процессы (справочно)",store.All("processes").Where(p=>p.OrganizationId==orgId&&obj.Get("processIds").Split(',').Contains(p.Id)).Select(p=>new[]{p.Name,p.Get("impact")}).ToArray());
                data.Add("3. Нормативное основание",["Основание",CategorizationRules.LegalBasis],["Отраслевые особенности",process?.Get("catIndustryAct")??obj.Get("industryFeatures")]);
                data.Sections.Add(("4. Результаты оценки показателей критериев значимости",new[]{new[]{"Показатель","Фактическое значение","Результат оценки","Обоснование"}}.Concat((process?.Questions??new()).Select(q=>new[]{q.Code+" · "+q.Indicator,CategorizationRules.Value(q),q.Answer,q.Rationale+SectorCategorization.Evidence(q)+(q.OverrideRationale.Length>0?"\nОтраслевое основание: "+q.OverrideRationale:"")})).ToList()));
                data.Add("5. Решение комиссии",["Решение",process==null?"":process.Category=="Без категории"?"Не присваивать объекту ни одну из категорий значимости.":"Присвоить объекту "+process.Category+" категорию значимости."],["Обоснование итогового решения",process?.Get("decisionRationale")??""],["Следующий пересмотр",Date(process?.Get("nextReview")??"")]);Required(process,"decisionRationale","Категорирование: обоснование итогового решения");
                data.Signatures.Add("Председатель комиссии: __________________ / "+process?.Get("chair"));foreach(var member in (process?.Get("members")??"").Split('\n',StringSplitOptions.RemoveEmptyEntries))data.Signatures.Add("Член комиссии: __________________ / "+member);
            }else if(type=="Модель угроз"){
                data.Introduction.Add("Модель разработана в соответствии с Методикой оценки угроз безопасности информации, утверждённой ФСТЭК России 05.02.2021. Структура учитывает приложение 3 к Методике. Актуальность угроз установлена по результатам экспертной оценки применительно к границам рассматриваемого объекта.");
                var required=new[]{("basis","1. Общие положения · основание разработки"),("developers","1. Общие положения · разработчики и эксперты"),("informationTypes","2. Виды и правовой режим информации"),("scope","2. Границы и область оценки"),("interfaces","2. Внешние интерфейсы и взаимодействующие системы"),("users","2. Группы пользователей и полномочия"),("externalDependencies","2. Размещение в ЦОД, облаках и внешние зависимости"),("physicalConditions","2. Физические условия размещения"),("protection","2. Применяемая система защиты"),("consequences","3. Возможные негативные последствия"),("impactObjects","4. Объекты воздействия и интерфейсы"),("adversary","5. Источники угроз и категории нарушителей"),("adversaryRationale","5. Возможности, мотивация и основания выбора нарушителей"),("vulnerabilities","6. Уязвимости и предпосылки реализации угроз"),("assumptions","6. Допущения и ограничения"),("conclusion","7. Выводы и порядок актуализации модели")};
                var headings=new[]{"Общие положения","Описание систем и сетей и их характеристика как объектов защиты","Возможные негативные последствия от реализации (возникновения) угроз безопасности информации","Возможные объекты воздействия угроз безопасности информации","Источники угроз безопасности информации","Способы реализации (возникновения) угроз безопасности информации","Актуальные угрозы безопасности информации"};
                foreach(var group in required.GroupBy(f=>f.Item2[0]-'1')){foreach(var field in group)Required(process,field.Item1,"Модель угроз: "+field.Item2);data.Add((group.Key+1)+". "+headings[group.Key],group.Select(f=>new[]{f.Item2[3..],process?.Get(f.Item1)??""}).ToArray());}
                data.Add("7.1. Перечень актуальных угроз",(process?.Scenarios??new()).Where(s=>s.Relevance=="Актуальна").Select(s=>new[]{s.ThreatCode,s.Threat,s.Rationale}).ToArray());
                if(assets.Count==0)data.Issues.Add("Модель угроз: добавьте состав активов объекта");
                foreach(var scenario in process?.Scenarios??new())data.Add("Приложение 1. Сценарий "+scenario.ThreatCode+" · "+scenario.Threat,["Объект воздействия / компонент",scenario.Asset+" / "+scenario.Component],["Нарушитель и уровень возможностей",scenario.AdversaryCode.Length>0?scenario.AdversaryCode:process?.Get("adversary")??""],["Способ реализации",scenario.Method],["Негативные последствия",scenario.Consequence],["Сценарий и предпосылки",scenario.Rationale],["Актуальность",scenario.Relevance],["Меры противодействия",scenario.Measure]);
                data.Sections.Add(("Приложение 2. Состав и характеристики объекта защиты",new[]{new[]{"Компонент","Тип","Производитель / модель","ПО / версия"}}.Concat(assets.Select(a=>new[]{a.Name,a.Type,AssetSchema.Product(a),string.Join(" · ",new[]{a.Get("os"),a.Get("softwareVersion")}.Where(v=>v.Length>0))})).ToList()));
                data.Signatures.Add("Разработали:");foreach(var name in (process?.Get("developers")??"").Split('\n',StringSplitOptions.RemoveEmptyEntries))data.Signatures.Add("__________________ / "+name);
            }else{
                data.Landscape=true;
                bool unified=process!=null&&ComplianceProfiles.IsUnified(process);
                data.Introduction.Add(unified?"Оценка выполнена по общему набору применимых требований. Одна общая проверка подтверждает все связанные нормативные формулировки и применимые усиления. Дополнительные условия источников сохраняются. Заключение относится к указанному объекту и области оценки; процент выполнения не является показателем Кзи или Узи.":"Оценка выполнена по мерам приложения к приказу ФСТЭК России от 25.12.2017 №239 (ред. 28.08.2024) с учётом категории объекта, модели угроз и обоснованных результатов адаптации. Заключение относится к указанной области оценки.");
                foreach(var field in new[]{("basis","Основание проверки"),("scope","Область оценки"),("method","Методы и условия проверки"),("adaptationRationale","Адаптация базового набора"),("reviewers","Эксперты проверки"),("conclusion","Заключение по результатам проверки")}){Required(process,field.Item1,"Оценка: "+field.Item2);data.Add(field.Item2,["Сведения",process?.Get(field.Item1)??""]);}
                if(unified){
                    try{ComplianceProfiles.Validate(store,process!);EvidenceLibrary.ValidateAssessment(store,process!);}catch(InvalidOperationException ex){data.Issues.Add("Оценка: "+ex.Message);}
                    data.Add("Применимость нормативных документов",["Выбранный профиль",process!.Get("profile")],["Основание применимости и классификации",process.Get("regRationale")],["Отраслевые и специальные требования",process.Get("regAdditionalScope")],["Обоснование ручного объединения",process.Get("regMergeRationale","Не выполнялось")],["Версия набора / дата сверки",process.Get("compliancePackVersion")+" / "+ComplianceProfiles.Pack.AsOf]);
                    data.Add("Способ подбора",["Выбор требований",ComplianceSelection.Automatic(process)?"Автоматически по карточке объекта":"По признакам, указанным в оценке"],["Источник признаков",obj!.Name+" / "+obj.Organization]);
                    data.Sections.Add(("Почему применяются нормативные документы",new[]{new[]{"Нормативный документ","Решение и причина","Признаки и правовое основание"}}.Concat(ComplianceSelection.Snapshot(obj!,process).Select(d=>new[]{d.Title,d.Status+". "+d.Reason,d.Facts+"\n"+d.Basis})).ToList()));
                    data.Add("Признаки системы",ComplianceProfiles.Keys.Where(k=>!new[]{"regRationale","regAdditionalScope"}.Contains(k)).Select(k=>new[]{k switch{"regGis"=>"Статус государственной / муниципальной ИС","regPd"=>"Обработка ПДн","regPdLevel"=>"Уровень защищённости ПДн","regAsutp"=>"Применимость №31 к АСУ ТП","regAsutpClass"=>"Класс АСУ ТП","regGisClass"=>"Класс по №117","regCrypto"=>"Необходимость СКЗИ","regAttestation"=>"Аттестация","regSopkaTools"=>"Средства ГосСОПКА",_=>k},process.Get(k)}).ToArray());
                }else{
                    var baseline=obj.Category is "I" or "II" or "III"?ReferenceCatalogs.Baseline(store,obj.Category):new List<Control>();if(baseline.Count==0||process?.Get("baselineCategory")!=obj.Category||baseline.Any(c=>!(process?.Controls.Any(x=>x.Code==c.Code&&x.Name==c.Name&&x.Domain==c.Domain)??false)))data.Issues.Add("Оценка: загрузите и оцените действующий базовый набор №239 для категории объекта");
                }
                var controls=type=="План устранения несоответствий"?(process?.Controls??new()).Where(c=>c.State is "Не реализовано" or "Частично"):process?.Controls??new();
                static string Label(RequirementReference r)=>r.SourceTitle.Split('·')[0].Trim()+" · "+r.Code;
                data.Sections.Add(("Результаты по мерам защиты",new[]{new[]{"Код / мера","Состояние","Подтверждение / обоснование","Мероприятия"}}.Concat(controls.Select(c=>new[]{c.Code+" · "+c.Name+(c.Requirements.Count>0?"\nОснования: "+string.Join("; ",c.Requirements.Select(Label)):""),c.State,EvidenceLibrary.Describe(c),c.Recommendation})).ToList()));
                if(unified){
                    data.Introduction.Add("Подтверждения и мероприятия приведены в таблице результатов. Матрица покрытия связывает каждый нормативный пункт с общей проверкой; редакции, адреса и контрольные суммы всех использованных публикаций приведены в перечне источников.");
                    data.Sections.Add(("Матрица покрытия нормативных требований",new[]{new[]{"Нормативный документ / пункт","Общая проверка","Результат"}}.Concat(controls.SelectMany(c=>c.Requirements.Select(r=>new[]{Label(r),c.Code,c.State}))).ToList()));
                    var sourceFiles=process!.Controls.SelectMany(c=>c.Requirements).GroupBy(r=>(r.SourceId,r.Url,r.Sha256,r.Edition)).Select(g=>g.First());
                    data.Add("Источники нормативного набора",sourceFiles.Select(r=>new[]{r.SourceTitle,r.Edition+"\n"+r.Url+"\nSHA-256: "+r.Sha256}).ToArray());
                }
                var tasks=store.All("tasks").Where(t=>t.OrganizationId==orgId&&t.Get("sourceId")==process?.Id).ToList();
                data.Sections.Add(("Задачи по оценке",new[]{new[]{"Задача","Ответственный","Срок","Статус"}}.Concat(tasks.Select(t=>new[]{t.Name,t.Owner,t.DueText,t.Status})).ToList()));
                if(type=="План устранения несоответствий")foreach(var gap in controls)if(!tasks.Any(t=>t.Get("controlId")==gap.Id&&t.Owner.Length>0&&t.Due.HasValue))data.Issues.Add("План: назначьте исполнителя и срок по мере "+gap.Code);
                foreach(var name in (process?.Get("reviewers")??"").Split('\n',StringSplitOptions.RemoveEmptyEntries))data.Signatures.Add("Проверил: __________________ / "+name);
            }
        }
        data.Signatures.Add(data.SignerPosition+" __________________ / "+data.SignerName);
        data.Signatures.Add("М.П. (при наличии)                         «___» ______________ 20___ г.");
        if(data.Date.Length>0&&!DateTime.TryParse(data.Date,CultureInfo.GetCultureInfo("ru-RU"),DateTimeStyles.None,out _))data.Issues.Add("Укажите корректную дату документа");
        data.Issues=data.Issues.Distinct().ToList();
        WorkIssues.Populate(store,obj,data);
        if(forSigning&&data.Issues.Count>0)throw new InvalidOperationException("Документ не готов к подписанию:\n• "+string.Join("\n• ",data.Issues));
        return data;
    }
    static void CategoryCheck(Store store,Record obj,Record? category,ReportData data)
    {
        if(category==null)return;var required=store.All("catalogs").Where(c=>c.Status=="Активен"&&c.Type=="Показатель"&&c.Get("namespace")=="PP127").ToList();
        data.Issues.AddRange(CategorizationRules.Issues(category,obj));
        if(required.Count!=30||category.Questions.Count!=30||required.Any(c=>category.Questions.Count(q=>q.Code==c.Code&&q.Indicator==c.Name&&q.SourceSha256==c.Get("sourceSha256"))!=1))data.Issues.Add("Категорирование: требуется полный актуальный опросный лист ПП №127 (30 строк), а не устаревший набор");
        if(category.Category!=Workflow.SuggestedCategory(category)||obj.Category!=category.Category||obj.Get("categoryProcessId")!=category.Id)data.Issues.Add("Завершите категорирование и синхронизируйте решение комиссии с объектом");
        foreach(var q in category.Questions)if(Placeholder(q.Rationale))data.Issues.Add("Категорирование: заполните фактическое обоснование показателя "+q.Code);
        if(category.Get("actNumber").Length==0||category.Get("actDate").Length==0)data.Issues.Add("Категорирование: укажите номер и дату акта");
    }
}
