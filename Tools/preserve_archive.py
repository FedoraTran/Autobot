"""Preserve the source Unity bundles, shared tables and a searchable Mech index.
Usage: python Tools/preserve_archive.py input.xapk archive_directory (also accepts a single APK)
Running twice reuses matching files and keeps different inputs in separate snapshots.
"""
from pathlib import Path, PurePosixPath
from zipfile import ZipFile
from tempfile import TemporaryFile
import gzip, json, hashlib, sys, re, shutil, io
import UnityPy
from read_tables import blocks, Table

def sha(data):
    return hashlib.sha256(data).hexdigest()

def file_sha(path):
    with path.open('rb') as f:
        return hashlib.file_digest(f,'sha256').hexdigest()

def safe(path):
    p=PurePosixPath(path)
    if p.is_absolute() or not p.parts or '..' in p.parts or re.search(r'[:\\<>|*?"]',path):
        raise ValueError(path)
    return p

def write(path, data):
    path.parent.mkdir(parents=True,exist_ok=True)
    if path.exists():
        if file_sha(path)==sha(data):
            return
        raise FileExistsError('Preserved data differs. Choose a new snapshot directory: '+str(path))
    with path.open('xb') as f:
        f.write(data)

def encode(obj):
    return (json.dumps(obj,ensure_ascii=True,sort_keys=True,indent=1,default=lambda x:dict(hex=x.hex()))+'\n').encode()

def extract(source,base):
    fingerprint=file_sha(source)
    root=base/fingerprint[:16]
    root.mkdir(parents=True,exist_ok=True)
    raw=root/'Raw'
    manifest=[]
    catalog=[]
    selection=[]
    tables={}
    issues={}
    query=re.compile(r'mech|jijia|rw_|dragon|jipao|jianong|huojian|cabin|zhuzhan|yogda|melee|/rolehead/[lhmo]_\d|/ui_rw|icon_(wp|skill|pack|heavy|middle|light|material|ordinary)|mechk|paodan|p_sjsj|tpsanim|preload|^config',re.I)
    standalone=source.suffix.lower()=='.apk'
    def unpack(name,container):
        for entry in container.infolist():
            path=entry.filename
            if entry.is_dir() or (not standalone and not path.startswith('assets/')):continue
            if len(manifest)%3000==0:print('Indexed',len(manifest),flush=True)
            data=container.read(entry)
            target=raw/safe(name)/safe(path)
            if raw.resolve() not in target.resolve().parents:
                raise ValueError(path)
            write(target,data)
            digest=sha(data)
            manifest.append(dict(apk=name,path=path,size=len(data),sha256=digest))
            if not path.startswith('assets/bundles/') and not path.endswith('Data/data.unity3d'):continue
            key=path.removeprefix('assets/bundles/') if path.startswith('assets/bundles/') else '@app/data.unity3d'
            rec=dict(key=key,size=len(data),sha256=digest)
            if data.startswith(b'UnityFS'):
                try:
                    e=UnityPy.load(data)
                    for o in e.objects:
                        kind=o.type.name
                        if kind in ('AnimationClip','Texture2D','Mesh','AudioClip','TextAsset','Avatar','Material','Sprite','GameObject','MonoScript','Shader','SkinnedMeshRenderer','AnimatorController'):
                            try: label=o.peek_name() or ''
                            except Exception: label=''
                            if label:rec.setdefault(kind,[]).append(label)
                    if key in ('configsde','configsde2','configsde3'):
                        obj=next(o.read() for o in e.objects if o.type.name=='TextAsset')
                        block=obj.m_Script.encode('utf8','surrogateescape')
                        write(root/'Configs'/(key+'.bin'),block)
                        for table,_,part in blocks(block):
                            keyname=table.removesuffix('Mgr')
                            safe(keyname)
                            write(root/'Blocks'/(keyname+'.bin'),part)
                            try:
                                rows=Table(part).rows()
                                write(root/'Tables'/(keyname+'.json'),encode(rows))
                                tables[keyname]=dict(source=key,rows=len(rows),sha256=sha(part))
                            except (FileExistsError, OSError):raise
                            except Exception as ex:issues[keyname]=str(ex)[:250]
                    del e
                except (FileExistsError,OSError):raise
                except Exception as ex:rec['error']=str(ex)[:180]
            catalog.append(rec)
            if query.search(str(rec)):
                selection.append(key)

    with ZipFile(source) as xapk:
        if standalone:
            unpack(source.name,xapk)
        else:
            for name in xapk.namelist():
                if name in ('manifest.json','icon.png'):
                    write(root/safe(name),xapk.read(name))
                if not name.endswith('.apk'):continue
                print('Reading',name,flush=True)
                with TemporaryFile() as temp, xapk.open(name) as src:
                    shutil.copyfileobj(src,temp,4194304)
                    with ZipFile(temp) as container:
                        unpack(name,container)
    write(root/'Assets.json',encode(manifest))
    write(root/'UnityObjects.jsonl.gz',gzip.compress(b''.join((json.dumps(r,ensure_ascii=True)+'\n').encode() for r in catalog),mtime=0))
    write(root/'MechCandidates.txt',('\n'.join(sorted(selection))+'\n').encode())
    write(root/'Tables.json',encode(tables))
    failure={r['key']:r['error'] for r in catalog if 'error' in r}
    for f in manifest:
        p=raw/f['apk']/f['path']
        if file_sha(p)!=f['sha256']:raise ValueError('Hash mismatch '+str(p))
    report=dict(source=source.name,sha256=fingerprint,verifiedAssets=len(manifest),containers=len(catalog),
                candidateContainers=len(selection),decodedTables=len(tables),rawOnlyTables=issues,containerErrors=failure)
    write(root/'Report.json',encode(report))
    print(str(report)[:500])

if __name__=='__main__':
    extract(Path(sys.argv[1]),Path(sys.argv[2]))
