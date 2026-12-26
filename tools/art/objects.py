"""What stands and grows on the battlefield, seen from above: trees, stones, undergrowth, and the soft shade under them."""
import math

import numpy as np
from PIL import Image

from .solid import Solid

PER_METRE = 64  # art pixels to a metre; the world's own measure is 32

SPRUCE = [(38, 62, 44), (46, 78, 50), (58, 94, 56), (78, 114, 62)]
PINE = [(76, 104, 66), (94, 122, 72), (116, 142, 82), (138, 158, 94)]
BIRCH = [(68, 96, 52), (82, 114, 58), (98, 130, 68), (120, 146, 84)]
PINE_BARK, BIRCH_BARK = (176, 104, 62), (214, 208, 192)
DEAD = [(118, 112, 104), (146, 140, 130), (172, 166, 154)]
STONE = [(118, 118, 112), (136, 134, 126), (152, 150, 140)]
LICHEN = (168, 176, 140)
MOSS = [(84, 106, 44), (104, 126, 52), (124, 144, 62)]
GRASS = [(96, 122, 52), (118, 142, 60), (142, 160, 74), (170, 172, 96)]
WOOD = [(104, 80, 58), (138, 108, 78), (186, 152, 108)]


def _solid(size):
    return Solid(size, PER_METRE)


def _tint(rng, colour, by=10):
    return tuple(np.clip(np.array(colour) + rng.normal(0, by * 0.5) + rng.normal(0, by * 0.35, 3), 0, 255))


def spruce(variant):
    """A Norway spruce: whorl upon whorl of drooping branches, feathered with twigs, to a pale leader at the top."""
    rng = np.random.default_rng(100 + variant)
    s = _solid(192)
    reach, height = 1.28 + 0.05 * (variant % 3), 3.0
    lean = rng.uniform(-0.1, 0.1, 2)
    crowded = rng.uniform(0, 2 * math.pi)  # the side a neighbour keeps short
    levels = 10
    for level in range(levels):
        t = level / (levels - 1)
        r, z = reach * (1 - t) ** 0.85 + 0.1, height * (0.15 + 0.8 * t)
        cx, cy = lean * t
        count = max(5, int(13 - 7 * t))
        start = rng.uniform(0, 2 * math.pi)
        for i in range(count):
            a = start + 2 * math.pi * i / count + rng.normal(0, 0.12)
            length = r * rng.uniform(0.78, 1.08) * (1 - 0.22 * max(0.0, math.cos(a - crowded)))
            droop = 0.42 * length
            dx, dy = math.cos(a), math.sin(a)
            tone = SPRUCE[min(3, int(t * 2.2 + rng.uniform(0, 1.3)))]
            tip = (cx + dx * length, cy + dy * length, z - droop)
            s.limb((cx, cy, z), tip, 0.035, 0.022, _tint(rng, tone, 8))
            twigs = max(2, int(length / 0.12))
            for j in range(1, twigs + 1):
                q = j / twigs
                bx, by, bz = cx + dx * length * q, cy + dy * length * q, z - droop * q * q
                out = (0.10 + 0.20 * (1 - q)) * (0.5 + 0.5 * length)
                for side in (-1, 1):
                    b = a + side * rng.uniform(0.6, 0.95)
                    s.limb((bx, by, bz), (bx + math.cos(b) * out, by + math.sin(b) * out, bz - out * 0.45), 0.03, 0.016,
                           _tint(rng, SPRUCE[min(3, int(q * 1.6 + t * 1.6 + rng.uniform(0, 0.8)))], 10))
    s.limb((*lean, height * 0.95), (*(lean * 1.05), height * 1.05), 0.04, 0.02, (138, 160, 92))
    return s.render(grain=0.05, seed=variant, depth=0.5)


def _tufts(s, rng, centre, r, count, colours, size, flat=0.6):
    """A cushion of foliage: small scraps over a low dome."""
    for _ in range(count):
        a, u = rng.uniform(0, 2 * math.pi), math.sqrt(rng.uniform(0, 1))
        x, y = r * u * math.cos(a), r * u * math.sin(a)
        z = r * flat * math.sqrt(max(0, 1 - u * u)) + rng.normal(0, r * 0.08)
        lean = (x / r * 0.8 + rng.normal(0, 0.35), y / r * 0.8 + rng.normal(0, 0.35))
        tone = colours[min(len(colours) - 1, int((1 - u * 0.7) * len(colours) * rng.uniform(0.55, 1.05)))]
        s.leaf((centre[0] + x, centre[1] + y, centre[2] + z), size * rng.uniform(0.7, 1.25), _tint(rng, tone, 14), lean, rng.uniform(1, 1.7), rng.uniform(0, math.pi))


