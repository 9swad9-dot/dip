"""Check preserved provenance and all 96 baseline columns against the official PDF."""
import hashlib,json,re
from pathlib import Path
import pdfplumber
BASE=Path(__file__).resolve().parent.parent
p=json.loads((BASE/'Kii.Desktop/ReferenceData/compliance-pack.json').read_text(encoding='utf-8'))
for source in p['Sources']:
 data=(BASE/'sources/raw/compliance'/source['File']).read_bytes()
 assert hashlib.sha256(data).hexdigest()==source['Sha256'] and len(data)==source['Bytes'],source['Id']
measures={r['Code']:r for r in p['Requirements'] if r['SourceId']=='method-2026' and not r['Code'].startswith('3.')}
verified={};mismatches=[]
with pdfplumber.open(BASE/'sources/raw/compliance/method-official.pdf') as pdf:
 # Section IV with the measure baselines occupies pages 63–165 of this preserved PDF.
 for page in pdf.pages[62:166]:
  words=page.extract_words()
  for w in words:
   code=w['text'].rstrip('.')
   if code not in measures:continue
   if any(v['text']=='Усиление' and abs(v['top']-w['top'])<3 for v in words):continue
   headers=[h for h in words if h['text'] in ['К3','К2','К1'] and 0<w['top']-h['top']<45]
   if len(headers)!=3 or max(h['top'] for h in headers)-min(h['top'] for h in headers)>3:continue
   columns={h['text'][1:]:(h['x0']+h['x1'])/2 for h in headers}
   flags=[v for v in words if v['text']=='+' and abs(v['top']-w['top'])<3]
   actual=sorted([min(columns,key=lambda k:abs(columns[k]-(v['x0']+v['x1'])/2)) for v in flags])
   expected=sorted(measures[code]['Levels'])
   if actual!=expected:mismatches.append(dict(Code=code,Expected=expected,Official=actual,Page=page.page_number))
   verified[code]=page.page_number
  page.close()
result=dict(Version=p['Version'],OfficialPdfPages=187,SourceHashesVerified=len(p['Sources']),MeasureCodesVerified=len(measures),BaselineColumnsVerified=len(verified),Missing=sorted(set(measures)-set(verified)),Mismatches=mismatches)
(BASE/'sources/compliance-official-method-check.json').write_text(json.dumps(result,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps(result,ensure_ascii=False))
assert not result['Missing'] and not mismatches
