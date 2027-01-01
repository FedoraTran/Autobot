"""Import the original mech guns, launchers, swords, cockpits, body badges and light probes.

Usage: python Tools/import_mech_pack.py ../Tu-lieu/DeviceImport/4.9.18/BlueStacks-760 ../Tu-lieu/DeviceImport/4.9.18/MechModule-0.1.1.1

The second folder holds the official mech pack ("Armor 0.1.1.1") that the client loads before a mech match.
The first one supplies the configuration tables and the scenes. Clips are sampled at 30 frames per second
for the bones that move the visible mesh and for the effect sockets.
"""
import hashlib
import json
import struct
import sys
from pathlib import Path

import numpy as np

from import_live_combat import Library, PROJECT
import UnityPy

from mech_pack import MeshHandler, Prefab, picture, skins, solids, spin

OUT = PROJECT/'Assets/Resources/Combat760'
STAGES = PROJECT/'Assets/Resources/Stages'
RATE = 30
SOCKETS = ('FirePoint', 'MuzzleFlash', 'HotLight')
BODIES = ('HeavyShock001', 'HeavyShock003', 'HeavyShock004', 'LightSpy001', 'LightSpy003',
          'MainBattle001', 'MainBattle002', 'MainBattle003')
# Stage folder: scene, PC units per metre, turn of the scene axes and shift in metres. The same values as in
# import_mech_rules.py and import_gates.py.
TURNED = np.array([[0, 0, -1], [0, 1, 0], [1, 0, 0]], float)
C, S = np.cos(np.radians(60)), np.sin(np.radians(60))
PLACES = {
    'Energy': ('jijia_pvp_nengyuanzhan', .45, np.eye(3), (-38, 28, 0)),
    'Headquarters': ('mech_pvp_ow_test', .46, np.eye(3), (-21, 0, 0)),
    'Depot': ('mech_pvp_junxieku', .45, np.eye(3), (0, 16.7, 0)),
    'Service': ('mech_pvp_iceworld', .45, None, None),
    'Griffin': ('mech_pvp_city', .43, TURNED, (57, 8, 0)),
    'GriffinCTF': ('mech_pvp_city_ctf', .43, TURNED, (0, 8, 0)),
}


def text(value):
    raw = value.encode()
    assert len(raw) < 128
    return bytes([len(raw)])+raw


def floats(a):
    return np.asarray(a, '<f4').tobytes()


def ints(a):
    return np.asarray(a, '<i4').reshape(-1).tobytes()


def split(m):
    """Position, quaternion and even scale of a matrix."""
    scale = np.cbrt(max(1e-12, np.linalg.det(m[:3, :3])))
    r = m[:3, :3]/scale
    # Four times the products of all pairs out of x, y, z and w. The row of the largest one gives every sign, also for half a
    # turn, where w is nought.
    pairs = np.array([
        [1+r[0, 0]-r[1, 1]-r[2, 2], r[1, 0]+r[0, 1], r[0, 2]+r[2, 0], r[2, 1]-r[1, 2]],
        [r[1, 0]+r[0, 1], 1-r[0, 0]+r[1, 1]-r[2, 2], r[2, 1]+r[1, 2], r[0, 2]-r[2, 0]],
        [r[0, 2]+r[2, 0], r[2, 1]+r[1, 2], 1-r[0, 0]-r[1, 1]+r[2, 2], r[1, 0]-r[0, 1]],
        [r[2, 1]-r[1, 2], r[0, 2]-r[2, 0], r[1, 0]-r[0, 1], 1+r[0, 0]+r[1, 1]+r[2, 2]]])
    q = pairs[np.argmax(np.diag(pairs))]
    return np.r_[m[:3, 3], q*np.copysign(1, q[3])/np.linalg.norm(q), scale]


class Skins:
    """Textures shared by several prefabs are written once."""
    def __init__(self, folder):
        self.folder, self.known = folder, {}

    def named(self, path):
        """The holder in a texture file pairs every material name with its texture."""
        env = UnityPy.load(str(path))
        files = {o.path_id: o.read() for o in env.objects if o.type.name == 'Texture2D'}
        pairs = {}
        for o in env.objects:
            if o.type.name == 'MonoBehaviour':
                t = o.read_typetree()
                for name, place in zip(t['materialNames'], t['mainTextures']):
                    pairs[name] = self.add(files[place['m_PathID']])
        return pairs

    def add(self, image):
        rgb = image.image.convert('RGB')
        code = hashlib.sha1(rgb.tobytes()).hexdigest()
        if code not in self.known:
            name = image.m_Name if image.m_Name not in self.known.values() else image.m_Name+'_'+code[:4]
            rgb.save(self.folder/(name+'.png'))
            self.known[code] = name
        return self.known[code]


