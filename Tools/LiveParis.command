#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/.."

if [[ ! -x Build/Fusion-Master/Tidehaven.app/Contents/MacOS/Tidehaven ]]; then
    ./Tools/mac.sh build
fi
if [[ "${1:-}" == "--refresh-transit" ]]; then
    set -- -refreshParisTransit
else
    set --
fi
exec ./Tools/mac.sh play --no-build --foreground -liveParis -screen-fullscreen 0 -screen-width 1600 -screen-height 960 "$@"
