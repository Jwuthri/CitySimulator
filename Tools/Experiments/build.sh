#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/../.."
version="$(awk '/^m_EditorVersion:/{print $2}' ProjectSettings/ProjectVersion.txt)"
editor="${UNITY_EDITOR:-/Applications/Unity/Hub/Editor/$version/Unity.app/Contents/MacOS/Unity}"
mkdir -p Build/Research
log="$PWD/Build/Research/build.log"
if ! "$editor" -batchmode -nographics -quit -projectPath "$PWD" -executeMethod ResearchBuild.Mac -logFile "$log"; then
    grep -E "error CS|Exception|BuildFailed" "$log" | tail -20
    exit 1
fi
grep 'Build Finished' "$log"