def mesh_block(shape, move=None):
    v, n = shape.v, shape.n
    if move is not None:
        v = (np.c_[v, np.ones(len(v))]@move.T)[:, :3]
        turn = move[:3, :3]/np.cbrt(np.linalg.det(move[:3, :3]))
        n = n@turn.T
    out = struct.pack('<i', len(v))+floats(v)+floats(n)+floats(shape.uv)+struct.pack('<i', len(shape.faces))
    return out+b''.join(struct.pack('<i', f.size)+ints(f) for f in shape.faces)


def surfaces(prefab, node, names, pairs, lone=None):
    """Texture and highlight strength of every submesh."""
    look = next(c for kind in ('SkinnedMeshRenderer', 'MeshRenderer') for k, c in prefab.parts(kind) if k == node)
    out = b''
    for name, place in zip(names, look.m_Materials):
        values = dict((k, v) for k, v in place.read().m_SavedProperties.m_Floats)
        out += text(pairs.get(name) or lone or next(iter(pairs.values())))
        out += struct.pack('<2f', values.get('_SpecularFactor', 0), values.get('_Shininess', 0))
    return out


def first_person(source, name, textures):
    path = source/'gunfps'/(name.lower()+'_fps')
    p = Prefab(path)
    parts = [part for part in skins(p) if p.name(part[0]) != 'Body']
    assert len(parts) == 1, name
    node, names, shape = parts[0]
    nodes = list(dict.fromkeys(shape.bones+[p.find(s) for s in SOCKETS if p.find(s) is not None]))
    order = [nodes.index(b) for b in shape.bones]
    pairs = textures.named(source/'gunfps'/(name.lower()+'_fex_0'))
    out = [mesh_block(shape), surfaces(p, node, names, pairs)]
    index = np.array(order)[shape.i]
    out += [ints(index), floats(shape.w), struct.pack('<i', len(nodes))]
    bind = {b: m for b, m in zip(shape.bones, shape.bind)}
    for k in nodes:
        out += [text(p.name(k)), floats(bind.get(k, np.eye(4)))]
    clips = {n: c for n, c in p.clips.items()}
    out.append(struct.pack('<i', len(clips)))
    for n, clip in sorted(clips.items()):
        frames = max(1, int(np.ceil(clip.length*RATE))+1)
        out += [text(n), struct.pack('<fi', float(clip.length), frames)]
        for f in range(frames):
            world = p.pose(clip, min(clip.length, f/RATE))
            out.append(floats([split(world[k]) for k in nodes]))
    raw = b''.join(out)
    (OUT/'Arms'/('Fps_'+name+'.bytes')).write_bytes(raw)
    return dict(name=name, vertices=len(shape.v), bones=[p.name(k) for k in nodes],
                clips={n: round(float(c.length), 3) for n, c in clips.items()}, size=len(raw))


def held(source, name, textures):
    """A gun in the hands of a mech. The root of the prefab lies on the weapon bone."""
    p = Prefab(source/'gun'/name.lower())
    world = p.pose(None, 0, p.root)
    node, names, shape = next(iter(solids(p)))
    # The later swords have no muzzle point.
    fire = p.find('FirePoint')
    fire = p.find('Bone_S_weapon') if fire is None else fire
    pairs = textures.named(source/'gun'/(name.lower()+'_tex_0'))
    raw = mesh_block(shape, world[node])+surfaces(p, node, names, pairs)
    raw += floats(split(world[p.find('Bone_S_weapon')]))+floats(world[fire][:3, 3])
    (OUT/'Arms'/(name+'.bytes')).write_bytes(raw)
    return dict(name=name, vertices=len(shape.v), size=len(raw))


def cockpit(source, model, paints, folder):
    p = Prefab(source/'cabin'/model.lower())
    world = p.pose(None, 0, p.root)
    # The other meshes below it are boot screens, cracks and warnings that stay hidden until they are needed.
    out = [mesh_block(shape, world[node]) for node, _, shape in solids(p) if p.name(node).startswith('Cabin_')]
    assert len(out) == 1, model
    (folder/(model+'.bytes')).write_bytes(out[0])
    for paint in paints:
        picture(source/'cabin'/f'{model.lower()}_tex_{paint}').image.convert('RGB').save(folder/f'{model}_{paint}.png')
    return dict(name=model, paints=paints, size=len(out[0]))


