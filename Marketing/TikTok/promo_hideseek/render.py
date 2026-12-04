"""Reef Run vertical short: "Hide and seek, but your friend is the shark".

Renders 1080x1920 @ 60 fps from real gameplay clips in Marketing/Clips/mp4, with the
voice-over in vo.mp3 (word timings in vo_words.json, made by tts.py), word-by-word
captions, hook card, end card, music and SFX.

    python render.py            -> ReefRun_HideAndSeek_9x16.mp4 next to this file
    python render.py --preview  -> half-res quick check
"""
import json, math, os, subprocess, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
MKT = os.path.normpath(os.path.join(HERE, "..", ".."))
CLIPS = os.path.join(MKT, "Clips", "mp4")
FONT_XB = os.path.join(MKT, "SteamCapsules", "source", "fonts", "BarlowCondensed-ExtraBold.ttf")
FONT_SB = os.path.join(MKT, "SteamCapsules", "source", "fonts", "Barlow-SemiBold.ttf")
LOGO = os.path.join(MKT, "SteamCapsules", "library", "library_logo_1280x429.png")
SFX = os.path.join(MKT, "Trailer", "sfx")
MUSIC = os.path.join(MKT, "Trailer", "music", "Battle_Theme_A_cynicmusic_CC0.mp3")

PREVIEW = "--preview" in sys.argv
W, H, FPS = 1080, 1920, 60
OUT = os.path.join(HERE, "preview.mp4" if PREVIEW else "ReefRun_HideAndSeek_9x16.mp4")
END = 24.8

WHITE, YELLOW, RED = (255, 255, 255), (255, 214, 64), (255, 72, 60)

# timeline start, end, clip, clip in-point, focus x (start, end), focus y, zoom
SEGMENTS = [
    (0.00, 3.30, "b60_51_shark_eats.mp4", 1.70, (0.50, 0.53), 0.50, 1.00),
    (3.30, 5.05, "b60_54_fish_hides.mp4", 2.00, (0.50, 0.50), 0.55, 1.45),
    (5.05, 7.26, "b60_55_fish_in_school.mp4", 0.00, (0.44, 0.50), 0.50, 1.00),
    (7.26, 8.28, "b60_54_fish_hides.mp4", 6.80, (0.42, 0.58), 0.50, 1.00),
    (8.28, 10.02, "b60_50_shark_eyes_school.mp4", 4.50, (0.47, 0.47), 0.50, 1.00),
    (10.02, 13.16, "v3_31_shark_hunt.mp4", 0.00, (0.46, 0.47), 0.50, 1.00),
    (13.16, 15.04, "v3_57_shark_eats_side.mp4", 5.40, (0.50, 0.50), 0.50, 1.00),
    (15.04, 17.50, "v3_37_fish_turtle.mp4", 2.30, (0.51, 0.51), 0.58, 1.60),
    (17.50, 18.51, "v3_45_event_trawler.mp4", 2.30, (0.50, 0.50), 0.50, 1.30),
    (18.51, 20.65, "b60_55_fish_in_school.mp4", 5.50, (0.50, 0.50), 0.55, 1.30),
    (20.65, END, "b60_54_fish_hides.mp4", 0.00, (0.43, 0.47), 0.50, 1.00),
]

# punch-in zoom and flash accents (timeline seconds)
PUNCHES = [2.60, 10.35, 11.14, 14.33, 17.78, 20.65]
FLASHES = [14.33, 20.65]
SHAKES = [2.60, 14.33]

HOOK_LINES = [  # (appear time, text, colour, size)
    (0.10, "HIDE & SEEK", WHITE, 190),
    (1.13, "BUT YOUR FRIEND", WHITE, 140),
    (2.43, "IS THE SHARK", RED, 170),
]
CAPTIONS_FROM = 3.25  # hook card covers the first sentence
RED_WORDS = {"SHARK", "LUNCH", "LUNGE"}
YELLOW_WORDS = {"THOUSAND", "NATURAL", "SONAR", "VOICE", "CHAT", "TURTLES", "GHOST", "NETS",
                "TRAWLERS", "ESCAPE", "DOWN", "FIND", "TINY"}


def ease_out_back(x):
    c1, c3 = 1.70158, 2.70158
    return 1 + c3 * (x - 1) ** 3 + c1 * (x - 1) ** 2


