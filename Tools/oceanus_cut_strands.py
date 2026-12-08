# Cuts Oceanus's middle and front hair layers into one piece per lock, for the rope simulation.
# Writes Assets/Resources/Oceanus/strands/<name>.png, _n.png, _shadow.png and strands.json.
# Run from the project folder (needs numpy and Pillow):  python3 Tools/oceanus_cut_strands.py
# Add --preview to only write strand_preview.png, showing which lock each pixel goes to.
# Coordinates below are drawing pixels (640 x 360), root to tip.
import heapq, json, os, re, sys, uuid
import numpy as np
from PIL import Image, ImageFilter, ImageDraw

SRC = 'Assets/Resources/Oceanus/'
OUT = SRC + 'strands/'
W, H, PAD = 1280, 720, 640          # layer size in texture pixels, and the margin added round it
EXTEND = 200                         # drawing pixels the lock and its rope carry on past the screen edge
LONGER = {'top': 300}                # a short lock needs more, to stay off screen when swung downwards
UNDER = 10                           # texture pixels a lower lock reaches under the one above it
SCALP = 90                           # drawing pixels from the roots within which front locks don't (see below)
JOIN = 38                            # drawing pixels from a shared edge within which two locks move together
CELL = 16                            # mesh cell, texture pixels

# name: (path, parent or None). Listed back to front. Left side only; the right is mirrored.
FRONT = [
    ('wave_low', [(112,168),(103,146),(90,122),(70,108),(45,105),(22,114),(0,130)], 'wave'),
    ('wave',     [(262,181),(240,171),(218,176),(192,191),(163,203),(136,200),(118,186),(114,160),(115,130),(108,98),(90,76),(65,64),(40,64),(16,72),(0,82)], None),
    ('upper',    [(290,152),(270,136),(244,124),(214,113),(193,98),(185,76),(178,52),(163,32),(145,15),(127,0)], None),
]
TOP = ('top', [(320,138),(320,112),(320,86),(320,60),(321,34),(321,0)], None)
MID = [
    ('inner',  [(268,146),(254,130),(244,112),(240,90),(240,68),(234,48),(220,30),(204,14),(188,0)], None),
    ('low',    [(278,258),(258,272),(246,292),(238,314),(222,332),(198,345),(172,356),(150,366)], None),
    ('diag',   [(260,182),(246,166),(220,158),(190,154),(167,142),(154,122),(147,98),(136,74),(116,56),(90,44),(66,33),(48,18),(36,0)], None),
    ('side_c', [(262,252),(236,262),(208,278),(182,294),(155,309),(122,314),(88,312),(55,316),(28,328),(0,346)], None),
    ('side_b', [(264,230),(238,237),(212,250),(184,266),(152,276),(122,276),(94,271),(62,267),(32,271),(0,282)], None),
    ('side_a', [(258,205),(232,214),(204,224),(172,229),(140,227),(116,214),(96,193),(72,178),(46,174),(20,180),(0,190)], None),
]

def mirrored(entry):
    name, path, parent = entry
    return (name + '_r', [(640 - x, y) for x, y in path], parent + '_r' if parent else None)

def plan():
    front = FRONT + [mirrored(e) for e in FRONT] + [TOP]
    mid = MID + [mirrored(e) for e in MID]
    return {'mid': (1, 10, mid), 'front': (3, 40, front)}

def dense(path, step=1.0):
    pts = []
    for (ax, ay), (bx, by) in zip(path, path[1:]):
        n = max(1, int(np.hypot(bx - ax, by - ay) / step))
        for i in range(n):
            pts.append((ax + (bx - ax) * i / n, ay + (by - ay) * i / n))
    pts.append(path[-1])
    return pts

