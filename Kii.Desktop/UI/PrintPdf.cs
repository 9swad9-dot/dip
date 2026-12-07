using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Kii.Core;

namespace Kii.UI;

// Print PDF deliberately fixes the approved page appearance at 300 dpi.
// DOCX remains the editable and searchable document representation.
public static class PrintPdf
{
    public static void Write(string path,ReportData report)
    {
        var paginator=ReportPresentation.Pages(ReportPresentation.Flow(report));paginator.ComputePageCount();
        if(paginator.PageCount<1||paginator.PageCount>1000)throw new InvalidOperationException("Недопустимое количество печатных страниц");
        using var output=new MemoryStream();var offsets=new List<long>{0};
        void Text(string text){var b=Encoding.ASCII.GetBytes(text);output.Write(b);}
        void Object(int id,Action contents){while(offsets.Count<=id)offsets.Add(0);offsets[id]=output.Position;Text(id+" 0 obj\n");contents();Text("\nendobj\n");}
        void StreamObject(int id,string dict,byte[] bytes)=>Object(id,()=>{Text("<< "+dict+" /Length "+bytes.Length+" >>\nstream\n");output.Write(bytes);Text("\nendstream");});
        string N(double n)=>n.ToString("0.####",CultureInfo.InvariantCulture);
        Text("%PDF-1.4\n%KII Print PDF\n");
        Object(1,()=>Text("<< /Type /Catalog /Pages 2 0 R >>"));
        Object(2,()=>Text("<< /Type /Pages /Count "+paginator.PageCount+" /Kids ["+string.Join(" ",Enumerable.Range(0,paginator.PageCount).Select(i=>(3+i*3)+" 0 R"))+"] >>"));
        for(int i=0;i<paginator.PageCount;i++){
            var page=paginator.GetPage(i);var width=(int)Math.Ceiling(page.Size.Width*300/96);var height=(int)Math.Ceiling(page.Size.Height*300/96);
            var drawing=new DrawingVisual();using(var dc=drawing.RenderOpen()){dc.DrawRectangle(Brushes.White,null,new Rect(page.Size));dc.DrawRectangle(new VisualBrush(page.Visual){Stretch=Stretch.Fill},null,new Rect(page.Size));}
            var bitmap=new RenderTargetBitmap(width,height,300,300,PixelFormats.Pbgra32);bitmap.Render(drawing);var gray=new FormatConvertedBitmap(bitmap,PixelFormats.Gray8,null,0);var pixels=new byte[width*height];gray.CopyPixels(pixels,width,0);using var image=new MemoryStream();using(var zip=new ZLibStream(image,CompressionLevel.Optimal,true))zip.Write(pixels);
            int id=3+i*3;var w=N(page.Size.Width*72/96);var h=N(page.Size.Height*72/96);
            Object(id,()=>Text("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 "+w+" "+h+"] /Resources << /XObject << /PageImage "+(id+1)+" 0 R >> >> /Contents "+(id+2)+" 0 R >>"));
            StreamObject(id+1,"/Type /XObject /Subtype /Image /Width "+width+" /Height "+height+" /ColorSpace /DeviceGray /BitsPerComponent 8 /Filter /FlateDecode",image.ToArray());
            StreamObject(id+2,"",Encoding.ASCII.GetBytes("q\n"+w+" 0 0 "+h+" 0 0 cm\n/PageImage Do\nQ\n"));
        }
        var xref=output.Position;Text("xref\n0 "+offsets.Count+"\n0000000000 65535 f \n");foreach(var offset in offsets.Skip(1))Text(offset.ToString("D10",CultureInfo.InvariantCulture)+" 00000 n \n");Text("trailer\n<< /Size "+offsets.Count+" /Root 1 0 R >>\nstartxref\n"+xref+"\n%%EOF\n");Transfer.AtomicWrite(path,output.ToArray());
    }
}
