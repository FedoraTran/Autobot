"""Pictures of the mission interface: the warning before the dragon (dynamic/p_warning), the plates of
a won and a lost mission (dynamic/p_win, dynamic/p_lose), the five kill words, the sign of a wiped team, the badge for the boss
with its plate (KillTypeGroup 1), the light of the revive button (P_ResurrectionButton) and of the row of a downed pilot
(P_ResurrectionPlayer), and the title of the shop, which the client fetches while it runs.

Usage: import_raid_hud.py <device folder>
"""
import io
import sys
import zipfile
from pathlib import Path

import numpy as np
import UnityPy
from PIL import Image

from import_live_combat import Library, PACK, PROJECT

WANTED = {'dynamic/p_warning': {'T_Warning001_cx': 'WarningStripe', 'T_Warning002_cx': 'WarningText'},
          'dynamic/p_win': {'T_Win005_cx': 'Victory'}, 'dynamic/p_lose': {'T_Win008_cx': 'Defeat'}}
# The fire and the sparks around the screen of a raging pilot.
WANTED['dynamic/p_attackscreen'] = {'GFX_T_Cone001': 'RageMask', 'T_AttackScreen001_cx': 'RageFire', 'T_Light001_cx': 'RageSpark'}
WANTED['ui/images/pvenotice/icon_pvescore'] = {'Icon_PVEScore': 'Score'}
WANTED['ui/images/killtypes/icon_ot'] = {'Icon_OT': 'TeamKill'}
WANTED['ui/images/killtypes/icon_killboss'] = {'Icon_KillBoss': 'KillBoss'}
WANTED['ui/images/killtypes/bg_0_0'] = {'BG_0_0': 'KillPlate'}
WANTED.update({f'ui/images/pvenotice/icon_pvekills{n}': {f'Icon_PVEKills{n}': f'Kills{n}'} for n in range(1, 6)})


def main(root):
    with zipfile.ZipFile(root/PACK) as pack:
        for bundle, names in WANTED.items():
            env = UnityPy.load(io.BytesIO(pack.read('assets/bundles/'+bundle)))
            found = {o.peek_name(): o.read() for o in env.objects if o.type.name == 'Texture2D'}
            for source, target in names.items():
                image = found[source].image.convert('RGBA')
                if found[source].m_ColorSpace == 0:
                    # The client takes these values for light as they are. The project decodes every picture, so encode it first.
                    a = np.asarray(image).astype(float)/255
                    a[..., :3] = np.where(a[..., :3] <= .0031308, a[..., :3]*12.92, 1.055*a[..., :3]**(1/2.4)-.055)
                    image = Image.fromarray((a*255).round().astype(np.uint8))
                if target in ('Victory', 'Defeat'):
                    image = image.crop(image.getbbox())  # The plate fills a small part of its picture.
                image.save(PROJECT/'Assets/Resources/Raid'/(target+'.png'))
                print(bundle, source, '->', target, *image.size)
    title = UnityPy.load(str(root.parent/'FirstPack-1/bundles/ui/images/pvenotice/icon_pveshoptitle'))
    next(o.read().image for o in title.objects if o.type.name == 'Texture2D').save(PROJECT/'Assets/Resources/Raid/ShopTitle.png')
    lib = Library(root)
    scenes = [lib.read('preload/fightpreload'), lib.read('scene/gameui')]
    for source, target in {'T_G18008_cx': 'ButtonFrame', 'flash002': 'ButtonGlow', 'T_G18003_cx': 'RowFrame'}.items():
        image = next(o.read().image for env in scenes for o in env.objects if o.type.name == 'Texture2D' and o.peek_name() == source)
        # The interface adds these to the picture, so the transparent part has to be black.
        picture = Image.new('RGBA', image.size, (0, 0, 0, 255))
        picture.alpha_composite(image.convert('RGBA'))
        picture.save(PROJECT/'Assets/Resources/Raid'/(target+'.png'))


if __name__ == '__main__':
    main(Path(sys.argv[1]))
