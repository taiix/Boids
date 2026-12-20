"""Generates KICKSTARTER_COPY_SHEET.html (v2): every Kickstarter editor field with a Copy button.
Content mirrors 15_CAMPAIGN_COPY_V2.md and 05_REWARD_TIERS.md (v2). Run from kickstarter/: python tools/make_copy_sheet.py
Text inside [[double brackets]] is rendered highlighted: those are facts only the team can supply.
"""
import html
import re

GOAL = "14000"
F = []  # (section_id, section_title, [ (label, meta, value, note_or_None, maxlen_or_None) ])


def sec(sid, title, fields, intro=None):
    F.append((sid, title, intro, fields))


VAT = "[[VAT line, per your accountant: Kickstarter recommends \"Prices exclude VAT; it's added in the Pledge Manager\"]]"
KEYS = "Steam keys are delivered through Kickstarter's Pledge Manager. Reef Run is PC (Windows) on Steam. " + VAT

sec("basics", "1 · Basics", [
    ("Project title", None, "Reef Run: you are a fish, and the shark can hear you", None, 60),
    ("Subtitle", None, "An online game for groups of friends. Fish hide in a school and finish tasks together. The shark listens to your voice chat.", None, 135),
    ("Category", None, "Games › Video Games", None, None),
    ("Location", None, "[[your city]], Netherlands", None, None),
    ("Funding goal (EUR)", None, GOAL, "v3 goal. Lean alternative €6,000 (all founder hours unpaid). Your decision, 03 §1.", None),
    ("Campaign duration (days)", None, "30", "Fixed 30 days. Steam's key rules allow 30 at most.", None),
], "Project image: kickstarter/assets/visuals/ks_project_image_1920x1080.png · Project video: the real gameplay trailer only (never the animatic).")

T = [
    ("Ripple", "€5 · no limit · Jun 2027", "Thank you! Your name goes into Reef Run's in-game Supporters credits, you get the Backer role in our Discord, and a 4K wallpaper pack of the reef. No copy of the game is included."),
    ("Early Diver", "€12 · limit 120 · Jul 2027", "1 Steam key for Reef Run: backer beta (planned July 2027), then the full game at release. Your name in the Supporters credits. Limited to the first 120 backers.\n\n" + KEYS),
    ("Diver", "€15 · no limit · Jul 2027", "1 Steam key for Reef Run: backer beta (planned July 2027), then the full game at release. Your name in the Supporters credits.\n\n" + KEYS),
    ("Dive Buddies", "€26 · no limit · Jul 2027", "€13 a seat. 2 Steam keys for Reef Run (beta + full game), one for you and one for a friend, and 2 names in the Supporters credits.\n\n" + KEYS),
    ("Pod of Four", "€44 · no limit · keys Jul 2027, pattern at release", "€11 a seat. Reef Run is a 4-player game, and this is the one for your group: 4 Steam keys (beta + full game) to share, 4 names in the Supporters credits, and Pod Stripes, a matching fish pattern only pack backers get.\n\n" + KEYS),
    ("Founding Pod", "€99 · no limit · keys Jul 2027, rest Dec 2027", "Everything in Pod of Four, plus 4 Founder cosmetic sets (a \"Founder Fin\" fish pattern and an \"Old Scar\" shark skin, exclusive to Kickstarter backers), 4 names in the Founders credits, and the digital \"Making of Reef Run\" PDF.\n\n" + KEYS),
    ("Name the Trawler", "€199 · limit 10 · Dec 2027", "1 Steam key, the Founder cosmetic set, your name in the Founders credits and the Making-of PDF, plus your name (or your group's) painted on the hull of the trawler that drags its net across the reef. One backer name shows per round, rotating. Names are checked by us and must suit a PG-13 game. Limited to 10.\n\n" + KEYS),
]
rew = []
for name, meta, desc in T:
    rew.append((f"{name} · title", meta, name, None, None))
    rew.append((f"{name} · description", None, desc, None, None))
