#!/usr/bin/env python3
"""Isolated 2026 price pilot; the live catalog is ONLY read. Never prints credentials."""
import argparse,json,os,subprocess,sys
from pathlib import Path
root=Path(__file__).resolve().parent.parent
os.chdir(root)
parser=argparse.ArgumentParser()
parser.add_argument('action',choices=['prepare','run','research','research-tl','report','test'])
args=parser.parse_args()
config=json.loads(subprocess.check_output(['docker','compose','config','--format','json'],text=True))
password=config['services']['db']['environment']['POSTGRES_PASSWORD']
target='hotmigrator_prices_test'
compose=['docker','compose','exec','-T','db']
def sql(database,statement):
 return subprocess.check_output(compose+['psql','-U','hotmigrator','-d',database,'-At','-v','ON_ERROR_STOP=1'],input=statement,text=True)
def q(value):return "'"+str(value).replace("'","''")+"'"
def fingerprint():
 return sql('hotmigrator',"BEGIN READ ONLY; SELECT count(*)||':'||md5(string_agg(h,'' ORDER BY h)) FROM (SELECT md5(row_to_json(v)::text) h FROM public.catalog_variants v) s; COMMIT;").strip()
env=os.environ.copy()
connection='Host=localhost;Port=54329;Database='+target+';Username=hotmigrator;Password="'+password.replace('"','""')+'"'
env['HOTMIGRATOR_PRICE_DB']=connection
dotnet=env.get('DOTNET_CMD','dotnet')
if args.action=='prepare':
 before=fingerprint()
 if sql('postgres',"SELECT 1 FROM pg_database WHERE datname="+q(target)).strip()!='1':subprocess.run(compose+['createdb','-U','hotmigrator',target],check=True)
 fixture=json.loads(Path('tests/HotMigrator.Tests/Fixtures/Prices/catalog-2026.json').read_text())
 ids=[r['source_id'] for r in fixture]
 data=sql('hotmigrator',"BEGIN READ ONLY; SELECT row_to_json(v) FROM public.catalog_variants v WHERE catalog->>'release_year'='2026' AND source_id IN ("+','.join(q(i) for i in ids)+") ORDER BY catalog->>'segment',source_id LIMIT 20; COMMIT;")
 rows=[json.loads(line) for line in data.splitlines() if line.startswith('{')]
 if not rows or len(rows)>20 or any(r['catalog'].get('release_year')!=2026 for r in rows):raise SystemExit('Gerçek 2026 pilot kayıtları doğrulanamadı; fiyat hazırlığı yapılmadı.')
 ddl='''CREATE TABLE IF NOT EXISTS public.catalog_variants(variant_id uuid PRIMARY KEY,source_repository text NOT NULL,source_path text NOT NULL,source_id text NOT NULL,source_commit text NOT NULL,source_url text NOT NULL,catalog jsonb NOT NULL,source_tracking jsonb NOT NULL,imported_at timestamptz NOT NULL,UNIQUE(source_repository,source_path,source_id));'''
 statements=['BEGIN;',ddl]
 for row in rows:
  statements.append('INSERT INTO public.catalog_variants SELECT * FROM json_populate_record(NULL::public.catalog_variants,'+q(json.dumps(row,ensure_ascii=False))+'::json) ON CONFLICT DO NOTHING;')
 statements.append('COMMIT;');sql(target,'\n'.join(statements))
 subprocess.run([dotnet,'run','--project','src/HotMigrator.PricePilot','--','init'],env=env,check=True)
 after=fingerprint()
 if before!=after:raise SystemExit('Canlı katalog parmak izi eşleşmedi; inceleyin.')
 Path('.price-pilot').mkdir(exist_ok=True)
 Path('.price-pilot/catalog-proof.json').write_text(json.dumps({'source_database':'hotmigrator','target':target,'release_year':2026,'count':len(rows),'source_unchanged':before==after,'variants':[r['variant_id'] for r in rows]},indent=2))
 print(f'{len(rows)} gerçek 2026 varyant, aynı kalıcı kimliklerle ayrı {target} veritabanında. Canlı katalog değişmedi.')
elif args.action=='run':
 env['HOTMIGRATOR_START_PAGE']='prices'
 env['HOTMIGRATOR_DB']='Host=localhost;Port=54329;Database=hotmigrator;Username=hotmigrator;Password="'+password.replace('"','""')+'"'
 os.execvpe(dotnet,[dotnet,'run','--project','src/HotMigrator'],env)
elif args.action=='test':
 env['HOTMIGRATOR_PRICE_TEST_DB']=connection
 os.execvpe(dotnet,[dotnet,'test','tests/HotMigrator.Tests','--filter','FullyQualifiedName~Price'],env)
else:
 os.execvpe(dotnet,[dotnet,'run','--project','src/HotMigrator.PricePilot','--',args.action],env)
