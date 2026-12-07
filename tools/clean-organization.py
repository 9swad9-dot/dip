"""Explicit, backed-up cleanup of one organization in a closed desktop workspace."""
import argparse
import hashlib
import json
import re
import shutil
import sqlite3
import tempfile
import sys
import uuid
import zipfile
from collections import Counter
from contextlib import closing
from datetime import datetime
from pathlib import Path


def key(value):
    return re.sub(r'[\s"«»„“”]+', '', value).casefold()


def strings(value):
    if isinstance(value, str):
        yield value
    elif isinstance(value, dict):
        for item in value.values():
            yield from strings(item)
    elif isinstance(value, list):
        for item in value:
            yield from strings(item)


def references(record):
    fields = record.get('Fields', {})
    yield record.get('ObjectId', '')
    yield from fields.get('processIds', '').split(',')
    for name in ('sourceId', 'categoryProcessId', 'latestCompletedCategoryId'):
        yield fields.get(name, '')
    for scenario in record.get('Scenarios', []):
        yield scenario.get('AssetId', '')
    for link in record.get('Links', []):
        yield link.get('TargetId', '')


def paths(value):
    if isinstance(value, dict):
        if isinstance(value.get('RelativePath'), str):
            yield value['RelativePath']
        for item in value.values():
            yield from paths(item)
    elif isinstance(value, list):
        for item in value:
            yield from paths(item)


def within(path, root):
    full = path.resolve()
    if not full.is_relative_to(root.resolve()) or full == root.resolve():
        raise ValueError('Path leaves intended workspace: '+str(path))
    return full


def read_database(db):
    records = {row[0]: (row[1], json.loads(row[1])) for row in db.execute('select id,payload from records')}
    audits = list(db.execute('select id,record_id,module,name,action,author,date,details from audit'))
    settings = dict(db.execute('select key,value from settings'))
    return records, audits, settings


def plan(workspace, organization_id, expected_name):
    workspace = workspace.resolve()
    with closing(sqlite3.connect((workspace/'workspace.db').as_uri()+'?mode=ro', uri=True)) as db:
        if db.execute('pragma quick_check').fetchone()[0] != 'ok':
            raise ValueError('Database integrity check failed')
        records, audits, settings = read_database(db)
    if organization_id not in records:
        raise ValueError('Organization not found')
    organization = records[organization_id][1]
    if organization['Module'] != 'organizations' or key(organization['Name']) != key(expected_name):
        raise ValueError('Organization identity does not match the explicitly requested name')
    removed = {organization_id}
    removed.update(id for id, (_, r) in records.items() if r.get('OrganizationId') == organization_id or (r['Module'] not in ('catalogs', 'organizations') and not r.get('OrganizationId') and key(r.get('Organization', '')) == key(expected_name)))
    while True:
        additions = {id for id, (_, r) in records.items() if id not in removed and any(ref in removed for ref in references(r)) and not r.get('OrganizationId')}
        if not additions:
            break
        removed.update(additions)
    conflicts = [id for id, (_, r) in records.items() if id not in removed and any(ref in removed for ref in references(r))]
    if conflicts:
        raise ValueError('Foreign-organization links require review before cleanup: '+', '.join(conflicts))
    def contains_target(value):
        return any(text in removed or key(expected_name) in key(text) for text in strings(value))
    removed_audit = []
    kept_audit = []
    for audit in audits:
        try:
            details = json.loads(audit[7])
        except (json.JSONDecodeError, TypeError):
            details = audit[7]
        if audit[1] in removed or contains_target([audit[3], audit[4], details]):
            removed_audit.append(audit[0])
        else:
            kept_audit.append(details)
    kept_paths = {path for id, (_, r) in records.items() if id not in removed for path in paths(r)}
    kept_paths.update(path for audit in kept_audit for path in paths(audit))
    removed_paths = {path for id in removed for path in paths(records[id][1])} - kept_paths
    files = []
    for relative in removed_paths:
        path = within(workspace/relative, workspace/'files')
        if path.is_file():
            files.append(path)
    old_archives = []
    # Inspect archived databases without extracting any archive-controlled path.
    for archive in workspace.rglob('*.zip'):
        affected = False
        with zipfile.ZipFile(archive) as z:
            for entry in z.infolist():
                if entry.filename.lower().endswith('.db'):
                    with tempfile.NamedTemporaryFile(prefix='kii-cleanup-scan-', suffix='.db', delete=False) as handle:
                        copy = Path(handle.name)
                    try:
                        copy.write_bytes(z.read(entry))
                        with closing(sqlite3.connect(copy.resolve().as_uri()+'?mode=ro', uri=True)) as old:
                            tables = {r[0] for r in old.execute("select name from sqlite_master where type='table'")}
                            if 'records' in tables:
                                affected = any(contains_target(json.loads(r[0])) for r in old.execute('select payload from records'))
                            if not affected and 'settings' in tables:
                                affected = any(contains_target(r[0]) for r in old.execute('select value from settings'))
                    finally:
                        copy.unlink(missing_ok=True)
                if affected:
                    break
        if affected:
            old_archives.append(within(archive, workspace))
    remaining = [r for id, (_, r) in records.items() if r['Module'] == 'organizations' and id not in removed]
    active = [r for r in remaining if r.get('Status') == 'Активен']
    preferred = next((r for r in active if r['Id'] == settings.get('defaultOrganizationId')), active[0] if active else None)
    updates = {}
    for setting in ('defaultOrganizationId', 'activeOrganizationId'):
        if settings.get(setting) in removed:
            updates[setting] = preferred['Id'] if preferred else ''
    if key(expected_name) in key(settings.get('organization', '')):
        updates['organization'] = preferred['Name'] if preferred else ''
    drop_settings = [name for name, value in settings.items() if name not in updates and contains_target(value)]
    report = dict(OrganizationId=organization_id, OrganizationName=organization['Name'],
                  RemovedRecords=len(removed), RemovedByModule=dict(Counter(records[id][1]['Module'] for id in removed)),
                  RemovedAuditRows=len(removed_audit), RemovedAttachments=len(files), RemovedOldBackups=len(old_archives),
                  RemainingOrganizations=len(remaining), SharedCatalogsPreserved=sum(r['Module']=='catalogs' for id, (_, r) in records.items() if id not in removed),
                  Files=[str(p.relative_to(workspace)) for p in files+old_archives], SettingsUpdated=updates)
    return dict(records=records, removed=removed, removed_audit=removed_audit, files=files+old_archives,
                updates=updates, drop_settings=drop_settings, report=report)


