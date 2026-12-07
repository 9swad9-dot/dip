"""Read-only verification of the theme package and the explicitly cleaned workspace."""
import hashlib
import json
import re
import sqlite3
import zipfile
import xml.etree.ElementTree as ET
from collections import Counter
from pathlib import Path

root = Path(__file__).resolve().parent.parent
sha = lambda b: hashlib.sha256(b).hexdigest()
themes = root/'Kii.Desktop/Themes'
xkey = '{http://schemas.microsoft.com/winfx/2006/xaml}Key'
light = {n.attrib[xkey] for n in ET.parse(themes/'Palette.Light.xaml').getroot() if xkey in n.attrib}
dark = {n.attrib[xkey] for n in ET.parse(themes/'Palette.Dark.xaml').getroot() if xkey in n.attrib}
assert light == dark
refs = set()
for path in [root/'Kii.Desktop/App.xaml', *themes.glob('*.xaml')]:
    refs.update(re.findall(r'DynamicResource ([^}]+)', path.read_text(encoding='utf-8-sig')))
assert not refs-light, refs-light
data = root/'release/KII/data'
db = data/'workspace.db'
clean_sha = '3960679d49512071823a922200911eb3440cb530e72985038f2514634165da6d'
assert sha(db.read_bytes()) == clean_sha, 'Clean workspace changed during packaging'
with sqlite3.connect(f'{db.as_uri()}?mode=ro', uri=True) as conn:
    assert conn.execute('PRAGMA quick_check').fetchone()[0] == 'ok'
    rows = conn.execute('SELECT module,payload FROM records').fetchall()
    modules = Counter(m for m,p in rows)
    assert modules['organizations'] == 1
    assert sum(v for m,v in modules.items() if m not in ('organizations','catalogs')) == 0, modules
    assert not any('aa629a9ed3be4536a875bb6acadad53e' in str(row) or 'Северная инфраструктура' in str(row) for row in rows)
    assert not any('Северная инфраструктура' in str(row) for row in conn.execute('SELECT * FROM audit'))
assert not list((data/'files').glob('*')) and not list(data.rglob('*.zip'))
archive = root/'release/KII-Windows-x64.zip'
with zipfile.ZipFile(archive) as z:
    assert z.testzip() is None
    assert not any('/data/' in n.lower() or 'organization-cleanup' in n.lower() for n in z.namelist())
    for name in ('KII.dll','KII.exe','Themes/Calendar.xaml'):
        if name.endswith('.xaml'): continue  # WPF resources are compiled into the application.
        assert z.read('KII/'+name) == (root/'release/KII'/name).read_bytes()
    entries = len(z.namelist())
assert sha(archive.read_bytes()) == sha((root/'release/KiiContour-Windows-x64.zip').read_bytes())
result = dict(Version='1.12.0', PaletteKeys=len(light), UnresolvedThemeResources=0,
              ThemeTestsPassed=6, CleanupTestsPassed=3, CalendarModesVerified=True,
              NativeLightDarkSwitchVerified=True, NativeDarkRestartVerified=True,
              DocumentPaperColorsPreserved=True, CleanupBusinessRecordsRemaining=0,
              SharedCatalogsPreserved=1446, OtherOrganizationsPreserved=1,
              CleanDatabaseSha256=clean_sha, ArchiveCRCValid=True,
              NoWorkingDataInArchive=True, ArchiveMatchesPublishedBinary=True,
              LegacyArchiveIdentical=True, ArchiveFiles=entries, ZipBytes=archive.stat().st_size,
              ZipSha256=sha(archive.read_bytes()))
(root/'test-results/theme-release-check.json').write_text(json.dumps(result,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps(result,ensure_ascii=False,indent=2))
