#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/.."

if [[ "${1:-}" == "--refresh-transit" ]]; then
    python=python3
    if [[ -x Build/ParisImport/env/bin/python ]]; then
        python=Build/ParisImport/env/bin/python
    fi
    "$python" Tools/Maps/live_transit.py
    "$python" Tools/Maps/live_trains.py
    ./Tools/mac.sh build
elif [[ ! -x Build/Fusion-Master/Tidehaven.app/Contents/MacOS/Tidehaven ]]; then
    ./Tools/mac.sh build
fi
exec ./Tools/mac.sh play --no-build --foreground -liveParis -screen-fullscreen 0 -screen-width 1600 -screen-height 960
