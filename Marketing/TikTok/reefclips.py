#!/usr/bin/env python3
"""
reefclips.py - turn raw Reef Run gameplay recordings into vertical clips and stills.

What it does (nothing is posted anywhere; it only writes files):
  1. For every row in hooks.csv it cuts the clip, crops it to 9:16 (1080x1920),
     puts your hook text on screen for the first 3 seconds, and adds an end card
     ("Wishlist Reef Run on Steam") for the last 3 seconds.
  2. It makes one version per speed you list (e.g. 1.0 and 1.3) so you can test
     which pacing keeps people watching.
  3. It exports one clean file per platform (no watermarks), named so you can
     tell them apart in your tracker.
  4. With --stills it pulls sharp full-resolution frames for screenshots,
     the Kickstarter page and capsule mock-ups.

Requires: Python 3.9+ and ffmpeg/ffprobe on PATH.

Usage:
  python reefclips.py --raw raw/ --hooks hooks.csv --out out/
  python reefclips.py --raw raw/ --stills 12 --out out/
"""
import argparse
import csv
import json
import os
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

W, H = 1080, 1920
HOOK_SECONDS = 3.0
ENDCARD_SECONDS = 3.0
PLATFORMS = ["tiktok", "shorts", "reels"]

# TikTok/Reels/Shorts cover the bottom ~20% and right edge with their own UI,
# so text sits in the upper-middle band and away from the right edge.
HOOK_Y = int(H * 0.16)
ENDCARD_Y = int(H * 0.40)


def run(cmd):
    r = subprocess.run(cmd, capture_output=True, text=True)
    if r.returncode != 0:
        sys.exit(f"ffmpeg failed:\n{' '.join(cmd)}\n\n{r.stderr[-2000:]}")
    return r.stdout


def probe(path):
    out = run(["ffprobe", "-v", "error", "-print_format", "json", "-show_streams", "-show_format", str(path)])
    info = json.loads(out)
    v = next(s for s in info["streams"] if s["codec_type"] == "video")
    has_audio = any(s["codec_type"] == "audio" for s in info["streams"])
    return {
        "w": int(v["width"]),
        "h": int(v["height"]),
        "duration": float(info["format"]["duration"]),
        "audio": has_audio,
    }


def ff_path(p):
    """Path form ffmpeg filters accept on Windows and Linux."""
    s = str(Path(p).resolve()).replace("\\", "/")
    return s.replace(":", "\\:")


def write_text(tmpdir, name, text):
    p = Path(tmpdir) / name
    p.write_text(text, encoding="utf-8")
    return ff_path(p)


def build_clip(src, row, speed, platform, out_dir, font, logo, tmpdir):
    info = probe(src)
    start = float(row.get("start") or 0)
    end = float(row.get("end") or info["duration"])
    length = (end - start) / speed
    if length < HOOK_SECONDS + ENDCARD_SECONDS + 2:
        print(f"  skip {src.name}: only {length:.1f}s after cutting; needs 8s+")
        return None

    # Crop a 9:16 window out of the source. focus_x 0..1 picks where (0.5 = centre).
    focus_x = float(row.get("focus_x") or 0.5)
    crop_w = min(info["w"], int(info["h"] * 9 / 16))
    crop_x = int(max(0, min(info["w"] - crop_w, focus_x * info["w"] - crop_w / 2)))

    hook_file = write_text(tmpdir, f"hook_{os.getpid()}.txt", row["hook"].strip().replace("\\n", "\n"))
    cta = (row.get("cta") or "Wishlist Reef Run\non Steam").strip().replace("\\n", "\n")
    cta_file = write_text(tmpdir, f"cta_{os.getpid()}.txt", cta)
    fontopt = f"fontfile='{ff_path(font)}':" if font else ""
    end_start = length - ENDCARD_SECONDS

    # Plain white type with a dark outline: readable on water, no glow or gradient effects.
    vf = [
        f"trim=start={start}:end={end}",
        "setpts=PTS-STARTPTS",
        f"setpts=PTS/{speed}",
        f"crop={crop_w}:{info['h']}:{crop_x}:0",
        f"scale={W}:{H}:flags=lanczos",
        "setsar=1",
        (f"drawtext={fontopt}textfile='{hook_file}':fontsize=76:fontcolor=white:"
         f"borderw=6:bordercolor=black@0.85:line_spacing=12:text_align=C:"
         f"x=(w-text_w)/2:y={HOOK_Y}:enable='lt(t,{HOOK_SECONDS})'"),
        f"drawbox=x=0:y=0:w=iw:h=ih:color=black@0.55:t=fill:enable='gte(t,{end_start})'",
        (f"drawtext={fontopt}textfile='{cta_file}':fontsize=80:fontcolor=white:text_align=C:"
         f"borderw=4:bordercolor=black@0.9:line_spacing=14:"
         f"x=(w-text_w)/2:y={ENDCARD_Y}:enable='gte(t,{end_start})'"),
    ]
    filt = "[0:v]" + ",".join(vf) + "[v0]"
    inputs = ["-i", str(src)]
    vout = "[v0]"
    if logo:
        inputs += ["-i", str(logo)]
        filt += (f";[1:v]scale=640:-1[lg];[v0][lg]overlay=x=(W-w)/2:y={ENDCARD_Y - 380}:"
                 f"enable='gte(t,{end_start})'[v1]")
        vout = "[v1]"

    maps = ["-map", vout]
    if info["audio"]:
        atempo = []
        s = speed
        while s > 2.0:
            atempo.append("atempo=2.0")
            s /= 2.0
        atempo.append(f"atempo={s}")
        filt += (f";[0:a]atrim=start={start}:end={end},asetpts=PTS-STARTPTS,"
                 + ",".join(atempo) + "[a0]")
        maps += ["-map", "[a0]"]

    stem = f"{Path(src).stem}__{row.get('id') or 'hook'}__x{speed:g}__{platform}"
    out = Path(out_dir) / f"{stem}.mp4"
    cmd = ["ffmpeg", "-y", "-v", "error", *inputs, "-filter_complex", filt, *maps,
           "-t", f"{length:.3f}", "-r", "30",
           "-c:v", "libx264", "-preset", "veryfast", "-crf", "18", "-pix_fmt", "yuv420p",
           "-movflags", "+faststart"]
    if info["audio"]:
        cmd += ["-c:a", "aac", "-b:a", "192k"]
    cmd += [str(out)]
    run(cmd)
    return out


