using System.Windows;
using System.Windows.Controls;
using Kii.Core;

namespace Kii.UI;

public sealed record OrganizationChoice(string Id,string Name);
public sealed partial class EditorWindow
{
    UIElement OrganizationField()
    {
        var canSelect=!locked&&store.Find(record.Id)==null&&record.Scenarios.Count==0&&!record.Controls.Any(c=>c.State!="Не оценено"||c.Evidence.Length>0);
        var choices=new[]{new OrganizationChoice("","— Выберите организацию —")}.Concat(Organizations.List(store).Select(c=>new OrganizationChoice(c.Id,c.Name+(c.Status=="Архив"?" (архив)":"")))).ToList();
        var combo=new ComboBox{ItemsSource=choices,DisplayMemberPath="Name",SelectedValuePath="Id",SelectedValue=record.OrganizationId,IsEnabled=canSelect};
        readers.Add(()=>Organizations.Assign(store,record,combo.SelectedValue?.ToString()??""));
        combo.SelectionChanged+=(_,_)=>{if(!IsLoaded)return;Attempt(()=>{Pull();record.ObjectId="";if(record.Module=="compliance"){record.Controls.Clear();record.Fields.Remove("baselineCodes");record.Fields.Remove("baselineCategory");}Build();});};
        var add=Ui.Button("＋",()=>Attempt(()=>{Pull();var org=Workflow.New("organizations",store);var editor=new EditorWindow(store,org){Owner=this};editor.ShowDialog();if(!editor.Saved)return;Organizations.Assign(store,record,org.Id);record.ObjectId="";Build();}));add.IsEnabled=canSelect&&store.IsAdministrator;add.ToolTip="Создать организацию";add.Width=38;
        return Ui.Field("Организация *",Ui.Columns(combo,add,12,1,7));
    }
    UIElement OrganizationForm()
    {
        var name=TextField("Наименование организации *",record.Name,v=>record.Name=v);((FrameworkElement)name.Children[1]).Tag="field:name";var left=Ui.Stack(name,F("Краткое наименование","shortName"),Choice("Статус",Modules.Statuses("organizations"),record.Status,v=>record.Status=v),F("ИНН","inn"),F("КПП","kpp"),F("ОГРН","ogrn"),TextField("Ответственный за организацию",record.Owner,v=>record.Owner=v));
        var right=Ui.Stack(F("Юридический адрес","legalAddress",true),F("Фактический адрес","address",true),F("Контактное лицо","contact"),F("Телефон","phone"),F("Электронная почта","email"),TextField("Примечания",record.Description,v=>record.Description=v,true));
        if(store.Find(record.Id)!=null){var records=store.All().Where(r=>r.OrganizationId==record.Id).ToList();right.Children.Add(Ui.Text($"Объектов КИИ: {records.Count(r=>r.Module=="objects"&&InformationSystems.IsKii(store,r))}   ·   Активов: {records.Count(r=>r.Module=="assets")}   ·   Задач: {records.Count(r=>r.Module=="tasks")}",12,"#748E95"));}
        return Ui.Scroll(Ui.Columns(Ui.Card(left),Ui.Card(right)));
    }
    void MoveOrganization()
    {
        Pull();var targets=Organizations.List(store).Where(c=>c.Status=="Активен"&&c.Id!=record.OrganizationId).ToList();
        if(targets.Count==0)throw new InvalidOperationException("Сначала добавьте другую действующую организацию в разделе «Организации».");
        var dialog=new DetailWindow("Сменить организацию объекта",new("note","Что будет перенесено","Объект, его активы, процессы, задачи и документы будут перенесены вместе. Связи с критическими процессами прежней организации будут сняты. Ранее сформированные файлы документов сохранят свой исходный текст.",true,ReadOnly:true),new("target","Новая организация",targets[0].Name,Options:targets.Select(c=>c.Name).ToArray())){Owner=this};
        if(dialog.ShowDialog()!=true)return;
        Save(close:false);
        Organizations.MoveObject(store,record.Id,targets.Single(c=>c.Name==dialog.Values["target"]).Id);record=store.Find(record.Id)!;Saved=true;Build();
    }
}
