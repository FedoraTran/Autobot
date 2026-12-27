"""Rebuild the visible sections of the stages with one section per original material.

Geometry.bytes keeps its layout, spawn points and collision hull. Looks.bytes describes the material of every section.
Usage: import_stage_looks.py <device folder> [stage...]
"""
import io
import json
import struct
import sys
import zipfile
from pathlib import Path

import numpy as np
import UnityPy
from UnityPy.helpers.MeshHelper import MeshHandler

from import_gates import SAME, STAGES, TURNED, Scene, preload, shader, text
from import_live_combat import PROJECT, Library

A60 = np.radians(60)
LAYOUT = {
    'Energy': ('jijia_pvp_nengyuanzhan', .45, SAME, (-38, 28, 0)),
    'Headquarters': ('mech_pvp_ow_test', .46, SAME, (-21, 0, 0)),
    'Depot': ('mech_pvp_junxieku', .45, SAME, (0, 16.7, 0)),
    'Service': ('mech_pvp_iceworld', .45, None, None),
    'Griffin': ('mech_pvp_city', .43, TURNED, (57, 8, 0)),
    'GriffinCTF': ('mech_pvp_city_ctf', .43, TURNED, (0, 8, 0)),
}
# The mission fight of the raid. Its scene also holds the arrival over the mountains and the moving props.
RAID = ('pve_mechkill_dragon', .5, TURNED, (0, -2.524, -32.006))
RAID_PARTS = ('PVE_Mechkill_Dragon_Map/Dragon_Fight/', 'BasicScene/')
# The meshes of 4.9.18 were unwrapped again and no longer match their light maps. Client 3.57.3 holds the same scene with the
# same light maps and the coordinates that belong to them. Its package does not contain the other stages.
EARLIER = PROJECT.parent/'Tu-lieu/Mech-3.57.3/dadec045249aaead/Packages/qmqz_3.57.3.apk'
# Gates, effects and helper cubes come from other importers or never show.
APART = ('Door/', 'PoliceEffect', 'RebelEffect')
MOVING = (2, 3, 11)


class Cube:
    """Unity's built-in cube. Nobody needs its texture coordinates."""
    m_Vertices = [(x/2, y/2, z/2) for x in (-1, 1) for y in (-1, 1) for z in (-1, 1)]
    m_UV0 = m_UV1 = m_Colors = None
    faces = [(0, 1, 3), (0, 3, 2), (4, 6, 7), (4, 7, 5), (0, 4, 5), (0, 5, 1),
             (2, 3, 7), (2, 7, 6), (0, 2, 6), (0, 6, 4), (1, 5, 7), (1, 7, 3)]


def old_sections(raw):
    """Sections of a stored stage: name, light map, vertices and indices, with the offsets around them."""
    at = 120
    count, = struct.unpack_from('<i', raw, at)
    at += 4
    rows = []
    for _ in range(count):
        size = raw[at]
        name = raw[at+1:at+1+size].decode()
        at += 1+size
        light, points = struct.unpack_from('<ii', raw, at)
        at += 8
        data = np.frombuffer(raw, '<f4', points*7, at).reshape(-1, 7)
        at += points*28
        n, = struct.unpack_from('<i', raw, at)
        rows.append((name, light, data, np.frombuffer(raw, '<i4', n, at+4)))
        at += 4+4*n
    return rows, at


