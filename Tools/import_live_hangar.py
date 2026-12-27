"""Rebuild hangar data and the melee preview from verified local 4.9.18 assets."""
from pathlib import Path
import json
import struct
import sys
import numpy as np
from PIL import Image
from import_live_combat import Library, PROJECT, sha

RES = PROJECT / 'Assets/Resources'
HUD = RES / 'Archive49/Hud'
OUT = RES / 'Combat760/UI/Hangar'


def item_mesh(pic):
    """Use the painted item profile on both broad faces of a bevelled mesh."""
    alpha = np.array(pic.convert('RGBA'))[:, :, 3]
    h, w = alpha.shape
    positions, uvs, triangles = [], [], []
    # These coordinates are texture landmarks in Icon_WP_MechK_1.
    for x in range(10, 252):
        valid = np.flatnonzero(alpha[:, x] > 154)
        if len(valid) < 2:
            continue
        a, b = valid[0], valid[-1]
        if x > 86:
            a = round(43 - (x-86)*.014)
            b = max(a+1, min(b, round(68 - (x-86)*.017)))
        radius = min(5.5 if x < 82 else 3.9, (b-a)*.4)
        t = min(2.5, (b-a)*.22)
        first = len(positions)
        for side, y in ((.35,a),(1,a+t),(1,b-t),(.18,b),(-.18,b),(-1,b-t),(-1,a+t),(-.35,a)):
            positions.append((side*radius*.010, (54-y)*.010, (x-47)*.0095))
            uvs.append(((x+.5)/w, 1-(np.clip(y, a+.5, b-.5)+.5)/h))
        if first:
            for j in range(8):
                k = (j+1) % 8
                triangles.extend(first+i for i in (j-8,j,k-8,k-8,j,k))
        else:
            for j in range(1, 7):
                triangles.extend((0,j,j+1))
    for j in range(1, 7):
        triangles.extend((first,first+j+1,first+j))
    with (RES/'Archive49/Shapes/icon_wp_mechk_1.bytes').open('wb') as f:
        f.write(struct.pack('<i', len(positions)))
        for data in (positions, uvs):
            f.write(np.asarray(data, dtype='<f4').tobytes())
        f.write(struct.pack('<i', len(triangles)))
        f.write(np.asarray(triangles, dtype='<i4').tobytes())


