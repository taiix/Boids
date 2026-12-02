#!/usr/bin/env python3
"""
utm.py - make a tagged Steam link for one post and log it.

  python utm.py --source reddit --campaign indiegaming --content clip07
  python utm.py --source tiktok --content spot-the-player-1 --medium video

Prints the link and appends a row to links.csv (date, source, medium, campaign,
content, url) so you can paste it into the Traffic sources tab of the tracker.
Set STEAM_APP_ID once Valve approves the page.
"""
import argparse
import csv
import datetime as dt
from pathlib import Path
from urllib.parse import urlencode

STEAM_APP_ID = "XXXXXXX"  # replace with Reef Run's Steam app id
BASE = f"https://store.steampowered.com/app/{STEAM_APP_ID}/Reef_Run/"


def slug(s):
    return "".join(c if c.isalnum() or c in "-_" else "-" for c in s.strip().lower()).strip("-")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--source", required=True, help="tiktok, youtube, reddit, instagram, discord, email, festival, creator")
    ap.add_argument("--medium", default="social")
    ap.add_argument("--campaign", default="organic", help="e.g. subreddit name or festival name")
    ap.add_argument("--content", required=True, help="which clip or post, e.g. clip07")
    ap.add_argument("--log", default="links.csv")
    a = ap.parse_args()

    params = {
        "utm_source": slug(a.source),
        "utm_medium": slug(a.medium),
        "utm_campaign": slug(a.campaign),
        "utm_content": slug(a.content),
    }
    url = f"{BASE}?{urlencode(params)}"
    new = not Path(a.log).exists()
    with open(a.log, "a", newline="", encoding="utf-8") as f:
        w = csv.writer(f)
        if new:
            w.writerow(["date", "source", "medium", "campaign", "content", "url"])
        w.writerow([dt.date.today().isoformat(), *params.values(), url])
    print(url)


if __name__ == "__main__":
    main()
