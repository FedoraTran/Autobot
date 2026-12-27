"""Pictures of four generation II weapons that the client pack lacks (icon_wp_{shotgun,howitzer,120cannon,mechk}_2).

The client shows weapons from the side, without perspective. The original models of generation I and III drawn that way
cover the original pictures, so generation II is drawn from its own original model in the same frame. The tones follow the
pairs (model I, picture I) and (model III, picture III). The outline is compared with the original sketch of the weapon.

Usage: draw_weapon_icons.py Build/WeaponSides   (made by weapon_sides.cs: every model on black and on white)
"""
import sys
from pathlib import Path
import numpy as np
from PIL import Image, ImageFilter

ROOT = Path(__file__).resolve().parents[1] / 'Assets/Resources'
SIZE = (260, 110)
WEAPONS = {'shotgun': 'RW_Shotgun_A0', 'howitzer': 'RW_Howitzer_A0', '120cannon': 'RW_JiaNongPao120_A0', 'mechk': 'RW_Dao01_A0'}


def picture(key):
    for folder in ('Archive49/Hud', 'Combat760/UI/Hangar'):
        path = ROOT / folder / f'icon_wp_{key}.png'
        if path.exists():
            return np.asarray(Image.open(path).convert('RGBA')).astype(float) / 255
    raise FileNotFoundError(key)


def shot(folder, name):
    """The difference between the shot on black and the shot on white is the cover of the background."""
    dark, bright = (np.asarray(Image.open(folder / f'{name}_{i}.png')).astype(float) for i in (0, 1))
    alpha = (255 - (bright - dark).mean(2)).clip(0, 255)
    colour = (dark * 255 / np.maximum(alpha, 1)[..., None]).clip(0, 255)
    return Image.fromarray(np.dstack([colour, alpha]).astype('uint8'), 'RGBA')


def box(alpha, level=.6):
    rows, cols = np.where(alpha > level)
    return cols.min(), rows.min(), cols.max() + 1, rows.max() + 1


def fit(render, target):
    """Scale the drawing so that its outline fills the target box (left, top, right, bottom)."""
    left, top, right, bottom = box(np.asarray(render)[..., 3] / 255.)
    scale = (target[2] - target[0]) / (right - left)
    body = render.crop((left, top, right, bottom))
    # Average in premultiplied colour, otherwise the empty border darkens the edge.
    data = np.asarray(body).astype(float) / 255
    data[..., :3] *= data[..., 3:]
    wide, high = round((right - left) * scale), round((bottom - top) * scale)
    small = np.dstack([np.asarray(Image.fromarray(data[..., i].astype('float32')).resize((wide, high), Image.BOX)) for i in range(4)])
    full = np.zeros((SIZE[1], SIZE[0], 4))
    y = round((target[1] + target[3]) / 2 - high / 2)
    full[y:y + high, int(target[0]):int(target[0]) + wide] = small
    full[..., :3] /= np.maximum(full[..., 3:], 1e-3)
    return full.clip(0, 1)


def overlap(a, b):
    return (np.minimum(a, b).sum() / np.maximum(a, b).sum())


def shadow(alpha, width, strength):
    soft = Image.fromarray((alpha * 255).astype('uint8')).filter(ImageFilter.GaussianBlur(width))
    return np.asarray(soft).astype(float) / 255 * strength


def main(folder):
    folder = Path(folder)
    for key, model in WEAPONS.items():
        frames, pairs, near = [], [], []
        for grade in (1, 3):
            original = picture(f'{key}_{grade}')
            target = box(original[..., 3])
            frames.append(target)
            drawn = fit(shot(folder, f'{model}{grade}'), target)
            near.append(overlap((drawn[..., 3] > .5).astype(float), (original[..., 3] > .6).astype(float)))
            solid = (drawn[..., 3] > .95) & (original[..., 3] > .95)
            pairs.append((drawn[solid][:, :3], original[solid][:, :3]))
        # Mean width and centre of both neighbours.
        target = np.mean(frames, axis=0)
        drawn = fit(shot(folder, f'{model}2'), target)
        # Tone curve: equal shares of dark and bright pixels, one curve for the brightness, the hue stays that of the model.
        source, goal = (np.concatenate([p[i] for p in pairs]) for i in (0, 1))
        steps = np.linspace(0, 100, 33)
        curve = np.percentile(source.mean(1), steps), np.percentile(goal.mean(1), steps)
        light = drawn[..., :3].mean(2)
        toned = np.interp(light, *curve)
        colour = drawn[..., :3] * (toned / np.maximum(light, 1e-3))[..., None]
        tint = goal.mean(0) / goal.mean() / (source.mean(0) / source.mean())
        colour = (colour * tint).clip(0, 1)
        sharp = Image.fromarray((colour * 255).astype('uint8')).filter(ImageFilter.UnsharpMask(1.0, 70, 0))
        colour = np.asarray(sharp).astype(float) / 255
        # The originals carry a faint dark rim.
        rim = np.maximum(drawn[..., 3], shadow(drawn[..., 3], 1.5, .55))
        colour *= (drawn[..., 3] / np.maximum(rim, 1e-3))[..., None]
        out = np.dstack([colour, rim]).clip(0, 1)
        path = ROOT / 'Combat760/UI/Hangar' / f'icon_wp_{key}_2.png'
        Image.fromarray((out * 255 + .5).astype('uint8'), 'RGBA').save(path)
        sketch = np.asarray(Image.open(ROOT / f'Combat760/UI/Sketch/sketch_wp_{key}_2.png').convert('RGBA').transpose(Image.FLIP_LEFT_RIGHT)).astype(float) / 255
        l, t, r, b = box(sketch[..., 3], .5)
        plain = Image.fromarray((sketch[t:b, l:r, 3] * 255).astype('uint8'))
        x0, y0, x1, y1 = box(drawn[..., 3], .5)
        plain = np.asarray(plain.resize((x1 - x0, y1 - y0), Image.BILINEAR)).astype(float) / 255
        print(f'{path.name}: outline against pictures I and III {near[0]:.2f} {near[1]:.2f}, against its own sketch '
              f'{overlap((plain > .5).astype(float), (drawn[y0:y1, x0:x1, 3] > .5).astype(float)):.2f}, '
              f'height/width {(y1 - y0) / (x1 - x0):.3f}, sketch {(b - t) / (r - l):.3f}')


if __name__ == '__main__':
    main(sys.argv[1])
