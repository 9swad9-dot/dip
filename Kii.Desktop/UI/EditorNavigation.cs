using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Kii.Core;

namespace Kii.UI;

public sealed record EditorLocation(string Tab="",string Field="",string ControlId="",string QuestionCode="",string Filter="");
public sealed partial class EditorWindow
{
    public void NavigateTo(EditorLocation location)
    {
        if(location.ControlId.Length>0&&selectComplianceControl!=null&&record.Controls.FirstOrDefault(c=>c.Id==location.ControlId) is {} control){selectComplianceControl(control);return;}
        var items=tabs.Items.Cast<TabItem>().ToList();var item=location.Field.Length>0?items.FirstOrDefault(t=>Descendants(t.Content as DependencyObject).OfType<FrameworkElement>().Any(e=>e.Tag?.ToString()=="field:"+location.Field)):null;item??=items.FirstOrDefault(t=>t.Header?.ToString()==location.Tab);
        if(item!=null)tabs.SelectedItem=item;
        Dispatcher.BeginInvoke(new Action(()=>{
            var selected=tabs.SelectedItem as TabItem;
            var target=Descendants(selected?.Content as DependencyObject).OfType<FrameworkElement>().FirstOrDefault(e=>e.Tag?.ToString()=="field:"+location.Field);
            if(target!=null){for(DependencyObject? parent=target;parent!=null;parent=LogicalTreeHelper.GetParent(parent))if(parent is Expander expander)expander.IsExpanded=true;target.BringIntoView();target.Focus();if(target is TextBox box)box.SelectAll();}
            if(location.QuestionCode.Length>0&&questionGrid!=null&&record.Questions.FirstOrDefault(q=>q.Code==location.QuestionCode) is {} q){questionGrid.SelectedItem=q;questionGrid.ScrollIntoView(q);questionGrid.Focus();}
            if(location.Filter.Length>0)applyControlFilter?.Invoke(location.Filter);
        }));
    }
    static IEnumerable<DependencyObject> Descendants(DependencyObject? node)
    {
        if(node==null)yield break;yield return node;
        foreach(var child in LogicalTreeHelper.GetChildren(node).OfType<DependencyObject>())foreach(var descendant in Descendants(child))yield return descendant;
    }
    DataGrid? questionGrid;
    Action<string>? applyControlFilter;
    SelectionChangedEventHandler? sectionChanged;
    FrameworkElement StableTabs()
    {
        if(LogicalTreeHelper.GetParent(tabs) is Panel parent)parent.Children.Remove(tabs);
        if(sectionChanged!=null)tabs.SelectionChanged-=sectionChanged;
        var host=new DockPanel();var choices=new ComboBox{ItemsSource=tabs.Items.Cast<TabItem>().Select(t=>t.Header?.ToString()??"").ToList(),Margin=new Thickness(0,0,0,12),SelectedIndex=tabs.SelectedIndex};
        System.Windows.Automation.AutomationProperties.SetName(choices,"Раздел карточки");
        choices.SelectionChanged+=(_,_)=>{if(choices.SelectedIndex>=0)tabs.SelectedIndex=choices.SelectedIndex;};
        sectionChanged=(_,e)=>{if(e.Source==tabs)choices.SelectedIndex=tabs.SelectedIndex;};tabs.SelectionChanged+=sectionChanged;
        // A single fixed row never changes order when the selected section changes.
        var template=new ControlTemplate(typeof(TabControl));var presenter=new FrameworkElementFactory(typeof(ContentPresenter)){Name="PART_SelectedContentHost"};presenter.SetValue(ContentPresenter.ContentSourceProperty,"SelectedContent");template.VisualTree=presenter;tabs.Template=template;
        DockPanel.SetDock(choices,Dock.Top);host.Children.Add(choices);host.Children.Add(tabs);return host;
    }
}
