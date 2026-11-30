#!/usr/bin/env python3
"""Draws the placeholder pickups of the Oceanus fight (needs numpy and Pillow).

    python3 Tools/make_pickups.py

Writes Assets/Resources/Oceanus/jelly_0..3.png (a moon jellyfish pulsing: it eats well) and
bag_0..3.png (a plastic bag sagging: it looks much the same, and isn't). Both are the same size and
pale, with the game's blue outline; the tells are the jelly's four rings, tentacles and steady pulse,
and the bag's two handles, creases and flat glints. To use your own art, replace the files.
"""
import math, os
import numpy as np
from PIL import Image, ImageDraw

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'Assets', 'Resources', 'Oceanus')
W, H = 28, 34
INK = (32, 34, 189, 255)


def outline(a):
    solid = a[..., 3] > 0
    near = np.zeros_like(solid)
    near[1:] |= solid[:-1]; near[:-1] |= solid[1:]
    near[:, 1:] |= solid[:, :-1]; near[:, :-1] |= solid[:, 1:]
    a[near & ~solid] = INK
    return a


def finish(img, name):
    Image.fromarray(outline(np.array(img))).save(os.path.join(OUT, name))
    print(name)


def jelly(frame):
    img = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    # relaxed, closing, tight, opening
    half, tall = [(12, 11), (10, 13), (8.5, 14), (10.5, 12)][frame]
    cx, top = W / 2, 3 + (14 - tall) * 0.5
    rim = top + tall
    # thin tentacles, waving
    for i, at in enumerate((-0.85, -0.45, 0.45, 0.85)):
        x0 = cx + at * half
        for y in range(int(rim), H - 2):
            k = (y - rim) / (H - 2 - rim)
            x = x0 + math.sin(y * 0.55 + frame * math.pi / 2 + i * 1.7) * 1.6 * k - at * (frame == 2) * 2.5 * k
            d.point((int(round(x)), y), fill=(214, 224, 255, 255))
    # the frilly arms under the middle
    for side in (-1, 1):
        for y in range(int(rim) - 1, int(rim) + 8):
            x = cx + side * 1.8 + math.sin(y * 0.9 + frame * math.pi / 2 + side) * 1.2
            d.rectangle([int(x) - 1, y, int(x), y], fill=(238, 214, 246, 255))
    # the bell
    d.pieslice([cx - half, top, cx + half - 1, top + tall * 2 - 1], 180, 360, fill=(190, 214, 255, 255))
    d.pieslice([cx - half + 2, top + 2, cx + half - 3, top + tall * 2 - 5], 180, 360, fill=(218, 233, 255, 255))
    # scalloped edge
    x = cx - half
    while x < cx + half - 2:
        d.rectangle([x, rim - 1, x + 2, rim], fill=(170, 196, 250, 255))
        x += 4
    # the four rings of a moon jelly
    ry = top + tall * 0.56
    for dx, dy in ((-3.6, 0.6), (-1.2, -2.2), (1.2, -2.2), (3.6, 0.6)):
        s = half / 12
        x, y = int(round(cx + dx * s - 0.5)), int(round(ry + dy))
        for px, py in ((0, -1), (-1, 0), (1, 0), (0, 1)):
            d.point((x + px, y + py), fill=(216, 150, 226, 255))
    d.line([(cx - half * 0.6, top + 4), (cx - half * 0.3, top + 2)], fill=(255, 255, 255, 255))
    finish(img, f'jelly_{frame}.png')


def bag(frame):
    img = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    sag = [0, 1, 2, 1][frame]
    lean = [0, 1, 0, -1][frame]
    # two handle loops
    for side in (-1, 1):
        x = 14 + side * 7 + lean
        y = 3 + (sag if side < 0 else 2 - sag)
        d.ellipse([x - 4, y, x + 3, y + 11], outline=(206, 220, 250, 255), width=2)
    # the limp body
    body = [(4 + lean, 12 + sag), (9, 11), (13, 14 + sag), (18, 11), (23 + lean, 12 + 2 - sag), (25, 20),
            (23 - sag, 27), (24 - lean, 31), (17, 29 + sag), (12, 31), (5 + sag, 29), (3, 21 - lean)]
    d.polygon(body, fill=(200, 216, 250, 255))
    d.polygon([(7, 15 + sag), (13, 16 + sag), (11, 26), (6, 23)], fill=(222, 235, 255, 255))
    # creases, straight and crooked
    for a, b, c in (((8, 14), (12, 20 + sag), (9, 28)), ((19, 13), (16 + lean, 21), (21, 26)), ((12, 22 + sag), (17, 25), (15, 29))):
        d.line([a, b, c], fill=(142, 164, 226, 255))
    # flat glints
    d.rectangle([19, 17 + sag, 21, 18 + sag], fill=(255, 255, 255, 255))
    d.rectangle([7, 24 - sag, 8, 24 - sag], fill=(255, 255, 255, 255))
    finish(img, f'bag_{frame}.png')


for f in range(4):
    jelly(f)
    bag(f)
