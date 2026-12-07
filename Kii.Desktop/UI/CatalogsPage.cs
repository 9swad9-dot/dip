using System.Windows;
using System.Windows.Controls;
using Kii.UI;

namespace Kii;

public partial class MainWindow
{
    UIElement CatalogsPage()
    {
        var tabs=new TabControl{Tag="catalog-sections"};
        tabs.Items.Add(new TabItem{Header="Нормативные документы",Content=new NormativeLibraryView()});
        var classifiers=new TabItem{Header="Меры и классификаторы"};tabs.Items.Add(classifiers);
        tabs.SelectionChanged+=(_,e)=>{if(e.Source==tabs&&tabs.SelectedItem==classifiers&&classifiers.Content==null)classifiers.Content=Registry("catalogs");};
        var solutions=new TabItem{Header="Средства защиты"};tabs.Items.Add(solutions);
        tabs.SelectionChanged+=(_,e)=>{if(e.Source==tabs&&tabs.SelectedItem==solutions&&solutions.Content==null)solutions.Content=new SecuritySolutionsView(store);};
        tabs.SelectedIndex=0;return tabs;
    }
}
