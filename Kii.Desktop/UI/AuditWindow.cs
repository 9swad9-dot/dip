using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Kii.Core;

namespace Kii.UI;
public sealed class AuditWindow:Window
{
    public AuditWindow(Audit audit)
    {
        Title="Изменения · "+audit.Date;Ui.Fit(this,1100,790);WindowStartupLocation=WindowStartupLocation.CenterOwner;
        var grid=Ui.GridView();grid.RowHeight=double.NaN;grid.MinRowHeight=48;grid.Columns.Add(Ui.WrappedColumn("ПОЛЕ","Field",260));grid.Columns.Add(Ui.WrappedColumn("БЫЛО","Before",340));grid.Columns.Add(Ui.WrappedColumn("СТАЛО","After",340));grid.ItemsSource=AuditDetails.Changes(audit);
        string raw;try{raw=JsonSerializer.Serialize(JsonSerializer.Deserialize<JsonElement>(audit.Details),new JsonSerializerOptions{WriteIndented=true,Encoder=System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping});}catch{raw=audit.Details;}
        var tabs=new TabControl();tabs.Items.Add(new TabItem{Header="Изменённые поля",Content=grid});tabs.Items.Add(new TabItem{Header="Полный снимок",Content=new TextBox{Text=raw,IsReadOnly=true,AcceptsReturn=true,TextWrapping=TextWrapping.NoWrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto}});
        var root=new DockPanel{Margin=new Thickness(22)};var header=Ui.Stack(Ui.Text(audit.Action+" · "+audit.Name,21,bold:true),Ui.Gap(8),Ui.Text(audit.Date+" · "+audit.Author,12,"#748E95"),Ui.Gap(18));DockPanel.SetDock(header,Dock.Top);root.Children.Add(header);root.Children.Add(tabs);Content=root;
    }
}
