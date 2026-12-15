#!/bin/bash
# Re-run whenever the art team updates a .blend in _DriveSource.
P="$(cd "$(dirname "$0")/.." && pwd)"
mkdir -p "$P/Logs" "$P/Assets/Resources/Models"
/Applications/Blender.app/Contents/MacOS/Blender -b -Y --python "$P/Tools/blender_to_fbx.py" -- "$P/_DriveSource" "$P/Assets/Resources/Models" > "$P/Logs/blender_convert.log" 2>&1
python3 - "$P/Logs/conversion_report.json" <<'PY'
import json, sys
r = json.load(open(sys.argv[1]))
for k, v in r.items():
    print(k, v.get('ok'), v.get('objects'), v.get('tris'), v.get('size_xyz'), v.get('min'), v.get('pieces') or '', (v.get('error') or '')[-300:])
for k in ['Unicorn', 'Anvil_rusty_bloody', 'Character']:
    print(k, r[k].get('mats'))
PY
echo CONVERT_DONE