def text_image(text, size, colour, font=FONT_XB, stroke=None):
    f = ImageFont.truetype(font, size)
    stroke = stroke if stroke is not None else max(6, size // 14)
    bb = f.getbbox(text, stroke_width=stroke)
    pad = 30
    im = Image.new("RGBA", (bb[2] - bb[0] + pad * 2, bb[3] - bb[1] + pad * 2), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    org = (pad - bb[0], pad - bb[1])
    # soft drop shadow
    sh = Image.new("RGBA", im.size, (0, 0, 0, 0))
    ImageDraw.Draw(sh).text((org[0] + 6, org[1] + 10), text, font=f, fill=(0, 0, 0, 150),
                            stroke_width=stroke, stroke_fill=(0, 0, 0, 150))
    im = Image.alpha_composite(im, sh.filter(ImageFilter.GaussianBlur(8)))
    ImageDraw.Draw(im).text(org, text, font=f, fill=colour + (255,), stroke_width=stroke,
                            stroke_fill=(8, 14, 24, 255))
    return im


def paste_center(frame, im, cx, cy, scale=1.0, alpha=1.0):
    if scale != 1.0:
        im = im.resize((max(1, int(im.width * scale)), max(1, int(im.height * scale))), Image.BILINEAR)
    if alpha < 1.0:
        a = im.getchannel("A").point(lambda v: int(v * alpha))
        im = im.copy(); im.putalpha(a)
    frame.alpha_composite(im, (int(cx - im.width / 2), int(cy - im.height / 2)))


def segment_reader(seg):
    t0, t1, clip, cin, (fx0, fx1), fy, z = seg
    dur = t1 - t0
    sh = int(round(H * z))  # scaled source height
    sw = int(round(sh * 16 / 9 / 2) * 2)
    x = f"max(0,min(iw-{W},({fx0}+({fx1}-{fx0})*t/{dur})*iw-{W // 2}))"
    y = f"max(0,min(ih-{H},{fy}*ih-{H // 2}))"
    vf = f"fps={FPS},scale={sw}:{sh}:flags=lanczos,crop={W}:{H}:'{x}':'{y}',setpts=PTS-STARTPTS"
    cmd = ["ffmpeg", "-v", "error", "-ss", f"{cin}", "-i", os.path.join(CLIPS, clip), "-t", f"{dur + 0.2}",
           "-vf", vf, "-f", "rawvideo", "-pix_fmt", "rgb24", "-"]
    p = subprocess.Popen(cmd, stdout=subprocess.PIPE)
    last = None
    while True:
        buf = p.stdout.read(W * H * 3)
        if len(buf) < W * H * 3:
            break
        last = buf
        yield buf
    while True:  # hold the last frame if a clip runs short
        yield last


def build_captions():
    words = json.load(open(os.path.join(HERE, "vo_words.json")))
    caps = []
    for i, w in enumerate(words):
        if w["t"] < CAPTIONS_FROM:
            continue
        txt = w["w"].upper().strip(".,")
        nxt = words[i + 1]["t"] if i + 1 < len(words) else w["t"] + w["d"] + 0.8
        end = min(nxt, w["t"] + w["d"] + 0.45)
        key = txt.replace("'S", "").replace("'RE", "")
        col = RED if key in RED_WORDS else YELLOW if key in YELLOW_WORDS else WHITE
        size = 150 if col == WHITE else 170
        caps.append((w["t"], end, text_image(txt, size, col)))
    return caps


def main():
    caps = build_captions()
    hook = [(t, text_image(s, sz, c)) for t, s, c, sz in HOOK_LINES]
    logo = Image.open(LOGO).convert("RGBA")
    logo = logo.resize((960, int(960 * logo.height / logo.width)), Image.LANCZOS)
    tag1 = text_image("1 SHARK  vs  3 FISH", 96, WHITE)
    tag2 = text_image("4-PLAYER ONLINE  ·  reefrun.fun", 58, (190, 240, 236), font=FONT_SB, stroke=5)
    # darkening gradient for the end card (top and bottom)
    gy = np.linspace(0, 1, H)[:, None]
    grad = (np.clip(0.55 - gy, 0, 1) * 1.2 + np.clip(gy - 0.55, 0, 1) * 1.0)
    grad = np.clip(grad, 0, 0.75)

    ow, oh = (W // 2, H // 2) if PREVIEW else (W, H)
    enc = ["ffmpeg", "-v", "error", "-y", "-f", "rawvideo", "-pix_fmt", "rgb24", "-s", f"{ow}x{oh}",
           "-r", str(FPS), "-i", "-", "-c:v", "libx264", "-preset", "medium", "-crf", "17",
           "-pix_fmt", "yuv420p", os.path.join(HERE, "_video.mp4")]
    out = subprocess.Popen(enc, stdin=subprocess.PIPE)

    n = int(round(END * FPS))
    seg_i, reader = -1, None
    for fi in range(n):
        t = fi / FPS
        while seg_i + 1 < len(SEGMENTS) and t >= SEGMENTS[seg_i + 1][0] - 1e-6:
            seg_i += 1
            reader = segment_reader(SEGMENTS[seg_i])
        arr = np.frombuffer(next(reader), np.uint8).reshape(H, W, 3)
        seg = SEGMENTS[seg_i]

        # punch-in (decaying zoom) + shake
        z = 1.0
        for p in PUNCHES:
            if 0 <= t - p < 0.35:
                z = max(z, 1 + 0.10 * (1 - (t - p) / 0.35) ** 2)
        if seg_i == len(SEGMENTS) - 1:  # slow push on the end card
            z *= 1 + 0.06 * (t - seg[0]) / (END - seg[0])
        dx = dy = 0
        for s in SHAKES:
            if 0 <= t - s < 0.25:
                k = 1 - (t - s) / 0.25
                dx, dy = int(18 * k * math.sin(t * 90)), int(14 * k * math.cos(t * 77))
        img = Image.fromarray(arr)
        if z > 1.0001 or dx or dy:
            cw, ch = W / z, H / z
            l, tp = (W - cw) / 2 + dx, (H - ch) / 2 + dy
            img = img.resize((W, H), Image.BILINEAR, box=(l, tp, l + cw, tp + ch))

        frame = img.convert("RGBA")
        if seg_i == len(SEGMENTS) - 1:
            k = min(1, (t - seg[0]) / 0.3)
            a = np.asarray(frame).astype(np.float32)
            a[..., :3] *= (1 - grad * k)[..., None]
            frame = Image.fromarray(a.astype(np.uint8), "RGBA")

        # flashes
        for fl in FLASHES:
            if 0 <= t - fl < 0.12:
                a = 1 - (t - fl) / 0.12
                frame = Image.blend(frame, Image.new("RGBA", (W, H), (255, 255, 255, 255)), 0.75 * a)

        # hook card
        if t < CAPTIONS_FROM:
            ys = [760, 930, 1090]
            for (ht, im), y in zip(hook, ys):
                if t >= ht:
                    x = min(1, (t - ht) / 0.18)
                    fade = 1 if t < CAPTIONS_FROM - 0.08 else max(0, (CAPTIONS_FROM - t) / 0.08)
                    paste_center(frame, im, W / 2, y, 0.6 + 0.4 * ease_out_back(x), fade)

        # word captions (middle band, clear of platform UI)
        for st, en, im in caps:
            if st <= t < en:
                x = min(1, (t - st) / 0.1)
                paste_center(frame, im, W / 2, 1180, 0.75 + 0.25 * ease_out_back(x))

        # end card
        if seg_i == len(SEGMENTS) - 1:
            ts = t - seg[0]
            x = min(1, ts / 0.25)
            paste_center(frame, logo, W / 2, 640, 0.5 + 0.5 * ease_out_back(x))
            if t > 22.55:
                k = min(1, (t - 22.55) / 0.2)
                paste_center(frame, tag1, W / 2, 1180, 0.85 + 0.15 * ease_out_back(k), k)
            if t > 22.85:
                k = min(1, (t - 22.85) / 0.25)
                paste_center(frame, tag2, W / 2, 1320, 1.0, k)

        if PREVIEW:
            frame = frame.resize((ow, oh), Image.BILINEAR)
        out.stdin.write(frame.convert("RGB").tobytes())
        if fi % 120 == 0:
            print(f"{t:5.1f}s", flush=True)
    out.stdin.close(); out.wait()
    mix_audio()


def mix_audio():
    cuts = [s[0] for s in SEGMENTS[1:]]
    whoosh_at = [c for c in cuts if c not in (20.65,)]
    sfx = [("hit.wav", 2.55, 0.9), ("hit.wav", 14.28, 1.0), ("boom_big.wav", 20.62, 0.9),
           ("riser.wav", 17.45, 0.55), ("boom_soft.wav", 0.0, 0.6)]
    sfx += [("whoosh_fast.wav", c - 0.12, 0.35) for c in whoosh_at]
    inputs = ["-i", os.path.join(HERE, "_video.mp4"), "-i", os.path.join(HERE, "vo.mp3"),
              "-ss", "16", "-i", MUSIC]
    parts, labels = [], []
    for i, (f, at, vol) in enumerate(sfx):
        inputs += ["-i", os.path.join(SFX, f)]
        ms = int(at * 1000)
        parts.append(f"[{i + 3}:a]volume={vol},adelay={ms}|{ms}[s{i}]")
        labels.append(f"[s{i}]")
    fc = ";".join(parts) + ";"
    fc += "[1:a]aresample=48000,highpass=f=80,acompressor=threshold=-20dB:ratio=3:attack=5:release=80,volume=1.6,apad,asplit=2[vo][vokey];"
    fc += (f"[2:a]aresample=48000,volume=0.55,afade=t=in:d=0.3,afade=t=out:st={END - 0.9}:d=0.9[mus];"
           "[mus][vokey]sidechaincompress=threshold=0.04:ratio=6:attack=10:release=250[duck];")
    fc += f"[vo][duck]{''.join(labels)}amix=inputs={2 + len(labels)}:normalize=0,atrim=0:{END},"
    fc += "loudnorm=I=-14:TP=-1.5:LRA=7,aresample=48000,alimiter=limit=0.6:attack=2:release=60:level=false[aout]"
    cmd = ["ffmpeg", "-v", "error", "-y", *inputs, "-filter_complex", fc, "-map", "0:v", "-map", "[aout]",
           "-c:v", "copy", "-c:a", "aac", "-b:a", "192k", "-movflags", "+faststart", "-shortest", OUT]
    subprocess.run(cmd, check=True)
    os.remove(os.path.join(HERE, "_video.mp4"))
    print("wrote", OUT)


if __name__ == "__main__":
    main()
