"""Bakes the looping clips the visual tutorial cards play (ClipCard.cs), drawn from the game's own art.

Run from the project root:   python3 -I Tools/make_tutorial_clips.py [--preview DIR] [sheet ...]
For each sheet it writes Assets/Resources/Tutorials/<sheet>.bytes (a PNG of 288x162 frames, left to right,
top to bottom) and <sheet>_info.json (the sheet's shape, speed and the frames each key is down).
Card titles and captions are in Assets/Resources/Tutorials/cards.json; edit them there, no re-bake needed.
--preview writes <card>.gif into DIR for each card: the whole card as the game lays it out.
"""
import json, math, os, random, sys
from PIL import Image, ImageChops, ImageDraw, ImageFont

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))   # (python3 -I leaves it out)
from oceanus_rig_draw import Rig

R = "Assets/"
OUT = R + "Resources/Tutorials/"
W, H = 288, 162
COLS = 7
INK = (32, 34, 189)
DANGER = (237, 77, 115)
GOLD = (255, 214, 90)
KARMA = (255, 219, 82)
HURT, HEAL, SHIELD = (255, 56, 51), (89, 242, 89), (115, 204, 255)


# ------------------------------------------------------------------ helpers

def load(p):
    return Image.open(R + p).convert("RGBA")


def cut(p, x, y, w, h):                      # a Unity slice rect (from the bottom left)
    im = load(p)
    return im.crop((x, im.height - y - h, x + w, im.height - y))


def trim(im):
    return im.crop(im.getbbox())


def small(im, h):
    return im.resize((max(1, round(im.width * h / im.height)), h), Image.BOX)


def wide(im, w):
    return im.resize((w, max(1, round(im.height * w / im.width))), Image.BOX)


def flip(im):
    return im.transpose(Image.FLIP_LEFT_RIGHT)


def font(name, size):
    return ImageFont.truetype(R + "Resources/Fonts/" + name + ".ttf", size)


def put(c, im, x, y, alpha=1.0, angle=0):    # centred on x, y; may hang off the edges
    if alpha <= 0:
        return
    if angle:
        im = im.rotate(angle, Image.NEAREST, expand=True)
    if alpha < 1:
        im = im.copy()
        im.putalpha(im.getchannel("A").point(lambda v: int(v * alpha)))
    left, top = int(round(x - im.width / 2)), int(round(y - im.height / 2))
    cl, ct = max(0, -left), max(0, -top)
    cr, cb = min(im.width, c.width - left), min(im.height, c.height - top)
    if cr > cl and cb > ct:
        c.alpha_composite(im.crop((cl, ct, cr, cb)), (left + cl, top + ct))


def tint(im, rgb, k):                        # multiplied toward rgb by k
    r, g, b, a = im.split()
    out = []
    for ch, v in zip((r, g, b), rgb):
        out.append(ch.point(lambda p, v=v: int(p * (1 - k) + p * v / 255 * k)))
    return Image.merge("RGBA", out + [a])


def ease(t):
    t = min(max(t, 0), 1)
    return t * t * (3 - 2 * t)


def lerp(a, b, t):
    return a + (b - a) * t


def track(t, points):                        # eased path through (time, x, y) points
    if t <= points[0][0]:
        return points[0][1], points[0][2]
    for (t0, x0, y0), (t1, x1, y1) in zip(points, points[1:]):
        if t < t1:
            k = ease((t - t0) / (t1 - t0))
            return lerp(x0, x1, k), lerp(y0, y1, k)
    return points[-1][1], points[-1][2]


def word(c, text, x, y, color, size=8, name="PressStart2P", edge=INK):
    d = ImageDraw.Draw(c)
    d.fontmode = "1"
    f = font(name, size)
    for dx in (-1, 0, 1):
        for dy in (-1, 0, 1):
            if dx or dy:
                d.text((x + dx, y + dy), text, font=f, fill=edge, anchor="mm")
    d.text((x, y), text, font=f, fill=color, anchor="mm")


def popup(c, k, text, x, y, color, size=8, name="PressStart2P", life=1.0):   # the game's rising popup word
    if 0 <= k < life:
        grow = 1 + 0.5 * max(0, 1 - k / 0.12)
        word(c, text, x, y - k * 14, color, int(round(size * grow)), name)


def flash(c, k, color, strength, length):
    if 0 <= k < length:
        c.alpha_composite(Image.new("RGBA", c.size, color + (int(strength * (1 - k / length)),)))


def shake(c, k, length, size, t):
    if 0 <= k < length:
        a = int(round(size * (1 - k / length)))
        if a:
            dx = a if int(t * 40) % 2 else -a
            out = c.copy()
            out.alpha_composite(c.transform(c.size, Image.AFFINE, (1, 0, dx, 0, 1, 0)))
            return out
    return c


def vignette(c, strength):                   # red screen edges, as when something hunts you
    if strength <= 0:
        return
    edge = Image.new("L", (W, H), 0)
    d = ImageDraw.Draw(edge)
    for i in range(18):
        d.rectangle([i, i, W - 1 - i, H - 1 - i], outline=int(150 * strength * (1 - i / 18) ** 2))
    red = Image.new("RGBA", (W, H), (217, 0, 13, 0))
    red.putalpha(edge)
    c.alpha_composite(red)


def gradient(top, bottom):
    bg = Image.new("RGBA", (W, H))
    d = ImageDraw.Draw(bg)
    for y in range(H):
        k = y / H
        d.line([(0, y), (W, y)], fill=tuple(int(lerp(a, b, k)) for a, b in zip(top, bottom)) + (255,))
    return bg


def rays(bg, alpha=16):
    layer = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    for x, w in ((30, 16), (98, 8), (196, 22), (252, 10)):
        d.polygon([(x, 0), (x + w, 0), (x + w - 34, 125), (x - 34, 125)], fill=(170, 220, 255, alpha))
    bg.alpha_composite(layer)
    return bg


class Art:
    """The sprites, loaded once."""
    def __init__(self):
        self.mc = cut("fish1.png", 3, 3, 27, 20)                     # the player art faces right already
        self.mcd = cut("Resources/Fish/fish_dash.png", 1, 4, 29, 17)
        self.f1 = flip(small(cut("Resources/Bird/npcfish1.png", 98, 100, 673, 328), 17))   # these face left
        self.f3 = flip(small(cut("Resources/Bird/npcfish3.png", 128, 106, 533, 311), 18))
        self.hunter = flip(wide(trim(load("npcfish2.png")), 52))     # turned to face right; flip() it back to go left
        panel = trim(load("Resources/Nets/net_panel.png"))
        self.panel = panel.resize((76, 104), Image.NEAREST)          # the Reef's net
        self.net = wide(trim(load("Resources/Nets/net.png")), 74)    # the chase's net
        self.seaweed = wide(cut("seaweed.png", 98, 127, 353, 257), 38)
        self.trash = small(cut("trash1.png", 66, 28, 225, 315), 34)
        self.sharks = [wide(load("Chase/shark_idle_1.png"), 124), wide(load("Chase/shark_idle_2.png"), 124)]
        self.bite = wide(load("Chase/shark_bite.png"), 124)
        self.coral = wide(cut("shelter.png", 39, 44, 314, 309), 82)
        self.rubble = wide(trim(load("Resources/CoralRubble/shelter.bytes")), 70)
        self.hp = [wide(cut("hp.png", 5, y, 215, 60), 76) for y in (367, 294, 222, 149)]

        ground = load("Chase/ground_strip.png")
        self.ground = ground.resize((430, 90), Image.BOX)
        self.chase = rays(gradient((60, 104, 152), (38, 66, 112)), 14)
        reef = rays(gradient((24, 128, 172), (12, 88, 138)))
        reef.alpha_composite(load("ReefMaze/ReefMaze_Rock_0_0.png").crop((20, 668, 20 + W, 668 + H)))
        self.reef = reef

        rows = ["..#######..", ".#WWWWWWW#.", "#WWWWRWWWW#", "#WWWWRWWWW#", "#WWWWRWWWW#", "#WWWWRWWWW#",
                "#WWWWWWWWW#", "#WWWWRWWWW#", ".#WWWWWWW#.", "..###W###..", ".....#....."]
        self.help = Image.new("RGBA", (11, 11))
        for y, row in enumerate(rows):
            for x, ch in enumerate(row):
                if ch != ".":
                    self.help.putpixel((x, y), {"#": INK + (255,), "W": (255, 255, 255, 255), "R": (229, 50, 50, 255)}[ch])

    def sea(self, t, scroll=60):             # the chase's water with its floor going by
        c = self.chase.copy()
        off = int(t * scroll) % self.ground.width
        for x in range(-off, W, self.ground.width):
            put(c, self.ground, x + self.ground.width / 2, H - 28 + self.ground.height / 2)
        return c


