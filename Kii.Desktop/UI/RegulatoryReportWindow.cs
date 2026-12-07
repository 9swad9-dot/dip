using System.Printing;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Kii.Core;
namespace Kii.UI;

public sealed class ReportWindow:Window
{
    readonly Store store;readonly string objectId;readonly string type;
    public ReportWindow(Store store,Record? obj,string type)
    {
        this.store=store;objectId=obj?.Id??"";this.type=type;
        Title="Документ · "+type;MinWidth=860;MinHeight=640;Ui.Fit(this,1130,880);WindowStartupLocation=WindowStartupLocation.CenterOwner;Build();
    }
    void Build()
    {
        var obj=store.Find(objectId);var draft=Reports.Build(store,obj,type);var ready=draft.Issues.Count==0;var data=ready?Reports.Build(store,obj,type,true):draft;
        var dock=new DockPanel{Margin=new Thickness(18)};Content=dock;
        var header=Ui.Stack(Ui.Text(type,22,bold:true),Ui.Gap(8),Ui.Text(ready?"Обязательные сведения заполнены · документ подготовлен к подписанию":"Черновик · исправьте замечания перед выпуском на подпись",12,ready?"#137B6E":"#A16D31"),Ui.Gap(12));
        if(!ready){var issues=Ui.Stack();foreach(var issue in draft.NavigationIssues){var b=Ui.Button("→ "+issue.Message,()=>Ui.Safe(()=>{WorkNavigation.Open(this,store,issue);Build();}));b.HorizontalContentAlignment=HorizontalAlignment.Left;b.Content=Ui.Text("→ "+issue.Message,11,"#8B6843");b.Margin=new Thickness(0,0,0,4);issues.Children.Add(b);}header.Children.Add(new ScrollViewer{Content=issues,MaxHeight=165,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});header.Children.Add(Ui.Gap(12));}
        var buttons=new WrapPanel();
        void Button(string label,Action action,bool enabled=true,bool primary=false,string? tooltip=null){var b=Ui.Button(label,action,primary,tooltip);b.IsEnabled=enabled;b.Margin=new Thickness(0,0,9,7);buttons.Children.Add(b);}
        void Register(string path,ReportData report,string kind){var attachment=store.AddFile(path);DocumentFlow.Register(store,report,attachment,kind);MessageBox.Show(this,"Файл сохранён. Копия добавлена в реестр документов.","Документ сохранён",MessageBoxButton.OK,MessageBoxImage.Information);}
        void SaveDocx(bool signing){var report=Reports.Build(store,store.Find(objectId),type,signing);var dialog=new SaveFileDialog{Filter="Документ Word (*.docx)|*.docx",FileName=type+(signing?"":" — черновик")+".docx"};if(dialog.ShowDialog(this)!=true)return;Reports.Docx(dialog.FileName,report);Register(dialog.FileName,report,type);}
        Button("Для подписи DOCX",()=>Ui.Safe(()=>SaveDocx(true)),ready&&store.CanEdit,true,"Оформленный документ для проверки, согласования и подписания");
        Button("Черновик DOCX",()=>Ui.Safe(()=>SaveDocx(false)),store.CanEdit);
        Button(ready?"Сохранить PDF":"Черновик PDF",()=>Ui.Safe(()=>{var report=Reports.Build(store,store.Find(objectId),type,ready);var dialog=new SaveFileDialog{Filter="PDF для печати (*.pdf)|*.pdf",FileName=type+(ready?"":" — черновик")+".pdf"};if(dialog.ShowDialog(this)!=true)return;PrintPdf.Write(dialog.FileName,report);Register(dialog.FileName,report,type+" · PDF");}),store.CanEdit,false,"Точное изображение печатных страниц, 300 dpi. Для поиска и редактирования сохраните DOCX.");
        Button(ready?"Печать / PDF":"Печать черновика",()=>Ui.Safe(()=>{var dialog=new PrintDialog{PrintTicket=new PrintTicket{PageMediaSize=new PageMediaSize(PageMediaSizeName.ISOA4),PageOrientation=data.Landscape?PageOrientation.Landscape:PageOrientation.Portrait}};if(dialog.ShowDialog()!=true)return;var printable=ReportPresentation.Flow(data);printable.PageWidth=dialog.PrintableAreaWidth;printable.PageHeight=dialog.PrintableAreaHeight;dialog.PrintDocument(ReportPresentation.Pages(printable),type);}));
        Button("Проверить заново",Build);
        if(type=="Сведения об объекте КИИ")Button(ready?"Сохранить ODS №236":"Черновик ODS №236",()=>Ui.Safe(()=>{var report=Reports.Build(store,store.Find(objectId),type,ready);var dialog=new SaveFileDialog{Filter="Электронная таблица ODS (*.ods)|*.ods",FileName="Сведения №236"+(ready?"":" — черновик")+".ods"};if(dialog.ShowDialog(this)!=true)return;Reports.Ods(dialog.FileName,report);Register(dialog.FileName,report,"Сведения №236 · ODS");}),store.CanEdit);
        if(type is "Сведения об объекте КИИ" or "Сопроводительное письмо"){
            var letter=Reports.Build(store,obj,"Сопроводительное письмо");var packetReady=ready&&letter.Issues.Count==0;
            Button("Комплект для направления",()=>Ui.Safe(()=>{var dialog=new SaveFileDialog{Filter="Комплект документов (*.zip)|*.zip",FileName="Сведения №236 — комплект.zip"};if(dialog.ShowDialog(this)!=true)return;SubmissionPackage.Write(store,store.Find(objectId)!,dialog.FileName);Register(dialog.FileName,Reports.Build(store,store.Find(objectId),type,true),"Комплект для направления №236");}),packetReady&&store.CanEdit,false,"Сведения DOCX, электронная копия ODS и сопроводительное письмо");
        }
        header.Children.Add(buttons);DockPanel.SetDock(header,Dock.Top);dock.Children.Add(header);
        var viewer=new FlowDocumentScrollViewer{Document=ReportPresentation.Flow(data),IsToolBarVisible=false,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,Background=Ui.Brush("#EEF2F2")};
        var zoom=new ComboBox{ItemsSource=new[]{"По ширине","50%","75%","100%","125%","150%"},SelectedIndex=0,Width=155,Margin=new Thickness(0,0,0,10)};
        void Fit(){viewer.Zoom=zoom.SelectedIndex==0?Math.Clamp((viewer.ActualWidth-34)/viewer.Document.PageWidth*100,35,200):double.Parse(zoom.SelectedItem!.ToString()!.TrimEnd('%'));}
        zoom.SelectionChanged+=(_,_)=>Fit();viewer.SizeChanged+=(_,_)=>{if(zoom.SelectedIndex==0)Fit();};header.Children.Add(Ui.Row(Ui.Text("Масштаб предпросмотра",11,"#748E95"),new Border{Width=12},zoom));dock.Children.Add(viewer);
    }
}
public static class WorkNavigation
{
    public static void Open(Window owner,Store store,WorkIssue issue)
    {
        var r=issue.RecordId.Length>0?store.Find(issue.RecordId):null;
        if(r==null&&issue.CreateModule.Length>0){if(!store.CanEdit)throw new InvalidOperationException("Создание записи доступно специалисту");r=Workflow.New(issue.CreateModule,store,issue.ObjectId);if(issue.OrganizationId.Length>0)Organizations.Assign(store,r,issue.OrganizationId);}
        if(r==null)throw new InvalidOperationException("Карточка недоступна. Выберите организацию и проверьте права доступа");
        var editor=new EditorWindow(store,r){Owner=owner};editor.Loaded+=(_,_)=>editor.NavigateTo(new(issue.Tab,issue.Field,issue.ControlId,issue.QuestionCode,issue.Filter));editor.ShowDialog();
    }
}
