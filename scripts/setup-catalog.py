#!/usr/bin/env python3
"""Prepare the portable 1968–2027 catalog and its existing HotCollect-compatible CDN."""
import argparse
import os
from pathlib import Path
import shutil
import subprocess
import sys

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('--background-download', action='store_true')
parser.add_argument('--photos-only', action='store_true', help='Prepare only the photo service after the desktop wizard saved the catalog')
args = parser.parse_args()
root = Path(__file__).resolve().parent.parent
os.chdir(root)

def run(command, cwd=root):
    subprocess.run(command, cwd=cwd, check=True)

try:
    if not shutil.which('node') or not shutil.which('docker'):
        raise RuntimeError('Node.js 24 ve Docker Compose kurulup PATH üzerinde olmalı.')
    version = subprocess.check_output(['node', '--version'], text=True).strip()
    if int(version.lstrip('v').split('.')[0]) < 24:
        raise RuntimeError('Fotoğraflar için Node.js 24 veya yenisi gerekli.')
    if not args.photos_only:
        print('Mevcut parola ve veriler korunarak PostgreSQL hazırlanıyor…', flush=True)
        run([sys.executable, 'scripts/init-local.py'])
        run(['docker', 'compose', 'up', '-d', '--wait', 'db'])
        print('1968–2027 kataloğu: diecastDb; yedekli birleştirme ve eksik kayıtları ekleme…', flush=True)
        run([sys.executable, 'scripts/run-cli.py', '--all-years', 'import', '--yes'])
    cdn = root / 'cdn'
    def photo_runtime_ready():
        return subprocess.run(['node', '--input-type=module', '-e',
            "import sharp from 'sharp'; import {DatabaseSync} from 'node:sqlite'; await sharp({create:{width:1,height:1,channels:3,background:'white'}}).webp().toBuffer();"],
            cwd=cdn, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL).returncode == 0
    if not photo_runtime_ready():
        npm = shutil.which('npm.cmd' if os.name == 'nt' else 'npm')
        if not npm:
            raise RuntimeError('npm bulunamadı.')
        run((['cmd.exe', '/c', npm, 'ci'] if os.name == 'nt' else [npm, 'ci']), cdn)
        if not photo_runtime_ready():
            raise RuntimeError('Fotoğraf bileşenleri yüklenemedi. Node.js 24 mimarisini ve npm kurulumunu kontrol edin.')
    run(['docker', 'compose', 'up', '-d', '--wait'], cdn)
    # Probe the shared worker lock before launching; never start a second downloader.
    import json
    state = json.loads(subprocess.check_output(['node', 'control.mjs'], cwd=cdn, text=True))
    if state['active']:
        raise RuntimeError('Katalog hazır. Mevcut indirme tamamlanınca Fotoğraf indirme sekmesinden devam edin; ikinci indirici başlatılmadı.')
    print('Fotoğraflar hazırlanıyor; mevcut sağlam dosyalar atlanır. CDN: http://127.0.0.1:8097', flush=True)
    if args.background_download:
        cache = root / '.fandom-cache'
        cache.mkdir(exist_ok=True)
        with (cache / 'photos.log').open('a', encoding='utf-8') as log:
            options = {'start_new_session': True} if os.name != 'nt' else {'creationflags': subprocess.CREATE_NEW_PROCESS_GROUP | subprocess.DETACHED_PROCESS}
            subprocess.Popen(['node', 'sync.mjs'], cwd=cdn, stdout=log, stderr=subprocess.STDOUT, **options)
        print('İndirme arka planda başlatıldı. Sayaçları Fotoğraf indirme sekmesinden izleyin.', flush=True)
    else:
        run(['node', 'sync.mjs'], cdn)
except subprocess.CalledProcessError as error:
    print(f'Hazırlık durdu (çıkış {error.returncode}). Tamamlanan adımlar korunur; eksik adımı düzelttikten sonra devam edin.', file=sys.stderr)
    sys.exit(1)
except RuntimeError as error:
    print(str(error), file=sys.stderr)
    sys.exit(1)