def pine(variant):
    """A Scots pine: a few flat cushions of long needles on red-brown boughs, daylight between them."""
    rng = np.random.default_rng(500 + variant)
    s = _solid(192)
    top = np.array([*rng.uniform(-0.15, 0.15, 2), 2.3])
    s.limb((0, 0, 0), tuple(top), 0.11, 0.05, PINE_BARK)
    boughs = 10 + variant % 3 * 2
    start = rng.uniform(0, 2 * math.pi)
    for i in range(boughs):
        a = start + i * 2.4 + rng.normal(0, 0.2)
        far = rng.uniform(0.35, 0.95)
        z = 1.2 + 1.0 * (1 - far) + rng.uniform(-0.1, 0.25)
        end = (far * math.cos(a), far * math.sin(a), z)
        s.limb((top[0] * 0.6, top[1] * 0.6, z - 0.25), end, 0.045, 0.025, PINE_BARK)
        r = rng.uniform(0.3, 0.46)
        for _ in range(int(r * 520)):
            b, u = rng.uniform(0, 2 * math.pi), math.sqrt(rng.uniform(0, 1))
            x, y = end[0] + r * u * math.cos(b), end[1] + r * u * math.sin(b)
            zz = end[2] + 0.45 * r * math.sqrt(1 - u * u) + rng.normal(0, 0.02)
            c, l = rng.uniform(0, 2 * math.pi), rng.uniform(0.05, 0.1)
            tone = PINE[min(3, int((1.15 - u) * 3.2 * rng.uniform(0.6, 1.1)))]
            s.limb((x, y, zz), (x + l * math.cos(c), y + l * math.sin(c), zz + 0.03), 0.018, 0.01, _tint(rng, tone, 14))
    _tufts(s, rng, (top[0], top[1], 2.2), 0.3, 110, PINE, 0.045)
    return s.render(grain=0.05, seed=variant, depth=0.55)


def birch(variant):
    """A birch: a loose cloud of small bright leaves in bunches, a white limb showing here and there."""
    rng = np.random.default_rng(200 + variant)
    s = _solid(160)
    for i in range(5):
        a = i * 1.26 + rng.uniform(0, 0.8)
        far = rng.uniform(0.5, 0.85)
        s.limb((0, 0, 0.6), (far * math.cos(a), far * math.sin(a), 1.5), 0.04, 0.015, BIRCH_BARK)
    bunches = 15 + variant * 2
    for i in range(bunches):
        a, far = i * 2.4 + rng.normal(0, 0.3), 0.86 * math.sqrt((i + 0.4) / bunches) * rng.uniform(0.85, 1.1)
        z = 1.2 + 1.1 * math.sqrt(max(0, 1 - far * far)) + rng.uniform(-0.15, 0.15)
        _tufts(s, rng, (far * math.cos(a), far * math.sin(a), z), rng.uniform(0.2, 0.31), 85, BIRCH, 0.036, 0.75)
    return s.render(grain=0.04, seed=variant, depth=0.45)


def snag(variant):
    """A dead pine still standing (kelo): silver limbs, broken short."""
    rng = np.random.default_rng(600 + variant)
    s = _solid(160)
    s.limb((0, 0, 0), (0.05, 0.05, 2.4), 0.12, 0.06, DEAD[1])
    for i in range(8 + variant * 2):
        a, l, z = i * 2.4 + rng.normal(0, 0.3), rng.uniform(0.35, 0.95), rng.uniform(1.0, 2.1)
        end = (l * math.cos(a), l * math.sin(a), z + 0.1)
        s.limb((0, 0, z), end, 0.045, 0.018, _tint(rng, DEAD[i % 3], 8))
        for q in (0.5, 0.75):
            b = a + rng.choice([-1, 1]) * rng.uniform(0.5, 0.9)
            s.limb((end[0] * q, end[1] * q, z + 0.05), (end[0] * q + 0.2 * math.cos(b), end[1] * q + 0.2 * math.sin(b), z + 0.12), 0.02, 0.01, DEAD[2])
    return s.render(grain=0.06, seed=variant, rim=0.35)


