#!/bin/bash
# Replay the Mac release checks one at a time, keeping profile runs separate.
set -euo pipefail
cd "$(dirname "$0")/.."
for step in test scale build wings lots flow junction street smoke maps plants dense events calendar stress crowd camera 1000k;do
    ./Tools/mac.sh "$step"
done
python3 Tools/fusion-report.py
