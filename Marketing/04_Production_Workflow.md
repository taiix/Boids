# Production workflow

Goal: **two good short videos a week** from **one play session every two weeks**, using free tools that are mostly
already installed.

## Tools

| Job | Tool | Cost | Status |
|---|---|---|---|
| Record live matches | **OBS Studio** with the Replay Buffer | Free | Installed (recordings in `~/Videos`) |
| Scripted solo shots | `kickstarter/tools/takes/session.ps1` + `encode_clip.py` | Free | Working (used 2026-12-01) |
| Trim clips | **LosslessCut** (no re-encode, instant), or the Windows Clipchamp trimmer | Free | Install LosslessCut |
| Vertical crop, hook text | `Marketing/TikTok/reefclips.py` | Free | Exists |
| Edits with voice or subtitles | **DaVinci Resolve (free)** or CapCut desktop | Free | Resolve can't be scripted, but it's fine by hand |
| Longer cuts, trailer | `Marketing/Trailer/tools/` (Blender, headless) | Free | Exists; needs clips again |

No subscriptions are needed. CapCut's free tier and auto-captions are enough. Pay for nothing until a video format
proves itself.

## Two-week loop

**Session day (≈2 h, every second week)**
1. Play 4–6 real rounds with friends: OBS on the shark's and one fish's machine, Replay Buffer on.
2. Press the replay hotkey on every good moment. Write the time and one line in `Marketing/clip_log.csv` (see below)
   while it's fresh.
3. After the session: copy all files to `Marketing/Raw/YYYY-MM-DD/`. **Never edit the raw files.**

**Clip day (≈1.5 h)**
1. Watch the replay-buffer saves only, not the whole recordings.
2. Pick 4 moments and cut each to 8–25 s in LosslessCut.
3. Each moment can usually become two posts: the shark view and the fish view, or a clean version and one with voice.

**Each post (≈30 min)**
1. Vertical: run `reefclips.py` with one short hook you wrote yourself. Add burned-in captions for the voice lines
   (most people watch muted).
2. Keep the real game audio and real voice. No synthetic voice-over.
3. Write a caption from something that actually happened ("my friend whispered and the shark still found her").
4. A wishlist link goes in the bio or pinned comment, **not on every video's end card**. `reefclips.py` always adds a
   "Wishlist" end card, and an empty `cta` falls back to it. It needs a small change, a `--no-endcard` option, before
   it suits most posts. Also note that ffmpeg `drawtext` (which reefclips uses for the text) crashed on this PC in
   November because fontconfig is missing. Test it once before relying on it, or add the text in CapCut or Resolve
   instead.

## File layout

```
Marketing/
  Raw/YYYY-MM-DD/        OBS recordings, untouched (git-ignore this)
  Clips/mp4/             scripted takes (encode_clip.py)
  Cuts/YYYY-MM-DD/       trimmed moments, 16:9
  Out/                   finished verticals per platform
  clip_log.csv           date, file, timecode, view, what happened, used in
  results.csv            post date, platform, link, clip, views 48h, likes, comments, wishlists (Steam UTM)
```

## Tracking (5 min a week)

- Log each post in `results.csv` 48 hours after posting: views, likes, comments, saves.
- Tag every Steam link with `Marketing/TikTok/utm.py` so the Steam UTM report shows which post brought wishlists.
- Once a month, see which **moment type** (hearing, spotting, escape, failure) does best. Record more of that.

## Before the first post

1. Settle the open facts in `01_Project_Facts.md` (round length, real App ID, team size).
2. Check that the pale school colour is intended.
3. Run session #1 with priority shots 1–5 from `03_Footage_To_Record.md`.
