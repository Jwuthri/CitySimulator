#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/.."
mkdir -p Build/Fusion-Master
version="$(awk '/^m_EditorVersion:/{print $2}' ProjectSettings/ProjectVersion.txt)"
editor="${UNITY_EDITOR:-/Applications/Unity/Hub/Editor/$version/Unity.app/Contents/MacOS/Unity}"
app="Build/Fusion-Master/Tidehaven.app"
player="$app/Contents/MacOS/Tidehaven"
# The isolated benchmark owns the installed app, including foreground QA
# launches. Wait only while its runner is alive. A stopped run cannot leave
# a permanent gate. The runner invokes this script directly for each step.
wait_for_benchmark() {
    local gate="$PWD/Build/.tidehaven-exclusive.lock" owner said=
    while [[ -f "$gate" ]]; do
        read -r owner <"$gate" || break
        [[ "$owner" =~ ^[0-9]+$ && "$owner" != "$PPID" ]] || break
        kill -0 "$owner" 2>/dev/null || break
        if [[ -z "$said" ]]; then
            echo "Waiting for the isolated Tidehaven benchmark..." >&2
            said=1
        fi
        sleep 3
    done
}
wait_for_benchmark
# These commands share the Unity project, updater staging area and build logs.
# shlock also detects a stale PID after a terminated build.
case "${1:-build}" in
    build|test|economy|scale|bench|motion|shaders)
        lock="$PWD/Build/.tidehaven-editor.lock"
        if ! /usr/bin/shlock -p "$$" -f "$lock"; then
            echo "Waiting for the active Tidehaven build or editor test..." >&2
            until /usr/bin/shlock -p "$$" -f "$lock"; do sleep 2; wait_for_benchmark; done
        fi
        trap 'rm -f "$lock"' EXIT ;;
