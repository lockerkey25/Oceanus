"""Extend the Reef map to the right and take the right-hand cliff away.

Works on the map as it is now (the tiles in Assets/ReefMaze, including edits made after gen.py):
  - everything left of the cut (just before the old cliff) is kept pixel for pixel,
  - right of it the cliff is removed and the sea bed carries on as one natural slope, gently
    downhill, with a low rise, a few boulders and two coral heads, out to the new right edge,
  - the new rock, sand, outline and shadow are painted by the very same code as the rest of the map
    (taken from gen.py, same seeds, same noise), so the join does not show,
  - new corals stand on the new floor and are added to Resources/ReefCorals.json,
  - colliders are traced again for the whole map; an invisible wall closes the open right end.

usage: python3 extend_right.py <Assets dir> <gen.py> <out dir> [new right edge, default 55]
"""
import json, math, random, sys, time
import numpy as np
from PIL import Image
from scipy import ndimage
import skimage.measure as skm

ASSETS, GEN, OUT = sys.argv[1], sys.argv[2], sys.argv[3]
NEW_RIGHT = float(sys.argv[4]) if len(sys.argv) > 4 else 55.0
MAZE = ASSETS + "/ReefMaze/"
T0 = time.time()
def log(m): print(f"[{time.time() - T0:5.1f}s] {m}", flush=True)

# ---- the generator's own frame of reference (design units are 1.5 game units)
SEED, RPPU, WS = 5, 60, 2.0 / 3.0
PPU = RPPU * WS
KF = RPPU / 60.0
def px(n): return max(1, int(round(n * KF)))
X0, X1, Y0, Y1 = -25.0, 50.0, -36.0, 10.5          # the ORIGINAL design extent: noise grids are built for it
SURFACE, OCEAN_BOTTOM = 3.15, -4.26
def to_design_x(x): return -25.0 + (x + 25.0) / WS
def to_design_y(y): return 3.15 + (y - 3.15) / WS
rng = random.Random(SEED + 1000)

def hexc(h):
    h = h.lstrip('#'); return np.array([int(h[i:i + 2], 16) for i in (0, 2, 4)], np.float32)

EXTRA = int((to_design_x(NEW_RIGHT) - X1)) + 8     # design units of new ground to the right
_grids = {}
def noise_at(xx, yy, scale, amp, seed):
    """Same noise as gen.py inside the old map; extra columns are appended for the new ground."""
    key = (scale, seed)
    if key not in _grids:
        r = np.random.default_rng(seed)
        g = r.uniform(-1, 1, (int((Y1 - Y0) / scale) + 4, int((X1 - X0) / scale) + 4)).astype(np.float32)
        more = np.random.default_rng(seed + 7919).uniform(-1, 1, (g.shape[0], int(EXTRA / scale) + 4)).astype(np.float32)
        _grids[key] = np.hstack([g, more])
    g = _grids[key]
    fx = (xx - X0) / scale + 1; fy = (yy - Y0) / scale + 1
    ix = np.clip(fx.astype(np.int32), 0, g.shape[1] - 2); iy = np.clip(fy.astype(np.int32), 0, g.shape[0] - 2)
    tx = fx - ix; ty = fy - iy
    tx = tx * tx * (3 - 2 * tx); ty = ty * ty * (3 - 2 * ty)
    a, b, c, d = g[iy, ix], g[iy, ix + 1], g[iy + 1, ix], g[iy + 1, ix + 1]
    return amp * ((a * (1 - tx) + b * tx) * (1 - ty) + (c * (1 - tx) + d * tx) * ty)
def noise(scale, amp, seed): return noise_at(XX, YY, scale, amp, seed)

# ---- the map as it is now
data = json.load(open(MAZE + "ReefMaze_Colliders.json"))
ORIGIN_Y = data["originY"]
def load(name): return np.array(Image.open(MAZE + name).convert("RGBA"))[::-1]     # rows bottom-up
tiles = {k: {t["file"]: t for t in data[k]} for k in ("rockTiles", "decorTiles", "backTiles")}
T1X = tiles["rockTiles"]["ReefMaze_Rock_1_0.png"]["x"]            # 9.1333
T0X = tiles["rockTiles"]["ReefMaze_Rock_0_0.png"]["x"]            # -25
MARGIN = 240                                                      # pixels of tile 0 kept for context
WX0 = T1X - MARGIN / RPPU                                         # window: from here to the new right edge
W = int(round((NEW_RIGHT - WX0) * RPPU))
def window_of(kind):
    a0 = load(f"ReefMaze_{kind}_0_0.png"); a1 = load(f"ReefMaze_{kind}_1_0.png")
    out = np.zeros((a0.shape[0], W, 4), np.uint8)
    out[:, :MARGIN] = a0[:, -MARGIN:]; out[:, MARGIN:MARGIN + a1.shape[1]] = a1
    return out, MARGIN + a1.shape[1]
