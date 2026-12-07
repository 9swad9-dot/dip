using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using Kii.Core;

namespace Kii;
public partial class App : Application
{
    private Mutex? mutex;
    public static Store Store { get; private set; } = null!;
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if(e.Args.Length==3&&e.Args[0]=="--render-document"){
            try{Kii.UI.ReportPresentation.Render(e.Args[1],e.Args[2]);Shutdown(0);}catch(Exception ex){Directory.CreateDirectory(e.Args[2]);File.WriteAllText(Path.Combine(e.Args[2],"error.txt"),ex.ToString());Shutdown(1);}return;
        }
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.GetCultureInfo("ru-RU");
        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo("ru-RU");
        var workspaceIndex = Array.IndexOf(e.Args, "--workspace");
        var defaultRoot = File.Exists(Path.Combine(AppContext.BaseDirectory,"portable.mode")) ? Path.Combine(AppContext.BaseDirectory,"data") : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KiiContour");
        var root = workspaceIndex >= 0 && workspaceIndex + 1 < e.Args.Length ? e.Args[workspaceIndex + 1] : Environment.GetEnvironmentVariable("KII_DATA_DIR") ?? defaultRoot;
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Path.GetFullPath(root).ToLowerInvariant())))[..20];
        mutex = new Mutex(true, "Local\\KiiContour-" + hash, out bool created);
        if (!created) { MessageBox.Show("Это рабочее пространство уже открыто в другом окне приложения.", "КИИ"); Shutdown(); return; }
        try {
            Store = new Store(root);
            using(Store.SystemWork()){
                ReferenceCatalogs.Ensure(Store);Organizations.Ensure(Store);
                if(Store.Setting("initialized")!="yes") { Store.SetSetting("initialized","yes");Store.SetSetting("demo","no"); }
            }
            ShutdownMode=ShutdownMode.OnExplicitShutdown;
            if(Store.AccountsEnabled&&new Kii.UI.LoginWindow(Store).ShowDialog()!=true){Shutdown();return;}
            Kii.UI.ThemeManager.Apply(Appearance.Read(Store));
            DispatcherUnhandledException += (_, args) => { MessageBox.Show(args.Exception.Message, "Не удалось выполнить действие", MessageBoxButton.OK, MessageBoxImage.Warning); args.Handled = true; };
            MainWindow = new MainWindow(Store);ShutdownMode=ShutdownMode.OnMainWindowClose; MainWindow.Show();
        } catch (Exception ex) { MessageBox.Show("Не удалось открыть рабочее пространство.\n\n" + ex.Message, "КИИ", MessageBoxButton.OK, MessageBoxImage.Error); Shutdown(1); }
    }
    protected override void OnExit(ExitEventArgs e) { try{Store?.SignOut();}catch(IOException){}mutex?.Dispose(); base.OnExit(e); }
}
