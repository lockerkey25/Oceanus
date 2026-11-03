"""Cute, tightly packed coral clusters (shelters) in the game's sprite style.

Real reef species (branching coral, brain coral, tube sponges, sea fans, anemones, table coral,
seaweed, a starfish), drawn chunky and bright like shelter.png / the food sprites: 3-4 flat tones,
a light rim on the top-left, a shadow rim on the bottom-right, a shiny dot, and a 1 px outline in a
dark shade of each piece's own colour. Pieces overlap heavily on a small sand mound, so every
cluster is a solid, rounded clump a fish can hide behind.

usage: python3 corals4.py outdir
"""
import math, random, sys
import numpy as np
from PIL import Image
from scipy import ndimage

OUT = sys.argv[1] if len(sys.argv) > 1 else "."
SCALE = 6
N4 = ndimage.generate_binary_structure(2, 1)
def hexc(h): return np.array([int(h[i:i + 2], 16) for i in (0, 2, 4)], np.float32)
def pal(*hs): return [hexc(h) for h in hs]   # outline, shadow, mid, light, shine

PAL = {
    'pink':     pal('6b1f4f', 'c2417f', 'e86aa6', 'ff9fc8', 'fff0f7'),
    'purple':   pal('3a1f66', '7044b8', '9b6ee0', 'c7a2ff', 'f3e8ff'),
    'orange':   pal('6e2a10', 'd2552a', 'f5873e', 'ffb768', 'fff0d6'),
    'yellow':   pal('6a4a10', 'd0a020', 'f4cc40', 'ffe68a', 'fffbe0'),
    'teal':     pal('104a52', '1f8c94', '34bfc2', '7fe3df', 'e6fffd'),
    'green':    pal('1f4a1a', '3f8c2e', '66bb3c', '9ee05c', 'eaffd8'),
    'red':      pal('5a1420', 'b02e44', 'e0546c', 'ff8ea0', 'ffe8ec'),
    'blue':     pal('1a2a66', '3a56b8', '5a80e6', '94b4ff', 'eef3ff'),
    'lavender': pal('4a2a6a', '9060c0', 'c08ae6', 'e8c4ff', 'fff4ff'),
    'sand':     pal('6b4a2a', 'd9b48a', 'f0d2a6', 'fbe6c4', 'fff6e6'),
    'stone':    pal('3e2a3a', '8a6178', 'ad84a0', 'cfa9c3', 'f2e2ec'),
}

