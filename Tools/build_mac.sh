#!/bin/bash
# Headless macOS build -> Builds/macOS/Dreamscape.app   (log: Logs/build.log)
P="$(cd "$(dirname "$0")/.." && pwd)"
UNITY="/Applications/Unity/Hub/Editor/$(sed -n 's/^m_EditorVersion: //p' "$P/ProjectSettings/ProjectVersion.txt")/Unity.app/Contents/MacOS/Unity"
[ -x "$UNITY" ] || UNITY="/Applications/Unity/Hub/Editor/6000.6.9f1/Unity.app/Contents/MacOS/Unity"
mkdir -p "$P/Logs"
"$UNITY" -batchmode -quit -projectPath "$P" -executeMethod Dreamscape.EditorTools.DreamscapeBuild.BuildMac -logFile "$P/Logs/build.log"
code=$?
echo "BUILD_EXIT=$code"
grep -E "error CS|\[DS\]|Build result|Scripts have compiler errors|executeMethod" "$P/Logs/build.log" | sort -u | head -60
