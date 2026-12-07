"""Exercise the cleanup against isolated two-organization workspaces."""
import importlib.util
import json
import sqlite3
import sys
import tempfile
import zipfile
from contextlib import closing
from pathlib import Path

base = Path(__file__).resolve().parent.parent
spec = importlib.util.spec_from_file_location('cleanup', base/'tools/clean-organization.py')
cleanup = importlib.util.module_from_spec(spec)
spec.loader.exec_module(cleanup)
root = base/'test-results/cleanup-tests'
root.mkdir(exist_ok=True)
run = Path(tempfile.mkdtemp(prefix='run-', dir=root))


def fixture(name):
    folder = run/name
    (folder/'files').mkdir(parents=True)
    (folder/'files'/('1'*32+'.bin')).write_bytes(b'A_ONLY attachment')
    (folder/'files'/('2'*32+'.bin')).write_bytes(b'Shared attachment')
    records = [
        dict(Id='a', Module='organizations', Name='АО Альфа', Status='Активен'),
        dict(Id='b', Module='organizations', Name='АО Бета', Status='Активен'),
        dict(Id='oa', Module='objects', Name='A_ONLY', OrganizationId='a'),
        dict(Id='ob', Module='objects', Name='B_ONLY', OrganizationId='b'),
        dict(Id='asset', Module='assets', Name='A_ONLY asset', OrganizationId='a', ObjectId='oa'),
        dict(Id='doca', Module='documents', Name='A_ONLY document', OrganizationId='a', ObjectId='oa', Attachments=[dict(RelativePath='files/'+'1'*32+'.bin'), dict(RelativePath='files/'+'2'*32+'.bin')]),
        dict(Id='docb', Module='documents', Name='B_ONLY document', OrganizationId='b', ObjectId='ob', Attachments=[dict(RelativePath='files/'+'2'*32+'.bin')]),
        dict(Id='task', Module='tasks', Name='A_ONLY unscoped child', Fields=dict(sourceId='oa')),
        dict(Id='catalog', Module='catalogs', Name='Shared legal reference'),
    ]
    with closing(sqlite3.connect(folder/'workspace.db')) as db:
        db.executescript('create table records(id text primary key,module text,payload text);create table settings(key text primary key,value text);create table audit(id integer primary key,record_id text,module text,name text,action text,author text,date text,details text);')
        for i, record in enumerate(records):
            payload=json.dumps(record, ensure_ascii=False)
            db.execute('insert into records values(?,?,?)',(record['Id'],record['Module'],payload))
            db.execute('insert into audit values(?,?,?,?,?,?,?,?)',(i+1,record['Id'],record['Module'],record['Name'],'Created','Specialist','2026-12-04',payload))
        db.executemany('insert into settings values(?,?)',[('activeOrganizationId','a'),('defaultOrganizationId','b'),('organization','АО Бета'),('appearanceTheme','Dark')])
        db.commit()
    (folder/'reference-backups').mkdir()
    with zipfile.ZipFile(folder/'reference-backups/with-a.zip','w') as archive:
        archive.write(folder/'workspace.db','workspace.db')
    return folder


results=[]
def test(name, action):
    action();results.append('PASS '+name);print(results[-1])
def check(ok):
    assert ok
def reject(action):
    try:action()
    except ValueError:return
    raise AssertionError('Expected rejection')


def cleanup_case():
    workspace=fixture('positive')
    with closing(sqlite3.connect(workspace/'workspace.db')) as db:
        before=dict(db.execute('select id,payload from records'))
    preview=cleanup.execute(workspace,'a','АО Альфа',run/'before.zip',run/'report.json')
    check(preview['RemovedRecords']==5 and preview['RemovedAttachments']==1 and preview['RemovedOldBackups']==1)
    report=cleanup.execute(workspace,'a','АО Альфа',run/'before.zip',run/'report.json',True)
    with closing(sqlite3.connect(workspace/'workspace.db')) as db:
        after=dict(db.execute('select id,payload from records'));settings=dict(db.execute('select key,value from settings'))
        check(set(after)=={'b','ob','docb','catalog'} and all(after[id]==before[id] for id in after))
        check(db.execute('select count(*) from audit').fetchone()[0]==4 and db.execute('pragma quick_check').fetchone()[0]=='ok')
    check(settings['activeOrganizationId']=='b' and settings['appearanceTheme']=='Dark')
    check(not (workspace/'files'/('1'*32+'.bin')).exists() and (workspace/'files'/('2'*32+'.bin')).exists())
    check(not (workspace/'reference-backups/with-a.zip').exists())
    with zipfile.ZipFile(run/'before.zip') as archive:
        check(archive.testzip() is None and json.loads(archive.read('manifest.json'))['Application']=='Kii.Desktop')
        check(set(archive.namelist())=={'workspace.db','manifest.json','files/'+'1'*32+'.bin','files/'+'2'*32+'.bin'})
    check((run/'before-history.zip').exists() and report['UnrelatedRecordBytesPreserved'])


test('Scoped cleanup preserves other organization bytes shared references and shared attachment',cleanup_case)

def identity_case():
    workspace=fixture('identity');original=(workspace/'workspace.db').read_bytes()
    reject(lambda:cleanup.execute(workspace,'a','АО Другая',run/'wrong.zip',run/'wrong.json',True))
    reject(lambda:cleanup.execute(workspace,'missing','АО Альфа',run/'missing.zip',run/'missing.json',True))
    reject(lambda:cleanup.execute(workspace,'a','АО Альфа',workspace/'backup.zip',run/'unsafe.json',True))
    check((workspace/'workspace.db').read_bytes()==original)


test('Identity and backup location mismatches fail before mutation',identity_case)

def conflict_case():
    workspace=fixture('conflict')
    with closing(sqlite3.connect(workspace/'workspace.db')) as db:
        r=json.loads(db.execute("select payload from records where id='ob'").fetchone()[0]);r['ObjectId']='oa'
        db.execute("update records set payload=? where id='ob'",(json.dumps(r),));db.commit()
    original=(workspace/'workspace.db').read_bytes()
    reject(lambda:cleanup.execute(workspace,'a','АО Альфа',run/'conflict.zip',run/'conflict.json',True))
    check((workspace/'workspace.db').read_bytes()==original)


test('Foreign organization dependencies prevent destructive cleanup',conflict_case)
(run/'results.txt').write_text('\n'.join(results),encoding='utf-8')
print('Artifacts:',run)
