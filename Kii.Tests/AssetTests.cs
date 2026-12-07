using System.Text.Json;
using Kii.Core;

static class AssetTests
{
    public static void Run(string root,Action<string,Action> test,Action<bool,string> check,Action<Action,string> reject)
    {
        var store=new Store(Path.Combine(root,"extended-assets"));Organizations.Ensure(store);
        Record Company(string name){var r=Workflow.New("organizations",store);r.Name=name;Workflow.Save(store,r);return r;}
        var a=Company("Организация А");var b=Company("Организация Б");Organizations.Select(store,a.Id);
        var obj=Workflow.New("objects",store);obj.Name="Объект А";Workflow.Save(store,obj);
        Record Asset(string type,string name,string role=""){var r=Workflow.New("assets",store,obj.Id);r.Type=type;r.Name=name;if(role.Length>0)r.Fields["form236Role"]=role;return r;}
        test("Extended asset cards persist arbitrary types, special properties and complete CSV roundtrips",()=>{
            foreach(var type in new[]{"Сервер","СУБД","База данных","Услуга","Специализированный измерительный комплекс"}){
                var r=Asset(type,type+" А");r.ObjectId="";
                foreach(var field in AssetSchema.Fields)r.Fields[field.Key]=field.Date?"2026-01-01":field.Key is "quantity" or "licenseQuantity"?"2,5":field.Options?.FirstOrDefault()??"Сведения · "+field.Key;
                r.Fields["futureField"]="Нестандартные сведения; строка 1\nстрока 2";
                r.Fields[AssetSchema.CustomKey]=JsonSerializer.Serialize(new[]{new AssetProperty{Name="Точность измерения",Value="0,001",Unit="мкм",Note="Паспорт №1"}});
                Workflow.Save(store,r);var saved=store.Find(r.Id)!;check(saved.Type==type&&AssetSchema.Properties(saved).Single().Value=="0,001","Type and properties preserved");
                var csv=Path.Combine(store.Root,"asset.csv");Transfer.Export(csv,[saved],store);var imported=Transfer.ReadCsv(csv,"assets",store).Single();check(imported.OrganizationId==a.Id&&imported.ObjectId==""&&saved.Fields.Count==imported.Fields.Count&&saved.Fields.All(p=>imported.Get(p.Key)==p.Value),"Full CSV field roundtrip");
            }
            var archive=Path.Combine(store.Root,"assets.zip");Transfer.Backup(store,archive);var copy=new Store(Path.Combine(root,"extended-assets-restored"));Transfer.Restore(copy,archive);check(copy.All("assets").Count==5&&copy.All("assets").All(r=>AssetSchema.Properties(r).Count==1),"Backup retains all extended properties");
            Organizations.Select(store,b.Id);check(store.Visible("assets").Count==0,"Organization partition for extended cards");Organizations.Select(store,a.Id);
        });
        test("Asset validation rejects invalid quantities, dates, roles and ambiguous custom properties",()=>{
            var r=Asset("Другое","Проверка");r.Fields["quantity"]="-1";reject(()=>Workflow.Save(store,r),"Negative quantity");r.Fields["quantity"]="NaN";reject(()=>Workflow.Save(store,r),"Non-numeric quantity");r.Fields["quantity"]="0,25";r.Fields["unit"]="км";r.Fields["commissionDate"]="2026-12-03";r.Fields["decommissionDate"]="2026-01-01";reject(()=>Workflow.Save(store,r),"Lifecycle date order");r.Fields.Remove("decommissionDate");r.Fields[AssetSchema.CustomKey]="{";reject(()=>Workflow.Save(store,r),"Malformed properties");r.Fields[AssetSchema.CustomKey]=JsonSerializer.Serialize(new[]{new AssetProperty{Name="Длина"},new AssetProperty{Name=" длина "}});reject(()=>Workflow.Save(store,r),"Duplicate characteristics");r.Fields[AssetSchema.CustomKey]=JsonSerializer.Serialize(new[]{new AssetProperty{Value="Без названия"}});reject(()=>Workflow.Save(store,r),"Unnamed characteristic");r.Fields.Remove(AssetSchema.CustomKey);r.Fields["form236Role"]="Недопустимый раздел";reject(()=>Workflow.Save(store,r),"Unknown reporting role");r.Fields.Remove("form236Role");r.OrganizationId=b.Id;reject(()=>Workflow.Save(store,r),"Foreign object reference");
        });
        test("Form 236 routes expanded asset kinds by role, counts quantities and preserves legacy descriptions",()=>{
            var hardware=Asset("Кабельная система","HARDWARE_ONLY");hardware.Fields=new(){["manufacturer"]="Изготовитель А",["model"]="КМ-1",["quantity"]="2,5",["unit"]="км",["os"]="ОС оборудования 1"};Workflow.Save(store,hardware);
            var system=Asset("СУБД","SYSTEM_ONLY");system.Fields=new(){["manufacturer"]="Разработчик Б",["model"]="СУБД Б",["softwareVersion"]="12.3"};Workflow.Save(store,system);
            var application=Asset("Собственная платформа","APP_ONLY","Прикладное ПО");application.Fields["model"]="Платформа П";application.Fields["softwareVersion"]="7.8";Workflow.Save(store,application);
            var protection=Asset("Средство защиты","SECURITY_ONLY");protection.Fields["model"]="СЗИ 9";protection.Fields["certification"]="Сертификат №321";Workflow.Save(store,protection);
            Workflow.Save(store,Asset("Набор данных","INFORMATION_ONLY"));var legacy=Asset("Сервер","LEGACY_ONLY");legacy.Fields["vendor"]="Сохранённый производитель и модель";Workflow.Save(store,legacy);
            var foreign=hardware.Clone();foreign.Id=Guid.NewGuid().ToString("N");foreign.OrganizationId=b.Id;foreign.Name="FOREIGN_ONLY";store.Save(foreign);
            var values=Form236.Values(store,obj);check(values["5.1"].Contains("HARDWARE_ONLY")&&values["5.1"].Contains("2,5 км")&&values["5.1"].Contains(legacy.Get("vendor")),"Hardware quantity and old fields");check(values["5.2"].Contains("SYSTEM_ONLY")&&values["5.2"].Contains("12.3")&&values["5.2"].Contains("ОС оборудования 1"),"System software and installed OS");check(values["5.3"].Contains("APP_ONLY")&&values["5.3"].Contains("7.8"),"Custom application type");check(values["5.4"].Contains("SECURITY_ONLY")&&values["5.4"].Contains("Сертификат №321"),"Security products");check(!values["5.1"].Contains("SYSTEM_ONLY")&&!string.Join("\n",values.Values).Contains("FOREIGN_ONLY")&&!values["5.1"].Contains("INFORMATION_ONLY"),"No wrong section or foreign company");
        });
    }
}
