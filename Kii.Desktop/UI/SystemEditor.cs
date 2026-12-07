using System.Windows;
using System.Windows.Controls;
using Kii.Core;

namespace Kii.UI;

public sealed partial class EditorWindow
{
    UIElement SystemSpecifications()
    {
        var panel=Ui.Stack(Ui.Text("Сведения об ИС, АСУ или ИТКС",20,bold:true),Ui.Gap(10),Ui.Text("Заполните применимые характеристики. Группы для разных видов систем можно раскрывать независимо; дополнительные сведения сохраняются в свободном поле.",12,"#748E95"),Ui.Gap(18));
        panel.Children.Add(Industry360Fields());panel.Children.Add(Ui.Gap(18));
        void Group(string title,bool opened,params (string Name,string Key,bool Long)[] fields){var body=Ui.Stack();foreach(var f in fields)body.Children.Add(F(f.Name,f.Key,f.Long));panel.Children.Add(new Expander{Header=title,IsExpanded=opened,Content=Ui.Card(body),Margin=new Thickness(0,0,0,14)});}
        Group("Общие характеристики",true,("Регистрационный / инвентарный номер системы","systemNumber",false),("Границы системы, сегменты и площадки","systemBoundaries",true),("Функции и предоставляемые сервисы","systemFunctions",true),("Размещение: собственная инфраструктура, облако, гибрид","systemDeployment",false),("Количество пользователей","systemUsersCount",false),("Количество узлов / компонентов","systemNodesCount",false),("Категории пользователей и режим эксплуатации","systemUsers",true),("Разработчик, поставщик и сопровождение","systemSupport",true),("Документация, договоры и условия лицензирования","systemDocumentation",true));
        Group("Информационная система",record.Type=="ИС",("Виды обрабатываемой информации и ограничения доступа","systemInformation",true),("Источники данных и информационные потоки","systemDataFlows",true),("Прикладные подсистемы и программные платформы","systemSoftware",true),("СУБД, базы данных и хранилища","systemDatabases",true),("Интеграции, API, внешние сервисы","systemIntegrations",true));
        Group("АСУ и промышленная автоматизация",record.Type=="АСУ",("Управляемый технологический процесс и производственный объект","asuTechnology",true),("Уровни управления, функции контроля и регулирования","asuLevels",true),("ПЛК, контроллеры, SCADA, АРМ операторов","asuComponents",true),("Промышленные протоколы и каналы взаимодействия","asuProtocols",true),("Технологические ограничения, безопасность и аварийные режимы","asuSafety",true));
        Group("Информационно-телекоммуникационная сеть",record.Type=="ИТКС",("Назначение сети, охват и топология","networkTopology",true),("Узлы, сегменты, зоны доверия и маршрутизация","networkSegments",true),("Каналы, среды передачи и пропускная способность","networkChannels",true),("Адресация, VLAN, протоколы и сетевые сервисы","networkAddressing",true),("Операторы связи, внешние подключения и межсетевое взаимодействие","networkConnections",true));
        Group("Эксплуатация, устойчивость и защита",false,("Резервирование, резервное копирование и восстановление","systemRecovery",true),("Мониторинг, журналирование и реагирование","systemMonitoring",true),("Удалённый доступ и обслуживание подрядчиками","systemRemoteAccess",true),("Организационные и технические меры защиты","systemSecurity",true),("Дополнительные характеристики: название, значение, единица, примечание","systemProperties",true));
        return Ui.Scroll(panel);
    }
    sealed record CategoryProcessChoice(string Id,string Name){public override string ToString()=>Name;}
    UIElement CategorySelection()
    {
        var source=new ComboBox{ItemsSource=new[]{"Вручную","По завершённому категорированию"},SelectedIndex=ObjectCategorization.Manual(record)||record.Get("categorySource").Length==0&&record.Get("categoryProcessId").Length==0&&record.Category.Length>0?0:1};
        var category=new ComboBox{ItemsSource=new[]{"Не определена","I","II","III","Без категории"},SelectedItem=record.Get("manualCategory",record.Category).Length>0?record.Get("manualCategory",record.Category):"Не определена"};
        var choices=new[]{new CategoryProcessChoice("","Последний завершённый процесс этого объекта")}.Concat(ObjectCategorization.Completed(store,record).Select(p=>new CategoryProcessChoice(p.Id,p.Name+" · "+p.Category+" · "+p.UpdatedText))).ToList();
        var process=new ComboBox{ItemsSource=choices,DisplayMemberPath="Name",SelectedValuePath="Id",SelectedValue=record.Get("categoryProcessPinned")=="Да"?record.Get("categoryProcessId"):""};
        var manualPanel=Ui.Stack(Ui.Field("Категория при ручном вводе",category),F("Основание ручной категории: решение, акт, номер и ссылка на документ","manualCategoryBasis",true),D("Дата ручного решения","manualCategoryDate"));
        void State(){category.IsEnabled=source.SelectedIndex==0;process.IsEnabled=source.SelectedIndex==1;manualPanel.Visibility=source.SelectedIndex==0?Visibility.Visible:Visibility.Collapsed;}source.SelectionChanged+=(_,_)=>State();State();
        readers.Add(()=>{record.Fields["categorySource"]=source.SelectedIndex==0?"Manual":"Process";record.Fields["manualCategory"]=category.SelectedItem?.ToString()=="Не определена"?"":category.SelectedItem?.ToString()??"";if(source.SelectedIndex==1){var id=process.SelectedValue?.ToString()??"";record.Fields["categoryProcessPinned"]=id.Length>0?"Да":"Нет";if(id.Length>0)record.Fields["categoryProcessId"]=id;else record.Fields.Remove("categoryProcessId");}});
        var panel=Ui.Stack(Ui.Text("Категория значимости и источник решения",20,bold:true),Ui.Gap(12),Ui.Text("Ручное значение сохраняется до изменения пользователем. Завершение другого процесса его не заменяет. При выборе конкретного завершённого процесса используется именно его результат; вариант «Последний» принимает новые завершённые решения автоматически.",13,"#748E95"),Ui.Gap(18),Ui.Field("Источник категории",source),Ui.Field("Завершённое категорирование",process),manualPanel,Ui.Gap(10),Ui.Text("Присвоение ручной категории помечает систему как подлежащую категорированию. Смена категории обновляет открытые автоматические оценки; прежние подтверждения сохраняются, затронутые требования направляются на повторную проверку. Для формы №236 при ручном источнике заполняются фактические показатели и обоснования в пунктах 8.2 и 8.3.",12,"#748E95"),Ui.Gap(18),Ui.Text("Текущая категория: "+record.CategoryText+" · "+ObjectCategorization.SourceText(record),14,"#24796A",true));
        return Ui.Scroll(Ui.Card(panel));
    }
}
