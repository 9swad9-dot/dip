using System.Globalization;
using System.Text.Json;
namespace Kii.Core;

public sealed record AssetField(string Key,string Label,bool Multiline=false,string[]? Options=null,bool Date=false);
public sealed record AssetGroup(string Title,AssetField[] Fields);
public sealed class AssetProperty
{
    public string Name { get; set; }="";
    public string Value { get; set; }="";
    public string Unit { get; set; }="";
    public string Note { get; set; }="";
}
public static class AssetSchema
{
    public const string CustomKey="assetCustomProperties";
    public static readonly string[] Roles=["Автоматически по типу","Оборудование","Общесистемное ПО","Прикладное ПО","Средство защиты","Не включать в технический состав"];
    public static readonly AssetField[] Basic=[
        new("inventory","Инвентарный / учётный номер"),new("serial","Серийный номер / идентификатор"),
        new("quantity","Количество"),new("unit","Единица учёта",Options:["шт.","компл.","экземпляр","лицензия","м","км","ГБ","ТБ","услуга"]),
        new("department","Подразделение"),new("location","Расположение / адрес размещения",true),new("admin","Технический владелец / администратор"),
        new("criticality","Критичность",Options:["Критическая","Высокая","Средняя","Низкая"]),
        new("purpose","Назначение и выполняемые функции",true),new("manufacturer","Производитель / разработчик"),new("model","Модель / продукт / обозначение"),
        new("vendor","Производитель и модель — ранее заполненные сведения"),new("form236Role","Включение в технический состав формы №236",Options:Roles)];
    public static readonly AssetGroup[] Specifications=[
        new("Оборудование и технологические компоненты",[
            new("hardwareRevision","Аппаратная ревизия / исполнение"),new("formFactor","Форм-фактор / тип установки"),new("cpu","Процессор / контроллер и архитектура"),
            new("ram","Оперативная память"),new("storage","Накопители, ёмкость и RAID",true),new("interfaces","Интерфейсы и порты",true),
            new("firmware","Прошивка / микропрограмма и версия"),new("power","Питание, мощность и резервирование"),new("rack","Здание, помещение, стойка и юнит"),
            new("technology","Технологический процесс / контролируемое оборудование",true),new("technicalParameters","Диапазоны, точность, производительность и другие параметры",true)]),
        new("Программы, виртуальные ресурсы и сервисы",[
            new("os","Установленная ОС / системное ПО и версия"),new("softwareVersion","Версия продукта / сборка"),new("platform","Платформа, среда выполнения и зависимости",true),
            new("installation","Путь установки / адрес сервиса / ресурс"),new("deployment","Развёртывание",Options:["Физическое устройство","Виртуальная машина","Контейнер","Локальная установка","Облачный сервис","Гибридное"]),
            new("host","Хост / кластер / гипервизор / среда"),new("cloudProvider","Поставщик облака / ЦОД и регион размещения"),new("serviceLevel","Доступность, SLA и часы работы"),
            new("licenseType","Вид лицензии / право использования"),new("licenseNumber","Номер лицензии / договора"),new("licenseQuantity","Количество лицензий / пользователей"),
            new("licenseExpiry","Срок действия лицензии",Date:true),new("repository","Репозиторий / источник дистрибутива / контрольная сумма",true)]),
        new("Сеть и взаимодействия",[
            new("ip","IP-адреса / сетевые имена",true),new("hostname","Имя узла / FQDN"),new("mac","MAC-адреса",true),new("networkZone","Сетевой сегмент / зона доверия"),
            new("vlan","VLAN / VRF / подсети"),new("gateway","Шлюз / маршрутизация / DNS",true),new("protocols","Протоколы, порты и направления обмена",true),
            new("connections","Подключения, линии и взаимодействующие активы",true),new("internetAccess","Доступ к внешним сетям",Options:["Нет","Входящий","Исходящий","Двусторонний","Через посредника"]),
            new("remoteAccess","Удалённый доступ и администрирование",true)]),
        new("Информация, документы и носители",[
            new("informationOwner","Владелец информации"),new("informationTypes","Виды информации и категории данных",true),new("confidentiality","Режим доступа / конфиденциальность",true),
            new("dataFormat","Форматы, структура и объём"),new("dataSource","Источники и получатели информации",true),new("dataStorage","Места хранения / идентификаторы носителей",true),
            new("retention","Сроки хранения / архивирование / уничтожение",true),new("legalBasis","Правовые и договорные основания обработки",true)])];
    public static readonly AssetGroup[] Operations=[
        new("Учёт и жизненный цикл",[
            new("ownership","Основание владения",Options:["Собственность","Аренда","Лизинг","Лицензия","Услуга","Безвозмездное пользование"]),
            new("supplier","Поставщик / подрядчик"),new("contract","Договор / закупка / документ приёмки",true),new("purchaseDate","Дата приобретения / получения",Date:true),
            new("commissionDate","Дата ввода в эксплуатацию",Date:true),new("supportUntil","Окончание поддержки / эксплуатации",Date:true),new("warrantyUntil","Окончание гарантии",Date:true),
            new("decommissionDate","Дата вывода из эксплуатации",Date:true),new("maintenance","Обслуживание, регламент и обслуживающая организация",true),new("lastInventory","Дата последней инвентаризации",Date:true),
            new("custodian","Материально ответственное лицо / хранитель"),new("dependencies","Зависимости и влияние на критические процессы",true)]),
        new("Защита и восстановление",[
            new("accessControl","Группы доступа, роли и привилегии",true),new("protection","Применяемые средства и меры защиты",true),new("certification","Сертификаты и документы об оценке соответствия СЗИ либо сведения о непроведении оценки",true),
            new("certificateUntil","Срок действия сертификата",Date:true),new("logging","Регистрация событий и контроль состояния",true),new("updates","Обновления, уязвимости и ограничения поддержки",true),
            new("backup","Резервное копирование: состав, периодичность и хранение",true),new("recovery","Восстановление, резервирование и результаты проверок",true),
            new("rto","Допустимое время восстановления (RTO)"),new("rpo","Допустимая потеря данных (RPO)"),new("physicalProtection","Физическая защита и условия размещения",true)])];
    public static IEnumerable<AssetField> Fields=>Basic.Concat(Specifications.Concat(Operations).SelectMany(g=>g.Fields));
    public static bool Relevant(Record asset,int group)
    {
        if(!Modules.AssetTypes.Contains(asset.Type)||asset.Type=="Другое")return true;
        var information=asset.Type is "Информационный ресурс" or "База данных" or "Набор данных" or "Документ / архив" or "Съёмный носитель";
        var organization=asset.Type is "Помещение / площадка" or "Должность / роль";
        var software=asset.Type is "Операционная система" or "Системное ПО" or "Гипервизор" or "СУБД" or "Приложение" or "Прикладное ПО" or "Микросервис" or "Облачный сервис" or "Услуга";
        return group switch{0=>!information&&!organization&&!software,1=>!information&&!organization,2=>!organization&&!information,3=>information||software||asset.Type=="Информационная система",_=>true};
    }
    public static bool RelevantBasic(Record asset,string key)=>key switch{"serial"=>Relevant(asset,0)||asset.Type=="Съёмный носитель","manufacturer" or "model"=>Relevant(asset,0)||Relevant(asset,1),_=>true};
    public static List<AssetProperty> Properties(Record asset)
    {
        if(asset.Get(CustomKey).Length==0)return [];
        try{var items=JsonSerializer.Deserialize<List<AssetProperty>>(asset.Get(CustomKey))??throw new JsonException();if(items.Any(p=>p==null))throw new JsonException();foreach(var p in items){p.Name??="";p.Value??="";p.Unit??="";p.Note??="";}return items;}
        catch(JsonException){throw new InvalidOperationException("Не удалось прочитать дополнительные характеристики актива.");}
    }
    public static string Role(Record asset)
    {
        var role=asset.Get("form236Role");if(role.Length>0&&role!=Roles[0])return role;
        return asset.Type switch{
            "Средство защиты"=>"Средство защиты",
            "Операционная система" or "Системное ПО" or "Гипервизор" or "СУБД"=>"Общесистемное ПО",
            "Приложение" or "Прикладное ПО" or "Микросервис"=>"Прикладное ПО",
            "Информационный ресурс" or "База данных" or "Набор данных" or "Документ / архив" or "Облачный сервис" or "Услуга" or "Должность / роль" or "Помещение / площадка"=>"Не включать в технический состав",
            _=>"Оборудование"};
    }
    public static string Product(Record asset)=>string.Join(" · ",new[]{asset.Get("manufacturer"),asset.Get("model")}.Where(v=>v.Length>0)) is {Length:>0} product?product:asset.Get("vendor");
    public static string Software(Record asset)=>string.Join(" · ",new[]{Product(asset),asset.Get("softwareVersion")}.Where(v=>v.Length>0));
    public static decimal Quantity(Record asset)=>asset.Get("quantity").Length==0?1:decimal.Parse(asset.Get("quantity").Replace(',','.'),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture);
    public static void Validate(Record asset)
    {
        // Existing cards may have an empty type; preserve their ability to be edited.
        foreach(var key in new[]{"quantity","licenseQuantity"})if(asset.Get(key).Length>0&&(!decimal.TryParse(asset.Get(key).Replace(',','.'),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var amount)||amount<=0))throw new InvalidOperationException("Укажите положительное число: "+Fields.Single(f=>f.Key==key).Label+".");
        foreach(var field in Fields.Where(f=>f.Date))if(asset.Get(field.Key).Length>0&&!DateTime.TryParseExact(asset.Get(field.Key),"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out _))throw new InvalidOperationException("Неверная дата: "+field.Label+".");
        if(asset.Get("commissionDate").Length>0&&asset.Get("decommissionDate").Length>0&&string.CompareOrdinal(asset.Get("commissionDate"),asset.Get("decommissionDate"))>0)throw new InvalidOperationException("Дата вывода из эксплуатации не может предшествовать дате ввода.");
        if(asset.Get("form236Role").Length>0&&!Roles.Contains(asset.Get("form236Role")))throw new InvalidOperationException("Выберите способ включения актива в форму №236.");
        var properties=Properties(asset);if(properties.Any(p=>p==null||string.IsNullOrWhiteSpace(p.Name)))throw new InvalidOperationException("Укажите название каждой дополнительной характеристики.");
        if(properties.GroupBy(p=>p.Name.Trim(),StringComparer.OrdinalIgnoreCase).Any(g=>g.Count()>1))throw new InvalidOperationException("Названия дополнительных характеристик не должны повторяться.");
    }
}
