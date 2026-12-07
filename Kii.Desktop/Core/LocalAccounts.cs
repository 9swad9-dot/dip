using System.Security.Cryptography;
using System.Text.Json;

namespace Kii.Core;

public sealed record LocalUser(string Id,string Login,string Name,string Role,bool Active,List<string> Organizations);
public static class Roles
{
    public const string Admin="Администратор",Editor="Специалист",Reviewer="Согласующий",Viewer="Наблюдатель";
    public static readonly string[] All=[Admin,Editor,Reviewer,Viewer];
}
public sealed partial class Store
{
    public LocalUser? Session {get;private set;}
    int systemWork;
    internal IDisposable SystemWork(){systemWork++;return new OnDispose(()=>systemWork--);}
    sealed class OnDispose(Action action):IDisposable{public void Dispose()=>action();}
    bool? accountsEnabled;
    public bool AccountsEnabled {get{if(accountsEnabled.HasValue)return accountsEnabled.Value;using var db=Open();return (accountsEnabled=db.Query("SELECT value FROM settings WHERE key='accountsEnabled'").FirstOrDefault()?[0]=="yes").Value;}}
    public void ReloadAccounts(){Session=null;accountsEnabled=null;InitializeAccounts();}
    public bool IsAdministrator=>!AccountsEnabled||systemWork>0||Session?.Role==Roles.Admin;
    public bool CanEdit=>!AccountsEnabled||systemWork>0||Session?.Role is Roles.Admin or Roles.Editor;
    public bool CanReview=>!AccountsEnabled||systemWork>0||Session?.Role is Roles.Admin or Roles.Reviewer;
    public bool CanSee(Record r)
    {
        if(!AccountsEnabled||systemWork>0)return true;
        if(Session==null)return false;
        if(r.Module is not "organizations"&&!Organizations.IsBusiness(r))return true;
        return Session.Role==Roles.Admin||Session.Organizations.Contains(r.Module=="organizations"?r.Id:r.OrganizationId);
    }
    internal void RequireWrite(Record r)
    {
        if(!AccountsEnabled||systemWork>0)return;
        if(!CanSee(r))throw new InvalidOperationException("Запись недоступна этой учётной записи");
        if(r.Module=="documents"&&CanReview)return;
        if(!CanEdit)throw new InvalidOperationException("Для изменения рабочих данных нужна роль специалиста или администратора");
        if(r.Module=="organizations"&&Session?.Role!=Roles.Admin)throw new InvalidOperationException("Организации создаёт и изменяет администратор");
    }
    public void RequireAdministrator(){if(!IsAdministrator)throw new InvalidOperationException("Действие доступно администратору");}
    public void RequireSession(){if(AccountsEnabled&&systemWork==0&&Session==null)throw new InvalidOperationException("Войдите под своей учётной записью");}
    public void InitializeAccounts()
    {
        using var db=Open();db.Query("CREATE TABLE IF NOT EXISTS local_users(id TEXT PRIMARY KEY, login TEXT NOT NULL UNIQUE COLLATE NOCASE, name TEXT NOT NULL, role TEXT NOT NULL, active TEXT NOT NULL, organizations TEXT NOT NULL, salt TEXT NOT NULL, password_hash TEXT NOT NULL, failures TEXT NOT NULL, locked_until TEXT NOT NULL)");
    }
    public List<LocalUser> Users()
    {
        RequireAdministrator();using var db=Open();return db.Query("SELECT id,login,name,role,active,organizations FROM local_users ORDER BY login").Select(UserFrom).ToList();
    }
    static LocalUser UserFrom(string[] r)=>new(r[0],r[1],r[2],r[3],r[4]=="yes",JsonSerializer.Deserialize<List<string>>(r[5])??[]);
    static string PasswordHash(string password,string salt)=>Convert.ToBase64String(Rfc2898DeriveBytes.Pbkdf2(password,Convert.FromBase64String(salt),210000,HashAlgorithmName.SHA256,32));
    static void CheckPassword(string password){if(password.Length<12)throw new InvalidOperationException("Пароль должен содержать не менее 12 символов");}
    public void EnableAccounts(string login,string name,string password)
    {
        InitializeAccounts();if(AccountsEnabled)throw new InvalidOperationException("Учётные записи уже включены");
        if(Users().Count>0)throw new InvalidOperationException("В базе уже есть учётные записи");
        var user=SaveUser(null,login,name,Roles.Admin,[],password,true);
        using(var db=Open())db.Query("INSERT INTO settings(key,value) VALUES('accountsEnabled','yes') ON CONFLICT(key) DO UPDATE SET value='yes'");
        accountsEnabled=true;Session=user;
        using(var db=Open()){foreach(var pref in db.Query("SELECT key,value FROM settings").Where(r=>PersonalPreference(r[0])))db.Query("INSERT INTO settings(key,value) VALUES(?,?) ON CONFLICT(key) DO NOTHING",PreferenceKey(pref[0]),pref[1]);}
        Log("Включены учётные записи",user.Login);
    }
    public LocalUser SaveUser(string? id,string login,string name,string role,List<string> organizations,string password,bool active)
    {
        RequireAdministrator();InitializeAccounts();login=login.Trim();name=name.Trim();
        if(login.Length<3||login.Length>80||!login.All(c=>char.IsLetterOrDigit(c)||c is '.' or '_' or '-'))throw new InvalidOperationException("Логин: от 3 до 80 букв, цифр, точек, дефисов или подчёркиваний");
        if(name.Length==0||!Roles.All.Contains(role))throw new InvalidOperationException("Укажите имя и допустимую роль");
        foreach(var org in organizations)if(Find(org)?.Module!="organizations")throw new InvalidOperationException("Организация пользователя не найдена");
        if(role!=Roles.Admin&&organizations.Count==0)throw new InvalidOperationException("Выберите хотя бы одну организацию пользователя");
        using var db=Open();var old=id==null?null:db.Query("SELECT id,login,name,role,active,organizations,salt,password_hash FROM local_users WHERE id=?",id).FirstOrDefault();
        if(id!=null&&old==null)throw new InvalidOperationException("Учётная запись не найдена");
        if(old is { }&&old[3]==Roles.Admin&&old[4]=="yes"&&(!active||role!=Roles.Admin)&&db.Query("SELECT id FROM local_users WHERE role=? AND active='yes'",Roles.Admin).Count<=1)throw new InvalidOperationException("В базе должен остаться действующий администратор");
        if(Session!=null&&id==Session.Id&&(!active||role!=Session.Role))throw new InvalidOperationException("Собственную действующую роль меняет другой администратор");
        if(db.Query("SELECT id FROM local_users WHERE login=? COLLATE NOCASE",login).Any(r=>r[0]!=id))throw new InvalidOperationException("Этот логин уже используется");
        if(old==null||password.Length>0)CheckPassword(password);
        string salt=old!=null&&password.Length==0?old[6]:Convert.ToBase64String(RandomNumberGenerator.GetBytes(24));string hash=old!=null&&password.Length==0?old[7]:PasswordHash(password,salt);id??=Guid.NewGuid().ToString("N");
        db.Query("INSERT INTO local_users VALUES(?,?,?,?,?,?,?,?,?,?) ON CONFLICT(id) DO UPDATE SET login=excluded.login,name=excluded.name,role=excluded.role,active=excluded.active,organizations=excluded.organizations,salt=excluded.salt,password_hash=excluded.password_hash,failures='0',locked_until=''",id,login,name,role,active?"yes":"no",JsonSerializer.Serialize(organizations.Distinct()),salt,hash,"0","");
        var user=new LocalUser(id,login,name,role,active,organizations.Distinct().ToList());Log("Изменена учётная запись",login+" · "+role+" · "+(active?"активна":"отключена"));if(Session?.Id==id)Session=user;return user;
    }
    public LocalUser SignIn(string login,string password)
    {
        Session=null;
        InitializeAccounts();using var db=Open();var row=db.Query("SELECT id,login,name,role,active,organizations,salt,password_hash,failures,locked_until FROM local_users WHERE login=? COLLATE NOCASE",login.Trim()).FirstOrDefault();
        if(row==null){PasswordHash(password,Convert.ToBase64String(new byte[24]));throw new InvalidOperationException("Неверные учётные данные или учётная запись недоступна");}
        if(DateTimeOffset.TryParse(row[9],out var until)&&until>DateTimeOffset.UtcNow)throw new InvalidOperationException("Вход временно ограничен. Повторите попытку позднее");
        var actual=Convert.FromBase64String(PasswordHash(password,row[6]));var expected=Convert.FromBase64String(row[7]);
        if(row[4]!="yes"||!CryptographicOperations.FixedTimeEquals(actual,expected)){
            int failed=int.Parse(row[8])+1;db.Query("UPDATE local_users SET failures=?,locked_until=? WHERE id=?",failed.ToString(),failed>=5?DateTime.UtcNow.AddMinutes(15).ToString("O"):"",row[0]);throw new InvalidOperationException("Неверные учётные данные или учётная запись недоступна");
        }
        db.Query("UPDATE local_users SET failures='0',locked_until='' WHERE id=?",row[0]);Session=UserFrom(row);Log("Вход пользователя",Session.Login+" · "+Session.Role);return Session;
    }
    public void SignOut(){if(Session!=null)Log("Выход пользователя",Session.Login);Session=null;}
    public void ChangePassword(string current,string next){RequireSession();if(Session==null)throw new InvalidOperationException("Войдите под учётной записью");CheckPassword(next);var prior=Session;LocalUser user;try{user=SignIn(prior.Login,current);}catch{Session=prior;throw;}using var db=Open();var salt=Convert.ToBase64String(RandomNumberGenerator.GetBytes(24));db.Query("UPDATE local_users SET salt=?,password_hash=? WHERE id=?",salt,PasswordHash(next,salt),user.Id);Log("Изменён собственный пароль",user.Login);}
    string PreferenceKey(string key)=>Session==null?key:"user:"+Session.Id+":"+key;
    static bool PersonalPreference(string key)=>key is "activeOrganizationId" or "defaultOrganizationId" or "appearanceTheme"||key.StartsWith("view:");
}
