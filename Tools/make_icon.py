"""Make the icon of the game: make_icon.py PICTURE [LEFT TOP RIGHT BOTTOM]

Windows picks the size it needs. The four numbers are a tighter cut for the small ones, 48 dots and less.
"""
from pathlib import Path
import sys
from PIL import Image, ImageEnhance, ImageFilter

OUT = Path(__file__).resolve().parents[1]/'Assets/Icon'


def square(picture):
    side = min(picture.size)
    left, top = (picture.width-side)//2, (picture.height-side)//2
    return picture.crop((left, top, left+side, top+side))


def main(source, *cut):
    whole = Image.open(source).convert('RGB')
    small = square(whole.crop(cut)) if cut else square(whole)
    OUT.mkdir(parents=True, exist_ok=True)
    for size in (256, 128, 64, 48, 32, 16):
        icon = (square(whole) if size > 48 else small).resize((size, size), Image.LANCZOS)
        if size <= 48:
            icon = ImageEnhance.Contrast(icon).enhance(1.12).filter(ImageFilter.UnsharpMask(.6, 60, 0))
        icon.save(OUT/f'{size}.png')


if __name__ == '__main__':
    main(sys.argv[1], *map(int, sys.argv[2:6]))
