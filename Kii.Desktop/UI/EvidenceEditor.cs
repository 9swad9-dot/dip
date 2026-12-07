using System.Windows;
using System.Windows.Controls;
using Kii.Core;
using Control=Kii.Core.Control;

namespace Kii.UI;
public sealed partial class EditorWindow
{
    UIElement EvidenceForm()
    {
        var left=Ui.Stack(TextField("Наименование *",record.Name,v=>record.Name=v),OrganizationField(),TextField("Вид документа",record.Type,v=>record.Type=v),TextField("Ответственный",record.Owner,v=>record.Owner=v),Choice("Состояние",Modules.Statuses("evidence"),record.Status,v=>record.Status=v),F("Версия *","version"),F("Номер документа","number"),D("Дата документа","documentDate"),D("Действует с","validFrom"),D("Действует по","validUntil"));
        var right=Ui.Stack(Choice("Область действия",["Вся организация","Выбранные системы"],record.Get("evidenceScope"),v=>record.Fields["evidenceScope"]=v),Ui.Text("Системы для ограниченной области действия",14,bold:true),Ui.Gap(10));
        var choices=store.All("systems").Where(o=>o.OrganizationId==record.OrganizationId).Select(o=>(o.Id,Box:new CheckBox{Content=o.Name,IsChecked=record.Get("systemIds").Split(',').Contains(o.Id),Margin=new Thickness(0,4,0,8)})).ToList();foreach(var c in choices)right.Children.Add(c.Box);readers.Add(()=>record.Fields["systemIds"]=string.Join(',',choices.Where(c=>c.Box.IsChecked==true).Select(c=>c.Id)));
        right.Children.Add(TextField("Содержание и назначение подтверждения",record.Description,v=>record.Description=v,true));right.Children.Add(Ui.Text("Файлы добавляются в разделе «Вложения». При изменении действующего подтверждения укажите новую версию. Связанные оценки сохранят прежние подтверждения и покажут необходимость повторной проверки.",12,"#748E95"));
        var uses=store.All("compliance").Where(a=>a.OrganizationId==record.OrganizationId&&a.Controls.Any(c=>c.EvidenceFiles.Any(e=>e.EvidenceId==record.Id))).ToList();right.Children.Add(Ui.Gap(18));right.Children.Add(Ui.Text("Используется в оценках: "+uses.Count,14,bold:true));foreach(var a in uses){var b=Ui.Button(a.Name,()=>new EditorWindow(store,a){Owner=this}.ShowDialog());b.Margin=new Thickness(0,5,0,0);right.Children.Add(b);}
        return Ui.Scroll(Ui.Columns(Ui.Card(left),Ui.Card(right)));
    }
    void AttachEvidence(IReadOnlyList<Control> controls,DataGrid grid)
    {
        Pull();if(controls.Count==0)throw new InvalidOperationException("Выберите одну или несколько мер с Ctrl / Shift");
        var candidates=store.All("evidence").Where(e=>e.Status=="Действует"&&EvidenceLibrary.Covers(e,record)).OrderBy(e=>e.Name).ToList();
        var window=new Window{Title="Подтверждения выбранных мер",Width=900,Height=690,Owner=this,WindowStartupLocation=WindowStartupLocation.CenterOwner};
        var list=Ui.GridView();list.Height=230;list.Columns.Add(Ui.Column("ДОКУМЕНТ","Name",-3));list.Columns.Add(Ui.Column("ВЕРСИЯ","Fields[version]",100));list.Columns.Add(Ui.Column("ДЕЙСТВУЕТ ПО","Fields[validUntil]",130));list.ItemsSource=candidates;
        var linked=Ui.GridView();linked.Height=180;linked.Columns.Add(Ui.Column("МЕРА","Code",110));linked.Columns.Add(Ui.Column("ПОДТВЕРЖДЕНИЕ","Name",-2));linked.Columns.Add(Ui.Column("ВЕРСИЯ","Version",90));linked.Columns.Add(Ui.Column("СОСТОЯНИЕ","Issue",-2));
        void Refresh()=>linked.ItemsSource=controls.SelectMany(c=>c.EvidenceFiles.Select(e=>new{c.Code,e.Name,e.Version,Control=c,Reference=e,Issue=string.Join("; ",EvidenceLibrary.Issues(store,record,new Control{EvidenceFiles=[e]}))})).ToList();Refresh();
        var actions=Ui.Row(Ui.Button("Связать / подтвердить текущую версию",()=>Ui.Safe(()=>{if(list.SelectedItem is not Record e)throw new InvalidOperationException("Выберите подтверждающий документ");EvidenceLibrary.Link(store,record,controls,e);Refresh();grid.Items.Refresh();}),true),Ui.Button("Открыть документ",()=>{if(list.SelectedItem is Record e)new EditorWindow(store,e){Owner=window}.ShowDialog();}));
        var detach=Ui.Button("Убрать выбранную связь",()=>{if(linked.SelectedItem is not {} item)return;var props=item.GetType();var c=(Control)props.GetProperty("Control")!.GetValue(item)!;var r=(EvidenceReference)props.GetProperty("Reference")!.GetValue(item)!;c.EvidenceFiles.Remove(r);Refresh();grid.Items.Refresh();});
        var close=Ui.Button("Готово",()=>window.Close(),true);window.Content=Ui.Card(Ui.Stack(Ui.Text("Мер выбрано: "+controls.Count,18,bold:true),Ui.Gap(8),Ui.Text("Связь фиксирует версию и файлы. Состояние реализации каждой меры эксперт оценивает отдельно. Изменения вступят в силу после сохранения оценки.",12),Ui.Gap(12),list,actions,Ui.Gap(12),Ui.Text("Связанные подтверждения",14,bold:true),linked,Ui.Row(detach,close)),20);window.ShowDialog();
    }
}
