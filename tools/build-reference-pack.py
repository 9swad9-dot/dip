"""Build reproducible reference records from preserved source snapshots, not hand-written examples."""
import hashlib,json,re,zipfile,xml.etree.ElementTree as ET
from datetime import datetime,timedelta,timezone
from pathlib import Path
from lxml import html

BASE=Path(__file__).resolve().parent.parent;RAW=BASE/'sources/raw'
VERSION='2026.12.03.2';records=[];sources=[]
def clean(value): return ' '.join(value.replace('_x000D_','').split())
def ident(namespace,code):return hashlib.sha256((namespace+'|'+code).encode()).hexdigest()[:32]
def source(key,file,url,origin,nature,edition):
 data=(RAW/file).read_bytes();s={'Id':key,'File':file,'DownloadUrl':url,'OriginalUrl':origin,'Nature':nature,'Edition':edition,'RetrievedAt':datetime.fromtimestamp((RAW/file).stat().st_mtime,timezone.utc).isoformat(),'Sha256':hashlib.sha256(data).hexdigest(),'Bytes':len(data)};sources.append(s);return s
def record(namespace,code,name,kind,group,description,s,fields=None,links=None):
 f={'code':code,'sourceId':s['Id'],'source':s['OriginalUrl'],'downloadUrl':s['DownloadUrl'],'edition':s['Edition'],'retrievedAt':s['RetrievedAt'],'sourceSha256':s['Sha256'],'sourceNature':s['Nature'],'packVersion':VERSION,'namespace':namespace}
 f.update(fields or {})
 r={'Id':ident(namespace,code),'Module':'catalogs','Name':name,'Status':'Активен','Type':kind,'Category':group,'Description':description,'Fields':f,'Links':links or []};records.append(r);return r
def doc(file):return html.fromstring((RAW/file).read_bytes())
def textblocks(node):return '\n'.join(clean(p.text_content()) for p in node.xpath('.//p') if clean(p.text_content()))

# The original government-authored annex reproduced by the publisher; all flags are retained.
s239=source('fstec-239','239-consolidated.html','https://sudact.ru/law/prikaz-fstek-rossii-ot-25122017-n-239/trebovaniia-po-obespecheniiu-bezopasnosti-znachimykh/prilozhenie/','https://fstec.ru/dokumenty/vse-dokumenty/prikazy/prikaz-fstek-rossii-ot-25-dekabrya-2017-g-n-239','LegalReproduction','28.08.2024')
domain='';controls=[]
for row in doc('239-consolidated.html').xpath('//table')[1].xpath('./tr|./tbody/tr'):
 cells=[clean(c.text_content()) for c in row.xpath('./td|./th')]
 if len(cells)==1 and re.match(r'^[IVX]+\.',cells[0]):domain=cells[0];continue
 if len(cells)!=5:continue
 code=cells[0].replace('0ДТ.','ОДТ.')
 if not re.fullmatch(r'[А-ЯЁ]+\.\d+',code):continue
 flags=[cat for cat,flag in zip(['III','II','I'],cells[2:]) if flag=='+']
 r=record('FSTEC239',code,cells[1],'Мера защиты',domain,cells[1],s239,{'baselineCategories':','.join(flags),'recommendation':'Разработать мероприятия и представить подтверждение реализации меры '+code+'.','normalization':'В копии обозначение 0ДТ.2; исправлено на ОДТ.2.' if cells[0]!=code else ''})
 controls.append(r)
assert len(controls)==152 and len({r['Category'] for r in controls})==17
assert len({r['Fields']['code'] for r in controls})==152

