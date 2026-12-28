#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/.."
# Reuse a running agent city so launching twice cannot create competing saves.
if pid=$(PYTHONPATH=Tools/Experiments python3 -c 'from citysim import LiveCity; print(LiveCity.controllers()[0])' 2>/dev/null); then
    echo "Agent player already open (PID $pid)."
    exit 0
fi
app=Build/Fusion-Agent/Tidehaven.app
if [[ ! -d "$app" ]]; then
    app=Build/Fusion-Master/Tidehaven.app
    if [[ ! -d "$app" ]]; then Tools/mac.sh build; fi
fi
open -n "$app" --args -liveControl -screen-fullscreen 0 -screen-width 1440 -screen-height 900 -logFile "$PWD/Build/agent-player.log"
