"""Deep Reef generator, v6 (cute style, big map).

A realistic reef cross-section drawn like the game's own art (seaweed.png, shelter.png,
npcfish*.png): flat 2-3 tone shading, chunky rounded shapes, bold dark outlines.
Colours from the shark chase (teal cliffs, grey-green ground with beige grout, cerulean water).
60 art pixels per world unit, the same as the fish. Output is split into 2048 px tiles.

Left to right (world x -25..50, surface y 3.15, deepest floor about -31):
  lagoon (sand, seagrass, patch reefs, a blue hole)    the open sea entrance on the far left
  reef crest with a swim-through, caves underneath     cave system A (+ deep tunnels D)
  fore-reef terraces and a drop-off wall               deep sand plain with coral heads and a pinnacle
  an underwater ridge with its own caves (B)           then a second wall down into
  a deep trench with rock pillars                      then an outer slope with caves (C)
  climbing back up to a shallow reef shelf             right edge cliff

usage: python3 gen6.py [seed] [outdir] [ppu]
"""
import json, math, random, sys, time
import numpy as np
from PIL import Image
from scipy import ndimage
from scipy.spatial import cKDTree
import skimage.measure as skm
from skimage.morphology import skeletonize

T0 = time.time()
def log(m): print(f"[{time.time() - T0:6.1f}s] {m}", flush=True)

SEED = int(sys.argv[1]) if len(sys.argv) > 1 else 5
OUT = sys.argv[2] if len(sys.argv) > 2 else "."
RPPU = int(sys.argv[3]) if len(sys.argv) > 3 else 60   # art pixels per real world unit (the fish's 60)
WS = 2.0 / 3.0                       # the layout below is drawn in 'design' units, shrunk by WS in the game
PPU = RPPU * WS                      # pixels per design unit
def RX(x): return round(-25.0 + (x + 25.0) * WS, 4)       # design -> game coordinates
def RY(y): return round(3.15 + (y - 3.15) * WS, 4)         # (the left edge and the sea surface stay put)
rng = random.Random(SEED)
KF = RPPU / 60.0                     # pixel sizes below are fish pixels, tuned at 60 px per unit
def px(n): return max(1, int(round(n * KF)))

X0, X1, Y0, Y1 = -25.0, 50.0, -36.0, 10.5
SURFACE = 3.15
OCEAN_BOTTOM = -4.26                 # bottom edge of the ocean art (WaterSurface body)
BOUNDS_RIGHT, BOUNDS_BOTTOM = 47.6, -33.2
W, H = int((X1 - X0) * PPU), int((Y1 - Y0) * PPU)
xs = (X0 + (np.arange(W) + 0.5) / PPU).astype(np.float32)
ys = (Y0 + (np.arange(H) + 0.5) / PPU).astype(np.float32)
XX, YY = np.meshgrid(xs, ys)         # rows bottom-up


def hexc(h):
    h = h.lstrip('#'); return np.array([int(h[i:i + 2], 16) for i in (0, 2, 4)], np.float32)


_grids = {}
def noise_at(xx, yy, scale, amp, seed):
    """Smooth value noise in world units, evaluated at xx, yy."""
    key = (scale, seed)
    if key not in _grids:
        r = np.random.default_rng(seed)
        _grids[key] = r.uniform(-1, 1, (int((Y1 - Y0) / scale) + 4, int((X1 - X0) / scale) + 4)).astype(np.float32)
    g = _grids[key]
    fx = (xx - X0) / scale + 1; fy = (yy - Y0) / scale + 1
    ix = np.clip(fx.astype(np.int32), 0, g.shape[1] - 2); iy = np.clip(fy.astype(np.int32), 0, g.shape[0] - 2)
    tx = fx - ix; ty = fy - iy
    tx = tx * tx * (3 - 2 * tx); ty = ty * ty * (3 - 2 * ty)
    a, b, c, d = g[iy, ix], g[iy, ix + 1], g[iy + 1, ix], g[iy + 1, ix + 1]
    return amp * ((a * (1 - tx) + b * tx) * (1 - ty) + (c * (1 - tx) + d * tx) * ty)

def noise(scale, amp, seed): return noise_at(XX, YY, scale, amp, seed)

def noise1d(x, scale, amp, seed):
    r = np.random.default_rng(seed)
    g = r.uniform(-1, 1, int((X1 - X0) / scale) + 4).astype(np.float32)
    f = (x - X0) / scale + 1; i = f.astype(int); t = f - i; t = t * t * (3 - 2 * t)
    return amp * (g[i] * (1 - t) + g[i + 1] * t)

def window(x0, x1, y0, y1):
    """Pixel window (rows, cols) covering a world rectangle."""
    c0 = max(0, int((x0 - X0) * PPU)); c1 = min(W, int((x1 - X0) * PPU) + 1)
    r0 = max(0, int((y0 - Y0) * PPU)); r1 = min(H, int((y1 - Y0) * PPU) + 1)
    return slice(r0, r1), slice(c0, c1)

