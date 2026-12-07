using System.Windows;
using System.Windows.Controls;

namespace Kii.UI;

public sealed record DetailField(string Key,string Label,string Value,bool Multiline=false,string[]? Options=null,bool ReadOnly=false);
public sealed class DetailWindow : Window
{
    public Dictionary<string,string> Values { get; } = new();
    public DetailWindow(string title,params DetailField[] fields):this(false,title,fields){}
    public DetailWindow(bool readOnly,string title,params DetailField[] fields)
    {
        Title=title;MinWidth=650;MinHeight=420;Ui.Fit(this,850,Math.Min(780,235+fields.Sum(f=>f.Multiline?155:83)));WindowStartupLocation=WindowStartupLocation.CenterOwner;
        var root=new DockPanel{Margin=new Thickness(24)};
        var heading=Ui.Text(title,22,bold:true);heading.Margin=new Thickness(0,0,0,20);DockPanel.SetDock(heading,Dock.Top);root.Children.Add(heading);
        var readers=new List<Action>();var form=new StackPanel();
        foreach(var f in fields){FrameworkElement control;
            if(f.Options!=null){var c=new ComboBox{ItemsSource=f.Options,SelectedItem=f.Value,IsEnabled=!readOnly&&!f.ReadOnly};control=c;readers.Add(()=>Values[f.Key]=c.SelectedItem?.ToString()??"");}
            else {var c=new TextBox{Text=f.Value,TextWrapping=TextWrapping.Wrap,IsReadOnly=readOnly||f.ReadOnly};if(f.Multiline){c.AcceptsReturn=true;c.Height=100;c.VerticalContentAlignment=VerticalAlignment.Top;c.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;}control=c;readers.Add(()=>Values[f.Key]=c.Text.Trim());}
            form.Children.Add(Ui.Field(f.Label,control));
        }
        UnsavedChanges? guard=null;void Apply(){foreach(var read in readers)read();guard?.Accept();DialogResult=true;}
        var cancel=Ui.Button(readOnly?"Закрыть":"Отмена",()=>Close());var save=Ui.Button("Применить к карточке",Apply,true);save.Visibility=readOnly?Visibility.Collapsed:Visibility.Visible;save.Margin=new Thickness(10,0,0,0);
        var actions=Ui.Row(cancel,save);actions.HorizontalAlignment=HorizontalAlignment.Right;actions.Margin=new Thickness(0,18,0,0);DockPanel.SetDock(actions,Dock.Bottom);root.Children.Add(actions);root.Children.Add(Ui.Scroll(form));Content=root;
        guard=new UnsavedChanges(this,()=>UnsavedChanges.FormSnapshot(form),Apply);
    }
}
