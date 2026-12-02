#!/usr/bin/env python3
"""Paints the goal canister (the HUD pointer, the journey counter, the time swipe plate) rust red, like
the can in the main menu (needs numpy and Pillow).

    python3 Tools/rust_canister.py             recolour Assets/Resources/Goal/canister.png
    python3 Tools/rust_canister.py --restore   put the lavender original back

The lavender, blue-outlined original is kept in Tools/originals/Assets/Resources/Goal/canister_lavender.png. The blue outline stays; the
body takes the menu can's rust colours (CanisterMenu rustDark / rustMid / rustLight) by how light each
pixel was, with a little mottling per drawn pixel so it reads as rust and not as paint.
"""
import os, shutil, sys
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
TARGET = os.path.join(HERE, '..', 'Assets', 'Resources', 'Goal', 'canister.png')
KEEP = os.path.join(HERE, 'originals', 'Assets', 'Resources', 'Goal', 'canister_lavender.png')   # (canister.png beside it is the older black-outlined one)

DARK, MID, LIGHT = np.array([122, 52, 24]), np.array([192, 80, 42]), np.array([224, 122, 60])
BLOCK = 12                                    # the drawing's pixels are about this many texels across

if '--restore' in sys.argv:
    shutil.copyfile(KEEP, TARGET)
    print('restored', os.path.relpath(TARGET, HERE))
    sys.exit(0)

if not os.path.exists(KEEP):
    os.makedirs(os.path.dirname(KEEP), exist_ok=True)
    shutil.copyfile(TARGET, KEEP)

art = np.array(Image.open(KEEP).convert('RGBA')).astype(float)
r, g, b, a = art[..., 0], art[..., 1], art[..., 2], art[..., 3]
outline = (b - (r + g) / 2) > 90              # the blue line round and across the can
light = 0.299 * r + 0.587 * g + 0.114 * b
t = np.clip((light - 150) / 75, 0, 1)

# Mottling: some drawn pixels pitted darker, a few flaked lighter, the same pixel the same way.
h, w = t.shape
by, bx = np.mgrid[0:h, 0:w] // BLOCK
hash_ = (bx * 374761393 + by * 668265263) & 0x7fffffff
hash_ = ((hash_ ^ (hash_ >> 13)) * 1274126177) & 0x7fffffff
roll = (hash_ % 100) / 100.0
t = np.clip(t - 0.28 * (roll < 0.16) + 0.22 * ((roll >= 0.16) & (roll < 0.24)), 0, 1)

low = t < 0.55
k = np.where(low, t / 0.55, (t - 0.55) / 0.45)[..., None]
rust = np.where(low[..., None], DARK + (MID - DARK) * k, MID + (LIGHT - MID) * k)
out = art.copy()
body = ~outline & (a > 0)
out[..., :3] = np.where(body[..., None], rust, art[..., :3])
Image.fromarray(np.clip(out, 0, 255).astype(np.uint8), 'RGBA').save(TARGET)
print('rusted', os.path.relpath(TARGET, HERE))
