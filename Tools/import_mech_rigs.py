"""Import the eight verified 4.9.18 chassis and tier animations from device snapshots."""
from io import BytesIO
from pathlib import Path
import json, struct, sys, zlib
import numpy as np
import UnityPy
from UnityPy.helpers.MeshHelper import MeshHandler
from preserve_archive import encode, safe, sha, write
from import_device import game_archive

def number(f, n):
    f.write(struct.pack('<i', n))

def string(f, name):
    raw = name.encode()
    if len(raw) > 127:
        raise ValueError(name)
    f.write(bytes([len(raw)]) + raw)

def vector(v, fields):
    return [getattr(v, k) for k in fields]

def skin(env, name, out):
    renderer, = [o.read() for o in env.objects if o.type.name == 'SkinnedMeshRenderer'
                 and o.read().m_Mesh.read().m_Name == name]
    mesh = renderer.m_Mesh.read()
    data = MeshHandler(mesh)
    data.process()
    submeshes = data.get_triangles()
    count = len(data.m_Vertices)
    bones = renderer.m_Bones
    if not len(bones) == len(mesh.m_BindPose) or len(submeshes) != len(renderer.m_Materials):
        raise ValueError('Broken references for ' + name)
    transforms = {o.path_id:o.read() for o in env.objects if o.type.name=='Transform'}
    names = {i:t.m_GameObject.read().m_Name for i,t in transforms.items()}
    sockets = ('Bone_S_weapon','Bone_S_weapon_L')
    joints = {}
    def include(i):
        t = transforms[i]
        parent = t.m_Father.path_id
        if not parent or i in joints:
            return
        include(parent)
        if not np.allclose(vector(t.m_LocalScale,'xyz'), 1, atol=0.0001):
            raise ValueError('Non-unit bone scale: ' + names[i])
        joints[i] = names[parent] if parent in joints else ''
    for ref in bones:
        include(ref.path_id)
    for i,label in names.items():
        # Hunter-E has a dedicated unweighted joint for the head hit volume.
        if label in sockets or label == 'Bip01 Head':
            include(i)
    labels = {names[i] for i in joints}
    if len(joints)!=len(labels) or not set(sockets).issubset(labels):
        raise ValueError('Ambiguous or missing skeleton: ' + name)
    buf = BytesIO()
    number(buf, count)
    def array(values, dim, dtype='<f4'):
        arr = np.array(values, dtype=dtype)
        if arr.shape != (count,dim) or not np.isfinite(arr).all():
            raise ValueError('Incorrect mesh array: ' + name)
        buf.write(arr.tobytes())
    array(data.m_Vertices,3)
    array(data.m_Normals,3)
    array(data.m_UV0,2)
    number(buf,len(submeshes))
    textures = []
    for triangles, mat in zip(submeshes, renderer.m_Materials):
        indices = np.asarray(triangles,dtype='<i4').flatten()
        if indices.min() < 0 or indices.max() >= count:
            raise ValueError('Bad index: ' + name)
        number(buf,len(indices))
        buf.write(indices.tobytes())
        tex, = [val.m_Texture for k,val in mat.read().m_SavedProperties.m_TexEnvs if k == '_MainTex']
        textures.append(tex)
    if len({tex.path_id for tex in textures})!=1:
        raise ValueError('Multiple distinct materials: ' + name)
    if np.max(data.m_BoneIndices)>=len(bones) or not np.allclose(np.sum(data.m_BoneWeights,axis=1),1,atol=.0001):
        raise ValueError('Invalid skin: ' + name)
    array(data.m_BoneIndices,4,'<i4')
    array(data.m_BoneWeights,4)
    number(buf, len(bones))
    for ref,mat in zip(bones,mesh.m_BindPose):
        string(buf,names[ref.path_id])
        buf.write(struct.pack('<16f',*(getattr(mat,f'e{r}{c}') for r in range(4) for c in range(4))))
    number(buf,len(joints))
    for i,parent in joints.items():
        string(buf,names[i])
        string(buf,parent)
        t=transforms[i]
        buf.write(struct.pack('<7f',*vector(t.m_LocalPosition,'xyz'),*vector(t.m_LocalRotation,'xyzw')))
    number(buf,0)  # Motion is stored once per tier, independently from the chassis.
    texture = textures[0].read()
    img = BytesIO()
    texture.image.save(img, 'PNG', compress_level=6)
    write(out/(name+'.bytes'),buf.getvalue())
    write(out/(name+'0.png'),img.getvalue())
    return dict(body=name, vertices=count, triangles=sum(map(len,submeshes)), bones=len(bones),
                joints=len(joints), texture=texture.m_Name, sha256=sha(buf.getvalue()), textureSha256=sha(img.getvalue()))