def swim(c, art, t, x, y, left=False, alpha=1.0):
    im = flip(art.mc) if left else art.mc
    put(c, im, x, y, alpha, angle=math.sin(t * 10) * 4)


class Dash:
    """A dash along pos(t) between two times: after-images and bubbles behind the fish."""
    def __init__(self, pos, start, end, seed=1):
        rnd = random.Random(seed)
        self.pos, self.start, self.end = pos, start, end
        self.bubbles = [(rnd.random(), rnd.uniform(-6, 6), rnd.uniform(-4, 4)) for _ in range(34)]

    def active(self, t):
        return self.start <= t < self.end

    def draw(self, c, art, t):
        mx = self.pos(t)[0]
        if self.start <= t < self.end + 0.13:
            for g in (3, 2, 1):
                gx, gy = self.pos(max(self.start, t - g * 0.035))
                if gx < mx - 3:
                    put(c, art.mcd, gx, gy, 0.18 * (4 - g) * min(1, (self.end + 0.13 - t) / 0.2))
        self.draw_bubbles(c, t)

    def draw_bubbles(self, c, t):
        d = ImageDraw.Draw(c)
        for born, dx, dy in self.bubbles:
            b = self.start + born * (self.end - self.start)
            a = t - b
            if 0 < a < 0.7:
                bx, by = self.pos(b)
                bx += dx - 10
                by += dy - a * 16
                d.ellipse([bx, by, bx + 2, by + 2], outline=(205, 240, 255, int(220 * (1 - a / 0.7))))


class Bits:
    """Rope, crumbs: small squares thrown out from a point, sinking and fading."""
    def __init__(self, seed, count, color, reach=(60, 44), life=0.55):
        rnd = random.Random(seed)
        self.bits = [(rnd.uniform(-1, 1), rnd.uniform(-1, 1), rnd.choice([1, 2])) for _ in range(count)]
        self.color, self.reach, self.life = color, reach, life

    def draw(self, c, k, x, y):
        if not 0 <= k < self.life:
            return
        d = ImageDraw.Draw(c, "RGBA")
        for dx, dy, size in self.bits:
            px = int(x + dx * self.reach[0] * ease(k / self.life))
            py = int(y + dy * self.reach[1] * ease(k / self.life) + 40 * k * k)
            d.rectangle([px, py, px + size - 1, py + size - 1], fill=self.color + (int(255 * (1 - k / self.life)),))


def torn_net(c, net, k, x, y):               # the two halves of a ripped net flying apart
    fade = max(0, 1 - k / 0.8)
    if fade <= 0:
        return
    half = net.height // 2
    top, low = net.crop((0, 0, net.width, half)), net.crop((0, half, net.width, net.height))
    put(c, top, x + k * 14, y - net.height / 2 + half / 2 - k * 62, fade, -k * 60)
    put(c, low, x + k * 10, y - net.height / 2 + half + low.height / 2 + k * 58, fade, k * 55)


def bar_and_key(c, x, y, fill, pulse):       # the game's break-free prompt over the fish
    d = ImageDraw.Draw(c, "RGBA")
    d.fontmode = "1"
    g = int(round(2 * pulse))
    kx0, ky0, kx1, ky1 = x - 25 - g, y - 27 - g, x + 25 + g, y - 12 + g
    d.rectangle([kx0, ky0, kx1, ky1], fill=(199, 214, 230, 255))
    d.rectangle([kx0 + 2, ky0 + 2, kx1 - 2, ky1 - 2], fill=(77, 89, 107, 255) if pulse > 0.3 else (43, 51, 64, 255))
    d.text((x + 1, y - 19), "SPACE", font=font("PressStart2P", 8), fill=(242, 247, 255), anchor="mm")
    d.rectangle([x - 25, y - 9, x + 25, y - 4], fill=(8, 23, 48, 230))
    if fill > 0:
        d.rectangle([x - 24, y - 8, x - 24 + 48 * min(1, fill), y - 5], fill=(140, 217, 255, 255))


# ------------------------------------------------------------------ the clips
# A clip has a length (END, seconds), a frame rate, the times each key is down, and frame(t).

class Clip:
    FPS = 20
    KEYS = {}

    def __init__(self, art):
        self.art = art


class DashNet(Clip):
    name = "dash_net"
    END, DASH, HIT = 3.4, 1.2, 1.34
    KEYS = {"SPACE": [(1.18, 1.42)]}
    NETX, NETY = 170, 62

    def __init__(self, art):
        super().__init__(art)
        self.dash = Dash(self.mcpos, self.DASH, 1.62, 4)
        self.rope = Bits(4, 34, (226, 214, 178))

    def mcpos(self, t):
        DASH, HIT = self.DASH, self.HIT
        if t < DASH:
            return 26 + ease(t / DASH) * 92 + (t / DASH) * 10, 84 + math.sin(t * 7) * 2
        if t < HIT:
            return 128 + (t - DASH) / (HIT - DASH) * 44, 82
        if t < 1.62:
            return 172 + ease((t - HIT) / (1.62 - HIT)) * 50, 82
        return 222 + (t - 1.62) * 20, 82 + math.sin((t - 1.62) * 5) * 3

    def reward(self, c, k):
        popup(c, k, "BREAK!", self.NETX + 4, 26, GOLD, 22, "Jersey10-Regular", 0.8)

    def frame(self, t):
        art = self.art
        c = art.reef.copy()
        NETX, NETY, net = self.NETX, self.NETY, art.panel
        torn, k = t >= self.HIT, t - self.HIT
        trapped = [(art.f1, NETX - 2, NETY - 12, 0.0), (art.f3, NETX + 5, NETY + 44, 2.0)]
        if not torn:
            wob = math.sin(t * 2.4) * 1.2
            for im, x, y, ph in trapped:                 # behind the mesh, as in the game
                put(c, im, x + math.sin(t * 9 + ph) * 1.4, y + math.sin(t * 15 + ph) * 0.8, angle=math.sin(t * 12 + ph) * 10)
            put(c, net, NETX + wob, NETY + 16)
            put(c, art.help, NETX, NETY - 45 + math.sin(t * 4) * 1.5)
        else:
            torn_net(c, net, k, NETX, NETY + 16)
            for n, (im, x, y, ph) in enumerate(trapped):  # the freed fish dart out, then follow
                mx, my = self.mcpos(t)
                follow = ease((k - 0.35 - n * 0.12) / 0.9)
                tx, ty = mx - 30 - n * 20, 82 + (-13 if n == 0 else 13) + math.sin(t * 6 + ph) * 2
                sx, sy = x + ease(k / 0.35) * 10, y + (-10 if n == 0 else 8) * ease(k / 0.35)
                put(c, im, sx + (tx - sx) * follow, sy + (ty - sy) * follow, angle=math.sin(t * 14 + ph) * 5)
            self.rope.draw(c, k, NETX, 82)
        mx, my = self.mcpos(t)
        self.dash.draw(c, art, t)
        if self.dash.active(t):
            put(c, art.mcd, mx, my)
        else:
            swim(c, art, t, mx, my)
        flash(c, k, (255, 255, 255), 70, 0.09)
        c = shake(c, k, 0.2, 3, t)
        self.reward(c, k)
        return c


class Karma(DashNet):
    name = "karma"
    END = 4.2

    def reward(self, c, k):
        popup(c, k, "BREAK!", self.NETX + 4, 30, GOLD, 22, "Jersey10-Regular", 0.7)
        popup(c, k - 0.55, "+2 KARMA", self.NETX, 44, KARMA, 12, life=2.0)
        if k > 0.55:                                     # a few glints around the words
            d = ImageDraw.Draw(c, "RGBA")
            for n in range(7):
                a = (k - 0.55 - n * 0.09) % 0.8
                x = self.NETX - 52 + (n * 37) % 104
                y = 44 - (k - 0.55) * 10 + (-1) ** n * 9 - a * 8
                if k - 0.55 > n * 0.09 and k < 2.4:
                    s = 2 if a < 0.4 else 1
                    d.line([x - s, y, x + s, y], fill=KARMA + (230,))
                    d.line([x, y - s, x, y + s], fill=KARMA + (230,))


