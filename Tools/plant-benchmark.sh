#!/bin/bash
# Each player starts with a fresh, running game. Reverse the order
# for the second pair to balance the effect of other work on the machine.
set -euo pipefail
cd "$(dirname "$0")/.."
scenario=PortAzure
defaultOut="$PWD/Build/PlantComparison"
if [[ ${1:-} == --surfaces ]];then
    scenario=Surfaces
    defaultOut="$PWD/Build/Surfaces/Eastbank"
    shift
elif [[ ${1:-} == --eastbank ]];then
    scenario=Eastbank
    defaultOut="$PWD/Build/EastbankComparison"
    shift
fi
player="${1:-Build/Fusion-Master/Tidehaven.app}/Contents/MacOS/Tidehaven"
out="${2:-$defaultOut}"
mkdir -p "$out/Measurements"
out="$(cd "$out" && pwd)"
for pass in 1 2;do
    order="Before After"
    if [[ $pass == 2 ]];then order="After Before";fi
    for version in $order;do
        tmp="$(mktemp -d "$out/capture.XXXXXX")"
        log="$tmp/flight.log"
        args=(-plantQA)
        if [[ $scenario != PortAzure ]];then args+=(-havenDense);fi
        if [[ $scenario == Surfaces ]];then
            args+=(-surfaceQA)
            if [[ $version == Before ]];then args+=(-originalSurfaces);fi
        elif [[ $version == Before ]];then
            args+=(-originalPlants)
        fi
        TMPDIR="$tmp/" "$player" -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -logFile "$log" "${args[@]}" >"$tmp/launch.log" 2>&1
        grep '^PlantQA' "$log"
        grep -q "^PlantQA finished $version" "$log"
        if grep -E 'Exception:|ERROR:|Shader error|simulation did not advance' "$log";then exit 1;fi
        dir="$tmp/studio.harborworks.tidehaven/PlantQA"
        if [[ $pass == 1 ]];then cp "$dir"/*.png "$out/";fi
        for f in "$dir"/*.txt;do cp "$f" "$out/Measurements/$pass-$(basename "$f")";done
        grep -E '^PlantQA (Eastbank |Port Azure |.* fps=)' "$log" > "$out/Measurements/$pass-$version.log"
    done
done
python3 Tools/plant-report.py "$out" "$scenario"
