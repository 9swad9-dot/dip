"""One-off, offline personnel correction, including SQLite history and backup ZIPs."""
import argparse
import hashlib
import io
import json
from pathlib import Path
import re
import sqlite3
import zipfile
from lxml import etree

ROOT = Path(__file__).resolve().parents[1]
STEMS = ("\u041c\u043e\u0440\u043e\u0437\u043e\u0432", "\u0412\u043e\u043b\u043a\u043e\u0432", "\u0421\u043e\u043a\u043e\u043b\u043e\u0432")
FORMS = [
    ("Александр", STEMS[0], "Богдан", "Колодезный"),
    ("Александра", STEMS[0]+"а", "Богдана", "Колодезного"),
    ("Александру", STEMS[0]+"у", "Богдану", "Колодезному"),
    ("Александром", STEMS[0]+"ым", "Богданом", "Колодезным"),
    ("Александре", STEMS[0]+"е", "Богдане", "Колодезном"),
    ("Елена", STEMS[1]+"а", "Александр", "Губанов"),
    ("Елены", STEMS[1]+"ой", "Александра", "Губанова"),
    ("Елене", STEMS[1]+"ой", "Александру", "Губанову"),
    ("Елену", STEMS[1]+"у", "Александра", "Губанова"),
    ("Еленой", STEMS[1]+"ой", "Александром", "Губановым"),
    ("Еленою", STEMS[1]+"ой", "Александром", "Губановым"),
] + [(first, STEMS[2]+ending, first, "Пучков"+ending) for first, ending in
     [("Дмитрий", ""), ("Дмитрия", "а"), ("Дмитрию", "у"), ("Дмитрием", "ым"), ("Дмитрии", "е")]]
PATTERNS = []
for first, last, new_first, new_last in FORMS:
    PATTERNS += [(re.compile(r"\b"+re.escape(first)+r"\s+"+re.escape(last)+r"\b", re.I), new_first+" "+new_last),
                 (re.compile(r"\b"+re.escape(last)+r"\s+"+re.escape(first)+r"\b", re.I), new_last+" "+new_first)]
for old, new in zip(STEMS, ("Колодезн", "Губанов", "Пучков")):
    endings = {"": "ый", "а": "ого", "у": "ому", "ым": "ым", "е": "ом"} if old == STEMS[0] else ({"а":"", "ой":"а", "у":"а"} if old == STEMS[1] else {x:x for x in ("", "а", "у", "ым", "е")})
    for ending, target in endings.items():
        PATTERNS.append((re.compile(r"\b"+re.escape(old+ending)+r"\b", re.I), new+target))
HASHES = {}
STATS = {"changed_files": [], "database_rows": 0, "archives": 0}
NEEDLES = tuple({v.casefold() for stem in STEMS for form in (stem,stem.lower(),stem.upper()) for v in (form,json.dumps(form,ensure_ascii=True)[1:-1])})

def text_replace(s):
    # Prepositional case for the female name, before the general dative form.
    s = re.sub(r"\b(о|об|при)\s+Елене\s+"+STEMS[1]+r"ой\b", lambda m: m[1]+" Александре Губанове", s, flags=re.I)
    for pattern, replacement in PATTERNS:
        s = pattern.sub(lambda m: replacement.upper() if m[0].isupper() else replacement, s)
    for old, (new, size) in HASHES.items():
        s = s.replace(old, new).replace(old.lower(), new.lower())
    return s

def value_replace(value):
    if isinstance(value, dict):
        previous = value.get("Hash")
        result = {k:value_replace(v) for k,v in value.items()}
        if isinstance(previous, str) and previous.upper() in HASHES and "RelativePath" in value:
            result["Hash"], result["Size"] = HASHES[previous.upper()]
        return result
    if isinstance(value, list):
        return [value_replace(v) for v in value]
    if isinstance(value, str):
        return json_text(value)
    return value

def json_text(s):
    folded = s.casefold()
    if not any(needle in folded for needle in NEEDLES) and not any(h.lower() in folded for h in HASHES):
        return s
    if s.lstrip().startswith(("{", "[", '"')):
        try:
            original = json.loads(s)
            result = value_replace(original)
            if result != original:
                return json.dumps(result, ensure_ascii=False, separators=(",", ":"))
        except (ValueError, RecursionError):
            pass
    return text_replace(s)

def digest(b):
    return hashlib.sha256(b).hexdigest().upper()

def remember(old, new):
    if old != new:
        HASHES[digest(old)] = (digest(new), len(new))
    return new