class C:
    def __init__(self, w, h):
        self.w, self.h = w, h
        self.Y, self.X = np.mgrid[0:h, 0:w].astype(np.float32)
        self.rgb = np.zeros((h, w, 3), np.float32); self.a = np.zeros((h, w), bool)

    # shapes
    def ell(self, cx, cy, rx, ry): return ((self.X - cx) / rx) ** 2 + ((self.Y - cy) / ry) ** 2 <= 1
    def cap(self, x0, y0, x1, y1, r0, r1):
        X, Y = self.X, self.Y; vx, vy = x1 - x0, y1 - y0
        t = np.clip(((X - x0) * vx + (Y - y0) * vy) / (vx * vx + vy * vy + 1e-9), 0, 1)
        return np.hypot(X - (x0 + t * vx), Y - (y0 + t * vy)) <= r0 + (r1 - r0) * t

    def paint(self, m, p, rim=2, shine=None, dark=None, light=None):
        """Cartoon shading: light rim top-left, shadow rim bottom-right, flat middle, outline."""
        m = m & (self.Y < self.h - 1)
        if not m.any(): return
        up = np.zeros_like(m); up[rim:, rim:] = m[:-rim, :-rim]          # shape shifted down-right
        dn = np.zeros_like(m); dn[:-rim, :-rim] = m[rim:, rim:]          # shape shifted up-left
        col = np.zeros(m.shape + (3,), np.float32); col[:] = p[2]
        col[m & ~dn] = p[1]                                              # bottom-right edge: shadow
        col[m & ~up] = p[3]                                              # top-left edge: light
        if dark is not None: col[dark & m] = p[1]
        if light is not None: col[light & m] = p[3]
        if shine is not None:
            for sx, sy, r in shine:
                col[self.ell(sx, sy, r, r) & m] = p[4]
        self.rgb[m] = col[m]
        o = ndimage.binary_dilation(m, N4) & ~m
        self.rgb[o] = p[0]; self.a |= m | o

    # species ------------------------------------------------------------
    def branching(self, x, by, h, p, rng, r=2.6):
        """Branching (Acropora-style) coral: chunky forks with round tips."""
        m = np.zeros((self.h, self.w), bool); tips = []
        def grow(x0, y0, a, L, rr, d):
            x1, y1 = x0 + math.cos(a) * L, y0 - math.sin(a) * L
            nonlocal m
            m |= self.cap(x0, y0, x1, y1, rr, rr * 0.85)
            if d < 2:
                s = rng.uniform(0.45, 0.65)
                grow(x1, y1, a + s, L * 0.72, rr * 0.85, d + 1)
                grow(x1, y1, a - s, L * 0.72, rr * 0.85, d + 1)
            else:
                tips.append((x1, y1, rr * 1.25))
        grow(x, by, math.pi / 2 + rng.uniform(-0.15, 0.15), h * 0.42, r, 0)
        for tx, ty, tr in tips: m |= self.ell(tx, ty, tr, tr)
        self.paint(m, p, shine=[(tx - tr * 0.4, ty - tr * 0.4, 0.8) for tx, ty, tr in tips])

    def seaweed(self, x, by, h, p, rng, n=3):
        for k in range(n):
            xb = x + (k - (n - 1) / 2) * 4; hk = h * rng.uniform(0.75, 1.0); ph = rng.uniform(0, 6.3)
            ys = np.arange(int(by - hk), int(by) + 1)
            m = np.zeros((self.h, self.w), bool)
            for yv in ys:
                t = (by - yv) / hk
                cx = xb + math.sin(t * 5 + ph) * 2.2 * t
                w = 2.2 - 0.9 * t
                m |= self.ell(cx, yv, w, 1.0)
            m |= self.ell(xb + math.sin(5 + ph) * 2.2, by - hk, 1.8, 2.2)
            self.paint(m, p, rim=1)

    def fan(self, x, by, r, p, rng):
        """Sea fan: a round net on a short stem."""
        cy = by - r - 3
        disc = self.ell(x, cy, r, r * 0.95)
        cell = ((self.X.astype(int) + self.Y.astype(int)) % 4 == 0) | ((self.X.astype(int) - self.Y.astype(int)) % 4 == 0)
        rim = disc & ~ndimage.binary_erosion(disc, iterations=2)
        net = disc & (cell | rim)
        stem = self.cap(x, by, x, cy + r * 0.5, 1.6, 1.2)
        self.paint(net | stem, p, rim=1)

    def tubes(self, x, by, h, p, rng, n=3):
        """Tube sponges: chunky pipes with dark holes."""
        for k in range(n):
            cx = x + (k - (n - 1) / 2) * 6 + rng.uniform(-0.5, 0.5); hk = h * (1.0 - 0.22 * abs(k - (n - 1) / 2)) * rng.uniform(0.85, 1.0)
            top = by - hk
            m = self.cap(cx, by, cx, top, 3.2, 3.4) | self.ell(cx, top, 3.8, 1.8)
            hole = self.ell(cx, top, 2.4, 1.0)
            self.paint(m, p, shine=[(cx - 2, top + 4, 0.7)])
            self.rgb[hole] = p[0] * 0.6; self.a |= hole

    def brain(self, x, by, r, p, rng):
        """Brain coral: a round dome with a few wiggly grooves."""
        dome = self.ell(x, by, r, r * 0.85) & (self.Y <= by + 1)
        ang = np.arctan2(self.Y - by, self.X - x); rr = np.hypot((self.X - x) / r, (self.Y - by) / (r * 0.85))
        groove = dome & (np.abs(np.sin(rr * 9 + np.sin(ang * 6) * 1.1)) < 0.3) & (rr < 0.86) & (rr > 0.2)
        self.paint(dome, p, dark=groove, shine=[(x - r * 0.45, by - r * 0.55, 1.2)])

    def anemone(self, x, by, r, p, rng, tip=None):
        """Anemone: a round puff of tentacle bobbles."""
        m = np.zeros((self.h, self.w), bool); dots = []
        for i in range(int(r * 6)):
            a = rng.uniform(0.0, math.pi); d = rng.uniform(0.3, 1.0) * r
            tx, ty = x + math.cos(a) * d * 1.15, by - math.sin(a) * d
            m |= self.ell(tx, ty, 1.7, 1.7); dots.append((tx, ty))
        m |= self.ell(x, by, r * 1.05, r * 0.5)
        self.paint(m, p, rim=1)
        if tip is not None:
            for tx, ty in dots[::2]:
                t = self.ell(tx, ty - 0.6, 0.8, 0.8) & m
                self.rgb[t] = tip

    def bubbles(self, x0, x1, by, h, p, rng):
        """Bubble coral (Plerogyra): a packed mound of round bubbles that fills the gaps."""
        cx, rx = (x0 + x1) / 2, (x1 - x0) / 2
        pts = []
        for _ in range(int(rx * h / 13)):
            x = rng.uniform(x0 + 2, x1 - 2)
            top = by - h * math.sqrt(max(0.0, 1 - ((x - cx) / rx) ** 2))
            pts.append((x, rng.uniform(top + 3, by), rng.uniform(3.6, 5.4)))
        pts.sort(key=lambda t: t[1])
        for x, y, r in pts:
            self.paint(self.ell(x, y, r, r * 0.92), p, rim=1, shine=[(x - r * 0.4, y - r * 0.45, 0.6)])

    def table(self, x, by, r, p, rng):
        stem = self.cap(x, by, x, by - r * 0.9, 1.8, 1.5)
        self.paint(stem, p)
        plate = self.ell(x, by - r * 0.95, r, 2.6)
        self.paint(plate, p, rim=1, shine=[(x - r * 0.5, by - r * 0.95 - 1, 0.8)])

    def starfish(self, x, y, r, p, rng):
        a0 = rng.uniform(0, 1)
        ang = np.arctan2(self.Y - y, self.X - x) + a0; d = np.hypot(self.X - x, self.Y - y)
        m = d <= r * (0.45 + 0.55 * (np.cos(ang * 5) * 0.5 + 0.5) ** 2)
        dots = m & ((self.X.astype(int) + self.Y.astype(int)) % 3 == 0) & (d > 1.5)
        self.paint(m, p, rim=1, light=dots)

    def pebbles(self, x, by, p, rng, n=3):
        for k in range(n):
            cx = x + (k - (n - 1) / 2) * 5 + rng.uniform(-1, 1); rx = rng.uniform(2.2, 3.2)
            self.paint(self.ell(cx, by - rx * 0.5, rx, rx * 0.7), p, rim=1, shine=[(cx - 1, by - rx * 0.8, 0.5)])

    def sand(self, x0, x1, by, h, p, rng):
        cx, rx = (x0 + x1) / 2, (x1 - x0) / 2
        m = self.ell(cx, by + h * 0.4, rx, h) & (self.Y <= by + 1)
        grains = m & ((self.X.astype(int) * 7 + self.Y.astype(int) * 13) % 11 == 0)
        self.paint(m, p, rim=1, dark=grains)

    def save(self, name):
        img = np.zeros((self.h, self.w, 4), np.uint8)
        img[..., :3] = np.clip(self.rgb, 0, 255); img[..., 3] = np.where(self.a, 255, 0)
        rows = np.nonzero(img[..., 3].any(1))[0]; cols = np.nonzero(img[..., 3].any(0))[0]
        img = img[rows[0]:rows[-1] + 1, cols[0]:cols[-1] + 1]
        Image.fromarray(img, "RGBA").save(f"{OUT}/{name}_1x.png")
        Image.fromarray(img, "RGBA").resize((img.shape[1] * SCALE, img.shape[0] * SCALE), Image.NEAREST).save(f"{OUT}/{name}.png")
        return img

