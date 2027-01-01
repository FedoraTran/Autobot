"""Rebuild the seventeen medals of the mech battle (table Medal, 25 to 41).

The client fetches ui/images/icon/medal/icon_medal_<id> while it runs, and no installed package holds them. Four of them can be
seen on recorded result pages: the light and the medium one in bronze, Eye for An Eye and Invulnerable. Their outlines, their
tones and the places of the pictures were measured there, and they are drawn here from the paintings of the mechs and the signs
of the client. The other thirteen follow the same pattern and are a guess.

Usage: make_medals.py <device folder>
"""
import json
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageChops, ImageDraw, ImageFilter, ImageFont

from import_live_combat import Library, PROJECT

# All places are given in quarters of a unit, the widget is 190 by 166 units. The drawing is twice as fine again.
Q = 2
WIDE, HIGH = 760, 664
SIZE = (WIDE*Q, HIGH*Q)
OUT = PROJECT/'Assets/Resources/Combat760/UI/Rank'
# Brightness and colour of the metals, measured on the recorded medals. Gold follows the badges beside them.
TONES = {
    'bronze': [(0, (8, 5, 3)), (.06, (22, 15, 8)), (.13, (44, 30, 21)), (.2, (64, 47, 34)), (.28, (90, 66, 48)), (.36, (116, 86, 63)),
               (.44, (138, 106, 80)), (.52, (160, 127, 99)), (.6, (181, 150, 123)), (.68, (195, 169, 146)), (.77, (212, 193, 176)),
               (.84, (225, 211, 199)), (.9, (239, 229, 223)), (1, (254, 250, 246))],
    'copper': [(0, (12, 2, 0)), (.06, (33, 11, 0)), (.13, (59, 25, 4)), (.2, (81, 45, 22)), (.28, (102, 63, 39)), (.36, (123, 83, 59)),
               (.44, (145, 105, 80)), (.51, (162, 121, 97)), (.6, (184, 145, 120)), (.68, (205, 166, 141)), (.77, (227, 189, 164)),
               (.84, (240, 208, 186)), (.91, (253, 227, 208)), (1, (255, 250, 243))],
    'silver': [(0, (6, 6, 6)), (.15, (38, 39, 39)), (.28, (70, 70, 71)), (.44, (112, 112, 112)), (.61, (156, 156, 157)), (.76, (195, 196, 196)),
               (.84, (214, 214, 215)), (1, (252, 252, 252))],
    'steel': [(0, (4, 5, 9)), (.12, (24, 28, 39)), (.17, (39, 45, 57)), (.29, (67, 77, 93)), (.35, (82, 91, 107)), (.44, (105, 112, 126)),
              (.52, (124, 132, 144)), (.6, (145, 153, 166)), (.7, (171, 180, 194)), (.84, (207, 215, 229)), (.92, (226, 236, 250)), (1, (246, 251, 255))],
    'gold': [(0, (10, 6, 1)), (.07, (28, 19, 5)), (.16, (64, 45, 12)), (.25, (98, 70, 19)), (.34, (132, 97, 28)), (.43, (164, 124, 38)),
             (.52, (194, 151, 54)), (.61, (216, 178, 80)), (.7, (232, 203, 116)), (.79, (243, 224, 160)), (.88, (250, 239, 202)), (1, (255, 252, 240))]}
Y, X = np.mgrid[0:SIZE[1], 0:SIZE[0]]/Q


def mask(shape, soft=0):
    m = Image.new('L', SIZE, 0)
    ImageDraw.Draw(m).polygon([(x*Q, y*Q) for x, y in shape], fill=255)
    return m.filter(ImageFilter.GaussianBlur(soft*Q)) if soft else m


def both(*masks):
    out = masks[0]
    for m in masks[1:]:
        out = ImageChops.multiply(out, m)
    return out


def tone(grey, name):
    """Grey values from 0 to 1 as one metal."""
    at = [k for k, _ in TONES[name]]
    return np.stack([np.interp(grey, at, [c[i] for _, c in TONES[name]]) for i in range(3)], -1)


def paint(canvas, grey, shape, name):
    grey = np.broadcast_to(np.clip(grey, 0, 1), SIZE[::-1])
    canvas.paste(Image.fromarray(tone(grey, name).round().astype(np.uint8)), (0, 0), shape)


