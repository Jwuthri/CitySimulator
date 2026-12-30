#!/bin/bash
# Benchmark the current signed player, one window at a time. Build with ./Tools/mac.sh build.
set -euo pipefail
cd "$(dirname "$0")/.."
out="$PWD/Build/Midnight"
case "${1:-all}" in decade|lodging) out="$PWD/Build/Phase22" ;; year|saves|phase21) out="$PWD/Build/Phase21" ;; esac
mkdir -p "$out/Paris"
codesign --verify Build/Fusion-Master/Tidehaven.app

measure() {
    local log="$out/$1.log" done_line="$2"
    shift 2
    local status=0
    ./Tools/mac.sh play --no-build --foreground -screen-fullscreen 0 \
        -screen-width 1600 -screen-height 960 -logFile "$log" "$@" >/dev/null || status=$?
    if grep -E 'Exception:|Native Crash Reporting|Shader error|Metal: Error|ERROR:|Live Paris QA failed' "$log"; then
        return 1
    fi
    [[ $status == 0 ]] || return "$status"
    grep -E '^Night (summary|verified|daylight)|^Paris perf|^Calendar |^Scale (auto|manual|reload|saves)|^Lodging ' "$log"
    grep -q "^$done_line" "$log"
}
run_city() {
    local mode="$1" days="$2"
    shift 2
    [[ $days =~ ^[1-9][0-9]*$ ]] || exit 2
    measure "$mode-$days" 'Scale finished' -havenDense -haven1000 -charterScale -midnightDays "$days" "$@"
    grep -q "^Night summary .* days $days " "$out/$mode-$days.log"
}
run_paris() {
    measure Paris/perf 'Paris perf finished' -liveParisQA -parisPerf
    [[ $(grep -c '^Paris perf scene=' "$out/Paris/perf.log") == 7 ]]
}
case "${1:-all}" in
    phase21)
        run_city year 365 -throughDay
        run_city saves 3 -throughDay -scaleSaves
        grep -q '^Scale saves passed' "$out/saves-3.log"
        measure calendar 'Calendar finished' -havenDense -havenCalendar
        run_paris ;;
    decade) run_city decade 3650 -throughDay
        python3 Tools/decade-report.py "$out/decade-3650.log" ;;
    lodging) measure lodging 'Lodging checks passed' -havenDense -haven1000 -charterScale -lodgingQA ;;
    year) run_city year 365 -throughDay ;;
    saves) run_city saves 3 -throughDay -scaleSaves
        grep -q '^Scale saves passed' "$out/saves-3.log" ;;
    all) run_city city "${2:-120}" -throughDay; run_paris ;;
    city) run_city city "${2:-120}" -throughDay ;;
    nights) run_city nights "${2:-35}" ;;
    calendar) measure calendar 'Calendar finished' -havenDense -havenCalendar ;;
    paris) run_paris ;;
    *) echo "Usage: $0 [all|city|nights|calendar|paris|year|saves|phase21|decade|lodging] [days]" >&2; exit 2 ;;
esac
