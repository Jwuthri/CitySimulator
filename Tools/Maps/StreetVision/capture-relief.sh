#!/bin/bash
# Generate only from saved predictions. No model calls or changes to the normal map.
set -euo pipefail
cd "$(dirname "$0")/../../.."
S="$PWD/Tools/Maps/StreetVision"
T="$PWD/Build/StreetVision/Relief"
P="$PWD/Build/inputs/LiveAtlas/venv/bin/python"
export PYTHONPATH="$PWD/Build/inputs/StreetVision/lib:$S"
app=Build/Fusion-Master/Tidehaven.app
assembly="$app/Contents/Resources/Data/Managed/Assembly-CSharp.dll"
gate=Build/.tidehaven-exclusive.lock
editor=Build/.tidehaven-editor.lock
release() {
    for f in "$editor" "$gate"; do
        if [[ -f "$f" && $(cat "$f") == "$$" ]]; then unlink "$f"; fi
    done
}
trap release EXIT
mkdir -p "$T"
# Wait on the gate without constantly spawning lock processes while other surveys run.
"$P" - "$gate" "$$" <<'WAIT'
import os,sys,subprocess,time
path,pid=sys.argv[1:]
probe=0
while True:
    if not os.path.exists(path) or time.monotonic()>=probe:
        if subprocess.call(["/usr/bin/shlock","-p",pid,"-f",path])==0:
            break
        probe=time.monotonic()+5
    time.sleep(.02)
WAIT
if [[ "${1:-}" != "--no-build" ]]; then
    ./Tools/mac.sh build > "$T/build.log" 2>&1
fi
until /usr/bin/shlock -p "$$" -f "$editor"; do sleep 1; done
codesign --verify "$app"
grep -aq 'BuildRelief' "$assembly"
shasum -a 256 "$assembly" > "$T/assembly.sha256"
"$P" "$S/relief.py" prepare
for name in $(cat "$T/variants.txt"); do
    d="$T/$name"
    echo "Capturing $name at $(date)"
    ./Tools/mac.sh play --no-build --foreground -atlasQA -streetVisionQA -streetVisionTrial \
        -screen-fullscreen 0 -screen-width 1440 -screen-height 960 -logFile "$d/player.log" > "$d/launch.log" 2>&1
    grep -F 'StreetVision trial ' "$d/player.log"
    grep -F 'StreetVision survey finished' "$d/player.log"
    shasum -a 256 -c "$T/assembly.sha256"
done
release
"$P" "$S/relief.py" gallery
