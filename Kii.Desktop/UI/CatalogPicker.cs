using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using Kii.Core;

namespace Kii.UI;

public sealed class CatalogPicker:Window
{
    public string[] Codes {get;private set;}=[];
    public CatalogPicker(string title,IEnumerable<Record> candidates,IEnumerable<string> selected,bool multiple=true)
    {
        Title=title;MinWidth=780;MinHeight=500;Ui.Fit(this,1140,760);WindowStartupLocation=WindowStartupLocation.CenterOwner;
        var chosen=selected.ToHashSet();var rows=candidates.Select(r=>new PickRow{Record=r,Selected=chosen.Contains(r.Code)}).ToList();
        var root=new DockPanel{Margin=new Thickness(22)};var search=new TextBox{ToolTip="Поиск по коду, наименованию и группе"};
        var head=Ui.Stack(Ui.Text(title,21,bold:true),Ui.Gap(10),Ui.Text("Данные БДУ получены непосредственно с сайта ФСТЭК. Выбор из каталога не означает автоматического признания угрозы актуальной.",11,"#8A795D"),Ui.Gap(12),search,Ui.Gap(15));DockPanel.SetDock(head,Dock.Top);root.Children.Add(head);
        var grid=new DataGrid{IsReadOnly=!multiple,RowHeight=48};
        if(multiple)grid.Columns.Add(new DataGridCheckBoxColumn{Header="✓",Binding=new Binding("Selected"){UpdateSourceTrigger=UpdateSourceTrigger.PropertyChanged},Width=45});
        foreach(var c in new[]{Ui.Column("КОД","Code",120),Ui.Column("НАИМЕНОВАНИЕ","Name",-3),Ui.Column("ГРУППА","Category",170),Ui.Column("ПРОИСХОЖДЕНИЕ","Provenance",210)}){c.IsReadOnly=true;grid.Columns.Add(c);}
        grid.ItemsSource=rows;
        if(!multiple)grid.SelectedItem=rows.FirstOrDefault(r=>r.Selected);
        search.TextChanged+=(_,_)=>CollectionViewSource.GetDefaultView(rows).Filter=o=>{var r=(PickRow)o;return (r.Code+" "+r.Name+" "+r.Category).Contains(search.Text.Trim(),StringComparison.OrdinalIgnoreCase);};
        var all=Ui.Button("Выбрать найденные",()=>{foreach(var r in grid.Items.OfType<PickRow>())r.Selected=true;grid.Items.Refresh();});all.IsEnabled=multiple;
        var none=Ui.Button("Снять выбор",()=>{foreach(var r in rows)r.Selected=false;grid.Items.Refresh();});none.IsEnabled=multiple;none.Margin=new Thickness(10,0,0,0);
        var accept=Ui.Button("Применить выбор",()=>{grid.CommitEdit(DataGridEditingUnit.Cell,true);grid.CommitEdit(DataGridEditingUnit.Row,true);Codes=multiple?rows.Where(r=>r.Selected).Select(r=>r.Code).ToArray():grid.SelectedItem is PickRow r?[r.Code]:[];DialogResult=true;},true);accept.Margin=new Thickness(20,0,0,0);
        var bottom=Ui.Row(all,none,accept,Ui.Button("Отмена",()=>DialogResult=false));bottom.Margin=new Thickness(0,14,0,0);DockPanel.SetDock(bottom,Dock.Bottom);root.Children.Add(bottom);root.Children.Add(Ui.Card(grid,0));Content=root;
    }
    sealed class PickRow
    {
        public Record Record{get;set;}=null!;public bool Selected{get;set;}
        public string Code=>Record.Code;public string Name=>Record.Name;public string Category=>Record.Category;public string Provenance=>Record.Provenance;
    }
}
