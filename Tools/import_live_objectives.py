"""Extract CTF pedestal meshes, world markers and scene textures from the 4.9.18 cache."""
import sys
import json
from pathlib import Path
import struct
import numpy as np
from UnityPy.helpers.MeshHelper import MeshHandler
from import_live_combat import Library, PROJECT, sha

OUT = PROJECT/'Assets/Resources/Combat760/Scene'


def vector(v):
    return np.array([v.x, v.y, v.z])


def matrix(t):
    x, y, z = vector(t.m_LocalRotation)
    w = t.m_LocalRotation.w
    cross = np.array([[0,-z,y], [z,0,-x], [-y,x,0]])
    value = np.eye(4)
    value[:3,:3] = (np.eye(3)+2*cross@(cross+w*np.eye(3)))@np.diag(vector(t.m_LocalScale))
    value[:3,3] = vector(t.m_LocalPosition)
    return value


def pedestal(scene, manifest):
    # Both factions share the same pedestal geometry, with a different material tint.
    obj = next(o.read() for o in scene.objects if o.type.name=='GameObject' and o.peek_name()=='shuijing')
    t = obj.m_Component[0].component.read()
    root = matrix(t.m_Father.read())@matrix(t)
    for child in t.m_Children:
        go = child.read().m_GameObject.read()
        tr, mf, mr = [e.component.read() for e in go.m_Component]
        surface = mf.m_Mesh.read()
        mesh = MeshHandler(surface)
        mesh.process()
        transform = root@matrix(tr)
        vertices = (np.asarray(mesh.m_Vertices)@transform[:3,:3].T+transform[:3,3])*.43
        if mesh.m_Normals:
            normals = np.asarray(mesh.m_Normals)@np.linalg.inv(transform[:3,:3])
        else:
            normals = np.zeros_like(vertices)
            faces = np.asarray(mesh.get_triangles()[0]).reshape(-1,3)
            a,b,c = vertices[faces].transpose(1,0,2)
            for idx in faces.T:
                np.add.at(normals,idx,np.cross(b-a,c-a))
        normals /= np.maximum(1e-8, np.linalg.norm(normals,axis=1,keepdims=True))
        material = mr.m_Materials[0].read()
        paint = dict(material.m_SavedProperties.m_TexEnvs)['_MainTex']
        tex = paint.m_Texture.read()
        assert tex.m_Name=='AO' and len(mesh.get_triangles())==1
        uv = np.array(mesh.m_UV0)*[paint.m_Scale.x,paint.m_Scale.y]+[paint.m_Offset.x,paint.m_Offset.y]
        tris = np.array(mesh.get_triangles()[0],dtype='<i4').flatten()
        path = OUT/(go.m_Name+'.bytes')
        with path.open('wb') as f:
            f.write(struct.pack('<i',len(vertices)))
            for arr in (vertices,normals,uv):
                f.write(np.asarray(arr,dtype='<f4').tobytes())
            f.write(struct.pack('<ii',1,len(tris)))
            f.write(tris.tobytes())
        manifest[go.m_Name] = dict(mesh=surface.m_Name,vertices=len(vertices),triangles=len(tris)//3,
                                   texture=tex.m_Name,sha256=sha(path.read_bytes()))
        tex.image.save(OUT/'PedestalAO.png')
        print(go.m_Name,len(vertices),np.round(vertices.min(0),3),np.round(vertices.max(0),3))


def main(path):
    OUT.mkdir(exist_ok=True,parents=True)
    lib = Library(path)
    manifest = {}
    for key,names in [
        ('scene/mech_pvp_city_ctf', ['T_JiJia00'+str(i)+'_cx' for i in range(1,5)]+
            ['T_Shuijing003_cx','T_Shuijing004_cx']),
        ('scene/pve_mechkill_dragon',['GFX_T_Gunfire002_cx']),
        ('preload/fightpreload',['gunfire_05','flash003']),
    ]:
        scene = lib.read(key)
        if key.endswith('_ctf'):
            pedestal(scene,manifest)
        for name in names:
            pic = next(o.read().image for o in scene.objects if o.type.name=='Texture2D' and o.peek_name()==name)
            dest = OUT/(name+'.png')
            pic.save(dest)
            manifest[name]=dict(scene=key,sha256=sha(dest.read_bytes()),size=pic.size)
    (PROJECT/'Logs/Scene760.json').write_text(json.dumps(dict(assets=manifest, verified=lib.checked),indent=2),encoding='utf8')


if __name__=='__main__':
    main(Path(sys.argv[1]))
