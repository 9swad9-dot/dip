"""Collect the application's existing normative snapshots; no network or new legal rules."""
import hashlib
import json
import re
from pathlib import Path
from xml.sax.saxutils import escape
from lxml import html

BASE = Path(__file__).resolve().parent.parent
documents = []
files = {}


def load(path):
    return json.loads((BASE / path).read_text(encoding="utf-8-sig"))


def clean(value):
    return " ".join(value.split())


def extract(path):
    data = (BASE / path).read_bytes()
    try:
        value = data.decode("utf-8-sig")
    except UnicodeDecodeError:
        value = data.decode("cp1251")
    if str(path).endswith(".txt"):
        return value.strip()
    tree = html.fromstring(re.sub(r"<\?xml[^>]*\?>", "", value))
    for node in tree.xpath("//script|//style|//nav|//header|//footer"):
        node.drop_tree()
    selectors = [
        '//*[@id="doc_content"]', '//*[contains(@class,"js-doc-text-content-part")]',
        '//*[contains(@class,"document-page__content")]',
        '//*[contains(@class,"contener_doc")]', '//div[contains(@class,"main-center-block")]',
        '//article', '//body',
    ]
    node = next(tree.xpath(selector)[0] for selector in selectors if tree.xpath(selector))
    # Some publishers keep operative clauses as raw div text, with only annexes
    # inside p/table nodes. Preserve all text, adding readable block boundaries.
    for block in node.iter():
        if block.tag in {"p", "div", "tr", "li", "h1", "h2", "h3", "section"}:
            block.text="\n"+(block.text or "")
            block.tail=(block.tail or "")+"\n"
        elif block.tag in {"br", "td", "th"}:
            block.tail=(block.tail or "")+"\n"
    return "\n".join(clean(line) for line in node.text_content().splitlines() if clean(line) and clean(line)!="|")


def source(key, title, path, url, sha="", original="", retrieved="", nature="Публикация текста"):
    relative = ""
    if path:
        path = str(path).replace("\\", "/")
        actual = hashlib.sha256((BASE / path).read_bytes()).hexdigest()
        if sha and actual != sha.lower():
            raise ValueError("Source hash mismatch: " + path)
        sha = actual
        relative = "normative-originals/" + path.removeprefix("sources/")
        files[path] = relative
    return dict(Key=key, Title=title, Url=url, OriginalUrl=original, RelativePath=relative,
                Sha256=sha, RetrievedAt=retrieved, Nature=nature)


def add(id, number, title, areas, edition, usage, text, sources, scope="Сохранённый текст", **extra):
    document = dict(Id=id, Number=number, Title=title, Areas=areas, Edition=edition, Usage=usage,
                    Text=text, TextScope=scope, Sources=sources, RequirementSourceIds=[], SectorId="")
    document.update(extra)
    documents.append(document)


ref = load("Kii.Desktop/ReferenceData/reference-pack.json")
for namespace, id, number, title, areas, use in [
    ("FZ187", "fz187", "187-ФЗ", "Федеральный закон №187-ФЗ · Безопасность КИИ", ["Общие основы КИИ", "Категорирование"], "Основные понятия, обязанности субъектов и основание категорирования."),
    ("LAW", "pp127", "127", "ПП РФ №127 · Правила и критерии категорирования", ["Категорирование"], "Комиссия, порядок категорирования, показатели, пороги и сроки направления сведений."),
    ("LAW239", "fstec239", "239", "ФСТЭК №239 · Безопасность значимых объектов КИИ", ["Оценка соответствия"], "Базовые наборы мер по категориям КИИ, жизненный цикл и адаптация мер."),
]:
    records = [r for r in ref["Records"] if r["Type"] == "Нормативный документ" and r["Fields"]["namespace"] == namespace]
    keys = {r["Fields"]["sourceId"] for r in records}
    if namespace == "LAW239":
        keys.add("fstec-239")
    snapshots = [s for s in ref["Sources"] if s["Id"] in keys]
    text = "\n\n".join(r["Description"] for r in records)
    if namespace == "LAW239":
        text += "\n\nПРИЛОЖЕНИЕ. СОСТАВ МЕР\n\n" + extract("sources/raw/239-consolidated.html")
    add(id, number, title, areas, snapshots[0]["Edition"], use, text,
        [source("reference:"+s["Id"], s["Id"], "sources/raw/"+s["File"], s["DownloadUrl"], s["Sha256"], s["OriginalUrl"], s["RetrievedAt"]) for s in snapshots],
        RequirementSourceIds=["239"] if namespace == "LAW239" else [])

