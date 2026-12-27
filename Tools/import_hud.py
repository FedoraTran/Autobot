"""Export NGUI atlas rectangles and serialized fight panel geometry. No screen captures."""
import json
import numpy as np

def fight_ui(env,target,objects,get_table):
    output=target/'Hud'
    output.mkdir(exist_ok=True)
    panels=env('preload/fightpreload')
    atlas=env('preload/atlas')
    ids={}
    sprites={}
    def texture(e,n,alias):
        src=next(x.read() for x in objects(e,'Texture2D') if not n or x.peek_name()==n)
        src.image.save(output/(alias+'.png'))
        return src.m_Width,src.m_Height
    for o in objects(atlas,'MonoBehaviour'):
        name=o.read().m_GameObject.read().m_Name
        if name not in ('AtlasUI','GameAtlas','ExtraAtlas'):continue
        ids[o.path_id]=name
        w,h=texture(atlas,name,name)
        for entry in o.read_typetree()['sprites']:
            r=entry['outer']
            sprites[name,entry['name']]=dict(atlas=name,name=entry['name'],
                u=r['x']/w,v=1-(r['y']+r['height'])/h,w=r['width']/w,h=r['height']/h)
    selected={}
    # FriendMark's billboard uses the ui_000030 texture and a 0.45 unit particle.
    texture(panels,'ui_000030','FriendMark')
    selected['FriendMark']=dict(atlas='FriendMark',name='FriendMark',u=0,v=0,w=1,h=1)
    def icon(name,src):
        key=src+'/'+name
        texture(env('ui/images/'+key),None,name)
        selected[name]=dict(atlas=name,name=name,u=0,v=0,w=1,h=1)
    for n in ('bg_allianceanni','bg_rebelanni','bg_alliancenormal','bg_rebelnormal','bg_capturedprogress',
              'icon_radar','btn_jumpbg','normalattack','icon_overtime','icon_mechflag',
              'icon_number0','icon_number1','icon_number2','icon_number3'):
        icon(n,'icon/mecha')
    # These seven legacy animation tracks are shipped as separate Unity bundles.
    # The three decorative BG textures referenced by the round panel are absent.
    tracks={}
    for path,key in [('LT/Label','lt'),('LT/Line','lt_line'),('LT/Line1','lt_line01'),
                     ('RB/Line','rb_line'),('RB/Line1','rb_line01'),
                     ('Center/Alliance','alliance'),('Center/Rebel','rebel')]:
        clip=next(objects(env('ui/images/icon/mecha/'+key),'AnimationClip')).read()
        keys=clip.m_PositionCurves[0].curve.m_Curve
        assert all(k.weightedMode==0 for k in keys)
        end=keys[-1].value
        tracks['RoundEnd_Mech_PVP/'+path]=[dict(time=k.time,x=k.value.x-end.x,y=k.value.y-end.y,
            inX=k.inSlope.x,inY=k.inSlope.y,outX=k.outSlope.x,outY=k.outSlope.y) for k in keys]
    for font,n in [(panels,'FatChar_EN'),(env('preload/fonts'),'MYH')]:
        src=next(x.read()for x in objects(font,'Font') if x.peek_name()==n)
        (output/(n+'.ttf')).write_bytes(bytes(src.m_FontData))
    cfg=json.loads((target/'Rules.json').read_text(encoding='utf8'))
    games=get_table()
    items={x['id']:x for x in games['Item']}
    guns={x['id']:x for x in games['Gun']}
    cab={x['id']:x for x in games['MechCabin']}
    mechs={x['id']:x for x in games['Mech']}
    for entry in cfg['roster']+cfg['fits']+[cfg['raidSuit']]+cfg['storeSuits']:
        suit=mechs[entry['id']]
        cabin=cab[suit['MechCabin_Id']]
        entry['cabin']=cabin['model']
        entry['crosshair']=guns[entry['unlockWeapon']]['crosshair']
        for field,ref in [('weaponArt','unlockWeapon'),('skillArt','unlockSkill')]:
            item=items[entry[ref]]
            name=item['spriteName'].lower()
            if name not in selected:
                try:icon(name,'icon/item')
                except KeyError:
                    name=item['sketchSprite'].lower()
                    icon(name,'gunsketch')
            entry[field]=name
    lent_art(cfg,items,target.parent)
    for entry in cfg['roster']:
        if entry['portrait'] not in selected:icon(entry['portrait'],'rolehead')
    for item in cfg['goods']:
        name=item['art']
        if name in selected:continue
        try:icon(name,'icon/item')
        except KeyError:
            # Some shop chips have no individual image bundle. Use the matching factory portrait.
            item['art']={3001:'o_1',3002:'o_1',100091:'l_1',100092:'m_1',100093:'h_1'}[item['id']]
    (target/'Rules.json').write_text(json.dumps(cfg,ensure_ascii=False,indent=1)+'\n',encoding='utf8')
    def keep(name,atlas=None):
        if not atlas:atlas=next(at for at,key in sprites if key==name)
        if name in selected and selected[name]['atlas']!=atlas:
            raise ValueError(('atlas conflict',name,atlas,selected[name]['atlas']))
        selected[name]=sprites[atlas,name]
    for n in ('Icon_LightAnni','Icon_MiddleAnni','Icon_HeavyAnni','Icon_NoneAnni','Icon_Radarpot_Alliance',
              'Icon_Radarpot_Enemy','Icon_CrystalGreen','Icon_CrystalRed','Icon_Alliance_Big','Icon_Rebels_Big',
              'SettingNew','BTN_AutoFireOn','BG_AllianceCaptured','BG_RebelCaptured'):
        keep(n)
    names={'MechaSettings','CapturedScoreBoard','MechFlagScoreBoard','AnnihalationScoreBoard','StandardScoreBoard',
           'Mecha','GameUI','ScoreBoard','RoundEnd_Mech_PVP'}|{r['crosshair'] for r in cfg['fits']}
    rows,height,top=collect_widgets(panels,objects,names,ids,keep,tracks)
    assert height==768 and top==35
    data=dict(height=height,top=top,sprites=list(selected.values()),widgets=sorted(rows,key=lambda s:s['depth']))
    (output/'Panels.json').write_text(json.dumps(data,ensure_ascii=False,indent=1)+'\n',encoding='utf8')
    print(len(rows),'serialized widgets',len(selected),'UI graphics')


