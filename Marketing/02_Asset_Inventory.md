# Asset inventory

Audited 2026-12-01. "Viewed" means I looked at a contact sheet of stills. **I didn't watch any video with sound.**
Contact sheets are in `Marketing/ContactSheets/`.

## 1. New gameplay footage (recorded 2026-12-01, current build)

Recorded in a match started from the main menu (HOST A GAME → Ready → Start) at 1920×1080, with the new painted HUD and
edges. Solo host, so **no other players and no voice**. The positions were staged by the take scripts in
`kickstarter/tools/takes/v3/`. The movement, school behaviour, bites and events are the game's own systems.

`Marketing/Clips/mp4/` holds the 30 fps H.264 masters. `kickstarter/assets/gifs/` holds a GIF and a WEBP of each clip.
The raw frames are in `Marketing/Clips/frames/` (git-ignored).

| Clip | Length | Size | What's in it | Verdict |
|---|---|---|---|---|
| `v3_50_shark_eyes_school` | 9.0 s | 26.9 MB | The shark stalks a school, with the sonar label "nothing moving" | **Strong.** Clear silhouette, reads without text |
| `v3_31_shark_hunt` | 7.0 s | 22.3 MB | Sonar, lunge, catch, blood | **Strong.** Best payoff shot |
| `v3_51_shark_eats` | 7.0 s | 27.7 MB | A charge into the school, blood cloud, sunlit turn | **Strong** |
| `v3_57_shark_eats_side` | 7.0 s | 21.9 MB | A side-on bite with a blood trail | Good |
| `v3_54_fish_hides` | 7.0 s | 23.3 MB | A clownfish swims into a huge school | Good, but the school reads as white specks |
| `v3_55_fish_in_school` | 6.0 s | 20.5 MB | Inside the school, close butterflyfish | Good texture, unclear on its own |
| `v3_37_fish_turtle` | 5.0 s | 12.1 MB | The turtle task area | **Weak.** The turtle and net barely read; mostly sand |
| `v3_45_event_trawler` | 7.0 s | 10.7 MB | The trawler warning, then the net arrives | **Weak.** 4 of 7 seconds are empty blue |
| `v3_29_fish_escape` | 6.5 s | 9.4 MB | The wall lifts, the fish swims out (cut before the results screen) | **Weak.** The fish is tiny and nothing tells you it's an exit |

All clips have the HUD and **no audio track** (GameplayClip records video only).

## 2. Older footage

| File | Length | Format | Notes |
|---|---|---|---|
| `website/dist/media/loop_desktop_*.mp4` (AV1/HEVC 2560×1440, H.264 1920×1080) | 11 s | 30 fps, no audio, 15–22 MB | Shark and school seen from the kelp under the sun. Pretty, no HUD, good as a background |
| `website/dist/media/loop_portrait_*.mp4` (1080×1920) | 11 s | 30 fps, no audio, 6–13 MB | Vertical version of the same loop |
| `kickstarter/assets/video/reefrun_campaign_ANIMATIC_1920x1080.mp4` | 125 s | 30 fps + audio, 36 MB | **Not gameplay.** Stills marked "placeholder", with an *illustrated* voice ripple, a [[NAME]] team card and a roadmap |
| `kickstarter/assets/video/reefrun_discovery_ANIMATIC_1080x1920.mp4` | 62 s | 30 fps + audio, 14 MB | Vertical animatic, same caveats. **Don't post either as is** |
| `kickstarter/assets/gifs/*.gif` (29 files, 01–57) | 4–7 s | 600 px GIF, ≤5 MB | Real but older: the October HUD and the 16 Nov HUD. 01–09 were staged in the showcase scene |

**Missing from disk:**
- the 66.7 s Steam trailer `Marketing/Trailer/ReefRun_Trailer.mp4`;
- its source clips (`Marketing/Clips/mp4` was empty before today);
- the TikTok clips `tt01`–`tt05` that `Marketing/TikTok/hooks.csv` points at.

The `.blend`, the build scripts and the thumbnail survive, so the trailer can be rebuilt **once source clips exist
again**. If the trailer is uploaded to Steam, that copy is the only one left. Download it.

The personal Videos folder holds no Reef Run recordings. The 2026-10-28 OBS files are a different project. OBS is set up
there (1080p60, two audio tracks).

## 3. Stills and art

| Asset | Location | Notes |
|---|---|---|
| 6 Steam screenshots, 1920×1080, no UI | `Marketing/Screenshots/01–06` | Staged in the showcase scene. 01 is the hero. 02 has blood (not all-ages) |
| 7 HUD screenshots | `Marketing/Screenshots/HUD/` | October HUD. Older than the current painted UI |
| Store and library capsules (all Steam sizes), key art 3840×2160, title 4773×1600 | `Marketing/SteamCapsules/store, library, master` | Done. v2 plate sets in `v2/` |
| Minigame screenshots (7 tasks, props, before/after) | `MinigameShots/` | Dev captures. Useful for "how I built it" posts |
| Kickstarter visuals (25), social cards (5), thumbnail template | `kickstarter/assets/visuals`, `social` | Campaign-specific. The team card is a template |
| Trailer thumbnail | `Marketing/Trailer/ReefRun_Trailer_Thumbnail.jpg/png` | Breaching shark, jaws to camera |
| Logos | title wordmark in `SteamCapsules/master` | **No Unacite Studio logo exists.** End cards use text |

## 4. Audio usable in videos

- **Music (CC0, no credit needed):** `Marketing/Trailer/music/Generic_Trailer_Music_Emma_MA_CC0.mp3` (used in the
  trailer) and `Battle_Theme_A_cynicmusic_CC0.mp3`.
- **Trailer SFX (made in-house):** `Marketing/Trailer/sfx/` has booms, a hit, a riser and whooshes.
- **Game audio:** `Assets/Audio/` (Alerts, Events, Fish, Jingles…). It's licensed per `Assets/Audio/CREDITS.md`. One
  CC-BY sound (the acid burn) **must be credited** if it's heard.
- **Real voice chat:** none recorded yet. This is the most valuable audio the game can produce.

## 5. Tools that already exist

- `kickstarter/tools/takes/session.ps1` + take scripts: scripted solo recording from the menu (used today).
- `kickstarter/tools/encode_clip.py`: frames → MP4, GIF and WEBP.
- `Marketing/TikTok/reefclips.py`: 16:9 → 9:16 crop, hook text, end card, one file per platform.
- `Marketing/Trailer/tools/`: rebuilds the trailer headless in Blender.
- `Tools > Marketing` in Unity: the showcase scene for clean, UI-free stills.
