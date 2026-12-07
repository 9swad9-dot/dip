using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Kii.Core;

namespace Kii.UI;

public sealed class NormativeDocumentReader : UserControl
{
    public RichTextBox TextView {get;}
    public int PageNumber {get;private set;}=1;
    public NormativeDocumentReader(NormativeDocument document)
    {
        HorizontalContentAlignment=HorizontalAlignment.Stretch;VerticalContentAlignment=VerticalAlignment.Stretch;
        var root=new DockPanel();Content=root;
        var flow=new FlowDocument{FontFamily=new FontFamily("Segoe UI"),FontSize=18,PagePadding=new Thickness(26),ColumnWidth=1200};
        flow.SetResourceReference(FlowDocument.ForegroundProperty,"Palette_213C43");flow.Background=Brushes.Transparent;
        TextView=new RichTextBox{Document=flow,IsReadOnly=true,IsReadOnlyCaretVisible=false,IsInactiveSelectionHighlightEnabled=true,BorderThickness=new Thickness(0),MaxWidth=960,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,FontWeight=FontWeights.Normal,Tag="normative-reader"};
        ThemeManager.Bind(TextView,System.Windows.Controls.Control.BackgroundProperty,"White");
        var segments=new List<(Run Run,int Start,int Length)>();var plain=new StringBuilder();
        void Paragraphs(string text){
            foreach(var line in text.Replace("\r","").Split('\n')){
                if(string.IsNullOrWhiteSpace(line))continue;
                var run=new Run(line);segments.Add((run,plain.Length,line.Length));plain.Append(line).Append('\n');
                bool heading=Regex.IsMatch(line,@"^(Статья \d|Глава |Раздел |[IVX]+\.|ПРИКАЗ$|ПОСТАНОВЛЕНИЕ$|Приложение)");
                flow.Blocks.Add(new Paragraph(run){Margin=new Thickness(0,heading?16:0,0,10),LineHeight=28,FontWeight=heading?FontWeights.SemiBold:FontWeights.Normal,TextAlignment=TextAlignment.Left});
            }
        }
        if(document.SectorId.Length>0){
            var act=SectorCategorization.Pack.Acts.Single(a=>a.Id==document.SectorId);
            if(act.Content.Count==0)Paragraphs(act.Text);
            foreach(var block in act.Content){
                Paragraphs(block.Text);
                if(block.ImageBase64.Length>0){
                    using var stream=new MemoryStream(Convert.FromBase64String(block.ImageBase64));var bitmap=new BitmapImage();bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;bitmap.StreamSource=stream;bitmap.EndInit();bitmap.Freeze();
                    flow.Blocks.Add(new BlockUIContainer(new Border{Background=Brushes.White,Padding=new Thickness(12),Child=new Image{Source=bitmap,Stretch=Stretch.Uniform,MaxWidth=760,MaxHeight=280,HorizontalAlignment=HorizontalAlignment.Left}}){Margin=new Thickness(0,6,0,16)});
                }
            }
        }else Paragraphs(document.Text);
        var text=plain.ToString();
        var search=new TextBox{MinWidth=130,FontWeight=FontWeights.Normal,ToolTip="Найти в документе",Tag="normative-text-search"};var matchCount=Ui.Text("",11,"#748E95");
        var matches=new List<int>();int selected=-1;
        TextPointer Pointer(int index){var segment=segments.Last(s=>s.Start<=index);return segment.Run.ContentStart.GetPositionAtOffset(Math.Min(index-segment.Start,segment.Length))!;}
        void Find(int direction){
            if(matches.Count==0)return;selected=selected<0?(direction<0?matches.Count-1:0):(selected+direction+matches.Count)%matches.Count;
            TextView.Selection.Select(Pointer(matches[selected]),Pointer(matches[selected]+search.Text.Length));TextView.Selection.Start.Paragraph?.BringIntoView();matchCount.Text=$"{selected+1} / {matches.Count}";
        }
        var before=Ui.Button("↑",()=>Find(-1),tooltip:"Предыдущее совпадение");var after=Ui.Button("↓",()=>Find(1),tooltip:"Следующее совпадение");
        before.IsEnabled=after.IsEnabled=false;
        search.TextChanged+=(_,_)=>{matches.Clear();selected=-1;if(search.Text.Length>0)for(int start=0;start<text.Length;){int index=text.IndexOf(search.Text,start,StringComparison.CurrentCultureIgnoreCase);if(index<0)break;matches.Add(index);start=index+search.Text.Length;}matchCount.Text=search.Text.Length>0?"Найдено: "+matches.Count:"";before.IsEnabled=after.IsEnabled=matches.Count>0;};
        search.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter){Find(1);e.Handled=true;}};
        var searchRow=new DockPanel{Margin=new Thickness(0,0,0,8)};var findActions=Ui.Row(before,after,matchCount);DockPanel.SetDock(findActions,Dock.Right);searchRow.Children.Add(findActions);searchRow.Children.Add(search);
        var size=new ComboBox{ItemsSource=new[]{14,16,18,20,24,28},SelectedItem=18,Width=65,Margin=new Thickness(8,0,16,0),Tag="normative-font-size"};
        size.SelectionChanged+=(_,_)=>{if(size.SelectedItem is int value){flow.FontSize=value;foreach(var paragraph in flow.Blocks.OfType<Paragraph>())paragraph.LineHeight=value*1.55;}};
        var options=new WrapPanel{Margin=new Thickness(0,0,0,10)};var sizeLabel=Ui.Text("Размер текста",12,"#748E95");options.Children.Add(sizeLabel);options.Children.Add(size);
        var searchArea=Ui.Field("Найти в документе",searchRow);searchArea.Margin=new Thickness(0,0,0,8);
        var toolbar=Ui.Stack(searchArea,options);DockPanel.SetDock(toolbar,Dock.Top);root.Children.Add(toolbar);
        var canvas=new Grid();canvas.Children.Add(TextView);root.Children.Add(canvas);
        if(document.Pages.Count>0){
            var image=new Image{Stretch=Stretch.Uniform,HorizontalAlignment=HorizontalAlignment.Center};
            var scroll=new ScrollViewer{Content=image,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,Padding=new Thickness(12),Tag="normative-page-view"};
            ThemeManager.Bind(scroll,System.Windows.Controls.Control.BackgroundProperty,"#EEF1F2");canvas.Children.Add(scroll);
            var pageInput=new TextBox{Text="1",Width=45,Tag="normative-page-number"};var total=Ui.Text(" / "+document.Pages.Count,12);total.Margin=new Thickness(6,0,10,0);
            var zoom=new ComboBox{ItemsSource=new[]{"По ширине","125%","150%","200%"},SelectedIndex=0,Width=110,Tag="normative-page-zoom"};
            void Scale(){double factor=zoom.SelectedIndex switch{1=>1.25,2=>1.5,3=>2,_=>1};var page=document.Pages[PageNumber-1];image.Width=Math.Max(200,scroll.ViewportWidth-28)*factor;image.Height=image.Width*page.Height/page.Width;}
            void Page(int number){
                if(number<1||number>document.Pages.Count){pageInput.Text=PageNumber.ToString();return;}PageNumber=number;
                var page=document.Pages[number-1];var path=NormativeLibrary.VerifiedSnapshot(new(){RelativePath=page.RelativePath,Sha256=page.Sha256});
                var bitmap=new BitmapImage();bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;bitmap.UriSource=new Uri(path);bitmap.EndInit();bitmap.Freeze();image.Source=bitmap;pageInput.Text=number.ToString();Scale();scroll.ScrollToTop();
            }
            var pages=Ui.Row(Ui.Button("←",()=>Page(PageNumber-1),tooltip:"Предыдущая страница"),pageInput,total,Ui.Button("→",()=>Page(PageNumber+1),tooltip:"Следующая страница"),zoom);
            var mode=new ComboBox{ItemsSource=document.OriginalOnly?new[]{"Страницы оригинала"}:new[]{"Текст","Страницы оригинала"},SelectedIndex=0,Width=170,Margin=new Thickness(0,0,12,8),Tag="normative-reading-mode"};options.Children.Add(mode);options.Children.Add(pages);
            void Mode(){bool original=document.OriginalOnly||mode.SelectedIndex==1;TextView.Visibility=original?Visibility.Collapsed:Visibility.Visible;scroll.Visibility=pages.Visibility=original?Visibility.Visible:Visibility.Collapsed;searchArea.Visibility=size.Visibility=sizeLabel.Visibility=original?Visibility.Collapsed:Visibility.Visible;Page(PageNumber);}
            mode.SelectionChanged+=(_,_)=>Mode();zoom.SelectionChanged+=(_,_)=>Scale();scroll.SizeChanged+=(_,_)=>Scale();pageInput.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter){Page(int.TryParse(pageInput.Text,out var n)?n:PageNumber);e.Handled=true;}};Mode();
        }
    }
}
