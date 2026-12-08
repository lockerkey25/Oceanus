# Draws Oceanus outside Unity the way the game does (rig_back, the face, and the hair locks from
# Resources/Oceanus/strands), at rest or with one lock swung. A port of the drawing half of
# Assets/Story/HairRopes.cs, used by make_tutorial_clips.py so the boss cards show her real hair.
# Positions are drawing pixels (640 x 360, from the top left); images are 1280 x 720.
# Keep it in step with HairRopes (joints, bindings, how a swept lock and its branch move).
import json, math
import numpy as np
from PIL import Image

R = 'Assets/Resources/Oceanus/'
JOINT, BINDS = 11.0, 6
BACK_TINT = (0.80, 0.81, 0.97)            # between OceanusRig's tints and what her lights add back
MID_TINT = (0.90, 0.91, 1.0)


def smooth(a, b, x):
    k = np.clip((x - a) / (b - a), 0, 1)
    return k * k * (3 - 2 * k)


def turn(v, a):
    c, s = math.cos(a), math.sin(a)
    return np.array([v[0] * c - v[1] * s, v[0] * s + v[1] * c])


def from_roots(p):
    return math.hypot(p[0] - 320, (p[1] - 150) * (1.65 if p[1] < 150 else 1.0))


class Rope:
    def __init__(self, d):
        self.d, self.name = d, d['name']
        self.swing, self.detach, self.glow, self.glow_color = 0.0, 0.0, 0.0, (1, 1, 1)
        self.parent, self.fork = None, 0
        path = np.array(d['chain'], float).reshape(-1, 2)
        joints, left = [path[0]], JOINT
        for k in range(1, len(path)):
            at = path[k - 1]
            length = np.linalg.norm(path[k] - at)
            while length >= left:
                at = at + (path[k] - at) / np.linalg.norm(path[k] - at) * left
                joints.append(at)
                length -= left
                left = JOINT
            left -= length
        self.rest = np.array(joints)
        n = len(joints)
        self.along = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(self.rest, axis=0), axis=1))])
        beyond = np.linalg.norm(path[-1] - path[-2])
        self.tuned = max(JOINT, self.along[-1] - max(0, beyond - 80))
        side = self.name.startswith('side_')
        if d['parent']:
            self.free = np.array([smooth(0, 60, s) for s in self.along])
        else:
            self.free = np.maximum.accumulate([smooth(90 if side else 62, 240 if side else 165, from_roots(p))
                                               for p in self.rest])
        self.normal = np.zeros((n, 2))
        for k in range(n):
            a = self.rest[min(n - 1, k + 1)] - self.rest[max(0, k - 1)]
            a = a / np.linalg.norm(a)
            self.normal[k] = (-a[1], a[0])
        v = np.array(d['verts'], float).reshape(-1, 2)
        self.points = np.stack([(d['x'] + v[:, 0]) * 0.5, (d['y'] + d['h'] - v[:, 1]) * 0.5], 1)
        self.uv = np.stack([v[:, 0], d['h'] - v[:, 1]], 1)
        self.tris = np.array(d['tris']).reshape(-1, 3)
        self.end = np.array([smooth(self.along[-1] - 60, self.along[-1] - 10, self.along[self.nearest(p)])
                             for p in self.points])
        self.art = np.array(Image.open(R + 'strands/' + self.name + '.png').convert('RGBA'))
        self.now, self.ang = self.rest.copy(), np.zeros(n)

    def nearest(self, p):
        return int(np.argmin(((self.rest - p) ** 2).sum(1)))

    def binding(self, p):                  # the joints near a point and their weights
        q = 1.0 / (((self.rest - p) ** 2).sum(1) + 40)
        w = q ** 3
        top = np.argsort(-w)[:BINDS]
        ws = w[top] - w[top].min() * 0.999
        return top, ws / ws.sum()


