# Session 01: first multiplayer recording

Goal: real footage of real players, especially **a fish talking and the shark hearing it**. Two machines record:
**A = the shark (host)** and **B = one fish**.

## What the code says (checked 2026-12-01; nothing changed)

**Confirmed in code**
- **The match can start with 2 players.** The host can press Start once everyone in the lobby is Ready, with any
  number from 1 to 4 (`ReefRunLobbyController`: 4 slots, `n >= 1 && ready == n`).
- **The shark is drawn at random** from everyone connected, but only when 2 or more are connected (`minPlayersForShark = 2`).
  With 1 player there's no shark.
- **2 players = 1 shark + 1 fish.** The fish team wins only if more than half escape, so that one fish must escape.
- **The turtle needs 2 fish biting together** and the net ball needs 2 pushing together. **Use 4 players (3 at least)**
  for the turtle shot.
- **You can't pick who is the shark, but F8 swaps roles in real builds** (`allowRoleSwap` is on). F8 turns *you*
  into the other role. It doesn't demote the current shark, so if a friend was drawn as the shark, the host presses
  F8 and the friend presses F8 too. Do it in the first seconds and cut that bit later.
- **Host as shark: probably no longer needed.** The October "client shark can't bite" bug was traced on 2026-12-01 to
  the Dev-only spawn hold and fixed. A client shark now catches the host's fish in a two-Editor test. Keep the host as
  the shark only until manual test 5 passes over Steam.
- **Voice is open-mic** (Steam voice with a loudness gate, Settings > Microphone). Living players hear each other
  within **30 m**. The dead hear everyone, but the living never hear the dead.
- **The ripple:** when a living fish's voice reaches the shark within 30 m, the host sends the shark a ripple. It's
  exact within 12 m and up to 8 m off at 30 m, at most once per hearing interval. **The fish is named (lockable) only
  within 12 m.** The fish gets a warning sound and its voice panel shows the "heard" text.
- **The voices of other players are part of the game's sound.** They come out of the game's own audio, positioned in
  3D. OBS can't put them on their own track.

**Needs an in-game test (not proven)**
- Ripple, lock and HUD warning between **two real machines**. They were only tested inside one Editor.
- **Other players' bodies moving on client screens.** In October, a client's copy of another player stayed frozen
  where it spawned. If that happens over Steam, **machine B would show a frozen shark** and the fish view is
  useless. This is the biggest risk.
- The host shark biting a fish played by a client.
- Whether a client shark can bite. If it can, any player can be the shark.
- Station minigames and sand hiding with real players (never tested with 2).

## Pre-session

### Technical checks (day before, 2 PCs, 15 min)
1. Everyone has **the same, current build**. The build uses Steam test App ID 480 and **friends-only lobbies**, so
   everyone must be Steam friends with the host.
2. Run one short test round with one friend and check the items in **Manual tests** at the bottom.
3. Turn off Steam overlay notifications and Discord overlays. Game Capture records anything drawn *inside* the game
   window.

### OBS settings (both machines)

Your OBS now (profile "Untitled"):