def juniper(variant):
    rng = np.random.default_rng(700 + variant)
    s = _solid(80)
    for i in range(6 + variant):
        x, y = rng.uniform(-0.24, 0.24) * (1 + 0.25 * variant), rng.uniform(-0.24, 0.24)
        _tufts(s, rng, (x, y, 0.3), 0.19, 45, [(62, 84, 66), (78, 102, 78), (100, 122, 92)], 0.028, 1.2)
    return s.render(grain=0.05, seed=variant)


def bush(variant):
    rng = np.random.default_rng(400 + variant)
    s = _solid(80)
    for i in range(8):
        a, far = i * 2.4 + rng.uniform(0, 0.5), 0.36 * math.sqrt(i / 8)
        _tufts(s, rng, (far * math.cos(a), far * math.sin(a), 0.35 + 0.2 * (1 - far)), rng.uniform(0.14, 0.2), 45,
               [(72, 94, 50), (90, 112, 56), (112, 130, 66)], 0.034, 0.9)
    return s.render(grain=0.04, seed=variant)


def rock(variant):
    """A boulder the ice left: worn facets, lichen on its back."""
    rng = np.random.default_rng(300 + variant)
    s = _solid(64)
    for i in range(9):
        a, far = rng.uniform(0, 2 * math.pi), rng.uniform(0, 0.17)
        s.ball((far * math.cos(a) * 1.2, far * math.sin(a), 0.05), rng.uniform(0.17, 0.27), _tint(rng, STONE[i % 3], 8))
    for _ in range(10):
        a, far = rng.uniform(0, 2 * math.pi), rng.uniform(0, 0.2)
        s.leaf((far * math.cos(a), far * math.sin(a), 0.3), rng.uniform(0.02, 0.05), _tint(rng, LICHEN, 10), (rng.normal(0, 0.3), rng.normal(0, 0.3)))
    return s.render(grain=0.09, seed=variant, rim=0.5)


def stump(variant):
    rng = np.random.default_rng(650 + variant)
    s = _solid(64)
    for i in range(6):
        a = i * 1.05 + rng.uniform(-0.2, 0.2)
        s.limb((0.12 * math.cos(a), 0.12 * math.sin(a), 0.14), (0.36 * math.cos(a), 0.36 * math.sin(a), 0), 0.07, 0.03, _tint(rng, WOOD[0], 8))
    ring = [(0.21 * math.cos(i * math.pi / 12), 0.2 * math.sin(i * math.pi / 12)) for i in range(24)]
    s.plate([(x * 1.12, y * 1.12) for x, y in ring], 0.3, WOOD[0])
    for q, tone in ((1.0, WOOD[2]), (0.72, WOOD[1]), (0.6, WOOD[2]), (0.36, WOOD[1]), (0.24, WOOD[2])):
        s.plate([(x * q, y * q) for x, y in ring], 0.31 + (1 - q) * 0.001, tone)
    if variant % 2:
        _tufts(s, rng, (-0.12, -0.12, 0.28), 0.12, 40, MOSS, 0.024, 0.4)
    return s.render(grain=0.05, seed=variant, rim=0.4)


def log(variant):
    """A fallen tree lying east-west, 3 m long (the game turns and stretches it), broken branches and moss on it."""
    rng = np.random.default_rng(600 + variant)
    s = _solid(192)
    for i in range(9):  # the bark in plates along the trunk
        y = -0.11 + 0.22 * i / 8
        z = 0.12 + math.sqrt(max(0, 0.0165 - y * y))
        s.limb((-1.42 + rng.uniform(0, 0.05), y * 1.1, z), (1.42 - rng.uniform(0, 0.05), y * 0.75, z * 0.92), 0.036, 0.028, _tint(rng, WOOD[0], 16))
    s.ball((1.42, 0, 0.14), 0.085, WOOD[2])
    for _ in range(4 + variant):
        x, side = rng.uniform(-1.1, 1.2), rng.choice([-1, 1])
        s.limb((x, 0, 0.18), (x + rng.uniform(0.05, 0.3), side * rng.uniform(0.28, 0.5), 0.25), 0.032, 0.012, _tint(rng, WOOD[0], 10))
    for _ in range(3):
        _tufts(s, rng, (rng.uniform(-1.2, 0.6), rng.uniform(-0.03, 0.06), 0.2), 0.14, 60, MOSS, 0.024, 0.3)
    return s.render(grain=0.07, seed=variant, rim=0.35)


