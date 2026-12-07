using System.Windows;
using System.Windows.Controls;
using Kii.Core;
using Kii.UI;

namespace Kii;
public partial class MainWindow
{
    bool refreshingOrganizations;
    void RefreshOrganizations()
    {
        refreshingOrganizations=true;
        try{
            var companies=Organizations.List(store);var selected=Organizations.ActiveId(store);
            if(selected.Length>0&&!companies.Any(c=>c.Id==selected)){Organizations.Select(store,"");selected="";}
            OrganizationSelector.ItemsSource=new[]{new OrganizationChoice("","Все организации")}.Concat(companies.Select(c=>new OrganizationChoice(c.Id,(c.Get("shortName").Length>0?c.Get("shortName"):c.Name)+(c.Status=="Архив"?" (архив)":"")))).ToList();
            OrganizationSelector.SelectedValue=selected;OrganizationSelector.ToolTip=Organizations.ScopeName(store);
        }finally{refreshingOrganizations=false;}
    }
    void InitializeOrganizations()
    {
        RefreshOrganizations();
        AddOrganization.IsEnabled=store.IsAdministrator;
        OrganizationSelector.SelectionChanged+=(_,_)=>{if(refreshingOrganizations)return;Ui.Safe(()=>{Organizations.Select(store,OrganizationSelector.SelectedValue?.ToString()??"");Navigate(current);});};
        AddOrganization.Click+=(_,_)=>OpenRecord(Workflow.New("organizations",store));
    }
    void SelectOrganization(string id,string module="dashboard"){Organizations.Select(store,id);Navigate(module);}
}
