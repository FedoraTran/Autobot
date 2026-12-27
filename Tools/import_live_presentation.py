"""Rebuild front-end and match presentation from a verified 4.9.18 offline snapshot."""
import io
import json
from pathlib import Path
import sys
import wave
from PIL import Image
from import_live_combat import Library, PROJECT, sha

RES = PROJECT / "Assets/Resources"
UI = RES / "Combat760/UI/Presentation"
AUDIO = RES / "Combat760/Audio"
SPRITES = """BG_shop BTN_BlueStripe BTN_YellowStripe BTN_ShopTab BTN_ShopTab2
    Icon_Bluegem Icon_gold BG_MechGradient BG_MechHall BG_MechTeamMates BG_MechaInfo
    BTN_McShop1 BTN_McShop2 BTN_Mecha BTN_Mecha1 BTN_Mecha4 BTN_EquipNormal
    BTN_EquipSelected BTN_MechToolbar BTN_MechToolbar1 Icon_MechRepair""".split()
IMAGES = """btn_fight btn_garage btn_pandect btn_repair btn_spraypaint btn_suite
    bg_mechhall icon_mechpvebg icon_readyline icon_mechflag icon_dragonflag""".split()


def regions(lib):
    sprites = {}
    atlas = lib.read('preload/atlas')
    for obj in atlas.objects:
        if obj.type.name != 'MonoBehaviour':
            continue
        name = obj.read().m_GameObject.read().m_Name
        if name not in ('AtlasUI', 'GameAtlas'):
            continue
        pic = next(o.read().image for o in atlas.objects if o.type.name == 'Texture2D' and o.peek_name() == name)
        with Image.open(RES/'Archive49/Hud'/(name+'.png')) as ref:
            assert pic.convert('RGBA').tobytes() == ref.convert('RGBA').tobytes()
        for row in obj.read_typetree()['sprites']:
            key = row['name']
            if key not in SPRITES:
                continue
            outer, inner = row['outer'], row['inner']
            x, y, w, h = [outer[k] for k in ('x', 'y', 'width', 'height')]
            l, t = inner['x']-x, inner['y']-y
            edge = [l, h-t-inner['height'], w-l-inner['width'], t]
            sprites[key] = dict(name=key, atlas=name, x=x, y=pic.height-y-h, w=w, h=h,
                                border=[max(0, v) for v in edge])
    assert set(sprites) == set(SPRITES)
    return [sprites[key] for key in SPRITES]


def main(path):
    lib = Library(path)
    UI.mkdir(exist_ok=True, parents=True)
    sprites = regions(lib)
    ranks = {r['id']:r['quality'] for t in ['MechMaterial', 'MechWeapon', 'MechParts'] for r in lib.table(t)}
    goods = json.loads((RES/'Archive49/Rules.json').read_bytes())['goods']
    grades = [dict(id=g['id'], quality=ranks[g['id']]) for g in goods if g['id'] in ranks]
    (UI/'Theme.json').write_text(json.dumps(dict(sprites=sprites, grades=grades)), encoding='utf8')
    pictures, sounds = {}, {}
    for name in IMAGES:
        source = 'ui/images/icon/mecha/'+name
        pic = next(o.read().image for o in lib.read(source).objects if o.type.name == 'Texture2D')
        file = UI/(name+'.png')
        pic.save(file)
        pictures[source] = dict(size=pic.size, sha256=sha(file.read_bytes()))
    cues = lib.rows('Audio')
    sources = [cues[n]['source'].lower() for n in (3004,3009,3010,3011,3012,3018,3019,3026,3027,3028,3033,3034)]
    for key in sources + ['mech/mechmake','mech/battery_death','challenge/dragon_flyidle']:
        source = 'sound/'+key
        clip = next(o.read() for o in lib.read(source).objects if o.type.name == 'AudioClip')
        raw, = clip.samples.values()
        with wave.open(io.BytesIO(raw)) as stream:
            seconds = round(stream.getnframes()/stream.getframerate(), 3)
        dest = AUDIO/(key.split('/')[-1]+'.wav')
        if dest.exists() and dest.read_bytes() != raw:
            raise ValueError('Different clip already present at '+str(dest))
        dest.write_bytes(raw)
        sounds[source] = dict(seconds=seconds, sha256=sha(raw))
    report = dict(sprites=SPRITES, gradedItems=len(grades), images=pictures, audio=sounds, verified=lib.checked)
    (PROJECT/'Logs/Presentation760.json').write_text(json.dumps(report, indent=2), encoding='utf8')
    print(len(sprites), 'sprites,',len(pictures),'textures,',len(sounds),'cues')
    print({key:v['seconds'] for key,v in sounds.items()})


if __name__ == '__main__':
    main(Path(sys.argv[1]))
