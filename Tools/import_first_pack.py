"""The four warnings over the gauges when a part of the mech breaks. They belong to the first download of the client.

Usage: import_first_pack.py <FirstPack-1 folder>
"""
import sys
from pathlib import Path

import UnityPy

from import_live_combat import PROJECT

WANTED = {'icon_cabinbroken': 'cockpit', 'icon_legbroken': 'legs', 'icon_skillbroken': 'skill', 'icon_weaponbroken': 'weapon'}


def main(root):
    found = {p.name: p for p in root.rglob('*') if p.is_file()}
    for source, target in WANTED.items():
        env = UnityPy.load(found[source].read_bytes())
        image = next(o.read().image for o in env.objects if o.type.name == 'Texture2D').convert('RGBA')
        image.save(PROJECT/'Assets/Resources/Combat760/UI/Broken'/(target+'.png'))
        print(source, '->', target, *image.size)


if __name__ == '__main__':
    main(Path(sys.argv[1]))