# Keep the normative lifecycle, adaptation and software requirements alongside the annex.
for index,entry in enumerate(json.loads((BASE/'sources/fetch-requests-239-text.json').read_text(encoding='utf-8'))):
 assert entry['status']=='downloaded',entry
 content=doc(entry['file']).get_element_by_id('law_text_body')
 paragraphs=[clean(p.text_content()) for p in content.xpath('.//p') if clean(p.text_content())]
 assert paragraphs and len(' '.join(paragraphs))>150
 heading=clean(content.xpath('.//h1|.//h2|.//h3')[0].text_content()) if content.xpath('.//h1|.//h2|.//h3') else clean(content.text_content())[:220]
 src=source('fstec-239-text-'+str(index),entry['file'],entry['url'],s239['OriginalUrl'],'LegalReproduction','28.08.2024')
 record('LAW239','239.текст.'+str(index+1),heading,'Нормативный документ','Приказ ФСТЭК №239','\n'.join(paragraphs),src)

s127=source('pp-127','127-table.html','https://meganorm.ru/mega_doc/dop_fire_update_01122025/0/kodeks_rossiyskoy_federatsii_ob_administrativnykh/9/postanovlenie_pravitelstva_rf_ot_08_02_2018_N_127_red_ot_07.html','https://publication.pravo.gov.ru/document/0001201802130006','LegalReproduction','07.11.2025')
table=doc('127-table.html').xpath('//table')[-1];group='';parent='';number='';questions=[]
for row in table.xpath('.//tr'):
 cells=[clean(c.text_content()) for c in row.xpath('./td|./th')]
 if len(cells)==1 and re.match(r'^[IVX]+\.',cells[0]):group=cells[0];continue
 if len(cells)!=5:continue
 if cells[0]:number=cells[0].rstrip('.')
 if not any(cells[2:]):parent=cells[1];continue
 sub=re.match(r'^([а-я])\)',cells[1]);suffix='.'+sub.group(1) if sub else ''
 code='127.'+number+suffix
 name=(parent+' '+cells[1]) if sub else cells[1]
 fields={'criterionIII':cells[2],'criterionII':cells[3],'criterionI':cells[4],'paragraph':number+(' '+sub.group(1)+')' if sub else ''),'parentIndicator':parent if sub else ''}
 for key,cell in [('rangeIII',cells[2]),('rangeII',cells[3]),('rangeI',cells[4])]:
  parts=[p.strip() for p in cell.split(', но ')]
  ranges=[]
  for part in parts:
   m=re.fullmatch(r'(более или равно|менее или равно|более|менее)\s+(\d+(?:,\d+)?)',part)
   if not m:ranges=[];break
   ranges.append({'Operator':{'более или равно':'>=','менее или равно':'<=','более':'>','менее':'<'}[m.group(1)],'Value':m.group(2).replace(',','.')})
  if ranges:fields[key]=json.dumps(ranges,ensure_ascii=False)
 fields['numeric']='yes' if all('range'+rank in fields for rank in ['III','II','I']) else 'no'
 questions.append(record('PP127',code,name,'Показатель',group,name,s127,fields))
assert len(questions)==30, len(questions)
assert {'127.10(6)','127.10(7)','127.13(1)','127.3.в','127.3.г'} <= {q['Fields']['code'] for q in questions}
assert len({r['Category'] for r in questions})==5
plain='\n'.join(clean(n.text_content()) for n in doc('127-table.html').xpath('//div[@class="contener_doc"]/div[starts-with(@class,"s")]|//div[@class="contener_doc"]/table') if clean(n.text_content()))
assert len(plain)>25000, 'Missing PP127 full text'
notes=[]
for p in doc('127-table.html').xpath('//div[starts-with(@class,"s")]'):
 txt=clean(p.text_content())
 if re.match(r'^<\d+>',txt):notes.append(txt)
assert len(notes)==7, 'Missing PP127 footnotes'
for q in questions:q['Fields']['notes']='\n'.join(notes)
record('LAW','PP127','ПП РФ от 08.02.2018 №127','Нормативный документ','Категорирование',plain,s127)

