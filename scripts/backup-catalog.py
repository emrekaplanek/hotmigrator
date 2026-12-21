#!/usr/bin/env python3
"""Create a checked local PostgreSQL + photo archive backup before catalog reconciliation."""
import argparse,datetime,hashlib,json,os,shutil,sqlite3,subprocess,sys
from pathlib import Path
root=Path(__file__).resolve().parent.parent
os.chdir(root)
p=argparse.ArgumentParser(description=__doc__)
p.add_argument('--database',default='hotmigrator')
p.add_argument('--output')
a=p.parse_args()
if not a.database.replace('_','').isalnum():raise SystemExit('Geçersiz veritabanı adı.')
out=Path(a.output).resolve() if a.output else root/'backups'/('before-diecast-'+datetime.datetime.now(datetime.timezone.utc).strftime('%Y%m%dT%H%M%S%fZ'))
out.mkdir(parents=True,exist_ok=False);os.chmod(out,0o700)
compose=['docker','compose','exec','-T','db']
def sql(query):return subprocess.check_output(compose+['psql','-XAt','-U','hotmigrator','-d',a.database,'-v','ON_ERROR_STOP=1'],input=query,text=True).strip()
def fingerprint():return sql("SELECT count(*)::text||':'||coalesce(md5(string_agg(row_to_json(v)::text,'' ORDER BY variant_id)),'empty') FROM public.catalog_variants v;")
manifest={'database':a.database,'time':datetime.datetime.now(datetime.timezone.utc).isoformat(),'complete':False}
(out/'manifest.json').write_text(json.dumps(manifest,indent=2))
lock=None
try:
 if shutil.which('node'):
  state=json.loads(subprocess.check_output(['node','control.mjs'],cwd=root/'cdn',text=True))
 else:
  image_root=os.environ.get('IMAGE_ROOT','')
  if not image_root and (root/'cdn/.env').exists():
   for line in (root/'cdn/.env').read_text().splitlines():
    if line.startswith('IMAGE_ROOT='):image_root=line.split('=',1)[1].strip().strip('\"\'')
  photo_root=Path(image_root) if image_root else root/'cdn/data'
  if not photo_root.is_absolute():photo_root=root/'cdn'/photo_root
  state=json.loads((photo_root/'public/status.json').read_text()) if (photo_root/'public/status.json').exists() else {}
  state['folder']=str(photo_root/'public');state['active']=False
 if state.get('active'):raise RuntimeError('Fotoğraf indirici çalışıyor; önce duraklatın. Yedek tamamlanmadı.')
 photos=Path(state.get('folder') or str(root/'cdn/data/public')).resolve().parent
 if (photos/'worker.sqlite').exists():
  lock=sqlite3.connect(photos/'worker.sqlite',timeout=0);lock.execute('BEGIN EXCLUSIVE')
 before=fingerprint()
 archive=sql("SELECT row_to_json(v) FROM public.catalog_variants v WHERE source_repository='hotwheels.fandom.com' ORDER BY variant_id;")
 (out/'fandom-original-records.json').write_text('['+','.join(archive.splitlines())+']')
 dump=out/'hotmigrator.dump'
 with dump.open('wb') as stream:
  os.chmod(dump,0o600)
  subprocess.run(compose+['pg_dump','-U','hotmigrator','-d',a.database,'-Fc','--no-owner','--no-privileges'],stdout=stream,check=True)
 # Validate the archive's structure without printing contents/user data.
 with dump.open('rb') as stream:subprocess.run(compose+['pg_restore','--list'],stdin=stream,stdout=subprocess.DEVNULL,check=True)
 if photos.exists():
  dest=out/'photos'
  copied=False
  if sys.platform=='darwin':copied=subprocess.run(['cp','-cR',str(photos),str(dest)],stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL).returncode==0
  if not copied:shutil.copytree(photos,dest,dirs_exist_ok=True)
  # Snapshot SQLite through its backup API even on a filesystem clone.
  for name in ['photos.sqlite','worker.sqlite']:
   source=photos/name
   if source.exists() and not (name=='worker.sqlite' and lock is not None):
    with sqlite3.connect(f'file:{source}?mode=ro',uri=True) as src,sqlite3.connect(dest/name) as dst:src.backup(dst)
  manifest['photos']={'source':str(photos),'backup':'photos','ready':state.get('ready'),'total':state.get('total')}
 after=fingerprint()
 if before!=after:raise RuntimeError('Yedek sırasında katalog değişti; tutarlı tekrar yedek alınmalı.')
 sha=hashlib.sha256(dump.read_bytes()).hexdigest();(out/'hotmigrator.dump.sha256').write_text(sha+'  hotmigrator.dump\n')
 manifest.update(complete=True,catalog_fingerprint=before,dump_sha256=sha)
 (out/'manifest.json').write_text(json.dumps(manifest,ensure_ascii=False,indent=2))
 print(json.dumps({'complete':True,'directory':str(out),'database':a.database,'photos':state.get('ready')},ensure_ascii=False))
except Exception:
 print('Yedek tamamlanamadı. Katalog değiştirilmedi; manifest complete=false kaldı.',file=sys.stderr)
 raise
finally:
 if lock is not None:lock.rollback();lock.close()
