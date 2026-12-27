"""Import the flight tracks and attacks of the dragon from the installed client 4.9.18.

Usage: python Tools/import_dragon.py ../Tu-lieu/DeviceImport/4.9.18/BlueStacks-760

The raid scene stores every track as a row of transforms. Their order, positions and rotations are kept, turned into the
frame of the PC arena. The tables say which track a stage circles on, how fast, and what every attack does.
"""
import json
import math
import sys
from pathlib import Path

import numpy as np
from UnityPy.helpers.MeshHelper import MeshHandler

from import_live_combat import Library, OUTPUT, PROJECT

# Metres of the scene: x forward over the lava, z to the left.
SCENE, UNIT, SHIFT = 'pve_mechkill_dragon', .5, (-32.006, -2.524, 0)
# A quarter turn about the vertical axis takes the scene to the PC arena: x' = -z, z' = x.
TURN = (0, -math.sqrt(.5), 0, math.sqrt(.5))


def multiply(a, b):
    ax, ay, az, aw = a
    bx, by, bz, bw = b
    return (aw*bx+ax*bw+ay*bz-az*by, aw*by-ax*bz+ay*bw+az*bx, aw*bz+ax*by-ay*bx+az*bw, aw*bw-ax*bx-ay*by-az*bz)


def rotate(q, v):
    x, y, z, w = q
    u = np.array((x, y, z))
    v = np.array(v, float)
    return v+2*np.cross(u, np.cross(u, v)+w*v)


class Scene:
    def __init__(self, env):
        self.node = {o.path_id: o.read() for o in env.objects if o.type.name == 'Transform'}
        self.name = {k: t.m_GameObject.read().m_Name for k, t in self.node.items()}

    def pose(self, key):
        """World position and rotation. The tracks and their parents are not scaled."""
        t = self.node[key]
        p, q = t.m_LocalPosition, t.m_LocalRotation
        at, turn = np.array((p.x, p.y, p.z), float), (q.x, q.y, q.z, q.w)
        parent = t.m_Father.m_PathID
        if parent not in self.node:
            return at, turn
        base, spin = self.pose(parent)
        s = self.node[parent].m_LocalScale
        return base+rotate(spin, at*(s.x, s.y, s.z)), multiply(spin, turn)

    def sea(self):
        """The sea of fire behind the base belongs to the film. Three layers of one flat mesh lie over each other."""
        levels, shape = {}, None
        for key, name in self.name.items():
            if name != 'Huohai':
                continue
            go = self.node[key].m_GameObject.read()
            parts = {c.component.type.name: c.component.read() for c in go.m_Component if c.component.type.name in ('MeshFilter', 'MeshRenderer')}
            material = parts['MeshRenderer'].m_Materials[0].read().m_Name
            at, turn = self.pose(key)
            s = self.node[key].m_LocalScale
            mesh = MeshHandler(parts['MeshFilter'].m_Mesh.read())
            mesh.process()
            grow, up = 1, self.node[key].m_Father.m_PathID  # The parents are scaled alike in all directions.
            while up in self.node:
                grow *= self.node[up].m_LocalScale.x
                up = self.node[up].m_Father.m_PathID
            points = [(at+rotate(turn, np.array(v)*(s.x, s.y, s.z))*grow+SHIFT)*UNIT for v in mesh.m_Vertices]
            # From the glow at the bottom to the moving stains on top, like the lava of the canyon.
            levels['16 - Default' == material and 1 or material.startswith('s_lava') and 2 or 0] = round(float(points[0][1]), 3)
            shape = dict(points=[dict(x=round(float(-z), 2), y=0, z=round(float(x), 2)) for x, _, z in points],
                         uv=[dict(x=round(float(u[0]), 4), y=round(float(u[1]), 4)) for u in mesh.m_UV0],
                         triangles=[int(i) for t in mesh.get_triangles() for face in t for i in face])
        assert sorted(levels) == [0, 1, 2], levels
        return dict(shape, levels=[levels[i] for i in range(3)])


    def stores(self):
        """The three shops of the landing area (APropArea, type 106). The button shows inside their spheres."""
        out = []
        for key, name in sorted(self.name.items(), key=lambda k: k[1]):
            if name not in ('Store_1', 'Store_2', 'Store_3'):
                continue
            parts = self.node[key].m_GameObject.read().m_Component
            ball = next(c.component.read() for c in parts if c.component.type.name == 'SphereCollider')
            x, y, z = (self.pose(key)[0]+SHIFT)*UNIT
            out.append(dict(at=dict(x=round(float(-z), 3), y=round(float(y), 3), z=round(float(x), 3)), radius=ball.m_Radius*UNIT))
        assert len(out) == 3, out
        return out