# Direct official XLSX export. Legacy UBI.001 and the newer BDU2 UBI.1 are separate namespaces.
sbdu=source('bdu-official-ubi','thrlist.xlsx','https://bdu.fstec.ru/files/documents/thrlist.xlsx','https://bdu.fstec.ru/threat','OfficialExport','Выгрузка на 03.12.2026')
ns={'m':'http://schemas.openxmlformats.org/spreadsheetml/2006/main'}
with zipfile.ZipFile(RAW/'thrlist.xlsx') as z:
 shared=[''.join(t.itertext()) for t in ET.fromstring(z.read('xl/sharedStrings.xml')).findall('m:si',ns)]
 rows=ET.fromstring(z.read('xl/worksheets/sheet1.xml')).findall('.//m:row',ns)
 official=[]
 for row in rows[2:]:
  cells={re.sub(r'\d','',c.get('r')):(shared[int(c.find('m:v',ns).text)] if c.get('t')=='s' else c.find('m:v',ns).text if c.find('m:v',ns) is not None else '') for c in row.findall('m:c',ns)}
  if not cells.get('A','').isdigit():continue
  code='УБИ.'+cells['A'].zfill(3)
  date=lambda k:(datetime(1899,12,30)+timedelta(days=float(cells[k]))).date().isoformat() if cells.get(k) else ''
  official.append(record('BDU2015',code,clean(cells['B']),'Угроза УБИ','БДУ · перечень УБИ',clean(cells.get('C','')),sbdu,{'adversary':clean(cells.get('D','')),'objectText':clean(cells.get('E','')),'confidentiality':cells.get('F',''),'integrity':cells.get('G',''),'availability':cells.get('H',''),'included':date('I'),'changed':date('J'),'publicationStatus':clean(cells.get('K','')),'remarks':clean(cells.get('L','')),'cardUrl':'https://bdu.fstec.ru/threat/'+code.lower()}))
 assert len(official)==248 and official[-1]['Fields']['code']=='УБИ.248'

# Full 187-FZ articles retain publisher location and primary act reference, not a synthesized checklist.
law_manifest=json.loads((BASE/'sources/fetch-requests-law.json').read_text(encoding='utf-8'))
for entry in law_manifest:
 if entry['status']!='downloaded':raise ValueError(entry)
 t=doc(entry['file']);content=t.xpath('//div[contains(@class,"document-page__content")]')[0]
 paragraphs=[clean(p.text_content()) for p in content.xpath('.//p') if clean(p.text_content())]
 heading=next((x for x in paragraphs if x.startswith('Статья ')), '')
 if not heading:heading=clean(content.text_content()).split('\n')[0]
 num=re.search(r'article-(\d+)',entry['file']).group(1)
 src=source('fz187-art-'+num,entry['file'],entry['url'],'https://publication.pravo.gov.ru/document/0001201707260023','LegalReproduction','07.04.2025')
 record('FZ187','187.ст.'+num,heading[:2000],'Нормативный документ','187-ФЗ','\n'.join(paragraphs),src)

# All BDU2 data now comes directly from FSTEC exports and public API cards.
from official_bdu import append_official
official_diagnostics=append_official(source,record,ident)
unresolved=[]
assert len(records)==len({r['Id'] for r in records}), 'Duplicate namespace/code'
pack={'Version':VERSION,'BuiltAt':datetime.now(timezone.utc).isoformat(),'Sources':sources,'Records':records,'OriginVerification':'BDU2015 and BDU2 obtained directly from bdu.fstec.ru; BDU2 exports and public API cards, with directed relations and source diagnostics preserved.'}
out=BASE/'Kii.Desktop/ReferenceData';out.mkdir(exist_ok=True)
data=json.dumps(pack,ensure_ascii=False,indent=2).encode('utf-8');(out/'reference-pack.json').write_bytes(data)
stats={}
for r in records:stats[r['Type']]=stats.get(r['Type'],0)+1
(BASE/'sources/catalog-report.json').write_text(json.dumps({'Version':VERSION,'Sha256':hashlib.sha256(data).hexdigest(),'Counts':stats,'Sources':len(sources),'UnresolvedLinks':unresolved,'OfficialBDU':official_diagnostics},ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps(stats,ensure_ascii=True));print('Sources',len(sources),'Pack bytes',len(data))
