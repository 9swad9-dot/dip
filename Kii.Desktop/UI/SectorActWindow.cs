using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Kii.Core;

namespace Kii.UI;

public sealed class SectorActWindow:Window
{
    public SectorActWindow(SectorAct act)
    {
        Title=act.Citation+" · Отраслевые особенности";MinWidth=740;MinHeight=560;Ui.Fit(this,1040,850);WindowStartupLocation=WindowStartupLocation.CenterOwner;
        var root=new DockPanel{Margin=new Thickness(22)};
        var header=Ui.Stack(Ui.Text(act.Citation,21,bold:true),Ui.Gap(8),Ui.Text("Действует с "+act.EffectiveFrom+(act.Expires.Length>0?" до "+act.Expires:"")+" · Проверено "+SectorCategorization.Pack.CheckedOn,12,"#748E95"),Ui.Gap(8),Ui.Text(act.SourceUrl,11,"#748E95"),Ui.Gap(16));DockPanel.SetDock(header,Dock.Top);root.Children.Add(header);
        var close=Ui.Button("Закрыть",Close);DockPanel.SetDock(close,Dock.Bottom);root.Children.Add(close);
        var body=Ui.Stack();
        foreach(var b in act.Content){
            if(b.ImageBase64.Length>0){
                using var stream=new MemoryStream(Convert.FromBase64String(b.ImageBase64));var bitmap=new BitmapImage();bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;bitmap.StreamSource=stream;bitmap.EndInit();bitmap.Freeze();
                var img=new Image{Source=bitmap,Stretch=Stretch.Uniform,MaxHeight=220,HorizontalAlignment=HorizontalAlignment.Left,Width=Math.Min(760,bitmap.PixelWidth*1.35)};
                body.Children.Add(Ui.Text(b.Text,11,"#748E95"));body.Children.Add(new Border{Background=Brushes.White,Padding=new Thickness(14),Margin=new Thickness(0,6,0,14),Child=img});
            }else{body.Children.Add(Ui.Text(b.Text,14));body.Children.Add(Ui.Gap(9));}
        }
        if(act.Content.Count==0)body.Children.Add(Ui.Text(act.Text,14));
        root.Children.Add(Ui.Scroll(Ui.Card(body)));Content=root;
    }
}
