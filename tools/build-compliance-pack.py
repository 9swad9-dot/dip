"""Reproducible, offline normative checklist. No runtime network or generated legal text."""
import hashlib, json, re
from pathlib import Path
from lxml import html

BASE=Path(__file__).resolve().parent.parent
RAW=BASE/'sources/raw/compliance'
sources=[]; requirements=[]
def clean(t):return ' '.join(t.split())
def doc(key):return html.fromstring((RAW/(key+'.html')).read_bytes())
manifest={x['id']:x for file in BASE.glob('sources/requests-compliance*.json') for x in json.loads(file.read_text(encoding='utf-8'))}
def source(key,title,edition,official='',file=None):
 p=RAW/(file or key+'.html');data=p.read_bytes()
 s=dict(Id=key,Title=title,Edition=edition,File=p.name,Url=manifest[key]['url'] if key in manifest else official,OfficialUrl=official,Nature='OfficialExport' if key=='method-pdf' else 'LegalReproduction',Sha256=hashlib.sha256(data).hexdigest(),Bytes=len(data))
 sources.append(s);return s
def add(s,code,title,text,domain='',levels=None,canonical=''):
 r=dict(Id=s['Id']+':'+code,SourceId=s['Id'],Code=code,Name=title,Text=text,Domain=domain or s['Title'],Levels=levels or [],Canonical=canonical)
 requirements.append(r);return r
def paragraphs(key,s,start='1.',end=None):
 tree=doc(key)
 nodes=tree.xpath('//section[contains(@class,"content")]/div')[0].xpath('.//p[@class="s_1" and not(ancestor::table)]')
 started=False;current=None;seen=set()
 for node in nodes:
  # Superscripts are footnote links, not paragraph numbers. Keep their references as text.
  t=clean(node.text_content())
  if not t:continue
  if not started:
   if t.startswith(start) and not 'Утвердить прилагаем' in t:started=True
   else:continue
  m=re.match(r'^(\d+(?:\.\d+)?)\.\s+(.+)',t)
  if m:
   if m[1] in seen or (end and int(m[1].split('.')[0])>end):break
   seen.add(m[1]);current=add(s,'п.'+m[1],t[:180],t)
  elif current:
   if t.startswith(('Приложение','________________','----------------','* ')) or t in ['УТВЕРЖДЕНЫ','Утверждены']:break
   current['Text']+='\n'+t
 return seen

s21=source('21','ФСТЭК №21 · ИСПДн','14.05.2020','https://minjust.consultant.ru/documents/6146')
domain=''
for row in doc('21').xpath('//table')[1].xpath('.//tr'):
 cells=[clean(c.text_content()) for c in row.xpath('./td|./th')]
 if len(cells)==1:domain=cells[0];continue
 if len(cells)!=6 or not re.fullmatch(r'[А-ЯЁЗ0-9]+\.\d+',cells[0]):continue
 add(s21,cells[0],cells[1],cells[1],domain,[str(n) for n,v in zip([4,3,2,1],cells[2:]) if v=='+'])
assert len([r for r in requirements if r['SourceId']=='21'])==109
paragraphs('21',s21,end=16)

s31=source('31-current','ФСТЭК №31 от 14.03.2014 · АСУ ТП','15.03.2021','https://www.consultant.ru/document/cons_doc_LAW_165503/')
domain=''
for row in doc('31-current').xpath('//table')[1].xpath('.//tr'):
 cells=[clean(c.text_content()) for c in row.xpath('./td|./th')]
 if len(cells)==1:domain=cells[0];continue
 if len(cells)!=5 or not re.fullmatch(r'[А-ЯЁ0-9]+\.\d+',cells[0]):continue
 add(s31,cells[0],cells[1],cells[1],domain,[str(n) for n,v in zip([3,2,1],cells[2:]) if v=='+'])