sec("rewards", "2 · Rewards (v2 prices)", rew, "Reward images (3:2, no overlaid text): kickstarter/assets/visuals/rewards_3x2/reward_*.jpg · Shipping: Digital reward (no shipping).")

STORY = [
    ("3.1 · Opening (under the hero GIF: v5_shark_hunt.webp)", "Reef Run is an online game where one player is a great white shark and everyone else is a small reef fish. The fish have one round to finish their tasks and swim out. The shark has to catch them first.\n\nYou talk to each other on proximity voice, and some tasks only work if you do. The catch is that the shark hears you too. Every voice shows up on its screen as a ripple, right where it came from."),
    ("3.2 · Facts list", "Players: built for four. The lobby takes 2 to 10, and the host picks how many sharks.\nRound: 5, 7.5 or 10 minutes, or a length you set yourself\nPlatform: PC (Windows), on Steam\nPlanned price: €12.99. Backers from €12.\nPlay it: backer beta July 2027, release Q4 2027"),
    ("3.3 · The shark hears you", "Hide-and-seek games usually go quiet when the hunter is close. Here you can't just go quiet, because the tasks make you talk. Two fish each see half of a code, for example, and have to read it out to each other.\n\nTalk near the shark and a ripple appears on its screen at the spot your voice came from. Up close it is accurate. Further out it is off by a few metres, so a quiet word from far away can still get past.\n\n(image: ks_the_twist_explainer_1360x820.png, caption: A diagram, not footage. In game the ripple is smaller.)"),
    ("3.4 · Playing the shark", "You are faster than anything else on the reef, and you can't tell the players from the other fish by looking. You work it out by listening, and by watching which fish swims like it has somewhere to be.\n\nVoices leave ripples. Laughing leaves bigger ones.\nSonar pings once and lights up the moving player fish. Then it needs time to recharge.\nThe lunge is a burst of speed with your mouth open. Miss by a little and you still graze them."),
    ("3.5 · Playing a fish", "You are small and slow and the shark wants you. What helps is a school to hide in, a friend nearby, and a rock between you and the sand.\n\n(GIFs: v5_school, v5_turtle. Captions: Swim into a school and you become one more fish in it. / Freeing the turtle takes two fish biting matching ropes together.)\n\nThere are jobs all over the seabed: free the turtle, patch a leaking drum, replant coral, untangle a line, push trash into a net together, and a code puzzle for two. Finish ten and the exit opens.\n\nEach fish also gets a private skill at the start of a round, picked at random. Only that fish knows what it has. One lets you see the shark's ripples, one puts out a fake ripple, one hides your voice in a bubble for a few seconds, and there are six more. Press Q when it matters.\n\n(GIF: v4_03_shoal. Caption: One of the nine skills: Shoal marks the nearest schools on your screen for a few seconds.)\n\nIf you get eaten you are still in the round. Dead players share a small pool of pings. They can point at a spot for the living, drop a decoy ripple, or flash where the shark is."),
    ("3.6 · A new reef every match", "The seabed is rebuilt for each match. A rock mound with a cave through it sits in the middle, a drop-off runs along one edge, one side has a kelp forest and the other a coral maze, and there is open sand where nothing hides you. The edge with the drop-off changes, and that edge is where the exit opens.\n\n(GIF: v4_02_cave. Caption: Through the kelp and into the middle cave.)"),
    ("3.7 · The sea gets involved", "Every round something happens to the reef. There are nine events. A round can also carry a modifier, like a steady current, thicker murk, or a shark with better ears.\n\n(GIFs: v5_orcas, v6_trawler, v5_nightfall, v5_red_tide. Captions: Orcas. For once the shark is the one running. / A trawler net sweeps across. Go under it. / At night, anything that moves leaves a glowing trail. / Red tide hides you and hurts you.)\n\nThe rest are a lightning storm, a jellyfish swarm, a strong current, a sand slide and a cold layer."),
    ("3.8 · How a round ends", "Finish ten tasks and the exit wall lifts. If the clock runs out first, the shark gets one more minute in which it can see every fish that isn't hiding in a school. Survive that and the exit opens anyway. Then everybody runs.\n\n(GIF: v5_escape. Caption: The exit opens.)"),
    ("3.9 · What exists, and what the money is for", "A full online round is playable today: Steam lobbies, proximity voice, the hearing system, the tasks and events above, skills, ghost pings and a new reef each match. It also breaks in ways I only find when other people play, and I need to fix those.\n\n[[Add one true sentence about real playtests: how many people played and what went wrong.]]\n\nThe campaign pays for what comes after: fixing what breaks when real groups play, running on modest PCs, a proper tutorial, controller support, push-to-talk and accessibility options.\n\n(image: ks_built_vs_funded_1360x788.png)\n\nBots, consoles, Mac and Linux are not promised at any funding level."),
    ("3.10 · Stretch goals", "The goal pays to finish the game you see here. Anything past it goes into extras, and every stretch goal is free for everyone who owns the game.\n\n€17,500: a fourth task type and an extra cosmetic for every backer\n€21,000: backers vote on a tenth event, plus a Steam Deck pass\n€28,000: six more languages (German, French, Spanish, Brazilian Portuguese, Polish, Dutch)\n€35,000: a commissioned soundtrack\n€56,000: a second map, two more tasks and four months of free updates"),
    ("3.11 · Where the money goes", "(image: ks_funding_allocation_1360x780.png)\n\nA quarter of the money never reaches the game. It goes to Kickstarter and payment fees, failed payments, VAT and tax. I'd rather say that up front.\n\nAbout 1,100 hours of work are left. Roughly half of them stay unpaid even if the campaign funds."),
    ("3.12 · Dates", "(image: ks_roadmap_1360x700.png)\n\nThere is slack built into the release date. If something slips anyway you'll hear it from me first, with the reason."),
    ("3.13 · Who is making this", "[[Your words, first person: who you are, why a shark, what game night or playtest started it. Two or three sentences.]]\n\nThe studio is Unacite Studio, in the Netherlands. [[Say how many of you there are and since when. The page is written as \"I\": change to \"we\" if there are two.]]\n\nEverything on this page was captured from the game.\n\n(image: a real photo of you)"),
    ("3.14 · Can't back it today?", "You can still help by wishlisting it on Steam or coming to play a test round on Discord. Both are free.\n\n(image: Steam wishlist banner, only once your Steam app exists. Discord banner: https://discord.gg/8KTgjVyWam)"),
]
sec("story", "3 · Story (v3, rewritten 2026-12-13)",
    [(l, None, v, None, None) for l, v in STORY],
    "Images: ks_funding_allocation_1360x780.png under 3.7, ks_roadmap_1360x700.png under 3.8, reward cards under the rewards. All GIFs: kickstarter/assets/gifs/ (upload the .webp).")

