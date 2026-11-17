"""Turn the black line-art net drawing into Oceanus pixel-art net sprites.

usage: python3 -I make_net.py <src.png> <out_dir> [target_px] [threshold]
Writes net.png (the drawn diamond ghost net) and net_panel.png (rotated 45 degrees
and cropped to an upright panel, for nets hanging from the surface) and net_seabed.png
(a low wide strip, for ghost nets lying on the sea floor).
"""
import sys
import numpy as np
from PIL import Image

ROPE_LIGHT = (240, 214, 150)
ROPE = (204, 160, 92)
ROPE_DARK = (150, 104, 52)
OUTLINE = (32, 34, 189)   # the game's saturated outline colour (#2022BD)


def shift(m, dx, dy):
    out = np.zeros_like(m)
    h, w = m.shape
    xs0, xs1 = max(0, dx), min(w, w + dx)
    ys0, ys1 = max(0, dy), min(h, h + dy)
    out[ys0:ys1, xs0:xs1] = m[ys0 - dy:ys1 - dy, xs0 - dx:xs1 - dx]
    return out


def render(alpha, target, thresh):
    """alpha: float 0..1 line coverage at full res. Returns an RGBA pixel-art image."""
    h, w = alpha.shape
    scale = target / max(w, h)
    tw, th = max(1, round(w * scale)), max(1, round(h * scale))
    cov = np.array(Image.fromarray((alpha * 255).astype(np.uint8)).resize((tw, th), Image.BOX)) / 255.0
    rope = cov > thresh
    # 1 px transparent margin so the outline never touches the edge
    rope = np.pad(rope, 2)
    cov = np.pad(cov, 2)
    outline = np.zeros_like(rope)
    for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (1, -1), (-1, 1), (-1, -1)):
        outline |= shift(rope, dx, dy)
    outline &= ~rope
    up = shift(rope, 0, 1)      # pixel above is rope
    down = shift(rope, 0, -1)   # pixel below is rope
    img = np.zeros(rope.shape + (4,), np.uint8)
    img[outline] = OUTLINE + (255,)
    img[rope] = ROPE + (255,)
    img[rope & ~up] = ROPE_LIGHT + (255,)          # lit top edge
    img[rope & ~down & up] = ROPE_DARK + (255,)    # shaded underside
    # trim empty borders, keep a 1 px margin
    ys, xs = np.where(img[..., 3] > 0)
    img = img[max(0, ys.min() - 1):ys.max() + 2, max(0, xs.min() - 1):xs.max() + 2]
    return Image.fromarray(img, "RGBA")


def main():
    src, out = sys.argv[1], sys.argv[2]
    target = int(sys.argv[3]) if len(sys.argv) > 3 else 132
    thresh = float(sys.argv[4]) if len(sys.argv) > 4 else 0.22
    a = np.array(Image.open(src).convert("RGBA")).astype(float)
    lum = a[..., :3].mean(-1)
    alpha = (a[..., 3] / 255.0) * np.clip((200 - lum) / 200, 0, 1)

    render(alpha, target, thresh).save(f"{out}/net.png")

    # Upright panel: rotate so the mesh rows run level, then crop the full middle.
    big = Image.fromarray((alpha * 255).astype(np.uint8)).rotate(-45, resample=Image.BICUBIC, expand=True)
    b = np.array(big) / 255.0
    h, w = b.shape
    cx, cy = w // 2, h // 2
    half = int(min(w, h) * 0.30)
    panel = b[cy - int(half * 1.15):cy + int(half * 1.15), cx - half:cx + half]
    render(panel, int(target * 1.15), thresh).save(f"{out}/net_panel.png")

    # Low wide strip for ghost nets lying on the seabed.
    strip = b[cy - int(half * 0.45):cy + int(half * 0.45), cx - int(half * 1.25):cx + int(half * 1.25)]
    render(strip, int(target * 1.2), thresh).save(f"{out}/net_seabed.png")


if __name__ == "__main__":
    main()
