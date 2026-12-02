"""The final v2 capsule: shot "strike", title B (M3B), every Steam format, into ../v2/final/.

    python compose_final.py            build the set, check every file, write previews/final_sheet.png
    python compose_final.py --scan     for each format, list the title heights where a fin crosses whole letters

The shark and the clownfish come from the same render as the plate (../v2/plates/mattes, see compose_capsules.py).
Over the title they follow one rule, letter by letter:
  * a body that crosses a letter from edge to edge (top to bottom, or side to side) is IN FRONT of that letter:
    the letter visibly continues on both sides, so it reads as the fin passing in front of it;
  * a body that only clips part of a letter goes BEHIND it, so no letter ever has a piece missing.
The title's place and width are set per format in LAYOUT, chosen by looking at each one.
"""
import os
import sys
import argparse
from collections import deque

import numpy as np
from PIL import Image, ImageChops, ImageDraw, ImageFilter, ImageEnhance

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import compose_capsules as C  # noqa: E402

V2 = os.path.join(os.path.dirname(HERE), "v2")
PLATES = os.path.join(V2, "plates")
OUT = os.path.join(V2, "final")
SHOT, TITLE = "v2_strike", "B"

#  output                                plate format                 size          title centre-y  title width
LAYOUT = {
    "store/main_capsule_1232x706":         ("main_capsule_1232x706",    (1232, 706),  0.700, 0.58),
    "store/header_capsule_920x430":        ("header_capsule_920x430",   (920, 430),   0.740, 0.58),
    "store/small_capsule_462x174":         ("small_capsule_462x174",    (462, 174),   0.700, 0.60),
    "store/vertical_capsule_748x896":      ("vertical_capsule_748x896", (748, 896),   0.820, 0.72),
    "library/library_capsule_600x900":     ("library_capsule_600x900",  (600, 900),   0.830, 0.76),
    "library/library_header_920x430":      ("header_capsule_920x430",   (920, 430),   0.740, 0.58),
    "master/master_keyart_logo_3840x2160": ("keyart_3840x2160",         (3840, 2160), 0.700, 0.58),
}
ART = {
    "master/master_keyart_3840x2160":  ("keyart_3840x2160",         (3840, 2160)),
    "library/library_hero_3840x1240":  ("library_hero_3840x1240",   (3840, 1240)),
    "store/page_background_1438x810":  ("page_background_1438x810", (1438, 810)),
}
MAX_LETTER_COVER = 0.45   # a crossing may hide at most this much of a letter


# ------------------------------------------------------------------ letters

def _components(a):
    h, w = a.shape
    lab = np.zeros(a.shape, np.int32)
    sizes = [0]
    for y, x in zip(*np.nonzero(a)):
        if lab[y, x]:
            continue
        n = len(sizes)
        lab[y, x] = n
        q, s = deque([(y, x)]), 0
        while q:
            yy, xx = q.popleft()
            s += 1
            for p, r in ((yy - 1, xx), (yy + 1, xx), (yy, xx - 1), (yy, xx + 1)):
                if 0 <= p < h and 0 <= r < w and a[p, r] and not lab[p, r]:
                    lab[p, r] = n
                    q.append((p, r))
        sizes.append(s)
    return lab, sizes


def letter_labels(logo):
    """Label every inked pixel of the title with its letter (1..7, left to right). The letter faces are separate
    shapes; the extrusion and shadow between them are given to the nearest face by growing the faces through the ink."""
    arr = np.asarray(logo).astype(np.int16)
    alpha = arr[..., 3]
    ink = alpha > 128
    face = (alpha > 200) & (arr[..., :3].mean(axis=2) > 150)
    lab, sizes = _components(face)
    big = [i for i, s in enumerate(sizes) if i and s > max(sizes) * 0.15]
    order = sorted(big, key=lambda i: np.nonzero(lab == i)[1].mean())
    out = np.zeros(lab.shape, np.int32)
    for k, i in enumerate(order, 1):
        out[lab == i] = k
    for _ in range(max(lab.shape)):
        free = ink & (out == 0)
        if not free.any():
            break
        grown = out.copy()
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            src = np.roll(np.roll(out, dy, 0), dx, 1)
            take = free & (grown == 0) & (src > 0)
            grown[take] = src[take]
        if (grown == out).all():
            break
        out = grown
    return out, len(order)


