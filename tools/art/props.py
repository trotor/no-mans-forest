"""What people have brought to the battlefield: a cabin, tents, dugouts, wire, a lorry. Each kind in eight headings (its length
toward north first, then clockwise by 45 degrees), so that the light falls on all of them from the same side."""
import math

import numpy as np
from PIL import Image

from .solid import Solid

PER_METRE = 40
HEADINGS = 8
TILT = 24

LOG = [(122, 104, 84), (140, 118, 92), (156, 134, 106)]
BOARD = [(108, 104, 98), (126, 120, 110), (142, 134, 120)]
CANVAS = [(92, 96, 62), (108, 112, 72), (122, 124, 82)]
EARTH = [(96, 76, 52), (114, 90, 60), (90, 98, 52), (106, 116, 60)]
SACK = [(150, 134, 98), (166, 150, 112), (140, 124, 90)]
ARMY = (84, 94, 58)
IRON, DARK = (70, 68, 66), (26, 24, 20)
HAY = [(176, 152, 84), (194, 170, 98), (158, 134, 72)]


def _tint(rng, colour, by=10):
    return tuple(np.clip(np.array(colour) + rng.normal(0, by * 0.5) + rng.normal(0, by * 0.3, 3), 0, 255))


def cabin(s, rng):
    """A Karelian log cabin, grey with age: ridge along its length, a stone chimney, a door at the south end."""
    w, l, h, top = 2.35, 2.95, 2.1, 3.5
    for i in range(7):
        z = 0.13 + i * 0.26
        out = 0.2
        for x in (-w, w):
            s.limb((x, -l - out, z), (x, l + out, z), 0.14, 0.14, _tint(rng, LOG[i % 3]))
        for y in (-l, l):
            s.limb((-w - out, y, z + 0.1), (w + out, y, z + 0.1), 0.14, 0.14, _tint(rng, LOG[(i + 1) % 3]))
    for y in (-l, l):
        s.face([(-w, y, h), (w, y, h), (0, y, top - 0.1)], _tint(rng, BOARD[0]))
    s.face([(-0.45, -l - 0.16, 0), (0.45, -l - 0.16, 0), (0.45, -l - 0.16, 1.7), (-0.45, -l - 0.16, 1.7)], DARK)
    boards = 26
    ends, eaves = l + 0.45, w + 0.5
    for side in (-1, 1):
        for i in range(boards):
            y0, y1 = -ends + 2 * ends * i / boards, -ends + 2 * ends * (i + 0.93) / boards
            lift = rng.uniform(0, 0.03)
            colour = tuple(np.array(BOARD[rng.integers(3)]) * rng.uniform(0.82, 1.02))
            s.face([(0, y0, top + lift), (0, y1, top + lift), (side * eaves, y1, h - 0.15 + lift), (side * eaves, y0, h - 0.15 + lift)], colour)
        s.face([(0, -ends, top - 0.03), (0, ends, top - 0.03), (side * eaves, ends, h - 0.18), (side * eaves, -ends, h - 0.18)], (60, 54, 46))
    s.limb((0, -ends, top + 0.03), (0, ends, top + 0.03), 0.07, 0.07, LOG[1])
    for i in range(5):
        s.box((0.55, 0.9, top - 0.5 + i * 0.2), (0.62 - 0.02 * i, 0.62 - 0.02 * i, 0.2), _tint(rng, (128, 118, 108), 16), top=DARK if i == 4 else None)