def grow(mask, ink, seeds):
    """Spreads each seed line through the hair; crossing a drawn line is expensive, so cuts follow the lines."""
    label = np.full(mask.shape, -1, np.int16)
    best = np.full(mask.shape, np.inf)
    heap = []
    for i, pts in enumerate(seeds):
        for x, y in pts:
            tx, ty = int(x * 2), int(y * 2)
            if 0 <= tx < W and 0 <= ty < H and mask[ty, tx]:
                heap.append((0.0, ty, tx, i)); best[ty, tx] = 0.0
    heapq.heapify(heap)
    while heap:
        d, y, x, i = heapq.heappop(heap)
        if label[y, x] >= 0: continue
        label[y, x] = i
        for dy, dx, c in ((1,0,1),(-1,0,1),(0,1,1),(0,-1,1),(1,1,1.414),(1,-1,1.414),(-1,1,1.414),(-1,-1,1.414)):
            yy, xx = y + dy, x + dx
            if 0 <= yy < H and 0 <= xx < W and mask[yy, xx] and label[yy, xx] < 0:
                nd = d + c * (30 if ink[yy, xx] else 1)
                if nd < best[yy, xx]:
                    best[yy, xx] = nd
                    heapq.heappush(heap, (nd, yy, xx, i))
    # Bits that touch nothing: the nearest line takes them.
    ys, xs = np.nonzero(mask & (label < 0))
    if len(ys):
        d = np.stack([np.min(np.hypot(xs[:, None] - np.array([p[0] * 2 for p in s])[None, :],
                                      ys[:, None] - np.array([p[1] * 2 for p in s])[None, :]), axis=1) for s in seeds])
        label[ys, xs] = np.argmin(d, axis=0)
    return label

def dilate(m, r):
    return np.array(Image.fromarray((m * 255).astype(np.uint8)).filter(ImageFilter.MaxFilter(r * 2 + 1))) > 0

def creep(own, within, steps):
    """Grows 'own' into 'within' step by step, so it never jumps across open water."""
    m = own.copy()
    for _ in range(steps):
        m |= dilate(m, 1) & within
    return m & ~own

def soft_fill(colour, known):
    """The local average of the known pixels, everywhere: a smooth colour to hide under another lock."""
    k = known.astype(float)
    def blur(a, r=24):
        for axis in (0, 1):                       # a running average, down then across
            pad = [(r + 1, r) if i == axis else (0, 0) for i in range(2)]
            c = np.cumsum(np.pad(a, pad), axis=axis)
            n = c.shape[axis]
            a = (np.take(c, range(2 * r + 1, n), axis) - np.take(c, range(0, n - 2 * r - 1), axis)) / (2 * r + 1)
        return a
    weight = blur(k)
    flat = (colour[known].mean(axis=0) if known.any() else np.zeros(4))
    out = np.zeros_like(colour)
    for c in range(4):
        v = blur(colour[..., c] * k) / np.maximum(weight, 1e-6)
        out[..., c] = np.clip(np.where(weight > 0.01, v, flat[c]), 0, 255).astype(np.uint8)
    return out

def mirror_fill(art, nrm, plain, under):
    """Fills the hidden overlap with the lock's own texture, mirrored across its edge, so it keeps the
    dithering when it's uncovered."""
    src_y, src_x = np.mgrid[0:H, 0:W]
    near_y = np.where(plain, src_y, -1); near_x = np.where(plain, src_x, -1)
    for _ in range(UNDER + 6):
        for dy, dx in ((1,0),(-1,0),(0,1),(0,-1),(1,1),(1,-1),(-1,1),(-1,-1)):
            ry = np.roll(near_y, (dy, dx), (0, 1)); rx = np.roll(near_x, (dy, dx), (0, 1))
            take = under & (near_y < 0) & (ry >= 0)
            near_y = np.where(take, ry, near_y); near_x = np.where(take, rx, near_x)
    soft_a, soft_n = soft_fill(art, plain), soft_fill(nrm, plain)
    colour, bump = soft_a.copy(), soft_n.copy()
    ys, xs = np.nonzero(under & (near_y >= 0))
    ny, nx = near_y[ys, xs], near_x[ys, xs]
    for reach in (1.0, 1.6, 0.5):                         # a few depths, until one lands on plain hair
        my = np.clip(np.rint(ny + (ny - ys) * reach - np.sign(ys - ny) * 3).astype(int), 0, H - 1)
        mx = np.clip(np.rint(nx + (nx - xs) * reach - np.sign(xs - nx) * 3).astype(int), 0, W - 1)
        ok = plain[my, mx] & np.all(colour[ys, xs] == soft_a[ys, xs], axis=1)
        colour[ys[ok], xs[ok]] = art[my[ok], mx[ok]]; bump[ys[ok], xs[ok]] = nrm[my[ok], mx[ok]]
    return colour, bump

