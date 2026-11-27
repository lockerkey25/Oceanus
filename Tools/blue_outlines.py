# Turns black outlines in the art into the main character's blue (#2022BD).
# Run from the project folder (needs numpy and Pillow):
#     python3 Tools/blue_outlines.py             recolour (always starting from the saved originals)
#     python3 Tools/blue_outlines.py --restore   put the original black art back
# The originals are kept in Tools/originals/ the first time a file is touched.
#
# Only lines are recoloured: dark pixels joined to the shape's edge. Dark fills (a black bin bag) and
# separate dots (eyes) stay as they are.
import glob, os, shutil, sys
import numpy as np
from PIL import Image, ImageFilter

BLUE = np.array([32, 34, 189], float)
KEEP = 'Tools/originals/'

# (pattern, how dark counts as outline, options)
ART = [
    ('Assets/Corals/*.png', 62, {}),
    ('Assets/seaweed.png', 45, {'all': True}),                    # no eyes or fills: every dark line
    ('Assets/Resources/Food/seaweed*.png', 45, {'all': True}),
    ('Assets/trash1.png', 82, {}), ('Assets/Resources/Oceanus/trash_0.png', 82, {}),
    ('Assets/trash3.png', 24, {}), ('Assets/Resources/Oceanus/trash_2.png', 24, {}),      # a black bag: only its line
    ('Assets/trash2.png', 45, {'all': True}), ('Assets/Resources/Oceanus/trash_1.png', 45, {'all': True}),
    ('Assets/trash4.png', 45, {}), ('Assets/Resources/Oceanus/trash_3.png', 45, {}),
    ('Assets/npcfish[12].png', 66, {}), ('Assets/Resources/Bird/npcfish[12].png', 66, {}),
    ('Assets/npcfish[34].png', 48, {}), ('Assets/Resources/Bird/npcfish[34].png', 48, {}),
    ('Assets/hp.png', 40, {}), ('Assets/Resources/Bird/hp.png', 40, {}),
    ('Assets/Resources/Goal/canister.png', 45, {'all': True}),
    ('Assets/Resources/Whale/whale.png', 30, {}),
    # (The GAME OVER title stays black: asked for.)
    ('Assets/Resources/Bird/bird_*.png', 40, {'inset': 2}),       # its black line sits inside a white rim
    ('Assets/Resources/Oceanus/phase2/oil_barrel.png', 24, {}),
]

def grow(mask, r):
    return np.array(Image.fromarray((mask * 255).astype(np.uint8)).filter(ImageFilter.MaxFilter(2 * r + 1))) > 0

def shrink(mask, r):
    return ~grow(~mask, r)

def line_width(dark, solid):
    """How thick the outline is drawn: from each dark pixel on the shape's edge, the shortest straight
    run of dark going into the shape."""
    h, w = dark.shape
    edge = dark & grow(~solid, 1)
    ys, xs = np.nonzero(edge)
    if len(ys) == 0: return 2
    step = max(1, len(ys) // 600)
    widths = []
    for y, x in zip(ys[::step], xs[::step]):
        best = 99
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            if not (0 <= y - dy < h and 0 <= x - dx < w) or solid[y - dy, x - dx]: continue   # only straight inwards
            n = 0
            while 0 <= y + dy * n < h and 0 <= x + dx * n < w and dark[y + dy * n, x + dx * n] and n < 60: n += 1
            best = min(best, n)
        if best < 99: widths.append(best)
    return max(1, int(np.percentile(widths, 60))) if widths else 2

def recolour(a, dark_below, options):
    rgb = a[..., :3].astype(float); alpha = a[..., 3]
    solid = alpha > 40
    dark = solid & (rgb.max(-1) < dark_below)
    if options.get('all'):
        take = dark
    else:
        inset = options.get('inset', 0)
        b = options.get('width') or (2 if inset else line_width(dark, solid))
        # Start from the dark pixels at the shape's edge, then follow the lines they join.
        edge = grow(~solid, int(round(b * 1.4)) + inset)
        edge |= np.pad(np.zeros((a.shape[0] - 2, a.shape[1] - 2), bool), 1, constant_values=True)
        line = dark & edge
        for _ in range(max(a.shape)):
            more = grow(line, 1) & dark
            if more.sum() == line.sum(): break
            line = more
        r = int(round(b * 0.8)) + 1
        thick = grow(shrink(dark, r), r) & dark                                                  # fills
        take = line & ~(thick & ~edge)
    out = a.copy()
    # The soft pixels beside a line (scaled art) lean towards blue by how dark they are.
    soft = solid & ~take & grow(take, 1) & (rgb.max(-1) < dark_below + 45)
    k = np.clip(1 - (rgb.max(-1) - dark_below) / 45.0, 0, 1)[..., None]
    out[..., :3][soft] = (rgb + (BLUE - rgb) * k * 0.7)[soft].astype(np.uint8)
    out[..., :3][take] = BLUE.astype(np.uint8)
    return out, int(take.sum())

def main(restore):
    total = 0
    for pattern, dark_below, options in ART:
        for path in sorted(glob.glob(pattern)):
            if path.endswith('_n.png'): continue
            saved = KEEP + path
            if restore:
                if os.path.exists(saved): shutil.copyfile(saved, path); total += 1
                continue
            if not os.path.exists(saved):
                os.makedirs(os.path.dirname(saved), exist_ok=True); shutil.copyfile(path, saved)
            image = np.array(Image.open(saved).convert('RGBA'))
            out, n = recolour(image, dark_below, options)
            if n: Image.fromarray(out).save(path)
            else: shutil.copyfile(saved, path)                   # nothing black in it: leave the file as it was
            total += 1
            print(f'{n:7d}  {path}')
    print(('restored ' if restore else 'recoloured ') + str(total) + ' files')

main('--restore' in sys.argv)
