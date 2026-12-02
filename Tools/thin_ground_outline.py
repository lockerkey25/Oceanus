#!/usr/bin/env python3
"""Thins the blue line along the top of the shark chase's sea floor (needs numpy and Pillow).

    python3 Tools/thin_ground_outline.py            outline 2 pixels thick (was 5)
    python3 Tools/thin_ground_outline.py 3          or any thickness
    python3 Tools/thin_ground_outline.py --restore  the original, thick line

Each column's outline loses its lower rows to the sand colour just under it; the top edge stays where
it was, so the floor's height (the fish's collision profile) does not move. The thick original is kept in
Tools/originals/Assets/Chase/ground_strip.png.
"""
import os, shutil, sys
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
TARGET = os.path.join(HERE, '..', 'Assets', 'Chase', 'ground_strip.png')
KEEP = os.path.join(HERE, 'originals', 'Assets', 'Chase', 'ground_strip.png')

if '--restore' in sys.argv:
    shutil.copyfile(KEEP, TARGET)
    print('restored the thick outline')
    sys.exit(0)
thick = next((int(a) for a in sys.argv[1:] if a.isdigit()), 2)

if not os.path.exists(KEEP):
    os.makedirs(os.path.dirname(KEEP), exist_ok=True)
    shutil.copyfile(TARGET, KEEP)
art = np.array(Image.open(KEEP).convert('RGBA'))
out = art.copy()
def blue(p): return int(p[2]) - (int(p[0]) + int(p[1])) / 2 > 70

for x in range(art.shape[1]):
    ys = np.where(art[:, x, 3] > 200)[0]
    if len(ys) == 0: continue
    top = ys[0]
    n = 0
    while top + n < art.shape[0] and blue(art[top + n, x]): n += 1
    if n <= thick: continue
    under = art[top + n, x]                                  # the sand just below the line
    for y in range(top + thick, top + n): out[y, x] = under
Image.fromarray(out, 'RGBA').save(TARGET)
print('outline now', thick, 'pixels thick')
