# TikTok takes (2026-11-18)

New single-player takes for the short-video formats in "Audience Acquisition Strategy (Part 2)". They use the same
`session.ps1` / `prelude.cs` flow as `../README.md`. Marketing only; nothing here ships in the game.

These were written from a cloud session that can't run Unity on this PC, so **they have not been run yet**.
Expect to adjust positions on the first pass (cameras inside rocks, the school drifting out of frame).

## Run order (one session, about 20 minutes)

```
cd kickstarter\tools\takes
powershell -File session.ps1 start
powershell -File session.ps1 take tiktok\tt01_spot_wide.cs
powershell -File session.ps1 wait-clip
powershell -File session.ps1 take tiktok\tt_rig.cs
powershell -File session.ps1 take tiktok\tt02_spot_low.cs
powershell -File session.ps1 wait-clip
powershell -File session.ps1 take tiktok\tt_rig.cs
powershell -File session.ps1 take t_swap.cs                # now the shark
powershell -File session.ps1 take tiktok\tt03_shark_cruise_sonar.cs
powershell -File session.ps1 wait-clip
powershell -File session.ps1 take tiktok\tt04_school_parts.cs
powershell -File session.ps1 wait-clip
powershell -File session.ps1 take tiktok\tt_rig.cs
powershell -File session.ps1 take tiktok\tt05_school_overhead.cs
powershell -File session.ps1 wait-clip
powershell -File session.ps1 take tiktok\tt_rig.cs
powershell -File session.ps1 stop

cd ..\..
python tools\encode_clip.py tt01_spot_wide
python tools\encode_clip.py tt02_spot_low
python tools\encode_clip.py tt03_shark_cruise_sonar
python tools\encode_clip.py tt04_school_parts
python tools\encode_clip.py tt05_school_overhead

cd ..\Marketing\TikTok
python reefclips.py --raw ..\Clips\mp4 --hooks hooks.csv --out out --font ..\SteamCapsules\source\fonts\BarlowCondensed-ExtraBold.ttf --stills 6
```

Check every take by looking at 3 frames before encoding. Keep `tt04` only if the school visibly moves around the
shark; otherwise delete the `ai1` row in `hooks.csv`.

## Prompt for Claude Code on this PC

> Read kickstarter/tools/takes/README.md and kickstarter/tools/takes/tiktok/README.md. Run the TikTok takes in the
> order given, one at a time. After each take, look at 3 frames of the result; if the camera is inside terrain, the
> school is out of frame, or the "YOU ARE A FISH" banner is visible, move the positions in that take file and run it
> again (max 3 tries per take). Then encode them with encode_clip.py and run Marketing/TikTok/reefclips.py as in the
> README. Always stop Play mode at the end. Don't commit, push, post or upload anything. Report which takes worked,
> which you changed, and the files in Marketing/TikTok/out.

## What one player can't record (needs your 4-player session, with OBS)

These are the clips that sell the game, and only real players can make them. Record every player's screen plus
Discord audio, and get everyone's OK to use their voice first.

| Format | What to capture |
| --- | --- |
| Shark hears you | The shark's screen while a fish talks nearby: the ripples appearing, the shark turning toward them |
| Near miss | A fish's screen as the shark passes within a few metres, with the voices going silent |
| The catch | A player fish caught, from both screens at once (for split-screen clips) |
| Struggle | A caught fish fighting free |
| Task under pressure | The turtle/net task while the shark circles, with the group talking it through |
| Ghost channel | A dead fish flashing the shark's position to the others |
| The escape | The wall rising and the run for it (cut before the results screen, which shows Steam names) |
| Reactions | Any laugh, panic or argument. Write down the match time when it happens, so it's easy to find later |
