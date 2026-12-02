# Not looking AI-made: checklist for Reef Run (2026-11-18)

Players and backers punish things that *look* AI-made, even when they aren't: devs have changed capsules after false
accusations. Kickstarter asks whether the page or the project uses AI, including the page text, and studies of
63,000+ campaigns found that disclosing AI lowers the chance of funding. So the goal is work that's honestly human,
and that also looks it.

## Writing (campaign page, Steam page, captions, emails)

Avoid:
- **Em dashes** (—), especially in titles. They're still the punctuation readers most often flag as AI.
- **"It's not X, it's Y" pivots** and "X isn't just A, it's B". This is the most-cited structural tell.
- **Groups of three** used for rhythm, and balanced, careful-sounding sentences.
- **AI-favourite words:** delve, tapestry, testament, seamless, robust, leverage, foster, realm, navigate,
  underscore, intricate, meticulous, elevate, journey, immersive, unleash.
- **Emoji at the start of bullets** (🦈 🎙️ 🐟), and ✅ checklists.
- **Text that praises itself**, filler openers ("Let's dive in"), and endings that sum up the page.
- **Every sentence shaped like a slogan.** Real people write some plain, boring sentences.

Do:
- Write it yourself, out loud, the way you'd explain the game to a friend. Typos you'd fix; quirks you keep.
- Be specific in ways a model wouldn't guess: the playtest where your friend laughed and gave everyone away, the
  bug that made the shark swim backwards, the number of the commit where the school first worked.
- Put faces on it: a real team photo, real names and a video of you talking.

## Images (capsule, key art, Kickstarter graphics)

Avoid:
- A soft, glowing "sheen", a haze in the centre, or a generic polished look with no style.
- Wide-eyed, Pixar-style rendering, or a cartoony sepia tone.
- Wobbly or odd lettering. Use the game's real font (Barlow, already licensed).
- **Art that doesn't match the screenshots.** It's the fastest way to look like an AI asset flip.

Do:
- Use in-engine renders of the actual game, and say so ("every image is from the current build").
- Keep proof of the process: Unity screenshots, layered files, work-in-progress images. Post some as devlogs,
  because behind-the-scenes content is also good marketing.

## Video (TikTok, Shorts, Kickstarter video)

Avoid: TTS voice-overs, AI-generated music, AI B-roll or upscaling, auto-generated caption templates, and
"glow-text" effects.

Do: real gameplay from 0 s, your own voice (even rough), real Discord audio from playtests (with consent), and plain
on-screen text in the game's font. `Marketing/TikTok/reefclips.py` already sets text in white with a dark outline:
no glow and no gradient.

## Your Kickstarter page: what to rewrite (you chose to rewrite it yourself, then set "Use of AI" to No)

Found in the current draft:
1. The **title** uses an em dash: "Reef Run — 3 fish, 1 shark, and it can hear you". A colon or a full stop works.
2. The **Key features** list starts every line with an emoji.
3. **Slogan-like lines:** "the biggest thing on the reef, and the loneliest", "Fish have no weapons. What you have
   is each other", "Dead isn't quiet". Keep any you'd really say, and rewrite the rest plainly.
4. **Every [[…]] placeholder**, above all "Why we're making it". This is the part only you can write, and the part
   that most proves a human made the page.
5. The **risks**, the **FAQ** and the **reward descriptions** were also drafted earlier with Claude. Rewrite them too
   before you switch the disclosure to No.
6. The **"Use of AI" answers** still say the page text was AI-drafted. Change them only once **all** the text is your
   own. If AI-assisted code stays in the game, check the wording in Kickstarter's AI policy before answering.

Keep: the facts (controls, events, tiers, prices), the structure, and the line "Every GIF on this page is real
gameplay". It's true, and it's your strongest proof.

Sources: Kickstarter AI disclosure help page; ICIS 2025 / VCU studies of 63,829 Kickstarter campaigns; PC Gamer,
"Spammy AI-generated capsule art is a pox"; Creative Bloq, "How should game developers respond to AI art
accusations?"; PRSA (April 2026) on em dashes; Decrypt on negative parallelism.
