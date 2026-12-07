"""Build the offline 360-r catalog from the official pravo.gov.ru HTML table."""
import hashlib
import json
import re
import sys
from collections import Counter
from pathlib import Path
from lxml import html

BASE = Path(__file__).resolve().parent.parent
RAW = BASE / 'sources/raw/industry360'
OFFICIAL = 'http://pravo.gov.ru/proxy/ips/?doc_itself=&nd=609386261&page=1&rdk=1'
PUBLICATION = 'https://publication.pravo.gov.ru/document/0001202602260020'
AMENDMENT = 'https://publication.pravo.gov.ru/document/0001202605290092'


def clean(value):
    return re.sub(r'\s+', ' ', value.replace('\xa0', ' ').replace('\u00ad', '')).strip()


def cell_text(cell):
    # The official page uses BR for visual wrapping and P for semantic list items.
    def walk(node):
        parts = [node.text or '']
        for child in node:
            if child.tag == 'br':
                parts.append(' ')
            elif child.tag == 'sup' or child.get('class') == 'W9':
                parts.append(''.join(child.itertext()).translate(str.maketrans('0123456789', '⁰¹²³⁴⁵⁶⁷⁸⁹')))
            else:
                if child.tag in ('p', 'div', 'li'):
                    parts.append('\n')
                parts.append(walk(child))
            parts.append(child.tail or '')
        return ''.join(parts)
    return '\n'.join(filter(None, (clean(line) for line in walk(cell).split('\n'))))


def parse_table(table, mirror=False):
    entries = []
    pending = {}
    sector = subsector = ''
    sector_number = 0
    shared_activity = None
    for row in table.xpath('./tr|./tbody/tr'):
        cells = row.xpath('./td|./th')
        grid = {col: value for col, (value, left) in pending.items()}
        following = {col: (value, left - 1) for col, (value, left) in pending.items() if left > 1}
        col = 0
        for cell in cells:
            while col in grid:
                col += 1
            width, height = int(cell.get('colspan', '1')), int(cell.get('rowspan', '1'))
            value = cell_text(cell)
            for offset in range(width):
                assert col + offset not in grid, 'Overlapping table cells'
                grid[col + offset] = value
                if height > 1:
                    following[col + offset] = (value, height - 1)
            col += width
        pending = following
        lead = clean(grid.get(0, ''))
        if re.match(r'^[IVX]+\.\s*(Сфера|Область|Банковская)', lead):
            sector = lead
            sector_number += 1
            subsector = ''
            continue
        if len(cells) == 1 and re.match(r'^\d+\.\s*', lead):
            subsector = lead
            continue
        if not re.fullmatch(r'\d+\.', lead):
            continue
        number = int(lead[:-1])
        assert sector and set(grid) == {0, 1, 2, 3}, (number, sorted(grid))
        active = number != 99
        if mirror and active:
            if grid[3]:
                span = re.search(r'пунктах\s+(\d+)\s*-\s*(\d+)', clean(grid[3]))
                shared_activity = (int(span[1]), int(span[2]), grid[3]) if span else None
            else:
                assert shared_activity and shared_activity[0] <= number <= shared_activity[1], number
                grid[3] = shared_activity[2]
        if not active:
            assert 'исключ' in grid[1].lower()
        else:
            assert all(grid.get(col, '').strip() for col in (1, 2, 3)), number
        entry = dict(Number=number, Sector=sector, SectorOrder=sector_number, Subsector=subsector,
                     Name=clean(grid[1]) if active else 'Пункт 99 исключён распоряжением №1237-р от 27.05.2026',
                     Functions=grid[2] if active else '', Activities=grid[3] if active else '',
                     IsActive=active, Edition='27.05.2026')
        entry['ContentSha256'] = hashlib.sha256(json.dumps(entry, ensure_ascii=False, sort_keys=True).encode()).hexdigest()
        entries.append(entry)
    assert [entry['Number'] for entry in entries] == list(range(1, 398))
    assert sector_number == 14
    assert not pending
    return entries


