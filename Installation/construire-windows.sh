#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."

dotnet="${ATINOX_DOTNET:-dotnet}"
dist="$PWD/dist"
staging="$(mktemp -d)"
trap 'rm -rf -- "$staging"' EXIT
mkdir -p "$dist"

"$dotnet" publish Bureau/Bureau.csproj --configuration Release --runtime win-x64 \
  --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true \
  -p:DebugType=none --output "$staging/bureau"
"$dotnet" publish Serveur/Serveur.csproj --configuration Release --runtime win-x64 \
  --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true \
  -p:DebugType=none --output "$staging/serveur"

mkdir "$staging/Atinox"
cp "$staging/bureau/Atinox.exe" "$staging/serveur/Atinox.Serveur.exe" "$staging/Atinox/"
cp Installation/Installer-Atinox.cmd Installation/Installation.ps1 README.md "$staging/Atinox/"
python3 - "$staging/Atinox" <<'PY'
from pathlib import Path
import sys

folder = Path(sys.argv[1])
for script in folder.glob("*"):
    if script.suffix in (".ps1", ".cmd"):
        payload = script.read_text(encoding="utf-8")
        encoding = "utf-8-sig" if script.suffix == ".ps1" else "ascii"
        script.write_bytes(payload.replace("\n", "\r\n").encode(encoding))
PY
(cd "$staging" && zip -q -r "$staging/Atinox-Windows-x64.zip" Atinox)
mv "$staging/Atinox-Windows-x64.zip" "$dist/"