# ------------------------------------------------------------------ profile: top of the reef
log("profile")
x = xs
lagoon = -2.5 + noise1d(x, 2.0, 0.25, SEED + 1)
crest = -2.5 + 2.9 * np.exp(-((x + 5.5) / 2.6) ** 2) + noise1d(x, 0.9, 0.18, SEED + 2)
t = np.clip((x + 3.0) / 4.5, 0, 1)
terr = -1.6 - 7.5 * (np.floor(t * 3.0) / 3.0 * 0.55 + t * 0.45) + noise1d(x, 0.8, 0.2, SEED + 3)
plain = -18.0 + noise1d(x, 1.6, 0.3, SEED + 4)
ridge = -18.0 + 12.0 * np.exp(-((x - 19.0) / 3.6) ** 2) + noise1d(x, 1.0, 0.3, SEED + 5)
trench = -30.0 + noise1d(x, 1.4, 0.35, SEED + 6)
t2 = np.clip((x - 34.0) / 8.0, 0, 1)
outer = -30.0 + 26.0 * (np.floor(t2 * 4) / 4 * 0.6 + t2 * 0.4) + noise1d(x, 0.9, 0.25, SEED + 7)
g = np.select([x < -8.5, x < -3.0, x < 1.5, x < 14.0, x < 24.0, x < 34.0],
              [lagoon, np.maximum(lagoon, crest), np.maximum(crest, terr), plain, np.maximum(plain, ridge), trench],
              default=outer)
solid = YY < g[None, :]

left_cliff = -21.8 - np.clip((YY + 2) / 9, 0, 1) ** 1.6 * 1.7 + noise(1.0, 0.3, SEED + 8)
left_wall = np.where(YY < -3.4 + noise(1.5, 0.3, SEED + 9), left_cliff, -999.0)   # open entrance above
right_cliff = 46.6 + np.clip((YY + 10) / 18, 0, 1) ** 1.3 * 1.6 + noise(1.0, 0.3, SEED + 10)
solid |= (XX < left_wall) | (XX > right_cliff)
solid |= YY < -33.6 + noise(1.5, 0.3, SEED + 11)

# ledges on the two drop-off walls
for wx, ledges in ((1.5, (-11.0, -14.6)), (24.0, (-19.5, -23.8, -27.0))):
    for i, ly in enumerate(ledges):
        L = rng.uniform(0.9, 1.4)
        rs, cs = window(wx - 0.2, wx + L + 0.2, ly - 0.6, ly + 0.6)
        solid[rs, cs] |= (np.abs(YY[rs, cs] - ly) < 0.32 + noise_at(XX[rs, cs], YY[rs, cs], 0.6, 0.1, SEED + 20 + i)) & \
                         (XX[rs, cs] > wx - 0.1) & (XX[rs, cs] < wx + L)

def blob(cx, cy, rx, ry, seed, wob=0.2):
    rs, cs = window(cx - rx * 1.4, cx + rx * 1.4, cy - ry * 1.4, cy + ry * 1.4)
    xx, yy = XX[rs, cs], YY[rs, cs]
    d = np.hypot((xx - cx) / rx, (yy - cy) / ry)
    return rs, cs, d < 1 + noise_at(xx, yy, min(rx, ry) * 0.7, wob, seed)

def bommie(cx, base, height, cap_w, seed):
    """Coral head: short trunk under a wide rounded cap (real bommies overhang)."""
    trunk_w = cap_w * rng.uniform(0.38, 0.5)
    rs, cs = window(cx - cap_w, cx + cap_w, base - 0.6, base + height + 0.6)
    xx, yy = XX[rs, cs], YY[rs, cs]
    m = (np.abs(xx - cx) < trunk_w * 0.5 + noise_at(xx, yy, 0.5, 0.1, seed)) & (yy > base - 0.6) & (yy < base + height * 0.75)
    solid[rs, cs] |= m
    r2, c2, b = blob(cx, base + height * 0.72, cap_w * 0.5, height * 0.36, seed + 1)
    solid[r2, c2] |= b

for i, (cx, cy, rx, ry) in enumerate([(-19.2, -2.5, 1.6, 0.85), (-12.4, -2.5, 1.4, 0.75)]):  # lagoon patch reefs
    r_, c_, b = blob(cx, cy, rx, ry, SEED + 30 + i); solid[r_, c_] |= b
for i, (cx, h, w) in enumerate([(4.6, 2.3, 1.6), (9.6, 1.8, 1.4), (12.0, 2.4, 1.6)]):           # deep plain heads
    bommie(cx, -18.0, h, w, SEED + 40 + i * 3)
