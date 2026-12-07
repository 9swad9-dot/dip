using System.Windows;
using System.Windows.Media;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using Kii.Core;

namespace Kii.UI;

public static class ThemeManager
{
    static ThemeManager(){EventManager.RegisterClassHandler(typeof(Window),FrameworkElement.LoadedEvent,new RoutedEventHandler((sender,_)=>{if(sender is Window window)UpdateTitleBar(window);}));}
    public static string Current {get;private set;}=Appearance.Light;
    static ResourceDictionary Palette=>Application.Current.Resources.MergedDictionaries.First(d=>d.Source?.OriginalString.Contains("Palette.Light.xaml")==true);
    static readonly Dictionary<string,SolidColorBrush> extra=new(StringComparer.OrdinalIgnoreCase);
    static string Key(Color color)=>"Palette_"+color.ToString()[3..];
    public static void Bind(FrameworkElement target,DependencyProperty property,string value)
    {
        var color=(Color)ColorConverter.ConvertFromString(value);
        if(color.A==0)target.SetValue(property,Brushes.Transparent);
        else target.SetResourceReference(property,Key(color));
    }
    public static Brush Brush(string value)
    {
        var color=(Color)ColorConverter.ConvertFromString(value);
        if(color.A==0)return Brushes.Transparent;
        if(Application.Current?.TryFindResource(Key(color)) is SolidColorBrush resource)return resource;
        if(!extra.TryGetValue(value,out var brush))extra[value]=brush=new SolidColorBrush(color);
        return brush;
    }
    public static void Apply(string theme)
    {
        if(theme is not Appearance.Light and not Appearance.Dark)throw new InvalidOperationException("Неизвестная тема оформления.");
        var target=new ResourceDictionary{Source=new Uri("/KII;component/Themes/Palette."+theme+".xaml",UriKind.Relative)};
        var palette=Palette;
        foreach(var key in target.Keys.Cast<object>().ToList()){
            if(target[key] is not SolidColorBrush next)continue;
            // Preserve brushes held by generated cards, icons and charts as well as XAML bindings.
            if(palette[key] is SolidColorBrush current&&!current.IsFrozen)current.Color=next.Color;
            else palette[key]=new SolidColorBrush(next.Color);
        }
        Current=theme;
        foreach(Window window in Application.Current.Windows)UpdateTitleBar(window);
    }
    static void UpdateTitleBar(Window window)
    {
        var handle=new WindowInteropHelper(window).Handle;if(handle==IntPtr.Zero)return;
        int dark=Current==Appearance.Dark?1:0;DwmSetWindowAttribute(handle,20,ref dark,sizeof(int));
        int ColorRef(string color){var c=((SolidColorBrush)Brush(color)).Color;return c.R|(c.G<<8)|(c.B<<16);}
        int caption=dark==1?ColorRef("White"):-1,text=dark==1?ColorRef("#213C43"):-1,border=dark==1?ColorRef("#E3EAEC"):-1;
        DwmSetWindowAttribute(handle,35,ref caption,sizeof(int));DwmSetWindowAttribute(handle,36,ref text,sizeof(int));DwmSetWindowAttribute(handle,34,ref border,sizeof(int));
    }
    [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr hwnd,int attribute,ref int value,int size);
}