def lent_art(cfg,items,resources):
    """The live download has the full pictures of the mission's guns and skills. Its last rocket pack is missing."""
    places=[resources/'Combat760/UI/Hangar',resources/'Archive49/Hud']
    for entry in [cfg['raidSuit']]+cfg['storeSuits']:
        for field,ref in [('weaponArt','unlockWeapon'),('skillArt','unlockSkill')]:
            name=items[entry[ref]]['spriteName'].lower()
            for art in (name,name[:-1]+'2',name[:-1]+'1'):
                if any((at/(art+'.png')).exists() for at in places):
                    entry[field]=art
                    break


def collect_widgets(panels,objects,names,ids,keep,tracks,also=()):
    """Read the serialized transforms, including negative scales and the NGUI pivot."""
    def scripts(go):
        return {c.component.read().m_Script.read().m_Name:c.component.read_typetree()
                for c in go.m_Component if c.component.type.name=='MonoBehaviour'
                and not c.component.read().m_Script.file_id and c.component.read().m_Script.path_id}
    def vec(t):return np.array([t.x,t.y,t.z])
    rows=[]
    def visit(go,path,pm):
        t=go.m_Component[0].component.read()
        x,y,z=vec(t.m_LocalRotation)
        cross=np.array([[0,-z,y],[z,0,-x],[-y,x,0]])
        mat=np.eye(4)
        mat[:3,:3]=(np.eye(3)+2*cross@(cross+t.m_LocalRotation.w*np.eye(3)))@np.diag(vec(t.m_LocalScale))
        mat[:3,3]=vec(t.m_LocalPosition)
        m=pm@mat
        components=scripts(go)
        kind=next((k for k in ('UISprite','UILabel','UITexture',*also) if k in components),None)
        if kind:
            u=components[kind]
            if kind in also:kind='UISprite'
            name=u.get('mSpriteName','')
            if name:name=keep(name,ids[u['mAtlas']['m_PathID']]) or name
            label=u.get('mText','')
            w,h=np.linalg.norm(m[:2,:2],axis=0)
            if np.linalg.det(m[:2,:2])<0:w=-w
            angle=np.rad2deg(np.arctan2(m[1,0]/w,m[0,0]/w)) if w else 0
            props={}
            if u.get('mEffectStyle'):
                props.update(effect=u['mEffectStyle'],effectColor=list(u['mEffectColor'].values()),
                             offsetX=u['mEffectDistance']['x'],offsetY=u['mEffectDistance']['y'])
            if u.get('mType')==3:
                props.update(filled=True,direction=u['mFillDirection'],invert=bool(u['mInvert']))
            if u.get('mType')==1 or 'UISlicedSprite' in components:props['sliced']=True
            if path in tracks:props['keys']=tracks[path]
            # The wide face of the headings. Its sister FatChar_EN only serves the numbers.
            if u.get('mFont',{}).get('m_PathID')==-8419580140252229910:props['fat']=True
            if u.get('mFont',{}).get('m_PathID')==-7805007512516343280:props['tally']=True
            rows.append(dict(path=path,kind=kind,sprite=name,text=label,x=round(m[0,3],3),y=round(m[1,3],3),
                            width=round(w,3),height=round(h,3),angle=round(angle,2),pivot=u['mPivot'],
                            digits=u.get('mFont',{}).get('m_PathID')==-4922034396919871871,
                            depth=u['mDepth'],color=list(u['mColor'].values()),**props))
        for child in t.m_Children:
            sub=child.read().m_GameObject.read()
            visit(sub,path+'/'+sub.m_Name,m)
    for o in objects(panels,'GameObject'):
        key=o.peek_name()
        if key not in names:continue
        go=o.read()
        if key=='GameUI':
            height=scripts(go)['UIRoot']['manualHeight']
        elif key=='ScoreBoard':
            top=-go.m_Component[0].component.read().m_LocalPosition.y
        elif key=='Mecha' and go.m_Component[0].component.read().m_Father.read().m_GameObject.read().m_Name!='FrontSight':
            continue
        else:visit(go,key,np.eye(4))
    return rows,height,top