compliance = load("Kii.Desktop/ReferenceData/compliance-pack.json")
groups = {}
for s in compliance["Sources"]:
    key = "553" if s["Id"].startswith("553-") else "method-2026" if s["Id"] == "method-pdf" else s["Id"]
    groups.setdefault(key, []).append(s)
for key, items in groups.items():
    first = items[0]
    text = "\n\n".join(extract("sources/raw/compliance/"+s["File"]) for s in items if not s["File"].endswith(".pdf"))
    add("compliance-"+key, key.split("-")[0] if key != "method-2026" else "12.04.2026",
        "ФСБ №553 · Установка средств ГосСОПКА и технические условия" if key == "553" else first["Title"],
        ["Оценка соответствия"], first["Edition"], "Применимость норм и проверка требований. Полный состав оснований сохраняется в оценке.", text,
        [source("compliance:"+s["Id"], s["Title"], "sources/raw/compliance/"+s["File"], s["Url"], s["Sha256"], s["OfficialUrl"], nature=s["Nature"]) for s in items],
        RequirementSourceIds=[s["Id"] for s in items])

sector = load("Kii.Desktop/ReferenceData/sector-categorization.json")
sector_sources = load("sources/sector-categorization-sources.json")
for act in sector["Acts"]:
    s = next(s for s in sector_sources["Acts"] if s["Id"] == act["Id"])
    add("sector-"+act["Id"], act["Id"], act["Citation"]+" · "+", ".join(act["Sectors"]),
        ["Отраслевые особенности", "Категорирование"], "Действует с "+act["EffectiveFrom"]+(" до "+act["Expires"] if act["Expires"] else ""),
        "Отраслевые признаки, расчёты и решение комиссии. "+act["Clauses"], act["Text"],
        [source("sector:"+act["Id"], act["Citation"], "sources/raw/"+s["RawFile"], act["SourceUrl"], s["RawSha256"], retrieved=sector["CheckedOn"])], SectorId=act["Id"])

categorization = load("sources/categorization-sources.json")
for s in categorization["Sources"]:
    info = {
        "pp1762": ("1762", "ПП РФ №1762 от 07.11.2025 · Изменения правил категорирования", "07.11.2025", "Категорирование", "Используется в действующем в приложении порядке категорирования по ПП №127."),
        "fz58-current": ("58-ФЗ", "Федеральный закон №58-ФЗ · Изменения закона о КИИ", "26.07.2026 · сохранённая публикация", "Категорирование", "Источник изменений №187-ФЗ; версия процедуры приложения указывается отдельно в карточке категорирования."),
        "calendar2026": ("1466", "ПП РФ №1466 от 24.09.2025 · Перенос выходных в 2026 году", "24.09.2025", "Рабочие сроки", "Расчёт рабочих дней при направлении сведений в 2026 году."),
        "calendar2027": ("1187", "ПП РФ №1187 от 17.09.2026 · Перенос выходных в 2027 году", "17.09.2026", "Рабочие сроки", "Расчёт рабочих дней при направлении сведений в 2027 году."),
    }[s["id"]]
    number, title, edition, area, use = info
    add(s["id"], number, title, [area], edition, use, extract("sources/raw/"+s["file"]),
        [source("categorization:"+s["id"], title, "sources/raw/"+s["file"], s["url"], s["sha256"], retrieved=s["downloadedAt"])])
