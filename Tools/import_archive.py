"""Read-only importer for the supplied Crisis Action 4.9.18 Android asset pack.
Usage: python Tools/import_archive.py path/to/file.xapk [rules audio motion city hud shapes]
Requires UnityPy 1.25.4 and numpy. No Android assemblies or game code are run.
"""
from pathlib import Path
from zipfile import ZipFile
from tempfile import TemporaryFile
import hashlib, struct, sys, shutil, json
import UnityPy
import numpy as np
from read_tables import blocks, Table

project = Path(__file__).resolve().parents[1]
assets = project / 'Assets' / 'Resources'
target = assets / 'Archive49'
target.mkdir(exist_ok=True)
prefix = 'assets/bundles/'
def env(key): return UnityPy.load(pack.read(prefix+key))
def objs(e,kind): return (o for o in e.objects if o.type.name==kind)
def sub(r, keys): return {k:r[k] for k in keys.split()}
def clean(s): return s.replace('Ⅰ','I').replace('Ⅱ','II').strip()
def audio_key(s): return s.rsplit('/',1)[-1].lower()
def dump(d, name):
    (target/name).write_text(json.dumps(d,ensure_ascii=False,indent=1)+'\n',encoding='utf8')
def load_tables():
    needed=set(('Mech MechMaterial MechExpBag Shop Melee MechCabin MechParts MechLevel MechSkill Role MechWeapon Gun AudioGun Audio Item Rocket Grenade '
                'Battery Mine Shield Cannon MechJet MechRule GameRule GameMode Map StorySection PveNest '
                'HatchPoint ChallengeMonster MonsterSkill PveMechLevel DamageCoefficient '
                'ChallengeMode FieldStore FieldStoreOption PVERule LotteryReward SkillThrow SkillPhysical SkillRapid').split())
    tables={}
    for key in ('configsde','configsde2','configsde3'):
        data=next(objs(env(key),'TextAsset')).read().m_Script.encode('utf8','surrogateescape')
        for k,_,block in blocks(data):
            name=k.removesuffix('Mgr')
            if name in needed:
                tables[name]=Table(block).rows()
    assert needed==tables.keys(),needed-tables.keys()
    return tables