def extrude(rgba, normal, path, extend):
    """Carries the lock on well beyond the screen edge, so its end stays out of sight when it swings or
    sweeps. Its cross-section just inside the edge is drawn out straight along the way the lock is heading
    there, so every outline runs on from where it was, with no step or break at the join; the fill between
    the lines is taken from just inside, in step with the dithering. Returns the art, its normal map and
    that heading."""
    big = (H + 2 * PAD, W + 2 * PAD, 4)
    out, out_n = np.zeros(big, np.uint8), np.zeros(big, np.uint8)
    out[PAD:PAD + H, PAD:PAD + W] = rgba; out_n[PAD:PAD + H, PAD:PAD + W] = normal
    solid = rgba[..., 3] > 8
    ink = solid & (rgba[..., 0].astype(int) + rgba[..., 1] < 80)    # the lines only, not the darker dither

    # The layer edge the lock leaves by: the one its path ends nearest to.
    ex, ey = path[-1][0] * 2, path[-1][1] * 2
    gaps = {'left': ex, 'right': W - ex, 'top': ey, 'bottom': H - ey}
    side = min(gaps, key=gaps.get)
    axis = 0 if side in ('left', 'right') else 1          # the coordinate that crosses that edge: x or y
    sign = -1 if side in ('left', 'top') else 1           # which way is out
    size = W if axis == 0 else H
    def at_depth(k):                                      # the pixel column / row k in from the edge
        return k if sign < 0 else size - 1 - k
    def section(k):                                       # the runs of lock along that column / row
        on = solid[:, at_depth(k)] if axis == 0 else solid[at_depth(k), :]
        return np.flatnonzero(np.diff(np.concatenate([[0], on.astype(int), [0]]))).reshape(-1, 2)

    def middle(k, near):
        runs = section(k)
        if not len(runs): return None
        lo, hi = min(runs, key=lambda r: abs((r[0] + r[1]) / 2 - near))
        return (lo + hi - 1) / 2

    # The heading: how the lock's middle moves along the last stretch before the edge.
    other = ey if axis == 0 else ex
    def clean(k):                                         # how good a cross-section this is to run on from
        near = middle(k, other)
        if near is None: return (-1, 0, 0)
        lo, hi = min(section(k), key=lambda r: abs((r[0] + r[1]) / 2 - near))
        cut = ink[lo:hi, at_depth(k)] if axis == 0 else ink[at_depth(k), lo:hi]
        lines = int((np.diff(np.concatenate([[0], cut.astype(int)])) == 1).sum())
        return (lines, (hi - lo) // 6, -int(cut.sum()))   # every line there, the full width, the lines thin
    inset = max(range(2, 28), key=clean)                  # (the very edge rows can be ragged)
    here = middle(inset, other)
    if here is None: return out, out_n, None
    cross, depths, near = [here], [inset], here
    for k in range(inset + 4, inset + 52, 4):
        m = middle(k, near)
        if m is None or abs(m - near) > 14: break         # another strand, or the lock turns sharply away
        cross.append(m); depths.append(k); near = m
    slope = -np.polyfit(depths, cross, 1)[0] if len(cross) > 2 else 0.0      # across, per pixel going out
    d = np.zeros(2); d[axis] = sign; d[1 - axis] = slope
    d /= np.linalg.norm(d)

    # Every pixel past the line `inset` from the edge looks back along the heading to that line.
    line = at_depth(inset)
    yy, xx = np.mgrid[-PAD:H + PAD, -PAD:W + PAD]
    coord = np.stack([xx, yy])
    past = (coord[axis] - line) * sign                    # how far out beyond the line
    s = past / abs(d[axis])                               # the same, measured along the heading
    band = (past > 0) & (s <= extend * 2 + 24)
    ys, xs = np.nonzero(band)
    s = s[ys, xs]
    px, py = xs - PAD, ys - PAD
    bx, by = np.rint(px - d[0] * s).astype(int), np.rint(py - d[1] * s).astype(int)    # on the line
    ok = (bx >= 0) & (bx < W) & (by >= 0) & (by < H)
    on = np.zeros(len(xs), bool); on[ok] = solid[by[ok], bx[ok]]
    line_ink = np.zeros(len(xs), bool); line_ink[ok] = ink[by[ok], bx[ok]]
    # Anything beyond the line that is not part of the run-on goes (the old edge rows included).
    out[ys, xs] = 0; out_n[ys, xs] = 0
    k = on & line_ink                                     # outlines: straight from the line
    out[ys[k], xs[k]] = rgba[by[k], bx[k]]; out_n[ys[k], xs[k]] = normal[by[k], bx[k]]

    # The fill: from a little way inside, a whole number of dither steps away.
    left = np.flatnonzero(on & ~line_ink)
    STEP = 8
    for back in (6, 10, 14, 20, 28, 38, 50, 2):
        if not len(left): break
        tx, ty = bx[left] - d[0] * back, by[left] - d[1] * back
        qx = px[left] - STEP * np.rint((px[left] - tx) / STEP).astype(int)
        qy = py[left] - STEP * np.rint((py[left] - ty) / STEP).astype(int)
        good = (qx >= 0) & (qx < W) & (qy >= 0) & (qy < H)
        good[good] = solid[qy[good], qx[good]] & ~ink[qy[good], qx[good]]
        take = left[good]
        out[ys[take], xs[take]] = rgba[qy[good], qx[good]]; out_n[ys[take], xs[take]] = normal[qy[good], qx[good]]
        left = left[~good]
    out[ys[left], xs[left]] = rgba[by[left], bx[left]]; out_n[ys[left], xs[left]] = normal[by[left], bx[left]]
    # Where the lock had no line down one side at that point, it gets one: no bare edge past the join.
    if ink.any():
        run_on = np.zeros(big[:2], bool); run_on[ys, xs] = True
        rim = run_on & (out[..., 3] > 8) & dilate(run_on & (out[..., 3] <= 8), 3)
        out[rim] = np.median(rgba[ink], axis=0).astype(np.uint8)
    return out, out_n, d

def carry_on(path, extend, heading):
    """The rope's chain, run on the same way as the art."""
    (ax, ay), (bx, by) = path[-3], path[-1]
    d = heading
    if d is None:
        d = np.array([bx - ax, by - ay], float); d /= np.linalg.norm(d)
    return path + [(bx + d[0] * extend, by + d[1] * extend)]

def meta(template, path):
    p = path + '.meta'
    if os.path.exists(p): return
    text = open(SRC + template + '.meta').read()
    open(p, 'w').write(re.sub(r'(?m)^guid: .*$', 'guid: ' + uuid.uuid4().hex, text))

def main(preview_only):
    os.makedirs(OUT, exist_ok=True)
    pieces, preview = [], Image.new('RGBA', (W, H), (30, 30, 30, 255))
    rng = np.random.RandomState(4)
    for layer, (depth, order, entries) in plan().items():
        art = np.array(Image.open(SRC + f'rig_{layer}.png').convert('RGBA'))
        nrm = np.array(Image.open(SRC + f'rig_{layer}_n.png').convert('RGBA'))
        mask = art[..., 3] > 8
        ink = mask & (art[..., 0].astype(int) + art[..., 1] < 120)
        label = grow(mask, ink, [dense(p) for _, p, _ in entries])
        tint = np.zeros((H, W, 4), np.uint8)
        for i in range(len(entries)):
            tint[label == i] = (*rng.randint(60, 255, 3), 255)
        shown = Image.alpha_composite(Image.fromarray(art), Image.fromarray((tint * [1, 1, 1, 0.55]).astype(np.uint8)))
        preview.alpha_composite(shown)
        if preview_only:
            d = ImageDraw.Draw(preview)
            for name, path, _ in entries:
                d.line([(x * 2, y * 2) for x, y in path], fill=(255, 255, 0, 255), width=2)
                x, y = path[len(path) // 2]; d.text((x * 2, y * 2), name, fill=(255, 255, 255, 255))
            continue
        # Pixels along the edge each pair of locks shares.
        edges = {}
        for i in range(len(entries)):
            grown = dilate(label == i, 1)
            for j in range(len(entries)):
                if i == j: continue
                touch = grown & (label == j)
                if touch.sum() > 12:
                    pts = np.argwhere(touch)[::3]
                    edges.setdefault((i, j), []).append(pts); edges.setdefault((j, i), []).append(pts)
        base = len(pieces)
        for i, (name, path, parent) in enumerate(entries):
            own = label == i
            above = mask & (label > i)
            under = creep(own, above, UNDER)
            if depth == 3 and not parent:
                # Not at the scalp: nothing parts there, and a swept lock is drawn over its neighbours,
                # so a hidden overlap would show as a loose sliver with a line of its own.
                yy, xx = np.mgrid[0:H, 0:W] / 2.0
                under &= np.hypot(xx - 320, (yy - 150) * np.where(yy < 150, 1.65, 1.0)) > SCALP
            take = own | under
            rgba = np.zeros_like(art); rgba[own] = art[own]
            normal = np.zeros_like(nrm); normal[own] = nrm[own]
            if under.any():
                plain = own & ~ink
                filled, filled_n = mirror_fill(art, nrm, plain, under)
                rgba[under] = filled[under]; normal[under] = filled_n[under]
                rim = under & dilate(~mask | (mask & ~take), 2)     # an outline for when it's uncovered
                dark = art[ink].mean(axis=0).astype(np.uint8) if ink.any() else np.array([10, 45, 150, 255])
                rgba[rim] = dark
                rgba[under, 3] = 255; normal[under, 3] = 255
            extend = LONGER.get(name, EXTEND)
            full, full_n, heading = extrude(rgba, normal, path, extend)
            soft = Image.fromarray(full[..., 3]).filter(ImageFilter.GaussianBlur(7))
            soft = np.array(soft).astype(float)
            yy, xx = np.mgrid[-PAD:H + PAD, -PAD:W + PAD]
            k = np.clip((np.hypot(xx / 2 - 320, yy / 2 - 150) - 75) / 90, 0, 1)
            soft *= k * k * (3 - 2 * k)                            # no shadow across the hairline
            used = (soft > 3) | (full[..., 3] > 0)
            ys, xs = np.nonzero(used)
            x0, x1, y0, y1 = xs.min(), xs.max() + 1, ys.min(), ys.max() + 1
            w = int((x1 - x0 + CELL - 1) // CELL * CELL); h = int((y1 - y0 + CELL - 1) // CELL * CELL)
            def crop(a):
                out = np.zeros((h, w) + a.shape[2:], a.dtype)
                part = a[y0:y0 + h, x0:x0 + w]
                out[:part.shape[0], :part.shape[1]] = part
                return out
            colour = crop(full); bump = crop(full_n); shade = crop(soft); inside = crop(used)
            bump[bump[..., 3] == 0] = (128, 128, 255, 0)
            shadow = np.zeros((h, w, 4), np.uint8); shadow[..., :3] = 255; shadow[..., 3] = shade.astype(np.uint8)
            for suffix, data, template in (('', colour, 'rig_mid.png'), ('_n', bump, 'rig_mid_n.png'), ('_shadow', shadow, 'rig_mid_shadow.png')):
                path_out = OUT + name + suffix + '.png'
                Image.fromarray(data).save(path_out)
                meta(template, path_out)
            # Mesh: only the cells with something in them. Vertices in the piece's pixels, from the bottom left.
            index, verts, tris = {}, [], []
            def vert(cx, cy):
                if (cx, cy) not in index:
                    index[(cx, cy)] = len(verts) // 2
                    verts.extend([cx * CELL, h - cy * CELL])
                return index[(cx, cy)]
            for cy in range(h // CELL):
                for cx in range(w // CELL):
                    if not inside[cy * CELL:(cy + 1) * CELL, cx * CELL:(cx + 1) * CELL].any(): continue
                    a, b, c, d = vert(cx, cy), vert(cx + 1, cy), vert(cx, cy + 1), vert(cx + 1, cy + 1)
                    tris.extend([a, c, b, b, c, d])
            chain = carry_on(path, extend, heading)
            # How much each mesh point also follows the locks joined to this one (the two most, by closeness
            # to the shared edge). Both sides of an edge end up moving the same, so it never splits.
            V = np.array(verts, float).reshape(-1, 2)
            at = np.stack([y0 - PAD + h - V[:, 1], x0 - PAD + V[:, 0]], 1)       # layer pixels, (row, column)
            follow = np.zeros((len(V), len(entries)))
            for j in range(len(entries)):
                if (i, j) not in edges: continue
                pts = np.concatenate(edges[(i, j)])
                dist = np.min(np.hypot(at[:, None, 0] - pts[None, :, 0], at[:, None, 1] - pts[None, :, 1]), axis=1) / 2
                k = np.clip(1 - dist / JOIN, 0, 1)
                follow[:, j] = k * k * (3 - 2 * k)
            two = np.argsort(-follow, axis=1)[:, :2]
            near, share = [], []
            for v in range(len(V)):
                for j in two[v]:
                    s = float(follow[v, j])
                    near.append(int(base + j) if s > 0.001 else -1); share.append(round(s, 3) if s > 0.001 else 0.0)
            pieces.append(dict(name=name, depth=depth, order=order, x=int(x0 - PAD), y=int(y0 - PAD), w=w, h=h,
                               parent=parent or '', chain=[float(v) for p in chain for v in p], verts=verts, tris=tris,
                               near=near, share=share))
            print(name, layer, w, h, len(verts) // 2, 'verts', int(own.sum()), 'own', int(under.sum()), 'under')
    if preview_only: preview.save('strand_preview.png')
    if not preview_only:
        json.dump(dict(pieces=pieces), open(OUT + 'strands.json', 'w'), separators=(',', ':'))
        print('pieces', len(pieces), 'verts', sum(len(p['verts']) // 2 for p in pieces))

main('--preview' in sys.argv)
