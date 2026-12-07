using System.Windows;
using System.Windows.Controls;
using Kii.Core;

namespace Kii.UI;

public sealed partial class EditorWindow
{
    UIElement PickReference(string label,string field,string type,bool multiple=true,Func<Record,bool>? predicate=null)
    {
        var codes=record.Get(field).Split(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);
        var all=ReferenceCatalogs.Choices(store,type).Where(r=>r.Get("namespace")=="BDU2").ToList();var names=all.Where(r=>codes.Contains(r.Code)).Select(ReferenceCatalogs.Describe).ToList();
        var selected=Ui.Text(names.Count==0?"Не выбрано":string.Join("; ",names),11,"#6F898F");selected.MaxHeight=62;selected.ToolTip=string.Join("\n",names);
        var button=Ui.Button("Выбрать из справочника…",()=>Attempt(()=>{
            Pull();var candidates=ReferenceCatalogs.Choices(store,type).Where(r=>r.Get("namespace")=="BDU2").ToList();if(predicate!=null)candidates=candidates.Where(predicate).ToList();
            var picker=new CatalogPicker(label,candidates,record.Get(field).Split(',',StringSplitOptions.RemoveEmptyEntries),multiple){Owner=this};
            if(picker.ShowDialog()!=true)return;record.Fields[field]=string.Join(',',picker.Codes);
            if(field=="adversaryCodes")record.Fields["adversary"]=string.Join("; ",candidates.Where(r=>picker.Codes.Contains(r.Code)).Select(ReferenceCatalogs.Describe));
            if(field=="consequenceCodes")record.Fields["consequences"]=string.Join("; ",candidates.Where(r=>picker.Codes.Contains(r.Code)).Select(ReferenceCatalogs.Describe));
            Build();
        }));button.IsEnabled=!locked;
        return Ui.Section(label,selected,Ui.Gap(8),button,Ui.Gap(15));
    }
    UIElement AssetBduFields()=>Ui.Stack(Ui.Gap(18),Ui.Text("Состав по классификаторам БДУ",16,bold:true),Ui.Gap(14),PickReference("Объект воздействия БДУ","bduObjectCode","Объект воздействия",false),PickReference("Компоненты объекта","bduComponentCodes","Компонент",true,c=>{var objCode=record.Get("bduObjectCode");if(objCode.Length==0)return true;var obj=ReferenceCatalogs.Pack.Records.FirstOrDefault(o=>o.Get("namespace")=="BDU2"&&o.Code==objCode);var links=c.Links.Where(l=>l.Relation.Contains("объект",StringComparison.OrdinalIgnoreCase)).ToList();return links.Any(l=>l.TargetId==obj?.Id);}),PickReference("Рассматриваемые способы реализации","bduMethodCodes","Способ реализации"),Ui.Text("Для автоматического подбора сценариев угроз выберите фактический состав актива и рассматриваемые способы. Для обычного учёта актива эта классификация необязательна. Генератор использует только существующие официальные связи компонента, способа, угрозы, последствий, уровня нарушителя и мер. Актуальность оценивает эксперт; для дополнений есть собственные сценарии.",11,"#81979E"));
    UIElement ModelBduFields()=>Ui.Stack(Ui.Gap(15),PickReference("Уровни возможностей нарушителей *","adversaryCodes","Нарушитель"),PickReference("Негативные последствия *","consequenceCodes","Последствие"),PickReference("Ограничить перечень групп угроз (пусто — все)","threatCodes","Угроза"));
    UIElement BaselineActions()=>ComplianceProfiles.IsUnified(record)||ComplianceSelection.Automatic(record)?Ui.Stack(Ui.Gap(15),F("Основания адаптации, дополнения и компенсирующих мер","adaptationRationale",true)):Ui.Stack(Ui.Gap(15),Ui.Button("Загрузить отдельный базовый набор №239",()=>Attempt(()=>{
        Pull();var obj=store.Find(record.ObjectId)??throw new InvalidOperationException("Выберите объект КИИ.");
        if(record.Controls.Count>0&&!Ui.Confirm("Перестроить набор по категории «"+obj.CategoryText+"»? Результаты для совпадающих кодов сохранятся, дополнительные меры будут исключены из этого набора."))return;
        Workflow.ApplyBaseline(store,record,obj.Category);Build();
    }),!locked),Ui.Gap(10),Ui.Button("Добавить меры из приложения №239…",()=>Attempt(()=>{
        Pull();var picker=new CatalogPicker("Дополнение базового набора",ReferenceCatalogs.Choices(store,"Мера защиты"),record.Controls.Select(c=>c.Code)){Owner=this};
        if(picker.ShowDialog()!=true)return;var current=record.Controls.Select(c=>c.Code).ToHashSet();record.Controls.AddRange(ReferenceCatalogs.Choices(store,"Мера защиты").Where(c=>picker.Codes.Contains(c.Code)&&!current.Contains(c.Code)).Select(ReferenceCatalogs.ControlFrom));Build();
    })),Ui.Gap(15),F("Основания адаптации, дополнения и компенсирующих мер","adaptationRationale",true));
    UIElement CatalogDetails()
    {
        var s=Ui.Stack(Ui.Pill(record.Code+" · "+record.Type),Ui.Gap(12),Ui.Text(record.Provenance,13,record.Get("sourceNature")=="BDUPublicCopy"?"#9F793C":"#24796A",true),Ui.Gap(14),Ui.Text(record.Name,17,bold:true),Ui.Gap(15));
        void Info(string name,string value){if(value.Length==0)return;s.Children.Add(Ui.Text(name,11,"#7B9399",true));s.Children.Add(Ui.Gap(6));s.Children.Add(new TextBox{Text=value,IsReadOnly=true,TextWrapping=TextWrapping.Wrap,AcceptsReturn=true,MaxHeight=220,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});s.Children.Add(Ui.Gap(14));}
        Info("Описание",record.Description);Info("Группа",record.Category);Info("Редакция / снимок",record.Edition);Info("Получено (UTC)",record.Get("retrievedAt"));
        Info("III категория",record.Get("criterionIII"));Info("II категория",record.Get("criterionII"));Info("I категория",record.Get("criterionI"));Info("Сноски ПП №127",record.Get("notes"));Info("Базовый набор для категорий",record.Get("baselineCategories"));
        foreach(var field in record.Fields.Where(f=>f.Key.StartsWith("bdu:")))Info(field.Key[4..],field.Value);
        foreach(var key in new[]{"adversary","objectText","included","changed","publicationStatus","remarks"})Info(key,record.Get(key));
        Info("Примечание источника",record.Get("sourceWarning"));Info("Метод получения",record.Get("sourceMethod"));Info("Параметры запроса",record.Get("sourceRequest"));Info("Первоисточник",record.Get("source"));Info("Адрес фактически полученного файла / карточки",record.Get("downloadUrl"));Info("SHA-256 исходного файла",record.Get("sourceSha256"));Info("Примечание преобразования",record.Get("normalization"));
        s.Children.Add(Ui.Row(Ui.Button("Паспорт пакета",()=>new ReferenceSourcesWindow{Owner=this}.ShowDialog()),Ui.Button("Первоисточник ↗",()=>ReferenceSourcesWindow.OpenUrl(record.Get("source"))),Ui.Button("Источник снимка ↗",()=>ReferenceSourcesWindow.OpenUrl(record.Get("sourceMethod")=="POST"?record.Get("source"):record.Get("downloadUrl")))));
        return Ui.Scroll(Ui.Card(s));
    }
    UIElement CatalogRelations()
    {
        var grid=Ui.GridView();grid.Columns.Add(Ui.Column("СВЯЗЬ","Relation",220));grid.Columns.Add(Ui.Column("КОД","Code",120));grid.Columns.Add(Ui.Column("НАИМЕНОВАНИЕ","Name",-3));
        var all=store.All("catalogs").ToDictionary(r=>r.Id);grid.ItemsSource=record.Links.Select(l=>new{l.Relation,l.Code,Name=all.GetValueOrDefault(l.TargetId)?.Name??"Не найдено",l.TargetId}).ToList();
        var open=Ui.Button("Открыть связанную запись",()=>{if(grid.SelectedItem==null)throw new InvalidOperationException("Выберите связь.");var id=(string)grid.SelectedItem.GetType().GetProperty("TargetId")!.GetValue(grid.SelectedItem)!;var r=store.Find(id)??throw new InvalidOperationException("Запись не найдена.");new EditorWindow(store,r){Owner=this}.ShowDialog();});
        return DataTab("Связи импортированы из карточки источника. Уровень нарушителя, способы, компоненты и меры доступны для проверки до использования в модели.",grid,open);
    }
    void EditNormativeQuestion(Question q,DataGrid grid)
    {
        var editor=new QuestionWindow(q,record.Module=="categories"?SectorCategorization.Indicator(record,q.Code):null,record.Module=="categories"?SectorCategorization.ReferenceActs(record):null,record.Module=="categories"?SectorCategorization.Acts(record).Where(a=>SectorCategorization.Has(record,a.Id)).ToList():null){Owner=this};if(editor.ShowDialog()==true){grid.Items.Refresh();summary.Text=Summary();}
    }
}
