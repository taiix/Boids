# Recording at 60 fps (build + OBS)

The Editor tops out at 35–48 fps, so 60 fps footage has to come from a **standalone build** recorded with OBS.

## The build

`Builds/ReefRun_2026-12-01/Reef Run.exe`, built 2026-12-01 from the current working tree (painted HUD, seabed
ripples; the painted-edges screen shader was removed earlier that day and isn't in it). It's a release build, not a development build. `steam_appid.txt` (480) sits next to the exe: Steam
must be running. Friends in Session 01 need this same folder; zip it, and leave out
`Reef Run_BackUpThisFolder_ButDontShipItWithYourGame`.

## OBS (one-time, by hand)

1. **New scene "ReefRun":** add **Game Capture**, then Mode: *Capture specific window*, Window: `[Reef Run.exe]`.
   Don't use your stream scene (overlays and music).
2. **Settings > Video:** base and output 1920×1080, **Common FPS 60** (already set).
3. **Settings > Output > Recording** (Advanced mode):
   - Encoder **AMD HW H.264 (AVC)**, not "Use stream encoder" (that's x264 on the CPU, and it steals game frames).
   - Rate control **CQP, 18**. Keyframe interval **1 s**.
   - Format **MKV** (auto-remux to MP4 is already on).
4. **Audio** (see 05): track 1 = game (Application Audio Capture of Reef Run), track 2 = your mic. **Unmute the mic.**
5. **Replay Buffer** on, 60 s. Hotkey **F5** for Save Replay.

## Game settings

Use High Fidelity quality, fullscreen 1920×1080. If the game has a VSync option, leave it on for a 60 Hz monitor
(steady 60). On a faster monitor, turn VSync off and check that the game holds 60 or more.

## First: a 1-minute test

1. Start Steam, launch the build, host a match (solo is fine), swim around a school.
2. Record about 60 s with F1/F2.
3. In OBS, View > **Stats**: "Frames missed due to rendering lag" and "Skipped frames due to encoding lag" should be
   close to 0.
4. Give me the file path. I'll measure how many frames are **really new** (an OBS file is always 60 fps on paper; if
   the game ran at 45, a quarter of its frames are repeats).

If the build doesn't hold 60: Settings > Quality *Balanced*, or close other programs (Unity Editor especially), and
test again. If it still doesn't, record at 60 anyway and we'll know the real ceiling.
