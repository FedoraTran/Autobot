"""Repair the light maps of the stages of the matches. The raid needs no repair, see EARLIER in import_stage_looks.py.

The 4.9.18 bundles hold light maps that were baked before some meshes got new light map coordinates. The charts of
those meshes sit in the wrong place, which puts black smears on walls that every recording shows evenly lit.
The scenes still contain their lights. Unity's lightmapper (menu Mech Front/Bake stage light) computes the sun, the
fill light and the bounced light again. The lamps cast no shadows and are added here. Their falloff was measured on
the charts that are in place in three maps, which agree. The strength of the bounced light and a small constant are
fitted per map. On most charts the result then differs by about a tenth from the stored light. It replaces only the
charts that contradict it. All other texels keep their value.

Usage: rebake_light.py export|merge <device folder> [stage...]
"""
import json
import struct
import sys
from pathlib import Path

import numpy as np
from PIL import Image
from UnityPy.helpers.MeshHelper import MeshHandler

from import_gates import STAGES, Scene, shader, preload
from import_live_combat import PROJECT, Library
from import_stage_looks import APART, LAYOUT

WORK = PROJECT/'Build'/'StageLight'
STAGE_KEYS = {stage: row[0] for stage, row in LAYOUT.items()}
DECODE = 2**2.2


def linear(v):
    return np.where(v <= .04045, v/12.92, ((np.maximum(v, 0)+.055)/1.055)**2.4)


def gamma(v):
    return np.where(v <= .0031308, v*12.92, 1.055*np.maximum(v, 1e-9)**(1/2.4)-.055)


def text(value):
    raw = value.encode()
    return bytes([len(raw)])+raw


class Stage:
    """The light-mapped objects of one scene in scene metres."""
    def __init__(self, lib, key, shared):
        self.env = lib.read('scene/'+key)
        scene = self.scene = Scene(self.env)
        shapes = {}
        self.rows = []

        def shown(k):
            while k in scene.nodes:
                if not scene.nodes[k].m_GameObject.read().m_IsActive:
                    return False
                k = scene.nodes[k].m_Father.m_PathID
            return True

        def path(k):
            return path(scene.nodes[k].m_Father.m_PathID)+scene.name[k]+'/' if k in scene.nodes else ''

        for k, looks in scene.looks.items():
            renderer = looks[0]
            if not renderer.m_Enabled or k not in scene.meshes or renderer.m_LightmapIndex > 1 or not shown(k) or path(k).startswith(APART):
                continue
            batch = renderer.m_StaticBatchInfo
            pointer = scene.meshes[k][0].m_Mesh
            if pointer.m_PathID not in shapes:
                shape = MeshHandler(pointer.read())
                shape.process()
                shapes[pointer.m_PathID] = shape, shape.get_triangles()
            shape, faces = shapes[pointer.m_PathID]
            spot = renderer.m_LightmapTilingOffset
            rect = np.array([spot.x, spot.y, spot.z, spot.w])
            m = np.eye(4) if batch.subMeshCount else scene.world(k)
            parts = []
            for j, slot in enumerate(renderer.m_Materials):
                material = slot.read()
                art = dict(material.m_SavedProperties.m_TexEnvs).get('_MainTex')
                picture = 'Surface'+str(art.m_Texture.m_PathID) if art and art.m_Texture.m_PathID else ''
                name = shader(material, shared)
                parts.append((np.array(faces[batch.firstSubMesh+j]).reshape(-1, 3), picture, 'Additive' in name or 'Alpha Blended' in name or 'Self-illum' in name))
            used = np.unique(np.concatenate([p[0].ravel() for p in parts]))
            back = np.zeros(used.max()+1, int)
            back[used] = np.arange(len(used))
            points = np.array(shape.m_Vertices)[used][:, :3]@m[:3, :3].T+m[:3, 3]
            normals = np.array(shape.m_Normals)[used][:, :3]@np.linalg.inv(m[:3, :3])
            normals /= np.maximum(np.linalg.norm(normals, axis=1, keepdims=True), 1e-9)
            flat = np.zeros((len(used), 2))
            uv0 = np.array(shape.m_UV0)[used][:, :2] if shape.m_UV0 is not None and len(shape.m_UV0) else flat
            uv1 = np.array(shape.m_UV1)[used][:, :2] if shape.m_UV1 is not None and len(shape.m_UV1) else uv0
            local = (uv1-rect[2:])/rect[:2] if batch.subMeshCount else uv1
            self.rows.append(dict(name=scene.name[k], light=renderer.m_LightmapIndex, rect=rect, points=points, normals=normals,
                                  uv0=uv0, local=local, parts=[(back[t], p, clear) for t, p, clear in parts]))


