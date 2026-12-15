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
| Faster | SPACE (fall faster) | SPACE (run faster) |
| Pause | ESC | ESC |

Five hearts per level. Small objects cost one heart, big ones two. Finishing each level awards a clock piece; each level also hides one bonus piece worth extra points. In Level 2 a hit slows you down and the collapsing floor closes in — two hits in quick succession and it catches you.

## Where things are

| Path | What |
|---|---|
| `Assets/Scripts/Tuning.cs` | Every design number: speeds, level lengths, damage, jump, obstacle spacing |
| `Assets/Scripts/GameRoot.cs` | Game flow: title, falling asleep, levels, waking up; placeholder bedroom |
| `Assets/Scripts/Level1.cs` | The fall: cloud tunnel, obstacle waves, storm transition |
| `Assets/Scripts/Level2.cs` | The run: path, collapse, falling obstacles, final platform, clock repair |
| `Assets/Scripts/Hud.cs` | Hearts, clock pieces, messages, menus, backdrop paintings |
| `Assets/Scripts/Sfx.cs` | Sound (synthesized placeholders, replaceable per clip) |
| `Assets/Scripts/AutoPlay.cs` | Self-playing test bot |
| `Assets/Resources/Models` | FBX converted from the art team's `.blend` files |
| `Assets/Resources/Art` | Title screen, Level 1 sky, Level 2 cave, end-screen paintings |
| `_DriveSource` | Original files from the team Drive folder |

Levels are built in code from a fixed seed, so the scene only holds one `Game` object. To change a level, edit `Generate()` in `Level1.cs` / `Level2.cs` or the numbers in `Tuning.cs`.

## Updating art

- **Models:** drop the new `.blend` into `_DriveSource` (same file name) and run `Tools/convert_models.sh`. It needs Blender installed; it strips cameras, lights and backdrop planes, merges the meshes and writes FBX into `Assets/Resources/Models`.
- **Paintings:** replace the PNG in `Assets/Resources/Art`, keeping the name.
- **Sound:** add a clip at `Assets/Resources/Audio/<name>` — `hit`, `land`, `pickup`, `jump`, `slide`, `whoosh`, `thunder`, `crumble`, `tick`, `click`, `alarm`, `dream` (loop), `nightmare` (loop). It replaces the placeholder of the same name.

## Placeholders still to design

Bedroom (opening and ending), pillows, razor blades, stone path and cave scenery, cloud tunnel, clock hands on the repaired clock, all sound and music, UI skin and font, and character animation (the hero model has no rig, so it is posed in code).

## Build and test

```
Tools/build_mac.sh                 # headless build -> Builds/macOS/Dreamscape.app
Tools/run_autotest.sh full 3       # bot plays the whole game at 3x, screenshots in TestShots/
Tools/run_autotest.sh idle 3       # bot does nothing: checks damage and the game-over screen
Tools/run_autotest.sh idle2 3      # bot clears Level 1, then stands still in Level 2
```

In the editor: **Dreamscape > Setup Project** recreates the materials, scene and build settings; **Dreamscape > Build macOS** builds.
