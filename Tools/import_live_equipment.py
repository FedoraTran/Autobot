"""Export verified game mesh adaptations and alternate item profiles for Mech Front."""
from pathlib import Path
import json
import struct
import sys
from collections import defaultdict
import numpy as np
from import_live_combat import Library, PROJECT, landing_models
from mech_rotary_art import make_art

BASE = PROJECT / 'Assets/Resources/Combat760'
OUT = BASE / 'Equipment'
report = {}


def save(key, vertices, normals, uv, groups, source):
    faces = [np.asarray(t,dtype='<i4').reshape(-1) for t in groups]
    ids, inv = np.unique(np.concatenate(faces),return_inverse=True)
    assert 0 < len(ids) < 65535 and len(inv)%3==0
    with (OUT/(key+'.bytes')).open('wb') as out:
        out.write(struct.pack('<i',len(ids)))
        for data in (vertices, normals, uv):
            out.write(np.asarray(data,dtype='<f4')[ids].tobytes())
        out.write(struct.pack('<i',len(groups)))
        start=0
        for group in faces:
            out.write(struct.pack('<i',len(group)))
            out.write(np.asarray(inv[start:start+len(group)],dtype='<i4').tobytes())
            start+=len(group)
    report[key]=dict(source=source,vertices=len(ids),triangles=len(inv)//3)


def unpack(key):
    f=(BASE/(key+'.bytes')).open('rb')
    def num():return struct.unpack('<i',f.read(4))[0]
    n=num()
    v,norm,uv=(np.fromfile(f,dtype='<f4',count=i*n).reshape(n,i) for i in (3,3,2))
    tris=[np.fromfile(f,dtype='<i4',count=num()).reshape(-1,3) for i in range(num())]
    f.close()
    return v,norm,uv,tris
def chunks(vertices,faces):
    parents=list(range(len(vertices)))
    def find(i):
        while parents[i]!=i:
            parents[i]=parents[parents[i]]
            i=parents[i]
        return i
    unique={}
    for i in np.unique(faces):
        key=tuple(np.rint(vertices[i]*5000).astype(int))
        if key in unique:
            parents[i]=unique[key]
        else:
            unique[key]=i
    for i,j,k in faces:
        a=find(i)
        parents[find(j)]=a
        parents[find(k)]=a
    groups={}
    for tri in faces:
        groups.setdefault(find(tri[0]),[]).append(tri)
    return [np.array(t) for t in groups.values()]


def adapt_scene(lib):
    # Check the preserved export against the currently selected game snapshot before using it.
    def verify(name,payload):
        if (BASE/name).read_bytes()!=payload:
            raise ValueError('Landing source mismatch: '+name)
    landing_models(lib.read('scene/pve_mechkill_dragon'),verify)
    key='RW_4RPG_A01'
    v,n,uv,tris=unpack(key)
    basis=np.array([[0,-1,0],[0,0,1],[-1,0,0]])
    save('Pod4',v@basis.T+[0,.292,.04],n@basis.T,uv,tris,key+' / unchanged surfaces in hand coordinates')

    key='RW_6Gatlin_A04'
    v,n,uv,tris=unpack(key)
    basis=np.array([[1,0,0],[0,0,1],[0,-1,0]])
    v=v@basis.T+[0,.073,0]
    n=n@basis.T
    # The deployment hand closes around the raised handle. Export only the six
    # connected patches of this handle for illustrations that omit the hand mount.
    handle=[]
    for group in chunks(v,tris[0]):
        points=v[np.unique(group)]
        if points[:,1].max()>.27 and points[:,1].min()>.17 and points[:,2].max()<.44:
            handle.extend(group)
    if len(handle)!=484:
        raise ValueError('Unexpected deployment handle topology')
    save('Grip',v-[0,.273,.34],n,uv,[handle],key+' / right-hand grip at palm center')
    # Keep skinned scene data and the original landing sequence untouched.
    # Separate the six repeating UV islands for animated camera-space versions.
    frame=[[],[]]
    islands=[[[],[]] for _ in range(6)]
    for part,triangles in enumerate(tris):
        buckets=defaultdict(list)
        for group in chunks(v,triangles):
            xyz=v[np.unique(group)]
            buckets[len(group),round(xyz[:,2].min(),2),round(xyz[:,2].max(),2)].append(group)
        for (_,lo,hi),batch in buckets.items():
            moving=len(batch)==6 and lo>=.62
            for group in batch:
                p=v[np.unique(group)].mean(0)
                if moving and abs(p[0])+abs(p[1])>.035:
                    slot=int(np.rint(np.arctan2(p[1],p[0])*3/np.pi))%6
                    islands[slot][part].extend(group)
                else:
                    frame[part].extend(group)
    assert all(len(g[0]) and len(g[1]) for g in islands)
    # Position the source axes in hand-local space without altering their normals or UVs.
    v[:,2]-=.33
    save('RotorBase',v,n,uv,frame,key+' / shared housing')
    for k in range(6):
        save('Rotor'+str(k),v,n,uv,islands[k],key+' / movable island '+str(k))
    combined=[list(faces) for faces in frame]
    for island in islands:
        for j in (0,1):
            combined[j].extend(island[j])
    save('Held6',v,n,uv,combined,key+' / 6 moving groups in static pose')


def profile(lib,key):
    path='ui/images/icon/item/'+key
    image=next(o.read().image for o in lib.read(path).objects if o.type.name=='Texture2D')
    rgba=np.asarray(image.convert('RGBA'))
    h,w=rgba.shape[:2]
    alpha=rgba[:,:,3]
    pts,tex,faces=[],[],[]
    # Preserve openings. Use a stepped bevel with a broad planar middle so the
    # printed panel detail stays readable from an oblique cockpit camera.
    scale=.0084 if key.startswith('icon_wp_') else .0077
    thick=21 if '120cannon' in key or 'howitzer' in key else 17
    if 'battery' in key: thick=26
    if '5rocket' in key: thick=31
    if 'shield' in key: thick=9
    def band(x,low,high):
        half=max(1,(high-low+1)*.5)
        mid=(low+high)*.5
        r=min(thick,max(1.8,half*.88))
        bevel=min(.6,4/half)
        # Preserve the source silhouette, bevel edges and sample the nearest painted texel.
        spans=[(-.7,-1),(.7,-1),(.96,-1+.42*bevel),(1,-1+bevel),(1,1-bevel),
               (.96,1-.42*bevel),(.7,1),(-.7,1),(-.96,1-.42*bevel),(-1,1-bevel),
               (-1,-1+bevel),(-.96,-1+.42*bevel)]
        begin=len(pts)
        for depth,height in spans:
            y=mid+half*height
            pts.append((depth*r*scale,(h*.445-y)*scale,(x-w*.443)*scale))
            pixel=mid+max(0,half-1.65)*height
            tex.append(((x+.5)/w,1-(pixel+.5)/h))
        return begin
    def cap(index,back):
        for i in range(1,11):
            face=[index,index+i,index+i+1]
            faces.append(face if back else face[::-1])
    prior=[]
    for x in range(w+1):
        current=[]
        if x<w:
            solid=np.where(alpha[:,x]>148)[0]
            for run in np.split(solid,np.where(np.diff(solid)>2)[0]+1):
                if len(run)<3:continue
                lo,hi=int(run[0]),int(run[-1])
                start=band(x,lo,hi)
                current.append((lo,hi,start))
                match=max(prior,key=lambda p:min(hi,p[1])-max(lo,p[0]),default=None)
                if match is None or min(hi,match[1])<max(lo,match[0]):
                    cap(start,True)
                    continue
                prior.remove(match)
                old=match[2]
                for j in range(12):
                    k=(j+1)%12
                    faces.extend(((old+j,start+j,old+k),(old+k,start+j,start+k)))
        for _,_,code in prior:cap(code,False)
        prior=current
    v=np.array(pts)
    t=np.asarray(faces)
    a,b,c=v[t].transpose(1,0,2)
    normals=np.zeros_like(v)
    cross=np.cross(b-a,c-a)
    cross/=np.maximum(1e-8,np.linalg.norm(cross,axis=1,keepdims=True))
    for col in t.T:np.add.at(normals,col,cross)
    normals/=np.maximum(1e-8,np.linalg.norm(normals,axis=1,keepdims=True))
    save(key,v,normals,tex,[faces],path+' / reconstructed volume')


def main(folder):
    lib=Library(folder)
    OUT.mkdir(exist_ok=True,parents=True)
    adapt_scene(lib)
    make_art(lib,OUT,save)
    # Keep the game's original emission masks. Unity applies the in-match tint.
    sheets={'T_JiJiaShieldGai001_cx','T_JijiaSkill001_cx'}
    (BASE/'UI').mkdir(parents=True,exist_ok=True)
    for obj in lib.read('preload/fightpreload').objects:
        if obj.type.name=='Texture2D' and obj.peek_name() in sheets:
            obj.read().image.save(BASE/'UI'/(obj.peek_name()+'.png'))
            sheets.remove(obj.peek_name())
    if sheets: raise ValueError('Missing skill textures '+str(sheets))
    rules=json.loads((BASE.parent/'Archive49/Rules.json').read_bytes())
    keys={r['weaponArt'] for r in rules['fits']}
    keys.update(r['skillArt'] for r in rules['fits'] if r['skillType'] in (2,3,8))
    for name in sorted(keys):
        if 'gatlin_' not in name and '4rocket_' not in name:
            profile(lib,name)
    report_path=PROJECT/'Logs/Equipment760.json'
    offline=sorted({k for row in lib.inventory() for field in row['references'].values()
                    for k,state in field.items() if k.startswith('model/gunfps/') and k.endswith('_fps') and state!='present'})
    report_path.write_text(json.dumps(dict(meshes=report,verified=lib.checked,unavailable=offline),indent=2),encoding='utf8')
    print(len(report),'mesh variants and',len(offline),'unavailable first-person bundles')


if __name__=='__main__':
    main(Path(sys.argv[1]))
