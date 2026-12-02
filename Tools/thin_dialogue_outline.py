#!/usr/bin/env python3
"""Makes the dialogue boxes' blue outline one art pixel thick instead of two (the inner pixel takes the colour of the fill
beside it). The originals are kept in Tools/originals/Assets/Resources/Dialogue; --restore puts them back.
    python3 Tools/thin_dialogue_outline.py [--restore]"""
import os, shutil, sys
from PIL import Image
HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.join(HERE, '..', 'Assets', 'Resources', 'Dialogue')
KEEP = os.path.join(HERE, 'originals', 'Assets', 'Resources', 'Dialogue')
NAMES = ['box', 'box_flat', 'namebox', 'choice', 'choice_selected']
INK = (32, 34, 189)
os.makedirs(KEEP, exist_ok=True)
for n in NAMES:
    f, k = os.path.join(SRC, n + '.png'), os.path.join(KEEP, n + '.png')
    if '--restore' in sys.argv:
        if os.path.exists(k): shutil.copy(k, f); print('restored', n)
        continue
    if not os.path.exists(k): shutil.copy(f, k)
    im = Image.open(k).convert('RGBA'); w, h = im.size; px = im.load(); out = im.copy(); o = out.load()
    def ink(x, y): return 0 <= x < w and 0 <= y < h and px[x, y][3] > 0 and px[x, y][:3] == INK
    def fill(x, y): return 0 <= x < w and 0 <= y < h and px[x, y][3] > 0 and px[x, y][:3] != INK
    for y in range(h):
        for x in range(w):
            if not ink(x, y): continue
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                if fill(x + dx, y + dy):
                    o[x, y] = px[x + dx, y + dy]; break
    out.save(f); print('thinned', n)
