using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using Kii.Core;
using Kii.UI;
using RegistryView=Kii.Core.RegistryView;

namespace Kii;
public partial class MainWindow : Window
{
    readonly Store store;
    Action? saveRegistryView;
    string current = "dashboard";
    readonly Dictionary<string, Button> navButtons = new();
    readonly List<(TextBlock Label,TextBlock Icon)> navigationLabels=[];
    readonly List<TextBlock> navigationHeadings=[];
    public MainWindow(Store store)
    {
        this.store = store; InitializeComponent();
        Ui.Fit(this,1480,920);
        foreach (var m in Modules.All.Where(m=>m.Key!="audit")) {
            if (m.Key is "systems" or "categories") {
                var heading = Ui.Text(m.Key == "systems" ? "ИНФРАСТРУКТУРА" : "ПРОЦЕССЫ КИИ", 9, "#6E969E", true); heading.Margin = new Thickness(26,14,0,7); Navigation.Children.Add(heading);navigationHeadings.Add(heading);
            }
            var icon = Ui.Icon(m.Icon, 16, "#8EB5BB"); icon.Margin = new Thickness(0,0,12,0);
            var label = Ui.Text(m.Title, 12, "#B6CCD1");navigationLabels.Add((label,icon));
            var button = new Button { Style = (Style)FindResource("Nav"), Content = Ui.Row(icon,label), Tag = m.Key, MinHeight=34, Padding=new Thickness(13,8,13,8), Margin=new Thickness(12,1,12,1) };
            System.Windows.Automation.AutomationProperties.SetName(button,m.Title);button.ToolTip=m.Title;
            button.Click += (_, _) => Navigate(m.Key); (m.Key is "catalogs" or "settings"?FooterNavigation:Navigation).Children.Add(button); navButtons[m.Key] = button;
        }
        PreviewKeyDown += (_, e) => {
            if (e.Key == Key.F5) { Navigate(current); e.Handled = true; }
            if (e.Key == Key.N && Keyboard.Modifiers == ModifierKeys.Control && CanCreate(current)) { OpenRecord(Workflow.New(current,store)); e.Handled = true; }
        };
        ToggleSidebar.Click+=(_,_)=>{bool collapsed=SidebarColumn.Width.Value>100;store.SetSetting("view:sidebar",collapsed?"collapsed":"expanded");ApplySidebar(collapsed);};
        InitializeOrganizations();
        Closed+=(_,_)=>saveRegistryView?.Invoke();
        Navigate("dashboard");
    }
    void ApplySidebar(bool collapsed)
    {
        SidebarColumn.Width=new GridLength(collapsed?72:244);
        SidebarLogo.Visibility=collapsed?Visibility.Collapsed:Visibility.Visible;
        SidebarHeader.Margin=collapsed?new Thickness(14,22,14,14):new Thickness(16,22,16,14);
        ToggleSidebar.Margin=new Thickness(0);ToggleSidebar.Width=collapsed?44:30;ToggleSidebar.Content=Ui.Icon(collapsed?"\uE76C":"\uE76B",16,"#B6CCD1");ToggleSidebar.ToolTip=collapsed?"Развернуть меню":"Свернуть меню";
        System.Windows.Automation.AutomationProperties.SetName(ToggleSidebar,collapsed?"Развернуть меню":"Свернуть меню");
        foreach(var pair in navigationLabels){pair.Label.Visibility=collapsed?Visibility.Collapsed:Visibility.Visible;pair.Icon.Margin=new Thickness(0,0,collapsed?0:12,0);}
        foreach(var heading in navigationHeadings)heading.Visibility=collapsed?Visibility.Collapsed:Visibility.Visible;
        foreach(var button in navButtons.Values){button.Padding=collapsed?new Thickness(14,10,14,10):new Thickness(13,8,13,8);button.MinHeight=collapsed?40:34;}
    }
    bool CanCreate(string key) => store.CanEdit&&(key!="organizations"||store.IsAdministrator)&&(key is "organizations" or "systems" or "objects" or "assets" or "processes" or "categories" or "threats" or "compliance" or "tasks" or "catalogs" or "evidence");
    public void Navigate(string key)
    {
        Ui.Safe(() => {
            saveRegistryView?.Invoke();saveRegistryView=null;
            RefreshOrganizations();ApplySidebar(store.Setting("view:sidebar")=="collapsed");
            if(!Modules.Available(key))key="dashboard";
            current = key; PageHost.Children.Clear();
            Breadcrumb.Text = key=="audit"?"Настройки   /   Журнал событий":Modules.Of(key).Title;
            foreach (var pair in navButtons) ThemeManager.Bind(pair.Value,Button.BackgroundProperty,pair.Key == (key=="audit"?"settings":key) ? "#2B5B5D" : "Transparent");
            StatusText.Text = "";
            UIElement page = key switch { "dashboard" => Dashboard(), "settings" => SettingsPage(), "reports" => ReportsPage(), "catalogs" => CatalogsPage(), "audit" => SettingsPage(showAudit:true), _ => Registry(key) };
            PageHost.Children.Add(page);
        });
    }
    public void OpenRecord(Record r)
    {
        var editor = new EditorWindow(store, r) { Owner = this };
        editor.ShowDialog();
        if(editor.Saved){var saved=store.Find(r.Id);if(saved?.Module=="organizations")Organizations.Select(store,saved.Id);else if(saved!=null&&Organizations.IsBusiness(saved)&&saved.OrganizationId.Length>0&&Organizations.ActiveId(store).Length>0)Organizations.Select(store,saved.OrganizationId);}
        RefreshOrganizations();
        if(editor.Saved&&current=="objects"&&store.Find(r.Id) is {Module:"objects"} savedSystem&&!InformationSystems.IsKii(store,savedSystem))current="systems";
        if (editor.Saved) { Navigate(current); StatusText.Text = "Сохранено · " + DateTime.Now.ToString("HH:mm:ss") + " · " + r.Name; }
    }
    public void StartProcess(string module, Record obj)
    {
        var existing = store.All(module).FirstOrDefault(r => r.ObjectId == obj.Id && r.OrganizationId == obj.OrganizationId && !Modules.IsClosed(r.Status));
        existing??=store.All(module).FirstOrDefault(r=>r.ObjectId==obj.Id&&r.OrganizationId==obj.OrganizationId);
        if(existing==null&&!store.CanEdit)throw new InvalidOperationException("Создание процесса доступно специалисту или администратору");
        OpenRecord(existing ?? Workflow.New(module, store, obj.Id));
    }
    Grid PageLayout(string title, string subtitle, out WrapPanel toolbar, out Grid body)
    {
        var g = new Grid(); g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1,GridUnitType.Star) });
        var header = Ui.Stack(Ui.Text(title,27,bold:true), Ui.Gap(6), Ui.Text(subtitle,12,"#7B8F96")); header.Margin = new Thickness(0,0,0,23); g.Children.Add(header);
        toolbar = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0,0,0,18) }; Grid.SetRow(toolbar,1); g.Children.Add(toolbar);
        body = new Grid(); Grid.SetRow(body,2); g.Children.Add(body); return g;
    }
    UIElement Registry(string module)
    {
        var info = Modules.Of(module);
        var page = PageLayout(info.Title, info.Description, out var tools, out var body);
        var all = store.Visible(module);var view=RegistryView.Read(store,module);var selectedId=view.SelectedId;var viewKey=RegistryView.Key(store,module);
        if(module=="assets")foreach(var a in all)a.SystemName=store.NameOf(a.ObjectId);
        if(module is "objects" or "systems"){var processes=store.All("processes");foreach(var o in all)o.KiiReasonsText=string.Join("; ",InformationSystems.Reasons(o,processes));}
        if (CanCreate(module)) { var add = Ui.Button("＋  Добавить", () => OpenRecord(Workflow.New(module,store)), true, "Новая запись · Ctrl+N"); add.Margin = new Thickness(0,0,10,0); tools.Children.Add(add); }
        var grid = Ui.GridView();
        if(module=="catalogs") { var sources=Ui.Button("Паспорт данных",()=>new ReferenceSourcesWindow{Owner=this}.ShowDialog());sources.Margin=new Thickness(0,0,10,0);tools.Children.Add(sources); }
        if(module=="catalogs"){
            var header=page.Children[0];page.Children.RemoveAt(0);var openIndustry=Ui.Button("Перечень №360-р",()=>new Industry360Window{Owner=this}.ShowDialog());openIndustry.VerticalAlignment=VerticalAlignment.Top;var heading=Ui.Columns(header,openIndustry,4,1);page.Children.Add(heading);
        }
        List<Record> visible = new();
        var export = Ui.Button("↗  Выгрузить", () => {
            var dialog = new SaveFileDialog { Filter = "CSV UTF-8 (*.csv)|*.csv", FileName = info.Title + ".csv" };
            if (dialog.ShowDialog(this) == true) { Transfer.Export(dialog.FileName, visible, store); StatusText.Text = "Выгружено записей: " + visible.Count; }
        }); export.Margin = new Thickness(0,0,10,0); tools.Children.Add(export);
        if (store.CanEdit&&(module is "objects" or "systems" or "assets" or "processes" or "tasks" or "catalogs")) {
            var import = Ui.Button("Импорт", () => {
                var dialog = new OpenFileDialog { Filter = "CSV UTF-8 (*.csv)|*.csv" };
                if (dialog.ShowDialog(this) != true) return;
                var items = Transfer.ReadCsv(dialog.FileName,module,store);
                if (Ui.Confirm($"Будет добавлено записей: {items.Count}. Существующие записи сохранятся. Продолжить?", "Импорт")) { store.SaveMany(items,"Импорт CSV"); Navigate(module); StatusText.Text = "Импортировано: " + items.Count; }
            }, tooltip:"Шаблон колонок — в выгрузке этого реестра. Данные добавляются новыми записями."); import.Margin = new Thickness(0,0,14,0); tools.Children.Add(import);
        }
        var search = new TextBox { Width = module=="catalogs"?175:235, ToolTip = "Поиск по наименованию, организации, ответственному и полям" };
        tools.Children.Add(Ui.Row(Ui.Text("⌕",20,"#7B9097"),new Border { Width=8 },search));
        var filter = new ComboBox { Width = 140, Margin = new Thickness(12,0,0,0) }; filter.Items.Add("Все статусы"); foreach(var s in all.Select(r=>r.Status).Distinct().Order()) filter.Items.Add(s); filter.SelectedItem = module=="catalogs"?"Активен":"Все статусы"; tools.Children.Add(filter);
        var typeFilter = new ComboBox { Width = 175, Margin = new Thickness(10,0,0,0) }; typeFilter.Items.Add(module == "catalogs" ? "Все справочники" : "Все типы"); foreach(var type in all.Select(r=>r.Type).Where(t=>t.Length>0).Distinct().Order()) typeFilter.Items.Add(type); typeFilter.SelectedIndex=0;
        if (module is "objects" or "systems" or "assets" or "catalogs") tools.Children.Add(typeFilter);
        var systemFilter=new ComboBox{Width=235,DisplayMemberPath="Name",SelectedValuePath="Id",Margin=new Thickness(10,0,0,0),ItemsSource=new[]{new OrganizationChoice("","Все системы")}.Concat(store.Visible("systems").Select(o=>new OrganizationChoice(o.Id,o.Name))).ToList(),SelectedValue=view.SystemId};if(systemFilter.SelectedIndex<0)systemFilter.SelectedIndex=0;if(module=="assets")tools.Children.Add(systemFilter);
        var paneIcon=new Grid{Width=18,Height=16,Margin=new Thickness(0,0,8,0)};
        var paneOutline=new Border{BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(2)};ThemeManager.Bind(paneOutline,Border.BorderBrushProperty,"#748E95");paneIcon.Children.Add(paneOutline);
        var paneSide=new Border{Width=5,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(2),CornerRadius=new CornerRadius(1)};ThemeManager.Bind(paneSide,Border.BackgroundProperty,"#748E95");paneIcon.Children.Add(paneSide);
        var showPreview=new ToggleButton{Style=(Style)FindResource("PanelToggle"),Content=Ui.Row(paneIcon,new TextBlock{Text="Сведения",FontSize=12,VerticalAlignment=VerticalAlignment.Center}),IsChecked=view.Preview,Tag="registry-preview-toggle"};
        System.Windows.Automation.AutomationProperties.SetName(showPreview,"Панель сведений");
        body.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(1,GridUnitType.Star) }); body.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(16) }); body.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(278) });
        var listPanel = new DockPanel();
        var listHeader=new DockPanel{Margin=new Thickness(14,10,12,10)};DockPanel.SetDock(showPreview,Dock.Right);listHeader.Children.Add(showPreview);listHeader.Children.Add(Ui.Text("Список записей",13,bold:true));DockPanel.SetDock(listHeader,Dock.Top);listPanel.Children.Add(listHeader);
        var count = Ui.Text("",11,"#7C9097"); count.Margin = new Thickness(14,12,14,12); DockPanel.SetDock(count,Dock.Bottom); listPanel.Children.Add(count);
        if(module=="catalogs")grid.Columns.Add(Ui.Column("КОД","Code",110));
        var nameColumn=Ui.WrappedColumn("НАИМЕНОВАНИЕ","Name",330);if(module is "objects" or "systems")nameColumn.MinWidth=210;grid.Columns.Add(nameColumn);
        if(Organizations.ActiveId(store).Length==0&&Organizations.IsBusiness(new Record{Module=module}))grid.Columns.Add(Ui.Column("ОРГАНИЗАЦИЯ","Organization",180));
        if(module=="assets")grid.Columns.Add(Ui.WrappedColumn("СИСТЕМА","SystemName",210));
        if(module=="organizations")grid.Columns.Add(Ui.Column("ИНН","Fields[inn]",120));
        if (module is "objects" or "systems" or "assets") grid.Columns.Add(Ui.Column("ТИП","Type",module is "objects" or "systems"?75:110));
        if(module!="catalogs"){var statusColumn=Ui.StatusColumn();if(module is "objects" or "systems")statusColumn.Width=120;grid.Columns.Add(statusColumn);}
        if (module is "categories" or "threats" or "compliance") grid.Columns.Add(Ui.Column("РЕЗУЛЬТАТ","ProgressText",105));
        if (module is "objects" or "systems") grid.Columns.Add(Ui.Column("КАТЕГОРИЯ","CategoryText",100));
        if(module is "objects" or "systems")grid.Columns.Add(Ui.Column("ОСНОВАНИЯ КИИ","KiiReasonsText",190));
        if (module == "catalogs") {grid.Columns.Add(Ui.Column("ГРУППА","Category",140));grid.Columns.Add(Ui.Column("ИСТОЧНИК","Provenance",190));}
        else grid.Columns.Add(Ui.Column("ОТВЕТСТВЕННЫЙ","Owner",module is "objects" or "systems"?145:155));
        if (module is "tasks" or "categories") grid.Columns.Add(Ui.Column("СРОК","Deadline",130));
        if (module is "tasks") grid.Columns.Add(Ui.Column("ПРИОРИТЕТ","Category",100));
        grid.MinColumnWidth = 75; listPanel.Children.Add(grid);
        var listCard = Ui.Card(listPanel,0); listCard.ClipToBounds = true; body.Children.Add(listCard);
        var preview = new ContentControl{Tag="registry-preview"}; Grid.SetColumn(preview,2); body.Children.Add(preview);
        preview.Content = EmptyPreview(module);
        void PreviewLayout(){var show=showPreview.IsChecked==true;showPreview.ToolTip=show?"Скрыть панель сведений":"Показать панель сведений";body.ColumnDefinitions[1].Width=new GridLength(show?16:0);body.ColumnDefinitions[2].Width=new GridLength(show?300:0);preview.Visibility=show?Visibility.Visible:Visibility.Collapsed;}
        PreviewLayout();showPreview.Checked+=(_,_)=>PreviewLayout();showPreview.Unchecked+=(_,_)=>PreviewLayout();
        search.Text=view.Query;if(filter.Items.Contains(view.Status))filter.SelectedItem=view.Status;if(typeFilter.Items.Contains(view.Type))typeFilter.SelectedItem=view.Type;
        grid.RowHeight=double.NaN;grid.MinRowHeight=50;
        foreach(var c in grid.Columns){var saved=view.Columns.FirstOrDefault(x=>x.Heading==c.Header?.ToString());if(saved!=null&&saved.Width>=75&&saved.Width<=1600){c.Width=saved.Width;c.DisplayIndex=Math.Clamp(saved.Order,0,grid.Columns.Count-1);if(Enum.TryParse<System.ComponentModel.ListSortDirection>(saved.Sort,out var sort)){c.SortDirection=sort;grid.Items.SortDescriptions.Add(new System.ComponentModel.SortDescription(c.SortMemberPath.Length>0?c.SortMemberPath:(c as DataGridBoundColumn)?.Binding is System.Windows.Data.Binding b?b.Path.Path:"Name",sort));}}}
        saveRegistryView=()=>{if(store.AccountsEnabled&&store.Session==null)return;view.Query=search.Text;view.Status=filter.SelectedItem?.ToString()??"";view.Type=typeFilter.SelectedItem?.ToString()??"";view.SystemId=systemFilter.SelectedValue?.ToString()??"";view.SelectedId=selectedId;view.Preview=showPreview.IsChecked==true;view.Columns=grid.Columns.Select(c=>new RegistryColumn(c.Header?.ToString()??"",Math.Max(75,c.ActualWidth),c.DisplayIndex,c.SortDirection?.ToString()??"")).ToList();store.SetSetting(viewKey,System.Text.Json.JsonSerializer.Serialize(view));};
        void Refresh() {
            var term = search.Text.Trim();
            visible = all.Where(r => (term.Length == 0 || (Searchable(r)+" "+r.SystemName).Contains(term,StringComparison.OrdinalIgnoreCase)) && (filter.SelectedIndex == 0 || r.Status == filter.SelectedItem?.ToString()) && (typeFilter.SelectedIndex == 0 || r.Type == typeFilter.SelectedItem?.ToString())&&(module!="assets"||systemFilter.SelectedIndex==0||r.ObjectId==systemFilter.SelectedValue?.ToString())).ToList();
            grid.ItemsSource = visible;
            if(grid.Items.SortDescriptions.Count==0)foreach(var saved in view.Columns.Where(c=>c.Sort.Length>0)){var column=grid.Columns.FirstOrDefault(c=>c.Header?.ToString()==saved.Heading);if(column!=null&&Enum.TryParse<System.ComponentModel.ListSortDirection>(saved.Sort,out var sort)){var path=column.SortMemberPath.Length>0?column.SortMemberPath:(column as DataGridBoundColumn)?.Binding is System.Windows.Data.Binding binding?binding.Path.Path:"Name";grid.Items.SortDescriptions.Add(new System.ComponentModel.SortDescription(path,sort));column.SortDirection=sort;}}

            count.Text = visible.Count == 0 ? "Ничего не найдено. Измените поиск / фильтры или добавьте запись." : $"Показано {visible.Count} из {all.Count}";
            preview.Content = EmptyPreview(module);if(visible.FirstOrDefault(r=>r.Id==selectedId) is {} selected){grid.SelectedItem=selected;grid.ScrollIntoView(selected);}
        }
        var resetFilters=Ui.Button("Сбросить фильтры",()=>{search.Clear();filter.SelectedIndex=0;typeFilter.SelectedIndex=0;systemFilter.SelectedIndex=0;Refresh();});resetFilters.Margin=new Thickness(10,0,0,0);tools.Children.Add(resetFilters);
        search.TextChanged += (_,_)=>Refresh(); filter.SelectionChanged+=(_,_)=>Refresh(); typeFilter.SelectionChanged+=(_,_)=>Refresh();systemFilter.SelectionChanged+=(_,_)=>Refresh();
        grid.SelectionChanged += (_,_) => { if (grid.SelectedItem is Record r){selectedId=r.Id;preview.Content = RecordPreview(r);} };
        grid.MouseDoubleClick += (_,e)=> { if (grid.SelectedItem is Record r && e.OriginalSource is DependencyObject source && FindParent<DataGridRow>(source) != null) OpenRecord(r); };
        grid.KeyDown += (_,e)=> { if (e.Key==Key.Enter && grid.SelectedItem is Record r) { OpenRecord(r);e.Handled=true; } };
        Refresh(); return page;
    }
    static T? FindParent<T>(DependencyObject child) where T:DependencyObject { while (child!=null) { if(child is T t)return t; child=VisualTreeHelper.GetParent(child); } return null; }
    static string Searchable(Record r) => string.Join(" ",new[]{r.Name,r.ShortId,r.Organization,r.Owner,r.Status,r.Type,r.Category,r.Description}.Concat(r.Fields.Values));
    UIElement EmptyPreview(string module) => Ui.Card(Ui.Stack(Ui.Gap(70), Ui.Icon(Modules.Of(module).Icon,44,"#B7CEC9"),Ui.Gap(23),Ui.Text("Всё об объекте",17,bold:true),Ui.Gap(9),Ui.Text("Выберите запись в реестре, чтобы увидеть сведения и доступные действия.",12,"#84989D"),Ui.Gap(35),Ui.Text("Данные сохраняются автоматически после подтверждения в карточке.",11,"#A0B1B6")));
    UIElement RecordPreview(Record r)
    {
        var s = Ui.Stack(Ui.Text(Modules.Of(r.Module).Title.ToUpperInvariant(),9,"#8B9DA2",true),Ui.Gap(12),Ui.Text(r.Name,19,bold:true),Ui.Gap(14),Ui.Pill(r.Status),Ui.Gap(22));
        void Info(string k,string v) { s.Children.Add(Ui.Text(k,10,"#91A1A7"));s.Children.Add(Ui.Gap(4));s.Children.Add(Ui.Text(string.IsNullOrEmpty(v)?"—":v,12));s.Children.Add(Ui.Gap(17)); }
        if(r.Module=="catalogs"){Info("КОД",r.Code);Info("РЕДАКЦИЯ / СНИМОК",r.Edition);Info("ПРОИСХОЖДЕНИЕ",r.Provenance);}else{Info("ОРГАНИЗАЦИЯ",r.Organization);Info("ОТВЕТСТВЕННЫЙ",r.Owner);}
        if(r.ObjectId.Length>0)Info("ОБЪЕКТ КИИ",store.NameOf(r.ObjectId));
        if(r.Module=="objects") { Info("СФЕРА",r.Get("sector"));Info("КАТЕГОРИЯ",r.CategoryText);Info("ИСТОЧНИК КАТЕГОРИИ",ObjectCategorization.SourceText(r));Info("ОСНОВАНИЯ КИИ",string.Join("; ",InformationSystems.Reasons(r,store.All("processes")))); }
        if(r.Module=="categories"){Info("КАТЕГОРИЯ",r.CategoryText);Info("ПОРЯДОК",CategorizationRules.Current(r)?"№58-ФЗ / №1762":"Исторический · нужна актуализация для нового решения");Info("ОСНОВАНИЕ",r.Get("catBasis"));Info("НАПРАВЛЕНИЕ",r.Get("catSubmissionStatus","Не учтено"));Info("ПЛАНОВЫЙ ПЕРЕСМОТР",r.Get("nextReview"));foreach(var d in CategorizationRules.Deadlines(r))Info(d.Event.ToUpperInvariant(),d.Due);}
        if(r.Due.HasValue)Info("СРОК ИСПОЛНЕНИЯ",r.Deadline);
        Info("ОБНОВЛЕНО",r.UpdatedText);
        s.Children.Add(Ui.Button("Открыть карточку  →",()=>OpenRecord(r),true));
        if(r.Module=="organizations"){Info("ИНН",r.Get("inn"));Info("КОНТАКТ",r.Get("contact"));Info("ТЕЛЕФОН",r.Get("phone"));Info("ОБЪЕКТОВ КИИ",store.Visible("objects").Count(o=>o.OrganizationId==r.Id).ToString());s.Children.Add(Ui.Gap(8));s.Children.Add(Ui.Button("Работать с организацией →",()=>SelectOrganization(r.Id)));s.Children.Add(Ui.Gap(8));s.Children.Add(Ui.Button("Объекты организации →",()=>SelectOrganization(r.Id,"objects")));}
        if(r.Module=="objects")foreach(var module in (InformationSystems.IsKii(store,r)?new[]{"categories","threats","compliance"}:new[]{"threats","compliance"})) { s.Children.Add(Ui.Gap(8));s.Children.Add(Ui.Button(Modules.Of(module).Title,()=>StartProcess(module,r))); }
        if(store.CanEdit&&(r.Module!="organizations"||store.IsAdministrator)&&r.Module!="documents"&&!(r.Module=="catalogs"&&r.Get("namespace").Length>0)) {s.Children.Add(Ui.Gap(12));var del=Ui.Button("Удалить запись",()=> {if(Ui.Confirm("Удалить «"+r.Name+"»? Снимок останется в журнале. Связанные записи удалять нельзя.","Удаление записи")){store.Delete(r);Navigate(current);}});del.Foreground=Ui.Brush("#B7655F");s.Children.Add(del);}
        return Ui.Card(Ui.Scroll(s),20);
    }
}
