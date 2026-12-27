"""Every gun and sword of the mech reward chest, the chest itself, sale values and shop pages.

Reads the installed tables. The figures of the guns that the loadout file already knows are rebuilt with the
same code and compared with it, so a wrong mapping stops the run.
Usage: python Tools/import_arsenal.py path/to/BlueStacks-760
"""
from pathlib import Path
import json
import re
import sys
from import_live_combat import Library, PROJECT

RES = PROJECT/'Assets/Resources'
OUT = RES/'Combat760'
ART = OUT/'UI/Hangar'
GUN = '''basicDamage shootSpeed bulletPerShoot effectiveRange maximumRange minDistributionStand minDistributionRun
    maxDistributionStand maxDistributionRun distributionRecovery distributionPlusPerBulletStand distributionPlusPerBulletRun
    firePerShoot shootInterval drawSpeed recoil recoilRecover cameraJumpY crosshair'''.split()
HEAT = 'hot hotPerAtk hotRecoverWait hotRecover'.split()
KINDS = dict(MechWeapon=1, MechSkill=2, MechParts=3, MechMaterial=4, Paints=4, MechPaint=7)


def clean(name):
    return name.replace('Ⅰ', 'I').replace('Ⅱ', 'II').replace('Bedge', 'Badge').strip()


