"""Build the combat data pack from an installed 760 resource snapshot only.

Use the shipping manifest for installed files and verified device snapshots for
streamed content. Do not treat an icon, dependency or skin as a model.
"""
from pathlib import Path
import io, json, re, struct, sys, zipfile, zlib
import numpy as np
from UnityPy.helpers.MeshHelper import MeshHandler
import UnityPy
from preserve_archive import sha, safe, write, encode

PROJECT = Path(__file__).resolve().parents[1]
OUTPUT = PROJECT/'Assets'/'Resources'/'Combat760'
PREFIX = 'assets/bundles/'
PACK = 'split_assetpackqzdny.apk'

class Library:
    def __init__(self, root):
        self.root = root
        self.pack = zipfile.ZipFile(root/PACK)
        self.installed = {s[len(PREFIX):] for s in self.pack.namelist() if s.startswith(PREFIX)}
        self.meta = {r['filename']:r for r in json.loads(self.pack.read(PREFIX+'manifest.dat'))['bundleInfos']}
        self.changes = {r['filename']:r for r in json.loads((root/'LiveUpdates/hotfixed.dat').read_bytes())['bundleInfos']}
        self.remote = {}
        self.checked = {}
        self.table_root = None
        self.rejected = []
        for log in sorted((root/'Transfers').glob('*/Verified.json')):
            valid = {}
            for row in json.loads(log.read_bytes()):
                key = row['name']
                if row.get('crcMatch') and row.get('sizeMatch'):
                    valid[key] = (log.parent, row)
                else:
                    self.rejected.append(key)
            self.remote.update(valid)
            if all(k in valid for k in ('configsde','configsde2','configsde3')):
                self.table_root = log.parent
        if not self.table_root:
            raise ValueError('A verified configuration snapshot is required')
        self.tables = {}

    def table(self, name):
        if name not in self.tables:
            self.tables[name] = json.loads((self.table_root/'Tables'/(name+'.json')).read_bytes())
        return self.tables[name]

    def rows(self, name):
        return {r['id']:r for r in self.table(name)}

    def available(self, key):
        return key in self.remote or key in self.installed

    def read(self, key):
        if key in self.remote:
            parent,row = self.remote[key]
            payload = (parent/'Raw/Device/assets/bundles'/safe(key)).read_bytes()
            if sha(payload) != row['sha256']:
                raise ValueError('Altered cache file: ' + key)
            entry = next(m[key] for m in (self.changes,self.meta)
                         if key in m and m[key]['hash']==row['manifestHash'])
            source = parent.name
        else:
            payload = self.pack.read(PREFIX+key)
            entry = self.meta[key]
            source = PACK
        env = UnityPy.load(payload)
        crc = 0
        for f in next(iter(env.files.values())).files.values():
            crc = zlib.crc32(getattr(f,'reader',f).bytes,crc)
        if crc != entry['crc'] or len(payload)!=entry['fileSize']:
            raise ValueError('Unverified bundle: '+key)
        self.checked[key] = dict(source=source,sha256=sha(payload),crc=crc,bytes=len(payload))
        return env

    def inventory(self):
        mech = self.rows('Mech')
        cabins = self.rows('MechCabin')
        items = self.rows('Item')
        levels = self.table('MechLevel')
        grenades = self.rows('Grenade')
        effects = self.rows('CabinEffect')
        report = []
        for ident,record in mech.items():
            cabin = cabins[record['MechCabin_Id']]
            levels_for_mech = [r for r in levels if r['mechId']==ident]
            paths = {'cabin':['model/cabin/'+cabin['model'].lower()]}
            paths['cabin'].append(paths['cabin'][0]+'_tex_'+str(cabin['texid']))
            paths['effects'] = ['dynamic/'+v.lower() for v in effects[cabin['effectid']].values() if isinstance(v,str) and v]
            for field in ('unlockWeapon','unlockSkill','unlockMelee'):
                refs = []
                for i in sorted({r.get(field,0) for r in levels_for_mech}):
                    item = grenades.get(i,{}).get('launcher') or i
                    ref = items.get(item,{}).get('resource','').lower()
                    if not ref.startswith('rw_'):
                        continue
                    model = re.sub('_(lightspy|mainbattle|heavyshock)$','',ref)
                    refs += ['model/gunfps/'+ref+'_fps','model/gunfps/'+ref+'_fex_0',
                             'model/gun/'+model,'model/gun/'+model+'_tex_0']
                paths[field] = sorted(set(refs))
            report.append(dict(mech=ident,cabinId=cabin['id'],model=cabin['model'],
                references={field:{k:('present' if self.available(k) else 'missing' if k in self.meta else 'unlisted')
                                  for k in keys} for field,keys in paths.items()}))
        return report

