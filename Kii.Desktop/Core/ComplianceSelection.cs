using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Kii.Core;

public sealed class ComplianceDecision
{
    public string SourceId {get;set;}="";
    public string Title {get;set;}="";
    public string Status {get;set;}="";
    public string Reason {get;set;}="";
    public string Basis {get;set;}="";
    public string Facts {get;set;}="";
    public bool Selected {get;set;}
    public bool Ready {get;set;}
    public int Clauses {get;set;}
    public int Checks {get;set;}
}

public static class ComplianceSelection
{
    public const string RuleVersion="2026.12.04.4";
    static void CheckObject(Record obj,Record a)
    {
        if(obj.Module!="objects"||obj.Id!=a.ObjectId||obj.OrganizationId!=a.OrganizationId)throw new InvalidOperationException("Автоподбор доступен только по карточке объекта той же организации.");
    }
    public static bool Automatic(Record a)=>a.Module=="compliance"&&a.Get("regSelectionMode")=="Object";
    static bool? Yes(Record r,string key)=>r.Get(key) switch{"Да"=>true,"Нет"=>false,_=>null};
    static bool? And(bool? a,bool? b)=>a==false||b==false?false:a==true&&b==true?true:null;
    static bool? Or(bool? a,bool? b)=>a==true||b==true?true:a==false&&b==false?false:null;
    static bool? Not(bool? a)=>a.HasValue?!a.Value:null;
    static bool? Significant(Record o)=>ComplianceProfiles.Significant(o)?true:o.Category=="Без категории"||InformationSystems.EffectiveMark(o)=="Нет"?false:null;
    static bool? Gis(Record a)=>a.Get("regGis") is "" or "Не определено"?null:a.Get("regGis")=="Нет"?false:ComplianceProfiles.GisKinds.Skip(2).Contains(a.Get("regGis"))?true:null;
    static bool? Government(Record a)=>Gis(a)==null?null:a.Get("regGis") is "ГИС" or "Иная государственная ИС";
    public static string Value(Record a,string key)=>string.IsNullOrWhiteSpace(a.Get(key))?"Не указано":a.Get(key);
    public static List<ComplianceDecision> Explain(Record obj,Record a)
    {
        CheckObject(obj,a);
        var result=new List<ComplianceDecision>();
        var significant=Significant(obj);var gis=Gis(a);var government=Government(a);var pd=Yes(a,"regPd");var crypto=Yes(a,"regCrypto");var asu=Yes(a,"regAsutp");
        var actualGis=gis==null?(bool?)null:a.Get("regGis")=="ГИС";
        string Category()=>obj.Category.Length>0?obj.Category:"Не определена";
        void Add(string id,bool? applies,string yes,string no,string unknown,string basis,string facts,bool enough=true,string need=""){
            var ready=applies!=null&&(applies==false||enough);
            result.Add(new(){SourceId=id,Title=ComplianceProfiles.SourceTitle(id),Selected=applies==true,Ready=ready,Status=applies==null||applies==true&&!enough?"Нужны сведения":applies==true?"Применяется":"Не применяется",Reason=applies==null?unknown:applies==true?yes+(enough?"":" "+need):no,Basis=basis,Facts=facts});
        }
        var cat="Категория КИИ: "+Category()+"; подлежит категорированию: "+InformationSystems.EffectiveMark(obj);
        Add("239",significant,"Объект имеет категорию значимости "+Category()+". Базовые меры выбираются по этой категории.","В карточке нет признака значимого объекта КИИ: указано отсутствие категории или неприменимость категорирования.","Для решения по №239 требуется определить категорию значимости объекта.","Приказ ФСТЭК №239: область применения и приложение с базовыми наборами по категориям.",cat);
        Add("235",significant,"Для значимого объекта требуется создание и функционирование системы безопасности.","Требования №235 к системе безопасности значимого объекта не включены, поскольку значимость не установлена.","Сначала определите категорию значимости объекта.","Приказ ФСТЭК №235, пп.1–4.",cat);
        var gisFacts="Статус ИС: "+Value(a,"regGis")+"; класс: "+Value(a,"regGisClass");var hasGisClass=new[]{"1","2","3"}.Contains(a.Get("regGisClass"));
        Add("117",gis,"Указан статус «"+Value(a,"regGis")+"». Требования №117 применяются в соответствующей области защиты информации.","Карточка не относит объект к государственным / муниципальным ИС или получателям ограниченной информации из ГИС.","Укажите статус государственной / муниципальной ИС и взаимодействие с ГИС.","Приказ ФСТЭК №117, пп.1–8 и приложение о классификации.",gisFacts,hasGisClass,"Для полного набора укажите класс защищённости ИС.");
        Add("method-2026",gis,hasGisClass?"Для требований №117 выбран базовый набор мер и усилений класса К"+Value(a,"regGisClass")+".":"Для требований №117 необходим базовый набор по классу защищённости.","Базовый набор для №117 не включён. Отдельные меры можно добавить при адаптации.","Базовые меры будут подобраны после определения статуса ИС и класса.","Приказ ФСТЭК №117, пп.62–64, 68; методический документ ФСТЭК от 12.04.2026.",gisFacts,hasGisClass,"Не указан класс, поэтому подбор базовых мер не завершён.");
        var pdFacts="Персональные данные: "+Value(a,"regPd")+"; уровень защищённости: "+Value(a,"regPdLevel")+"; статус ИС: "+Value(a,"regGis");var hasPdLevel=new[]{"1","2","3","4"}.Contains(a.Get("regPdLevel"));
        Add("1119",pd,"В системе обрабатываются персональные данные. Требования выбираются по уровню защищённости.","Обработка персональных данных в карточке не предусмотрена.","Укажите, обрабатываются ли персональные данные.","ПП РФ №1119: уровни защищённости и требования пп.13–17.",pdFacts,hasPdLevel,"Укажите уровень защищённости ПДн 1–4.");
        Add("21",And(pd,Not(actualGis)),"Система обрабатывает ПДн и не является ГИС. Меры №21 выбираются по уровню защищённости.",actualGis==true&&pd==true?"Для ПДн в ГИС п.7 №21 отсылает к требованиям защиты ГИС: используется №117 и ПП №1119 без второго базового набора №21.":"Нет сочетания «обработка ПДн вне ГИС».","Уточните обработку ПДн и статус ГИС, чтобы определить применимость №21.","Приказ ФСТЭК №21, пп.1, 7 и приложение.",pdFacts,hasPdLevel,"Укажите уровень защищённости ПДн.");
        var asuFacts="АСУ ТП опасного / критически важного объекта: "+Value(a,"regAsutp")+"; класс: "+Value(a,"regAsutpClass")+"; категория КИИ: "+Category();
        var hasAsuClass=new[]{"1","2","3"}.Contains(a.Get("regAsutpClass"));
        Add("31-current",And(asu,Not(significant)),hasAsuClass?"Указаны АСУ ТП и решение об обеспечении защиты. Объект не является значимым КИИ; применяется базовый набор класса К"+Value(a,"regAsutpClass")+".":"Для незначимой АСУ ТП необходимо подобрать базовый набор по классу защищённости.",asu==true&&significant==true?"Для значимой АСУ ТП п.1 №31 отсылает к №239 и №235. Второй базовый набор №31 не добавляется.":"В карточке не установлена применимость №31 к АСУ ТП.","Укажите применимость №31 и определите значимость КИИ.","Приказ ФСТЭК №31 от 14.03.2014, п.1 и приложение.",asuFacts,hasAsuClass,"Укажите класс защищённости АСУ ТП.");
        Add("378-annex",And(pd,crypto),"Для обработки ПДн предусмотрена криптографическая защита. Требования №378 выбираются по уровню защищённости ПДн.","Не установлено одновременное наличие ПДн и необходимости СКЗИ.","Уточните обработку ПДн и необходимость криптографической защиты.","Приказ ФСБ №378: пп.1, 5, 16, 19, 22.",pdFacts+"; СКЗИ: "+Value(a,"regCrypto"),hasPdLevel,"Укажите уровень защищённости ПДн.");
        Add("321",And(government,crypto),hasGisClass?"Государственная ИС использует криптографическую защиту. Включены требования ФСБ №321.":"Для государственной ИС с криптографической защитой необходимо учесть требования ФСБ №321.","Нет сочетания государственной ИС и необходимости СКЗИ. Получатель информации из ГИС не приравнивается автоматически к государственному оператору.","Уточните статус государственной ИС и необходимость СКЗИ.","Приказ ФСБ №321 от 22.08.2026: область применения требований.",gisFacts+"; СКЗИ: "+Value(a,"regCrypto"),hasGisClass,"Необходимо уточнить класс ИС.");
        Add("77",Or(actualGis,Yes(a,"regAttestation")),actualGis==true?"Для ГИС аттестация обязательна по п.65 №117. №77 включён автоматически.":"В карточке принято решение о проведении аттестации.","Статус «ГИС» не установлен; в карточке не предусмотрено проведение аттестации.","Укажите необходимость аттестации и статус ГИС.","Приказ ФСТЭК №117, п.65; приказ ФСТЭК №77 — порядок аттестации.","Статус ИС: "+Value(a,"regGis")+"; аттестация: "+Value(a,"regAttestation"));
        Add("297",government,"Объект относится к государственной ИС: включён порядок взаимодействия с ГосСОПКА.","Карточка не относит объект к государственным ИС. Обязанности государственного оператора не перенесены на частного получателя информации.","Для решения по №297 требуется определить статус государственной ИС.","Приказ ФСБ №297, п.1.",gisFacts);
        Add("547",Or(Or(significant,government),InformationSystems.EffectiveMark(obj)=="Да"?true:InformationSystems.EffectiveMark(obj)=="Нет"?false:null),"Установлена принадлежность к КИИ или государственной ИС: включены требования информирования и реагирования на инциденты.","По указанным признакам принадлежность к КИИ или государственной ИС не установлена. Специальные основания проверяются отдельно.","Уточните принадлежность к КИИ и статус государственной ИС.","Приказ ФСБ №547, пп.1–3; специальные основания по ч.4 ст.9 187-ФЗ учитываются дополнительно.",cat+"; "+gisFacts);
        Add("548",Or(significant,government),"Объект значимый КИИ или государственная ИС: включено непрерывное взаимодействие с ГосСОПКА.","Признаки значимого КИИ или государственной ИС не установлены; специальные основания учитываются отдельно.","Уточните категорию КИИ и статус государственной ИС.","Приказ ФСБ №548, п.1; специальные основания по ч.4 ст.9 187-ФЗ учитываются дополнительно.",cat+"; "+gisFacts);
        foreach(var id in new[]{"553-1","553-2"})Add(id,Yes(a,"regSopkaTools"),"В карточке предусмотрена установка средств ГосСОПКА / ППКА. Включены порядок установки и технические условия.","Установка средств ГосСОПКА / ППКА в карточке не предусмотрена.","Укажите, устанавливаются ли средства ГосСОПКА / ППКА.","Приказ ФСБ №553 от 26.12.2025, приложения №1 и №2.","Средства ГосСОПКА / ППКА: "+Value(a,"regSopkaTools"));
        foreach(var d in result){
            d.Clauses=a.Controls.Sum(c=>c.Requirements.Count(r=>r.SourceId==d.SourceId));d.Checks=a.Controls.Count(c=>c.Requirements.Any(r=>r.SourceId==d.SourceId));
            if(!d.Selected&&d.Clauses>0){d.Status="Дополнение";d.Reason+=" Отдельные требования этого источника добавлены в оценку вручную; это не меняет решение о применимости базового набора.";}
        }
        return result;
    }
    public static string ObjectFingerprint(Record obj)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new[]{obj.Id,obj.OrganizationId,obj.Type,obj.Category,InformationSystems.EffectiveMark(obj)}.Concat(ComplianceProfiles.Keys.Select(k=>obj.Get(k))).Concat(obj.Get("categorySource").Length>0?new[]{obj.Get("categorySource"),obj.Get("categoryProcessId"),obj.Get("manualCategoryBasis"),obj.Get("manualCategoryDate")}:Array.Empty<string>()))))).ToLowerInvariant();
    public static List<ComplianceDecision> Snapshot(Record obj,Record a){CheckObject(obj,a);return a.Get("regDecisionSnapshot").Length>0?JsonSerializer.Deserialize<List<ComplianceDecision>>(a.Get("regDecisionSnapshot"))??new():Explain(obj,a);}
    public static List<string> Issues(Record obj,Record a)=>ComplianceProfiles.ProfileIssues(obj,a).Concat(Explain(obj,a).Where(d=>!d.Ready).Select(d=>d.Title+": "+d.Reason)).Distinct().ToList();
    public static bool Sync(Store store,Record a,Record? objectOverride=null,bool force=false)
    {
        if(!Automatic(a))return false;
        var obj=objectOverride??store.Find(a.ObjectId);
        if(obj==null){if(!Modules.IsClosed(a.Status))a.Fields["regAutoPending"]="Выберите объект для автоматического подбора.";return false;}
        CheckObject(obj,a);
        if(Modules.IsClosed(a.Status))return false;
        var fingerprint=ObjectFingerprint(obj);
        string Effective(string key)=>key=="regAttestation"&&obj.Get("regGis")=="ГИС"?"Да":obj.Get(key);
        if(!force&&a.Get("regAutoObjectFingerprint")==fingerprint&&a.Get("compliancePackVersion")==ComplianceProfiles.Pack.Version&&a.Get("regSelectionRuleVersion")==RuleVersion&&ComplianceProfiles.Keys.All(k=>a.Get(k)==Effective(k)))return false;
        foreach(var key in ComplianceProfiles.Keys){a.Fields.Remove(key);if(obj.Fields.TryGetValue(key,out var value))a.Fields[key]=value;}
        if(a.Get("regGis")=="ГИС")a.Fields["regAttestation"]="Да";
        a.Fields["regAutoObjectFingerprint"]=fingerprint;
        a.Fields["regSelectionRuleVersion"]=RuleVersion;
        var choices=Explain(obj,a);var ready=choices.Where(d=>d.Selected&&d.Ready).Select(d=>d.SourceId).ToHashSet();
        ComplianceProfiles.Rebuild(store,obj,a,ready,allowEmpty:true);
        a.Fields["regAutoPending"]=string.Join("\n",Issues(obj,a));
        a.Fields["regAutoSyncedAt"]=DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        return true;
    }
    public static void ValidateSource(Record obj,Record a)
    {
        if(!Automatic(a))return;
        CheckObject(obj,a);
        if(a.Get("regAutoObjectFingerprint")!=ObjectFingerprint(obj))throw new InvalidOperationException("Карточка объекта изменилась. Обновите автоматический набор по карточке объекта.");
        var issues=Issues(obj,a);if(issues.Count>0)throw new InvalidOperationException("Для полного подбора заполните карточку объекта:\n"+string.Join("\n",issues.Take(8)));
        var facts=a.Clone();foreach(var key in ComplianceProfiles.Keys){facts.Fields.Remove(key);if(obj.Fields.TryGetValue(key,out var v))facts.Fields[key]=v;}if(facts.Get("regGis")=="ГИС")facts.Fields["regAttestation"]="Да";
        if(ComplianceProfiles.Keys.Any(k=>facts.Get(k)!=a.Get(k)))throw new InvalidOperationException("Признаки автоматической оценки должны совпадать с карточкой объекта.");
    }
}
