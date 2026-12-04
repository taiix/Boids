"""Reef Run vertical short, v2: minigames + shark chases, full 16:9 frame, wishlist end card.

1080x1920 @ 60 fps. The whole 16:9 gameplay frame sits in the middle (nothing cropped) over a blurred,
darkened copy of itself; the hook / logo go above it and the word-by-word captions below it.
Voice-over: vo2.mp3 (timings in vo2_words.json, made with tts.py, en-US-AndrewNeural +22% +4Hz).

    python render_v2.py   ->  ReefRun_Short_v2_9x16.mp4 next to this file
"""
import json, math, os, subprocess
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
MKT = os.path.normpath(os.path.join(HERE, "..", ".."))
CLIPS = os.path.join(MKT, "Clips", "mp4")
FONT_XB = os.path.join(MKT, "SteamCapsules", "source", "fonts", "BarlowCondensed-ExtraBold.ttf")
LOGO = os.path.join(MKT, "SteamCapsules", "library", "library_logo_1280x429.png")
SFX = os.path.join(MKT, "Trailer", "sfx")
MUSIC = os.path.join(MKT, "Trailer", "music", "Battle_Theme_A_cynicmusic_CC0.mp3")
OUT = os.path.join(HERE, "ReefRun_Short_v2_9x16.mp4")

W, H, FPS = 1080, 1920, 60
VW, VH = 1080, 608           # the gameplay frame, full width
VY = 640                     # its top edge
CAP_Y = 1430                 # captions, under the frame and above the platform UI
END = 26.0

WHITE, YELLOW, RED, TEAL = (255, 255, 255), (255, 214, 64), (255, 72, 60), (64, 214, 206)

# timeline start, end, clip, clip in-point
SEGMENTS = [
    (0.00, 2.05, "b60_51_shark_eats.mp4", 2.90),          # hook: the shark tears into a school
    (2.05, 4.05, "b60_54_fish_hides.mp4", 2.00),          # tiny reef fish
    (4.05, 6.70, "b60_55_fish_in_school.mp4", 0.00),      # a school of a thousand
    (6.70, 7.96, "b60_54_fish_hides.mp4", 6.80),          # can't just hide
    (7.96, 9.02, "b60_70_leak.mp4", 3.00),                # plug the oil leak
    (9.02, 9.99, "b60_71_coral.mp4", 4.20),               # scrub the coral
    (9.99, 11.38, "b60_72_untangle.mp4", 2.70),           # untangle the line
    (11.38, 12.92, "b60_73_netball.mp4", 5.40),           # push the trash
    (12.92, 15.00, "b60_80_shark_chase.mp4", 4.30),       # the shark is hunting you (bite at the end)
    (15.00, 16.13, "b60_81_shark_chase_side.mp4", 0.20),  # sonar
    (16.13, 17.21, "b60_82_shark_lunge_front.mp4", 0.45), # lunge
    (17.21, 18.52, "b60_81_shark_chase_side.mp4", 6.20),  # voice chat
    (18.52, 21.95, "b60_74_sandhide.mp4", 1.80),          # bury yourself in the sand
    (21.95, END, "b60_82_shark_lunge_front.mp4", 5.20),   # end card
]

PUNCHES = [1.42, 7.96, 9.02, 9.99, 11.38, 15.35, 16.50, 21.37, 21.95]
FLASHES = [1.42, 21.95]
SHAKES = [1.42, 14.87, 16.66]

HOOK_LINES = [  # (appear, text, colour, size, y)
    (0.10, "ONE OF YOUR FRIENDS", WHITE, 120, 330),
    (0.95, "IS THE SHARK", RED, 170, 480),
]
CAPTIONS_FROM = 2.0
RED_WORDS = {"SHARK", "SHARK'S", "LUNGE", "HUNTING", "MOVE"}
YELLOW_WORDS = {"TINY", "THOUSAND", "NATURAL", "PLUG", "LEAK", "SCRUB", "CORAL", "UNTANGLE", "LINE",
                "PUSH", "SINKHOLE", "SONAR", "VOICE", "CHAT", "BURY", "SAND", "WISHLIST", "STEAM"}


def ease_out_back(x):
    return 1 + 2.70158 * (x - 1) ** 3 + 1.70158 * (x - 1) ** 2


