#!/usr/bin/env python3
"""Downloads the CC0 source recordings from OpenGameArt into _AudioSource/ (not committed).
Every entry is CC0 / public domain. Run Tools/build_audio.py afterwards to cut the game clips."""
import os, subprocess, sys, urllib.request, urllib.parse

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "_AudioSource")
BASE = "https://opengameart.org/sites/default/files/"
SOURCES = {  # opengameart.org/content/<key> : files
    "loopable-dungeon-ambience": ["dungeon_ambient_1.ogg"],
    "a-lurking-evil-horror-ambience": ["evil_0.ogg"],
    "abandoned-passages-horror-ambience-loop": ["freezer.ogg"],
    "dark-cavern-ambient": ["dark_cavern_ambient_002.ogg"],
    "heavenly-loop": ["Heavenly Loop_0.ogg"],
    "wind-whoosh-loop": ["wind woosh loop.ogg"],
    "icy-heights": ["wind.ogg"],
    "rumble-fx": ["rumble.wav"],
    "cave-in": ["cave_in_-_starninjas_0.ogg"],
    "underwater-or-space-engine-rumble": ["deep_rumble.ogg"],
    "heartbeat-sounds": ["heartbeat_slow_0.wav", "heartbeat_fast_0.wav"],
    "monster-snarls": ["monster-snarls_0.ogg", "monster-snarls-2_0.ogg", "monster-snarl-attack.ogg"],
    "ticking-clock": ["ticks.zip"],
    "tick-and-tock": ["tick.wav", "tick2.wav"],
    "short-alarm": ["alarm_0.ogg"],
    "bell-dingschimes": ["bell_ding1.wav", "bell_ding2.wav", "bell_ding3.wav"],
    "pleasing-bell-sound-effect": ["pleasing-bell.wav"],
    "swishes-sound-pack": ["swishes.zip"],
    "lightning": ["lightning_0.zip"],
    "75-cc0-breaking-falling-hit-sfx": ["sfx_breaking_and_falling.zip"],
    "50-rpg-sound-effects": ["RPGsounds_Kenney.zip"],
    "different-steps-on-wood-stone-leaves-gravel-and-mud": ["[kdd]DifferentSteps.zip"],
    "fantozzis-footsteps-grasssand-stone": ["Fantozzi-footsteps.7z"],
}
UA = {"User-Agent": "Mozilla/5.0 (Dreamscape student project)"}
for slug, files in SOURCES.items():
    d = os.path.join(ROOT, slug); os.makedirs(d, exist_ok=True)
    for f in files:
        dst = os.path.join(d, f)
        if not os.path.exists(dst):
            try:
                data = urllib.request.urlopen(urllib.request.Request(BASE + urllib.parse.quote(f), headers=UA), timeout=60).read()
                open(dst, "wb").write(data)
            except Exception as e:
                print("FAILED", slug, f, e); continue
        if f.endswith((".zip", ".7z")) and not os.path.exists(dst + ".done"):
            subprocess.run(["tar", "-xf", dst, "-C", d], stderr=subprocess.DEVNULL)   # bsdtar reads zip and 7z
            open(dst + ".done", "w").close()
if "--list" in sys.argv:
    for slug in SOURCES:
        names = []
        for r, _, fs in os.walk(os.path.join(ROOT, slug)):
            for f in sorted(fs):
                if f.lower().endswith((".ogg", ".wav", ".mp3", ".flac")):
                    try:
                        dur = float(subprocess.run(["ffprobe", "-v", "0", "-show_entries", "format=duration", "-of", "csv=p=0", os.path.join(r, f)], capture_output=True, text=True).stdout.strip() or 0)
                    except Exception:
                        dur = 0
                    names.append("%s(%.1f)" % (f.rsplit(".", 1)[0], dur))
        print("==", slug, len(names), " ".join(names)[:int(os.environ.get("W", "700"))])
print("FETCH_DONE")
