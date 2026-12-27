"""The paintings of the eight mechs: the cards of the selection window, the square pictures and the corners I to III.

The client keeps every mech as a whole figure (ui/images/role/<name>_bust). Its cards (MechSelectIcon/S_...) and its square
pictures (MechGeneration/<name>_<generation>) show the same paintings, but neither was stored on the device. Their cuts were
measured in recordings (youtube sq0PG6OGges, NuXK9J-8ROA and gpXDsHxml4o), where the painting follows the frame with a
correlation of .93 to .98. The numbers marked "guess" have no recording and follow the others. Behind the square pictures lies
snow under a grey sky, and green for the second generation. Both are painted after the same frames.

Usage: import_mech_art.py <device folder>
"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image

from import_live_combat import Library, OUTPUT

# Units of the interface for one dot of the painting, the upper edge of the painting below the upper edge of the card, and the
# column of the painting in the middle of the card.
CARD = (212, 452)
CARDS = dict(l_1=(.7145, 10.1, 266), l_2=(.7009, 17.4, 268), m_1=(.690, 21.9, 265), m_2=(.6593, 33.1, 261), o_1=(.7095, 12.6, 270),
             h_1=(.716, 16.7, 271), h_2=(.690, 24.2, 296), h_3=(.680, 30.4, 264))  # guess: h_2, h_3
# Middle and side of the square in dots of the painting.
FACES = dict(l_1=(297, 148, 244), l_2=(292.5, 111.5, 192), m_1=(310.5, 127, 223.5), o_1=(294.5, 149, 250.5),
             m_2=(282, 122, 226), h_1=(305, 148, 238), h_2=(326, 146, 246), h_3=(288, 132, 236))  # guess: m_2, h_1, h_2, h_3
# Share of the height and colour behind each generation, read from the free parts of Hunter-E, Hawk and Hellfire, and of Siren KE-II.
SKY = {1: [(0, 126, 140, 154), (.12, 140, 155, 170), (.2, 160, 174, 187), (.27, 226, 226, 233), (.35, 250, 244, 251), (.6, 244, 240, 245),
           (.74, 214, 216, 221), (.8, 150, 164, 174), (.87, 124, 139, 149), (.93, 160, 174, 186), (1, 186, 198, 209)],
       2: [(0, 185, 190, 128), (.12, 187, 192, 125), (.2, 212, 210, 146), (.27, 219, 213, 155), (.35, 222, 214, 159), (.6, 234, 219, 172),
           (.74, 212, 213, 150), (.8, 165, 196, 122), (.87, 124, 180, 92), (.93, 130, 184, 100), (1, 158, 194, 132)]}
SIDE = 256


def backdrop(generation):
    y, x = np.mgrid[0:SIDE, 0:SIDE]/(SIDE-1)
    # The ridge falls to the right.
    line = np.clip(y-.09*(x-.35)*np.exp(-((y-.25)/.12)**2), 0, 1)
    stops = np.array(SKY[generation], float)
    colour = np.stack([np.interp(line, stops[:, 0], stops[:, c]) for c in (1, 2, 3)], -1)
    rng = np.random.default_rng(49)
    for cells, depth in ((5, 7), (12, 4)):
        cloud = Image.fromarray(rng.random((cells, cells)).astype(np.float32)).resize((SIDE, SIDE), Image.BICUBIC)
        colour += ((np.asarray(cloud)-.5)*2*depth)[..., None]
    return Image.fromarray(np.clip(colour, 0, 255).astype(np.uint8)).convert('RGBA')


def main(root):
    lib = Library(root)
    folder = OUTPUT/'UI/Mech'
    folder.mkdir(parents=True, exist_ok=True)

    def picture(key):
        return next(o.read().image for o in lib.read('ui/images/'+key).objects if o.type.name == 'Texture2D').convert('RGBA')

    for number in (1, 2, 3):
        picture(f'icon/mechgeneration/icon_generation_{number}').save(folder/f'generation_{number}.png')
    skies = {generation: backdrop(generation) for generation in SKY}
    for name in sorted(CARDS):
        figure = picture(f'role/{name}_bust')
        scale, top, middle = CARDS[name]
        width, height = round(CARD[0]/scale), round(CARD[1]/scale)
        card = Image.new('RGBA', (width, height))
        card.paste(figure, (round(width/2-middle), round(top/scale)))
        card.save(folder/f'card_{name}.png')
        x, y, side = FACES[name]
        box = (x-side/2, y-side/2, x+side/2, y+side/2)
        # Cut with premultiplied shares, or the edges of the figure pick up the black around it.
        cut = figure.convert('RGBa').transform((SIDE, SIDE), Image.EXTENT, box, Image.BICUBIC).convert('RGBA')
        for generation, sky in skies.items():
            face = sky.copy()
            face.alpha_composite(cut)
            face.convert('RGB').save(folder/f'face_{name}_{generation}.png')
    print(len(CARDS), 'mechs')


if __name__ == '__main__':
    main(Path(sys.argv[1]))
