using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Kii.Core;
using Kii.UI;

namespace Kii;
public partial class MainWindow
{
    UIElement Dashboard()
    {
        var records = store.Visible(); var objects = records.Where(r=>r.Module=="objects"&&r.Status!="Архив"&&InformationSystems.IsKii(store,r)).ToList();
        var tasks = records.Where(r=>r.Module=="tasks"&&!Modules.IsClosed(r.Status)).OrderBy(r=>r.Due).ToList();
        var categories=records.Where(r=>r.Module=="categories"&&!Modules.IsClosed(r.Status)).Count();
        var assessments=records.Where(r=>r.Module=="compliance").GroupBy(r=>r.ObjectId).Select(g=>g.OrderByDescending(r=>r.Updated).First()).ToList();
        var page=Ui.Stack();
        var heading=Ui.Columns(Ui.Stack(Ui.Text("Обзор рабочего пространства",27,bold:true),Ui.Gap(7),Ui.Text(Organizations.ScopeName(store),12,"#7C9196")),Ui.Text(DateTime.Today.ToString("dddd, d MMMM yyyy"),12,"#7C9196"),3,1);
        page.Children.Add(heading);page.Children.Add(Ui.Gap(24));
        var stats=new Grid();for(int i=0;i<4;i++)stats.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        (string Label,string Value,string Foot,string Icon,string Target,string Color)[] values=[("Объекты КИИ",objects.Count.ToString(),$"{objects.Count(o=>o.Category is "I" or "II" or "III")} значимых объектов","\uE7F4","objects","#168B7D"),("Активные процессы",records.Count(r=>new[]{"categories","threats","compliance"}.Contains(r.Module)&&!Modules.IsClosed(r.Status)).ToString(),$"{categories} на категорировании","\uE9D9","categories","#5D82BB"),("Задачи в работе",tasks.Count.ToString(),$"{tasks.Count(t=>t.IsOverdue)} с истёкшим сроком","\uE73A","tasks","#D99940"),("Выполнение мер",assessments.Count==0?"—":$"{assessments.Average(Workflow.CompliancePercent):0}%",$"{assessments.Count} объектов в оценке","\uE9D5","compliance","#8F79B6")];
        for(int i=0;i<values.Length;i++){var v=values[i];var top=Ui.Columns(Ui.Text(v.Label,11,"#7A9095"),Ui.Icon(v.Icon,19,v.Color),4,1);var card=Ui.Card(Ui.Stack(top,Ui.Gap(10),Ui.Text(v.Value,31,bold:true),Ui.Gap(5),Ui.Text(v.Foot,11,"#879A9E")),19);card.Margin=new Thickness(i==0?0:7,0,i==3?0:7,0);card.Cursor=System.Windows.Input.Cursors.Hand;card.MouseLeftButtonUp+=(_,_)=>Navigate(v.Target);Grid.SetColumn(card,i);stats.Children.Add(card);}
        page.Children.Add(stats);page.Children.Add(Ui.Gap(20));
        var routeSystems=store.Visible("systems").Where(o=>o.Status!="Архив").OrderBy(o=>o.Name).ToList();var systemChoice=new ComboBox{ItemsSource=routeSystems,DisplayMemberPath="Name",Width=420,SelectedIndex=routeSystems.Count>0?0:-1};
        page.Children.Add(Ui.Card(Ui.Stack(Ui.Text("План работ по системе",16,bold:true),Ui.Gap(8),Ui.Text("Проверьте этапы от описания системы до подписанных документов и направления регулятору.",12,"#748E95"),Ui.Gap(12),Ui.Row(systemChoice,Ui.Button("Открыть план работ",()=>{if(systemChoice.SelectedItem is Record selected)new WorkRouteWindow(store,selected){Owner=this}.ShowDialog();},true))),18));page.Children.Add(Ui.Gap(20));
        var riskPanel=Ui.Stack(Ui.Text("Категории значимости",15,bold:true),Ui.Gap(4),Ui.Text("Распределение объектов КИИ",11,"#84989C"));
        var counts=new[]{objects.Count(o=>o.Category=="I"),objects.Count(o=>o.Category=="II"),objects.Count(o=>o.Category=="III"),objects.Count(o=>o.Category!="I"&&o.Category!="II"&&o.Category!="III")};var colors=new[]{"#E38E74","#E7B45A","#3DAB98","#D6E4E6"};
        var donut=new Donut{Width=194,Height=194,Center=objects.Count.ToString(),Caption="объектов КИИ",Margin=new Thickness(0,10,14,0),Segments=counts.Select((c,i)=>((double)c,colors[i])).ToList()};
        var legend=Ui.Stack();for(int i=0;i<4;i++){var row=Ui.Row(new Border{Width=8,Height=8,CornerRadius=new CornerRadius(2),Background=Ui.Brush(colors[i]),Margin=new Thickness(0,0,9,0)},Ui.Text(new[]{"I категория","II категория","III категория","Не присвоена"}[i]+"   "+counts[i],11,"#6C858B"));row.Margin=new Thickness(0,0,0,14);legend.Children.Add(row);}legend.VerticalAlignment=VerticalAlignment.Center;
        riskPanel.Children.Add(Ui.Row(donut,legend));
        var deadlines=Ui.Stack();
        var dh=Ui.Columns(Ui.Stack(Ui.Text("Ближайшие задачи",15,bold:true),Ui.Gap(4),Ui.Text("Приоритетные действия команды",11,"#84989C")),Ui.Button("Все задачи  →",()=>Navigate("tasks")),3,1);deadlines.Children.Add(dh);deadlines.Children.Add(Ui.Gap(14));
        foreach(var t in tasks.Take(4)){var name=Ui.Text(t.Name,12);name.MaxHeight=36;var sub=Ui.Text(t.Owner,10,"#91A1A5");var row=Ui.Columns(Ui.Stack(name,Ui.Gap(5),sub),Ui.Stack(Ui.Text(t.DueText,12,t.IsOverdue?"#C9685A":"#5E7C82",true),Ui.Gap(5),Ui.Text(t.IsOverdue?"Просрочено":t.Status,10,t.IsOverdue?"#C9685A":"#91A1A5")),4,1);var b=new Border{BorderBrush=Ui.Brush("#EDF2F3"),BorderThickness=new Thickness(0,0,0,1),Padding=new Thickness(0,12,0,12),Child=row,Cursor=System.Windows.Input.Cursors.Hand};b.MouseLeftButtonUp+=(_,_)=>OpenRecord(t);deadlines.Children.Add(b);}
        if(tasks.Count==0)deadlines.Children.Add(Ui.Text("Нет открытых задач. Здесь появятся ближайшие сроки.",13,"#82999D"));
        page.Children.Add(Ui.Columns(Ui.Card(riskPanel),Ui.Card(deadlines),.95,1.3));page.Children.Add(Ui.Gap(20));
        var readiness=Ui.Stack(Ui.Text("Контроль жизненного цикла",15,bold:true),Ui.Gap(5),Ui.Text("Состояние процессов для каждого объекта",11,"#84989C"),Ui.Gap(15));
        foreach(var obj in objects.Take(5)){var indicators=Ui.Row();foreach(var module in new[]{"categories","threats","compliance"}){var related=records.Where(r=>r.Module==module&&r.ObjectId==obj.Id).OrderByDescending(r=>r.Updated).FirstOrDefault();var label=module=="categories"?"Категория":module=="threats"?"Угрозы":"Оценка";var btn=Ui.Button((related==null?"○  ":Modules.IsClosed(related.Status)?"✓  ":"◷  ")+label,()=>StartProcess(module,obj));btn.FontSize=10;btn.Padding=new Thickness(9,5,9,5);btn.Margin=new Thickness(5,0,0,0);indicators.Children.Add(btn);}var row=Ui.Columns(Ui.Stack(Ui.Text(obj.Name,12,bold:true),Ui.Gap(4),Ui.Text(obj.Type+" · "+obj.Get("sector"),10,"#91A1A5")),indicators,1.25,1);row.Margin=new Thickness(0,9,0,9);readiness.Children.Add(row);}
        var feed=Ui.Stack(Ui.Text("Последние события",15,bold:true),Ui.Gap(5),Ui.Text("История рабочего пространства",11,"#84989C"),Ui.Gap(15));
        foreach(var a in Organizations.History(store).Take(5)){var line=Ui.Stack(Ui.Text(a.Action+" · "+a.Name,11),Ui.Gap(5),Ui.Text(a.Date+"  /  "+a.Author,10,"#93A3A8"));line.Margin=new Thickness(0,9,0,9);feed.Children.Add(line);}
        page.Children.Add(Ui.Columns(Ui.Card(readiness),Ui.Card(feed),1.5,1));return Ui.Scroll(page);
    }
}
