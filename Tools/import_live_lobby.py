"""Collect every sprite used by the original mech menu windows and pack the missing ones into one sheet.

A second sheet holds the windows of the mission: its shop, the reward cards and the result.
"""
from pathlib import Path
import json
import sys
import numpy as np
from PIL import Image
from import_live_combat import Library, PROJECT

OUT = PROJECT / 'Assets/Resources/Combat760/UI/Hangar'
WINDOWS = """MechHomeWindow MechFooter MechaShop ChatBrief MechRepairWindow MechSuiteWindow MechGarageWindow
    MechMatchHallWindow MechPaintWindow MechSelect MechMake MechPVPReward MechPVPRewardItem MechPVPToolbarItem MechSuiteListItem
    MechFightListItem MechSelectItem MechRepairItem GarageMechItem GarageEquipItem GarageItemItem MechCoreItem
    MechGaragePaintsItem StoreItemListItem MechHelpTexDlg MechRepairMyself MechChipItem MechReward MechPlayerListItem
    RewardMechItem MechGetEquip MechChipWindow MechExpFillDlg ExpBagItem MechPaintsItem""".split()
EXTRA = """StoreOrangeTop StoreGreenTop StorePurpleTop StoreBlueTop StoreGrayTop StoreGreyTop StoreWhiteTop StoreRedTop
    StoreYellowTop BTN_Mech2 BTN_Highlight Highlight_Mapset Icon_PartsRankC Icon_PartsRankB Icon_PartsRankA Icon_PartsRankS
    BTN_TabDark BTN_Unfold BTN_ShopTab2 BTN_tab BTN_Tab2 BTN_Tab2_Selected Icon_Victory Icon_Defeat GameDraw
    BG_ScoreList_Blue BG_ScoreList_Red BG_ScoreList_Death Bar_durable Bar_MechaSelf_Blue Bar_MechaSelf_Red ON OFF BTN_Thumb
    Bar_damage_background Bar_damage2 BTN_Friend BTN_Friend2 Icon_Research_arrow BG_Alliance BG_Rebels
    Icon_Wifi_green Icon_exp Icon_whitegem BG_UGCListItem Icon_Mvp Icon_ACE BG_Gradient
    RoundWin RoundLose RoundDraw GameWin GameLose
    Bar_TopLeft Bar_TopRight BG_Exp BG_ExpFore Icon_VIP_0 Icon_Bluegem BTN_Recharge Btn_Singal_Bg
    Icon_1 Icon_2 Icon_3 Icon_4 BTN_PVEDrop""".split()
RAID = PROJECT / 'Assets/Resources/Combat760/UI/Raid'
RAID_WINDOWS = 'PVEShop PVEMechItem PVEGoodsItem NewPvEReward DragonPVEDlg PVEPlayerListItem'.split()
RAID_EXTRA = """GoldCardTop GoldCardBottom RedCardTop RedCardBottom ALight SLight SSLight gradeB gradeA gradeS gradeSS
    BG_SkillShade Icon_RebirthCoin BTN_Reborn BTN_ClanList2 BG_dimmer""".split()
RAID_PICTURES = """pvenotice/btn_pveshopbg pvenotice/btn_pveshopfg pvenotice/btn_consumeitem pvenotice/lotterybg
    pvenotice/historybest pvenotice/weekbest icon/item/icon_pve_bondage icon/skills/pve_burst""".split()
# The banner of the result, the letters of the grades with their light, and the glow of a card that opens.
RAID_LIGHTS = """RewardBackground T_PVEB001_cx T_PVEA001_cx T_PVES001_cx T_PVESS001_cx glow_00142 FireFlash flash009 flash002
    T_Arrow004_cx T_G18008_cx""".split()
# Same key in several atlases: the battle and mech windows use the general one.
ORDER = ['AtlasUI', 'GameAtlas', 'MainUIAtlas', 'MainUIAtlas2', 'BattleAtlas', 'ExtraAtlas']


def names(path):
    return {row['name'] for row in json.loads(path.read_bytes())['sprites']}


