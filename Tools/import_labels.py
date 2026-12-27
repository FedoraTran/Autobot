"""Letters of the menu labels: second colour, outline and shade, and the look of a chosen tab.

A label of the client (UILabel) has a colour for the foot of its letters, one for their head if mFootColor is not empty, and
an outline or a shade. UIImageButtonAttachment holds the same three for a pressed tab. The menus of the PC version write
the same words in the same colours, so the words and the colour are the key.

Usage: import_labels.py <device folder>
"""
import json
import sys
from collections import Counter, defaultdict
from pathlib import Path

from import_live_combat import Library, OUTPUT


# Windows outside the mech pages that the PC version shows as well.
OTHERS = {'NewPvEReward', 'DragonPVEDlg', 'PVEPlayerListItem', 'LevelUp', 'NewStoreWindow', 'StoreToolbarItem', 'StoreSubrootItem',
          'StoreItemListItem', 'HeaderBar', 'Options', 'DeathWindow', 'PVEShop', 'PVEMechItem', 'PVEGoodsItem'}


def colour(value):
    return [round(value[k], 3) for k in 'rgba']


def main(root):
    lib = Library(root)
    found = defaultdict(Counter)

    def note(words, tone, head, style, edge, gap, weight):
        words = ' '.join(words.lower().split())
        if words:
            row = (tuple(tone[:3]), tuple(head) if head[3] >= .1 else (), style, tuple(edge) if style else (), tuple(gap) if style else ())
            found[words, tuple(round(v, 2) for v in tone[:3])][row] += weight

    def walk(scene, transform, weight):
        thing = transform.m_GameObject.read()
        weight = max(weight, 1000 if 'Mech' in thing.m_Name else 1 if thing.m_Name in OTHERS else 0)
        for ref in thing.m_Component if weight else ():
            part = ref.component
            if part.type.name != 'MonoBehaviour':
                continue
            try:
                kind, tree = part.read().m_Script.read().m_ClassName, part.read_typetree()
            except Exception:
                continue
            if kind == 'UILabel':
                gap = tree.get('mEffectDistance', dict(x=1, y=1))
                note(tree['mText'], colour(tree['mColor']), colour(tree['mFootColor']), tree['mEffectStyle'],
                     colour(tree['mEffectColor']), (gap['x'], gap['y']), weight)
            elif kind == 'UIImageButtonAttachment':
                for row in tree['labels']:
                    if not row['label']['m_PathID']:
                        continue
                    label = next(o for o in scene.objects if o.path_id == row['label']['m_PathID']).read_typetree()
                    gap = label.get('mEffectDistance', dict(x=1, y=1))
                    for state in ('normal', 'select'):
                        note(label['mText'], colour(row[state+'_color']), colour(row[state+'_foot_color']), label['mEffectStyle'],
                             colour(row[state+'_effect_color']), (gap['x'], gap['y']), weight)
        for child in transform.m_Children:
            walk(scene, child.read(), weight)

    for scene in map(lib.read, ('scene/mainui', 'scene/gameui', 'preload/fightpreload')):
        for obj in scene.objects:
            if obj.type.name == 'Transform':
                t = obj.read()
                if not t.m_Father.m_PathID:
                    walk(scene, t, 0)
    rows = []
    for (words, _), looks in sorted(found.items()):
        tone, head, style, edge, gap = looks.most_common(1)[0][0]
        if head[:3] == tone:
            head = ()
        if head or style:
            rows.append(dict(words=words, tone=tone, head=head, style=style, edge=edge, gap=gap))
    (OUTPUT/'UI/Labels.json').write_text(json.dumps(dict(list=rows), separators=(',', ':'), ensure_ascii=False), encoding='utf8')
    print(len(rows), 'labels with a second colour, an outline or a shade')


if __name__ == '__main__':
    main(Path(sys.argv[1]))
