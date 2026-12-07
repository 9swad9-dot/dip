using System.Windows;
using System.Windows.Controls;
using System.Text.Json;

namespace Kii.UI;

public sealed class UnsavedChanges
{
    readonly Window owner;
    readonly Func<string> capture;
    readonly Action save;
    string baseline;
    bool accepted;
    public UnsavedChanges(Window owner,Func<string> capture,Action save)
    {
        this.owner=owner;this.capture=capture;this.save=save;baseline=capture();
        owner.Closing+=(_,e)=>{
            if(accepted)return;
            bool changed;try{changed=capture()!=baseline;}catch{changed=true;}
            if(!changed)return;
            var answer=MessageBox.Show(owner,"В карточке есть несохранённые изменения.\n\nДа — сохранить изменения.\nНет — закрыть без сохранения.\nОтмена — продолжить редактирование.","Сохранить изменения?",MessageBoxButton.YesNoCancel,MessageBoxImage.Question);
            if(answer==MessageBoxResult.Cancel){e.Cancel=true;return;}
            if(answer==MessageBoxResult.Yes){e.Cancel=true;owner.Dispatcher.BeginInvoke(new Action(()=>{try{accepted=true;save();if(owner.IsVisible)owner.Close();}catch(Exception ex){accepted=false;MessageBox.Show(owner,ex.Message,"Не удалось сохранить",MessageBoxButton.OK,MessageBoxImage.Warning);}}));}
        };
    }
    public void Saved()=>baseline=capture();
    public void Accept()=>accepted=true;
    public static string FormSnapshot(DependencyObject root)
    {
        var values=new List<string>();
        void Visit(DependencyObject node){
            if(node is TextBox {IsReadOnly:false} t)values.Add("text:"+t.Text);
            else if(node is PasswordBox p)values.Add("password:"+p.Password);
            else if(node is ComboBox c){values.Add("choice:"+(c.IsEditable?c.Text:c.SelectedIndex.ToString()));return;}
            else if(node is DatePicker d){values.Add("date:"+d.Text);return;}
            else if(node is CheckBox b)values.Add("check:"+b.IsChecked);
            foreach(var child in LogicalTreeHelper.GetChildren(node).OfType<DependencyObject>())Visit(child);
        }
        Visit(root);return JsonSerializer.Serialize(values);
    }
}
