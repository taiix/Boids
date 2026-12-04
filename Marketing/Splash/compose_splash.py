"""Reef Run boot splash set.

Layout only: every painted element comes from existing finished art
(Unacite seal painted in Krita, REEF RUN title painted in Krita, v3 in-game key-art render).

Outputs (in this folder):
  final/splash_01_unacite_<WxH>.png   full-frame studio card
  final/splash_02_reefrun_<WxH>.png   full-frame title card
  unity/  separate layers for Player Settings > Splash Image
"""
import os
import numpy as np
from PIL import Image, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
PROJ = os.path.abspath(os.path.join(HERE, "..", ".."))
SEAL = r"D:\_KritaAI\output\unacite_logo\krita\out\seal\unacite_seal_transparent_bonetext.png"
TITLE = os.path.join(PROJ, r"Marketing\SteamCapsules\v2\editor\assets\title_painted.png")
KEYART = os.path.join(PROJ, r"Marketing\SteamCapsules\v3\master\master_keyart_3840x2160.png")

INK = (0x1A, 0x18, 0x26)
W, H = 3840, 2160
SIZES = [(3840, 2160), (2560, 1440), (1920, 1080)]

os.makedirs(os.path.join(HERE, "final"), exist_ok=True)
os.makedirs(os.path.join(HERE, "unity"), exist_ok=True)


def trim(im, pad=0):
    l, t, r, b = im.split()[-1].getbbox()
    return im.crop((l - pad, t - pad, r + pad, b + pad))


def fit_h(im, h):
    return im.resize((round(im.width * h / im.height), h), Image.LANCZOS)


def shadow(im, blur, opacity, color=(0, 0, 0)):
    a = im.split()[-1].filter(ImageFilter.GaussianBlur(blur))
    a = a.point(lambda v: int(v * opacity))
    s = Image.new("RGBA", im.size, color + (0,))
    s.putalpha(a)
    return s


def save_sizes(img, name):
    for w, h in SIZES:
        out = img if (w, h) == img.size else img.resize((w, h), Image.LANCZOS)
        out.convert("RGB").save(os.path.join(HERE, "final", f"{name}_{w}x{h}.png"), optimize=True)


# ---------- 1. studio card: seal on ink, faint teal drift at the foot ----------
seal = trim(Image.open(SEAL).convert("RGBA"))
seal = fit_h(seal, int(H * 0.50))
def ink_card(lift_amt):
    c = np.zeros((H, W, 3), np.float32) + np.array(INK, np.float32)
    # low teal lift from the bottom edge, so the cut to the ocean card is not a hard jump
    yy = np.linspace(0, 1, H)[:, None, None]
    lift = np.clip((yy - 0.55) / 0.45, 0, 1) ** 2.2 * lift_amt
    c = c * (1 - lift) + np.array((14, 52, 60), np.float32) * lift
    c += np.random.default_rng(7).normal(0, 0.6, c.shape)  # dither against banding
    return Image.fromarray(np.clip(c, 0, 255).astype(np.uint8)).convert("RGBA")


card = ink_card(0.22)
x, y = (W - seal.width) // 2, (H - seal.height) // 2 - int(H * 0.01)
card.alpha_composite(seal, (x, y))
save_sizes(card, "splash_01_unacite")

# ---------- 2. PRESENTS: set like the STUDIO line of the wordmark ----------
# Barlow Medium, tracked 0.34 em, sampled wordmark pink. Supersampled for clean edges.
from PIL import ImageDraw, ImageFont
FONTS = os.path.join(PROJ, "Assets", "UI Toolkit", "Fonts")
_sa = np.asarray(Image.open(SEAL).convert("RGBA")).reshape(-1, 4)
_px = _sa[(_sa[:, 3] > 250) & (_sa[:, 0] > 150) & (_sa[:, 1] > 90) & (_sa[:, 1] < 140)][:, :3]
STUDIO_PINK = tuple(int(v) for v in np.median(_px, 0)) if len(_px) > 200 else (0xE2, 0x93, 0x7F)


