#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"
export PATH="$HOME/.pyenv/shims:/opt/homebrew/bin:/usr/local/bin:$PATH"
url="http://127.0.0.1:8765/"
if curl --max-time 5 -fs "$url" | grep 'Tidehaven transit' >/dev/null; then
    exec open "$url"
fi
if [[ -x ../../Build/Research/idfm/venv/bin/python3 ]]; then
    export PATH="$PWD/../../Build/Research/idfm/venv/bin:$PATH"
elif [[ -x .venv/bin/python3 ]]; then
    export PATH="$PWD/.venv/bin:$PATH"
fi
if ! python3 -c 'import sys,numpy; assert sys.version_info >= (3, 11)' 2>/dev/null; then
    echo "Install Python 3.11+ and NumPy following Tools/Experiments/TRANSIT.md."
    exit 1
fi
if [[ ! -f ../../Build/Research/idfm/network/manifest.json ]]; then
    if [[ ! -f ../../Build/Research/idfm/feed.zip ]]; then
        echo "Downloading Île-de-France Mobilités schedules..."
        python3 -m citysim.gtfs fetch
    fi
    echo "Compiling regional schedules..."
    python3 -m citysim.gtfs import
fi
exec python3 -m citysim.gtfs serve --open