def style(material, light, shared):
    """The Looks.bytes line of one material: formula, tint and gain. Moving layers add a second picture and its motion."""
    saved = material.m_SavedProperties
    maps = dict(saved.m_TexEnvs)
    colors = {k: [v.r, v.g, v.b, v.a] for k, v in saved.m_Colors}
    floats = dict(saved.m_Floats)
    name = shader(material, shared)
    row = dict(kind=0, tint=[1, 1, 1, 1], second=None, motion=[0, 0, 0, 0], gain=1.)
    if name == 'Mobile/VertexLit':
        # Its colour is ignored. Without a light map only the flat ambient light of the scene is left.
        row['kind'] = 0 if light >= 0 else 5
    elif name in ('Particles/Additive', 'Legacy Shaders/Particles/Additive'):
        row.update(kind=1, tint=colors['_TintColor'])
    elif name == 'GWebtop/Environment/Self-illumination':
        row.update(kind=4, tint=colors['_Color'], gain=1.3)
    elif name in ('Mobile/Particles/Alpha Blended',):
        row.update(kind=6)
    elif name == 'Legacy Shaders/Transparent/Diffuse':
        row.update(kind=7, tint=colors['_Color'])
    elif name == 'Legacy Shaders/Transparent/Cutout/Diffuse':
        row.update(kind=8, tint=colors['_Color'], gain=floats['_Cutoff'])
    elif name == 'Unlit/Texture Colored':
        row.update(kind=9, gain=floats.get('_Factor', 1))
    elif name == 'GWebtop/Environment/Scroll 2 Layers Blended':
        row.update(kind=2, tint=colors['_Color'], second='_DetailTex',
                   motion=[floats.get(k, 0) for k in ('_ScrollX', '_ScrollY', '_Scroll2X', '_Scroll2Y')])
    elif name == 'Self-Illumin/AngryBots/InterlacePatternBlend':
        row.update(kind=11, second='_InterlacePattern')
    elif name == 'Mobile/Unlit (Supports Lightmap)':
        row.update(kind=0 if light >= 0 else 12)
    else:
        raise ValueError((material.m_Name, name))
    return name, row


def shape_of(pointer, shapes):
    if pointer.m_PathID not in shapes:
        shape = MeshHandler(pointer.read())
        shape.process()
        shapes[pointer.m_PathID] = shape, shape.get_triangles()
    return shapes[pointer.m_PathID]


def deck(env, scene, old, shapes, shown, path):
    """The two halves of the raid deck are skinned and rise in the original. The stored stage keeps them raised.
    Every part follows one bone, so the stored vertices give the bone poses for the glowing parts that were left out."""
    owner = {t.m_GameObject.m_PathID: k for k, t in scene.nodes.items()}
    pairs, rest = {}, []
    for o in env.objects:
        if o.type.name != 'SkinnedMeshRenderer':
            continue
        r = o.read()
        k = owner[r.m_GameObject.m_PathID]
        if not r.m_Enabled or not shown(k) or '/pingtai_' not in path(k):
            continue
        shape, faces = shape_of(r.m_Mesh, shapes)
        mesh = r.m_Mesh.read()
        bind = [np.array([[getattr(m, f'e{a}{b}') for b in range(4)] for a in range(4)]) for m in mesh.m_BindPose]
        bone = np.array(shape.m_BoneIndices)[:, 0].astype(int)
        for j, slot in enumerate(r.m_Materials):
            material = slot.read()
            ids, index = np.unique(np.array(faces[j]).reshape(-1), return_inverse=True)
            points = np.c_[np.array(shape.m_Vertices)[ids][:, :3], np.ones(len(ids))]
            local = np.array([bind[bone[i]]@p for i, p in zip(ids, points)])[:, :3]
            names = [r.m_Bones[bone[i]].m_PathID for i in ids]
            art = dict(material.m_SavedProperties.m_TexEnvs).get('_MainTex')
            picture = art.m_Texture.m_PathID if art else 0
            uv = np.array(shape.m_UV0)[ids][:, :2] if shape.m_UV0 is not None and len(shape.m_UV0) else np.zeros((len(ids), 2))
            # Two materials can share a picture and have a section each.
            place = None
            for stored in (q[2] for q in old if picture and q[0] == f'Surface{picture}' and q[1] < 0):
                table = stored[:, 3:5]
                for start in range(len(table)-len(uv)+1):
                    if np.abs(table[start]-uv[0]).max() < 1e-4 and np.abs(table[start:start+len(uv)]-uv).max() < 1e-4:
                        place = stored[start:start+len(uv), :3]
                        break
                if place is not None:
                    break
            if place is None:
                rest.append((material, slot, names, local, uv, index))
                continue
            for name, a, b in zip(names, local, place):
                pairs.setdefault(name, []).append((a, b))
    poses = {}
    for name, rows in pairs.items():
        a, b = np.array([r[0] for r in rows], float), np.array([r[1] for r in rows], float)
        table = np.c_[a, np.ones(len(a))]
        pose, *_ = np.linalg.lstsq(table, b, rcond=None)
        if len(a) >= 4 and np.linalg.matrix_rank(table, 1e-3) == 4 and np.abs(table@pose-b).max() < .02:
            poses[name] = pose
    made = []
    for material, slot, names, local, uv, index in rest:
        if all(n in poses for n in names):
            made.append((material, slot, np.array([np.r_[p, 1]@poses[n] for n, p in zip(names, local)]), uv, index))
        else:
            print('  no pose for', material.m_Name, len(names))
    print('  deck bones with a pose', len(poses), 'of', len(pairs), 'extra parts', len(made))
    return made