def export(lib, stage, key, shared):
    data = Stage(lib, key, shared)
    out = [struct.pack('<i', len(data.rows))]
    for row in data.rows:
        n = len(row['points'])
        out.append(text(row['name'])+struct.pack('<i', n))
        for field in ('points', 'normals', 'uv0', 'local'):
            out.append(row[field].astype('<f4').tobytes())
        out.append(struct.pack('<i', len(row['parts'])))
        for faces, picture, clear in row['parts']:
            out.append(text(picture)+struct.pack('<ii', int(clear), faces.size)+faces.astype('<i4').tobytes())
    lights = []
    for o in data.env.objects:
        if o.type.name != 'Light':
            continue
        d = o.read_typetree()
        thing = o.read().m_GameObject
        node = next(k for k, t in data.scene.nodes.items() if t.m_GameObject.m_PathID == thing.m_PathID)
        if not d['m_Enabled'] or not thing.read().m_IsActive or d['m_Intensity'] <= 0:
            continue
        m = data.scene.world(node)
        axes = m[:3, :3]/np.linalg.norm(m[:3, :3], axis=0)
        c = d['m_Color']
        if d['m_Type'] == 2:
            continue  # The merge adds the lamps itself.
        lights.append(struct.pack('<i', d['m_Type'])+struct.pack('<9f', *m[:3, 3], *axes[:, 2], *axes[:, 1])
                      + struct.pack('<4f', c['r'], c['g'], c['b'], d['m_Intensity'])
                      + struct.pack('<5f', d['m_Range'], d['m_SpotAngle'], d['m_BounceIntensity'], d['m_AreaSize']['x'], d['m_AreaSize']['y'])
                      + struct.pack('<i', d['m_Shadows']['m_Type']))
    out += [struct.pack('<i', len(lights))]+lights
    render = next(o.read_typetree() for o in data.env.objects if o.type.name == 'RenderSettings')
    sky = render['m_AmbientSkyColor']
    gi = next(o.read_typetree() for o in data.env.objects if o.type.name == 'LightmapSettings')['m_GISettings']
    out.append(struct.pack('<4f', sky['r'], sky['g'], sky['b'], gi['m_AlbedoBoost']))
    WORK.mkdir(parents=True, exist_ok=True)
    (WORK/(stage+'.bin')).write_bytes(b''.join(out))
    print(stage, len(data.rows), 'objects', sum(len(r['points']) for r in data.rows), 'vertices', len(lights), 'lights')


def charts(row):
    """Split an object into islands of the light map layout."""
    faces = np.concatenate([p[0] for p in row['parts']])
    key = np.unique(np.round(np.c_[row['local']*20000, row['points']*200]).astype('i8'), axis=0, return_inverse=True)[1].ravel()
    root = np.arange(key.max()+1)

    def find(i):
        while root[i] != i:
            root[i] = root[root[i]]
            i = root[i]
        return i
    for a, b, c in key[faces]:
        a, b, c = find(a), find(b), find(c)
        root[b] = a
        root[find(c)] = a
    ids = np.array([find(i) for i in key[faces[:, 0]]])
    return faces, np.unique(ids, return_inverse=True)[1].ravel()