class FoodTrash(Clip):
    name = "food_trash"
    END = 5.0
    EAT, HIT = 1.4, 3.4
    MX = 92

    def frame(self, t):
        art = self.art
        c = art.sea(t)
        mx = self.MX
        _, my = track(t, [(0, mx, 82), (0.4, mx, 82), (1.2, mx, 58), (2.2, mx, 60), (3.2, mx, 98), (4.0, mx, 98), (4.8, mx, 82)])
        my += math.sin(t * 7) * 1.5
        sx = mx + 12 + (self.EAT - t) * 118
        if t < self.EAT:
            put(c, art.seaweed, sx, 56 + math.sin(t * 3) * 2)
        tx = mx + 12 + (self.HIT - t) * 118
        if t < self.HIT:
            put(c, art.trash, tx, 99, angle=t * 50)
        elif t < self.HIT + 0.6:
            k = t - self.HIT
            put(c, art.trash, mx + 14 - k * 60, 99 + k * 50, 1 - k / 0.6, t * 50 + k * 300)
        hurt = 0 <= t - self.HIT < 0.45
        if hurt and int(t * 18) % 2:
            put(c, tint(art.mc, (255, 80, 70), 0.9), mx, my)
        else:
            swim(c, art, t, mx, my)
        k = t - self.EAT
        if 0 <= k < 0.4:                                 # the bite
            d = ImageDraw.Draw(c, "RGBA")
            for n in range(8):
                a = n * math.pi / 4
                r = 8 + k * 40
                x, y = mx + 12 + math.cos(a) * r, my + math.sin(a) * r * 0.7
                d.rectangle([x, y, x + 1, y + 1], fill=HEAL + (int(255 * (1 - k / 0.4)),))
        c = shake(c, t - self.HIT, 0.3, 4, t)
        flash(c, t - self.HIT, (255, 40, 40), 90, 0.25)
        popup(c, t - self.EAT, "+15 SEAWEED", mx + 10, my - 20, HEAL, life=1.3)
        popup(c, t - self.HIT, "-15 TRASH", mx + 10, my - 20, HURT, life=1.3)
        level = 2                                        # the health bar: up a step, then down a step
        if t >= self.EAT:
            level = 1
        if t >= self.HIT:
            level = 2
        bar = art.hp[level]
        for when in (self.EAT, self.HIT):
            if 0 <= t - when < 0.3 and int((t - when) * 20) % 2 == 0:
                bar = art.hp[2 if level == 1 else 1]
        put(c, bar, 44, 16)
        return c


class DoubleDash(Clip):
    name = "double_dash"
    END = 3.8
    ONE, TWO = 1.1, 1.62
    KEYS = {"SPACE": [(1.08, 1.28), (1.60, 1.80)]}

    def __init__(self, art):
        super().__init__(art)
        self.first = Dash(self.mcpos, self.ONE, self.ONE + 0.3, 2)
        self.second = Dash(self.mcpos, self.TWO, self.TWO + 0.3, 3)

    def mcpos(self, t):
        x, y = track(t, [(0, 106, 74), (self.ONE, 118, 74), (self.ONE + 0.3, 174, 74), (self.TWO, 180, 74),
                         (self.TWO + 0.3, 238, 74), (3.8, 256, 74)])
        return x, y + (0 if self.first.active(t) or self.second.active(t) else math.sin(t * 8) * 1.5)

    def frame(self, t):
        art = self.art
        c = art.sea(t)
        sx, _ = track(t, [(0, 8, 76), (0.9, 40, 76), (1.35, 92, 76), (1.75, 104, 76), (3.8, 74, 76)])
        im = art.bite if 1.28 <= t < 1.8 else art.sharks[int(t * 5) % 2]
        put(c, im, sx, 77)
        self.first.draw(c, art, t)
        self.second.draw(c, art, t)
        mx, my = self.mcpos(t)
        if self.first.active(t) or self.second.active(t):
            put(c, art.mcd, mx, my)
        else:
            swim(c, art, t, mx, my)
        popup(c, t - self.ONE, "1", 150, 52, (255, 255, 255), 16, life=0.45)
        popup(c, t - self.TWO, "2", 212, 52, GOLD, 16, life=0.7)
        vignette(c, ease((t - 0.2) / 0.6) * (1 - ease((t - 2.0) / 0.8)))
        return c