def tent(s, rng):
    """A canvas tent with its flaps open to the south, pegged down."""
    w, l, h = 1.35, 1.7, 1.55
    for side in (-1, 1):
        for i in range(6):
            y0, y1 = -l + 2 * l * i / 6, -l + 2 * l * (i + 1) / 6
            sag = 0.05 * math.sin((i + 0.5) * 1.3)
            s.face([(0, y0, h - sag), (0, y1, h - sag), (side * w, y1, 0.05), (side * w, y0, 0.05)], _tint(rng, CANVAS[(i + (side > 0)) % 3], 8))
        for i in (-1, 0, 1):
            s.limb((side * w, i * l * 0.9, 0.1), (side * (w + 0.45), i * l * 0.95, 0.02), 0.014, 0.014, (190, 180, 150))
    s.face([(-w, l, 0), (w, l, 0), (0, l, h)], CANVAS[0])
    s.face([(-w * 0.45, -l + 0.02, 0), (w * 0.45, -l + 0.02, 0), (0, -l + 0.02, h * 0.92)], DARK)
    s.face([(-w, -l, 0), (-w * 0.3, -l - 0.12, 0), (0, -l, h)], CANVAS[2])
    s.face([(w, -l, 0), (w * 0.3, -l - 0.12, 0), (0, -l, h)], CANVAS[1])
    s.limb((0, -l - 0.1, h), (0, l + 0.1, h), 0.03, 0.03, LOG[0])


def dugout(s, rng):
    """A dugout under logs and earth, the way down at the south end, a stove pipe."""
    for i in range(9):
        y = -1.7 + i * 0.42
        s.limb((-1.75, y, 0.35), (1.75, y, 0.35), 0.19, 0.19, _tint(rng, LOG[i % 3]))
    for _ in range(900):
        a, u = rng.uniform(0, 2 * math.pi), math.sqrt(rng.uniform(0, 1))
        x, y = 2.05 * u * math.cos(a), 0.2 + 1.85 * u * math.sin(a)
        z = 0.95 * math.sqrt(max(0, 1 - u * u)) + 0.05
        s.leaf((x, y, z), rng.uniform(0.07, 0.17), _tint(rng, EARTH[rng.integers(4)], 14), (x * 0.45 + rng.normal(0, 0.3), y * 0.45 + rng.normal(0, 0.3)), rng.uniform(1, 1.6), rng.uniform(0, 3))
    s.face([(-0.55, -1.95, 0.02), (0.55, -1.95, 0.02), (0.5, -1.2, 0.75), (-0.5, -1.2, 0.75)], DARK)
    for x in (-0.62, 0.62):
        s.limb((x, -2.15, 0.1), (x, -1.2, 0.85), 0.11, 0.11, LOG[2])
    s.limb((-0.8, -1.25, 0.95), (0.8, -1.25, 0.95), 0.13, 0.13, LOG[1])
    s.limb((0.8, 0.7, 0.6), (0.8, 0.7, 1.5), 0.07, 0.07, IRON)


def crates(s, rng):
    """Ammunition boxes, one of them open."""
    for x, y, z, turn, w, l in ((-0.45, 0.2, 0, 8, 0.62, 1.05), (0.4, 0.3, 0, -6, 0.62, 1.05), (0.0, 0.25, 0.42, 14, 0.6, 1.0), (0.15, -0.75, 0, 82, 0.6, 1.0)):
        colour = _tint(rng, ARMY, 14)
        opened = y < 0
        s.box((x, y, z), (w, l, 0.4), colour, turn, top=(48, 42, 30) if opened else _tint(rng, (104, 112, 72), 10))
        c, q = math.cos(math.radians(turn)), math.sin(math.radians(turn))
        for d in (-0.32, 0.32):
            p = (x + d * l * q, y + d * l * c)
            s.limb((p[0] - w / 2 * c, p[1] + w / 2 * q, z + 0.41), (p[0] + w / 2 * c, p[1] - w / 2 * q, z + 0.41), 0.03, 0.03, (150, 122, 78))
        if opened:
            for i in range(5):
                s.limb((x - 0.3 + i * 0.15, y - 0.16, z + 0.4), (x - 0.3 + i * 0.15, y + 0.16, z + 0.4), 0.05, 0.03, (190, 152, 74))


def sandbags(s, rng):
    """A breastwork of sandbags, bent a little back at its ends; its front is to the north."""
    for row in range(3):
        n = 7 - row % 2
        for i in range(n):
            t = (i + 0.5) / n * 2 - 1
            x, y = t * 1.65, 0.25 - 0.55 * t * t
            a = -t * 0.55
            for depth in (0, 0.34) if row < 2 else (0.15,):
                cx, cy = x, y - depth
                d = 0.19
                s.limb((cx - d * math.cos(a), cy - d * math.sin(a), 0.14 + row * 0.24), (cx + d * math.cos(a), cy + d * math.sin(a), 0.14 + row * 0.24),
                       0.16, 0.15, _tint(rng, SACK[rng.integers(3)], 12))