def extract_stills(src, n, out_dir):
    """Pick n frames spread across the clip, each the most representative of its stretch."""
    info = probe(src)
    step = info["duration"] / (n + 1)
    outs = []
    for i in range(1, n + 1):
        t = step * i
        out = Path(out_dir) / f"{Path(src).stem}__still{i:02d}.png"
        # thumbnail filter picks the least-blurry/most typical frame among the next 30
        run(["ffmpeg", "-y", "-v", "error", "-ss", f"{t:.2f}", "-i", str(src),
             "-vf", "thumbnail=30", "-frames:v", "1", str(out)])
        outs.append(out)
    return outs


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--raw", required=True, help="folder with raw recordings (.mp4/.mov/.mkv)")
    ap.add_argument("--hooks", help="hooks.csv: id,clip,hook,cta,start,end,focus_x,speeds")
    ap.add_argument("--out", required=True)
    ap.add_argument("--font", help="TTF/OTF to use for on-screen text (use your game's UI font)")
    ap.add_argument("--logo", help="optional transparent PNG logo for the end card")
    ap.add_argument("--platforms", default=",".join(PLATFORMS))
    ap.add_argument("--stills", type=int, default=0, help="extract N stills per raw clip")
    a = ap.parse_args()

    if not shutil.which("ffmpeg"):
        sys.exit("ffmpeg not found on PATH. On Windows: winget install Gyan.FFmpeg")

    raw = Path(a.raw)
    out = Path(a.out)
    out.mkdir(parents=True, exist_ok=True)
    platforms = [p.strip() for p in a.platforms.split(",") if p.strip()]

    with tempfile.TemporaryDirectory() as tmp:
        if a.hooks:
            with open(a.hooks, newline="", encoding="utf-8") as f:
                rows = list(csv.DictReader(f))
            for row in rows:
                src = raw / row["clip"]
                if not src.exists():
                    print(f"missing {src}")
                    continue
                speeds = [float(s) for s in (row.get("speeds") or "1.0;1.3").split(";")]
                for sp in speeds:
                    # Same spec on all three apps, so encode once and copy per platform.
                    o = build_clip(src, row, sp, platforms[0], out, a.font, a.logo, tmp)
                    if not o:
                        continue
                    print(f"  wrote {o.name}")
                    for pf in platforms[1:]:
                        dup = o.with_name(o.name.replace(f"__{platforms[0]}.mp4", f"__{pf}.mp4"))
                        shutil.copyfile(o, dup)
                        print(f"  wrote {dup.name}")
        if a.stills:
            sdir = out / "stills"
            sdir.mkdir(exist_ok=True)
            for src in sorted(raw.iterdir()):
                if src.suffix.lower() in (".mp4", ".mov", ".mkv"):
                    for o in extract_stills(src, a.stills, sdir):
                        print(f"  still {o.name}")


if __name__ == "__main__":
    main()
