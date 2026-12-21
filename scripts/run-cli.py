#!/usr/bin/env python3
"""Run headless commands on the host or in the CLI container without password arguments."""
import argparse
import json
import os
from pathlib import Path
import subprocess

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("--docker", action="store_true", help="Run the Linux CLI container")
parser.add_argument("--all-years", action="store_true", help="1968–2027: full pinned diecastDb source; backed-up reconciliation")
parser.add_argument("command", choices=["inspect", "plan", "import"])
parser.add_argument("--yes", action="store_true", help="Required for SQL import")
args = parser.parse_args()
if args.command=="plan" and not args.all_years:parser.error("plan için --all-years gerekli")
if args.command == "import" and not args.yes:
    parser.error("SQL kaydı için import --yes gerekir")
if args.command != "import" and args.yes:
    parser.error("--yes yalnız import ile kullanılabilir")

os.chdir(Path(__file__).resolve().parent.parent)
env = os.environ.copy()
command = [args.command] + (["--yes"] if args.yes else [])
if args.all_years:
    command.insert(0, "catalog")
if args.command in ["import","plan"]:
    config = json.loads(subprocess.check_output(
        ["docker", "compose", "config", "--format", "json"], text=True))
    password = config["services"]["db"]["environment"]["POSTGRES_PASSWORD"]
    quoted = '"' + password.replace('"', '""') + '"'
    host, port = ("db", 5432) if args.docker else ("localhost", 54329)
    env["HOTMIGRATOR_DB"] = (
        f"Host={host};Port={port};Database=hotmigrator;Username=hotmigrator;Password=" + quoted)

prepared=None
if args.docker and args.all_years and args.command=='import':
    compose=['docker','compose','exec','-T','db']
    existing=subprocess.check_output(compose+['psql','-U','hotmigrator','-d','hotmigrator','-At','-c',"SELECT to_regclass('public.catalog_variants') IS NOT NULL"],text=True).strip()
    if existing=='t':
        import sys
        prepared=json.loads(subprocess.check_output([sys.executable,'scripts/backup-catalog.py'],text=True))['directory']
        env['HOTMIGRATOR_PREPARED_BACKUP']='/catalog-backup'
if args.docker:
    executable = "docker"
    argv = ["docker", "compose", "run", "--rm", "-T"]
    if args.command in ["import","plan"]:
        argv += ["-e", "HOTMIGRATOR_DB"]
    if prepared:
        argv += ['-e','HOTMIGRATOR_PREPARED_BACKUP','--volume',prepared+':/catalog-backup:ro']
        if hasattr(os,'getuid'):argv += ['--user',f'{os.getuid()}:{os.getgid()}']
    argv += ["cli"] + command
else:
    executable = env.get("DOTNET_CMD", "dotnet")
    argv = [executable, "run", "--project", "src/HotMigrator.Cli", "--"] + command
os.execvpe(executable, argv, env)