# Normative lifecycle clauses from the same current text, separately from the annex.
nodes=doc('31-current').xpath('//div[contains(@class,"main-center-block")]/p')
current=None;started=False
for node in nodes:
 t=clean(node.text_content())
 if t.startswith('1. В настоящем'):started=True
 if not started:continue
 if t.startswith('Приложение'):break
 m=re.match(r'^(\d+(?:\.\d+)?)\.\s+',t)
 if m:current=add(s31,'п.'+m[1],t[:180],t)
 elif current and t and not t.startswith(('(в ред.','--------------------------------','<')):current['Text']+='\n'+t

for key,title,edition,url,end in [
 ('235','ФСТЭК №235 · система безопасности КИИ','20.04.2023 · изменения №220 с 01.03.2027 не включены','',37),
 ('1119','ПП РФ №1119 · уровни защищённости ПДн','01.11.2012','https://rg.ru/documents/2012/11/07/persdannye-dok.html',17),
 ('378-annex','ФСБ №378 · СКЗИ в ИСПДн','10.07.2014','https://minjust.consultant.ru/documents/11180',None),
 ('77','ФСТЭК №77 · аттестация','27.02.2026 · действует с 01.09.2026','https://publication.pravo.gov.ru/documents?date=25.06.2026',43),
 ('321','ФСБ №321 · СКЗИ в государственных ИС','22.08.2026 · действует с 11.09.2026','https://base.garant.ru/414837703/',None),
 ('297','ФСБ №297 · ГосСОПКА для государственных ИС','06.08.2026 · действует с 01.09.2026','https://publication.pravo.gov.ru/document/0001202608210010',10),
 ('548','ФСБ №548 · непрерывное взаимодействие с ГосСОПКА','25.12.2025','https://base.garant.ru/413395826/',None),
 ('553-1','ФСБ №553 · порядок установки средств ГосСОПКА','26.12.2025','https://publication.pravo.gov.ru/document/0001202512300059',None),
 ('553-2','ФСБ №553 · технические условия','26.12.2025','https://publication.pravo.gov.ru/document/0001202512300059',None),
]:
 s=source(key,title,edition,url);paragraphs(key,s,end=end)

# The first consolidated publisher truncates paragraph 58 and displays the FUTURE
# paragraph 32. Use the complete legal text (73 clauses + classification annex),
# whose p.32 retains the current operator maturity assessment until 01.03.2027.
s117=source('117','ФСТЭК №117 · ГИС и государственные ИС','08.05.2026 · п.32 в редакции, действующей до 01.03.2027','https://publication.pravo.gov.ru/document/0001202506170011',file='117-full.html')
s117['Url']=manifest['117-full']['url']
current=None;started=False;annex=False;annex_parts=[]
for node in doc('117-full').xpath('//div[contains(@class,"main-center-block")]/*'):
 if not isinstance(node.tag,str):continue
 t=clean(node.text_content())
 if t.startswith('1. Требования о защите'):started=True
 if not started:continue
 if t=='Приложение':annex=True;continue
 if annex:
  if node.tag=='p':annex_parts.append(t)
  elif node.tag=='table':annex_parts.append('\n'.join(' | '.join(clean(c.text_content()) for c in r.xpath('./td|./th')) for r in node.xpath('.//tr')))
  continue
 if node.tag!='p':continue
 m=re.match(r'^(\d+)\.\s+',t)
 if m:current=add(s117,'п.'+m[1],t[:180],t)
 elif current and t and not t.startswith(('--------------------------------','<','(в ред.')):current['Text']+='\n'+t
add(s117,'приложение','Определение и документирование класса защищённости ИС','\n'.join(annex_parts),'Классификация')
assert len([r for r in requirements if r['SourceId']=='117'])==74

s=source('547','ФСБ №547 · информирование и реагирование','25.12.2025','https://minjust.consultant.ru/special/documents/document/57932')
started=False;current=None
for node in doc('547').xpath('//div[contains(@class,"main-center-block")]/p'):
 t=clean(node.text_content())
 if t.startswith('1.') and 'Утвердить' not in t:started=True
 if not started:continue
 if t.startswith(('Приложение','Судебная практика')):break
 m=re.match(r'^(\d+)\.\s+',t)
 if m:current=add(s,'п.'+m[1],t[:180],t)
 elif current and t and not t.startswith(('--------------------------------','<')):current['Text']+='\n'+t

