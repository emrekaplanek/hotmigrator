#!/usr/bin/env python3
"""Create a local password only when neither .env nor its default DB volume exists."""
import os
from pathlib import Path
import secrets
import subprocess

root = Path(__file__).resolve().parent.parent
os.chdir(root)
target = root / ".env"
if target.exists():
    print("Mevcut .env korundu; parola değiştirilmedi.")
    raise SystemExit(0)

# This repository documents the default Compose project name: hotmigrator.
# Refuse to invent a password for an already initialized database.
volumes = subprocess.check_output(
    ["docker", "volume", "ls", "--format", "{{.Name}}"], text=True).splitlines()
if "hotmigrator_catalog-data" in volumes:
    raise SystemExit(
        "Mevcut hotmigrator_catalog-data volume'u var fakat .env yok. "
        "Önce bu veritabanının mevcut parolasını güvenli biçimde yapılandırın; "
        "yeni parola oluşturulmadı.")

template = (root / ".env.example").read_text(encoding="utf-8")
placeholder = "replace-with-local-password"
if placeholder not in template:
    raise SystemExit(".env.example parola yer tutucusu beklenen biçimde değil.")
content = template.replace(placeholder, secrets.token_hex(32))
fd = os.open(target, os.O_WRONLY | os.O_CREAT | os.O_EXCL, 0o600)
with os.fdopen(fd, "w", encoding="utf-8") as output:
    output.write(content)
print(".env güçlü yerel parolayla oluşturuldu; parola gösterilmedi.")