old_rock, OLD_W = window_of("Rock")
old_dec, _ = window_of("Decor")
old_back, _ = window_of("Back")
H = old_rock.shape[0]
xs_real = WX0 + (np.arange(W) + 0.5) / RPPU
ys_real = ORIGIN_Y + (np.arange(H) + 0.5) / RPPU
XX, YY = np.meshgrid(to_design_x(xs_real).astype(np.float32), to_design_y(ys_real).astype(np.float32))
XR, YR = np.meshgrid(xs_real.astype(np.float32), ys_real.astype(np.float32))
old_mask = old_rock[..., 3] == 255

# ---- where to cut: the first plain column of sea bed (one piece of rock, nothing floating above) after x = 20.6
def runs(col): return int(np.count_nonzero(np.diff(np.r_[0, col.astype(np.int8), 0]) == 1))
c = int((20.6 - WX0) * RPPU)
while not all(runs(old_mask[:, k]) == 1 for k in range(c, c + 10)): c += 1
CUT = c + 4
assert xs_real[CUT] < 22.0, 'no clean column before the cliff'
x_cut = float(xs_real[CUT])
def bed_top(k): return int(np.argmin(old_mask[:, k]))                # rows of solid bed from the bottom (ignores anything floating above)
y_cut = ORIGIN_Y + bed_top(CUT) / RPPU                             # top of the bed there
slope_in = (bed_top(CUT) - bed_top(CUT - 60)) / 60.0               # rise per unit, coming in
log(f"cut at x = {x_cut:.2f}, bed at y = {y_cut:.2f}, incoming slope {slope_in:+.2f}")

# ---- the new sea bed: carries on up over a low rise, then one long natural slope down to the right
def n1(x, scale, amp, seed):
    g = np.random.default_rng(seed).uniform(-1, 1, int((NEW_RIGHT - x_cut) / scale) + 6)
    f = (x - x_cut) / scale + 1; i = np.clip(f.astype(int), 0, len(g) - 2); t = f - i; t = t * t * (3 - 2 * t)
    return amp * (g[i] * (1 - t) + g[i + 1] * t)
d = np.clip(xs_real - x_cut, 0, None); span = NEW_RIGHT - x_cut
ease = np.clip(d / 2.5, 0, 1); ease = ease * ease * (3 - 2 * ease)
rise = max(0.0, slope_in) * d * np.exp(-d / 1.6)                                   # keeps the incoming slope, then rolls over
t = np.clip((d - 1.5) / (span - 1.5), 0, 1)
fall = (y_cut - (-20.3)) * (0.75 * t + 0.25 * t * t * (3 - 2 * t))                  # steady, a little steeper in the middle
steps = 0.35 * (np.tanh((d - span * 0.42) * 1.6) + np.tanh((d - span * 0.74) * 1.6))  # two soft terraces
bed = y_cut + rise - fall - steps * 0.5 * ease + ease * (n1(xs_real, 5.0, 0.45, 301) + n1(xs_real, 1.4, 0.14, 302) + n1(xs_real, 0.5, 0.05, 303))
bed = np.minimum(bed, y_cut + 1.2)
mask = old_mask.copy()
mask[:, CUT:] = YR[:, CUT:] < bed[None, CUT:]

def blob(cx, cy, rx, ry, seed):
    dd = np.hypot((XR - cx) / rx, (YR - cy) / ry)
    return dd < 1 + noise_at(XX, YY, 0.9, 0.22, seed)
def bed_at(x): return float(bed[int(np.clip((x - WX0) * RPPU, 0, W - 1))])
for i, (fx_, rx, ry) in enumerate(((0.20, 1.5, 0.75), (0.47, 1.9, 0.9), (0.66, 1.2, 0.6), (0.90, 1.7, 0.85))):   # boulders bedded in the slope
    x = x_cut + span * fx_; mask |= blob(x, bed_at(x) - ry * 0.25, rx, ry, 410 + i) & (XR > x_cut + 0.6)
for i, (fx_, hgt, cap) in enumerate(((0.33, 3.0, 1.5), (0.80, 2.2, 1.2))):                                        # coral heads: a stalk under a wider cap
    x = x_cut + span * fx_; b0 = bed_at(x)
    mask |= (np.abs(XR - x) < cap * 0.22 + noise_at(XX, YY, 0.7, 0.06, 430 + i)) & (YR > b0 - 0.5) & (YR < b0 + hgt * 0.75)
    mask |= blob(x, b0 + hgt * 0.72, cap * 0.5, hgt * 0.3, 440 + i)
