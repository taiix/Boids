"""The original "Eclipse" capsules, unchanged, with only the title swapped for the one painted in Krita
(v2/editor/assets/title_painted.png: the same M3 letter shapes, white REEF / bright teal RUN, painted with
brush strokes to match the game's hand-painted UI).

Same art plates, vignette, scrim, title position and width as compose_capsules.py. Writes to ../eclipse_painted/
so the original set stays as it is.

    python compose_eclipse_painted.py
"""
import os

from PIL import Image, ImageEnhance

import compose_capsules as C

ROOT = C.ROOT
OUT = os.path.join(ROOT, "eclipse_painted")
TITLE_PNG = os.path.join(ROOT, "v2", "editor", "assets", "title_painted.png")


def painted_title():
    t = Image.open(TITLE_PNG).convert("RGBA")
    return t.crop(t.getbbox())


def main():
    C._MASTER = painted_title()          # every format scales this one down, as before
    for sub in ("store", "library", "master", "previews"):
        os.makedirs(os.path.join(OUT, sub), exist_ok=True)

    for out, (plate_name, size, cy) in C.LAYOUTS.items():
        img = C.finish(C.plate(plate_name, size), True, centre_y=cy)
        img, _ = C.place_title(img, cy)
        assert img.size == size, (out, img.size)
        C.save(img, os.path.join(OUT, out + ".png"))
        print("wrote", out, size)

    # unchanged untitled art, so the folder is a complete upload set
    C.save(C.finish(C.plate("library_hero_3840x1240", (3840, 1240)), False), os.path.join(OUT, "library", "library_hero_3840x1240.png"))
    C.save(C.finish(C.plate("master_keyart_3840x2160", (3840, 2160)), False), os.path.join(OUT, "master", "master_keyart_3840x2160.png"))
    bg = C.plate("page_background_1438x810", (1438, 810))
    bg = ImageEnhance.Brightness(ImageEnhance.Color(bg).enhance(0.75)).enhance(0.42)
    C.save(C.finish(bg, False), os.path.join(OUT, "store", "page_background_1438x810.png"))

    big = C._MASTER
    lib = big.resize((1280, round(big.height * 1280 / big.width)), Image.LANCZOS)
    C.save(lib, os.path.join(OUT, "library", f"library_logo_1280x{lib.height}.png"))

    # each capsule at the size Steam shows it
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
