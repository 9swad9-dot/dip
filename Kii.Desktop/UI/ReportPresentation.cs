using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Kii.Core;
namespace Kii.UI;

public static class ReportPresentation
{
    public static FlowDocument Flow(ReportData data)
    {
        var doc=new FlowDocument{FontFamily=new FontFamily("Times New Roman"),FontSize=16,Foreground=Brushes.Black,PageWidth=data.Landscape?1122.52:793.70,PageHeight=data.Landscape?793.70:1122.52,PagePadding=new Thickness(75.6,75.6,37.8,75.6),ColumnWidth=1600,Background=Brushes.White};
        doc.Resources["DraftDocument"]=!data.ForSigning;
        Paragraph P(string text,double size=16,bool bold=false,TextAlignment alignment=TextAlignment.Justify,bool keep=false)=>new(new Run(text.Length==0?" ":text)){FontSize=size,FontWeight=bold?FontWeights.Bold:FontWeights.Normal,TextAlignment=alignment,KeepWithNext=keep,KeepTogether=keep,Margin=new Thickness(0,0,0,9),LineHeight=size*1.15};
        if(data.Restriction.Length>0)doc.Blocks.Add(P(data.Restriction,14,false,TextAlignment.Right));
        if(data.Form is not "236" and not "letter")doc.Blocks.Add(P(data.OrganizationName,16,false,TextAlignment.Center));
        if(!data.ForSigning)doc.Blocks.Add(P("ЧЕРНОВИК — не предназначен для подписания и направления",13.3,true,TextAlignment.Center));
        if(data.Form=="236"){
            doc.Blocks.Add(P("Утверждена\nприказом ФСТЭК России\nот 22 декабря 2017 г. №236\n(ред. от 11 июля 2025 г.)",14,false,TextAlignment.Right));
            doc.Blocks.Add(P("В Федеральную службу по техническому и экспортному контролю",16,false,TextAlignment.Right));
        }else if(data.Form!="letter")doc.Blocks.Add(P("УТВЕРЖДАЮ\n"+data.SignerPosition+"\n________________ / "+data.SignerName+"\n«___» ____________ 20___ г.",16,false,TextAlignment.Right));
        else doc.Blocks.Add(P(data.OrganizationName,16,false,TextAlignment.Center));
        doc.Blocks.Add(P(data.Title,18.67,true,TextAlignment.Center,true));
        if(data.Form!="236")doc.Blocks.Add(P("№ "+(data.Number.Length>0?data.Number:"________")+"    от "+(data.Date.Length>0?data.Date:"«___» ____________ 20___ г."),16,false,TextAlignment.Center));
        foreach(var paragraph in data.Introduction)doc.Blocks.Add(P(paragraph));
        foreach(var section in DocumentWriter.PrintedSections(data)){
            if(section.Heading.Length>0)doc.Blocks.Add(P(section.Heading,16,true,TextAlignment.Left,true));
            if(section.Rows.Count==0){doc.Blocks.Add(P("Сведения отсутствуют."));continue;}
            var table=new Table{CellSpacing=0,BorderBrush=Brushes.Black,BorderThickness=new Thickness(0.5),FontSize=14.67};foreach(var weight in DocumentWriter.Weights(section.Rows[0]).Take(section.Rows[0].Length))table.Columns.Add(new TableColumn{Width=new GridLength(weight,GridUnitType.Star)});
            var group=new TableRowGroup();table.RowGroups.Add(group);
            for(int i=0;i<section.Rows.Count;i++){
                var header=i==0&&DocumentWriter.Header(section.Rows[0]);var row=new TableRow();foreach(var value in section.Rows[i])row.Cells.Add(new TableCell(P(value,14.67,header,TextAlignment.Left)){Padding=new Thickness(6),BorderBrush=Brushes.Black,BorderThickness=new Thickness(0,0,0.5,0.5)});group.Rows.Add(row);
            }doc.Blocks.Add(table);doc.Blocks.Add(P("",5));
        }
        doc.Blocks.Add(P("Подписи",16,true,TextAlignment.Left,true));foreach(var signature in data.Signatures)doc.Blocks.Add(P(signature,16,false,TextAlignment.Left,true));doc.Blocks.Add(P(""));return doc;
    }
    public static DocumentPaginator Pages(FlowDocument document){var inner=((IDocumentPaginatorSource)document).DocumentPaginator;inner.PageSize=new Size(document.PageWidth,document.PageHeight);return new PageNumbers(inner,document.Resources["DraftDocument"] is true);}
    sealed class PageNumbers(DocumentPaginator inner,bool draft):DocumentPaginator
    {
        public override bool IsPageCountValid=>inner.IsPageCountValid;public override int PageCount=>inner.PageCount;public override Size PageSize{get=>inner.PageSize;set=>inner.PageSize=value;}public override IDocumentPaginatorSource Source=>inner.Source;
        public override void ComputePageCount()=>inner.ComputePageCount();
        public override DocumentPage GetPage(int pageNumber){var page=inner.GetPage(pageNumber);if(page==DocumentPage.Missing)return page;var visual=new DrawingVisual();using(var drawing=visual.RenderOpen()){drawing.DrawRectangle(new VisualBrush(page.Visual){Stretch=Stretch.Fill},null,new Rect(page.Size));var text=new FormattedText((draft?"ЧЕРНОВИК · ":"")+(pageNumber+1),CultureInfo.GetCultureInfo("ru-RU"),FlowDirection.LeftToRight,new Typeface("Times New Roman"),13.3,Brushes.Black,1);drawing.DrawText(text,new Point((page.Size.Width-text.Width)/2,page.Size.Height-40));}return new DocumentPage(visual,page.Size,page.BleedBox,page.ContentBox);}
    }
    public static void Render(string json,string output)
    {
        Directory.CreateDirectory(output);var data=JsonSerializer.Deserialize<ReportData>(File.ReadAllText(json),new JsonSerializerOptions{IncludeFields=true})??throw new InvalidOperationException("Не задан документ.");var paginator=Pages(Flow(data));paginator.ComputePageCount();
        for(int i=0;i<paginator.PageCount;i++){var page=paginator.GetPage(i);var bitmap=new RenderTargetBitmap((int)Math.Ceiling(page.Size.Width*1.5),(int)Math.Ceiling(page.Size.Height*1.5),144,144,PixelFormats.Pbgra32);bitmap.Render(page.Visual);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));using var stream=File.Create(Path.Combine(output,$"page-{i+1:D3}.png"));encoder.Save(stream);}
        File.WriteAllText(Path.Combine(output,"render.json"),JsonSerializer.Serialize(new{Pages=paginator.PageCount,Width=paginator.PageSize.Width,Height=paginator.PageSize.Height}));
        PrintPdf.Write(Path.Combine(output,"print.pdf"),data);
    }
}
