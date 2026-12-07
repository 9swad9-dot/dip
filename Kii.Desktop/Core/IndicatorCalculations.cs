using System.Globalization;
using System.Text.Json;
namespace Kii.Core;

public sealed record FormulaInput(string Key,string Label,string Unit,int Count=1,bool Positive=false,bool Integer=false,int MinCount=0);
public sealed record FormulaDefinition(string Id,string Act,string Code,string Clause,string Title,string Unit,string Expression,FormulaInput[] Inputs,Func<Dictionary<string,decimal[]>,decimal> Evaluate,string Note="",string RelatedAct="");
public sealed class CalculationInput
{
    public string Key {get;set;}="";public string Values {get;set;}="";public string Unit {get;set;}="";public string Period {get;set;}="";public string Source {get;set;}="";
}
public sealed class CalculationTrace
{
    public string FormulaId {get;set;}="";public string Version {get;set;}="";public string Act {get;set;}="";public string Clause {get;set;}="";public string QuestionCode {get;set;}="";
    public string Expression {get;set;}="";public string Unit {get;set;}="";public decimal Result {get;set;}public string SourceSha256 {get;set;}="";
    public string RelatedSourceSha256 {get;set;}="";
    public DateTime Calculated {get;set;}=DateTime.Now;public List<CalculationInput> Inputs {get;set;}=[];public string Trace {get;set;}="";
    public string Number=>Result.ToString("0.############################",CultureInfo.InvariantCulture);
}
public static class IndicatorCalculations
{
    public const string Version="2026.12.06.1";
    static decimal V(Dictionary<string,decimal[]> x,string key)=>x[key][0];
    static decimal Mean(Dictionary<string,decimal[]> x,string key)=>x[key].Average();
    static FormulaInput Rub(string key,string label,int count=1,bool positive=false)=>new(key,label,"руб.",count,positive);
    static FormulaInput Time(string key,string label,string unit="сут.")=>new(key,label,unit);
    public static readonly IReadOnlyList<FormulaDefinition> All=Build();
    static List<FormulaDefinition> Build()
    {
        var list=new List<FormulaDefinition>();
        void Add(string id,string act,string code,string clause,string title,string unit,string formula,FormulaInput[] inputs,Func<Dictionary<string,decimal[]>,decimal> calc,string note="")=>list.Add(new(id,act,code,clause,title,unit,formula,inputs,calc,note));
        void Ratio(string act,string code,string clause,string title,string numerator="Снижение выплат",string denominator="Прогноз доходов федерального бюджета за каждый из трёх плановых лет",int years=3)=>Add(act+"."+code,act,"127."+code,clause,title,"%","П = A / среднее(B) × 100",[Rub("A",numerator),Rub("B",denominator,years,true)],x=>V(x,"A")/Mean(x,"B")*100);
        Ratio("4","8","п.18","Ущерб субъекту · атомная энергия","Суммарное снижение доходов (ущерб) с обязательными платежами","Доходы за каждый из пяти прошедших лет",5);
        Ratio("4","9","п.19","Ущерб федеральному бюджету · атомная энергия");
        Add("92.9","92","127.9","пп.41–46","Ущерб бюджету · финансовый рынок","%","П9 = (среднее(S) / (365 × 24) × max(C) / среднее(D) + 0,2 × среднее(U) / среднее(D)) × 100",[new("S","Максимальное время простоя Si по каждому имеющемуся году (1–3 значения)","ч",3,MinCount:1),Rub("C","Годовые отчисления в бюджеты за последние 3 года",3),Rub("U","Сопутствующий экономический ущерб за последние 3 года",3),Rub("D","Прогноз доходов федерального бюджета на 3 плановых года",3,true)],x=>(Mean(x,"S")/(365*24)*x["C"].Max()/Mean(x,"D")+0.2m*Mean(x,"U")/Mean(x,"D"))*100,"Si определяется по максимальному из показателей п.43. Состав сопутствующего ущерба — п.45. Для субъектов п.40б–в используйте последний год согласно п.41.");
        foreach(var f in new[]{("10","47","Переводы денежных средств","млн. операций","Количество операций за год"),("10(1)","48","Клиринг","трлн. руб.","Размер исполненных обязательств за последние 12 месяцев"),("10(2)","49","Центральный депозитарий","тыс. шт.","Количество ценных бумаг за последние 12 месяцев")})Add("92."+f.Item1,"92","127."+f.Item1,"п."+f.Item2,f.Item3,f.Item4+" / сут.","К = A / 365",[new("A",f.Item5,f.Item4)],x=>V(x,"A")/365);
        Add("92.10(3)","92","127.10(3)","п.50","Негосударственный пенсионный фонд","млрд. руб.","К = PA + PR",[new("PA","Пенсионные накопления на 10-й рабочий день года","млрд. руб."),new("PR","Пенсионные резервы","млрд. руб.")],x=>V(x,"PA")+V(x,"PR"));
        foreach(var f in new[]{("10(4)","51","Активы страховой организации на 10-й рабочий день года","млрд. руб."),("10(5)","52","Договоры с кредитными организациями на 10-й рабочий день года","шт."),("10(6)","53","Микрозаймы за годовой отчётный период","млрд. руб."),("10(7)","54","Кредитные истории в БКИ","млн. ед.")})Add("92."+f.Item1,"92","127."+f.Item1,"п."+f.Item2,f.Item3,f.Item4,"К = A",[new("A",f.Item3,f.Item4,Integer:f.Item1=="10(5)")],x=>V(x,"A"));
        Add("303.5б","303","127.5.б","п.11","Время отсутствия доступа к услуге ЕГРН","%","П2 = (Tпу − Tпростоя) / Tпу × 100",[new("Tpu","Время предоставления услуги по закону","ч",Positive:true),Time("Tdown","Время простоя (значение показателя 1)","ч")],x=>(V(x,"Tpu")-V(x,"Tdown"))/V(x,"Tpu")*100,"Воспроизведена формула п.11. При выходе результата за диапазон 0–100% требуется экспертное обоснование; формула автоматически не заменяется долей простоя.");
        Add("303.9","303","127.9","п.14","Ущерб бюджету · ЕГРН","%","ΔДБ = среднее(ГУ) / 365 × T; П4 = ΔДБ / среднее(B) × 100",[Rub("GU","Прогноз поступлений от госуслуг за 3 плановых года",3),Time("T","Максимально допустимый простой"),Rub("B","Прогноз доходов федерального бюджета за 3 плановых года",3,true)],x=>Mean(x,"GU")/365*V(x,"T")/Mean(x,"B")*100);
        foreach(var (code,years,clause) in new[]{("8",5,"п.12"),("9",3,"п.13")})Add("356."+code,"356","127."+code,clause,"Ущерб · ракетно-космическая промышленность","%","U = (среднее(R) + среднее(N)) / 365 × Δt; П = U / среднее(R) × 100; Δt = tустр − tрегл; если Δt < 0, Δt = tрегл",[Rub("R","Годовые доходы за каждый из "+years+" прошедших лет",years,true),Rub("N","Налоги в федеральный бюджет за каждый из "+years+" прошедших лет",years),Time("Tfix","Время устранения последствий"),Time("Treg","Регламентное время обслуживания / ремонта")],x=>(Mean(x,"R")+Mean(x,"N"))/365*(V(x,"Tfix")>=V(x,"Treg")?V(x,"Tfix")-V(x,"Treg"):V(x,"Treg"))/Mean(x,"R")*100,"Сохранён знаменатель Rгод из опубликованной формулы, в том числе для п.13. Исходные времена вводятся в сутках.");
        Add("402.8","402","127.8","пп.16–17","Изменение дохода · связь","%","П8 = |(Dфакт − среднее(D)) / среднее(D) × 100|",[Rub("Fact","Доход за оцениваемый период с обязательными платежами"),Rub("D","Годовые доходы за каждый из 5 прошедших лет",5,true)],x=>Math.Abs((V(x,"Fact")-Mean(x,"D"))/Mean(x,"D")*100));
        Ratio("402","9","п.18","Ущерб федеральному бюджету · связь");
        var victims=new[]{new FormulaInput("m","Потерпевшие: вред жизни и здоровью","чел.",Integer:true),new FormulaInput("p","Потерпевшие: нарушение условий жизнедеятельности","чел.",Integer:true),new FormulaInput("t","Потерпевшие: вред имуществу физических лиц","чел.",Integer:true),new FormulaInput("u","Потерпевшие: вред имуществу юридических лиц","организаций",Integer:true)};
        decimal Claims(Dictionary<string,decimal[]> x)=>3_000_000*(V(x,"m")+V(x,"p"))+750_000*V(x,"t")+1_000_000*V(x,"u");
        foreach(var act in new[]{"796","1487"}){
            var cost=act=="796"?new[]{Rub("C1","Общая стоимость объекта Cо"),Rub("C2","Пусконаладочные работы Cп"),Rub("C3","Иные затраты Cи")}:new[]{Rub("C1","Ущерб от прерывания процессов Cп"),Rub("C2","Иные затраты Cв (включая утрату объекта при применимости)")};
            decimal Damage(Dictionary<string,decimal[]> x)=>cost.Sum(f=>V(x,f.Key))+Claims(x)+V(x,"X");
            var common=cost.Concat(victims).Append(Rub("X","Ущерб ранее произошедших инцидентов (0 при отсутствии)")).ToArray();
            Add(act+".8",act,"127.8",act=="796"?"пп.18–23":"пп.15–16; №796 пп.18–20, 23","Ущерб субъекту · "+(act=="796"?"ОПК":"промышленность"),"%","C = сумма затрат; A = 3 000 000 × (m + p) + 750 000 × t + 1 000 000 × u; Uy8 = C + A + X; U8 = Uy8 / среднее(D5) × 100",common.Append(Rub("D5","Доходы за 5 прошедших лет",5,true)).ToArray(),x=>Damage(x)/Mean(x,"D5")*100);
            Add(act+".9",act,"127.9",act=="796"?"пп.24–28; пп.19, 22–23":"пп.17–21; пп.15–16","Ущерб бюджету · "+(act=="796"?"ОПК":"промышленность"),"%","Uy8 = сумма затрат + A + X; Kн = среднее(N3) / среднее(D3); Uy9 = Uy8 × Kн; U9 = Uy9 / Bср × 100",common.Concat(new[]{Rub("N3","Налоги в федеральный бюджет за 3 прошедших года",3),Rub("D3","Доходы за 3 прошедших года",3,true),Rub("Bavg","Bср / Nуср: годовой доход федерального бюджета, определённый комиссией",positive:true)}).ToArray(),x=>Damage(x)*Mean(x,"N3")/Mean(x,"D3")/V(x,"Bavg")*100,act=="796"?"Nуср задаётся комиссией по п.25. В сохранённой публикации в формуле усреднения стоит делитель b, определённый как первый год периода; калькулятор не заменяет его на 3. Зафиксируйте основание принятой величины Nуср.":"Nуср определяется по п.19 за планируемые 3 года. Укажите реквизиты закона о бюджете.");
            Add(act+".13а",act,"127.13.а",act=="796"?"пп.34–37":"п.14; №796 пп.34–37","Снижение выпуска по ГОЗ","%","Vmax = Bmax × Tгоз; Vинц = Bmax × Tинц; ΔV = (1 − (Vmax − Vинц) / Vгоз) × 100",[new("Rate","Максимальная скорость выпуска","ед. / сут.",Positive:true),Time("Tgoz","Время выполнения ГОЗ"),Time("Tincident","Время прекращения регламентной работы"),new("Volume","Полный объём продукции по ГОЗ","ед.",Positive:true)],x=>(1-(V(x,"Rate")*V(x,"Tgoz")-V(x,"Rate")*V(x,"Tincident"))/V(x,"Volume"))*100,"Если выражение в скобках ≤ 0, дальнейший расчёт по п.35 не производится. Результат сохраняется для экспертного решения; автоматическое присвоение категории не выполняется.");
            Add(act+".13б",act,"127.13.б",act=="796"?"пп.38–39":"п.14; №796 пп.38–39","Время изготовления продукции по ГОЗ","%","T = (1 − tнорм / tненорм) × 100; tненорм = сумма времени операций",[new("Normal","Сумма времени штатных операций","ч",Positive:true),new("Abnormal","Сумма времени нештатных операций (с учётом восстановления)","ч",Positive:true)],x=>(1-V(x,"Normal")/V(x,"Abnormal"))*100,"При полной остановке и отсутствии альтернативного способа расчёт не производится — применяется экспертное решение по условиям п.39.");
        }
        foreach(var f in list.Where(f=>f.Act=="796"&&f.Code.StartsWith("127.13.")).ToList())list.Add(f with{Id="356."+f.Id,Act="356",Clause="п.15; №796 "+f.Clause,Title=f.Title+" · РКП",RelatedAct="796"});
        foreach(var f in list.Where(f=>f.Act=="92"&&f.Code.StartsWith("127.10")).ToList())list.Add(f with{Id="796."+f.Id,Act="796",Clause="п.30; №92 "+f.Clause,Title=f.Title+" · ОПК",RelatedAct="92"});
        return list;
    }
    public static List<FormulaDefinition> For(string code,IEnumerable<SectorAct> acts){var ids=acts.Select(a=>a.Id).ToHashSet();return All.Where(f=>f.Code==code&&ids.Contains(f.Act)).ToList();}
    public static CalculationTrace Calculate(string id,List<CalculationInput> inputs)
    {
        var f=All.Single(d=>d.Id==id);if(inputs.Count!=f.Inputs.Length||inputs.Select(i=>i.Key).Distinct().Count()!=inputs.Count)throw new InvalidOperationException("Набор исходных величин не соответствует формуле");
        var numbers=new Dictionary<string,decimal[]>();foreach(var spec in f.Inputs){var input=inputs.SingleOrDefault(i=>i.Key==spec.Key)??throw new InvalidOperationException("Нет величины "+spec.Label);if(input.Unit!=spec.Unit)throw new InvalidOperationException("Неверные единицы: "+spec.Label);if(input.Period.Trim().Length==0||input.Source.Trim().Length==0)throw new InvalidOperationException("Для каждой величины укажите период / дату и источник данных");var raw=input.Values.Split(new[]{';','\n'},StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);if(raw.Length>spec.Count||raw.Length<(spec.MinCount>0?spec.MinCount:spec.Count))throw new InvalidOperationException(spec.Label+": нужно "+(spec.MinCount>0?spec.MinCount+"–":"")+spec.Count+" значений через точку с запятой");var values=new List<decimal>();foreach(var item in raw){if(!decimal.TryParse(item.Replace(" ","").Replace("\u00a0","").Replace(',','.'),NumberStyles.AllowDecimalPoint|NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out var number)||number<0||spec.Integer&&number!=decimal.Truncate(number))throw new InvalidOperationException("Недопустимое значение: "+spec.Label);values.Add(number);}if(spec.Positive&&!values.Any(v=>v>0))throw new InvalidOperationException("Знаменатель должен быть больше нуля: "+spec.Label);numbers.Add(spec.Key,values.ToArray());}
        decimal result;try{result=f.Evaluate(numbers);}catch(OverflowException){throw new InvalidOperationException("Слишком большие величины для расчёта");}catch(DivideByZeroException){throw new InvalidOperationException("Знаменатель должен быть больше нуля");}
        var a=SectorCategorization.Pack.Acts.Single(a=>a.Id==f.Act);var trace=new CalculationTrace{FormulaId=id,Version=Version,Act="ПП РФ №"+f.Act,Clause=f.Clause,QuestionCode=f.Code,Expression=f.Expression,Unit=f.Unit,Result=result,SourceSha256=a.TextSha256,Inputs=JsonSerializer.Deserialize<List<CalculationInput>>(JsonSerializer.Serialize(inputs))!};
        var related=f.RelatedAct.Length>0?f.RelatedAct:f.Act=="1487"?"796":"";if(related.Length>0)trace.RelatedSourceSha256=SectorCategorization.Pack.Acts.Single(a=>a.Id==related).TextSha256;
        trace.Trace=trace.Act+" · "+trace.Clause+"\nФормула: "+f.Expression+"\n"+string.Join("\n",f.Inputs.Select(s=>s.Key+" ("+s.Label+") = "+string.Join("; ",numbers[s.Key].Select(n=>n.ToString(CultureInfo.InvariantCulture)))+" "+s.Unit))+"\nРезультат: "+trace.Number+" "+f.Unit+(f.Note.Length>0?"\nУсловия: "+f.Note:"")+"\nВерсия калькулятора: "+Version+"; SHA-256 текста: "+a.TextSha256+(trace.RelatedSourceSha256.Length>0?"; связанный №"+related+": "+trace.RelatedSourceSha256:"");return trace;
    }
    public static void Validate(Question q)
    {
        if(q.Calculation is not {} saved||q.Answer is "Не применимо" or CategorizationRules.Skipped)return;
        var current=Calculate(saved.FormulaId,saved.Inputs);
        if(saved.QuestionCode!=q.Code||saved.Version!=Version||saved.SourceSha256!=current.SourceSha256||saved.RelatedSourceSha256!=current.RelatedSourceSha256||saved.Expression!=current.Expression||saved.Result!=current.Result||!decimal.TryParse(q.Value.Replace(',','.'),NumberStyles.Number,CultureInfo.InvariantCulture,out var actual)||actual!=current.Result)throw new InvalidOperationException(q.Code+": расчёт или его исходные данные изменились. Выполните расчёт повторно либо оформите новое экспертное решение");
    }
}
