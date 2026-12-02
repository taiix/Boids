# Reef Run: project facts

Checked 2026-12-01 against code, project docs and a recorded match. Use only what is in **Confirmed** in public copy.
Anything under **Needs confirmation** stays out of posts until you settle it.

## Confirmed (code or a recorded match)

| Fact | Source |
|---|---|
| Game **Reef Run**, studio **Unacite Studio** | kickstarter docs, trailer end card |
| 4 players online over Steam lobbies: **1 great white shark, 3 reef fish** | lobby flow, `MatchManager` |
| Fish hide in AI schools. The current arena runs **about 1,000 AI fish** in one BoidsManager, split into regional schools | take logs (school clusters of 487–1000 fish), memory notes |
| Proximity voice. A fish that **talks within earshot shows the shark a ripple**: exact within 12 m, off by up to 8 m at the edge of earshot. A clearly heard fish is tinted and lockable for 2 s, and its HUD says SHARK HEARD YOU | `ProximityVoice`, `SharkTargeting` |
| Shark tools: bite, lunge, **sonar** (shows moving player fish within 40 m, 25 s cooldown). Near misses graze: the fish bleeds, and a wounded fish can't break free | `SharkAbilities`, `SharkTargeting` |
| Fish have **no special abilities**. The user decided this on 2026-10-15 | memory note |
| **Survival phase is 450 s (7.5 min)**, then an escape phase. A wall lifts, and **the fish win if more than half of them escape** (`escaped * 2 > fish`) | `MatchManager.roundDurationSeconds = 450`, line 396 |
| **9 world events**: current, trawler net, nightfall (plankton trails), storm, cold layer, jellyfish, sand slide, red tide, orcas (they hunt the shark, at most once a round) | `WorldEventKind` enum |
| Tasks: tangled turtle in a ghost net (two fish bite it free), trash/net balls pushed into sinkholes (the net ball needs 2 fish pushing in sync), sequence tasks | `TangledTurtle`, `TrashMinigame`, `NetworkSequenceTasks` |
| New since 2026-11-17: station minigames (seal a leak, scrub coral, untangle a line) and **hide in the sand** (hold C on the seabed) | `MinigameStations`, `SandHide` |
| Dead players get a dead-only voice channel. Once a round, a ghost hint (G) shows the shark to living fish for 3 s | memory note (feature list) |
| Engine: Unity HDRP. Networking: Mirror over Steam | packages |

## Needs confirmation

1. **Round length.** Code says 7.5 min of survival plus the escape. The brief says ~10 min. The trailer card says
   **"SURVIVE 10 MINUTES"**, and the Kickstarter animatic says the same. Either change the setting or fix the copy.
2. **Steam page approved?** The build still uses `steam_appid.txt = 480` (Valve's Spacewar test app), and the
   Kickstarter notes say keys and the Steam logo depend on a signed distribution agreement. Confirm the real App ID and
   the store URL before any post links to it.
3. **Solo or two developers?** The brief says solo. The Kickstarter animatic's team card lists **two developers
   (Stan and Narnie)**. Public copy must match reality.
4. **"Arrow sequence with another fish."** Sequence tasks exist as network objects, but nothing I read describes
   them as an arrow puzzle. Check how they look in a real match before naming them.
5. **The remote-player bug is still there (tested 2026-12-01, two players in one Editor setup).**
   - The host shark **can** hear, lock onto and catch the client's fish. The fish's HUD shows SHARK HEARD YOU, then
     BREAK FREE!.
   - On the client, the host's shark has `netId 0` and is drawn at **its true position minus its spawn point**:
     exactly (0, +46, +228) off. So it isn't frozen, it's offset. The client also kept a stale copy of the host's
     first body.
   - **Cause (2026-12-01):** on the client, that body's initial spawn snapshot is never applied. Its `netId` stays 0,
     and its NetworkTransform delta baseline stays at zero, which produces "true minus spawn".
   - **Traced and fixed (2026-12-01).** During the Dev spawn hold, a client is "ready" with no body. Mirror only sends
     a client its spawn batch once it has a player, so the host's body was sent outside any batch and parked as
     pending. The batch that came with the client's own body then cleared it.
     - Fix: `CustomNetworkManager.OnServerReady` sends held remote clients an empty SpawnStarted/SpawnFinished pair.
     - Verified: the client sees the host body with the right netId and position, and **a client shark catches the
       host's fish**.
   - The real Steam flow spawns each body in the same call that readies it, so it never had this window. One 2-PC
     Steam test is still worth doing.
6. **Station minigames with 2 real players** are untested, as is a buried fish seen by the shark.
7. **School fish look pale/white** in today's footage, where earlier captures showed blue fish. Today's schools are
   butterflyfish, so this may be correct. But `FishSwim.mat` and the species materials have uncommitted changes. Check
   that the look is intended before you record a lot of footage.
8. **Fish count.** The brief says 1,000–2,000. The current build runs about 1,000. Say "about a thousand" or
   "hundreds of".

## Copy rules carried over from earlier work

- "No AI" can't be claimed: the code is AI-assisted (Kickstarter disclosure).
- No Steam logo before the distribution agreement.
- The round-over screen shows the player's Steam name. Crop it or blur it.
- `kickstarter/AI_TELLS_CHECKLIST.md` is the house checklist for writing copy.