def execute(workspace, organization_id, expected_name, backup_path, report_path, apply=False):
    workspace, backup_path, report_path = workspace.resolve(), backup_path.resolve(), report_path.resolve()
    if backup_path.is_relative_to(workspace) or report_path.is_relative_to(workspace):
        raise ValueError('Recovery copy and report must be outside the active workspace')
    prepared = plan(workspace, organization_id, expected_name)
    if not apply:
        return prepared['report']
    if backup_path.exists():
        raise ValueError('Recovery copy already exists; choose a fresh path')
    history_path = backup_path.with_stem(backup_path.stem+'-history')
    if history_path.exists():
        raise ValueError('History recovery copy already exists; choose a fresh path')
    original_hash = hashlib.sha256((workspace/'workspace.db').read_bytes()).hexdigest()
    backup_path.parent.mkdir(parents=True, exist_ok=True)
    with zipfile.ZipFile(backup_path, 'x', compression=zipfile.ZIP_DEFLATED) as archive:
        archive.writestr('manifest.json', json.dumps(dict(Application='Kii.Desktop', Version=1, Created=datetime.now().isoformat(), Records=len(prepared['records']))))
        for file in workspace.rglob('*'):
            if file.is_file() and (file == workspace/'workspace.db' or file.parent == workspace/'files'):
                archive.write(file, file.relative_to(workspace).as_posix())
    with zipfile.ZipFile(history_path, 'x', compression=zipfile.ZIP_DEFLATED) as archive:
        for file in workspace.rglob('*.zip'):
            archive.write(file, file.relative_to(workspace).as_posix())
    with zipfile.ZipFile(backup_path) as archive:
        if archive.testzip() is not None:
            raise ValueError('Recovery archive failed verification')
    if hashlib.sha256((workspace/'workspace.db').read_bytes()).hexdigest() != original_hash:
        raise ValueError('Workspace changed during preparation; repeat the review')
    stage = backup_path.parent/('cleanup-stage-'+uuid.uuid4().hex)
    stage.mkdir()
    moved = []
    with closing(sqlite3.connect(workspace/'workspace.db', isolation_level=None)) as db:
        db.execute('pragma secure_delete=on')
        db.execute('begin immediate')
        try:
            for source in prepared['files']:
                destination = stage/source.relative_to(workspace)
                destination.parent.mkdir(parents=True, exist_ok=True)
                shutil.move(source, destination)
                moved.append((source, destination))
            db.executemany('delete from records where id=?', ((id,) for id in prepared['removed']))
            db.executemany('delete from audit where id=?', ((id,) for id in prepared['removed_audit']))
            db.executemany('delete from settings where key=?', ((name,) for name in prepared['drop_settings']))
            db.executemany('insert into settings(key,value) values(?,?) on conflict(key) do update set value=excluded.value', prepared['updates'].items())
            for id, (original, _) in prepared['records'].items():
                if id not in prepared['removed'] and db.execute('select payload from records where id=?', (id,)).fetchone()[0] != original:
                    raise ValueError('Unrelated record was modified')
            db.execute('commit')
        except Exception:
            db.execute('rollback')
            for source, destination in reversed(moved):
                source.parent.mkdir(parents=True, exist_ok=True)
                shutil.move(destination, source)
            raise
        db.execute('vacuum')
        if db.execute('pragma quick_check').fetchone()[0] != 'ok':
            raise ValueError('Final integrity check failed; recovery archive is available')
    for _, file in moved:
        within(file, stage).unlink()
    for folder in sorted(stage.rglob('*'), key=lambda p: len(p.parts), reverse=True):
        if folder.is_dir():
            folder.rmdir()
    stage.rmdir()
    report = prepared['report'] | dict(Applied=True, RecoveryArchive=str(backup_path), RecoveryArchiveSHA256=hashlib.sha256(backup_path.read_bytes()).hexdigest(), OldHistoryRecoveryArchive=str(history_path), UnrelatedRecordBytesPreserved=True, DatabaseIntegrity='ok')
    report_path.parent.mkdir(parents=True, exist_ok=True)
    report_path.write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding='utf-8')
    return report


if __name__ == '__main__':
    sys.stdout.reconfigure(encoding='utf-8')
    parser = argparse.ArgumentParser()
    parser.add_argument('--workspace', type=Path, required=True)
    parser.add_argument('--organization-id', required=True)
    parser.add_argument('--expect-name', required=True)
    parser.add_argument('--backup', type=Path, required=True)
    parser.add_argument('--report', type=Path, required=True)
    parser.add_argument('--apply', action='store_true')
    args = parser.parse_args()
    print(json.dumps(execute(args.workspace, args.organization_id, args.expect_name, args.backup, args.report, args.apply), ensure_ascii=False, indent=2))
