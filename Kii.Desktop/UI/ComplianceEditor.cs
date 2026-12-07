using System.Windows;
using System.Windows.Controls;
using Kii.Core;
using System.Text.Json;

namespace Kii.UI;

public sealed partial class EditorWindow
{
    UIElement ComplianceApplicability()
    {
        if(ComplianceSelection.Automatic(record))return AutomaticCompliance();
        var left=Ui.Stack(Ui.Text("Признаки системы",18,bold:true),Ui.Gap(14));
        var right=Ui.Stack(Ui.Text("Основания и область проверки",18,bold:true),Ui.Gap(14));
        left.Children.Add(ChoiceField("Статус ИС / инфраструктуры *","regGis",ComplianceProfiles.GisKinds,"Не определено"));
        left.Children.Add(ChoiceField("Класс защищённости ИС по №117","regGisClass",["1","2","3"]));
        left.Children.Add(ChoiceField("Обрабатываются персональные данные *","regPd",ComplianceProfiles.YesNo,"Не определено"));
        left.Children.Add(ChoiceField("Уровень защищённости ПДн по ПП №1119","regPdLevel",["1","2","3","4"]));
        left.Children.Add(ChoiceField("АСУ ТП опасного / критически важного объекта; решение о защите по №31 *","regAsutp",ComplianceProfiles.YesNo,"Не определено"));
        left.Children.Add(ChoiceField("Класс АСУ ТП по №31 (для незначимого объекта)","regAsutpClass",["1","2","3"]));
        left.Children.Add(ChoiceField("Необходима криптографическая защита *","regCrypto",ComplianceProfiles.YesNo,"Не определено"));
        left.Children.Add(ChoiceField("Требуемый класс СКЗИ по модели нарушителя","regCryptoClass",["Не определён","КС1","КС2","КС3","КВ","КА"]));
        left.Children.Add(ChoiceField("Платформа целевых узлов для подбора СЗИ","regProtectionOs",["Не определено","Windows","Linux","Windows и Linux","Аврора","Другая платформа"]));
        left.Children.Add(ChoiceField("Необходима / проводится аттестация *","regAttestation",ComplianceProfiles.YesNo,"Не определено"));
        left.Children.Add(ChoiceField("Устанавливаются средства ГосСОПКА / ППКА *","regSopkaTools",ComplianceProfiles.YesNo,"Не определено"));
        right.Children.Add(F("Решение о применимости, классификации и уровне ПДн *","regRationale",true));
        right.Children.Add(F("Отраслевые и специальные требования: перечень / результат проверки их отсутствия *","regAdditionalScope",true));
        right.Children.Add(Ui.Text("Тип ИС, АСУ или ИТКС сам по себе не определяет применимость. Классы и уровни укажите на основании утверждённых решений. ГИС: №117 и методический документ 12.04.2026; ПДн в ГИС — п.7 №21 отсылает к требованиям ГИС. Для остальных ИСПДн применяется №21. Значимая АСУ ТП оценивается по №239 и №235 вместо базового набора №31.",12,"#748E95"));
        right.Children.Add(Ui.Gap(14));
        right.Children.Add(Ui.Text("Редакции проверены на 03.12.2026. №17 и ФСБ №524 / №117 заменены действующими нормами. Будущие изменения п.32 №117 и №235 с 01.03.2027 в текущий набор не включены. Процент выполнения мер — рабочий показатель; это не нормативный Кзи или Узи.",12,"#748E95"));
        if(record.Module=="objects")right.Children.Add(Ui.Text("Новые оценки используют эти признаки автоматически. Сохранение карточки обновляет открытые автоматические оценки; завершённые документы сохраняют свой состав. Для ГИС аттестация включается автоматически.",12,"#24796A",true));
        if(record.Module=="compliance"){
            right.Children.Add(Ui.Button("Подбирать по карточке объекта",()=>Attempt(()=>{
                Pull();var candidate=record.Clone();candidate.Fields["regSelectionMode"]="Object";ComplianceSelection.Sync(store,candidate,force:true);
                var reset=candidate.Controls.Count(c=>record.Controls.Any(old=>old.Id==c.Id&&old.State!="Не оценено"&&c.State=="Не оценено"));
                if(!Ui.Confirm($"Использовать признаки карточки объекта для этой оценки?\n\nПроверок: {candidate.Controls.Count}. Для повторной оценки: {reset}. При изменении карточки набор будет обновляться автоматически.\nПодтверждения по неизменным требованиям сохраняются. Недостающие сведения будут показаны в оценке."))return;
                record=candidate;Build();
            }),true));
            right.Children.Add(Ui.Gap(14));
            right.Children.Add(Ui.Gap(18));
            right.Children.Add(Ui.Button("Взять признаки из карточки объекта",()=>Attempt(()=>{
                Pull();var obj=store.Find(record.ObjectId)??throw new InvalidOperationException("Выберите объект.");ComplianceProfiles.CopySettings(obj,record);Build();
            })));
            right.Children.Add(Ui.Gap(10));right.Children.Add(Ui.Button("Сформировать / обновить общий набор",()=>Attempt(()=>{
                Pull();var candidate=record.Clone();ComplianceProfiles.Apply(store,candidate);
                int sources=candidate.Controls.Sum(c=>c.Requirements.Count),groups=candidate.Controls.Count;
                int reset=candidate.Controls.Count(c=>record.Controls.Any(old=>old.Id==c.Id&&old.State!="Не оценено"&&c.State=="Не оценено"));
                if(!Ui.Confirm($"Нормативных оснований: {sources}. Общих проверок: {groups}.\n\nИзменённые проверки для повторной оценки: {reset}. Подтверждения и задачи по сохранившимся проверкам сохранятся. Прежний набор будет сохранён в карточке и истории после сохранения.\n\nПрименить набор?"))return;
                record=candidate;Build();
            }),true));
            right.Children.Add(Ui.Gap(14));right.Children.Add(Ui.Text(ComplianceProfiles.IsUnified(record)?"Общий набор: "+record.Controls.Count+" проверок / "+record.Controls.Sum(c=>c.Requirements.Count)+" нормативных оснований.\n"+record.Get("profile"):"Сейчас используется отдельная оценка №239. Заполните признаки и сформируйте общий набор.",12,"#24796A",true));
            if(ComplianceProfiles.IsUnified(record)){
                right.Children.Add(Ui.Gap(12));right.Children.Add(Ui.Button("Дополнить требованиями из нормативной базы…",()=>Attempt(()=>{
                    Pull();var choices=ComplianceProfiles.Pack.Requirements.Select(r=>new Record{Id=r.Id,Module="catalogs",Name=r.Name,Description=r.Text,Type="Мера защиты",Category=ComplianceProfiles.SourceTitle(r.SourceId),Fields=new(){{"code",r.Id},{"edition",ComplianceProfiles.Pack.Sources.Single(s=>s.Id==r.SourceId).Edition}}}).Concat(ReferenceCatalogs.Pack.Records.Where(r=>r.Get("namespace")=="FSTEC239").Select(r=>{var clone=r.Clone();clone.Fields["code"]="239:"+r.Code;return clone;})).ToList();
                    var selected=JsonSerializer.Deserialize<List<string>>(record.Get("regAdditionalRequirements","[]"))??new();
                    var picker=new CatalogPicker("Дополнение по модели угроз и специальным условиям (базовые меры сохраняются)",choices,selected){Owner=this};if(picker.ShowDialog()!=true)return;
                    var candidate=record.Clone();candidate.Fields["regAdditionalRequirements"]=JsonSerializer.Serialize(picker.Codes);ComplianceProfiles.Apply(store,candidate);record=candidate;Build();
                })));
            }
        }
        var body=Ui.Stack(Ui.Columns(Ui.Card(left),Ui.Card(right)));
        if(record.Module=="compliance"&&ComplianceProfiles.IsUnified(record)){body.Children.Add(Ui.Gap(18));body.Children.Add(DecisionCards());}
        return Ui.Scroll(body);
    }
    UIElement AutomaticCompliance()
    {
        var obj=store.Find(record.ObjectId);
        var body=Ui.Stack(Ui.Text("Автоматический подбор по карточке объекта",20,bold:true),Ui.Gap(10),Ui.Text("Приказы и базовые требования определяются по категории КИИ, статусу ИС, классам, обработке ПДн, СКЗИ, аттестации и средствам ГосСОПКА. Общие проверки объединены с сохранением всех нормативных оснований.",12,"#748E95"),Ui.Gap(16));
        body.Children.Add(Ui.Text(obj==null?"Сначала выберите объект на вкладке «Основное».":"Источник: "+obj.Name+" · "+obj.Organization,13,bold:true));
        body.Children.Add(Ui.Gap(12));
        if(!locked){
            var actions=new WrapPanel();
            actions.Children.Add(Ui.Button("Сохранить и открыть карточку объекта",()=>Attempt(()=>{
                Save(close:false);var source=store.Find(record.ObjectId)??throw new InvalidOperationException("Выберите объект.");
                var editor=new EditorWindow(store,source){Owner=this};editor.ShowDialog();
                record=store.Find(record.Id)!.Clone();ComplianceSelection.Sync(store,record);Build();
            }),true));
            actions.Children.Add(Ui.Button("Обновить из карточки",()=>Attempt(()=>{Pull();ComplianceSelection.Sync(store,record,force:true);Build();})));
            actions.Children.Add(Ui.Button("Дополнить требованиями…",AddAutomaticRequirements));
            foreach(FrameworkElement action in actions.Children)action.Margin=new Thickness(0,0,10,8);body.Children.Add(actions);
        }
        if(obj!=null&&locked&&record.Get("regAutoObjectFingerprint")!=ComplianceSelection.ObjectFingerprint(obj)){
            body.Children.Add(Ui.Gap(12));body.Children.Add(Ui.Text("После завершения оценки карточка объекта изменилась. Ниже сохранено решение на дату оценки. Для актуального набора создайте новую оценку или верните эту в работу.",13,"#AB6D24",true));
        }
        body.Children.Add(Ui.Gap(14));
        body.Children.Add(Ui.Text(record.Get("regAutoPending").Length>0?"Подбор не завершён. Заполните в карточке объекта:\n"+record.Get("regAutoPending"):"Подбор завершён: "+record.Controls.Count+" общих проверок / "+record.Controls.Sum(c=>c.Requirements.Count)+" нормативных оснований.",13,record.Get("regAutoPending").Length>0?"#AB6D24":"#24796A",true));
        body.Children.Add(Ui.Gap(12));body.Children.Add(Ui.Text("Решение о применимости и классификации: "+record.Get("regRationale","Не указано")+"\nОтраслевые и специальные требования: "+record.Get("regAdditionalScope","Не указано"),12,"#748E95"));
        if(ComplianceChanges.History(record).LastOrDefault() is {} last){
            body.Children.Add(Ui.Gap(14));body.Children.Add(Ui.Text("Изменение набора от "+last.Date.ToString("dd.MM.yyyy HH:mm")+" · "+last.Summary,12,"#24796A",true));
            body.Children.Add(Ui.Gap(8));body.Children.Add(Ui.Button("Посмотреть изменения и сохранённые подтверждения",()=>tabs.SelectedItem=tabs.Items.OfType<TabItem>().First(t=>t.Header?.ToString()=="Изменения требований")));
        }
        body.Children.Add(Ui.Gap(18));body.Children.Add(DecisionCards());return Ui.Scroll(Ui.Card(body));
    }
    void AddAutomaticRequirements()=>Attempt(()=>{
        Pull();var choices=ComplianceProfiles.Pack.Requirements.Select(r=>new Record{Id=r.Id,Module="catalogs",Name=r.Name,Description=r.Text,Type="Мера защиты",Category=ComplianceProfiles.SourceTitle(r.SourceId),Fields=new(){{"code",r.Id}}}).Concat(ReferenceCatalogs.Pack.Records.Where(r=>r.Get("namespace")=="FSTEC239").Select(r=>{var clone=r.Clone();clone.Fields["code"]="239:"+r.Code;return clone;})).ToList();
        var selected=JsonSerializer.Deserialize<List<string>>(record.Get("regAdditionalRequirements","[]"))??new();
        var picker=new CatalogPicker("Дополнение по модели угроз и специальным условиям (базовые меры сохраняются)",choices,selected){Owner=this};if(picker.ShowDialog()!=true)return;
        record.Fields["regAdditionalRequirements"]=JsonSerializer.Serialize(picker.Codes);ComplianceSelection.Sync(store,record,force:true);Build();
    });
    UIElement DecisionCards()
    {
        var obj=store.Find(record.ObjectId);var panel=Ui.Stack(Ui.Text("Почему применяются нормативные документы",18,bold:true),Ui.Gap(12));
        if(obj==null)return panel;
        var decisions=ComplianceSelection.Snapshot(obj,record);
        var excluded=new List<FrameworkElement>();
        if(decisions.Any(d=>!d.Selected&&d.Ready&&d.Clauses==0)){
            var toggle=new CheckBox{Content="Показать неприменимые документы и причины исключения",Margin=new Thickness(0,0,0,12)};
            toggle.Checked+=(_,_)=>excluded.ForEach(c=>c.Visibility=Visibility.Visible);toggle.Unchecked+=(_,_)=>excluded.ForEach(c=>c.Visibility=Visibility.Collapsed);panel.Children.Add(toggle);
        }
        foreach(var d in decisions){
            var text=Ui.Stack(Ui.Text(d.Title+" · "+d.Status,14,d.Status=="Нужны сведения"?"#AB6D24":d.Selected?"#24796A":"#748E95",true),Ui.Gap(6),Ui.Text(d.Reason,13),Ui.Gap(6),Ui.Text(d.Facts,12,"#748E95"),Ui.Gap(6),Ui.Text(d.Basis,12,"#748E95"),Ui.Gap(6),Ui.Text($"В наборе: {d.Clauses} нормативных оснований / {d.Checks} общих проверок",11,"#748E95"));
            var card=Ui.Card(text,16);card.Margin=new Thickness(0,0,0,10);
            if(!d.Selected&&d.Ready&&d.Clauses==0){card.Visibility=Visibility.Collapsed;excluded.Add(card);}panel.Children.Add(card);
        }
        return panel;
    }
    UIElement ComplianceSources()=>new NormativeLibraryView(record,initialArea:"Оценка соответствия");
}
