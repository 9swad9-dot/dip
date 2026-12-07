"""Build the offline sector passport from the retrieved legislative texts, not drafts."""
import json, hashlib, re
from pathlib import Path
from html.parser import HTMLParser

ROOT=Path(__file__).resolve().parent.parent
specs=[
 ('4','16.01.2026','2026-01-24',['Атомная энергетика'],'пп.4–10; расчёт пп.11–23','Техническая и проектная документация; сервисные договоры; эксплуатация и ремонт; сценарии атак; результаты опроса персонала об инцидентах (п.7).','Представители Росатома могут включаться по решению руководителя и по согласованию (п.4).','', ''),
 ('92','06.02.2026','2026-02-15',['Банковская сфера','Финансовый рынок'],'пп.11–34; расчёт пп.36–54','Функции каждой ИС; статистика операций и клиентов; длительность простоя; бухгалтерские, налоговые и бюджетные исходные данные для применимого показателя.','Утвердить положение о комиссии, включая работы п.14 ПП №127 (п.7).','Минфин России либо Банк России для субъектов, перечисленных в п.35; ежегодные сведения не позднее 10-го рабочего дня года (п.6); после подтверждения пересмотра ФСТЭК — в течение 10 рабочих дней (п.5).',''),
 ('246','07.03.2026','2026-03-15',['Наука'],'пп.2, 9–13, 16; расчёт пп.14–21','НИОКР и результаты не ниже 7-го уровня готовности (п.11); вредные вещества, международные договоры, ГОЗ; наихудший сценарий без предположения о действии защитных мер, бумажного или аналогового резерва (п.10).','Постоянно действующая комиссия по ПП №127.','Объект вне типового перечня: расчёт подходящего показателя и предложение о дополнении перечня во ФСТЭК (п.8).','sciencePublic'),
 ('303','23.03.2026','2026-04-01',['Государственная регистрация прав на недвижимость'],'пп.3–7; расчёт пп.10–14','ФГИС ЕГРН и её программно-технические средства; время восстановления и срок оказания услуги; невыполнение полномочия; поступления от государственных услуг.','Постоянно действующая комиссия по ПП №127.','','registryOwner'),
 ('356','31.03.2026','2026-04-09',['Ракетно-космическая промышленность'],'п.9; расчёт пп.11–15','Опасные факторы, безопасные зоны; доходы, расходы и простой; экологические и ГОЗ-последствия. Показатели 13 и 13.1 — по особенностям ОПК (п.15).','Постоянно действующая комиссия по ПП №127.','После присвоения категории: копии протоколов и актов в Роскосмос (п.8).',''),
 ('402','13.04.2026','2026-09-01',['Связь'],'пп.4–12; расчёт пп.13–19','Договоры связи, техническая документация, топология, резервирование, абоненты (включая юридических лиц), договоры с государственными заказчиками; данные п.10 и сценарии атак на типовые объекты по п.11.','Для подведомственных Минцифры / Роскомнадзору субъектов и операторов универсального обслуживания — согласованные представители по п.5.','Другие показатели рассматриваются при зависимости по п.14² ПП №127 (п.9).',''),
 ('796','27.06.2026','2026-07-07',['Оборонная промышленность'],'пп.7–10; расчёт пп.11–40','ГОЗ, контракты с военной приёмкой, ОПО с декларацией; наихудший сценарий; расчёты экономики, экологии и обороны. Зависимость от другого объекта: наиболее высокая категория по п.8.','Постоянно действующая комиссия по ПП №127.','После присвоения категории: копии протоколов и актов в организацию, определённую Минпромторгом (п.6).',''),
 ('1487','12.11.2026','2026-11-20',['Химическая промышленность','Металлургическая промышленность','Горнодобывающая промышленность'],'пп.6–11; расчёт пп.12–22','Признаки пп.10–11: декларации ОПО, опасные вещества и их количества, оборудование; для добычи руд / камней — грузоподъёмные механизмы и взрывчатые вещества. Осмотр, опрос, безопасные зоны и моделирование (пп.12–13).','Постоянно действующая комиссия по ПП №127.','Копии протоколов (при наличии) и актов в организацию, определённую Минпромторгом (п.4). Пересмотр прежних решений до 20.03.2027, при изменениях разделов III–IV — в течение 4 месяцев (п.8).',''),
]
class LawParser(HTMLParser):
 def __init__(self):super().__init__();self.depth=0;self.blocks=[];self.buffer=[];self.images=0
 def flush(self):
  text=''.join(self.buffer).strip();self.buffer=[]
  if text:self.blocks.append({'Text':text})
 def handle_starttag(self,tag,attrs):
  a=dict(attrs)
  if tag=='div':
   if self.depth:self.depth+=1
   elif 'law-doc__body' in a.get('class',''):self.depth=1
  if not self.depth:return
  if tag in ['p','h1','h2','h3','li','br']:self.flush()
  if tag=='img' and a.get('src','').startswith('data:image/png;base64,'):
   self.flush();self.images+=1;self.blocks.append({'Text':f'[Формула / обозначение №{self.images}]','ImageBase64':a['src'].split(',',1)[1]})
 def handle_endtag(self,tag):
  if self.depth and tag in ['p','div','li','h1','h2','h3']:self.flush()
  if tag=='div' and self.depth:self.depth-=1
 def handle_data(self,data):
  if self.depth:self.buffer.append(data)