| Setting | Now | For the session |
|---|---|---|
| Resolution | 1920×1080 base and output | OK |
| Frame rate | 60 | OK |
| Format | MKV, auto-remuxed to MP4 | OK: MKV survives a crash |
| Recording encoder | "Use stream encoder" = **x264 on the CPU** | Switch to **AMD HW H.264 (AMF)** at quality ~18–20 (CQP). The game is CPU-bound, and x264 steals frames |
| Recorded tracks | 1 and 2 | OK |
| Track 1 | Desktop Audio (everything Windows plays) | See Audio |
| Track 2 | Mic/Aux, **muted** | **Unmute it**, or track 2 is silent |
| Replay Buffer | **off** | Settings > Output > Replay Buffer: on, **60 s** |
| Save-replay hotkey | **none** | Settings > Hotkeys > "Save Replay": **F5** (the game doesn't use F1–F5) |
| Start/stop recording | F1 / F2 | OK |
| Active scene | "GameScene" with stream overlays and background music | Make a **new scene "ReefRun"** with only *Game Capture* (the Reef Run window). Stream overlays and music would end up in the file |

These are manual changes in OBS. I changed nothing. Machine B needs the same settings. If it has an NVIDIA card,
use NVENC instead of AMF.

### Audio checks
- **Use in-game voice only, no Discord.** Proximity is the mechanic: Discord lets everyone hear everyone and
  breaks it, and it lands on track 1 anyway.
- Best split per machine:
  - **Track 1:** an *Application Audio Capture* source set to the Reef Run window. That's the game plus other players'
    voices.
  - **Track 2:** your mic only.
  - Remove Desktop Audio from both tracks (Edit > Advanced Audio Properties), so Windows sounds and other apps stay
    out.
- **Two tracks don't prove the split works.** Make a 1-minute test recording while a friend talks, then play it back
  in VLC (Audio > Audio Track) or open it in Resolve. Track 1 should have the game and the friend. Track 2 should have
  only you.
- Every player sets their mic threshold in Settings > Microphone, so normal speech opens the mic and breathing doesn't.

### Player permission checklist (ask before recording; a chat message is enough)
- [ ] OK to be recorded, voice included.
- [ ] OK for clips to be posted publicly (TikTok, YouTube, Steam, Reddit…).
- [ ] How they want to be named: nickname, first name, or not at all.
- [ ] They can ask for any clip with them in it to be pulled, before or after posting.
- [ ] Everyone is 18+, or a parent agrees.

### Privacy precautions
- Steam names show in the **lobby and on the round-over screen**. Crop or cut those parts. Also check whether names
  appear anywhere else during play.
- No real names, addresses or personal chatter in posted clips. If something slips out, cut it.
- Close other windows and messages on both PCs. Game Capture only takes the game window, but check that once.

### Sync procedure (lining up A and B later)
1. Both machines press **F1 (start recording) in the lobby**, before the host presses Start.
2. As each round starts, **the host says "sync" out loud**. It's on A's track 2 and on B's track 1, as long as B is
   within 30 m, or in the lobby where everyone hears everyone.
3. Backup sync: the **round clock** on the HUD runs on network time, so both screens show the same time.
4. Keep recording all session. Don't stop between rounds.

## Recording plan (2 hours)

The host is the shark the whole session, unless a manual test showed client sharks can bite. Then rotate.

| Time | What |
|---|---|
| 0:00–0:15 | Everyone joins, permissions, mic thresholds, OBS check on A and B |
| 0:15–0:30 | **Warm-up round.** Learn the controls, nobody worries about footage. Check that B's recording shows the shark moving |
| 0:30–1:45 | **6–7 normal rounds** (~7.5 min plus the escape and the lobby ≈ 10 min each). Keep it a real game |
| 1:45–2:00 | Stop recording, copy the files (After recording) |

**Brief the players once, then let them play.**

- **Everyone:** play to win and talk the way you normally would. Nobody gets lines or cues, and nobody whispers on
  command.
- **Fish:** do the tasks (turtle, trash/net ball, stations) because they help you win, and hide in the schools when
  the shark is near. If you're eaten, keep your mic on: dead players can only talk to each other, and you can say
  anything.
- **Shark (host):** hunt for real. Use sonar (R) and listen for ripples.
- **Player B (fish, recording):** stay with the team when you can. Your view matters most when the shark is close and
  someone talks.

**What the priorities mean on the day** (they happen by themselves; you only make sure the cameras catch them):
1. **The shark hears talking.** It happens whenever fish talk near the shark. A captures the ripple, B captures the
   warning.
2. **Sonar standoff.** The shark pings and the fish choose between freezing and fleeing.
3. **Turtle rescue.** Needs 2 fish. Do it in at least two rounds.
4. **Escape.** Happens every round. Never stop recording before the round-over screen.
5. **Dead chat.** Opportunistic. If B dies, B's recording keeps the ghost channel.

## During recording

**Press F5 (Save Replay) when:**
- the shark turns toward someone who just talked, or the fish's panel warns them;
- a bite, a near miss, a graze, or an escape at the last second;
- sonar, and everyone goes quiet;
- someone laughs, shouts, or says something that sums the game up;
- anything unexpected happens.

When in doubt, press it: F5 costs nothing.

**Timestamps:** OBS shows the elapsed recording time in its status bar. After a moment (between rounds is fine),
write: round number, OBS time on your machine, the HUD clock, and one line on what happened. Use phone notes during
play and `clip_log.csv` afterwards.

**Which machine:** every note starts with **A** (shark) or **B** (fish).

**Useful notes are specific:** "R3 A 00:41:10 HUD 03:12, B talked behind the rock, shark turned and bit, B screamed".
"Funny moment" isn't useful.

## After recording

1. **Store raw files** in `Marketing/Raw/YYYY-MM-DD_S01/A_shark/` and `…/B_fish/` (git ignores `Marketing/Raw/`).
   Take both the full recordings and the `Replay …` files. B sends theirs by USB or cloud link. Don't re-encode with
   WhatsApp or Discord.
2. **Names:** keep OBS's name and add a prefix: `S01_A_2026-12-06 20-14-03.mp4`, `S01_B_…`,
   `S01_A_Replay 2026-12-06 20-31-55.mp4`.
3. **Preserve originals:**
   - Right-click the folder > Properties > Read-only.
   - Copy it to a second drive or cloud.
   - Never edit these files. LosslessCut and the editors always write **new** files into `Marketing/Cuts/`.
4. **Find usable clips:** watch the replay files first, then the log entries. A clip is usable if:
   - it's understandable without explanation;
   - the moment lands within 3 s;
   - the shark or fish is big enough on a phone screen;
   - no names are visible;
   - every voice in it gave permission.

   Mark it in `clip_log.csv`.
5. **Sync A and B:**
   - Put both clips in Resolve or CapCut.
   - Line up the waveform spike of the host's "sync" (A track 2, B track 1). Or match the HUD clock on the same second.
   - Lock them together, then cut between the views.

## Manual tests before inviting friends (two PCs, one friend, ~20 min)

1. **Remote movement:** the client sees the host's shark swim, and the host sees the client's fish swim.
2. **The host shark bites a client fish** and the catch plays on both screens.
3. **The client fish talks within 12 m** of the host shark: the shark sees a ripple and can lock on; the fish hears the
   warning and sees its panel change. Then repeat at 20–30 m: a ripple with no lock.
4. **F8 swap** in the build: two swaps leave exactly one shark.
5. Optional: **a client shark bites the host fish.** If it works, the host-shark rule can go.
6. **OBS test file:** 1 minute at 60 fps, smooth; track 1 has the game and the friend, track 2 has only you.
7. **Replay Buffer:** F5 writes a `Replay` file while the main recording keeps going.
8. **Frame rate with OBS recording:** watch for drops on the shark machine.
9. **Names on screen:** note every place a Steam name shows up.
