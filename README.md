# Dreamscape

A two-level 3D dream game: fall through a pastel sky that turns to storm, then run a crumbling path through the nightmare to repair your alarm clock and wake up at 7:30 AM.

Unity 6 (6000.6.9f1), Universal Render Pipeline, Input System.

## Play

Open the project in Unity, open `Assets/Scenes/Main.unity`, press Play. Or run `Builds/macOS/Dreamscape.app` after building.

| | Level 1 — The Dream | Level 2 — The Nightmare |
|---|---|---|
| Move | W A S D | A / D |
| Jump | – | W |
| Slide | – | S |
| Faster | SHIFT (fall faster; it also speeds up by itself) | SPACE (run faster) |
| Pause | ESC | ESC |

Five hearts per level. Small objects cost one heart, big ones two. Each level awards two clock pieces automatically: one halfway through and one at the end, four in total. There is no score; the goal is to finish the story. In Level 2 a hit slows you down and the collapsing floor closes in; a second hit within about two seconds and it catches you. Level 1 speeds up by itself and takes about 2:20, or about 1:35 holding SHIFT the whole way. Level 2 takes about 2:15 at normal speed, or about 1:35 holding SPACE the whole way.

## Where things are

| Path | What |
|---|---|
| `Assets/Scripts/Tuning.cs` | Every design number: speeds, level lengths, damage, jump, obstacle spacing |
| `Assets/Scripts/GameRoot.cs` | Game flow: title, falling asleep, levels, waking up; placeholder bedroom |
| `Assets/Scripts/Level1.cs` | The fall: cloud tunnel, obstacle waves, storm transition |
| `Assets/Scripts/Level2.cs` | The run: path, collapse, falling obstacles, final platform, clock repair |
| `Assets/Scripts/Hud.cs` | Hearts, clock pieces, messages, menus, backdrop paintings |
| `Assets/Scripts/Sfx.cs` | Sound playback: recorded clips with random variations, two loop layers |
| `Assets/Scripts/Rigs.cs` | Skeleton-free animation for the hero (run, jump, slide, skydive, hit, cheer) and monsters |
| `Assets/Scripts/Gfx.cs` | Generated cloud sprites, stone textures, rock meshes, post-processing |
| `Assets/Resources/Audio` | Recorded CC0 clips; sources in `CREDITS.md` |
| `Assets/Scripts/AutoPlay.cs` | Self-playing test bot |
| `Assets/Resources/Models` | FBX converted from the art team's `.blend` files |
| `Assets/Resources/Art` | Title screen, Level 1 sky, Level 2 cave, end-screen paintings |
| `_DriveSource` | Original files from the team Drive folder |

Levels are built in code from a fixed seed, so the scene only holds one `Game` object. To change a level, edit `Generate()` in `Level1.cs` / `Level2.cs` or the numbers in `Tuning.cs`.

## Updating art

- **Models:** drop the new `.blend` into `_DriveSource` (same file name) and run `Tools/convert_models.sh`. It needs Blender installed; it strips cameras, lights and backdrop planes, merges the meshes and writes FBX into `Assets/Resources/Models`.
- **Paintings:** replace the PNG in `Assets/Resources/Art`, keeping the name.
- **Sound:** replace a clip in `Assets/Resources/Audio`, keeping its name. `name_1`, `name_2` … are random variations of one sound. Loops: `dream`, `wind`, `nightmare`, `rumble`. To re-cut everything from the source recordings: `Tools/fetch_audio_sources.py` then `Tools/build_audio.py` (needs ffmpeg).
- **Cloud, mist and stone textures:** paint over the PNGs in `Assets/Resources/Art/Generated`; Setup only regenerates files that are missing.
- **Animation:** models are exported as named parts (hero: Head, Body, ArmL, ArmR, LegL, LegR; toys: Head, Body) and posed in `Rigs.cs`. Keep limbs as separate objects in Blender, and name the head object `Head`.

## Placeholders still to design

Bedroom (opening and ending), pillows, razor blades, clock hands on the repaired clock, UI skin and font. Clouds, stone and rocks are generated stand-ins. Audio is CC0 stand-in recordings picked by description. Characters have no skeletons, so animation is done by rotating separate parts in code.

## Build and test

```
Tools/build_mac.sh                 # headless build -> Builds/macOS/Dreamscape.app
Tools/run_autotest.sh full 3       # bot plays the whole game at 3x, screenshots in TestShots/
Tools/run_autotest.sh idle 3       # bot does nothing: checks damage and the game-over screen
Tools/run_autotest.sh idle2 3      # bot clears Level 1, then stands still in Level 2
```

In the editor: **Dreamscape > Setup Project** recreates the materials, scene and build settings; **Dreamscape > Build macOS** builds.