acts=[]
for n,day,effective,sectors,clauses,inputs,commission,delivery,scope in specs:
 p=ROOT/f'sources/raw/sector/{n}.txt'
 html=p.with_suffix('.html')
 if html.exists():
  parser=LawParser();parser.feed(html.read_text(encoding='utf-8'));content=parser.blocks
 else:
  text=re.sub(r'【[^†]*†([^】]*)】',r'\1',p.read_text(encoding='utf-8')).split('  * ')[0];content=[{'Text':x} for x in text.splitlines() if x.strip()]
 text='\n'.join(x['Text'] for x in content)
 paragraphs={};current=0
 for block in content:
  t=block['Text'];m=re.match(r'^(\d+)\.(?:\s|$)',t)
  if m:current=int(m[1]);paragraphs[current]=t
  elif current:paragraphs[current]+='\n'+t
 acts.append(dict(Id=n,Citation=f'ПП РФ №{n} от {day}',EffectiveFrom=effective,Expires='2032-09-01' if n=='402' else '',Sectors=sectors,Clauses=clauses,Inputs=inputs,Commission=commission,Delivery=delivery,ScopeFact=scope,SourceUrl=f'https://www.zakonrf.info/postanovlenie-pravitelstvo-rf-{n}-{day.replace(".","")}/',Text=text,TextSha256=hashlib.sha256(text.encode()).hexdigest(),Content=content,Paragraphs=paragraphs,Methods={}))
 raw=html if html.exists() else p.with_name(n+'-web.txt')
 acts[-1]['RawFile']=str(raw.relative_to(ROOT/'sources/raw')).replace('\\','/')
 acts[-1]['RawSha256']=hashlib.sha256(raw.read_bytes()).hexdigest()
rows=json.loads((ROOT/'Kii.Desktop/ReferenceData/reference-pack.json').read_text(encoding='utf-8-sig'))['Records']
codes=[r['Fields']['code'] for r in rows if r.get('Type')=='Показатель']
mapping={
 '4':{'1':[11,12],'2':[13],'3':[14],'5':[15],'6':[16],'7':[17],'8':[18],'9':[19],'11':[20],'12':[21],'13':[22],'13.1':[23]},
 '92':{'6':[37],'7':[38],'8':[39],'9':list(range(40,47)),'10':[47],'10.1':[48],'10.2':[49],'10.3':[50],'10.4':[51],'10.5':[52],'10.6':[53],'10.7':[54]},
 '246':{'1':[14,17],'7':[14,18],'9':[14,19],'11':[14,20],'13.1':[14,21]},
 '303':{'5.а':[10],'5.б':[11],'6':[12],'9':[13,14]},
 '356':{'1':[11],'8':[12],'9':[13],'11':[14],'13':[15],'13.1':[15]},
 '402':{'4.а':[13],'4.б':[14],'6':[15],'8':[16,17],'9':[18,19]},
 '796':{'1':[12],'2':[13],'3':[14],'4':[15],'6':[16],'7':[17],'8':list(range(18,24)),'9':list(range(24,30)),'10':[30],'11':[31,32],'12':[33],'13.а':list(range(34,38)),'13.б':[38,39],'13.1':[40]},
 '1487':{'1':[12,13],'6':[14],'7':[14],'8':[15,16],'9':list(range(17,22)),'11':[22],'13':[14],'13.1':[14]}
}
byid={a['Id']:a for a in acts}
for a in acts:
 for code in codes:
  normalized=re.sub(r'\((\d)\)',r'.\1',code.removeprefix('127.'));key=normalized if normalized in mapping[a['Id']] else normalized.split('.')[0]
  numbers=mapping[a['Id']].get(key,[])
  if numbers:
   a['Methods'][code]=a['Citation']+'\n'+'\n'.join(a['Paragraphs'][num] for num in numbers)
 del a['Paragraphs']
for a in acts:
 for code in list(a['Methods']):
  n=re.sub(r'\((\d)\)',r'.\1',code.removeprefix('127.'))
  if a['Id'] in ['356','1487'] and (n.startswith('13') or a['Id']=='1487' and n in ['6','7']):a['Methods'][code]+='\nСвязанный порядок ОПК:\n'+byid['796']['Methods'][code]
  if a['Id']=='796' and n.startswith('10'):a['Methods'][code]+='\nСвязанный порядок финансового рынка:\n'+byid['92']['Methods'][code]
pack=dict(Version='2026.12.06',CheckedOn='2026-12-06',SourceNature='Тексты принятых нормативных актов в правовых системах. Формулы из HTML-источников сохранены изображениями для автономного просмотра; расчёт комиссии фиксируется отдельно с исходными данными.',Acts=acts)
target=ROOT/'Kii.Desktop/ReferenceData/sector-categorization.json';target.write_text(json.dumps(pack,ensure_ascii=False,indent=2),encoding='utf-8')
(ROOT/'sources/sector-categorization-sources.json').write_text(json.dumps({k:v for k,v in pack.items() if k!='Acts'}|{'Acts':[{k:v for k,v in a.items() if k not in ['Text','Content','Methods']}|{'FormulaImages':sum('ImageBase64' in b for b in a['Content'])} for a in acts]},ensure_ascii=False,indent=2),encoding='utf-8')
print('8 enacted acts; 10 sectors; offline text and source hashes')