add("tk112", "112 ТК РФ", "Трудовой кодекс РФ · Статья 112. Нерабочие праздничные дни", ["Рабочие сроки"], "Основание календаря 2026–2027",
    "Федеральные нерабочие праздничные дни для расчёта рабочих сроков. "+categorization["CalendarScope"],
    "Приложение использует статью 112 ТК РФ совместно с постановлениями о переносе выходных дней на соответствующий год.\n\nПолный текст ТК РФ открывается по ссылке на публикацию. Отдельная копия статьи в исходный пакет не включена.",
    [source("calendar:tk112", "Трудовой кодекс Российской Федерации", "", "https://www.consultant.ru/document/cons_doc_LAW_34683/")], scope="Основание расчёта · полный текст по ссылке")

reports = load("sources/report-templates/sources.json")
for s, id, number, title, areas, use, edition in [
    (reports["Sources"][0], "form236", "236", "ФСТЭК №236 · Форма сведений о результатах категорирования", ["Формирование документов"], "Официальная структура формы №236 и её 34 строки.", reports["Form236Edition"]),
    (reports["Sources"][1], "threat-method-2021", "05.02.2021", "ФСТЭК · Методика оценки угроз безопасности информации от 05.02.2021", ["Модель угроз", "Формирование документов"], "Методическая основа модели угроз и структуры документа по приложению 3.", "05.02.2021"),
]:
    add(id, number, title, areas, edition, use, extract("sources/report-templates/"+s["File"]),
        [source("reports:"+id, title, "sources/report-templates/"+s["File"], s["Url"], s["Sha256"], retrieved=s["Retrieved"])])
add("form236-amendment", "247", "ФСТЭК №247 от 11.07.2025 · Изменения формы №236", ["Формирование документов"], "11.07.2025",
    "Публикация изменений, на основании которых приложение использует редакцию формы №236 от 11.07.2025.",
    "В справочнике доступна консолидированная форма №236 в редакции от 11.07.2025. Отдельный текст изменяющего приказа доступен в официальной публикации.",
    [source("reports:amendment", "Официальная публикация изменений формы №236", "", reports["AmendmentOfficialPublication"])], scope="Связь с формой · полный текст по ссылке")

industry = load("Kii.Desktop/ReferenceData/industry360.json")
industry_sources = load("sources/industry360-sources.json")
for index, s in enumerate(industry_sources["Sources"]):
    if index == 0:
        text = industry["Title"]+"\n\n"+"\n\n".join(f'{r["Number"]}. {r["Name"]}\nСфера: {r["Sector"]}\nПодотрасль: {r["Subsector"]}\nТиповые функции: {r["Functions"]}\nВиды деятельности: {r["Activities"]}'+("\nПункт исключён." if not r["IsActive"] else "") for r in industry["Entries"])+"\n\n"+industry["Footnote"]
        sources = [source("industry:360", s["title"], "sources/raw/industry360/"+s["file"], s["publication"], s["sha256"], retrieved=s["downloadedAt"])]
        o = industry_sources["OfficialTextSource"]
        sources.append(source("industry:official-text", "Официальный текст перечня", "sources/raw/"+o["file"], industry["PublicationUrl"], o["sha256"], retrieved=o["downloadedAt"]))
        add("industry360", "360-р", s["title"]+" · Типовые отраслевые объекты КИИ", ["Типовые объекты", "Категорирование"], industry["Edition"], "Подбор типового объекта и основание включения системы в КИИ.", text, sources, scope="Встроенный перечень · оригинал в источниках")
    else:
        add("industry1237", "1237-р", s["title"]+" · Изменения перечня №360-р", ["Типовые объекты"], "27.05.2026",
            "Редакция встроенного перечня №360-р: изменён пункт 98, исключён пункт 99.",
            "Приложение использует перечень №360-р с изменениями распоряжения №1237-р. Для просмотра полного текста откройте сохранённый официальный PDF в источниках.",
            [source("industry:1237", s["title"], "sources/raw/industry360/"+s["file"], s["publication"], s["sha256"], retrieved=s["downloadedAt"])], scope="Применяемые изменения · полный текст в PDF")

