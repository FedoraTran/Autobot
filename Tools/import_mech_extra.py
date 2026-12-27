"""Generate interchangeable gear, ability tuning and bone-local hit volumes from the supplied build 760."""
import json
from pathlib import Path
import struct
import sys
import numpy as np
from UnityPy.helpers.MeshHelper import MeshHandler
from import_live_combat import Library, OUTPUT, PROJECT


def vector(value):
    return dict(x=value.x, y=value.y, z=value.z)


def hit_shapes(lib, body):
    env = lib.read('model/colliders/' + body.lower() + 'phy')
    out = []
    for obj in env.objects:
        if not obj.type.name.endswith('Collider'):
            continue
        t = obj.read()
        shape = dict(bone=t.m_GameObject.read().m_Name, center=vector(t.m_Center))
        if obj.type.name == 'BoxCollider':
            shape.update(size=vector(t.m_Size))
        elif obj.type.name == 'CapsuleCollider':
            shape.update(radius=t.m_Radius, height=t.m_Height, direction=t.m_Direction)
        elif obj.type.name == 'SphereCollider':
            shape.update(radius=t.m_Radius)
        else:
            raise ValueError(obj.type.name)
        out.append(shape)
    assert out, body
    return dict(body=body, shapes=out)


def model(lib, key):
    env = lib.read('model/gun/' + key.lower())
    data = MeshHandler(next(o.read() for o in env.objects if o.type.name == 'Mesh'))
    data.process()
    indices = np.vstack(data.get_triangles()).flatten()
    body = struct.pack('<i', len(data.m_Vertices))
    body += np.asarray(data.m_Vertices, dtype='<f4').tobytes() + np.asarray(data.m_UV0, dtype='<f4').tobytes()
    body += struct.pack('<i', len(indices)) + np.asarray(indices, dtype='<i4').tobytes()
    (OUTPUT / (key + '.bytes')).write_bytes(body)


def build(root):
    lib = Library(root)
    hero = json.loads((OUTPUT.parent/'Archive49/Rules.json').read_bytes())
    items = lib.rows('Item')
    hot = {r['itemId']: r['gem'] for r in lib.table('Shop') if r.get('mech') == 15 and r['visible']}
    stats = {k:lib.rows(k) for k in ['Rocket','Shield','Grenade','Mine','Battery','Gun','Role']}
    missing = {}
    def icon(code, skill):
        art = items[code]['spriteName'].lower()
        for name in (art, art.rsplit('_', 1)[0] + '_1'):
            sub = 'Archive49/Hud' if skill else 'Combat760/UI/Hangar'
            dest = OUTPUT.parent / sub / (name + '.png')
            if not dest.exists():
                key = 'ui/images/icon/item/' + name
                if not lib.available(key):
                    continue
                env = lib.read(key)
                next(o.read().image for o in env.objects if o.type.name == 'Texture2D').save(dest)
            if name != art:
                missing[art] = name
            return name
        missing[art] = ''
        return art

    mobility = []
    for name,fields in [('Flight','boostVelocity_base boostRise hotRatio velocityBar riseBar boostActiveTime'),
                        ('Fade','boostVelocity_base velocityBar meleebuff fade appear')]:
        for r in lib.table(name):
            mobility.append({k:r[k] for k in ('id '+fields).split()})
    cores = []
    mech = lib.rows('Mech')
    core = lib.rows('MechCore')
    for index,suit in enumerate(hero['roster']):
        entry = mech[suit['id']]
        row = core[entry['core']]
        art = row['icon'].lower()
        key = 'ui/images/icon/mechchips/' + art
        if lib.available(key):
            env = lib.read(key)
            next(o.read().image for o in env.objects if o.type.name=='Texture2D').save(OUTPUT/'UI/Hangar'/(art+'.png'))
        else:
            missing[art] = ''
            art = ''
        cores.append(dict(row,source=index,art=art,level=entry['core_level']))
    parts, skills = [], []
    for r in lib.table('MechParts'):
        code = r['id']
        data = dict(id=code, title=items[code]['name'], art=icon(code, False),
                    slot=r['position']-10001, tier=r['mechType'][0], gen=min(r['mechGeneration']),
                    advanced=bool(r['inBag']), quality=r['quality'], level=r['unlockLevel'])
        data.update({k:v[0] for k,v in r.items() if isinstance(v,list) and not k.startswith('mech')})
        parts.append(data)
    for r in lib.table('MechSkill'):
        if not r['inBag']:
            continue
        code = r['id']
        data = dict(unlockSkill=code, skillName=items[code]['name'].strip(), skillArt=icon(code, True),
                    skillType=r['type'], skillLevel=r['unlockLevel'], skillTier=r['mechType'][0],
                    skillGen=min(r['mechGeneration']), skillPrice=hot.get(code,0),
                    skillQuality=r['quality'], skillInfo=r['info'])
        data.update({k:r[k] for k in ('activeEn','lossEnPerSec','CTF_Drop')})
        for key, fields in [('Rocket','rocketNum rocketFreq rocketReload rocketVelocity rocketDistribution'),
                            ('Shield','shieldDmgAbsorb shieldReduceVelocity'),
                            ('Mine','maintain radar maxNum mineNum mineDistribution')]:
            if code in stats[key]:
                data.update({k:stats[key][code][k] for k in fields.split()})
        if code in stats['Grenade']:
            g = stats['Grenade'][code]
            data.update(skillPower=g['maxDamage'],skillRadius=g['blastRange'],skillMin=g['minDamage'],skillTrail=g['trailFx'])
        if code in stats['Battery']:
            b = stats['Battery'][code]
            gun = stats['Gun'][b['weaponId']]
            data.update(maintain=b['maintain'],developeTime=b['developeTime'],turretRange=gun['maximumRange'],
                        turretDamage=gun['basicDamage'],turretDelay=gun['shootSpeed'])
        skills.append(data)
    assert set(hot) == {r['unlockSkill'] for r in skills if r['skillPrice']}
    bodies = list(dict.fromkeys(r['body'] for r in hero['roster']))
    bodies.extend(stats['Role'][i]['tp'] for i in (5203,5205,5206,5208,5004))
    hits = [hit_shapes(lib, body) for body in bodies]
    for name in ('float_install','float_blast'):
        env = lib.read('sound/mech/'+name)
        clip = next(o.read() for o in env.objects if o.type.name=='AudioClip')
        (OUTPUT/'Audio'/(name+'.wav')).write_bytes(clip.samples[name+'.wav'])
    for name in ('RW_Floating_A01','RW_Floating_A02'):
        model(lib, name)
    (OUTPUT/'Extra.json').write_text(json.dumps(dict(parts=parts,skills=skills,hits=hits,mobility=mobility,cores=cores),
                                               ensure_ascii=False,separators=(',',':')),encoding='utf8')
    report = dict(cores=len(cores),parts=len(parts), advanced=sum(p['advanced'] for p in parts), skills=len(skills), hot=hot,
                  hitShapes={e['body']:len(e['shapes']) for e in hits}, iconSubstitutions=missing)
    print(report)
    report.update(bundles=lib.checked, tableSource=lib.table_root.name)
    (PROJECT/'Logs/Extra760.json').write_text(json.dumps(report,indent=2),encoding='utf8')


if __name__ == '__main__':
    build(Path(sys.argv[1]))
