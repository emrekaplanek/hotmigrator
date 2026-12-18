#!/usr/bin/env python3
"""Run headless commands on the host or in the CLI container without password arguments."""
import argparse
import json
import os
from pathlib import Path
import subprocess

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("--docker", action="store_true", help="Run the Linux CLI container")
parser.add_argument("--all-years", action="store_true", help="2010–2027: Fandom + fixed diecastDb snapshot; insert missing records only")
parser.add_argument("command", choices=["inspect", "import"])
parser.add_argument("--yes", action="store_true", help="Required for SQL import")
args = parser.parse_args()
if args.command == "import" and not args.yes:
    parser.error("SQL kaydı için import --yes gerekir")
if args.command == "inspect" and args.yes:
    parser.error("--yes yalnız import ile kullanılabilir")

os.chdir(Path(__file__).resolve().parent.parent)
env = os.environ.copy()
command = [args.command] + (["--yes"] if args.yes else [])
if args.all_years:
    command.insert(0, "catalog")
if args.command == "import":
    config = json.loads(subprocess.check_output(
        ["docker", "compose", "config", "--format", "json"], text=True))
    password = config["services"]["db"]["environment"]["POSTGRES_PASSWORD"]
    quoted = '"' + password.replace('"', '""') + '"'
    host, port = ("db", 5432) if args.docker else ("localhost", 54329)
    env["HOTMIGRATOR_DB"] = (
        f"Host={host};Port={port};Database=hotmigrator;Username=hotmigrator;Password=" + quoted)

if args.docker:
    executable = "docker"
    argv = ["docker", "compose", "run", "--rm", "-T"]
    if args.command == "import":
        argv += ["-e", "HOTMIGRATOR_DB"]
    argv += ["cli"] + command
else:
    executable = env.get("DOTNET_CMD", "dotnet")
    argv = [executable, "run", "--project", "src/HotMigrator.Cli", "--"] + command
os.execvpe(executable, argv, env)
