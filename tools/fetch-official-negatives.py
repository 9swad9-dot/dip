"""Fetch public directory through the read-only API used by BDU's own UI.
The anonymous, page-issued token is used in memory only, never logged or exported.
"""
import concurrent.futures,hashlib,json,re,ssl,urllib.request
from datetime import datetime,timezone
from pathlib import Path
BASE=Path(__file__).resolve().parent.parent
ctx=ssl.create_default_context();ctx.load_verify_locations(str(BASE/'sources/raw/russian_trusted_root_ca_pem.crt'))
opener=urllib.request.build_opener(urllib.request.HTTPSHandler(context=ctx))
ua='Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 Chrome/131.0.0.0 Safari/537.36'
page='https://bdu.fstec.ru/threat-section/negatives'
with opener.open(urllib.request.Request(page,headers={'User-Agent':ua}),timeout=30) as r:body=r.read().decode('utf-8')
match=re.search(r'let t="([^"\s]+)";return\{v:function',body)
if not match:raise ValueError('Public page token not found; no authentication bypass attempted')
url='https://bdu.fstec.ru/api/site/threat_section/directories/get-negatives'
payload={'page':{'sort':0,'limit':1000,'offset':0}}
req=urllib.request.Request(url,data=json.dumps(payload).encode(),headers={'User-Agent':ua,'Accept':'application/json','Content-Type':'application/json','Authorization':'Bearer '+match.group(1)},method='POST')
with opener.open(req,timeout=30) as r:data=r.read(10*1024*1024);status=r.status;content_type=r.headers.get('Content-Type')
parsed=json.loads(data);out=BASE/'sources/raw/official-bdu/negatives-api.json';out.write_bytes(data)
manifest={'url':url,'page':page,'method':'POST','requestBody':payload,'file':'official-bdu/negatives-api.json','downloadedAt':datetime.now(timezone.utc).isoformat(),'status':status,'bytes':len(data),'sha256':hashlib.sha256(data).hexdigest(),'contentType':content_type}
(BASE/'sources/fetch-official-negatives-api.json').write_text(json.dumps(manifest,ensure_ascii=False,indent=2),encoding='utf-8')
print('Public negatives API',status,len(data),'keys:',list(parsed) if isinstance(parsed,dict) else 'list')
assert len(parsed['data'])==int(parsed['count'])==52,'Incomplete public list'
detail_url='https://bdu.fstec.ru/api/site/threat_section/directories/get-negative'
def get_detail(row):
 code=row['id'];request_body={'id':code}
 req=urllib.request.Request(detail_url,data=json.dumps(request_body,ensure_ascii=False).encode(),headers={'User-Agent':ua,'Accept':'application/json','Content-Type':'application/json','Authorization':'Bearer '+match.group(1)},method='POST')
 with urllib.request.urlopen(req,context=ctx,timeout=30) as r:detail=r.read(1024*1024);status=r.status
 content=json.loads(detail);assert content['id']==code
 file='official-bdu/negative-'+code.split('.')[-1]+'.json';(BASE/'sources/raw'/file).write_bytes(detail)
 return {'url':detail_url,'method':'POST','requestBody':request_body,'file':file,'downloadedAt':datetime.now(timezone.utc).isoformat(),'status':status,'bytes':len(detail),'sha256':hashlib.sha256(detail).hexdigest()}
with concurrent.futures.ThreadPoolExecutor(max_workers=4) as executor:details=list(executor.map(get_detail,parsed['data']))
(BASE/'sources/fetch-official-negative-details.json').write_text(json.dumps(details,ensure_ascii=False,indent=2),encoding='utf-8')
print('Official negative cards:',len(details))
