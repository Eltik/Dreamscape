#!/usr/bin/env python3
"""Cuts the game's audio clips from the CC0 recordings in _AudioSource/ (see fetch_audio_sources.py).
Writes Assets/Resources/Audio/<name>.wav and CREDITS.md (Unity compresses them on import). Needs ffmpeg.
A clip named <name>_1, <name>_2 ... is a random variation of <name>."""
import os, re, subprocess, glob, sys

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.join(HERE, "..", "_AudioSource")
OUT = os.path.join(HERE, "..", "Assets", "Resources", "Audio")
os.makedirs(OUT, exist_ok=True)
FF = ["ffmpeg", "-hide_banner", "-loglevel", "error", "-y"]

def find(name):
    hits = [p for p in glob.glob(os.path.join(SRC, "**", "*"), recursive=True) if os.path.basename(p) == name]
    if not hits:
        print("MISSING SOURCE", name)
    return hits[0] if hits else None

def peak_db(path, extra=None):
    r = subprocess.run(["ffmpeg", "-hide_banner", "-i", path] + (extra or []) + ["-af", "volumedetect", "-f", "null", "-"], capture_output=True, text=True)
    m = re.search(r"max_volume: (-?[0-9.]+) dB", r.stderr)
    return float(m.group(1)) if m else 0.0

def one_shot(out, src, start=0.0, dur=None, peak=-2.0, fade_out=0.06, pitch=1.0, lowpass=None):
    """Mono one-shot: trim, strip leading silence, normalise the peak, short fades."""
    p = find(src)
    if not p: return
    cut = ["-ss", str(start)] + (["-t", str(dur)] if dur else [])
    pre = "silenceremove=start_periods=1:start_threshold=-45dB:start_silence=0.005"
    if pitch != 1.0: pre += ",asetrate=44100*%f,aresample=44100" % pitch
    if lowpass: pre += ",lowpass=f=%d" % lowpass
    tmp = os.path.join(OUT, "_tmp.wav")
    subprocess.run(FF + cut + ["-i", p, "-ac", "1", "-ar", "44100", "-af", pre, tmp])
    gain = peak - peak_db(tmp)
    length = float(subprocess.run(["ffprobe", "-v", "0", "-show_entries", "format=duration", "-of", "csv=p=0", tmp], capture_output=True, text=True).stdout.strip() or 0)
    af = "volume=%.2fdB,afade=t=in:d=0.004,afade=t=out:st=%.3f:d=%.3f" % (gain, max(0, length - fade_out), fade_out)
    subprocess.run(FF + ["-i", tmp, "-af", af, "-c:a", "pcm_s16le", os.path.join(OUT, out + ".wav")])
    os.remove(tmp)
    print("%-12s %.2fs  <- %s" % (out, length, src))

def loop(out, srcs, gains=None, xfade=2.0, lufs=-19.0, start=0.0, dur=None, lowpass=None, mono=False):
    """Stereo seamless loop: optional mix of layers, tail cross-faded into the head, loudness-normalised."""
    paths = [find(s) for s in srcs]
    if not all(paths): return
    gains = gains or [0.0] * len(paths)
    ins = []
    for p in paths: ins += ["-stream_loop", "-1", "-i", p]
    length = dur or min(float(subprocess.run(["ffprobe", "-v", "0", "-show_entries", "format=duration", "-of", "csv=p=0", p], capture_output=True, text=True).stdout.strip()) for p in paths) - start
    chains = "".join("[%d:a]atrim=%f:%f,asetpts=PTS-STARTPTS,aformat=sample_rates=44100:channel_layouts=stereo,volume=%fdB[a%d];" % (i, start, start + length, g, i) for i, g in enumerate(gains))
    mix = "".join("[a%d]" % i for i in range(len(paths))) + "amix=inputs=%d:normalize=0%s,loudnorm=I=%f:TP=-2:LRA=11[m];" % (len(paths), (",lowpass=f=%d" % lowpass) if lowpass else "", lufs)
    seam = "[m]asplit[h0][b0];[h0]atrim=0:%f,asetpts=PTS-STARTPTS[head];[b0]atrim=%f,asetpts=PTS-STARTPTS[body];[body][head]acrossfade=d=%f:c1=tri:c2=tri[o]" % (xfade, xfade, xfade)
    subprocess.run(FF + ins + ["-filter_complex", chains + mix + seam, "-map", "[o]", "-ac", "1" if mono else "2", "-ar", "44100", "-t", str(length - xfade), "-c:a", "pcm_s16le", os.path.join(OUT, out + ".wav")])
    print("%-12s %.1fs loop <- %s" % (out, length - xfade, " + ".join(srcs)))

