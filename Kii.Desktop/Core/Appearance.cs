namespace Kii.Core;

public static class Appearance
{
    public const string Light="Light";
    public const string Dark="Dark";
    public static string Read(Store store)=>store.Setting("appearanceTheme")==Dark?Dark:Light;
    public static void Save(Store store,string theme)
    {
        if(theme is not Light and not Dark)throw new InvalidOperationException("Выберите светлую или тёмную тему.");
        store.SetSetting("appearanceTheme",theme);
    }
}