def comparable(value):
    value = re.sub(r'(?<=\d)([⁰¹²³⁴⁵⁶⁷⁸⁹]+)', lambda m: '.'+m[1].translate(str.maketrans('⁰¹²³⁴⁵⁶⁷⁸⁹', '0123456789')), value)
    return re.sub(r'\s+', '', value).replace('ё', 'е').replace('«', '"').replace('»', '"').replace('–', '-').replace('—', '-').replace('№', 'N')


def main():
    sys.stdout.reconfigure(encoding='utf-8')
    official = RAW / 'pravo-body-1.html'
    document = html.fromstring(official.read_bytes().decode('cp1251'))
    entries = parse_table(document.xpath('//table')[0])
    mirror = html.fromstring((RAW / 'sudact.html').read_text(encoding='utf-8'))
    for advertising in mirror.xpath('//div[@class="adv_inside_text"]|//script|//style'):
        advertising.drop_tree()
    mirrors = parse_table(mirror.xpath('//table')[1], mirror=True)
    differences = []
    for entry, other in zip(entries, mirrors):
        if not entry['IsActive']:
            continue
        for key in ('Name', 'Functions', 'Activities', 'Sector', 'Subsector'):
            if comparable(entry[key]) != comparable(other[key]):
                differences.append(dict(Number=entry['Number'], Field=key, Official=entry[key], Mirror=other[key]))
    # These are source orthography differences, not content substitutions. Keep official letters.
    assert {(d['Number'], d['Field']) for d in differences} == {(206, 'Name'), (373, 'Name')}
    assert comparable(differences[0]['Official']).replace('ВРМ', 'BPM') == comparable(differences[0]['Mirror'])
    assert comparable(differences[1]['Official']).replace('IоТ', 'IoT') == comparable(differences[1]['Mirror'])
    for difference in differences:
        difference['Disposition'] = 'Official source spelling retained; Latin/Cyrillic abbreviation differs in the mirror'
    (BASE / 'sources/industry360-comparison.json').write_text(json.dumps(differences, ensure_ascii=False, indent=2), encoding='utf-8')
    downloads = json.loads((BASE / 'sources/fetch-requests-industry360-body.json').read_text(encoding='utf-8'))
    source = downloads[0]
    assert hashlib.sha256(official.read_bytes()).hexdigest() == source['sha256']
    footnote = '* Виды деятельности субъекта критической информационной инфраструктуры, для обеспечения которых используется типовой объект критической информационной инфраструктуры, определяемые в соответствии с федеральными законами, актами Правительства Российской Федерации, Общероссийским классификатором видов экономической деятельности ОК 029-2014 (КДЕС Ред. 2), для банковской сферы и иных сфер финансового рынка - в том числе актами Банка России.'
    body = clean(document.text_content())
    assert comparable(footnote) in comparable(body)
    pack = dict(Version='2026.05.27.1', Edition='27.05.2026', CheckedOn='2026-12-04',
                Title='Перечень типовых отраслевых объектов критической информационной инфраструктуры Российской Федерации',
                OfficialTextUrl=OFFICIAL, PublicationUrl=PUBLICATION, AmendmentUrl=AMENDMENT,
                OfficialTextSha256=source['sha256'], RetrievedAt=source['downloadedAt'],
                Footnote=footnote, Entries=entries)
    output = BASE / 'Kii.Desktop/ReferenceData/industry360.json'
    output.write_text(json.dumps(pack, ensure_ascii=False, indent=2), encoding='utf-8')
    report = dict(Version=pack['Version'], Edition=pack['Edition'], CheckedOn=pack['CheckedOn'],
                  NumberedItems=len(entries), ActiveItems=sum(e['IsActive'] for e in entries), ExcludedItems=[99],
                  SectorCount=14, SharedActivityCellsExpanded=True, ComparedActiveFields=396*5,
                  ReviewedOrthographyDifferences=len(differences), UnresolvedDifferences=0, Sectors=dict(Counter(e['Sector'] for e in entries if e['IsActive'])),
                  OfficialSource=OFFICIAL, OfficialSourceSha256=source['sha256'], CatalogSha256=hashlib.sha256(output.read_bytes()).hexdigest())
    (BASE / 'sources/industry360-catalog-check.json').write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding='utf-8')
    print(json.dumps({key: value for key, value in report.items() if key != 'Sectors'}, ensure_ascii=False))


if __name__ == '__main__':
    main()
