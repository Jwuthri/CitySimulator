#!/bin/bash
# Replay both council calendars or take a month-end sample in each dense city.
# Use the current signed player. Build separately with ./Tools/mac.sh build.
set -euo pipefail
cd "$(dirname "$0")/.."
out="$PWD/Build/Charter"
mkdir -p "$out"
codesign --verify Build/Fusion-Master/Tidehaven.app
play_check() {
    local log="$out/$1.log" width="$2" height="$3"
    shift 3
    ./Tools/mac.sh play --no-build --foreground -screen-fullscreen 0 \
        -screen-width "$width" -screen-height "$height" -logFile "$log" "$@" >/dev/null
    if grep -E 'Charter FAIL|Exception:|Native Crash Reporting|Shader error|ERROR:|^Layout ' "$log" | grep -v '^Layout page'; then
        return 1
    fi
}
campaign() {
    local log="$out/current-$1.log"
    play_check "current-$1" "$1" "$2" -havenQA -charterQA -wholeCharter "${@:3}"
    grep -q '^Charter PASS selected election calendar' "$log"
    grep -q '^Charter PASS final report reload' "$log"
    grep -q '^Charter finished' "$log"
    grep -c '^Charter PASS' "$log"
    grep '^Charter day .* stage 7 ' "$log"
}
scale() {
    local count log
    for count in "$@"; do
        log="$out/month-$count.log"
        play_check "month-$count" 1600 960 -havenDense "-haven$count" -charterScale
        grep '^Scale ' "$log"
        grep -q '^Scale review .* exact ward and income totals' "$log"
        grep -q '^Scale overnight ' "$log"
        grep -q '^Scale finished' "$log"
    done
}
case "${1:-all}" in
    all) campaign 1280 720; campaign 1600 960 -earlyVote; scale 250 500 1000 ;;
    campaign) campaign 1280 720; campaign 1600 960 -earlyVote ;;
    scale) scale 250 500 1000 ;;
    250|500|1000) scale "$1" ;;
    *) echo 'Usage: ./Tools/check-charter.sh [all|campaign|scale|250|500|1000]' >&2; exit 2 ;;
esac
