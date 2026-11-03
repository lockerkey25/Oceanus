# Assemble the tiles like Unity will, add the ocean art and fish, save a full preview and close-ups.
import sys, json, numpy as np
from PIL import Image
out = sys.argv[1]
d = json.load(open(f'{out}/ReefMaze_Colliders.json')); PPU = d['ppu']; X0, Y0 = d['originX'], d['originY']
Y1 = d['worldTop']; W = int(round((d['worldRight'] - X0) * PPU)); H = int(round((Y1 - Y0) * PPU))
canvas = Image.new('RGBA', (W, H), (150, 205, 235, 255))
def put(tiles):
    for t in tiles:
        im = Image.open(f"{out}/{t['file']}").convert('RGBA')
        canvas.alpha_composite(im, (int(round((t['x'] - X0) * PPU)), int(round((Y1 - t['y']) * PPU)) - im.height))
put(d['backTiles'])
oc = Image.open('/mnt/user-data/uploads/Oceanus/Assets/background.jpg').convert('RGBA')
tw, th = int(8.85 * PPU), int(4.98 * PPU); tile = oc.resize((tw, th), Image.NEAREST); top = int((Y1 - 3.15) * PPU)
for x0 in range(0, W, tw): canvas.alpha_composite(tile, (x0, top))
put(d['rockTiles']); put(d['decorTiles'])
fish = Image.open('/mnt/user-data/uploads/Oceanus/Assets/fish1.png').convert('RGBA')
P = lambda x, y: (int((x - X0) * PPU), int((Y1 - y) * PPU))
spots = [tuple(map(float, s.split(','))) for s in sys.argv[2:]] or [(-20.9, 1.5)]
for x, y in spots:
    px_, py_ = P(x, y); canvas.alpha_composite(fish, (px_ - 16, py_ - 13))
arr = np.array(canvas).astype(float); arr[top:, :, :3] = arr[top:, :, :3] * 0.7 + np.array([3, 83, 197]) * 0.3
canvas = Image.fromarray(arr.astype(np.uint8))
canvas.resize((W * 16 // PPU, H * 16 // PPU), Image.LANCZOS).save(f'{out}/preview_full.png')
for i, (x, y) in enumerate(spots[:3]):   # 1 map pixel = 1 fish pixel, shown 2x
    cx, cy = P(x, y); w, h = 640, 360
    canvas.crop((cx - w // 2, cy - h // 2, cx + w // 2, cy + h // 2)).resize((w * 2, h * 2), Image.NEAREST).save(f'{out}/closeup_{i}.png')