esac
run_editor() {
    local log="$PWD/Build/$1.log"
    if ! "$editor" -batchmode -quit -nographics -projectPath "$PWD" -executeMethod "$2" "${@:3}" -logFile "$log"; then
        tail -n 80 "$log"
        return 1
    fi
    if grep -E 'Shader error|error CS|^Exception|simulation check failed' "$log"; then return 1; fi
}
link_player_entry() (
    # Use the matching editor's Mac entry point and allocator overrides. Link
    # our defaults before PlayerMain so Finder and command-line launches agree.
    local source="$(dirname "$editor")/../PlaybackEngines/MacStandaloneSupport/Source/Player/MacPlayer/MacPlayerEntryPoint"
    local entry
    entry=$(mktemp "$app/Contents/MacOS/.entry.XXXXXXXX")
    trap 'rm -f "$entry"' EXIT
    xcrun clang++ -std=c++17 -O2 -arch arm64 -arch x86_64 -mmacosx-version-min=12.0 \
        "$source/Main.cpp" "$source/UnityNewDeleteOverride.cpp" Tools/MacPlayerDefaults.mm \
        "$app/Contents/Frameworks/UnityPlayer.dylib" -framework Foundation -o "$entry"
    chmod 755 "$entry"
    mv -f "$entry" "$player"
)
build_player() {
    # Ship.Mac updates the same bundle in place. Only retire old exports after success.
    ./Tools/Maps/build_updater.sh
    run_editor unity Ship.Mac
    grep -F 'Build Finished, Result: Success' Build/unity.log
    [[ -x "$player" ]]
    link_player_entry
    # Install the local data helper before the final ad-hoc signature.
    mkdir -p "$app/Contents/Helpers"
    install -m 755 Build/inputs/ParisUpdater/bin/ParisData "$app/Contents/Helpers/ParisData"
    # Finder can add metadata to generated bundles under synced Documents.
    # Remove only the attribute rejected by codesign, only in this player.
    /usr/bin/xattr -dr com.apple.FinderInfo "$app"
    codesign --force --sign - --identifier "$(plutil -extract CFBundleIdentifier raw "$app/Contents/Info.plist")" \
        --preserve-metadata=entitlements,flags "$app"
    codesign --verify "$app"
    # Unity can update the contents without changing the bundle's modification time.
    touch "$app"

    # Burst can leave an empty directory tree that Finder displays as another app.
    local symbols="${app%.app}_BurstDebugInformation_DoNotShip"
    if [[ -d "$symbols" ]]; then
        find "$symbols" -depth -type d -empty -delete
    fi

    local old id
    id=$(plutil -extract CFBundleIdentifier raw "$app/Contents/Info.plist")
    [[ "$id" == studio.harborworks.tidehaven ]] || return 0
    while IFS= read -r -d '' old; do
        [[ "$old" == "$app" || "$old" -ef "$app" || ! -x "$old/Contents/MacOS/Tidehaven" ]] && continue
        id=$(plutil -extract CFBundleIdentifier raw "$old/Contents/Info.plist" 2>/dev/null) || continue
        [[ "$id" == studio.harborworks.tidehaven ]] || continue
        echo "Removing previous Tidehaven build $old"
        rm -rf -- "$old"
    done < <(find Build -type d \( -name Assets -o -name Library -o -name Packages -o -name Research -o -name '*.app' \) \
        -prune -name Tidehaven.app -print0)
}
case "${1:-build}" in
    test)
        run_editor checks Ship.Verify
        grep 'Haven ECS\|checks passed' Build/checks.log ;;
    economy)
        run_editor economy Ship.VerifyEconomy
        grep -F 'Economy reload identical' Build/economy.log ;;
    motion)
        run_editor motion StreetMotionChecks.Verify
        grep -F 'Motion checks passed' Build/motion.log ;;
    scale)
        run_editor scale Haven.ScaleChecks.Run --burst-force-sync-compilation
        grep 'Haven scale' Build/scale.log ;;
    bench)
        # Daily cost and economy of the stress city: bench [residents] [days].
        run_editor "bench-${2:-250000}" Haven.GroupBench.Run --burst-force-sync-compilation -people "${2:-250000}" -days "${3:-32}"
        grep -E '^(Group bench|Economy day|Market day|Sector day)' "Build/bench-${2:-250000}.log" ;;
    build)
        build_player ;;
    shaders)
        # Record the pipelines that the game compiles while its city loads.
        trace="$PWD/Build/ShaderTrace"
        trap 'rm -rf -- "$trace"; rm -f "$lock"' EXIT
        run_editor trace Ship.TracePlayer
        for flight in '-havenDense -havenStreetLoad' '-havenDense -havenStreetLoad -gpuActors' '-havenDense -havenPan' \
            '-havenDense -havenSkyline' -streetQA -havenWings -havenQA '-havenQA -metroQA'; do
            echo "Recording $flight"
            # shellcheck disable=SC2086
            "$trace"/Trace.app/Contents/MacOS/* -screen-fullscreen 0 -screen-width 1600 -screen-height 960 \
                -logFile "$trace/flight.log" -traceShaders "$trace/ShaderStates.graphicsstate" $flight
            grep '^Shader states saved True' "$trace/flight.log"
        done
        cp "$trace/ShaderStates.graphicsstate" Assets/Resources/ ;;
    wings)
        "$player" -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -logFile "$PWD/Build/Fusion-Master/wings.log" -havenWings
        grep -E 'QA |Wing test failed' Build/Fusion-Master/wings.log
        if grep -E 'Native Crash Reporting|Exception:|ERROR:|failed|unsupported' Build/Fusion-Master/wings.log; then exit 1; fi
        grep -q 'QA indoor conversations' Build/Fusion-Master/wings.log
        grep -q 'QA crowd finished' Build/Fusion-Master/wings.log
        grep -q "QA life finished" Build/Fusion-Master/wings.log
        grep -q 'QA wing flight finished' Build/Fusion-Master/wings.log ;;
    plants)
        tmp="$(mktemp -d "$PWD/Build/plant.XXXXXX")"
        trap 'rm -rf -- "$tmp"' EXIT
        log="$PWD/Build/Fusion-Master/plants.log"
        TMPDIR="$tmp/" "$player" -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -logFile "$log" -plantQA
        grep '^PlantQA' "$log"
        grep -q '^PlantQA finished After' "$log"
        if grep -E 'Exception:|ERROR:|Shader error|simulation did not advance' "$log";then exit 1;fi
        cp "$tmp/studio.harborworks.tidehaven/PlantQA/"*.png Build/Fusion-Master/ ;;
    flow)
        shift
        log="$PWD/Build/Fusion-Master/flow.log"
        "$player" -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -logFile "$log" -streetQA -flowQA "$@"
        grep '^Flow ' "$log"
        if grep -E 'Native Crash Reporting|Exception:|ERROR:|failed|unsupported' "$log"; then exit 1; fi
        grep -q 'Flow finished' "$log" ;;
    junction)
        shift
        log="$PWD/Build/Fusion-Master/junction.log"
        "$player" -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -logFile "$log" -streetQA -junctionQA "$@"
        grep '^Traffic ' "$log"
        if grep -E 'Native Crash Reporting|Exception:|ERROR:|failed|unsupported' "$log"; then exit 1; fi
        grep -q 'Traffic finished' "$log" ;;
    street)
        shift
        log="$PWD/Build/Fusion-Master/street.log"
        "$player" -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -logFile "$log" -streetQA "$@"
        grep '^Pace ' "$log"
        if grep -E 'Native Crash Reporting|Exception:|ERROR:|failed|unsupported' "$log"; then exit 1; fi
        grep -q 'Pace finished' "$log" ;;
    lots)
        "$player" -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -logFile "$PWD/Build/Fusion-Master/lot.log" -havenLots
        grep -E 'QA lot|QA wing|QA site|QA parking|Lot test failed' Build/Fusion-Master/lot.log
        if grep -E 'Native Crash Reporting|Exception:|ERROR:|failed|unsupported' Build/Fusion-Master/lot.log; then exit 1; fi
        grep -q 'QA public parking' Build/Fusion-Master/lot.log
        grep -q 'QA garage ramps finished' Build/Fusion-Master/lot.log
        grep -q 'QA parking search finished' Build/Fusion-Master/lot.log
        grep -q 'QA parking finished' Build/Fusion-Master/lot.log
        grep -q 'QA site painter finished' Build/Fusion-Master/lot.log
        grep -q 'QA wing designer finished' Build/Fusion-Master/lot.log
        grep -q 'QA lot flight finished' Build/Fusion-Master/lot.log ;;
    maps)
        "$player" -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -logFile "$PWD/Build/Fusion-Master/atlas.log" -atlasQA "${@:2}"
        grep '^Atlas' Build/Fusion-Master/atlas.log
        if grep -E 'Native Crash Reporting|Exception:|ERROR:|failed|unsupported' Build/Fusion-Master/atlas.log; then exit 1; fi
        grep -q 'Atlas finished' Build/Fusion-Master/atlas.log ;;
    explore)
        shift
        log="$PWD/Build/Fusion-Master/explore.log"
        "$player" -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -logFile "$log" -havenQA -exploreQA "$@"
        grep '^Explore ' "$log"
        if grep -E 'Native Crash Reporting|Exception:|ERROR:|Shader error|Explore failed' "$log"; then exit 1; fi
        grep -q '^Explore finished' "$log" ;;
    connections)
        shift
        log="$PWD/Build/Fusion-Master/connections.log"
        "$player" -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -logFile "$log" -havenQA -connectionsQA "$@"
        grep '^Connections ' "$log"
        if grep -E 'Native Crash Reporting|Exception:|ERROR:|Shader error|Connections failed' "$log"; then exit 1; fi
        grep -q '^Connections finished' "$log" ;;
    decisions)
        shift
        log="$PWD/Build/Fusion-Master/decisions.log"
        "$player" -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -logFile "$log" -havenQA -decisionsQA "$@"
        grep '^Decisions ' "$log"
        if grep -E 'Native Crash Reporting|Exception:|ERROR:|Shader error|Decisions failed' "$log"; then exit 1; fi
        grep -q '^Decisions finished' "$log" ;;
    annual)
        shift
        log="$PWD/Build/Fusion-Master/annual.log"
        "$player" -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -logFile "$log" -havenQA -annualQA "$@"
        grep '^Review ' "$log"
        if grep -E 'Native Crash Reporting|Exception:|ERROR:|Shader error|Review failed' "$log"; then exit 1; fi
        grep -q '^Review finished 0 errors' "$log" ;;
    waterfront)
        shift
        log="$PWD/Build/Fusion-Master/waterfront.log"
        "$player" -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -logFile "$log" -havenQA -waterfrontQA "$@"
        grep '^Waterfront ' "$log"
        if grep -E 'Native Crash Reporting|Exception:|ERROR:|Shader error|Waterfront failed' "$log"; then exit 1; fi
        grep -q '^Waterfront finished 0 errors' "$log" ;;
    renewal)
        shift
        log="$PWD/Build/Fusion-Master/renewal.log"
        "$player" -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -logFile "$log" -havenQA -renewalQA "$@"
        grep '^Renewal ' "$log"
        if grep -E 'Native Crash Reporting|Exception:|ERROR:|Shader error|Renewal failed' "$log"; then exit 1; fi
        grep -q '^Renewal finished 0 errors' "$log" ;;
    survey)
        shift
        log="$PWD/Build/Fusion-Master/survey.log"
        "$player" -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -logFile "$log" -havenQA -surveyQA "$@"
        grep '^Survey ' "$log"
        if grep -E 'Native Crash Reporting|Exception:|ERROR:|Shader error|Survey failed' "$log"; then exit 1; fi
        grep -q '^Survey finished' "$log" ;;
    works)
        shift
        log="$PWD/Build/Fusion-Master/works.log"
        "$player" -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -logFile "$log" -havenQA -worksQA "$@"
        grep '^Works ' "$log"
        if grep -E 'Native Crash Reporting|Exception:|ERROR:|Shader error|Works failed' "$log"; then exit 1; fi
        grep -q '^Works finished' "$log" ;;
    garden)
        shift
        log="$PWD/Build/Fusion-Master/garden.log"
        "$player" -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -logFile "$log" -havenQA -gardenQA "$@"
        finish='Garden finished'
        for arg in "$@"; do
            if [[ "$arg" == -branchQA ]]; then finish='Branch recovery finished'; fi
        done
        grep -E '^(Garden |Branch recovery finished)' "$log"
        if grep -E 'Native Crash Reporting|Exception:|ERROR:|Shader error|Garden failed' "$log"; then exit 1; fi
        grep -Fxq "$finish" "$log" ;;
    planning)
        shift
        log="$PWD/Build/Fusion-Master/planning.log"
        "$player" -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -logFile "$log" -havenQA -planningQA "$@"
        grep '^Planning ' "$log"
        if grep -E 'Native Crash Reporting|Exception:|ERROR:|Shader error|Planning failed' "$log"; then exit 1; fi
        grep -q '^Planning finished' "$log" ;;
    housing)
        log="$PWD/Build/ParisMoves/housing-player.log"
        "$player" -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -logFile "$log" -havenQA -housingQA "${@:2}"
        grep '^Housing ' "$log"
        if grep -E 'Native Crash Reporting|Exception:|ERROR:|Shader error|Housing failed|^Layout ' "$log" | grep -v 'Layout page'; then exit 1; fi
        grep -q '^Housing finished' "$log" ;;
    businesses)
        log="$PWD/Build/Fusion-Master/businesses.log"
        "$player" -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -logFile "$log" -havenQA -businessQA "${@:2}"
        grep '^Businesses ' "$log"
        if grep -E 'Native Crash Reporting|Exception:|ERROR:|Shader error|Businesses failed' "$log"; then exit 1; fi
        grep -q '^Businesses finished' "$log" ;;
    neighborhoods)
        log="$PWD/Build/Fusion-Master/neighborhoods.log"
        "$player" -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -logFile "$log" -havenQA -neighborhoodsQA "${@:2}"
        if grep -E 'Native Crash Reporting|Exception:|ERROR:|Shader error|Neighborhoods failed' "$log"; then exit 1; fi
        grep '^Neighborhoods finished' "$log" ;;
    developers)
        log="$PWD/Build/Fusion-Master/developers-player.log"
        "$player" -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -logFile "$log" -havenQA -developerQA "${@:2}"
        grep '^Developers ' "$log"
        if grep -E 'Native Crash Reporting|Exception:|ERROR:|Shader error|Developers failed|^Layout ' "$log" | grep -v 'Layout page'; then exit 1; fi
        grep -q '^Developers finished' "$log" ;;
    history)
        mkdir -p "$PWD/Build/history"
        log="$PWD/Build/history/player.log"
        "$player" -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -logFile "$log" -havenQA -historyQA -auditLayout
        grep '^History ' "$log"
        if grep -E 'Native Crash Reporting|Exception:|ERROR:|Shader error|History failed|^Layout ' "$log" | grep -v 'Layout page'; then exit 1; fi
        grep -q '^History finished' "$log" ;;
    talk)
        log="$PWD/Build/Fusion-Master/talk.log"
        "$player" -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -logFile "$log" -havenQA -talkQA -auditLayout "${@:2}"
        if grep -E 'Native Crash Reporting|Exception:|ERROR:|Shader error|Talk failed|^Layout ' "$log" | grep -v 'Layout page'; then exit 1; fi
        grep -q '^Talk finished' "$log" ;;
    metropolis)
        shift
        log="$PWD/Build/Fusion-Master/metropolis.log"
        "$player" -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -logFile "$log" -havenQA -metropolisQA "$@"
        grep '^Metropolis ' "$log"
        if grep -E 'Native Crash Reporting|Exception:|ERROR:|Shader error|failed|unsupported' "$log"; then exit 1; fi
        grep -q '^Metropolis finished' "$log" ;;
    life|metro)
        log="$PWD/Build/Fusion-Master/$1.log"
        if [[ "$1" == life ]]; then
            flag=-phase2QA
            finish='City life flight finished'
        else
            flag=-metroQA
            finish='Metro QA finished'
        fi
        "$player" -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -logFile "$log" -havenQA "$flag"
        if grep -E 'Native Crash Reporting|Exception:|ERROR:|failed|unsupported' "$log"; then exit 1; fi
        grep -F "$finish" "$log" ;;
    smoke)
        "$player" -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -logFile "$PWD/Build/Fusion-Master/player.log" -havenQA "${@:2}"
        grep '^QA' Build/Fusion-Master/player.log
        if grep -E 'Native Crash Reporting|Exception:|ERROR:|failed|unsupported' Build/Fusion-Master/player.log; then exit 1; fi
        grep -q 'QA finished' Build/Fusion-Master/player.log
        cp Tools/tour.html Build/Fusion-Master/Tour.html ;;
    camera)
        log="$PWD/Build/Fusion-Master/camera.log"
        "$player" -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -logFile "$log" -havenDense -havenPan
        grep '^Camera ' "$log"
        if grep -E 'Native Crash Reporting|Exception:|ERROR:|failed|unsupported' "$log"; then exit 1; fi
        grep -q 'Camera finished' "$log" ;;
    crowd|skyline|stats)
        case "$1" in
            crowd) flag=-havenStreetLoad ;;
            skyline) flag=-havenSkyline ;;
            stats) flag=-havenStats ;;
        esac
        log="$PWD/Build/Fusion-Master/$1.log"
        "$player" -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -logFile "$log" -havenDense "$flag"
        grep -E '^Street load |^Skyline |^Dashboard |^Dense flight ' "$log"
        if grep -E 'Native Crash Reporting|Exception:|ERROR:|failed|unsupported' "$log"; then exit 1; fi
        grep -Eq '^(Street load|Skyline|Dense flight) finished' "$log" ;;
    250k|500k|1000k)
        count="${1%k}"
        log="$PWD/Build/Fusion-Master/$1.log"
        "$player" -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -logFile "$log" -havenDense "-haven$count"
        grep '^Scale ' "$log"
        if grep -E 'Native Crash Reporting|Exception:|ERROR:|failed|unsupported' "$log"; then exit 1; fi
        grep -q 'Scale finished' "$log" ;;
    stress)
        log="$PWD/Build/Fusion-Master/stress.log"
        "$player" -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -logFile "$log" -havenDense -havenStress
        grep '^Stress ' "$log"
        if grep -E 'Native Crash Reporting|Exception:|ERROR:|failed|unsupported' "$log"; then exit 1; fi
        grep -q 'Stress finished' "$log" ;;
    events)
        log="$PWD/Build/Fusion-Master/events.log"
        "$player" -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -logFile "$log" -havenDense -havenEvents
        grep '^Venue calendar ' "$log"
        if grep -E 'Native Crash Reporting|Exception:|ERROR:|failed|unsupported' "$log"; then exit 1; fi
        grep -q 'Venue calendar finished' "$log" ;;
    calendar)
        log="$PWD/Build/Fusion-Master/calendar.log"
        "$player" -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -logFile "$log" -havenDense -havenCalendar
        grep '^Calendar ' "$log"
        if grep -E 'Native Crash Reporting|Exception:|ERROR:|failed|unsupported' "$log"; then exit 1; fi
        grep -q 'Calendar finished' "$log" ;;
    days)
        log="$PWD/Build/Fusion-Master/days.log"
        "$player" -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -logFile "$log" -havenDense -havenDays
        grep '^Day ' "$log"
        if grep -E 'Native Crash Reporting|Exception:|ERROR:|failed|unsupported' "$log"; then exit 1; fi
        grep -q 'Day finished' "$log" ;;
    dense)
        "$player" -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -logFile "$PWD/Build/Fusion-Master/dense.log" -havenDense
        grep '^Dense ' Build/Fusion-Master/dense.log
        if grep -E 'Native Crash Reporting|Exception:|ERROR:|failed|unsupported' Build/Fusion-Master/dense.log; then exit 1; fi
        grep -q 'Dense flight finished' Build/Fusion-Master/dense.log ;;
    play)
        shift
        # QA can run the exact signed build while other project edits continue.
        if [[ "${1:-}" == "--no-build" ]]; then
            shift
            [[ -x "$player" ]] || { echo "Run ./Tools/mac.sh build first." >&2; exit 1; }
        elif [[ ! -x "$player" || Tools/MacPlayerDefaults.mm -nt "$app" || -n "$(find Assets Packages ProjectSettings -newer "$app" -print -quit)" ]]; then
            build_player
        fi
        # Let interactive tools and QA wait for the main player and receive
        # its actual exit status. Ordinary launches still open in Finder.
        if [[ "${1:-}" == "--foreground" ]]; then
            shift
            exec "$player" "$@"
        fi
        open -n "$app" "$@" ;;
    *)
        echo "Usage: $0 {test|economy|scale|motion|build|shaders|wings|street|plants|flow|junction|lots|works|survey|explore|connections|decisions|garden|planning|metropolis|housing|developers|neighborhoods|businesses|history|talk|life|metro|smoke|maps|camera|crowd|skyline|stats|250k|500k|1000k|stress|events|calendar|days|dense|play}" >&2
        exit 2 ;;
esac