bommie(7.0, -18.0, 6.8, 2.0, SEED + 50)                                                          # pinnacle
bommie(27.6, -30.0, 8.0, 2.2, SEED + 53)                                                         # trench pillars
bommie(31.0, -30.0, 4.4, 1.9, SEED + 56)

water = ~solid
water[YY > SURFACE + 4.6] = True
water &= ~((XX < left_wall) | (XX > right_cliff))
del solid

# ------------------------------------------------------------------ caves (the maze)
log("caves")

def worm(a, b, r0, seed, mask):
    ax, ay = a; bx, by = b
    n = max(10, int(math.hypot(bx - ax, by - ay) * 3))
    sr = np.random.default_rng(seed)
    pxs = np.linspace(ax, bx, n); pys = np.linspace(ay, by, n)
    L = math.hypot(bx - ax, by - ay)
    nx, ny = -(by - ay) / (L + 1e-9), (bx - ax) / (L + 1e-9)
    bend = np.convolve(sr.uniform(-1, 1, n + 8), np.ones(9) / 9, 'valid')[:n] * min(2.2, L * 0.25)
    bend *= np.sin(np.linspace(0, math.pi, n))
    pxs += nx * bend; pys += ny * bend
    rad = r0 * (0.9 + 0.25 * np.sin(np.arange(n) * 0.7 + seed))
    rs, cs = window(pxs.min() - 1.6, pxs.max() + 1.6, pys.min() - 1.6, pys.max() + 1.6)
    xx, yy = XX[rs, cs], YY[rs, cs]
    m = np.zeros(xx.shape, bool)
    for i in range(n - 1):
        vx, vy = pxs[i + 1] - pxs[i], pys[i + 1] - pys[i]
        tt = np.clip(((xx - pxs[i]) * vx + (yy - pys[i]) * vy) / (vx * vx + vy * vy + 1e-9), 0, 1)
        m |= np.hypot(xx - (pxs[i] + tt * vx), yy - (pys[i] + tt * vy)) < rad[i]
    mask[rs, cs] |= m

def cave_system(nodes, max_link, extra_links, seed):
    nodes = [(nx_ + rng.uniform(-0.5, 0.5), ny_ + rng.uniform(-0.4, 0.4)) for nx_, ny_ in nodes]
    pairs = sorted(((a, b) for a in range(len(nodes)) for b in range(a + 1, len(nodes))),
                   key=lambda p: math.dist(nodes[p[0]], nodes[p[1]]))
    parent = list(range(len(nodes)))
    def find(a):
        while parent[a] != a: a = parent[a]
        return a
    edges = []
    for a, b in pairs:
        if math.dist(nodes[a], nodes[b]) > max_link: continue
        if find(a) != find(b): parent[find(a)] = find(b); edges.append((a, b))
    extra = [p for p in pairs if p not in edges and math.dist(nodes[p[0]], nodes[p[1]]) < max_link * 0.75]
    rng.shuffle(extra); edges += extra[:extra_links]
    for i, (a, b) in enumerate(edges):
        worm(nodes[a], nodes[b], rng.uniform(0.86, 0.96) * 1.3, seed + i, caves)
    for i, (nx_, ny_) in enumerate(nodes):
        r_, c_, b = blob(nx_, ny_, rng.uniform(1.15, 1.5) * 1.2, rng.uniform(0.85, 1.05) * 1.2, seed + 100 + i)
        caves[r_, c_] |= b
    return nodes

caves = np.zeros((H, W), bool)
A = cave_system([(-18.0, -6.6), (-13.0, -8.0), (-17.2, -12.2), (-11.6, -13.2), (-15.2, -16.4),
                 (-6.0, -7.4), (-2.4, -10.4), (-5.4, -14.0), (-0.9, -15.6)], 8.0, 2, SEED + 200)
D = cave_system([(-18.5, -21.5), (-12.0, -22.5), (-5.0, -21.0), (-15.5, -27.0), (-8.0, -28.0),
                 (-1.5, -25.0), (4.5, -23.5), (10.5, -25.5), (16.0, -27.5), (20.5, -24.5)], 7.5, 3, SEED + 300)
B = cave_system([(16.2, -11.5), (19.5, -9.6), (22.3, -12.6), (17.6, -15.2), (21.2, -16.2)], 5.5, 1, SEED + 400)
C = cave_system([(36.8, -27.2), (39.6, -22.4), (42.6, -16.6), (45.0, -10.6), (44.2, -21.0)], 7.0, 1, SEED + 500)
links = [
    ((-15.4, -1.6), A[1], 1.0),          # blue hole in the lagoon
    ((-8.6, -1.8), (-2.8, -2.4), 0.88),  # swim-through under the crest
    ((-2.8, -2.4), A[5], 0.88),
    (A[6], (-0.6, -5.6), 0.9),           # mouth on the fore-reef slope
    (A[6], (2.1, -12.6), 0.92),          # mouths in the first wall
    (A[8], (2.3, -16.6), 0.92),
    (A[4], D[0], 0.9), (A[8], D[2], 0.9),   # down into the deep tunnels
    (D[6], (5.6, -17.8), 0.92),          # a sinkhole in the deep plain
    (D[9], (24.3, -24.8), 0.92),         # out into the trench wall
    (B[0], (14.4, -16.9), 0.9),          # ridge caves: foot, top and trench side
    (B[1], (19.2, -6.5), 0.9),
    (B[2], (24.3, -14.0), 0.9),
    (B[4], D[9], 0.9),
    (C[0], (34.6, -28.6), 0.92),         # outer slope caves: trench, slope, shelf
    (C[2], (40.4, -11.6), 0.9),
    (C[3], (45.0, -4.4), 0.9),
]
for i, (a, b, r) in enumerate(links):
    worm(a, b, r * 1.3, SEED + 600 + i, caves)