def wire(s, rng):
    """Barbed wire on crossed stakes, six metres of it, across the way north."""
    posts = [-2.7, -0.9, 0.9, 2.7]
    for x in posts:
        s.limb((x - 0.3, -0.3, 0), (x + 0.12, 0.12, 1.0), 0.045, 0.04, _tint(rng, LOG[1]))
        s.limb((x + 0.3, -0.3, 0), (x - 0.12, 0.12, 1.0), 0.045, 0.04, _tint(rng, LOG[0]))
    for turn in range(17):
        x0 = -2.85 + turn * 0.34
        last = None
        for i in range(13):
            a = i / 12 * 2 * math.pi
            p = (x0 + i / 12 * 0.34 + rng.normal(0, 0.01), 0.42 * math.cos(a), 0.42 + 0.4 * math.sin(a))
            if last:
                s.limb(last, p, 0.016, 0.016, (150, 142, 132))
            if i % 3 == 1:
                s.ball(p, 0.032, (178, 168, 152))
            last = p


def campfire(s, rng):
    """A fire that still glows, a pot over it, logs to sit on."""
    s.plate([(0.62 * math.cos(a), 0.62 * math.sin(a)) for a in np.linspace(0, 2 * math.pi, 18)[:-1]], 0.01, (48, 42, 36))
    for i in range(11):
        a = i / 11 * 2 * math.pi
        s.ball((0.6 * math.cos(a), 0.6 * math.sin(a), 0.08), rng.uniform(0.1, 0.15), _tint(rng, (132, 130, 124), 14))
    for i in range(5):
        a = i * 1.26 + 0.3
        s.limb((0.42 * math.cos(a), 0.42 * math.sin(a), 0.08), (0.05 * math.cos(a), 0.05 * math.sin(a), 0.2), 0.055, 0.05, (54, 42, 34))
    for _ in range(40):
        a, r = rng.uniform(0, 6.28), rng.uniform(0, 0.24)
        s.ball((r * math.cos(a), r * math.sin(a), 0.14 + 0.1 * rng.uniform()), rng.uniform(0.03, 0.06), [(255, 150, 40), (255, 96, 24), (255, 210, 90)][rng.integers(3)])
    for a in (0.4, 2.5, 4.6):
        s.limb((0.75 * math.cos(a), 0.75 * math.sin(a), 0), (0, 0, 1.15), 0.03, 0.025, LOG[1])
    s.ball((0, 0, 0.5), 0.17, IRON)
    s.limb((-1.5, -0.7, 0.16), (-1.35, 0.8, 0.16), 0.17, 0.16, LOG[1])
    s.limb((0.0, 1.45, 0.16), (1.4, 1.0, 0.16), 0.16, 0.17, LOG[0])


def _wheel(s, x, y, r, colour, spokes=True):
    ring = [(x, y + r * math.cos(a), r + r * math.sin(a)) for a in np.linspace(0, 2 * math.pi, 15)]
    for a, b in zip(ring, ring[1:]):
        s.limb(a, b, 0.05 if spokes else 0.11, 0.05 if spokes else 0.11, colour)
    for i in range(0, 14, 2):
        s.limb((x, y, r), ring[i], 0.03 if spokes else r * 0.45, 0.025 if spokes else 0.05, colour if spokes else (70, 72, 60))


def cart(s, rng):
    """A farm cart left with its shafts on the ground, hay in it."""
    for i in range(6):
        s.box((-0.5 + i * 0.2, -0.2, 0.62), (0.18, 2.3, 0.05), _tint(rng, BOARD[i % 3], 12))
    for x in (-0.64, 0.64):
        s.box((x, -0.2, 0.62), (0.06, 2.3, 0.4), _tint(rng, LOG[1]))
        _wheel(s, x * 1.22, -0.35, 0.55, (96, 74, 52))
        s.limb((x * 0.85, 0.9, 0.62), (x * 0.65, 2.5, 0.08), 0.045, 0.035, LOG[2])
    for _ in range(260):
        x, y = rng.uniform(-0.5, 0.5), rng.uniform(-1.2, 0.7)
        s.leaf((x, y, 0.85 + 0.2 * math.cos(x * 2.4) * math.cos(y * 1.1) + rng.normal(0, 0.03)), 0.05, _tint(rng, HAY[rng.integers(3)], 14), tuple(rng.normal(0, 0.5, 2)), 2.6, rng.uniform(0, 3))


