"""Read the current Word 97 piece table, rather than deleted text in an OLE file.
Only the two regular streams used by the published FSB extract are needed.
"""
import struct,sys,re,json,hashlib
from pathlib import Path
BASE=Path(__file__).resolve().parent.parent
path=BASE/'sources/raw/certificate-registers/fsb-list.doc'
b=path.read_bytes()
u16=lambda data,pos:struct.unpack_from('<H',data,pos)[0]
u32=lambda data,pos:struct.unpack_from('<I',data,pos)[0]
assert b[:8]==bytes.fromhex('d0cf11e0a1b11ae1')
size=1<<u16(b,30)
def sector(n):return b[(n+1)*size:(n+2)*size]
difat=list(struct.unpack_from('<109I',b,76))
assert u32(b,72)==0,'Additional DIFAT not supported by this extract reader'
fat=[]
for n in difat[:u32(b,44)]:fat.extend(struct.unpack('<'+'I'*(size//4),sector(n)))
def chain(start):
    out=[];seen=set()
    while start<0xfffffffa:
        assert start not in seen;seen.add(start);out.append(sector(start));start=fat[start]
    return b''.join(out)
directory=chain(u32(b,48));streams={}
for pos in range(0,len(directory),128):
    entry=directory[pos:pos+128];length=u16(entry,64)
    if length>2 and entry[66]==2:
        name=entry[:length-2].decode('utf-16le');length=struct.unpack_from('<Q',entry,120)[0]
        if length>=u32(b,56):streams[name]=chain(u32(entry,116))[:length]
word=streams['WordDocument'];table=streams['1Table' if u16(word,10)&0x200 else '0Table']
offset=32;offset+=2+u16(word,offset)*2;offset+=2+u16(word,offset)*4;offset+=2
fc=u32(word,offset+33*8);length=u32(word,offset+33*8+4);clx=table[fc:fc+length]
pos=0
while clx[pos]==1:pos+=3+u16(clx,pos+1)
assert clx[pos]==2
length=u32(clx,pos+1);plc=clx[pos+5:pos+5+length];n=(length-4)//12
cp=struct.unpack_from('<'+'I'*(n+1),plc);text=[]
for i in range(n):
    loc=u32(plc,4*(n+1)+8*i+2);compressed=bool(loc&0x40000000);loc&=0x3fffffff
    count=cp[i+1]-cp[i]
    text.append(word[loc//2:loc//2+count].decode('cp1251') if compressed else word[loc:loc+count*2].decode('utf-16le'))
text=''.join(text).replace('\xa0',' ').replace('\x1e','-')
assert '4869' in text and '5134' in text
(path.parent/'fsb-current-text.txt').write_text(text,encoding='utf-8')
matches=list(re.finditer(r'СФ/[А-ЯA-Z0-9-]+-\d{3,5}',text));rows=[]
for i,m in enumerate(matches):
    row=text[m.start():matches[i+1].start() if i+1<len(matches) else len(text)]
    cells=[c.strip() for c in row.split('\x07') if c.strip()]
    if len(cells)>=4 and re.search(r'\d{2}\.\d{2}\.\d{4}',cells[1]):
        rows.append(dict(Number=cells[0],Dates=cells[1],Name=cells[2],Requirements=cells[3],SourceSha256=hashlib.sha256(b).hexdigest()))
(BASE/'sources/fsb-certificate-register-selection.json').write_text(json.dumps(rows,ensure_ascii=False,indent=2),encoding='utf-8')
print('Current document characters:',len(text),'certificate rows:',len(rows))
sys.stdout.reconfigure(encoding='utf-8')
for row in rows:
    if re.search(r'КриптоПро CSP|ViPNet CSP|С-Терра|Coordinator HW 5',row['Name'],re.I):print(row['Number'],row['Dates'].replace('\r',' / '),row['Name'][:170].replace('\r',' '))
