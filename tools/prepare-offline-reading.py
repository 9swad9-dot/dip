"""Render complete published PDF originals for an offline, dependency-free WPF reader.
Run with the bundled Python (pypdf/Pillow) and Poppler on PATH.
"""
import hashlib,json,subprocess,shutil
from pathlib import Path
from pypdf import PdfReader
from PIL import Image

BASE=Path(__file__).resolve().parent.parent
manifest={}
for key,path in {
    'industry360':'sources/raw/industry360/360-official.pdf',
    'industry1237':'sources/raw/industry360/1237-official.pdf',
    'compliance-method-2026':'sources/raw/compliance/method-official.pdf',
    'form236-amendment':'sources/raw/normative-extra/247.pdf',
}.items():
    original=BASE/path;sha=hashlib.sha256(original.read_bytes()).hexdigest()
    folder=BASE/'Kii.Desktop/ReferenceData/NormativePages'/key;folder.mkdir(parents=True,exist_ok=True)
    count=len(PdfReader(original).pages)
    existing=list(folder.glob('page-*.jpg'))
    marker=folder/'original.sha256'
    if not(marker.exists() and marker.read_text()==sha and len(existing)==count):
        subprocess.run([shutil.which('pdftoppm'),'-r','140','-jpeg','-jpegopt','quality=87','-scale-to','1900',str(original),str(folder/'page')],check=True)
        marker.write_text(sha)
    pages=[]
    for file in sorted(folder.glob('page-*.jpg')):
        with Image.open(file) as im:width,height=im.size
        pages.append(dict(RelativePath='normative-originals/pages/'+key+'/'+file.name,Sha256=hashlib.sha256(file.read_bytes()).hexdigest(),Width=width,Height=height))
    assert len(pages)==count
    extracted='\n\n'.join(page.extract_text() or '' for page in PdfReader(original).pages)
    manifest[key]=dict(Pages=pages,Text=extracted,OriginalSha256=sha,Original=path)
    print(key,count,'pages',flush=True)
(BASE/'sources/offline-reading.json').write_text(json.dumps(manifest,ensure_ascii=False,indent=2),encoding='utf-8')
