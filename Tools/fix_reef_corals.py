# Completes the painted corals that stop short of the ground (the terrain changed after they were drawn):
# each unfinished column is carried down to the rock, so the coral grows out of it.
# Run from the project folder (needs numpy and Pillow):
#     python3 Tools/fix_reef_corals.py             (always starts from the saved originals)
#     python3 Tools/fix_reef_corals.py --restore
import json, os, shutil, sys
import numpy as np
from PIL import Image

Image.MAX_IMAGE_PIXELS = None
NAMES = {0: '0_0', 1: '1_0', 2: 'L_0', 3: '2_0'}
KEEP = 'Tools/originals/'
REACH = 90                      # the furthest a coral is carried down, in pixels
ALL_COLUMNS = ('tube', 'pillar', 'brain')

def dark(c):                    # the coral's outline colour
    return int(c[0]) < 40 and int(c[1]) < 60 and int(c[2]) < 85

def complete(decor, rock, spot):
    H, W = decor.shape[:2]
    x0, x1 = max(0, spot['px'] - 8), min(W, spot['px'] + spot['pw'] + 8)
    top, bottom = max(0, H - spot['py'] - spot['ph'] - 10), min(H, H - spot['py'] + 20)
    solid = decor[..., 3] > 60
    ground = rock[..., 3] > 128
    columns = {}
    for x in range(x0, x1):
        ys = np.flatnonzero(solid[top:bottom, x] & ~ground[top:bottom, x]) + top
        if len(ys): columns[x] = ys
    if not columns: return 0
    painted = 0
    added = np.zeros((H, W), bool)
    if spot['type'] not in ALL_COLUMNS:
        # A branching coral: only where it was sliced off (a bare coloured edge several pixels wide). A
        # branch hanging in the water still has its outline underneath, so it is left alone.
        bare = {x for x, ys in columns.items() if not dark(decor[ys[-1], x]) and not dark(decor[ys[-1] - 1, x])}
        wide = set()
        for x in bare:
            if all(x + k in bare for k in range(6)): wide.update(range(x, x + 6))
        columns = {x: columns[x] for x in wide}
    for x, ys in columns.items():
        low = ys[-1]
        below = np.flatnonzero(ground[low + 1:low + 1 + REACH, x])
        if len(below) == 0 or below[0] <= 0: continue                           # nothing under it, or already there
        end = low + 1 + below[0]
        # Start from the last coloured pixel (a closing outline along the bottom is painted over).
        y = low
        while y > low - 7 and y > 0 and solid[y, x] and dark(decor[y, x]): y -= 1
        if solid[y, x] and not dark(decor[y, x]): start, colour = y + 1, decor[y, x].copy()
        else: start, colour = low + 1, decor[low, x].copy()
        colour[3] = 255
        decor[start:end, x] = colour
        added[start:end, x] = True
        painted += end - start
    if spot['type'] not in ALL_COLUMNS and painted:
        # Draw the outline down the sides of what was added.
        edge = np.array([20, 36, 58, 255], np.uint8)
        open_water = ~(decor[..., 3] > 60) & ~ground
        beside = np.zeros((H, W), bool)
        for step in range(1, 5):
            beside |= np.roll(open_water, step, 1) | np.roll(open_water, -step, 1)
        decor[added & beside] = edge
        # and close any thin dark slot left between two added stretches
        for x in range(x0 + 1, x1 - 1):
            gap = ~added[:, x] & ~(decor[:, x, 3] > 60) & ~ground[:, x] & added[:, x - 1] & added[:, x + 1]
            decor[gap, x] = edge
    return painted

def main(restore):
    spots = json.load(open('Assets/Resources/ReefCorals.json'))['spots']
    for tile, name in NAMES.items():
        path = f'Assets/ReefMaze/ReefMaze_Decor_{name}.png'
        saved = KEEP + path
        if restore:
            if os.path.exists(saved): shutil.copyfile(saved, path)
            continue
        if not os.path.exists(saved):
            os.makedirs(os.path.dirname(saved), exist_ok=True); shutil.copyfile(path, saved)
        decor = np.array(Image.open(saved).convert('RGBA'))
        rock = np.array(Image.open(f'Assets/ReefMaze/ReefMaze_Rock_{name}.png').convert('RGBA'))
        total = 0
        for i, s in enumerate(spots):
            if s.get('tile') != tile: continue
            n = complete(decor, rock, s); total += n
            if n: print(f'  coral {i} ({s["type"]}): {n} pixels added')
        Image.fromarray(decor).save(path)
        print(path, total)
    print('restored' if restore else 'done')

main('--restore' in sys.argv)
