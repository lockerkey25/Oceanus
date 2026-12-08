"""Splits the sky picture into depth layers for CloudSky (Assets/Resources/Sky).

    python3 Tools/cloud_layers.py [--preview out.png]

  base  : the plain blue, paler toward the horizon
  far   : the thin streaks and little distant clouds (plus a few more of them)
  back  : the tall tower on the left and the cloud on the right edge, joined by low hills where they were hidden
  main  : the big sunlit cumulus, with puffs added at both ends so it stands on its own
  front : a low bank near the horizon, drawn here in the same colours

The art loops left to right, and so does every layer: each is repeated edge to edge, never mirrored.
All layers are the size of the original art, so they sit exactly where it sat. Each .png gets import settings
from the original's .meta (one whole sprite, uncompressed) the first time it is written.
"""
import os
import re
import sys
import uuid

import numpy as np
from PIL import Image, ImageDraw

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SOURCE = os.path.join(ROOT, "Assets", "Resources", "Bird", "sky.png")
OUT = os.path.join(ROOT, "Assets", "Resources", "Sky")

W, H = 1472, 828
# the art's five colours, farthest to brightest
SKY, C1, C2, C3, C4 = [(141, 195, 249), (177, 213, 247), (198, 219, 249), (220, 231, 245), (255, 244, 231)]
PALETTE = np.array([SKY, C1, C2, C3, C4], np.uint8)
STEP = 4  # the art's stair size: new shapes are drawn at 1/4 size and blown up


def load_labels():
    art = np.array(Image.open(SOURCE).convert("RGB").crop((32, 98, 32 + W, 98 + H)), np.int32)
    # the outer pixels are a pale border: filled from inside, left and right from the other side (the art loops)
    art = np.pad(art[3:-3, 3:-3], ((3, 3), (0, 0), (0, 0)), mode="edge")
    art = np.pad(art, ((0, 0), (3, 3), (0, 0)), mode="wrap")
    dist = ((art[:, :, None, :] - PALETTE[None, None].astype(np.int32)) ** 2).sum(-1)
    return dist.argmin(-1)