def motion(files, out, tier):
    clips = [o.read() for env in files for o in env.objects if o.type.name=='AnimationClip']
    if len({c.m_Name for c in clips})!=len(clips):
        raise ValueError('Duplicate clips')
    buf=BytesIO()
    number(buf,len(clips))
    for clip in sorted(clips,key=lambda c:c.m_Name):
        string(buf,clip.m_Name)
        for curves,fields in ((clip.m_RotationCurves,'xyzw'),(clip.m_PositionCurves,'xyz')):
            number(buf,len(curves))
            for track in curves:
                string(buf,track.path.split('/')[-1])
                keys=track.curve.m_Curve
                if not keys:
                    raise ValueError(clip.m_Name)
                number(buf,len(keys))
                for k in keys:
                    buf.write(struct.pack('<'+'f'*(len(fields)+1),k.time,*vector(k.value,fields)))
    write(out/('Motion'+str(tier)+'.bytes'),buf.getvalue())
    return dict(tier=tier,sha256=sha(buf.getvalue()),clips=sorted(c.m_Name for c in clips))

def run(snapshots):
    base=game_archive(snapshots[0])
    if base.name!='623b07716849748b':
        raise ValueError('4.9.18 is required')
    manifest=json.loads(next(base.glob('Raw/*/assets/bundles/manifest.dat')).read_bytes())
    catalog={r['filename']:r for r in manifest['bundleInfos']}
    ready={}
    sources={}
    for snap in snapshots:
        if game_archive(snap)!=base:
            raise ValueError('Mixed archives')
        for rec in json.loads((snap/'Verified.json').read_bytes()):
            if rec.get('sizeMatch') and rec.get('crcMatch'):
                ready[rec['name']]=(snap,rec)
    def source(key):
        snap,record=ready[key]
        data=(snap/'Raw'/'Device'/'assets'/'bundles'/safe(key)).read_bytes()
        meta=catalog[key]
        env=UnityPy.load(data)
        crc=0
        for f in next(iter(env.files.values())).files.values():
            crc=zlib.crc32(getattr(f,'reader',f).bytes,crc)
        if (crc!=meta['crc'] or len(data)!=meta['fileSize'] or record['manifestHash']!=meta['hash']
                or sha(data)!=record['sha256']):
            raise ValueError('Unverified bundle: '+key)
        sources[key]=dict(snapshot=snap.name,sha256=record['sha256'],crc=crc,manifestHash=meta['hash'])
        return env
    resources=Path(__file__).resolve().parents[1]/'Assets/Resources'
    roster=json.loads((resources/'Archive49/Rules.json').read_bytes())['roster']
    names=sorted({s['body'] for s in roster})
    if len(names)!=8:
        raise ValueError(names)
    results=[]
    for name in names:
        results.append(skin(source('model/tpsrole/'+name.lower()),name,resources/'Models'))
    actions=[]
    for tier,kind in enumerate(('lightspy','mainbattle','heavyshock'),1):
        files=[source('model/tpsanim/rw_'+kind)]
        for suffix in ('idle','stay'):
            files.append(source(f'model/ui_rw/{tier}_{suffix}'))
        actions.append(motion(files,resources/'Archive49',tier))
    report=dict(sources=sources,bodies=results,motion=actions)
    write(snapshots[0]/'UnityRigs.json',encode(report))
    print('Bodies',len(results),'Vertices',sum(r['vertices'] for r in results),
          'Triangles',sum(r['triangles'] for r in results),'Clips',sum(len(a['clips']) for a in actions))

if __name__=='__main__':
    run([Path(s).resolve() for s in sys.argv[1:]])
