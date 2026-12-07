"""Read public BDU pages with verified TLS; preserve responses for source audit."""
import hashlib,json,ssl,urllib.request,urllib.error,http.cookiejar
from datetime import datetime,timezone
from pathlib import Path
from lxml import html

BASE=Path(__file__).resolve().parent.parent
OUT=BASE/'sources/official-bdu-check';OUT.mkdir(exist_ok=True)
ctx=ssl.create_default_context();ctx.load_verify_locations(str(BASE/'sources/raw/russian_trusted_root_ca_pem.crt'))
opener=urllib.request.build_opener(urllib.request.HTTPSHandler(context=ctx),urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))
urls=['https://bdu.fstec.ru/','https://bdu.fstec.ru/documents','https://bdu.fstec.ru/threat-section','https://bdu.fstec.ru/threat-section/technics','https://bdu.fstec.ru/threat-section/shaper-threats']
results=[]
for i,url in enumerate(urls):
 req=urllib.request.Request(url,headers={'User-Agent':'Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 Chrome/131.0.0.0 Safari/537.36','Accept':'text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8'})
 try:
  try:r=opener.open(req,timeout=30)
  except urllib.error.HTTPError as error:r=error
  with r:
   data=r.read(10*1024*1024);status=r.status;headers=dict(r.headers);final=r.url
  filename=f'page-{i}.html';(OUT/filename).write_bytes(data)
  row={'url':url,'finalUrl':final,'status':status,'retrievedAt':datetime.now(timezone.utc).isoformat(),'sha256':hashlib.sha256(data).hexdigest(),'bytes':len(data),'file':filename,'headers':headers}
  if status==200:
   t=html.fromstring(data.decode('utf-8'));row['links']=[{'text':' '.join(a.text_content().split()),'href':a.get('href')} for a in t.xpath('//a[@href]') if any(k in a.get('href','').lower() for k in ['files/','download','export','threat-section'])]
  results.append(row);print(url,status,len(data))
 except Exception as error:results.append({'url':url,'error':str(error)});print(url,type(error).__name__)
(OUT/'http-check.json').write_text(json.dumps(results,ensure_ascii=False,indent=2),encoding='utf-8')