def text_image(text, size, colour, font=FONT_XB, stroke=None):
    f = ImageFont.truetype(font, size)
    stroke = stroke if stroke is not None else max(6, size // 14)
    bb = f.getbbox(text, stroke_width=stroke)
    pad = 30
    im = Image.new("RGBA", (bb[2] - bb[0] + pad * 2, bb[3] - bb[1] + pad * 2), (0, 0, 0, 0))
    org = (pad - bb[0], pad - bb[1])
    sh = Image.new("RGBA", im.size, (0, 0, 0, 0))
    ImageDraw.Draw(sh).text((org[0] + 6, org[1] + 10), text, font=f, fill=(0, 0, 0, 160),
                            stroke_width=stroke, stroke_fill=(0, 0, 0, 160))
    im = Image.alpha_composite(im, sh.filter(ImageFilter.GaussianBlur(8)))
    ImageDraw.Draw(im).text(org, text, font=f, fill=colour + (255,), stroke_width=stroke,
                            stroke_fill=(8, 14, 24, 255))
    return im


def paste_center(frame, im, cx, cy, scale=1.0, alpha=1.0):
    if scale != 1.0:
        im = im.resize((max(1, int(im.width * scale)), max(1, int(im.height * scale))), Image.BILINEAR)
    if alpha < 1.0:
        im = im.copy(); im.putalpha(im.getchannel("A").point(lambda v: int(v * alpha)))
    frame.alpha_composite(im, (int(cx - im.width / 2), int(cy - im.height / 2)))


def segment_reader(seg):
    t0, t1, clip, cin = seg
    dur = t1 - t0
    fc = (f"[0:v]fps={FPS},setpts=PTS-STARTPTS,split[a][b];"
          f"[a]scale=-2:{H},crop={W}:{H},scale=270:480,boxblur=12:2,scale={W}:{H},eq=brightness=-0.22:saturation=1.15[bg];"
          f"[b]scale={VW}:{VH}:flags=lanczos[fg];"
          f"[bg][fg]overlay=0:{VY}[v]")
    cmd = ["ffmpeg", "-v", "error", "-ss", f"{cin}", "-i", os.path.join(CLIPS, clip), "-t", f"{dur + 0.2}",
           "-filter_complex", fc, "-map", "[v]", "-f", "rawvideo", "-pix_fmt", "rgb24", "-"]
    p = subprocess.Popen(cmd, stdout=subprocess.PIPE, stderr=subprocess.DEVNULL)
    last = None
    while True:
        buf = p.stdout.read(W * H * 3)
        if len(buf) < W * H * 3:
            break
        last = buf
        yield buf
    p.stdout.close()
    while True:
        yield last


def build_captions():
    words = json.load(open(os.path.join(HERE, "vo2_words.json")))
    caps = []
    for i, w in enumerate(words):
        if w["t"] < CAPTIONS_FROM or w["w"] in ("Reef", "Run"):
            continue   # the hook card covers the first line; the logo says "Reef Run"
        txt = w["w"].upper().strip(".,!?")
        nxt = words[i + 1]["t"] if i + 1 < len(words) else END
        end = min(nxt, w["t"] + w["d"] + 0.45) if i + 1 < len(words) else END
        col = RED if txt in RED_WORDS else YELLOW if txt in YELLOW_WORDS else WHITE
        caps.append((w["t"], end, text_image(txt, 150 if col == WHITE else 170, col)))
    return caps


def main():
    caps = build_captions()
    hook = [(t, text_image(s, sz, c), y) for t, s, c, sz, y in HOOK_LINES]
    logo_full = Image.open(LOGO).convert("RGBA")
    logo_small = logo_full.resize((560, int(560 * logo_full.height / logo_full.width)), Image.LANCZOS)
    logo_big = logo_full.resize((980, int(980 * logo_full.height / logo_full.width)), Image.LANCZOS)
    wish1 = text_image("WISHLIST NOW", 150, YELLOW)
    wish2 = text_image("ON STEAM", 150, WHITE)
    # a thin light edge round the gameplay frame so it reads as a window over the blur
    edge = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    ImageDraw.Draw(edge).rectangle([0, VY - 3, W, VY + VH + 2], outline=(255, 255, 255, 60), width=3)

    enc = ["ffmpeg", "-v", "error", "-y", "-f", "rawvideo", "-pix_fmt", "rgb24", "-s", f"{W}x{H}",
           "-r", str(FPS), "-i", "-", "-c:v", "libx264", "-preset", "medium", "-crf", "17",
           "-pix_fmt", "yuv420p", os.path.join(HERE, "_video.mp4")]
    out = subprocess.Popen(enc, stdin=subprocess.PIPE)

    seg_i, reader = -1, None
    for fi in range(int(round(END * FPS))):
        t = fi / FPS
        while seg_i + 1 < len(SEGMENTS) and t >= SEGMENTS[seg_i + 1][0] - 1e-6:
            seg_i += 1
            reader = segment_reader(SEGMENTS[seg_i])
        img = Image.frombuffer("RGB", (W, H), next(reader))
        last_seg = seg_i == len(SEGMENTS) - 1

        z = 1.0
        for p in PUNCHES:
            if 0 <= t - p < 0.3:
                z = max(z, 1 + 0.07 * (1 - (t - p) / 0.3) ** 2)
        dx = dy = 0
        for s in SHAKES:
            if 0 <= t - s < 0.25:
                k = 1 - (t - s) / 0.25
                dx, dy = int(16 * k * math.sin(t * 90)), int(12 * k * math.cos(t * 77))
        if dx or dy:
            z = max(z, 1.04)   # room to shake inside the frame
        if z > 1.0001:
            cw, ch = W / z, H / z
            l, tp = (W - cw) / 2 + dx, (VY + VH / 2) - ch * (VY + VH / 2) / H + dy
            l, tp = min(max(l, 0), W - cw), min(max(tp, 0), H - ch)
            img = img.resize((W, H), Image.BILINEAR, box=(l, tp, l + cw, tp + ch))
        frame = img.convert("RGBA")
        frame.alpha_composite(edge)

        for fl in FLASHES:
            if 0 <= t - fl < 0.12:
                frame = Image.blend(frame, Image.new("RGBA", (W, H), (255, 255, 255, 255)), 0.7 * (1 - (t - fl) / 0.12))

        if t < CAPTIONS_FROM:
            for ht, im, y in hook:
                if t >= ht:
                    k = min(1, (t - ht) / 0.18)
                    fade = 1 if t < CAPTIONS_FROM - 0.08 else max(0, (CAPTIONS_FROM - t) / 0.08)
                    paste_center(frame, im, W / 2, y, 0.6 + 0.4 * ease_out_back(k), fade)
        elif not last_seg:
            k = min(1, (t - CAPTIONS_FROM) / 0.25)
            paste_center(frame, logo_small, W / 2, 420, 0.8 + 0.2 * ease_out_back(k), k)

        for st, en, im in caps:
            if st <= t < en and not (last_seg and t > 22.7):
                k = min(1, (t - st) / 0.1)
                paste_center(frame, im, W / 2, CAP_Y, 0.75 + 0.25 * ease_out_back(k))

        if last_seg:
            ts = t - SEGMENTS[-1][0]
            paste_center(frame, logo_big, W / 2, 380, 0.5 + 0.5 * ease_out_back(min(1, ts / 0.25)))
            if t > 22.75:
                k = min(1, (t - 22.75) / 0.2)
                paste_center(frame, wish1, W / 2, 1400, 0.7 + 0.3 * ease_out_back(k), k)
            if t > 23.3:
                k = min(1, (t - 23.3) / 0.2)
                paste_center(frame, wish2, W / 2, 1560, 0.7 + 0.3 * ease_out_back(k), k)

        out.stdin.write(frame.convert("RGB").tobytes())
        if fi % 240 == 0:
            print(f"{t:5.1f}s", flush=True)
    out.stdin.close(); out.wait()
    mix_audio()


def mix_audio():
    cuts = [s[0] for s in SEGMENTS[1:]]
    sfx = [("boom_soft.wav", 0.0, 0.6), ("hit.wav", 1.37, 1.0), ("hit.wav", 16.62, 0.9), ("hit.wav", 14.82, 0.7),
           ("riser.wav", 18.75, 0.5), ("boom_big.wav", 21.92, 0.9), ("hit.wav", 23.38, 0.6)]
    sfx += [("whoosh_fast.wav", c - 0.12, 0.35) for c in cuts if c not in (21.95,)]
    inputs = ["-i", os.path.join(HERE, "_video.mp4"), "-i", os.path.join(HERE, "vo2.mp3"),
              "-ss", "16", "-i", MUSIC]
    parts, labels = [], []
    for i, (f, at, vol) in enumerate(sfx):
        inputs += ["-i", os.path.join(SFX, f)]
        ms = int(at * 1000)
        parts.append(f"[{i + 3}:a]volume={vol},adelay={ms}|{ms}[s{i}]")
        labels.append(f"[s{i}]")
    fc = ";".join(parts) + ";"
    fc += ("[1:a]aresample=48000,highpass=f=80,equalizer=f=3000:t=q:w=1:g=3,"
           "acompressor=threshold=-22dB:ratio=4:attack=4:release=70:makeup=2,volume=1.5,apad,asplit=2[vo][vokey];")
    fc += (f"[2:a]aresample=48000,volume=0.6,afade=t=in:d=0.2,afade=t=out:st={END - 1.0}:d=1.0[mus];"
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
