namespace Kii.Core;

public static class ThreatBuilder
{
    public static int Generate(Store store,Record model)
    {
        Organizations.Validate(model,store);
        if(model.Scenarios.Any(s=>s.CatalogVersion.Length>0&&s.CatalogVersion!=ReferenceCatalogs.Pack.Version))throw new InvalidOperationException("В модели есть сценарии прежнего снимка БДУ. Создайте новый процесс для официального пакета, чтобы сохранить происхождение прежней модели.");
        var all=store.All();var catalogs=all.Where(r=>r.Module=="catalogs"&&r.Status=="Активен"&&r.Get("namespace")=="BDU2"&&r.Get("sourceNature")=="OfficialExport").ToList();
        var byId=catalogs.ToDictionary(r=>r.Id);var byCode=catalogs.ToDictionary(r=>r.Code);
        var assets=all.Where(a=>a.Module=="assets"&&a.ObjectId==model.ObjectId&&a.OrganizationId==model.OrganizationId&&a.Status!="Архив").ToList();
        if(assets.Count==0)throw new InvalidOperationException("Добавьте активы, связанные с объектом КИИ.");
        string[] Codes(string key)=>model.Get(key).Split(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);
        var adversaries=Codes("adversaryCodes");var consequences=Codes("consequenceCodes");var selectedThreats=Codes("threatCodes");
        if(adversaries.Length==0||consequences.Length==0)throw new InvalidOperationException("В области оценки выберите нарушителей и негативные последствия из справочника.");
        foreach(var code in adversaries)if(!byCode.TryGetValue(code,out var a)||a.Type!="Нарушитель")throw new InvalidOperationException("Нарушитель не найден: "+code);
        foreach(var code in consequences)if(!byCode.TryGetValue(code,out var c)||c.Type!="Последствие")throw new InvalidOperationException("Последствие не найдено: "+code);
        var allThreats=catalogs.Where(t=>t.Type=="Угроза"&&(selectedThreats.Length==0||selectedThreats.Contains(t.Code))).ToList();
        foreach(var code in selectedThreats)if(!byCode.TryGetValue(code,out var threat)||threat.Type!="Угроза")throw new InvalidOperationException("Неизвестная группа угроз: "+code);
        var generated=new List<Scenario>();
        var known=model.Scenarios.Select(s=>(s.AssetId,s.ComponentCode,s.ThreatCode,s.MethodCode,s.AdversaryCode)).ToHashSet();
        foreach(var asset in assets){
            var selectedMethods=asset.Get("bduMethodCodes").Split(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);
            if(selectedMethods.Length==0)throw new InvalidOperationException("Для актива «"+asset.Name+"» выберите рассматриваемые способы реализации из официального БДУ.");
            foreach(var code in selectedMethods)if(!byCode.TryGetValue(code,out var method)||method.Type!="Способ реализации"||method.Get("isGroup")=="yes")throw new InvalidOperationException("Неизвестный способ реализации: "+code);
            if(!byCode.TryGetValue(asset.Get("bduObjectCode"),out var objectType)||objectType.Type!="Объект воздействия")throw new InvalidOperationException("Для актива «"+asset.Name+"» выберите объект воздействия БДУ.");
            var componentCodes=asset.Get("bduComponentCodes").Split(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);
            if(componentCodes.Length==0)throw new InvalidOperationException("Для актива «"+asset.Name+"» выберите компоненты БДУ.");
            foreach(var code in componentCodes){
                if(!byCode.TryGetValue(code,out var component)||component.Type!="Компонент"||component.Get("isGroup")=="yes")throw new InvalidOperationException("Неизвестный компонент БДУ: "+code);
                var allowed=component.Links.Where(l=>byId.GetValueOrDefault(l.TargetId)?.Type=="Объект воздействия").Select(l=>l.TargetId).ToList();
                if(!allowed.Contains(objectType.Id))throw new InvalidOperationException("Компонент "+code+" не связан в официальном каталоге с объектом "+objectType.Code+". Проверьте состав; для экспертного дополнения создайте свой сценарий вручную.");
                foreach(var threat in allThreats.Where(t=>t.Links.Any(l=>l.TargetId==objectType.Id))){
                    var linkedConsequences=consequences.Where(c=>threat.Links.Any(l=>l.TargetId==byCode[c].Id)).ToArray();
                    if(linkedConsequences.Length==0)continue;
                    var methods=threat.Links.Select(l=>byId.GetValueOrDefault(l.TargetId)).OfType<Record>().Where(t=>t.Type=="Способ реализации"&&t.Get("isGroup")!="yes"&&selectedMethods.Contains(t.Code));
                    foreach(var method in methods){
                        var scoped=method.Links.Select(l=>byId.GetValueOrDefault(l.TargetId)).OfType<Record>().Where(r=>r.Type=="Компонент").ToList();
                        if(!scoped.Any(c=>c.Id==component.Id))continue;
                        var levels=method.Links.Select(l=>byId.GetValueOrDefault(l.TargetId)).OfType<Record>().Where(r=>r.Type=="Нарушитель").ToList();
                        var actor=adversaries.FirstOrDefault(a=>levels.Any(l=>l.Code==a));
                        if(actor==null)continue;
                        var measures=method.Links.Select(l=>byId.GetValueOrDefault(l.TargetId)).OfType<Record>().Where(r=>r.Type=="Мера БДУ").ToList();
                        if(!known.Add((asset.Id,component.Code,threat.Code,method.Code,actor)))continue;
                        generated.Add(new Scenario{AssetId=asset.Id,Asset=asset.Name,Component=component.Name,ComponentCode=component.Code,ThreatCode=threat.Code,Threat=threat.Name,Group=threat.Code,MethodCode=method.Code,Method=method.Name,AdversaryCode=actor,ConsequenceCode=string.Join(',',linkedConsequences),Consequence=string.Join("; ",linkedConsequences.Select(c=>ReferenceCatalogs.Describe(byCode[c]))),MeasureCodes=string.Join(',',measures.Select(m=>m.Code)),Measure=string.Join("; ",measures.Select(ReferenceCatalogs.Describe)),CatalogVersion=ReferenceCatalogs.Pack.Version,CatalogSha256=ReferenceCatalogs.Sha256,Provenance="Официальные выгрузки и открытый API БДУ ФСТЭК. Все связи объекта, компонента, угрозы, способа, уровня нарушителя, последствий и мер взяты из снимка "+ReferenceCatalogs.Pack.Version+". Состав актива, применимость сценария и актуальность оценивает эксперт."});
                        if(generated.Count>10000)throw new InvalidOperationException("Получается более 10 000 сценариев. Сузьте область оценки, состав активов или перечень угроз. Сценарии не добавлены.");
                    }
                }
            }
        }
        model.Scenarios.AddRange(generated);model.Fields["referencePackVersion"]=ReferenceCatalogs.Pack.Version;
        model.Fields["scenarioSource"]="Официальные JSON-выгрузки bdu.fstec.ru и открытый API последствий; пакет "+ReferenceCatalogs.Pack.Version;
        model.Fields["referencePackSha256"]=ReferenceCatalogs.Sha256;
        return generated.Count;
    }
}
