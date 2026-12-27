"""Inventory the provided MECH snapshots without contacting a game service.

Run with a path to the preserved BlueStacks-760 directory. An address in a
manifest or a UI label is not proof that a bundle or a service is available.
"""
import gzip
import json
import re
import sys
import zipfile
from pathlib import Path
from import_live_combat import Library, PROJECT


def build(root):
    sources = root.parents[2]
    lib = Library(root)
    reports = PROJECT / 'Logs'
    keys = json.loads((reports/'Equipment760.json').read_bytes())['unavailable']
    manifests = {**lib.meta, **lib.changes}
    full = {name for name in manifests if name.startswith('model/gunfps/rw_') and name.endswith('_fps')}
    lookup = sorted(full | set(keys))
    payloads = {name:[] for name in lookup}
    def record(name, source):
        if name in payloads and source not in payloads[name]:
            payloads[name].append(source)
    packs = list(sources.glob('*.apk')) + list(sources.glob('Mech-4.9.18/*/Packages/*.apk'))
    packs.extend([root/'base.apk', root/'split_assetpackqzdny.apk'])
    for apk in packs:
        with zipfile.ZipFile(apk) as z:
            for item in z.namelist():
                record(item.lower().removeprefix('assets/bundles/'), apk.name)
    for path in list(root.parent.glob('*/Verified.json')) + list(root.glob('Transfers/*/Verified.json')):
        for entry in json.loads(path.read_bytes()):
            record(entry['name'],path.parent.name)
    for k in lib.remote:
        record(k, 'Verified device import')
    by_hash = {row['hash']:key for data in [lib.meta,lib.changes] for key,row in data.items() if key in payloads}
    inventories = {}
    for file in root.glob('Reviews/*/Inventory.txt'):
        lines = file.read_text(encoding='utf-8-sig').splitlines()
        inventories[file.parent.name] = len(lines)
        for line in lines:
            record(line.split('/bundles/')[-1],file.parent.name)
            for component in line.split('/'):
                if component in by_hash:
                    record(by_hash[component],file.parent.name)
    scripts = set()
    mesh_keys = {}
    pattern = re.compile(r'\bmech(?:a|[^a-z]|[A-Z])|^(?:Cs|Sc|Garage|Pve|Get|Limited|Buy|Choose|Detail|UI|Game|Equip|Room|Player|Battle|Show|AMech).*Mech',re.I)
    for file in [root/'UnityObjects.jsonl.gz', *sources.glob('Mech-*/*/UnityObjects.jsonl.gz')]:
        hits = []
        for line in gzip.open(file):
            if b'rw_' not in line.lower() and b'mech' not in line.lower():
                continue
            row = json.loads(line)
            for name in row.get('Mesh',[]):
                if 'rw_' in name.lower() and 'fps' in name.lower():
                    hits.append(dict(name=name, source=row['key']))
            if 'Mech-4.9.18' in file.parts:
                scripts.update(name for name in row.get('MonoScript',[]) if pattern.search(name) and 'FrameChange' not in name)
        mesh_keys[file.parent.name] = hits
    panels = {}
    for bundle in ('scene/mainui','preload/fightpreload'):
        env = lib.read(bundle)
        def walk(node,path,controls):
            label = node.m_Name
            if not node.m_Component:
                return
            transform = node.m_Component[0].component.read()
            if not hasattr(transform,'m_Children'):
                return
            texts = []
            for c in node.m_Component[1:]:
                try:
                    value = c.component.read_typetree().get('mText')
                except (KeyError,ValueError,AttributeError,TypeError,IndexError):
                    continue
                if value:
                    texts.append(value)
            control = dict(path=path + label)
            if texts:
                control['labels'] = texts
            controls.append(control)
            for child in transform.m_Children:
                walk(child.read().m_GameObject.read(),path + label + '/',controls)
        for o in env.objects:
            if o.type.name!='GameObject':
                continue
            name = o.peek_name() or ''
            if not ('mech' in name.lower() and re.search(r'Window|Panel|Dlg|Dialog|Frame|Form|Guide|Room|ListView|GetEquip|Toolbar',name,re.I)):
                continue
            controls = []
            walk(o.read(),'',controls)
            uid = bundle+'/'+name
            if len(controls)>len(panels.get(uid,[])):
                panels[uid] = controls
    rows = [dict(path=name,requested=name in keys,listed=name in manifests,
                 manifestHash=manifests.get(name,{}).get('hash'),files=payloads[name]) for name in lookup]
    features = {p.stem:len(lib.table(p.stem)) for p in sorted((lib.table_root/'Tables').glob('*.json'))
                if p.stem.startswith(('Mech','PveMech'))}
    report = dict(requested=len(keys),requestedListed=len(set(keys)&full),
                  located=sum(bool(payloads[key]) for key in keys),allMechFps=len(full),
                  testedApks=[p.name for p in packs],inventories=inventories,models=rows,otherMeshCandidates=mesh_keys,
                  features=features,windows={k:len(v) for k,v in panels.items()},scriptNames=sorted(scripts),
                  module=[x for x in lib.table('ModuleResourceConfig') if x['module']==2],
                  sources=lib.checked)
    (reports/'MechAudit760.json').write_text(json.dumps(report,indent=2,ensure_ascii=False),encoding='utf8')
    (reports/'MechWindows760.json').write_text(json.dumps(panels,indent=1,ensure_ascii=False),encoding='utf8')
    print('Requested',len(keys),'listed',report['requestedListed'],'located',report['located'],'all',len(full))
    print('Indexed',len(features),'tables,',len(panels),'UI roots,',sum(map(len,panels.values())),'UI nodes')
    print('Other mesh references', {k:len(v) for k,v in mesh_keys.items()})
    print(inventories)


if __name__ == '__main__':
    build(Path(sys.argv[1]))
