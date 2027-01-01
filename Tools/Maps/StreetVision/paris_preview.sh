#!/bin/bash
# Export the existing offline comparison viewer as a side-by-side preview.
set -eu
folder="$(cd "$1" && pwd)"
shift
chrome="/Applications/Google Chrome.app/Contents/MacOS/Google Chrome"
profile="$(mktemp -d -t paris-browser)"
trap 'rm -rf "$profile"' EXIT
for key in "$@"; do
    [[ "$key" =~ ^arr[0-9][0-9]-(front|street)$ ]]
    suffix=""
    option=""
    if [[ "${FIRST_SURVEY:-0}" == 1 ]]; then suffix="-revision"; option="&first"; fi
    path="$folder/$key$suffix.png"
    "$chrome" --headless --disable-gpu --disable-background-networking --no-first-run \
        --no-default-browser-check --disable-extensions --user-data-dir="$profile" \
        --window-size=1808,432 --force-device-scale-factor=1 --hide-scrollbars \
        --virtual-time-budget=1500 --screenshot="$path" "file://$folder/compare.html?view=$key&paper$option" \
        >"$profile/browser.log" 2>&1 &
    pid=$!
    for step in {1..120}; do
        if grep -q 'bytes written' "$profile/browser.log" || ! kill -0 "$pid" 2>/dev/null; then break; fi
        sleep .15
    done
    if ps -p "$pid" -o command= | grep -q -- "--user-data-dir=$profile"; then kill -TERM "$pid" || true; fi
    wait "$pid" || true
    test -s "$path"
    echo "$path"
done
