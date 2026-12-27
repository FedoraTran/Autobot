"""Export editable views without changing any raw files in a preserved snapshot."""
from pathlib import Path
from collections import Counter
import sys,re,gzip,json,io
import UnityPy
from preserve_archive import write,safe,sha

def main(snapshot):
    out=snapshot/'Decoded'
    raw=snapshot/'Raw'
    bundles = next(raw.glob('*/assets/bundles'))
    player = next(raw.glob('*/assets/bin/Data/data.unity3d'), None)
    entries=set((snapshot/'MechCandidates.txt').read_text('utf8').splitlines())
    objects=[json.loads(line) for line in gzip.open(snapshot/'UnityObjects.jsonl.gz','rb')]
    roster=json.loads((Path(__file__).parents[1]/'Assets/Resources/Archive49/Rules.json').read_text('utf8'))
    art=set()
    for v in roster['fits']+roster['roster']+[roster['raidSuit']]:
        art.update([v['weaponArt'],v['skillArt'],v['portrait'],v['shot'],v['engine'],v['step'],v['warning']])
    art.update(g['art'] for g in roster['goods'])
    entries.update(r['key'] for r in objects if r['key'].split('/')[-1].lower() in art)
    entries.update('scene/'+m['scene'].lower() for m in roster['matches'])
    manifest=[]
    problems=[]
    def store(path,content):
        write(out/path,content)
        manifest.append(dict(bundle=key,kind=kind,id=str(obj.path_id),label=label,path=path.as_posix(),sha256=sha(content)))
    for index,key in enumerate(sorted(entries)):
        p=bundles/safe(key) if key!='@app/data.unity3d' else player
        if p is None or not p.is_file():continue
        e=UnityPy.load(p.read_bytes())
        for obj in e.objects:
            kind=obj.type.name
            if kind not in ('Mesh','AnimationClip','AudioClip','Texture2D','TextAsset','Avatar','AnimatorController','Material'):continue
            try:label=obj.peek_name() or kind
            except Exception:label=kind
            name=re.sub('[^a-zA-Z0-9_-]+','_',label)[:56]
            base=Path(kind)/safe(key)/(name+'_'+str(obj.path_id))
            try:
                if kind=='Texture2D':
                    source=obj.read()
                    if not source.m_Width or not source.m_Height or (not source.image_data and not getattr(source.m_StreamData,'path',None)):
                        raise ValueError('Empty texture slot')
                    img=source.image
                    buf=io.BytesIO()
                    img.save(buf,'PNG',compress_level=2)
                    store(base.with_suffix('.png'),buf.getvalue())
                elif kind=='Mesh':
                    data=obj.read().export()
                    store(base.with_suffix('.obj'),data.encode('utf8') if isinstance(data,str) else data)
                elif kind=='AudioClip':
                    samples=obj.read().samples
                    if not samples:raise ValueError('No audio data')
                    for n,audio in enumerate(samples.values()):
                        ext='.wav' if audio.startswith(b'RIFF') else '.audio'
                        store(base.with_name(base.name+'_'+str(n)+ext),audio)
                elif kind=='TextAsset':
                    store(base.with_suffix('.bytes'),obj.read().m_Script.encode('utf8','surrogateescape'))
                else:
                    data=json.dumps(obj.read_typetree(),default=lambda x:list(x),ensure_ascii=True,separators=(',',':')).encode()
                    store(base.with_suffix('.json.gz'),gzip.compress(data,compresslevel=3,mtime=0))
            except FileExistsError:raise
            except Exception as ex:
                store(base.with_suffix('.unityraw'),obj.get_raw_data())
                problems.append([key,kind,label,str(ex)[:140]])
        if index%150==0:print(index,len(manifest),flush=True)
        del e
    write(out/'Files.jsonl',b''.join((json.dumps(r)+'\n').encode() for r in manifest))
    report=dict(files=len(manifest),categories=dict(Counter(r['kind'] for r in manifest)),rawOnly=problems)
    write(out/'Report.json',(json.dumps(report,indent=1)+'\n').encode())
    print(str(report)[:350])

if __name__=='__main__':main(Path(sys.argv[1]))
