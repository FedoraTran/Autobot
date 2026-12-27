"""Import the MECH combat rules that earlier releases left out of the runtime data.

Usage: python Tools/import_mech_rules.py ../Tu-lieu/DeviceImport/4.9.18/BlueStacks-760

Reads the verified configuration tables and the serialized scene transforms of the
installed build 760. No Android code is loaded or executed. The output holds piercing
and blast values, resistances, hit-part coefficients, kick and cooling of the guns, jet
recovery, shields, field supplies, objective zones, durability upkeep and match rewards.
"""
import cmath
import json
import math
import struct
import sys
from pathlib import Path

from import_live_combat import Library, OUTPUT, PROJECT

STAGES = PROJECT/'Assets/Resources/Stages'
# Source scene, stage folder, rule ids that share it, PC units per source metre, turn in
# degrees (x toward z) and source offset. main() proves every entry against the ten
# spawn points stored in the PC geometry.
LAYOUT = [
    (0, 'Energy', 'jijia_pvp_nengyuanzhan', .45, 0, (-38, 28, 0)),
    (1, 'Headquarters', 'mech_pvp_ow_test', .46, 0, (-21, 0, 0)),
    (2, 'Depot', 'mech_pvp_junxieku', .45, 0, (0, 16.7, 0)),
    (3, 'Service', 'mech_pvp_iceworld', .45, 60, None),
    (4, 'Griffin', 'mech_pvp_city', .43, 90, None),
    (6, 'GriffinCTF', 'mech_pvp_city_ctf', .43, 90, None),
]
MAPS = {150: 0, 151: 1, 152: 2, 153: 3, 155: 4, 158: 6}


def num(value):
    return round(value, 5) if isinstance(value, float) else value


def pick(row, **names):
    return {k: num(row[v]) for k, v in names.items()}


class Scene:
    """World positions of the named transforms in one serialized scene."""
    def __init__(self, env):
        self.nodes, self.names, self.box, self.ball = {}, {}, {}, {}
        for o in env.objects:
            if o.type.name == 'Transform':
                t = o.read()
                self.nodes[o.path_id] = t
                self.names[o.path_id] = t.m_GameObject.read().m_Name
        for o in env.objects:
            if o.type.name in ('BoxCollider', 'SphereCollider'):
                c = o.read()
                name = c.m_GameObject.read().m_Name
                if o.type.name == 'BoxCollider':
                    self.box[name] = c.m_Size
                else:
                    self.ball[name] = c.m_Radius

    def world(self, key):
        t = self.nodes[key]
        p = (0., 0., 0.)
        while True:
            s, q, at = t.m_LocalScale, t.m_LocalRotation, t.m_LocalPosition
            v = (p[0]*s.x, p[1]*s.y, p[2]*s.z)
            cross = (2*(q.y*v[2]-q.z*v[1]), 2*(q.z*v[0]-q.x*v[2]), 2*(q.x*v[1]-q.y*v[0]))
            p = (v[0]+q.w*cross[0]+q.y*cross[2]-q.z*cross[1]+at.x,
                 v[1]+q.w*cross[1]+q.z*cross[0]-q.x*cross[2]+at.y,
                 v[2]+q.w*cross[2]+q.x*cross[1]-q.y*cross[0]+at.z)
            parent = t.m_Father.m_PathID
            if parent not in self.nodes:
                return p
            t = self.nodes[parent]

    def find(self, name):
        return next(k for k, v in self.names.items() if v == name)

    def group(self, name):
        """Children of SpawnPoints/<name>, in their serialized order."""
        for c in self.nodes[self.find('SpawnPoints')].m_Children:
            if self.names[c.m_PathID] == name:
                return [self.world(k.m_PathID) for k in self.nodes[c.m_PathID].m_Children]
        return []


