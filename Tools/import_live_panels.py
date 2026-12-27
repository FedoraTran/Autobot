"""Read the installed build's fight panels and verified skill images. Run with the device archive root."""
from pathlib import Path
import json
import sys
from PIL import Image
from import_live_combat import Library, PROJECT, sha
from import_hud import collect_widgets

SHARED = PROJECT / 'Assets/Resources/Archive49/Hud'
TARGET = PROJECT / 'Assets/Resources/Combat760/UI'

def objects(env, kind):
    return (o for o in env.objects if o.type.name == kind)

def main(source):
    lib = Library(source)
    TARGET.mkdir(parents=True, exist_ok=True)
    panels = lib.read('preload/fightpreload')
    raw = lib.read('preload/atlas')
    # The round-end animation and some older pictures only live on in the previous result.
    old = json.loads((TARGET / 'Panels.json').read_bytes())
    sheets, lookup, tables, shared, graphics = {}, {}, {}, {}, {}
    fonts = lib.read('preload/fonts')
    (TARGET / 'FatChar.ttf').write_bytes(bytes(next(o.read().m_FontData for o in objects(fonts,'Font') if o.peek_name()=='FatChar')))
    (TARGET / 'PVEKILLNumber.ttf').write_bytes(bytes(next(o.read().m_FontData for o in objects(panels,'Font') if o.peek_name()=='PVEKILLNumber')))
    for env, name in [(panels,'FatChar_EN'),(fonts,'MYH')]:
        data = bytes(next(o.read().m_FontData for o in objects(env,'Font') if o.peek_name()==name))
        if (SHARED / (name+'.ttf')).read_bytes() != data:
            raise ValueError('Font mismatch '+name)
        shared[name] = sha(data)

    def reuse(name, image):
        f = SHARED / (name+'.png')
        if not f.exists():
            return False
        with Image.open(f) as existing:
            if image.size != existing.size or image.convert('RGBA').tobytes()!=existing.convert('RGBA').tobytes():
                return False
        shared[name]=sha(f.read_bytes())
        return True

    for obj in objects(raw, 'MonoBehaviour'):
        atlas = obj.read().m_GameObject.read().m_Name
        if atlas == 'AtlasUI2':
            # The target plate takes its plain white bar from this sheet. AtlasUI holds the same sprite.
            sheets[obj.path_id] = 'AtlasUI'
        if atlas not in ('GameAtlas','AtlasUI','ExtraAtlas'):
            continue
        sheets[obj.path_id] = atlas
        pic = next(o.read().image for o in objects(raw,'Texture2D') if o.peek_name()==atlas)
        if not reuse(atlas,pic):
            raise ValueError('Shared atlas mismatch '+atlas)
        w,h = pic.size
        for entry in obj.read_typetree()['sprites']:
            outer,inner=entry['outer'],entry['inner']
            x,y,b,d=[outer[k] for k in ('x','y','width','height')]
            left,top=inner['x']-x,inner['y']-y
            borders=[left,d-inner['height']-top,b-inner['width']-left,top]
            lookup[atlas,entry['name']]=dict(atlas=atlas,name=entry['name'],
                u=x/w,v=1-(y+d)/h,w=b/w,h=d/h,border=[max(0,v) for v in borders])

    def keep(name,atlas=None):
        if not atlas:
            atlas=next(a for a,n in lookup if n==name)
        if name in graphics and graphics[name]['atlas']!=atlas:
            alias=atlas+'_'+name
            graphics[alias]=dict(lookup[atlas,name],name=alias)
            return alias
        graphics[name]=lookup[atlas,name]

    def save(name,pic):
        unique = not reuse(name,pic)
        if unique:
            pic.save(TARGET / (name+'.png'))
        graphics[name]=dict(atlas=name,name=name,u=0,v=0,w=1,h=1,live=unique)

    def image(key):
        name = key.rsplit('/',1)[1]
        if name not in graphics:
            save(name,next(objects(lib.read('ui/images/'+key),'Texture2D')).read().image)
        return name

    for key in ('Icon_Radarpot_Alliance','Icon_Radarpot_Enemy','Icon_Alliance_Big','Icon_Rebels_Big',
                'SettingNew','BTN_AutoFireOn','Bar_PVEBossB','Bar_PVEBossO','Icon_Heavy','Icon_Light','Icon_Middle',
                'Icon_LightRed','Icon_MiddleRed','Icon_HeavyRed','Icon_LightGreen','Icon_MiddleGreen','Icon_HeavyGreen'):
        keep(key,'GameAtlas' if key in ('Icon_Heavy','Icon_Light','Icon_Middle') else None)
    # The winged banner that ends the countdown.
    keep('GameStart','ExtraAtlas')
    # The list of the team in the mission, with the arrow that folds it.
    keep('BG_Teammate')
    keep('Arrow_Teammate')
    # Cards of the selection screen: the background and the lit tab.
    keep('BG_MechBlank1','GameAtlas')
    keep('BTN_MechToolbar1','GameAtlas')
    for name in ('btn_jumpbg','icon_radar','normalattack','icon_mechelite'):
        image('icon/mecha/'+name)
    image('pvenotice/bg_pvetitle')
    image('rolehead/icon_dragon')
    image('icon/mechselecticon/icon_mechsketch')
    # Older snapshots used the collection effect while the pickup icon was unavailable.
    if lib.available('ui/images/icon/mecha/icon_crystal'):
        image('icon/mecha/icon_crystal')
        crystal='icon_crystal'
    else:
        crystal='T_Jingti005_cx'
        save(crystal,next(o.read().image for o in objects(panels,'Texture2D') if o.peek_name()==crystal))
    skill_rows, missing=[],[]
    for key in sorted(set(r['icon'].lower() for r in lib.table('MechSkill'))):
        if lib.available('ui/images/icon/mecha/'+key):
            image('icon/mecha/'+key)
        else:
            missing.append(key)
    for row in lib.table('MechSkill'):
        name = row['icon'].lower()
        if name in graphics:
            skill_rows.append(dict(id=row['id'],name=name))
    # Keep the PC adapter's existing round-end animation tracks.
    groups={'GameUI','ScoreBoard','MechaSettings','Mecha','MechSelect','MechListItem','PVEDragonBoard','PVEDragon',
            'CapturedScoreBoard','MechFlagScoreBoard','AnnihalationScoreBoard','StandardScoreBoard','MechPlayer'}
    cfg=json.loads((SHARED.parent/'Rules.json').read_bytes())
    groups.update(lib.rows('Gun')[s['unlockWeapon']]['crosshair'] for s in cfg['fits']+[cfg['raidSuit']]+cfg['storeSuits'])
    melee=lib.rows('Melee')
    groups.update(melee[s['unlockMelee']]['crosshair'] for s in cfg['roster'])
    widgets,height,top=collect_widgets(panels,objects,groups,sheets,keep,{})
    # Of the window after a loss the mech matches use the plate of the PvP part, and the mission the countdown and the
    # button of the PvE part.
    def window(name):
        def lost(env, kind):
            for o in objects(env, kind):
                if o.peek_name() in ('GameUI','ScoreBoard'):
                    yield o
                elif o.peek_name() == name:
                    father = o.read().m_Component[0].component.read().m_Father
                    if father.path_id and father.read().m_GameObject.read().m_Name == 'DeathWindow':
                        yield o
        return collect_widgets(panels,lost,{'GameUI','ScoreBoard',name},sheets,keep,{},('UISlicedSprite',))[0]
    plate=('AC','HP','Back','Forward','RebornTime','PlayerBoard','Background')
    widgets.extend(dict(w, path='DeathWindow/'+w['path'][4:]) for w in window('PvP') if w['path'].split('/')[1] in plate)
    widgets.extend(dict(w, path='ReviveWindow/'+w['path'][4:]) for w in window('PvE') if w['path'].split('/')[1] in ('Death','Reborn'))
    # The kill counter of the mission, and the bar of the spawn protection.
    widgets.extend(dict(w, path='KillCounter/'+w['path'].rsplit('/',1)[1]) for w in collect_widgets(panels,objects,{'GameUI','ScoreBoard','PVEKillNotice'},sheets,keep,{})[0]
                   if '/DragonKillPanel/' in w['path'])
    widgets.extend(w for w in old['widgets'] if w['path'].startswith('RoundEnd_Mech_PVP/'))
    for reg in old['sprites']:
        graphics.setdefault(reg['name'],reg)
    for model in ('rw_lightspy','rw_mainbattle','rw_heavyshock'):
        env=lib.read('model/tpsanim/'+model)
        tables[model]=sorted(o.peek_name() for o in objects(env,'AnimationClip')
                             if o.peek_name().startswith(('Die_','Damage_','Hit02_')))
    data=dict(height=height,top=top,sprites=list(graphics.values()),widgets=sorted(widgets,key=lambda w:w['depth']),
              skills=skill_rows,crystal=crystal)
    (TARGET/'Panels.json').write_text(json.dumps(data,ensure_ascii=False,indent=1)+'\n',encoding='utf8')
    report=dict(bundles=lib.checked,shared=shared,missing=missing,crystal=crystal,motion=tables,
                skillCount=len(skill_rows),widgetCount=len(widgets))
    (PROJECT/'Logs'/'PanelSources760.json').write_text(json.dumps(report,indent=2)+'\n',encoding='utf8')
    print(len(widgets),'widgets,',len(skill_rows),'linked skill records,',len(graphics),'sprites')
    print('Uncached textures:',missing)

if __name__=='__main__':
    main(Path(sys.argv[1]))
