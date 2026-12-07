using System.Diagnostics;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Kii.Core;

namespace Kii.UI;

public sealed class ReferenceSourcesWindow:Window
{
    public ReferenceSourcesWindow()
    {
        Title="Источники нормативного пакета";MinWidth=900;MinHeight=600;Ui.Fit(this,1240,820);WindowStartupLocation=WindowStartupLocation.CenterOwner;
        var pack=ReferenceCatalogs.Pack;var root=new DockPanel{Margin=new Thickness(22)};
        var header=Ui.Stack(Ui.Text("Нормативный пакет "+pack.Version,23,bold:true),Ui.Gap(10),Ui.Text("УБИ и новый БДУ2: прямые официальные выгрузки ФСТЭК; последствия — открытый API и 52 полные карточки. Тексты НПА: публикации правовых издателей. В исходных данных есть 4 пустые ссылки и 2 несовпадения обратных связей; они отмечены в отчёте сверки.",12,"#967748"),Ui.Gap(10),Ui.Text("Сохранены адрес, редакция, время получения и SHA-256 исходного файла для каждой записи. Это снимок данных, а не утверждение о непрерывной актуальности.",12,"#778E93"),Ui.Gap(17));DockPanel.SetDock(header,Dock.Top);root.Children.Add(header);
        var detail=new TextBox{IsReadOnly=true,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,Height=170,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};DockPanel.SetDock(detail,Dock.Bottom);root.Children.Add(detail);
        var grid=Ui.GridView();grid.Columns.Add(Ui.Column("ИДЕНТИФИКАТОР","Id",210));grid.Columns.Add(Ui.Column("ПРОИСХОЖДЕНИЕ","NatureText",175));grid.Columns.Add(Ui.Column("РЕДАКЦИЯ","Edition",240));grid.Columns.Add(Ui.Column("ПОЛУЧЕНО (UTC)","RetrievedAt",200));grid.Columns.Add(Ui.Column("SHA-256","Sha256",-2));grid.ItemsSource=pack.Sources;
        grid.SelectionChanged+=(_,_)=>{if(grid.SelectedItem is ReferenceSource s)detail.Text=JsonSerializer.Serialize(s,new JsonSerializerOptions{WriteIndented=true,Encoder=System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping});};
        var search=new TextBox{Width=320,ToolTip="Поиск источника"};search.TextChanged+=(_,_)=>grid.ItemsSource=pack.Sources.Where(s=>(s.Id+" "+s.Nature+" "+s.DownloadUrl).Contains(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)).ToList();
        void Open(bool original){if(grid.SelectedItem is not ReferenceSource s)throw new InvalidOperationException("Выберите источник.");OpenUrl(original||s.Method=="POST"?s.OriginalUrl:s.DownloadUrl);}
        var tools=Ui.Row(search,Ui.Button("Оригинал ↗",()=>Open(true)),Ui.Button("Источник снимка ↗",()=>Open(false)));tools.Margin=new Thickness(0,0,0,15);DockPanel.SetDock(tools,Dock.Top);root.Children.Add(tools);root.Children.Add(Ui.Card(grid,0));Content=root;
    }
    public static void OpenUrl(string url){if(!Uri.TryCreate(url,UriKind.Absolute,out var uri)||uri.Scheme!="https")throw new InvalidOperationException("Допускаются только HTTPS-ссылки источника.");Process.Start(new ProcessStartInfo(uri.AbsoluteUri){UseShellExecute=true});}
}
