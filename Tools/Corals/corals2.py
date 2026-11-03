"""Pixel-art shelter corals modelled on real reef species, in the game's sprite style
(chunky pixels, 5-tone shading lit from the top-left, outline in a dark shade of the object's colour).

Each piece is built as a shape, given a rounded height from its own thickness, lit like a 3D
surface, then quantised to a short colour ramp, with the species' surface texture on top
(brain-coral valleys, polyps, corallites, ridges...).

64x64 art pixels, saved at 6x (384x384) and 1x.  usage: python3 corals2.py outdir
"""
import math, random, sys
import numpy as np
from PIL import Image
from scipy import ndimage

OUT = sys.argv[1] if len(sys.argv) > 1 else "."
N = 64
yy, xx = np.mgrid[0:N, 0:N].astype(np.float32)          # y down
N4 = ndimage.generate_binary_structure(2, 1)
def hexc(h): return np.array([int(h[i:i + 2], 16) for i in (0, 2, 4)], np.float32)
def ramp(*hs): return np.stack([hexc(h) for h in hs])
def outline(m): return ndimage.binary_dilation(m, N4) & ~m

LIGHT = np.array([-0.55, -0.62, 0.56]); LIGHT /= np.linalg.norm(LIGHT)

class Canvas:
    def __init__(self):
        self.rgb = np.zeros((N, N, 3), np.float32); self.a = np.zeros((N, N), bool)

    def put(self, mask, pal, out, height=None, bump=1.6, dark=None, light=None, flat=False, keep_outline_inside=True):
        """Light a shape and paint it over what's there, with its own outline."""
        mask = mask.astype(bool)
        if not mask.any(): return
        if height is None:
            height = ndimage.gaussian_filter(ndimage.distance_transform_edt(mask) ** 0.65, 0.8)
        gy, gx = np.gradient(height.astype(np.float32))
        n = np.stack([-gx * bump, -gy * bump, np.ones_like(gx)], -1)
        n /= np.linalg.norm(n, axis=-1, keepdims=True)
        s = np.clip(n @ LIGHT, 0, 1) if not flat else np.full(mask.shape, 0.6)
        lvl = np.clip((s * 0.95 + 0.12) * (len(pal) - 1), 0, len(pal) - 1).round().astype(int)
        if dark is not None: lvl = np.where(dark & mask, np.maximum(lvl - 2, 0), lvl)
        if light is not None: lvl = np.where(light & mask, np.minimum(lvl + 1, len(pal) - 1), lvl)
        self.rgb[mask] = pal[lvl][mask]
        o = outline(mask)
        self.rgb[o] = hexc(out); self.a |= mask | o

    def save(self, name):
        img = np.zeros((N, N, 4), np.uint8)
        img[..., :3] = np.clip(self.rgb, 0, 255); img[..., 3] = np.where(self.a, 255, 0)
        Image.fromarray(img, "RGBA").save(f"{OUT}/{name}_1x.png")
        Image.fromarray(img, "RGBA").resize((N * 6, N * 6), Image.NEAREST).save(f"{OUT}/{name}.png")
        return img

def ell(cx, cy, rx, ry): return ((xx - cx) / rx) ** 2 + ((yy - cy) / ry) ** 2 <= 1

def capsule(x0, y0, x1, y1, r0, r1):
    vx, vy = x1 - x0, y1 - y0
    t = np.clip(((xx - x0) * vx + (yy - y0) * vy) / (vx * vx + vy * vy + 1e-9), 0, 1)
    d = np.hypot(xx - (x0 + t * vx), yy - (y0 + t * vy))
    return d <= r0 + (r1 - r0) * t