sec("risks", "4 · Risks and challenges", [("Risks", None,
    "Small team. If I get ill or burn out, things slow down. The goal only covers a game that already runs, plus polish, so a delay costs time and not the whole project.\n\n"
    "Online games break in odd ways. Backers get a beta months before release. Fixing bugs is the biggest line in the budget.\n\n"
    "You need other people. It's a group game. The lobby browser and our Discord help you find a group, and the pack tiers make seats cheaper. There are no bots.\n\n"
    "No servers to switch off. One player in each match hosts it over Steam, so the game doesn't depend on me paying a server bill.\n\n"
    "Dates can move. There is slack in the schedule. If something slips I'll tell you why.", None, None)])

sec("ai", "5 · Use of AI (must be accurate)", [
    ("Other AI use (coding)", None, "We used an AI coding assistant to help write and debug parts of the game's code and tooling. Every system was designed, reviewed, tested and integrated by us. [[Confirm and adjust the scope honestly.]] No AI-generated art, models, music or sound is in the game, and the fish schools use a classic flocking algorithm (boids), not machine learning.", None, None),
    ("AI-generated content (only if you keep AI-drafted page text)", None, "First drafts of this page's text were written with an AI assistant and edited by the developer. [[Delete this field if you rewrite the page text yourself, then answer No to the page question. Recommended, see AI_TELLS_CHECKLIST.md.]]", None, None),
])