def one(env, kind):
    found, = [o for o in env.objects if o.type.name==kind]
    return found

def texture(env):
    source = one(env,'Texture2D').read()
    stream = io.BytesIO()
    source.image.save(stream,'PNG')
    return source.m_Name, stream.getvalue()

def landing_models(scene, put):
    attachments = []
    for obj in scene.objects:
        if obj.type.name != 'SkinnedMeshRenderer':
            continue
        skin = obj.read()
        mesh = skin.m_Mesh.read()
        name = mesh.m_Name
        if name not in ('RW_4RPG_A01', 'RW_6Gatlin_A04'):
            continue
        data = MeshHandler(mesh)
        data.process()
        if len(skin.m_Bones)!=1 or np.any(np.asarray(data.m_BoneIndices)) or len(mesh.m_BindPose)!=1:
            raise ValueError('Expected single-socket geometry for '+name)
        bind = mesh.m_BindPose[0]
        socket = skin.m_Bones[0].read().m_GameObject.read().m_Name
        # Keep the mesh in source coordinates. Unity applies the authored bind matrix on the socket.
        matrix = [getattr(bind,'e%d%d'%(i,j)) for i in range(4) for j in range(4)]
        triangles = data.get_triangles()
        if len(triangles)!=len(skin.m_Materials) or len(data.m_Normals)!=len(data.m_Vertices):
            raise ValueError(name)
        out = io.BytesIO()
        out.write(struct.pack('<i',len(data.m_Vertices)))
        for column in (data.m_Vertices,data.m_Normals,data.m_UV0):
            out.write(np.asarray(column,dtype='<f4').tobytes())
        out.write(struct.pack('<i',len(triangles)))
        for i,faces in enumerate(triangles):
            indices = np.asarray(faces,dtype='<i4').flatten()
            out.write(struct.pack('<i',len(indices)))
            out.write(indices.tobytes())
            mat = skin.m_Materials[i].read()
            tex = dict(mat.m_SavedProperties.m_TexEnvs)['_MainTex'].m_Texture.read()
            png = io.BytesIO()
            tex.image.save(png,'PNG')
            put(name+str(i)+'.png',png.getvalue())
        put(name+'.bytes',out.getvalue())
        attachments.append(dict(mesh=name,socket=socket,matrix=matrix,vertices=len(data.m_Vertices)))
    if len(attachments)!=2:
        raise ValueError('Missing deployment attachments')
    return attachments

