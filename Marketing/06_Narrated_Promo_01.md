# Narrated promo 01: "The shark can hear you"

A 9:16 vertical (1080×1920), 28–32 s, narrated by you over real gameplay. This is a plan only: nothing is rendered,
and no footage gets faked.

**Status (revised 2026-12-01): it can't be finished yet.** The core beat (the shark hearing a fish) needs real
multiplayer footage from Session 01 (`05_First_Multiplayer_Session.md`). Shots marked **🔴 RECORD** don't exist yet.

What changed since the first version:
- **60 fps.** You want the video at 60 fps. The Editor clips (`v3_*`) were really captured at only 35–48 fps, so in a
  60 fps edit they stutter. All footage now comes from the **standalone build recorded with OBS at 60**
  (`07_Recording_60fps.md`). The setup shots are solo, so you can record them yourself any time: they're marked
  **🟡 RE-RECORD (solo, build)**. The `v3_*` clips stay useful as a guide for framing.
- **The staged two-player clips (`mp_*`) are not for this video.** In them the "talking" was triggered by a script,
  not spoken, and this brief rules out fabricated gameplay. Keep them as reference for framing only.
- **The fish view can show the shark.** The bug that offset the shark on the fish's screen was in the two-Editor
  test setup only, and it's fixed. Real matches never had it, so the split screen can show the shark in both halves.
- Host-as-shark isn't needed if Steam test 5 in the 05 doc passes.

## Script

Your draft, with small changes. Every claim is checked against `01_Project_Facts.md`.

> In Reef Run, you and three friends play a pretty unfair game of hide-and-seek.
> One of you is a great white shark. The other three hide among about a thousand fish, do tasks together, and try to escape.
> But there's a catch.
> The shark can hear you.
> Talk near it, and it knows where you are.
> So maybe stop screaming into your microphone.

What changed and why:
- **"plays a great white shark" → "is a great white shark".** It's shorter and reads better aloud.
- **"complete tasks" → "do tasks together".** The turtle and the net ball really do need two fish, and it hints at
  the voice chat.
- **"Talk too close, and you'll give away your position" → "Talk near it, and it knows where you are".** It's
  plainer to say aloud and still true: within 30 m the shark gets a ripple, and within 12 m it's exact.
- **The last line stays only if the footage earns it.** If nobody actually screams near the shark in Session 01,
  change it to something that did happen (see Alternatives). Don't add a scream that wasn't there.

About 60 words, roughly 24 s at a relaxed pace, plus pauses ≈ 28–30 s.

## Storyboard

V = video, N = narration, G = game audio, S = subtitles.

| Time | Narration | Shot | Source | Notes |
|---|---|---|---|---|
| 0.0–3.5 | "In Reef Run, you and three friends play a pretty unfair game of hide-and-seek." | The shark glides past a school | ✅ `b60_50_shark_eyes_school.mp4` **from 3.0 s** (the first 2.5 s show the "YOU ARE THE SHARK" banner) | Movement from frame 1. No title card |
| 3.5–5.5 | "One of you is a great white shark." | The shark charges the school | ✅ `b60_51_shark_eats.mp4` around 2–4 s | Cut on the word "shark" |
| 5.5–8.5 | "The other three hide among about a thousand fish," | A clownfish swims into a huge school | ✅ `b60_54_fish_hides.mp4` | Shows the scale of the school |
| 8.5–10.5 | "do tasks together," | Two fish biting the turtle free of the net | 🔴 **RECORD (multiplayer, B view).** It needs 2 real fish. The solo turtle take is unreadable, and the debug "pretend partner" would fake teamwork | The turtle and net must fill a third of the frame |
| 10.5–12.5 | "and try to escape." | Fish racing through the open wall | 🔴 **RECORD (multiplayer, B view).** The solo escape take is too small and empty | Cut before the round-over screen (Steam names) |
| 12.5–14.0 | "But there's a catch." | Close inside the school, butterflyfish all around | ✅ `b60_55_fish_in_school.mp4` 0–4 s (after that the school swims off) | **Let the game audio drop out here** |
| 14.0–16.0 | "The shark can hear you." | The shark's view as a ripple appears | 🔴 **RECORD (multiplayer, A view).** A real friend talking near the host shark | The core claim. **No solo footage can stand in** |
| 16.0–21.0 | *(narration pauses)* | Split screen: the shark's ripple and lock on top, the fish's screen below with "SHARK HEARD YOU" and the **real voice audible** | 🔴 **RECORD (multiplayer, A+B, synced)** | **Real game audio and voice at full volume.** This is the proof |
| 21.0–23.5 | "Talk near it, and it knows where you are." | The shark turns and lunges | 🔴 **RECORD (A view)**, same moment as above | Keep it in time with the real event. Don't splice in a different bite |
| 23.5–27.0 | *(pause, the bite plays)* | The catch: blood cloud, the player's real reaction | 🔴 **RECORD (A or B)** | Only if it really happened in that same moment |
| 27.0–30.0 | "So maybe stop screaming into your microphone." | The fish's screen after being caught, or the ghost channel | 🔴 **RECORD** | End on the real reaction. No end card on screen |

**Fallback if Session 01 gives no bite after a hearing moment:** end at 23.5 s on the ripple and lock-on, and change
the last line (see Alternatives). Don't swap in `v3_31_shark_hunt`: that bite is on an AI school fish, and using it
would show a catch that never followed the voice.

### Solo footage: recorded at true 60 fps (2026-12-01)
The four setup shots were recorded **from the standalone build** by `BuildTakeRunner`:
- the exe was started with `-reefrun-takes`, went menu → host → round, staged each shot like the Editor takes, and
  recorded with GameplayClip with the game locked to 60 fps;
