using System.Windows;
using System.Windows.Controls;
using Kii.Core;
using Kii.UI;

namespace Kii;
public partial class MainWindow
{
    void SwitchUser()
    {
        saveRegistryView?.Invoke();saveRegistryView=null;store.SignOut();Hide();var login=new LoginWindow(store);if(login.ShowDialog()!=true){Close();return;}ThemeManager.Apply(Appearance.Read(store));Show();Navigate("dashboard");
    }
    UIElement AccountsPanel()
    {
        var grid=Ui.GridView();grid.Height=230;grid.Columns.Add(Ui.Column("ЛОГИН","Login",140));grid.Columns.Add(Ui.Column("СОТРУДНИК","Name",-2));grid.Columns.Add(Ui.Column("РОЛЬ","Role",170));grid.Columns.Add(Ui.Column("АКТИВНА","Active",95));grid.ItemsSource=store.Users();
        void Edit(){if(grid.SelectedItem is not LocalUser u)throw new InvalidOperationException("Выберите сотрудника");if(new UserWindow(store,u){Owner=this}.ShowDialog()==true)Navigate("settings");}
        var actions=Ui.Row(Ui.Button("Добавить сотрудника",()=>{if(new UserWindow(store){Owner=this}.ShowDialog()==true)Navigate("settings");},true),Ui.Button("Изменить доступ / пароль",()=>Ui.Safe(Edit)));actions.Margin=new Thickness(0,12,0,0);
        return Ui.Card(Ui.Section("Учётные записи сотрудников",grid,actions,Ui.Gap(12),Ui.Text("Права действуют внутри приложения. База и резервные копии содержат данные всех организаций: храните папку пространства в защищённом расположении Windows.",12,"#748E95")));
    }
}
