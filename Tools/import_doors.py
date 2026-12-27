"""Identify the moving gates in the XAPK and separate their boxes from static collision."""
from pathlib import Path
from functools import lru_cache
import sys, json, struct
import numpy as np
import UnityPy
from preserve_archive import sha, write, encode

def objs(env, kind):
    return [o.read() for o in env.objects if o.type.name==kind]


def positions(env):
    nodes = {o.path_id:o.read() for o in env.objects if o.type.name=='Transform'}

    def vector(v):
        return np.array([v.x,v.y,v.z])

    @lru_cache(None)
    def frame(i):
        if not i:
            return np.eye(4)
        t = nodes[i]
        m = np.eye(4)
        x,y,z = vector(t.m_LocalRotation)
        a = np.array([[0,-z,y],[z,0,-x],[-y,x,0]])
        m[:3,:3] = (np.eye(3)+2*a@(a+t.m_LocalRotation.w*np.eye(3)))@np.diag(vector(t.m_LocalScale))
        m[:3,3] = vector(t.m_LocalPosition)
        return frame(t.m_Father.path_id)@m

    for c in objs(env,'BoxCollider'):
        if c.m_IsTrigger or not c.m_Enabled:
            continue
        g = c.m_GameObject.read()
        i = next(x.component.path_id for x in g.m_Component if x.component.type.name=='Transform')
        name = g.m_Name
        j = nodes[i].m_Father.path_id
        while j:
            name = nodes[j].m_GameObject.read().m_Name+'/'+name
            j = nodes[j].m_Father.path_id
        m = frame(i)
        yield name,(m@np.r_[vector(c.m_Center),1])[:3],np.abs(m[:3,:3])@vector(c.m_Size)

def read_geometry(raw):
    from io import BytesIO
    f=BytesIO(raw)
    def number():
        return struct.unpack('<i',f.read(4))[0]
    f.seek(10*12)
    for _ in range(number()):
        length=f.read(1)[0]
        f.seek(length+4,1)
        f.seek(28*number(),1)
        f.seek(4*number(),1)
    count=number()
    vertices=np.frombuffer(f.read(12*count),dtype='<f4').reshape(-1,3)
    ids=np.frombuffer(f.read(number()*4),dtype='<i4')
    return vertices,ids

def run(root):
    stages=Path(__file__).resolve().parents[1]/'Assets/Resources/Stages'
    catalog={r['path']:r['sha256'] for r in json.loads((root/'Assets.json').read_bytes())}
    directions={'Energy':'jijia_pvp_nengyuanzhan','Griffin':'mech_pvp_city'}
    report={}
    for stage,key in directions.items():
        path='assets/bundles/scene/'+key
        data=next(root.glob('Raw/*/'+path)).read_bytes()
        if sha(data)!=catalog[path]:
            raise ValueError('Scene checksum: '+stage)
        raw=(stages/stage/'Geometry.bytes').read_bytes()
        vertices,ids=read_geometry(raw)
        records=[]
        for name,center,size in positions(UnityPy.load(data)):
            if stage=='Energy' and '/jijia_nyz_M' in name and name.endswith('/Cube'):
                p=(center+[-38,28,0])*.45
                ext=size*.45
            elif stage=='Griffin' and name.startswith('Door/'):
                p=np.array([57-center[2],center[1]+8,center[0]])*.43
                ext=size[[2,1,0]]*.43
            else:
                continue
            found=[]
            for end in range(len(ids),len(ids)-36*12,-36):
                pts=vertices[ids[end-36:end]]
                if (len(np.unique(pts,axis=0))==8 and np.allclose(pts.min(0),p-ext*.5,atol=.002)
                        and np.allclose(pts.max(0),p+ext*.5,atol=.002)):
                    found.append(end-36)
            if len(found)!=1:
                raise ValueError((name,p,ext,found))
            records.append(dict(name=name,center=p.tolist(),size=ext.tolist(),offset=found[0]))
        offsets=sorted(r['offset'] for r in records)
        if len(set(offsets))!=8 or len(offsets)!=8:
            raise ValueError('Expected two boxes for each of four openings in '+stage)
        marker=struct.pack('<ii8i',len(ids),len(offsets),*offsets)
        write(stages/stage/'Doorways.bytes',marker)
        report[stage]=dict(scene=key,sha256=sha(data),geometry=sha(raw),patch=sha(marker),gates=records)
        print(stage,len(records),'moving box colliders identified')
    write(root/'Index'/'MovingDoors.json',encode(report))

if __name__=='__main__':
    run(Path(sys.argv[1]))
