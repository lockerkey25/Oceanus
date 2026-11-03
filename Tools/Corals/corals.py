"""Three pixel-art shelter corals in the style of the game's fish and food sprites:
chunky 48x48 art grid, 4-5 tone shading lit from the top-left, outline in a dark shade of
the object's own colour (like the shrimp). Saved at 8x (384x384, like shelter.png) and 1x."""
import math, random, sys
import numpy as np
from PIL import Image
from scipy import ndimage

OUT = sys.argv[1] if len(sys.argv) > 1 else "."
N = 48
def hexc(h): return np.array([int(h[i:i + 2], 16) for i in (0, 2, 4)], np.uint8)
yy, xx = np.mgrid[0:N, 0:N]              # y down, like an image

def outline(mask, inner=None):
    """Pixels just outside mask (4-neighbour), the sprite's outline."""
    return ndimage.binary_dilation(mask, ndimage.generate_binary_structure(2, 1)) & ~mask

def shade_lr(mask):
    """1 where the pixel to the upper-left is outside (lit), -1 where lower-right is outside (shadow)."""
    lit = mask & ~np.roll(np.roll(mask, 1, 0), 1, 1)
    sh = mask & ~np.roll(np.roll(mask, -1, 0), -1, 1)
    return lit, sh

def stem_o(m): return outline(m)

def pebbles(img, mask_all, rng, spots):
    """Mauve stones at the base (same as the ones in shelter.png)."""
    P = [hexc(c) for c in ('4a2d3a', '7a4f60', '9c6a7d', 'c093a5')]
    for cx, cy, rx, ry in spots:
        m = ((xx - cx) / rx) ** 2 + ((yy - cy) / ry) ** 2 <= 1
        m &= ~mask_all
        img[m] = P[1]
        img[m & ((xx - cx) / rx * 0.7 + (yy - cy) / ry < -0.2)] = P[2]
        img[m & ((xx - cx + rx * 0.35) ** 2 + (yy - cy + ry * 0.35) ** 2 < 1.6)] = P[3]
        o = outline(m) & ~mask_all
        img[o] = P[0]
        mask_all |= m | o
    return mask_all

def finish(img, mask, name):
    a = np.zeros((N, N, 4), np.uint8); a[..., :3] = img; a[..., 3] = np.where(mask, 255, 0)
    Image.fromarray(a, "RGBA").save(f"{OUT}/{name}_1x.png")
    Image.fromarray(a, "RGBA").resize((N * 8, N * 8), Image.NEAREST).save(f"{OUT}/{name}.png")
    return a

# ---------------------------------------------------------------- 1. brain coral dome with a cave
def brain():
    P = {k: hexc(v) for k, v in dict(out='5c1f47', shadow='a3387a', mid='d05fa0', light='ec8cc0',
                                    hi='ffc8e6', groove='8a2c66', cave='2a0f24', cave2='45193b').items()}
    img = np.zeros((N, N, 3), np.uint8)
    cx, base = 23.5, 42
    dome = (((xx - cx) / 19.5) ** 2 + ((yy - base) / 25) ** 2 <= 1) & (yy <= base)
    # a second, smaller lobe on the right so it isn't a perfect half-circle
    dome |= (((xx - 35) / 9) ** 2 + ((yy - base) / 13) ** 2 <= 1) & (yy <= base)
    cave = (((xx - 21) / 6.5) ** 2 + ((yy - base) / 8.5) ** 2 <= 1) & (yy <= base)
    body = dome & ~cave
    img[body] = P['mid']
    # light from the top-left: distance to a light point
    d = np.hypot(xx - 14, yy - 22)
    img[body & (d > 17)] = P['shadow']
    img[body & (d < 10)] = P['light']
    # brain grooves: wavy bands that follow the dome
    r = np.hypot((xx - cx) / 19.5, (yy - base) / 25)
    ang = np.arctan2(yy - base, xx - cx)
    wave = np.sin(r * 26 + np.sin(ang * 9) * 1.6)
    groove = body & (wave > 0.72) & (r < 0.93)
    img[groove] = P['groove']
    img[groove & (d < 10)] = P['mid']
    img[body & ~groove & (d < 6)] = P['hi']
    # the cave: dark inside, a lighter rim at the back
    img[cave] = P['cave']
    img[cave & (np.hypot(xx - 21, yy - base) < 4.5) & (yy > base - 4)] = P['cave2']
    lip = cave & outline(~cave & body) & (yy < base - 1)
    img[lip] = P['shadow']
    o = outline(dome)
    img[o] = P['out']
    mask = dome | o
    mask = pebbles(img, mask, random.Random(1), [(4.5, 42.4, 3.8, 3), (43.2, 42.6, 3.6, 2.8)])
    return finish(img, mask, "shelter_brain")