def rules():
    tables=load_tables()
    idx={k:{r.get('id',r.get('Id')):r for r in rows} for k,rows in tables.items()}
    def row(t,i):return idx[t][i]
    def sound(i):return audio_key(row('Audio',i)['source'])
    def suit(i,weapon=None,ability=None,weaponLevel=1,skillLevel=1,store=False):
        m=row('Mech',i)
        role=row('Role',i)
        # The suits of the mission only exist at level 30.
        l=next(r for r in tables['MechLevel'] if r['mechId']==i and r['level']==(m['defaultLevel'] if i>200000 else 1))
        l=dict(l,unlockWeapon=weapon or l['unlockWeapon'],unlockSkill=ability or l['unlockSkill'])
        w,s=l['unlockWeapon'],l['unlockSkill']
        gun,item,audio,skill=row('Gun',w),row('Item',w),row('AudioGun',w),row('MechSkill',s)
        parts=[row('MechParts',p) for p in l['unlockPartsId']]
        stats={k:sum(r[k][0] for r in parts) for k in
               'hp armor velocity_base maxEn enRecover legProtect weaponProtect repairSpeed'.split()}
        stats['stepSeconds']=sum(r['step_freq'] for r in parts)
        jet=row('MechJet',m['MechJet'])
        out=dict(id=i,name=clean(role['name']),body=role['tp'],weaponName=clean(item['name']),
                 # The client shows the name of the item. A dozen rows of MechSkill carry an outdated one.
                 model=item['resource'],skillName=clean(row('Item',s)['name']),skillType=skill['type'],
                 tier=m['type'],danger=m['dangerHp'],engine=sound(m['engineSound']),
                 warning=sound(m['lowHpEngineSound']),step=sound(m['stepSound']),
                 shot=audio_key(audio['fireSource']),jetSpeed=jet['speed'],jetDuration=jet['maintain'],
                 jetDelay=jet['refresh'],jetCount=jet['time'],**l,**stats,
                 **sub(gun,'basicDamage shootSpeed bulletPerShoot effectiveRange maximumRange'),
                 **sub(skill,'activeEn lossEnPerSec CTF_Drop'),
                 **sub(row('MechWeapon',w),'hot hotPerAtk hotRecoverWait hotRecover'))
        # The raid record has no melee item. Use the matching medium arm animation for the PC shortcut.
        blade=row('Melee',l['unlockMelee'] or 890201)
        out.update(weaponLevel=weaponLevel,skillLevel=skillLevel,store=store,portrait=role['roleHead'].lower(),
            meleeName=clean(row('Item',blade['id'])['name']),bladeTime=blade['speed'],
            bladeReach=blade['range'],bladeDamage=blade['damag'],bladeReady=blade['readyTime'],bladeGap=blade['atkGap'],
            **sub(gun,'minDistributionStand minDistributionRun maxDistributionStand maxDistributionRun distributionRecovery distributionPlusPerBulletStand distributionPlusPerBulletRun firePerShoot shootInterval drawSpeed recoil recoilRecover cameraJumpY'))
        if w in idx['Cannon']:
            c=row('Cannon',w)
            g=row('Grenade',c['grenade'])
            out.update(grenade=c['grenade'],shellSpeed=c['speed'],shellType=c['type'],boostY=c['boostY'],trail=g['trailFx'],**sub(g,'maxDamage minDamage blastRange'))
        if s in idx['Rocket']:out.update(sub(row('Rocket',s),'rocketNum rocketFreq rocketReload rocketVelocity rocketDistribution'))
        if s in idx['Grenade']:
            g=row('Grenade',s)
            out.update(skillPower=g['maxDamage'],skillRadius=g['blastRange'],skillMin=g['minDamage'],skillTrail=g['trailFx'])
        if s in idx['Shield']:out.update(sub(row('Shield',s),'shieldDmgAbsorb shieldReduceVelocity'))
        if s in idx['Mine']:out.update(sub(row('Mine',s),'maintain radar maxNum mineNum'))
        if s in idx['Battery']:
            b=row('Battery',s)
            gun=row('Gun',b['weaponId'])
            out.update(**sub(b,'maintain developeTime weaponId'),turretRange=gun['maximumRange'],
                       turretDamage=gun['basicDamage'],turretDelay=gun['shootSpeed'])
        return out
    roster=[suit(i+j) for i in (10001,10003,11001,11101,11103,12001,12003,12005) for j in (0,1)]
    from import_workshop import workshop
    bench=workshop(tables,idx,roster,suit)
    games=[]
    for g in tables['GameRule']:
        mode=g['gameMode']
        if mode not in (37,38,43,44) and g['id'] not in (20301,20302,20303):continue
        mp=row('Map',g['mapId'])
        m=idx['MechRule'].get(g['id'],{}).copy()
        m.pop('id',None)
        games.append(dict(**sub(g,'id mapId gameMode maxTeamer round roundTime winKillCount rebornTime rebornInvincibleTime'),
                          title=row('GameMode',mode)['name'],bulletTrack=row('GameMode',mode)['bulletTrack'],mapName=mp['name'],scene=mp['scene'],**m))
    def nest(section):
        return row('PveNest',row('StorySection',section)['nestIds'][0])['hatchId']
    def monster(i):
        r=row('ChallengeMonster',i)
        skills=[]
        for j,weight in zip(r['skillId'],r['skillRate'],strict=True):
            skill=row('MonsterSkill',j)
            raw=skill['damage']
            shell=idx['Grenade'].get(raw,{})
            power=0 if skill['type']==28 else shell.get('maxDamage',raw)
            entry=dict(id=j,weight=weight,power=power,**sub(skill,'type damage fireAct'))
            # What the ground troops do: a throw (type 10), a blow on the ground (11), a dash (1) and the end of a fireball (4).
            if i<10000 and skill['type'] in (1,10,11) or skill['type']==4:
                throw,blow,dash=(idx[t].get(j,{}) for t in ('SkillThrow','SkillPhysical','SkillRapid'))
                entry.update(range=skill['range'],ready=skill['readytime'],least=shell.get('minDamage',power),
                             strike=throw.get('throwTime',blow.get('burstAfterFire',0)),span=throw.get('duration',blow.get('burstAfterFire',0)),
                             speed=throw.get('speed',dash.get('speed',0)),radius=throw.get('radius',blow.get('radius',shell.get('blastRange',0))),
                             ahead=blow.get('frontDistance',0))
            skills.append(entry)
        return dict(**sub(r,'id name actorid hpBase runSpeed damage atkRate cdTime killExp killContent'),
                    reach=r['range'],hitTime=r['apply_time'],size=r['actor_scale'],skills=skills)
    raids=[]
    for d in range(3):
        start,end=12606-1000*d,12704-1000*d
        hatches=[sub(row('HatchPoint',i),'id pos monsterIds monsterRates maxNumber interval gushNumber totalNumber delay') for i in nest(start)]
        actors=sorted(set(j for h in hatches for j in h['monsterIds']))
        boss=row('ChallengeMonster',row('HatchPoint',nest(end)[0])['monsterIds'][0])
        stages=[monster(i) for i in [boss['id']]+boss['dataID']]
        assert len(stages)==1+len(boss['stageHP'])
        summons=[]
        for action in (s for stage in stages for s in stage['skills'] if s['type']==28):
            for h in row('PveNest',action['damage'])['hatchId']:
                point=row('HatchPoint',h)
                summons.append(dict(nest=action['damage'],pos=point['pos'],delay=point['delay'],actor=monster(point['monsterIds'][0])))
        # What a score is worth: the grades B, A, S and SS, the pay of each and the prices of the cards after the free ones.
        course=row('ChallengeMode',20303-d)
        assert len(set(course['boxConfig']))==1 and course['rPointAward']==course['rPointMonth']
        purse=dict(grades=course['gradeScore'],marks=course['gradeProg'],best=course['maxScore'],gold=course['goldReward'],
                   xp=course['expReward'],research=course['rPointAward'],cardPrice=course['chestPrice'],cardType=course['boxConfig'][0],
                   cardBack=course['degree'])
        raids.append(dict(ruleId=20303-d,purse=purse,start=start,end=end,endScore=row('StorySection',start)['endScore'],summons=summons,mechId=row('StorySection',start)['mechIds'][0],
                          hatches=hatches,actors=list(map(monster,actors)),thresholds=boss['stageHP'],stages=stages))
    assert len(games)==14 and all(r['mechId']==211101 for r in raids)
    # The shop of the landing area sells the other suits of the mission. The three stores of a mission sell the same.
    offers=[row('FieldStoreOption',i) for i in row('FieldStore',1)['option']]
    assert all(row('FieldStore',i)['option']==row('FieldStore',1)['option'] for i in (2,3)) and all(o['type']==2 for o in offers)
    store=[dict(id=o['id'],suit=o['val'],name=o['name'],info=o['info'],gems=o['gemPrice'],gold=o['goldPrice'],limit=o['rebuy']) for o in offers]
    # First-aid kits come from the shop of the flight in and from the cards. The client counts ten seconds between two of them
    # (MechaManager.Response of ScUseProp).
    assert row('PVERule',20301)['bandage']==900133
    kit=dict(item=900133,wait=10,offers=[dict(id=i,suit=0,name=o['name'],info=o['info'],gems=o['gemPrice'],gold=o['goldPrice'],
             limit=o['rebuy'],count=o['itemNum']) for i,o in ((i,row('FieldStoreOption',i)) for i in (3,4))])
    cards=[]
    for r in tables['LotteryReward']:
        if r['type'] not in {x['purse']['cardType'] for x in raids}:continue
        thing=idx['Role'].get(r['roleId']) if r['roleId'] else idx['Item'][r['itemId']]
        cards.append(dict(id=r['id'],type=r['type'],item=r['itemId'],role=r['roleId'],count=max(1,r['num']),weight=r['ratio'],show=r['show'],
                          days=max(r['itemDuration'],r['roleDuration'])//86400,name=clean(thing['name']) or 'RPG',
                          art=(thing['icon'] if r['roleId'] else thing['spriteName'])))
    # Their roles are called PVE Medium and the like. Only the shop has names for them.
    titles={o['suit']:o['name'] for o in store}
    def lend(i):return dict(suit(i),name=titles[i])
    dump(dict(version='4.9.18',roster=roster,raidSuit=lend(211101),storeSuits=[lend(o['suit']) for o in store if o['suit']!=211101],
              store=store,kit=kit,cards=cards,**bench,matches=games,raids=raids,
              pveLevels=tables['PveMechLevel'],critical=tables['DamageCoefficient'][0]['mechCoefficient'],
              weakPoint=tables['DamageCoefficient'][0]['challengeCoefficient']),'Rules.json')
    print(len(roster),'loadouts',len(games),'matches',len(raids),'raid configurations')

