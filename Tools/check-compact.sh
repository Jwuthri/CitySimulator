#!/bin/bash
# Supplement check-fusion with the optional campaign, live feeds and long-run checks.
set -euo pipefail
cd "$(dirname "$0")/.."
app=Build/Fusion-Master/Tidehaven.app
out="$PWD/Build/Phase30"
mkdir -p "$out"
codesign --verify "$app"
stamp() {
    shasum -a 256 "$app/Contents/Resources/Data/Managed/Assembly-CSharp.dll"
}
check_player() {
    local log="$out/$1.log" expected="$2"
    echo "Running $1"
    stamp >"$out/$1.sha256"
    shift 2
    ./Tools/mac.sh play --no-build --foreground -screen-fullscreen 0 -screen-width 1600 \
        -screen-height 960 -logFile "$log" "$@" >/dev/null
    stamp >"${log%.log}-end.sha256"
    if ! cmp -s "${log%.log}.sha256" "${log%.log}-end.sha256"; then
        echo "The installed build changed during $log. Use its launch digest when reporting results." >&2
    fi
    if grep -E 'Exception:|Native Crash Reporting|Shader error|Metal: Error|ERROR:|QA failed|FAIL|Works failed|^Layout ' "$log" | grep -v '^Layout page'; then
        return 1
    fi
    grep -E "^$expected" "$log"
}
case "${1:-all}" in
    campaign)
        check_player compact 'Compact finished' -havenDense -havenCompact
        grep -E '^Compact shelters day 90 residents [1-9]' "$out/compact.log"
        grep '^Compact shelters day 94 residents 0' "$out/compact.log"
        check_player works 'Works finished failures=0' -havenQA -worksDeskQA
        check_player housing 'Housing finished' -havenQA -housingQA
        check_player lodging 'Lodging checks passed' -havenDense -haven1000 -charterScale -lodgingQA ;;
    live)
        check_player amsterdam 'World QA passed · Amsterdam' -liveParisQA -liveMapTest 12
        check_player places 'Place QA finished' -liveParisQA -placeQA
        grep -i '^Place QA · ams rijksmuseum' "$out/places.log"
        check_player paris 'Paris perf finished' -liveParisQA -parisPerf
        [[ $(grep -c '^Paris perf scene=' "$out/paris.log") == 7 ]] ;;
    saves)
        check_player saves 'Scale finished' -havenDense -haven1000 -charterScale -throughDay -midnightDays 3 -scaleSaves
        grep '^Scale saves passed' "$out/saves.log" ;;
    year)
        check_player year 'Scale finished' -havenDense -haven1000 -charterScale -throughDay -midnightDays 365
        python3 Tools/decade-report.py "$out/year.log" --days 365 ;;
    decade)
        check_player decade 'Scale finished' -havenDense -haven1000 -charterScale -throughDay -midnightDays 3650 -scaleSaves
        python3 Tools/decade-report.py "$out/decade.log" --days 3650 --require-saves ;;
    all) for step in campaign live saves year; do ./Tools/check-compact.sh "$step"; done ;;
    *) echo 'Usage: ./Tools/check-compact.sh [all|campaign|live|saves|year|decade]' >&2; exit 2 ;;
esac
