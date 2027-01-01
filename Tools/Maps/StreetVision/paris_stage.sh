#!/bin/bash
# Compile only previously collected observations. No model calls or image requests.
set -euo pipefail
cd "$(dirname "$0")/../../.."
S="$PWD/Tools/Maps/StreetVision"
P="$PWD/Build/inputs/LiveAtlas/venv/bin/python"
F="$PWD/Build/StreetVisionParis"
export PYTHONPATH="$PWD/Build/inputs/StreetVision/lib:$S"
export OPENBLAS_NUM_THREADS=1 OMP_NUM_THREADS=1 PYTHONUNBUFFERED=1
[[ ${1:-} =~ ^[a-zA-Z0-9][a-zA-Z0-9_-]*$ ]] || { echo 'Supply a new result folder name and a stage.'; exit 1; }
out="$F/$1"
if [[ ${2:-} == stage ]]; then
    mkdir "$out"
    if [[ -n "${PARIS_REUSE_STAGE:-}" && -n "${PARIS_REUSE_INPUTS:-}" ]]; then
        "$P" "$S/paris_compile.py" --workers 7 --output "$out/direct" --reuse "$PARIS_REUSE_STAGE" "$PARIS_REUSE_INPUTS"
    else
        "$P" "$S/paris_compile.py" --workers 7 --output "$out/direct"
    fi
    "$P" "$S/paris_release.py" "$out/direct" "$out"
    set -- "$1" validate
fi
case "${2:-}" in
validate)
    "$P" "$S/paris_validate.py" "$out" >"$out/validation.json"
    "$P" "$S/paris_credits.py" "$out"
    "$P" "$S/paris_pack.py" "$out"
    cp "$out/ParisStreetSources.tsv" "$PWD/Build/inputs/StreetVisionParis/ParisStreetBoundary.json" "$out/package/"
    "$P" "$S/paris_lookup.py" "$out"
    "$P" "$S/paris_sign_conflicts.py" "$out" --output "$out/sign-conflicts.json"
    "$P" "$S/paris_finder.py" "$out"
    "$P" "$S/paris_qa.py" "$out" route --both --match "$F/ground"
    "$P" "$S/paris_retail_views.py" "$out"
    (cd "$out" && shasum -a 256 package/* shops/poses.json shops/photo-*.jpg ParisStreetVision.* ParisBuildings.sqlite finder.html sign-conflicts.json withheld.jsonl poses.json photo-*.jpg coverage.json validation.json > stage.sha256)
    if [[ -n "${PARIS_SURVEY_ROOT:-}" && -f "$PARIS_SURVEY_ROOT/combined.json" ]]; then
        "$P" "$S/paris_growth_views.py" "$out"
        (cd "$out" && shasum -a 256 growth/poses.json growth/photo-*.jpg growth/growth-manifest.json >> stage.sha256)
    fi
    ;;
install|publish|capture)
    (cd "$out" && shasum -a 256 -c stage.sha256 > capture-integrity.log)
    flag=--installed
    if [[ "$2" != capture ]]; then
        "$P" "$S/paris_pack.py" "$out"
        flag=--build
        if [[ "$2" == install ]]; then flag=--build-only; fi
    fi
    "$P" "$S/paris_qa.py" "$out" pair "$flag" --include-shops
    if [[ "$2" == install ]]; then exit 0; fi
    "$P" "$S/paris_frames.py" "$out"
    "$P" "$S/paris_frames.py" "$out/shops"
    if [[ -f "$out/growth/growth-manifest.json" ]]; then
        "$P" "$S/paris_frames.py" "$out/growth"
        "$P" "$S/paris_gallery.py" "$out/growth"
    fi
    "$P" "$S/paris_gallery.py" "$out/shops"
    "$P" "$S/paris_gallery.py" "$out"
    (cd "$out" && shasum -a 256 compare.html frames.json before/checks.json after/checks.json before/game-*.png after/game-*.png shops/compare.html shops/frames.json shops/before/checks.json shops/after/checks.json shops/before/game-*.png shops/after/game-*.png > capture.sha256)
    if [[ -f "$out/growth/growth-manifest.json" ]]; then
        (cd "$out" && shasum -a 256 growth/compare.html growth/frames.json growth/{before,after}/{checks.json,game-*.png} >> capture.sha256)
    fi
    ;;
*) echo "Usage: $0 <new-result-name> stage|install|capture|publish" >&2; exit 1;;
esac
