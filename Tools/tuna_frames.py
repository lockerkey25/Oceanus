# Tuna swim frames for the Oceanus fight, rebuilt from Assets/npcfish2.png on its own pixel grid.
# Faces RIGHT like the lionfish; the tail half beats up and down.
from PIL import Image
import numpy as np

import os
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__))) + '/'
src = np.array(Image.open(ROOT + 'Assets/npcfish2.png').convert('RGBA'))
P, X0, Y0 = 16.57, 11.05, 5.95

def cells(origin, size):
    start = origin - P * np.ceil(origin / P)
    return [c for c in (start + P * (i + 0.5) for i in range(int(size / P) + 2)) if 0 <= c < size]

xs, ys = cells(X0, src.shape[1]), cells(Y0, src.shape[0])
art = np.zeros((len(ys), len(xs), 4), np.uint8)
for j, y in enumerate(ys):
    for i, x in enumerate(xs):
        patch = src[max(0, int(y) - 3):int(y) + 4, max(0, int(x) - 3):int(x) + 4].reshape(-1, 4)
        solid = patch[patch[:, 3] > 128]
        if len(solid) * 2 > len(patch):
            art[j, i, :3] = np.median(solid[:, :3], axis=0)
            art[j, i, 3] = 255

def kind(c):
    r, g, b = int(c[0]), int(c[1]), int(c[2])
    if b > 140 and r < 80 and g < 80: return 'line'
    if abs(r - g) < 8 and abs(g - b) < 8 and 90 < r < 180: return 'grey'
    return 'fill'

# the stray grey dash under the long fin is a leftover of the cut-out, not part of the fish
for j in range(art.shape[0]):
    for i in range(art.shape[1]):
        if art[j, i, 3] and kind(art[j, i]) == 'grey' and j > art.shape[0] * 0.85:
            art[j, i] = 0

line = np.median(np.array([c[:3] for row in art for c in row if c[3] and kind(c) == 'line']), axis=0)
rows, cols = np.nonzero(art[:, :, 3])
art = art[rows.min():rows.max() + 1, cols.min():cols.max() + 1][:, ::-1]   # mirror: now faces right
h, w = art.shape[:2]

AMP, PAD = 3.2, 4
frames = []
for beat in (1.0, 0.5, 0.0, -0.5, -1.0):
    out = np.zeros((h + PAD * 2, w + 2, 4), np.uint8)
    for x in range(w):
        u = 1.0 - x / (w - 1)                       # 0 at the nose, 1 at the tail tip
        bend = max(0.0, (u - 0.42) / 0.58) ** 1.5
        dy = int(round(-beat * AMP * bend))
        column = art[:, x]
        solid = column[:, 3] > 0
        out[PAD + dy:PAD + dy + h, x + 1][solid] = column[solid]
    # close any gap the bending opened in the outline
    fill = np.array([[bool(c[3]) and kind(c) != 'line' for c in row] for row in out])
    for j in range(out.shape[0]):
        for i in range(out.shape[1]):
            if out[j, i, 3]: continue
            for dj, di in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                a, b = j + dj, i + di
                if 0 <= a < out.shape[0] and 0 <= b < out.shape[1] and fill[a, b]:
                    out[j, i, :3] = line
                    out[j, i, 3] = 255
                    break
    frames.append(out)

for n, f in enumerate(frames):
    Image.fromarray(f).save(ROOT + 'Assets/Resources/Oceanus/tuna_%d.png' % n)

print('frame size', frames[0].shape[1], frames[0].shape[0])
