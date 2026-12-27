"""Import the moving gates of the spawn rooms.

Usage: python Tools/import_gates.py ../Tu-lieu/DeviceImport/4.9.18/BlueStacks-760

The stage importer kept only the static batches of each scene, so the gates were missing. The MechDoor
table supplies their closed and open positions. The scene bundles supply the meshes, the materials and
the oriented boxes. Every gate is written in the PC coordinates of its stage, in the closed position.
"""
import json
import struct
import sys
from pathlib import Path

import numpy as np
from UnityPy.helpers.MeshHelper import MeshHandler

from import_live_combat import Library, PROJECT, sha
from import_mech_rules import STAGES

# Stage folder: scene, map id, PC units per metre, rotation from scene axes to PC axes and shift in metres.
SAME = np.eye(3)
TURNED = np.array([[0, 0, -1], [0, 1, 0], [1, 0, 0]], float)
LAYOUT = {
    'Energy': ('jijia_pvp_nengyuanzhan', 150, .45, SAME, (-38, 28, 0)),
    'Griffin': ('mech_pvp_city', 155, .43, TURNED, (57, 8, 0)),
    'GriffinCTF': ('mech_pvp_city_ctf', 158, .43, TURNED, (0, 8, 0)),
}
SHARED = STAGES/'Gate'


def vec(v):
    return np.array([v.x, v.y, v.z])


def quaternion(m):
    """Unit quaternion x, y, z, w of a rotation matrix."""
    w = np.sqrt(max(0, 1+m[0, 0]+m[1, 1]+m[2, 2]))/2
    x = np.sqrt(max(0, 1+m[0, 0]-m[1, 1]-m[2, 2]))/2
    y = np.sqrt(max(0, 1-m[0, 0]+m[1, 1]-m[2, 2]))/2
    z = np.sqrt(max(0, 1-m[0, 0]-m[1, 1]+m[2, 2]))/2
    q = np.array([np.copysign(x, m[2, 1]-m[1, 2]), np.copysign(y, m[0, 2]-m[2, 0]), np.copysign(z, m[1, 0]-m[0, 1]), w])
    return q/np.linalg.norm(q)


class Scene:
    def __init__(self, env):
        self.nodes, self.name, self.parts = {}, {}, {}
        for o in env.objects:
            if o.type.name == 'Transform':
                t = o.read()
                self.nodes[o.path_id] = t
                self.name[o.path_id] = t.m_GameObject.read().m_Name
                self.parts[t.m_GameObject.path_id] = o.path_id
        self.boxes, self.meshes, self.looks = {}, {}, {}
        for o in env.objects:
            kind = o.type.name
            if kind not in ('BoxCollider', 'MeshFilter', 'MeshRenderer'):
                continue
            c = o.read()
            node = self.parts.get(c.m_GameObject.path_id)
            store = {'BoxCollider': self.boxes, 'MeshFilter': self.meshes, 'MeshRenderer': self.looks}[kind]
            store.setdefault(node, []).append(c)

    def local(self, key):
        t = self.nodes[key]
        x, y, z = vec(t.m_LocalRotation)
        a = np.array([[0, -z, y], [z, 0, -x], [-y, x, 0]])
        m = np.eye(4)
        m[:3, :3] = (np.eye(3)+2*a@(a+t.m_LocalRotation.w*np.eye(3)))@np.diag(vec(t.m_LocalScale))
        m[:3, 3] = vec(t.m_LocalPosition)
        return m

    def world(self, key):
        m = self.local(key)
        parent = self.nodes[key].m_Father.m_PathID
        return self.world(parent)@m if parent in self.nodes else m

    def below(self, key):
        yield key
        for child in self.nodes[key].m_Children:
            if child.m_PathID in self.nodes:
                yield from self.below(child.m_PathID)


def text(value):
    raw = value.encode()
    assert len(raw) < 128
    return bytes([len(raw)])+raw


def shader(material, shared):
    """Shader name. The scenes borrow some shaders from the bundle that loads before every fight."""
    slot = material.m_Shader
    try:
        return slot.read().m_ParsedForm.m_Name
    except (FileNotFoundError, KeyError):
        if slot.m_PathID in shared:
            return shared[slot.m_PathID].read().m_ParsedForm.m_Name
        return {10701: 'Mobile/VertexLit'}[slot.m_PathID]


def preload(lib):
    return {o.path_id: o for o in lib.read('preload/fightpreload').objects if o.type.name == 'Shader'}


