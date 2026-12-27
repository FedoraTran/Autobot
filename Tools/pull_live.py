"""Copy published Unity bundles from the running Pie64 installation, without touching user data."""
import datetime, io, json, re, subprocess, sys, tarfile
from pathlib import Path
from preserve_archive import write
from import_device import audit
from export_library import main as decode
from export_components import export

SERIAL = '127.0.0.1:5555'
PACKAGE = 'com.herogames.gplay.crisisactionsa'
CACHE = '/sdcard/Android/data/' + PACKAGE + '/files/UnityCache/Shared'

def pull(adb, root):
    def device(*args):
        return subprocess.run([str(adb), '-s', SERIAL, *args], check=True,
                              stdout=subprocess.PIPE, timeout=120).stdout

    if b'versionCode=760 ' not in device('shell', 'dumpsys', 'package', PACKAGE):
        raise ValueError('Expected the installed game build 760')
    allowed = set()
    for manifest in (root/'manifest.dat', root/'LiveUpdates'/'hotfixed.dat'):
        for row in json.loads(manifest.read_bytes())['bundleInfos']:
            allowed.add(row['filename'].split('/')[-1]+'/'+row['hash']+'/__data')
    found = sorted({path[len(CACHE)+1:] for path in device('shell','find',CACHE,'-name','__data').decode().splitlines()
                    if path.startswith(CACHE+'/') and re.fullmatch(r'[A-Za-z0-9_][A-Za-z0-9_.-]*/[0-9a-f]{32}/__data', path[len(CACHE)+1:])})
    previous = set()
    for report in (root/'Transfers').glob('*/Verified.json'):
        previous.update(r['cachePath'] for r in json.loads(report.read_bytes()) if r.get('cachePath'))
    remaining = [p for p in found if p in allowed and p not in previous]
    print(len(found), 'cached,',len(set(found)-allowed), 'unlisted,', len(remaining), 'to copy',flush=True)
    if not remaining:
        return
    stamp = datetime.datetime.now(datetime.timezone.utc).strftime('%Y%m%dT%H%M%S%fZ')
    target = root / 'Transfers' / stamp
    print(target, flush=True)
    write(target/'Bundles.txt', ('\n'.join(found)+'\n').encode())
    write(target/'Selected.txt', ('\n'.join(remaining)+'\n').encode())
    for offset in range(0, len(remaining), 48):
        group = remaining[offset:offset+48]
        data = device('exec-out', 'tar', '-cf','-', '-C', CACHE, *group)
        with tarfile.open(fileobj=io.BytesIO(data),mode='r:') as archive:
            if set(archive.getnames()) != set(group):
                raise ValueError('Incomplete cache snapshot')
        write(target/('Assets-%04d.tar'%offset),data)
    audit(target)
    decode(target)
    export(target)

if __name__ == '__main__':
    pull(Path(sys.argv[1]), Path(sys.argv[2]).resolve())
