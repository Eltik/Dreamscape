#!/bin/bash
# Build, then run every bot mode. Summaries land in Logs/test_<mode>.txt
P="$(cd "$(dirname "$0")/.." && pwd)"
if [ "$1" != "nobuild" ]; then bash "$P/Tools/build_mac.sh" > "$P/Logs/build_summary.log" 2>&1; fi
for m in idle idle2 full; do bash "$P/Tools/run_autotest.sh" $m 3 > "$P/Logs/test_$m.txt" 2>&1; done
echo ALL_DONE > "$P/Logs/test_done.txt"
