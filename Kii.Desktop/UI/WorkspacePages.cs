using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Kii.Core;
using Kii.UI;

namespace Kii;
public partial class MainWindow
{
    UIElement ReportsPage()
    {
        var page=PageLayout("Формирование документов","Подготовка к подписанию: сведения №236, акты, модель угроз, оценки, планы и сопроводительные письма",out var toolbar,out var body);
        var allOrganizations=Organizations.ActiveId(store).Length==0;
        var objects=store.Visible("systems").OrderBy(o=>o.Name).ThenBy(o=>o.Organization).Select(o=>new OrganizationChoice(o.Id,allOrganizations?o.Name+" · "+o.Organization:o.Name)).ToList();var objBox=new ComboBox{ItemsSource=objects,DisplayMemberPath="Name",Width=350,SelectedIndex=objects.Count>0?0:-1};
        var typeBox=new ComboBox{ItemsSource=Reports.Types,Width=255,SelectedIndex=0,Margin=new Thickness(10,0,10,0)};
        toolbar.Children.Add(objBox);toolbar.Children.Add(typeBox);toolbar.Children.Add(Ui.Button("Сформировать документ",()=>{var selected=objBox.SelectedItem as OrganizationChoice;new ReportWindow(store,selected==null?null:store.Find(selected.Id),typeBox.SelectedItem?.ToString()??Reports.Types[0]){Owner=this}.ShowDialog();Navigate("reports");},true));
        var panel=new DockPanel();var note=Ui.Card(Ui.Stack(Ui.Text("Подготовка документов для подписания",16,bold:true),Ui.Gap(8),Ui.Text("В предпросмотре показаны недостающие сведения. После заполнения доступны DOCX для подписи и печать; для формы №236 — ODS и комплект с сопроводительным письмом. Ранее сохранённые файлы остаются историческими снимками.",12,"#7E959B")),20);note.Margin=new Thickness(0,0,0,18);DockPanel.SetDock(note,Dock.Top);panel.Children.Add(note);
        var grid=Ui.GridView();grid.Columns.Add(Ui.Column("ДОКУМЕНТ","Name",-3));grid.Columns.Add(Ui.Column("ТИП","Type",210));grid.Columns.Add(Ui.StatusColumn());grid.Columns.Add(Ui.Column("ПОДГОТОВИЛ","Owner",170));grid.Columns.Add(Ui.Column("СФОРМИРОВАН","UpdatedText",160));grid.ItemsSource=store.Visible("documents");
        var actions=Ui.Row();actions.Margin=new Thickness(0,0,0,12);
        actions.Children.Add(Ui.Button("Выгрузить выбранный файл",()=>{if(grid.SelectedItem is not Record r||r.Attachments.Count==0)throw new InvalidOperationException("Выберите сформированный документ.");var a=r.Attachments[0];store.VerifyFile(a);var d=new SaveFileDialog{Filter="Файл документа (*"+Path.GetExtension(a.Name)+")|*"+Path.GetExtension(a.Name),FileName=a.Name};if(d.ShowDialog(this)==true){File.Copy(store.ResolveFile(a),d.FileName,true);StatusText.Text="Документ выгружен";}}));
        var inspect=Ui.Button("Сведения и вложения",()=>{if(grid.SelectedItem is Record r)OpenRecord(r);else throw new InvalidOperationException("Выберите документ.");});inspect.Margin=new Thickness(10,0,0,0);actions.Children.Add(inspect);DockPanel.SetDock(actions,Dock.Top);panel.Children.Add(actions);panel.Children.Add(Ui.Card(grid,0));body.Children.Add(panel);return page;
    }
    UIElement AuditPage()
    {
        var page=PageLayout("Журнал событий","Сохранения, переходы процессов и снимки данных до / после изменения · последние 2 000 событий",out var tools,out var body);
        var search=new TextBox{Width=320,ToolTip="Поиск по наименованию, действию и автору"};tools.Children.Add(search);
        var events=Organizations.History(store);var grid=Ui.GridView();grid.Columns.Add(Ui.Column("ДАТА И ВРЕМЯ","Date",170));grid.Columns.Add(Ui.Column("ДЕЙСТВИЕ","Action",230));grid.Columns.Add(Ui.Column("ЗАПИСЬ","Name",-3));grid.Columns.Add(Ui.Column("ПОЛЬЗОВАТЕЛЬ","Author",180));grid.ItemsSource=events;
        var inspect=Ui.Button("Что изменилось",()=>{if(grid.SelectedItem is not Audit a)throw new InvalidOperationException("Выберите событие.");new AuditWindow(a){Owner=this}.ShowDialog();});inspect.Margin=new Thickness(12,0,0,0);tools.Children.Add(inspect);
        var export=Ui.Button("Выгрузить журнал",()=>{var d=new SaveFileDialog{Filter="CSV UTF-8 (*.csv)|*.csv",FileName="Журнал событий.csv"};if(d.ShowDialog(this)==true)Transfer.WriteCsv(d.FileName,new[]{new[]{"Дата","Действие","Запись","Автор","Снимок"}}.Concat(events.Select(a=>new[]{a.Date,a.Action,a.Name,a.Author,a.Details})));});export.Margin=new Thickness(10,0,0,0);tools.Children.Add(export);
        search.TextChanged+=(_,_)=>grid.ItemsSource=events.Where(a=>(a.Name+" "+a.Action+" "+a.Author).Contains(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)).ToList();body.Children.Add(Ui.Card(grid,0));return page;
    }
    UIElement SettingsPage(bool showAudit=false)
    {
        var sections=new TabControl{Tag="settings-sections"};
        var general=new TabItem{Header="Общие",Content=SettingsGeneral()};
        var audit=new TabItem{Header="Журнал событий"};sections.Items.Add(general);sections.Items.Add(audit);
        sections.SelectionChanged+=(_,e)=>{
            if(e.Source!=sections)return;
            bool journal=sections.SelectedItem==audit;
            if(journal&&audit.Content==null)audit.Content=AuditPage();
            current=journal?"audit":"settings";Breadcrumb.Text=journal?"Настройки   /   Журнал событий":"Настройки";
        };
        sections.SelectedIndex=showAudit?1:0;return sections;
    }
    UIElement SettingsGeneral()
    {
        var page=Ui.Stack(Ui.Text("Настройки",27,bold:true),Ui.Gap(7),Ui.Text("Локальные данные, рабочий профиль и резервное копирование",12,"#80969C"),Ui.Gap(25));
        var theme=new ComboBox{ItemsSource=new[]{"Светлая","Тёмная"},SelectedIndex=Appearance.Read(store)==Appearance.Dark?1:0,Width=220,HorizontalAlignment=HorizontalAlignment.Left};
        theme.SelectionChanged+=(_,_)=>{var value=theme.SelectedIndex==1?Appearance.Dark:Appearance.Light;ThemeManager.Apply(value);Appearance.Save(store,value);StatusText.Text=value==Appearance.Dark?"Включена тёмная тема":"Включена светлая тема";};
        page.Children.Add(Ui.Card(Ui.Section("Оформление",Ui.Field("Тема приложения",theme),Ui.Text("Тема применяется сразу и сохраняется после перезапуска. Печатные документы используют белый фон.",12,"#748E95"))));page.Children.Add(Ui.Gap(20));
        var org=new ComboBox{ItemsSource=new[]{new OrganizationChoice("","Не выбрана")}.Concat(Organizations.List(store).Where(c=>c.Status=="Активен").Select(c=>new OrganizationChoice(c.Id,c.Name))).ToList(),DisplayMemberPath="Name",SelectedValuePath="Id",SelectedValue=store.Setting("defaultOrganizationId")};
        var author=new TextBox{Text=store.Author,IsReadOnly=store.AccountsEnabled};
        var profile=Ui.Section("Рабочий профиль",Ui.Field(store.AccountsEnabled?"Сотрудник · "+store.Session?.Role:"Имя для истории изменений",author),Ui.Field("Организация по умолчанию",org),Ui.Button("Сохранить профиль",()=>{if(string.IsNullOrWhiteSpace(author.Text))throw new InvalidOperationException("Укажите имя пользователя.");if(!store.AccountsEnabled)store.Author=author.Text.Trim();store.SetSetting("defaultOrganizationId",org.SelectedValue?.ToString()??"");store.Log("Изменён профиль",store.Author);Navigate("settings");StatusText.Text="Профиль сохранён";},true));
        if(store.AccountsEnabled){profile.Children.Add(Ui.Gap(12));profile.Children.Add(Ui.Button("Сменить пользователя",SwitchUser));profile.Children.Add(Ui.Gap(8));profile.Children.Add(Ui.Button("Изменить свой пароль",()=>new PasswordChangeWindow(store){Owner=this}.ShowDialog()));}
        else{profile.Children.Add(Ui.Gap(12));profile.Children.Add(Ui.Button("Настроить учётные записи сотрудников",()=>{if(new AccountSetupWindow(store){Owner=this}.ShowDialog()==true)Navigate("settings");}));}
        var backup=Ui.Section("Резервные копии",Ui.Text("Архив содержит рабочие данные, журнал событий и все вложения. При восстановлении проверяются целостность базы и контрольные суммы файлов.",12,"#7E969B"),Ui.Gap(20),Ui.Button("Создать резервную копию ZIP",()=>{var d=new SaveFileDialog{Filter="Резервная копия (*.zip)|*.zip",FileName="КИИ-"+DateTime.Now.ToString("yyyy-MM-dd-HHmm")+".zip"};if(d.ShowDialog(this)==true){Transfer.Backup(store,d.FileName);StatusText.Text="Резервная копия создана";MessageBox.Show(this,"Резервная копия сохранена.","КИИ");}},true),Ui.Gap(10),Ui.Button("Восстановить из копии…",()=>{var d=new OpenFileDialog{Filter="Резервная копия (*.zip)|*.zip"};if(d.ShowDialog(this)!=true)return;if(!Ui.Confirm("Восстановление заменит записи и вложения текущего пространства. Перед заменой приложение автоматически сохранит текущую базу в архив before-restore. Продолжить?","Восстановление базы"))return;Transfer.Restore(store,d.FileName);store.ReloadAccounts();using(store.SystemWork()){ReferenceCatalogs.Ensure(store);Organizations.Ensure(store);}if(store.AccountsEnabled){SwitchUser();}else Navigate("dashboard");MessageBox.Show(this,"Рабочее пространство восстановлено.","КИИ");}));
        page.Children.Add(store.IsAdministrator?Ui.Columns(Ui.Card(profile),Ui.Card(backup)):Ui.Card(profile));if(store.AccountsEnabled&&store.IsAdministrator){page.Children.Add(Ui.Gap(20));page.Children.Add(AccountsPanel());}page.Children.Add(Ui.Gap(20));
        var storage=Ui.Section("Хранилище",Ui.Text("Папка данных",11,"#83999F"),Ui.Gap(7),new TextBox{Text=store.Root,IsReadOnly=true},Ui.Gap(15),Ui.Text($"Записей: {store.All().Count}",12,"#7E969B"),Ui.Gap(16),Ui.Button("Открыть папку данных",()=>Process.Start(new ProcessStartInfo("explorer.exe",store.Root){UseShellExecute=true})),Ui.Gap(10),Ui.Button("Создать отдельную пустую базу…",()=>{
            var d=new OpenFolderDialog{Title="Выберите пустую папку для нового рабочего пространства",Multiselect=false};if(d.ShowDialog(this)!=true)return;
            if(Directory.EnumerateFileSystemEntries(d.FolderName).Any())throw new InvalidOperationException("Выберите пустую папку. Текущая база останется доступна.");
            var start=new ProcessStartInfo(Environment.ProcessPath!){UseShellExecute=false};start.ArgumentList.Add("--workspace");start.ArgumentList.Add(d.FolderName);start.ArgumentList.Add("--empty");start.Environment.Remove("KII_DATA_DIR");Process.Start(start);
        }));
        if(store.IsAdministrator)page.Children.Add(Ui.Card(storage));return Ui.Scroll(page);
    }
}