# round the new part off the same way the generator does (the kept part is left exactly as it is)
smooth = ndimage.gaussian_filter(mask.astype(np.float32), px(11)) > 0.5
mask[:, CUT:] = smooth[:, CUT:]
mask[:px(40), :] = True
rock = mask; water = ~rock

# ---- paint it with the generator's own texture code
src = open(GEN).read()
tex = src[src.index('log("rock texture")'):src.index("# ------------------------------------------------------------------ decor")]
decor_defs = src[src.index("def paint(cx, cy, mask, colors):"):src.index("up = np.vstack([water[px(40):]")]
backdrop = src[src.index("back_top = -0.83"):src.index("# ------------------------------------------------------------------ colliders")]
G = dict(np=np, ndimage=ndimage, hexc=hexc, noise=noise, noise_at=noise_at, px=px, rng=rng, RPPU=RPPU, PPU=PPU, SEED=SEED,
         X0=X0, X1=X0 + W / PPU, Y0=Y0, Y1=Y1, W=W, H=H, XX=XX, YY=YY, SURFACE=SURFACE, OCEAN_BOTTOM=OCEAN_BOTTOM,
         rock=rock, water=water, log=log, math=math)
exec(tex, G)
new_rock = G["img"]; ground = G["ground"]
rock_out = new_rock.copy(); rock_out[:, :CUT] = old_rock[:, :CUT]

# ---- corals on the new floor (same drawing code), old ones on the removed cliff taken away
log("decor")
dec = np.zeros((H, W, 4), np.uint8)
G.update(dec=dec)
exec(decor_defs, G)
clear = ndimage.distance_transform_edt(water) / RPPU
floor = np.vstack([np.zeros((1, W), bool), rock[:-1]]) & water
new_spots = []
SPLIT = MARGIN + 2048                                             # where tile 1 ends and tile 2 begins
want = [("staghorn", 0.10), ("tube", 0.22), ("red", 0.38), ("pillar", 0.52), ("brain", 0.60), ("staghorn", 0.72), ("tube", 0.86), ("red", 0.95)]
for kind, fx_ in want:
    col = int((x_cut + span * fx_ - WX0) * RPPU)
    for tries in range(40):
        cc = col + rng.randint(-50, 50)
        if abs(cc - SPLIT) < 90 or cc < CUT + 70 or cc > W - 150: continue
        rows = np.nonzero(floor[:, cc])[0]
        if len(rows) == 0: continue
        rr = int(rows.max())                                      # the open floor (topmost)
        if not ground[rr - 2, cc] or clear[min(H - 1, rr + px(45)), cc] < 0.6: continue
        break
    else:
        continue
    if kind == "brain": m, c = G["brain"](px(rng.randint(22, 32)))
    elif kind == "staghorn": m, c = G["branchy"](px(rng.randint(60, 100)), G["PURPLE"])
    elif kind == "red": m, c = G["branchy"](px(rng.randint(55, 85)), G["RED"])
    elif kind == "pillar": m, c = G["seaweed_strands"](px(rng.randint(80, 130)), G["TEALW"])
    else: m, c = G["tubes"]()
    wy = float(YY[rr, cc]); shade = 1 - 0.4 * float(np.clip((SURFACE - wy) / (SURFACE + 31), 0, 1))
    before = dec[..., 3] > 0
    G["paint"](cc, rr - px(3), m, (c * shade).astype(np.uint8))
    got = (dec[..., 3] > 0) & ~before
    ys_, xs_ = np.nonzero(got)
    if len(ys_) == 0: continue
    new_spots.append((kind, xs_.min() - 2, ys_.min() - 2, xs_.max() + 3, ys_.max() + 3))
solid = dec[..., 3] > 0
ring = ndimage.binary_dilation(solid, np.ones((3, 3)), iterations=px(2)) & ~solid & water
dec[ring, :3] = G["OUTLINE"]; dec[ring, 3] = 255
dec_out = dec.copy(); dec_out[:, :CUT] = old_dec[:, :CUT]
# a little seaweed and pebbles too (not in the coral guide)
log(f"{len(new_spots)} corals on the new floor")

# ---- deep-water backdrop for the new part
log("backdrop")
exec(backdrop, G)
back_new = G["back"]
back_out = back_new.copy(); back_out[:, :OLD_W] = old_back[:back_new.shape[0], :OLD_W]

