"""Rebuild the imported assets directly from preserved Unity bundles, offline."""
import sys,json
from pathlib import Path
import import_archive as ar
from import_hud import fight_ui
from import_shapes import shapes
from import_city import city

class Bundles:
    def __init__(self,folder):
        self.folder=folder
    def read(self,path):
        try:return (self.folder/path).read_bytes()
        except FileNotFoundError as exc:raise KeyError(path) from exc
    def namelist(self):
        return sorted(p.relative_to(self.folder).as_posix() for p in self.folder.rglob('*') if p.is_file())

def main():
    snapshot=Path(sys.argv[1])
    ar.pack=Bundles(snapshot/'Raw'/'assetpackqzdny.apk')
    actions=sys.argv[2:] or ['rules','hud','shapes','audio','city','motion']
    if 'rules' in actions and 'hud' not in actions:
        actions.insert(actions.index('rules')+1,'hud')
    for action in actions:
        if action=='hud':fight_ui(ar.env,ar.target,ar.objs,ar.load_tables)
        elif action=='shapes':shapes(ar.env,ar.target,ar.objs)
        elif action=='city':city(ar.env('scene/mech_pvp_city_ctf'),ar.assets)
        else:{'audio':ar.audio,'motion':ar.motion,'rules':ar.rules}[action]()

if __name__=='__main__':main()
