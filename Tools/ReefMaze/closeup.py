# close-up at the map's own pixels (1 map pixel = 1 fish pixel), shown 3x
import sys, numpy as np
from PIL import Image
out, cxw, cyw = sys.argv[1], float(sys.argv[2]), float(sys.argv[3])
fish_at = [tuple(map(float, p.split(','))) for p in sys.argv[4:]]
PPU, X0, Y1 = 60, -25.0, 8.0
rock = Image.open(f'{out}/ReefMaze_Rock.png').convert('RGBA'); dec = Image.open(f'{out}/ReefMaze_Decor.png').convert('RGBA')
back = Image.open(f'{out}/ReefMaze_Back.png').convert('RGBA'); W, H = rock.size
canvas = Image.new('RGBA', (W, H), (150, 205, 235, 255)); canvas.alpha_composite(back, (0, H - back.height))
oc = Image.open('/mnt/user-data/uploads/Oceanus/Assets/background.jpg').convert('RGBA')
tw, th = int(8.85 * PPU), int(4.98 * PPU); tile = oc.resize((tw, th), Image.NEAREST); top = int((Y1 - 3.15) * PPU)
for x0 in range(0, W, tw): canvas.alpha_composite(tile, (x0, top))
canvas.alpha_composite(rock); canvas.alpha_composite(dec)
fish = Image.open('/mnt/user-data/uploads/Oceanus/Assets/fish1.png').convert('RGBA')
P = lambda x, y: (int((x - X0) * PPU), int((Y1 - y) * PPU))
for x, y in fish_at:
    px, py = P(x, y); canvas.alpha_composite(fish, (px - 16, py - 13))
arr = np.array(canvas).astype(float); arr[top:, :, :3] = arr[top:, :, :3] * 0.7 + np.array([3, 83, 197]) * 0.3
canvas = Image.fromarray(arr.astype(np.uint8))
cx, cy = P(cxw, cyw); w, h = 400, 240
canvas.crop((cx - w // 2, cy - h // 2, cx + w // 2, cy + h // 2)).resize((w * 3, h * 3), Image.NEAREST).save(f'{out}/closeup.png')
