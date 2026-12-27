"""Retain prefab/scene structure including object IDs, transforms, colliders and effect settings."""
from collections import Counter
from pathlib import Path
import base64, gzip, json, sys
import UnityPy
from preserve_archive import safe, write, sha, encode


def export(snapshot):
    out = snapshot / 'Components'
    base = snapshot / 'Raw'
    bundles = next(base.glob('*/assets/bundles'))
    player = next(base.glob('*/assets/bin/Data/data.unity3d'), None)
    keys = set((snapshot / 'MechCandidates.txt').read_text('utf8').splitlines())
    with (snapshot / 'Decoded' / 'Files.jsonl').open(encoding='utf8') as f:
        keys.update(json.loads(line)['bundle'] for line in f)
    # These types have their own exports in Decoded. Their exact serialized bytes remain in Raw.
    exported = set(json.loads((snapshot / 'Decoded' / 'Report.json').read_bytes())['categories'])
    kinds = Counter()
    raw = Counter()
    report = []
    for j, key in enumerate(sorted(keys)):
        file = player if key == '@app/data.unity3d' else bundles / safe(key)
        if file is None or not file.is_file():
            continue
        env = UnityPy.load(file.read_bytes())
        entries = []
        for obj in env.objects:
            kind = obj.type.name
            if kind in exported:
                continue
            kinds[kind] += 1
            item = dict(kind=kind, pathID=str(obj.path_id), file=obj.assets_file.name)
            try:
                item['data'] = obj.read_typetree()
                line = json.dumps(item, separators=(',',':'), default=lambda b:list(b))
            except Exception:
                raw[kind] += 1
                item.pop('data',None)
                item['base64'] = base64.b64encode(obj.get_raw_data()).decode('ascii')
                line = json.dumps(item, separators=(',',':'))
            entries.append(line)
        if entries:
            payload = gzip.compress(('\n'.join(entries)+'\n').encode(), compresslevel=3, mtime=0)
            rel = safe(key+'.jsonl.gz')
            write(out / rel, payload)
            report.append(dict(key=key, file=rel.as_posix(), sha256=sha(payload), objects=len(entries)))
        del env
        if j % 400 == 0:
            print(j, sum(kinds.values()), flush=True)
    write(out / 'Files.json', encode(report))
    write(out / 'Report.json', encode(dict(bundles=len(report), objects=sum(kinds.values()), kinds=dict(kinds), raw=dict(raw))))
    print(len(report), sum(kinds.values()), dict(raw))


if __name__ == '__main__':
    export(Path(sys.argv[1]))
