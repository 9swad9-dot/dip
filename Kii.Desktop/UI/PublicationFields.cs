using System.Windows;
using System.Windows.Controls;
using Kii.Core;
namespace Kii.UI;

public sealed partial class EditorWindow
{
    UIElement PublicationFields()
    {
        var panel=Ui.Stack();
        if(record.Module=="organizations"){
            panel.Children.Add(Ui.Text("Реквизиты организации для форм и подписей",19,bold:true));panel.Children.Add(Ui.Gap(16));
            var left=Ui.Stack(F("Должность руководителя *","headPosition"),F("ФИО руководителя *","headName"),F("Должность ответственного за безопасность *","securityPosition"),F("ФИО ответственного за безопасность *","securityName"),F("Ответственное подразделение","securityUnit"),F("Должность и ФИО контактного специалиста *","securityContact",true),F("ИНН и КПП обособленных подразделений","branchTaxIds",true));
            var right=Ui.Stack(F("Должность подписанта, если подписывает уполномоченное лицо","signerPosition"),F("ФИО подписанта, если подписывает уполномоченное лицо","signerName"),F("Основание полномочий подписанта","signerBasis",true),F("Номер перечня объектов","listNumber"),D("Дата перечня объектов","listDate"),Ui.Text("Если подписант не указан отдельно, используется руководитель. Подпись и печать проставляются после печати документа. Телефон, email и адреса заполняются на вкладке «Основное».",12,"#748E95"));
            panel.Children.Add(Ui.Columns(Ui.Card(left),Ui.Card(right)));return Ui.Scroll(panel);
        }
        if(record.Module=="objects"){
            panel.Children.Add(Ui.Text("Сведения по приказу ФСТЭК №236 · редакция 11.07.2025",19,bold:true));panel.Children.Add(Ui.Gap(10));panel.Children.Add(Ui.Text("Все 34 пункта формы. Основные сведения об объекте и реквизиты субъекта подставляются из карточек. В остальных пунктах можно уточнить сводные сведения; если они неприменимы, укажите это с обоснованием. Пустое поле не считается подтверждением отсутствия сведений.",12,"#748E95"));panel.Children.Add(Ui.Gap(16));
            panel.Children.Add(Ui.Card(Ui.Columns(Ui.Stack(F("Исходящий номер *","outgoingNumber"),D("Дата исходящего документа *","outgoingDate")),Ui.Stack(F("Ограничительная пометка / гриф при необходимости","restriction"),F("Состав приложений, число листов и реквизиты носителя для сопроводительного письма","enclosures",true)))));
            panel.Children.Add(Ui.Gap(16));panel.Children.Add(Ui.Card(Ui.Stack(Ui.Text("Сети общего пользования — п.17к ПП №127",16,bold:true),Choice("Взаимодействие с сетями общего пользования / Интернет",["Не определено","Нет","Да"],record.Get("publicNetworkConnection","Не определено"),v=>record.Fields["publicNetworkConnection"]=v),F("Доменные имена / основание их отсутствия","publicDomainNames",true),F("Сетевые адреса объекта","publicNetworkAddresses",true),F("Если взаимодействия нет: обоснование","publicNetworkRationale",true),Ui.Text("Сведения включаются отдельным дополнением к форме №236. Пункт 1.8 формы относится к внешним вычислительным ресурсам и не заменяет эти сведения.",12,"#748E95"))));
            var values=Form236.Values(store,record);
            for(int section=1;section<=9;section++){
                panel.Children.Add(Ui.Gap(20));panel.Children.Add(Ui.Text(section+". "+Form236.Sections[section-1],16,bold:true));panel.Children.Add(Ui.Gap(12));
                foreach(var item in Form236.Items.Where(i=>i.Code.StartsWith(section+"."))){
                    var box=new TextBox{Tag="field:form236."+item.Code,Text=values[item.Code],AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,MinHeight=80,MaxHeight=220,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,IsReadOnly=Form236.Automatic(item.Code,record)};
                    if(!Form236.Automatic(item.Code,record)){
                        var key="form236."+item.Code;var initial=values[item.Code];readers.Add(()=>{if(record.Fields.ContainsKey(key)||box.Text.Trim()!=initial)record.Fields[key]=box.Text.Trim();});
                        var reset=Ui.Button("Из карточек",()=>Attempt(()=>{Pull();record.Fields.Remove(key);Build();}));reset.Margin=new Thickness(0,0,0,12);panel.Children.Add(Ui.Field(item.Code+". "+item.Label,box));panel.Children.Add(reset);
                    }else panel.Children.Add(Ui.Field(item.Code+". "+item.Label+" · из карточек",box));
                }
            }return Ui.Scroll(Ui.Card(panel));
        }
        panel.Children.Add(Ui.Text("Подготовка документа к подписанию",19,bold:true));panel.Children.Add(Ui.Gap(16));
        if(record.Module=="categories")panel.Children.Add(F("Обоснование итогового решения комиссии *","decisionRationale",true));
        else{
            panel.Children.Add(Ui.Columns(F("Номер документа *","docNumber"),D("Дата документа *","docDate")));
            if(record.Module=="threats"){
                foreach(var field in new[]{("Основание разработки и нормативные документы *","basis"),("Разработчики и экспертная группа, по одному участнику в строке *","developers"),("Виды информации, правовой режим, цели обработки *","informationTypes"),("Внешние интерфейсы и взаимодействующие системы *","interfaces"),("Группы пользователей и полномочия *","users"),("ЦОД, облака, внешние поставщики и зависимости *","externalDependencies"),("Физические условия размещения *","physicalConditions"),("Объекты воздействия и их интерфейсы *","impactObjects"),("Возможности, мотивация и основания выбора нарушителей *","adversaryRationale"),("Уязвимости и предпосылки реализации угроз *","vulnerabilities"),("Выводы и порядок актуализации модели *","conclusion")})panel.Children.Add(F(field.Item1,field.Item2,true));
                panel.Children.Add(Ui.Text("Границы, допущения, нарушители, последствия и описание системы защиты заполняются на вкладке «Основное»; сценарии и их актуальность — на вкладке «Сценарии угроз».",12,"#748E95"));
            }else{
                panel.Children.Add(F("Эксперты проверки, по одному участнику в строке *","reviewers",true));panel.Children.Add(F("Заключение по результатам проверки *","conclusion",true));panel.Children.Add(Ui.Text("Основание, область и методы проверки заполняются на вкладке «Основное». Для плана устранения у каждой невыполненной меры должна быть задача с исполнителем и сроком.",12,"#748E95"));
            }
        }
        return Ui.Scroll(Ui.Card(panel));
    }
}