def audio():
    directory=target/'Sound'
    directory.mkdir(exist_ok=True)
    keys=set('bgm_dragon_combat bgm_dragon_boss bgm_loop bgm_intro bgm_addtime addtime_start'.split())
    keys.update(('engine_light engine_middle engine_heavy danger_light danger_middle danger_heavy '
                 'mech_run1 mech_run2 mech_run3 kill kill_2 kill_3 kill_4 kill_5 kill_6 kill_7 kill_8 '
                 'mech_assassin_start mech_fade mech_death shield_hit mine_install mine_blast bmachinegun_install '
                 'bmachinegun_fire rocket_bomb round_win round_lose crystal_on their_lost our_lost our_back their_back '
                 'occupy occ_success cannon_blast autocannon_blast dragon_show dragon_death dragon_fireball '
                 'dragon_trample dragon_fire dragon_callup dragon_whipping dragon_claw dragon_plate').split())
    files={}
    for path in pack.namelist():
        k=path.removeprefix(prefix)
        if not k.startswith(('sound/mech/','sound/challenge/dragon_','sound/weapon/mech/','sound/bgm/')):continue
        name=audio_key(k)
        if name not in keys and not (k.startswith('sound/weapon/mech/') and name.endswith(('_fire','_overheat'))):continue
        clip=next(objs(env(k),'AudioClip')).read()
        samples=next(iter(clip.samples.values()))
        assert samples.startswith(b'RIFF') and name not in files
        (directory/(name+'.wav')).write_bytes(samples)
        files[name]=dict(bundle=k,seconds=clip.m_Length,sha256=hashlib.sha256(samples).hexdigest())
    assert not keys-files.keys(),keys-files.keys()
    (project/'Tools'/'sound_sources.json').write_text(json.dumps(files,indent=1,sort_keys=True)+'\n',encoding='utf8')
    print(len(files),'audio files')

