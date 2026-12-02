"""Layers for the capsule editor (../v2/editor), from the v2 "strike" plate set.

    python build_editor_assets.py

For every format it writes ../v2/editor/assets/<format>/:
    background.png   the frame with the shark and the clownfish hidden (plates/mattes/*_clean.png), lightly graded
    shark.png        the shark's body, cut from the same frozen frame (keyed on its flat-magenta pass: exact outline)
    shark_fins.png   its thin parts (pectoral, dorsal and tail fins), a separate layer so they can go in front
                     of the title while the body stays behind
    fish.png         the clownfish
and assets/title_A.png, assets/title_B.png, plus assets/manifest.json (sizes and where each cut-out sits).
Every layer comes from the same render of the same frame; nothing is generated.
"""
import json
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import compose_capsules as C  # noqa: E402
import compose_final as F     # noqa: E402

V2 = os.path.join(os.path.dirname(HERE), "v2")
PLATES = os.path.join(V2, "plates")
MATTES = os.path.join(PLATES, "mattes")
OUT = os.path.join(V2, "editor", "assets")
SHOT = "v2_strike"

FORMATS = {   # format: (Steam output it makes, has a title)
    "main_capsule_1232x706":    ("store/main_capsule_1232x706", True),
    "header_capsule_920x430":   ("store/header_capsule_920x430", True),
    "small_capsule_462x174":    ("store/small_capsule_462x174", True),
    "vertical_capsule_748x896": ("store/vertical_capsule_748x896", True),
    "library_capsule_600x900":  ("library/library_capsule_600x900", True),
    "keyart_3840x2160":         ("master/master_keyart_logo_3840x2160", True),
    "library_hero_3840x1240":   ("library/library_hero_3840x1240", False),
    "page_background_1438x810": ("store/page_background_1438x810", False),
}


def masks(fmt, size):
    raw = np.asarray(Image.open(os.path.join(PLATES, f"{SHOT}_{fmt}.png")).convert("RGB"), dtype=np.int16)
    flat = np.asarray(Image.open(os.path.join(MATTES, f"{SHOT}_{fmt}_flatshark.png")).convert("RGB"), dtype=np.int16)
    flatfish = np.asarray(Image.open(os.path.join(MATTES, f"{SHOT}_{fmt}_flatfish.png")).convert("RGB"), dtype=np.int16)
    shark = C._main_shapes((flat[..., 0] - flat[..., 1] > 40) & (flat[..., 2] - flat[..., 1] > 40))
    # The clownfish is flat green in its pass (its own material, so the swim bend is identical): key it.
    # Green far above blue (water is the opposite), and changed from the normal frame (so school fish never count).
    fish = C._main_shapes((flatfish[..., 1] - flatfish[..., 2] > 70) & (np.abs(flatfish - raw).max(axis=2) > 30)) & ~shark

    def soft(b):
        k = 3 if size[0] < 1600 else 5
        m = Image.fromarray((b * 255).astype("uint8"))
        m = m.filter(ImageFilter.MaxFilter(k)).filter(ImageFilter.MinFilter(k))
        return m.filter(ImageFilter.GaussianBlur(max(0.6, size[0] / 2400)))

    shark_soft = soft(shark)
    fins = F.split_fins(shark_soft, size[1])
    body = shark & ~fins
    return soft(body), Image.fromarray((fins * 255).astype("uint8")).filter(ImageFilter.GaussianBlur(max(0.6, size[0] / 2400))), soft(fish)


def cutout(img, mask, path):
    rgba = img.convert("RGBA")
    rgba.putalpha(mask)
    box = mask.point(lambda v: 255 if v > 8 else 0).getbbox()
    if box is None:
        return None
    rgba.crop(box).save(path)
    return {"x": box[0], "y": box[1], "w": box[2] - box[0], "h": box[3] - box[1]}


def main():
    os.makedirs(OUT, exist_ok=True)
    manifest = {"shot": SHOT, "formats": {}}
    for v in ("A", "B"):
        t = C.v2_title(v)
        t = t.resize((2400, round(t.height * 2400 / t.width)), Image.LANCZOS)
        t.save(os.path.join(OUT, f"title_{v}.png"))
        manifest[f"title_{v}"] = {"w": t.width, "h": t.height}
    for fmt, (out, titled) in FORMATS.items():
        w, h = (int(s) for s in fmt.rsplit("_", 1)[1].split("x"))
        d = os.path.join(OUT, fmt)
        os.makedirs(d, exist_ok=True)
        plate = C.finish(Image.open(os.path.join(PLATES, f"{SHOT}_{fmt}.png")).convert("RGB"), False)
        clean = C.finish(Image.open(os.path.join(MATTES, f"{SHOT}_{fmt}_clean.png")).convert("RGB"), False)
        clean.save(os.path.join(d, "background.png"))
        body, fins, fish = masks(fmt, (w, h))
        layers = {}
        for name, m in (("shark", body), ("shark_fins", fins), ("fish", fish)):
            r = cutout(plate, m, os.path.join(d, name + ".png"))
            if r:
                layers[name] = r
        manifest["formats"][fmt] = {"w": w, "h": h, "output": out, "titled": titled, "layers": layers}
        print(fmt, list(layers))
    with open(os.path.join(OUT, "manifest.json"), "w") as f:
        json.dump(manifest, f, indent=1)


if __name__ == "__main__":
    main()