def database(data, label):
    db = sqlite3.connect(":memory:")
    try:
        db.deserialize(data)
        db.execute("PRAGMA secure_delete=ON")
        changed = 0
        tables = [r[0] for r in db.execute("SELECT name FROM sqlite_master WHERE type=? AND name NOT LIKE ?", ("table", "sqlite_%"))]
        for table in tables:
            quoted = '"'+table.replace('"','""')+'"'
            columns = [r[1] for r in db.execute("PRAGMA table_info("+quoted+")")]
            for row in db.execute("SELECT rowid,* FROM "+quoted).fetchall():
                edits = [(columns[i], json_text(v)) for i,v in enumerate(row[1:]) if isinstance(v,str)]
                edits = [(k,v) for k,v in edits if v != row[columns.index(k)+1]]
                if not edits:
                    continue
                names = [('\"'+k.replace('\"','\"\"')+'\"=?') for k,v in edits]
                db.execute("UPDATE "+quoted+" SET "+",".join(names)+" WHERE rowid=?", [v for k,v in edits]+[row[0]])
                changed += 1
        if not changed:
            return data
        db.commit()
        db.execute("VACUUM")
        assert db.execute("PRAGMA integrity_check").fetchone()[0] == "ok", label
        STATS["database_rows"] += changed
        return db.serialize()
    finally:
        db.close()

def word_xml(data):
    ns = {"w":"http://schemas.openxmlformats.org/wordprocessingml/2006/main"}
    doc = etree.fromstring(data)
    changed = False
    for paragraph in doc.findall(".//w:p", ns):
        nodes = paragraph.findall(".//w:t", ns)
        text = "".join(n.text or "" for n in nodes)
        matches = []
        for pattern,replacement in PATTERNS:
            matches.extend((m.start(),m.end(),replacement.upper() if m[0].isupper() else replacement) for m in pattern.finditer(text))
        # Prefer complete names over overlapping surname-only matches.
        accepted = []
        for a,b,replacement in sorted(matches,key=lambda m:(m[0],-(m[1]-m[0]))):
            if accepted and a < accepted[-1][1]:
                continue
            accepted.append((a,b,replacement))
        for a,b,replacement in reversed(accepted):
            pos = 0
            for node in nodes:
                value = node.text or ""
                end = pos+len(value)
                if pos < b and end > a:
                    node.text = value[:max(0,a-pos)] + (replacement if pos <= a else "") + value[min(len(value),b-pos):]
                    node.set("{http://www.w3.org/XML/1998/namespace}space", "preserve")
                pos = end
            changed = True
    return etree.tostring(doc,xml_declaration=True,encoding="UTF-8",standalone=True) if changed else data

def transform(data, label, depth=0):
    if data.startswith(b"SQLite format 3\0"):
        return database(data,label)
    if data.startswith(b"PK\x03\x04") and depth < 6:
        try:
            with zipfile.ZipFile(io.BytesIO(data)) as original:
                assert sum(x.file_size for x in original.infolist()) < 512*1024*1024, label
                entries = [(info,original.read(info)) for info in original.infolist()]
            updated = {}
            # Stored attachments must be rewritten before their database hashes.
            for info, payload in sorted(entries,key=lambda pair:pair[0].filename.endswith(".db")):
                if info.filename.endswith(".xml") and b"wordprocessingml" in payload:
                    result = word_xml(payload)
                else:
                    result = transform(payload,label+"!"+info.filename,depth+1)
                updated[info.filename] = remember(payload,result)
            if all(updated[info.filename] == payload for info,payload in entries):
                return data
            out = io.BytesIO()
            with zipfile.ZipFile(out,"w") as archive:
                for info,payload in entries:
                    archive.writestr(info,updated[info.filename])
            STATS["archives"] += 1
            return out.getvalue()
        except zipfile.BadZipFile:
            return data
    if b"\x00" in data[:200] and not data.startswith((b"\xff\xfe",b"\xfe\xff")):
        return data
    encoding = "utf-16" if data.startswith((b"\xff\xfe",b"\xfe\xff")) else "utf-8-sig" if data.startswith(b"\xef\xbb\xbf") else "utf-8"
    try:
        original = data.decode(encoding)
        changed = json_text(original)
        return changed.encode(encoding) if changed != original else data
    except UnicodeError:
        return data

def candidates():
    excluded = {".git","runtime","__pycache__","obj"}
    return [p for p in ROOT.rglob("*") if p.is_file() and not excluded.intersection(p.relative_to(ROOT).parts)
            and p.suffix.lower() not in {".exe",".dll",".pdb",".png",".jpg",".ico",".pyc"}
            and p.name not in {"KII-Windows-x64.zip","KiiContour-Windows-x64.zip"}]

if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--apply",action="store_true")
    args = parser.parse_args()
    paths = sorted(candidates(),key=lambda p:p.suffix==".db")
    for path in paths:
        old = path.read_bytes()
        new = transform(old,str(path.relative_to(ROOT)))
        if new == old:
            continue
        remember(old,new)
        STATS["changed_files"].append(str(path.relative_to(ROOT)))
        print(("Updated " if args.apply else "Would update ")+str(path.relative_to(ROOT)),flush=True)
        if args.apply:
            temp = path.with_name(path.name+".personnel.tmp")
            temp.write_bytes(new)
            temp.replace(path)
    report = ROOT/("test-results/personnel-replacement-report.json" if args.apply else "test-results/personnel-remaining-check.json")
    report.write_text(json.dumps(STATS,ensure_ascii=False,indent=2),encoding="utf-8")
    print(json.dumps({"files":len(STATS["changed_files"]),"database_rows":STATS["database_rows"],"archives":STATS["archives"]}),flush=True)
