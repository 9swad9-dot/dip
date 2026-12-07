"""Download public reference sources with TLS verification; never installs certificates."""
import argparse, concurrent.futures, hashlib, json, ssl, urllib.request
from datetime import datetime, timezone
from pathlib import Path

BASE = Path(__file__).resolve().parent.parent
CA = BASE / 'sources/raw/russian_trusted_root_ca_pem.crt'
def fetch(item):
    context = ssl.create_default_context()
    if CA.exists(): context.load_verify_locations(str(CA))
    request = urllib.request.Request(item['url'], headers={'User-Agent':'KiiContourReferenceLoader/1.1', 'Accept':'*/*'})
    target = BASE / 'sources/raw' / item['file']
    try:
        with urllib.request.urlopen(request, context=context, timeout=30) as response:
            data = response.read(100*1024*1024+1)
            if len(data)>100*1024*1024: raise ValueError('Source exceeds 100 MB')
            target.parent.mkdir(parents=True,exist_ok=True);target.write_bytes(data)
            return dict(item, finalUrl=response.url, downloadedAt=datetime.now(timezone.utc).isoformat(), sha256=hashlib.sha256(data).hexdigest(), bytes=len(data), lastModified=response.headers.get('Last-Modified'), contentType=response.headers.get('Content-Type'), status='downloaded')
    except Exception as error: return dict(item,status='failed',error=str(error))
if __name__=='__main__':
    parser=argparse.ArgumentParser();parser.add_argument('requests');args=parser.parse_args()
    items=json.loads(Path(args.requests).read_text(encoding='utf-8-sig'))
    with concurrent.futures.ThreadPoolExecutor(max_workers=4) as executor: results=list(executor.map(fetch,items))
    out=BASE/'sources'/('fetch-'+Path(args.requests).stem+'.json');out.write_text(json.dumps(results,ensure_ascii=False,indent=2),encoding='utf-8')
    for r in results: print(r['file'],r['status'],r.get('bytes',r.get('error')))
