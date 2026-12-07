using System.IO;
using System.IO.Compression;
using System.Text;
namespace Kii.Core;

public static class SubmissionPackage
{
    public static void Write(Store store,Record obj,string path)
    {
        var information=Reports.Build(store,obj,"Сведения об объекте КИИ",true);
        var letter=Reports.Build(store,obj,"Сопроводительное письмо",true);
        var work=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!,"package-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(work);
        try{
            Reports.Docx(Path.Combine(work,"01_Сведения_236.docx"),information);Reports.Ods(Path.Combine(work,"02_Сведения_236.ods"),information);Reports.Docx(Path.Combine(work,"03_Сопроводительное_письмо.docx"),letter);
            File.WriteAllText(Path.Combine(work,"Порядок_направления.txt"),"Комплект подготовлен для подписания.\n\n1. Проверьте сведения и состав приложений.\n2. Распечатайте и подпишите сведения и сопроводительное письмо уполномоченным лицом; проставьте печать при её наличии.\n3. Приложите электронную копию сведений ODS на носителе в соответствии с применимым порядком представления сведений.\n4. Направьте документы установленным в организации каналом.\n\nЭтот комплект не содержит электронной подписи и автоматически не отправляется. Акт категорирования, модель угроз и внутренние оценки формируются отдельно; включайте их в отправление при наличии соответствующего основания.\n",new UTF8Encoding(false));
            using var buffer=new MemoryStream();using(var zip=new ZipArchive(buffer,ZipArchiveMode.Create,true))foreach(var file in Directory.GetFiles(work))zip.CreateEntryFromFile(file,Path.GetFileName(file));Transfer.AtomicWrite(path,buffer.ToArray());
        }finally{foreach(var file in Directory.GetFiles(work))File.Delete(file);Directory.Delete(work);}
    }
}
