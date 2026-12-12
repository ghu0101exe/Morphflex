"""Rebase MORPHFLEX-owned metadata after an offline same-volume runtime move."""

import argparse
import json
import os
import sqlite3
import sys
from pathlib import Path


def relocate(previous: Path, current: Path):
    database = current / 'data' / 'morphflex.db'
    if previous.exists() or not database.is_file():
        raise ValueError('Expected one relocated runtime and its existing database.')

    def rebase(value):
        if not isinstance(value, str) or not os.path.isabs(value):
            return value
        try:
            relative = Path(value).relative_to(previous)
        except ValueError:
            return value
        return str(current / relative)

    originals = {}
    updates = []
    deployment_root = current / 'backups' / 'assets'
    for journal in deployment_root.glob('*/*/deployment.json'):
        original = journal.read_bytes()
        record = json.loads(original)
        preview = record['preview']
        moved = rebase(preview['path'])
        if moved != preview['path']:
            preview['path'] = moved
            originals[journal] = original
            updates.append((journal, json.dumps(record, ensure_ascii=False).encode('utf-8')))

    def replace(path, content):
        pending = path.with_suffix('.relocation-pending')
        with pending.open('xb') as writer:
            writer.write(content)
        pending.replace(path)

    changed = []
    with sqlite3.connect(database.as_uri() + '?mode=rw', uri=True) as db:
        try:
            db.execute('BEGIN IMMEDIATE')
            if db.execute('PRAGMA user_version').fetchone()[0] != 1:
                raise ValueError('Unsupported registry version.')
            if db.execute('SELECT 1 FROM sessions WHERE active=1 LIMIT 1').fetchone():
                raise ValueError('A managed session is still active.')
            counts = {}
            for table, field in (('seats', 'workingDirectory'), ('sessions', 'projectPath')):
                rows = [(row_id, json.loads(body)) for row_id, body in db.execute(f'SELECT id,json FROM {table}')]
                counts[table] = len(rows)
                for row_id, row in rows:
                    original = row.get(field)
                    moved = rebase(original)
                    if moved != original:
                        row[field] = moved
                        db.execute(f'UPDATE {table} SET json=? WHERE id=?', (json.dumps(row, ensure_ascii=False), row_id))
            if db.execute('PRAGMA integrity_check').fetchone()[0] != 'ok' or db.execute('PRAGMA foreign_key_check').fetchone():
                raise ValueError('Relocated registry failed integrity checks.')
            for path, content in updates:
                replace(path, content)
                changed.append(path)
            db.commit()
        except Exception:
            db.rollback()
            for path in reversed(changed):
                replace(path, originals[path])
            raise

    return {**counts, 'deploymentRecordsRebased': len(changed)}


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('previous', type=Path)
    parser.add_argument('current', type=Path)
    args = parser.parse_args()
    try:
        print(json.dumps(relocate(args.previous, args.current)))
    except Exception:
        print('Runtime metadata relocation failed. Review the local database and migration preconditions.', file=sys.stderr)
        sys.exit(1)
