# Game-like preview: deep backdrop, the chase/reef ocean art on top, rock, corals, water tint.
import sys, numpy as np
from PIL import Image
out = sys.argv[1]; ocean = sys.argv[2]
import json
PPU = json.load(open(f"{out}/ReefMaze_Colliders.json"))["ppu"]
X0, Y0, Y1 = -25.0, -22.0, 8.0
rock = np.array(Image.open(f"{out}/ReefMaze_Rock.png").convert("RGBA"), float)
dec = np.array(Image.open(f"{out}/ReefMaze_Decor.png").convert("RGBA"), float)
back = np.array(Image.open(f"{out}/ReefMaze_Back.png").convert("RGBA"), float)
H, W = rock.shape[:2]
canvas = np.zeros((H, W, 3)); canvas[:] = (150, 205, 235)              # sky
def row(y): return int(round((Y1 - y) * PPU))                          # image row (top-down)
canvas[H - back.shape[0]:] = back[..., :3]
# ocean art: 8.85 x 4.98 units per tile, top at y 3.15 (trimmed 0.04)
oc = Image.open(ocean).convert("RGB")
tw, th = int(8.85 * PPU), int(4.98 * PPU)
tile = np.array(oc.resize((tw, th), Image.NEAREST), float)
top = row(3.15)
for x0 in range(0, W, tw):
    w = min(tw, W - x0); canvas[top:top + th, x0:x0 + w] = tile[:, :w]
for layer in (rock, dec):
    a = layer[..., 3:4] / 255; canvas = canvas * (1 - a) + layer[..., :3] * a
tint = np.array([3, 83, 197]); canvas[top:] = canvas[top:] * 0.70 + tint * 0.30
Image.fromarray(canvas.astype(np.uint8)).resize((W * 32 // PPU, H * 32 // PPU), Image.NEAREST).save(f"{out}/preview_game.png")
