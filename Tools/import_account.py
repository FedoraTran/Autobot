"""The level of the player, its pictures, the portraits and the players that the client invents.

Table Rank gives the experience from one level to the next, the name and the picture of all 130 levels. Table RobotDesc
lists the players that the client draws its bots from, with their level and portrait. Its offline game
(OfflineAssist.RandomPrototype) takes them from the grades 1 to 4. Table RankUnlock opens the mech battle at a level, so
nobody below that level appears here. Table Medal says what a mech match is decorated for: the rows of type 4 to 6 are its
bronze, silver and golden medals.

Usage: import_account.py <device folder>
"""
import json
import sys
from pathlib import Path

from import_live_combat import Library, OUTPUT

# The portrait of the account in the photos.
PORTRAIT = 1001
# The portrait that most of the bots have. It stands in for the two that are not in the package.
COMMON = 50
# A real dictator does not belong into the list.
LEFT_OUT = {'Pol Pot'}


def main(root):
    lib = Library(root)

    def save(key, name):
        image = next(o.read().image for o in lib.read('ui/images/icon/'+key).objects if o.type.name == 'Texture2D')
        image.convert('RGBA').save(folder/(name+'.png'))

    ranks = sorted(lib.table('Rank'), key=lambda r: r['id'])
    assert [r['id'] for r in ranks] == list(range(1, len(ranks)+1))

    folder = OUTPUT/'UI/Rank'
    folder.mkdir(parents=True, exist_ok=True)
    for row in ranks:
        save('rank/'+row['icon'].lower(), row['icon'].lower())
    print(len(ranks), 'levels')

    opens = next(r['level'] for r in lib.table('RankUnlock') if r['title'] == 'Mech Battle')
    heads = {r['id']: r['head'] for r in lib.table('Head')}
    held, bots = {}, []

    def head(number):
        if number not in held:
            name = heads[number].lower()
            if lib.available('ui/images/icon/head/'+name):
                save('head/'+name, name)
                held[number] = name
            else:
                print('No picture for portrait', number, name)
                held[number] = head(COMMON)
        return held[number]

    for row in lib.table('RobotDesc'):
        if row['level'] <= 4 and row['rank'] >= opens and row['name'] not in LEFT_OUT:
            bots.append(dict(name=row['name'], rank=row['rank'], head=head(row['head'])))
    assert len({b['name'] for b in bots}) == len(bots) and len(bots) >= 9
    mine = head(PORTRAIT)
    medals = [dict(id=r['id'], name=r['name'].strip(), info=r['info'], metal=r['type']-4, need=r['comboKill'], deed=-r['weaponSubType'])
              for r in sorted(lib.table('Medal'), key=lambda r: r['id']) if r['type'] in (4, 5, 6)]
    assert len(medals) == 17
    data = dict(portrait=mine, ranks=[dict(exp=r['exp'], name=r['rankName'], icon=r['icon'].lower()) for r in ranks], bots=bots, medals=medals)
    (OUTPUT/'Account.json').write_text(json.dumps(data, separators=(',', ':'), ensure_ascii=False), encoding='utf8')
    print(len(bots), 'bots of level', min(b['rank'] for b in bots), 'to', max(b['rank'] for b in bots), 'with', len(held), 'portraits')

    for name in ('rank_upgrade', 'get_medal_1'):
        env = lib.read('sound/effect/'+name)
        clip = next(o.read() for o in env.objects if o.type.name == 'AudioClip')
        data = next(iter(clip.samples.values()))
        assert data[:4] == b'RIFF'
        (OUTPUT/'Audio'/(name+'.wav')).write_bytes(data)


if __name__ == '__main__':
    main(Path(sys.argv[1]))
