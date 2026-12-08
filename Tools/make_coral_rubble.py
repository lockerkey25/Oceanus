# Bakes the white rubble heap each Reef coral leaves behind when it dies.
# Output: Assets/Resources/CoralRubble/*.bytes (PNG data), made from the coral's own art:
#   shelter.bytes            the hiding coral (shelter.png), one picture cell per 4 source pixels
#   t<tile>_<px>_<py>.bytes  one per coral painted on the map, same size as its entry in ReefCorals.json
# Run from the project root after moving or adding corals:  python3 -I Tools/make_coral_rubble.py [preview.png]
import json, sys, numpy as np
from PIL import Image, ImageDraw, ImageFont

TILES = ["ReefMaze_Decor_0_0", "ReefMaze_Decor_1_0", "ReefMaze_Decor_L_0", "ReefMaze_Decor_2_0"]
SHELTER_SLICE = (39, 392 - 44 - 309, 39 + 314, 392 - 44)     # the "shelter_0" slice, from the top left
OUT = "Assets/Resources/CoralRubble/"
BONE = np.array([(84, 98, 128), (138, 154, 180), (184, 196, 212), (220, 227, 232), (244, 246, 242)])

def bleach(a):
    out = a.copy(); on = a[..., 3] > 60
    l = a[..., 0] * 0.3 + a[..., 1] * 0.59 + a[..., 2] * 0.11
    lo, hi = np.percentile(l[on], 4), np.percentile(l[on], 96)
    t = np.clip((l - lo) / max(1, hi - lo), 0, 1)
    out[..., :3] = BONE[np.digitize(t, [0.14, 0.36, 0.62, 0.86])]
    out[..., 3] = np.where(on, 255, 0)
    return out

def outline(a):
    on = a[..., 3] > 0; p = np.pad(on, 1)
    edge = on & ~(p[:-2, 1:-1] & p[2:, 1:-1] & p[1:-1, :-2] & p[1:-1, 2:])
    a[edge, :3] = (a[edge, :3] * 0.45 + np.array((60, 74, 108)) * 0.55).astype(np.uint8)
    return a

def paste(c, a, x, y):
    for j in range(a.shape[0]):
        for i in range(a.shape[1]):
            if a[j, i, 3] > 0 and 0 <= y + j < c.shape[0] and 0 <= x + i < c.shape[1]:
                c[y + j, x + i] = a[j, i]

def rubble(a, seed):
    rng = np.random.default_rng(seed)
    w = bleach(a); h, wd = w.shape[:2]
    c = np.zeros((h, wd, 4), np.uint8)
    ys, xs = np.nonzero(w[..., 3])
    stump = w[int(h * 0.84):].copy()                    # the foot of the coral is still standing
    paste(c, outline(stump), 0, h - stump.shape[0])
    biggest = max(6, wd // 7)
    count = max(34, wd * h // 100)
    rise = h * 0.24
    for _ in range(count):
        k = rng.integers(len(ys)); pw = rng.integers(4, biggest + 1); ph = max(2, pw // 2 + rng.integers(-1, 2))
        piece = w[max(0, ys[k] - ph // 2):ys[k] + ph // 2 + 1, max(0, xs[k] - pw // 2):xs[k] + pw // 2 + 1].copy()
        if piece.shape[0] > piece.shape[1]: piece = np.rot90(piece).copy()
        if rng.random() < 0.5: piece = piece[:, ::-1].copy()
        if (piece[..., 3] > 0).sum() < 4: continue
        piece = outline(piece)
        x = int(rng.triangular(1, wd / 2, wd - 1)) - piece.shape[1] // 2
        x = min(max(x, 0), max(0, wd - piece.shape[1]))
        near = max(0, 1 - abs(x + piece.shape[1] / 2 - wd / 2) / (wd / 2))
        paste(c, piece, x, h - piece.shape[0] - int(near * rise * rng.random()))
    return c

def save(a, name):
    Image.fromarray(a).save(OUT + name + ".bytes", format="PNG")

def main():
    shelter = Image.open("Assets/shelter.png").convert("RGBA").crop(SHELTER_SLICE)
    shelter = np.array(shelter.resize((shelter.width // 4, shelter.height // 4), Image.NEAREST))
    heap = rubble(shelter, 7); save(heap, "shelter")
    shown = {"seaweed garden": (shelter, heap)}
    for s in json.load(open("Assets/Resources/ReefCorals.json"))["spots"]:
        if s["tile"] < 0: continue
        tile = Image.open("Assets/ReefMaze/" + TILES[s["tile"]] + ".png").convert("RGBA")
        art = np.array(tile.crop((s["px"], tile.height - s["py"] - s["ph"], s["px"] + s["pw"], tile.height - s["py"])))
        heap = rubble(art, s["px"] * 31 + s["py"])
        save(heap, "t%d_%d_%d" % (s["tile"], s["px"], s["py"]))
        shown.setdefault(s["type"], (art, heap))
    if len(sys.argv) > 1: preview(shown, sys.argv[1])

def preview(shown, path):
    Z, cw, head = 3, 360, 50
    heights = [a.shape[0] * Z + 50 for a, _ in shown.values()]
    sheet = Image.new("RGB", (cw * 2 + 200, head + sum(heights)), (14, 36, 74))
    d = ImageDraw.Draw(sheet); f = ImageFont.load_default(size=22)
    for i, n in enumerate(["ALIVE", "DEAD"]): d.text((200 + i * cw + cw // 2, 24), n, font=f, fill=(235, 240, 250), anchor="mm")
    y = head
    for row, (name, pair) in enumerate(shown.items()):
        ground = y + heights[row] - 18
        d.rectangle([0, ground, sheet.width, ground + 8], fill=(46, 64, 100))
        d.text((12, ground - 26), name, font=f, fill=(150, 176, 216))
        for i, a in enumerate(pair):
            im = Image.fromarray(a).resize((a.shape[1] * Z, a.shape[0] * Z), Image.NEAREST)
            sheet.paste(im, (200 + i * cw + (cw - im.width) // 2, ground - im.height + 2), im)
        y += heights[row]
    sheet.save(path)

main()