def crossings(subject, letters, n, x, y):
    """For each letter: 'clear', 'cross' (a body crosses it edge to edge, readable) or 'clip' (part of it covered).
    `subject` is the full-image bool mask; the title's top-left is at (x, y)."""
    lh, lw = letters.shape
    sub = subject[y:y + lh, x:x + lw]
    result = {}
    for k in range(1, n + 1):
        lm = letters == k
        ys, xs = np.nonzero(lm)
        y0, y1, x0, x1 = ys.min(), ys.max(), xs.min(), xs.max()
        over = sub & lm
        if over.sum() < lm.sum() * 0.003:
            result[k] = ("clear", 0.0)
            continue
        cover = over.sum() / lm.sum()
        # A true crossing leaves the letter visible on BOTH sides of the body: what's left of it falls into two or
        # more real pieces. A body that only caps its top or takes a corner leaves one piece: that reads as a
        # missing part, so it goes behind the letter.
        rest = (lm & ~sub)[y0:y1 + 1, x0:x1 + 1]
        _, sizes = _components(rest)
        pieces = sum(1 for s in sizes[1:] if s >= lm.sum() * 0.10)
        result[k] = ("cross" if pieces >= 2 and cover <= MAX_LETTER_COVER else "clip", float(cover))
    return result


# ------------------------------------------------------------------ composing

def subject_bool(fmt, raw):
    m = C.subject_mask(PLATES, SHOT, fmt, raw)
    return m, (np.asarray(m) > 128 if m is not None else None)


