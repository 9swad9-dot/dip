"""Remove obsolete presentation labels without changing records or assessments."""
import argparse
import importlib.util
import json
from pathlib import Path
import re

ROOT=Path(__file__).resolve().parents[1]
spec=importlib.util.spec_from_file_location("offline_rewriter",Path(__file__).with_name("replace-personnel.py"))
rewrite=importlib.util.module_from_spec(spec)
spec.loader.exec_module(rewrite)
REPLACEMENTS={
    "Демонстрационная запись для знакомства с процессом управления КИИ.":"",
    "Демонстрационный актив":"",
    "Созданы демонстрационные данные":"Созданы записи",
    "Демонстрационное обоснование. Замените результатами обследования объекта.":"Требуется обоснование по результатам обследования объекта.",
    "По решению демонстрационной комиссии":"По решению комиссии",
    "Демонстрационная оценка; требуется подтверждение документами.":"Требуется подтверждение документами.",
    "Демонстрационная задача. Уточните мероприятия, срок и результат выполнения.":"Уточните мероприятия, срок и результат выполнения.",
    "Демонстрационный шаблон заменён пакетом":"Шаблон заменён нормативным пакетом",
    "ДЕМО-":"",
}
rewrite.PATTERNS=[(re.compile(re.escape(old),re.I),new) for old,new in REPLACEMENTS.items()]
rewrite.NEEDLES=tuple({v.casefold() for old in REPLACEMENTS for form in (old,old.lower(),old.upper()) for v in (form,json.dumps(form,ensure_ascii=True)[1:-1])})

def run(apply=False):
    data=ROOT/"release/KII/data"
    paths=[p for p in data.rglob("*") if p.is_file()]
    historical_document=ROOT/"test-results/ui-act.docx"
    if historical_document.exists():paths.append(historical_document)
    for path in sorted(paths,key=lambda p:p.suffix==".db"):
        old=path.read_bytes()
        new=rewrite.transform(old,str(path.relative_to(ROOT)))
        if new==old:continue
        rewrite.remember(old,new)
        rewrite.STATS["changed_files"].append(str(path.relative_to(ROOT)))
        print(("Updated " if apply else "Would update ")+str(path.relative_to(ROOT)),flush=True)
        if apply:
            temp=path.with_name(path.name+".labels.tmp")
            temp.write_bytes(new)
            temp.replace(path)
    report=ROOT/("test-results/labels-replacement-report.json" if apply else "test-results/labels-remaining-check.json")
    report.write_text(json.dumps(rewrite.STATS,ensure_ascii=False,indent=2),encoding="utf-8")
    print(json.dumps({"files":len(rewrite.STATS["changed_files"]),"database_rows":rewrite.STATS["database_rows"],"archives":rewrite.STATS["archives"]}),flush=True)

if __name__=="__main__":
    parser=argparse.ArgumentParser();parser.add_argument("--apply",action="store_true")
    run(parser.parse_args().apply)
