#!/bin/bash
# Use the regular player and opt into the review through a launch argument.
set -euo pipefail
cd "$(dirname "$0")/../.."
output="$PWD/Build/Paris-Comparison"
mkdir -p "$output"
echo '8aa6a21af1f12e905d197c05a44536d67748ad4853c002d17b496ef035337b5e  Assets/StreamingAssets/ParisComparison/lavirotte.png' | shasum -a 256 -c -
test -s Assets/StreamingAssets/ParisComparison/camera.txt
case "${1:-}" in
    --prepare-only) exit 0 ;;
    --play)
        exec ./Tools/mac.sh play --args -parisComparison -logFile "${TMPDIR:-/tmp}/Tidehaven-ParisComparison.log" ;;
    "") ./Tools/mac.sh build ;;
    --capture) ;;
    *) echo "Usage: $0 [--prepare-only|--play|--capture]" >&2; exit 2 ;;
esac
./Tools/mac.sh maps -parisComparison
cp Build/Fusion-Master/atlas.log "$output/atlas.log"
for model in Default Local Astra Luna Sol Haiku Sonnet Opus; do
    grep "^ParisQA detail $model " "$output/atlas.log"
done
for view in Front Street Angle Roof Entry Bays; do
    test -s "$output/${view}OpenAI.png"
    test -s "$output/${view}Claude.png"
done
for gallery in PhotoMethods OpenAI Claude AllModels Guide; do
    test -s "$output/$gallery.png"
done
echo "Comparison captures in $output"
