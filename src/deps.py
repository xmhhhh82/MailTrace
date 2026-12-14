"""Restore only the pinned Windows packages, checking every file before use."""
import hashlib, json, subprocess, sys, zipfile
from pathlib import Path

root = Path(__file__).resolve().parent.parent
build = root / 'build'
build.mkdir(exist_ok=True)
(build / 'temp').mkdir(exist_ok=True)
packages = json.loads((root / 'src/deps.lock.json').read_text(encoding='utf-8-sig'))

def restore(file, url, expected):
    def verify(path):
        if hashlib.sha256(path.read_bytes()).hexdigest() != expected:
            raise ValueError('SHA-256 mismatch: ' + str(path))
    if file.exists():
        verify(file)
    else:
        temp = file.with_suffix(file.suffix + '.part')
        subprocess.run(['curl.exe','-fsSL','--proto','=https','--proto-redir','=https',
                        '--retry','2','-m','180',url,'-o',str(temp)],check=True)
        verify(temp)
        temp.replace(file)
    print('Verified', file.name)

for entry in packages:
    archive = build / entry['file']
    restore(archive,entry['url'],entry['sha256'])
    with zipfile.ZipFile(archive) as z:
        dll = entry['assembly']
        (build / Path(dll).name).write_bytes(z.read(dll))
if '--with-tunnel' in sys.argv:
    folder = root / 'tools'
    folder.mkdir(exist_ok=True)
    restore(folder / 'cloudflared.exe',
            'https://github.com/cloudflare/cloudflared/releases/download/2026.12.0/cloudflared-windows-amd64.exe',
            'd0e5ea55d46d0d28e5b55029f5a960b08751594634eb75e43652aeeb0082bcba')