# ---- colliders for the whole map, from the art itself
log("colliders")
left = load("ReefMaze_Rock_L_0.png")[..., 3] == 255
t0 = load("ReefMaze_Rock_0_0.png")[..., 3] == 255
full = np.hstack([left, t0[:, :-MARGIN], rock])
FX0 = tiles["rockTiles"]["ReefMaze_Rock_L_0.png"]["x"]
assert abs(FX0 + left.shape[1] / RPPU - T0X) < 0.01
paths = []
for cnt in skm.find_contours(np.pad(full.astype(np.float32), 1), 0.5):
    cnt = cnt - 1
    poly = skm.approximate_polygon(cnt, tolerance=2.0)
    if len(poly) < 4: continue
    paths.append({"points": [{"x": round(FX0 + (c_ + 0.5) / RPPU, 3), "y": round(ORIGIN_Y + (r_ + 0.5) / RPPU, 3)} for r_, c_ in poly[:-1]]})

# ---- save
log("save")
def save(arr, name): Image.fromarray(arr[::-1], "RGBA").save(f"{OUT}/{name}")
T2X = round(T1X + 2048 / RPPU, 4)
for kind, arr in (("Rock", rock_out), ("Decor", dec_out), ("Back", back_out)):
    save(arr[:, MARGIN:SPLIT], f"ReefMaze_{kind}_1_0.png")
    save(arr[:, SPLIT:], f"ReefMaze_{kind}_2_0.png")
    key = kind.lower() + "Tiles"
    data[key] = [t for t in data[key] if not t["file"].endswith("_2_0.png")]
    data[key].append({"file": f"ReefMaze_{kind}_2_0.png", "x": T2X, "y": ORIGIN_Y})
data["paths"] = paths
data["worldRight"] = NEW_RIGHT
data["boundsRight"] = round(NEW_RIGHT - 1.6, 4)
data["waterRight"] = NEW_RIGHT + 8
keep = [b for b in data.get("barriers", []) if b["x1"] < T0X]                       # the left entrance wall
data["barriers"] = keep + [{"x0": round(NEW_RIGHT - 1.55, 3), "y0": -23.5, "x1": round(NEW_RIGHT - 0.8, 3), "y1": 9.0}]
json.dump(data, open(f"{OUT}/ReefMaze_Colliders.json", "w"))

corals = json.load(open(ASSETS + "/Resources/ReefCorals.json"))
kept = [s for s in corals["spots"] if not (s.get("tile") in (1, 3) and s["x"] > x_cut - 0.3)]
for kind, xa, ya, xb, yb in new_spots:
    tile, ox = (1, MARGIN) if xb < SPLIT else (3, SPLIT)          # 3 = ReefMaze_Decor_2_0 (2 is the left tile)
    kept.append({"type": kind, "x": round(WX0 + (xa + xb) / 2 / RPPU, 3), "y": round(ORIGIN_Y + (ya + yb) / 2 / RPPU, 3),
                 "w": round((xb - xa) / RPPU, 3), "h": round((yb - ya) / RPPU, 3),
                 "tile": tile, "px": int(xa - ox), "py": int(ya), "pw": int(xb - xa), "ph": int(yb - ya)})
json.dump({"spots": kept}, open(f"{OUT}/ReefCorals.json", "w"), indent=1)

# ---- a look at the result: whole map, and the join at full size
def tile_img(name, folder): return np.array(Image.open(folder + name).convert("RGBA"))
FW = full.shape[1]
canvas = Image.new("RGBA", (FW, H), (6, 126, 168, 255))
def put(kind, arr_right):
    L_ = Image.open(MAZE + f"ReefMaze_{kind}_L_0.png").convert("RGBA"); Z = Image.open(MAZE + f"ReefMaze_{kind}_0_0.png").convert("RGBA")
    R_ = Image.fromarray(arr_right[::-1][:, MARGIN:], "RGBA")
    for im, x in ((L_, 0), (Z, left.shape[1]), (R_, left.shape[1] + 2048)):
        canvas.alpha_composite(im, (x, H - im.height))
put("Back", back_out); put("Rock", rock_out); put("Decor", dec_out)
canvas.convert("RGB").resize((FW // 5, H // 5), Image.LANCZOS).save(f"{OUT}/preview_whole.png")
jx = left.shape[1] + 2048 - MARGIN + CUT
canvas.crop((jx - 700, H - 1100, jx + 1500, H)).convert("RGB").resize((1100, 550), Image.LANCZOS).save(f"{OUT}/preview_join.png")
log(f"done: new right edge {NEW_RIGHT}, {len(paths)} outlines, {sum(len(p['points']) for p in paths)} points, tiles 1 = 2048 px, 2 = {W - SPLIT} px")