def fern(variant):
    rng = np.random.default_rng(700 + variant)
    s = _solid(64)
    fronds = 7 + variant
    for i in range(fronds):
        a, l = 2 * math.pi * i / fronds + rng.normal(0, 0.12), rng.uniform(0.34, 0.45)
        tone = _tint(rng, GRASS[i % 2], 10)
        for j in range(9):
            q = (j + 1) / 9
            x, y, z = l * q * math.cos(a), l * q * math.sin(a), 0.3 + 0.12 * math.sin(q * 2.6)
            w = 0.10 * math.sin(math.pi * min(1, q * 0.85 + 0.12))
            for side in (-1, 1):
                b = a + side * 1.15
                s.limb((x, y, z), (x + w * math.cos(b), y + w * math.sin(b), z - 0.02), 0.013, 0.008, tone)
    return s.render(grain=0.03, seed=variant)


def moss(variant):
    rng = np.random.default_rng(800 + variant)
    s = _solid(64)
    for i in range(6):
        x, y = rng.uniform(-0.24, 0.24), rng.uniform(-0.24, 0.24)
        _tufts(s, rng, (x, y, 0.0), rng.uniform(0.12, 0.2), 60, MOSS, 0.022, 0.4)
    return s.render(grain=0.06, seed=variant)


def _blades(s, rng, count, reach, colours, thick=0.014):
    for _ in range(count):
        a, l = rng.uniform(0, 2 * math.pi), rng.uniform(0.55, 1) * reach
        x, y = rng.uniform(-0.06, 0.06, 2)
        mid = (x + l * 0.55 * math.cos(a), y + l * 0.55 * math.sin(a), 0.24)
        tone = _tint(rng, colours[rng.integers(len(colours))], 12)
        s.limb((x, y, 0), mid, thick, thick * 0.9, tone)
        s.limb(mid, (x + l * math.cos(a + 0.2), y + l * math.sin(a + 0.2), 0.16), thick * 0.9, thick * 0.4, tone)


def tuft(variant):
    rng = np.random.default_rng(900 + variant)
    s = _solid(48)
    _blades(s, rng, 22, 0.32, GRASS)
    return s.render(seed=variant)


def flowers(variant):
    """Cow parsley, buttercups, and willowherb."""
    rng = np.random.default_rng(1000 + variant)
    s = _solid(48)
    _blades(s, rng, 10, 0.24, GRASS[:2])
    colour = [(240, 238, 222), (244, 208, 72), (206, 104, 164)][variant % 3]
    for _ in range(7):
        x, y = rng.uniform(-0.24, 0.24, 2)
        for i in range(5):
            s.ball((x + 0.024 * math.cos(i * 1.26), y + 0.024 * math.sin(i * 1.26), 0.35), 0.018, _tint(rng, colour, 8))
    return s.render(seed=variant)


def sedge(variant):
    rng = np.random.default_rng(1100 + variant)
    s = _solid(64)
    _blades(s, rng, 34, 0.42, [(112, 122, 70), (136, 138, 80), (164, 152, 94), (92, 106, 66)])
    return s.render(seed=variant)


def cotton(variant):
    rng = np.random.default_rng(1200 + variant)
    s = _solid(48)
    _blades(s, rng, 8, 0.22, [(112, 122, 70), (136, 138, 80)], 0.01)
    for _ in range(6):
        x, y = rng.uniform(-0.25, 0.25, 2)
        for _ in range(5):
            s.ball((x + rng.normal(0, 0.018), y + rng.normal(0, 0.018), 0.35), 0.026, (246, 244, 234))
    return s.render(seed=variant)