def main(source):
    lib = Library(source)
    names = 'Item Gun AudioGun MechWeapon MechSkill MechParts MechMaterial Paints MechPaint MechColor Cannon Grenade Melee MechChest Shop MechPrice MechExpBag GameReward'
    rows = {k: lib.rows(k) for k in names.split() if k not in ('MechExpBag', 'GameReward')}
    items = rows['Item']
    base = json.loads((RES/'Archive49/Rules.json').read_bytes())
    extra = json.loads((OUT/'Extra.json').read_bytes())

    def arm(code):
        gun, item, mech = rows['Gun'][code], items[code], rows['MechWeapon'][code]
        out = dict(unlockWeapon=code, weaponName=clean(item['name']), model=item['resource'],
                   shot=rows['AudioGun'][code]['fireSource'].rsplit('/', 1)[-1].lower(), weaponLevel=mech['unlockLevel'],
                   weaponArt=item['spriteName'].lower(), **{k: gun[k] for k in GUN}, **{k: mech[k] for k in HEAT})
        if code in rows['Cannon']:
            cannon = rows['Cannon'][code]
            shell = rows['Grenade'][cannon['grenade']]
            out.update(grenade=cannon['grenade'], shellSpeed=cannon['speed'], shellType=cannon['type'], boostY=cannon['boostY'],
                       trail=shell['trailFx'], **{k: shell[k] for k in ('maxDamage', 'minDamage', 'blastRange')})
        return out

    known = {}
    for spec in base['fits']:
        known.setdefault(spec['unlockWeapon'], spec)
    for code, spec in known.items():
        for key, value in arm(code).items():
            have = spec.get(key)
            same = abs(have-value) < 1e-6 if isinstance(value, float) and have is not None else have == value
            assert same or key == 'weaponLevel' and not spec['store'], (code, key, have, value)

    chest = [r for r in rows['MechChest'].values() if r['type'] in (1, 2)]
    assert all(sum(r['ratio'] for r in chest if r['type'] == t) == 50000 for t in (1, 2))
    drops = {r['itemId'] for r in chest}

    def grade(code):
        mech = rows['MechWeapon'][code]
        assert len(mech['mechType']) == 1
        return dict(armsTier=mech['mechType'][0], armsGen=min(mech['mechGeneration']), armsQuality=mech['quality'])

    swords = {code for code in rows['MechWeapon'] if code in rows['Melee']}
    guns = [dict(arm(code), **grade(code)) for code in sorted(drops & rows['MechWeapon'].keys()-known.keys()-swords)]
    blades = []
    for code in sorted(drops & swords | {s['unlockMelee'] for s in base['fits']} | {890101, 890201, 890301}):
        hit = rows['Melee'][code]
        blades.append(dict(unlockMelee=code, meleeName=clean(items[code]['name']), meleeLevel=rows['MechWeapon'][code]['unlockLevel'],
                           meleeArt=items[code]['spriteName'].lower(), model=items[code]['resource'], bladeTime=hit['speed'],
                           bladeReach=hit['range'], bladeDamage=hit['damag'], bladeReady=hit['readyTime'], bladeGap=hit['atkGap'],
                           **grade(code)))
    for spec in base['fits']:
        blade = next(b for b in blades if b['unlockMelee'] == spec['unlockMelee'])
        assert all(blade[k] == spec[k] for k in ('meleeName', 'bladeTime', 'bladeReach', 'bladeDamage', 'bladeReady', 'bladeGap'))

    # Labels for everything that can lie in the depot.
    wanted = set(drops) | {g['id'] for g in base['goods']} | known.keys() | {p['id'] for p in extra['parts']}
    wanted |= {s['unlockSkill'] for s in extra['skills']+base['fits']} | rows['MechPaint'].keys() | swords | {c['paintId'] for c in rows['MechColor'].values()}
    experience = {r['itemId']: r['expVal'] for r in lib.table('MechExpBag')}
    labels = []
    for code in sorted(wanted):
        if code not in items:
            continue
        table = next((t for t in KINDS if code in rows[t]), None)
        row = rows[table][code] if table else {}
        kind = 5 if code in experience else KINDS.get(table, 0)
        label = dict(id=code, title=clean(items[code]['name']), image=items[code]['spriteName'].lower(), kind=kind,
                     quality=max(1, row.get('quality', 1)), ep=row.get('exchangePoint', 0), tiers=row.get('mechType') or [])
        sketch = items[code]['sketchSprite'].lower()
        if kind in (1, 2) and sketch != 'default':
            label['sketch'] = sketch
        labels.append(label)

    pages = {14: 0, 12: 1, 15: 2, 13: 3}
    offers = [dict(shop=r['id'], id=r['itemId'], page=pages[r['mech']], gems=r['gem'], gold=r['gold'], count=r['subCount'])
              for r in sorted(rows['Shop'].values(), key=lambda r: (r['order'], r['id'])) if r['mech'] in pages and r['visible']]
    lists = []
    for kind in (1, 2):
        own = sorted((r for r in chest if r['type'] == kind), key=lambda r: r['id'])
        lists.append(dict(id=kind, items=[r['itemId'] for r in own], amounts=[r['num'] for r in own], weights=[r['ratio'] for r in own],
                          shown=[r['itemId'] for r in own if r['show']]))
    ids = {m['id'] for m in base['matches']}
    pay = [dict(rule=r['gameId'], winGold=r['winRewardGold'], loseGold=r['passRewardGold'], winExp=r['winRewardExp'], loseExp=r['passRewardExp'])
           for r in lib.table('GameReward') if r['gameId'] in ids]
    settings = [r['gemCost'] for r in sorted(rows['MechPrice'].values(), key=lambda r: r['id'])]

    pictures = 0
    for image in sorted({l['image'] for l in labels if l['image'] not in ('', 'default')}):
        if any((folder/(image+'.png')).exists() for folder in (ART, RES/'Archive49/Hud', OUT/'UI/Paint')):
            continue
        try:
            pic = next(o.read().image for o in lib.read('ui/images/icon/item/'+image).objects if o.type.name == 'Texture2D')
        except KeyError:
            print('no picture', image)
            continue
        pic.save(ART/(image+'.png'))
        pictures += 1

    # Figures on the attribute page of the client.
    bars = dict(damage='damageBar', blast='BombBar', rate='shootSpeedBar', aim='DistributionBar', steady='cameraJumpBar', pierce='ThroughBar', range='rangeBar')
    dials = [dict(id=code, **{k: rows['Gun'][code][v] for k, v in bars.items()})
             for code in sorted(known.keys() | {g['unlockWeapon'] for g in guns})]
    edge = dict(damage='damageBar', rate='speedBar', aim='atkSpeedBar', pierce='ThroughBar', range='rangeBar')
    dials += [dict(id=b['unlockMelee'], **{k: rows['Melee'][b['unlockMelee']][v] for k, v in edge.items()}) for b in blades]
    drawings = OUT/'UI/Sketch'
    drawings.mkdir(exist_ok=True)
    for sketch in sorted({l['sketch'] for l in labels if 'sketch' in l}):
        pic = next(o.read().image for o in lib.read('ui/images/gunsketch/'+sketch).objects if o.type.name == 'Texture2D')
        pic.save(drawings/(sketch+'.png'))

    # The badge of the mech kill counter.
    badges = OUT/'UI/Kills'
    badges.mkdir(exist_ok=True)
    for name in ['bg_m_1', 'bg_m_2', 'bg_m_3', 'icon_assist']+['k_m_%d' % n for n in range(1, 9)]:
        pic = next(o.read().image for o in lib.read('ui/images/killtypes/'+name).objects if o.type.name == 'Texture2D')
        pic.save(badges/(name+'.png'))
    for name in ('btn_mech2',):
        next(o.read().image for o in lib.read('ui/images/button/'+name).objects if o.type.name == 'Texture2D').save(ART/(name+'.png'))

    # One line about every skill. The colour tags of the client are dropped.
    notes = [dict(id=l['id'], text=re.sub(r'\[[0-9a-fA-F]{6}\]|\[-\]', '', rows['MechSkill'][l['id']]['info']).strip())
             for l in labels if l['kind'] == 2]
    sample = next(r for r in lib.table('GameReward') if r['gameId'] == 25001)
    combo = [0, 0]+[sample['comboKill%d' % n] for n in range(2, 11)]
    data = dict(guns=guns, blades=blades, notes=notes, combo=combo, labels=labels, offers=offers, chests=lists, pay=pay, dials=dials, settings=settings)
    (OUT/'Arsenal.json').write_text(json.dumps(data, ensure_ascii=False, separators=(',', ':')), encoding='utf-8')
    print({k: len(v) for k, v in data.items()}, 'new pictures', pictures, 'checked', len(known), 'known guns')


if __name__ == '__main__':
    main(Path(sys.argv[1]))