def truck(s, rng):
    """A Soviet GAZ lorry: bonnet to the north, a boarded bed behind the cab."""
    for x in (-0.82, 0.82):
        for y in (1.7, -1.45):
            _wheel(s, x, y, 0.38, (44, 42, 40), spokes=False)
        s.limb((x * 0.98, 2.15, 0.72), (x * 0.98, 1.2, 0.82), 0.15, 0.13, ARMY)
        s.ball((x * 0.62, 2.42, 0.95), 0.13, (214, 210, 180))
    s.box((0, 1.75, 0.55), (0.86, 1.35, 0.72), ARMY, top=(98, 108, 68))
    s.box((0, 2.44, 0.6), (0.74, 0.06, 0.6), IRON)
    s.box((0, 0.62, 0.55), (1.5, 1.0, 1.35), (78, 88, 54), top=(104, 114, 74))
    s.face([(-0.62, 1.13, 1.32), (0.62, 1.13, 1.32), (0.62, 1.13, 1.8), (-0.62, 1.13, 1.8)], (150, 172, 178))
    for i in range(9):
        s.box((-0.88 + i * 0.22, -1.3, 0.8), (0.2, 2.65, 0.06), _tint(rng, (122, 108, 78), 12))
    for x in (-0.98, 0.98):
        for k in range(2):
            s.box((x, -1.3, 0.86 + k * 0.24), (0.05, 2.65, 0.21), _tint(rng, ARMY, 10))
    for y in (-2.62, 0.02):
        s.box((0, y, 0.86), (1.96, 0.05, 0.45), _tint(rng, ARMY, 10))
    s.box((0.3, -1.9, 0.86), (0.7, 0.9, 0.4), _tint(rng, (110, 96, 62)), 12)
    s.box((-0.4, -0.7, 0.86), (0.6, 0.9, 0.45), _tint(rng, ARMY), -8)


def haystack(s, rng):
    """Hay stacked round a pole to dry."""
    for _ in range(1500):
        a, u = rng.uniform(0, 2 * math.pi), math.sqrt(rng.uniform(0, 1))
        x, y = 1.15 * u * math.cos(a), 1.15 * u * math.sin(a)
        s.leaf((x, y, 1.9 * (1 - u ** 1.7) + 0.1 + rng.normal(0, 0.05)), rng.uniform(0.035, 0.06), _tint(rng, HAY[rng.integers(3)], 16),
               (x * 1.2 + rng.normal(0, 0.3), y * 1.2 + rng.normal(0, 0.3)), rng.uniform(2.5, 4.5), a + rng.normal(0, 0.5))
    s.limb((0, 0, 1.8), (0.06, 0.03, 2.6), 0.045, 0.035, LOG[2])


def fence(s, rng):
    """A Finnish pole fence: slanting rails between pairs of posts, six metres."""
    for i in range(5):
        x = -2.8 + i * 1.4
        for y in (-0.11, 0.11):
            s.limb((x, y, 0), (x + rng.uniform(-0.05, 0.05), y, 1.25), 0.05, 0.035, _tint(rng, BOARD[i % 3]))
    for i in range(13):
        x = -3.3 + i * 0.42
        s.limb((x, 0, 0.1), (min(3.1, x + 2.3), rng.uniform(-0.04, 0.04), 1.05), 0.042, 0.03, _tint(rng, BOARD[rng.integers(3)], 14))