def split_snarls(prefix, src, want=5):
    """Cuts a long take into its separate sounds at the silences."""
    p = find(src)
    if not p: return
    r = subprocess.run(["ffmpeg", "-hide_banner", "-i", p, "-af", "silencedetect=noise=-28dB:d=0.15", "-f", "null", "-"], capture_output=True, text=True)
    ends = [float(x) for x in re.findall(r"silence_start: ([0-9.]+)", r.stderr)]
    starts = [0.0] + [float(x) for x in re.findall(r"silence_end: ([0-9.]+)", r.stderr)]
    global snarls
    n = 0
    for s, e in zip(starts, ends + [9999]):
        if 0.3 <= e - s <= 4.0 and n < want:
            n += 1; snarls += 1
            one_shot("%s_%d" % (prefix, snarls), src, start=max(0, s - 0.02), dur=e - s + 0.08, peak=-3)
    return n

for f in glob.glob(os.path.join(OUT, "*.ogg")) + glob.glob(os.path.join(OUT, "*.wav")): os.remove(f)

# ---------- Level 2: the nightmare ----------
loop("nightmare", ["evil_0.ogg", "dungeon_ambient_1.ogg"], gains=[0, -7], lufs=-18)
loop("rumble", ["rumble.wav"], xfade=2.5, lufs=-20, lowpass=900, mono=True)
for i in range(1, 7): one_shot("crumble_%d" % i, "bfh1_rock_falling_%02d.ogg" % i, peak=-4)
one_shot("land_1", "bfh1_rock_hit_01.ogg"); one_shot("land_2", "bfh1_rock_breaking_01.ogg"); one_shot("land_3", "bfh1_rock_breaking_02.ogg")
for i in range(1, 5): one_shot("hit_%d" % i, "bfh1_hit_%02d.ogg" % i)
one_shot("blade_1", "bfh1_metal_hit_01.ogg"); one_shot("blade_2", "bfh1_metal_hit_02.ogg"); one_shot("blade_3", "drawKnife1.ogg")
n = 0
for side in "LR":
    for i in (1, 2, 3):
        n += 1; one_shot("step_%d" % n, "Fantozzi-Stone%s%d.ogg" % (side, i), peak=-8)
one_shot("slide", "clothBelt2.ogg", peak=-6); one_shot("jump_1", "cloth1.ogg", peak=-8); one_shot("jump_2", "cloth3.ogg", peak=-8)
snarls = 0
for f in ("monster-snarls_0.ogg", "monster-snarls-2_0.ogg", "monster-snarl-attack.ogg"): split_snarls("monster", f, 2)
one_shot("heartbeat", "heartbeat_slow_0.wav", peak=-5)

# ---------- Level 1 and shared ----------
loop("dream", ["Heavenly Loop_0.ogg"], xfade=1.5, lufs=-20)
loop("wind", ["wind.ogg"], xfade=3.0, lufs=-22, mono=True)
one_shot("thunder", "rumble.wav", start=1.0, dur=3.6, fade_out=2.6, pitch=0.8)
one_shot("whoosh_1", "swish-7.wav", peak=-6); one_shot("whoosh_2", "swish-8.wav", peak=-6); one_shot("whoosh_3", "swish-9.wav", peak=-6)
one_shot("pickup", "bell_ding1.wav", peak=-5, fade_out=0.4)
one_shot("click", "metalClick.ogg", peak=-8)
for i in range(1, 5): one_shot("tick_%d" % i, "ticking clock - tick%d.wav" % i, peak=-6)
one_shot("alarm", "alarm_0.ogg", peak=-8)

open(os.path.join(OUT, "CREDITS.md"), "w").write("""# Audio credits

Every clip in this folder was cut from a CC0 (public domain) recording on OpenGameArt.org by `Tools/build_audio.py`.
No attribution is required; the sources are listed so anyone can find the originals.

| Clips | Source page |
|---|---|
| nightmare | opengameart.org/content/a-lurking-evil-horror-ambience, /content/loopable-dungeon-ambience |
| rumble, thunder | opengameart.org/content/rumble-fx |
| crumble, land, hit, blade_1-2 | opengameart.org/content/75-cc0-breaking-falling-hit-sfx |
| step | opengameart.org/content/fantozzis-footsteps-grasssand-stone |
| slide, jump, click, blade_3 | opengameart.org/content/50-rpg-sound-effects (Kenney) |
| monster | opengameart.org/content/monster-snarls |
| heartbeat | opengameart.org/content/heartbeat-sounds |
| dream | opengameart.org/content/heavenly-loop |
| wind | opengameart.org/content/icy-heights |
| whoosh | opengameart.org/content/swishes-sound-pack |
| pickup | opengameart.org/content/bell-dingschimes |
| tick | opengameart.org/content/ticking-clock |
| alarm | opengameart.org/content/short-alarm |
""")
print("AUDIO_DONE", len(glob.glob(os.path.join(OUT, "*.wav"))))