def main(root):
    lib = Library(root)
    scene = Scene(lib.read('scene/'+SCENE))
    holder = next(k for k, v in scene.name.items() if v == 'Tracks_Dragon')
    tracks = []
    for child in scene.node[holder].m_Children:
        points = []
        for spot in scene.node[child.m_PathID].m_Children:
            at, turn = scene.pose(spot.m_PathID)
            x, y, z = (at+SHIFT)*UNIT
            q = multiply(TURN, turn)
            points.append(dict(at=dict(x=round(-z, 3), y=round(y, 3), z=round(x, 3)),
                               turn=dict(zip('xyzw', (round(float(v), 4) for v in q)))))
        name = scene.name[child.m_PathID]
        if points and name.startswith('Dragon'):
            tracks.append(dict(name=name, points=points))
    raids = json.loads((OUTPUT.parent/'Archive49/Rules.json').read_bytes())['raids']
    rows = {k: {r.get('Id', r.get('id')): r for r in lib.table(k)}
            for k in ('ChallengeMonster MonsterSkill Grenade SkillThrow SkillMissile SkillComboAttack SkillPointHit SkillSummon').split()}
    parts = rows

    def num(v):
        return round(v, 4) if isinstance(v, float) else v

    stages, used = [], set()
    for raid in raids:
        for stage in raid['stages']:
            r = rows['ChallengeMonster'][stage['id']]
            stages.append(dict(id=stage['id'], idle=[f"{r['idle_track_prefix']}_{i}" for i in r['idle_tracks']],
                               pace=num(r['runSpeed']), rest=num(r['cdTime'])))
            used |= {s['id'] for s in stage['skills']}
    skills = []
    for i in sorted(used):
        s = rows['MonsterSkill'][i]
        out = dict(id=i, kind=s['type'], ready=num(s['readytime']), sound=s['fireAudio'], power=s['damage'])
        blast = None
        if i in parts['SkillThrow']:
            r = parts['SkillThrow'][i]
            blast = rows['Grenade'][s['damage']]
            out.update(release=num(r['throwTime']), length=num(r['duration']), speed=r['speed'], life=num(r['life']))
        if i in parts['SkillMissile']:
            r = parts['SkillMissile'][i]
            blast = rows['Grenade'][r['blastid']]
            out.update(release=num(r['burstAfterFire']), size=num(r['scale']))
        if i in parts['SkillComboAttack']:
            r = parts['SkillComboAttack'][i]
            out.update(track=r['track'], speed=r['velocity'], start=num(r['atkStart']), end=num(r['atkEnd']), length=num(r['duration']),
                       beat=num(r['attackFreq']), reach=r['attackRange'], fan=r['attackAngle'])
        if i in parts['SkillPointHit']:
            r = parts['SkillPointHit'][i]
            out.update(speed=r['velocity'], beat=num(r['attackFreq']), times=r['attackTimes'], reach=r['attackRange'], fan=r['attackAngle'])
        if i in parts['SkillSummon']:
            r = parts['SkillSummon'][i]
            out.update(speed=r['velocity'], length=num(r['duration']))
        if blast:
            out.update(power=blast['maxDamage'], least=blast['minDamage'], radius=blast['blastRange'],
                       burn=blast['dot'], burnTime=blast['dotTime'], burnRadius=blast['dotRange'])
        skills.append(out)
    # Where a lost pilot returns to: the area of the last story section before the dragon, and from then on the one of the
    # stage Dragon_Fight, the outer pad. Four returns of a recorded hard fight and two of a normal one start there.
    def area(row):
        return dict(pos=[num(v) for v in row['born_pos']], size=[num(v) for v in row['born_size']])
    story, rules, maps, scenes = ({r['id']: r for r in lib.table(t)} for t in ('StorySection', 'GameRule', 'PveMap', 'PveStage'))
    areas = [area(story[raid['end']-3]) for raid in raids]
    docks = [area(next(scenes[i] for i in maps[rules[raid['ruleId']]['mapId']]['stage'] if scenes[i]['name'] == 'Dragon_Fight'))
             for raid in raids]
    # A mission charges by the table of the mech raids. The third row holds the seconds until a pilot stands again for free.
    relive = {r['id']: r for r in lib.table('CostRelive')}
    price, rest = relive[2], relive[3]
    names = {t['name'] for t in tracks}
    missing = {s['track'] for s in skills if s.get('track')} | {n for s in stages for n in s['idle']}
    assert not missing-names, missing-names
    (OUTPUT/'Dragon.json').write_text(json.dumps(dict(tracks=tracks, stages=stages, skills=skills, homes=areas, docks=docks,
                                                       prices=price['cost'], coins=price['reliveCoin'], priceSteps=price['num'], waits=rest['time'], waitSteps=rest['num'],
                                                       stores=scene.stores(), sea=scene.sea()),
                                                  separators=(',', ':')), encoding='utf8')
    print(len(tracks), 'tracks', sum(len(t['points']) for t in tracks), 'points', len(stages), 'stages', len(skills), 'skills')
    for t in tracks:
        if t['name'] in ('DragonIdle_1', 'DragonIdle_3', 'DragonDive_1'):
            print(t['name'], [tuple(p['at'].values()) for p in t['points']][:6])


if __name__ == '__main__':
    main(Path(sys.argv[1]))