def shade(canvas, m, soft, strength, down=0):
    dark = Image.new('RGBA', SIZE, (0, 0, 0, 0))
    m = m.filter(ImageFilter.GaussianBlur(soft*Q)) if soft else m
    dark.putalpha(ImageChops.offset(m, 0, down*Q).point(lambda v: v*strength))
    canvas.alpha_composite(dark)


def ramp(a, b):
    """An even run of values from one point to another, each given as x, y and value."""
    dx, dy = b[0]-a[0], b[1]-a[1]
    t = np.clip(((X-a[0])*dx+(Y-a[1])*dy)/(dx*dx+dy*dy), 0, 1)
    return a[2]+(b[2]-a[2])*t


def fall(*steps):
    """Values by height."""
    return np.interp(Y, [y for y, _ in steps], [v for _, v in steps])


def line(canvas, points, wide, value, name, alpha=1.0):
    m = Image.new('L', SIZE, 0)
    ImageDraw.Draw(m).line([(x*Q, y*Q) for x, y in points], fill=round(255*alpha), width=round(wide*Q), joint='curve')
    paint(canvas, value, m, name)


def facets(canvas, outer, inner, values, name):
    """The rim, one flat face per edge. A pair of values runs from the first corner to the second."""
    whole = mask(outer)
    shade(canvas, whole, 9, .75, 7)
    n = len(outer)
    for i, value in enumerate(values):
        a, b = outer[i], outer[(i+1) % n]
        face = mask([a, b, inner[(i+1) % n], inner[i]])
        paint(canvas, ramp((*a, value[0]), (*b, value[1])) if isinstance(value, tuple) else value, face, name)
    return whole, mask(inner)


def mirrored(shape, axis):
    return [(2*axis-x, y) for x, y in shape]


# The bars at both sides: outline, darker face within, for the class medals and for the deeds.
CLASS_BARS = [([(10, 203), (150, 241), (150, 286), (30, 258)], [(41, 231), (150, 256), (150, 281), (49, 250)]),
              ([(25, 270), (150, 308), (150, 349), (47, 325)], [(56, 298), (150, 321), (150, 344), (64, 316)]),
              ([(45, 335), (150, 367), (150, 407), (66, 386)], [(75, 361), (150, 381), (150, 402), (82, 379)])]
DEED_BARS = [([(38, 213), (170, 253), (170, 291), (58, 262)], [(53, 240), (170, 271), (170, 291), (58, 262)]),
             ([(56, 272), (170, 303), (170, 344), (80, 318)], [(72, 297), (170, 323), (170, 344), (80, 318)])]


def bars(canvas, sets, axis, name, light, dark):
    for outline, face in sets:
        for turn in (False, True):
            a, b = (mirrored(outline, axis), mirrored(face, axis)) if turn else (outline, face)
            shade(canvas, mask(a), 4, .55, 3)
            paint(canvas, light, mask(a), name)
            edge = a[0][0]
            paint(canvas, ramp((edge, 0, dark[1]), (axis+(130 if turn else -130), 0, dark[0])), mask(b), name)