caves &= (XX > left_cliff + 0.9) & (YY > -33.0) & (XX < right_cliff - 0.6)
water |= caves

log("tidy")
water = ndimage.gaussian_filter(water.astype(np.float32), px(11)) > 0.5   # round off corners and spikes
opened = ndimage.binary_opening(water, structure=np.ones((3, 3)), iterations=px(27)) | (YY > SURFACE - 0.2)
water = ndimage.binary_dilation(opened, structure=np.ones((3, 3))) & water
rock = ~water
lab, n = ndimage.label(rock)
sz = ndimage.sum(rock, lab, range(1, n + 1))
small = np.where(sz < 25 * (PPU / 8) ** 2)[0] + 1
rock[np.isin(lab, small)] = False
water = ndimage.gaussian_filter((~rock).astype(np.float32), px(5)) > 0.5
water |= YY > SURFACE + 2
lab, n = ndimage.label(~water)                      # drop small loose rocks the smoothing cut off
sz = ndimage.sum(~water, lab, range(1, n + 1))
water |= np.isin(lab, np.where(sz < 2.0 * PPU * PPU)[0] + 1)
lab, n = ndimage.label(water)
reach = set(np.unique(lab[-1, :])) - {0}
water &= np.isin(lab, list(reach))
rock = ~water
del lab

clear = (ndimage.distance_transform_edt(water) / RPPU).astype(np.float32)
sk = skeletonize(water & (YY < SURFACE - 0.5))
for _ in range(10):
    nb = ndimage.convolve(sk.astype(np.uint8), np.ones((3, 3), np.uint8), mode='constant') - sk
    sk &= ~(nb <= 1)
narrow_i = np.argmin(np.where(sk, clear, 99))
narrow = float(clear.flat[narrow_i] * 2)
narrow_at = (float(XX.flat[narrow_i]), float(YY.flat[narrow_i]))
del sk

# ------------------------------------------------------------------ rock: solid, softly banded
log("rock texture")
OUTLINE = hexc('0b1620')            # bold near-black outline, like seaweed.png / npcfish
# per depth tier: crevice, shadow, body, body2, light, highlight
TIERS = np.stack([
    np.stack([hexc(c) for c in ('183643', '28637a', '33718a', '3b7a93', '4f8ea6', '86c3d6')]),   # shallow
    np.stack([hexc(c) for c in ('132d39', '1f4d60', '275c71', '2c6479', '3a7890', '64a3b9')]),   # mid
    np.stack([hexc(c) for c in ('0d2029', '163949', '1d4658', '214d60', '2b5f75', '4c8499')]),   # deep
])

# Original solid rock texture (soft bands that follow the edge, lighter patches, specks), with the
# Stardew-style touches added further down: drippy sand lips, the lip's shadow on the rock, a dark
# teal outline and a soft shadow on the water behind.
OUTLINE = hexc('0e2236')
# Solid rock, no bricks: soft bands that follow the rock edge (light rim, body, darker core),
# a few big organic lighter patches, and the odd round speck. Depth picks the tier.
din = (ndimage.distance_transform_edt(rock) / RPPU).astype(np.float32)
tier = np.clip((-YY - 6.0 + noise(2.5, 2.5, SEED + 80)) / 10.0, 0, 2).astype(np.int8)
wob = noise(0.8, 0.12, SEED + 81) + noise(0.3, 0.05, SEED + 82)
role = np.full((H, W), 2, np.int8)
role[din < 0.30 + wob] = 3                                   # light band just inside the outline
role[din > 0.95 + wob * 2] = 1                               # darker core
role[(din > 2.2 + wob * 3) & (tier == 0)] = 0
patch = (noise(1.1, 1.0, SEED + 83) + noise(0.45, 0.35, SEED + 84)) > 0.62
role[patch & (role == 2)] = 3                                # soft lumps on the body
role[patch & (role == 1)] = 2
specks = np.zeros((H, W), bool)
sp_n = int((X1 - X0) * (Y1 - Y0) * 1.2)
for _ in range(sp_n):
    cx_ = int(rng.uniform(0, W)); cy_ = int(rng.uniform(0, H)); r = px(rng.choice([2, 3, 3, 4]))
    if not rock[cy_, cx_] or din[cy_, cx_] < 0.35: continue
    rs, cs = slice(max(0, cy_ - r), min(H, cy_ + r + 1)), slice(max(0, cx_ - r), min(W, cx_ + r + 1))
    oy, ox = np.ogrid[rs.start - cy_:rs.stop - cy_, cs.start - cx_:cs.stop - cx_]
    specks[rs, cs][(ox * ox + oy * oy) <= r * r] = True