def motion():
    clips=[o.read() for o in objs(env('model/tpsanim/rw_heavyshock'),'AnimationClip')]
    for tier in (1,2,3):
        clip=next(objs(env(f'model/ui_rw/{tier}_idle_l'),'AnimationClip')).read()
        clip.m_Name=f'LobbyIdle{tier}'
        clips.append(clip)
    with (target/'Heavy.bytes').open('wb') as f:
        def integer(v):f.write(struct.pack('<i',v))
        def string(v):
            b=v.encode('utf8')
            assert len(b)<128
            f.write(bytes([len(b)])+b)
        integer(len(clips))
        for c in clips:
            string(c.m_Name)
            for kind,channels in ((c.m_RotationCurves,'xyzw'),(c.m_PositionCurves,'xyz')):
                integer(len(kind))
                for q in kind:
                    string(q.path.split('/')[-1])
                    keys=q.curve.m_Curve
                    integer(len(keys))
                    for t in keys:
                        f.write(struct.pack('<'+'f'*(len(channels)+1),t.time,*(getattr(t.value,k) for k in channels)))
    print(len(clips),'animation clips')

if __name__=='__main__':
    with ZipFile(sys.argv[1]) as source, TemporaryFile() as cache:
        with source.open('assetpackqzdny.apk') as stream:shutil.copyfileobj(stream,cache,4194304)
        with ZipFile(cache) as pack:
            actions=sys.argv[2:] or ['rules','audio','motion','city','hud','shapes']
            if 'rules' in actions and 'hud' not in actions:
                actions.insert(actions.index('rules')+1,'hud')
            for action in actions:
                if action=='shapes':
                    from import_shapes import shapes
                    shapes(env,target,objs)
                elif action=='hud':
                    from import_hud import fight_ui
                    fight_ui(env,target,objs,load_tables)
                elif action=='city':
                    from import_city import city
                    city(env('scene/mech_pvp_city_ctf'),assets)
                else:{'audio':audio,'rules':rules,'motion':motion}[action]()
