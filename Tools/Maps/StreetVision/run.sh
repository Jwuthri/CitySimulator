#!/bin/bash
# Reproduce the blind Paris survey with the local Splash model, then capture the one Mac player.
set -euo pipefail
cd "$(dirname "$0")/../../.."
scripts="$PWD/Tools/Maps/StreetVision"
python="$PWD/Build/inputs/LiveAtlas/venv/bin/python"
export PYTHONPATH="$PWD/Build/inputs/StreetVision/lib:$scripts"
out="$PWD/Build/StreetVision"
model=$("$python" -c 'from infer import MODEL;print(MODEL)')
app=Build/Fusion-Master/Tidehaven.app
assembly="$app/Contents/Resources/Data/Managed/Assembly-CSharp.dll"
gate=Build/.tidehaven-exclusive.lock
editor=Build/.tidehaven-editor.lock
server=
stop_splash() {
    if [[ -n "$server" ]]; then
        kill -TERM "$server" 2>/dev/null || true
        wait "$server" || true
        server=
    fi
}
cleanup() {
    stop_splash
    for file in "$editor" "$gate" "$out/.survey.lock"; do
        if [[ -f "$file" && $(cat "$file") == "$$" ]]; then unlink "$file"; fi
    done
}
trap cleanup EXIT
mkdir -p "$out"
/usr/bin/shlock -p "$$" -f "$out/.survey.lock" || { echo 'Survey already running' >&2; exit 1; }
for stage in draw prepare project; do
    "$python" "$scripts/$stage.py" | tee "$out/$stage.log"
done
if "$python" - <<'PY'
from draw import D
import json
sites = json.loads((D/'sites.json').read_text())
raise SystemExit(0 if any(not (D/'predictions'/(s['key']+'.json')).exists() for s in sites) else 1)
PY
then
    url=http://127.0.0.1:18637/v1/models
    ready() {
        curl --noproxy '*' -fs --max-time 3 "$url" | grep -Fq "$model"
    }
    if ! ready; then
        splash serve --model "$model" --offline --host 127.0.0.1 --port 18637 --no-webui \
            --max-memory 22G --max-context 8K --gpu-share 75 --max-cache-disk 0 >"$out/server.log" 2>&1 &
        server=$!
        for ((i=0;i<120;i++)); do
            kill -0 "$server" || { tail "$out/server.log"; exit 1; }
            if ready; then break; fi
            sleep 2
        done
        ready || { echo 'Local vision server unavailable' >&2; exit 1; }
    fi
fi
"$python" "$scripts/infer.py"
stop_splash
until /usr/bin/shlock -p "$$" -f "$gate"; do sleep 2; done
until /usr/bin/shlock -p "$$" -f "$editor"; do sleep 2; done
"$python" "$scripts/emit.py"
unlink "$editor"
./Tools/mac.sh build | tee "$out/build.log"
until /usr/bin/shlock -p "$$" -f "$editor"; do sleep 2; done
codesign --verify "$app"
shasum -a 256 "$assembly" > "$out/assembly.sha256"
./Tools/mac.sh play --no-build --foreground -atlasQA -streetVisionQA \
    -screen-fullscreen 0 -screen-width 1440 -screen-height 960 -logFile "$out/player.log" >"$out/launch.log" 2>&1
shasum -a 256 -c "$out/assembly.sha256"
"$python" "$scripts/verify.py"
echo "$out/compare.html"
