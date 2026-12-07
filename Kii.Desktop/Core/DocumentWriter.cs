using System.IO;
using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
namespace Kii.Core;

public static class DocumentWriter
{
    public static IEnumerable<(string Heading,List<string[]> Rows)> PrintedSections(ReportData data)=>data.Sections.Where(s=>s.Heading!="Реквизиты документа");
    public static bool Header(string[] row)=>row.Length>0&&new[]{"Организация","Наименование","Показатель","Код","Код и показатель","Код / мера","Задача","Компонент","Нормативный документ / пункт","Нормативный документ"}.Contains(row[0]);
    public static double[] Weights(string[] row)=>row.Length switch{3 when System.Text.RegularExpressions.Regex.IsMatch(row[0],@"^\d+\.\d+\.$")=>[6,47,47],3=>[16,42,42],4=>[30,25,20,25],5=>[10,30,15,20,25],6=>[18,25,9,15,15,18],_=>[35,65]};
    public static void Docx(string path,ReportData data)
    {
        XNamespace w="http://schemas.openxmlformats.org/wordprocessingml/2006/main";
        XElement P(string text,string? style=null,bool keep=false)=>new(w+"p",new XElement(w+"pPr",style==null?null:new XElement(w+"pStyle",new XAttribute(w+"val",style)),keep?new XElement(w+"keepNext"):null),text.Replace("\r","").Split('\n').Select((line,i)=>new XElement(w+"r",i==0?null:new XElement(w+"br"),new XElement(w+"t",new XAttribute(XNamespace.Xml+"space","preserve"),line.Length==0?" ":line))));
        var body=new XElement(w+"body");
        if(data.Restriction.Length>0)body.Add(P(data.Restriction,"Right"));
        if(data.Form is not "236" and not "letter")body.Add(P(data.OrganizationName,"Center"));
        if(!data.ForSigning)body.Add(P("ЧЕРНОВИК — не предназначен для подписания и направления", "Draft"));
        if(data.Form=="236")body.Add(P("Утверждена\nприказом ФСТЭК России\nот 22 декабря 2017 г. №236\n(ред. от 11 июля 2025 г.)","Right"),P("В Федеральную службу по техническому и экспортному контролю","Right"));
        else if(data.Form!="letter")body.Add(P("УТВЕРЖДАЮ\n"+data.SignerPosition+"\n________________ / "+data.SignerName+"\n«___» ____________ 20___ г.","Right"));
        else body.Add(P(data.OrganizationName,"Center"));
        body.Add(P(data.Title,"Title"));
        if(data.Form!="236")body.Add(P("№ "+(data.Number.Length>0?data.Number:"________")+"    от "+(data.Date.Length>0?data.Date:"«___» ____________ 20___ г."),"Center"));
        foreach(var paragraph in data.Introduction)body.Add(P(paragraph));
        int contentWidth=data.Landscape?15137:10205;
        foreach(var section in PrintedSections(data)){
            // Keep the commission's final decision with the signatures on the same sheet.
            var decisionWithSignatures=data.Type=="Акт категорирования"&&section.Heading=="5. Решение комиссии";
            if(section.Heading.Length>0)body.Add(P(section.Heading,"Heading1",true));
            if(section.Rows.Count==0){body.Add(P("Сведения отсутствуют."));continue;}
            var weights=Weights(section.Rows[0]);var columns=section.Rows[0].Length;
            var table=new XElement(w+"tbl",new XElement(w+"tblPr",new XElement(w+"tblW",new XAttribute(w+"w",contentWidth),new XAttribute(w+"type","dxa")),new XElement(w+"tblLayout",new XAttribute(w+"type","fixed")),new XElement(w+"tblCellMar",new[]{"top","bottom","left","right"}.Select(n=>new XElement(w+n,new XAttribute(w+"w","90"),new XAttribute(w+"type","dxa")))),new XElement(w+"tblBorders",new[]{"top","left","bottom","right","insideH","insideV"}.Select(n=>new XElement(w+n,new XAttribute(w+"val","single"),new XAttribute(w+"sz","4"),new XAttribute(w+"color","000000"))))),new XElement(w+"tblGrid",weights.Take(columns).Select(v=>new XElement(w+"gridCol",new XAttribute(w+"w",(int)(contentWidth*v/100))))));
            for(int i=0;i<section.Rows.Count;i++){
                var header=i==0&&Header(section.Rows[0]);var row=section.Rows[i];
                table.Add(new XElement(w+"tr",header?new XElement(w+"trPr",new XElement(w+"tblHeader"),new XElement(w+"cantSplit")):null,row.Select((text,j)=>new XElement(w+"tc",new XElement(w+"tcPr",new XElement(w+"tcW",new XAttribute(w+"w",(int)(contentWidth*weights[Math.Min(j,weights.Length-1)]/100)),new XAttribute(w+"type","dxa")),new XElement(w+"vAlign",new XAttribute(w+"val","top"))),P(text,header?"TableHeader":"TableText",decisionWithSignatures)))));
            }
            body.Add(table,P("",keep:decisionWithSignatures));
        }
        body.Add(P("Подписи", "Heading1",true));foreach(var signature in data.Signatures)body.Add(P(signature,"Signature",true));body.Add(P(""));
        body.Add(new XElement(w+"sectPr",new XElement(w+"footerReference",new XAttribute(w+"type","default"),new XAttribute(XName.Get("id","http://schemas.openxmlformats.org/officeDocument/2006/relationships"),"rId2")),new XElement(w+"pgSz",new XAttribute(w+"w",data.Landscape?16838:11906),new XAttribute(w+"h",data.Landscape?11906:16838),data.Landscape?new XAttribute(w+"orient","landscape"):null),new XElement(w+"pgMar",new XAttribute(w+"top","1134"),new XAttribute(w+"right","567"),new XAttribute(w+"bottom","1134"),new XAttribute(w+"left","1134"),new XAttribute(w+"header","400"),new XAttribute(w+"footer","500"))));
        string Style(string id,string name,string props,string run)=>$"<w:style w:type=\"paragraph\" w:styleId=\"{id}\"{(id=="Normal"?" w:default=\"1\"":"")}><w:name w:val=\"{name}\"/><w:pPr>{props}</w:pPr><w:rPr>{run}</w:rPr></w:style>";
        var styles=$"<w:styles xmlns:w=\"{w}\"><w:docDefaults><w:rPrDefault><w:rPr><w:rFonts w:ascii=\"Times New Roman\" w:hAnsi=\"Times New Roman\" w:cs=\"Times New Roman\"/><w:sz w:val=\"24\"/><w:lang w:val=\"ru-RU\"/></w:rPr></w:rPrDefault><w:pPrDefault><w:pPr><w:spacing w:after=\"120\" w:line=\"276\" w:lineRule=\"auto\"/><w:widowControl/></w:pPr></w:pPrDefault></w:docDefaults>"+
            Style("Normal","Normal","<w:jc w:val=\"both\"/>","")+Style("Title","Title","<w:jc w:val=\"center\"/><w:keepNext/><w:spacing w:before=\"180\" w:after=\"240\"/>","<w:b/><w:sz w:val=\"28\"/>")+Style("Heading1","heading 1","<w:keepNext/><w:spacing w:before=\"180\" w:after=\"120\"/>","<w:b/><w:sz w:val=\"24\"/>")+Style("Right","Right","<w:jc w:val=\"right\"/>","")+Style("Center","Center","<w:jc w:val=\"center\"/>","")+Style("Draft","Draft","<w:jc w:val=\"center\"/>","<w:b/><w:sz w:val=\"20\"/>")+Style("TableText","TableText","<w:spacing w:after=\"60\" w:line=\"240\" w:lineRule=\"auto\"/>","<w:sz w:val=\"22\"/>")+Style("TableHeader","TableHeader","<w:keepNext/><w:spacing w:after=\"60\"/>","<w:b/><w:sz w:val=\"22\"/>")+Style("Signature","Signature","<w:spacing w:before=\"180\" w:after=\"120\"/>","")+"</w:styles>";
        var footer=new XDocument(new XElement(w+"ftr",new XAttribute(XNamespace.Xmlns+"w",w),new XElement(w+"p",new XElement(w+"pPr",new XElement(w+"jc",new XAttribute(w+"val","center"))),data.ForSigning?null:new XElement(w+"r",new XElement(w+"t",new XAttribute(XNamespace.Xml+"space","preserve"),"ЧЕРНОВИК · ")),new XElement(w+"fldSimple",new XAttribute(w+"instr"," PAGE "),new XElement(w+"r",new XElement(w+"t","1"))))));
        using var buffer=new MemoryStream();using(var zip=new ZipArchive(buffer,ZipArchiveMode.Create,true)){
            void Entry(string name,string xml){using var writer=new StreamWriter(zip.CreateEntry(name).Open(),new UTF8Encoding(false));writer.Write(xml);}
            Entry("[Content_Types].xml","<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/word/document.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml\"/><Override PartName=\"/word/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.styles+xml\"/><Override PartName=\"/word/footer1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.footer+xml\"/></Types>");
            Entry("_rels/.rels","<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"word/document.xml\"/></Relationships>");
            Entry("word/_rels/document.xml.rels","<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/><Relationship Id=\"rId2\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/footer\" Target=\"footer1.xml\"/></Relationships>");
            Entry("word/document.xml",new XDocument(new XElement(w+"document",new XAttribute(XNamespace.Xmlns+"w",w),body)).ToString());Entry("word/styles.xml",styles);Entry("word/footer1.xml",footer.ToString());
        }Transfer.AtomicWrite(path,buffer.ToArray());
    }
    public static void Ods(string path,ReportData data)
    {
        if(data.Form!="236")throw new InvalidOperationException("ODS предусмотрен для формы №236.");
        XNamespace office="urn:oasis:names:tc:opendocument:xmlns:office:1.0",table="urn:oasis:names:tc:opendocument:xmlns:table:1.0",text="urn:oasis:names:tc:opendocument:xmlns:text:1.0",style="urn:oasis:names:tc:opendocument:xmlns:style:1.0",fo="urn:oasis:names:tc:opendocument:xmlns:xsl-fo-compatible:1.0";
        XElement Cell(string value)=>new(table+"table-cell",new XAttribute(office+"value-type","string"),new XAttribute(table+"style-name","cell"),value.Replace("\r","").Split('\n').Select(line=>new XElement(text+"p",line)));
        XElement Row(params string[] values)=>new(table+"table-row",values.Select(Cell));
        var sheet=new XElement(table+"table",new XAttribute(table+"name","Форма №236"),new XAttribute(table+"style-name","sheet"),new[]{"code","label","value"}.Select(n=>new XElement(table+"table-column",new XAttribute(table+"style-name",n))));
        if(!data.ForSigning)sheet.Add(Row("","ЧЕРНОВИК — не предназначен для направления",""));
        if(data.Restriction.Length>0)sheet.Add(Row("","Ограничительная пометка",data.Restriction));
        sheet.Add(Row("","В Федеральную службу по техническому и экспортному контролю",""),Row("",FormTitle(),""));
        foreach(var section in PrintedSections(data)){sheet.Add(Row("",section.Heading,""));foreach(var row in section.Rows)sheet.Add(Row(row));}
        foreach(var signature in data.Signatures)sheet.Add(Row("",signature,""));
        var auto=new XElement(office+"automatic-styles",new[]{("code","1.1cm"),("label","8.45cm"),("value","8.45cm")}.Select(pair=>new XElement(style+"style",new XAttribute(style+"name",pair.Item1),new XAttribute(style+"family","table-column"),new XElement(style+"table-column-properties",new XAttribute(style+"column-width",pair.Item2)))),new XElement(style+"style",new XAttribute(style+"name","cell"),new XAttribute(style+"family","table-cell"),new XElement(style+"table-cell-properties",new XAttribute(fo+"border","0.5pt solid #000000"),new XAttribute(fo+"padding","0.12cm"),new XAttribute(fo+"wrap-option","wrap"),new XAttribute(style+"vertical-align","top")),new XElement(style+"text-properties",new XAttribute(fo+"font-family","Times New Roman"),new XAttribute(fo+"font-size","11pt"))),new XElement(style+"style",new XAttribute(style+"name","sheet"),new XAttribute(style+"family","table"),new XAttribute(style+"master-page-name","Default"),new XElement(style+"table-properties",new XAttribute(table+"display","true"))));
        var content=new XDocument(new XElement(office+"document-content",new XAttribute(XNamespace.Xmlns+"office",office),new XAttribute(XNamespace.Xmlns+"table",table),new XAttribute(XNamespace.Xmlns+"text",text),new XAttribute(XNamespace.Xmlns+"style",style),new XAttribute(XNamespace.Xmlns+"fo",fo),new XAttribute(office+"version","1.2"),auto,new XElement(office+"body",new XElement(office+"spreadsheet",sheet))));
        using var buffer=new MemoryStream();using(var zip=new ZipArchive(buffer,ZipArchiveMode.Create,true)){
            void Entry(string name,string value,CompressionLevel level=CompressionLevel.Optimal){using var writer=new StreamWriter(zip.CreateEntry(name,level).Open(),new UTF8Encoding(false));writer.Write(value);}
            Entry("mimetype","application/vnd.oasis.opendocument.spreadsheet",CompressionLevel.NoCompression);Entry("content.xml",content.ToString());
            Entry("styles.xml",$"<office:document-styles xmlns:office=\"{office}\" xmlns:style=\"{style}\" xmlns:fo=\"{fo}\" office:version=\"1.2\"><office:automatic-styles><style:page-layout style:name=\"page\"><style:page-layout-properties fo:page-width=\"21cm\" fo:page-height=\"29.7cm\" fo:margin-left=\"2cm\" fo:margin-right=\"1cm\" fo:margin-top=\"2cm\" fo:margin-bottom=\"2cm\" style:print-orientation=\"portrait\"/></style:page-layout></office:automatic-styles><office:master-styles><style:master-page style:name=\"Default\" style:page-layout-name=\"page\"/></office:master-styles></office:document-styles>");
            Entry("META-INF/manifest.xml","<manifest:manifest xmlns:manifest=\"urn:oasis:names:tc:opendocument:xmlns:manifest:1.0\" manifest:version=\"1.2\"><manifest:file-entry manifest:full-path=\"/\" manifest:media-type=\"application/vnd.oasis.opendocument.spreadsheet\"/><manifest:file-entry manifest:full-path=\"content.xml\" manifest:media-type=\"text/xml\"/><manifest:file-entry manifest:full-path=\"styles.xml\" manifest:media-type=\"text/xml\"/></manifest:manifest>");
        }Transfer.AtomicWrite(path,buffer.ToArray());
        static string FormTitle()=>RegulatoryDocuments.FormTitle;
    }
}
