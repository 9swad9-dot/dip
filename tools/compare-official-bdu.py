"""Full code/name/content/directed-edge comparison against the preserved previous pack."""
import collections,hashlib,json
from pathlib import Path
BASE=Path(__file__).resolve().parent.parent;OUT=BASE/'sources/official-bdu-check'
old=json.loads((OUT/'previous-bdu-copy.json').read_text(encoding='utf-8'))['Records']
pack=json.loads((BASE/'Kii.Desktop/ReferenceData/reference-pack.json').read_text(encoding='utf-8'))
new=[r for r in pack['Records'] if r['Fields'].get('namespace')=='BDU2']
def index(rows):return {r['Fields']['code']:r for r in rows}
a=index(old);b=index(new)
def edges(rows):return {(r['Fields']['code'],l['Code']) for r in rows for l in r.get('Links',[])}
e0=edges(old);e1=edges(new)
changed=[]
for code in sorted(a.keys()&b.keys()):
 x=a[code];y=b[code];fields={k:{'before':x.get(k,''),'official':y.get(k,'')} for k in ['Name','Description','Category'] if x.get(k,'')!=y.get(k,'')}
 assert x['Id']==y['Id'],'Stable record ID changed: '+code
 ignored={'code','sourceId','source','downloadUrl','edition','retrievedAt','sourceSha256','sourceNature','packVersion','namespace','sourceMethod','sourceRequest','verification','migration','normalization','officialHierarchy','officialRecordId','sourceWarning'}
 attributes={k:{'before':x['Fields'].get(k),'official':y['Fields'].get(k)} for k in (x['Fields'].keys()|y['Fields'].keys())-ignored if x['Fields'].get(k)!=y['Fields'].get(k)}
 if attributes:fields['Attributes']=attributes
 if fields:changed.append({'code':code,'type':y['Type'],'changes':fields})
added=[{'code':c,'name':b[c]['Name'],'type':b[c]['Type'],'isGroup':b[c]['Fields'].get('isGroup')=='yes'} for c in sorted(b.keys()-a.keys())]
removed=[{'code':c,'name':a[c]['Name'],'type':a[c]['Type']} for c in sorted(a.keys()-b.keys())]
asymmetric=[]
for left,right in [('Компонент','Объект воздействия'),('Угроза','Объект воздействия'),('Угроза','Способ реализации'),('Угроза','Последствие'),('Способ реализации','Компонент'),('Способ реализации','Мера БДУ')]:
 forward={(s,t) for s,t in e1 if b[s]['Type']==left and b[t]['Type']==right};reverse={(t,s) for s,t in e1 if b[s]['Type']==right and b[t]['Type']==left}
 for s,t in sorted(forward^reverse):asymmetric.append({'source':s,'target':t,'forwardPresent':(s,t) in forward,'reversePresent':(s,t) in reverse})
def summary(rows):
 result={}
 for r in rows:
  bucket=result.setdefault(r['Type'],{'leaf':0,'groups':0});bucket['groups' if r['Fields'].get('isGroup')=='yes' else 'leaf']+=1
 return result
report={'PreviousVersion':'2026.12.03','OfficialVersion':pack['Version'],'ComparedRecords':{'previous':len(old),'official':len(new)},'PreviousCounts':summary(old),'OfficialCounts':summary(new),'AddedRecords':added,'RemovedRecords':removed,'ChangedContent':changed,'DirectedLinks':{'previous':len(e0),'official':len(e1),'added':[{'source':s,'target':t} for s,t in sorted(e1-e0)],'removed':[{'source':s,'target':t} for s,t in sorted(e0-e1)]},'OfficialAsymmetricRelations':asymmetric,'UnresolvedTargets':sorted({t for _,t in e1}-b.keys()),'OfficialFiles':[{k:s.get(k,'') for k in ['Id','File','DownloadUrl','Method','RequestBody','RetrievedAt','Sha256','Bytes']} for s in pack['Sources'] if s['Id'].startswith('bdu2-official-')]}
assert not report['UnresolvedTargets']
(OUT/'comparison.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
stats=json.loads((BASE/'sources/catalog-report.json').read_text(encoding='utf-8'))
lines=['# Сверка нового БДУ с официальным источником','',f'Пакет {pack["Version"]}. Все 7 классификаторов получены непосредственно с bdu.fstec.ru. Шесть — JSON-экспорты; последствия — открытый API списка (52/52) и все 52 полные карточки. Файловый экспорт последствий возвращает HTTP 500.','', '| Справочник | Было: записи + группы | Официально: записи + группы |','|---|---:|---:|']
for typ in report['OfficialCounts']:
 x=report['PreviousCounts'].get(typ,{'leaf':0,'groups':0});y=report['OfficialCounts'][typ];lines.append(f'| {typ} | {x["leaf"]} + {x["groups"]} | {y["leaf"]} + {y["groups"]} |')
lines+=['',f'Проверены все {len(old)} прежних записей и {len(e0)} направленных связей. Официальный набор содержит {len(new)} записей вместе с иерархией и {len(e1)} направленных связей. Добавлено записей: {len(added)}; исключено: {len(removed)}; изменены содержимое или атрибуты: {len(changed)}. Добавлено связей: {len(e1-e0)}; исключено: {len(e0-e1)}. Неразрешённых целевых кодов: 0.','', 'Полный перечень отличий, включая каждое добавление/удаление связи и каждое изменение текста, — `comparison.json` проекта (в поставке — `official-bdu-comparison.json`). Тексты и структура не нормализовались до совпадения с копией. Односторонние связи сохранены в исходном направлении.','',f'В официальной выгрузке присутствуют {len(stats["OfficialBDU"]["NullReferences"])} пустых ссылочных объекта без кода и {len(asymmetric)} несовпадения обратных связей в парах справочников, которые экспортируются с обеих сторон. Эти аномалии перечислены ниже и не исправлены выдуманными данными.','']
for n in stats['OfficialBDU']['NullReferences']:lines.append('- Пустая ссылка: '+n['source']+' / '+n['field']+'.')
for n in asymmetric:lines.append('- Односторонняя связь: '+n['source']+' → '+n['target']+'; прямая='+str(n['forwardPresent'])+', обратная='+str(n['reversePresent'])+'.')
lines+=['','Источник каждой записи имеет URL, метод запроса, параметры, время получения и SHA-256. В рабочем пространстве перед миграцией сохраняется резервная копия. Совпадающие коды сохраняют внутренние идентификаторы; пользовательские процессы и их прежние снимки автоматически не переписываются. Маркировка публичной копии остаётся только в исторических снимках.','', 'Нормативные тексты 187-ФЗ, ПП №127 и №239 не входят в новую БДУ и этим обновлением не изменены.']
(OUT/'Сверка официального БДУ.md').write_text('\n'.join(lines)+'\n',encoding='utf-8')
print(json.dumps({'recordsBefore':len(old),'recordsOfficial':len(new),'addedRecords':len(added),'removedRecords':len(removed),'changedContent':len(changed),'linksBefore':len(e0),'linksOfficial':len(e1),'addedLinks':len(e1-e0),'removedLinks':len(e0-e1),'asymmetries':len(asymmetric)},ensure_ascii=True))