def badge(source, body):
    """The emblem mesh of a body, and the second texture coordinates that its paint uses."""
    p = Prefab(source/'tpsrole'/('rw_'+body.lower()))
    known = (PROJECT/'Assets/Resources/Models'/f'RW_{body}.bytes').read_bytes()
    count = struct.unpack('<i', known[:4])[0]
    points = np.frombuffer(known[4:4+12*count], '<f4').reshape(-1, 3)
    for o in p.env.objects:
        if o.type.name != 'Mesh' or o.read().m_Name != 'RW_'+body:
            continue
        h = MeshHandler(o.read())
        h.process()
        if len(h.m_Vertices) == count and np.allclose(np.array(h.m_Vertices)[:, :3], points, atol=1e-5):
            (OUT/'Arms'/f'Coat_RW_{body}.bytes').write_bytes(floats(np.array(h.m_UV1)[:, :2]))
            break
    else:
        raise ValueError('No matching mesh for '+body)
    shape = next(s for _, _, s in skins(p) if s.name.endswith('_HZ'))
    raw = mesh_block(shape)+ints(shape.i)+floats(shape.w)+struct.pack('<i', len(shape.bones))
    for b, m in zip(shape.bones, shape.bind):
        raw += text(p.name(b))+floats(m)
    (OUT/'Arms'/('Badge_RW_'+body+'.bytes')).write_bytes(raw)


def basis(n):
    x, y, z = n.T
    return np.c_[np.ones(len(n)), y, z, x, x*y, y*z, 3*z*z-1, x*z, x*x-y*y]


def probes(lib, stage, scene, scale, turn, shift):
    env = lib.read('scene/'+scene)
    t = next(o.read_typetree() for o in env.objects if o.type.name == 'LightProbes')
    sky = next(o.read_typetree() for o in env.objects if o.type.name == 'RenderSettings')
    assert sky['m_AmbientMode'] == 3, stage
    ambient = [sky['m_AmbientSkyColor'][c] for c in 'rgb']
    points = np.array([[p['x'], p['y'], p['z']] for p in t['m_Data']['m_Positions']])
    light = np.array([[c['sh[%2d]' % i] for i in range(27)] for c in t['m_BakedCoefficients']]).reshape(-1, 3, 9)
    assert len(points) == len(light) > 0, stage
    # The light of a turned stage is refitted to the turned axes. Both bases span the same functions.
    way = np.random.default_rng(1).normal(size=(200, 3))
    way /= np.linalg.norm(way, axis=1)[:, None]
    refit = np.linalg.lstsq(basis(way@turn.T), basis(way), rcond=None)[0]
    light = np.einsum('ij,pcj->pci', refit, light)
    place = (points@turn.T+np.asarray(shift, float))*scale
    cells = np.array([[c[f'{key}[{i}]'] for key in ('indices', 'neighbors') for i in range(4)]
                      for c in t['m_Data']['m_Tetrahedralization']['m_Tetrahedra']])
    (STAGES/stage/'Probes.bytes').write_bytes(floats(ambient)+struct.pack('<i', len(place))+np.concatenate(
        [np.c_[place], light.reshape(-1, 27)], 1).astype('<f4').tobytes()+struct.pack('<i', len(cells))+ints(cells))
    return dict(stage=stage, probes=len(place), cells=len(cells), ambient=[round(v, 3) for v in ambient],
                mean=[round(float(v), 3) for v in light[:, :, 0].mean(0)])


# The three attributes a finish can bring: the text the client shows and the number it adds.
GAINS = {8: ('Legs Endurance', 'leg'), 4: ('Mech Thickness', 'thick'), 18: ('Weapon Cooling', 'cool')}


def coats(lib, source, folder):
    """Paint patterns, emblems and the entries of the MechPaint table. Entry colours come from MechColor.

    A finish is either an item of its own (stock) or is mixed from materials and cans of the chosen colour.
    """
    colors, found = lib.rows('MechColor'), []
    for code, row in sorted(lib.rows('MechPaint').items()):
        name = row['tex']
        if name:
            picture(source/'tpsrole'/name.lower()).image.convert(
                'RGBA' if row['type'] == 2 else 'RGB').save(folder/(name[:-4]+'.png'))
        entry = dict(id=code, name=row['name'].replace('Bedge', 'Badge'), kind=row['type'], icon=row['icon'],
                     texture=name[:-4] if name else '', colors=[colors[c]['color'] for c in row['color']],
                     stock=row['makeType'] == 2, needs=row['materials'], counts=row['materialsNum'],
                     cans=row['spraysNum'], jars=[colors[c]['paintId'] for c in row['color']])
        if row['subType'] in GAINS:
            text, key = GAINS[row['subType']]
            # The table writes the cooling as a share of 1 percent more (101), the text of the client as +10.
            gain = {'leg': 10, 'thick': 2, 'cool': 10}[key]
            entry.update({key: gain, 'note': f'{text} +{gain}'})
        found.append(entry)
    return found


