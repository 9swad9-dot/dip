using System.Text.RegularExpressions;
namespace Kii.Core;

public sealed record WorkIssue(string Message,string RecordId="",string Module="",string Tab="",string Field="",string ControlId="",string QuestionCode="",string Filter="",string CreateModule="",string ObjectId="",string OrganizationId="");
public static class WorkIssues
{
    public static WorkIssue Field(Record source,string key,string text)=>new(text,source.Id,source.Module,Tab(source,key),key,ObjectId:source.ObjectId,OrganizationId:source.OrganizationId);
    public static string Tab(Record source,string key)=>source.Module switch{
        "objects" when key.StartsWith("form236.")||new[]{"outgoingNumber","outgoingDate","enclosures","restriction","publicNetworkConnection","publicDomainNames","publicNetworkAddresses","publicNetworkRationale"}.Contains(key)=>"Форма №236",
        "objects" when key is "categorySource" or "manualCategoryBasis" or "manualCategoryDate"=>"Категория значимости",
        "objects" when key.StartsWith("reg")=>"Применимость норм",
        "objects" when new[]{"industryObjectType","externalResources","networkProvider","networkPurpose","networkProtocols","operatorAddress","operatorComponents","operatorTaxIds","incidentTypes","organizationalMeasures","technicalMeasures"}.Contains(key)=>"Характеристики системы",
        "organizations" when new[]{"headPosition","headName","securityPosition","securityName","securityUnit","securityContact","signerPosition","signerName","signerBasis","branchTaxIds","listNumber","listDate"}.Contains(key)=>"Реквизиты документов",
        "categories" when key.StartsWith("catSector")||key.StartsWith("sector")=>"Отраслевые особенности",
        "categories" when key.StartsWith("cat")=>"Основание",
        "categories" when key=="decisionRationale"=>"Реквизиты документов",
        "threats" when new[]{"basis","developers","informationTypes","interfaces","users","externalDependencies","physicalConditions","impactObjects","adversaryRationale","vulnerabilities","conclusion","docNumber","docDate"}.Contains(key)=>"Реквизиты документов",
        "compliance" when key.StartsWith("reg")=>"Применимость норм",
        "compliance" when new[]{"reviewers","conclusion","docNumber","docDate"}.Contains(key)=>"Реквизиты документов",
        "assets" when AssetSchema.Specifications.Any(g=>g.Fields.Any(f=>f.Key==key))=>"Характеристики",
        "assets" when AssetSchema.Operations.Any(g=>g.Fields.Any(f=>f.Key==key))=>"Эксплуатация и защита",
        _=>"Основное"};
    public static WorkIssue Form(Store store,Record obj,string code,string message)
    {
        if(!Form236.Automatic(code,obj)&&obj.Fields.ContainsKey("form236."+code))return Field(obj,"form236."+code,message);
        var org=store.Find(obj.OrganizationId);
        var objectKeys=new Dictionary<string,string>{{"1.1","name"},{"1.2","address"},{"1.3","sector"},{"1.4","purpose"},{"1.5","type"},{"1.6","architecture"},{"1.7","industryObjectType"},{"1.8","externalResources"},{"3.1","network"},{"3.2","networkProvider"},{"3.3","networkPurpose"},{"3.4","networkProtocols"},{"4.1","operator"},{"4.2","operatorAddress"},{"4.3","operatorComponents"},{"4.4","operatorTaxIds"},{"7.1","incidentTypes"},{"8.1","categorySource"},{"9.1","organizationalMeasures"},{"9.2","technicalMeasures"}};
        var orgKeys=new Dictionary<string,string>{{"2.1","name"},{"2.2","legalAddress"},{"2.3","headName"},{"2.4","securityName"},{"2.5","securityContact"},{"2.6","inn"}};
        if(org!=null&&orgKeys.TryGetValue(code,out var orgKey))return Field(org,orgKey,message);
        if(code.StartsWith("5.")){
            var role=code switch{"5.1"=>"Оборудование","5.2"=>"Общесистемное ПО","5.3"=>"Прикладное ПО",_=>"Средство защиты"};var a=store.All("assets").FirstOrDefault(a=>a.ObjectId==obj.Id&&a.OrganizationId==obj.OrganizationId&&AssetSchema.Role(a)==role&&a.Status!="Архив");
            return a==null?new(message,CreateModule:"assets",ObjectId:obj.Id,OrganizationId:obj.OrganizationId):Field(a,code=="5.4"&&AssetSchema.Product(a).Length>0?"certification":"manufacturer",message);
        }
        if(code.StartsWith("6.")||code is "8.2" or "8.3"){
            var module=code.StartsWith("6.")?"threats":"categories";var process=Form236.Process(store,obj,module);
            if(process==null)return new(message,CreateModule:module,ObjectId:obj.Id,OrganizationId:obj.OrganizationId);
            return code.StartsWith("6.")?new(message,process.Id,module,code=="6.1"?"Основное":"Сценарии угроз",code=="6.1"?"adversary":""):new(message,process.Id,module,"Опросный лист");
        }
        return objectKeys.TryGetValue(code,out var key)?Field(obj,key,message):Field(obj,"form236."+code,message);
    }
    public static void Populate(Store store,Record? obj,ReportData report)
    {
        if(obj==null){foreach(var message in report.Issues.Where(m=>!report.NavigationIssues.Any(i=>i.Message==m)))report.NavigationIssues.Add(new(message,report.OrganizationId,"organizations","Реквизиты документов"));return;}
        var module=report.Type=="Акт категорирования"||report.Type is "Сведения об объекте КИИ" or "Сопроводительное письмо"?"categories":report.Type=="Модель угроз"?"threats":"compliance";
        var process=Form236.Process(store,obj,module);var org=store.Find(obj.OrganizationId);
        if(process!=null&&!(ObjectCategorization.Manual(obj)&&report.Type is "Сведения об объекте КИИ" or "Сопроводительное письмо")){
            foreach(var c in process.Controls){var problems=new List<string>();if(c.State=="Не оценено")problems.Add("не оценено");if(string.IsNullOrWhiteSpace(c.Evidence))problems.Add("нет обоснования / подтверждения");problems.AddRange(EvidenceLibrary.Issues(store,process,c));if(problems.Count>0)Add(new(c.Code+": "+string.Join("; ",problems),process.Id,module,"Проверка мер",ControlId:c.Id));}
            foreach(var q in process.Questions.Where(q=>q.Answer=="Не оценено"||q.Rationale.Trim().Length==0||q.SectorNeedsReview))Add(new(q.Code+": "+(q.SectorNeedsReview?"повторно проверьте отраслевой расчёт":q.Answer=="Не оценено"?"оцените показатель":"укажите обоснование"),process.Id,module,"Опросный лист",QuestionCode:q.Code));
        }
        foreach(var message in report.Issues.Where(m=>!report.NavigationIssues.Any(i=>i.Message==m)).ToList()){
            var form=Regex.Match(message,@"пункт (\d+\.\d+)");if(form.Success){report.NavigationIssues.Add(Form(store,obj,form.Groups[1].Value,message));continue;}
            var named=Modules.All.FirstOrDefault(m=>message.Contains("«"+m.Title+"»"));if(named!=null){var r=Form236.Process(store,obj,named.Key);report.NavigationIssues.Add(r==null?new(message,CreateModule:named.Key,ObjectId:obj.Id,OrganizationId:obj.OrganizationId):new(message,r.Id,r.Module,"Основное"));continue;}
            if(message.StartsWith("Организация:")&&org!=null){var key=message.Contains("КПП")?"kpp":message.Contains("ИНН")?"inn":message.Contains("ФИО подписанта")?(org.Get("signerName").Length>0?"signerName":"headName"):message.Contains("должность подписанта")?(org.Get("signerPosition").Length>0?"signerPosition":"headPosition"):"";report.NavigationIssues.Add(Field(org,key,message));continue;}
            if(message.Contains("номер документа")||message.Contains("дата документа")){report.NavigationIssues.Add(process==null?new(message,CreateModule:module,ObjectId:obj.Id,OrganizationId:obj.OrganizationId):Field(process,module=="categories"?(message.Contains("номер")?"actNumber":"actDate"):(message.Contains("номер")?"docNumber":"docDate"),message));continue;}
            report.NavigationIssues.Add(process!=null?new(message,process.Id,module,message.Contains("мер")?"Проверка мер":message.Contains("отрасл")?"Отраслевые особенности":"Основное"):new(message,obj.Id,"objects","Основное"));
        }
        void Add(WorkIssue issue){if(!report.Issues.Contains(issue.Message))report.Issues.Add(issue.Message);report.NavigationIssues.Add(issue);}
    }
}