class SharkX(Clip):
    name = "shark_x"
    END = 5.6
    KEYS = {"W": [(1.15, 1.6)], "S": [(3.65, 4.1)]}
    # two lunges: (the line appears, the strike starts, the jaws snap shut)
    LUNGES = [(0.5, 1.7, 1.95), (3.0, 4.2, 4.45)]
    AIMS = [(196, 96), (196, 46)]

    def mcpos(self, t):
        x, y = track(t, [(0, 196, 96), (1.15, 196, 96), (1.65, 196, 46), (3.65, 196, 46), (4.15, 196, 100), (5.6, 196, 96)])
        return x, y + math.sin(t * 7) * 1.2

    def sharkpos(self, t):
        return track(t, [(0, 46, 96), (1.7, 52, 96), (1.95, 142, 96), (2.2, 142, 96), (3.0, 46, 46),
                         (4.2, 52, 46), (4.45, 142, 46), (4.7, 142, 46), (5.6, 46, 90)])

    def frame(self, t):
        art = self.art
        c = art.sea(t)
        d = ImageDraw.Draw(c, "RGBA")
        for (warn, strike, snap), (ax, ay) in zip(self.LUNGES, self.AIMS):
            if warn <= t < strike + 0.14:
                left = strike - t
                on = math.sin((t - warn) * math.pi * 2 * lerp(3, 6, ease((t - warn) / 1.2))) > -0.2
                thick = 2
                if 0 <= left < 0.45:                     # the last three big flashes
                    f = ((0.45 - left) / 0.15) % 1
                    on, thick = f < 0.55, 4
                if t >= strike:
                    on = True
                if on:
                    x0 = self.sharkpos(min(t, strike))[0] + 64
                    x = x0
                    while x + 6 < ax - 8:
                        d.rectangle([x, ay - thick // 2, x + 5, ay + (thick - 1) // 2], fill=DANGER + (240,))
                        x += 10
                    s = 7 if thick > 2 else 5
                    for o in (0, 1):
                        d.line([ax - s, ay - s + o, ax + s, ay + s + o], fill=DANGER + (255,), width=2)
                        d.line([ax - s, ay + s + o, ax + s, ay - s + o], fill=DANGER + (255,), width=2)
        mx, my = self.mcpos(t)
        swim(c, art, t, mx, my)
        sx, sy = self.sharkpos(t)
        biting = any(strike <= t < snap + 0.3 for _, strike, snap in self.LUNGES)
        put(c, art.bite if biting else art.sharks[int(t * 5) % 2], sx, sy)
        for _, _, snap in self.LUNGES:
            c = shake(c, t - snap, 0.25, 3, t)
        hot = 0.0
        for warn, _, snap in self.LUNGES:
            if warn <= t < snap + 0.4:
                hot = ease((t - warn) / 0.3) * (1 - ease((t - snap) / 0.4))
        vignette(c, hot * (0.75 + 0.25 * math.sin(t * 12)))
        return c


class NetMash(Clip):
    name = "net_mash"
    END = 4.0
    CATCH, FREE = 0.8, 2.75
    PRESSES = [1.12 + i * 0.25 for i in range(7)]            # seven presses, as in the game
    KEYS = {"SPACE": [(p, p + 0.12) for p in PRESSES]}
    NETX = 150

    def __init__(self, art):
        super().__init__(art)
        self.rope = Bits(9, 30, (226, 190, 120))

    def frame(self, t):
        art = self.art
        c = art.sea(t, 0)
        NETX, ny = self.NETX, 88
        caught = self.CATCH <= t < self.FREE
        last = max([p for p in self.PRESSES if p <= t], default=-9)
        pulse = max(0, 1 - (t - last) / 0.2)
        if t < self.CATCH:
            mx, my = lerp(30, NETX - 8, ease(t / self.CATCH) * 0.4 + 0.6 * t / self.CATCH), 88
        elif caught:
            j = 1 + 2.5 * pulse
            mx, my = NETX - 4 + math.sin(t * 30) * j, 88 + math.cos(t * 39) * j * 0.7
        else:
            k = t - self.FREE
            mx, my = NETX - 4 + ease(k / 0.9) * 90 + k * 12, 88 - ease(k / 0.9) * 12
        if t < self.FREE:
            put(c, art.net, NETX + (math.sin(t * 40) * 2 * pulse), ny, angle=math.sin(t * 2) * 2)
        swim(c, art, t * (3 if caught else 1), mx, my)
        if t < self.FREE:
            if caught:                                       # a few strands over the fish: it is inside
                put(c, art.net, NETX + (math.sin(t * 40) * 2 * pulse), ny, 0.55, math.sin(t * 2) * 2)
        else:
            torn_net(c, art.net, t - self.FREE, NETX, ny)
            self.rope.draw(c, t - self.FREE, NETX, ny)
        if caught:
            filled = sum(1 for p in self.PRESSES if p <= t) / len(self.PRESSES)
            bar_and_key(c, NETX - 4, 66, filled, pulse)
        popup(c, t - self.CATCH, "CAUGHT!", NETX, 28, HURT, life=0.9)
        c = shake(c, t - self.FREE, 0.25, 3, t)
        flash(c, t - self.FREE, (255, 255, 255), 80, 0.1)
        popup(c, t - self.FREE, "FREE!", NETX, 40, GOLD, 22, "Jersey10-Regular", 0.9)
        return c


class NetThrough(Clip):
    name = "net_through"
    END = 4.0                                                # as long as net_mash, so the two loop together
    DASH, HIT = 1.5, 1.63
    KEYS = {"SPACE": [(1.48, 1.74)]}
    NETX = 150

    def __init__(self, art):
        super().__init__(art)
        self.dash = Dash(self.mcpos, self.DASH, 1.92, 7)
        self.rope = Bits(11, 18, (226, 190, 120), (40, 40), 0.45)

    def mcpos(self, t):
        if t < self.DASH:
            return 26 + 82 * t / self.DASH, 88 + math.sin(t * 7) * 2
        return track(t, [(self.DASH, 108, 88), (1.92, 220, 88), (4.0, 262, 86)])

    def frame(self, t):
        art = self.art
        c = art.sea(t, 0)
        k = t - self.HIT
        wob = math.sin(t * 45) * 3 * max(0, 1 - k / 0.7) if k >= 0 else 0
        put(c, art.net, self.NETX + wob, 88, angle=math.sin(t * 2) * 2)
        mx, my = self.mcpos(t)
        self.dash.draw(c, art, t)
        if self.dash.active(t):
            put(c, art.mcd, mx, my)
        else:
            swim(c, art, t, mx, my)
        self.rope.draw(c, k, self.NETX, 88)
        c = shake(c, k, 0.2, 3, t)
        flash(c, k, (255, 255, 255), 60, 0.08)
        popup(c, k, "BREAK!", self.NETX, 40, GOLD, 22, "Jersey10-Regular", 0.9)
        return c


class HideCoral(Clip):
    name = "hide_coral"
    FPS = 15
    END = 6.0
    CX, CY = 204, 94

    def frame(self, t):
        art = self.art
        c = art.reef.copy()
        mx, my = track(t, [(0, 70, 78), (0.5, 90, 76), (1.9, 206, 98), (6.0, 206, 98)])
        my += math.sin(t * 6) * 1.2
        # the hunter comes after the fish, stops short of the coral, waits, gives up and leaves
        hx, hy = track(t, [(0, -20, 70), (0.9, 40, 74), (2.4, 134, 92), (3.0, 140, 84), (3.7, 130, 100),
                           (4.4, 136, 90), (6.0, -34, 62)])
        leaving = t >= 4.4
        if t < 1.9:
            swim(c, art, t, mx, my)
        else:
            swim(c, art, t * 0.4, mx, my)
        put(c, art.coral, self.CX, self.CY)
        if t >= 1.9:                                         # still to be seen in there
            put(c, art.mc, mx, my, 0.45)
        put(c, flip(art.hunter) if leaving else art.hunter, hx, hy + math.sin(t * 5) * 1.5)
        popup(c, t - 0.7, "!", hx + 14, hy - 22, HURT, 16, life=0.9)
        popup(c, t - 3.3, "?", hx + 14, hy - 22, (255, 255, 255), 16, life=1.0)
        popup(c, t - 2.0, "SAFE", self.CX, 40, HEAL, life=1.4)
        vignette(c, ease((t - 0.6) / 0.5) * (1 - ease((t - 1.9) / 0.5)) * (0.75 + 0.25 * math.sin(t * 12)))
        return c


class CoralWear(Clip):
    name = "coral_wear"
    FPS = 15
    END = 7.6
    TURN, BREAK = 3.2, 5.9
    CX, CY = 144, 90

    def __init__(self, art):
        super().__init__(art)
        rnd = random.Random(5)
        self.crumbs = [(rnd.uniform(0.3, self.BREAK), rnd.uniform(-30, 30), rnd.uniform(-34, 6), rnd.uniform(-9, 9))
                       for _ in range(90)]
        self.crumbs += [(self.TURN, rnd.uniform(-30, 30), rnd.uniform(-34, 6), rnd.uniform(-24, 24)) for _ in range(16)]
        art_ = art.coral
        size = 8
        self.pieces = []
        for y in range(0, art_.height, size):
            for x in range(0, art_.width, size):
                p = art_.crop((x, y, min(x + size, art_.width), min(y + size, art_.height)))
                if p.getbbox():
                    self.pieces.append((x - art_.width / 2 + 4, y - art_.height / 2 + 4,
                                        rnd.uniform(-26, 26), rnd.uniform(-30, 10), p))

    def coral(self, t):
        art = self.art.coral
        if t < self.TURN:                                    # losing colour little by little
            return tint(art, (204, 214, 204), 0.8 * t / self.TURN)
        k = ease((t - self.TURN) / 0.8)
        grey = art.convert("LA").convert("RGBA")
        grey = tint(grey, (180, 180, 180), 0.6)
        return Image.blend(tint(art, (204, 214, 204), 0.8), grey, k)

    def frame(self, t):
        art = self.art
        c = art.reef.copy()
        CX, CY = self.CX, self.CY
        mx, my = track(t, [(0, 52, 80), (1.2, CX, 96), (4.9, CX, 96), (5.7, 232, 66), (7.6, 262, 58)])
        my += math.sin(t * 6) * 1.2
        hidden = 1.2 <= t < 4.9
        if hidden:
            swim(c, art, t * 0.4, mx, my)
        if t >= self.BREAK - 0.1:
            put(c, art.rubble, CX, CY + art.coral.height / 2 - art.rubble.height / 2 - 2,
                ease((t - self.BREAK) / 0.3))
        life = max(0.0, 1 - t / self.BREAK)
        if t < self.BREAK:
            im = self.coral(t)
            scale = 1.0
            if self.TURN <= t < self.TURN + 0.28:
                scale = 1 + 0.12 * math.sin((t - self.TURN) / 0.28 * math.pi)
            elif t >= self.TURN:
                scale = 1 - 0.14 * (t - self.TURN) / (self.BREAK - self.TURN)
            im = im.resize((int(im.width * scale), int(im.height * scale)), Image.NEAREST)
            alpha = 1.0
            if self.BREAK - t < 1.1 and math.sin(t * 22) <= 0:
                alpha = 0.55
            put(c, im, CX, CY + (art.coral.height - im.height) / 2, alpha)
        else:
            k = t - self.BREAK
            if k < 0.6:
                for x, y, vx, vy, p in self.pieces:
                    g = tint(p.convert("LA").convert("RGBA"), (180, 180, 180), 0.6)
                    put(c, g, CX + x + vx * k, CY + y + vy * k + 120 * k * k, 1 - k / 0.6)
        if hidden:
            put(c, art.mc, mx, my, 0.45)
        else:
            swim(c, art, t, mx, my)
        d = ImageDraw.Draw(c, "RGBA")
        for born, dx, dy, vx in self.crumbs:
            a = t - born
            if 0 < a < 0.9:
                x, y = CX + dx + vx * a, CY + dy + 30 * a * a
                sick = born >= self.TURN
                d.rectangle([x, y, x + 1, y + 1],
                            fill=((166, 166, 166) if sick else (217, 199, 168)) + (int(255 * (1 - a / 0.9)),))
        if t < self.BREAK:                                   # how long it has left
            bw, by = 60, CY + art.coral.height / 2 + 4
            d.rectangle([CX - bw / 2 - 1, by - 1, CX + bw / 2 + 1, by + 4], fill=(0, 0, 0, 150))
            col = tuple(int(lerp(a, b, life)) for a, b in zip((242, 64, 51), (102, 230, 115)))
            d.rectangle([CX - bw / 2, by, CX - bw / 2 + max(1, bw * life), by + 3], fill=col + (255,))
        c = shake(c, t - self.BREAK, 0.25, 3, t)
        popup(c, t - 4.4, "!", mx + 12, my - 18, HURT, 16, life=0.9)
        return c


# ------------------------------------------------------------------ the boss fight (three gallery pages)

HAIR, HAIR_EDGE = (153, 196, 255), (23, 74, 156)
PURPLE = (217, 115, 255)
FOOD_GREEN = (89, 242, 115)
KEY_IDLE, KEY_DONE, KEY_NEXT, KEY_RED = (23, 74, 156), (209, 224, 250), (255, 158, 41), (242, 77, 120)


def outline(im, color):                      # a one pixel rim round a sprite
    big = Image.new("RGBA", (im.width + 2, im.height + 2), (0, 0, 0, 0))
    big.paste(im, (1, 1))
    a = big.getchannel("A")
    grown = a.copy()
    for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        grown = ImageChops.lighter(grown, ImageChops.offset(a, dx, dy))
    rim = Image.new("RGBA", big.size, color + (255,))
    rim.putalpha(grown.point(lambda v: 255 if v > 100 else 0))
    rim.alpha_composite(big)
    return rim


def glow(radius, color, strength):
    n = radius * 2
    a = Image.new("L", (n, n), 0)
    px = a.load()
    for y in range(n):
        for x in range(n):
            d = math.hypot(x + 0.5 - radius, y + 0.5 - radius) / radius
            px[x, y] = int(255 * strength * (1 - ease((d - 0.25) / 0.75)))
    im = Image.new("RGBA", (n, n), color + (0,))
    im.putalpha(a)
    return im


def bubble(n):
    im = Image.new("RGBA", (n, n), (0, 0, 0, 0))
    px = im.load()
    for y in range(n):
        for x in range(n):
            d = math.hypot(x + 0.5 - n / 2, y + 0.5 - n / 2) / (n / 2)
            if d <= 1:
                px[x, y] = ((33, 33, 189, 242) if d > 0.92 else (209, 242, 255, 230) if d > 0.84
                            else (153, 209, 255, int(255 * (0.14 + 0.2 * d * d))))
    return im


# The fight's backdrop is her as the game draws her (Tools/oceanus_rig_draw.py), and everything on her
# hair is placed in her drawing's pixels (640 x 360), with the numbers OceanusPhase1 uses.
FULL = (21, 12, 619, 348)                    # the part of the drawing the screen shows
TRASH_HIGH = 29.8                            # a piece of trash (1.15 units), in drawing pixels
STRAND_UPPER = [(272, 132), (232, 113), (197, 95), (183, 64), (166, 36), (150, 24)]     # BuildStrands
STRAND_WAVY = [(255, 175), (225, 163), (195, 182), (150, 204), (118, 185), (110, 142), (82, 112), (42, 112), (26, 120)]
_rig = []


def rig():
    if not _rig:
        _rig.append(Rig())
    _rig[0].rest()
    return _rig[0]


def view(picture, box):                      # a part of her (1280 x 720) as a card frame
    return picture.crop(tuple(v * 2 for v in box)).resize((W, H), Image.BOX)


def dimmed(picture, alpha):                  # darkened so what's in front reads, keeping its shape
    shade = Image.new("RGBA", picture.size, (6, 14, 60, 255))
    mixed = Image.blend(picture, shade, alpha / 255)
    mixed.putalpha(picture.getchannel("A"))
    return mixed


def on_card(point, box):
    return ((point[0] - box[0]) * W / (box[2] - box[0]), (point[1] - box[1]) * H / (box[3] - box[1]))


def along(path, share):                      # OceanusPhase1.Along
    steps = [math.dist(p, q) for p, q in zip(path, path[1:])]
    want = sum(steps) * min(1, max(0, share))
    for (p, q), step in zip(zip(path, path[1:]), steps):
        if want <= step:
            k = want / step if step else 0
            return (p[0] + (q[0] - p[0]) * k, p[1] + (q[1] - p[1]) * k)
        want -= step
    return path[-1]


def tangle(seed, hair):                      # OceanusPhase1.Tangle: the locks wound across a piece
    tw, th = 68, 44
    line = (23, 74, 156, 255)
    light = tuple(int(lerp(hair[i], (235, 242, 255)[i], 0.45)) for i in range(3)) + (255,)
    rnd = random.Random(seed)
    jitter = lambda by: rnd.uniform(-by, by)
    upside = 1 if rnd.random() < 0.5 else -1
    im = Image.new("RGBA", (tw, th))
    px = im.load()
    for i, (a, b, c, d, wide_) in enumerate([(6, 9, -13, -6, 2.5), (-9, -15, -9, -2, 1.5), (-1, 15, 12, -8, 0.6)]):
        reach = 19 + jitter(3) if i == 2 else 30 - abs(jitter(3))
        pts = [(-reach, upside * (a + jitter(2))), (-reach * 0.3 + jitter(5), upside * (b + jitter(3))),
               (reach * 0.3 + jitter(5), upside * (c + jitter(3))), (reach, upside * (d + jitter(2)))]
        for outer in (1, 0):
            for step in range(221):
                t = step / 220
                u = 1 - t
                k = (u ** 3, 3 * u * u * t, 3 * u * t * t, t ** 3)
                cx = sum(k[n] * pts[n][0] for n in range(4)) + tw / 2
                cy = sum(k[n] * pts[n][1] for n in range(4)) + th / 2
                end = min(t, u)
                s = min(1, max(0, end / 0.38))
                r = max(0.5, wide_ * (0.15 + 0.85 * s * s * (3 - 2 * s))) + outer
                for y in range(int(cy - r), int(cy + r) + 2):
                    for x in range(int(cx - r), int(cx + r) + 2):
                        if not (0 <= x < tw and 0 <= y < th) or (x + 0.5 - cx) ** 2 + (y + 0.5 - cy) ** 2 > r * r:
                            continue
                        if outer and end < 0.14 and (x + y) & 1:
                            continue
                        lit = y + 0.5 - cy > wide_ * 0.3 and end > 0.2 and not (x + y) & 1
                        px[x, th - 1 - y] = line if outer else light if lit else tuple(hair) + (255,)
    return im


def hair_colour(drawing, at):                # OceanusPhase1.HairColour
    counts = {}
    for y in range(-8, 9):
        for x in range(-8, 9):
            c = drawing.getpixel((min(639, max(0, int(at[0]) + x)), min(359, max(0, int(at[1]) + y))))[:3]
            if sum(c) >= 330:
                counts[c] = counts.get(c, 0) + 1
    return max(counts, key=counts.get) if counts else (123, 166, 232)


class Knot:                                  # a piece of trash caught in her hair, as PlaceKnots shows it
    def __init__(self, drawing, path, share, number, zoom, reachable, tilt):
        self.art = along(path, share)
        self.zoom, self.open, self.tilt = zoom * (1 if reachable else 0.8), reachable, tilt
        piece = trim(load("Resources/Oceanus/trash_%d.png" % (number % 4)))
        high = TRASH_HIGH * self.zoom
        self.trash = piece.resize((max(1, round(piece.width * high / piece.height)), round(high)), Image.LANCZOS)
        shadow = Image.new("RGBA", self.trash.size, (13, 23, 87, 255))
        shadow.putalpha(self.trash.getchannel("A").point(lambda v: int(v * 0.55)))
        self.shadow = shadow
        if not reachable:
            self.trash = tint(self.trash, (158, 173, 237), 1.0)
        wound = tangle(11 + number * 13, hair_colour(drawing, self.art))
        p, q = along(path, share - 0.06), along(path, share + 0.06)
        angle = math.degrees(math.atan2(-(q[1] - p[1]), q[0] - p[0]))
        angle += -180 if angle > 90 else 180 if angle < -90 else 0
        self.tangle = dimmed(wound, 36).resize((round(68 * self.zoom), round(44 * self.zoom)), Image.NEAREST)
        self.tangle = self.tangle.rotate(angle, Image.NEAREST, expand=True)

    def draw(self, c, x, y, t, wobble=0.0):
        z = self.zoom
        rock = math.sin(t * 2.1) * 7 if self.open else 0
        put(c, self.shadow, x + 2.1 * z + wobble, y + 2.6 * z, angle=self.tilt + rock)
        put(c, self.trash, x + wobble, y, angle=self.tilt + rock)
        put(c, self.tangle, x + wobble, y)
        turn = (t * 0.6) % 1
        if self.open and turn < 0.3:         # the glint on a piece that can be pulled free
            s = math.sin(turn / 0.3 * math.pi) * 5 * z
            d = ImageDraw.Draw(c, "RGBA")
            gx, gy = x + 3.6 * z, y - 5.2 * z
            d.line([gx - s, gy, gx + s, gy], fill=(255, 255, 255), width=1)
            d.line([gx, gy - s, gx, gy + s], fill=(255, 255, 255), width=1)


class Boss(Clip):
    FPS = 15
    DIM = 80

    def __init__(self, art):
        super().__init__(art)
        self.bg = dimmed(view(rig().picture(), FULL), self.DIM)

        def turtle(name):
            im = load("Resources/Oceanus/" + name + ".png")
            im = tint(im, (219, 255, 230), 1.0).resize((int(im.width * 0.58), int(im.height * 0.58)), Image.NEAREST)
            return outline(im, (255, 189, 51))
        self.swimming = [turtle("turtle_swim_%d" % i) for i in range(4)]
        self.lunge = turtle("turtle_dash")
        self.halo = glow(34, (255, 209, 97), 0.55)

    def turtle(self, c, t, x, y, dashing=False, left=False, color=None, rate=5.0):
        put(c, self.halo, x, y)
        im = self.lunge if dashing else self.swimming[int(t * rate) % 4]
        if left:
            im = flip(im)
        if color:
            im = tint(im, color, 0.8)
        put(c, im, x, y)

    def gauge(self, c, health, shield, flashing=0.0):   # the tide gauge, top left, with the shield tube
        d = ImageDraw.Draw(c, "RGBA")
        d.rectangle([24, 9, 96, 20], fill=INK)
        d.rectangle([26, 11, 94, 18], fill=(16, 18, 66))
        d.rectangle([26, 11, 26 + 68 * health, 18], fill=KEY_RED)
        d.rectangle([24, 21, 82, 28], fill=INK)
        d.rectangle([26, 23, 80, 26], fill=(16, 18, 66))
        if shield > 0:
            d.rectangle([26, 23, 26 + 54 * shield, 26], fill=(255, 255, 255) if flashing else (140, 209, 255))
        d.ellipse([5, 5, 31, 31], fill=(150, 228, 232), outline=INK)
        d.ellipse([8, 8, 28, 28], fill=(16, 18, 66), outline=(84, 150, 200))
        for y, row in enumerate([".##.##.", "#######", "#######", ".#####.", "..###..", "...#..."]):
            for x, ch in enumerate(row):
                if ch == "#":
                    d.rectangle([12 + x * 2 - 1, 12 + y * 2, 12 + x * 2, 12 + y * 2 + 1], fill=KEY_RED)

    def keybox(self, c, x, y, w, h, face, letter, ink=(255, 255, 255)):
        d = ImageDraw.Draw(c, "RGBA")
        d.fontmode = "1"
        d.rounded_rectangle([x - w / 2, y - h / 2, x + w / 2, y + h / 2], radius=3, fill=INK)
        d.rounded_rectangle([x - w / 2 + 2, y - h / 2 + 2, x + w / 2 - 2, y + h / 2 - 2], radius=2, fill=face)
        d.text((x + 1, y + 1), letter, font=font("PressStart2P", 8), fill=ink, anchor="mm")


class Untangle(Boss):
    name = "untangle"
    END = 5.6
    F = 1.7
    LETTERS = [2.4, 2.85, 3.3]
    DONE = 3.45
    BOX = (70, 45, 310, 180)                 # close on her upper left locks
    KEYS = {"F": [(1.7, 1.9)], "S": [(2.4, 2.56)], "E": [(2.85, 3.01)], "A": [(3.3, 3.46)]}

    def __init__(self, art):
        super().__init__(art)
        self.under = dimmed(view(rig().picture(without=("upper",)), self.BOX), 70)
        self.locks = {}
        drawing = load("Resources/Oceanus/oceanus_0.png").convert("RGB").resize((640, 360), Image.NEAREST)
        z = W / (self.BOX[2] - self.BOX[0])
        self.freed = Knot(drawing, STRAND_UPPER, 0.6, 2, z, True, -14)       # the outermost: it comes first
        self.others = [Knot(drawing, STRAND_UPPER, 0.22, 4, z, False, 26),
                       Knot(drawing, STRAND_UPPER, 0.42, 3, z, False, -30),
                       Knot(drawing, STRAND_WAVY, 0.74, 8, z, True, 18)]
        self.rope = Bits(12, 22, (179, 209, 255), (40, 30), 0.6)

    def lock(self, swing):                    # her upper lock, swung a little, and its drawing
        swing = round(swing * 2) / 2
        r = rig()
        r.set("upper", swing, detach=0.0)
        if swing not in self.locks:
            self.locks[swing] = dimmed(view(r.locks(["upper"]), self.BOX), 70)
        return r, self.locks[swing]

    def frame(self, t):
        done, k = t >= self.DONE, t - self.DONE
        r, drawn = self.lock(7 * math.sin(k * 11) * math.exp(-k * 2.6) if done else 0)   # it whips free
        c = self.under.copy()
        c.alpha_composite(drawn)

        def at(knot, lock):
            return on_card(r.follow(lock, knot.art) if lock else knot.art, self.BOX)
        for knot, lock in zip(self.others, ("upper", "upper", None)):
            knot.draw(c, *at(knot, lock), t)
        KX, KY = on_card(self.freed.art, self.BOX)
        shaking = max([max(0, 1 - (t - p) / 0.18) for p in self.LETTERS if p <= t], default=0)
        if not done:
            self.freed.draw(c, KX, KY, t, wobble=math.sin(t * 40) * 2 * shaking)
        else:
            put(c, self.freed.trash, KX - k * 26, KY + k * k * 60, 1 - k / 1.4, self.freed.tilt - k * 220)
            self.rope.draw(c, k, KX, KY)
        tx, ty = track(t, [(0, 34, 134), (1.4, 98, 66), (3.6, 98, 66), (5.6, 62, 118)])
        self.turtle(c, t, tx, ty + math.sin(t * 3) * 1.5, left=t > 3.9)
        if 1.2 <= t < self.F + 0.12:
            self.keybox(c, KX, max(10, KY - 27) + (2 if t >= self.F else 0), 18, 17, KEY_NEXT, "F")
        if self.F + 0.15 <= t < self.DONE + 0.05:     # the word to type, and its time running out
            typed = sum(1 for p in self.LETTERS if p <= t)
            for i, letter in enumerate("SEA"):
                x = KX + (i - 1) * 28
                face = KEY_DONE if i < typed else KEY_NEXT if i == typed else KEY_IDLE
                self.keybox(c, x, 120, 24, 22, face, letter, INK if i < typed else (255, 255, 255))
            d = ImageDraw.Draw(c, "RGBA")
            d.rectangle([KX - 40, 136, KX + 40, 140], fill=(13, 10, 56, 242))
            left = 1 - (t - self.F - 0.15) / 3.0
            d.rectangle([KX - 39, 137, KX - 39 + 78 * max(0, left), 139], fill=KEY_RED)
        popup(c, k, "FREED!", KX + 6, max(16, KY - 22), (191, 255, 230), life=1.5)
        flash(c, k, (255, 255, 255), 60, 0.12)
        return c


class Snacks(Boss):
    name = "snacks"
    END = 6.4
    JELLY, BAG = 1.9, 4.5

    def __init__(self, art):
        super().__init__(art)
        self.jelly = [outline(load("Resources/Oceanus/jelly_%d.png" % i), FOOD_GREEN) for i in range(4)]
        self.bag = [outline(load("Resources/Oceanus/bag_%d.png" % i), DANGER) for i in range(4)]
        self.shine = glow(24, (191, 224, 255), 0.4)

    def frame(self, t):
        c = self.bg.copy()
        tx, ty = track(t, [(0, 70, 96), (0.8, 74, 96), (1.8, 120, 74), (2.9, 114, 76), (3.6, 100, 104), (6.4, 108, 100)])
        ty += math.sin(t * 3) * 1.5
        jx = 130 + (self.JELLY - t) * 62
        if t < self.JELLY:
            jy = 72 - max(0, math.sin(t * 7)) * 3
            put(c, self.shine, jx, jy)
            put(c, self.jelly[int(t * 6) % 4], jx, jy)
        bx = 112 + (self.BAG - t) * 70
        if t < self.BAG:
            put(c, self.bag[int(t * 2.3) % 4], bx, 103 + math.sin(t * 2) * 3, angle=math.sin(t * 3) * 25)
        choked = 0 <= t - self.BAG < 1.4
        color = (168, 140, 212) if choked and math.sin(t * 14) > -0.3 else None
        self.turtle(c, t, tx, ty, color=color, rate=2.5 if choked else 5)
        shield = 0.4
        if t >= self.JELLY:
            shield = lerp(0.4, 0.7, ease((t - self.JELLY) / 0.3))
        if t >= self.BAG:
            shield = lerp(0.7, 0.5, ease((t - self.BAG) / 0.3))
        blink = any(0 <= t - w < 0.3 and int((t - w) * 20) % 2 == 0 for w in (self.JELLY, self.BAG))
        self.gauge(c, 0.62, shield, 1.0 if blink else 0.0)
        popup(c, t - self.JELLY, "+15 SHIELD", tx + 6, ty - 28, SHIELD, life=1.3)
        popup(c, t - self.BAG, "-10 SHIELD", tx + 6, ty - 28, SHIELD, life=1.3)
        popup(c, t - self.BAG - 0.15, "SLOWED!", tx + 10, ty - 14, (219, 158, 255), life=1.2)
        c = shake(c, t - self.BAG, 0.25, 3, t)
        flash(c, t - self.BAG, (255, 40, 40), 70, 0.25)
        return c


class Dangers(Boss):
    name = "dangers"
    END = 8.6
    WARN, SWEEP, SWEPT, BACK = 2.9, 3.9, 4.9, 5.7
    DASH, TRAP, POPPED = 4.12, 5.9, 7.7
    LOCK = "wave"                            # her real lock does the sweeping, as in the fight
    WAIT = (70, 100)                         # where the turtle is when it comes
    PRESSES = [6.25 + i * 0.27 for i in range(6)]
    KEYS = {"SPACE": [(4.1, 4.32)] + [(p, p + 0.13) for p in PRESSES]}

    def __init__(self, art):
        super().__init__(art)
        self.lion = [wide(load("Resources/Oceanus/lionfish_%d.png" % i), 40) for i in range(3)]
        self.shark = [wide(load("Resources/Oceanus/shark_%d.png" % i), 116) for i in range(2)]
        self.bubble = bubble(56)
        self.dash = Dash(self.pos, self.DASH, self.DASH + 0.32, 8)
        self.burst = Bits(14, 20, (204, 237, 255), (34, 30), 0.5)
        r = rig()
        whole = [lock.name for lock in r.whole(self.LOCK)]
        self.under = dimmed(view(r.picture(without=whole), FULL), self.DIM)
        self.rest = dimmed(view(r.locks(whole), FULL), self.DIM)
        self.whole = whole
        self.root, self.start, self.reach = r.info(self.LOCK)
        # it swings round through where the turtle waits, and a bit past
        wx = FULL[0] + self.WAIT[0] * (FULL[2] - FULL[0]) / W
        wy = FULL[1] + self.WAIT[1] * (FULL[3] - FULL[1]) / H
        there = math.degrees(math.atan2(-(wy - self.root[1]), wx - self.root[0]))
        self.turn = (there + 35 - self.start) % 360
        self.cache = {}

    def pos(self, t):
        wx, wy = self.WAIT
        x, y = track(t, [(0, 92, 74), (0.5, 92, 74), (1.2, 100, 106), (1.9, 110, 104), (2.5, 84, 50),
                         (3.5, wx, wy), (self.DASH, wx, wy), (self.DASH + 0.32, 170, 108),
                         (self.TRAP, 168, 98), (self.POPPED, 166, 66), (8.6, 150, 78)])
        return x, y + (0 if self.dash.active(t) else math.sin(t * 3) * 1.2)

    def sweep(self, t):                      # (degrees swung, glow, how far come away) as LockRoutine does
        if t < self.WARN or t >= self.BACK:
            return None
        if t < self.SWEEP:
            k = (t - self.WARN) / (self.SWEEP - self.WARN)
            pulse = 0.5 - 0.5 * math.cos(k * math.pi * 6)
            return -12 * ease(k), ease(k * 3) * (0.2 + 0.35 * pulse), k * 0.6
        if t < self.SWEPT:
            k = (t - self.SWEEP) / (self.SWEPT - self.SWEEP)
            return lerp(-12, self.turn, ease(k)), 0.3 * (1 - k), 1.0
        k = (t - self.SWEPT) / (self.BACK - self.SWEPT)
        return lerp(self.turn, 0, ease(k)), 0.0, 1 - min(1, max(0, (k - 0.55) / 0.45))

    def lock(self, t):
        state = self.sweep(t)
        if state is None:
            return self.rest
        key = tuple(round(v, 2) for v in state)
        if key not in self.cache:
            r = rig()
            r.set(self.LOCK, state[0], detach=state[2], glow=state[1], color=tuple(v / 255 for v in PURPLE))
            self.cache[key] = dimmed(view(r.locks(self.whole), FULL), int(self.DIM * 0.5))
        return self.cache[key]

    def fan(self, c, t):                     # the purple wash over the water it will cross
        if not self.WARN <= t < self.SWEEP + 0.4:
            return
        k = min(1, (t - self.WARN) / (self.SWEEP - self.WARN))
        a = ease(k * 3) * (0.14 + 0.12 * (0.5 - 0.5 * math.cos(k * math.pi * 6))) * 2.4    # (clearer than in play)
        if t >= self.SWEEP:
            a = 0.35 * (1 - min(1, (t - self.SWEEP) / 0.4))
        wash = Image.new("RGBA", (W, H), PURPLE + (0,))
        px = wash.load()
        span, way = abs(self.turn), 1 if self.turn >= 0 else -1
        soft = lambda v: (lambda u: u * u * (3 - 2 * u))(min(1, max(0, v)))
        for y in range(H):
            for x in range(W):
                dx = FULL[0] + (x + 0.5) * (FULL[2] - FULL[0]) / W - self.root[0]
                dy = self.root[1] - FULL[1] - (y + 0.5) * (FULL[3] - FULL[1]) / H
                r = math.hypot(dx, dy) / self.reach
                if r >= 1:
                    continue
                turned = ((math.degrees(math.atan2(dy, dx)) - self.start) * way + 20) % 360 - 20
                v = soft(turned / (span * 0.2 + 2)) * soft((span - turned) / (span * 0.2 + 2))
                v *= soft((r - 0.2) / 0.3) * soft((1 - r) / 0.3)
                if v > 0:
                    px[x, y] = PURPLE + (int(255 * a * v),)
        c.alpha_composite(wash)

    def frame(self, t):
        c = self.under.copy()
        self.fan(c, t)
        c.alpha_composite(self.lock(t))
        d = ImageDraw.Draw(c, "RGBA")
        # a lionfish drifts through
        if t < 2.4:
            put(c, flip(self.lion[int(t * 6) % 3]), 262 - t * 112, 66 + math.sin(t * 4) * 5)
        # a line of dashes, then the shark comes along it
        y = 104
        if 1.1 <= t < 2.3 and math.sin((t - 1.1) * 22) > -0.2:
            for x in range(6, W, 22):
                d.rectangle([x, y - 1, x + 11, y + 1], fill=PURPLE + (230,))
        if 2.3 <= t < 2.95:
            put(c, self.shark[int(t * 8) % 2], -60 + (t - 2.3) / 0.65 * 420, y)
        # the turtle: out of the way, dashing clear, then caught in a bubble
        tx, ty = self.pos(t)
        trapped = self.TRAP <= t < self.POPPED
        last = max([p for p in self.PRESSES if p <= t], default=-9)
        pulse = max(0, 1 - (t - last) / 0.2)
        if trapped:
            tx += math.sin(t * 5) * 3 + math.sin(t * 34) * 2.5 * pulse
        self.dash.draw_bubbles(c, t)
        self.turtle(c, t, tx, ty, dashing=self.dash.active(t), rate=11 if trapped else 5)
        if 5.0 <= t < self.TRAP:
            k = ease((t - 5.0) / (self.TRAP - 5.0))
            put(c, self.bubble, lerp(300, tx, k), lerp(150, ty, k))
        if trapped:
            put(c, self.bubble, tx, ty)
            filled = sum(1 for p in self.PRESSES if p <= t) / len(self.PRESSES)
            bar_and_key(c, int(tx), int(ty) - 12, filled, pulse)
        self.burst.draw(c, t - self.POPPED, tx, ty)
        popup(c, t - self.POPPED, "POP!", tx, ty - 24, (204, 237, 255), life=0.8)
        c = shake(c, t - self.SWEEP - 0.35, 0.25, 3, t)
        return c


CLIPS = [DashNet, FoodTrash, DoubleDash, SharkX, NetMash, NetThrough, HideCoral, CoralWear, Karma,
         Untangle, Snacks, Dangers]


# ------------------------------------------------------------------ baking

# colours that cover little of a picture but must stay true: popup words, keys, bars
ACCENTS = [INK, DANGER, GOLD, KARMA, HURT, HEAL, SHIELD, (255, 255, 255), (255, 224, 122), (122, 97, 31),
           (199, 214, 230), (43, 51, 64), (204, 235, 255), (140, 217, 255), (229, 50, 50), (102, 230, 115),
           PURPLE, FOOD_GREEN, KEY_NEXT, KEY_RED, KEY_IDLE, HAIR, (219, 158, 255), (255, 189, 51)]


def reduce(im):
    """255 colours: most from the picture, plus the accents."""
    base = im.quantize(colors=255 - len(ACCENTS), method=Image.MEDIANCUT, dither=Image.NONE)
    colours = base.getpalette()[:(255 - len(ACCENTS)) * 3] + [v for rgb in ACCENTS for v in rgb]
    pal = Image.new("P", (1, 1))
    pal.putpalette(colours + colours[:3] * (256 - len(colours) // 3))
    return pal

def frames_of(clip):
    frames = []
    count = int(round(clip.END * clip.FPS))
    veil = Image.new("RGB", (W, H), (10, 40, 70))
    for i in range(count):
        t = i / clip.FPS
        fade = min(1, (t + 0.5 / clip.FPS) / 0.18, (clip.END - t) / 0.22)      # in and out where it loops
        im = clip.frame(t).convert("RGB")
        frames.append(Image.blend(veil, im, max(0, fade)) if fade < 1 else im)
    return frames


def keys_of(clip, count):
    keys = []
    for label, spans in clip.KEYS.items():
        down = []
        for t0, t1 in spans:
            held = [i for i in range(count) if t0 - 1e-6 <= i / clip.FPS < t1]
            if held:
                down += [held[0], held[-1]]
        keys.append({"label": label, "down": down})
    return keys


def bake(clip):
    frames = frames_of(clip)
    rows = (len(frames) + COLS - 1) // COLS
    assert rows * H <= 4096, clip.name + " is too long for one texture"
    sheet = Image.new("RGB", (COLS * W, rows * H), (8, 23, 48))
    for i, im in enumerate(frames):
        sheet.paste(im, (i % COLS * W, i // COLS * H))
    sheet = sheet.quantize(palette=reduce(sheet), dither=Image.NONE)
    sheet.save(OUT + clip.name + ".bytes", format="PNG", optimize=True)
    info = {"cols": COLS, "rows": rows, "frames": len(frames), "fps": clip.FPS, "keys": keys_of(clip, len(frames))}
    with open(OUT + clip.name + "_info.json", "w") as f:
        json.dump(info, f)
        f.write("\n")
    print(clip.name, sheet.size, len(frames), "frames", os.path.getsize(OUT + clip.name + ".bytes") // 1024, "KB")
    return frames, info


# ------------------------------------------------------------------ previews: the card as ClipCard.cs lays it out

def card(spec, shots, keystate, sc=1.0):
    two = len(spec["clips"]) > 1
    k = 2 if two else 3
    cw, ch_ = W * k, H * k
    width = 1248 if two else 928
    keyed = any(info for info in keystate)
    height = 104 + ch_ + (178 if keyed else 112)
    c = Image.new("RGBA", (width, height), (8, 23, 48, 255))
    d = ImageDraw.Draw(c)
    d.rounded_rectangle([0, 0, width - 1, height - 1], radius=20, outline=INK, width=8)
    for x, y, s in ((22, 22, 30), (52, 15, 16), (width - 24, 20, 24), (width - 50, 14, 12)):
        d.ellipse([x - s / 2, y - s / 2, x + s / 2, y + s / 2], outline=(80, 130, 170), width=2)
    d.fontmode = "1"
    d.text((width / 2, 54), spec["title"], font=font("PressStart2P", 36), fill=(255, 255, 255), anchor="mm")
    centres = [width / 2 - 304, width / 2 + 304] if two else [width / 2]
    for n, (clip, cx) in enumerate(zip(spec["clips"], centres)):
        x0 = int(cx - cw / 2)
        d.rectangle([x0 - 4, 100, x0 + cw + 3, 104 + ch_ + 3], fill=INK)
        c.paste(shots[n].resize((cw, ch_), Image.NEAREST), (x0, 104))
        lines = clip["caption"].split("\n")
        for i, line in enumerate(lines):
            y = 104 + ch_ + 40 + (i - (len(lines) - 1) / 2) * 28
            d.text((cx, y), line, font=font("PressStart2P", 18), fill=(204, 235, 255), anchor="mm")
        keys = keystate[n]
        widths = [160 if label == "SPACE" else 56 for label, _ in keys]
        x = cx - (sum(widths) + 14 * (len(widths) - 1)) / 2
        for (label, down), w in zip(keys, widths):
            y = 104 + ch_ + 106
            off = 6 if down else 0
            d.rounded_rectangle([x, y - 22, x + w, y + 30], radius=8, fill=(60, 66, 78))
            d.rounded_rectangle([x, y - 28 + off, x + w, y + 24 + off], radius=8,
                                fill=(255, 224, 122) if down else (199, 214, 230))
            d.rounded_rectangle([x + 5, y - 23 + off, x + w - 5, y + 19 + off], radius=6,
                                fill=(122, 97, 31) if down else (43, 51, 64))
            d.text((x + w / 2, y - 2 + off), label, font=font("PressStart2P", 18), fill=(242, 247, 255), anchor="mm")
            x += w + 14
    d.text((width - 44, height - 28), "ENTER", font=font("PressStart2P", 14), fill=(204, 235, 255), anchor="rm")
    d.polygon([(width - 34, height - 32), (width - 18, height - 32), (width - 26, height - 22)], fill=(255, 255, 255))
    return c.convert("RGB")


def preview(spec, baked, path):
    fps = 15
    parts = [baked[clip["sheet"]] for clip in spec["clips"]]
    seconds = max(info["frames"] / info["fps"] for _, info in parts)
    cards = []
    for i in range(int(round(seconds * fps))):
        shots, keystate = [], []
        for frames, info in parts:
            f = int(i / fps * info["fps"] + 1e-6) % info["frames"]
            shots.append(frames[f])
            keystate.append([(key["label"], any(key["down"][j] <= f <= key["down"][j + 1]
                                                for j in range(0, len(key["down"]), 2))) for key in info["keys"]])
        im = card(spec, shots, keystate)
        cards.append(im.resize((im.width * 2 // 3, im.height * 2 // 3), Image.LANCZOS))
    picks = cards[::max(1, len(cards) // 8)]
    pal = Image.new("RGB", (picks[0].width, picks[0].height * len(picks)))
    for i, im in enumerate(picks):
        pal.paste(im, (0, i * picks[0].height))
    pal = reduce(pal)
    q = [im.quantize(palette=pal, dither=Image.NONE) for im in cards]
    q[0].save(path, save_all=True, append_images=q[1:], duration=int(1000 / fps), loop=0, optimize=True)


if __name__ == "__main__":
    args = sys.argv[1:]
    folder = None
    if "--preview" in args:
        at = args.index("--preview")
        folder = args[at + 1]
        del args[at:at + 2]
    art = Art()
    baked = {}
    for kind in CLIPS:
        if not args or kind.name in args:
            baked[kind.name] = bake(kind(art))
    if folder:
        with open(OUT + "cards.json") as f:
            specs = json.load(f)["cards"]
        for spec in specs:
            if spec.get("clips") and all(clip["sheet"] in baked for clip in spec["clips"]):
                preview(spec, baked, os.path.join(folder, "tut_" + spec["id"] + ".gif"))
