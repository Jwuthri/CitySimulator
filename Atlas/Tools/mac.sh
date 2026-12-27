#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/.."
output="Build/Atlas-0.3.3"
mkdir -p "$output"
version="$(awk '/^m_EditorVersion:/{print $2}' ProjectSettings/ProjectVersion.txt)"
editor="${UNITY_EDITOR:-/Applications/Unity/Hub/Editor/$version/Unity.app/Contents/MacOS/Unity}"
player="$output/Tidehaven.app/Contents/MacOS/Tidehaven"
run_editor() {
    local log="$PWD/Build/$1.log"
    if ! "$editor" -batchmode -quit -nographics -projectPath "$PWD" -executeMethod "$2" "${@:3}" -logFile "$log"; then
        tail -n 80 "$log"
        return 1
    fi
    if grep -E 'Shader error|error CS|^Exception|simulation check failed' "$log"; then return 1; fi
}
case "${1:-build}" in
    test)
        run_editor checks Ship.Verify
        grep 'Haven ECS\|checks passed' Build/checks.log ;;
    scale)
        run_editor scale Haven.ScaleChecks.Run --burst-force-sync-compilation
        grep 'Haven scale' Build/scale.log ;;
    build)
        run_editor unity Ship.Mac
        grep 'Build Finished' Build/unity.log ;;
    selection)
        "$player" -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -logFile "$PWD/$output/selection.log" -selectionQA
        grep '^Pick' "$output/selection.log"
        if grep -E 'Exception:|ERROR:|failed|unsupported' "$output/selection.log"; then exit 1; fi
        grep -q 'Pick flight finished' "$output/selection.log" ;;
    maps)
        "$player" -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -logFile "$PWD/$output/atlas.log" -atlasQA
        grep '^Atlas' "$output/atlas.log"
        if grep -E 'Exception:|ERROR:|failed|unsupported' "$output/atlas.log"; then exit 1; fi
        grep -q 'Atlas finished' "$output/atlas.log" ;;
    smoke)
        "$player" -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -logFile "$PWD/$output/player.log" -havenQA "${@:2}"
        grep '^QA' "$output/player.log"
        if grep -E 'Exception:|ERROR:|failed|unsupported' "$output/player.log"; then exit 1; fi
        grep -q 'QA finished' "$output/player.log"
        cp Tools/tour.html "$output/Tour.html" ;;
    dense)
        "$player" -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -logFile "$PWD/$output/dense.log" -havenDense
        grep '^Dense ' "$output/dense.log"
        if grep -E 'Exception:|ERROR:|failed|unsupported' "$output/dense.log"; then exit 1; fi
        grep -q 'Dense flight finished' "$output/dense.log" ;;
    play)
        open -n "$output/Tidehaven.app" ;;
    *)
        echo "Usage: $0 {test|scale|build|smoke|maps|dense|play}" >&2
        exit 2 ;;
esac