def barrels(s, rng):
    """Fuel drums, one tipped over."""
    for x, y in ((-0.38, 0.3), (0.3, 0.36), (0.0, -0.28)):
        colour = _tint(rng, (92, 98, 70), 14)
        for i in range(9):
            s.limb((x, y, 0.1 * i), (x, y, 0.1 * i + 0.02), 0.31, 0.31, colour)
        s.plate([(x + 0.29 * math.cos(a), y + 0.29 * math.sin(a)) for a in np.linspace(0, 2 * math.pi, 18)[:-1]], 1.16, (112, 118, 84))
        s.ball((x + 0.14, y + 0.08, 1.15), 0.045, IRON)
    s.limb((-0.95, -0.85, 0.3), (-0.3, -1.1, 0.3), 0.3, 0.3, (132, 84, 54))


BARK = [(92, 78, 64), (110, 92, 74), (124, 104, 82)]
NEEDLES = [(58, 76, 42), (72, 90, 50), (86, 100, 56), (104, 98, 58)]
STONE = [(124, 124, 118), (140, 138, 130), (108, 110, 106)]


def cache(s, rng):
    """Boxes hidden under spruce branches and a tarpaulin, a corner left showing."""
    for x, y, z, turn in ((-0.32, 0.1, 0, 6), (0.36, 0.14, 0, -9), (0.02, 0.08, 0.4, 12)):
        s.box((x, y, z), (0.6, 1.0, 0.38), _tint(rng, ARMY, 14), turn, top=_tint(rng, (108, 114, 74), 10))
    s.face([(-0.75, 0.75, 0.12), (0.5, 0.85, 0.1), (0.42, -0.05, 0.86), (-0.55, -0.02, 0.86)], CANVAS[1])
    for i in range(4):
        a = 0.6 + i * 0.75 + rng.uniform(-0.2, 0.2)
        x, y = 0.85 * math.cos(a), 0.8 * math.sin(a)
        top = (x * 0.25 + rng.normal(0, 0.1), y * 0.25, 0.92)
        s.limb((x, y, 0.06), top, 0.03, 0.02, BARK[1])
        for k in range(26):
            t = k / 26
            p = [x + (top[0] - x) * t, y + (top[1] - y) * t, 0.08 + (top[2] - 0.06) * t]
            s.leaf((p[0] + rng.normal(0, 0.09), p[1] + rng.normal(0, 0.09), p[2] + 0.03), 0.05, _tint(rng, NEEDLES[rng.integers(3)], 12), tuple(rng.normal(0, 0.4, 2)), 3.0, a + rng.normal(0, 0.7))


def windfall(s, rng):
    """Two spruces blown over, one across the other: root plates torn up at the south end, dry branches."""
    for x0, y0, x1, y1, z in ((-0.75, -2.7, 0.35, 2.9, 0.42), (1.35, -2.2, -0.7, 2.6, 0.72)):
        s.limb((x0, y0, z), (x1, y1, z * 0.55), 0.24, 0.09, _tint(rng, BARK[1]))
        for _ in range(130):  # the root plate, on its edge
            a, u = rng.uniform(0, 2 * math.pi), math.sqrt(rng.uniform(0, 1))
            s.leaf((x0 + 0.72 * u * math.cos(a), y0 - 0.12 + rng.normal(0, 0.07), 0.6 + 0.6 * u * math.sin(a)), rng.uniform(0.07, 0.14), _tint(rng, EARTH[rng.integers(3)], 14), tuple(rng.normal(0, 0.4, 2)), 1.4, rng.uniform(0, 3))
        for i in range(7):
            a = i / 7 * 2 * math.pi
            s.limb((x0, y0 - 0.1, 0.6), (x0 + 0.95 * math.cos(a), y0 - 0.25, max(0.05, 0.6 + 0.7 * math.sin(a))), 0.06, 0.02, BARK[0])
        for i in range(26):
            t = 0.25 + 0.72 * i / 26
            x, y, h = x0 + (x1 - x0) * t, y0 + (y1 - y0) * t, z * (1 - 0.45 * t)
            side = -1 if i % 2 else 1
            long = (1.25 - 0.95 * t) * rng.uniform(0.75, 1.1)
            tip = (x + side * long, y + long * 0.45, h + rng.uniform(-0.25, 0.4))
            s.limb((x, y, h), tip, 0.03, 0.012, BARK[2])
            for k in range(20):
                u = 0.25 + 0.75 * k / 20
                s.leaf((x + (tip[0] - x) * u + rng.normal(0, 0.07), y + (tip[1] - y) * u + rng.normal(0, 0.07), h + (tip[2] - h) * u + 0.03),
                       0.05, _tint(rng, NEEDLES[rng.integers(4)], 14), tuple(rng.normal(0, 0.4, 2)), 2.8, rng.uniform(0, 3))


