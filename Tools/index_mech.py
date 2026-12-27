"""Audit a preserved asset pack or device transfer and build an offline search index."""
from collections import Counter
from pathlib import Path
import gzip
import hashlib
import json
import sqlite3
import sys
from preserve_archive import safe, encode, write, file_sha


def build(root):
    def get(rel):
        return json.loads((root / rel).read_bytes())

    def table(name):
        return get('Tables/' + name + '.json')

    def verify(file, digest):
        if file_sha(file) != digest:
            raise ValueError(f'Digest mismatch at {file}')

    out = root / 'Index'
    out.mkdir(exist_ok=True)
    raw = get('Assets.json')
    report = get('Report.json')
    tables = get('Tables.json')
    decoded = [json.loads(s) for s in (root / 'Decoded/Files.jsonl').read_bytes().splitlines()]
    with gzip.open(root / 'UnityObjects.jsonl.gz') as f:
        bundles = [json.loads(x) for x in f]
    if report['containerErrors'] or report['rawOnlyTables']:
        raise ValueError('Inspect the snapshot report first')
    for item in raw:
        verify(root / 'Raw' / safe(item['apk']) / safe(item['path']), item['sha256'])
    for record in decoded:
        verify(root / 'Decoded' / safe(record['path']), record['sha256'])
    for name, meta in tables.items():
        verify(root / 'Blocks' / (name + '.bin'), meta['sha256'])
        if len(table(name)) != meta['rows']:
            raise ValueError('Row count mismatch in ' + name)
    print(f'Confirmed {len(raw)} raw assets, {len(decoded)} derived files and {len(tables)} table blocks', flush=True)
    # Keep everything searchable, even if it has no obvious Mech-specific filename.
    connection = sqlite3.connect(':memory:')
    connection.executescript("""
        CREATE TABLE source(apk TEXT, path TEXT, bytes INTEGER, sha256 TEXT, PRIMARY KEY(apk,path));
        CREATE TABLE bundle(key TEXT PRIMARY KEY, sha256 TEXT, catalog TEXT);
        CREATE TABLE derived(bundle TEXT, kind TEXT, object_id TEXT, label TEXT, path TEXT PRIMARY KEY, sha256 TEXT);
        CREATE TABLE config(table_name TEXT, row_number INTEGER, record_id TEXT, data TEXT, PRIMARY KEY(table_name,row_number));
        CREATE INDEX record_lookup ON config(table_name,record_id);
        CREATE INDEX derived_lookup ON derived(bundle,kind);
    """)
    connection.executemany('INSERT INTO source VALUES(:apk,:path,:size,:sha256)', raw)
    connection.executemany('INSERT INTO bundle VALUES(?,?,?)',
        ((r['key'], r['sha256'], json.dumps(r, ensure_ascii=True)) for r in bundles))
    connection.executemany('INSERT INTO derived VALUES(:bundle,:kind,:id,:label,:path,:sha256)', decoded)
    for name in sorted(tables):
        content = table(name)
        records = list(content.items()) if isinstance(content, dict) else [(r.get('id', r.get('Id', r.get('ID', ''))), r) for r in content]
        connection.executemany('INSERT INTO config VALUES(?,?,?,?)',
            ((name, i, str(key), json.dumps(row, ensure_ascii=True))
             for i, (key, row) in enumerate(records)))
    connection.commit()
    total = connection.execute('SELECT count(*) FROM config').fetchone()[0]
    assert connection.execute('PRAGMA integrity_check').fetchone() == ('ok',)
    # Freeze a complete copy only after success, never replace a user's existing index.
    db = out / 'Archive.sqlite'
    if db.exists():
        with sqlite3.connect(db.resolve().as_uri()+'?mode=ro', uri=True) as old:
            assert old.execute('PRAGMA integrity_check').fetchone() == ('ok',)
            for key in ('config', 'source', 'bundle', 'derived'):
                sql = f'SELECT count(*) FROM {key}'
                assert old.execute(sql).fetchone() == connection.execute(sql).fetchone()
    else:
        write(db, connection.serialize())
    connection.close()

    def rows(name, ids):
        return [r for r in table(name) if r.get('id', r.get('Id')) in ids]

    names = sorted(t for t in tables if 'mech' in t.lower())
    rules = {r['id'] for r in table('MechRule')}
    games = [g for g in table('GameRule') if g['id'] in rules or g['gameMode'] in (37,38,43,44,47)]
    maps = {m['id']: m for m in table('Map')}
    active = {g['id'] for g in games}
    modes = {g['gameMode'] for g in games}
    suits = {s['id'] for s in table('Mech')}
    load = table('MechLevel')
    weapons = {r['unlockWeapon'] for r in load} | {r['id'] for r in table('MechWeapon')}
    skills = {r['unlockSkill'] for r in load} | {r['id'] for r in table('MechSkill')}
    melee = {r['unlockMelee'] for r in load}
    equipment = (weapons | skills | melee) - {0}
    grenades = {r['grenade'] for r in rows('Cannon', weapons)}
    gear = {n: rows(n, equipment | grenades) for n in
            ('Gun','AudioGun','Cannon','Grenade','Rocket','Melee','Battery','Mine','Shield')}
    materials = {r.get('id', r.get('itemId')) for k in ('MechMaterial','MechExpBag','MechBox') for r in table(k)}
    gear['Shop'] = [r for r in table('Shop') if r.get('mech') in (12,14) or r['itemId'] in equipment | materials]
    gear['Item'] = rows('Item', equipment | materials | {r['itemId'] for r in gear['Shop']})
    gear['Role'] = rows('Role', suits)
    gear['GameMode'] = rows('GameMode', modes)
    gear['Map'] = [maps[i] for i in sorted({g['mapId'] for g in games})]
    gear['GameRule'] = games
    for name, records in gear.items():
        write(out / 'Linked' / (name + '.json'), encode(records))
    def related(name):
        return [b['key'] for b in bundles if name and name.lower() in b['key'].lower()]
    bodies = {}
    for role in gear['Role']:
        key = role['tp']
        if not key or key in bodies:
            continue
        matches = [r for r in bundles if key.lower() in str(r).lower()]
        bodies[key] = dict(referenceBundles=[r['key'] for r in matches],
                           referencesWithMeshes=[r['key'] for r in matches if r.get('Mesh')])
    story = [s for s in table('StorySection') if set(s.get('mechIds', [])) & suits or
             s['id'] // 100 in (106,107,116,117,126,127)]
    nest = {i for r in story for i in r['nestIds']}
    for _ in range(10):
        nests = rows('PveNest', nest)
        hatch = rows('HatchPoint', {i for r in nests for i in r['hatchId']})
        actors = {i for r in hatch for i in r['monsterIds']}
        actors.update(i for r in rows('ChallengeMonster', actors) for i in r['dataID'])
        monsters = rows('ChallengeMonster', actors)
        abilities = rows('MonsterSkill', {i for r in monsters for i in r['skillId']})
        expanded = nest | {r['damage'] for r in abilities if r['type'] == 28}
        if expanded == nest:
            break
        nest = expanded
    explosions = {r['damage'] for r in abilities if r['type'] != 28}
    write(out / 'Linked' / 'RaidEffects.json', encode(rows('Grenade', explosions)))
    for name, records in zip(('StorySection','PveNest','HatchPoint','ChallengeMonster','MonsterSkill'),
                              (story,nests,hatch,monsters,abilities)):
        write(out / 'Linked' / (name + '.json'), encode(records))
    identity = {'sha256':report['sha256']} if report.get('sha256') else {
        'verifiedManifestSha256':file_sha(root/'Verified.json'),
        'excludedFromGame':[r['name'] for r in get('Verified.json') if not r.get('crcMatch')]}
    main = dict(**identity, tables={t:tables[t]['rows'] for t in names},
        mechRecords=sorted(suits), pvp=[g['id'] for g in games if g['gameMode']!=47],
        dragon=[g['id'] for g in games if g['id'] in (20301,20302,20303)],
        otherMode47=[g['id'] for g in games if g['gameMode']==47 and g['id'] not in (20301,20302,20303)],
        unmatchedMechRules=sorted(rules-active), story=[r['id'] for r in story], bodies=bodies,
        verified=dict(raw=len(raw), blocks=len(tables), derived=len(decoded), tableRows=total, containers=len(bundles),
            derivedExtensions=dict(Counter(Path(r['path']).suffix for r in decoded))))
    main['mapScenes'] = {r['id']: r.get('scene',r.get('resource','')) for r in gear['Map']}
    main['sceneBundles'] = sorted(set(related('scene/mech') + related('scene/jijia') + related('scene/pve_mech')))
    write(out / 'MechIndex.json', encode(main))
    write(out / 'Archive.sha256', (file_sha(db)+'  Archive.sqlite\n').encode())
    print(main['verified'],len(story),len(monsters),len(abilities),flush=True)


if __name__ == '__main__':
    build(Path(sys.argv[1]))
