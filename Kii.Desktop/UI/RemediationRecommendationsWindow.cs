using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using Kii.Core;

namespace Kii.UI;

public sealed class RemediationRecommendationsWindow : Window
{
    public List<RemediationOption> Selected {get;}=[];
    public RemediationRecommendationsWindow(Record assessment,Record? obj,Kii.Core.Control control,bool readOnly=false)
    {
        Title="Рекомендации по устранению · "+control.Code;
        MinWidth=720;MinHeight=500;Ui.Fit(this,1020,820);WindowStartupLocation=WindowStartupLocation.CenterOwner;
        var root=new DockPanel{Margin=new Thickness(22)};Content=root;
        var heading=Ui.Stack(Ui.Text(control.Code+" · "+control.Name,20,bold:true),Ui.Gap(8),
            Ui.Text("Выберите мероприятия и средства с подтверждёнными сертификатами. Они дополнят поле «Мероприятия» после применения; сохраните карточку оценки. Установка средства требует настройки и проверки всех условий требования.",12,"#748E95"),Ui.Gap(10),
            Ui.Text("Каталог от "+RemediationAdvice.AsOf+". "+RemediationAdvice.CertificateRule,12,"#AB6D24"),Ui.Gap(8),
            Link("Открыть реестр сертификатов ФСТЭК",RemediationAdvice.RegistryUrl),Ui.Gap(14));
        DockPanel.SetDock(heading,Dock.Top);root.Children.Add(heading);
        var checks=new List<(CheckBox Box,RemediationOption Option)>();var count=Ui.Text("Выбрано: 0",12,"#748E95");
        var apply=Ui.Button("Добавить выбранное в мероприятия",()=>{Selected.AddRange(checks.Where(x=>x.Box.IsChecked==true).Select(x=>x.Option));DialogResult=true;},true);
        apply.IsEnabled=false;apply.Visibility=readOnly?Visibility.Collapsed:Visibility.Visible;
        var bottom=Ui.Stack(Ui.Gap(12),count,Ui.Gap(8),Ui.Row(Ui.Button("Закрыть",()=>Close()),apply));
        DockPanel.SetDock(bottom,Dock.Bottom);root.Children.Add(bottom);
        var options=RemediationAdvice.For(assessment,obj,control);
        var candidates=options.Where(o=>o.Solution!=null).Select(o=>o.Solution!).DistinctBy(s=>s.Id).ToList();
        var catalogSummary=Ui.Text($"Подтверждённых средств: {candidates.Count} · Производителей: {candidates.Select(s=>s.Manufacturer).Distinct().Count()} · Компенсирующих мер: {options.Count(o=>o.Kind=="Компенсирующая мера")}",12,bold:true);
        heading.Children.Insert(heading.Children.Count-1,catalogSummary);
        heading.Children.Add(Ui.Text(candidates.Count==0?"Для этой проверки нет средств с подтверждённым действующим сертификатом и подходящими параметрами объекта. Общие мероприятия приведены ниже; сведения об исключённых средствах доступны в справочнике.":"В подбор включены только исполнения с подтверждёнными действующими сертификатами, подходящие по проверяемым параметрам объекта. Истёкшие и неподтверждённые исполнения исключены.",12,"#748E95"));
        heading.Children.Add(Ui.Text(SecuritySolutionEligibility.Requirements(assessment,obj).Summary,12,"#AB6D24"));
        var tabs=new TabControl();root.Children.Add(tabs);
        foreach(var group in options.GroupBy(x=>x.Kind)){
            var body=Ui.Stack();
            var groupSolutions=group.Where(o=>o.Solution!=null).Select(o=>o.Solution!).DistinctBy(s=>s.Id).ToList();
            if(groupSolutions.Count>0){
                body.Children.Add(Ui.Text("Сравнение вариантов по назначению",14,bold:true));body.Children.Add(Ui.Gap(8));
                var comparison=new Grid();foreach(var weight in new[]{2d,1.3d,2d})comparison.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(weight,GridUnitType.Star)});
                void Row(string name,string manufacturer,string role,bool header=false){
                    int row=comparison.RowDefinitions.Count;comparison.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
                    var values=new[]{name,manufacturer,role};for(int col=0;col<values.Length;col++){
                        var cell=Ui.Text(values[col],12,header?"#748E95":"#213C43",header);cell.Margin=new Thickness(5,7,10,7);Grid.SetRow(cell,row);Grid.SetColumn(cell,col);comparison.Children.Add(cell);
                    }
                }
                Row("РЕШЕНИЕ","ПРОИЗВОДИТЕЛЬ","РОЛЬ / ПОКРЫТИЕ",true);
                foreach(var solution in groupSolutions)Row(solution.Name,solution.Manufacturer,solution.Role);
                body.Children.Add(Ui.Card(comparison,10));body.Children.Add(Ui.Gap(14));
            }
            if(group.Key=="Компенсирующая мера"){body.Children.Add(Ui.Text(RemediationAdvice.CompensationRule,13,"#AB6D24"));body.Children.Add(Ui.Gap(14));}
            foreach(var option in group){
                var checkbox=new CheckBox{Content=Ui.Text(option.Title,16,bold:true),IsEnabled=!readOnly,Margin=new Thickness(0,0,0,10)};
                System.Windows.Automation.AutomationProperties.SetName(checkbox,option.Title);
                checks.Add((checkbox,option));
                void Update(){var n=checks.Count(x=>x.Box.IsChecked==true);count.Text="Выбрано: "+n;apply.IsEnabled=n>0;}
                checkbox.Checked+=(_,_)=>Update();checkbox.Unchecked+=(_,_)=>Update();
                var card=Ui.Stack(checkbox,Ui.Text("Подобрано по: "+option.Reason,12,"#748E95"),Ui.Gap(8),
                    Ui.Text(option.Steps),Ui.Gap(10),Ui.Text("Условия применения",12,bold:true),Ui.Text(option.Conditions,12),Ui.Gap(10),
                    Ui.Text("Чем подтвердить результат",12,bold:true),Ui.Text(option.Proof,12));
                if(option.Solution is {} solution){
                    card.Children.Add(Ui.Gap(12));card.Children.Add(Ui.Text("Производитель: "+solution.Manufacturer,12,bold:true));
                    card.Children.Add(Ui.Text("Роль решения: "+solution.Role,12));card.Children.Add(Ui.Gap(6));card.Children.Add(Ui.Text(solution.Certification,12,bold:true));
                    card.Children.Add(Ui.Text(solution.Status(DateTime.Today),12,"#AB6D24"));
                    card.Children.Add(Ui.Gap(8));card.Children.Add(Ui.Button("Карточка средства в справочнике",()=>new SecuritySolutionWindow(solution.Id,assessment,obj,option.Id.Split(':')[0]){Owner=this}.ShowDialog()));
                    card.Children.Add(Ui.Gap(8));card.Children.Add(Link("Сведения разработчика и сертификаты",solution.SourceUrl));
                }
                var border=Ui.Card(card,16);border.Margin=new Thickness(0,0,0,12);body.Children.Add(border);
            }
            tabs.Items.Add(new TabItem{Header=group.Key+" · "+group.Count(),Content=Ui.Scroll(body),Padding=new Thickness(10,8,10,8)});
        }
        if(tabs.Items.Count>0)tabs.SelectedIndex=0;
    }
    static Button Link(string label,string url)=>Ui.Button(label,()=>Process.Start(new ProcessStartInfo(url){UseShellExecute=true}));
}
