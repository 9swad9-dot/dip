"""Preserve a clearly labelled public copy of BDU2 when its origin is unavailable.
Only data records are extracted. No third-party code or inferred mappings are shipped.
"""
import importlib.util
from pathlib import Path
spec=importlib.util.spec_from_file_location('fetch_sources',Path(__file__).with_name('fetch-sources.py'))
loader=importlib.util.module_from_spec(spec);spec.loader.exec_module(loader)
fetch,BASE=loader.fetch,loader.BASE
from lxml import html
import concurrent.futures,json,re,hashlib

old_path=BASE/'sources/fetch-bdu-copy.json'
old={r['url']:r for r in json.loads(old_path.read_text(encoding='utf-8'))} if old_path.exists() else {}
manifest=[]
lists=['components','negatives','objects','potentials','defenses','threats','technics']
pending={f'https://service.securitm.ru/bdu/{n}' for n in lists}|{'https://service.securitm.ru/bdu'}
seen=set(); cards=set()
def get(url):
    if url in old and old[url]['status']=='downloaded' and (BASE/'sources/raw'/old[url]['file']).exists(): return old[url]
    filename='bdu-copy/'+hashlib.sha256(url.encode()).hexdigest()[:20]+'.html'
    item={'url':url,'file':filename}
    result=fetch(item);return result
while pending:
    batch=sorted(pending-seen);pending=set()
    if not batch:break
    with concurrent.futures.ThreadPoolExecutor(max_workers=4) as pool: results=list(pool.map(get,batch))
    for r in results:
        manifest.append(r);seen.add(r['url'])
        if r['status']!='downloaded':continue
        t=html.fromstring((BASE/'sources/raw'/r['file']).read_bytes())
        for u in t.xpath('//a[@href]/@href'):
            if re.fullmatch(r'https://service\.securitm\.ru/bdu/(?:'+ '|'.join(lists) +r')(?:\?page=\d+)?',u) and u not in seen:pending.add(u)
            if re.fullmatch(r'https://service\.securitm\.ru/bdu/(?:component|negative|object|potential|defense|threat|technic)/[a-z0-9-]+',u):cards.add(u)
    print('Lists',len(seen),'remaining',len(pending),'cards',len(cards),flush=True)
processed=set()
while cards-processed:
    batch=sorted(cards-processed)
    with concurrent.futures.ThreadPoolExecutor(max_workers=4) as pool:
        for i,r in enumerate(pool.map(get,batch),1):
            manifest.append(r);processed.add(r['url'])
            if r['status']=='downloaded':
                t=html.fromstring((BASE/'sources/raw'/r['file']).read_bytes())
                headings=[n for n in t.xpath('//h5') if re.match(r'^(СП|О|К|В|Н|УБИ|АУД|АВЗ|ЗИС|ОПС|ОДТ|ОЦЛ|УПД|ИАФ|ЗНИ|ДНС|СОВ|ЗТС|УКФ|ОПО|ПЛН|ИПО|ИНЦ)\.',n.text_content().strip())]
                if headings:
                    card=next(p for p in headings[0].iterancestors() if 'card' in p.get('class','').split())
                    for u in card.xpath('.//a[@href]/@href'):
                        if re.fullmatch(r'https://service\.securitm\.ru/bdu/(?:component|negative|object|potential|defense|threat|technic)/[a-z0-9-]+',u):cards.add(u)
            if i%20==0:print('Cards',len(processed),'known',len(cards),flush=True)
(BASE/'sources/fetch-bdu-copy.json').write_text(json.dumps(manifest,ensure_ascii=False,indent=2),encoding='utf-8')
print('Saved',len(manifest),'sources; failures',sum(r['status']!='downloaded' for r in manifest),flush=True)
