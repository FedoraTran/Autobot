"""Skin of the Fierce Dragon. The mission uses AI_Z_ZBFly, whose bundle is not installed. The installed AI_Z_ZBFly04
shares the body and has blue wings. Recordings of the mission show them dark pink, so the blue parts change colour.

Usage: tint_flier.py <device folder>
"""
import io
import sys
import zipfile
from pathlib import Path

import numpy as np
import UnityPy
from PIL import Image

from import_live_combat import PACK, PROJECT


def main(root):
    with zipfile.ZipFile(root/PACK) as pack:
        env = UnityPy.load(io.BytesIO(pack.read('assets/bundles/model/tpsrole/ai_z_zbfly04')))
    skin = next(o.read() for o in env.objects if o.type.name == 'Texture2D' and o.peek_name() == 'AI_Z_ZBFly04_D')
    image = np.asarray(skin.image.convert('RGB'), float)/255
    r, g, b = np.moveaxis(image, -1, 0)
    blue = np.clip((b-r)*6, 0, 1)[..., None]
    pink = np.stack([b*.7, g*.27, b*.4], -1)
    out = image*(1-blue)+pink*blue
    Image.fromarray(np.round(out*255).astype('u1')).save(PROJECT/'Assets/Resources/Models/Flier0.png')


if __name__ == '__main__':
    main(Path(sys.argv[1]))