col = TIERS[tier, role].astype(np.uint8)
lighter = TIERS[tier, np.minimum(role + 1, 4)].astype(np.uint8)
col[specks] = lighter[specks]
del lighter, patch, specks, wob

# 2.5D face shading on top of the flat texture: a band along every edge is lit or shaded by which way
# that edge faces (light from the upper left), with a crisp darker seam where the band meets the inside.
sm_ = ndimage.gaussian_filter(rock.astype(np.float32), px(8))
gy_, gx_ = np.gradient(sm_)
nrm = np.hypot(gx_, gy_) + 1e-6
facing = (-gx_ / nrm) * -0.6 + (-gy_ / nrm) * 0.8          # outward normal . light (rows go up)
facing = ndimage.gaussian_filter(facing, px(8))
bw = 0.13 + noise(0.8, 0.03, SEED + 90)
band = rock & (din < bw)
role2 = np.full((H, W), -1, np.int8)
role2[band & (facing > 0.55)] = 3                             # faces turned to the light: one step lighter
role2[band & (facing < -0.6)] = 1                           # faces turned away: one step darker
seam = np.zeros((H, W), bool)
ti_ = tier.astype(np.int8)
m_ = role2 >= 0
col[m_] = TIERS[ti_[m_], role2[m_]].astype(np.uint8)
del sm_, gy_, gx_, nrm, facing, band, role2, seam, m_

# floors: chase ground (grey-green stones with beige grout) on every flat up-facing surface
log("floors")
depth = np.clip((SURFACE - YY) / (SURFACE + 31.0), 0, 1)
surf_run = np.zeros((H, W), np.int32); run = np.zeros(W, np.int32)
for yy in range(H - 1, -1, -1):
    run = np.where(rock[yy], run + 1, 0); surf_run[yy] = run
top_px = rock & (surf_run == 1)
sm = ndimage.gaussian_filter(rock.astype(np.float32), px(10))
gy_, gx_ = np.gradient(sm)
flat = (-gy_ > 0.5 * np.hypot(gx_, gy_) + 1e-6)   # surface faces mostly up (rows run bottom-up)
del sm, gy_, gx_
flat_top = top_px & flat
flat_run = np.zeros((H, W), bool); f_ = np.zeros(W, bool); run = np.zeros(W, np.int32)
for yy in range(H - 1, -1, -1):
    f_ = np.where(rock[yy], np.where(run == 0, flat_top[yy], f_), False)
    run = np.where(rock[yy], run + 1, 0); flat_run[yy] = f_
# sand: about half a unit thick, wavy underside, thinning out where the slope gets steep
blockx = np.floor(XX / 0.1) * 0.1
drip = noise_at(blockx, YY * 0 + 0.0, 0.18, 1.0, SEED + 59)
sdepth = (px(24) + noise(0.7, px(5), SEED + 60) + np.where(drip > 0.25, px(10), 0) + np.where(drip > 0.6, px(8), 0)).astype(np.int32)
del blockx, drip
ground = rock & flat_run & (surf_run <= sdepth) & (YY < SURFACE + 0.5)
ground = ndimage.binary_opening(ground, np.ones((1, 3)), iterations=px(4))
SAND = np.stack([hexc(c) for c in ('fff0c4', 'f2cf8e', 'd9a866', 'a9784c', '93a493')])
sr_ = surf_run
srole = np.full((H, W), 1, np.int8)
srole[sr_ <= px(5)] = 0                                         # bright top
srole[sr_ >= sdepth - px(5)] = 2                                # shaded underside
dots = (noise(0.09, 1.0, SEED + 61) > 0.72) & (sr_ > px(8)) & (sr_ < sdepth - px(7))
srole[dots] = 2                                                 # little sand grains
peb = (noise(0.16, 1.0, SEED + 62) > 0.8) & (sr_ > px(9)) & (sr_ < sdepth - px(8))
srole[peb] = 4                                                  # grey-green pebbles, like the chase ground
scol = SAND[srole] * (1 - depth[..., None] * 0.3)
col[ground] = np.clip(scol[ground], 0, 255).astype(np.uint8)
del scol, srole, dots, peb

# shadow the sand lip casts on the cliff face just under it
below_sand = np.zeros((H, W), bool)
for k in range(1, px(7) + 1):
    below_sand[:-k] |= ground[k:]