# ---------------------------------------------------------------- 2. branching purple coral on a rock
def branching():
    P = {k: hexc(v) for k, v in dict(out='331a52', shadow='62379a', mid='8e5fcf', light='b38cee', hi='e3cfff').items()}
    rng = random.Random(7)
    img = np.zeros((N, N, 3), np.uint8)
    body = np.zeros((N, N), bool); tips = np.zeros((N, N), bool)

    def disc(x, y, r):
        return (xx - x) ** 2 + (yy - y) ** 2 <= r * r

    def grow(x, y, a, length, r, depth):
        for i in range(int(length)):
            x += math.cos(a); y -= math.sin(a)
            body[:] |= disc(x, y, r)
            a += rng.uniform(-0.05, 0.05)
        if depth < 3:
            spread = rng.uniform(0.32, 0.45)
            grow(x, y, a + spread, length * rng.uniform(0.62, 0.78), max(0.8, r * 0.8), depth + 1)
            grow(x, y, a - spread, length * rng.uniform(0.62, 0.78), max(0.8, r * 0.8), depth + 1)
        else:
            tips[:] |= disc(x, y, r + 0.55)

    rock = (((xx - 23.5) / 12) ** 2 + ((yy - 42) / 4.5) ** 2 <= 1) & (yy <= 43)
    for x0, a0, L in ((21, 2.05, 12), (23.5, 1.6, 14), (26, 1.12, 12)):
        grow(x0, 39.5, a0, L, 1.35, 0)
    body &= yy < 41
    tips &= yy < 41
    allc = body | tips
    lit, sh = shade_lr(allc)
    img[allc] = P['mid']
    img[sh] = P['shadow']
    img[lit] = P['light']
    img[tips] = P['light']
    img[tips & lit] = P['hi']
    o = outline(allc)
    img[o] = P['out']
    mask = allc | o
    # rock base
    R = [hexc(c) for c in ('1c3340', '2f5566', '41758a', '5d93a6')]
    rb = rock & ~mask
    img[rb] = R[1]
    img[rb & (yy < 40) & (xx < 22)] = R[2]
    img[rb & (yy < 39) & (xx < 17) & (xx > 13)] = R[3]
    ro = outline(rock) & ~mask
    img[ro] = R[0]
    mask |= rb | ro
    mask = pebbles(img, mask, rng, [(9.5, 43, 4, 3), (37.5, 43.2, 4.2, 3)])
    return finish(img, mask, "shelter_branch")

# ---------------------------------------------------------------- 3. orange tube coral cluster with a sea fan
def tubes():
    P = {k: hexc(v) for k, v in dict(out='6a2510', shadow='c0502a', mid='ea7f3c', light='f8a95c',
                                    hi='ffd38c', inside='3d1309', inside2='7a2a14').items()}
    F = {k: hexc(v) for k, v in dict(out='5a1420', shadow='a72e44', mid='d9506a', light='f08a9c').items()}
    img = np.zeros((N, N, 3), np.uint8)
    mask = np.zeros((N, N), bool)
    # sea fan behind: a red lattice fan
    fan = (((xx - 31) / 13) ** 2 + ((yy - 24) / 15) ** 2 <= 1) & (yy < 38)
    lattice = fan & (((xx + yy) % 4 == 0) | ((xx - yy) % 4 == 0) | (np.hypot(xx - 31, yy - 24) > 12.2))
    stem = (np.abs(xx - 31) <= 1) & (yy >= 30) & (yy <= 40)
    fl = lattice | stem
    img[fl] = F['mid']
    img[fl & (xx < 28) & (yy < 22)] = F['light']
    img[fl & ((xx > 36) | (yy > 32))] = F['shadow']
    fo = outline(fl) & (~fan | (np.hypot(xx - 31, yy - 24) > 11.5) | stem_o(stem))
    img[fo] = F['out']
    mask |= fl | fo
    # tubes in front (drawn back to front)
    specs = [(12, 7, 20), (27, 6, 26), (19, 8, 15), (36, 5.5, 33), (8, 5, 31)]   # (x, width, top y)
    for cx, w, top in specs:
        hw = w / 2
        t = (np.abs(xx - cx) <= hw) & (yy >= top) & (yy <= 42)
        rim = (((xx - cx) / (hw + 0.6)) ** 2 + ((yy - top) / 2.6) ** 2 <= 1)
        hole = (((xx - cx) / (hw - 0.9)) ** 2 + ((yy - top) / 1.5) ** 2 <= 1)
        shape = t | rim
        img[shape] = P['mid']
        img[shape & (xx < cx - hw * 0.35)] = P['light']
        img[shape & (xx < cx - hw * 0.6) & (yy < top + 6)] = P['hi']
        img[shape & (xx > cx + hw * 0.45)] = P['shadow']
        bands = t & ((yy - top) % 6 == 4) & ~rim
        img[bands] = P['shadow']
        img[bands & (xx < cx - hw * 0.35)] = P['mid']
        img[rim & ~hole & (yy <= top)] = P['hi']
        img[hole] = P['inside']
        img[hole & (yy > top)] = P['inside2']
        o = outline(shape)
        img[o] = P['out']
        mask = (mask & ~shape) | shape | o
        img[shape] = img[shape]
    return finish(img, mask, "shelter_tubes")

sheets = [brain(), branching(), tubes()]
# preview sheet on the game's water colour, 8x
bg = np.zeros((N, N * 3 + 8, 3), np.uint8); bg[:] = (6, 112, 168)
for i, a in enumerate(sheets):
    x0 = i * (N + 4)
    al = a[..., 3:4] / 255.0
    bg[:, x0:x0 + N] = (bg[:, x0:x0 + N] * (1 - al) + a[..., :3] * al).astype(np.uint8)
Image.fromarray(bg).resize((bg.shape[1] * 6, N * 6), Image.NEAREST).save(f"{OUT}/preview.png")
print("ok")