class Rig:
    def __init__(self):
        data = json.load(open(R + 'strands/strands.json'))['pieces']
        self.ropes = [Rope(d) for d in data]          # in the file's order: later ones lie on top
        for r in self.ropes:
            r.bind = []
            for v, p in enumerate(r.points):
                found = []
                for m in (-1, 0, 1):
                    other, share = r, 1.0
                    if m >= 0:
                        if r.d['near'][v * 2 + m] < 0:
                            continue
                        other, share = self.ropes[r.d['near'][v * 2 + m]], r.d['share'][v * 2 + m]
                    which, w = other.binding(p)
                    found += [(other, int(j), float(x) * share) for j, x in zip(which, w)]
                r.bind.append(found)
        for r in self.ropes:
            if r.d['parent']:
                r.parent = self.named(r.d['parent'])
                r.fork = r.parent.nearest(r.rest[0])
        self.place()

    def named(self, name):
        return next(r for r in self.ropes if r.name == name)

    def whole(self, name):                 # a lock and the branches growing from it
        lock = self.named(name)
        return [lock] + [r for r in self.ropes if r.parent is lock]

    def place(self):
        for r in sorted(self.ropes, key=lambda r: r.parent is not None):
            carried = 0.0
            now = r.rest.copy()
            if r.parent is not None:
                carried = r.parent.swing * float(smooth(0, 0.7, r.parent.free[r.fork]))
                now[0] = r.parent.now[r.fork] + turn(r.rest[0] - r.parent.rest[r.fork], carried)
            r.ang = np.array([carried + r.swing * float(smooth(0, 0.7, f)) for f in r.free])
            for i in range(1, len(r.rest)):
                now[i] = now[i - 1] + turn(r.rest[i] - r.rest[i - 1], r.ang[i])
            r.now = now

    # Swings a lock `degrees` counter-clockwise on screen, as HairRopes.Lock.Set does.
    def set(self, name, degrees, detach=1.0, glow=0.0, color=(1, 1, 1)):
        for r in self.ropes:
            r.swing, r.detach, r.glow = 0.0, 0.0, 0.0
        self.named(name).swing = -math.radians(degrees)
        for r in self.whole(name):
            r.detach, r.glow, r.glow_color = detach, glow, color
        self.place()

    def rest(self):
        for r in self.ropes:
            r.swing, r.detach, r.glow = 0.0, 0.0, 0.0
        self.place()

    def info(self, name):                  # (root, the way it hangs in degrees, length), as HairRopes.Lock
        r = self.named(name)
        j = 0
        while j < len(r.rest) - 1 and r.along[j] < r.tuned * 0.66:
            j += 1
        d = r.rest[j] - r.rest[0]
        return r.rest[2], math.degrees(math.atan2(-d[1], d[0])), float(np.linalg.norm(r.rest[-4] - r.rest[0]))

    def follow(self, name, art):           # where a drawing point on a lock is now
        r = self.named(name)
        which, w = r.binding(np.array(art, float))
        return sum(x * (r.now[j] + turn(np.array(art, float) - r.rest[j], r.ang[j])) for j, x in zip(which, w))

    def deform(self, r):
        out = np.zeros((len(r.points), 2))
        for v, p in enumerate(r.points):
            at, total = np.zeros(2), 0.0
            thin = r.detach * r.end[v] * 0.94
            for m, j, w in r.bind[v]:
                if m is not r and m is not r.parent and m.parent is not r:
                    w *= 1 - max(r.detach, m.detach)
                if w <= 0:
                    continue
                o = p - m.rest[j]
                if thin > 0:
                    o = o - m.normal[j] * (float(o @ m.normal[j]) * thin)
                at += w * (m.now[j] + turn(o, m.ang[j]))
                total += w
            out[v] = at / total
        return out

    def paint(self, canvas, r, tint):      # one lock over a premultiplied float canvas
        pos, art = self.deform(r) * 2, r.art
        h, w = canvas.shape[:2]
        ah, aw = art.shape[:2]
        colour = np.array(tint) * ((1 - r.glow) + r.glow * np.array(r.glow_color))
        for t in r.tris:
            a, u = pos[t], r.uv[t]
            x0, y0 = np.maximum(np.floor(a.min(0)).astype(int), 0)
            x1, y1 = np.minimum(np.ceil(a.max(0)).astype(int), (w, h))
            den = (a[1, 1] - a[2, 1]) * (a[0, 0] - a[2, 0]) + (a[2, 0] - a[1, 0]) * (a[0, 1] - a[2, 1])
            if x1 <= x0 or y1 <= y0 or abs(den) < 1e-9:
                continue
            ys, xs = np.mgrid[y0:y1, x0:x1]
            px, py = xs + 0.5 - a[2, 0], ys + 0.5 - a[2, 1]
            l0 = ((a[1, 1] - a[2, 1]) * px + (a[2, 0] - a[1, 0]) * py) / den
            l1 = ((a[2, 1] - a[0, 1]) * px + (a[0, 0] - a[2, 0]) * py) / den
            l2 = 1 - l0 - l1
            inside = (l0 >= -1e-6) & (l1 >= -1e-6) & (l2 >= -1e-6)
            if not inside.any():
                continue
            tx = np.clip((l0 * u[0, 0] + l1 * u[1, 0] + l2 * u[2, 0])[inside].astype(int), 0, aw - 1)
            ty = np.clip((l0 * u[0, 1] + l1 * u[1, 1] + l2 * u[2, 1])[inside].astype(int), 0, ah - 1)
            src = art[ty, tx].astype(float)
            alpha = src[:, 3:] / 255
            over = np.concatenate([src[:, :3] * colour * alpha, alpha * 255], 1)
            canvas[ys[inside], xs[inside]] = over + canvas[ys[inside], xs[inside]] * (1 - alpha)

    @staticmethod
    def image(canvas):
        alpha = canvas[..., 3:]
        rgb = np.where(alpha > 0, canvas[..., :3] * 255 / np.maximum(alpha, 1e-6), 0)
        return Image.fromarray(np.clip(np.concatenate([rgb, alpha], 2) + 0.5, 0, 255).astype(np.uint8))

    def locks(self, names):                # just these locks, on clear
        canvas = np.zeros((720, 1280, 4))
        for r in self.ropes:
            if r.name in names:
                self.paint(canvas, r, MID_TINT if r.d['depth'] < 3 else (1, 1, 1))
        return self.image(canvas)

    def picture(self, without=()):         # all of her, over the deep, leaving out some locks
        base = Image.new('RGBA', (1280, 720), (20, 10, 60, 255))
        back = np.array(Image.open(R + 'rig_back.png').convert('RGBA')).astype(float)
        back[..., :3] *= BACK_TINT
        base.alpha_composite(Image.fromarray(back.astype(np.uint8)))
        for depth in (1, 3):
            canvas = np.zeros((720, 1280, 4))
            for r in sorted((r for r in self.ropes if r.d['depth'] == depth), key=lambda r: r.detach > 0):
                if r.name not in without:
                    self.paint(canvas, r, MID_TINT if depth < 3 else (1, 1, 1))
            base.alpha_composite(self.image(canvas))
            if depth == 1:
                base.alpha_composite(Image.open(R + 'rig_face.png').convert('RGBA'))
        return base
