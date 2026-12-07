using System.Windows;
using System.Windows.Controls;
using Kii.Core;

namespace Kii.UI;

public sealed partial class EditorWindow
{
    UIElement CategorizationSectors()
    {
        var obj=store.Find(record.ObjectId);
        var panel=Ui.Stack(Ui.Text("Отраслевые особенности категорирования",20,bold:true),Ui.Gap(10),Ui.Text("ПП №127 применяется совместно с утверждёнными Правительством отраслевыми особенностями. Подбор проверен "+SectorCategorization.Pack.CheckedOn+". Проекты и методические рекомендации не подменяют постановления.",12,"#748E95"),Ui.Gap(14));
        if(obj==null){panel.Children.Add(Ui.Text("Сначала выберите систему в разделе «Основное»."));return Ui.Scroll(panel);}
        panel.Children.Add(Ui.Text("По карточке системы и типовому объекту: "+string.Join("; ",SectorCategorization.ObjectSpheres(obj)),14,bold:true));
        var extras=record.Get("catSectorExtraSpheres").Split('|',StringSplitOptions.RemoveEmptyEntries).ToHashSet();
        var additional=new WrapPanel();
        foreach(var sphere in SectorCategorization.Spheres.Where(s=>!SectorCategorization.ObjectSpheres(obj).Contains(SectorCategorization.Normalize(s)))){
            var box=new CheckBox{Content=sphere,IsChecked=extras.Contains(sphere),Margin=new Thickness(0,8,18,8),IsEnabled=!locked};
            box.Checked+=(_,_)=>{extras.Add(sphere);record.Fields["catSectorExtraSpheres"]=string.Join('|',extras.Order());};
            box.Unchecked+=(_,_)=>{extras.Remove(sphere);record.Fields["catSectorExtraSpheres"]=string.Join('|',extras.Order());};additional.Children.Add(box);
        }
        panel.Children.Add(Ui.Gap(12));panel.Children.Add(Ui.Text("Дополнительные сферы функционирования объекта (выбираются комиссией)",12,bold:true));panel.Children.Add(additional);
        panel.Children.Add(Ui.Gap(12));
        var refresh=Ui.Button("Обновить подбор по сферам",()=>Attempt(()=>{Pull();record.Fields["catSectorObjectSpheres"]=string.Join('|',SectorCategorization.ObjectSpheres(obj));Build();}));refresh.IsEnabled=!locked;panel.Children.Add(refresh);panel.Children.Add(Ui.Gap(16));
        var acts=SectorCategorization.Acts(record,obj);
        var allActs=new ComboBox{ItemsSource=SectorCategorization.Pack.Acts,DisplayMemberPath="Citation",SelectedIndex=0,MinWidth=300};
        panel.Children.Add(Ui.Row(allActs,Ui.Button("Справочник: текст и формулы",()=>{if(allActs.SelectedItem is SectorAct selected)new SectorActWindow(selected){Owner=this}.ShowDialog();})));panel.Children.Add(Ui.Gap(16));
        if(acts.Count==0)panel.Children.Add(Ui.Card(Ui.Text("Для выбранных сфер во встроенном справочнике на дату проверки утверждённые особенности не найдены. Применяется ПП №127; результат проверки и основание отсутствия особенностей заполните в разделе «Основание».",13)));
        foreach(var a in acts){
            var text=Ui.Button("Открыть текст и формулы",()=>new SectorActWindow(a){Owner=this}.ShowDialog());
            panel.Children.Add(Ui.Card(Ui.Stack(Ui.Text(a.Citation+" · "+string.Join("; ",a.Sectors),16,bold:true),Ui.Gap(8),Ui.Text(a.Clauses,12),Ui.Gap(8),Ui.Text("Исходные данные: "+a.Inputs,13),Ui.Gap(8),Ui.Text("Комиссия: "+a.Commission,13),Ui.Gap(8),Ui.Text(a.Delivery,13),Ui.Gap(12),text)));panel.Children.Add(Ui.Gap(12));
        }
        var facts=SectorCategorization.Facts(record,obj);var left=Ui.Stack();var right=Ui.Stack();int index=0;
        foreach(var f in facts){var field=Choice(f.Label,["Не определено","Нет","Да"],record.Get("catFact_"+f.Key,"Не определено"),v=>record.Fields["catFact_"+f.Key]=v);field.IsEnabled=!locked;(index++%2==0?left:right).Children.Add(field);}
        if(facts.Count>0)panel.Children.Add(Ui.Columns(Ui.Card(left),Ui.Card(right)));
        panel.Children.Add(Ui.Gap(14));
        var extraFields=Ui.Stack(acts.Count>0?F("Дополнительные исходные данные, документы и версии *","catIndustryData",true):Ui.Text("Результат проверки отсутствия отраслевых особенностей укажите на вкладке «Основание».",12));
        if(acts.Any(a=>a.Id is "402" or "4"))extraFields.Children.Add(F("Согласованные представители комиссии по отраслевому акту","catSectorCommission",true));
        if(acts.Any(a=>a.Id=="796")){extraFields.Children.Add(Choice("Категория объекта зависимости по №796 п.8",["Не определено","Нет зависимости","III","II","I"],record.Get("catSectorDependencyCategory","Не определено"),v=>record.Fields["catSectorDependencyCategory"]=v));extraFields.Children.Add(F("Обоснование зависимости / её отсутствия; источник категории","catSectorDependencyProof",true));}
        var editable=Ui.Columns(Ui.Card(Ui.Stack(F("Документы, подтверждающие признаки / статус субъекта *","catSectorFactsProof",true),F("Обоснование области действия / неприменения акта","catSectorScopeRationale",true),acts.Count>0?F("Отраслевые признаки и фактический метод расчёта *","catIndustryMethod",true):Ui.Text("Метод расчёта по самостоятельно указанному отраслевому акту заполняется на вкладке «Основание».",12))),Ui.Card(extraFields));editable.IsEnabled=!locked;panel.Children.Add(editable);
        panel.Children.Add(Ui.Gap(14));
        var apply=Ui.Button("Применить отраслевой профиль к опросному листу",()=>Attempt(()=>{Pull();SectorCategorization.Apply(store,record,obj);Build();error.Text="Профиль применён. Прежние подтверждения сохранены. Изменённые оценки проверьте через «Подробно…».";}),true);apply.IsEnabled=!locked;panel.Children.Add(apply);
        panel.Children.Add(Ui.Gap(10));panel.Children.Add(Ui.Text("Все 30 нормативных строк сохраняются. Неприменимость автоматически отмечается только для ещё не оценённых строк и только при определённых признаках. Расчёты комиссии и исходные данные заполняются через «Подробно…». При нескольких сферах сохраняются требования всех применимых актов.",12,"#748E95"));
        var grid=Ui.GridView();grid.Height=360;grid.Columns.Add(Ui.Column("ПОКАЗАТЕЛЬ","Code",110));grid.Columns.Add(Ui.Column("ПРИМЕНИМОСТЬ","State",240));grid.Columns.Add(Ui.Column("ПОЧЕМУ / ОСНОВАНИЕ","Basis",-2));grid.ItemsSource=record.Questions.Select(q=>SectorCategorization.Indicator(record,q.Code)).ToList();panel.Children.Add(Ui.Gap(14));panel.Children.Add(grid);
        panel.Children.Add(Ui.Gap(12));panel.Children.Add(Ui.Text("Сохранено предыдущих подборов: "+SectorCategorization.History(record).Count,12));
        if(SectorCategorization.History(record).Count>0)panel.Children.Add(Ui.Button("История отраслевого подбора",()=>new DetailWindow("История отраслевого подбора",new DetailField("history","Предыдущие признаки, результаты и подтверждения",SectorHistoryText(),true,ReadOnly:true)){Owner=this}.ShowDialog()));
        return Ui.Scroll(panel);
    }
    string SectorHistoryText()=>string.Join("\n\n",SectorCategorization.History(record).Select(snapshot=>{
        using var doc=System.Text.Json.JsonDocument.Parse(snapshot);var e=doc.RootElement;
        var q=System.Text.Json.JsonSerializer.Deserialize<List<Question>>(e.GetProperty("Questions").GetRawText())??[];
        var facts=System.Text.Json.JsonSerializer.Deserialize<Dictionary<string,string>>(e.GetProperty("Facts").GetString()??"{}")??[];
        return e.GetProperty("Date").GetDateTime().ToString("dd.MM.yyyy HH:mm")+" · "+e.GetProperty("Spheres").GetString()+"\n"+string.Join("\n",facts.Select(f=>f.Key+": "+f.Value))+"\n\n"+string.Join("\n",q.Select(x=>x.Code+" · "+x.Answer+" · "+x.Value+"\n"+x.Rationale+"\n"+x.SectorData+"\n"+x.SectorCalculation));
    }));
}