P = PAL
def g1(rng):   # "candy patch": pink brain corals under purple branching coral and a red fan
    c = C(100, 70); B = 60
    c.fan(70, B - 6, 13, P['red'], rng)
    c.branching(36, B - 4, 44, P['purple'], rng)
    c.seaweed(84, B - 2, 34, P['teal'], rng)
    c.branching(56, B - 4, 36, P['orange'], rng)
    c.seaweed(18, B - 2, 28, P['green'], rng)
    c.branching(76, B - 6, 30, P['pink'], rng, r=2.2)
    c.sand(6, 94, B + 2, 7, P['sand'], rng)
    c.bubbles(12, 90, B - 1, 20, P['teal'], rng)
    c.brain(30, B, 12, P['pink'], rng)
    c.anemone(58, B, 9, P['lavender'], rng, tip=hexc('ff8ec4'))
    c.brain(78, B + 1, 9, P['yellow'], rng)
    c.pebbles(14, B + 3, P['stone'], rng, n=2)
    c.starfish(46, B + 2, 3.6, P['orange'], rng)
    return c.save("cute_reef_candy")

def g2(rng):   # "tube garden": orange tubes and teal table coral, blue branching behind
    c = C(96, 72); B = 62
    c.branching(28, B - 4, 40, P['blue'], rng)
    c.seaweed(70, B - 2, 40, P['green'], rng, n=4)
    c.table(50, B - 6, 14, P['teal'], rng)
    c.branching(86, B - 4, 30, P['red'], rng, r=2.2)
    c.seaweed(10, B - 2, 26, P['teal'], rng)
    c.sand(4, 92, B + 2, 7, P['sand'], rng)
    c.bubbles(8, 90, B - 1, 16, P['lavender'], rng)
    c.tubes(24, B, 22, P['orange'], rng)
    c.brain(52, B + 1, 10, P['purple'], rng)
    c.tubes(76, B, 16, P['yellow'], rng, n=2)
    c.anemone(40, B + 1, 6, P['pink'], rng, tip=hexc('fff0f7'))
    c.pebbles(88, B + 3, P['stone'], rng, n=2)
    return c.save("cute_reef_tubes")