# The light and the medium plate as recorded. Nobody showed the heavy one, it is a wider octagon.
PLATES = {
    1: dict(outer=[(381, 4), (649, 143), (649, 190), (622, 228), (613, 352), (649, 388), (649, 455), (552, 510), (552, 555), (392, 642),
                   (223, 555), (223, 512), (117, 455), (117, 400), (142, 352), (142, 228), (106, 192), (106, 143)],
            inner=[(381, 38), (617, 161), (617, 184), (592, 222), (584, 354), (620, 397), (620, 439), (524, 495), (524, 539), (389, 612),
                   (265, 540), (265, 505), (143, 438), (146, 402), (172, 354), (172, 222), (138, 184), (138, 161)],
            rim=[(.8, .7), .68, .6, .5, .42, (.36, .27), (.27, .2), .2, (.17, .11), (.12, .17), .2, (.24, .28), .3, .4, .5, .58, .62, (.8, .84)],
            hair=[[(143, 438), (265, 505)], [(265, 540), (389, 612), (468, 567)], [(600, 451), (620, 439)]], groove=[(545, 124), (617, 161)],
            field=[(38, .56), (170, .5), (300, .4), (430, .24), (560, .13), (612, .11)]),
    2: dict(outer=[(205, 36), (522, 36), (648, 152), (648, 226), (622, 256), (622, 505), (440, 612), (312, 612), (127, 505), (127, 256),
                   (90, 226), (90, 152)],
            inner=[(228, 66), (514, 66), (620, 163), (620, 220), (594, 250), (594, 487), (437, 577), (318, 577), (152, 485), (152, 250),
                   (118, 220), (118, 165)],
            rim=[(.83, .8), (.72, .58), (.62, .56), .5, (.5, .2), (.22, .3), (.32, .34), (.38, .3), (.24, .46), .46, (.48, .56), (.72, .82)],
            hair=[[(150, 484), (318, 577), (437, 577), (592, 488)]], groove=[(514, 66), (616, 160)],
            field=[(66, .6), (170, .56), (300, .42), (430, .2), (577, .16)]),
    3: dict(outer=[(168, 28), (590, 28), (676, 126), (676, 388), (590, 472), (590, 520), (446, 622), (312, 622), (168, 520), (168, 472),
                   (82, 388), (82, 126)],
            inner=[(186, 60), (572, 60), (646, 140), (646, 372), (562, 456), (562, 504), (436, 590), (322, 590), (196, 504), (196, 456),
                   (112, 372), (112, 140)],
            rim=[(.83, .8), (.72, .58), (.62, .4), (.36, .26), .22, (.22, .28), (.3, .33), (.36, .28), .24, (.26, .36), (.42, .56), (.72, .82)],
            hair=[[(112, 372), (196, 456), (196, 504), (322, 590), (436, 590), (562, 504)]], groove=[(572, 60), (644, 137)],
            field=[(60, .6), (170, .54), (300, .42), (430, .22), (590, .13)])}
# The painting of the mech: scale and place, fitted to the recordings, what the painter has kept of it, and the sign of the class.
LIGHT_CUT = [(108, 356), (125, 325), (140, 290), (146, 240), (185, 200), (240, 183), (262, 168), (288, 120), (310, 70), (330, 62), (420, 66),
             (424, 82), (470, 82), (530, 94), (577, 104), (588, 140), (572, 196), (546, 206), (542, 214), (568, 250), (600, 290), (614, 335),
             (612, 366), (600, 386), (614, 402), (612, 428), (578, 462), (556, 502), (522, 546), (492, 572), (450, 562), (430, 522), (345, 517),
             (285, 474), (250, 432), (236, 414), (205, 434), (150, 432), (125, 434), (110, 425), (125, 400), (110, 380)]
MEDIUM_CUT = [(116, 262), (135, 230), (160, 206), (225, 162), (243, 157), (251, 184), (275, 158), (300, 143), (325, 120), (390, 116), (420, 104),
              (470, 110), (498, 129), (502, 145), (530, 163), (552, 195), (552, 178), (575, 171), (597, 190), (604, 235), (602, 300), (604, 330),
              (597, 370), (598, 487), (437, 577), (318, 577), (152, 485), (140, 420), (148, 370), (138, 320), (116, 285)]
CLASSES = {1: ('l_1', 2.8209, -393.56, -57.06, LIGHT_CUT, 'Icon_Light', (388, 526), 112),
           2: ('m_1', 2.5775, -351.13, -12.46, MEDIUM_CUT, 'Icon_Middle', (376, 505), 94),
           3: ('h_1', 2.48, -336.0, -42.0, None, 'Icon_Heavy', (378, 520), 92)}


def picture(name, cut=None, solid=False):
    image = Image.open(next((PROJECT/'Assets/Resources').rglob(name+'.png'))).convert('RGBA')
    image = image.crop(cut) if cut else image
    if solid:
        image.putalpha(image.getchannel('A').point(lambda v: 255 if v > 240 else 0).filter(ImageFilter.MedianFilter(3)))
    return image.crop(image.getchannel('A').point(lambda v: 255 if v > 60 else 0).getbbox())


def lay(image, scale, x, y, turn=0):
    """A picture on the canvas, its corner at x and y, turned about that corner."""
    c, s = np.cos(np.radians(turn)), np.sin(np.radians(turn))
    k = scale*Q
    x, y = x*Q, y*Q
    return image.transform(SIZE, Image.AFFINE, (c/k, s/k, -(c*x+s*y)/k, -s/k, c/k, -(-s*x+c*y)/k), Image.BICUBIC)


def grey_of(layer):
    a = np.asarray(layer).astype(float)/255
    return a[..., :3]@[.3, .55, .15]