def baked(stage):
    """Direct and indirect light written by the menu Mech Front/Bake stage light. Rows start at the bottom."""
    raw = (WORK/(stage+'.out')).read_bytes()
    at, passes = 0, []
    for _ in range(2):
        count, = struct.unpack_from('<i', raw, at)
        spots = [struct.unpack_from('<i4f', raw, at+4+20*k) for k in range(count)]
        at += 4+20*count
        maps = []
        for _ in range(struct.unpack_from('<i', raw, at)[0]):
            w, h = struct.unpack_from('<ii', raw, at+4)
            maps.append(np.frombuffer(raw, '<f4', w*h*3, at+12).reshape(h, w, 3))
            at += 8+w*h*12
        at += 4
        passes.append((spots, maps))
    assert np.allclose(passes[0][0], passes[1][0], atol=1e-5)
    indirect = [np.maximum(b-a, 0) for a, b in zip(passes[0][1], passes[1][1])]
    return passes[0][0], [np.maximum(a-c, 0) for a, c in zip(passes[0][1], indirect)], indirect


def fetch(image, uv):
    """Bilinear lookup with rows from the bottom."""
    h, w = image.shape[:2]
    x, y = np.clip(uv[:, 0]*w-.5, 0, w-1.001), np.clip(uv[:, 1]*h-.5, 0, h-1.001)
    i, j = x.astype(int), y.astype(int)
    fx, fy = (x-i)[:, None], (y-j)[:, None]
    return (image[j, i]*(1-fx)+image[j, i+1]*fx)*(1-fy)+(image[j+1, i]*(1-fx)+image[j+1, i+1]*fx)*fy


