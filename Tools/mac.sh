#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/.."
mkdir -p Build/Fusion-Concourse
version="$(awk '/^m_EditorVersion:/{print $2}' ProjectSettings/ProjectVersion.txt)"
editor="${UNITY_EDITOR:-/Applications/Unity/Hub/Editor/$version/Unity.app/Contents/MacOS/Unity}"
player="Build/Fusion-Concourse/Tidehaven.app/Contents/MacOS/Tidehaven"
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
    wings)
        "$player" -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -logFile "$PWD/Build/Fusion-Concourse/wings.log" -havenWings
        grep -E 'QA |Wing test failed' Build/Fusion-Concourse/wings.log
        if grep -E 'Exception:|ERROR:|failed|unsupported' Build/Fusion-Concourse/wings.log; then exit 1; fi
        grep -q 'QA wing flight finished' Build/Fusion-Concourse/wings.log ;;
    street)
        shift
        log="$PWD/Build/Fusion-Concourse/street.log"
        "$player" -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -logFile "$log" -streetQA "$@"
        grep '^Pace ' "$log"
        if grep -E 'Exception:|ERROR:|failed|unsupported' "$log"; then exit 1; fi
        grep -q 'Pace finished' "$log" ;;
    lots)
        "$player" -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -logFile "$PWD/Build/Fusion-Concourse/lot.log" -havenLots
        grep -E 'QA lot|QA wing|QA site|QA parking|Lot test failed' Build/Fusion-Concourse/lot.log
        if grep -E 'Exception:|ERROR:|failed|unsupported' Build/Fusion-Concourse/lot.log; then exit 1; fi
        grep -q 'QA parking search finished' Build/Fusion-Concourse/lot.log
        grep -q 'QA parking finished' Build/Fusion-Concourse/lot.log
        grep -q 'QA site painter finished' Build/Fusion-Concourse/lot.log
        grep -q 'QA wing designer finished' Build/Fusion-Concourse/lot.log
        grep -q 'QA lot flight finished' Build/Fusion-Concourse/lot.log ;;
    maps)
        "$player" -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -logFile "$PWD/Build/Fusion-Concourse/atlas.log" -atlasQA
        grep '^Atlas' Build/Fusion-Concourse/atlas.log
        if grep -E 'Exception:|ERROR:|failed|unsupported' Build/Fusion-Concourse/atlas.log; then exit 1; fi
        grep -q 'Atlas finished' Build/Fusion-Concourse/atlas.log ;;
    smoke)
        "$player" -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -logFile "$PWD/Build/Fusion-Concourse/player.log" -havenQA "${@:2}"
        grep '^QA' Build/Fusion-Concourse/player.log
        if grep -E 'Exception:|ERROR:|failed|unsupported' Build/Fusion-Concourse/player.log; then exit 1; fi
        grep -q 'QA finished' Build/Fusion-Concourse/player.log
        cp Tools/tour.html Build/Fusion-Concourse/Tour.html ;;
    dense)
        "$player" -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -logFile "$PWD/Build/Fusion-Concourse/dense.log" -havenDense
        grep '^Dense ' Build/Fusion-Concourse/dense.log
        if grep -E 'Exception:|ERROR:|failed|unsupported' Build/Fusion-Concourse/dense.log; then exit 1; fi
        grep -q 'Dense flight finished' Build/Fusion-Concourse/dense.log ;;
    play)
        open -n Build/Fusion-Concourse/Tidehaven.app ;;
    *)
        echo "Usage: $0 {test|scale|build|wings|street|lots|smoke|maps|dense|play}" >&2
        exit 2 ;;
esac
