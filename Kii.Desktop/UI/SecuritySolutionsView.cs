using System.Windows;
using System.Windows.Controls;
using Kii.Core;

namespace Kii.UI;

public sealed class SecuritySolutionsView : UserControl
{
    public SecuritySolutionsView(Store? store=null,Record? assessment=null,Record? obj=null,string initialId="",string family="")
    {
        HorizontalContentAlignment=HorizontalAlignment.Stretch;VerticalContentAlignment=VerticalAlignment.Stretch;
        var root=new DockPanel();Content=root;
        var search=new TextBox{ToolTip="Название, производитель, назначение или сертификат",Tag="solution-search"};
        var status=new ComboBox{ItemsSource=new[]{"Все результаты","Сертификат подтверждён · параметры подходят","Проверить применимость","Проверить сертификацию","Проектное решение","Не соответствует"},SelectedIndex=0,Tag="solution-status"};
        var header=Ui.Stack(Ui.Text("Средства защиты",26,bold:true),Ui.Gap(8),Ui.Text($"{RemediationAdvice.Solutions.Count} карточек · Назначение, исполнения, сертификация и проверка по выбранной системе",12,"#748E95"),Ui.Gap(16),Ui.Columns(Ui.Field("Поиск средства",search),Ui.Field("Результат проверки",status),1.6,1));
        var context=obj;Action update=()=>{};
        if(store!=null){
            var choices=new[]{new OrganizationChoice("","Без проверки по объекту")}.Concat(store.Visible("systems").Select(o=>new OrganizationChoice(o.Id,o.Name+" · "+o.CategoryText))).ToList();
            var system=new ComboBox{ItemsSource=choices,DisplayMemberPath="Name",SelectedValuePath="Id",SelectedValue=obj?.Id??"",Tag="solution-object"};
            system.SelectionChanged+=(_,_)=>{context=system.SelectedValue is string id&&id.Length>0?store.Find(id):null;update();};header.Children.Add(Ui.Field("Проверить по системе / объекту КИИ",system));
        }else if(context!=null)header.Children.Add(Ui.Text("Проверка по объекту: "+context.Name+" · КИИ "+context.CategoryText,13,bold:true));
        DockPanel.SetDock(header,Dock.Top);root.Children.Add(header);
        var body=new Grid();body.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star),MinWidth=280});body.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(16)});body.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1.3,GridUnitType.Star),MinWidth=360});root.Children.Add(body);
        var grid=Ui.GridView();grid.RowHeight=double.NaN;grid.MinRowHeight=72;grid.Tag="security-solutions";grid.Columns.Add(Ui.WrappedColumn("СРЕДСТВО / ПРОИЗВОДИТЕЛЬ","Name",-1));grid.Columns.Add(Ui.WrappedColumn("ПРОВЕРКА","Status",150));
        var count=Ui.Text("",12,"#748E95");count.Margin=new Thickness(12);var list=new DockPanel();DockPanel.SetDock(count,Dock.Bottom);list.Children.Add(count);list.Children.Add(grid);body.Children.Add(Ui.Card(list,0));
        var detail=new ContentControl{HorizontalContentAlignment=HorizontalAlignment.Stretch,VerticalContentAlignment=VerticalAlignment.Stretch,Tag="solution-detail"};Grid.SetColumn(detail,2);body.Children.Add(detail);
        Record Evaluation()=>assessment??new Record{Module="compliance",ObjectId=context?.Id??"",OrganizationId=context?.OrganizationId??"",Fields=new(){{"regSelectionMode","Object"}}};
        void Filter(){
            if(grid==null)return;
            string id=(grid.SelectedItem as Row)?.Solution.Id??initialId;
            var term=search.Text.Trim();var rows=RemediationAdvice.Solutions.Where(s=>(s.Name+" "+s.Manufacturer+" "+s.Purpose+" "+s.Certification+" "+s.Role+" "+string.Join(" ",SecuritySolutionEligibility.Facts(s.Id).Profiles.Select(p=>p.Describe()))).Contains(term,StringComparison.CurrentCultureIgnoreCase)).Select(s=>new Row(s,context==null?null:SecuritySolutionEligibility.Check(s,Evaluation(),context,family))).Where(r=>status.SelectedIndex==0||r.Status==status.SelectedItem?.ToString()).ToList();
            grid.ItemsSource=rows;count.Text=$"Показано: {rows.Count} из {RemediationAdvice.Solutions.Count}";grid.SelectedItem=rows.FirstOrDefault(r=>r.Solution.Id==id)??rows.FirstOrDefault();
            if(rows.Count==0)detail.Content=Ui.Card(Ui.Text("Средства не найдены. Измените поиск или фильтр.",14,"#748E95"));
        }
        grid.SelectionChanged+=(_,_)=>{if(grid.SelectedItem is Row r)detail.Content=Details(r.Solution,r.Result);};search.TextChanged+=(_,_)=>Filter();status.SelectionChanged+=(_,_)=>Filter();update=Filter;Filter();
    }
    sealed record Row(SecuritySolution Solution,SolutionSuitability? Result)
    {
        public string Name=>Solution.Name+"\n"+Solution.Manufacturer;
        public string Status=>Result?.Label??"Справочная карточка";
    }
    public static UIElement Details(SecuritySolution solution,SolutionSuitability? result=null)
    {
        var facts=SecuritySolutionEligibility.Facts(solution.Id);
        var body=Ui.Stack(Ui.Text(solution.Name,21,bold:true),Ui.Gap(8),Ui.Text(solution.Manufacturer+" · "+solution.Role,13,"#748E95"),Ui.Gap(18),Ui.Text("Назначение",14,bold:true),Ui.Gap(6),Ui.Text(solution.Purpose),Ui.Gap(18));
        if(result!=null){body.Children.Add(Ui.Text(result.Label,17,result.Decision==SolutionDecision.Excluded?"#C56252":"#AB6D24",true));body.Children.Add(Ui.Gap(8));body.Children.Add(Ui.Text(result.Requirements.Summary,12));body.Children.Add(Ui.Gap(8));body.Children.Add(Ui.Text(result.Summary,13));body.Children.Add(Ui.Gap(18));}
        else{body.Children.Add(Ui.Text("Выберите объект для проверки категории КИИ, классов и уровней защищённости. Карточка без выбранного объекта не подтверждает применимость.",13,"#748E95"));body.Children.Add(Ui.Gap(16));}
        body.Children.Add(Ui.Text("Сертификация и исполнения",15,bold:true));body.Children.Add(Ui.Gap(8));body.Children.Add(Ui.Text(solution.Certification,13));
        foreach(var profile in facts.Profiles){body.Children.Add(Ui.Gap(10));body.Children.Add(Ui.Card(Ui.Text(profile.Describe()+"\n"+profile.RegisteredName+"\n"+profile.RegisteredRequirements,12),12));
            if(profile.RegistrySourceUrl.Length>0){body.Children.Add(Ui.Gap(6));body.Children.Add(Ui.Button("Официальная выгрузка "+profile.Authority+" ↗",()=>ReferenceSourcesWindow.OpenUrl(profile.RegistrySourceUrl)));}}
        body.Children.Add(Ui.Gap(14));body.Children.Add(Ui.Text(solution.Status(DateTime.Today),12,"#AB6D24"));body.Children.Add(Ui.Gap(14));body.Children.Add(Ui.Text("Проверка публикации: "+facts.CheckedOn,12,bold:true));body.Children.Add(Ui.Gap(6));body.Children.Add(Ui.Text(facts.AuditNote,12,"#748E95"));body.Children.Add(Ui.Gap(14));body.Children.Add(Ui.Text(SecuritySolutionEligibility.DeliveryRule,12,"#748E95"));body.Children.Add(Ui.Gap(14));
        body.Children.Add(Ui.Button("Публикация производителя ↗",()=>ReferenceSourcesWindow.OpenUrl(solution.SourceUrl)));
        foreach(var url in facts.AdditionalSourceUrls){body.Children.Add(Ui.Gap(8));body.Children.Add(Ui.Button("Публикация о сертификации ↗",()=>ReferenceSourcesWindow.OpenUrl(url)));}body.Children.Add(Ui.Gap(8));body.Children.Add(Ui.Button("Реестр сертификатов ФСТЭК ↗",()=>ReferenceSourcesWindow.OpenUrl(RemediationAdvice.RegistryUrl)));
        return Ui.Card(Ui.Scroll(body),18);
    }
}
public sealed class SecuritySolutionWindow : Window
{
    public SecuritySolutionWindow(string id,Record assessment,Record? obj,string family="")
    {
        Title="Средства защиты · Справочник";MinWidth=900;MinHeight=600;Ui.Fit(this,1220,850);WindowStartupLocation=WindowStartupLocation.CenterOwner;
        Content=new Border{Margin=new Thickness(22),Child=new SecuritySolutionsView(assessment:assessment,obj:obj,initialId:id,family:family)};
    }
}
