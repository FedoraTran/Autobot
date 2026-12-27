"""Pictures of the banner that follows a scored crystal: P_Jingti_Lv for the own side, P_Jingti_Hong for the other.

Usage: import_trophy.py <device folder>
"""
import sys
from pathlib import Path

from PIL import Image

from import_live_combat import Library, PROJECT

# name in the game: (picture of the client, drawn as light)
WANTED = {'ally': ('T_Jingti002_cx', False), 'enemy': ('T_Jingti001_cx', False), 'crystal': ('T_Jingti005_cx', False),
          'ally_text': ('T_Jingti004_cx', False), 'enemy_text': ('T_Jingti003_cx', False),
          'ally_shine': ('T_Jingti008_cx', True), 'enemy_shine': ('T_Jingti007_cx', True),
          'halo': ('T_NoviceArrow017_cx', True), 'rays': ('T_KingScorpion004_cx', True), 'glow': ('T_Jingti006_cx', True)}


def main(root):
    panels = Library(root).read('preload/fightpreload')
    pictures = {o.peek_name(): o for o in panels.objects if o.type.name == 'Texture2D'}
    folder = PROJECT/'Assets/Resources/Combat760/UI/Trophy'
    folder.mkdir(exist_ok=True)
    for name, (source, light) in WANTED.items():
        image = pictures[source].read().image.convert('RGBA')
        if light:
            # The interface adds these to the picture, so the transparent part has to be black.
            flat = Image.new('RGBA', image.size, (0, 0, 0, 255))
            flat.alpha_composite(image)
            image = flat
        image.save(folder/(name+'.png'))
        print(source, '->', name, *image.size)


if __name__ == '__main__':
    main(Path(sys.argv[1]))