class Placement:
    def __init__(self, folder, scene, scale, turn):
        data = (STAGES/folder/'Geometry.bytes').read_bytes()
        self.spawn = [struct.unpack_from('<3f', data, 12*i) for i in range(10)]
        self.scale = scale
        self.k = cmath.rect(scale, math.radians(turn))
        sides = scene.group('police'), scene.group('terrist')
        best = None
        for p in sides[0]:
            x, y, z = self.spawn[0]
            shift = complex(x, z)-self.k*complex(p[0], p[2])
            lift = y-p[1]*scale
            error = 0
            for i, s in enumerate(self.spawn):
                error += min(math.dist(s, self.map(q, shift, lift)) for q in sides[i//5])
            if best is None or error < best[0]:
                best = error, shift, lift
        self.error, self.shift, self.lift = best
        if self.error > .02:
            raise ValueError(f'{folder}: the scene does not match the PC geometry ({self.error:.3f})')

    def map(self, p, shift=None, lift=None):
        w = self.k*complex(p[0], p[2])+(self.shift if shift is None else shift)
        return w.real, p[1]*self.scale+(self.lift if lift is None else lift), w.imag

    def vector(self, p):
        return dict(zip('xyz', (round(v, 3) for v in self.map(p))))


def stages(lib):
    out, places = [], {}
    for index, folder, key, scale, turn, offset in LAYOUT:
        scene = Scene(lib.read('scene/'+key))
        place = Placement(folder, scene, scale, turn)
        if offset:
            expected = complex(offset[0], offset[2])*scale
            assert abs(place.shift-expected) < .01 and abs(place.lift-offset[1]*scale) < .01, folder
        places[index] = place
        row = dict(stage=index, unit=scale, turn=turn, supplies=[place.vector(p) for p in scene.group('prop')])
        if index in (0, 4):
            # The trigger on Griffin is a square. Powerstation uses the round platform.
            row.update(point=place.vector(scene.world(scene.find('OccupyPoint'))),
                       half=round((scene.ball if index == 0 else {'OccupyPoint': scene.box['OccupyPoint'].x/2})['OccupyPoint']*scale, 3),
                       square=index == 4)
        elif index == 6:
            row.update(blue=place.vector(scene.world(scene.find('P_Base_CTF'))),
                       amber=place.vector(scene.world(scene.find('T_Base_CTF'))),
                       half=round(scene.ball['P_Base_CTF']*scale, 3), square=False)
        else:
            size = scene.box['PoliceField'].x
            assert size == scene.box['RebelField'].x == scene.box['PoliceField'].z
            row.update(blue=place.vector(scene.world(scene.find('PoliceField'))),
                       amber=place.vector(scene.world(scene.find('RebelField'))),
                       half=round(size/2*scale, 3), square=True)
        print(f"{folder:13s} unit {scale}  spawn error {place.error:.5f}  supplies {len(row['supplies'])}  zone {row['half']}")
        out.append(row)
    return out, places


def main(root):
    lib = Library(root)
    rows = {k: lib.rows(k) for k in ('Gun Melee MechWeapon MechSkill Shield Mine Flight Fade Mech MechJet '
                                     'Prop PropMap Battery Attitude Grenade Cannon ChallengeMonster').split()}
    tuning = {r['key'] if 'key' in r else r.get('id'): r for r in lib.table('GlobalConfig')} \
        if isinstance(lib.table('GlobalConfig'), list) else lib.table('GlobalConfig')

    def constant(name):
        value = tuning[name]
        return num(value['value'] if isinstance(value, dict) else value)

    hero = json.loads((OUTPUT.parent/'Archive49/Rules.json').read_bytes())
    parts = sorted(lib.table('DamageCoefficient'), key=lambda r: r['hitPartId'])
    assert [r['hitPartId'] for r in parts] == list(range(1, 8))

    # import_arsenal.py lists the guns and swords of the reward chest.
    arsenal = json.loads((OUTPUT/'Arsenal.json').read_bytes())
    used = {s['unlockWeapon'] for s in hero['fits']+hero['roster']+[hero['raidSuit']]+hero['storeSuits']+arsenal['guns']}
    weapons = []
    for code in sorted(used):
        gun, extra = rows['Gun'][code], rows['MechWeapon'].get(code)
        entry = dict(id=code, **pick(gun, through='Through', bomb='Bomb', minDamage='minDamage',
                                     jumpX='cameraJumpX', jumpY='cameraJumpY', boxH='crosshairJumpH', boxL='crosshairJumpL',
                                     settle='cameraRecovery', retract='retract', grape='grapeshotdistribution'),
                     burst=gun['shootType'] == 2)
        if extra:
            entry.update(pick(extra, atk='ATKResistance', blast='BombResistance', gap='hotRecoverGap', cool='ATKRecover'))
        else:
            entry.update(atk=1, blast=1, gap=1, cool=1)
        weapons.append(entry)
    blades = [dict(id=i, **pick(rows['Melee'][i], through='Through'))
              for i in sorted({s['unlockMelee'] for s in hero['fits']+hero['roster']+arsenal['blades']} | {890201}) if i]

    skills = []
    for code, r in rows['MechSkill'].items():
        entry = dict(id=code, **pick(r, atk='ATKResistance', blast='BombResistance', regen='enCoefficient'))
        if code in rows['Shield']:
            entry.update(pick(rows['Shield'][code], absorb='shieldDmgAbsorb', shieldAtk='shieldATKResistance',
                              shieldBlast='shieldBombResistance', shieldSpread='shieldAddDistribution',
                              width='shieldWidth', height='shieldHight', raise_='shieldActiveTime'))
            entry['raise'] = entry.pop('raise_')
        if code in rows['Mine']:
            entry.update(pick(rows['Mine'][code], emp='emp'))
        if code in rows['Battery'] and code in rows['Attitude']:
            base, actor = rows['Battery'][code], rows['Attitude'][code]
            entry['turret'] = dict(
                model=base['actorid']-6000, through=rows['Gun'][base['weaponId']]['Through'],
                **pick(actor, hp='hpBase', armor='Armor', thickness='defence', damage='damage', bomb='bomb',
                       atk='ATKResistance', blast='BombResistance', interval='shootFreq', burst='fireTime',
                       seek='seekTime', setup='setupTime', fan='fanAngle', rise='vertAngle', range='lockRadius'),
                **pick(base, life='maintain', unfold='developeTime', speed='flyVelocity', flight='flyTime',
                       heal='hpperEn', cost='enpersecond', ring='healrange'))
        for table in ('Flight', 'Fade'):
            if code in rows[table]:
                entry.update(pick(rows[table][code], thrust='boostAcceleration', land='landTime'))
        if code in rows['Flight']:
            entry.update(pick(rows['Flight'][code], lift='boostActiveTime'))
        skills.append(entry)

    # The maker decides the logo of the starting cockpit.
    makers = ['Infi-Tech', 'Griffin', 'Cerberus']
    jets = [dict(mech=i, recover=num(rows['MechJet'][r['MechJet']]['recover']), maker=makers.index(r['producerEn']))
            for i, r in rows['Mech'].items()]
    actors = sorted({a['id'] for raid in hero['raids'] for a in raid['actors']+raid['stages']+[s['actor'] for s in raid['summons']]})
    monsters = [dict(id=i, **pick(rows['ChallengeMonster'][i], through='Through', bomb='Bomb')) for i in actors]

    field, places = stages(lib)
    supplies = []
    for match in hero['matches']:
        rule = rows['PropMap'].get(match['id'])
        if not rule or match['mapId'] not in MAPS:
            continue
        index = MAPS[match['mapId']]
        points = next(s for s in field if s['stage'] == index)['supplies']
        assert rule['propCount'] == len(points), match['id']
        entry = dict(rule=match['id'], interval=rule['propTime'], kinds=rule['propList'], rates=rule['propRate'], specials=[])
        for n in range(1, 7):
            spot = rule[f'specialPoint{n}']
            if spot:
                # Special points are stored in centimetres.
                entry['specials'].append(dict(at=places[index].vector([v/100 for v in spot]), interval=rule[f'specialTime{n}'],
                                              kinds=rule[f'specialList{n}'], rates=rule[f'specialRate{n}']))
        supplies.append(entry)
    kinds = sorted({k for s in supplies for k in s['kinds']+[k for p in s['specials'] for k in p['kinds']]})
    # Prop types 16, 17 and 18 use the health, armour and energy recovery effects.
    boxes = [dict(id=k, type=rows['Prop'][k]['type']-16, value=rows['Prop'][k]['val'], life=rows['Prop'][k]['time_out'],
                  reach=rows['Prop'][k]['touchRange']/100) for k in kinds]
    assert all(b['type'] in (0, 1, 2) for b in boxes)

    suit = rows['Mech'][11001]
    assert all(rows['Mech'][s['id']][k] == suit[k] for s in hero['roster'] for k in ('durability', 'lossPerMin', 'lossDead'))
    upkeep = dict(max=suit['durability'], perMinute=suit['lossPerMin'], perDeath=suit['lossDead'],
                  points=constant('mechrepairquantity'), seconds=constant('mechrepairPer'),
                  gold=constant('mechrepairgold'), gems=constant('mechrepairgem'))
    ids = {m['id'] for m in hero['matches']}
    rewards = [dict(rule=r['gameId'], **pick(r, win='winRewardGold', lose='passRewardGold', weight='weight'))
               for r in lib.table('GameReward') if r['gameId'] in ids and r['mapId'] in MAPS]

    data = dict(parts=[num(r['mechCoefficient']) for r in parts], weapons=weapons, blades=blades, skills=skills, jets=jets,
                monsters=monsters, stages=field, supplies=supplies, boxes=boxes, upkeep=upkeep, rewards=rewards)
    (OUTPUT/'Mechanics.json').write_text(json.dumps(data, separators=(',', ':')), encoding='utf8')
    report = dict(tableSource=lib.table_root.name, bundles=lib.checked, parts=data['parts'], upkeep=upkeep, boxes=boxes,
                  counts={k: len(v) for k, v in data.items() if isinstance(v, list)},
                  spawnError={LAYOUT[i][1]: round(p.error, 6) for i, p in enumerate(places.values())})
    (PROJECT/'Logs/Mechanics760.json').write_text(json.dumps(report, indent=2), encoding='utf8')
    print({k: v for k, v in report.items() if k not in ('bundles',)})


if __name__ == '__main__':
    main(Path(sys.argv[1]))