# 2026 method: all measure texts, class flags AND strengthening indices, from preserved
# HTML reproduction, checked against the directly downloaded FSTEC PDF.
sm=source('method-2026','ФСТЭК · методический документ 12.04.2026','12.04.2026','https://fstec.ru/dokumenty/vse-dokumenty/spetsialnye-normativnye-dokumenty/metodicheskij-dokument-ot-12-aprelya-2026-g')
source('method-pdf','Официальный методический документ ФСТЭК','12.04.2026', 'https://fstec.ru/files/1485/---12--2026-/3020/---12--2026-.pdf',file='method-official.pdf')
current=None;domain=''
process=None
for node in doc('method-2026').xpath('//div[contains(@class,"main-center-block")]/*'):
 if not isinstance(node.tag,str):continue
 t=clean(node.text_content())
 if node.tag=='p':
  process_heading=re.match(r'^(3\.\d+)\.\s+(.+)',t)
  if process_heading:process=add(sm,process_heading[1],t,t,'Организация и процессы защиты информации')
  elif re.match(r'^IV\.|^4\.',t):process=None
  elif process is not None and t:process['Text']+='\n'+t
  if re.match(r'^4\.\d+\. ',t):domain=t
  m=re.match(r'^([А-ЯЁ]+\.\d+)\.?\s+(.+)',t)
  if m:
   current=add(sm,m[1],m[2],t,domain);current['Strengthening']={};continue
  if current and t:
   if t.startswith(('Приложение','V.','5.1.')):current=None;continue
   current['Text']+='\n'+t
 elif node.tag=='table' and current:
  for row in node.xpath('./tr|./tbody/tr'):
   cells=[clean(c.text_content()) for c in row.xpath('./td|./th')]
   if len(cells)==4 and cells[0]==current['Code']:current['Levels']=[str(n) for n,v in zip([3,2,1],cells[1:]) if v=='+']
   if len(cells)==4 and cells[0]=='Усиление '+current['Code']:current['Strengthening']={str(n):v for n,v in zip([3,2,1],cells[1:]) if v}
  current['Text']+='\n'+'\n'.join(' | '.join(clean(c.text_content()) for c in r.xpath('./td|./th')) for r in node.xpath('./tr|./tbody/tr'))

# Unified verification groups are operational overlap, NOT a declaration of legal
# equivalence. Every source wording remains mandatory in the group's checklist.
# In particular codes ИАФ.5/6 and УПД.3 mean different things in 21 and 239.
for r in requirements:
 if r['SourceId']=='method-2026' and not r['Code'].startswith('3.'):
  heading=r['Text'].split('\nЦель:',1)[0]
  r['Name']=re.sub(r'^'+re.escape(r['Code'])+r'\.?\s+','',clean(heading))
