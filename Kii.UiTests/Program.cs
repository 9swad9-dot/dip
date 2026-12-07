using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Kii.Core;
using Kii.UI;

static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        var root=Path.GetFullPath(args[0]);Directory.CreateDirectory(root);
        Environment.SetEnvironmentVariable("KII_DATA_DIR", Path.Combine(root, "application-startup"));
        var app=new Kii.App();app.InitializeComponent();var results=new List<string>();
        void Check(bool value,string label){if(!value)throw new Exception(label);}
        void Test(string name,Action action){try{action();results.Add("PASS "+name);}catch(Exception e){results.Add("FAIL "+name+": "+e);}Console.WriteLine(results[^1]);}
        string Hex(Brush b)=>((SolidColorBrush)b).Color.ToString();
        void Refresh()=>Dispatcher.CurrentDispatcher.Invoke(()=>{},DispatcherPriority.ApplicationIdle);
        Test("Preference persists across restart and organizations without changing working records",()=>{
            var store=new Store(Path.Combine(root,"preferences"));Organizations.Ensure(store);Check(Appearance.Read(store)==Appearance.Light,"Default light");var org=Workflow.New("organizations",store);org.Name="Тестовая организация";Workflow.Save(store,org);Organizations.Select(store,org.Id);var before=JsonSerializer.Serialize(store.All());Appearance.Save(store,Appearance.Dark);Check(Appearance.Read(new Store(store.Root))==Appearance.Dark,"Dark preference after reopen");Organizations.Select(store,"");Check(Appearance.Read(store)==Appearance.Dark&&JsonSerializer.Serialize(store.All())==before,"Preference shared across company context; records unchanged");bool rejected=false;try{Appearance.Save(store,"invalid");}catch(InvalidOperationException){rejected=true;}Check(rejected&&Appearance.Read(store)==Appearance.Dark,"Invalid value cannot overwrite preference");store.SetSetting("appearanceTheme","future unknown");Check(Appearance.Read(store)==Appearance.Light,"Unknown stored values recover safely");
        });
        Test("Existing generated cards text icons and XAML controls switch both directions",()=>{
            ThemeManager.Apply(Appearance.Light);var text=Ui.Text("Сохранённый текст");var card=Ui.Card(text);var border=card.Background;var foreground=text.Foreground;var button=Ui.Button("Сохранить",()=>{},true);button.ApplyTemplate();var panel=Ui.Stack(card,button);var host=new Window{Content=panel};host.ApplyTemplate();panel.Measure(new Size(900,600));panel.Arrange(new Rect(0,0,900,600));Refresh();Check(Hex(card.Background)=="#FFFFFFFF"&&Hex(text.Foreground)=="#FF213C43","Light palette");ThemeManager.Apply(Appearance.Dark);Refresh();Check(Hex(card.Background)=="#FF182831"&&Hex(text.Foreground)=="#FFE2EDF1","Existing card updates in place: "+Hex(card.Background)+" / "+Hex(text.Foreground)+"; retained brushes frozen "+((SolidColorBrush)border).IsFrozen+" / "+((SolidColorBrush)foreground).IsFrozen);Check(ReferenceEquals(card.Child,text)&&text.Text=="Сохранённый текст","Theme updates preserve the existing content and input controls");Check(Hex(button.Background)=="#FF14796D"&&Hex(button.Foreground)=="#FFFFFFFF","Primary button stays readable");ThemeManager.Apply(Appearance.Light);Refresh();Check(Hex(card.Background)=="#FFFFFFFF"&&Hex(text.Foreground)=="#FF213C43"&&Hex(button.Background)=="#FF168B7D","Light restored without replacing input controls");
        });
        Test("Calendar preserves selected date and month year decade navigation with themed templates",()=>{
            var calendar=new Calendar{SelectedDate=new DateTime(2026,1,1),DisplayDate=new DateTime(2026,1,1)};var host=new Window{Content=calendar};host.ApplyTemplate();calendar.ApplyTemplate();calendar.Measure(new Size(300,300));calendar.Arrange(new Rect(0,0,300,300));Refresh();var item=(System.Windows.Controls.Primitives.CalendarItem)calendar.Template.FindName("PART_CalendarItem",calendar);item.ApplyTemplate();var month=(Grid)item.Template.FindName("PART_MonthView",item);var year=(Grid)item.Template.FindName("PART_YearView",item);Check(month.Children.Count==49&&year.Children.Count==12,"All day and period buttons generated");Check(month.Children.Cast<FrameworkElement>().Take(7).All(c=>c is TextBlock t&&!string.IsNullOrWhiteSpace(t.Text)),"Seven weekday headings visible");foreach(var mode in new[]{CalendarMode.Year,CalendarMode.Decade,CalendarMode.Month}){calendar.DisplayMode=mode;Refresh();Check((mode==CalendarMode.Month?month:year).Visibility==Visibility.Visible,"Calendar display mode "+mode);Check(calendar.SelectedDate==new DateTime(2026,1,1),"Navigation preserves selection");}foreach(var theme in new[]{Appearance.Dark,Appearance.Light}){ThemeManager.Apply(theme);Refresh();Check(Hex(calendar.Background)==(theme==Appearance.Dark?"#FF182831":"#FFFFFFFF"),"Calendar surface "+theme);}
        });
        Test("Dark text accents status badges and primary actions have sufficient contrast",()=>{
            ThemeManager.Apply(Appearance.Dark);var pairs=new[]{("#213C43","White"),("#748E95","White"),("#24796A","White"),("#365D58","#E6F4ED"),("#AB6D24","#FFF1D8"),("#C56252","White")};foreach(var (fg,bg) in pairs)Check(Contrast(((SolidColorBrush)Ui.Brush(fg)).Color,((SolidColorBrush)Ui.Brush(bg)).Color)>=4.5,"Contrast "+fg+" / "+bg);Check(Contrast(((SolidColorBrush)app.FindResource("OnAccent")).Color,((SolidColorBrush)app.FindResource("AccentFill")).Color)>=4.5,"Primary contrast");
        });
        Test("Document paper text and table borders retain print colors in both themes",()=>{
            var data=new ReportData{Title="Печатная проверка",OrganizationName="Организация",ForSigning=true};data.Add("Таблица",["Поле","Значение"]);foreach(var theme in new[]{Appearance.Dark,Appearance.Light}){ThemeManager.Apply(theme);var flow=ReportPresentation.Flow(data);Check(Hex(flow.Background)=="#FFFFFFFF"&&Hex(flow.Foreground)=="#FF000000","White paper and black text");Check(flow.Blocks.OfType<System.Windows.Documents.Table>().All(t=>Hex(t.BorderBrush)=="#FF000000"),"Black table borders");}
        });
        Test("Remediation advice refreshes after editing and supports reviewed selection in both themes",()=>{
            var store=new Store(Path.Combine(root,"remediation-ui"));ReferenceCatalogs.Ensure(store);Organizations.Ensure(store);
            var org=Workflow.New("organizations",store);org.Name="Рекомендации — тест";Workflow.Save(store,org);Organizations.Select(store,org.Id);
            var obj=Workflow.New("objects",store);obj.Name="Тестовый объект";obj.Category="III";
            foreach(var key in new[]{"regPd","regAsutp","regCrypto","regAttestation","regSopkaTools"})obj.Fields[key]="Нет";
            obj.Fields["regProtectionOs"]="Windows";obj.Fields["regGis"]="Нет";obj.Fields["regRationale"]="Решение";obj.Fields["regAdditionalScope"]="Проверено";Workflow.Save(store,obj);
            var assessment=Workflow.New("compliance",store,obj.Id);Workflow.Save(store,assessment);
            var editor=new EditorWindow(store,assessment);editor.Show();editor.UpdateLayout();
            var sections=Elements(editor).OfType<CardSections>().Single();
            sections.SelectedItem=sections.Items.OfType<TabItem>().Single(t=>t.Header?.ToString()=="Проверка мер");editor.UpdateLayout();Refresh();
            var grid=Elements(editor).OfType<DataGrid>().First(g=>g.ItemsSource is IEnumerable<Kii.Core.Control>);
            var gap=grid.Items.Cast<Kii.Core.Control>().First(c=>c.Code=="АВЗ.1");gap.State="Частично";gap.Evidence="Не охвачены серверы";grid.Items.Refresh();
            sections.SelectedItem=sections.Items.OfType<TabItem>().Single(t=>t.Header?.ToString()=="План устранения");editor.UpdateLayout();Refresh();
            Check(Elements(editor).OfType<TextBlock>().Any(t=>t.Text.Contains("Dr.Web")),"Recommendations visible after unsaved result edit");
            foreach(var theme in new[]{Appearance.Light,Appearance.Dark}){
                ThemeManager.Apply(theme);var dialog=new RemediationRecommendationsWindow(assessment,obj,gap);dialog.Show();dialog.UpdateLayout();
                var categories=Elements(dialog).OfType<TabControl>().Single();
                foreach(TabItem category in categories.Items){categories.SelectedItem=category;dialog.UpdateLayout();Refresh();Check(Elements(dialog).OfType<CheckBox>().Any(),"Options render "+category.Header);}
                Check(Elements(dialog).OfType<TextBlock>().Any(t=>t.Text=="Производитель: Доктор Веб")&&Elements(dialog).OfType<TextBlock>().Any(t=>t.Text=="Производитель: Лаборатория Касперского"),"Independent manufacturers shown");
                Check(Elements(dialog).OfType<TextBlock>().Any(t=>t.Text.Contains("Производителей: 2")&&t.Text.Contains("Компенсирующих мер: 2")),"Alternative counts shown");
                Check(Elements(dialog).OfType<Button>().Any(b=>b.Content?.ToString()=="Сведения разработчика и сертификаты"),"Primary source link");
                Check(Elements(dialog).OfType<Button>().Any(b=>b.Content?.ToString()=="Карточка средства в справочнике"),"Recommended product has a directory card");
                categories.SelectedItem=categories.Items.OfType<TabItem>().Single(t=>t.Header?.ToString()?.StartsWith("Подтверждённые СЗИ")==true);dialog.UpdateLayout();Refresh();
                var surface=(FrameworkElement)dialog.Content;if(surface is Panel capturePanel)capturePanel.Background=dialog.Background;surface.Measure(new Size(970,740));surface.Arrange(new Rect(0,0,970,740));surface.UpdateLayout();
                var image=new System.Windows.Media.Imaging.RenderTargetBitmap(970,740,96,96,PixelFormats.Pbgra32);image.Render(surface);
                var encoder=new System.Windows.Media.Imaging.PngBitmapEncoder();encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(image));using(var stream=File.Create(Path.Combine(root,"remediation-"+theme+".png")))encoder.Save(stream);dialog.Close();
            }
            var selection=new RemediationRecommendationsWindow(assessment,obj,gap);Exception? failure=null;
            Dispatcher.CurrentDispatcher.BeginInvoke(new Action(()=>{try{var checkbox=Elements(selection).OfType<CheckBox>().First(c=>c.Content is TextBlock t&&t.Text.StartsWith("Dr.Web ESS"));checkbox.IsChecked=true;Elements(selection).OfType<Button>().Single(b=>b.Content?.ToString()=="Добавить выбранное в мероприятия").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));}catch(Exception ex){failure=ex;selection.Close();}}),DispatcherPriority.ApplicationIdle);
            var applied=selection.ShowDialog();if(failure!=null)throw failure;Check(applied==true&&selection.Selected.Single().Solution?.Id=="drweb","Reviewed selection returned");
            var readOnly=new RemediationRecommendationsWindow(assessment,obj,gap,true);Check(Elements(readOnly).OfType<CheckBox>().All(c=>!c.IsEnabled),"Read-only viewer cannot select");
            readOnly.Close();Elements(editor).OfType<Button>().Single(b=>b.Content?.ToString()=="Сохранить").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));editor.Close();ThemeManager.Apply(Appearance.Light);
        });
        Test("Expired and unconfirmed products cannot be selected in the recommendation UI",()=>{
            var a=new Record{Module="compliance"};var c=new Kii.Core.Control{Code="ОДТ.1",Name="Восстановление",State="Частично"};
            var dialog=new RemediationRecommendationsWindow(a,null,c);var tabs=Elements(dialog).OfType<TabControl>().Single();
            Check(!tabs.Items.OfType<TabItem>().Any(t=>t.Header?.ToString()?.Contains("Проверка сертификации")==true),"Unconfirmed certificates have no recommendation tab");
            Check(!Elements(dialog).OfType<CheckBox>().Any(b=>b.Content is TextBlock t&&t.Text.Contains("Кибер")),"Expired backup is not selectable");
            Check(Elements(dialog).OfType<TextBlock>().Any(t=>t.Text.Contains("нет средств с подтверждённым")),"Empty confirmed selection explained");dialog.Close();
        });
        Test("Navigation removes regulator requests and header profile while retaining settings",()=>{
            var store=new Store(Path.Combine(root,"navigation"));ReferenceCatalogs.Ensure(store);Organizations.Ensure(store);
            var main=new Kii.MainWindow(store);var nav=Elements(main).OfType<Button>().Where(b=>b.Tag is string).ToList();
            Check(nav.All(b=>b.Tag?.ToString()!="requests"),"No regulator section");
            Check(main.FindName("ProfileName")==null&&main.FindName("Initials")==null,"Header profile removed");
            main.Navigate("requests");Check(Elements(main).OfType<TextBlock>().All(t=>t.Text!="Запросы регулятора"),"Retired navigation falls back safely");
            main.Navigate("settings");Check(Elements(main).OfType<TextBlock>().Any(t=>t.Text=="Рабочий профиль"),"Profile settings and audit author remain available");
            bool rejected=false;try{new EditorWindow(store,new Record{Module="requests"});}catch(InvalidOperationException){rejected=true;}Check(rejected,"Legacy request cannot open as editor");main.Close();
        });
        Test("Large process selector preserves hidden choices across filters bulk actions and read-only views",()=>{
            var processes=Enumerable.Range(0,1200).Select(i=>new Record{Module="processes",Name=$"Процесс {i:D4}",Owner="Ответственный "+i,Category=i%2==0?"Критический":"Обеспечивающий",Status=i==0?"Архив":"Активен"}).ToList();
            var picker=new ProcessLinksSelector(processes,[processes[0].Id,processes[1199].Id]);
            var host=new Window{Content=Ui.Card(picker),Width=1120,Height=590};host.Show();host.UpdateLayout();Refresh();
            var query=Elements(picker).OfType<TextBox>().Single(t=>Equals(t.Tag,"process-links-search"));
            var category=Elements(picker).OfType<ComboBox>().Single();var linked=Elements(picker).OfType<CheckBox>().Single(c=>Equals(c.Tag,"process-links-selected"));
            var grid=Elements(picker).OfType<DataGrid>().Single();
            Check(grid.Items.Count==1200&&grid.ActualHeight<=280&&grid.EnableRowVirtualization,"Bounded virtualized table");
            Check(VisualElements(grid).OfType<DataGridRow>().Count()<100,"Only viewport rows realized");
            query.Text="Процесс 0500";Check(grid.Items.Count==1,"Search among 1200 processes");
            Elements(picker).OfType<Button>().Single(b=>b.Content?.ToString()=="Связать найденные").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Check(picker.SelectedIds.ToHashSet().SetEquals(new[]{processes[0].Id,processes[1199].Id,processes[500].Id}),"Selection outside filter retained");
            query.Clear();category.SelectedItem="Критический";linked.IsChecked=true;Check(grid.Items.Count==2,"Combined criticality and linked filter includes archived relation");
            host.UpdateLayout();Refresh();var row=VisualElements(grid).OfType<DataGridRow>().First(r=>r.Item==grid.Items[0]);
            var check=VisualElements(row).OfType<CheckBox>().Single();Check(check.IsChecked==true,"Checkbox reflects saved selection");check.IsChecked=false;Refresh();Check(grid.Items.Count==1&&picker.SelectedIds.Count==2,"Single checkbox updates binding and active filter");
            Elements(picker).OfType<Button>().Single(b=>b.Content?.ToString()=="Отвязать найденные").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Check(picker.SelectedIds.SequenceEqual(new[]{processes[1199].Id}),"Bulk removal only affects visible processes");
            linked.IsChecked=false;category.SelectedIndex=0;query.Text="Несуществующий процесс";Check(grid.Items.Count==0&&picker.SelectedIds.Count==1,"Empty search keeps selection");
            query.Clear();linked.IsChecked=true;Check(grid.Items.Count==1,"Linked-only review");host.Close();
            var viewer=new ProcessLinksSelector(processes,[processes[1199].Id],true);var viewHost=new Window{Content=viewer,Width=1120,Height=560};viewHost.Show();viewHost.UpdateLayout();Refresh();
            Check(VisualElements(viewer).OfType<DataGridRow>().SelectMany(r=>VisualElements(r).OfType<CheckBox>()).All(c=>!c.IsEnabled),"Read-only relations cannot change");
            Check(Elements(viewer).OfType<Button>().Where(b=>b.Content?.ToString() is "Связать найденные" or "Отвязать найденные").All(b=>!b.IsVisible),"Read-only bulk actions hidden");viewHost.Close();
        });
        Test("System relations save across reopen isolate organizations and retain KII rules in both themes",()=>{
            var store=new Store(Path.Combine(root,"relations"));ReferenceCatalogs.Ensure(store);Organizations.Ensure(store);
            var org=Workflow.New("organizations",store);org.Name="Связи систем";Workflow.Save(store,org);Organizations.Select(store,org.Id);
            var other=Workflow.New("organizations",store);other.Name="Другая организация";Workflow.Save(store,other);
            var processes=Enumerable.Range(0,80).Select(i=>new Record{Module="processes",Name=$"Процесс системы {i:D3}",OrganizationId=org.Id,Organization=org.Name,Category=i%2==0?"Критический":"Обеспечивающий",Status="Активен",Owner="Ответственный"}).ToList();
            var foreign=new Record{Module="processes",Name="Чужой процесс",OrganizationId=other.Id,Organization=other.Name,Category="Критический",Status="Активен"};store.SaveMany(processes.Append(foreign),"Данные теста");
            var obj=Workflow.New("systems",store);obj.Name="Система со связями";obj.Fields["isKii"]="Нет";obj.Fields["processIds"]=processes[1].Id;Workflow.Save(store,obj);
            var legacy=new Record{Module="requests",Name="Скрытая историческая запись",OrganizationId=org.Id,Organization=org.Name,ObjectId=obj.Id,Status="Новый"};store.Save(legacy);
            var editor=new EditorWindow(store,obj);Exception? failure=null;
            Dispatcher.CurrentDispatcher.BeginInvoke(new Action(()=>{try{
                var sections=Elements(editor).OfType<CardSections>().Single();sections.SelectedItem=sections.Items.OfType<TabItem>().Single(t=>t.Header?.ToString()=="Связи и состав");editor.UpdateLayout();Refresh();
                var picker=Elements(editor).OfType<ProcessLinksSelector>().Single();var grid=Elements(picker).OfType<DataGrid>().Single();Check(grid.Items.Count==80,"Only own organization processes");
                var query=Elements(picker).OfType<TextBox>().Single();query.Text="Процесс системы 002";
                Elements(picker).OfType<Button>().Single(b=>b.Content?.ToString()=="Связать найденные").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));query.Clear();
                Check(Elements(editor).OfType<DataGrid>().Where(g=>g!=grid).All(g=>g.Items.Cast<object>().All(r=>r.ToString()?.Contains(legacy.Name)!=true)),"Retired requests absent from composition");
                foreach(var theme in new[]{Appearance.Light,Appearance.Dark}){
                    ThemeManager.Apply(theme);editor.UpdateLayout();Refresh();Capture((FrameworkElement)editor.Content,Path.Combine(root,"relations-"+theme+".png"));
                }
                Check(grid.Columns[1].ActualWidth>250&&grid.Columns[0].ActualWidth>=60,"Process columns keep usable width");
                Elements(editor).OfType<Button>().Single(b=>b.Content?.ToString()=="Сохранить и закрыть").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            }catch(Exception ex){failure=ex;(typeof(EditorWindow).GetField("draftGuard",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)?.GetValue(editor) as UnsavedChanges)?.Accept();editor.Close();}}),DispatcherPriority.ApplicationIdle);
            var savedDialog=editor.ShowDialog();if(failure!=null)throw failure;Check(savedDialog==true,"System saved from relations");
            var saved=new Store(store.Root).Find(obj.Id)!;Check(saved.Get("processIds").Split(',').ToHashSet().SetEquals(new[]{processes[1].Id,processes[2].Id}),"Visible and hidden choices persist");Check(InformationSystems.IsKii(store,saved),"Active critical relation adds system to KII");
            var reopened=new EditorWindow(store,saved);Check(Elements(reopened).OfType<ProcessLinksSelector>().Single().SelectedIds.Count==2,"Reopened editor retains relations");reopened.Close();ThemeManager.Apply(Appearance.Light);
        });
        Test("Sidebar keeps utilities fixed and opens the audit log inside settings",()=>{
            var store=new Store(Path.Combine(root,"sidebar-layout"));ReferenceCatalogs.Ensure(store);Organizations.Ensure(store);store.Log("Проверка журнала","Событие теста");
            var main=new Kii.MainWindow(store);main.Height=720;main.Width=1120;main.Show();main.UpdateLayout();Refresh();
            var navigation=(StackPanel)main.FindName("Navigation");var footer=(StackPanel)main.FindName("FooterNavigation");
            Check(footer.Children.OfType<Button>().Select(b=>b.Tag?.ToString()).SequenceEqual(new[]{"catalogs","settings"}),"Catalogs above settings in fixed footer");
            Check(navigation.Children.OfType<Button>().All(b=>b.Tag?.ToString() is not "audit" and not "catalogs" and not "settings"),"Main navigation contains only work sections");
            Check(Elements(navigation).OfType<TextBlock>().All(t=>t.Text!="РАБОЧЕЕ ПРОСТРАНСТВО"),"Removed sidebar heading");
            var reports=navigation.Children.OfType<Button>().Single(b=>b.Tag?.ToString()=="reports");Check(System.Windows.Automation.AutomationProperties.GetName(reports)=="Формирование документов","Document creation in process group");
            var scroll=(ScrollViewer)LogicalTreeHelper.GetParent(navigation);double before=footer.TranslatePoint(new Point(0,0),main).Y;scroll.ScrollToEnd();main.UpdateLayout();Refresh();
            Check(Math.Abs(before-footer.TranslatePoint(new Point(0,0),main).Y)<1&&footer.IsVisible&&before>main.ActualHeight-160,"Utilities stay at bottom while navigation scrolls");
            main.Navigate("settings");main.UpdateLayout();Refresh();
            var sections=Elements(main).OfType<TabControl>().Single(t=>Equals(t.Tag,"settings-sections"));var audit=sections.Items.OfType<TabItem>().Single(t=>t.Header?.ToString()=="Журнал событий");
            Check(audit.Content==null,"Journal loads only when opened");sections.SelectedItem=audit;main.UpdateLayout();Refresh();
            Check(Elements(main).OfType<DataGrid>().Any(g=>g.Items.OfType<Audit>().Any(a=>a.Action=="Проверка журнала")),"Settings journal retains history");
            Check(((TextBlock)main.FindName("Breadcrumb")).Text.Contains("Настройки"),"Journal belongs to settings");
            main.Navigate("audit");Check(Elements(main).OfType<TabControl>().Single(t=>Equals(t.Tag,"settings-sections")).SelectedIndex==1,"Journal location survives refresh and legacy routes");
            main.Navigate("reports");Check(Elements(main).OfType<TextBlock>().Any(t=>t.Text=="Формирование документов"),"Updated document heading");
            main.Close();
        });
        Test("Integrated details toggle preserves selected record filters and per-organization preferences",()=>{
            var store=new Store(Path.Combine(root,"preview-toggle"));ReferenceCatalogs.Ensure(store);Organizations.Ensure(store);
            var org=Workflow.New("organizations",store);org.Name="Панель сведений";Workflow.Save(store,org);Organizations.Select(store,org.Id);
            var other=Workflow.New("organizations",store);other.Name="Вторая организация";Workflow.Save(store,other);
            var process=Workflow.New("processes",store);process.Name="Тест панели сведений";process.Category="Критический";Workflow.Save(store,process);
            var main=new Kii.MainWindow(store);main.Width=1280;main.Height=800;main.Show();main.Navigate("processes");main.UpdateLayout();Refresh();
            var toggle=Elements(main).OfType<System.Windows.Controls.Primitives.ToggleButton>().Single(t=>Equals(t.Tag,"registry-preview-toggle"));
            var preview=Elements(main).OfType<ContentControl>().Single(c=>Equals(c.Tag,"registry-preview"));var grid=Elements(main).OfType<DataGrid>().Single();
            Check(toggle.IsChecked==false&&preview.Visibility==Visibility.Collapsed,"Details initially follow saved preference");grid.SelectedItem=grid.Items.OfType<Record>().Single(r=>r.Id==process.Id);toggle.IsChecked=true;main.UpdateLayout();Refresh();
            Check(preview.IsVisible&&Elements(preview).OfType<TextBlock>().Any(t=>t.Text==process.Name),"Toggle shows selected record");
            Check(Elements(main).OfType<Button>().Any(b=>b.Content?.ToString()=="Импорт")&&Elements(main).OfType<CheckBox>().All(c=>c.Content?.ToString()!="Сведения справа"),"Registry tools use integrated controls");
            foreach(var theme in new[]{Appearance.Light,Appearance.Dark}){
                ThemeManager.Apply(theme);main.UpdateLayout();Refresh();Check(toggle.IsChecked==true&&preview.IsVisible,"Theme switch preserves pane state");
                Capture((FrameworkElement)main.Content,Path.Combine(root,"registry-layout-"+theme+".png"));
            }
            toggle.IsChecked=false;main.UpdateLayout();Refresh();Check(!preview.IsVisible&&grid.SelectedItem is Record r&&r.Id==process.Id,"Hiding details retains selection");
            main.Navigate("settings");Check(!RegistryView.Read(store,"processes").Preview&&RegistryView.Read(store,"processes").SelectedId==process.Id,"Hidden state and selected row saved");
            main.Navigate("processes");toggle=Elements(main).OfType<System.Windows.Controls.Primitives.ToggleButton>().Single(t=>Equals(t.Tag,"registry-preview-toggle"));toggle.IsChecked=true;main.Navigate("settings");
            Organizations.Select(store,other.Id);main.Navigate("processes");Check(Elements(main).OfType<System.Windows.Controls.Primitives.ToggleButton>().Single(t=>Equals(t.Tag,"registry-preview-toggle")).IsChecked==false,"Other organization keeps separate state");
            Organizations.Select(store,org.Id);main.Navigate("processes");Check(Elements(main).OfType<System.Windows.Controls.Primitives.ToggleButton>().Single(t=>Equals(t.Tag,"registry-preview-toggle")).IsChecked==true,"Original pane state restored");main.Close();ThemeManager.Apply(Appearance.Light);
        });
        Test("Normative directory finds all workflow documents preserves classifiers and supports reading search",()=>{
            var store=new Store(Path.Combine(root,"normative-directory"));ReferenceCatalogs.Ensure(store);Organizations.Ensure(store);
            var main=new Kii.MainWindow(store);main.Width=1420;main.Height=880;main.Show();main.Navigate("catalogs");main.UpdateLayout();Refresh();
            var sections=Elements(main).OfType<TabControl>().Single(t=>Equals(t.Tag,"catalog-sections"));Check(sections.Items.Count==3&&sections.SelectedIndex==0,"Documents open first");
            var library=Elements(main).OfType<NormativeLibraryView>().Single();
            var query=Elements(library).OfType<TextBox>().Single(t=>Equals(t.Tag,"normative-search"));var area=Elements(library).OfType<ComboBox>().Single(c=>Equals(c.Tag,"normative-area"));
            var grid=Elements(library).OfType<DataGrid>().Single();Check(grid.Items.Count==NormativeLibrary.Documents.Count,"Every document visible");
            query.Text="ФСТЭК №21";Check(grid.Items.Count==1&&((NormativeDocument)grid.SelectedItem).Id=="compliance-21","Find assessment document by number");main.UpdateLayout();Refresh();
            var reader=Elements(library).OfType<NormativeDocumentReader>().Single().TextView;var textSearch=Elements(library).OfType<TextBox>().Single(t=>Equals(t.Tag,"normative-text-search"));textSearch.Text="антивирус";
            Elements(library).OfType<Button>().Single(b=>b.Content?.ToString()=="↓").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));Check(reader.Selection.Text.Contains("антивирус",StringComparison.OrdinalIgnoreCase),"Find and select inside text");
            query.Clear();area.SelectedItem="Отраслевые особенности";Check(grid.Items.Count==SectorCategorization.Pack.Acts.Count,"All sector acts discoverable");
            area.SelectedIndex=0;query.Text="несуществующий документ";Check(grid.Items.Count==0,"Empty search handled");query.Clear();grid.SelectedItem=grid.Items.OfType<NormativeDocument>().Single(d=>d.Id=="compliance-117");
            main.UpdateLayout();Refresh();Check(grid.ItemContainerGenerator.ContainerFromItem(grid.SelectedItem) is DataGridRow selectedRow&&selectedRow.TranslatePoint(new Point(0,0),grid).Y<grid.ActualHeight,"Selected document scrolls into view after filtering");
            foreach(var theme in new[]{Appearance.Light,Appearance.Dark}){ThemeManager.Apply(theme);main.UpdateLayout();Refresh();Capture((FrameworkElement)main.Content,Path.Combine(root,"normative-directory-"+theme+".png"));}
            sections.SelectedIndex=1;main.UpdateLayout();Refresh();Check(Elements(main).OfType<DataGrid>().Any(g=>g.Items.OfType<Record>().Any(r=>r.Module=="catalogs")),"Original measures and BDU remain accessible");
            Check(Elements(main).OfType<TextBlock>().All(t=>!t.Text.Contains("Двойной щелчок — открыть карточку")),"Requested hint removed");main.Close();ThemeManager.Apply(Appearance.Light);
            var assessment=new Record{Module="compliance",Controls=[new(){Requirements=[new(){SourceId="21"}]}]};var scoped=new NormativeLibraryView(assessment,"Оценка соответствия","compliance-21");
            Check(Elements(scoped).OfType<TextBlock>().Any(t=>t.Text=="Нормативных оснований в текущей оценке: 1"),"Assessment sources use the same directory and keep counts");
        });
        Test("Offline reader displays all original pages formulas readable typography and no sources tab",()=>{
            foreach(var id in new[]{"industry360","industry1237","form236-amendment","compliance-method-2026"}){
                var d=NormativeLibrary.Documents.Single(d=>d.Id==id);var reader=new NormativeDocumentReader(d);var host=new Window{Content=reader,Width=1050,Height=820};host.Show();host.UpdateLayout();Refresh();
                var mode=Elements(reader).OfType<ComboBox>().Single(c=>Equals(c.Tag,"normative-reading-mode"));mode.SelectedItem="Страницы оригинала";host.UpdateLayout();Refresh();
                Check(Elements(reader).OfType<Image>().Any(i=>i.IsVisible&&i.Source!=null),"First original page available offline "+id);
                var page=Elements(reader).OfType<TextBox>().Single(t=>Equals(t.Tag,"normative-page-number"));page.Text=(d.Pages.Count-1).ToString();
                for(int n=1;n<Math.Min(3,d.Pages.Count);n++)Elements(reader).OfType<Button>().Single(b=>b.Content?.ToString()=="→").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                Check(reader.PageNumber==Math.Min(3,d.Pages.Count),"Original page navigation "+id);host.Close();
            }
            var sector=new NormativeDocumentReader(NormativeLibrary.Documents.Single(d=>d.SectorId=="92"));Check(sector.TextView.Document.Blocks.OfType<System.Windows.Documents.BlockUIContainer>().Any(),"Formula images appear in the document itself");
            var view=new NormativeLibraryView(initialId:"fz187");var frame=new Window{Content=view,Width=1230,Height=850};frame.Show();frame.UpdateLayout();Refresh();
            Check(Elements(view).OfType<TabItem>().All(t=>t.Header?.ToString()?.StartsWith("Источники")!=true),"Sources tab removed");
            var reading=Elements(view).OfType<Button>().Single(b=>b.Content?.ToString()=="Развернуть для чтения");reading.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));frame.UpdateLayout();Refresh();
            var rich=Elements(view).OfType<NormativeDocumentReader>().Single();Check(rich.ActualWidth>1000&&!Elements(view).OfType<DataGrid>().Single().IsVisible,"Full width reading mode");
            var size=Elements(rich).OfType<ComboBox>().Single(c=>Equals(c.Tag,"normative-font-size"));size.SelectedItem=24;Check(rich.TextView.Document.FontSize==24,"Font size adjustable");
            foreach(var theme in new[]{Appearance.Light,Appearance.Dark}){ThemeManager.Apply(theme);frame.UpdateLayout();Refresh();Capture((FrameworkElement)frame.Content,Path.Combine(root,"offline-reading-"+theme+".png"));}
            frame.Close();ThemeManager.Apply(Appearance.Light);
        });
        Test("Icon-only navigation preserves the page and saves expansion across restart",()=>{
            var store=new Store(Path.Combine(root,"sidebar-collapse"));ReferenceCatalogs.Ensure(store);Organizations.Ensure(store);
            var main=new Kii.MainWindow(store);main.Width=1180;main.Height=800;main.Show();main.Navigate("processes");main.UpdateLayout();Refresh();
            var content=((Grid)main.FindName("PageHost")).Children[0];var toggle=(Button)main.FindName("ToggleSidebar");toggle.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));main.UpdateLayout();Refresh();
            Check(((ColumnDefinition)main.FindName("SidebarColumn")).Width.Value==72&&ReferenceEquals(content,((Grid)main.FindName("PageHost")).Children[0]),"Collapse keeps current page intact");
            foreach(var panel in new[]{(StackPanel)main.FindName("Navigation"),(StackPanel)main.FindName("FooterNavigation")})foreach(var b in panel.Children.OfType<Button>())Check(b.ToolTip is string&&Elements(b).OfType<TextBlock>().Count(t=>t.Visibility==Visibility.Visible)==1,"Only navigation icon and tooltip remain");
            Capture((FrameworkElement)main.Content,Path.Combine(root,"collapsed-sidebar.png"));main.Close();
            var reopened=new Kii.MainWindow(new Store(store.Root));Check(((ColumnDefinition)reopened.FindName("SidebarColumn")).Width.Value==72,"Compact state survives reopening");
            ((Button)reopened.FindName("ToggleSidebar")).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));Check(((ColumnDefinition)reopened.FindName("SidebarColumn")).Width.Value==244,"Expanded menu restored");reopened.Close();
        });
        Test("Protection directory searches certificate variants checks selected system and renders both themes",()=>{
            var store=new Store(Path.Combine(root,"protection-directory"));ReferenceCatalogs.Ensure(store);Organizations.Ensure(store);
            var org=Workflow.New("organizations",store);org.Name="Средства защиты";Workflow.Save(store,org);Organizations.Select(store,org.Id);
            var obj=Workflow.New("objects",store);obj.Name="Объект I категории · Linux";obj.Category="I";
            foreach(var key in new[]{"regPd","regAsutp","regCrypto","regAttestation","regSopkaTools"})obj.Fields[key]="Нет";
            obj.Fields["regGis"]="Нет";obj.Fields["regProtectionOs"]="Linux";obj.Fields["regRationale"]="Решение";obj.Fields["regAdditionalScope"]="Проверено";Workflow.Save(store,obj);
            foreach(var theme in new[]{Appearance.Light,Appearance.Dark}){
                ThemeManager.Apply(theme);var view=new SecuritySolutionsView(store);var host=new Window{Width=1240,Height=820,Content=view};host.Show();host.UpdateLayout();Refresh();
                var grid=Elements(view).OfType<DataGrid>().Single(g=>g.Tag?.ToString()=="security-solutions");Check(grid.Items.Count==38,"All cards available offline");
                var selector=Elements(view).OfType<ComboBox>().Single(c=>c.Tag?.ToString()=="solution-object");selector.SelectedValue=obj.Id;Refresh();
                var search=Elements(view).OfType<TextBox>().Single(c=>c.Tag?.ToString()=="solution-search");search.Text="5122";Refresh();host.UpdateLayout();
                Check(grid.Items.Count==1&&Elements(view).OfType<TextBlock>().Any(t=>t.Text.Contains("КИИ I категории")&&t.Text.Contains("класс СЗИ не ниже 4")),"Certificate search and category I thresholds");
                Check(Elements(view).OfType<TextBlock>().Any(t=>t.Text=="Сертификат подтверждён · параметры подходят")&&Elements(view).OfType<TextBlock>().Any(t=>t.Text.Contains("не разрешение на применение")),"Candidate status and limits visible together");
                Capture(view,Path.Combine(root,"protection-"+theme+".png"));
                search.Text="Endpoint Security";Refresh();host.UpdateLayout();
                Check(grid.Items.Count==1&&Elements(view).OfType<TextBlock>().Any(t=>t.Text=="Не соответствует"),"Windows product excluded for Linux object");
                search.Text="";var status=Elements(view).OfType<ComboBox>().Single(c=>c.Tag?.ToString()=="solution-status");status.SelectedItem="Не соответствует";Refresh();
                Check(grid.Items.Count==2,"Mismatch filter includes both Windows products");host.Close();
            }
            ThemeManager.Apply(Appearance.Light);
        });
        if(args.Length>1)Test("Cleanup recovery archive restores original data in an isolated workspace",()=>{
            var store=new Store(Path.Combine(root,"recovery"));Transfer.Restore(store,args[1]);Check(store.All("organizations").Any(o=>o.Name.Contains("Северная инфраструктура"))&&store.All("objects").Count==6&&store.All("assets").Count==18,"Original working dataset recoverable");foreach(var attachment in store.All().SelectMany(r=>r.Attachments))store.VerifyFile(attachment);
        });
        File.WriteAllLines(Path.Combine(root,"results.txt"),results);app.Shutdown();return results.Any(r=>r.StartsWith("FAIL"))?1:0;
    }
    static IEnumerable<DependencyObject> Elements(DependencyObject node)
    {
        yield return node;foreach(var child in LogicalTreeHelper.GetChildren(node).OfType<DependencyObject>())foreach(var item in Elements(child))yield return item;
    }
    static IEnumerable<DependencyObject> VisualElements(DependencyObject node)
    {
        yield return node;for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)foreach(var item in VisualElements(VisualTreeHelper.GetChild(node,i)))yield return item;
    }
    static void Capture(FrameworkElement surface,string path)
    {
        if(surface is Panel panel)ThemeManager.Bind(panel,Panel.BackgroundProperty,"White");
        surface.UpdateLayout();Dispatcher.CurrentDispatcher.Invoke(()=>{},DispatcherPriority.ApplicationIdle);
        int width=(int)Math.Ceiling(surface.ActualWidth),height=(int)Math.Ceiling(surface.ActualHeight);
        var image=new System.Windows.Media.Imaging.RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);image.Render(surface);
        var encoder=new System.Windows.Media.Imaging.PngBitmapEncoder();encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(image));using var stream=File.Create(path);encoder.Save(stream);
    }
    static double Contrast(Color a,Color b)
    {
        double L(Color c){double F(byte v){double n=v/255d;return n<=0.04045?n/12.92:Math.Pow((n+0.055)/1.055,2.4);}return .2126*F(c.R)+.7152*F(c.G)+.0722*F(c.B);}var x=L(a);var y=L(b);return (Math.Max(x,y)+.05)/(Math.Min(x,y)+.05);
    }
}
