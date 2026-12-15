#!/bin/bash
# Plays the built game with the test bot.  usage: run_autotest.sh [full|idle|idle2|nobonus] [speed]
P="$(cd "$(dirname "$0")/.." && pwd)"
MODE="${1:-full}"; SPEED="${2:-3}"
OUT="$P/TestShots/$MODE"; mkdir -p "$OUT"; rm -f "$OUT"/*.png "$OUT"/*.jpg
"$P/Builds/macOS/Dreamscape.app/Contents/MacOS/Dreamscape" -autotest "$MODE" -shots "$OUT" -speed "$SPEED" \
  -screen-fullscreen 0 -screen-width 1280 -screen-height 720 -logFile "$P/Logs/autotest_$MODE.log" > /dev/null 2>&1
echo "AUTOTEST_EXIT=$?"
grep -E "^\[DS\]|Exception|NullReference|^Error" "$P/Logs/autotest_$MODE.log" | head -150
for f in "$OUT"/*.png; do sips -s format jpeg -s formatOptions 60 -Z 800 "$f" --out "${f%.png}.jpg" >/dev/null 2>&1; done
ls "$OUT" | grep -c jpg
