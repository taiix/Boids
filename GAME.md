# Reef Run

*An online 3-v-1 hide-and-seek game on a coral reef. Three small reef fish try to survive. One great white shark hunts them, and it can hear them talk.*

Studio: **Unacite Studio** · Engine: **Unity 6 (6000.6), HDRP** · Networking: **Mirror over Steam** · Platform: **Windows PC (Steam)**

This document describes the game as it is in the repository on 2026-12-03. Numbers are the values in the code. Anything not yet tested is marked **(untested)**.

---

## Contents

1. [The pitch](#1-the-pitch)
2. [A round from start to finish](#2-a-round-from-start-to-finish)
3. [Playing as a fish](#3-playing-as-a-fish)
4. [Playing as the shark](#4-playing-as-the-shark)
5. [Voice: talking is dangerous](#5-voice-talking-is-dangerous)
6. [Tasks and minigames](#6-tasks-and-minigames)
7. [World events](#7-world-events)
8. [After you're out](#8-after-youre-out)
9. [Controls](#9-controls)
10. [The reef](#10-the-reef)
11. [Fish species](#11-fish-species)
12. [Look, sound and feel](#12-look-sound-and-feel)
13. [Menus, lobby and HUD](#13-menus-lobby-and-hud)
14. [Tech overview](#14-tech-overview)
15. [Scenes](#15-scenes)
16. [Developer tools and shortcuts](#16-developer-tools-and-shortcuts)
17. [Balance](#17-balance)
18. [Marketing, website and community](#18-marketing-website-and-community)
19. [Credits and licences](#19-credits-and-licences)
20. [Known issues and open questions](#20-known-issues-and-open-questions)
21. [Where to find things](#21-where-to-find-things)

---

## 1. The pitch

**One of you is the shark, and it can hear you.**

- **4 players** in a Steam lobby: **1 great white shark** and **3 reef fish**.
- The fish hide among **about a thousand AI fish** swimming in real flocks, eat to stay alive and finish co-op tasks that shorten the clock.
- The tasks need the fish to talk over **proximity voice**. When a fish talks within the shark's earshot, the shark sees a ripple where the voice came from.
- When the clock runs out, one wall of the arena lifts. The fish race for the gap. **The fish win if more than half of them escape.**

Fish have one team ability: the **Reef Pulse** (once per round, shared). Otherwise they survive by hiding, staying calm and working together.

---

## 2. A round from start to finish

| Phase | What happens |
|---|---|
| **Lobby** | The host opens a Steam lobby (friends-only or public, up to 4 players) and picks the survival clock: **5:00, 7:30 (default) or 10:00**. Everyone readies up. Lobby voice chat is on. |
| **Dive** | A launch animation plays for everyone while the island scene loads. Roles are handed out: one shark, the rest fish. Fish spawn scattered through a volume; the shark spawns at a fixed point. The start banner tells each player their goal ("Survive and escape" / "Hunt down all other players"). |
| **Survival** | The clock runs down. Fish hide, eat and do tasks. Each finished task takes time off the clock (rewards are scaled by `taskRewardScale = 1.5`). Every couple of minutes a **world event** hits the reef. |
| **Escape** | When the clock hits zero, a random wall rises out of the water with a curtain of bubbles. Every fish is revealed to the shark. A marker points each fish to the way out. |
| **Result** | **Fish win** if more than half escape (`escaped * 2 > fish`). Otherwise the **shark wins**. A round-over screen shows each player's outcome. |

Each player's outcome is one of: **Alive, Escaped, Eaten, Died** (starved or other damage) or **Left**. The shark is out only if it starves or quits; then every fish still in the water counts as survived.

---

## 3. Playing as a fish

### Staying alive
- **Health 100, hunger 100.** Hunger drains at 0.6/s. At zero hunger the fish starves at 4 health/s. At zero health it dies.
- **Food pellets** drop at the surface (one every 4 s, up to 12 at a time) and sink slowly. Swim up and press **E** to eat: +30 hunger.
- Damage makes a fish **bleed for 20 s**, leaving blood in the water.

### Hiding
- **Join the school (F):** within 6 m of a flock, the fish becomes a real boid for 5 s, shrinking to school size and swimming with the flock. The player's controls are suspended while blended.
- **Hide in the sand (hold C on the seabed):** the fish buries itself and the shark can't see or lock it. Stay calm by tapping **Space** on the heartbeat. An off-beat tap is a twitch, which makes a ripple the shark can hear.
- Kelp forests and coral reefs are cover. Seaweed bends out of the way as bodies swim through.
- Dragging along the seabed leaves **furrows in the sand** that fade over time and can be followed.

### Teammates
- Every other living fish has a soft **glow that shows through fog and rock**, plus a name tag and distance, on fish screens only. The shark never sees it.
- **Tag a task (G or middle mouse):** marks the task you're looking at for yourself, with its distance, held at the screen edge when it's out of view.
- **Reef Pulse (R / LT):** once per round for the whole team. A sonar wave spreads through the reef (deep boom, soft camera shake) and every living fish gets a marker on every task still to do, with its painted icon, kind and distance, through rock and held at the screen edge; markers appear as the wave reaches them and fade after about 22 s. The shark sees the wave and gets a marker on exactly where it was sent from, but is never sent the task list. The host decides (first press wins), and only living fish connections receive the task positions.

### Guidance
- **Tasks Info panel (top left, TAB / D-pad up):** the round's tasks and the team's shared progress (turtle rope pairs, trash sunk, puzzles, stations). Expanded it explains each task, lists the station minigames one by one and gives a short survival guide.
- **Round briefing:** three beats (do tasks, stay hidden, get out) plus the Reef Pulse, under the role banner. Full for a player's first 3 rounds as a fish, one line after that.
- **Hints:** the first times a player meets food, a school, each task, the shark, their own voice and each world event, a short hint bottom left. One at a time, each shown once (world events twice), gone when you do the thing or on TAB. Stored in PlayerPrefs.

### Getting caught
- When the shark catches a fish it shakes it for **4.5 s**. **Mash to break free.** The weaker the fish, the faster it has to mash.
- Breaking free costs 30 health (never fatal on its own), shoots the fish out at 10 m/s and **dazes the shark for 3 s**: it can't swim or bite.
- A fish caught while still **wounded from a graze** can't break free and is swallowed in 1.5 s.

---

## 4. Playing as the shark

| Tool | Key | Details |
|---|---|---|
| **Bite** | Left mouse | Short dash (12 m/s, 0.18 s), 0.6 s cooldown. Eats whatever is in its mouth. |
| **Lunge** | Q | Long dash (26 m/s, 0.5 s), 4 s cooldown. Cut short into a bite if it reaches a fish. |
| **Sonar** | R | Shows every **moving** player fish within **40 m** for 2.5 s. 25 s cooldown. A fish that keeps still doesn't show. |
| **Lock target** | F | Focus the fish nearest the middle of the screen. It's tinted and bracketed, and bites go for it. |
| **Cycle target** | Tab | Step to the next fish in view. |

- **Near misses:** a fish just outside the mouth but ahead of the head (within 1.8 m, 40° cone) is snapped up anyway. A player fish within 2.6 m of a bite that caught nothing is **grazed**: 15 damage, bleeding for 12 s, and can't break free if caught again while wounded.
- **Eating school fish** feeds the shark (+20 hunger; a player fish gives +60). The flock parts around the shark and closes again behind it.
- **The shark never dies.** At zero health (orcas, the trawler net, starving) it's **stunned for 6 s**, sinks limp, then recovers. Hurt, it swims slower.
- The shark sees further and clearer than the fish (see [Look](#12-look-sound-and-feel)), and it's shown where fish finish tasks.

---

## 5. Voice: talking is dangerous

The core idea of the game.

- **Proximity voice** through Steam (Opus): you hear anyone within **30 m**, full volume within 3 m, fading with distance.
- The shark hears fish **muffled** (900 Hz low-pass).
- Every 0.8 s the host checks who the shark can hear. A fish talking within earshot shows the shark a **ripple**: exact within **12 m**, off by up to **8 m** at the edge of earshot.
- A fish heard clearly is **tinted and lockable for 2 s**, and its own HUD says **SHARK HEARD YOU**.
- **Lobby voice** works before anyone has a body. **Dead players** talk on their own channel the living can't hear.
- Settings has a mic check, open-mic sensitivity, voice volume and "hear myself". The input device is chosen in Steam's own voice settings.

---

## 6. Tasks and minigames

Fish find tasks by exploring, tagging them, or with the team's one Reef Pulse a round. Every task shaves time off the survival clock. `ReefTasks` is the one list of tasks and where they are.

### Co-op tasks
| Task | How it works |
|---|---|
| **Turtle rescue** | A loggerhead is caught in a ghost net, held by four ropes. Knots go in pairs that must be bitten **at the same time** (press E, 2.1 s of biting). Each knot's word (SHELL, STAR, ...) shows only to the fish at that rope, so the fish have to talk. A new turtle and spot each round; other turtles swim free. |
| **Trash clean-up** | Push trash into sinkholes (new spots each round). Small pieces move for one fish; the **net ball needs two fish pushing in sync** (hits within 0.3 s of each other). Pushing is a timing gauge: press Space as the needle passes the orange boxes. |
| **Sequence task** | Two fish share one station. Over 3 rounds (3, 4, 5 arrows) one fish sees the arrows and reads them out; the other enters them. They swap each round. |

### Station minigames (solo, placed in code each round)
| Station | Minigame |
|---|---|
| **Leaking drum** (2 per round) | A pressure needle drifts. Tap A to vent and D to pump to hold it in the green band, which narrows as the seal builds. Too long in the red and it bursts. |
| **Bleached coral** (3) | Scrub off algae by tracing circles with the mouse or right stick. Too fast stirs up sand and loses work. |
| **Tangled line** (2) | Drag knots until no two lines cross (red lines cross, teal ones are clear). |

Approach a station and press **E**: the fish stops, the camera turns to it and the minigame opens. Moving away, pressing E again or dying closes it.

---

## 7. World events

One event every couple of minutes during the survival phase, never the same as either of the last two. They affect fish and shark alike.

| Event | Effect |
|---|---|
| **Strong current** | Pushes everyone one way. |
| **Trawler** | After an 8 s warning a boat drags a net wall to wall at 4 m/s, hanging to 60% of the depth. Dive under it. Caught: carried 3 s, 25 damage to fish, 15 to the shark. |
| **Nightfall** | The reef goes dark; anything moving leaves a glowing plankton trail. |
| **Lightning storm** | Dark and choppy, lit by flashes; the water churns near the surface. |
| **Cold layer** | A band of cold water slows everyone inside it. |
| **Jellyfish** | A swarm drifts through; touching one stings. |
| **Sand slide** | A quake raises sand clouds along the seabed. |
| **Red tide** | A toxic patch drifts across: lose health and see little inside it. |
| **Orcas** | After a 6 s warning, **two killer whales hunt the shark** for 90 s, one from behind while the other cuts it off. At most once a round. |

---

## 8. After you're out

- **Spectate:** left click for the next player, right click for the previous. The shark comes first, then fish still in the water.
- **Dead channel:** voice with everyone else who's out.
- **Ghost hint (G):** once per round, shows the shark to the living fish for 3 s.

---

## 9. Controls

Keyboard and mouse, plus any controller through **Steam Input** (Xbox, PlayStation, Switch Pro, Steam Deck). On-screen prompts switch to the right glyphs for the controller in use. Menus are fully navigable by controller, and text fields open Steam's on-screen keyboard.

| Action | Keyboard / mouse | Xbox-style pad |
|---|---|---|
| Swim | WASD | Left stick |
| Look / aim | Mouse | Right stick |
| Rise | Space | A |
| Dive / hide in sand | C or Left Ctrl | B |
| Sprint | Left Shift | Left stick click |
| Free look | Right mouse | LB |
| First person | V | Right stick click |
| **Fish:** eat / use / bite rope | E | X |
| **Fish:** join school | F | Y |
| **Fish:** tag task | G or middle mouse | RB |
| **Fish:** Reef Pulse (once per team) | R | LT |
| **Fish:** Tasks Info / put a hint away | TAB | D-pad up |
| **Shark:** bite | Left mouse | RT |
| **Shark:** lunge | Q | LT |
| **Shark:** sonar | R | Y |
| **Shark:** lock target | F | X |
| **Shark:** cycle target | Tab | RB |
| **Spectating:** next / previous | Left / right mouse | RB / LB |
| **Spectating:** ghost hint | G | Y |
| Arrow puzzle | WASD/arrows, Enter, Backspace | D-pad, A, B |
| Lobby ready | R | X |
| Pause menu | Esc | Menu |
| Hide HUD (screenshots) | F1 | |
| 4K screenshot | P | |

The pause menu doesn't pause the game (it's online). It frees the cursor and offers Resume, Settings, Back to Lobby, Main Menu and Quit.

---

## 10. The reef

- **One arena:** a seabed fenced by glass walls, around an island. Above the surface: waves, seagulls and the trawler.
- **Seabed:** generated from noise and GPU erosion every match, shared with every player over the network so everyone sees the same ground. Surrounded by more terrain so it doesn't end at the edge. Sand is a hex-tiled Shader Graph with wave ripples and long swells.
- **Coral reefs:** a few proper reefs (rock mounds in the middle, big colonies, sand channels) rather than coral sprinkled everywhere. Placed from a shared seed so every machine has the same reef.
- **Kelp forests:** clumps of rigged seaweed that springs aside as you swim through.
- **Rock formations:** three large hand-placed set pieces dropped onto the generated seabed.
- **Wildlife (ambience):** schools of reef fish, free-swimming sea turtles, ammonite schools, seabed crabs that wave and startle, seagulls that float, take off and land.
- **Schools:** about a thousand boids in a dozen regional schools of mixed species, simulated with Burst/Jobs. They flee the shark and part around it.

---

## 11. Fish species

Player fish are given the least-used playable species, so the three fish usually look different.

| Species | Playable | In schools |
|---|---|---|
| Clownfish | Yes | Yes |
| Emperor angelfish | Yes | Yes |
| Butterflyfish | Yes | Yes |
| Moorish idol | | Yes |
| Mackerel | | Yes |
| Yellow tang | Dropped (plain texture read as a broken shader) | |
| Pink fish (the original) | | Yes |

School fish swim by vertex shader (a hinged tail plus flapping side fins), which is far cheaper than skinned animation. The original rig comes back only while a fish is in the shark's mouth.

---

## 12. Look, sound and feel

### Visuals
- HDRP water surface and underwater rendering: caustics, volumetric fog, art-directed sunbeams and drifting specks, a turquoise reef grade.
- **Per-role vision:** fish get a cold, grainy, tunnel-visioned look with short view distance; the shark gets a clear, warm look and sees much further.
- **Water effects:** bubbles, a refraction shockwave on violent bites, real 3D splashes (from a Blender liquid sim) and surface craters when a body breaks the water, blood clouds and trails, dash bubbles and lunge streaks, sand kicked up near the seabed.
- **Shark eating:** a violent devour animation (gape, snap, thrash, chomp).

### Game feel
Camera shake, squash and stretch, banking into turns, body undulation from head to tail, and other local, cosmetic juice on every machine. Nothing here is networked.

### Sound
- **Music by phase:** a menu theme, one of three dark round themes drawn per round, a tense escape theme, silence after the result.
- **Tension layer:** a synthesised drone under every round. For fish, a dissonant layer swells as the shark gets within 40 to 10 m, with a sting at high threat.
- 3D sound effects low-passed underwater, UI clicks, the shark's splash.
- All music and sound is CC0 except one CC-BY sound (see [Credits](#19-credits-and-licences)).

---

## 13. Menus, lobby and HUD

- **Splash:** Unacite / presents / Reef Run logos, drawn while the main menu loads underneath.
- **Main menu:** a live 3D reef behind the menu; every so often a few fish burst past with the shark chasing them. Host, Join (public lobbies worldwide plus friends' lobbies, friends first), Settings, Credits, Quit. "Friends on the reef" chips show friends in a Reef Run lobby with a JOIN button.
- **Lobby ("pre-dive briefing"):** roster of up to 4, ready check, survival clock picker, lobby voice.
- **Settings:** music/effects/master volume, resolution and display, fullscreen, vsync, microphone section with a live mic check.
- **HUD:** survival clock, health and hunger, voice panel (SHARK HEARD YOU), prompts, task progress, shark cooldowns and target brackets, the round's banners and the escape marker. For fish: the Tasks Info panel, Reef Pulse chip, briefing and hints (`FishGuide`).
- **Style:** a hand-painted "Waterline" skin (Krita-painted sprites) and painted shader looks (gouache, caustic light, through-water) running as UI Toolkit filters. Panels lean like the italic display type. Font: Barlow / Barlow Condensed.

---

## 14. Tech overview

| Area | How it's done |
|---|---|
| Engine | Unity 6000.6, HDRP 17.6 |
| Networking | Mirror, host-authoritative, over Steam (FizzySteamworks). Steamworks.NET for lobbies, voice, input |
| Steam App ID | **480 (Spacewar test app)** until Reef Run has its own. `steam_appid.txt` is copied next to the build by a post-build step |
| Flocking | `BoidsManager`, Burst/Jobs; flock state synced from host (`FlockNetSync`) |
| Seabed | Generated each match, heights sent from host (`TerrainNetSync`); vegetation from a shared seed |
| Movement | `FishMotor` (momentum physics, thrust along the body) driven by `FishController` or AI; `FishOrbitCamera` is the aim |
| Voice | Steam capture + Opus, Mirror transport, server decides who receives, Unity 3D audio for playback |
| Input | Unity Input System for keyboard/mouse; Steam Input action sets (fish, shark, spectator, puzzle, menu) for controllers |
| UI | UI Toolkit everywhere (menus, lobby, HUD, minigames) |
| Logging | `MatchLog` writes one CSV per match per machine to `AppData/LocalLow/<company>/<product>/MatchLogs` |

---

## 15. Scenes

| Scene | In build | Purpose |
|---|---|---|
| `Splash` | 0 | Empty first frame; plays the splash while the menu loads |
| `01 - MainMenu` | Yes | Main menu over the reef chase |
| `00 - Bootstrap` | Yes | NetworkManager and Steam objects, which survive scene loads |
| `02 - ReefRunLobby` | Yes | Lobby |
| `03 - Island` | Yes | The match |
| `IslandTest` | Yes | Offline sandbox for testing |
| `MarketingShowcase` | | Photo mode for Steam screenshots and capsule art |
| `FishControls`, `Island tasks` | | Older test scenes |

---

## 16. Developer tools and shortcuts

**In Play mode (Editor / dev):**
| Key | Does |
|---|---|
| F9 | Host a dev match from a game scene (`DevHost`) |
| F7 | Skip the survival clock |
| F6 / Shift+F6 | Next world event / orcas |
| F8 | Swap between fish and shark |
| Shift+H | Pause / resume hunger |
| Ctrl+Shift+1..6 | Jump to and start each minigame |
| Ctrl+Shift+T | Toggle the trash minigame |

**Editor menus:**
- *Tools > Fish > Build Species*, *Bake Fin Data*
- *FishGame > Build Sound Library*, *Build Water FX Assets*, *Set Up Coral Reefs*, and builders for turtle, crab, orca, ammonite and seagull assets
- *Tools > Marketing*: the screenshot workflow (shots, contact sheets, capsule plates)
- *Tools > Reef Run > Minigames*

**Build take runner:** `-reefrun-takes` records gameplay clips from a build at a true 60 fps.

---

## 17. Balance

From the bot simulators in `Balance/` (2026-11-17), since no full 4-player playtest data exists yet:

- Before tuning the shark won about 96% of even matches, mostly by re-catching a fish right after it broke free.
- Fixes applied: break-free **dazes** the shark for 3 s; default round 7:30; task rewards ×1.5; easier trash timing; station counts 2 leak / 3 coral / 2 line.
- Result: fish win about **40%** in average vs average 4-player matches.
- Player count matters a lot, because more than half must escape: 3 fish have to get 2 out.

Bots don't model swimming, the shark's hunting or voice coordination, so real `MatchLog` CSVs from playtests should drive the next pass.

---

## 18. Marketing, website and community

| Thing | Where |
|---|---|
| Project facts (what can be said in public) | `Marketing/01_Project_Facts.md` |
| Steam capsules (v2/v3 key art, every store size) | `Marketing/SteamCapsules/` |
| Screenshots, GIFs, clips, TikTok | `Marketing/Screenshots`, `SteamGifs`, `Clips`, `TikTok` |
| Trailer (rebuilt headless in Blender's video editor) | `Marketing/Trailer/` |
| Kickstarter package (NL/EUR, €14k goal, tiers €12 to €199, currently blocked) | `kickstarter/` |
| Website (static Astro, GitHub Pages) | `website/`, live at **reefrun.fun** |
| Discord server | discord.gg/8KTgjVyWam |

House rules for copy: no claim the game is made without AI (the code is AI-assisted), no Steam logo before the distribution agreement, blur Steam names on result screens, and check `kickstarter/AI_TELLS_CHECKLIST.md`.

---

## 19. Credits and licences

- **Models:** great white and reef fish from *Underwater Life Deluxe*; coral from *Coral Reef Decor Pack (HDRP)*; three rock formations "Underwater environment" by ConradJustin (**CC BY**, credited); turtle, crab, orca, ammonite, seagull and minigame props prepared in Blender (`Blender/`, `Art/`).
- **Music and sound:** Kenney and OpenGameArt, CC0, except **"Acid burn" by mikhog (CC-BY 3.0)**, which must stay credited.
- **Fonts:** Barlow / Barlow Condensed (SIL OFL 1.1).
- **Code libraries:** Mirror, FizzySteamworks, Steamworks.NET, Discord SDK, Edgegap plugin.
- Full list: `Assets/Audio/CREDITS.md` and the in-game Credits screen (`GameCredits.cs`). Keep both in step.

---

## 20. Known issues and open questions

- **Round length copy:** the trailer and Kickstarter say "10 minutes"; the default is 7:30 (options 5:00 / 7:30 / 10:00). The main menu text also says 10:00.
- **No real Steam app yet:** App ID 480. Product name in Player Settings may still be a placeholder.
- **Two-player paths untested:** station minigames with 2 real players, the shark seeing a buried fish, the twitch ripple on the shark's screen, the break-free daze, species sync. The client netId-0 bug was fixed on 2026-12-01 in Editor tests; **one real 2-PC Steam match** is still needed.
- **One map**, no full tutorial (just the briefing and hints), no bots, no matchmaking beyond the public lobby browser, no localisation, no achievements or progression.
- **Performance:** CPU-bound, with `BoidsManager` the top cost; HDRP raises the minimum spec.
- **Version label** "v0.4.1 · EARLY ACCESS" in the menu is placeholder text.

---

## 21. Where to find things

| Area | Path |
|---|---|
| Match flow, roles, HUD, events | `Assets/Scripts/FishControls/Match/` |
| Fish and shark bodies, abilities, targeting | `Assets/Scripts/FishControls/` |
| Effects and game feel | `Assets/Scripts/FishControls/Fx/` |
| Voice | `Assets/Scripts/FishControls/Voice/` |
| Seabed, vegetation, wildlife | `Assets/Scripts/FishControls/Seabed`, `Vegetation`, `Wildlife` |
| Co-op tasks | `Assets/TaskFolder/` |
| Station minigames, trash minigame, match log | `Assets/Scripts/Gameplay/` |
| Input | `Assets/Scripts/Input/`, `Assets/StreamingAssets/SteamInput/` |
| Steam, network manager, lobby | `Assets/Scripts/Steamworks.NET/` |
| Menus, lobby, settings UI | `Assets/UI Toolkit/` |
| Flocking | `Assets/Scripts/BoidsManager.cs` |
| Sound | `Assets/Scripts/Audio/`, `Assets/Audio/` |
| Marketing tools | `Assets/Scripts/Marketing/` |
| Balance simulators | `Balance/` |