def tracked_word(text, cap_px, track_em, color, font="Barlow-Medium.ttf", ss=4):
    size = cap_px / 0.70 * ss
    fnt = ImageFont.truetype(os.path.join(FONTS, font), int(size))
    adv = [fnt.getlength(ch) for ch in text]
    tw = int(sum(adv) + track_em * size * (len(text) - 1)) + int(size)
    im = Image.new("RGBA", (tw, int(size * 1.6)), color + (0,))
    d = ImageDraw.Draw(im)
    cx = size * 0.5
    for ch, a in zip(text, adv):
        d.text((cx, size * 0.2), ch, font=fnt, fill=color + (255,))
        cx += a + track_em * size
    im = trim(im)
    return im.resize((max(1, im.width // ss), max(1, im.height // ss)), Image.LANCZOS)


PRESENTS_CAP = 0.034  # of frame height: a little larger than STUDIO on card 1, still quiet
pres = tracked_word("PRESENTS", int(H * PRESENTS_CAP), 0.34, STUDIO_PINK)
pcard = ink_card(0.34)
pcard.alpha_composite(pres, ((W - pres.width) // 2, (H - pres.height) // 2))
save_sizes(pcard, "splash_02_presents")

# ---------- 2. title card: the v3 chase, graded down to dusk-deep water ----------
bg = np.asarray(Image.open(KEYART).convert("RGB"), np.float32) / 255.0
lum = bg @ np.array([0.2126, 0.7152, 0.0722], np.float32)
bg = bg * 0.88 + lum[..., None] * 0.12                     # pull saturation back a touch
bg = bg * np.array((0.86, 1.0, 1.02), np.float32)          # cool the surface, keep it teal not grey
deep = np.array((0.035, 0.11, 0.15), np.float32)
bg = bg * 0.62 + deep * 0.12                                # sink exposure, toward deep teal
ys = np.linspace(0, 1, H)[:, None]
xs = np.linspace(-1, 1, W)[None, :]
fall = np.clip((ys - 0.45) / 0.55, 0, 1) ** 1.6             # darker where the title sits
vign = np.clip(1 - (xs ** 2 * 0.35 + ((ys - 0.35) * 1.6) ** 2 * 0.35), 0, 1)
k = (1 - fall * 0.62) * (0.55 + 0.45 * vign)
bg = bg * k[..., None] + deep * (1 - k[..., None]) * 0.5
bg = np.clip(bg, 0, 1) ** 1.08
bg = bg + np.random.default_rng(3).normal(0, 0.0025, bg.shape)
plate = Image.fromarray((bg * 255).astype(np.uint8)).convert("RGBA")
plate.convert("RGB").save(os.path.join(HERE, "unity", "splash_background_3840x2160.png"), optimize=True)

title = trim(Image.open(TITLE).convert("RGBA"), pad=8)
title = title.resize((int(W * 0.56), round(title.height * W * 0.56 / title.width)), Image.LANCZOS)
tx = (W - title.width) // 2
ty = int(H * 0.60)
pad = 160
sh = Image.new("RGBA", (title.width + pad * 2, title.height + pad * 2), (0, 0, 0, 0))
sh.alpha_composite(title, (pad, pad))
glow = shadow(sh, 70, 0.55, (4, 16, 22))
tcard = plate.copy()
tcard.alpha_composite(glow, (tx - pad, ty - pad + 24))
tcard.alpha_composite(title, (tx, ty))
save_sizes(tcard, "splash_03_reefrun")

# ---------- 3. Unity splash logo sprites (transparent) ----------
trim(Image.open(SEAL).convert("RGBA"), pad=16).save(os.path.join(HERE, "unity", "splash_logo_unacite.png"))
t = trim(Image.open(TITLE).convert("RGBA"), pad=16)
t.save(os.path.join(HERE, "unity", "splash_logo_reefrun.png"))
# PRESENTS sprite on a canvas the size of the seal sprite, so Unity scales it like the seal
sl = Image.open(os.path.join(HERE, "unity", "splash_logo_unacite.png"))
scale = sl.height / (H * 0.50)  # seal sprite px per 4K-card px
ps = tracked_word("PRESENTS", int(H * PRESENTS_CAP * scale), 0.34, STUDIO_PINK)
canvas = Image.new("RGBA", (max(sl.width, ps.width + 32), sl.height), STUDIO_PINK + (0,))
canvas.alpha_composite(ps, ((canvas.width - ps.width) // 2, (canvas.height - ps.height) // 2))
canvas.save(os.path.join(HERE, "unity", "splash_logo_presents.png"))
print("done", STUDIO_PINK, canvas.size)