def _water(variant, size, rx, ry, rim_colour, deep):
    """Still water in a hollow: a dark mirror, a pale streak of sky, a soft wet edge."""
    rng = np.random.default_rng(1300 + variant)
    yy, xx = np.mgrid[0:size, 0:size]
    x, y = (xx + 0.5 - size / 2) / PER_METRE, (yy + 0.5 - size / 2) / PER_METRE
    a = np.arctan2(y, x)
    wob = 1 + sum(rng.uniform(0.04, 0.1) * np.cos(n * a + rng.uniform(0, 6.28)) for n in (2, 3, 5))
    d = np.sqrt((x / rx) ** 2 + (y / ry) ** 2) / wob
    sky = np.clip(1 - np.abs((x + y) * 2.4 + 0.25 * rng.uniform(-1, 1)) * 2.2, 0, 1) * np.clip(1 - d, 0, 1)
    rgb = np.array(deep)[None, None] + sky[..., None] * np.array([96, 112, 118])
    edge = np.clip((d - 0.78) / 0.2, 0, 1)[..., None]
    rgb = rgb * (1 - edge) + np.array(rim_colour) * edge
    alpha = np.clip((1.06 - d) / 0.2, 0, 1) * 235
    return Image.fromarray(np.dstack([np.clip(rgb, 0, 255), alpha]).astype(np.uint8), "RGBA")


def pool(variant):
    return _water(variant, 96, 0.6, 0.46, (52, 56, 40), (30, 40, 42))


def puddle(variant):
    return _water(variant + 5, 80, 0.44, 0.24 + 0.04 * variant, (84, 66, 46), (62, 64, 60))


def shadow(_variant):
    """The soft shade under and beside a thing; the game stretches it away from the sun."""
    size = 128
    yy, xx = np.mgrid[0:size, 0:size]
    d = np.sqrt(((xx - 63.5) / 61.0) ** 2 + ((yy - 63.5) / 61.0) ** 2)
    alpha = np.clip(1.0 - d, 0.0, 1.0) ** 0.75 * 190
    arr = np.zeros((size, size, 4), dtype=np.uint8)
    arr[..., :3] = (10, 16, 22)
    arr[..., 3] = alpha.astype(np.uint8)
    arr[arr[..., 3] == 0] = 0
    return Image.fromarray(arr, "RGBA")


def blood(variant):
    rng = np.random.default_rng(500 + variant)
    size = 128
    yy, xx = np.mgrid[0:size, 0:size]
    field = np.zeros((size, size))
    for _ in range(9):
        cx, cy, r = 64 + rng.uniform(-20, 20), 64 + rng.uniform(-16, 16), rng.uniform(9, 19)
        field += np.exp(-((xx - cx) ** 2 + (yy - cy) ** 2) / (r * r))
    for _ in range(14):
        a, far, r = rng.uniform(0, 6.28), rng.uniform(30, 48), rng.uniform(1.2, 3)
        field += np.exp(-((xx - 64 - far * math.cos(a)) ** 2 + (yy - 64 - far * math.sin(a)) ** 2) / (r * r))
    alpha = np.clip((field - 0.45) / 0.25, 0, 1)
    thick = np.clip((field - 0.6) / 1.6, 0, 1)[..., None]
    rgb = np.array([112, 24, 18]) * (1 - thick) + np.array([66, 12, 10]) * thick
    out = np.dstack([rgb, alpha * 225]).astype(np.uint8)
    out[out[..., 3] == 0] = 0
    return Image.fromarray(out, "RGBA")


OBJECTS = {
    "spruce": (192, 6, spruce),
    "birch": (160, 5, birch),
    "pine": (192, 5, pine),
    "rock": (64, 4, rock),
    "bush": (80, 4, bush),
    "shadow": (128, 1, shadow),
    "blood": (128, 2, blood),
    "stump": (64, 2, stump),
    "log": (192, 3, log),
    "fern": (64, 3, fern),
    "moss": (64, 3, moss),
    "tuft": (48, 4, tuft),
    "flowers": (48, 3, flowers),
    "sedge": (64, 3, sedge),
    "cotton": (48, 2, cotton),
    "pool": (96, 2, pool),
    "puddle": (80, 2, puddle),
    "snag": (160, 3, snag),
    "juniper": (80, 3, juniper),
}


def strip(name):
    size, count, make = OBJECTS[name]
    out = Image.new("RGBA", (size * count, size), (0, 0, 0, 0))
    for i in range(count):
        out.paste(make(i), (i * size, 0))
    return out