def split_fins(soft, height):
    """The subject's thin parts (fins, fin tips, the tail's lobes) apart from its thick body: an opening with a disc
    about 4.5% of the image height keeps the body and drops anything thinner. Fins stick out towards the camera, so
    they may pass in front of the title while the body stays behind it."""
    hard = soft.point(lambda v: 255 if v > 128 else 0)
    k = max(5, (round(height * 0.045) // 2) * 2 + 1)
    body = hard.filter(ImageFilter.MinFilter(k)).filter(ImageFilter.MaxFilter(k)).filter(ImageFilter.MaxFilter(3))
    thin = ImageChops.subtract(hard, body)
    return np.asarray(thin) > 128


def compose(fmt, size, cy, width, xoff=0.0):
    raw = C.v2_plate(PLATES, SHOT, fmt, size)
    soft, _ = subject_bool(fmt, raw)
    logo = C._title_logo(TITLE, size[0], width)
    x, y = (size[0] - logo.width) // 2 + round(xoff * size[0]), round(size[1] * cy - logo.height / 2)
    base = C.finish(raw, True, strength=0.5, centre_y=cy)
    img = base.convert("RGBA")
    img.alpha_composite(logo, (x, y))
    status = {}
    if soft is not None:
        letters, n = letter_labels(logo)
        fins = split_fins(soft, size[1])
        status = crossings(fins, letters, n, x, y)
        # Over the title's ink only fins that cross a whole letter are in front; the body, and fins that only clip a
        # letter, are behind it. Off the ink (the title's shadow) the subject is in front everywhere.
        ink = np.zeros(fins.shape, bool)
        ink_logo = Image.new("RGBA", size, (0, 0, 0, 0))
        ink_logo.paste(logo, (x, y))
        ink = np.asarray(ink_logo.getchannel("A")) > 20
        crossed = np.zeros(fins.shape, bool)
        for k, (s, _) in status.items():
            if s == "cross":
                crossed[y:y + letters.shape[0], x:x + letters.shape[1]] |= letters == k
        allow = ~ink | (crossed & fins)
        am = Image.fromarray((allow * 255).astype("uint8")).filter(ImageFilter.GaussianBlur(0.7))
        front = ImageChops.multiply(soft, am)
        if crossed.any():
            cl = Image.fromarray((crossed * 255).astype("uint8"))
            only = Image.new("RGBA", size, (0, 0, 0, 0))
            only.paste(ink_logo, (0, 0), cl)
            fin_front = ImageChops.multiply(front, Image.fromarray((fins * 255).astype("uint8")))
            img = C.contact_shadow(img, fin_front, only, 0, 0)
        img = Image.composite(base.convert("RGBA"), img, front)
    return img.convert("RGB"), status


def word(st):
    return "".join(("[" + "REEFRUN"[k - 1] + "]") if s == "cross" else ("(" + "REEFRUN"[k - 1] + ")") if s == "clip"
                   else "REEFRUN"[k - 1] for k, (s, _) in st.items())


def scan():
    for rel, (fmt, size, cy, width, _xo) in LAYOUT.items():
        raw = C.v2_plate(PLATES, SHOT, fmt, size)
        _, sub = subject_bool(fmt, raw)
        logo = C._title_logo(TITLE, size[0], width)
        letters, n = letter_labels(logo)
        x = (size[0] - logo.width) // 2
        print(f"{rel}  (letters found: {n})")
        for i in range(0, 61):
            c = 0.20 + i * 0.012
            y = round(size[1] * c - logo.height / 2)
            if y < 0 or y + logo.height > size[1]:
                continue
            st = crossings(sub, letters, n, x, y)
            word = "".join("REEFRUN"[k - 1] if s == "clear" else ("[" + "REEFRUN"[k - 1] + "]" if s == "cross" else "(" + "REEFRUN"[k - 1] + ")") for k, (s, _) in st.items())
            if "[" in word:
                print(f"   y={c:.3f}  {word}")


def main():
    for sub in ("store", "library", "master", "previews"):
        os.makedirs(os.path.join(OUT, sub), exist_ok=True)
    big = C.v2_title(TITLE)
    import glob
    for old in glob.glob(os.path.join(OUT, "master", "title_reefrun_*.png")) + glob.glob(os.path.join(OUT, "library", "library_logo_*.png")):
        os.remove(old)
    C.save(big, os.path.join(OUT, "master", f"title_reefrun_{big.width}x{big.height}.png"))
    lib = big.resize((1280, round(big.height * 1280 / big.width)), Image.LANCZOS)
    C.save(lib, os.path.join(OUT, "library", f"library_logo_1280x{lib.height}.png"))
    for rel, (fmt, size) in ART.items():
        img = C.v2_plate(PLATES, SHOT, fmt, size)
        if rel.startswith("store/page_background"):
            img = ImageEnhance.Brightness(ImageEnhance.Color(img).enhance(0.75)).enhance(0.42)
        C.save(C.finish(img, False), os.path.join(OUT, rel + ".png"))
    for rel, (fmt, size, cy, width, xoff) in LAYOUT.items():
        img, st = compose(fmt, size, cy, width, xoff)
        assert img.size == size
        C.save(img, os.path.join(OUT, rel + ".png"))
        word = "".join("REEFRUN"[k - 1] if s == "clear" else ("[" + "REEFRUN"[k - 1] + "]" if s == "cross" else "(" + "REEFRUN"[k - 1] + ")") for k, (s, _) in st.items())
        print(f"{rel}: {word}   [X] = crossed, in front   (X) = clipped, behind the letter")
    check()
    sheet()


def check():
    problems, n = [], 0
    for root, _, files in os.walk(OUT):
        for f in files:
            if not f.endswith(".png") or "previews" in root:
                continue
            n += 1
            p = os.path.join(root, f)
            im = Image.open(p)
            wh = tuple(int(t) for t in f[:-4].rsplit("_", 1)[1].split("x"))
            if im.size != wh:
                problems.append(f"{f}: {im.size} != {wh}")
            want = "RGBA" if f.startswith(("library_logo", "title_reefrun")) else "RGB"
            if im.mode != want:
                problems.append(f"{f}: {im.mode} != {want}")
            if float(np.asarray(im.convert("L"), dtype=np.float32).std()) < 8:
                problems.append(f"{f}: looks blank")
    print(f"checked {n} files: " + ("all OK" if not problems else "; ".join(problems)))


def sheet():
    items = [r for r in LAYOUT if not r.startswith("library/library_header")] + list(ART)
    W = 1960
    board = Image.new("RGB", (W, 1500), C.STEAM_BG)
    d = ImageDraw.Draw(board)
    d.text((20, 14), "REEF RUN final capsule (strike, title B): every format, plus 231x87 and 308x176 as Steam shows them",
           font=C._font(30), fill=(238, 246, 247))
    x, y, rowh = 20, 70, 0
    for rel in items:
        im = Image.open(os.path.join(OUT, rel + ".png")).convert("RGB")
        im.thumbnail((620, 420), Image.LANCZOS)
        if x + im.width > W - 20:
            x, y, rowh = 20, y + rowh + 46, 0
        board.paste(im, (x, y))
        d.text((x, y + im.height + 6), rel.split("/")[1], font=C._font(20), fill=C.LABEL)
        x += im.width + 24
        rowh = max(rowh, im.height)
    y += rowh + 60
    small = Image.open(os.path.join(OUT, "store/small_capsule_462x174.png")).convert("RGB").resize((231, 87), Image.LANCZOS)
    main = Image.open(os.path.join(OUT, "store/main_capsule_1232x706.png")).convert("RGB").resize((308, 176), Image.LANCZOS)
    board.paste(small, (20, y)); board.paste(main, (280, y))
    d.text((20, y + 182), "small capsule at 231x87, main capsule at 308x176", font=C._font(20), fill=C.LABEL)
    board = board.crop((0, 0, W, y + 220))
    C.save(board, os.path.join(OUT, "previews", "final_sheet.png"))


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--scan", action="store_true")
    a = ap.parse_args()
    scan() if a.scan else main()
