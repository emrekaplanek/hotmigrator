#!/usr/bin/env python3
"""Test reconciliation using disposable local test databases, never the application database."""
import json,os,subprocess
from pathlib import Path
os.chdir(Path(__file__).resolve().parent.parent)
cfg=json.loads(subprocess.check_output(['docker','compose','config','--format','json'],text=True));password=cfg['services']['db']['environment']['POSTGRES_PASSWORD'];env=os.environ.copy();env['HOTMIGRATOR_RECONCILE_TEST_ADMIN']='Host=localhost;Port=54329;Database=postgres;Username=hotmigrator;Password="'+password.replace('"','""')+'"'
dotnet=env.get('DOTNET_CMD','dotnet');os.execvpe(dotnet,[dotnet,'test','tests/HotMigrator.Tests','--filter','FullyQualifiedName~ReconciliationTests|FullyQualifiedName~HotMigrator.Tests.DesktopTests'],env)