def grid(points):
    return [tuple(p) for p in np.round(np.asarray(points)*100).astype(int)]


def earlier_light(key):
    """Light coordinates of client 3.57.3: three corners -> triangles with their picture and light coordinates."""
    with zipfile.ZipFile(EARLIER) as pack:
        scene = Scene(UnityPy.load(io.BytesIO(pack.read('assets/bundles/scene/'+key))))
    found, shapes = {}, {}
    for k, looks in scene.looks.items():
        renderer = looks[0]
        batch = renderer.m_StaticBatchInfo
        if renderer.m_LightmapIndex > 1 or not batch.subMeshCount or k not in scene.meshes:
            continue
        pointer = scene.meshes[k][0].m_Mesh
        if pointer.m_PathID not in shapes:
            shape = MeshHandler(pointer.read())
            shape.process()
            shapes[pointer.m_PathID] = (shape.get_triangles(), grid(np.array(shape.m_Vertices)[:, :3]),
                                        np.array(shape.m_UV0)[:, :2], np.array(shape.m_UV1)[:, :2])
        faces, spots, first, second = shapes[pointer.m_PathID]
        for j in range(batch.subMeshCount):
            for face in np.array(faces[batch.firstSubMesh+j]).reshape(-1, 3):
                at = [spots[i] for i in face]
                found.setdefault((renderer.m_LightmapIndex, *sorted(at)), []).append((at, first[face], second[face]))
    return found


def restore(found, light, ids, points, first, second):
    """The corners of the triangles with the light coordinates of client 3.57.3 where it has the same triangle."""
    spots, kept = grid(points), 0
    made = second[ids].copy()
    for n, face in enumerate(ids):
        at = [spots[i] for i in face]
        best = None
        for corners, uv, lit in found.get((light, *sorted(at)), []):
            order = [corners.index(p) for p in at]
            # Two faces back to back share their corners. The one that faces the same way has the same order.
            turned = (order[1]-order[0]) % 3 != 1
            miss = np.abs(uv[order]-first[face]).max()+10*turned
            if best is None or miss < best[0]:
                best = miss, lit[order]
        if best:
            made[n] = best[1]
            kept += 1
    return made, kept