below_sand &= rock & ~ground
col[below_sand] = (col[below_sand] * 0.85).astype(np.uint8)
# dark teal outline all round (2 art pixels), lighter where it's the top of a sand lip
edge = rock & ndimage.binary_dilation(water, np.ones((3, 3)), iterations=px(2))
col[edge] = OUTLINE.astype(np.uint8)
lip_edge = edge & ndimage.binary_dilation(ground, np.ones((3, 3)), iterations=px(2)) & \
           np.vstack([water[1:], np.ones((1, W), bool)])
col[lip_edge] = hexc('7a5a3a').astype(np.uint8)
# soft shadow on the water just behind and below the rock
sh = np.zeros((H, W), bool); sh[:H - px(8), px(5):] = rock[px(8):, :W - px(5)]
shadow = ndimage.gaussian_filter((sh & ~rock).astype(np.float32), px(4))
shadow = np.where(rock, 0, shadow * 0.2)
ext = rock
del below_sand

img = np.zeros((H, W, 4), np.uint8)
img[..., :3] = np.where(ext[..., None], col, hexc('04121c').astype(np.uint8))
img[..., 3] = np.where(ext, 255, np.clip(shadow * 255, 0, 255)).astype(np.uint8)
del shadow, sh
del col, surf_run, flat_run

# ------------------------------------------------------------------ decor (cute corals, seaweed, pebbles)
log("decor")
dec = np.zeros((H, W, 4), np.uint8)

def paint(cx, cy, mask, colors):
    """Put a local picture (mask, colors) with its bottom-centre at pixel (cx, cy)."""
    h, w = mask.shape
    r0, c0 = cy, cx - w // 2
    rr0, cc0 = max(0, r0), max(0, c0); rr1, cc1 = min(H, r0 + h), min(W, c0 + w)
    if rr0 >= rr1 or cc0 >= cc1: return
    m = mask[rr0 - r0:rr1 - r0, cc0 - c0:cc1 - c0] & water[rr0:rr1, cc0:cc1]
    tgt = dec[rr0:rr1, cc0:cc1]
    tgt[m, :3] = colors[rr0 - r0:rr1 - r0, cc0 - c0:cc1 - c0][m]; tgt[m, 3] = 255

def grid(w, h):
    oy, ox = np.mgrid[0:h, 0:w]; return ox - w // 2, oy

def brain(R):
    R = int(R); ox, oy = grid(2 * R + 1, int(R * 0.9) + 2)
    m = (ox / R) ** 2 + (oy / (R * 0.85)) ** 2 <= 1
    cell = px(10)
    cx_ = (ox % cell) - cell / 2; cy_ = (oy % cell) - cell / 2; rr = np.hypot(cx_, cy_)
    c = np.zeros(ox.shape + (3,), np.float32); c[:] = hexc('c160a3')
    c[rr < cell * 0.36] = hexc('d98ac4'); c[rr < cell * 0.18] = hexc('8e3a6e')
    c[(ox < -R * 0.2) & (oy > R * 0.35) & (rr >= cell * 0.36)] = hexc('d172b4')
    return m, c

def branchy(h, pal, spread=0.55):
    w = int(h * 1.3); ox, oy = grid(w, h + px(8))
    m = np.zeros(ox.shape, bool); c = np.zeros(ox.shape + (3,), np.float32)
    discs = []
    def grow(x, y, a, L, rad, depth_):
        steps = int(L)
        for i in range(steps):
            x += math.cos(a) * 2; y += math.sin(a) * 2
            discs.append((x, y, max(px(2), rad * (1 - 0.5 * i / max(1, steps))), i >= steps - 2))
            if i > 3 and depth_ < 3 and rng.random() < 0.09:
                grow(x, y, a + rng.choice([-spread, spread]), (steps - i) * 0.7, rad * 0.75, depth_ + 1)
            a += rng.uniform(-0.08, 0.08)
    for s_ in range(rng.randint(2, 3)):
        grow(0.0, 0.0, math.pi / 2 + (s_ - 1) * 0.45 + rng.uniform(-0.1, 0.1), h / 2.2, px(4.5), 0)
    for dx_, dy_, r, tip in discs:
        d2 = (ox - dx_) ** 2 + (oy - dy_) ** 2
        inside = d2 <= r * r
        lit = inside & (ox < dx_ - r * 0.2) & (oy > dy_ - r * 0.1)
        m |= inside
        c[inside] = pal[2] if tip else pal[1]
        c[lit] = pal[2]
    return m, c