def sign(name):
    """A small picture of the client from the atlas of the battle."""
    row = next(r for r in json.loads((PROJECT/'Assets/Resources/Combat760/UI/Panels.json').read_bytes())['sprites'] if r['name'] == name)
    sheet = Image.open(next((PROJECT/'Assets/Resources').rglob(row['atlas']+'.png'))).convert('RGBA')
    x, y, w, h = (round(row[k]*n) for k, n in (('u', sheet.width), ('v', sheet.height), ('w', sheet.width), ('h', sheet.height)))
    image = sheet.crop((x, sheet.height-y-h, x+w, sheet.height-y))
    return image.crop(image.getchannel('A').point(lambda v: 255 if v > 60 else 0).getbbox())


def plate(canvas, form, name):
    whole, hole = facets(canvas, form['outer'], form['inner'], form['rim'], name)
    paint(canvas, fall(*form['field'])+.1*(X-380)/240*np.clip((420-Y)/200, 0, 1), hole, name)
    # The upper left rim throws a shadow into the plate.
    cast = ImageChops.subtract(hole, ImageChops.offset(hole, 10*Q, 12*Q)).filter(ImageFilter.GaussianBlur(4*Q))
    shade(canvas, both(cast, hole), 0, .42)
    line(canvas, form['groove'], 3, .2, name)
    return whole, hole


def class_medal(lib, code, tier, name):
    canvas = Image.new('RGBA', SIZE, (0, 0, 0, 0))
    bars(canvas, CLASS_BARS, 376.5, name, .885, (.5, .7))
    form = PLATES[tier]
    whole, hole = plate(canvas, form, name)
    key, scale, x, y, cut, badge, place, high = CLASSES[tier]
    env = lib.read(f'ui/images/role/{key}_bust')
    art = lay(next(o.read().image for o in env.objects if o.type.name == 'Texture2D').convert('RGBA'), scale, x, y)
    # Dark metal stays dark at the foot and is lifted toward the head, bright metal shines everywhere.
    g = grey_of(art)
    foot = np.interp(g, [0, .05, .15, .25, .35, .45, .55, .65, .75, 1], [.06, .1, .2, .33, .49, .65, .76, .83, .87, .92])
    head = np.interp(g, [0, .05, .15, .25, .35, .45, .55, .65, .75, 1], [.26, .3, .42, .55, .65, .77, .85, .88, .9, .92])
    t = np.clip((300-Y)/200, 0, 1)
    g = foot+(head-foot)*t
    if tier == 1:
        low = np.clip((Y-430)/130, 0, 1)
        g = g*(1-.35*low)
    elif tier == 2:
        # The chest shines, the hip below the shoulder lies in the dark.
        g = np.clip(g*1.07, 0, .95)*(1-.42*np.clip((330-X)/110, 0, 1)*np.clip((Y-312)/50, 0, 1))
        low = np.clip((Y-440)/130, 0, 1)
        g = np.minimum(g*(1-.45*low), 1-.55*low)
    else:
        low = np.clip((Y-440)/130, 0, 1)
        g = np.minimum(g*(1-.45*low), 1-.55*low)
    shape = art.getchannel('A')
    if cut:
        shape = both(shape, mask(cut, 1.6))
    else:
        upper = Image.fromarray(np.where(Y < 330, np.asarray(whole), np.asarray(hole)).astype(np.uint8))
        shape = both(shape, upper)
    if tier != 1:
        # The lower half stays inside the rim.
        inside = np.where(Y < 420, 255, np.asarray(hole)).astype(np.uint8)
        shape = both(shape, Image.fromarray(inside))
    shade(canvas, both(shape, whole), 5, .4, 4)
    paint(canvas, g, shape, name)
    for part in form['hair']:
        line(canvas, part, 3.4, .74, name, .8)
    badge = sign(badge)
    wide = badge.width*high/badge.height
    flat = lay(badge, high/badge.height, place[0]-wide/2, place[1]-high/2).getchannel('A')
    glow = Image.new('RGBA', SIZE, tuple(int(v) for v in tone(np.array(.8), name))+(0,))
    glow.putalpha(flat.filter(ImageFilter.GaussianBlur(9*Q)).point(lambda v: min(255, int(v*.95))))
    canvas.alpha_composite(glow)
    paint(canvas, .965, flat, name)
    finish(canvas, code)


