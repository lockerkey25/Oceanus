#!/usr/bin/env python3
"""Cuts the turtle drawing into the game's frames (needs numpy and Pillow).

    python3 Tools/export_turtle.py <turtle_.psd>

The drawing has two folders: "swim animations" (frame folders, bottom to top) and "dash frame".
Writes Assets/Resources/Oceanus/turtle_swim_<n>.png and turtle_dash.png, all on the drawing's whole
canvas so they line up. An 8-bit RGB Photoshop file only.
"""
import os, struct, sys
import numpy as np
from PIL import Image

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'Assets', 'Resources', 'Oceanus')
data = open(sys.argv[1], 'rb').read()
at = 0


def read(fmt):
    global at
    v = struct.unpack_from('>' + fmt, data, at)
    at += struct.calcsize('>' + fmt)
    return v if len(v) > 1 else v[0]


def skip():
    global at
    n = read('I')
    at += n


assert data[:4] == b'8BPS', 'not a Photoshop file'
at = 12
read('H')
height, width, depth, mode = read('I'), read('I'), read('H'), read('H')
assert depth == 8 and mode == 3, 'needs 8-bit RGB'
skip(); skip()                      # colour data, resources
read('I'); read('I')
layers = []
for _ in range(abs(read('h'))):
    top, left, bottom, right = read('iiii')
    channels = [read('hI') for _ in range(read('H'))]
    at += 8
    read('BB'); flags = read('B'); at += 1
    extra = read('I'); end = at + extra
    skip(); skip()                  # mask, blending ranges
    n = read('B'); name = data[at:at + n].decode('latin1'); at += (n + 4 & ~3) - 1
    section = 0                     # 1, 2: a folder's header; 3: the marker under its contents
    while at + 12 <= end:
        key, n = data[at + 4:at + 8], struct.unpack_from('>I', data, at + 8)[0]
        if key == b'lsct':
            section = struct.unpack_from('>I', data, at + 12)[0]
        at += 12 + n + (n & 1)
    at = end
    layers.append(dict(name=name, box=(top, left, bottom, right), channels=channels, visible=not flags & 2, section=section))

for layer in layers:
    top, left, bottom, right = layer['box']
    h, w = bottom - top, right - left
    planes = {}
    for cid, length in layer['channels']:
        start = at
        compression = read('H')
        if cid >= -1 and h > 0 and w > 0:
            if compression == 0:
                plane = np.frombuffer(data, np.uint8, w * h, at).reshape(h, w)
            else:
                assert compression == 1, 'unsupported compression'
                counts = [read('H') for _ in range(h)]
                rows = []
                for count in counts:
                    q, row = at, bytearray()
                    while q < at + count:
                        k = struct.unpack_from('b', data, q)[0]; q += 1
                        if k >= 0:
                            row += data[q:q + k + 1]; q += k + 1
                        elif k != -128:
                            row += data[q:q + 1] * (1 - k); q += 1
                    at += count
                    rows.append(np.frombuffer(bytes(row[:w]), np.uint8))
                plane = np.stack(rows)
            planes[cid] = plane
        at = start + length
    picture = np.zeros((height, width, 4), np.uint8)
    if h > 0 and w > 0:
        rgba = np.dstack([planes[0], planes[1], planes[2], planes.get(-1, np.full((h, w), 255, np.uint8))])
        x0, y0, x1, y1 = max(0, left), max(0, top), min(width, right), min(height, bottom)
        picture[y0:y1, x0:x1] = rgba[y0 - top:y1 - top, x0 - left:x1 - left]
    layer['picture'] = Image.fromarray(picture, 'RGBA')

# Folders: layers are stored bottom to top; a marker opens a folder and its named header closes it.
stack = [[]]
folders = []
for layer in layers:
    if layer['section'] == 3:
        stack.append([])
    elif layer['section'] in (1, 2):
        inside = stack.pop()
        folders.append((layer['name'], inside))
        stack[-1].extend(inside)
    elif layer['visible']:
        stack[-1].append(layer)


def flatten(inside):
    canvas = Image.new('RGBA', (width, height), (0, 0, 0, 0))
    for layer in inside:
        canvas.alpha_composite(layer['picture'])
    return canvas


swim = [(n, i) for n, i in folders if n.lower().startswith('frame')]
swim.sort(key=lambda f: f[0])
dash = [(n, i) for n, i in folders if n.lower().startswith('dash')]
assert swim and dash, 'expected "frame N" folders and a "dash frame" folder, found ' + str([n for n, _ in folders])
for index, (name, inside) in enumerate(swim):
    flatten(inside).save(os.path.join(OUT, f'turtle_swim_{index}.png'))
    print(f'turtle_swim_{index}.png  <- {name}')
flatten(dash[0][1]).save(os.path.join(OUT, 'turtle_dash.png'))
print(f'turtle_dash.png  <- {dash[0][0]}  ({width} x {height})')
