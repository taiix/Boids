"""Capsule v3 "Eclipse Strike" (2026-12-02): the Eclipse light with a story in it.

Plates (../plates/v3_<format>.png) come from the "Plate v3 - Eclipse Strike <format>" shots in
MarketingShowcase.unity (Tools > Marketing): the shark close and big with its jaws open, right behind the
player's clownfish (dressed by the game's own FishSpecies, as in a match), the school balled up above.
The title is the Krita-painted one (v2/editor/assets/title_painted.png). Vignette and scrim as compose_capsules.

    python compose_v3.py      -> ../v3/store, ../v3/library, ../v3/master, ../v3/previews
"""
import os

from PIL import Image, ImageEnhance

import compose_capsules as C

ROOT = C.ROOT
OUT = os.path.join(ROOT, "v3")
TITLE_PNG = os.path.join(ROOT, "v2", "editor", "assets", "title_painted.png")

# output: (plate, size, title width frac, title centre y frac)  - the title sits low, under the action
LAYOUTS = {
    "store/main_capsule_1232x706":         ("main_capsule_1232x706", (1232, 706), 0.58, 0.76),
    "store/header_capsule_920x430":        ("header_capsule_920x430", (920, 430), 0.60, 0.76),
    "store/small_capsule_462x174":         ("small_capsule_462x174", (462, 174), 0.61, 0.50),
    "store/vertical_capsule_748x896":      ("vertical_capsule_748x896", (748, 896), 0.80, 0.84),
    "library/library_capsule_600x900":     ("library_capsule_600x900", (600, 900), 0.80, 0.85),
    "library/library_header_920x430":      ("header_capsule_920x430", (920, 430), 0.60, 0.76),
    "master/master_keyart_logo_3840x2160": ("keyart_3840x2160", (3840, 2160), 0.58, 0.76),
}
# the small capsule: title on the left, the shark coming in from the right with its jaws at the bitten N
TITLE_X = {"store/small_capsule_462x174": 0.335}


def plate(name, size):
    im = Image.open(os.path.join(C.PLATES, f"v3_{name}.png")).convert("RGB")
    assert im.size == size, (name, im.size)
    return im


def place(img, cx, cy, wf, title):
    w, h = img.size
    tw = round(w * wf)
    t = title.resize((tw, round(title.height * tw / title.width)), Image.LANCZOS)
    out = img.convert("RGBA")
    out.alpha_composite(t, (round(w * cx - t.width / 2), round(h * cy - t.height / 2)))
    return out.convert("RGB")


def main():
    title = Image.open(TITLE_PNG).convert("RGBA")
    title = title.crop(title.getbbox())
    for sub in ("store", "library", "master", "previews"):
        os.makedirs(os.path.join(OUT, sub), exist_ok=True)
    for out, (name, size, wf, cy) in LAYOUTS.items():
        img = C.finish(plate(name, size), True, strength=0.45, centre_y=cy)
        img = place(img, TITLE_X.get(out, 0.5), cy, wf, title)
        C.save(img, os.path.join(OUT, out + ".png"))
        print("wrote", out, size)
    C.save(C.finish(plate("library_hero_3840x1240", (3840, 1240)), False), os.path.join(OUT, "library", "library_hero_3840x1240.png"))
    C.save(C.finish(plate("keyart_3840x2160", (3840, 2160)), False), os.path.join(OUT, "master", "master_keyart_3840x2160.png"))
    bg = plate("page_background_1438x810", (1438, 810))
    bg = ImageEnhance.Brightness(ImageEnhance.Color(bg).enhance(0.75)).enhance(0.42)
    C.save(C.finish(bg, False), os.path.join(OUT, "store", "page_background_1438x810.png"))
    lib = title.resize((1280, round(title.height * 1280 / title.width)), Image.LANCZOS)
    C.save(lib, os.path.join(OUT, "library", f"library_logo_1280x{lib.height}.png"))

    shown = [("store/main_capsule_1232x706", (616, 353)), ("store/header_capsule_920x430", (460, 215)),
             ("store/small_capsule_462x174", (231, 87)), ("store/vertical_capsule_748x896", (374, 448)),
             ("library/library_capsule_600x900", (300, 450))]
    sheet = Image.new("RGB", (1500, 980), C.STEAM_BG)
    x, y = 20, 20
    for rel, s in shown:
        im = Image.open(os.path.join(OUT, rel + ".png")).convert("RGB").resize(s, Image.LANCZOS)
        if x + s[0] > 1480:
            x, y = 20, y + 470
        sheet.paste(im, (x, y))
        x += s[0] + 20
    sheet.save(os.path.join(OUT, "previews", "store_sizes.png"))


if __name__ == "__main__":
    main()