def look(material, stage, textures, shared):
    """Material line of one renderer: kind, textures, tint, tilings, motion and gain."""
    m = material.read()
    maps = {e[0]: e[1] for e in m.m_SavedProperties.m_TexEnvs}
    colors = {e[0]: e[1] for e in m.m_SavedProperties.m_Colors}
    floats = {e[0]: e[1] for e in m.m_SavedProperties.m_Floats}
    if m.m_Name in ('jijia_nyz_A02', 'jijia_nyz_tx'):
        # Both sheets already belong to the stage. The first one is metal in the flat ambient light, the second one glows.
        code = maps['_MainTex'].m_Texture.path_id
        path = f'Stages/{stage}/Surface{code}'
        assert (PROJECT/'Assets/Resources'/(path+'.png')).exists(), path
        glow = m.m_Name.endswith('tx')
        tint = colors['_TintColor'] if glow else colors['_Color']
        return dict(kind=1 if glow else 5, main=path, detail='', tint=[tint.r, tint.g, tint.b, tint.a],
                    tile=[1, 1, 0, 0], scroll=[0, 0, 0, 0], gain=1)
    name = shader(m, shared)

    def save(slot):
        image = maps[slot].m_Texture.read()
        SHARED.mkdir(exist_ok=True)
        image.image.save(SHARED/(image.m_Name+'.png'))
        textures.add(image.m_Name)
        return 'Stages/Gate/'+image.m_Name

    # All three shaders add their light. Two of them are tinted by _Color, their _TintColor is a leftover.
    if name == 'GWebtop/Transparent/Tint Color Alpha Add':
        tint, tile = colors['_Color'], maps['_MainTex'].m_Scale
        assert (tile.x, tile.y) == (1, 1), m.m_Name
        return dict(kind=1, main=save('_MainTex'), detail='', tint=[tint.r, tint.g, tint.b, tint.a],
                    tile=[1, 1, 0, 0], scroll=[0, 0, 0, 0], gain=1)
    if name == 'GWebtop/Environment/Scroll 2 Layers Blended':
        kind, second, tint = 2, '_DetailTex', colors['_Color']
        motion = [floats.get(k, 0) for k in ('_ScrollX', '_ScrollY', '_Scroll2X', '_Scroll2Y')]
    else:
        assert name == 'CGwell FX/Displacement Map Add', name
        kind, second, tint = 3, '_NoiseTex', colors['_TintColor']
        motion = [floats['_ForceX'], floats['_ForceY'], floats['_HeatTime'], 0]
    tile, fine = maps['_MainTex'].m_Scale, maps[second].m_Scale
    return dict(kind=kind, main=save('_MainTex'), detail=save(second), tint=[tint.r, tint.g, tint.b, tint.a],
                tile=[tile.x, tile.y, fine.x, fine.y], scroll=motion, gain=1)

def main(root):
    lib = Library(root)
    table = lib.table('MechDoor')
    report, textures, shared = {}, set(), preload(lib)
    for stage, (key, mapid, scale, turn, shift) in LAYOUT.items():
        scene = Scene(lib.read('scene/'+key))
        rows = [r for r in table if r['mapid'] == mapid]
        assert rows, stage

        def place(points, offset):
            """Scene metres to PC units, after the move to the closed position."""
            return ((np.asarray(points)+offset)@turn.T+np.asarray(shift, float))*scale

        out = [struct.pack('<i', len(rows))]
        listing = []
        for row in rows:
            # The table stores local positions. Take the node of that name that stands at the closed one.
            offset, node = min(((np.array(row['close'])-scene.local(k)[:3, 3], k) for k, n in scene.name.items()
                                if n == row['name']), key=lambda e: np.linalg.norm(e[0]))
            assert np.linalg.norm(offset) < 1.5, (row['name'], offset)
            parent = scene.nodes[node].m_Father.m_PathID
            frame = scene.world(parent)[:3, :3] if parent in scene.nodes else np.eye(3)
            offset = frame@offset
            move = turn@frame@(np.array(row['open'])-np.array(row['close']))*scale
            boxes, parts = [], []
            for k in scene.below(node):
                m = scene.world(k)
                for c in scene.boxes.get(k, []):
                    if c.m_IsTrigger or not c.m_Enabled:
                        continue
                    axes = turn@m[:3, :3]
                    size = np.linalg.norm(axes, axis=0)
                    spin = axes/size
                    assert np.allclose(spin.T@spin, np.eye(3), atol=1e-3) and np.linalg.det(spin) > 0, row['name']
                    center = place((m@np.r_[vec(c.m_Center), 1])[:3], offset)
                    boxes.append(struct.pack('<10f', *center, *(size*np.abs(vec(c.m_Size))*scale), *quaternion(spin)))
                if k not in scene.meshes or k not in scene.looks:
                    continue
                try:
                    mesh = scene.meshes[k][0].m_Mesh.read()
                except FileNotFoundError:
                    continue  # The collision cubes use Unity's built-in mesh and stay invisible.
                shape = MeshHandler(mesh)
                shape.process()
                points = place((np.c_[np.array(shape.m_Vertices)[:, :3], np.ones(len(shape.m_Vertices))]@m.T)[:, :3], offset)
                uv = np.array(shape.m_UV0)[:, :2]
                mirrored = np.linalg.det(m[:3, :3]) < 0
                for faces, material in zip(shape.get_triangles(), scene.looks[k][0].m_Materials):
                    ids = np.array(faces)
                    if mirrored:
                        ids = ids[:, ::-1]
                    used, index = np.unique(ids, return_inverse=True)
                    style = look(material, stage, textures, shared)
                    head = struct.pack('<i', style['kind'])+text(style['main'])+text(style['detail'])
                    head += struct.pack('<4f4f4f1f', *style['tint'], *style['tile'], *style['scroll'], style['gain'])
                    parts.append(head+struct.pack('<i', len(used))+points[used].astype('<f4').tobytes()+uv[used].astype('<f4').tobytes()
                                 + struct.pack('<i', index.size)+index.astype('<i4').reshape(-1).tobytes())
            assert boxes and parts, row['name']
            out.append(text(row['name'])+struct.pack('<3f', *move)+struct.pack('<i', len(boxes))+b''.join(boxes)
                       + struct.pack('<i', len(parts))+b''.join(parts))
            listing.append(dict(name=row['name'], move=[round(float(v), 3) for v in move], boxes=len(boxes), parts=len(parts)))
        raw = b''.join(out)
        (STAGES/stage/'Gates.bytes').write_bytes(raw)
        report[stage] = dict(scene=key, sha256=sha(raw), gates=listing)
        print(stage, len(raw), 'bytes', [(g['name'], g['move'], g['boxes'], g['parts']) for g in listing])
    report['textures'] = sorted(textures)
    (PROJECT/'Logs'/'GateSources760.json').write_text(json.dumps(report, indent=2)+'\n', encoding='utf8')
    print(sorted(textures))


if __name__ == '__main__':
    main(Path(sys.argv[1]))
