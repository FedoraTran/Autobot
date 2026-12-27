"""Import read-only Collect-MechResources snapshots. Never replace earlier files."""
from collections import Counter
from pathlib import Path
import gzip, json, re, sys, tarfile, zlib
import UnityPy
from preserve_archive import encode, file_sha, sha, safe, write
from read_tables import blocks, Table

def game_archive(root):
    version = root.parent.name
    ident = {'4.9.18':'623b07716849748b','3.57.3':'dadec045249aaead'}[version]
    return root.parents[2] / ('Mech-' + version) / ident

def read_configs(env, root, name, tables, errors):
    obj = next(o.read() for o in env.objects if o.type.name == 'TextAsset')
    block = obj.m_Script.encode('utf8', 'surrogateescape')
    write(root / 'Configs' / (name + '.bin'), block)
    for label, _, part in blocks(block):
        key = label.removesuffix('Mgr')
        safe(key)
        write(root / 'Blocks' / (key + '.bin'), part)
        try:
            rows = Table(part).rows()
        except Exception as ex:
            errors[key] = str(ex)[:180]
            continue
        write(root / 'Tables' / (key + '.json'), encode(rows))
        tables[key] = dict(source=name, rows=len(rows), sha256=sha(part))

def audit(root):
    if root.parent.name == 'Transfers':
        base = root.parents[1]
        published = []
        for manifest in [base/'manifest.dat', base/'LiveUpdates'/'hotfixed.dat']:
            published.extend(json.loads(manifest.read_bytes())['bundleInfos'])
        with gzip.open(base/'UnityObjects.jsonl.gz', 'rb') as index:
            old = {r['key']: r['sha256'] for r in map(json.loads, index)}
    else:
        base = game_archive(root)
        manifest = next(base.glob('Raw/*/assets/bundles/manifest.dat'))
        published = json.loads(manifest.read_bytes())['bundleInfos']
        old = {r['path'][15:]:r['sha256'] for r in json.loads((base/'Assets.json').read_bytes())
               if r['path'].startswith('assets/bundles/')}
    by_cache = {(r['filename'].split('/')[-1],r['hash']):r for r in published}
    selected = set((root/'Selected.txt').read_text('utf-8-sig').splitlines())
    verified, objects, assets, candidates = [], [], [], []
    tables, errors = {}, {}
    found = set()
    for archive in sorted(root.glob('Assets-*.tar')):
        with tarfile.open(archive, 'r:') as transfer:
            for member in transfer:
                path = member.name.removeprefix('./')
                if (not member.isfile() or path not in selected or path in found or '..' in path
                    or not re.fullmatch('[a-zA-Z0-9_][a-zA-Z0-9_./-]*', path)):
                    raise ValueError('Unexpected transfer entry: ' + path)
                data = transfer.extractfile(member).read()
                found.add(path)
                entry = None
                cached = path.endswith('/__data')
                if cached:
                    leaf, cache_id, _ = path.split('/')
                    entry = by_cache.get((leaf, cache_id))
                    key = entry['filename'] if entry else 'unmapped/' + leaf + '/' + cache_id
                else:
                    key = path
                dest = root/'Raw'/'Device'/'assets'/'bundles'/safe(key)
                if (root/'Raw').resolve() not in dest.resolve().parents:
                    raise ValueError(path)
                write(dest, data)
                digest = sha(data)
                if file_sha(dest) != digest:
                    raise ValueError('Hash mismatch: ' + path)
                status = 'new' if key not in old else ('identical' if digest == old[key] else 'updated')
                row = dict(name=key, sha256=digest, size=len(data), status=status,
                           unityFS=data.startswith(b'UnityFS\0'), cachePath=path if cached else None)
                verified.append(row)
                assets.append(dict(apk='Device', path='assets/bundles/'+key, size=len(data), sha256=digest))
                if not row['unityFS']:
                    continue
                rec = dict(key=key, size=len(data), sha256=digest)
                try:
                    env = UnityPy.load(data)
                    if entry:
                        bundle = next(iter(env.files.values()))
                        crc = 0
                        for f in bundle.files.values():
                            crc = zlib.crc32(getattr(f,'reader',f).bytes, crc)
                        row.update(crc=crc, manifestHash=entry['hash'], expectedCrc=entry['crc'],
                                   expectedSize=entry['fileSize'], crcMatch=crc==entry['crc'],
                                   sizeMatch=len(data)==entry['fileSize'])
                    for obj in env.objects:
                        kind = obj.type.name
                        if kind not in ('Mesh','Texture2D','GameObject','AnimationClip','AudioClip','Material',
                                        'Shader','Sprite','TextAsset','Avatar','AnimatorController','MonoScript'):
                            continue
                        try:
                            label = obj.peek_name()
                        except Exception:
                            continue
                        if label:
                            rec.setdefault(kind, []).append(label)
                    candidates.append(key)
                    if key in ('configsde','configsde2','configsde3'):
                        read_configs(env, root, key, tables, errors)
                    del env
                except OSError:
                    raise
                except Exception as ex:
                    rec['error'] = str(ex)[:180]
                objects.append(rec)
    if found != selected:
        raise ValueError('Incomplete transfer: ' + str(sorted(selected-found)[:10]))
    write(root/'Assets.json', encode(assets))
    write(root/'Tables.json', encode(tables))
    write(root/'UnityObjects.jsonl.gz',gzip.compress(b''.join((json.dumps(r)+'\n').encode() for r in objects),mtime=0))
    write(root/'MechCandidates.txt', ('\n'.join(sorted(candidates))+'\n').encode())
    write(root/'Verified.json', encode(verified))
    report = dict(verifiedAssets=len(verified), containers=len(objects), tables=len(tables),
                  containerErrors={r['key']:r['error'] for r in objects if 'error' in r}, rawOnlyTables=errors,
                  files=dict(Counter(r['status'] for r in verified)),
                  matchingCrc=sum(bool(r.get('crcMatch')) for r in verified),
                  matchingSize=sum(bool(r.get('sizeMatch')) for r in verified),
                  bodies=[r['name'] for r in verified if r['name'].startswith('model/tpsrole/rw_') and r.get('crcMatch')])
    write(root/'Report.json', encode(report))
    print(root, str(report)[:850], flush=True)

if __name__ == '__main__':
    for folder in sys.argv[1:]:
        audit(Path(folder).resolve())
