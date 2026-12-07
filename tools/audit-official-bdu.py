"""Independent, exhaustive comparison of embedded BDU records against raw official files."""
import hashlib,json
from pathlib import Path
BASE=Path(__file__).resolve().parent.parent
pack=json.loads((BASE/'Kii.Desktop/ReferenceData/reference-pack.json').read_text(encoding='utf-8'))
rows={r['Fields']['code']:r for r in pack['Records'] if r['Fields'].get('namespace')=='BDU2'};byid={r['Id']:r for r in rows.values()}
sources={s['Id']:s for s in pack['Sources'] if s['Id'].startswith('bdu2-official-')};assert len(sources)==58
relation_names={'objects':'Объекты воздействия','thr_types':'Реализуемые угрозы','negatives':'Негативные последствия','components':'Компоненты','technics':'Способы реализации','defenses':'Меры защиты','potential':'Уровень возможностей нарушителя','type':'Тип компонента','group':'Группа классификатора','subgroup':'Подгруппа меры','groups':'Группы способов'}
expected_codes=set();leaf_count=0;direct_links=0;nulls=0
for source in sources.values():
 raw=(BASE/'sources/raw'/source['File']).read_bytes();assert hashlib.sha256(raw).hexdigest()==source['Sha256']
 assert source['DownloadUrl'].startswith('https://bdu.fstec.ru/') and source['Nature']=='OfficialExport'
 data=json.loads(raw);data=[data] if isinstance(data,dict) else data
 for original in data:
  code=original['id'];assert code not in expected_codes;expected_codes.add(code);leaf_count+=1;r=rows[code]
  assert r['Name']==original['name'] and r['Description']==(original.get('desc') or '')
  assert r['Fields']['sourceId']==source['Id'] and r['Fields']['sourceSha256']==source['Sha256']
  assert r['Fields'].get('isGroup')!='yes' and r['Fields']['sourceNature']=='OfficialExport'
  expected=set()
  for field,label in relation_names.items():
   value=original.get(field);refs=value if isinstance(value,list) else [value] if isinstance(value,dict) else []
   for ref in refs:
    if not isinstance(ref,dict):continue
    target=ref.get('id')
    if not target:nulls+=1;continue
    expected.add((label,target));assert target in rows
    if field in ['type','group','subgroup','groups']:
     expected_codes.add(target);assert rows[target]['Name']==ref['name'] and rows[target]['Fields'].get('isGroup')=='yes'
  actual={(l['Relation'],byid[l['TargetId']]['Fields']['code']) for l in r['Links']}
  assert actual==expected,(code,'Links omitted, fabricated or reversed',expected^actual)
  direct_links+=len(actual)
assert len(rows)==904 and leaf_count==689 and nulls==4
assert expected_codes==rows.keys()
assert direct_links==sum(len(r['Links']) for r in rows.values())==14047
result={'passed':True,'version':pack['Version'],'officialFilesVerified':len(sources),'leafRecordsCompared':leaf_count,'hierarchyNodesCompared':len(rows)-leaf_count,'directedLinksCompared':direct_links,'nullSourceReferences':nulls,'missingOrInventedCodes':0,'missingOrInventedLinks':0}
out=BASE/'test-results';out.mkdir(exist_ok=True);(out/'official-source-audit.json').write_text(json.dumps(result,ensure_ascii=False,indent=2),encoding='utf-8');print(json.dumps(result))
