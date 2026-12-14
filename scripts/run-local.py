#!/usr/bin/env python3
"""Run the desktop app with the local Compose password, without printing it."""
import json
import os
from pathlib import Path
import subprocess

root = Path(__file__).resolve().parent.parent
os.chdir(root)
# Let Compose interpret .env quoting and interpolation; never print its config.
config = json.loads(subprocess.check_output(
    ["docker", "compose", "config", "--format", "json"], text=True))
password = config["services"]["db"]["environment"]["POSTGRES_PASSWORD"]
quoted_password = '"' + password.replace('"', '""') + '"'
env = os.environ.copy()
env["HOTMIGRATOR_DB"] = (
    "Host=localhost;Port=54329;Database=hotmigrator;"
    "Username=hotmigrator;Password=" + quoted_password)
print("Yerel SQL hedefi: localhost:54329 / hotmigrator", flush=True)
dotnet = env.get("DOTNET_CMD", "dotnet")
os.execvpe(dotnet, [dotnet, "run", "--project", "src/HotMigrator"], env)
