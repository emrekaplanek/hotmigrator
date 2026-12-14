#!/usr/bin/env python3
"""Run tests against the dedicated local Compose test database, never the app DB."""
import json
import os
from pathlib import Path
import subprocess

root = Path(__file__).resolve().parent.parent
os.chdir(root)
config = json.loads(subprocess.check_output(
    ["docker", "compose", "config", "--format", "json"], text=True))
password = config["services"]["db"]["environment"]["POSTGRES_PASSWORD"]
quoted_password = '"' + password.replace('"', '""') + '"'
compose = ["docker", "compose", "exec", "-T", "db"]
exists = subprocess.check_output(compose + [
    "psql", "-U", "hotmigrator", "-d", "postgres", "-At", "-v", "ON_ERROR_STOP=1",
    "-c", "SELECT 1 FROM pg_database WHERE datname = 'hotmigrator_test'"],
    text=True).strip()
if exists != "1":
    subprocess.run(compose + ["createdb", "-U", "hotmigrator", "hotmigrator_test"],
                   check=True)
env = os.environ.copy()
env["HOTMIGRATOR_TEST_DB"] = (
    "Host=localhost;Port=54329;Database=hotmigrator_test;"
    "Username=hotmigrator;Password=" + quoted_password)
print("SQL test hedefi: localhost:54329 / hotmigrator_test (veriler korunur)", flush=True)
dotnet = env.get("DOTNET_CMD", "dotnet")
os.execvpe(dotnet, [dotnet, "test", "tests/HotMigrator.Tests"], env)
