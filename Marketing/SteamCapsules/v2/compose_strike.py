"""REEF RUN capsule v2 "strike", final pass (2026-12-02).

Builds every Steam size from the in-engine layers in editor/assets/<format>/ (background with the school
and seabed, the shark, the shark's fins, the clownfish) and the M3 title (editor/assets/title_B.png:
white REEF, bright teal RUN, so RUN no longer sinks into the water).

What this pass fixes over the editor export of 2026-11-18:
  * Small capsule: the shark covered the title. The title now sits on top, the shark is moved clear of it
    and the clownfish is left out, so the tile reads "REEF RUN + shark" at 231x87.
  * The clownfish looked pasted in (full brightness, no water, a hard cut edge). It's the same in-engine
    render, now graded into the water around it: the scene's own water colour pulled into it, a touch
    less saturation, and the matte edge softened by a pixel.
  * Every format has its own layout (the editor only had the main capsule placed); the title sits low on a
    dark scrim, clear of the shark's head and the fish.
  * Layer order: body behind the title, fins in front of it, the fish in front of everything but the title.

Run: python compose_strike.py   ->  final/store, final/library, final/master, final/previews
"""
import json
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

HERE = Path(__file__).parent
ASSETS = HERE / "editor" / "assets"
OUT = HERE / "final"
TITLE = Image.open(ASSETS / "title_B.png").convert("RGBA")
SCRIM_RGB = (6, 44, 64)

# Per format, in format pixels / fractions:
#   title: (width as fraction of W, centre x frac, centre y frac) or None
#   scrim: (w frac, h frac, cx frac, cy frac, opacity)
#   shark: (dx, dy, scale)   moves the shark layer (and its fins) about its own centre
#   fish:  (dx, dy, scale, rotate deg) or None to leave it out
#   Layers the render cut at the frame edge (vertical/library fish and shark) stay flush with that edge:
#   dx 0, scale 1, no rotation, so the cut never shows.
LAYOUT = {
    # the main capsule keeps the placement you made in the editor (layouts/main_capsule_1232x706.json)
    "main_capsule_1232x706": dict(title=(0.58, 0.531, 0.725), scrim=(0.78, 0.46, 0.53, 0.73, 0.6),
                                  shark=(-39, -3, 1.0), fish=(75, -18, 0.735, -7.8)),
    "header_capsule_920x430": dict(title=(0.58, 0.54, 0.735), scrim=(0.8, 0.5, 0.54, 0.75, 0.62),
                                   shark=(-20, -28, 1.0), fish=(-38, -30, 0.72, -7.8)),
    "small_capsule_462x174": dict(title=(0.66, 0.37, 0.56), scrim=(0.82, 0.9, 0.37, 0.56, 0.7),
                                  shark=(78, 6, 0.95), fish=None),
    "vertical_capsule_748x896": dict(title=(0.86, 0.5, 0.86), scrim=(1.0, 0.34, 0.5, 0.86, 0.65),
                                     shark=(0, -95, 1.0), fish=(0, -95, 1.0, 0.0)),
    "library_capsule_600x900": dict(title=(0.86, 0.5, 0.86), scrim=(1.0, 0.34, 0.5, 0.86, 0.65),
                                    shark=(0, -95, 1.0), fish=(0, -95, 1.0, 0.0)),
    "keyart_3840x2160": dict(title=(0.58, 0.531, 0.72), scrim=(0.78, 0.46, 0.53, 0.73, 0.6),
                             shark=(-120, -40, 1.0), fish=(160, -10, 0.74, -7.8)),
    "library_hero_3840x1240": dict(title=None, scrim=None, shark=(0, 0, 1.0), fish=(0, 0, 0.85, -6.0)),
    "page_background_1438x810": dict(title=None, scrim=None, shark=(0, 0, 1.0), fish=(0, 0, 0.8, -7.8)),
}
OUTPUT = {
    "main_capsule_1232x706": "store/main_capsule_1232x706", "header_capsule_920x430": "store/header_capsule_920x430",
    "small_capsule_462x174": "store/small_capsule_462x174", "vertical_capsule_748x896": "store/vertical_capsule_748x896",
    "page_background_1438x810": "store/page_background_1438x810", "library_capsule_600x900": "library/library_capsule_600x900",
    "library_hero_3840x1240": "library/library_hero_3840x1240", "keyart_3840x2160": "master/keyart_logo_3840x2160",
}


def place(canvas, layer, rect, dx=0, dy=0, scale=1.0, rot=0.0):
    """Draw layer (native rect x,y,w,h) moved/scaled/rotated about its own centre."""
    x, y, w, h = rect
    im = layer.resize((max(1, round(w * scale)), max(1, round(h * scale))), Image.LANCZOS)
    if rot:
        im = im.rotate(-rot, resample=Image.BICUBIC, expand=True)
    cx, cy = x + w / 2 + dx, y + h / 2 + dy
    canvas.alpha_composite(im, (round(cx - im.width / 2), round(cy - im.height / 2)))


