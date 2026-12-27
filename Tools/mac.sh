#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/.."
mkdir -p Build/Fusion-Link
version="$(awk '/^m_EditorVersion:/{print $2}' ProjectSettings/ProjectVersion.txt)"
editor="${UNITY_EDITOR:-/Applications/Unity/Hub/Editor/$version/Unity.app/Contents/MacOS/Unity}"
player="Build/Fusion-Link/Tidehaven.app/Contents/MacOS/Tidehaven"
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
    lots)
        "$player" -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -logFile "$PWD/Build/Fusion-Link/lot.log" -havenLots
        grep -E 'QA lot|QA wing|Lot test failed' Build/Fusion-Link/lot.log
        if grep -E 'Exception:|ERROR:|failed|unsupported' Build/Fusion-Link/lot.log; then exit 1; fi
        grep -q 'QA wing designer finished' Build/Fusion-Link/lot.log
        grep -q 'QA lot flight finished' Build/Fusion-Link/lot.log ;;
    maps)
        "$player" -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -logFile "$PWD/Build/Fusion-Link/atlas.log" -atlasQA
        grep '^Atlas' Build/Fusion-Link/atlas.log
        if grep -E 'Exception:|ERROR:|failed|unsupported' Build/Fusion-Link/atlas.log; then exit 1; fi
        grep -q 'Atlas finished' Build/Fusion-Link/atlas.log ;;
    smoke)
        "$player" -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -logFile "$PWD/Build/Fusion-Link/player.log" -havenQA "${@:2}"
        grep '^QA' Build/Fusion-Link/player.log
        if grep -E 'Exception:|ERROR:|failed|unsupported' Build/Fusion-Link/player.log; then exit 1; fi
        grep -q 'QA finished' Build/Fusion-Link/player.log
        cp Tools/tour.html Build/Fusion-Link/Tour.html ;;
    dense)
        "$player" -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -logFile "$PWD/Build/Fusion-Link/dense.log" -havenDense
        grep '^Dense ' Build/Fusion-Link/dense.log
        if grep -E 'Exception:|ERROR:|failed|unsupported' Build/Fusion-Link/dense.log; then exit 1; fi
        grep -q 'Dense flight finished' Build/Fusion-Link/dense.log ;;
    play)
        open -n Build/Fusion-Link/Tidehaven.app ;;
    *)
        echo "Usage: $0 {test|scale|build|lots|smoke|maps|dense|play}" >&2
        exit 2 ;;
esac