def noise(seed, scale):
    r = np.random.default_rng(seed)
    g = r.uniform(-1, 1, (N // scale + 3, N // scale + 3)).astype(np.float32)
    return ndimage.zoom(g, scale, order=3)[:N, :N]

ROCK = ramp('2f2b28', '4c4640', '6a6258', '8a8172', 'aba08c')
def rock_base(c, rng, cx=32, w=26, top=55):
    """Lumpy reef rock the coral grows on."""
    m = np.zeros((N, N), bool)
    for i in range(6):
        x = cx + rng.uniform(-w * 0.75, w * 0.75); rr = rng.uniform(4, 7)
        m |= ell(x, top + 4 + rng.uniform(-1, 1), rr * 1.3, rr)
    m &= yy <= 61
    pits = (noise(rng.randint(0, 999), 2) > 0.45) & m
    c.put(m, ROCK, '1d1a18', dark=pits)
    return m

# ---------------------------------------------------------------- 1. brain coral (Diploria): maze-like valleys
def gray_scott(seed, steps=5000, F=0.037, k=0.06):
    r = np.random.default_rng(seed)
    U = np.ones((N, N), np.float32); V = np.zeros((N, N), np.float32)
    m = r.random((N, N)) < 0.08; V[m] = 0.5; U[m] = 0.5
    lap = lambda Z: np.roll(Z, 1, 0) + np.roll(Z, -1, 0) + np.roll(Z, 1, 1) + np.roll(Z, -1, 1) - 4 * Z
    for _ in range(steps):
        uvv = U * V * V
        U += 0.16 * lap(U) - uvv + F * (1 - U)
        V += 0.08 * lap(V) + uvv - (F + k) * V
    return V

def brain(rng):
    c = Canvas(); rock_base(c, rng, w=24)
    dome = ell(32, 54, 26, 26) & (yy <= 55)
    dome |= ell(48, 55, 10, 12) & (yy <= 55)
    V = gray_scott(3)
    valleys = V > np.percentile(V, 55)
    from skimage.morphology import skeletonize
    groove = skeletonize(valleys)                       # thin dark valley lines between the ridges
    ridge_hi = skeletonize(~valleys) & ~groove           # a light line along each ridge top
    h = ndimage.gaussian_filter(ndimage.distance_transform_edt(dome) ** 0.7, 1.0)
    cave = ell(27, 56, 8, 9)
    body = dome & ~cave
    c.put(body, ramp('4b4520', '6f6630', '978c45', 'bcb062', 'ddd38f'), '27230f', height=h, bump=1.3,
          dark=groove, light=ridge_hi)
    inside = cave & (yy <= 55)
    c.rgb[inside] = hexc('1a170b'); c.rgb[inside & ell(27, 56, 5, 5)] = hexc('2e2a14'); c.a |= inside
    return c.save("coral_brain")

# ---------------------------------------------------------------- 2. staghorn coral (Acropora cervicornis)
def branches(rng, starts, r0, fork_p, max_depth, length, spread, min_r=1.1, tip_grow=0.4):
    segs, tips = [], []
    def grow(x, y, a, L, r, d):
        n = max(2, int(L / 3))
        for i in range(n):
            nx_, ny_ = x + math.cos(a) * L / n, y - math.sin(a) * L / n
            r2 = max(min_r, r * 0.96)
            segs.append((x, y, nx_, ny_, r, r2)); x, y, r = nx_, ny_, r2
            a += rng.uniform(-0.12, 0.12)
            if d < max_depth and i == n // 2 and rng.random() < fork_p:
                grow(x, y, a + rng.choice([-1, 1]) * spread * rng.uniform(0.7, 1.2), L * 0.6, r * 0.8, d + 1)
        if d < max_depth and rng.random() < 0.8:
            grow(x, y, a + spread * 0.5, L * 0.7, r * 0.82, d + 1)
            grow(x, y, a - spread * 0.5, L * 0.7, r * 0.82, d + 1)
        else:
            tips.append((x, y, r + tip_grow))
    for x, y, a in starts: grow(x, y, a, length, r0, 0)
    m = np.zeros((N, N), bool)
    for s in segs: m |= capsule(*s)
    t = np.zeros((N, N), bool)
    for x, y, r in tips: t |= ell(x, y, r, r)
    return m, t

def staghorn(rng):
    c = Canvas(); rock_base(c, rng, w=22)
    m, t = branches(rng, [(26, 56, 1.95), (32, 56, 1.55), (38, 56, 1.2), (30, 56, 2.5), (35, 56, 0.7)],
                    2.3, 0.45, 3, 16, 0.6, tip_grow=0.0)
    m &= yy < 57
    cor = (noise(rng.randint(0, 999), 1) > 0.55)
    tipz = ndimage.binary_dilation(t, iterations=1) & m
    c.put(m, ramp('4e3320', '7b5434', 'a6794b', 'c99c69', 'e6c495'), '2a190e', dark=cor & ~tipz, light=tipz)
    c.rgb[ndimage.binary_erosion(t, iterations=1) & m & (yy < 50)] = hexc('f1e6cf')    # pale growing tips, as on real staghorn
    return c.save("coral_staghorn")

# ---------------------------------------------------------------- 3. elkhorn coral (Acropora palmata): flat antler lobes
def elkhorn(rng):
    c = Canvas(); rock_base(c, rng, w=20)
    m = capsule(32, 58, 31, 44, 5, 4)
    lobes = [(31, 44, 13, 24, 3.6, 4.6), (31, 44, 22, 14, 3.4, 4.2), (31, 44, 40, 15, 3.4, 4.4), (31, 44, 52, 26, 3.6, 4.6),
             (13, 24, 6, 15, 3.4, 3.4), (13, 24, 15, 9, 3.0, 3.2), (52, 26, 58, 17, 3.2, 3.3), (40, 15, 46, 6, 3.0, 3.2),
             (22, 14, 27, 5, 2.8, 3.0), (40, 15, 35, 6, 2.8, 2.9)]
    for s in lobes: m |= capsule(*s)
    m &= yy < 58
    fuzz = (noise(rng.randint(0, 999), 1) > 0.5) & ~ndimage.binary_erosion(m, iterations=2)
    pores = noise(rng.randint(0, 999), 1) > 0.62
    c.put(m, ramp('5c3a16', '8a5a22', 'b47d33', 'd6a052', 'eec57e'), '2f1d0a', bump=1.0, dark=pores, light=fuzz)
    return c.save("coral_elkhorn")

# ---------------------------------------------------------------- 4. table coral (Acropora hyacinthus): plates on a stalk
def table(rng):
    c = Canvas(); rock_base(c, rng, w=16)
    stalk = capsule(32, 58, 31, 30, 3.8, 2.6) & (yy < 58)
    c.put(stalk, ramp('283c38', '3e5a54', '587b72', '76998e', '9bbcae'), '15211f')
    for cy, rx, ry, cx in ((40, 18, 3.2, 33), (29, 27, 4.2, 31)):
        top = ell(cx, cy - 1, rx, ry)
        under = ell(cx, cy + 1.2, rx - 1, ry * 0.8) & ~top
        h = (yy * -0.0 + ndimage.distance_transform_edt(top) ** 0.4)
        rim = top & ~ndimage.binary_erosion(top, iterations=1)
        dots = top & ((xx.astype(int) + yy.astype(int) * 2) % 4 == 0) & (noise(rng.randint(0, 999), 1) > 0.1)
        c.put(under, ramp('1c2b28', '2b403b', '3d5852', '55736b', '6e8e84'), '101a18', flat=True)
        c.put(top, ramp('2f4a45', '4a6e66', '6a9088', '90b3a8', 'bcd6c8'), '15211f', height=h, bump=0.8, light=rim | dots)
    return c.save("coral_table")

# ---------------------------------------------------------------- 5. sea fan (Gorgonia ventalina): a net on a stem
def sea_fan(rng):
    c = Canvas(); rock_base(c, rng, w=12)
    fan = ell(32, 28, 25, 24) & (yy < 50)
    fan &= ~(ell(32, 60, 10, 14))
    pts = np.array([(rng.uniform(4, 60), rng.uniform(2, 52)) for _ in range(130)])
    from scipy.spatial import cKDTree
    d, _ = cKDTree(pts).query(np.stack([xx.ravel(), yy.ravel()], 1), k=2)
    net = ((d[:, 1] - d[:, 0]) < 0.85).reshape(N, N) & fan
    rays = np.zeros((N, N), bool)
    for a in np.linspace(0.35, math.pi - 0.35, 9):
        rays |= capsule(32, 50, 32 + math.cos(a) * 25, 50 - math.sin(a) * 26, 0.9, 0.55)
    rays &= fan | capsule(32, 58, 32, 46, 1.5, 1.2)
    stem = capsule(32, 58, 32, 46, 1.8, 1.4)
    web = (net | rays) & ~stem
    c.put(web, ramp('3a1a4c', '5c2f74', '834b9c', 'a76fc0', 'cc9de0'), '24102f', flat=False, bump=0.6,
          light=net & ((xx + yy) < 40))
    c.put(stem, ramp('3a1a4c', '5c2f74', '834b9c', 'a76fc0', 'cc9de0'), '24102f')
    return c.save("coral_seafan")

# ---------------------------------------------------------------- 6. pillar coral (Dendrogyra cylindrus): fuzzy columns
def pillar(rng):
    c = Canvas(); rock_base(c, rng, w=22)
    cols = [(20, 4.0, 22), (31, 5.0, 8), (43, 4.5, 16), (25, 3.4, 34), (50, 3.2, 32), (37, 3.6, 28)]
    for cx, r, top in sorted(cols, key=lambda t: t[2]):
        m = (capsule(cx, 58, cx + rng.uniform(-1, 1), top + r, r, r * 0.92) | ell(cx, top + r, r, r)) & (yy < 58)
        polyps = (noise(rng.randint(0, 999), 1) > 0.25) & (((xx.astype(int) + (yy.astype(int) // 2)) % 2) == 0)
        fuzz = outline(m) & (noise(rng.randint(0, 999), 1) > 0.2) & (yy < 56)
        c.put(m, ramp('5a4824', '83703a', 'ab9553', 'ccb876', 'e9daa6'), '2e2511', light=polyps)
        c.rgb[fuzz] = hexc('ccb876'); c.a |= fuzz      # tentacles out, like the real thing in daytime
        ring = outline(m | fuzz) & ~c.a
        c.rgb[ring] = hexc('2e2511'); c.a |= ring
    return c.save("coral_pillar")

# ---------------------------------------------------------------- 7. giant barrel sponge (Xestospongia muta)
def barrel(rng):
    c = Canvas(); rock_base(c, rng, w=20)
    half = 11 + (58 - yy) * 0.33 + np.sin((58 - yy) * 0.25) * 0.8
    body = (np.abs(xx - 32) <= half) & (yy >= 14) & (yy < 58)
    body |= ell(32, 14, 11 + 44 * 0.33, 4.5)
    ridges = ((np.abs(xx - 32) / np.maximum(half, 1) * 6 + (yy * 0.12)) % 1.0 < 0.22) & (yy > 17)
    c.put(body, ramp('4a1f18', '74352a', '9c4e3b', 'c06e52', 'dc977a'), '25100c', dark=ridges, bump=1.2)
    mouth = ell(32, 14, 11 + 44 * 0.33 - 3, 2.6)
    c.rgb[mouth] = hexc('2a110c'); c.rgb[mouth & (yy > 14)] = hexc('4a1f18')
    lip = outline(mouth) & body & (yy <= 14)
    c.rgb[lip] = hexc('dc977a')
    return c.save("coral_barrelsponge")

# ---------------------------------------------------------------- 8. boulder star coral (Orbicella): lumpy mounds of polyps
def boulder(rng):
    c = Canvas(); rock_base(c, rng, w=24)
    m = np.zeros((N, N), bool)
    for cx, cy, r in ((20, 46, 12), (36, 40, 15), (50, 47, 10), (30, 30, 9), (44, 30, 7)):
        m |= ell(cx, cy, r * 1.1, r)
    m &= yy < 58
    hx = (xx + (yy // 3 % 2) * 1.5) % 3
    polyp_c = (hx < 1) & (yy % 3 == 0)
    polyp_r = ndimage.binary_dilation(polyp_c, N4) & ~polyp_c
    c.put(m, ramp('39361f', '5a5532', '7c7647', 'a09a62', 'c6c08a'), '1d1b0f', dark=polyp_c, light=polyp_r & (noise(5, 3) > -0.3))
    return c.save("coral_boulder")

# ---------------------------------------------------------------- 9. sea anemone (Heteractis): tentacles to hide in
def anemone(rng):
    c = Canvas(); rock_base(c, rng, w=20)
    col = (capsule(32, 57, 32, 45, 7, 9.5) | ell(32, 44, 10, 4)) & (yy < 58)
    c.put(col, ramp('6a2a3a', '91405a', 'b65f7a', 'd2849c', 'eab0c2'), '361420')
    disc = ell(32, 40, 15, 5)
    c.put(disc, ramp('5a5230', '7c7344', '9d955f', 'c0b882', 'ddd6a8'), '2c2816', bump=0.8)
    for i in range(64):
        a = rng.uniform(0.1, math.pi - 0.1); L = rng.uniform(10, 18)
        x0 = 32 + math.cos(a) * rng.uniform(0, 13); y0 = 40 - rng.uniform(0, 3)
        bend = rng.uniform(-0.25, 0.25)
        x1, y1 = x0 + math.cos(a + bend) * L, y0 - math.sin(a + bend) * L
        t = capsule(x0, y0, x1, y1, 1.6, 1.3)
        c.put(t & (yy < 44), ramp('5e5434', '81774a', 'a39b66', 'c7c08c', 'e6dfb5'), '2c2816', bump=0.9)
        tip = ell(x1, y1, 1.3, 1.3)
        c.rgb[tip & c.a] = hexc('e58fb3')                 # pink-tipped tentacles
    return c.save("coral_anemone")

makers = [brain, staghorn, elkhorn, table, sea_fan, pillar, barrel, boulder, anemone]
imgs = [f(random.Random(11 + i)) for i, f in enumerate(makers)]
cols = 3; pad = 6
sheet = np.zeros(((N + pad) * 3 + pad, (N + pad) * cols + pad, 3), np.float32); sheet[:] = (6, 112, 168)
for i, im in enumerate(imgs):
    r, q = divmod(i, cols); y0, x0 = pad + r * (N + pad), pad + q * (N + pad)
    a = im[..., 3:4] / 255.0
    sheet[y0:y0 + N, x0:x0 + N] = sheet[y0:y0 + N, x0:x0 + N] * (1 - a) + im[..., :3] * a
Image.fromarray(sheet.astype(np.uint8)).resize((sheet.shape[1] * 4, sheet.shape[0] * 4), Image.NEAREST).save(f"{OUT}/sheet.png")
print("ok")