HEXAGON = dict(outer=[(378, 28), (640, 152), (640, 230), (600, 256), (600, 370), (627, 388), (627, 470), (378, 637), (130, 470), (130, 402),
                      (160, 372), (160, 256), (107, 230), (107, 152)],
               face=[(378, 60), (621, 174), (621, 240), (582, 264), (582, 364), (600, 380), (600, 462), (378, 607), (150, 462), (150, 400),
                     (172, 372), (172, 250), (120, 224), (120, 176)],
               inner=[(378, 72), (613, 184), (613, 243), (572, 268), (572, 362), (590, 380), (590, 455), (378, 592), (165, 455), (165, 404),
                      (184, 374), (184, 252), (132, 220), (132, 184)])


def hexagon(canvas, name, values, field, axis=378, streak=0):
    """The plate of the deeds: an outer rim and a small step down to the field, both lit from the upper left."""
    move = lambda shape: [(x+axis-378, y+(7 if axis != 378 else 0)*(1 if y < 300 else -1)) for x, y in shape]
    outer, face, inner = (move(HEXAGON[k]) for k in ('outer', 'face', 'inner'))
    rim, step = values
    facets(canvas, outer, face, rim, name)
    n = len(face)
    for i, value in enumerate(step):
        paint(canvas, value, mask([face[i], face[(i+1) % n], inner[(i+1) % n], inner[i]]), name)
    hole = mask(inner)
    value = fall(*field)
    if streak:
        along, across = (X-378)*np.cos(.256)-(Y-296)*np.sin(.256), (X-378)*np.sin(.256)+(Y-296)*np.cos(.256)
        value = value+streak*np.exp(-(along/105)**2-(across/13)**2)+.14*np.exp(-(along/190)**2-(across/34)**2)
    paint(canvas, value, hole, name)
    return hole


# Values of the outer rim and of the step, clockwise from the top. The first set is Eye for An Eye, the second Invulnerable.
COPPER = ([(.36, .33), (.14, .11), .12, .11, .16, (.2, .12), (.12, .17), (.24, .16), (.3, .24), .3, .29, .3, (.34, .3), (.7, .75)],
          [(.24), .16, .16, .14, .2, .2, .36, .5, .27, .3, .3, .3, .33, .36])
STEEL = ([(.33, .27), (.24, .2), .2, .18, .2, (.2, .24), (.3, .26), (.26, .3), (.24, .2), .22, .22, .26, (.34, .3), (.84, .88)],
         [.42, .3, .28, .26, .26, .26, .42, .42, .26, .26, .26, .28, .32, .55])


def ribbon(canvas, name, axis, left, right, front, tops=(408, 477, 508, 540), ends=(130, 627)):
    """The bent bar across the foot: a lit face above a dark one."""
    a, b = ends
    y0, y1, y2, y3 = tops
    h, f = y2-y1, y3-y2
    whole = [(a, y0), (axis, y1), (b, y0), (b, y0+h+f), (axis, y3), (a, y0+h+f)]
    shade(canvas, mask(whole), 6, .7, 6)
    paint(canvas, ramp((a, 0, left[0]), (axis, 0, left[1])), mask([(a, y0), (axis, y1), (axis, y2), (a, y0+h)]), name)
    paint(canvas, ramp((axis, 0, right[0]), (b, 0, right[1])), mask([(axis, y1), (b, y0), (b, y0+h), (axis, y2)]), name)
    paint(canvas, front, mask([(a, y0+h), (axis, y2), (axis, y3), (a, y0+h+f)]), name)
    paint(canvas, front, mask([(axis, y2), (b, y0+h), (b, y0+h+f), (axis, y3)]), name)


