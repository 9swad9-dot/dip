using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using Kii.Core;

namespace Kii.UI;

public sealed class ProcessLinksSelector : UserControl
{
    readonly List<ProcessRow> rows;
    public IReadOnlyList<string> SelectedIds=>rows.Where(r=>r.Selected).Select(r=>r.Id).ToList();

    public ProcessLinksSelector(IEnumerable<Record> processes,IEnumerable<string> selectedIds,bool readOnly=false)
    {
        HorizontalContentAlignment=HorizontalAlignment.Stretch;
        var selected=selectedIds.ToHashSet();
        rows=processes.Select(p=>new ProcessRow(p,selected.Contains(p.Id)))
            .OrderByDescending(r=>r.Selected).ThenBy(r=>r.Name,StringComparer.CurrentCultureIgnoreCase).ToList();
        var view=new ListCollectionView(rows);
        var query=new TextBox{MinWidth=240,ToolTip="Поиск по названию, ответственному и описанию процесса",Tag="process-links-search"};
        var category=new ComboBox{MinWidth=180,ItemsSource=new[]{"Все уровни критичности"}.Concat(rows.Select(r=>r.Category).Where(c=>c.Length>0).Distinct().Order()).ToList(),SelectedIndex=0,Tag="process-links-category"};
        var linked=new CheckBox{Content="Только связанные",VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(16,0,0,0),Tag="process-links-selected"};
        var filters=new WrapPanel();
        var searchField=Ui.Field("Поиск процессов",query);searchField.Margin=new Thickness(0,0,14,10);filters.Children.Add(searchField);
        var categoryField=Ui.Field("Критичность",category);categoryField.Margin=new Thickness(0,0,0,10);filters.Children.Add(categoryField);filters.Children.Add(linked);
        var grid=Ui.GridView();grid.Height=280;grid.RowHeight=44;grid.EnableRowVirtualization=true;grid.EnableColumnVirtualization=true;
        grid.SelectionMode=DataGridSelectionMode.Single;grid.Tag="process-links-grid";
        ScrollViewer.SetCanContentScroll(grid,true);ScrollViewer.SetVerticalScrollBarVisibility(grid,ScrollBarVisibility.Auto);
        VirtualizingPanel.SetVirtualizationMode(grid,VirtualizationMode.Recycling);
        var checkbox=new FrameworkElementFactory(typeof(CheckBox));
        checkbox.SetBinding(ToggleButton.IsCheckedProperty,new Binding(nameof(ProcessRow.Selected)){Mode=BindingMode.TwoWay,UpdateSourceTrigger=UpdateSourceTrigger.PropertyChanged});
        checkbox.SetBinding(AutomationProperties.NameProperty,new Binding(nameof(ProcessRow.Name)));
        checkbox.SetValue(IsEnabledProperty,!readOnly);checkbox.SetValue(HorizontalAlignmentProperty,HorizontalAlignment.Center);checkbox.SetValue(VerticalAlignmentProperty,VerticalAlignment.Center);
        grid.Columns.Add(new DataGridTemplateColumn{Header="СВЯЗЬ",Width=65,MinWidth=65,CellTemplate=new DataTemplate{VisualTree=checkbox},CanUserSort=false});
        grid.Columns.Add(Ui.Column("ПРОЦЕСС","Name",-3));grid.Columns[1].MinWidth=270;grid.Columns.Add(Ui.Column("КРИТИЧНОСТЬ","Category",150));
        grid.Columns.Add(Ui.Column("ОТВЕТСТВЕННЫЙ","Owner",180));grid.Columns.Add(Ui.Column("СТАТУС","Status",130));grid.ItemsSource=view;
        var empty=Ui.Text("",13,"#748E95");empty.HorizontalAlignment=HorizontalAlignment.Center;empty.VerticalAlignment=VerticalAlignment.Center;empty.Margin=new Thickness(24);empty.IsHitTestVisible=false;
        var table=new Grid();table.Children.Add(grid);table.Children.Add(empty);
        var count=Ui.Text("",12,"#748E95");count.Tag="process-links-count";count.Margin=new Thickness(0,8,0,8);
        bool bulkChange=false;Action<bool> selectFound=_=>{};
        var add=Ui.Button("Связать найденные",()=>selectFound(true));var remove=Ui.Button("Отвязать найденные",()=>selectFound(false));
        var actions=new WrapPanel();add.Margin=new Thickness(0,0,10,8);remove.Margin=new Thickness(0,0,16,8);actions.Children.Add(add);actions.Children.Add(remove);actions.Children.Add(count);
        if(readOnly)add.Visibility=remove.Visibility=Visibility.Collapsed;
        Content=Ui.Stack(filters,actions,Ui.Gap(8),table);

        bool Matches(object item){
            var row=(ProcessRow)item;
            return (category.SelectedIndex==0||row.Category==category.SelectedItem?.ToString())
                &&(linked.IsChecked!=true||row.Selected)
                &&query.Text.Split(' ',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries).All(term=>row.Search.Contains(term,StringComparison.CurrentCultureIgnoreCase));
        }
        void Counts(){
            int found=view.Count,chosen=rows.Count(r=>r.Selected),critical=rows.Count(r=>r.Selected&&r.Category=="Критический"&&r.Status!="Архив");
            count.Text=$"Найдено: {found} из {rows.Count} · Связано: {chosen} · Действующих критических: {critical}";
            empty.Text=rows.Count==0?"В этой организации пока нет процессов. Добавьте их в разделе «Критические процессы».":"Ничего не найдено. Измените поиск или фильтры.";
            empty.Visibility=found==0?Visibility.Visible:Visibility.Collapsed;
            add.IsEnabled=remove.IsEnabled=!readOnly&&found>0;
        }
        void Filter(){view.Refresh();Counts();}
        selectFound=value=>{
            bulkChange=true;
            try{foreach(var row in view.Cast<ProcessRow>().ToList())row.Selected=value;}
            finally{bulkChange=false;}
            Filter();
        };
        view.Filter=Matches;
        query.TextChanged+=(_,_)=>Filter();category.SelectionChanged+=(_,_)=>Filter();linked.Checked+=(_,_)=>Filter();linked.Unchecked+=(_,_)=>Filter();
        foreach(var row in rows)row.PropertyChanged+=(_,_)=>{if(bulkChange)return;if(linked.IsChecked==true)view.Refresh();Counts();};
        Counts();
    }

    sealed class ProcessRow(Record record,bool selected) : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;
        public bool Selected {get=>selected;set{if(selected==value)return;selected=value;PropertyChanged?.Invoke(this,new(nameof(Selected)));}}
        public string Id=>record.Id;
        public string Name=>record.Name;
        public string Category=>record.Category;
        public string Owner=>record.Owner;
        public string Status=>record.Status;
        public string Search=>record.Name+" "+record.Owner+" "+record.Description+" "+record.Category+" "+record.Status;
    }
}
