from pathlib import Path
import collections,gzip,json,struct,sys,zipfile,re
import UnityPy
from preserve_archive import sha,write,encode,safe,file_sha
PACK = 'split_assetpackqzdny.apk'
PREFIX = 'assets/bundles/'

def index(root):
    asset = root/PACK
    digest = file_sha(asset)
    records = []
    query = re.compile(r'(^|/)(model/(cabin/|tpsanim/rw_|tpsrole/rw_|gun(fps)?/(rw_|paodan|pve_mine))|dynamic/.*(jijia|huojian|jianong|jipao|mech)|scene/(pve_mechkill_dragon|jijia_pvp|mech_pvp)|preload/(atlas|fightpreload)|configsde[23]?$)|lightspy|mainbattle|heavyshock|cabin_|rw_|jijia|pve_mech|gatlin.*mainbattle|mech_pvp', re.I)
    with zipfile.ZipFile(asset) as game:
        raw_manifest=game.read(PREFIX+'manifest.dat')
        write(root/'manifest.dat',raw_manifest)
        manifest = {r['filename']:r for r in json.loads(raw_manifest)['bundleInfos']}
        listing = [p for p in game.namelist() if p.startswith(PREFIX) and not p.endswith('/')]
        write(root/'InstalledFiles.txt',('\n'.join(sorted(p[len(PREFIX):] for p in listing))+'\n').encode())
        targets = {k:v for k,v in manifest.items() if query.search(k) or any(query.search(a) for a in v.get('assets',[]))}
        def dependencies(key):
            for dep in manifest[key].get('dependencies',[]):
                if dep not in targets and dep in manifest:
                    targets[dep]=manifest[dep]
                    dependencies(dep)
        for key in list(targets):
            dependencies(key)
        write(root/'MechCatalog.json', encode(targets))
        writes=[]
        for i,p in enumerate(listing):
            key=p[len(PREFIX):]
            if i%1500==0:print(i,flush=True)
            data=game.read(p)
            if not data.startswith(b'UnityFS\0'):continue
            rec=dict(key=key,sha256=sha(data),size=len(data))
            try:
                env=UnityPy.load(data)
                for obj in env.objects:
                    kind=obj.type.name
                    if kind in ('Mesh','GameObject','Texture2D','AnimationClip','Material','AudioClip','Shader','TextAsset'):
                        try:label=obj.peek_name()
                        except Exception:label=''
                        if label:rec.setdefault(kind,[]).append(label)
                del env
            except Exception as ex:
                rec['error']=str(ex)[:150]
            records.append(rec)
            if key in targets or query.search(str([rec.get(k) for k in ('Mesh','GameObject','Texture2D','AnimationClip')])):
                write(root/'Raw'/'LiveGame'/PREFIX/safe(key),data)
                writes.append(key)
        write(root/'UnityObjects.jsonl.gz',gzip.compress(b''.join((json.dumps(r)+'\n').encode() for r in records),mtime=0))
        write(root/'MechCandidates.txt', ('\n'.join(sorted(writes))+'\n').encode())
        report=dict(source=PACK,sha256=digest,files=len(listing),containers=len(records),selected=len(writes),candidates=len(targets),errors=[r['key'] for r in records if 'error' in r])
        write(root/'Report.json',encode(report))
        print(report)
if __name__=='__main__':
    index(Path(sys.argv[1]))