pdmap={
 'ИАФ.1':'ИАФ.1','ИАФ.2':'ИАФ.2','ИАФ.3':'ИАФ.3','ИАФ.4':'ИАФ.4','ИАФ.6':'ИАФ.5',
 **{'УПД.'+str(i):'УПД.'+str(i) for i in [1,2,4,5,6,7,8,9,10,11,12,13]},
 'УПД.3':'ЗИС.6','УПД.14':'ЗИС.32',
 'ОПС.1':'ОПС.1','ОПС.2':'ОПС.2','ОПС.3':'УКФ.3','ОПС.4':'ОПС.3',
 'РСБ.3':'АУД.4','РСБ.7':'АУД.6',
 'ЗИС.1':'ЗИС.1','ЗИС.2':'ЗИС.11','ЗИС.3':'ЗИС.19','ЗИС.6':'ЗИС.22','ЗИС.7':'ЗИС.23','ЗИС.8':'ЗИС.24','ЗИС.9':'ЗИС.25',
 'ЗИС.10':'ЗИС.26','ЗИС.11':'ЗИС.27','ЗИС.12':'ЗИС.28','ЗИС.13':'ЗИС.29',
 'ЗИС.14':'ЗИС.30','ЗИС.15':'ЗИС.13','ЗИС.16':'ЗИС.31','ЗИС.17':'ЗИС.4',
 'ЗИС.18':'ЗИС.14','ЗИС.19':'ЗИС.12','ЗИС.20':'ЗИС.32',
 'ИНЦ.2':'ИНЦ.1','ИНЦ.3':'ИНЦ.2','ИНЦ.4':'ИНЦ.3','ИНЦ.5':'ИНЦ.4','ИНЦ.6':'ИНЦ.5',
 'УКФ.2':'УКФ.2',
}
old=json.loads((BASE/'Kii.Desktop/ReferenceData/reference-pack.json').read_text(encoding='utf-8'))
base=[r for r in old['Records'] if r['Type']=='Мера защиты']
def norm(t):return re.sub(r'[\W_]+','',t.casefold().replace('информационной (автоматизированной) системы','информационной системы'))
byname={norm(r['Name']):r['Fields']['code'] for r in base}
modernmap={
 'ИАФ.1':'ИАФ.1','ИАФ.3':'ИАФ.1','ИАФ.2':'ИАФ.2','ИАФ.4':'ИАФ.2',
 'УПД.1':'УПД.2','УПД.2':'УПД.2','УПД.3':'УПД.1','УПД.4':'УПД.6',
 'УПД.5':'УПД.7','УПД.6':'УПД.8','УПД.7':'УПД.9','УПД.8':'УПД.10','УПД.9':'УПД.11',
 'РСБ.1':'АУД.4','РСБ.2':'АУД.7','РСБ.3':'АУД.3','РСБ.4':'АУД.6','РСБ.5':'АУД.8',
 'МСЭ.1':'ЗИС.4','МСЭ.2':'ЗИС.5','МСЭ.3':'ЗИС.6','МСЭ.4':'ЗИС.8','МСЭ.5':'ЗИС.36',
 'ЗКС.1':'ЗИС.19','ЗКС.2':'ЗИС.22',
 **{'ЗОО.'+str(i):'ЗИС.34' for i in range(1,7)},
}
for r in requirements:
 if r['SourceId']=='21' and r['Code'] in pdmap:r['Canonical']='239:'+pdmap[r['Code']]
 elif r['SourceId']=='method-2026' and r['Code'] in modernmap:r['Canonical']='239:'+modernmap[r['Code']]
 elif norm(r['Name']) in byname:r['Canonical']='239:'+byname[norm(r['Name'])]
 else:r['Canonical']=r['Id']

assert len({r['Id'] for r in requirements})==len(requirements)
counts={s['Id']:sum(r['SourceId']==s['Id'] for r in requirements) for s in sources}
assert sum(r['SourceId']=='method-2026' and re.match(r'^[А-ЯЁ]+\.',r['Code']) is not None for r in requirements)==96 and counts['31-current']>140 and counts['117']>50 and counts['378-annex']>20 and counts['547']>5,counts
pack=dict(Version='2026.12.03.1',AsOf='2026-12-03',Sources=sources,Requirements=requirements,
 GroupingRule='Одна проверка общей операции; выполнение подтверждается по ВСЕМ связанным формулировкам. Тексты и дополнительные условия источников не исключаются. Совпадение кодов не является основанием объединения.')
(BASE/'Kii.Desktop/ReferenceData/compliance-pack.json').write_text(json.dumps(pack,ensure_ascii=False,indent=2),encoding='utf-8')
(BASE/'sources/compliance-pack-report.json').write_text(json.dumps(dict(Version=pack['Version'],Counts=counts,Requirements=len(requirements),Mapped=sum(r['Canonical']!=r['Id'] for r in requirements)),ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps(counts,ensure_ascii=False));print('Requirements:',len(requirements))
