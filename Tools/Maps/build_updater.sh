#!/bin/bash
# Produce a native console helper for this Mac. No Python install is required on the player's machine.
set -euo pipefail
cd "$(dirname "$0")/../.."
work="$PWD/Build/inputs/ParisUpdater"
mkdir -p "$work"
tracks="$PWD/Build/inputs/ParisRail/tracks.geojson"
if [[ ! -s "$tracks" ]]; then
    mkdir -p "$(dirname "$tracks")"
    curl -fsSL --user-agent "Tidehaven local map viewer/1.0" --max-time 120 https://api.trainnomade.fr/donnees/v1/traces-ferroviaires.geojson -o "$tracks.part"
    mv "$tracks.part" "$tracks"
fi
signature="$(shasum Tools/Maps/taxi_zones.json Tools/Maps/*.py Tools/Maps/*.txt Tools/Maps/build_updater.sh Tools/Maps/paris_corridors.json Tools/Maps/toei_stations.json "$tracks" | shasum)"
if [[ -x "$work/bin/ParisData" && -f "$work/built" && "$(cat "$work/built")" == "$signature" ]]; then exit 0; fi
if [[ ! -x "$work/env/bin/python" ]]; then
    python3.12 -m venv "$work/env"
fi
if [[ ! -f "$work/deps" || Tools/Maps/updater-requirements.txt -nt "$work/deps" || Tools/Maps/requirements.txt -nt "$work/deps" ]]; then
    "$work/env/bin/python" -m pip install -r Tools/Maps/updater-requirements.txt
    touch "$work/deps"
fi
"$work/env/bin/python" -m PyInstaller --noconfirm --clean --onefile --name ParisData \
    --distpath "$work/bin" --workpath "$work/obj" --specpath "$work" \
    --add-data "$PWD/Tools/Maps/taxi_zones.json:." --add-data "$PWD/Tools/Maps/toei_stations.json:." --add-data "$tracks:." --add-data "$PWD/Tools/Maps/paris_corridors.json:." \
    --hidden-import pyarrow._s3fs --hidden-import pyarrow._parquet --collect-submodules osmium --collect-all holidays --collect-all rasterio --collect-data pyproj --exclude-module tkinter --exclude-module pytest \
    "$PWD/Tools/Maps/live_update.py"
"$work/bin/ParisData" --help >/dev/null
echo "$signature" > "$work/built"