def pack(lib, sources, windows, extra, known, folder, name, alias={}):
    atlases = lib.read('preload/atlas')
    pictures, tables = {}, {}
    for obj in atlases.objects:
        if obj.type.name == 'Texture2D':
            pictures[obj.peek_name()] = obj
        elif obj.type.name == 'MonoBehaviour':
            tree = obj.read_typetree()
            if 'sprites' in tree:
                tables[obj.path_id] = (obj.read().m_GameObject.read().m_Name, {row['name']: row for row in tree['sprites']})
    by_name = {name: rows for name, rows in tables.values()}

    wanted, seen = {}, set()

    def walk(transform):
        for ref in transform.m_GameObject.read().m_Component:
            part = ref.component
            if part.type.name != 'MonoBehaviour':
                continue
            try:
                tree = part.read_typetree()
            except Exception:
                continue
            if 'mSpriteName' not in tree:
                continue
            table = tables.get(tree['mAtlas']['m_PathID'])
            key = tree['mSpriteName']
            if table and key in table[1] and key not in known:
                wanted.setdefault(key, table[0])
        for child in transform.m_Children:
            walk(child.read())

    for obj in (o for scene in sources for o in scene.objects):
        if obj.type.name == 'GameObject' and obj.peek_name() in windows and obj.peek_name() not in seen:
            seen.add(obj.peek_name())
            walk(obj.read().m_Component[0].component.read())
    print('Absent windows:', sorted(set(windows)-seen))
    for key in extra:
        for sheet in ORDER:
            if key in by_name[sheet] and key not in known:
                wanted.setdefault(key, sheet)

    wanted.update({key: source[0] for key, source in alias.items()})
    cache, cells = {}, []
    for key, atlas in sorted(wanted.items()):
        if atlas not in pictures:
            others = [n for n, rows in by_name.items() if key in rows and n in pictures]
            if not others:
                print('No picture for', atlas, key)
                continue
            atlas = others[0]
        sheet = cache.setdefault(atlas, pictures[atlas].read().image.convert('RGBA'))
        row = by_name[atlas][alias[key][1] if key in alias else key]
        outer, inner = row['outer'], row['inner']
        x, y, w, h = [int(round(outer[k])) for k in ('x', 'y', 'width', 'height')]
        left, top = inner['x']-x, inner['y']-y
        border = [left, h-top-inner['height'], w-left-inner['width'], top]
        cell = sheet.crop((x, y, x+w, y+h))
        # NGUI keeps trimmed margins as shares of the sprite size.
        pads = [round(row.get('padding'+side, 0)*(w if side in ('Left', 'Right') else h)) for side in ('Left', 'Top', 'Right', 'Bottom')]
        if any(pads):
            padded = Image.new('RGBA', (w+pads[0]+pads[2], h+pads[1]+pads[3]))
            padded.paste(cell, (pads[0], pads[1]))
            cell = padded
            border = [border[0]+pads[0], border[1]+pads[3], border[2]+pads[2], border[3]+pads[1]]
        # An empty inner rectangle in the middle still cuts the sprite into four corners.
        plain = min(border) < 0 or border == [0, 0, 0, 0]
        cells.append((key, cell, [0, 0, 0, 0] if plain else border))

    # Shelves, tallest first. Two spare pixels keep neighbours from bleeding in.
    cells.sort(key=lambda c: -c[1].height)
    width, x, y, shelf, rows = 1024, 2, 2, 0, []
    for key, cell, border in cells:
        if x+cell.width+2 > width:
            x, y, shelf = 2, y+shelf+4, 0
        rows.append((key, cell, border, x, y))
        x += cell.width+4
        shelf = max(shelf, cell.height)
    height = -(-(y+shelf+2)//4)*4
    canvas = np.zeros((height, width, 4), np.uint8)
    out = []
    for key, cell, border, x, y in rows:
        a = np.asarray(cell)
        h, w = a.shape[:2]
        for grow in (2, 1):
            canvas[y-grow:y+h+grow, x-grow:x+w+grow] = np.pad(a, ((grow, grow), (grow, grow), (0, 0)), 'edge')
        out.append(dict(name=key, atlas=name, x=x, y=height-y-h, w=w, h=h, border=[float(b) for b in border]))
    folder.mkdir(parents=True, exist_ok=True)
    Image.fromarray(canvas).save(folder/(name+'.png'))
    (folder/(name+'.json')).write_text(json.dumps(dict(sprites=sorted(out, key=lambda r: r['name'])), separators=(',', ':')), encoding='utf-8')
    print(len(out), 'sprites in a', width, 'x', height, 'sheet')


def main(source):
    lib = Library(source)
    scene = lib.read('scene/mainui')
    known = names(OUT/'Hangar.json') | names(PROJECT/'Assets/Resources/Combat760/UI/Presentation/Theme.json')
    pack(lib, [scene], WINDOWS, EXTRA, known, OUT, 'Lobby')
    # The lobby picture behind the store.
    backdrop = next(o for o in scene.objects if o.type.name == 'Texture2D' and o.peek_name() == 'BG_MainWindow1')
    backdrop.read().image.convert('RGB').save(PROJECT/'Assets/Resources/Combat760/Scene/BG_MainWindow1.png')
    pack(lib, [lib.read('preload/fightpreload'), scene], RAID_WINDOWS, RAID_EXTRA, known | names(OUT/'Lobby.json'), RAID, 'Raid',
         # The menus use another sprite of this name.
         dict(PriceBand=('GameAtlas', 'BG_Gradient')))
    cards = json.loads((PROJECT/'Assets/Resources/Archive49/Rules.json').read_bytes())['cards']
    # Roles come as large busts.
    wanted = RAID_PICTURES+sorted({f"role/big_{c['art'].lower()}_bust" if c['role'] else 'icon/item/'+c['art'].lower() for c in cards})
    for key in wanted:
        if not lib.available('ui/images/'+key):
            print('No picture', key)
            continue
        image = next(o.read().image for o in lib.read('ui/images/'+key).objects if o.type.name == 'Texture2D')
        image = image.convert('RGBA')
        image.thumbnail((512, 512) if key.startswith('role/') else image.size, Image.LANCZOS)
        image.save(RAID/(key.rsplit('/', 1)[1]+'.png'))
    lights = {o.peek_name(): o for o in scene.objects if o.type.name == 'Texture2D' and o.peek_name() in RAID_LIGHTS}
    for key in RAID_LIGHTS:
        image = lights[key].read().image.convert('RGBA')
        if key != 'RewardBackground' and 'PVE' not in key:
            # The shape of some lights is only in their alpha. They are added to the picture, so black means nothing.
            a = np.asarray(image).astype(float)
            a[..., :3] *= a[..., 3:]/255
            a[..., 3] = 255
            image = Image.fromarray(a.round().astype(np.uint8))
        image.save(RAID/(key.lower()+'.png'))
    print(len(wanted)+len(lights), 'pictures')


if __name__ == '__main__':
    main(Path(sys.argv[1]))
