"""Coral reef groups: several species from corals2.py growing together on one shared rock outcrop,
the way real reef patches look. Tall species stand at the back (slightly darker and bluer, further
away), low ones crowd the front, so the group is wide and dense enough for a fish to hide behind.

usage: python3 corals3.py outdir      (needs corals2.py next to it)
"""
import os, random, sys, tempfile
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
OUTDIR = sys.argv[1] if len(sys.argv) > 1 else "."
src = open(os.path.join(HERE, "corals2.py")).read()
src = src[:src.index("makers = [")]
G = {"__name__": "corals2_lib", "__file__": "corals2.py"}
sys.argv = [sys.argv[0], tempfile.mkdtemp()]          # corals2 writes its single sprites to a temp folder
exec(compile(src, "corals2.py", "exec"), G)
np_ = G["np"]; ndimage = G["ndimage"]; Canvas = G["Canvas"]; ramp = G["ramp"]; hexc = G["hexc"]
G["rock_base"] = lambda c, rng, **k: None             # the group has one shared rock instead

SPECIES = {k: G[k] for k in ("brain", "staghorn", "elkhorn", "table", "sea_fan", "pillar", "barrel", "boulder", "anemone")}
SPRITE_BASE = 58                                      # species sprites stand on this row of their 64 grid

def sprite(name, seed):
    return SPECIES[name](random.Random(seed))         # 64x64 RGBA, uint8