offline=load('sources/offline-reading.json')
extra=load('sources/fetch-requests-normative-offline.json')+load('sources/fetch-requests-normative-offline-extra.json')
tk=next(s for s in extra if s['id']=='tk112-full' and s['status']=='downloaded')
tkdoc=next(d for d in documents if d['Id']=='tk112')
tkdoc['Text']=extract('sources/raw/'+tk['file'])
tkdoc['Sources']=[source('calendar:tk112','Статья 112 ТК РФ','sources/raw/'+tk['file'],tk['url'],tk['sha256'],retrieved=tk['downloadedAt'])]
tkdoc['TextScope']='Полный сохранённый текст статьи'
pdf247=next(s for s in extra if s['id']=='247-official' and s['status']=='downloaded')
amendment=next(d for d in documents if d['Id']=='form236-amendment')
amendment['Sources']=[source('reports:amendment','Полный опубликованный приказ №247','sources/raw/'+pdf247['file'],pdf247['url'],pdf247['sha256'],original=reports['AmendmentOfficialPublication'],retrieved=pdf247['downloadedAt'])]
# The old compliance set stored these annexes separately. Include the order too.
for id,filename in [('compliance-378-annex','378.html'),('compliance-553','553.html')]:
    d=next(d for d in documents if d['Id']==id)
    d['Text']=extract('sources/raw/compliance/'+filename)+'\n\n'+d['Text']
    d['Sources'].append(source('compliance:order-'+filename,'Приказ и приложения','sources/raw/compliance/'+filename,d['Sources'][0]['Url']))
for d in documents:
    d['Pages']=offline.get(d['Id'],{}).get('Pages',[])
    d['OriginalOnly']=d['Id'] in ['industry1237','form236-amendment']
    d['FullOffline']=True
    if d['Pages']:
        d['TextScope']='Полный документ · '+str(len(d['Pages']))+' страниц оригинала'
        if d['OriginalOnly']:
            d['Text']=d['Title']+'\nПолный документ доступен ниже в постраничном просмотре без интернета.'
        folder=BASE/'Kii.Desktop/ReferenceData/NormativePages'/d['Id']
        for page in d['Pages']:
            file=folder/Path(page['RelativePath']).name
            files[str(file.relative_to(BASE)).replace('\\','/')]=page['RelativePath']
    else:d['TextScope']='Полный текст · доступен без интернета'

assert len({d["Id"] for d in documents}) == len(documents)
assert all(d["Text"] and d["Sources"] for d in documents)
output = BASE / "Kii.Desktop/ReferenceData/normative-library.json"
output.write_text(json.dumps(dict(Version="2026.12.07.2", Documents=documents), ensure_ascii=False, indent=2)+"\n", encoding="utf-8")
items = ['<Project>', '  <ItemGroup>', '    <EmbeddedResource Include="$(MSBuildThisFileDirectory)Kii.Desktop/ReferenceData/normative-library.json" LogicalName="Kii.ReferenceData.normative-library.json" />']
for path, link in sorted(files.items()):
    items.append(f'    <Content Include="$(MSBuildThisFileDirectory){escape(path)}" Link="{escape(link)}" CopyToOutputDirectory="PreserveNewest" CopyToPublishDirectory="PreserveNewest" />')
items.extend(['  </ItemGroup>', '</Project>'])
(BASE / "NormativeFiles.props").write_text("\n".join(items)+"\n", encoding="utf-8")
print(f"Normative library: {len(documents)} documents, {sum(len(d['Sources']) for d in documents)} sources, {len(files)} offline original files")