- 58–60 real fps, no dropped frames, and 479–605 unique frames per clip (checked with mpdecimate);
- the clips are `Marketing/Clips/mp4/b60_*.mp4` (1920×1080, 60 fps).

**They have no sound.** For ambience under them, take a quiet stretch from any Session 01 OBS recording, or record
30 s of reef ambience in the build with OBS. To re-record: build, then run
`"Reef Run.exe" -reefrun-takes -screen-width 1920 -screen-height 1080 -window-mode borderless`. The frames land in
`<build>/Marketing/Clips/frames/`; encode them with `kickstarter/tools/encode_clip.py <name> --fps 60`.

### Footage that MUST come from multiplayer
1. 🔴 The ripple on the shark's screen when a real fish talks (A).
2. 🔴 "SHARK HEARD YOU" on the fish's screen with the real voice (B), synced to #1.
3. 🔴 The lunge or bite that follows that same moment (A or B).
4. 🔴 Two fish doing the turtle task (B).
5. 🔴 Fish escaping through the open wall (B).
6. 🔴 The real reaction for the last line (any).

## Audio plan

- **Narration:** record it last, after you've cut the picture, so you talk to the timing. Use a phone voice-memo app
  or a headset in a quiet room, held 15–20 cm from your mouth. Say it like you're telling a friend, not reading.
  Do 3–4 takes and keep the best one whole, rather than piecing it together from separate words.
- **Game audio:** quiet (about −20 dB) under the narration, and full volume in the gaps.
  - 0–12.5 s: quiet ambience.
  - 12.5 s: drops to near silence for "But there's a catch."
  - 16–21 s and 23.5–30 s: **full game audio with the real voice.** No narration over the friend talking.
- **Music:** none. If it feels empty, the CC0 track `Marketing/Trailer/music/Generic_Trailer_Music_Emma_MA_CC0.mp3`
  at a very low level, 0–12.5 s only.
- **Voices:** only players who said yes on the permission checklist.

## Subtitles

- Narration as captions; the friend's real line captioned too, in a different colour or in quotes.
- 1–2 short lines, white text with a dark outline, about 60–70 px tall on a 1920 frame.
- Keep them in the **middle band (roughly 35–65 % of the height)**. TikTok covers the bottom ~20 % and the right edge
  with buttons.
- Use auto-captions, then **read and fix every word** ("Reef Run" often comes out wrong).

## Beginner editing techniques

- **Cut on the word.** Each shot changes when the narration names it.
- **Crop, don't shrink.** Scale 16:9 footage up to fill the 9:16 frame, then slide it left or right so the shark or
  fish is in the middle.
- **Split screen for the hearing beat only.** Put two 16:9 clips stacked (each 1080×608): the shark on top, the fish
  below. It shows both sides without any effects. Make sure "SHARK HEARD YOU" (bottom-right of the fish's screen) is
  visible, and zoom the lower clip slightly toward it if needed.
- **One push-in at most** (a slow zoom from 100 % to 110 %) on the ripple. No glitches, shakes, whooshes or flashes.
- **Cuts only.** No transitions. A hard cut keeps the energy.

## Alternative openings

1. "In this game, you and your friends are tiny reef fish, and one of you is a shark that can hear everything you say."
2. "In this game, you and three friends hide from a great white shark in a school of about a thousand fish."
3. "In this game, one of your friends is a shark, and the worst thing you can do is talk."

Alternative last lines, if the footage doesn't have a scream:
- "So, quietly, please."
- "My friend found that out the hard way." (only if it's true and they agreed)
- "Whispering doesn't count as quiet, by the way." (only if the mic threshold really works that way in testing)

## Editing checklist (CapCut desktop or DaVinci Resolve, both free)

**Setup**
- [ ] New project, **1080×1920, 60 fps**. Resolve: Project Settings > Timeline resolution 1080×1920 (custom), and
      frame rate 60 (it can't be changed later). CapCut: set 60 fps when exporting.
- [ ] Every clip should be a 60 fps OBS recording from the build. Mixing in 30-fps clips makes those parts stutter.
- [ ] Import from `Marketing/Cuts/` and the Session 01 originals (copies only, never the files in `Marketing/Raw/`).

**Picture**
- [ ] Lay the shots in storyboard order and trim each to the times above.
- [ ] Scale every 16:9 clip to fill the frame and slide it so the subject is centred.
- [ ] Build the split screen for 16–21 s: two clips, each scaled to the full 1080 width, one on top, one below.
- [ ] Line up A and B with the "sync" word or the HUD clock (05 doc), so the ripple and the warning are the same moment.
- [ ] Check that no Steam names show anywhere.

**Sound**
- [ ] Record the narration and drop it in. Move clips so the cuts land on the words.
- [ ] Game audio at about −20 dB under the narration and full in the gaps. Keyframe the volume, or split the clip
      and set each part.
- [ ] The friend's real voice is clear at 16–21 s and nothing talks over it.
- [ ] No music, or very quiet music only before 12.5 s.
- [ ] Loudness: CapCut > Audio > Normalize. Resolve: Fairlight > Normalize to about −14 LUFS.

**Text**
- [ ] Auto-captions, then fix every word by hand.
- [ ] Captions in the middle band, big and outlined, nothing hidden under TikTok's buttons.

**Final checks**
- [ ] 25–35 s total.
- [ ] Every shot is real gameplay, and the bite really follows the voice.
- [ ] Watch it on a phone with sound off: does it still make sense?
- [ ] Watch it with sound on: is any word hard to hear?
- [ ] Export H.264, 1080×1920, **60 fps**, high bitrate (CapCut: 1080p / 60 fps / High).
- [ ] Save the project and the export in `Marketing/Out/` with the date in the name.