def build(root):
    lib = Library(root)
    for k in ('configsde','configsde2','configsde3','preload/fightpreload','initui','scene/pve_mechkill_dragon'):
        lib.read(k)
    inventory = lib.inventory()
    files = {}
    def put(key, data):
        files[key] = data
    arms = lib.rows('Gun')
    guns = lib.rows('AudioGun')
    effects = lib.rows('GunEffect')
    cues = {}
    for wid in sorted({r['id'] for r in lib.table('MechWeapon')} | {r['unlockWeapon'] for r in lib.table('MechLevel')}):
        if wid not in arms:
            continue
        gun = arms[wid]
        audio = guns.get(wid,{})
        take = audio.get('takeSource','').lower()
        key = 'sound/weapon/'+take
        if take and lib.available(key) and take.startswith('mech/'):
            cues[key] = True
    for k in ['sound/challenge/titan_fall','sound/mech/mech_turn']:
        cues[k] = True
    for k in cues:
        clip = one(lib.read(k),'AudioClip').read()
        raw, = clip.samples.values()
        if not raw.startswith(b'RIFF'):
            raise ValueError(k)
        put('Audio/'+k.split('/')[-1]+'.wav',raw)
    tail = lib.read('dynamic/p_jijiatail')
    texture_key, png = texture(tail)
    put(texture_key+'.png',png)
    tr = one(tail,'TrailRenderer').read_typetree()
    props = tr['m_Parameters']
    curve = props['widthCurve']['m_Curve']
    gradient = props['colorGradient']
    tint = dict(one(tail,'Material').read_typetree()['m_SavedProperties']['m_Colors'])['_TintColor']
    if one(tail,'Shader').read().m_ParsedForm.m_Name != 'Mobile/Particles/Alpha Blended':
        raise ValueError('Recheck the mobile blend mode')
    trail = dict(texture=texture_key,lifetime=tr['m_Time'],spacing=tr['m_MinVertexDistance'],
                 width=props['widthMultiplier'],widthKeys=curve,tint=tint,
                 colors=[dict(time=gradient['ctime'+str(i)]/65535,**gradient['key'+str(i)])
                         for i in range(gradient['m_NumColorKeys'])],
                 alpha=[dict(time=gradient['atime'+str(i)]/65535,value=gradient['key'+str(i)]['a'])
                        for i in range(gradient['m_NumAlphaKeys'])])
    cabins = lib.rows('MechCabin')
    profiles = [dict(mech=r['id'],**cabins[r['MechCabin_Id']]) for r in lib.table('Mech')]
    gun_cues = []
    for wid in sorted(arms):
        gun = arms[wid]
        fx = effects.get(gun.get('guneffect'),{})
        if fx.get('trail_tx','').lower()!='p_jijiatail':
            continue
        audio = guns.get(wid,{})
        key = 'sound/weapon/'+audio.get('takeSource','').lower()
        gun_cues.append(dict(weapon=wid,take=key.split('/')[-1] if key in cues else '',
                             gain=audio.get('takeVolume',1),delay=audio.get('takeDelay',0)))
    glass = lib.read('dynamic/p_jijiaglass02')
    glass_key, pic = texture(glass)
    put(glass_key+'.png',pic)
    color = dict(one(glass,'Material').read_typetree()['m_SavedProperties']['m_Colors'])['_Color']
    mounts = landing_models(lib.read('scene/pve_mechkill_dragon'),put)
    put('Profile.json',encode(dict(trail=trail,profiles=profiles,guns=gun_cues,landing=mounts,
                                  glass=glass_key,glassTint=color)))
    for key in ['paodan_jipao','paodan_jianong','paodan_huojiandan','pve_mine_a01']:
        env = lib.read('model/gun/'+key)
        mesh, = [o.read() for o in env.objects if o.type.name=='Mesh'
                 and (o.peek_name().startswith('PaoDan_') or o.peek_name()=='RW_Mine_A01')]
        data = MeshHandler(mesh)
        data.process()
        indices = np.vstack(data.get_triangles()).flatten()
        body = struct.pack('<i',len(data.m_Vertices))
        body += np.asarray(data.m_Vertices,dtype='<f4').tobytes()+np.asarray(data.m_UV0,dtype='<f4').tobytes()
        body += struct.pack('<i',len(indices))+np.asarray(indices,dtype='<i4').tobytes()
        put(('RW_Mine_A01' if key=='pve_mine_a01' else key)+'.bytes',body)
    for k in ['model/gun/rw_floating_a01','model/gun/rw_floating_a02']:
        lib.read(k)
    for key,data in files.items():
        p = OUTPUT/safe(key)
        p.parent.mkdir(parents=True,exist_ok=True)
        if not p.exists() or p.read_bytes()!=data:
            p.write_bytes(data)
    report = dict(build=760, version='4.9.18', source=PACK, configs=lib.table_root.name,
                  bundles=lib.checked,excludedCache=sorted(lib.rejected),
                  artifacts={k:sha(v) for k,v in files.items()},mechs=inventory)
    payload = encode(report)
    write(root/'Reviews'/('Combat-'+sha(payload)[:12]+'.json'),payload)
    (PROJECT/'Logs').mkdir(exist_ok=True)
    (PROJECT/'Logs'/'Combat760.json').write_bytes(payload)
    print('Checked',len(lib.checked),'bundles;',len(profiles),'profiles;',len(gun_cues),'trail bindings;',len(cues),'audio samples')
    print('Raid',next(x for x in inventory if x['mech']==211101)['references']['unlockWeapon'])

if __name__ == '__main__':
    build(Path(sys.argv[1]).resolve())