def main(source):
    lib = Library(source)
    OUT.mkdir(exist_ok=True, parents=True)
    rules = json.loads((RES/'Archive49/Rules.json').read_bytes())
    sprites, used = {}, {}
    atlases = lib.read('preload/atlas')
    requested = set("""Arrow_Grey Arrow_Name Arrow_Right BG_ChipTitle BG_Normal Icon_All1
        Icon_Light Icon_Middle Icon_Heavy Icon_TimeLimit Icon_Locked Icon_Arrow3
        BG_Alpha60 BG_Alpha40 BG_ChallengeCard BG_Gradient3 BG_Gradient4
        BG_Levelbar2 BG_MechWpRecommend BTN_VSnormal BTN_VSSelected BTN_close BTN_Fold
        bg_LevelBar bg_LevelBar1 BG_MechaTitle BG_MechBack bg_MechTitle bg_Part
        bg_Property bg_Weapon bg_locked bg_mechWeapon1 bg_mechWeapon2 bg_mechWeapon3
        bg_mechWeapon4 bg_mechWeapon5 bg_mechWeapon6 bg_mechWeapon7 bar_green
        MechTitle Arrow_MechUnfold Arrow_Unfold BTN_MechBody BTN_MechWeapon BTN_MechSkill Spotlight_Blue BTN_Back2 BTN_Checkall1 BTN_LevelUp BTN_MechShop Arrow_Mech
        BTN_PaintSwitch BTN_Help Icon_Arrow2 BG_Paint BG_Paints BTN_Dark BTN_Dark1 BTN_Dark3 BTN_Highlight BTN_Tablight BTN_White
        BG_minimapHighlight Icon_Using BTN_PVEDrop BTN_MechShop2 Icon_Arrow4""".split())
    for obj in atlases.objects:
        if obj.type.name != 'MonoBehaviour':
            continue
        atlas = obj.read().m_GameObject.read().m_Name
        if atlas not in ('AtlasUI','GameAtlas','ExtraAtlas'):
            continue
        pic = next(o.read().image for o in atlases.objects if o.type.name=='Texture2D' and o.peek_name()==atlas)
        with Image.open(HUD/(atlas+'.png')) as ref:
            assert pic.convert('RGBA').tobytes()==ref.convert('RGBA').tobytes()
        for row in obj.read_typetree()['sprites']:
            key = row['name']
            if key not in requested or (atlas!='GameAtlas' and key in sprites) or (atlas=='ExtraAtlas' and key!='BG_minimapHighlight'):
                continue
            outer, inner = row['outer'], row['inner']
            x,y,w,h = [outer[k] for k in ('x','y','width','height')]
            l,t = inner['x']-x, inner['y']-y
            border = [l,h-t-inner['height'],w-l-inner['width'],t]
            sprites[key] = dict(name=key, atlas=atlas, x=x, y=pic.height-y-h, w=w, h=h,
                                border=[max(0,v) for v in border])
    print('Unused or absent:', sorted(requested-set(sprites)))
    items = lib.rows('Item')
    rows = lib.table('MechLevel')
    levels = [r for r in rows if any(p['id']==r['mechId'] for p in rules['plans'])]
    ids = {i for row in levels for i in row['unlockPartsId']}
    ids.update(r['unlockMelee'] for r in levels if r['unlockMelee'])
    unlocks = []
    for r in levels:
        award = r['unlockWeapon'] or r['unlockSkill'] or r['unlockMelee'] or next(iter(r['unlockPartsId']),0)
        if award:
            ids.add(award)
            unlocks.append(dict(mech=r['mechId'],level=r['level'],item=award))
    labels = [dict(id=i, title=items[i]['name'], image=items[i]['spriteName'].lower()) for i in sorted(ids)]
    parts = lib.rows('MechParts')
    for item in labels:
        part = parts.get(item['id'])
        if part:
            for key in ('defence','skillProtect','cabinProtect','ATKResistance','BombResistance'):
                item[key] = part[key][0]
    files = {'ui/images/icon/item/'+r['image'] for r in labels}
    files.update('ui/images/icon/mecha/'+k for k in ('icon_mechelite', 'icon_mechelite1'))
    files.update('ui/images/rolehead/'+r['portrait'] for r in rules['roster'])
    files.update('ui/images/icon/item/'+r[k] for r in rules['fits'] for k in ('weaponArt','skillArt'))
    files.add('ui/images/icon/item/icon_wp_mechk_1')
    for path in sorted(files):
        key = path.split('/')[-1]
        pic = next(o.read().image for o in lib.read(path).objects if o.type.name=='Texture2D')
        if key == 'icon_wp_mechk_1':
            item_mesh(pic)
        prev = HUD/(key+'.png')
        if prev.exists():
            with Image.open(prev) as ref:
                if pic.convert('RGBA').tobytes()==ref.convert('RGBA').tobytes():
                    used[path]=sha(prev.read_bytes())
                    continue
        pic.save(OUT/(key+'.png'))
        used[path] = sha((OUT/(key+'.png')).read_bytes())
    # AudioGun provides the swing. Melee links the contact and wall sounds separately.
    cues = set()
    melee, audio = lib.rows('Melee'), lib.rows('AudioGun')
    for record in rules['roster']:
        key = record['unlockMelee']
        cues.add('weapon/'+audio[key]['fireSource'].lower())
        for field in ('bodyAudioSource','wallAudioSource'):
            cues.add('weapon/'+melee[key][field].lower())
    for i in (3023,3024,3025,3048,3049):
        cues.add(lib.rows('Audio')[i]['source'].lower())
    samples = {}
    for cue in sorted(cues):
        clip = next(o.read() for o in lib.read('sound/'+cue).objects if o.type.name=='AudioClip')
        raw, = clip.samples.values()
        if not raw.startswith(b'RIFF'):
            raise ValueError(cue)
        name = cue.split('/')[-1]+'.wav'
        if not (RES/'Archive49/Sound'/name).exists():
            (RES/'Combat760/Audio'/name).write_bytes(raw)
        samples[cue] = sha(raw)
    data = dict(sprites=list(sprites.values()),items=labels,unlocks=unlocks)
    (OUT/'Hangar.json').write_text(json.dumps(data,ensure_ascii=False),encoding='utf8')
    (PROJECT/'Logs/Hangar760.json').write_text(json.dumps(dict(textures=used,audio=samples,
        sprites=len(sprites),items=len(labels),levels=len(levels),
        sword='Derived mesh from Icon_WP_MechK_1. No first-person mesh in the verified source.'),indent=2),encoding='utf8')
    print(len(used),'textures,',len(sprites),'sliced sprites,',len(labels),'items,',len(unlocks),'level rewards')


if __name__ == '__main__':
    main(Path(sys.argv[1]))