def cover(corners, size, fine=4):
    """Sub-texel samples of the triangles: texel row and column, triangle and weights."""
    out = []
    grid = size*fine
    for t, q in enumerate(corners*grid):
        low, high = np.floor(q.min(0)-.5).astype(int), np.ceil(q.max(0)+.5).astype(int)
        xs, ys = np.meshgrid(np.arange(max(low[0], 0), min(high[0], grid-1)+1), np.arange(max(low[1], 0), min(high[1], grid-1)+1))
        p = np.c_[xs.ravel()+.5, ys.ravel()+.5]
        a, b = q[1]-q[0], q[2]-q[0]
        det = a[0]*b[1]-a[1]*b[0]
        if abs(det) < 1e-9:
            continue
        d = p-q[0]
        v, w = (d[:, 0]*b[1]-d[:, 1]*b[0])/det, (a[0]*d[:, 1]-a[1]*d[:, 0])/det
        # Slivers thinner than a sample still get their nearest ones.
        slack = .5*max(np.abs(b).max(), np.abs(a).max(), 1)/abs(det)*(abs(det) < 4*max(np.abs(a).max(), np.abs(b).max()))
        ok = (v >= -slack) & (w >= -slack) & (v+w <= 1+slack)
        if ok.any():
            v, w = np.clip(v[ok], 0, 1), np.clip(w[ok], 0, 1)
            out.append(np.c_[ys.ravel()[ok]//fine, xs.ravel()[ok]//fine, np.full(ok.sum(), t), 1-v-w, v, w])
    return np.concatenate(out) if out else np.zeros((0, 6))


KNOTS = 12
# Falloff of the lamps over the share of their range in twelfths, zero at the end. Free fits on the Frontline Post,
# Griffin Mansion and the outer knots of the Powerstation agree within a few hundredths.
FALLOFF = np.array([1, .8, .67, .51, .4, .29, .23, .18, .145, .11, .07, .05])


def lamps(data):
    rows = []
    for o in data.env.objects:
        if o.type.name != 'Light':
            continue
        d = o.read_typetree()
        thing = o.read().m_GameObject
        if d['m_Type'] != 2 or not d['m_Enabled'] or not thing.read().m_IsActive:
            continue
        node = next(k for k, t in data.scene.nodes.items() if t.m_GameObject.m_PathID == thing.m_PathID)
        color = np.array([d['m_Color'][c] for c in 'rgb'])*d['m_Intensity']
        rows.append((data.scene.world(node)[:3, 3], linear(color), d['m_Range']))
    return rows


def basis(points, normals, lights):
    """Light of the lamps per knot of the falloff curve: point, channel, knot."""
    out = np.zeros((len(points), 3, KNOTS+1))
    for position, color, reach in lights:
        way = position-points
        distance = np.linalg.norm(way, axis=1)
        near = np.flatnonzero(distance < reach)
        if not len(near):
            continue
        facing = np.maximum((way[near]*normals[near]).sum(1)/np.maximum(distance[near], .01), 0)
        at = np.minimum(distance[near]/reach*KNOTS, KNOTS-1e-6)
        knot = at.astype(int)
        part = at-knot
        for c in range(3):
            np.add.at(out, (near, c, knot), color[c]*facing*(1-part))
            np.add.at(out, (near, c, knot+1), color[c]*facing*part)
    return out[:, :, :KNOTS]


def blend(values, spread):
    return (values*spread[..., None]).sum(1)


def fit(data, old, spots, direct, indirect, lights):
    """Strength of the bounced light, constant and strength of the direct light that match the charts in place.
    The direct light is the sun, which needs no correction."""
    random = np.random.default_rng(3)
    rows = []
    for row, spot in zip(data.rows, spots):
        if not 0 <= spot[0] < len(direct):
            continue
        faces, island = charts(row)
        points = row['points'][faces]
        surface = np.linalg.norm(np.cross(points[:, 1]-points[:, 0], points[:, 2]-points[:, 0]), axis=1)/2
        for n in range(island.max()+1):
            mine = np.flatnonzero(island == n)
            extent = surface[mine].sum()
            if extent < 6:
                continue
            count = min(400, int(extent*2)+24)
            t = random.choice(mine, count, p=surface[mine]/extent)
            r = random.random((count, 2))
            over = r.sum(1) > 1
            r[over] = 1-r[over]
            spread = np.c_[1-r.sum(1), r]
            uv = blend(row['local'][faces[t]], spread)
            normal = blend(row['normals'][faces[t]], spread)
            normal /= np.maximum(np.linalg.norm(normal, axis=1, keepdims=True), 1e-6)
            at = uv*np.array(spot[1:3])+np.array(spot[3:5])
            rows.append((extent, fetch(old[row['light']], uv*row['rect'][:2]+row['rect'][2:]), fetch(direct[spot[0]], at),
                         fetch(indirect[spot[0]], at), basis(blend(points[t], spread), normal, lights)@FALLOFF))
    size = np.array([r[0] for r in rows])
    free = not lights
    values = np.array([.61, .062, 1.4 if free else 1])
    for step in range(10):
        guess = [values[2]*r[2]+r[4]+values[0]*r[3]+values[1] for r in rows]
        error = np.array([np.median(np.abs(np.log((r[1]+.02)/(g+.02)))) for r, g in zip(rows, guess)])
        good = error < max(.45-.04*step, .15)
        chosen = [(r, g) for r, g, ok in zip(rows, guess, good) if ok]
        part = 0 if free else 1
        goal = np.concatenate([(r[1]-part*r[2]-r[4]).ravel() for r, _ in chosen])
        now = np.concatenate([(g-part*r[2]-r[4]).ravel() for r, g in chosen])
        table = np.concatenate([np.c_[r[3].ravel(), np.ones(r[3].size), (1-part)*r[2].ravel()] for r, _ in chosen])
        weight = np.concatenate([np.repeat(1/(g.mean(1)+.05), 3) for _, g in chosen])/np.sqrt(np.maximum(np.abs(goal-now), .03))
        values = np.linalg.lstsq(table*weight[:, None], goal*weight, rcond=None)[0]
        values = np.clip(values, 0, (3, .15, 3)) if free else np.append(np.clip(values[:2], 0, (3, .15)), 1)
    print('  in place', round(size[good].sum()/size.sum()*100), 'percent, bounce', values.round(3))
    return values


def merge(lib, stage, key, shared):
    data = Stage(lib, key, shared)
    spots, direct, indirect = baked(stage)
    slots = next(o.read() for o in data.env.objects if o.type.name == 'LightmapSettings').m_Lightmaps
    first = [np.asarray(slot.m_Lightmap.read().image.convert('RGB'), float)[::-1]/255 for slot in slots]
    old = [linear(p)*DECODE for p in first]
    lights = lamps(data)
    values = fit(data, old, spots, direct, indirect, lights)
    total = [np.zeros(p.shape) for p in old]
    weight = [np.zeros(p.shape[:2]) for p in old]
    owner = [np.zeros(p.shape[:2], bool) for p in old]
    area = [0., 0.]
    listing = []
    for row, spot in zip(data.rows, spots):
        if not 0 <= spot[0] < len(direct):
            continue
        page = row['light']
        size = old[page].shape[0]
        faces, island = charts(row)
        points = row['points'][faces]
        surface = np.linalg.norm(np.cross(points[:, 1]-points[:, 0], points[:, 2]-points[:, 0]), axis=1)/2
        corners = row['local'][faces]
        # The larger pages hold twice the texels per metre, so half the samples per texel do. That saves memory.
        hits = cover(corners*row['rect'][:2]+row['rect'][2:], size, 4 if size <= 512 else 2)
        if not len(hits):
            continue
        y, x, t = hits[:, :3].astype(int).T
        spread = hits[:, 3:]
        inside = blend(corners[t], spread)
        stored = fetch(old[page], inside*row['rect'][:2]+row['rect'][2:])
        at = inside*np.array(spot[1:3])+np.array(spot[3:5])
        normal = blend(row['normals'][faces[t]], spread)
        normal /= np.maximum(np.linalg.norm(normal, axis=1, keepdims=True), 1e-6)
        fresh = values[2]*fetch(direct[spot[0]], at)+values[0]*fetch(indirect[spot[0]], at)+values[1]
        fresh = fresh+basis(blend(points[t], spread), normal, lights)@FALLOFF
        gap = np.abs(np.log((stored+.02)/(fresh+.02))).mean(1)
        owner[page][y, x] = True
        moved = []
        for n in range(island.max()+1):
            mine = island[t] == n
            if not mine.any():
                continue
            extent = surface[island == n].sum()
            area[0] += extent
            # The errors form two groups. Charts in place stay below a fifth, the others start at two fifths. An even
            # chart that is only a little off keeps its light, because it cannot look wrong.
            if np.median(gap[mine]) < .35:
                continue
            area[1] += extent
            moved.append(n)
            np.add.at(total[page], (y[mine], x[mine]), fresh[mine])
            np.add.at(weight[page], (y[mine], x[mine]), 1)
        share = surface[np.isin(island, moved)].sum()/surface.sum()
        listing.append((row['name'], round(float(surface.sum())), round(float(share), 2)))
    for page, picture in enumerate(old):
        done = weight[page] > 0
        light = picture.copy()
        light[done] = total[page][done]/weight[page][done][:, None]
        # Two more texels around the new parts keep the filter from reading the old ones.
        for _ in range(2):
            rim = np.zeros(done.shape)
            around = np.zeros(picture.shape)
            for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0), (1, 1), (1, -1), (-1, 1), (-1, -1)):
                rim += np.roll(done, (dy, dx), (0, 1))
                around += np.roll(light*done[..., None], (dy, dx), (0, 1))
            grow = (rim > 0) & ~done & ~owner[page]
            light[grow] = around[grow]/rim[grow][:, None]
            done = done | grow
        code = np.where(done[..., None], gamma(np.clip(light/DECODE, 0, 1)), first[page])
        Image.fromarray(np.round(code[::-1]*255).astype('u1')).save(STAGES/stage/f'Light{page}.png')
    print(stage, 'replaced', round(area[1]/area[0]*100), 'percent of', round(area[0]), 'square metres')
    return dict(replaced=round(area[1]/area[0], 3), area=round(area[0]), bounce=round(float(values[0]), 3),
                constant=round(float(values[1]), 3), direct=round(float(values[2]), 3), objects=listing)


def main(action, root, wanted):
    lib = Library(root)
    shared = preload(lib)
    log = PROJECT/'Logs'/'StageLight760.json'
    report = json.loads(log.read_text(encoding='utf8')) if log.exists() else {}
    for stage, key in STAGE_KEYS.items():
        if wanted and stage not in wanted:
            continue
        if action == 'export':
            export(lib, stage, key, shared)
        else:
            report[stage] = merge(lib, stage, key, shared)
            log.write_text(json.dumps(report, indent=1, ensure_ascii=False)+'\n', encoding='utf8')


if __name__ == '__main__':
    main(sys.argv[1], Path(sys.argv[2]), sys.argv[3:])
