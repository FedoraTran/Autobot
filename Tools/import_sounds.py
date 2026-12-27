"""Sounds that the first imports left out, and the volumes of all of them.

The clips come from the installed pack, the volumes from the tables Audio and AudioGun of client 4.9.18. A sound that
no table names hangs in a prefab or a scene of the client, where every source stands at full volume.

Usage: import_sounds.py <device folder>
"""
import json
import sys
from pathlib import Path

from import_live_combat import Library, OUTPUT, PROJECT

CLIPS = {
    # What the pilot hears of a match.
    'effect/kill': 'effect_kill', 'effect/pick_item': 'pick_item',
    'voice/system/e_m/m_en_killcount_fb': 'first_blood', 'voice/system/e_m/m_en_round_start': 'round_start',
    'weapon/grenade/rocketlauncher/rocket_fire': 'rocket_fire',
    # The mission against the dragon.
    'challenge/warning': 'boss_warning', 'effect/killboss': 'killboss', 'voice/guide/guide_24': 'guide_24', 'voice/guide/guide_26': 'guide_26',
    'occupymode/besuper': 'besuper', 'weapon/grenade/he_grenade': 'he_grenade',
    'challenge/gunguard_fire': 'gunguard_fire', 'challenge/scorpion_fire_1': 'scorpion_fire_1',
    'challenge/tankman_die': 'tankman_die', 'challenge/man_dead03': 'man_dead03',
    'bio/soldier_miss': 'soldier_miss', 'challenge/tankman_fire_1': 'tankman_fire_1', 'challenge/tankman_fire': 'tankman_fire',
    'weapon/grenade/snowball_grenade': 'snowball_grenade', 'prop/carzy': 'carzy',
    # The cards after the mission.
    'se/opencard': 'opencard', 'se/opencard2': 'opencard2'}

# Clips of the buttons (UIButtonSound), stored inside the bundle of the battle interface.
BUTTONS = {'Back': 'ui_back', 'Button_ Norespon': 'ui_press', 'Button_1': 'ui_1', 'Button_2': 'ui_2', 'Button_3': 'ui_3',
           'Button_Ready': 'ui_ready', 'Close_Window': 'ui_close', 'Open_Window': 'ui_open', 'Equip_Ammo2': 'ui_equip',
           'Role_Swich': 'ui_switch', 'Reborn': 'ui_reborn'}
# Clips of the lobby scene: the grades B and A of a mission, and the grades S and SS.
LOBBY = {'Pick_Reward1': 'grade_low', 'Pick_Reward2': 'grade_high'}


def main(root):
    lib = Library(root)
    for source, name in CLIPS.items():
        env = lib.read('sound/'+source)
        clip = next(o.read() for o in env.objects if o.type.name == 'AudioClip')
        data = next(iter(clip.samples.values()))
        assert data[:4] == b'RIFF', source
        (OUTPUT/'Audio'/(name+'.wav')).write_bytes(data)
    for bundle, wanted in (('preload/fightpreload', BUTTONS), ('scene/mainui', LOBBY)):
        for clip in (o.read() for o in lib.read(bundle).objects if o.type.name == 'AudioClip'):
            if clip.m_Name in wanted:
                (OUTPUT/'Audio'/(wanted[clip.m_Name]+'.wav')).write_bytes(next(iter(clip.samples.values())))
    named = {source: name for source, name in CLIPS.items()}
    here = {p.stem for folder in (OUTPUT/'Audio', PROJECT/'Assets/Resources/Archive49/Sound') for p in folder.glob('*.wav')}
    levels = {}

    def note(source, level):
        name = named.get(source, source.split('/')[-1])
        if name in here and (source in named or name not in named.values()):
            levels.setdefault(name, level)

    for row in lib.table('Audio'):
        note(row['source'].lower(), row['volume'])
    for row in lib.table('AudioGun'):
        for part in ('fire', 'clipOut'):
            if row[part+'Source'].startswith('Mech/') or 'rocket_fire' in row[part+'Source']:
                note('weapon/'+row[part+'Source'].lower(), row[part+'Volume'])
    rows = [dict(name=k, level=round(v, 3)) for k, v in sorted(levels.items()) if v != 1]
    (OUTPUT/'Sounds.json').write_text(json.dumps(dict(list=rows), indent=1), encoding='utf8')
    print(len(CLIPS), 'clips;', len(levels), 'of', len(here), 'sounds have a table volume')
    print({r['name']: r['level'] for r in rows})


if __name__ == '__main__':
    main(Path(sys.argv[1]))
