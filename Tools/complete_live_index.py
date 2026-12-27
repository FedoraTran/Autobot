"""Collect secondary Mech dependencies in their own folder without changing the initial export."""
import gzip, json, re, sys
from pathlib import Path
from import_live_combat import Library, PREFIX, PACK
from preserve_archive import safe, sha, file_sha, write, encode
from export_library import main as decode
from export_components import export

def words(obj):
    if isinstance(obj,str):
        for piece in re.split(r'[/,;\\]+',obj):
            if re.fullmatch('[a-zA-Z][a-zA-Z0-9_]{4,}',piece):
                yield piece.lower()
    elif isinstance(obj,dict):
        for v in obj.values():
            yield from words(v)
    elif isinstance(obj,list):
        for v in obj:
            yield from words(v)

def build(root):
    lib=Library(root)
    tables=lib.table_root/'Tables'
    linked=lib.table_root/'Index/Linked'
    if not linked.is_dir():
        raise ValueError('Run index_mech.py on the verified transfer first.')
    refs=set()
    for file in [*tables.glob('Mech*.json'),tables/'CabinEffect.json',*linked.glob('*.json')]:
        refs.update(words(json.loads(file.read_bytes())))
    for row in lib.table('GunEffect'):
        if row['id']==1:
            refs.update(words(row))
    query=re.compile(r'mech|jijia|cabin_|/rw_|/ui_rw/|^model/gun/(pve_mine|paodan_)|p_jj|p_jianong|p_jipao|p_huojian|lightspy|mainbattle|heavyshock|titan_fall|^sound/(challenge/dragon_|bgm/bgm_dragon)|dragonmode|yogda|^scene/pve_mech|^ui/images/.*/(icon_map_111_|icon_(skill|wp)_(3gatlin|6gatlin|cannon|howitzer|jijia))',re.I)
    manifests={**lib.meta,**lib.changes}
    selections=set()
    for k,row in manifests.items():
        if query.search(k) or k.rsplit('/',1)[-1] in refs or any(query.search(s) for s in row.get('assets',[])):
            selections.add(k)
    todo=list(selections)
    while todo:
        for dep in manifests.get(todo.pop(),{}).get('dependencies',[]):
            if dep not in selections:
                selections.add(dep)
                todo.append(dep)
    source={r['key']:r for r in map(json.loads,gzip.open(root/'UnityObjects.jsonl.gz','rb'))}
    existing=set((root/'MechCandidates.txt').read_text('utf8').splitlines())
    selections.update(existing)
    selections.update(k for k,r in source.items() if any(query.search(v) for kind in ('Mesh','Texture2D','GameObject','AnimationClip') for v in r.get(kind,[])))
    added=sorted((selections & set(source))-existing)
    signature=sha(encode(added))[:12]
    out=root/'Supplement'/signature
    for key in added:
        data=lib.pack.read(PREFIX+key)
        if sha(data)!=source[key]['sha256']:
            raise ValueError(key)
        write(out/'Raw/LiveGame'/PREFIX/safe(key),data)
    write(out/'MechCandidates.txt',('\n'.join(added)+'\n').encode())
    write(out/'UnityObjects.jsonl.gz',gzip.compress(b''.join((json.dumps(source[k])+'\n').encode() for k in added),mtime=0))
    print('Extra bundles',len(added),out,flush=True)
    if added and not (out/'Decoded/Report.json').exists():
        decode(out)
    if added and not (out/'Components/Report.json').exists():
        export(out)
    available,missing={},{}
    for key in sorted(selections):
        record=manifests.get(key,{})
        if key in lib.remote:
            transfer,row=lib.remote[key]
            available[key]=dict(source=transfer.name,sha256=row['sha256'])
        elif key in source:
            available[key]=dict(source=PACK,sha256=source[key]['sha256'])
        else:
            missing[key]=dict(hash=record.get('hash'),crc=record.get('crc'),size=record.get('fileSize'))
    bases=[k for k in missing if k.startswith('model/cabin/cabin_') and '_tex_' not in k]
    fps=[k for k in missing if k.startswith('model/gunfps/rw_') and k.endswith('_fps')]
    report=dict(method='Candidate names, config references, object labels and bundle dependencies',
                supplemental=signature,assetsFound=available,notPresent=missing,
                unavailableCabins=bases,unavailableFirstPerson=fps)
    payload=encode(report)
    write(root/'Reviews'/('Availability-'+sha(payload)[:12]+'.json'),payload)
    print(len(available),'present',len(missing),'not present',len(bases),'cabins missing',len(fps),'first person missing',flush=True)
if __name__=='__main__':
    build(Path(sys.argv[1]).resolve())