def seaweed_strands(h, pal_pairs):
    w = px(70); ox, oy = grid(w, h + px(4))
    m = np.zeros(ox.shape, bool); c = np.zeros(ox.shape + (3,), np.float32)
    for k, (c1, c2) in enumerate(pal_pairs):
        base = (k - (len(pal_pairs) - 1) / 2) * px(13)
        hk = h * rng.uniform(0.6, 1.0); ph = rng.uniform(0, 6.3); amp = px(7)
        sway = base + amp * np.sin(oy / px(26) + ph) * (oy / max(1, hk))
        sway = np.round(sway / px(3)) * px(3)                          # stair-stepped, like seaweed.png
        half = px(5) * (1 - 0.55 * oy / max(1, hk))
        inside = (np.abs(ox - sway) <= half) & (oy <= hk)
        m |= inside
        band = ((oy // px(12)) % 2 == 0)
        c[inside & band] = c1; c[inside & ~band] = c2
        c[inside & (ox < sway - half * 0.2)] = c1 * 1.12
    return m, np.clip(c, 0, 255)

def pebbles():
    w = px(60); ox, oy = grid(w, px(26))
    m = np.zeros(ox.shape, bool); c = np.zeros(ox.shape + (3,), np.float32)
    for k in range(rng.randint(2, 4)):
        cx_ = rng.uniform(-w * 0.35, w * 0.35); rx = rng.uniform(px(7), px(12)); ry = rx * rng.uniform(0.6, 0.8)
        inside = ((ox - cx_) / rx) ** 2 + ((oy - ry * 0.8) / ry) ** 2 <= 1
        m |= inside; c[inside] = hexc('906171')
        c[inside & (ox < cx_ - rx * 0.1) & (oy > ry * 0.9)] = hexc('b48da0')
    return m, c

def tubes():
    w = px(40); ox, oy = grid(w, px(56))
    m = np.zeros(ox.shape, bool); c = np.zeros(ox.shape + (3,), np.float32)
    for k, (dx_, hh_) in enumerate([(-px(8), px(48)), (px(9), px(36))]):
        inside = (np.abs(ox - dx_) <= px(7)) & (oy <= hh_)
        m |= inside; c[inside] = hexc('e07a3c')
        c[inside & (ox < dx_ - px(3))] = hexc('f4a15c')
        c[inside & (oy > hh_ - px(5)) & (np.abs(ox - dx_) <= px(4))] = hexc('7a3418')
    return m, c

PURPLE = (None, hexc('8f5bc9'), hexc('b88ae6'))
RED = (None, hexc('d75765'), hexc('f08a92'))
TEALW = [(hexc('2fb6c0'), hexc('4cc9d0')), (hexc('3b4d94'), hexc('5a6fc0')), (hexc('6dbb3c'), hexc('9bd85a'))]
GREENW = [(hexc('5aa83a'), hexc('86cc4a')), (hexc('6dbb3c'), hexc('9bd85a')), (hexc('4a9a32'), hexc('76c044'))]

up = np.vstack([water[px(40):], np.zeros((px(40), W), bool)])
cand = np.vstack([np.zeros((1, W), bool), rock[:-1]]) & water & up & (YY < SURFACE - 0.6) & (clear > 0.0)
ys_c, xs_c = np.nonzero(cand)
order = list(range(len(ys_c))); rng.shuffle(order)
cell = px(330); taken = set(); placed = 0
target = 15
for i in order:
    if placed >= target: break
    r_, c_ = int(ys_c[i]), int(xs_c[i])
    key = (c_ // cell, r_ // px(50))
    if key in taken: continue
    if clear[min(H - 1, r_ + px(45)), c_] < 0.6: continue
    taken.add(key)
    wy, wx = float(YY[r_, c_]), float(XX[r_, c_])
    roll = rng.random()
    lagoon_zone = wx < -8.8 and wy > -4
    if lagoon_zone:
        art = seaweed_strands(px(rng.randint(60, 110)), GREENW) if roll < 0.55 else pebbles() if roll < 0.75 else brain(px(rng.randint(22, 32)))
    elif wy > -8:
        art = brain(px(rng.randint(22, 34))) if roll < 0.3 else branchy(px(rng.randint(60, 95)), PURPLE) if roll < 0.55 else \
              branchy(px(rng.randint(50, 80)), RED) if roll < 0.75 else seaweed_strands(px(rng.randint(70, 120)), TEALW)
    elif wy > -19:
        art = branchy(px(rng.randint(60, 100)), PURPLE) if roll < 0.3 else branchy(px(rng.randint(55, 85)), RED) if roll < 0.5 else \
              seaweed_strands(px(rng.randint(80, 140)), TEALW) if roll < 0.7 else tubes() if roll < 0.85 else pebbles()
    else:
        art = branchy(px(rng.randint(60, 100)), PURPLE) if roll < 0.35 else tubes() if roll < 0.55 else \
              pebbles() if roll < 0.75 else seaweed_strands(px(rng.randint(80, 130)), TEALW)
    m, c = art
    shade = 1 - 0.4 * float(np.clip((SURFACE - wy) / (SURFACE + 31), 0, 1))
    paint(c_, r_ - px(3), m, (c * shade).astype(np.uint8))
    placed += 1
solid_dec = dec[..., 3] > 0
ring = ndimage.binary_dilation(solid_dec, np.ones((3, 3)), iterations=px(2)) & ~solid_dec & water
dec[ring, :3] = OUTLINE; dec[ring, 3] = 255
del solid_dec, ring

# ------------------------------------------------------------------ backdrop: banded deep water, far reef
log("backdrop")
back_top = -0.83
bh = int((back_top - Y0) * PPU)
BANDS = np.stack([hexc(c) for c in ('067ea8', '0670a0', '056192', '055380', '04466e', '043a5e', '032f4e', '032641', '021d33')])
by = YY[:bh]; bx = XX[:bh]
tt = np.clip((OCEAN_BOTTOM - by + noise_at(bx, by, 3.0, 0.35, SEED + 70)) / (OCEAN_BOTTOM + 33), 0, 0.999)
bc = BANDS[(tt * len(BANDS)).astype(int)]
far = noise_at(bx, by, 3.2, 1.0, SEED + 71) + noise_at(bx, by, 1.0, 0.2, SEED + 72) - (by + 10) * 0.07
fm = far > 0.55
rim = fm & ~np.vstack([fm[1:], np.zeros((1, W), bool)])
rim = ndimage.binary_dilation(rim, np.ones((3, 1)), iterations=px(2)) & fm
bc = np.where(fm[..., None], bc * 0.82, bc); bc = np.where(rim[..., None], bc * 1.12, bc)
back = np.zeros((bh, W, 4), np.uint8); back[..., :3] = np.clip(bc, 0, 255); back[..., 3] = 255
del bc, far, fm, rim

# ------------------------------------------------------------------ colliders
log("colliders")
paths = []
for cnt in skm.find_contours(np.pad(rock.astype(np.float32), 1), 0.5):
    cnt = cnt - 1
    poly = skm.approximate_polygon(cnt, tolerance=1.5 * KF)
    if len(poly) < 4: continue
    paths.append([[RX(X0 + (c + 0.5) / PPU), RY(Y0 + (r + 0.5) / PPU)] for r, c in poly[:-1]])

# ------------------------------------------------------------------ save as tiles
log("save")
TS = 2048
def save_tiles(arr, name, y_origin):
    tiles = []
    h_, w_ = arr.shape[:2]
    for j in range(0, h_, TS):
        for i in range(0, w_, TS):
            part = arr[j:j + TS, i:i + TS]
            if part[..., 3].max() == 0: continue
            fn = f"ReefMaze_{name}_{i // TS}_{j // TS}.png"
            Image.fromarray(part[::-1], "RGBA").save(f"{OUT}/{fn}")
            tiles.append({"file": fn, "x": RX(X0 + i / PPU), "y": RY(y_origin + j / PPU)})
    return tiles

meta = {"ppu": RPPU, "originX": RX(X0), "originY": RY(Y0), "backTop": RY(back_top),
        "worldRight": RX(X1), "worldTop": RY(Y1),
        "boundsRight": RX(BOUNDS_RIGHT), "boundsBottom": RY(BOUNDS_BOTTOM), "tintBottom": RY(Y0), "waterRight": RX(X1) + 8,
        "barriers": [{"x0": -23.7, "y0": -3.0, "x1": -22.95, "y1": 9.0}],
        "rockTiles": save_tiles(img, "Rock", Y0), "decorTiles": save_tiles(dec, "Decor", Y0),
        "backTiles": save_tiles(back, "Back", Y0),
        "paths": [{"points": [{"x": p[0], "y": p[1]} for p in path]} for path in paths]}
json.dump(meta, open(f"{OUT}/ReefMaze_Colliders.json", "w"))

# preview at 8 px per unit
sc = max(1, RPPU // 8)
prev = np.zeros((H // sc, W // sc, 3), np.float32); prev[:] = (150, 205, 235)
bsm = back[::sc, ::sc, :3]; hb = min(bsm.shape[0], prev.shape[0]); prev[:hb] = bsm[:hb, :prev.shape[1]]
for layer in (img, dec):
    l = layer[::sc, ::sc][:prev.shape[0], :prev.shape[1]]
    a = l[..., 3:4] / 255.0; prev = prev * (1 - a) + l[..., :3] * a
uw = YY[::sc, ::sc][:prev.shape[0], :prev.shape[1]] < SURFACE
prev[uw] = prev[uw] * 0.7 + np.array([3, 83, 197]) * 0.3
Image.fromarray(prev.astype(np.uint8)[::-1]).save(f"{OUT}/preview_small.png")
log(f"done: {W}x{H} px, {len(paths)} rock outlines, {sum(map(len, paths))} points, "
    f"narrowest passage {narrow:.2f} units at ({RX(narrow_at[0]):.1f}, {RY(narrow_at[1]):.1f}), {placed} decor")
