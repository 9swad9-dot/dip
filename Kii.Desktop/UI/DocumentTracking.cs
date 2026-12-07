using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Kii.Core;

namespace Kii.UI;
public sealed partial class EditorWindow
{
    UIElement DocumentTracking()
    {
        var state=DocumentFlow.State(record);var content=Ui.Stack(Ui.Text(state,22,bold:true),Ui.Gap(10),Ui.Text(DocumentFlow.SourceStatus(store,record),13,"#AB6D24",true),Ui.Gap(12));
        var buttons=new WrapPanel();foreach(var next in DocumentFlow.Next(store,record)){
            var label=next switch{DocumentFlow.Review=>"Передать на согласование",DocumentFlow.Approved=>"Согласовать",DocumentFlow.Signed=>"Учесть подписание",DocumentFlow.Sent=>"Учесть направление",DocumentFlow.Accepted=>"Учесть получение",DocumentFlow.Returned=>"Вернуть с замечаниями",_=>next};
            var b=Ui.Button(label,()=>Attempt(()=>EditDocumentStage(next)),true);b.Margin=new Thickness(0,0,9,9);buttons.Children.Add(b);
        }content.Children.Add(buttons);content.Children.Add(Ui.Text("Учитываются выполненные действия сотрудников. Направление осуществляется через установленный в организации канал связи.",12,"#748E95"));
        foreach(var (key,label) in new[]{("preparedBy","Подготовил"),("approvedBy","Согласовал"),("approvedAt","Дата согласования"),("reviewNote","Заключение согласующего"),("signedBy","Подписал"),("signedDate","Дата подписания"),("recipient","Получатель"),("channel","Канал направления"),("outgoingNumber","Исходящий номер"),("sentDate","Дата направления"),("receiptNumber","Регистрационный номер / подтверждение"),("receivedDate","Дата получения"),("returnReason","Причина возврата")})if(record.Get(key).Length>0){content.Children.Add(Ui.Gap(12));content.Children.Add(Ui.Text(label,11,"#748E95"));content.Children.Add(Ui.Text(record.Get(key),13));}
        content.Children.Add(Ui.Gap(18));content.Children.Add(Ui.Text("История согласования и направления",16,bold:true));var grid=Ui.GridView();grid.Height=240;grid.Columns.Add(Ui.Column("ДАТА","Date",180));grid.Columns.Add(Ui.Column("СОТРУДНИК","User",170));grid.Columns.Add(Ui.Column("ЭТАП","To",150));grid.Columns.Add(Ui.WrappedColumn("ЗАМЕЧАНИЕ","Note",350));grid.ItemsSource=DocumentFlow.Events(record);content.Children.Add(grid);
        if(record.Get("sourceType").Length>0&&store.CanEdit)content.Children.Add(Ui.Button("Сформировать новую версию из текущих данных",()=>new ReportWindow(store,store.Find(record.ObjectId),record.Get("sourceType")){Owner=this}.ShowDialog()));
        return Ui.Scroll(Ui.Card(content));
    }
    void EditDocumentStage(string next)
    {
        if(next==DocumentFlow.Review){record=DocumentFlow.Change(store,record.Id,next,new());Saved=true;Build();draftGuard?.Saved();NavigateTo(new("Согласование и направление"));return;}
        var fields=new List<DetailField>();
        void Field(string key,string label,bool multiline=false)=>fields.Add(new(key,label,record.Get(key),multiline));
        if(next==DocumentFlow.Approved)Field("reviewNote","Заключение согласующего *",true);
        if(next==DocumentFlow.Returned)Field("returnReason","Причина возврата *",true);
        if(next==DocumentFlow.Signed){Field("signedDate","Дата подписания * · ГГГГ-ММ-ДД");Field("signedBy","Подписант *");}
        if(next==DocumentFlow.Sent){Field("recipient","Получатель *");Field("channel","Канал направления *");Field("outgoingNumber","Исходящий номер *");Field("sentDate","Дата направления * · ГГГГ-ММ-ДД");}
        if(next==DocumentFlow.Accepted){Field("receivedDate","Дата получения * · ГГГГ-ММ-ДД");Field("receiptNumber","Регистрационный номер / подтверждение *");}
        var d=new DetailWindow("Документ → "+next,fields.ToArray()){Owner=this};if(d.ShowDialog()!=true)return;var values=d.Values;
        Attachment? signed=null,receipt=null;
        if(next is DocumentFlow.Signed or DocumentFlow.Accepted){var dialog=new OpenFileDialog{Title=next==DocumentFlow.Signed?"Подписанный экземпляр документа":"Подтверждение получения регулятором",Filter="Все файлы (*.*)|*.*"};if(dialog.ShowDialog(this)!=true)return;var a=store.AddFile(dialog.FileName);newFiles.Add(a);if(next==DocumentFlow.Signed)signed=a;else receipt=a;}
        record=DocumentFlow.Change(store,record.Id,next,values,signed,receipt);Saved=true;Build();draftGuard?.Saved();NavigateTo(new("Согласование и направление"));
    }
}
