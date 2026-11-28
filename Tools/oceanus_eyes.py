# Splits Oceanus's eyes into layers for OceanusEyes:
#   - rig_face_open / rig_face_glare_open: her face with the inside of each eye cut out (the lids and
#     eye sockets stay on this front layer);
#   - eyes.json: for behind it, the shape of each eye (a little larger than the cut), its plain colour,
#     a full round iris that matches the drawn one where it shows, and where the iris may show: as in the
#     drawing, a margin of the plain colour is kept between it and the lids.
# The pale shape in each eye is the iris. The original face art is left as it is.
# Run from the project folder (needs numpy and Pillow):  python3 Tools/oceanus_eyes.py [preview.png]
import json, os, re, sys, uuid
import numpy as np
from PIL import Image

OUT = 'Assets/Resources/Oceanus/'
SEEDS = [(575, 421), (703, 421)]          # a point inside each iris, in the 1280 x 720 art
RADII = np.arange(13.0, 18.6, 0.5)        # iris radius to try, texture pixels (2 = one drawn pixel)
SPILL = 4                                 # how far the back layer reaches under the lids, texture pixels
MARGIN = 1                                # drawn pixels of plain eye kept between the iris and the lids

def flood(start, ok, limit):
    seen, stack = {start}, [start]
    while stack:
        y, x = stack.pop()
        for p in ((y + 1, x), (y - 1, x), (y, x + 1), (y, x - 1)):
            if p not in seen and ok(p): seen.add(p); stack.append(p)
        assert len(seen) < limit, 'the fill escaped the eye'
    return seen

def meta(template, path):
    if not os.path.exists(path + '.meta'):
        text = open(OUT + template + '.meta').read()
        open(path + '.meta', 'w').write(re.sub(r'(?m)^guid: .*$', 'guid: ' + uuid.uuid4().hex, text))

def packed(c): return int(c[0]) << 16 | int(c[1]) << 8 | int(c[2])