class GroupCanvas(Canvas):
    def __init__(self, w, h):
        self.rgb = np.zeros((h, w, 3), np.float32); self.a = np.zeros((h, w), bool)
        self.w, self.h = w, h

    def paste(self, img, x_center, base_y, depth=0.0):
        """Paste a species sprite with its foot at (x_center, base_y). depth 0..1 fades it toward the water."""
        hh, ww = img.shape[:2]
        x0, y0 = int(x_center) - ww // 2, int(base_y) - SPRITE_BASE
        sx0, sy0 = max(0, -x0), max(0, -y0)
        sx1, sy1 = min(ww, self.w - x0), min(hh, self.h - y0)
        part = img[sy0:sy1, sx0:sx1]
        m = part[..., 3] > 0
        rgb = part[..., :3].astype(np.float32)
        if depth:
            water = np.array([8, 78, 122], np.float32)
            rgb = rgb * (1 - 0.2 * depth) * (1 - 0.4 * depth) + water * 0.4 * depth
        tgt = self.rgb[y0 + sy0:y0 + sy1, x0 + sx0:x0 + sx1]
        tgt[m] = rgb[m]
        self.a[y0 + sy0:y0 + sy1, x0 + sx0:x0 + sx1] |= m

    def rock(self, rng, top, height_var=4):
        """Shared reef rock: a long lumpy outcrop along the bottom. Returns the rock's top row per column."""
        Y, X = np.mgrid[0:self.h, 0:self.w].astype(np.float32)
        r_ = np.random.default_rng(rng.randint(0, 999))
        xs = np.arange(self.w, dtype=np.float32)
        k = r_.uniform(-1, 1, self.w // 10 + 3)
        line = np.interp(xs / 10.0, np.arange(len(k)), k) * height_var          # gentle lumps along the top
        line = ndimage.gaussian_filter1d(line, 2) + top
        ends = np.minimum(xs, self.w - 1 - xs)                                    # rounded ends
        line += np.clip(8 - ends, 0, 8) ** 1.6 * 0.6
        bottom = self.h - 2 - np.abs(ndimage.gaussian_filter1d(r_.uniform(-1, 1, self.w), 3)) * 3
        m = (Y >= line[None, :]) & (Y <= bottom[None, :])
        g = r_.uniform(-1, 1, (self.h // 2 + 3, self.w // 2 + 3)).astype(np.float32)
        pits = (ndimage.zoom(g, 2, order=3)[:self.h, :self.w] > 0.6) & m
        self.put(m, G["ROCK"], '1d1a18', dark=pits)
        tops = np.where(m.any(0), m.argmax(0), self.h)
        return tops

def group(name, w, h, rock_top, back, front, seed):
    """back/front: lists of (species, x) placed left to right."""
    rng = random.Random(seed)
    c = GroupCanvas(w, h)
    # far row first (behind the rock), then the rock, then the near row on top of it
    for i, (sp, x) in enumerate(back):
        c.paste(sprite(sp, seed * 31 + i), x, rock_top - 8, depth=0.6)
    tops = c.rock(rng, rock_top)
    for i, (sp, x) in enumerate(front):
        foot = int(np.clip(tops[int(np.clip(x, 0, w - 1))] + 3, 0, h - 1))
        c.paste(sprite(sp, seed * 57 + i), x, foot)
    img = np.zeros((h, w, 4), np.uint8)
    img[..., :3] = np.clip(c.rgb, 0, 255); img[..., 3] = np.where(c.a, 255, 0)
    # trim empty margins, keep the bottom edge where it is
    cols = np.nonzero(img[..., 3].any(0))[0]; rows = np.nonzero(img[..., 3].any(1))[0]
    img = img[max(0, rows[0] - 1):, max(0, cols[0] - 1):cols[-1] + 2]
    Image.fromarray(img, "RGBA").save(f"{OUTDIR}/{name}_1x.png")
    Image.fromarray(img, "RGBA").resize((img.shape[1] * 6, img.shape[0] * 6), Image.NEAREST).save(f"{OUTDIR}/{name}.png")
    return img

groups = [
    # a big patch reef: staghorn thicket and a sea fan behind, brain coral and boulders in front
    group("reef_group_patch", 176, 96, 72,
          back=[("staghorn", 30), ("sea_fan", 62), ("elkhorn", 98), ("staghorn", 138), ("pillar", 160)],
          front=[("boulder", 22), ("brain", 58), ("anemone", 92), ("boulder", 122), ("brain", 154)], seed=1),
    # a tall outcrop: pillar corals and table corals stacked up, barrel sponge in front
    group("reef_group_pillars", 150, 100, 76,
          back=[("pillar", 24), ("table", 58), ("pillar", 92), ("elkhorn", 126)],
          front=[("barrel", 34), ("boulder", 76), ("anemone", 112), ("brain", 136)], seed=2),
    # an elkhorn stand: wide flat branches overhead, a low thicket under them
    group("reef_group_elkhorn", 168, 96, 72,
          back=[("elkhorn", 30), ("elkhorn", 78), ("sea_fan", 118), ("elkhorn", 148)],
          front=[("staghorn", 36), ("boulder", 68), ("brain", 100), ("anemone", 138)], seed=3),
    # a sponge garden: barrel sponges and fans, softer and taller
    group("reef_group_sponges", 156, 100, 76,
          back=[("sea_fan", 26), ("table", 64), ("sea_fan", 100), ("staghorn", 134)],
          front=[("barrel", 30), ("anemone", 70), ("barrel", 108), ("boulder", 140)], seed=4),
]

# preview sheet on the game's water colour
pad = 8
W = max(g.shape[1] for g in groups) * 2 + pad * 3
rows = [groups[0:2], groups[2:4]]
H = sum(max(g.shape[0] for g in r) for r in rows) + pad * 3
sheet = np.zeros((H, W, 3), np.float32); sheet[:] = (6, 112, 168)
y = pad
for r in rows:
    x = pad; rh = max(g.shape[0] for g in r)
    for g in r:
        gh, gw = g.shape[:2]; yy0 = y + rh - gh
        a = g[..., 3:4] / 255.0
        sheet[yy0:yy0 + gh, x:x + gw] = sheet[yy0:yy0 + gh, x:x + gw] * (1 - a) + g[..., :3] * a
        x += gw + pad
    y += rh + pad
Image.fromarray(sheet.astype(np.uint8)).resize((W * 3, H * 3), Image.NEAREST).save(f"{OUTDIR}/groups_sheet.png")
print("ok", [g.shape[:2] for g in groups])
