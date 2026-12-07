using System.Windows;
using System.Windows.Controls;
using Kii.Core;

namespace Kii.UI;

public sealed class LoginWindow:Window
{
    public LoginWindow(Store store)
    {
        Title="Вход в КИИ";Width=490;Height=360;ResizeMode=ResizeMode.NoResize;WindowStartupLocation=WindowStartupLocation.CenterScreen;
        var login=new TextBox();var password=new PasswordBox();var error=Ui.Text("",12,"#B7655F");
        var enter=Ui.Button("Войти",()=>{try{store.SignIn(login.Text,password.Password);password.Clear();DialogResult=true;}catch(Exception e){password.Clear();error.Text=e.Message;}},true);enter.IsDefault=true;
        Content=Ui.Card(Ui.Stack(Ui.Text("Вход в рабочее пространство",22,bold:true),Ui.Gap(16),Ui.Field("Логин",login),Ui.Field("Пароль",password),error,Ui.Gap(14),enter),26);
        Loaded+=(_,_)=>login.Focus();
    }
}

public sealed class UserWindow:Window
{
    public UserWindow(Store store,LocalUser? user=null)
    {
        Title=user==null?"Новый пользователь":"Учётная запись · "+user.Login;Width=700;Height=720;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        var login=new TextBox{Text=user?.Login??""};var name=new TextBox{Text=user?.Name??""};var password=new PasswordBox();var role=new ComboBox{ItemsSource=Roles.All,SelectedItem=user?.Role??Roles.Editor};var active=new CheckBox{Content="Учётная запись активна",IsChecked=user?.Active??true};
        var companies=Organizations.List(store).Select(o=>(o.Id,Box:new CheckBox{Content=o.Name,IsChecked=user?.Organizations.Contains(o.Id)??false,Margin=new Thickness(0,5,0,5)})).ToList();var choices=Ui.Stack();foreach(var c in companies)choices.Children.Add(c.Box);
        var guard=(UnsavedChanges?)null;void Save(){store.SaveUser(user?.Id,login.Text,name.Text,role.SelectedItem?.ToString()??"",companies.Where(c=>c.Box.IsChecked==true).Select(c=>c.Id).ToList(),password.Password,active.IsChecked==true);guard?.Accept();DialogResult=true;}
        var form=Ui.Stack(Ui.Field("Логин",login),Ui.Field("Имя сотрудника",name),Ui.Field("Роль",role),Ui.Text("Специалист изменяет рабочие данные. Согласующий рассматривает документы. Наблюдатель читает. Администратор управляет пользователями и пространством.",12),Ui.Gap(12),Ui.Field(user==null?"Пароль · минимум 12 символов":"Новый пароль · оставьте пустым, чтобы сохранить текущий",password),active,Ui.Gap(16),Ui.Text("Доступные организации (администратору доступны все)",14,bold:true),choices);
        var root=new DockPanel{Margin=new Thickness(24)};var buttons=Ui.Row(Ui.Button("Сохранить",()=>Ui.Safe(Save),true),Ui.Button("Отмена",()=>Close()));DockPanel.SetDock(buttons,Dock.Bottom);root.Children.Add(buttons);root.Children.Add(Ui.Scroll(form));Content=root;guard=new UnsavedChanges(this,()=>UnsavedChanges.FormSnapshot(form),Save);
    }
}

public sealed class AccountSetupWindow:Window
{
    public AccountSetupWindow(Store store)
    {
        Title="Настроить учётные записи";Width=610;Height=525;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        var login=new TextBox();var name=new TextBox{Text=store.Author};var password=new PasswordBox();var repeat=new PasswordBox();
        var s=Ui.Stack(Ui.Text("Первый администратор",22,bold:true),Ui.Gap(10),Ui.Text("После включения при запуске потребуется вход. Добавьте сотрудников и назначьте им организации в настройках. Храните пароль администратора отдельно от базы.",12),Ui.Gap(18),Ui.Field("Логин",login),Ui.Field("Имя сотрудника",name),Ui.Field("Пароль · минимум 12 символов",password),Ui.Field("Повторите пароль",repeat),Ui.Button("Включить учётные записи",()=>Ui.Safe(()=>{if(password.Password!=repeat.Password)throw new InvalidOperationException("Пароли не совпадают");store.EnableAccounts(login.Text,name.Text,password.Password);DialogResult=true;}),true));Content=Ui.Card(s,26);
    }
}

public sealed class PasswordChangeWindow:Window
{
    public PasswordChangeWindow(Store store)
    {
        Title="Изменить пароль";Width=490;Height=360;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        var old=new PasswordBox();var next=new PasswordBox();var repeat=new PasswordBox();
        Content=Ui.Card(Ui.Stack(Ui.Field("Текущий пароль",old),Ui.Field("Новый пароль · минимум 12 символов",next),Ui.Field("Повторите новый пароль",repeat),Ui.Button("Сохранить пароль",()=>Ui.Safe(()=>{if(next.Password!=repeat.Password)throw new InvalidOperationException("Пароли не совпадают");store.ChangePassword(old.Password,next.Password);DialogResult=true;}),true)),24);
    }
}