def g3(rng):   # "fan forest": two sea fans and seaweed, a big anemone to hide in
    c = C(100, 74); B = 64
    c.fan(30, B - 6, 14, P['purple'], rng)
    c.fan(64, B - 8, 15, P['red'], rng)
    c.seaweed(48, B - 2, 44, P['teal'], rng, n=3)
    c.seaweed(86, B - 2, 32, P['green'], rng)
    c.branching(12, B - 3, 30, P['pink'], rng, r=2.2)
    c.sand(4, 96, B + 2, 7, P['sand'], rng)
    c.bubbles(8, 94, B - 1, 20, P['blue'], rng)
    c.anemone(46, B, 13, P['lavender'], rng, tip=hexc('ff8ec4'))
    c.brain(22, B + 1, 9, P['yellow'], rng)
    c.brain(76, B + 1, 11, P['pink'], rng)
    c.starfish(62, B + 3, 3.4, P['red'], rng)
    return c.save("cute_reef_fans")

def g4(rng):   # "big mound": a wide clump, mostly branching coral, for the deepest hiding spot
    c = C(116, 74); B = 64
    c.branching(24, B - 4, 38, P['teal'], rng)
    c.branching(52, B - 5, 48, P['pink'], rng)
    c.branching(82, B - 4, 42, P['purple'], rng)
    c.seaweed(100, B - 2, 34, P['green'], rng)
    c.fan(38, B - 10, 10, P['orange'], rng)
    c.fan(68, B - 12, 9, P['yellow'], rng)
    c.sand(4, 112, B + 2, 8, P['sand'], rng)
    c.bubbles(8, 110, B - 1, 22, P['green'], rng)
    c.brain(20, B + 1, 10, P['blue'], rng)
    c.tubes(46, B, 14, P['yellow'], rng, n=2)
    c.anemone(68, B, 10, P['red'], rng, tip=hexc('ffe8ec'))
    c.brain(94, B + 1, 11, P['orange'], rng)
    c.pebbles(108, B + 3, P['stone'], rng, n=2)
    return c.save("cute_reef_mound")

imgs = [f(random.Random(i + 3)) for i, f in enumerate((g1, g2, g3, g4))]
pad = 8
rows = [imgs[:2], imgs[2:]]
W = max(sum(i.shape[1] for i in r) + pad * 3 for r in rows)
H = sum(max(i.shape[0] for i in r) for r in rows) + pad * 3
sheet = np.zeros((H, W, 3), np.float32); sheet[:] = (6, 112, 168)
y = pad
for r in rows:
    x = pad; rh = max(i.shape[0] for i in r)
    for im in r:
        h, w = im.shape[:2]; y0 = y + rh - h; a = im[..., 3:4] / 255.0
        sheet[y0:y0 + h, x:x + w] = sheet[y0:y0 + h, x:x + w] * (1 - a) + im[..., :3] * a
        x += w + pad
    y += rh + pad
Image.fromarray(sheet.astype(np.uint8)).resize((W * 4, H * 4), Image.NEAREST).save(f"{OUT}/cute_sheet.png")
print("ok", [i.shape[:2] for i in imgs])
