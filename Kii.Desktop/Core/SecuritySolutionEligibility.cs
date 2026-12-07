using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Kii.Core;

public sealed class SolutionCertificate
{
    public string Number {get;set;}="";
    public string Version {get;set;}="";
    public string Authority {get;set;}="ФСТЭК";
    public int TrustLevel {get;set;}
    public int ProtectionClass {get;set;}
    public string Scheme {get;set;}="Не установлен";
    public List<string> Families {get;set;}=[];
    public List<string> CryptoClasses {get;set;}=[];
    public string Until {get;set;}="";
    public string ValidFrom {get;set;}="";
    public string RegistryStatus {get;set;}="Не подтверждён";
    public string RegistryCheckedOn {get;set;}="";
    public string RegistrySourceUrl {get;set;}="";
    public string RegistrySha256 {get;set;}="";
    public string RegistryEdition {get;set;}="";
    public string RegisteredName {get;set;}="";
    public string RegisteredRequirements {get;set;}="";
    public string SupportUntil {get;set;}="";
    public string Describe()=>Authority+" · "+Number+" · "+Version+"\n"+(Authority=="ФСБ"?"Классы СКЗИ: "+string.Join(", ",CryptoClasses):"Уровень доверия: "+(TrustLevel>0?TrustLevel.ToString():"не подтверждён")+"; класс: "+(ProtectionClass>0?ProtectionClass.ToString():"не подтверждён / по ТУ")+"; шкала: "+Scheme)+(Until.Length>0?"; срок: "+Until:"")+"\nРеестр: "+(RegistryStatus=="Подтверждён"&&DateTime.TryParse(Until,out var end)&&end.Date<DateTime.Today?"Запись найдена · срок сертификата истёк":RegistryStatus)+" · срез "+RegistryEdition+" · проверено "+RegistryCheckedOn;
}
public sealed class SecuritySolutionFacts
{
    public string Id {get;set;}="";
    public string CheckedOn {get;set;}="";
    public string SourceUrl {get;set;}="";
    public string SourceSha256 {get;set;}="";
    public bool SourceAvailable {get;set;}
    public string AuditNote {get;set;}="";
    public bool EndpointOnly {get;set;}
    public List<string> Platforms {get;set;}=[];
    public List<SolutionCertificate> Profiles {get;set;}=[];
    public List<string> AdditionalSourceUrls {get;set;}=[];
}
public sealed class SolutionAuditPack
{
    public string Version {get;set;}="";
    public bool RegistersReviewed {get;set;}
    public List<SecuritySolutionFacts> Products {get;set;}=[];
}
public sealed class SolutionRequirements
{
    public int MaxProtectionClass {get;set;}
    public int MaxTrustLevel {get;set;}
    public int MaxSvtClass {get;set;}
    public string CryptoClass {get;set;}="";
    public string Platform {get;set;}="";
    public List<string> Basis {get;set;}=[];
    public List<string> Pending {get;set;}=[];
    public string Summary=>string.Join("\n",Basis.Concat(Pending.Select(p=>"Нужны сведения: "+p)));
}
public enum SolutionDecision { Candidate, VerifyApplicability, VerifyCertificate, Engineering, Excluded }
public sealed record SolutionSuitability(SolutionDecision Decision,string Summary,SolutionRequirements Requirements,SolutionCertificate? Certificate=null)
{
    public bool CanUseInAdvice=>Decision==SolutionDecision.Candidate;
    public string Label=>Decision switch{SolutionDecision.Candidate=>"Сертификат подтверждён · параметры подходят",SolutionDecision.VerifyCertificate=>"Проверить сертификацию",SolutionDecision.Engineering=>"Проектное решение",SolutionDecision.Excluded=>"Не соответствует",_=>"Проверить применимость"};
    public string OptionKind=>Decision switch{SolutionDecision.Candidate=>"Подтверждённые СЗИ",SolutionDecision.VerifyCertificate=>"Проверка сертификации",SolutionDecision.Engineering=>"Проектное решение",_=>"Проверка применимости"};
}
public static class SecuritySolutionEligibility
{
    public const string Version="2026.12.07.2";
    public const string DeliveryRule="Результат подбора — кандидат, а не разрешение на применение. Сертификат подтверждён по опубликованному срезу реестра, указанному в карточке. Перед внедрением сверьте изменения статуса, точное исполнение и формуляр, совместимость с ОС и оборудованием, все функции исходной меры, поддержку и результаты испытаний. Сертификат на другое изделие или исполнение не переносится автоматически.";
    static readonly Lazy<SolutionAuditPack> loaded=new(()=>{
        using var s=typeof(SecuritySolutionEligibility).Assembly.GetManifestResourceStream("Kii.ReferenceData.security-solution-audit.json")??throw new InvalidDataException("Отсутствует паспорт средств защиты.");
        var pack=JsonSerializer.Deserialize<SolutionAuditPack>(s)!;
        if(pack.Products.Select(p=>p.Id).Distinct().Count()!=pack.Products.Count)throw new InvalidDataException("Повторяющиеся средства защиты в паспорте.");return pack;
    });
    public static SolutionAuditPack Audit=>loaded.Value;
    public static SecuritySolutionFacts Facts(string id)=>Audit.Products.Single(p=>p.Id==id);
    public static bool IsCertificateCurrent(SolutionCertificate p,DateTime date)=>p.RegistryStatus=="Подтверждён"
        &&DateTime.TryParse(p.RegistryCheckedOn,out var reviewed)&&reviewed.Date<=date.Date
        &&DateTime.TryParse(p.ValidFrom,out var from)&&from.Date<=date.Date
        &&DateTime.TryParse(p.Until,out var until)&&until.Date>=date.Date
        &&(p.SupportUntil.Length==0||DateTime.TryParse(p.SupportUntil,out var support)&&support.Date>=date.Date)
        &&p.RegisteredName.Length>0&&p.RegisteredRequirements.Length>0&&p.RegistrySha256.Length==64
        &&Uri.TryCreate(p.RegistrySourceUrl,UriKind.Absolute,out var url)
        &&(p.Authority=="ФСТЭК"?url.Scheme=="https"&&url.Host=="reestr.fstec.ru":p.Authority=="ФСБ"&&url.Host=="clsz.fsb.ru"&&(url.Scheme=="http"||url.Scheme=="https"));
    public static string CertificationSummary(SecuritySolution solution,DateTime date){
        var profiles=Facts(solution.Id).Profiles.Where(p=>IsCertificateCurrent(p,date)).ToList();
        return profiles.Count==0?"Нет действующего подтверждённого сертификата":"Подтверждены по срезу реестра: "+string.Join("; ",profiles.Select(p=>p.Authority+" №"+p.Number+" до "+p.Until));
    }
    public static SolutionRequirements Requirements(Record a,Record? obj)
    {
        var r=new SolutionRequirements();
        string Get(string key)=>ComplianceSelection.Automatic(a)?obj?.Get(key)??a.Get(key):a.Get(key);
        void Add(int number,int svt,string basis){r.MaxProtectionClass=r.MaxProtectionClass==0?number:Math.Min(r.MaxProtectionClass,number);r.MaxTrustLevel=r.MaxTrustLevel==0?number:Math.Min(r.MaxTrustLevel,number);if(svt>0)r.MaxSvtClass=r.MaxSvtClass==0?svt:Math.Min(r.MaxSvtClass,svt);r.Basis.Add(basis+$": класс СЗИ не ниже {number}, уровень доверия не ниже {number}"+(svt>0?$"; СВТ не ниже {svt} класса":"")+". В этих шкалах меньший номер означает более высокое требование.");}
        if(a.ObjectId.Length==0)r.Pending.Add("Оценка не связана с объектом.");
        if(obj==null)r.Pending.Add("Не выбрана карточка системы / объекта.");
        if(obj!=null&&a.ObjectId.Length>0&&(obj.Module!="objects"||obj.Id!=a.ObjectId||obj.OrganizationId!=a.OrganizationId))throw new InvalidOperationException("Карточка оценки и объект должны относиться к одной системе и организации.");
        switch(obj?.Category){case "I":Add(4,5,"КИИ I категории · п.29 №239");break;case "II":Add(5,5,"КИИ II категории · п.29 №239");break;case "III":Add(6,5,"КИИ III категории · п.29 №239");break;default:if(obj?.Category!="Без категории"&&obj?.Get("isKii")!="Нет")r.Pending.Add("Категория КИИ не определена.");break;}
        var gis=Get("regGis");
        if(ComplianceProfiles.GisKinds.Skip(2).Contains(gis)){if(int.TryParse(Get("regGisClass"),out var n)&&n is >=1 and <=3)Add(n+3,0,"ИС класса "+n+" · п.72 №117");else r.Pending.Add("Класс государственной / муниципальной ИС не определён.");}
        else if(gis!="Нет")r.Pending.Add("Статус ИС по №117 не определён.");
        if(Get("regPd")=="Да"&&gis!="ГИС"){if(int.TryParse(Get("regPdLevel"),out var n)&&n is >=1 and <=4)Add(Math.Min(6,n+3),n==4?6:5,"Уровень защищённости ПДн "+n+" · п.12 №21");else r.Pending.Add("Не указан уровень защищённости ПДн.");}
        if(Get("regAsutp")=="Да"&&obj?.Category is not ("I" or "II" or "III")){if(int.TryParse(Get("regAsutpClass"),out var n)&&n is >=1 and <=3)Add(n+3,5,"АСУ ТП класса "+n+" · №31");else r.Pending.Add("Не указан класс АСУ ТП.");}
        if(Get("regPd") is not ("Да" or "Нет"))r.Pending.Add("Признак обработки персональных данных не определён.");
        if(Get("regAsutp") is not ("Да" or "Нет"))r.Pending.Add("Применимость требований к АСУ ТП не определена.");
        if(Get("regCrypto") is not ("Да" or "Нет"))r.Pending.Add("Необходимость криптографической защиты не определена.");
        r.Platform=obj?.Get("regProtectionOs")??"";if(r.Platform.Length==0)r.Platform=Get("regProtectionOs");
        r.CryptoClass=Get("regCryptoClass");
        if(obj?.Category is "I" or "II" or "III")r.Basis.Add("№239 пп.28–31: оценка соответствия может проводиться сертификацией, испытаниями или приёмкой в предусмотренных случаях. Каталог проверяет сертифицированные исполнения; альтернативный путь требует отдельной программы и протокола, а не обхода проверки класса.");
        return r;
    }
    public static bool NumericMatch(SolutionRequirements required,SolutionCertificate certificate)
    {
        if(certificate.Authority!="ФСТЭК")return false;
        if(certificate.Scheme=="СВТ"&&required.MaxSvtClass==0&&required.MaxProtectionClass>0)return false;
        int max=certificate.Scheme=="СВТ"?required.MaxSvtClass:required.MaxProtectionClass;
        return (required.MaxTrustLevel==0||certificate.TrustLevel>0&&certificate.TrustLevel<=required.MaxTrustLevel)
            &&(max==0||certificate.Scheme=="ТУ"||certificate.ProtectionClass>0&&certificate.ProtectionClass<=max);
    }
    public static SolutionSuitability Check(SecuritySolution s,Record a,Record? obj,string family="",DateTime? date=null)
    {
        var now=date??DateTime.Today;var required=Requirements(a,obj);var facts=Facts(s.Id);
        if(s.Evidence is CertificationEvidence.Service or CertificationEvidence.ProjectSpecific)return new(SolutionDecision.Engineering,"Услуга или инженерная система не является сертифицированной альтернативой СЗИ. Подтверждение определяется проектом; обязанности по защите сохраняются.",required);
        if(facts.EndpointOnly&&(required.Platform is "Windows" or "Linux" or "Аврора")&&!facts.Platforms.Contains(required.Platform))return new(SolutionDecision.Excluded,"Заявленная платформа средства не совпадает с платформой целевых узлов: "+required.Platform+".",required);
        if(s.NeedsCertificateReview(now)&&!facts.Profiles.Any(p=>IsCertificateCurrent(p,now)))return new(SolutionDecision.VerifyCertificate,s.Status(now),required);
        if(family.Length==0&&facts.Profiles.Count>0&&facts.Profiles.All(p=>p.Authority=="ФСБ"))family="crypto";
        string cryptoFlag=ComplianceSelection.Automatic(a)?obj?.Get("regCrypto")??"":a.Get("regCrypto");
        if(family=="crypto"&&cryptoFlag=="Нет")return new(SolutionDecision.VerifyApplicability,"Признак необходимости СКЗИ противоречит выбранной криптографической мере. Уточните применимость и модель нарушителя.",required);
        var profiles=facts.Profiles.Where(p=>family.Length==0||p.Families.Contains(family)).Where(p=>(family=="crypto")== (p.Authority=="ФСБ")).ToList();
        if(profiles.Count==0)return new(SolutionDecision.VerifyApplicability,"Нет подтверждённых характеристик сертифицированного исполнения для этой функции. Сначала получить сертификат, формуляр и сведения о покрываемых функциях. "+facts.AuditNote,required);
        var rejected=new List<string>();var incomplete=new List<string>();
        foreach(var p in profiles){
            if(!IsCertificateCurrent(p,now)){incomplete.Add(p.Version+": действующий сертификат и поддержка не подтверждены официальной публикацией на дату подбора. "+p.RegistryStatus+"; срок "+p.Until);continue;}
            if(DateTime.TryParse(p.Until,out var until)&&until.Date<now.Date){incomplete.Add(p.Version+": срок сертификата в публикации истёк.");continue;}
            if(p.Authority=="ФСБ"){
                if(string.IsNullOrEmpty(required.CryptoClass)||required.CryptoClass=="Не определён"){incomplete.Add("Класс СКЗИ выбирается по модели нарушителя и условиям применения. Категория КИИ его не определяет.");continue;}
                if(!p.CryptoClasses.Contains(required.CryptoClass)){incomplete.Add(p.Version+": требуемое исполнение "+required.CryptoClass+" не подтверждено.");continue;}
            }else{
                if(p.TrustLevel==0||p.Scheme=="Не установлен"||(p.Scheme!="ТУ"&&p.ProtectionClass==0)){incomplete.Add(p.Version+": не подтверждён класс, уровень доверия или применимая шкала оценки.");continue;}
                if(p.Scheme=="СВТ"&&required.MaxSvtClass==0&&required.MaxProtectionClass>0){incomplete.Add("Для этой области не установлен сопоставимый порог СВТ: класс СВТ не сравнивается напрямую с классом СЗИ.");continue;}
                if(!NumericMatch(required,p)){rejected.Add(p.Version+": класс / уровень доверия не достигает требований объекта.");continue;}
            }
            var pending=new List<string>(required.Pending);
            
            if(string.IsNullOrWhiteSpace(p.Number)||p.Number.StartsWith("Уточнить")||p.Number.StartsWith("Сертификаты"))pending.Add("Не подтверждён номер сертификата конкретного исполнения.");
            if(p.Scheme=="ТУ"&&required.MaxProtectionClass>0)pending.Add("Сертификация по ТУ не задаёт типовой класс защиты: проверить отсутствие отдельного профиля / класса для функций и условия применимости по сертификату и формуляру.");
            if(!DateTime.TryParse(p.Until,out _))pending.Add("В данных не подтверждён срок действия сертификата конкретного исполнения.");
            if(facts.EndpointOnly&&required.Platform is not ("Windows" or "Linux" or "Аврора"))pending.Add("Уточните платформы целевых узлов и ОС сертифицированной поставки.");
            if(s.Id=="cyber-storage")pending.Add("Это дополнительное хранилище: оно не заменяет систему резервного копирования и восстановления приложений.");
            if(s.Id=="red-db")pending.Add("Проверить возможность миграции приложений на новую СУБД. Замена СУБД не является прозрачной установкой наложенного средства.");
            if(obj?.Type=="АСУ"||(ComplianceSelection.Automatic(a)?obj?.Get("regAsutp"):a.Get("regAsutp"))=="Да")pending.Add("Для АСУ ТП согласуйте влияние на технологический процесс, режим обследования и совместимость со SCADA / ПЛК; общее назначение продукта этого не подтверждает.");
            if(pending.Count>0)return new(SolutionDecision.VerifyApplicability,string.Join("\n",pending)+"\n"+p.Describe(),required,p);
            return new(SolutionDecision.Candidate,"Заявленные параметры исполнения соответствуют проверенным числовым требованиям. "+p.Describe()+"\n"+DeliveryRule,required,p);
        }
        return incomplete.Count>0?new(SolutionDecision.VerifyApplicability,string.Join("\n",incomplete.Concat(rejected)),required):new(SolutionDecision.Excluded,string.Join("\n",rejected),required);
    }
    public static string Stamp(Record a,Record? obj,Control control)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new{Version,a.Id,a.ObjectId,a.OrganizationId,Fields=a.Fields,Object=obj,control.Code,control.Name,control.Domain,control.SourceId,control.Requirements,Audit=Audit.Version}))));
}
