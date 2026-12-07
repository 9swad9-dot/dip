using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Kii.Core;

public sealed class SectorAct
{
    public string Id {get;set;}="";
    public string Citation {get;set;}="";
    public string EffectiveFrom {get;set;}="";
    public string Expires {get;set;}="";
    public List<string> Sectors {get;set;}=[];
    public string Clauses {get;set;}="";
    public string Inputs {get;set;}="";
    public string Commission {get;set;}="";
    public string Delivery {get;set;}="";
    public string ScopeFact {get;set;}="";
    public string SourceUrl {get;set;}="";
    public string Text {get;set;}="";
    public string TextSha256 {get;set;}="";
    public Dictionary<string,string> Methods {get;set;}=[];
    public List<SectorTextBlock> Content {get;set;}=[];
}
public sealed class SectorTextBlock
{
    public string Text {get;set;}="";
    public string ImageBase64 {get;set;}="";
}
public sealed class SectorPack
{
    public string Version {get;set;}="";
    public string CheckedOn {get;set;}="";
    public string SourceNature {get;set;}="";
    public List<SectorAct> Acts {get;set;}=[];
}
public sealed record SectorFact(string Key,string Label);
public sealed record SectorIndicator(string Code,string State,string Basis,string Method);

public static class SectorCategorization
{
    public const string Required="Оценить по отраслевому акту", Excluded="Не применяется по отраслевому акту", Unknown="Уточните признаки", Committee="Оценка комиссии по ПП №127";
    static readonly Lazy<SectorPack> loaded=new(Load);
    public static SectorPack Pack=>loaded.Value;
    public static string[] Spheres=>Modules.Sectors.Where(s=>s!="Иная сфера").ToArray();
    static SectorPack Load()
    {
        using var s=typeof(SectorCategorization).Assembly.GetManifestResourceStream("Kii.ReferenceData.sector-categorization.json")??throw new IOException("Отсутствуют отраслевые особенности категорирования");
        var p=JsonSerializer.Deserialize<SectorPack>(s)??throw new InvalidDataException("Неверный отраслевой справочник");
        if(p.Version!="2026.12.06"||p.Acts.Count!=8||p.Acts.Select(a=>a.Id).Distinct().Count()!=8)throw new InvalidDataException("Нарушена полнота отраслевого справочника");
        foreach(var a in p.Acts)if(a.Text.Length<3000||Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(a.Text))).ToLowerInvariant()!=a.TextSha256)throw new InvalidDataException("Нарушен текст отраслевого акта №"+a.Id);
        return p;
    }
    public static string Normalize(string value)
    {
        var s=value.ToLowerInvariant();
        if(s.Contains("регистрац")&&s.Contains("недвиж"))return "Государственная регистрация прав на недвижимость";
        if(s.Contains("банков")||s.Contains("финансов"))return "Финансовый рынок";
        if(s.Contains("топлив")||s=="тэк")return "ТЭК";
        if(s.Contains("атомн"))return "Атомная энергетика";
        foreach(var (stem,name) in new Dictionary<string,string>{{"здравоохран","Здравоохранение"},{"наук","Наука"},{"транспорт","Транспорт"},{"связ","Связь"},{"энергет","Энергетика"},{"оборонн","Оборонная промышленность"},{"ракетно","Ракетно-космическая промышленность"},{"горнодобыв","Горнодобывающая промышленность"},{"металлург","Металлургическая промышленность"},{"химическ","Химическая промышленность"}})if(s.Contains(stem))return name;
        return value.Trim();
    }
    public static List<string> ObjectSpheres(Record obj)
    {
        var result=new List<string>();
        if(obj.Get("sector").Length>0)result.Add(Normalize(obj.Get("sector")));
        if(InformationSystems.Matches360(obj)&&int.TryParse(obj.Get("industry360Item"),out var n)&&Industry360Catalog.Find(n) is {} e)result.Add(Normalize(e.Sector));
        return result.Distinct().Order().ToList();
    }
    public static List<string> Selected(Record r,Record? obj=null)=>(obj==null?r.Get("catSectorObjectSpheres").Split('|',StringSplitOptions.RemoveEmptyEntries).AsEnumerable():ObjectSpheres(obj)).Concat(r.Get("catSectorExtraSpheres").Split('|',StringSplitOptions.RemoveEmptyEntries)).Select(Normalize).Distinct().Order().ToList();
    public static List<SectorAct> Acts(Record r,Record? obj=null,DateTime? on=null)
    {
        var sectors=Selected(r,obj);var date=(on??DateTime.Today).ToString("yyyy-MM-dd");
        return Pack.Acts.Where(a=>a.Sectors.Any(s=>sectors.Contains(Normalize(s)))&&string.CompareOrdinal(a.EffectiveFrom,date)<=0&&(a.Expires.Length==0||string.CompareOrdinal(date,a.Expires)<0)).ToList();
    }
    public static List<SectorAct> ReferenceActs(Record r)
    {
        var ids=Acts(r).Select(a=>a.Id).ToHashSet();if(ids.Contains("356")||ids.Contains("1487"))ids.Add("796");if(ids.Contains("796")){ids.Add("92");ids.Add("402");}
        return Pack.Acts.Where(a=>ids.Contains(a.Id)).ToList();
    }
    static readonly Dictionary<string,string> labels=new(){
        ["rosatom"]="Субъект — сама ГК «Росатом» (не дочерняя организация)",["atomicServices"]="ФОИВ в атомной сфере / подведомственная ему или Росатому организация, участвующая в госуслугах (№4 п.6б)",
        ["goz13"]="Субъект относится к участникам ГОЗ, указанным для позиции 13 в применимом акте",["goz131"]="Субъект относится к исполнителям / кооперации ГОЗ для позиции 13.1",
        ["sciencePublic"]="Владелец / субъект взаимодействия в сфере науки — госорган или государственное учреждение (№246 п.2)",["rd"]="Субъект выполняет НИОКР",["rdHazard"]="В НИОКР используются вредные, в том числе опасные химические, вещества",["rdIntl"]="НИОКР выполняются в рамках международного договора РФ",["rdGoz"]="НИОКР выполняются в рамках ГОЗ",["rdReady"]="НИОКР / научные результаты достигли не ниже 7-го уровня готовности (№246 п.11)",
        ["registryOwner"]="Субъект — Росреестр или ППК «Роскадастр», объект входит в ФГИС ЕГРН / обеспечивающие средства (№303 пп.3–4)",["registryFailure"]="Сбой объекта может вызвать невыполнение функции / полномочия субъекта (№303 п.12)",
        ["roscosmos"]="Субъект — сама ГК «Роскосмос»",["opo"]="Объект относится к ОПО (№356 п.9в)",["ore"]="Горнодобывающий объект относится к добыче руд / камней (область №1487)",
        ["indGoz"]="Объект используется в поставках / работах / услугах по ГОЗ (№796 п.10а)",["indMilitary"]="Контракты с военной приёмкой (№796 п.10б)",["indDeclaration"]="Объект обеспечивает ОПО с декларацией промышленной безопасности",["indDangerous"]="Опасные вещества требуемых видов и количеств по №1487 пп.10б / 11б",["indEquipment"]="Обеспечивается оборудование по п.2 приложения 1 к 116-ФЗ",["indLift"]="Стационарные грузоподъёмные механизмы, кроме лифтов и платформ для инвалидов",["indExplosive"]="Автоматизированная добыча или обработка взрывчатых веществ",
        ["strategic"]="Госкорпорация, ГУП, госкомпания, организация ОПК или стратегическое АО / предприятие",
        ["contracts"]="Участник закупок с действующими договорами связи с указанными в №402 п.8б заказчиками",["stateFunctionDependent"]="Без услуг связи заказчик не сможет выполнять функцию / полномочие (№402 п.8в)",["dependency142"]="Есть зависимость, требующая рассмотрения остальных показателей по п.14² ПП №127 (№402 п.9)",
        ["commMin"]="Подведомственный Минцифры субъект из №402 п.5а",["commRkn"]="Подведомственное Роскомнадзору учреждение / ФГУП из №402 п.5б",["universal"]="Оператор универсального обслуживания (№402 п.5в)",
        ["financePublic"]="ИС органа власти / подведомственной организации, обеспечивающая функции финансового рынка (№92 п.16)",["financeDc"]="ИС в ЦОД обеспечивает ресурсами значимый объект и не входит в исключения №92 п.17",
        ["finCbr"]="ИС Банка России для перевода денежных средств (№92 п.18)",["finTransfer"]="ДБО, АБС, процессинг или платёжная инфраструктура (пп.19–21, 30)",["finClearing"]="Клиринговые функции по п.22",["finDepository"]="Хранение / передача информации или регистратор финансовых транзакций (пп.23–24)",["finPension"]="Учёт НПФ / долгосрочных сбережений / ОПС (п.25)",["finInsurance"]="Учёт страхования или удалённый доступ клиентов страховщика (пп.26–27)",["finMicro"]="Учёт клиентов микрофинансовой компании (п.28)",["finCredit"]="Кредитная информация (п.29)",["finExchange"]="Информационный обмен при переводах по п.31",
        ["finSupport10"]="Влияние на операционную надёжность ИС пп.19–21 (п.32)",["finSupportOther"]="Влияние на надёжность ИС пп.22–28 (п.33)",["finSupportPay"]="Влияние на ИС пп.30–31 (п.34)"
    };
    public static bool? Fact(Record r,string key)=>r.Get("catFact_"+key) switch{"Да"=>true,"Нет"=>false,_=>null};
    public static List<SectorFact> Facts(Record r,Record? obj=null)
    {
        var keys=new List<string>();void Add(params string[] values)=>keys.AddRange(values);
        foreach(var a in Acts(r,obj)){
            if(a.ScopeFact.Length>0&&Fact(r,a.ScopeFact)==false){Add(a.ScopeFact);continue;}
            if(a.Id=="1487"&&Selected(r,obj).SequenceEqual(new[]{"Горнодобывающая промышленность"})&&Fact(r,"ore")==false){Add("ore");continue;}
            switch(a.Id){
            case "4":Add("rosatom","atomicServices","goz13","goz131");break;
            case "92":Add("strategic","financePublic","financeDc","finCbr","finTransfer","finClearing","finDepository","finPension","finInsurance","finMicro","finCredit","finExchange","finSupport10","finSupportOther","finSupportPay");break;
            case "246":Add("sciencePublic","rd","rdReady","rdHazard","rdIntl","rdGoz");break;
            case "303":Add("registryOwner","registryFailure");break;
            case "356":Add("roscosmos","opo","goz13","goz131");break;
            case "402":Add("contracts","stateFunctionDependent","strategic","dependency142","commMin","commRkn","universal");break;
            case "796":Add("indGoz","indMilitary","indDeclaration");break;
            case "1487":Add("indDeclaration","indDangerous","indEquipment");if(Selected(r,obj).Contains("Горнодобывающая промышленность"))Add("ore","indLift","indExplosive");break;
        }}
        return keys.Distinct().Select(k=>new SectorFact(k,labels[k])).ToList();
    }
    static bool? And(bool? a,bool? b)=>a==false||b==false?false:a==true&&b==true?true:null;
    static bool? Or(params bool?[] values)=>values.Contains(true)?true:values.Contains(null)?null:false;
    static bool? Not(bool? v)=>v.HasValue?!v.Value:null;
    static bool? Condition(SectorAct a,Record r,string code)
    {
        bool? F(string k)=>Fact(r,k);string n=code.Replace("127.","");for(int i=1;i<=7;i++)n=n.Replace("("+i+")","."+i);string major=n.Split('.')[0];
        switch(a.Id){
            case "4":return major switch{"1" or "2" or "3" or "11"=>Not(F("rosatom")),"5"=>Or(F("rosatom"),F("atomicServices")),"6" or "7" or "12"=>F("rosatom"),"8" or "9"=>true,"13"=>n=="13.1"?F("goz131"):F("goz13"),_=>false};
            case "246":return major switch{"1" or "11"=>And(F("rd"),F("rdHazard")),"7"=>And(F("rd"),F("rdIntl")),"9"=>F("rd"),"13" when n=="13.1"=>And(F("rd"),F("rdGoz")),_=>false};
            case "303":return n is "5.а" or "5.б" or "6" or "9";
            case "356":return major switch{"1"=>Not(F("roscosmos")),"8" or "9"=>true,"11"=>And(F("opo"),Not(F("roscosmos"))),"13"=>n=="13.1"?F("goz131"):F("goz13"),_=>false};
            case "402":return n switch{"4.а" or "9"=>true,"4.б"=>F("contracts"),"6"=>And(F("contracts"),F("stateFunctionDependent")),"8"=>F("strategic"),_=>F("dependency142")};
            case "796":return major is not "5" and not "14";
            case "1487":return major is "1" or "6" or "7" or "8" or "9" or "11" or "13";
            case "92":return n switch{
                "9"=>true,"8"=>F("strategic"),"6"=>Or(F("financePublic"),F("financeDc"),F("finCbr")),"7"=>Or(F("financePublic"),F("financeDc")),
                "10"=>Or(F("finCbr"),F("finTransfer"),F("finSupport10"),F("finSupportPay")),"10.1"=>Or(F("finClearing"),F("finSupportOther")),"10.2"=>Or(F("finDepository"),F("finSupportOther")),"10.3"=>Or(F("finPension"),F("finSupportOther")),"10.4"=>Or(F("finInsurance"),F("finSupportOther")),"10.5"=>Or(F("finExchange"),F("finSupportPay")),"10.6"=>Or(F("finMicro"),F("finSupportOther")),"10.7"=>F("finCredit"),_=>false};
        }
        return null;
    }
    static bool? Scope(SectorAct a,Record r)
    {
        if(a.ScopeFact.Length>0)return Fact(r,a.ScopeFact);
        if(a.Id=="1487"&&Selected(r).Contains("Горнодобывающая промышленность")&&!Selected(r).Any(s=>s is "Химическая промышленность" or "Металлургическая промышленность"))return Fact(r,"ore");
        return true;
    }
    static string ApplicabilityClause(SectorAct a,string code)
    {
        string n=code.Replace("127.","");for(int i=1;i<=7;i++)n=n.Replace("("+i+")","."+i);var major=n.Split('.')[0];
        return a.Id switch{
            "4"=>major switch{"1" or "2" or "3" or "11"=>"п.6а","5"=>"п.6б","6" or "7" or "12"=>"п.6в","8" or "9"=>"п.6г","13"=>n=="13.1"?"п.6е":"п.6д",_=>"п.5"},
            "92"=>n switch{"9"=>"п.14","8"=>"п.15","6"=>"пп.16–18","7"=>"пп.16–17","10"=>"пп.18–21, 30, 32, 34","10.1"=>"пп.22, 33","10.2"=>"пп.23–24, 33","10.3"=>"пп.25, 33","10.4"=>"пп.26–27, 33","10.5"=>"пп.31, 34","10.6"=>"пп.28, 33","10.7"=>"п.29",_=>"пп.12–13; оценка комиссии по общим Правилам"},
            "246"=>major switch{"1"=>"п.9а","7"=>"п.9б","9"=>"п.9в","11"=>"п.9г","13" when n=="13.1"=>"п.9д",_=>"п.16"},
            "303"=>"п.6"+(n=="6"?"; п.12":""),"356"=>"п.9",
            "402"=>n switch{"4.а" or "9"=>"п.8а","4.б"=>"п.8б","6"=>"п.8в","8"=>"п.8г",_=>"п.9; п.14² ПП №127"},
            "796"=>"п.7","1487"=>"п.6",_=>a.Clauses};
    }
    public static SectorIndicator Indicator(Record r,string code)
    {
        var acts=Acts(r);var votes=new List<string>();var basis=new List<string>();var methods=new List<string>();
        foreach(var a in acts){var scope=Scope(a,r);if(scope==false){votes.Add(Committee);basis.Add(a.Citation+": область применения не подтверждена; применяются общие правила");continue;}
            var value=Condition(a,r,code);var state=scope==null?Unknown:value==true?Required:value==null?Unknown:a.Id=="92"?Committee:Excluded;
            votes.Add(state);basis.Add(a.Citation+", "+ApplicabilityClause(a,code)+": "+state);methods.Add(a.Inputs+"\n"+(a.Methods.TryGetValue(code,out var method)?method:a.Citation+": расчёт комиссии по применимому пункту акта. Пороги ПП №127 сохранены."));}
        if(Selected(r).Any(s=>!acts.Any(a=>a.Sectors.Any(x=>Normalize(x)==s))))votes.Add(Committee);
        var result=votes.Contains(Required)?Required:votes.Contains(Unknown)?Unknown:votes.Contains(Committee)||votes.Count==0?Committee:Excluded;
        return new(code,result,string.Join("\n",basis),string.Join("\n\n",methods.Distinct()));
    }
    static string Signature(Record r,Record obj)
    {
        string text=Pack.Version+"|"+obj.Id+"|"+obj.OrganizationId+"|"+string.Join('|',Selected(r,obj))+"|"+obj.Type+"|"+obj.Get("industry360Item")+"|"+string.Join('|',Facts(r,obj).OrderBy(f=>f.Key).Select(f=>f.Key+"="+r.Get("catFact_"+f.Key,"Не определено")));
        if(Acts(r,obj).Any(a=>a.Id=="796"))text+="|"+r.Get("catSectorDependencyCategory","Не определено")+"|"+r.Get("catSectorDependencyProof");
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    }
    public static void Apply(Store store,Record r,Record obj)
    {
        if(!Organizations.InScope(store,r)||!Organizations.InScope(store,obj)||store.Find(obj.Id)?.OrganizationId!=obj.OrganizationId)throw new InvalidOperationException("Выберите организацию объекта перед отраслевым подбором");
        if(r.Module!="categories"||r.Status=="Завершено"||r.ObjectId!=obj.Id||r.OrganizationId!=obj.OrganizationId)throw new InvalidOperationException("Примените особенности в открытом категорировании этого объекта и организации");
        r.Fields["catSectorObjectSpheres"]=string.Join('|',ObjectSpheres(obj));
        if(ObjectSpheres(obj).Count==0)throw new InvalidOperationException("Укажите сферу деятельности в карточке системы");
        var oldSignature=r.Get("catSectorSignature");var signature=Signature(r,obj);
        if(oldSignature.Length>0&&oldSignature!=signature){
            var history=History(r);history.Add(JsonSerializer.Serialize(new{Date=DateTime.Now,Signature=oldSignature,Spheres=r.Get("catSectorAppliedSpheres"),Facts=r.Get("catSectorAppliedFacts"),Questions=r.Questions}));r.Fields["catSectorHistory"]=JsonSerializer.Serialize(history);
        }
        foreach(var q in r.Questions){var rule=Indicator(r,q.Code);var changed=q.SectorBasis!=rule.Basis||q.SectorDisposition!=rule.State||oldSignature!=signature;
            if(changed&&q.Answer!="Не оценено")q.SectorNeedsReview=true;
            if(q.Answer=="Не оценено"&&rule.State==Excluded){q.Answer="Не применимо";q.Rationale=(q.Rationale.Length>0?q.Rationale+"\n":"")+rule.Basis;q.SectorNeedsReview=false;q.SectorAutoExcluded=true;}
            else if(q.SectorAutoExcluded&&rule.State!=Excluded){q.Rationale+="\nПредыдущая неприменимость сохранена выше; профиль изменился, требуется новая оценка.";q.Answer="Не оценено";q.SectorAutoExcluded=false;}
            q.SectorBasis=rule.Basis;q.SectorDisposition=rule.State;
        }
        var acts=Acts(r).Where(a=>Scope(a,r)!=false).ToList();
        if(acts.Count>0){r.Fields["catSectorStatus"]=CategorizationRules.SectorStatuses[1];r.Fields["catIndustryAct"]=string.Join("\n",acts.Select(a=>a.Citation+" (действует с "+a.EffectiveFrom+"); "+a.Clauses));}
        else {r.Fields["catSectorStatus"]=CategorizationRules.SectorStatuses[2];}
        r.Fields["catSectorVersion"]=Pack.Version;r.Fields["catSectorSignature"]=signature;r.Fields["catSectorAppliedSpheres"]=string.Join('|',Selected(r));r.Fields["catSectorAppliedFacts"]=JsonSerializer.Serialize(Facts(r).ToDictionary(f=>f.Label,f=>r.Get("catFact_"+f.Key,"Не определено")));
    }
    public static List<string> History(Record r){try{return JsonSerializer.Deserialize<List<string>>(r.Get("catSectorHistory","[]"))??[];}catch(JsonException){throw new InvalidDataException("Повреждена история отраслевых профилей");}}
    public static bool Has(Record r,string id)=>r.Get("catSectorVersion")==Pack.Version&&Acts(r).Any(a=>a.Id==id&&Scope(a,r)==true);
    public static string Floor(Record r)=>Has(r,"796")&&r.Get("catSectorDependencyCategory") is "I" or "II" or "III"?r.Get("catSectorDependencyCategory"):Has(r,"303")&&Fact(r,"registryFailure")==true?"II":"";
    public static int MaxReviewMonths(Record r)=>Has(r,"796")||Has(r,"1487")?Workflow.SuggestedCategory(r) switch{"I"=>60,"II"=>36,"III"=>24,_=>12}:60;
    public static List<string> Issues(Record r,Record obj)
    {
        var issues=new List<string>();var acts=Acts(r,obj);if(acts.Count==0&&r.Get("catSectorVersion").Length==0)return issues;
        if(r.Get("catSectorVersion")!=Pack.Version||r.Get("catSectorSignature")!=Signature(r,obj)){issues.Add("Признаки объекта или отраслевой профиль изменились: откройте «Отраслевые особенности» и примените актуальный подбор; подтверждения сохранятся");return issues;}
        foreach(var f in Facts(r))if(Fact(r,f.Key)==null)issues.Add("Уточните отраслевой признак: "+f.Label);
        if(acts.Any(a=>Scope(a,r)==false)&&r.Get("catSectorScopeRationale").Trim().Length==0)issues.Add("Обоснуйте неприменение отраслевого акта по его области действия");
        if(acts.Any(a=>Scope(a,r)==true)){
            if(r.Get("catSectorStatus")!=CategorizationRules.SectorStatuses[1])issues.Add("Утверждённые отраслевые особенности нельзя заменить отметкой об их отсутствии");
            foreach(var a in acts.Where(a=>Scope(a,r)==true))if(!r.Get("catIndustryAct").Contains(a.Citation))issues.Add("В нормативном основании отсутствует подобранный акт: "+a.Citation);
            if(r.Get("catSectorFactsProof").Trim().Length==0)issues.Add("Укажите документы, подтверждающие отраслевые признаки и статус субъекта");
            if(r.Get("catIndustryMethod").Trim().Length==0||r.Get("catIndustryData").Trim().Length==0)issues.Add("Заполните отраслевые признаки, метод расчёта и дополнительные исходные данные");
        }
        if(Has(r,"246")&&Fact(r,"rdReady")==false)issues.Add("По №246 п.11 категорирование НИОКР / научных результатов проводится не ниже 7-го уровня готовности; уточните границы объекта и исходные данные");
        if(Has(r,"796")&&!new[]{"indGoz","indMilitary","indDeclaration"}.Any(k=>Fact(r,k)==true)&&r.Get("catSectorScopeRationale").Trim().Length==0)issues.Add("Обоснуйте результат проверки отраслевых признаков значимости по №796 п.10");
        if(Has(r,"1487")&&!new[]{"indDeclaration","indDangerous","indEquipment","indLift","indExplosive"}.Any(k=>Fact(r,k)==true)&&r.Get("catSectorScopeRationale").Trim().Length==0)issues.Add("Обоснуйте результат проверки отраслевых признаков значимости по №1487 пп.10–11");
        if(Has(r,"402")&&new[]{"commMin","commRkn","universal"}.Any(k=>Fact(r,k)==true)&&r.Get("catSectorCommission").Trim().Length==0)issues.Add("Укажите согласованных отраслевых представителей комиссии по №402 п.5");
        if(Has(r,"796")){
            if(!new[]{"Нет зависимости","I","II","III"}.Contains(r.Get("catSectorDependencyCategory")))issues.Add("Оцените категорию объекта зависимости по №796 п.8 либо подтвердите отсутствие зависимости");
            if(r.Get("catSectorDependencyProof").Trim().Length==0)issues.Add("Укажите документы по зависимости и категории связанного объекта; сведения чужой организации автоматически не подставляются");
        }
        foreach(var q in r.Questions){var rule=Indicator(r,q.Code);if(q.SectorNeedsReview)issues.Add(q.Code+": повторно проверьте перенесённый расчёт после изменения отраслевого профиля");
            if(rule.State==Excluded&&q.Answer is not "Не применимо" and not CategorizationRules.Skipped)issues.Add(q.Code+": показатель исключён отраслевыми особенностями; проверьте результат");
            if(rule.State==Required&&q.Answer=="Не применимо"&&q.SectorExclusionBasis.Trim().Length==0)issues.Add(q.Code+": для неприменимости после отраслевого подбора укажите применимый пункт акта и отдельное обоснование в подробной форме; нулевой ущерб не означает неприменимость");
            if(rule.State==Required&&q.Answer!=CategorizationRules.Skipped&&(q.SectorData.Trim().Length==0||q.SectorCalculation.Trim().Length==0))issues.Add(q.Code+": укажите отраслевые исходные данные и расчёт / экспертную оценку в подробной форме");
        }
        if(Has(r,"303")&&Fact(r,"registryFailure")==true&&r.Questions.SingleOrDefault(q=>q.Code=="127.6") is {} q6&&q6.Answer is not "II" and not CategorizationRules.Skipped)issues.Add("127.6: при невыполнении полномочия применяется II категория по №303 п.12");
        var max=MaxReviewMonths(r);if(int.TryParse(r.Get("catReviewIntervalMonths"),out var months)&&months>max)issues.Add("Отраслевой срок пересмотра: не более "+max+" месяцев для текущего результата");
        if(CategorizationRules.TryDate(r.Get("actDate"),out var date)&&CategorizationRules.TryDate(r.Get("nextReview"),out var next)&&next>date.AddMonths(max))issues.Add("Следующий пересмотр превышает применимый срок "+max+" месяцев");
        return issues;
    }
    public static IEnumerable<(string Label,string Value)> Description(Record r)
    {
        if(r.Get("catSectorVersion").Length==0)yield break;
        yield return ("Отраслевой подбор",r.Get("catSectorAppliedSpheres")+"; версия "+r.Get("catSectorVersion"));
        yield return ("Подтверждение признаков",r.Get("catSectorFactsProof"));
        foreach(var f in Facts(r))yield return (f.Label,r.Get("catFact_"+f.Key,"Не определено"));
        foreach(var a in Acts(r)){yield return (a.Citation,a.Clauses+"\n"+a.Inputs+"\n"+a.Commission+"\n"+a.Delivery+"\n"+a.SourceUrl);}
        yield return ("Обоснование области действия",r.Get("catSectorScopeRationale"));yield return ("Отраслевые представители комиссии",r.Get("catSectorCommission"));
        if(Has(r,"796"))yield return ("Зависимость по №796 п.8",r.Get("catSectorDependencyCategory")+"; "+r.Get("catSectorDependencyProof"));
        yield return ("История отраслевого подбора",History(r).Count+" предыдущих снимков; расчёты и подтверждения сохранены");
    }
    public static string Evidence(Question q)
    {
        var text=new List<string>();
        if(q.SectorBasis.Length>0&&!q.Rationale.Contains(q.SectorBasis))text.Add("Отраслевое основание: "+q.SectorBasis);
        // A retained calculation from an excluded or skipped row remains in history, not in the current calculation result.
        if(q.Answer!=CategorizationRules.Skipped&&!(q.Answer=="Не применимо"&&q.SectorDisposition==Excluded)){
            if(q.SectorData.Length>0)text.Add("Исходные данные: "+q.SectorData);
            if(q.SectorCalculation.Length>0)text.Add("Расчёт / экспертная оценка: "+q.SectorCalculation);
        }
        if(q.SectorExclusionBasis.Length>0)text.Add("Основание неприменимости: "+q.SectorExclusionBasis);
        return text.Count==0?"":"\n"+string.Join("\n",text);
    }
    public static List<(string Event,string Due,string Basis)> Deadlines(Record r)
    {
        var result=new List<(string,string,string)>();
        if(Has(r,"1487"))result.Add(("Пересмотр прежних решений по отраслевым особенностям","20.03.2027","ПП №1487 п.8: 4 месяца со дня вступления в силу; для прежних решений"));
        if(Has(r,"92")){
            try{result.Add(("Ежегодная информация Минфину / Банку России",CategorizationCalendar.AddWorking(new(DateTime.Today.Year,12,31),10).ToString("dd.MM.yyyy"),"ПП №92 пп.6, 35: не позднее 10-го рабочего дня следующего календарного года"));}catch(InvalidOperationException){result.Add(("Ежегодная информация Минфину / Банку России","Укажите вручную: календарь не включён","ПП №92 пп.6, 35"));}
            if(CategorizationRules.TryDate(r.Get("catSectorRegulatorConfirmationDate"),out var date))try{result.Add(("Отраслевое уведомление после подтверждения пересмотра",CategorizationCalendar.AddWorking(date,10).ToString("dd.MM.yyyy"),"ПП №92 пп.5, 35: 10 рабочих дней со дня подтверждения ФСТЭК"));}catch(InvalidOperationException){result.Add(("Отраслевое уведомление после подтверждения пересмотра","Укажите вручную: календарь не включён","ПП №92 п.5"));}
        }
        return result;
    }
}