def boulders(s, rng):
    """Boulders the ice left, moss on them."""
    for x, y, r in ((-0.7, 0.25, 0.85), (0.72, 0.5, 0.68), (0.25, -0.75, 0.6), (-0.95, -0.85, 0.36), (1.25, -0.55, 0.32), (-0.1, 1.2, 0.3)):
        colour = _tint(rng, STONE[rng.integers(3)], 10)
        for _ in range(9):  # not a ball: a heap of rounded faces
            a = rng.uniform(0, 2 * math.pi)
            s.ball((x + 0.3 * r * math.cos(a), y + 0.3 * r * math.sin(a), r * rng.uniform(0.3, 0.55)), r * rng.uniform(0.6, 0.78), tuple(np.array(colour) * rng.uniform(0.92, 1.06)))
        for _ in range(int(150 * r)):
            a, u = rng.uniform(0, 2 * math.pi), math.sqrt(rng.uniform(0, 1)) * 0.6
            s.leaf((x - 0.12 + r * u * math.cos(a), y + 0.1 + r * u * math.sin(a), r * 1.28 - 0.35 * r * u), rng.uniform(0.04, 0.08), _tint(rng, (98, 112, 58), 14), tuple(rng.normal(0, 0.3, 2)), 1.4, rng.uniform(0, 3))


def crater(s, rng):
    """An old shell hole: a ring of thrown earth, dark at the bottom."""
    s.plate([(1.25 * math.cos(a), 1.2 * math.sin(a)) for a in np.linspace(0, 2 * math.pi, 26)[:-1]], 0.01, (44, 36, 28))
    s.plate([(0.7 * math.cos(a) + 0.08, 0.66 * math.sin(a) + 0.08) for a in np.linspace(0, 2 * math.pi, 20)[:-1]], 0.015, (28, 24, 20))
    for _ in range(1300):
        a = rng.uniform(0, 2 * math.pi)
        r = 1.42 + rng.normal(0, 0.2)
        z = 0.34 * math.exp(-((r - 1.42) / 0.26) ** 2)
        s.leaf((r * math.cos(a), r * math.sin(a), z + 0.02), rng.uniform(0.05, 0.12), _tint(rng, EARTH[rng.integers(4)], 14),
               ((r - 1.42) * 1.6 * math.cos(a) + rng.normal(0, 0.25), (r - 1.42) * 1.6 * math.sin(a) + rng.normal(0, 0.25)), 1.4, rng.uniform(0, 3))


# name: (side of the picture in pixels, how it is made)
PROPS = {
    "cabin": (384, cabin), "tent": (216, tent), "dugout": (224, dugout), "crates": (144, crates), "sandbags": (176, sandbags),
    "wire": (272, wire), "campfire": (184, campfire), "cart": (240, cart), "truck": (272, truck), "haystack": (144, haystack),
    "fence": (304, fence), "barrels": (152, barrels), "cache": (144, cache), "windfall": (352, windfall), "boulders": (184, boulders), "crater": (216, crater),
}


def picture(name, heading, snow=False):
    size, build = PROPS[name]
    s = Solid(size, PER_METRE, turn=45 * heading, tilt=TILT, drop=0.35)
    build(s, np.random.default_rng(900 + list(PROPS).index(name)))
    if snow:
        s.snow(0.0 if name == "campfire" else 0.85)
    return s.render(grain=0.04, seed=heading, rim=0.5, depth=0.5)


def strip(name, snow=False):
    size = PROPS[name][0]
    image = Image.new("RGBA", (size * HEADINGS, size))
    for heading in range(HEADINGS):
        image.paste(picture(name, heading, snow), (heading * size, 0))
    return image
