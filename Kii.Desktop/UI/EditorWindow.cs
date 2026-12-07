using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using Microsoft.Win32;
using Kii.Core;
using Control = Kii.Core.Control;

namespace Kii.UI;

public sealed partial class EditorWindow : Window
{
    readonly Store store;
    Record record;
    readonly List<Action> readers = new();
    readonly List<DataGrid> editableGrids = new();
    readonly List<Attachment> newFiles = new();
    readonly Grid root = new();
    readonly CardSections tabs = new();
    TextBlock summary = null!;
    TextBlock cardHeading=null!;TextBlock organizationHeading=null!;Border stateHeading=null!;
    TextBlock error = null!;
    public bool Saved { get; private set; }
    UnsavedChanges? draftGuard;
    bool locked => !store.CanEdit || (record.Module=="organizations"&&!store.IsAdministrator) || Modules.IsClosed(record.Status) || record.Module=="documents" || (record.Module=="catalogs"&&record.Get("namespace").Length>0);
    bool isProcess => record.Module is "categories" or "threats" or "compliance";
    public EditorWindow(Store store, Record source)
    {
        if(!Modules.Available(source.Module))throw new InvalidOperationException("Раздел недоступен.");
        this.store=store;record=source.Clone();if(ComplianceSelection.Automatic(record))ComplianceSelection.Sync(store,record);
        Title=record.Name.Length==0?Modules.Of(record.Module).Title:record.Name;
        MinWidth=1040;MinHeight=680;Ui.Fit(this,1260,830);WindowStartupLocation=WindowStartupLocation.CenterOwner;
        Content=root;
        Closed+=(_,_)=> { var retained=store.Find(record.Id)?.Attachments.Select(a=>a.Id).ToHashSet()??new HashSet<string>();foreach(var f in newFiles.Where(a=>!retained.Contains(a.Id))) {try {File.Delete(store.ResolveFile(f));}catch(IOException){} } };
        PreviewKeyDown+=(_,e)=>{if(e.Key==Key.S&&Keyboard.Modifiers==ModifierKeys.Control&&!locked){Attempt(()=>Save(close:false));e.Handled=true;}};
        Build();if(!locked)Pull();draftGuard=new UnsavedChanges(this,()=>{if(!locked)Pull();return Editing.Snapshot(record);},()=>Save(close:false));
    }
    void Build()
    {
        int tabIndex=tabs.SelectedIndex;
        readers.Clear();editableGrids.Clear();root.Children.Clear();root.RowDefinitions.Clear();tabs.Items.Clear();
        root.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});root.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});root.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        var displayName=record.Module=="catalogs"&&record.Code.Length>0?record.Code+" · "+record.Type:string.IsNullOrWhiteSpace(record.Name)?"Новая запись":record.Name.Length>160?record.Name[..157]+"…":record.Name;
        var titleText=Ui.Text(displayName,23,bold:true);cardHeading=titleText;titleText.ToolTip=record.Name;
        var top=Ui.Stack(Ui.Text((record.Module=="objects"?(InformationSystems.IsKii(store,record)?"Объекты КИИ":"Информационные системы"):Modules.Of(record.Module).Title).ToUpperInvariant()+"   /   "+record.ShortId,10,"#81979E",true),Ui.Gap(10),titleText,Ui.Gap(12));
        stateHeading=Ui.Pill(record.Status);organizationHeading=Ui.Text(record.Organization,11,"#7D9298");var state=Ui.Row(stateHeading,new Border{Width=12},organizationHeading);top.Children.Add(state);
        if(record.Module!="documents"&&(!store.CanEdit||record.Module=="organizations"&&!store.IsAdministrator))top.Children.Add(Ui.Text("Просмотр · роль "+store.Session?.Role+". Изменение этой карточки недоступно.",11,"#AB6D24"));
        var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center};
        void Act(string label,Action action,bool primary=false){if(!store.CanEdit&&label is not "Документ  ↗" and not "План работ")return;var b=Ui.Button(label,()=>Attempt(action),primary);b.Margin=new Thickness(9,0,0,0);actions.Children.Add(b);}
        if(record.Status=="Архив")Act("Восстановить из архива",()=>{record.Status="Активен";Build();});
        else if(locked&&record.Module=="categories")Act("Создать пересмотр",CreateCategoryRevision,true);
        else if(locked&&record.Module is "threats" or "compliance" or "tasks")Act("Вернуть в работу",()=>{record.Status=record.Module switch{"categories"=>"В работе","threats"=>"Моделирование","compliance"=>"Оценка",_=>"В работе"};if(ComplianceSelection.Automatic(record))ComplianceSelection.Sync(store,record);Build();});
        else if(isProcess){
            if(record.Status=="Черновик")Act("Начать процесс",()=>{Pull();Workflow.Validate(record,store);record.Status=record.Module switch{"categories"=>"В работе","threats"=>"Моделирование",_=>"Оценка"};Save(close:false);Build();},true);
            else Act(record.Module=="categories"?"Завершить категорирование":record.Module=="threats"?"Завершить моделирование":"Завершить оценку",()=>Save(complete:true),true);
        } else if(record.Module=="tasks"&&!locked){
            if(record.Status=="Новая")Act("Взять в работу",()=>Transition("В работе"),true);
            else if(record.Status=="В работе")Act("На проверку",()=>Transition("На проверке"));
            Act("Завершить задачу",()=>Save(complete:true),true);

        }
        if(record.Module=="objects"&&store.Find(record.Id)!=null)Act("План работ",()=>{if(!locked)Save(close:false);new WorkRouteWindow(store,store.Find(record.Id)!){Owner=this}.ShowDialog();record=store.Find(record.Id)!;Build();draftGuard?.Saved();});
        if(record.Module=="objects"&&store.Find(record.Id)!=null&&!locked&&store.IsAdministrator)Act("Сменить организацию",MoveOrganization);
        if(record.Module is "objects" or "categories" or "threats" or "compliance")Act("Документ  ↗",()=>{
            if(!locked)Save(close:false);
            var obj=record.Module=="objects"?record:store.Find(record.ObjectId);
            var type=record.Module switch{"categories"=>"Акт категорирования","threats"=>"Модель угроз","compliance"=>"Оценка соответствия",_=>"Сведения об объекте КИИ"};
            new ReportWindow(store,obj,type){Owner=this}.ShowDialog();if(store.Find(record.Id) is {} refreshed){record=refreshed;Build();draftGuard?.Saved();}
        });
        var header=Ui.Columns(top,actions,1.35,1);var hb=new Border{Background=Ui.Brush("White"),Padding=new Thickness(26,21,26,18),BorderBrush=Ui.Brush("#E3EAEC"),BorderThickness=new Thickness(0,0,0,1),Child=header};root.Children.Add(hb);
        AddTab("Основное",record.Module=="catalogs"&&record.Get("namespace").Length>0?CatalogDetails():MainForm(),!locked||record.Module=="catalogs");
        switch(record.Module){
            case "assets":AddTab("Характеристики",AssetSpecifications(),!locked);AddTab("Эксплуатация и защита",AssetOperations(),!locked);AddTab("Классификация БДУ",Ui.Scroll(Ui.Card(AssetBduFields())),!locked);break;
            case "objects":AddTab("Характеристики системы",SystemSpecifications(),!locked);AddTab("Категория значимости",CategorySelection(),!locked);AddTab("Связи и состав",Relations(),true);AddTab("Применимость норм",ComplianceApplicability(),!locked);break;
            case "categories":AddTab("Основание",CategorizationBasis(),!locked);AddTab("Исходные данные",CategorizationInputs(),!locked);AddTab("Отраслевые особенности",CategorizationSectors(),true);AddTab("Опросный лист",Questionnaire(),!locked);AddTab("Направление и сроки",CategorizationSubmission(),true);break;
            case "threats":AddTab("Сценарии угроз",Scenarios(),!locked);break;
            case "compliance":AddTab("Проверка мер",Controls(),true);AddTab("План устранения",Remediation(),true);AddTab("Применимость норм",ComplianceApplicability(),!locked||ComplianceSelection.Automatic(record));AddTab("Нормативные источники",ComplianceSources(),true);AddTab("Изменения требований",ComplianceChangesTab(),true);break;
            case "documents":AddTab("Согласование и направление",DocumentTracking(),true);break;
            case "catalogs":AddTab("Связи справочника",CatalogRelations(),true);break;
        }
        if(record.Module is "organizations" or "objects" or "categories" or "threats" or "compliance")AddTab(record.Module=="objects"?"Форма №236":"Реквизиты документов",PublicationFields(),!locked);
        AddTab("Вложения ("+record.Attachments.Count+")",Attachments(),true);
        AddTab("Заметки",Discussion(),true);
        AddTab("История",History(),true);
        tabs.Margin=new Thickness(0);tabs.SelectedIndex=Math.Clamp(tabIndex,0,tabs.Items.Count-1);var tabHost=StableTabs();tabHost.Margin=new Thickness(24,7,24,16);Grid.SetRow(tabHost,1);root.Children.Add(tabHost);
        summary=Ui.Text(Summary(),11,"#6F898F");error=Ui.Text("",11,"#C56252");error.MaxWidth=700;
        var bottomLeft=Ui.Stack(summary,Ui.Gap(5),new ScrollViewer{Content=error,MaxHeight=96,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
        var cancel=Ui.Button("Закрыть",()=>Close());
        var save=Ui.Button("Сохранить",()=>Attempt(()=>Save(close:false)),true,"Ctrl+S — сохранить без закрытия");save.IsEnabled=!locked;save.Margin=new Thickness(10,0,0,0);
        var saveClose=Ui.Button("Сохранить и закрыть",()=>Attempt(()=>Save(close:true)));saveClose.IsEnabled=!locked;saveClose.Margin=new Thickness(10,0,0,0);
        var bottom=Ui.Columns(bottomLeft,Ui.Row(cancel,save,saveClose),3,2);var bb=new Border{Background=Ui.Brush("White"),Padding=new Thickness(26,14,26,14),BorderBrush=Ui.Brush("#E3EAEC"),BorderThickness=new Thickness(0,1,0,0),Child=bottom};Grid.SetRow(bb,2);root.Children.Add(bb);
    }
    void AddTab(string title,UIElement content,bool enabled){var item=new TabItem{Header=title,Content=content};if(!enabled)MakeReadOnly(content);tabs.Items.Add(item);}
    static void MakeReadOnly(DependencyObject root){if(root is TextBox t)t.IsReadOnly=true;if(root is ComboBox c){c.IsHitTestVisible=false;c.Focusable=false;}if(root is DatePicker d)d.IsEnabled=false;if(root is DataGrid g)g.IsReadOnly=true;if(root is Button b)b.IsEnabled=false;foreach(var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())MakeReadOnly(child);}
    void Attempt(Action action){try{action();}catch(Exception ex){if(error!=null)error.Text=ex.Message;else MessageBox.Show(this,ex.Message,"Проверка данных",MessageBoxButton.OK,MessageBoxImage.Warning);}}
    void Pull(){foreach(var g in editableGrids){g.CommitEdit(DataGridEditingUnit.Cell,true);g.CommitEdit(DataGridEditingUnit.Row,true);}foreach(var read in readers)read();}
    void Save(bool complete=false,bool close=true)
    {
        if(!store.CanEdit)throw new InvalidOperationException("Карточка открыта для чтения");
        Pull();
        if(store.Find(record.Id) is { } latest && latest.Updated > record.Updated)throw new InvalidOperationException("Запись изменена в другом окне. Закройте карточку и откройте её заново, чтобы увидеть актуальные данные.");
        var beforeControls=record.Controls;
        Workflow.Save(store,record,complete?"Завершено":"Изменено",complete);Saved=true;Title=record.Name;cardHeading.Text=record.Name.Length>160?record.Name[..157]+"…":record.Name;cardHeading.ToolTip=record.Name;organizationHeading.Text=record.Organization;if(stateHeading.Child is TextBlock stateText)stateText.Text=record.Status;
        draftGuard?.Saved();
        if(close){draftGuard?.Accept();DialogResult=true;}
        else{if(complete||beforeControls!=record.Controls||record.Module=="objects")Build();summary.Text="Сохранено в "+DateTime.Now.ToString("HH:mm:ss")+" · "+Summary();error.Text="";}
    }
    void Transition(string state){Pull();record.Status=state;Save(close:false);Build();}
    string Summary()=>record.Module switch{"categories"=>$"Оценено: {record.Questions.Count(q=>q.Answer!="Не оценено")} / {record.Questions.Count}   ·   Итог: {Workflow.SuggestedCategory(record)}","threats"=>$"Сценариев: {record.Scenarios.Count}   ·   Актуальных: {record.Scenarios.Count(s=>s.Relevance=="Актуальна")}","compliance" when ComplianceSelection.Automatic(record)&&record.Get("regAutoPending").Length>0=>"Подбор требований не завершён — заполните признаки в карточке объекта", "compliance"=>$"Мер: {record.Controls.Count}   ·   Выполнение: {Workflow.CompliancePercent(record):0}%   ·   Неприменимые исключены; частичные учитываются с весом 0,5",_=>"Локальное сохранение   ·   Ctrl+S — сохранить"};
    StackPanel TextField(string label,string value,Action<string> setter,bool multiline=false)
    {
        var t=new TextBox{Text=value};if(multiline){t.AcceptsReturn=true;t.TextWrapping=TextWrapping.Wrap;t.Height=90;t.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;t.VerticalContentAlignment=VerticalAlignment.Top;}readers.Add(()=>setter(t.Text.Trim()));return Ui.Field(label,t);
    }
    StackPanel F(string label,string key,bool multiline=false){var field=TextField(label,record.Get(key),v=>record.Fields[key]=v,multiline);((FrameworkElement)field.Children[1]).Tag="field:"+key;return field;}
    StackPanel Choice(string label,IEnumerable<string> options,string value,Action<string> setter,bool editable=false)
    {
        var combo=new ComboBox{ItemsSource=options,IsEditable=editable};if(options.Contains(value))combo.SelectedItem=value;else if(editable)combo.Text=value;else combo.SelectedIndex=-1;
        readers.Add(()=>setter(editable?combo.Text:combo.SelectedItem?.ToString()??""));
        var key=label switch{"Тип информационной системы"=>"type","Сфера деятельности"=>"sector","Эксплуатация сторонним лицом"=>"external","Взаимодействие с сетями общего пользования / Интернет"=>"publicNetworkConnection",_=>""};if(key.Length>0)combo.Tag="field:"+key;return Ui.Field(label,combo);
    }
    StackPanel ChoiceField(string label,string key,IEnumerable<string> options,string fallback="",bool editable=false){var field=Choice(label,options,record.Get(key,fallback),v=>record.Fields[key]=v,editable);((FrameworkElement)field.Children[1]).Tag="field:"+key;return field;}
    StackPanel DateField(string label,DateTime? value,Action<DateTime?> setter){var d=new DatePicker{SelectedDate=value};readers.Add(()=>{if(!string.IsNullOrWhiteSpace(d.Text)&&d.SelectedDate==null)throw new InvalidOperationException("Неверная дата: "+label);setter(d.SelectedDate);});return Ui.Field(label,d);}
    StackPanel D(string label,string key){var field=DateField(label,DateTime.TryParse(record.Get(key),out var d)?d:null,v=>record.Fields[key]=v?.ToString("yyyy-MM-dd")??"");((FrameworkElement)field.Children[1]).Tag="field:"+key;return field;}
    StackPanel ObjectField()
    {
        var choices=new[]{new ObjectChoice("","— Выберите объект —")}.Concat(store.All("objects").Where(o=>o.OrganizationId==record.OrganizationId&&o.Status!="Архив").OrderBy(o=>o.Name).Select(o=>new ObjectChoice(o.Id,o.Name))).ToList();
        var combo=new ComboBox{ItemsSource=choices,DisplayMemberPath="Name",SelectedValuePath="Id",SelectedValue=record.ObjectId};
        readers.Add(()=>{var id=combo.SelectedValue?.ToString()??"";if(record.ObjectId!=id&&(record.Scenarios.Count>0||record.Controls.Count>0||record.Status!="Черновик"||record.Module=="categories"&&record.ObjectId.Length>0)&&isProcess)throw new InvalidOperationException("Для другого объекта создайте отдельный процесс. Привязка действующего процесса сохраняется.");record.ObjectId=id;if(id.Length>0&&store.Find(id) is {} selectedObject){record.OrganizationId=selectedObject.OrganizationId;record.Organization=selectedObject.Organization;}});
        if(record.Module=="categories")combo.SelectionChanged+=(_,_)=>{if(!IsLoaded)return;Dispatcher.BeginInvoke(new Action(()=>Attempt(()=>{Pull();CategorizationRules.Initialize(record,store.Find(record.ObjectId));Build();})));};
        if(ComplianceSelection.Automatic(record))combo.SelectionChanged+=(_,_)=>Dispatcher.BeginInvoke(new Action(()=>Attempt(()=>{Pull();if(ComplianceSelection.Sync(store,record))Build();})));
        return Ui.Field(record.Module=="assets"?"Система / объект КИИ (при наличии)":"Система / объект КИИ *",combo);
    }
    UIElement MainForm()
    {
        if(record.Module=="organizations")return OrganizationForm();
        if(record.Module=="evidence")return EvidenceForm();
        var left=Ui.Stack();var right=Ui.Stack();
        var nameField=TextField("Наименование *",record.Name,v=>record.Name=v);((FrameworkElement)nameField.Children[1]).Tag="field:name";left.Children.Add(nameField);
        if(record.Module=="assets")left.Children.Add(AssetTypeField());
        if(Organizations.IsBusiness(record))left.Children.Add(OrganizationField());
        left.Children.Add(TextField("Ответственный / бизнес-владелец",record.Owner,v=>record.Owner=v));
        if(!isProcess&&record.Module is not "tasks")left.Children.Add(Choice("Статус",Modules.Statuses(record.Module),record.Status,v=>record.Status=v));
        if(record.Module is not "objects" and not "processes" and not "catalogs" and not "organizations")left.Children.Add(ObjectField());
        if(record.Module is "tasks" or "categories" or "threats" or "compliance")left.Children.Add(DateField(record.Module=="categories"?"Срок работ по отраслевому акту / решению комиссии":"Срок исполнения *",record.Due,v=>record.Due=v));
        switch(record.Module){
            case "objects":
                left.Children.Add(Choice("Тип информационной системы",["ИС","АСУ","ИТКС"],record.Type,v=>record.Type=v));
                left.Children.Add(Choice("Пометить как подлежащее категорированию",["Да","Нет","Требует определения"],record.Get("isKii"),v=>record.Fields["isKii"]=v));
                left.Children.Add(Choice("Сфера деятельности",Modules.Sectors,record.Get("sector"),v=>record.Fields["sector"]=v,true));
                left.Children.Add(F("Подразделение","department"));left.Children.Add(F("Администратор","admin"));left.Children.Add(D("Дата ввода в эксплуатацию","commissionDate"));
                right.Children.Add(Ui.Pill("Категория: "+record.CategoryText));right.Children.Add(Ui.Gap(16));right.Children.Add(Ui.Text("Источник: "+ObjectCategorization.SourceText(record),11,"#80969C"));right.Children.Add(Ui.Gap(8));right.Children.Add(Ui.Button("Выбрать категорию и источник",()=>tabs.SelectedItem=tabs.Items.OfType<TabItem>().First(t=>t.Header?.ToString()=="Категория значимости")));right.Children.Add(Ui.Gap(20));
                right.Children.Add(F("Адреса расположения","address",true));right.Children.Add(F("Назначение объекта","purpose",true));right.Children.Add(F("Архитектура","architecture"));
                right.Children.Add(Ui.Columns(F("RTO · время восстановления","rto"),F("RPO · допустимая потеря данных","rpo")));
                right.Children.Add(Choice("Эксплуатация сторонним лицом",["Нет","Да"],record.Get("external","Нет"),v=>record.Fields["external"]=v));right.Children.Add(F("Эксплуатирующая организация","operator"));right.Children.Add(F("Взаимодействие с сетями связи","network",true));right.Children.Add(F("Применимые отраслевые особенности категорирования","industryFeatures",true));
                break;
            case "assets":
                AddAssetBasic(left,right);
                break;
            case "processes":
                left.Children.Add(Choice("Критичность процесса",["Критический","Значимый","Вспомогательный"],record.Category,v=>record.Category=v));left.Children.Add(TextField("Тип процесса",record.Type,v=>record.Type=v));
                right.Children.Add(F("Негативные последствия нарушения","impact",true));right.Children.Add(F("Допустимое время простоя","rto"));right.Children.Add(F("Входы процесса","inputs",true));right.Children.Add(F("Результаты процесса","outputs",true));break;
            case "categories":
                left.Children.Add(Ui.Gap(8));left.Children.Add(Ui.Text("Комиссия по категорированию",16,bold:true));left.Children.Add(Ui.Gap(18));left.Children.Add(F("Номер приказа *","orderNumber"));left.Children.Add(D("Дата приказа *","orderDate"));left.Children.Add(F("Председатель комиссии *","chair"));left.Children.Add(F("Члены комиссии *","members",true));
                right.Children.Add(Ui.Text("Результат категорирования",16,bold:true));right.Children.Add(Ui.Gap(15));right.Children.Add(Ui.Pill("По опросному листу: "+Workflow.SuggestedCategory(record)));right.Children.Add(Ui.Gap(19));right.Children.Add(F("Номер акта","actNumber"));right.Children.Add(D("Дата акта","actDate"));right.Children.Add(D("Следующий плановый пересмотр *","nextReview"));right.Children.Add(Ui.Gap(15));right.Children.Add(Ui.Text("Заполните опросный лист по пяти группам показателей. Для каждого показателя укажите фактическое значение, категорию по применимому критерию и обоснование. Итогом станет наиболее высокая из указанных категорий: I, II или III. Если ни один показатель не даёт категорию — «Без категории». При установленной I категории расчёт остальных показателей можно не проводить (п.6 ПП №127).",12,"#748E95"));right.Children.Add(Ui.Gap(15));right.Children.Add(Ui.Text("ПП №127, редакция 07.11.2025: 30 строк показателей и подстрок. Точные значения III/II/I доступны в подробной форме. Учитывайте отраслевые особенности категорирования.",11,"#9A8B67"));break;
            case "threats":
                left.Children.Add(F("Актуальные нарушители *","adversary",true));left.Children.Add(F("Негативные последствия *","consequences",true));left.Children.Add(ModelBduFields());
                right.Children.Add(F("Границы и область оценки","scope",true));right.Children.Add(F("Допущения и ограничения","assumptions",true));right.Children.Add(F("Сведения о системе защиты","protection",true));right.Children.Add(Ui.Text("Выберите классификаторы БДУ ниже и состав активов. На вкладке «Сценарии угроз» сформируйте гипотезы для экспертной оценки актуальности.",12,"#7B9298"));break;
            case "compliance":
                left.Children.Add(Ui.Field("Профиль оценки",new TextBox{Text=record.Get("profile"),IsReadOnly=true,TextWrapping=TextWrapping.Wrap}));left.Children.Add(F("Основание и редакция нормативных документов","basis",true));
                right.Children.Add(F("Область оценки","scope",true));right.Children.Add(F("Метод и условия проверки","method",true));right.Children.Add(Ui.Pill(ComplianceSelection.Automatic(record)&&record.Get("regAutoPending").Length>0?"Подбор не завершён: нужны сведения":$"Выполнение мер: {Workflow.CompliancePercent(record):0}%"));right.Children.Add(Ui.Gap(18));right.Children.Add(Ui.Text(ComplianceSelection.Automatic(record)?"Требования подобраны автоматически по карточке объекта. На вкладке «Применимость норм» показаны причины включения каждого документа и недостающие сведения. Общая проверка подтверждает все связанные нормативные основания.":"На вкладке «Применимость норм» можно включить подбор по карточке объекта или сформировать набор по признакам этой оценки. Общая проверка подтверждает все связанные нормативные основания.",12,"#7B9298"));right.Children.Add(BaselineActions());break;
            case "tasks":
                left.Children.Add(Choice("Приоритет",["Низкая","Средняя","Высокая","Критическая"],record.Category,v=>record.Category=v));left.Children.Add(Choice("Категория задачи",["Поручение","Устранение несоответствий","Категорирование","Модель угроз","Инвентаризация"],record.Type,v=>record.Type=v,true));
                right.Children.Add(F("Результат выполнения * при завершении","result",true));right.Children.Add(F("Причина / дополнительные сведения","reason",true));
                if(record.Get("sourceId").Length>0){right.Children.Add(Ui.Text("Источник задачи",11,"#83979E"));right.Children.Add(Ui.Gap(7));right.Children.Add(Ui.Text(store.NameOf(record.Get("sourceId")),13,bold:true));right.Children.Add(Ui.Gap(14));right.Children.Add(Ui.Text("Выполнение задачи не меняет оценку меры автоматически. Эксперт повторно проверяет меру и обновляет её подтверждение.",11,"#83979E"));}
                break;
            case "catalogs":
                left.Children.Add(Choice("Вид справочника",ReferenceCatalogs.CatalogTypes,record.Type,v=>record.Type=v));left.Children.Add(F("Код","code"));left.Children.Add(TextField("Группа / домен",record.Category,v=>record.Category=v));
                right.Children.Add(F("Нормативный источник / редакция","source",true));right.Children.Add(F("Способ реализации угрозы","method",true));right.Children.Add(F("Меры защиты / рекомендации","measure",true));right.Children.Add(F("Мероприятия для плана устранения","recommendation",true));break;
            case "documents":
                right.Children.Add(Ui.Text("Организация на момент формирования: "+record.Get("snapshotOrganization",record.Organization),12,"#80959A"));right.Children.Add(Ui.Gap(12));right.Children.Add(Ui.Text("Сформированный документ — зафиксированный снимок данных. Создайте новый отчёт, чтобы отразить последующие изменения.",13,"#80959A"));break;
        }
        left.Children.Add(TextField(record.Module=="tasks"?"Содержание задачи":"Описание",record.Description,v=>record.Description=v,true));
        return Ui.Scroll(Ui.Columns(Ui.Card(left),Ui.Card(right)));
    }
    UIElement Relations()
    {
        var s=Ui.Stack(Ui.Text("Связанные процессы",16,bold:true),Ui.Gap(8),Ui.Text("Связь с неархивным процессом с критичностью «Критический» включает систему в реестр КИИ. Связи со значимыми и вспомогательными процессами сохраняются отдельно.",12,"#7D949B"),Ui.Gap(20));
        var processLinks=new ProcessLinksSelector(store.All("processes").Where(p=>p.OrganizationId==record.OrganizationId),record.Get("processIds").Split(',',StringSplitOptions.RemoveEmptyEntries),locked);
        s.Children.Add(processLinks);readers.Add(()=>record.Fields["processIds"]=string.Join(',',processLinks.SelectedIds));
        s.Children.Add(Ui.Gap(22));s.Children.Add(Ui.Text("Активы и связанные процессы управления",16,bold:true));s.Children.Add(Ui.Gap(12));
        var grid=Ui.GridView();grid.Height=325;grid.Columns.Add(Ui.Column("НАИМЕНОВАНИЕ","Name",-3));grid.Columns.Add(Ui.Column("РАЗДЕЛ","Section",150));grid.Columns.Add(Ui.Column("СТАТУС","Status",150));grid.Columns.Add(Ui.Column("ОТВЕТСТВЕННЫЙ","Owner",170));
        var composition=store.All().Where(r=>Modules.Available(r.Module)&&r.ObjectId==record.Id&&r.OrganizationId==record.OrganizationId).Select(r=>new{Name=r.Name,Section=Modules.Of(r.Module).Title,r.Status,r.Owner}).ToList();
        var compositionSearch=new TextBox{ToolTip="Поиск по наименованию, разделу и ответственному",Tag="system-composition-search"};var compositionCount=Ui.Text("",11,"#748E95");
        void FilterComposition(){var found=composition.Where(r=>(r.Name+" "+r.Section+" "+r.Owner+" "+r.Status).Contains(compositionSearch.Text.Trim(),StringComparison.CurrentCultureIgnoreCase)).ToList();grid.ItemsSource=found;compositionCount.Text=$"Показано: {found.Count} из {composition.Count}";}
        compositionSearch.TextChanged+=(_,_)=>FilterComposition();FilterComposition();s.Children.Add(Ui.Field("Поиск в составе системы",compositionSearch));s.Children.Add(grid);s.Children.Add(Ui.Gap(8));s.Children.Add(compositionCount);s.Children.Add(Ui.Gap(12));s.Children.Add(Ui.Text("Карточки активов и процессов открываются из соответствующих реестров. Процессы управления можно начать из панели объекта в реестре КИИ.",11,"#82999E"));return Ui.Scroll(Ui.Card(s));
    }
    UIElement DataTab(string intro,DataGrid grid,UIElement? extra=null)
    {
        var g=new Grid();g.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});g.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});g.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});
        var text=Ui.Text(intro,12,"#80959B");text.Margin=new Thickness(3,0,3,14);g.Children.Add(text);
        if(extra!=null){Grid.SetRow(extra,1);g.Children.Add(extra);}
        var card=Ui.Card(grid,0);card.Margin=new Thickness(0,12,0,0);Grid.SetRow(card,2);g.Children.Add(card);return g;
    }
    DataGrid EditGrid(){var g=new DataGrid{IsReadOnly=false,RowHeight=72};editableGrids.Add(g);g.CellEditEnding+=(_,_)=>Dispatcher.BeginInvoke(()=>{if(summary!=null)summary.Text=Summary();});return g;}
    UIElement Questionnaire()
    {
        var grid=EditGrid();questionGrid=grid;grid.Columns.Add(Ui.Column("КОД","Code",110));grid.Columns.Add(Ui.Column("ГРУППА","Group",180));grid.Columns.Add(Ui.Column("ПОКАЗАТЕЛЬ","Indicator",-2));grid.Columns.Add(Ui.Column("ФАКТИЧЕСКОЕ ЗНАЧЕНИЕ","Value",150));grid.Columns.Add(Ui.ChoiceColumn("КАТЕГОРИЯ","Answer",Modules.Answers,140));grid.Columns.Add(Ui.Column("ОБОСНОВАНИЕ *","Rationale",-2));grid.Columns.Add(Ui.Column("ОТРАСЛЕВОЙ ПРОФИЛЬ","SectorDisposition",220));grid.Columns.Add(Ui.Column("ПОВТОРНАЯ ПРОВЕРКА","SectorReviewText",140));grid.Columns[^1].IsReadOnly=true;grid.Columns[^2].IsReadOnly=true;grid.ItemsSource=record.Questions;grid.Columns[0].IsReadOnly=true;grid.Columns[1].IsReadOnly=true;grid.Columns[2].IsReadOnly=true;
        var group=new ComboBox{Width=300};group.Items.Add("Все группы показателей");foreach(var g in record.Questions.Select(q=>q.Group).Distinct())group.Items.Add(g);group.SelectedIndex=0;
        group.SelectionChanged+=(_,_)=>{grid.CommitEdit();CollectionViewSource.GetDefaultView(grid.ItemsSource).Filter=o=>group.SelectedIndex==0||((Question)o).Group==group.SelectedItem?.ToString();};
        var add=Ui.Button("＋ Показатель",()=>{Pull();record.Questions.Add(new Question{Group=group.SelectedIndex>0?group.SelectedItem!.ToString()!:"Дополнительные показатели",Indicator="Новый показатель"});grid.Items.Refresh();});add.Margin=new Thickness(10,0,0,0);add.Visibility=CategorizationRules.Current(record)?Visibility.Collapsed:Visibility.Visible;
        var remove=Ui.Button("Убрать выбранный",()=>{if(grid.SelectedItem is Question normative&&normative.Code.Length>0)throw new InvalidOperationException("Нормативный показатель сохраняется в листе. Для неприменимости выберите соответствующий ответ и обоснуйте его.");if(grid.SelectedItem is Question q&&Ui.Confirm("Убрать показатель из этого опросного листа? Справочник останется без изменений.")){record.Questions.Remove(q);grid.Items.Refresh();}});remove.Margin=new Thickness(10,0,0,0);
        var detail=Ui.Button("Подробно…",()=>{Pull();if(grid.SelectedItem is not Question q)throw new InvalidOperationException("Выберите показатель.");if(q.Code.Length>0){EditNormativeQuestion(q,grid);return;}var d=new DetailWindow("Показатель категорирования",new("group","Группа",q.Group),new("indicator","Показатель",q.Indicator,true),new("value","Фактическое значение и применимый критерий",q.Value,true),new("answer","Категория по показателю",q.Answer,Options:Modules.Answers),new("rationale","Обоснование решения",q.Rationale,true)){Owner=this};if(d.ShowDialog()==true){q.Group=d.Values["group"];q.Indicator=d.Values["indicator"];q.Value=d.Values["value"];q.Answer=d.Values["answer"];q.Rationale=d.Values["rationale"];grid.Items.Refresh();summary.Text=Summary();}});detail.Margin=new Thickness(10,0,0,0);
        var skip=Ui.Button("Не рассчитывать остальные (I)",()=>Attempt(()=>{Pull();int count=CategorizationRules.SkipRemaining(record);grid.Items.Refresh();summary.Text=Summary();error.Text="Отмечено строк: "+count+". Ранее заполненные значения сохранены.";}));skip.Margin=new Thickness(10,0,0,0);
        return DataTab("ПП №127, ред.07.11.2025: при I категории расчёт остальных показателей не проводится. Отметка пропуска отличается от неприменимости и допустима только при установленной I категории.",grid,Ui.Row(group,detail,skip,add,remove));
    }
    UIElement Scenarios()
    {
        var grid=EditGrid();grid.Columns.Add(Ui.Column("АКТИВ","Asset",180));grid.Columns.Add(Ui.Column("КОД КОМП.","ComponentCode",110));grid.Columns.Add(Ui.Column("КОМПОНЕНТ","Component",150));grid.Columns.Add(Ui.Column("КОД УГРОЗЫ","ThreatCode",110));grid.Columns.Add(Ui.Column("КОД СПОСОБА","MethodCode",110));grid.Columns.Add(Ui.Column("НАРУШИТЕЛЬ","AdversaryCode",110));grid.Columns.Add(Ui.Column("УГРОЗА","Threat",230));grid.Columns.Add(Ui.Column("ГРУППА","Group",150));grid.Columns.Add(Ui.Column("СПОСОБ РЕАЛИЗАЦИИ","Method",210));grid.Columns.Add(Ui.ChoiceColumn("АКТУАЛЬНОСТЬ","Relevance",Modules.Relevances,140));grid.Columns.Add(Ui.Column("ОБОСНОВАНИЕ *","Rationale",230));grid.Columns.Add(Ui.Column("ПОСЛЕДСТВИЯ","Consequence",210));grid.Columns.Add(Ui.Column("МЕРЫ ЗАЩИТЫ","Measure",240));grid.ItemsSource=record.Scenarios;grid.BeginningEdit+=(_,e)=>{if(e.Row.Item is Scenario s&&s.CatalogVersion.Length>0&&e.Column is DataGridBoundColumn {Binding:Binding b}&&b.Path.Path is "Asset" or "ComponentCode" or "Component" or "ThreatCode" or "MethodCode" or "AdversaryCode" or "Threat" or "Group" or "Method")e.Cancel=true;};
        var generate=Ui.Button("Сформировать по связям БДУ",()=>{Pull();Workflow.Validate(record,store);int count=Workflow.GenerateScenarios(store,record);grid.Items.Refresh();summary.Text=Summary();error.Text=$"Добавлено сценариев: {count}. Оцените актуальность каждого.";},true);
        var add=Ui.Button("＋ Свой сценарий",()=>{Pull();record.Scenarios.Add(new Scenario{Asset="Новый актив",Threat="Новый сценарий"});grid.Items.Refresh();});add.Margin=new Thickness(10,0,0,0);
        var remove=Ui.Button("Убрать выбранный",()=>{if(grid.SelectedItem is Scenario s&&Ui.Confirm("Убрать сценарий из модели?")){record.Scenarios.Remove(s);grid.Items.Refresh();summary.Text=Summary();}});remove.Margin=new Thickness(10,0,0,0);
        var detail=Ui.Button("Подробно…",()=>{Pull();if(grid.SelectedItem is not Scenario s)throw new InvalidOperationException("Выберите сценарий.");var d=new DetailWindow("Сценарий реализации угрозы",new("asset","Актив",s.Asset,ReadOnly:s.CatalogVersion.Length>0),new("component","Компонент",s.Component,ReadOnly:s.CatalogVersion.Length>0),new("threat","Угроза",s.Threat,true,ReadOnly:s.CatalogVersion.Length>0),new("group","Группа угроз",s.Group,ReadOnly:s.CatalogVersion.Length>0),new("method","Способ реализации",s.Method,true,ReadOnly:s.CatalogVersion.Length>0),new("relevance","Актуальность",s.Relevance,Options:Modules.Relevances),new("rationale","Обоснование",s.Rationale,true),new("consequence","Негативные последствия",s.Consequence,true),new("measure","Меры защиты",s.Measure,true)){Owner=this};if(d.ShowDialog()==true){s.Asset=d.Values["asset"];s.AssetId=store.All("assets").FirstOrDefault(a=>a.Name==s.Asset&&a.ObjectId==record.ObjectId&&a.OrganizationId==record.OrganizationId)?.Id??"";s.Component=d.Values["component"];s.Threat=d.Values["threat"];s.Group=d.Values["group"];s.Method=d.Values["method"];s.Relevance=d.Values["relevance"];s.Rationale=d.Values["rationale"];s.Consequence=d.Values["consequence"];s.Measure=d.Values["measure"];grid.Items.Refresh();summary.Text=Summary();}});detail.Margin=new Thickness(10,0,0,0);
        return DataTab("Гипотезы строятся только по существующим официальным связям объекта, компонента, угрозы, способа, уровня нарушителя, последствий и мер. Актуальность и применимость к конкретному активу оценивает эксперт.",grid,Ui.Row(generate,detail,add,remove));
    }
    UIElement Controls()
    {
        var grid=EditGrid();grid.IsReadOnly=locked;grid.SelectionMode=DataGridSelectionMode.Extended;grid.SelectionUnit=DataGridSelectionUnit.FullRow;
        grid.Columns.Add(Ui.Column("КОД / ПРОВЕРКА","Code",140));grid.Columns.Add(Ui.WrappedColumn("ТРЕБОВАНИЕ","Name",330));grid.Columns.Add(Ui.WrappedColumn("НОРМАТИВНЫЕ ОСНОВАНИЯ","NormativeSources",230));grid.Columns[^1].IsReadOnly=true;
        grid.Columns.Add(Ui.ChoiceColumn("СОСТОЯНИЕ","State",Modules.ControlStates,150));grid.Columns.Add(Ui.WrappedColumn("ПОДТВЕРЖДЕНИЕ *","Evidence",290));grid.Columns.Add(Ui.WrappedColumn("ДОКУМЕНТЫ","EvidenceSummary",240));grid.Columns[^1].IsReadOnly=true;grid.Columns.Add(Ui.Column("МЕРОПРИЯТИЯ","Recommendation",210));grid.ItemsSource=record.Controls;
        grid.BeginningEdit+=(_,e)=>{if(e.Row.Item is Control c&&(c.SourceId.Length>0||c.Requirements.Count>0)&&e.Column is DataGridBoundColumn {Binding:Binding b}&&b.Path.Path is "Code" or "Domain" or "Name")e.Cancel=true;};
        var domain=new ComboBox{Width=250};domain.Items.Add("Все домены требований");foreach(var d in record.Controls.Select(c=>c.Domain).Distinct())domain.Items.Add(d);domain.SelectedIndex=0;
        var sources=new ComboBox{Width=310,Margin=new Thickness(10,0,0,0)};sources.Items.Add("Все нормативные документы");foreach(var d in record.Controls.SelectMany(c=>c.Requirements).Select(r=>r.SourceTitle).Distinct())sources.Items.Add(d);sources.SelectedIndex=0;
        var query=new TextBox{Width=270,ToolTip="Поиск по коду, требованию, подтверждению и нормативным основаниям"};
        var state=new ComboBox{ItemsSource=new[]{"Все состояния","Нужна повторная проверка","Нет подтверждения"}.Concat(Modules.ControlStates).ToList(),SelectedIndex=0,Width=235,Margin=new Thickness(10,0,0,0)};
        var shown=Ui.Text("",11,"#748E95");
        void Filter(){grid.CommitEdit();var matches=record.Controls.Where(c=>WorkingViews.ControlMatches(store,record,c,query.Text,state.SelectedItem?.ToString()??"",domain.SelectedIndex>0?domain.SelectedItem?.ToString()??"":"",sources.SelectedIndex>0?sources.SelectedItem?.ToString()??"":"")).Select(c=>c.Id).ToHashSet();CollectionViewSource.GetDefaultView(grid.ItemsSource).Filter=o=>o is Control c&&matches.Contains(c.Id);shown.Text="Показано "+matches.Count+" из "+record.Controls.Count;}
        query.TextChanged+=(_,_)=>Filter();state.SelectionChanged+=(_,_)=>Filter();applyControlFilter=value=>{query.Clear();state.SelectedItem=value;Filter();};
        domain.SelectionChanged+=(_,_)=>Filter();sources.SelectionChanged+=(_,_)=>Filter();
        selectComplianceControl=c=>{domain.SelectedIndex=0;sources.SelectedIndex=0;query.Clear();state.SelectedIndex=0;Filter();tabs.SelectedIndex=1;grid.SelectedItem=c;grid.ScrollIntoView(c);grid.Focus();};
        var add=Ui.Button("＋ Требование",()=>{Pull();record.Controls.Add(new Control{Code="ДОП-"+Guid.NewGuid().ToString("N")[..6].ToUpperInvariant(),Name="Дополнительное требование",Domain="Отраслевые и специальные требования"});grid.Items.Refresh();});
        var remove=Ui.Button("Убрать выбранную",()=>{if(grid.SelectedItem is Control baseline&&(baseline.Requirements.Count>0||record.Get("baselineCodes").Split(',').Contains(baseline.Code)))throw new InvalidOperationException("Нормативные требования сохраняются в оценке. Неприменимость оформляйте состоянием и обоснованием; состав норм изменяется на вкладке применимости.");if(grid.SelectedItem is Control c&&Ui.Confirm("Убрать требование из оценки?")){record.Controls.Remove(c);grid.Items.Refresh();}});remove.Margin=new Thickness(10,0,0,0);
        var detail=Ui.Button("Подробно…",()=>{if(!locked)Pull();if(grid.SelectedItem is not Control c)throw new InvalidOperationException("Выберите проверку.");var normative=c.SourceId.Length>0||c.Requirements.Count>0;var d=new DetailWindow(locked,"Оценка требования",new("code","Код",c.Code,ReadOnly:normative),new("domain","Домен",c.Domain,ReadOnly:normative),new("name","Требование",c.Name,true,ReadOnly:normative),new("norms","Все формулировки и применимые усиления — подтвердите каждое основание",c.NormativeText,true,ReadOnly:true),new("state","Общий результат по всем основаниям",c.State,Options:Modules.ControlStates),new("evidence","Подтверждение / обоснование по всем основаниям",c.Evidence,true),new("recommendation","Мероприятия по устранению",c.Recommendation,true)){Owner=this};if(d.ShowDialog()==true){c.Code=d.Values["code"];c.Domain=d.Values["domain"];c.Name=d.Values["name"];c.State=d.Values["state"];c.Evidence=d.Values["evidence"];c.Recommendation=d.Values["recommendation"];grid.Items.Refresh();summary.Text=Summary();}});detail.Margin=new Thickness(10,0,0,0);
        var merge=Ui.Button("Объединить проверки",()=>Attempt(()=>{
            Pull();var chosen=grid.SelectedItems.Cast<Control>().ToList();if(chosen.Count!=2)throw new InvalidOperationException("Выберите две проверки с Ctrl. Все формулировки останутся в общей проверке.");
            var d=new DetailWindow("Объединение проверок",new("requirements","Формулировки, которые будут проверяться вместе",chosen[0].NormativeText+"\n\n"+chosen[1].NormativeText,true,ReadOnly:true),new("reason","Обоснование общей проверки без исключения дополнительных условий", "",true)){Owner=this};
            if(d.ShowDialog()!=true)return;ComplianceProfiles.Merge(store,record,chosen[0],chosen[1],d.Values["reason"]);Build();
        }));merge.IsEnabled=ComplianceProfiles.IsUnified(record);merge.Margin=new Thickness(10,0,0,0);
        var evidence=Ui.Button("Подтверждающие документы…",()=>AttachEvidence(grid.SelectedItems.Cast<Control>().ToList(),grid));
        var advice=Ui.Button("Рекомендации…",()=>Attempt(()=>{if(!locked)Pull();if(grid.SelectedItem is not Control c)throw new InvalidOperationException("Выберите проверку.");ShowRemediationAdvice(c);grid.Items.Refresh();}));
        add.IsEnabled=!locked;remove.IsEnabled=!locked;merge.IsEnabled=!locked&&ComplianceProfiles.IsUnified(record);evidence.IsEnabled=!locked;var advanced=Ui.Advanced(add,remove,merge);Filter();grid.RowHeight=double.NaN;grid.MinRowHeight=58;
        return DataTab((ComplianceChanges.History(record).LastOrDefault() is {} last?"Последнее изменение набора: "+last.Date.ToString("dd.MM.yyyy HH:mm")+". "+last.Summary+". Подробнее — вкладка «Изменения требований».\n":"")+"Общая проверка подтверждает ВСЕ связанные формулировки. Полные тексты, условия и усиления доступны через «Подробно». Для частично выполненных и невыполненных требований доступны рекомендации по устранению.",grid,Ui.Stack(Ui.Row(query,state),Ui.Gap(10),Ui.Row(domain,sources),Ui.Gap(10),Ui.Row(detail,evidence,advice,advanced),shown));
    }
    UIElement Remediation()
    {
        var s=Ui.Stack(Ui.Text("План устранения несоответствий",18,bold:true),Ui.Gap(9),Ui.Text("Для каждой частично реализованной или невыполненной меры создаётся отдельная задача. Повторная генерация не создаёт дубликатов, включая завершённые задачи.",12,"#7F969C"),Ui.Gap(18));
        var button=Ui.Button("Сохранить оценку и сформировать задачи",()=>Attempt(()=>{Pull();Workflow.Validate(record,store);Save(close:false);int count=Workflow.CreateRemediationTasks(store,record);Saved=true;Build();tabs.SelectedIndex=2;error.Text="Создано задач: "+count;}),true);button.IsEnabled=!locked;s.Children.Add(button);s.Children.Add(Ui.Gap(20));
        var update=Ui.Button("Сохранить и обновить открытые задачи",()=>Attempt(()=>{Save(close:false);var count=Workflow.UpdateRemediationTasks(store,record);Saved=true;Build();tabs.SelectedIndex=2;error.Text="Обновлено задач: "+count;}));update.IsEnabled=!locked;s.Children.Add(update);s.Children.Add(Ui.Gap(12));
        var gaps=record.Controls.Where(c=>c.State is "Не реализовано" or "Частично").ToList();var gapCount=Ui.Text($"Несоответствий: {gaps.Count}",14,bold:true);s.Children.Add(gapCount);s.Children.Add(Ui.Gap(12));
        var grid=Ui.GridView();grid.Height=220;grid.Columns.Add(Ui.Column("КОД","Code",100));grid.Columns.Add(Ui.Column("МЕРА","Name",-2));grid.Columns.Add(Ui.Column("СОСТОЯНИЕ","State",140));grid.Columns.Add(Ui.Column("МЕРОПРИЯТИЯ","Recommendation",-2));grid.ItemsSource=gaps;s.Children.Add(grid);s.Children.Add(Ui.Gap(12));
        var preview=Ui.Stack();s.Children.Add(preview);
        void Preview(){preview.Children.Clear();if(grid.SelectedItem is not Control c)return;
            var options=RemediationAdvice.For(record,store.Find(record.ObjectId),c);
            preview.Children.Add(Ui.Text("Варианты для "+c.Code,15,bold:true));preview.Children.Add(Ui.Gap(8));
            preview.Children.Add(Ui.Text(string.Join("\n",options.GroupBy(o=>o.Kind).Select(g=>g.Key+": "+string.Join("; ",g.Select(o=>o.Solution is {} solution?o.Title+" ("+solution.Manufacturer+")":o.Title).Distinct()))),12));
            preview.Children.Add(Ui.Gap(10));preview.Children.Add(Ui.Button("Подобрать системы и меры…",()=>Attempt(()=>{if(!locked)Pull();ShowRemediationAdvice(c);grid.Items.Refresh();Preview();}),true));}
        grid.SelectionChanged+=(_,_)=>Preview();if(gaps.Count>0)grid.SelectedIndex=0;s.Children.Add(Ui.Gap(20));
        s.IsVisibleChanged+=(_,_)=>{if(!s.IsVisible)return;Attempt(()=>{if(!locked)Pull();gaps=record.Controls.Where(RemediationAdvice.IsGap).ToList();gapCount.Text=$"Несоответствий: {gaps.Count}";grid.ItemsSource=gaps;if(gaps.Count>0)grid.SelectedIndex=0;else preview.Children.Clear();});};
        var tasks=Ui.GridView();tasks.Height=210;tasks.Columns.Add(Ui.Column("ЗАДАЧА","Name",-2));tasks.Columns.Add(Ui.StatusColumn());tasks.Columns.Add(Ui.Column("ОТВЕТСТВЕННЫЙ","Owner",180));tasks.Columns.Add(Ui.Column("СРОК","Deadline",130));tasks.ItemsSource=store.All("tasks").Where(t=>t.Get("sourceId")==record.Id&&t.OrganizationId==record.OrganizationId).ToList();s.Children.Add(Ui.Text("Созданные задачи",14,bold:true));s.Children.Add(Ui.Gap(12));s.Children.Add(tasks);return Ui.Scroll(Ui.Card(s));
    }
    void ShowRemediationAdvice(Control c)
    {
        if(!RemediationAdvice.IsGap(c))throw new InvalidOperationException("Укажите результат «Частично» или «Не реализовано», чтобы подобрать устранение несоответствия.");
        var dialog=new RemediationRecommendationsWindow(record,store.Find(record.ObjectId),c,locked){Owner=this};
        if(dialog.ShowDialog()==true&&!locked){RemediationAdvice.AddToPlan(c,dialog.Selected,DateTime.Today,record,store.Find(record.ObjectId));summary.Text="Рекомендации добавлены. Сохраните оценку; при необходимости обновите ранее созданную задачу.";}
    }
    UIElement Attachments()
    {
        var grid=Ui.GridView();grid.Columns.Add(Ui.Column("ИМЯ ФАЙЛА","Name",-3));grid.Columns.Add(Ui.Column("РАЗМЕР","SizeText",100));grid.Columns.Add(Ui.Column("SHA-256","Hash",-2));grid.ItemsSource=record.Attachments;
        var add=Ui.Button("＋ Прикрепить файл",()=>Attempt(()=>{var dialog=new OpenFileDialog{Multiselect=true,Title="Вложения · до 100 МБ на файл"};if(dialog.ShowDialog(this)!=true)return;foreach(var path in dialog.FileNames){var a=store.AddFile(path);record.Attachments.Add(a);newFiles.Add(a);}grid.Items.Refresh();}),true);add.IsEnabled=!locked;
        var export=Ui.Button("Сохранить выбранный как…",()=>Attempt(()=>{if(grid.SelectedItem is not Attachment a)throw new InvalidOperationException("Выберите вложение.");store.VerifyFile(a);var d=new SaveFileDialog{FileName=a.Name,Filter="Все файлы (*.*)|*.*"};if(d.ShowDialog(this)==true){if(Path.GetFullPath(d.FileName).StartsWith(store.Root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new IOException("Выберите папку вне хранилища рабочего пространства.");File.Copy(store.ResolveFile(a),d.FileName,true);}}));export.Margin=new Thickness(10,0,0,0);
        var remove=Ui.Button("Убрать вложение",()=>{if(grid.SelectedItem is Attachment a&&Ui.Confirm("Убрать вложение из карточки? Изменение вступит в силу после сохранения.")){record.Attachments.Remove(a);grid.Items.Refresh();}});remove.IsEnabled=!locked;remove.Margin=new Thickness(10,0,0,0);
        return DataTab("Файлы копируются в локальное хранилище. Перед выгрузкой проверяется SHA-256. Нажмите «Сохранить», чтобы зафиксировать список вложений.",grid,Ui.Row(add,export,remove));
    }
    UIElement Discussion()
    {
        var s=Ui.Stack(Ui.Text("Заметки по записи",16,bold:true),Ui.Gap(8),Ui.Text("Рабочие заметки. Записываются при сохранении карточки.",12,"#80969C"),Ui.Gap(20));
        var comments=new StackPanel();void Render(){comments.Children.Clear();foreach(var c in record.Comments.OrderByDescending(c=>c.Date)){var note=Ui.Card(Ui.Stack(Ui.Text(c.Author+"  ·  "+c.Date.ToString("dd.MM.yyyy HH:mm"),11,"#7B949B",true),Ui.Gap(9),Ui.Text(c.Text,13)),17);note.Margin=new Thickness(0,0,0,12);comments.Children.Add(note);}}Render();
        var input=new TextBox{AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,Height=90,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        if(!locked){readers.Add(()=>{if(input.Text.Trim().Length>0){record.Comments.Add(new Comment{Author=store.Author,Text=input.Text.Trim()});input.Clear();Render();}});s.Children.Add(input);s.Children.Add(Ui.Gap(10));s.Children.Add(Ui.Button("Добавить комментарий",()=>{if(string.IsNullOrWhiteSpace(input.Text))return;record.Comments.Add(new Comment{Author=store.Author,Text=input.Text.Trim()});input.Clear();Render();}));s.Children.Add(Ui.Gap(20));}s.Children.Add(comments);return Ui.Scroll(s);
    }
    UIElement History()
    {
        var grid=Ui.GridView();grid.Columns.Add(Ui.Column("ДАТА","Date",170));grid.Columns.Add(Ui.Column("ДЕЙСТВИЕ","Action",-2));grid.Columns.Add(Ui.Column("ПОЛЬЗОВАТЕЛЬ","Author",180));grid.ItemsSource=store.History(record.Id);return DataTab("Выберите сохранение, чтобы сравнить изменённые поля.",grid,Ui.Button("Что изменилось",()=>{if(grid.SelectedItem is Audit a)new AuditWindow(a){Owner=this}.ShowDialog();}));
    }
    sealed record ObjectChoice(string Id,string Name) { public override string ToString()=>Name; }
}