def grade_fish(fish, bg, rect):
    """Pull the scene's water into the in-engine fish render so it sits in the water instead of on it."""
    x, y, w, h = rect
    a = np.asarray(fish).astype(np.float32)
    around = np.asarray(bg.crop((max(0, x - 40), max(0, y - 40), x + w + 40, y + h + 40)).convert("RGB")).reshape(-1, 3)
    water = np.median(around, axis=0)
    rgb = a[:, :, :3]
    grey = rgb @ np.array([0.3, 0.59, 0.11])
    rgb = grey[:, :, None] + (rgb - grey[:, :, None]) * 0.86            # a touch less saturated
    rgb = rgb * 0.84 + water * 0.16                                     # the water between camera and fish
    rgb = rgb * 0.97                                                    # it isn't lit brighter than the shark
    alpha = Image.fromarray(a[:, :, 3].astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.9))
    alpha = np.minimum(np.asarray(alpha).astype(np.float32), a[:, :, 3])  # soften the cut edge inward only
    out = np.dstack([np.clip(rgb, 0, 255), alpha]).astype(np.uint8)
    return Image.fromarray(out, "RGBA")


def scrim(size, spec):
    W, H = size
    sw, sh, cx, cy, op = spec
    w, h = W * sw, H * sh
    s = 4   # draw small and blur up: a soft pool, no visible ellipse edge
    m = Image.new("L", (max(1, int(W / s)), max(1, int(H / s))), 0)
    ImageDraw.Draw(m).ellipse([(W * cx - w / 2) / s, (H * cy - h / 2) / s, (W * cx + w / 2) / s, (H * cy + h / 2) / s], fill=255)
    m = m.filter(ImageFilter.GaussianBlur(min(w, h) / s * 0.22)).resize((W, H), Image.BICUBIC)
    m = m.point(lambda v: int(v * op * 0.85))
    layer = Image.new("RGBA", (W, H), SCRIM_RGB + (0,))
    layer.putalpha(m)
    return layer


def compose(fmt):
    man = json.loads((ASSETS / "manifest.json").read_text())["formats"][fmt]
    W, H = man["w"], man["h"]
    L = LAYOUT[fmt]
    layers = {k: (v["x"], v["y"], v["w"], v["h"]) for k, v in man["layers"].items()}
    d = ASSETS / fmt
    bg = Image.open(d / "background.png").convert("RGBA")
    canvas = bg.copy()
    if L["scrim"]:
        canvas.alpha_composite(scrim((W, H), L["scrim"]))
    sdx, sdy, ss = L["shark"]
    # fins are laid out relative to the shark: move both about the shark's centre
    sx, sy, sw_, sh_ = layers["shark"]
    scx, scy = sx + sw_ / 2, sy + sh_ / 2

    def shark_part(name):
        x, y, w, h = layers[name]
        ncx, ncy = x + w / 2, y + h / 2
        place(canvas, Image.open(d / f"{name}.png").convert("RGBA"), (x, y, w, h),
              sdx + (ncx - scx) * (ss - 1), sdy + (ncy - scy) * (ss - 1), ss)

    shark_part("shark")
    fish_img = None
    if L["fish"]:
        fx = layers["fish"]
        fish_img = grade_fish(Image.open(d / "fish.png").convert("RGBA"), bg, fx)
    title_rect = None
    if L["title"]:
        tw_f, tcx, tcy = L["title"]
        tw = W * tw_f
        th = tw * TITLE.height / TITLE.width
        title_rect = (W * tcx - tw / 2, H * tcy - th / 2, tw, th)
    # fish is in front of the shark; title over the fish only where they'd meet (they're laid out apart)
    if fish_img is not None:
        dx, dy, s, r = L["fish"]
        place(canvas, fish_img, layers["fish"], dx, dy, s, r)
    if title_rect:
        x, y, w, h = title_rect
        canvas.alpha_composite(TITLE.resize((round(w), round(h)), Image.LANCZOS), (round(x), round(y)))
    shark_part("shark_fins")   # the near pectoral fin crosses in front of the title: depth
    return canvas.convert("RGB")


def main():
    for d in ("store", "library", "master", "previews"):
        (OUT / d).mkdir(parents=True, exist_ok=True)
    made = {}
    for fmt in LAYOUT:
        im = compose(fmt)
        man = json.loads((ASSETS / "manifest.json").read_text())["formats"][fmt]
        assert im.size == (man["w"], man["h"]), (fmt, im.size)
        p = OUT / (OUTPUT[fmt] + ".png")
        im.save(p, optimize=True)
        made[fmt] = im
        print(fmt, im.size, p.relative_to(HERE))
    # library logo: the title alone on transparency, 1280 wide
    logo = TITLE.resize((1280, round(1280 * TITLE.height / TITLE.width)), Image.LANCZOS)
    pad = Image.new("RGBA", (1280, max(429, logo.height)), (0, 0, 0, 0))
    pad.alpha_composite(logo, (0, (pad.height - logo.height) // 2))
    pad.save(OUT / "library" / "library_logo_1280x429.png", optimize=True)
    preview(made)


def preview(made):
    """Each capsule at the size Steam shows it, plus 2x of the main and header for detail."""
    shown = [("main_capsule_1232x706", (616, 353)), ("header_capsule_920x430", (460, 215)),
             ("small_capsule_462x174", (231, 87)), ("vertical_capsule_748x896", (374, 448)),
             ("library_capsule_600x900", (300, 450))]
    sheet = Image.new("RGB", (1500, 980), (27, 40, 56))
    x, y = 20, 20
    for fmt, size in shown:
        im = made[fmt].resize(size, Image.LANCZOS)
        if x + size[0] > 1480:
            x, y = 20, y + 470
        sheet.paste(im, (x, y))
        x += size[0] + 20
    sheet.save(OUT / "previews" / "store_sizes.png")
    made["small_capsule_462x174"].resize((231, 87), Image.LANCZOS).resize((693, 261), Image.NEAREST).save(OUT / "previews" / "small_231x87_zoomed.png")


if __name__ == "__main__":
    main()
