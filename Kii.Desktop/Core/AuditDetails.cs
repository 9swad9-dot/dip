using System.Text.Json;
namespace Kii.Core;

public sealed record FieldChange(string Field,string Before,string After);
public static class AuditDetails
{
    static readonly Dictionary<string,string> Labels=new(){["Name"]="Наименование",["Status"]="Статус",["Organization"]="Организация",["OrganizationId"]="Организация (ID)",["Owner"]="Ответственный",["Type"]="Тип",["Category"]="Категория",["Description"]="Описание",["Due"]="Срок",["ObjectId"]="Система (ID)",["State"]="Состояние",["Evidence"]="Подтверждение",["Recommendation"]="Мероприятия",["Answer"]="Результат",["Value"]="Фактическое значение",["Rationale"]="Обоснование",["SectorData"]="Отраслевые исходные данные",["SectorCalculation"]="Отраслевой расчёт",["headName"]="ФИО руководителя",["headPosition"]="Должность руководителя",["securityName"]="Ответственный за безопасность",["inn"]="ИНН",["kpp"]="КПП",["address"]="Адрес",["purpose"]="Назначение",["architecture"]="Архитектура",["sector"]="Сфера",["regGis"]="Статус ИС",["regPd"]="Персональные данные",["regPdLevel"]="Уровень защищённости ПДн",["version"]="Версия документа",["validUntil"]="Действует по",["signedDate"]="Дата подписания",["sentDate"]="Дата направления",["receivedDate"]="Дата получения",["reviewNote"]="Заключение согласующего"};
    static string Label(string key)=>Labels.GetValueOrDefault(key,AssetSchema.Fields.FirstOrDefault(f=>f.Key==key)?.Label??key);
    public static List<FieldChange> Changes(Audit audit)
    {
        try{using var doc=JsonDocument.Parse(audit.Details);var root=doc.RootElement;if(root.ValueKind!=JsonValueKind.Object)return [new("Сведения","",root.ToString())];if(root.TryGetProperty("Change",out var change))root=change;
            if(!root.TryGetProperty("Before",out var before)||!root.TryGetProperty("After",out var after))return [new("Событие","",root.TryGetProperty("Text",out var text)?text.GetString()??"":audit.Action)];
            var old=Flatten(before);var next=Flatten(after);return old.Keys.Union(next.Keys).Where(k=>old.GetValueOrDefault(k,"")!=next.GetValueOrDefault(k,"")).Select(k=>new FieldChange(k,old.GetValueOrDefault(k,"—"),next.GetValueOrDefault(k,"—"))).ToList();
        }catch(JsonException){return [new("Сведения","",audit.Details)];}
    }
    static Dictionary<string,string> Flatten(JsonElement record)
    {
        var output=new Dictionary<string,string>();if(record.ValueKind!=JsonValueKind.Object)return output;
        foreach(var p in record.EnumerateObject()){
            if(p.Name is "Updated" or "Created" or "ComplianceHistory" or "ComplianceArchive" or "ComplianceInputs")continue;
            if(p.Name=="Fields"){foreach(var f in p.Value.EnumerateObject()){if(f.Name.Contains("Snapshot")||f.Name.Contains("History")||f.Name.Contains("Fingerprint")||f.Name=="previousComplianceControls")continue;output[Label(f.Name)]=f.Value.ToString();}continue;}
            if(p.Value.ValueKind==JsonValueKind.Array){foreach(var item in p.Value.EnumerateArray()){
                var name=item.TryGetProperty("Code",out var code)&&code.GetString()?.Length>0?code.ToString():item.TryGetProperty("Name",out var n)?n.ToString():item.TryGetProperty("Id",out var id)?id.ToString():item.TryGetProperty("Text",out var text)?text.ToString():"Запись";
                string group=p.Name switch{"Controls"=>"Мера", "Questions"=>"Показатель","Scenarios"=>"Сценарий","Attachments"=>"Вложение","Comments"=>"Заметка",_=>p.Name};
                foreach(var field in item.EnumerateObject().Where(f=>f.Name is not "Id" and not "SourceUrl" and not "SourceSha256" and not "Requirements")){var value=field.Value.ValueKind==JsonValueKind.Array?"Элементов: "+field.Value.GetArrayLength():field.Value.ValueKind==JsonValueKind.Object?"Расчёт / снимок сохранён":field.Value.ToString();output[group+" · "+name+" / "+Label(field.Name)]=value;}
            }continue;}
            output[Label(p.Name)]=p.Value.ToString();
        }return output;
    }
}
