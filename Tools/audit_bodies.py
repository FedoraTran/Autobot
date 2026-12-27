"""Compare declared Mech assets with files and serialized objects actually present on disk."""
from pathlib import Path
from collections import Counter
import json, gzip, re, sys
from preserve_archive import encode, write, file_sha

def audit(root):
    files=next((root/'Raw').glob('*/assets/bundles'))
    database=json.loads((files/'manifest.dat').read_bytes())['bundleInfos']
    declared={r['name'].lower():r for r in database}
    with gzip.open(root/'UnityObjects.jsonl.gz') as data:
        catalog=[json.loads(s) for s in data]
    available={r['key'].lower():r for r in catalog}
    rows=json.loads((Path(__file__).parents[1]/'Assets/Resources/Archive49/Rules.json').read_bytes())['roster'][::2]
    selection=[]
    for key,entry in declared.items():
        if not re.search(r'jijia|mech|rw_|mainbattle|lightspy|heavyshock|/ui_rw|/cabin|paodan_|yogda|dragon|jianong|jipao|huojiandan',key,re.I):
            continue
        selection.append(dict(entry,present=entry['filename'].lower() in available))
    result=[]
    for row in rows:
        body=row['body'].lower()
        def resource(key):
            entry=declared.get(key,{})
            stored=available.get(entry.get('filename',key).lower())
            return dict(key=key,listed=bool(entry),present=stored is not None,
                        expectedBytes=entry.get('fileSize'),assets=entry.get('assets',[]),
                        contentHash=entry.get('hash'),sha256=stored.get('sha256') if stored else None)
        linked=[]
        for record in catalog:
            if not record.get('Mesh'):continue
            matches={kind:[item for item in items if body in item.lower()]
                     for kind,items in record.items() if isinstance(items,list)}
            matches={k:v for k,v in matches.items() if v}
            if matches:linked.append(dict(key=record['key'],names=matches))
        result.append(dict(id=row['id'],name=row['name'],body=row['body'],model=resource('model/tpsrole/'+body),
                           physics=resource('model/colliders/'+body+'phy'),death=resource('model/death/'+body+'death'),
                           embeddedReferences=linked))
    hits=[]
    for record in catalog:
        if not record.get('Mesh'):continue
        tags=[v for v in record.get('GameObject',[]) if re.search('HorseLink|RW_LightSpy|RW_MainBattle|RW_HeavyShock',v,re.I)]
        if tags:hits.append(dict(key=record['key'],joints=tags,meshes=len(record['Mesh'])))
    info=dict(source=json.loads((root/'Report.json').read_bytes())['source'],manifestEntries=len(database),
              inspectedContainers=len(catalog),namedMeshes=sum(len(r.get('Mesh',[])) for r in catalog),
              cataloguedMechResources=len(selection),bundledMechResources=sum(r['present'] for r in selection),
              bodies=result,skeletonMatches=hits)
    folder=root/'Index'
    write(folder/'MechResources.json',encode(selection))
    write(folder/'BodyAudit.json',encode(info))
    print(info['source'],info['namedMeshes'],len(selection),info['bundledMechResources'])
    for item in result:
        print(item['body'],item['model']['present'],item['physics']['present'],[x['key'] for x in item['embeddedReferences']])
    print('Skeleton matches',len(hits),[x['key'] for x in hits][:12])
    return info

if __name__=='__main__':
    for path in sys.argv[1:]:
        audit(Path(path))
