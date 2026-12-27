"""Convert the Griffin Mansion CTF scene to the project's baked stage format."""
from collections import defaultdict
from functools import lru_cache
from UnityPy.helpers.MeshHelper import MeshHandler
import numpy as np
import struct

def city(scene,assets):
    folder=assets/'Stages'/'GriffinCTF'
    folder.mkdir(exist_ok=True)
    def objects(kind):
        return (o.read() for o in scene.objects if o.type.name==kind)
    def v(a):return np.array([a.x,a.y,a.z])
    nodes={o.path_id:o.read() for o in scene.objects if o.type.name=='Transform'}
    @lru_cache(None)
    def transform(i):
        if not i:return np.eye(4)
        t=nodes[i]
        x,y,z=v(t.m_LocalRotation)
        w=t.m_LocalRotation.w
        cross=np.array([[0,-z,y],[z,0,-x],[-y,x,0]])
        matrix=np.eye(4)
        matrix[:3,:3]=(np.eye(3)+2*cross@(cross+w*np.eye(3)))@np.diag(v(t.m_LocalScale))
        matrix[:3,3]=v(t.m_LocalPosition)
        return transform(t.m_Father.path_id)@matrix
    def world(pts,m):
        x,y,z=(np.asarray(pts)@m[:3,:3].T+m[:3,3]).T
        return np.stack([-z,y+8,x],axis=-1)*.43
    def part(go,kind):return next(c.component for c in go.m_Component if c.component.type.name==kind)
    def matrix(go):return transform(part(go,'Transform').path_id)
    points={}
    for t in nodes.values():
        name=t.m_GameObject.read().m_Name
        if name in ('police','terrist'):
            points[name]=[world([[0,0,0]],transform(c.path_id))[0] for c in t.m_Children[:5]]
        if name in ('P_Base_CTF','T_Base_CTF'):
            print(name,world([[0,0,0]],matrix(t.m_GameObject.read())))
    @lru_cache(None)
    def mesh(p):
        d=MeshHandler(p.read())
        d.process()
        return d,d.get_triangles()
    sections=defaultdict(list)
    exported=set()
    for o in scene.objects:
        if o.type.name=='Texture2D' and o.peek_name().startswith('Lightmap-'):
            o.read().image.save(folder/('Light'+o.peek_name().split('_')[0][-1]+'.png'))
    for r in objects('MeshRenderer'):
        go=r.m_GameObject.read()
        start,count=r.m_StaticBatchInfo.firstSubMesh,r.m_StaticBatchInfo.subMeshCount
        if not count and go.m_Name not in ('city_01149','city_sky'):continue
        d,tris=mesh(part(go,'MeshFilter').read().m_Mesh)
        pos=world(d.m_Vertices,np.eye(4) if count else matrix(go))
        uv=np.array(d.m_UV0)
        light=np.array(d.m_UV1 if d.m_UV1 else d.m_UV0)
        lm=r.m_LightmapIndex if r.m_LightmapIndex<2 else -1
        st=r.m_LightmapTilingOffset
        if not count:light=light*[st.x,st.y]+[st.z,st.w]
        for j,material in enumerate(r.m_Materials):
            tex=dict(material.read().m_SavedProperties.m_TexEnvs).get('_MainTex')
            if not tex or not tex.m_Texture.path_id:continue
            key='Surface'+str(tex.m_Texture.path_id)
            if key not in exported:
                tex.m_Texture.read().image.save(folder/(key+'.png'))
                exported.add(key)
            uv0=uv*[tex.m_Scale.x,tex.m_Scale.y]+[tex.m_Offset.x,tex.m_Offset.y]
            ids,indices=np.unique(np.array(tris[start+j]).flatten(),return_inverse=True)
            sections[key,lm].append((np.hstack((pos[ids],uv0[ids],light[ids])),indices))
    collision=[]
    for c in objects('MeshCollider'):
        go=c.m_GameObject.read()
        if c.m_IsTrigger or not c.m_Enabled or go.m_Name in ('Plane','city_sky'):continue
        d,tris=mesh(c.m_Mesh)
        mat=matrix(go)
        ix=np.vstack(tris)
        if np.linalg.det(mat[:3,:3])<0:ix=ix[:,::-1]
        collision.append((world(d.m_Vertices,mat),ix.flatten()))
    with (folder/'Geometry.bytes').open('wb') as f:
        def integer(i):f.write(struct.pack('<i',i))
        def block(parts):
            count=0
            indices=[]
            for positions,tri in parts:
                indices.append(tri+count)
                count+=len(positions)
            integer(count)
            for pos,_ in parts:f.write(pos.astype('<f4').tobytes())
            ids=np.concatenate(indices).astype('<i4')
            integer(len(ids))
            f.write(ids.tobytes())
        spawn=np.array(points['police']+points['terrist'],dtype='<f4')
        assert spawn.shape==(10,3)
        f.write(spawn.tobytes())
        integer(len(sections))
        for (k,lm),parts in sections.items():
            f.write(bytes([len(k)])+k.encode('ascii'))
            integer(lm)
            block(parts)
        block(collision)
    print(len(sections),'render sections',len(collision),'collider meshes',spawn[0],spawn[5])
