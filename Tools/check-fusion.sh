#!/bin/bash
# Replay the Mac release checks one at a time, keeping profile runs separate.
set -euo pipefail
cd "$(dirname "$0")/.."
# Keep the editor results for this run. Another editor test can replace
# Build/checks.log while the player checks are running.
logs=Build/Fusion-Master/release-logs
mkdir -p "$logs"
for step in test scale build;do
    ./Tools/mac.sh "$step" | tee "$logs/$step.log"
done
for step in wings lots flow junction street smoke maps plants dense events calendar stress crowd camera 1000k;do
    ./Tools/mac.sh "$step"
done
python3 Tools/fusion-report.py --editor-logs "$logs"
