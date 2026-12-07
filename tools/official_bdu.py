"""Import only preserved, directly obtained official BDU exports and public API cards."""
import json
from pathlib import Path

BASE=Path(__file__).resolve().parent.parent
TYPES={'objects':'Объект воздействия','thr-types':'Угроза','potentials':'Нарушитель','defenses':'Мера БДУ','technics':'Способ реализации','components':'Компонент','negatives':'Последствие'}
RELATIONS={'objects':'Объекты воздействия','thr_types':'Реализуемые угрозы','negatives':'Негативные последствия','components':'Компоненты','technics':'Способы реализации','defenses':'Меры защиты','potential':'Уровень возможностей нарушителя','type':'Тип компонента','group':'Группа классификатора','subgroup':'Подгруппа меры','groups':'Группы способов'}
LABELS={'types_intruder':'Виды нарушителей','s_name':'Краткое наименование','conditions':'Условия реализации','actions':'Действия нарушителя','effects':'Эффекты реализации','indicator':'Индикаторы','links':'Внешние ссылки','damagetype':'Вид ущерба'}

def append_official(source,record,ident):
 manifest=json.loads((BASE/'sources/fetch-requests-official-bdu.json').read_text(encoding='utf-8'))
 manifests={Path(m['file']).stem:m for m in manifest if m['status']=='downloaded'}
 rows=[];nulls=[];conflicts=[];group_defs={}
 def add_source(key,m,page):
  s=source('bdu2-official-'+key,m['file'],m['url'],page,'OfficialExport','Официальный снимок на 03.12.2026')
  s['Method']=m.get('method','GET');s['RequestBody']=json.dumps(m.get('requestBody'),ensure_ascii=False) if m.get('requestBody') is not None else ''
  return s
 for name in ['objects','thr-types','potentials','defenses','technics','components']:
  m=manifests[name];data=json.loads((BASE/'sources/raw'/m['file']).read_text(encoding='utf-8-sig'))
  assert isinstance(data,list) and data,'Empty official export: '+name
  src=add_source(name,m,'https://bdu.fstec.ru/threat-section/'+({'thr-types':'threats','potentials':'potential'}.get(name,name)))
  for row in data:rows.append((name,row,src))
 cards=json.loads((BASE/'sources/fetch-official-negative-details.json').read_text(encoding='utf-8'))
 expected=json.loads((BASE/'sources/raw/official-bdu/negatives-api.json').read_text(encoding='utf-8'))
 assert len(cards)==len(expected['data'])==int(expected['count'])==52
 for m in cards:
  assert m['status']==200
  row=json.loads((BASE/'sources/raw'/m['file']).read_text(encoding='utf-8'));assert row['id']==m['requestBody']['id']
  src=add_source('negative-'+row['id'].split('.')[-1],m,'https://bdu.fstec.ru/threat-section/negatives')
  rows.append(('negatives',row,src))
 codes={row['id'] for _,row,_ in rows};assert len(codes)==len(rows),'Duplicate official record code'
 for name,row,src in rows:
  for key in ['type','group','subgroup','groups']:
   value=row.get(key);values=value if isinstance(value,list) else [value] if isinstance(value,dict) else []
   for value in values:
    code=value.get('id');label=value.get('name')
    if not code:continue
    assert code not in codes,'A hierarchy node collides with a leaf: '+code
    if code in group_defs and group_defs[code][0]!=label:conflicts.append({'code':code,'firstName':group_defs[code][0],'otherName':label,'sourceRecord':row['id']})
    group_defs.setdefault(code,(label,name,src))
 for code,(label,name,src) in sorted(group_defs.items()):
  record('BDU2',code,label,TYPES[name],'Группа классификатора','',src,{'isGroup':'yes','officialHierarchy':'yes','sourceMethod':src['Method'],'sourceRequest':src['RequestBody']})
 result=[];all_codes=codes|set(group_defs)
 for name,row,src in rows:
  fields={'sourceMethod':src['Method'],'sourceRequest':src['RequestBody'],'officialRecordId':row['id']}
  for key,label in LABELS.items():
   value=row.get(key)
   if value is not None:fields['bdu:'+label]=value if isinstance(value,str) else json.dumps(value,ensure_ascii=False,indent=2)
  links=[]
  for key,label in RELATIONS.items():
   val=row.get(key);values=val if isinstance(val,list) else [val] if isinstance(val,dict) else []
   for ref in values:
    if not isinstance(ref,dict):continue
    code=ref.get('id')
    if not code:
     nulls.append({'source':row['id'],'field':key,'value':ref});continue
    assert code in all_codes,'Unresolved official reference: '+row['id']+' -> '+str(code)
    links.append({'Relation':label,'TargetId':ident('BDU2',code),'Code':code,'SourceId':src['Id'],'TargetUrl':src['OriginalUrl']})
  refs=[row.get(k) for k in ['group','subgroup','type'] if isinstance(row.get(k),dict)]
  group=next((x.get('name') for x in refs if x.get('name')),row.get('damagetype') or (row.get('group') if isinstance(row.get('group'),str) else TYPES[name]))
  if isinstance(row.get('groups'),list):group='; '.join(x['name'] for x in row['groups'])
  links=list({(l['Relation'],l['Code']):l for l in links}.values())
  result.append(record('BDU2',row['id'],row['name'],TYPES[name],group,row.get('desc') or '',src,fields,links))
 for r in result:
  if any(n['source']==r['Fields']['code'] for n in nulls):r['Fields']['sourceWarning']='В официальной выгрузке присутствует пустой ссылочный объект без кода угрозы. Он сохранён в диагностике источника и не заменён выдуманной связью.'
  if r['Fields']['code']=='СП.12.9':r['Fields']['sourceWarning']='Официальная карточка способа содержит связи с АВЗ.1 и АВЗ.4, но обратные ссылки в выгрузке мер отсутствуют. Исходное направление сохранено.'
 assert len(result)==689 and len(group_defs)==215
 return {'LeafCounts':{TYPES[k]:sum(name==k for name,_,_ in rows) for k in TYPES},'HierarchyNodes':len(group_defs),'NullReferences':nulls,'HierarchyNameConflicts':conflicts,'OfficialSources':6+len(cards)}