looks = []
for name in ('rig_face', 'rig_face_glare'):
    a = np.array(Image.open(OUT + name + '.png').convert('RGBA'))
    rgb = a[..., :3].astype(int)
    cut = a.copy()
    eyes = []
    for sx, sy in SEEDS:
        pale = (rgb[..., 0] > 185) & (rgb[..., 1] > 205) & (a[..., 3] > 200)
        ys, xs = np.nonzero(pale[sy - 14:sy + 15, sx - 14:sx + 15])
        k = np.argmin((ys - 14) ** 2 + (xs - 14) ** 2)
        start = (sy - 14 + int(ys[k]), sx - 14 + int(xs[k]))
        iris = flood(start, lambda p: pale[p], 4000)
        # The opening: the iris and the plain eye round it, up to the dark lines of the lids.
        lid = rgb.sum(-1) < 400
        opening = flood(start, lambda p: not lid[p], 9000)
        plain = np.array([rgb[p] for p in opening - iris])
        values, counts = np.unique(plain, axis=0, return_counts=True)
        white = values[counts.argmax()]
        pale_colour = np.median(np.array([rgb[p] for p in iris]), axis=0)

        # The full circle whose showing part looks most like the drawn iris.
        o = np.array(sorted(opening)); inside = np.array([p in iris for p in map(tuple, o)])
        cy0, cx0 = np.array(sorted(iris)).mean(0)
        best = None
        for r in RADII:
            for cy in np.arange(cy0 - 9, cy0 + 4.5, 0.5):
                for cx in np.arange(cx0 - 5, cx0 + 5.5, 0.5):
                    disc = (o[:, 0] + 0.5 - cy) ** 2 + (o[:, 1] + 0.5 - cx) ** 2 < r * r
                    score = (disc & inside).sum() / max(1, (disc | inside).sum())
                    if best is None or score > best[0]: best = (score, cx, cy, r)
        score, cx, cy, r = best

        # Whole drawn pixels (2 x 2) inside the opening, with MARGIN of them to spare all round.
        whole = {(y // 2, x // 2) for y, x in opening
                 if all(((y // 2) * 2 + j, (x // 2) * 2 + i) in opening for j in (0, 1) for i in (0, 1))}
        clear = {(y, x) for y, x in whole if all((y + j, x + i) in whole
                 for j in range(-MARGIN, MARGIN + 1) for i in range(-MARGIN, MARGIN + 1))}

        back = set(opening)
        for _ in range(SPILL):
            back |= {(y + dy, x + dx) for y, x in back for dy in (-1, 0, 1) for dx in (-1, 0, 1)}
        ys = [p[0] for p in back]; xs = [p[1] for p in back]
        x0, y0, x1, y1 = min(xs), min(ys), max(xs) + 1, max(ys) + 1
        eyes.append(dict(x=x0, y=y0, w=x1 - x0, h=y1 - y0,
                         shape=''.join('1' if (y, x) in back else '0' for y in range(y0, y1) for x in range(x0, x1)),
                         show=''.join('1' if (y // 2, x // 2) in clear else '0' for y in range(y0, y1) for x in range(x0, x1)),
                         cx=float(cx), cy=float(cy), r=float(r), iris=packed(pale_colour), white=packed(white)))
        for p in opening: cut[p][3] = 0
        print(name, 'opening', len(opening), 'circle r %.1f at (%.1f, %.1f), matches the drawn iris %d%%' % (r, cx, cy, score * 100))
    looks.append(dict(eyes=eyes))
    Image.fromarray(cut).save(OUT + name + '_open.png')
    meta('rig_face.png', OUT + name + '_open.png')

# One box per eye that holds both looks, and the face's normal map cut to it (so it lights the same).
boxes = []
for i in range(2):
    es = [l['eyes'][i] for l in looks]
    x0 = min(e['x'] for e in es); y0 = min(e['y'] for e in es)
    x1 = max(e['x'] + e['w'] for e in es); y1 = max(e['y'] + e['h'] for e in es)
    boxes.append(dict(x=x0, y=y0, w=x1 - x0, h=y1 - y0))
    for j, name in enumerate(('rig_face', 'rig_face_glare')):
        path = f'{OUT}eye_{j}_{i}_n.png'
        Image.open(OUT + name + '_n.png').crop((x0, y0, x1, y1)).save(path)
        meta('rig_face_n.png', path)
json.dump(dict(looks=looks, boxes=boxes), open(OUT + 'eyes.json', 'w'), separators=(',', ':'))

# A check picture: as drawn, then the iris pushed to each side, layered as the game does it.
if len(sys.argv) > 1:
    face = np.array(Image.open(OUT + 'rig_face.png').convert('RGBA'))
    front = np.array(Image.open(OUT + 'rig_face_open.png').convert('RGBA'))
    views = [face]
    for dx, dy in ((0, 0), (-9, 3), (9, 3), (0, -3), (0, 4)):
        f = front.copy()
        for e in looks[0]['eyes']:
            for y in range(e['h']):
                for x in range(e['w']):
                    if e['shape'][y * e['w'] + x] != '1': continue
                    Y, X = e['y'] + y, e['x'] + x
                    if f[Y, X, 3] > 0: continue
                    # In whole drawing pixels (2 x 2), as OceanusEyes paints it.
                    snap = lambda v: round(v / 2) * 2
                    on = e['show'][y * e['w'] + x] == '1' and ((X // 2 * 2 + 1 - snap(e['cx']) - snap(dx)) ** 2
                          + (Y // 2 * 2 + 1 - snap(e['cy']) - snap(dy)) ** 2) < e['r'] ** 2
                    c = e['iris'] if on else e['white']
                    f[Y, X] = (c >> 16, c >> 8 & 255, c & 255, 255)
        views.append(f)
    sheet = Image.new('RGBA', (1610, 3 * 230), (255, 0, 255, 255))
    for k, v in enumerate(views):
        sheet.paste(Image.fromarray(v).crop((540, 395, 740, 450)).resize((800, 220), Image.NEAREST), ((k % 2) * 810, (k // 2) * 230))
    sheet.save(sys.argv[1])