def main(root, wanted):
    lib = Library(root)
    log = PROJECT/'Logs'/'StageLooks760.json'
    report = json.loads(log.read_text(encoding='utf8')) if log.exists() else {}
    shared = preload(lib)
    for stage, (key, scale, turn, shift) in dict(LAYOUT, Dragon=RAID).items():
        if wanted and stage not in wanted:
            continue
        if stage == 'Service':
            c, s = np.cos(A60), np.sin(A60)
            turn = np.array([[c, 0, -s], [0, 1, 0], [s, 0, c]])
            shift = np.array([-9.891343, 6.3, 9.86769])/scale
        env = lib.read('scene/'+key)
        scene = Scene(env)
        active = {}

        def shown(k):
            if k not in scene.nodes:
                return True
            if k not in active:
                node = scene.nodes[k]
                active[k] = bool(node.m_GameObject.read().m_IsActive) and shown(node.m_Father.m_PathID)
            return active[k]

        def path(k):
            return path(scene.nodes[k].m_Father.m_PathID)+scene.name[k]+'/' if k in scene.nodes else ''

        gates = {r['name'] for r in lib.table('MechDoor')}
        raw = (STAGES/stage/'Geometry.bytes').read_bytes()
        old, end = old_sections(raw)
        shapes, groups, kinds, skipped = {}, {}, {}, []
        earlier, matched = earlier_light(key) if stage == 'Dragon' else None, [0, 0]
        for k, looks in scene.looks.items():
            renderer = looks[0]
            if not renderer.m_Enabled or not shown(k) or k not in scene.meshes:
                continue
            batch = renderer.m_StaticBatchInfo
            if path(k).startswith(APART) or scene.name[k] in gates and not batch.subMeshCount:
                continue
            if stage == 'Dragon' and not batch.subMeshCount and not path(k).startswith(RAID_PARTS):
                continue
            pointer = scene.meshes[k][0].m_Mesh
            light = renderer.m_LightmapIndex if renderer.m_LightmapIndex < 2 else -1
            for j, slot in enumerate(renderer.m_Materials):
                try:
                    material = slot.read()
                except FileNotFoundError:
                    continue  # Unity's own grey material marks empty helpers.
                art = dict(material.m_SavedProperties.m_TexEnvs).get('_MainTex')
                if stage == 'Dragon' and light < 0 and shader(material, shared) == 'Unlit/Texture Colored':
                    continue  # Part of the stored deck.
                # A material without a picture draws white. The name Surface0 has no file on purpose.
                bare = not art or not art.m_Texture.m_PathID
                if bare:
                    skipped.append((path(k), material.m_Name, 'no picture'))
                file = pointer.m_PathID
                if file not in shapes:
                    try:
                        shape = MeshHandler(pointer.read())
                        shape.process()
                        shapes[file] = shape, shape.get_triangles()
                    except FileNotFoundError:
                        # The wide ground slab below two maps uses Unity's own cube.
                        assert scene.name[k] == 'Cube', path(k)
                        shapes[file] = Cube, [Cube.faces]
                shape, faces = shapes[file]
                ids = np.array(faces[batch.firstSubMesh+j]).reshape(-1, 3)
                m = np.eye(4) if batch.subMeshCount else scene.world(k)
                if np.linalg.det(m[:3, :3]) < 0:
                    ids = ids[:, ::-1]
                used, index = np.unique(ids.reshape(-1), return_inverse=True)
                points = np.array(shape.m_Vertices)[used][:, :3]@m[:3, :3].T+m[:3, 3]
                points = (points@turn.T+np.asarray(shift, float))*scale
                first = np.array(shape.m_UV0)[:, :2] if shape.m_UV0 is not None and len(shape.m_UV0) \
                    else np.zeros((len(shape.m_Vertices), 2))
                uv = first[used]
                # Moving layers keep the plain coordinates, the shader applies both tilings.
                if not bare and style(material, light, shared)[1]['kind'] not in MOVING:
                    uv = uv*(art.m_Scale.x, art.m_Scale.y)+(art.m_Offset.x, art.m_Offset.y)
                second = np.array(shape.m_UV1)[:, :2] if shape.m_UV1 is not None and len(shape.m_UV1) else first
                lit = second[used]
                if not batch.subMeshCount and light >= 0:
                    spot = renderer.m_LightmapTilingOffset
                    lit = lit*(spot.x, spot.y)+(spot.z, spot.w)
                name = 'Surface0' if bare else 'Surface'+str(art.m_Texture.m_PathID)
                group = (slot.m_PathID, light)
                kinds[group] = (name, material)
                tone = np.ones((len(used), 4)) if shape.m_Colors is None or not len(shape.m_Colors) \
                    else np.array(shape.m_Colors)[used]
                groups.setdefault(group, []).append((np.c_[points, uv, lit], index, tone))
                if earlier and light >= 0 and batch.subMeshCount:
                    made, kept = restore(earlier, light, ids, np.array(shape.m_Vertices)[:, :3], first, second)
                    matched[0] += kept
                    matched[1] += len(ids)
                    rows, index = np.unique(np.c_[index, made.reshape(-1, 2)], axis=0, return_inverse=True)
                    index = index.reshape(-1)
                    pick = rows[:, 0].astype(int)
                    points, uv, lit, tone = points[pick], uv[pick], rows[:, 1:], tone[pick]
                    groups[group][-1] = (np.c_[points, uv, lit], index, tone)
                target = STAGES/stage/(name+'.png')
                if not bare and not target.exists():
                    art.m_Texture.read().image.save(target)
                    print('  new picture', name, material.m_Name)
        if stage == 'Dragon':
            print('  light coordinates of 3.57.3 for', matched[0], 'of', matched[1], 'triangles')
            for material, slot, points, uv, index in deck(env, scene, old, shapes, shown, path):
                group = (slot.m_PathID, -1)
                kinds[group] = ('Surface0', material)
                groups.setdefault(group, []).append((np.c_[points, uv, uv], index, np.ones((len(points), 4))))
            # The raised deck itself comes from the stored stage.
            for name, light, data, index in old:
                if light < 0 and name in ('Surface93', 'Surface109', 'Surface158', 'Surface161'):
                    group = (name, light)
                    kinds[group] = (name, next(m for n, m in list(kinds.values()) if n == name and shader(m, shared) == 'Unlit/Texture Colored'))
                    groups[group] = [(data.astype(float), index, np.ones((len(data), 4)))]
        # Every triangle of the old sections must come back. Compare the corners per picture and light map.
        def corners(rows):
            out = {}
            for name, light, data, index in rows:
                out.setdefault((name, light), []).append(np.round(data[index][:, :3], 2))
            return {n: np.vstack(v) for n, v in out.items()}
        blocks, order = [], []
        for group, parts in groups.items():
            data, index, tone, base = [], [], [], 0
            for points, tri, color in parts:
                data.append(points)
                index.append(tri+base)
                tone.append(color)
                base += len(points)
            blocks.append((kinds[group][0], group[1], np.vstack(data).astype('<f4'), np.concatenate(index).astype('<i4')))
            order.append((group, np.vstack(tone)))
        before, now = corners(old), corners(blocks)
        for n in sorted(set(before) | set(now)):
            a, b = before.get(n), now.get(n)
            size = (0 if a is None else len(a)//3, 0 if b is None else len(b)//3)
            if size[0] != size[1]:
                print('  ', stage, n, 'triangles before', size[0], 'now', size[1])
            else:
                gap = np.abs(np.sort(a, axis=0)-np.sort(b, axis=0)).max()
                assert gap < .03, (stage, n, gap)
        # Opaque sections first, blended ones last, so that the drawing order never depends on the scene file.
        body, looks, listing = [], [], []
        rank = sorted(range(len(blocks)), key=lambda i: (style(kinds[order[i][0]][1], order[i][0][1], shared)[1]['kind'] in (1, 2, 3, 6, 7, 11), i))
        for i in rank:
            name, light, data, index = blocks[i]
            group, tone = order[i]
            title, row = style(kinds[group][1], light, shared)
            if row['kind'] == 9 and np.all(tone == 1):
                row['kind'] = 10  # Without vertex colours the picture stays as it is.
            painted = row['kind'] in (6, 9)
            more = b''
            if row['kind'] in MOVING:
                maps = dict(kinds[group][1].m_SavedProperties.m_TexEnvs)
                extra = maps[row['second']]
                target = STAGES/stage/f'Surface{extra.m_Texture.m_PathID}.png'
                if extra.m_Texture.m_PathID and not target.exists():
                    extra.m_Texture.read().image.save(target)
                    print('  new picture', target.name, extra.m_Texture.read().m_Name)
                more = text(target.stem)+b''.join(struct.pack('<4f', e.m_Scale.x, e.m_Scale.y, e.m_Offset.x, e.m_Offset.y)
                                                  for e in (maps['_MainTex'], extra))+struct.pack('<4f', *row['motion'])
            body.append(text(name)+struct.pack('<ii', light, len(data))+data.tobytes()+struct.pack('<i', len(index))+index.tobytes())
            looks.append(struct.pack('<i4ff', row['kind'], *row['tint'], row['gain'])+more
                         + (np.clip(np.round(tone*255), 0, 255).astype('u1').tobytes() if painted else b''))
            listing.append(dict(material=kinds[group][1].m_Name, picture=name, shader=title, light=light, kind=row['kind'],
                                low=[round(float(v), 1) for v in data[:, :3].min(0)], high=[round(float(v), 1) for v in data[:, :3].max(0)],
                                tint=[round(v, 3) for v in row['tint']], gain=round(row['gain'], 3), triangles=len(index)//3))
        made = raw[:120]+struct.pack('<i', len(body))+b''.join(body)+raw[end:]
        (STAGES/stage/'Geometry.bytes').write_bytes(made)
        (STAGES/stage/'Looks.bytes').write_bytes(struct.pack('<i', len(looks))+b''.join(looks))
        report[stage] = dict(scene=key, sections=listing, notes=skipped)
        print(stage, 'sections', len(old), '->', len(body), 'bytes', len(raw), '->', len(made),
              'kinds', sorted({r['kind'] for r in listing}), 'notes', skipped[:6])
    log.write_text(json.dumps(report, indent=2, ensure_ascii=False)+'\n', encoding='utf8')


if __name__ == '__main__':
    main(Path(sys.argv[1]), sys.argv[2:])