def puffs(circles):
    """A mask from (x, y, radius) circles in art pixels, with the art's stair-stepped edge. A circle over one
    side comes back in on the other, so the layers loop."""
    im = Image.new("L", (W // STEP, H // STEP), 0)
    d = ImageDraw.Draw(im)
    for cx, y, r in circles:
        for x in (cx - W, cx, cx + W):
            d.ellipse([(x - r) / STEP, (y - r) / STEP, (x + r) / STEP, (y + r) / STEP], fill=255)
    return np.array(im.resize((W, H), Image.NEAREST)) > 0


def bumpy(rng, points, radius, spread=0.35):
    """Circles scattered along a line, for a lumpy cloud outline."""
    out = []
    for (x0, y0), (x1, y1) in zip(points, points[1:]):
        n = max(1, int(np.hypot(x1 - x0, y1 - y0) / (radius * 0.8)))
        for i in range(n + 1):
            t = i / n
            r = radius * rng.uniform(1 - spread, 1 + spread)
            out.append((x0 + (x1 - x0) * t + rng.uniform(-8, 8), y0 + (y1 - y0) * t + rng.uniform(-10, 10), r))
    return out


def below(points):
    """Everything under a line (to close the bottom of a cloud mass)."""
    im = Image.new("L", (W, H), 0)
    ImageDraw.Draw(im).polygon([(x, y) for x, y in points] + [(points[-1][0], H), (points[0][0], H)], fill=255)
    return np.array(im) > 0


def column_fill(mask):
    """Everything from each column's highest point down."""
    return np.maximum.accumulate(mask, axis=0)


def round_walls(mask, rng, longest=26):
    """Lumps along any long straight side, which filling downwards leaves."""
    lumps = []
    for side in (1, -1):  # a left side, a right side
        edge = mask & ~np.roll(mask, side, axis=1)
        edge[:, :2] = edge[:, -2:] = False
        near = edge | np.roll(edge, 1, axis=1) | np.roll(edge, -1, axis=1)  # a side that wobbles a pixel is still straight
        for x in range(2, W - 2):
            y = 0
            while y < H:
                if not near[y, x]:
                    y += 1
                    continue
                end = y
                while end < H and near[end, x]:
                    end += 1
                if end - y > longest:
                    at = y + rng.uniform(8, 18)
                    while at < end:
                        r = rng.uniform(16, 27)
                        lumps.append((x + side * rng.uniform(4, 12), at, r))
                        at += r * rng.uniform(1.1, 1.6)
                    near[y:end, max(0, x - 3):x + 4] = False  # once for each wall
                y = end
    return mask | puffs(lumps) if lumps else mask


def rect(x0, y0, x1, y1):
    m = np.zeros((H, W), bool)
    m[y0:y1, x0:x1] = True
    return m


# the thin clouds that stand alone in the open sky
WISPS = [(0, 84, 252, 150), (1112, 244, 1470, 266), (740, 360, 996, 384), (1244, 310, 1446, 386)]


def paint(mask, colours):
    """RGBA from a mask and a label image. See-through pixels keep a cloud colour, so filtering leaves no dark rim."""
    rgb = PALETTE[colours]
    rgb[~mask] = C1
    return np.dstack([rgb, np.where(mask, 255, 0).astype(np.uint8)])


def far_layer(labels):
    mask = np.zeros((H, W), bool)
    for x0, y0, x1, y1 in WISPS[1:]:  # the first runs into the tower: cut out, it left half a cloud
        mask[y0:y1, x0:x1] |= labels[y0:y1, x0:x1] == 1
    colours = np.ones((H, W), np.int64)

    # a few more of them, smaller (farther), spread across the open sky
    def stamp(source, scale, x, y, flip=False):
        x0, y0, x1, y1 = WISPS[source]
        piece = Image.fromarray((mask[y0:y1, x0:x1] * 255).astype(np.uint8))
        piece = piece.resize((int((x1 - x0) * scale), max(1, int((y1 - y0) * scale))), Image.NEAREST)
        if flip:
            piece = piece.transpose(Image.FLIP_LEFT_RIGHT)
        a = np.array(piece) > 0
        h, w = a.shape
        extra[y:y + h, x:x + w] |= a[: H - y, : W - x]

    extra = np.zeros((H, W), bool)
    stamp(3, 0.75, 520, 70)
    stamp(3, 0.85, 40, 96, True)
    stamp(1, 0.7, 760, 152)
    stamp(2, 0.8, 380, 28)
    stamp(3, 0.5, 1030, 452, True)
    stamp(3, 0.55, 600, 250)
    return paint(mask | extra, colours)


def back_layer(labels, rng):
    clouds = labels > 0
    for x0, y0, x1, y1 in WISPS:
        clouds &= ~rect(x0, y0, x1, y1)
    clouds[:150, :150] = False
    # the art's own outline where nothing hides it: the left tower, and the cloud on the right edge
    tower = column_fill(clouds & rect(0, 0, 520, H))
    edge = column_fill(clouds & rect(1322, 300, W, H))
    # where the big cumulus covered them: low hills from one to the other
    line = [(500, 262), (570, 370), (660, 480), (760, 556), (880, 590), (1000, 548), (1110, 612), (1230, 640), (1340, 600)]
    hills = puffs(bumpy(rng, line, 46)) | below([(x, y + 12) for x, y in line])
    mask = round_walls(tower | edge | hills, rng)

    colours = np.ones((H, W), np.int64)
    own = (tower | edge) & ((labels == 1) | (labels == 2))
    colours[own] = labels[own]
    # lighter lumps inside the parts that were hidden, so they are not a flat shape
    hidden = mask & ~own
    lumps = []
    for cx, cy in [(560, 420), (640, 540), (470, 520), (800, 640), (940, 620), (1080, 660), (1200, 700), (300, 660), (140, 720)]:
        lumps += bumpy(rng, [(cx - 50, cy + 10), (cx, cy - 20), (cx + 55, cy + 8)], 26)
    colours[hidden & puffs(lumps) & mask] = 2
    return paint(mask, colours)


def main_layer(labels, rng):
    # (ragged limits: a straight cut shows as a straight line in the shading)
    cut = rect(0, 0, 246, H) | rect(1300, 0, W, H) | puffs(bumpy(rng, [(246, 0), (246, H)], 30) + bumpy(rng, [(1300, 0), (1300, H)], 30))
    lit = (labels >= 3) & ~cut
    # drop stray specks
    small = Image.fromarray((lit * 255).astype(np.uint8)).resize((W // 8, H // 8), Image.BOX)
    lit &= np.array(small.resize((W, H), Image.NEAREST)) > 70
    body = column_fill(lit)
    # puffs at both ends, so it rounds off instead of ending in a straight wall
    skirt = puffs(bumpy(rng, [(318, 500), (268, 580), (232, 668), (170, 742), (80, 800), (20, 840)], 42)
                  + bumpy(rng, [(1228, 640), (1272, 706), (1334, 762), (1420, 806), (1460, 840)], 42))
    skirt |= below([(20, 840), (170, 756), (290, 620), (330, 600)]) | below([(1200, 650), (1334, 780), (1460, 840)])
    mask = round_walls(body | skirt, rng)

    colours = np.full((H, W), 3, np.int64)
    # the art's own colours; the blue tones high up are the tower behind showing through, not this cloud's shade
    low = rect(0, 590, W, H) | puffs(bumpy(rng, [(0, 590), (W, 590)], 34))   # a lumpy limit, not a ruled line
    own = body & ((labels >= 3) | ((labels >= 1) & low))
    colours[own] = np.maximum(labels[own], 2)
    shade = puffs(bumpy(rng, [(60, 826), (200, 776), (320, 740)], 34) + bumpy(rng, [(1180, 760), (1300, 800), (1420, 836)], 34))
    colours[skirt & ~body & shade] = 2
    colours[mask & ~body & ~skirt] = 3
    # the lower left, where the art's colours stop: repainted whole, so no straight line is left between them
    foot = mask & (rect(0, 560, 300, H) | puffs(bumpy(rng, [(292, 590), (312, 700), (296, 828)], 30)))
    foot &= ~(body & (labels == 4))
    colours[foot] = 3
    colours[foot & puffs(bumpy(rng, [(60, 826), (200, 776), (300, 736)], 34) + bumpy(rng, [(190, 830), (262, 806), (330, 826)], 28))] = 2
    return paint(mask, colours)


def front_layer(rng):
    # low and uneven, so the big clouds show over it; both ends are level (one copy runs into the next)
    line = [(0, 724), (90, 700), (190, 742), (300, 792), (430, 808), (540, 772), (640, 748), (740, 790),
            (860, 816), (980, 800), (1080, 744), (1170, 716), (1270, 750), (1370, 736), (1472, 724)]
    tops = bumpy(rng, line, 34)
    mask = puffs(tops) | below([(x, y + 8) for x, y in line])
    colours = np.full((H, W), 2, np.int64)
    # a paler cap on the lumps, and a darker foot
    cap = puffs([(x - 4, y - r * 0.30, r * 0.78) for x, y, r in tops])
    cut = puffs([(x + 10, y + r * 0.55, r * 0.95) for x, y, r in tops])
    colours[mask & cap & ~cut] = 3
    foot = puffs(bumpy(rng, [(x, y + 78) for x, y in line], 30)) | below([(x, y + 90) for x, y in line])
    colours[mask & foot] = 1
    return paint(mask, colours)


def base_layer():
    """The plain sky. The top is exactly the art's blue (the cameras clear to it above)."""
    y = np.linspace(0, 1, H)[:, None]
    t = np.clip((y - 0.45) / 0.55, 0, 1) ** 1.5
    rgb = np.array(SKY, float) + (np.array((184, 222, 252), float) - np.array(SKY, float)) * t
    return np.dstack([np.repeat(np.rint(rgb)[:, None, :], W, axis=1).astype(np.uint8), np.full((H, W), 255, np.uint8)])


def build():
    labels = load_labels()
    return {
        "base": base_layer(),
        "far": far_layer(labels),
        "back": back_layer(labels, np.random.default_rng(7)),
        "main": main_layer(labels, np.random.default_rng(11)),
        "front": front_layer(np.random.default_rng(5)),
    }


def write_meta(path):
    meta = open(SOURCE + ".meta").read().replace("\r\n", "\n")
    meta = re.sub(r"guid: \w+", "guid: " + uuid.uuid4().hex, meta, count=1)
    meta = re.sub(r"  internalIDToNameTable:\n.*?\n  externalObjects", "  internalIDToNameTable: []\n  externalObjects", meta, flags=re.S)
    meta = re.sub(r"    sprites:\n.*?\n    outline: \[\]\n    customData", "    sprites: []\n    outline: []\n    customData", meta, flags=re.S)
    meta = re.sub(r"    nameFileIdTable:\n.*?\n  mipmapLimitGroupName", "    nameFileIdTable: {}\n  mipmapLimitGroupName", meta, flags=re.S)
    meta = meta.replace("spriteMode: 2", "spriteMode: 1").replace("spriteMeshType: 1", "spriteMeshType: 0")
    meta = meta.replace("textureCompression: 1", "textureCompression: 0")
    meta = meta.replace("wrapU: 1", "wrapU: 0")   # repeat: the billow reads across the join
    open(path, "w").write(meta)


def main():
    layers = build()
    os.makedirs(OUT, exist_ok=True)
    for name, rgba in layers.items():
        path = os.path.join(OUT, name + ".png")
        Image.fromarray(rgba, "RGBA").save(path)
        if not os.path.exists(path + ".meta"):
            write_meta(path + ".meta")
    if "--preview" in sys.argv:
        sheet = Image.fromarray(layers["base"], "RGBA")
        rows = []
        for name in ("far", "back", "main", "front"):
            layer = Image.fromarray(layers[name], "RGBA")
            alone = sheet.copy()
            alone.alpha_composite(layer)
            rows.append(alone)
        all_ = sheet.copy()
        for name in ("far", "back", "main", "front"):
            all_.alpha_composite(Image.fromarray(layers[name], "RGBA"))
        rows.append(all_)
        out = Image.new("RGB", (W * 2 + 8, H * 3 + 16), (0, 0, 0))
        for i, im in enumerate(rows):
            out.paste(im.convert("RGB"), ((i % 2) * (W + 8), (i // 2) * (H + 8)))
        out.resize((out.width // 2, out.height // 2), Image.LANCZOS).save(sys.argv[sys.argv.index("--preview") + 1])


if __name__ == "__main__":
    main()