def main(tables, pack):
    lib, source = Library(tables), pack/'Raw/model'
    items, grenades = lib.rows('Item'), lib.rows('Grenade')
    rules = json.loads((OUT/'Mechanics.json').read_bytes())
    roster = json.loads((OUT.parent/'Archive49/Rules.json').read_bytes())
    mechs, cabins = lib.rows('Mech'), lib.rows('MechCabin')
    for folder in ('Arms', 'Cabin'):
        (OUT/folder).mkdir(exist_ok=True)
        for old in (OUT/folder).glob('*'):
            if old.suffix in ('.bytes', '.png'):
                old.unlink()
    textures = Skins(OUT/'Arms')

    def art(code):
        """First-person name with the class, and the shared third-person name without it."""
        name = items[code]['resource']
        assert items[code]['tex'] == 0, name
        return name, name.rsplit('_', 1)[0]

    index = dict(guns=[], launchers=[], blades=[], cabins=[])
    for w in rules['weapons']:
        index['guns'].append(dict(id=w['id'], view=art(w['id'])[0], held=art(w['id'])[1]))
    skills = {s['unlockSkill'] for s in roster['fits']+roster['roster']+[roster['raidSuit']]+roster['storeSuits'] if s['skillType'] == 2}
    for code in sorted(skills | {s['id'] for s in rules['skills'] if s['id'] in lib.rows('Rocket')}):
        if code not in grenades or grenades[code]['launcher'] not in items:
            continue
        view, hand = art(grenades[code]['launcher'])
        if (source/'gunfps'/(view.lower()+'_fps')).exists():
            index['launchers'].append(dict(id=code, view=view, held=hand))
    for b in rules['blades']:
        index['blades'].append(dict(id=b['id'], view=art(b['id'])[0], held=art(b['id'])[1]))
    paints = {}
    for code, row in mechs.items():
        c = cabins[row['MechCabin_Id']]
        if not (source/'cabin'/f"{c['model'].lower()}_tex_{c['texid']}").exists():
            continue
        paints.setdefault(c['model'], set()).add(c['texid'])
        index['cabins'].append(dict(id=code, view=f"{c['model']}", held=f"{c['model']}_{c['texid']}"))

    report = dict(fps=[], held=[], cabins=[], probes=[])
    rows = index['guns']+index['launchers']+index['blades']
    for name in sorted({r['view'] for r in rows}):
        report['fps'].append(first_person(source, name, textures))
    for name in sorted({r['held'] for r in rows}):
        report['held'].append(held(source, name, textures))
    for model, used in sorted(paints.items()):
        report['cabins'].append(cockpit(source, model, sorted(used), OUT/'Cabin'))
    for body in BODIES:
        badge(source, body)
    index['coats'] = coats(lib, source, OUT/'Arms')
    for stage, (scene, scale, turn, shift) in PLACES.items():
        if turn is None:
            # Service is turned by 60 degrees. Its shift was fitted to the ten spawn points.
            turn = np.array([[C, 0, -S], [0, 1, 0], [S, 0, C]])
            shift = np.array([-9.891, 14*scale, 9.868])/scale
        report['probes'].append(probes(lib, stage, scene, scale, turn, shift))
    report['probes'].append(probes(lib, 'Dragon', 'pve_mechkill_dragon', .5, TURNED, (0, -2.524, -32.006)))
    (OUT/'Arms.json').write_text(json.dumps(index, indent=1)+'\n', encoding='utf8')
    (PROJECT/'Logs/MechPack760.json').write_text(json.dumps(report, indent=1)+'\n', encoding='utf8')
    print(report['held'][:3], report['cabins'], report['probes'])
    print({k: len(v) for k, v in index.items()}, 'textures', len(textures.known),
          'total MB', round(sum(f.stat().st_size for d in ('Arms', 'Cabin') for f in (OUT/d).glob('*'))/1e6, 1))


if __name__ == '__main__':
    main(Path(sys.argv[1]), Path(sys.argv[2]))
