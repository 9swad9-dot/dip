using System.Collections.ObjectModel;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Kii.Core;
namespace Kii.UI;

public sealed partial class EditorWindow
{
    bool showAllAssetFields;
    UIElement AssetTypeField()=>Ui.Stack(Choice("Тип актива — выберите или введите свой",Modules.AssetTypes.Concat(store.All("assets").Where(a=>a.OrganizationId==record.OrganizationId&&a.Type.Length>0).Select(a=>a.Type)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),record.Type,v=>record.Type=v,true),Ui.Button("Обновить поля по типу",()=>{Pull();Build();}));
    UIElement AssetInput(AssetField field)
    {
        if(field.Date)return D(field.Label,field.Key);
        if(field.Options!=null)return Choice(field.Label,field.Options,record.Get(field.Key,field.Key=="form236Role"?AssetSchema.Roles[0]:""),v=>record.Fields[field.Key]=v,field.Key!="form236Role");
        return F(field.Label,field.Key,field.Multiline);
    }
    void AddAssetBasic(StackPanel left,StackPanel right)
    {
        foreach(var field in AssetSchema.Basic){
            if(field.Key=="vendor"&&record.Get("vendor").Length==0)continue;
            if(!showAllAssetFields&&!AssetSchema.RelevantBasic(record,field.Key)&&record.Get(field.Key).Length==0)continue;
            (Array.IndexOf(AssetSchema.Basic,field)<5?left:right).Children.Add(AssetInput(field));
        }
        right.Children.Add(Ui.Text("Заполните сведения, применимые к этому активу. Подробные параметры доступны в «Характеристиках», сроки и меры защиты — в «Эксплуатации и защите». Организационный актив можно учитывать без привязки к объекту КИИ.",11,"#72858B"));
    }
    UIElement AssetGroups(IEnumerable<AssetGroup> groups,bool firstExpanded=false)
    {
        var panel=Ui.Stack();var index=0;
        foreach(var group in groups){
            var relevant=!AssetSchema.Specifications.Contains(group)||AssetSchema.Relevant(record,Array.IndexOf(AssetSchema.Specifications,group));if(!showAllAssetFields&&!relevant&&!group.Fields.Any(f=>record.Get(f.Key).Length>0))continue;
            var left=Ui.Stack();var right=Ui.Stack();
            for(var i=0;i<group.Fields.Length;i++)(i%2==0?left:right).Children.Add(AssetInput(group.Fields[i]));
            var section=new Expander{Header=Ui.Text(group.Title,15,bold:true),Content=Ui.Columns(left,right),IsExpanded=(firstExpanded&&index==0)||group.Fields.Any(f=>record.Get(f.Key).Length>0),Margin=new Thickness(0,0,0,14),Padding=new Thickness(8)};
            panel.Children.Add(Ui.Card(section,16));index++;
        }
        return panel;
    }
    UIElement AssetSpecifications()
    {
        var all=new CheckBox{Content="Показать все группы параметров",IsChecked=showAllAssetFields,Margin=new Thickness(0,10,0,14)};all.Checked+=(_,_)=>{Pull();showAllAssetFields=true;Build();};all.Unchecked+=(_,_)=>{Pull();showAllAssetFields=false;Build();};
        return Ui.Scroll(Ui.Stack(Ui.Text("Параметры подобраны по типу актива. Ранее заполненные группы всегда видны; при смене типа сведения сохраняются.",12,"#72858B"),all,AssetGroups(AssetSchema.Specifications,true),Ui.Card(AssetCustomProperties())));
    }
    UIElement AssetOperations()=>Ui.Scroll(AssetGroups(AssetSchema.Operations,true));
    UIElement AssetCustomProperties()
    {
        var rows=new ObservableCollection<AssetProperty>(AssetSchema.Properties(record));
        var grid=EditGrid();grid.Height=280;grid.CanUserAddRows=false;grid.CanUserDeleteRows=false;grid.RowHeight=50;grid.ItemsSource=rows;
        grid.Columns.Add(Ui.Column("ХАРАКТЕРИСТИКА","Name",-2));grid.Columns.Add(Ui.Column("ЗНАЧЕНИЕ","Value",-3));grid.Columns.Add(Ui.Column("ЕДИНИЦА","Unit",110));grid.Columns.Add(Ui.Column("ПРИМЕЧАНИЕ","Note",-2));
        readers.Add(()=>record.Fields[AssetSchema.CustomKey]=JsonSerializer.Serialize(rows.Where(p=>new[]{p.Name,p.Value,p.Unit,p.Note}.Any(v=>!string.IsNullOrWhiteSpace(v))).Select(p=>new AssetProperty{Name=p.Name.Trim(),Value=p.Value.Trim(),Unit=p.Unit.Trim(),Note=p.Note.Trim()})));
        var add=Ui.Button("＋ Добавить характеристику",()=>{grid.CommitEdit(DataGridEditingUnit.Cell,true);grid.CommitEdit(DataGridEditingUnit.Row,true);var row=new AssetProperty();rows.Add(row);grid.SelectedItem=row;grid.ScrollIntoView(row);});
        var remove=Ui.Button("Убрать выбранную строку",()=>{if(grid.SelectedItem is not AssetProperty selected)throw new InvalidOperationException("Выберите характеристику.");grid.CancelEdit(DataGridEditingUnit.Cell);grid.CancelEdit(DataGridEditingUnit.Row);rows.Remove(selected);});remove.Margin=new Thickness(10,0,0,0);
        return Ui.Stack(Ui.Text("Дополнительные характеристики",16,bold:true),Ui.Gap(8),Ui.Text("Название, значение, единица измерения и примечание для любых специальных свойств актива.",12,"#72858B"),Ui.Gap(14),Ui.Row(add,remove),Ui.Gap(14),grid);
    }
}