def cartridge(canvas, name, foot, tip):
    """A rifle cartridge between two points, lit from above."""
    d = np.array(tip, float)-foot
    long = np.linalg.norm(d)
    d /= long
    t = (X-foot[0])*d[0]+(Y-foot[1])*d[1]
    n = np.array([-d[1], d[0]])
    if n[1] < 0:
        n = -n
    u = (X-foot[0])*n[0]+(Y-foot[1])*n[1]
    places = [0, 3, 16, 17, 25, 26, 188, 214, 216, 250, 252, 270, 290, 310, 330, 345, long]
    widths = [30, 38, 38, 33, 33, 39, 40, 28, 26.5, 26.5, 25, 23.5, 20.5, 16, 10, 5, 0]
    half = np.interp(t, places, widths, 0, 0)
    inside = (t > 0) & (t < long) & (np.abs(u) < half)
    v = np.clip(u/np.maximum(half, 1), -1, 1)
    body = np.interp(v, [-1, -.8, -.45, -.1, .35, .7, .92, 1], [.7, .86, .96, .83, .66, .57, .53, .64])
    dark = np.interp(v, [-1, -.6, -.2, .3, .8, 1], [.62, .4, .12, .06, .2, .4])
    neck = np.interp(v, [-1, -.6, -.1, .3, 1], [.9, .97, .86, .78, .62])
    nose = np.interp(v, [-1, -.5, 0, .45, .8, 1], [.86, .97, .97, .84, .74, .7])
    value = np.where(t < 26, dark, np.where(t < 186, body, np.where(t < 252, neck, nose)))
    # A bright edge on the base, the folds of the shoulder and the two rings of the neck.
    value = np.where((t < 5) | (t > 12) & (t < 17), dark+.22, value)
    fold = np.sin((v+.1)*9.5)
    value = np.where((t > 186) & (t < 232), neck+.09*np.sign(fold)-.07*(t < 190), value)
    value = np.where((t >= 232) & (t < 262), neck-.1*(v > -.45)*(v < .25)+.02, value)
    m = Image.fromarray((inside*255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(.5*Q))
    shade(canvas, m, 7, .75, 8)
    paint(canvas, value, m, name)


def emblem(canvas, layer, name, value=1.0, low=2, high=97, power=.8):
    """A picture of the client in one metal with a dark rim."""
    g, m = grey_of(layer), layer.getchannel('A')
    inside = np.asarray(m) > 150
    foot, head = np.percentile(g[inside], [low, high])
    shade(canvas, m, 6, .8, 3)
    paint(canvas, (.05+.92*np.clip((g-foot)/(head-foot), 0, 1)**power)*value, m, name)


def centred(image, middle, wide, turn=0, flip=False):
    if flip:
        image = image.transpose(Image.FLIP_LEFT_RIGHT)
    k = wide/image.width
    c, s = np.cos(np.radians(turn)), np.sin(np.radians(turn))
    w, h = wide/2, image.height*k/2
    return lay(image, k, middle[0]-(c*w-s*h), middle[1]-(s*w+c*h), turn)


FACETS = [.92, .36, .28, .85, .33, .33, .92, .28, .4, .82]


def star(canvas, name, centre=(383, 358), size=113):
    """Five points, each folded along its middle."""
    ring = [(centre[0]+(size if k % 2 == 0 else size*.4)*np.sin(np.pi*k/5), centre[1]-(size if k % 2 == 0 else size*.4)*np.cos(np.pi*k/5))
            for k in range(10)]
    shade(canvas, mask(ring), 6, .8, 4)
    for k in range(10):
        tip = ring[k] if k % 2 == 0 else ring[(k+1) % 10]
        paint(canvas, ramp((*tip, FACETS[k]+.05), (*centre, FACETS[k]-.06)), mask([centre, ring[k], ring[(k+1) % 10]]), name)


def figures(canvas, text, name):
    """The share of the enemy in the figures of the battle, the percent sign half as high."""
    path = str(PROJECT/'Assets/Resources/Archive49/Hud/FatChar_EN.ttf')
    def sized(sample, high):
        font = ImageFont.truetype(path, 400)
        box = font.getbbox(sample, anchor='ls')
        return ImageFont.truetype(path, round(400*high*Q/(box[3]-box[1])))
    big, small = sized('0', 81 if len(text) < 2 else 68), sized('%', 43 if len(text) < 2 else 38)
    m = Image.new('L', SIZE, 0)
    draw = ImageDraw.Draw(m)
    gap = 5*Q
    wide = big.getlength(text)+gap+small.getlength('%')
    left = 409*Q-wide/2
    draw.text((left, 223*Q), text, 255, big, 'ls')
    draw.text((left+big.getlength(text)+gap, 221*Q), '%', 255, small, 'ls')
    shade(canvas, m, 4, .75, 4)
    paint(canvas, .22, ImageChops.offset(m, 0, 4*Q), name)
    paint(canvas, ramp((370, 140, .98), (420, 226, .72)), m, 'pale')


TONES['cream'] = [(0, (20, 12, 4)), (.45, (146, 113, 82)), (.52, (166, 138, 106)), (.76, (224, 192, 162)), (.85, (246, 214, 184)), (.93, (255, 229, 201)),
                  (1, (255, 244, 226))]
TONES['pale'] = [(0, (60, 48, 26)), (.6, (170, 146, 104)), (.72, (205, 187, 150)), (.85, (233, 221, 194)), (.98, (253, 247, 228)), (1, (255, 252, 240))]


def finish(canvas, code):
    canvas.resize((WIDE//2, HIGH//2), Image.LANCZOS).save(OUT/f'medal_{code}.png')


def eye_medal(code):
    """Eye for An Eye: two cartridges against each other."""
    canvas = Image.new('RGBA', SIZE, (0, 0, 0, 0))
    bars(canvas, DEED_BARS, 379.5, 'copper', .925, (.6, .47))
    hexagon(canvas, 'copper', COPPER, [(72, .46), (180, .4), (300, .37), (440, .26), (520, .19), (592, .16)], streak=.45)
    cartridge(canvas, 'copper', (207, 271), (553, 180))
    cartridge(canvas, 'copper', (547, 318), (201, 409))
    ribbon(canvas, 'cream', 378, (.93, .88), (.76, .84), .45)
    finish(canvas, code)


def share_medal(code, text):
    """Invulnerable as recorded, and Close Call after it: crossed cannons, a star and the share of the enemy."""
    canvas = Image.new('RGBA', SIZE, (0, 0, 0, 0))
    bars(canvas, DEED_BARS, 384, 'steel', .93, (.62, .5))
    hexagon(canvas, 'steel', STEEL, [(80, .59), (190, .47), (300, .36), (420, .22), (540, .17), (600, .14)], 385)
    gun = lay(picture('icon_wp_cannon_1').transpose(Image.FLIP_LEFT_RIGHT), 3.0218, 62.72, 37.7, 45.16)
    other = ImageChops.offset(gun.transpose(Image.FLIP_LEFT_RIGHT), round((2*378.5-WIDE)*Q), 0)
    for side in (other, gun):
        emblem(canvas, side, 'silver', .97)
    figures(canvas, text, 'pale')
    star(canvas, 'steel')
    ribbon(canvas, 'silver', 385, (.84, .82), (.66, .78), .17, (405, 474, 507, 535), (143, 632))
    finish(canvas, code)


def deed_medal(code, name, *parts):
    canvas = Image.new('RGBA', SIZE, (0, 0, 0, 0))
    bars(canvas, DEED_BARS, 379.5, name, .925, (.6, .47))
    copper = name == 'copper'
    hexagon(canvas, name, COPPER if copper else STEEL, [(72, .46), (180, .4), (300, .34), (440, .25), (592, .16)] if copper else
            [(80, .59), (190, .47), (300, .36), (420, .22), (600, .14)])
    for part in parts:
        part(canvas)
    if copper:
        ribbon(canvas, 'cream', 378, (.93, .88), (.76, .84), .45)
    else:
        ribbon(canvas, 'silver', 378, (.84, .82), (.66, .78), .17)
    finish(canvas, code)


def main(root):
    OUT.mkdir(parents=True, exist_ok=True)
    lib = Library(root)
    for tier in (1, 2, 3):
        for step, name in enumerate(('bronze', 'silver', 'gold')):
            class_medal(lib, 22+3*tier+step, tier, 'steel' if name == 'silver' else name)
    eye_medal(36)
    share_medal(41, '0')
    share_medal(40, '99')
    # A broken part does not stop the pilot: the warning signs of the cockpit without their words.
    deed_medal(34, 'copper', lambda c: emblem(c, centred(picture('legs', (0, 0, 150, 116)), (378, 262), 390), 'copper', 1.12, power=.62))
    deed_medal(35, 'copper', lambda c: emblem(c, centred(picture('weapon', (0, 0, 150, 113)), (378, 262), 390), 'copper', 1.12, power=.62))
    stars = lambda *places: lambda c: [star(c, 'steel', (x, y), 44) for x, y in places]
    deed_medal(37, 'steel', lambda c: emblem(c, centred(picture('icon_skill_5rocket_1'), (378, 240), 470, -24), 'silver'),
               stars((262, 372), (378, 400), (494, 372)))
    deed_medal(38, 'steel', lambda c: emblem(c, centred(picture('icon_wp_120cannon_1'), (378, 240), 540, -28), 'silver'),
               stars((315, 384), (441, 384)))
    deed_medal(39, 'steel', lambda c: emblem(c, centred(picture('btn_jumpbg', solid=True), (378, 232), 300), 'silver'),
               stars((280, 368), (378, 396), (476, 368)))


if __name__ == '__main__':
    main(Path(sys.argv[1]))
