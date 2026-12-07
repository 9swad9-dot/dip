using System.Windows;
using System.Windows.Controls;
using Kii.Core;

namespace Kii.UI;
public sealed class WorkRouteWindow:Window
{
    readonly Store store;readonly string objectId;
    public WorkRouteWindow(Store store,Record obj){this.store=store;objectId=obj.Id;Title="План работ · "+obj.Name;MinWidth=900;MinHeight=650;Ui.Fit(this,1170,840);WindowStartupLocation=WindowStartupLocation.CenterOwner;Build();}
    void Build()
    {
        var obj=store.Find(objectId)??throw new InvalidOperationException("Система недоступна");var steps=WorkRoute.Build(store,obj);var root=new DockPanel{Margin=new Thickness(22)};
        var header=Ui.Stack(Ui.Text(obj.Name,22,bold:true),Ui.Gap(6),Ui.Text(obj.Organization+" · "+obj.Type,12,"#748E95"),Ui.Gap(14));DockPanel.SetDock(header,Dock.Top);root.Children.Add(header);
        var stepList=new ListBox{ItemsSource=steps,DisplayMemberPath="Name",Width=255,Margin=new Thickness(0,0,18,0)};var detail=new ContentControl();
        void Show(){if(stepList.SelectedItem is not WorkStep step)return;var panel=Ui.Stack(Ui.Text(step.Name,22,bold:true),Ui.Gap(12),Ui.Pill(step.State),Ui.Gap(14),Ui.Text(step.Detail,13),Ui.Gap(20));foreach(var issue in step.Actions){var b=Ui.Button("→ "+issue.Message,()=>{var index=stepList.SelectedIndex;WorkNavigation.Open(this,store,issue);Build();if(Content is DockPanel rebuilt&&rebuilt.Children.OfType<DockPanel>().LastOrDefault()?.Children.OfType<ListBox>().FirstOrDefault() is {} list)list.SelectedIndex=index;});b.Content=Ui.Text("→ "+issue.Message,12);b.HorizontalContentAlignment=HorizontalAlignment.Left;b.Margin=new Thickness(0,0,0,8);panel.Children.Add(b);}if(step.Name.StartsWith("9.")){foreach(var type in InformationSystems.IsKii(store,obj)?Reports.Types.Where(t=>t!="Перечень объектов КИИ"):Reports.Types.Where(t=>t is "Модель угроз" or "Оценка соответствия" or "План устранения несоответствий")){panel.Children.Add(Ui.Button("Сформировать · "+type,()=>new ReportWindow(store,obj,type){Owner=this}.ShowDialog()));}foreach(var doc in store.All("documents").Where(d=>d.OrganizationId==obj.OrganizationId&&d.ObjectId==obj.Id)){panel.Children.Add(Ui.Gap(7));panel.Children.Add(Ui.Button(DocumentFlow.State(doc)+" · "+doc.Name,()=>{new EditorWindow(store,doc){Owner=this}.ShowDialog();Build();}));}}detail.Content=Ui.Scroll(Ui.Card(panel));}
        stepList.SelectionChanged+=(_,_)=>Show();var body=new DockPanel();DockPanel.SetDock(stepList,Dock.Left);body.Children.Add(stepList);body.Children.Add(detail);root.Children.Add(body);Content=root;stepList.SelectedIndex=Math.Max(0,steps.FindIndex(s=>s.State is "Нужны сведения" or "Не начато" or "Требует определения" or "В работе"));
    }
}
