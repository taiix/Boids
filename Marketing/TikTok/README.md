# Marketing/TikTok

Turns gameplay MP4s into vertical clips for TikTok, YouTube Shorts and Instagram Reels. It only writes files and
never posts anything.

- `reefclips.py`: for each row of `hooks.csv` it crops to 9:16 (1080×1920), sets the hook text for 0–3 s, adds a
  3 s end card ("Wishlist Reef Run on Steam"), makes one version per speed (e.g. 1.0 and 1.3), and writes a clean file
  per platform. `--stills N` also pulls N sharp frames per clip for screenshots and mock-ups.
- `hooks.csv`: one row per video. In the `hook` column, `\n` starts a new line. `focus_x` (0 to 1) chooses which part
  of the 16:9 frame the 9:16 crop keeps. Write the hooks yourself: see `kickstarter/AI_TELLS_CHECKLIST.md`.
- `utm.py`: builds a tagged Steam link for one post and logs it to `links.csv`. Set `STEAM_APP_ID` once Valve
  approves the page.

```
python reefclips.py --raw ..\Clips\mp4 --hooks hooks.csv --out out --font ..\SteamCapsules\source\fonts\BarlowCondensed-ExtraBold.ttf
python utm.py --source reddit --campaign indiegaming --content tt01-spot1
```

Needs Python 3.9+ and ffmpeg on PATH (`winget install Gyan.FFmpeg`).