FAQ = [("Platforms?", "PC (Windows) on Steam."), ("How many players?", "It was designed around four, one shark and three fish. The lobby takes 2 to 10 and the host chooses how many are sharks. Four is still the sweet spot."),
       ("Mic required?", "Strongly recommended. Push-to-talk and open mic are both supported (planned)."), ("Shark every round?", "No. Sharks are picked at random each round."),
       ("Is there a demo?", "[[Yes, link / at Steam Next Fest Feb 2027]]"), ("When do I play?", "Beta in July 2027, full release in Q4 2027."),
       ("Price on Steam?", "Planned €12.99. Our best backer price will be matched by a launch discount."), ("How do I get my key?", "Through Kickstarter's Pledge Manager after the campaign."),
       ("Late pledges?", "Not until the game is on sale. Steam's rules don't allow selling keys before release."), ("Taxes?", VAT)]
sec("faq", "6 · FAQ (top 10)", [(f"Q: {q}", None, a, None, None) for q, a in FAQ])


def esc(t):
    return re.sub(r"\[\[(.*?)\]\]", lambda m: "<mark>[[" + m.group(1) + "]]</mark>", html.escape(t, quote=False))


src = open("KICKSTARTER_COPY_SHEET.html", encoding="utf-8").read()
head = src[:src.index("<body>")].replace("REEF RUN Copy Sheet", "Reef Run Copy Sheet")
script = src[src.index("<script>"):]
out = [head, "<body>\n<main>",
       "<h1>Reef Run: Kickstarter copy sheet (v3)</h1>",
       f"<p class=\"meta\">Individual Dutch project · EUR · goal €{int(GOAL):,} · v3 story rewritten 2026-12-13; tiers from 05 v3. Re-check numbers in <code>03_funding_model.xlsx</code> on the day you submit.</p>",
       "<div class=\"warn\"><strong>Draft only.</strong> Save the draft. <strong>Don't click \"Submit for review\" or \"Launch\".</strong> Highlighted <mark>[[…]]</mark> parts are facts only you can supply. Steam-key tiers need Reef Run's own Steam app first (12 B2).</div>",
       "<nav>" + "".join(f"<a href=\"#{sid}\">{html.escape(t.split('·')[-1].split('(')[0].strip())}</a>" for sid, t, _, _ in F) + "</nav>"]
for sid, title, intro, fields in F:
    out.append(f"<h2 id=\"{sid}\">{html.escape(title)}</h2>")
    if intro:
        out.append(f"<p class=\"img\">{esc(intro)}</p>")
    for label, meta, value, note, mx in fields:
        dm = f" data-max=\"{mx}\"" if mx else ""
        m = f"<span class=\"meta\">{html.escape(meta)}</span>" if meta else ("<span class=\"meta\"></span>" if mx else "")
        out.append(f"<div class=\"field\"{dm}><div class=\"head\"><span class=\"label\">{html.escape(label)}</span>{m}</div><pre class=\"val\">{esc(value)}</pre></div>")
        if note:
            out.append(f"<p class=\"note\">{esc(note)}</p>")
out.append("<h2 id=\"settings\">7 · Settings checklist</h2><ul class=\"check\"><li>Netherlands (individual) · EUR · goal €" + f"{int(GOAL):,}" + " · fixed 30 days</li><li>Late Pledges off · Pledge Over Time off · Pledge Manager on</li><li>Add-ons none · Shipping: digital</li><li>Video: real gameplay trailer only</li><li><strong>Save the draft. Don't submit, don't launch.</strong></li></ul>")
out.append("</main>\n" + script)
open("KICKSTARTER_COPY_SHEET.html", "w", encoding="utf-8").write("\n".join(out))
print("fields:", sum(len(f[3]) for f in F))
