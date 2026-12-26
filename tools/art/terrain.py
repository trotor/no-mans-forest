"""Seamless 256x256 ground textures (4 x 4 m at 64 px/m), each lit like the rest from the north-west."""
import math

import numpy as np
from PIL import Image

from .raster import periodic_noise
from .solid import SUN

SIZE = 256


def _mix(t, *colours):
    """Colours along 0..1."""
    stops = np.linspace(0, 1, len(colours))
    return np.stack([np.interp(t, stops, [c[i] for c in colours]) for i in range(3)], axis=-1)


def _noise(cells, seed, octaves=4):
    return periodic_noise(SIZE, cells, seed, octaves)


def _lit(rgb, height, strength):
    """The bumps of the ground in the low sun."""
    dx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * strength
    dy = (np.roll(height, 1, 0) - np.roll(height, -1, 0)) * strength
    light = (-dx * SUN[0] - dy * SUN[1] + SUN[2]) / np.sqrt(dx * dx + dy * dy + 1) / SUN[2]
    return rgb * np.clip(light, 0.55, 1.5)[..., None]


class _Ground:
    def __init__(self, rgb, height):
        self.rgb, self.height = rgb.astype(float), height.copy()

    def stroke(self, x, y, angle, length, colour, rise=0.0, width=1, strength=1.0):
        """A blade, a needle, a twig: runs over the edge and in again on the other side."""
        for i in range(int(length)):
            px, py = x + math.cos(angle) * i, y + math.sin(angle) * i
            for w in range(width):
                a, b = int(py + w * math.cos(angle)) % SIZE, int(px - w * math.sin(angle)) % SIZE
                self.rgb[a, b] = self.rgb[a, b] * (1 - strength) + np.array(colour) * strength
                self.height[a, b] += rise

    def dot(self, x, y, r, colour, rise=0.0, strength=1.0):
        n = int(math.ceil(r))
        for dy in range(-n, n + 1):
            for dx in range(-n, n + 1):
                q = 1 - (dx * dx + dy * dy) / (r * r)
                if q <= 0:
                    continue
                a, b = int(y + dy) % SIZE, int(x + dx) % SIZE
                self.rgb[a, b] = self.rgb[a, b] * (1 - strength) + np.array(colour) * strength
                self.height[a, b] += rise * math.sqrt(q)

    def image(self, strength):
        return Image.fromarray(np.clip(_lit(self.rgb, self.height, strength), 0, 255).round().astype(np.uint8), "RGB")


def _around(rng, colour, by=9):
    return np.array(colour) + rng.normal(0, by) + rng.normal(0, by * 0.3, 3)


def grass(seed):
    """A meadow no one has mown: tussocks, bent blades, the straw of last year."""
    rng = np.random.default_rng(seed)
    height = 0.7 * _noise(8, seed) + 0.3 * _noise(32, seed + 1, 3)
    g = _Ground(_mix(0.55 * _noise(4, seed + 2) + 0.45 * height, (66, 84, 40), (88, 108, 48), (112, 128, 58)), height)
    for _ in range(5200):
        x, y = rng.uniform(0, SIZE, 2)
        tone = [(78, 100, 44), (104, 124, 54), (132, 144, 68), (160, 154, 92)][min(3, int(rng.exponential(1.0)))]
        g.stroke(x, y, rng.normal(-1.2, 0.7), rng.uniform(4, 11), _around(rng, tone), 0.05, strength=0.55)
    return g.image(1.6)


def forest(seed):
    """The floor of the forest: needle litter, cushions of moss, bilberry, cones and twigs."""
    rng = np.random.default_rng(seed)
    height = 0.6 * _noise(8, seed) + 0.4 * _noise(32, seed + 1, 3)
    mossy = np.clip((_noise(4, seed + 3) * 0.7 + _noise(16, seed + 4) * 0.3 - 0.56) / 0.16, 0, 1)
    litter = _mix(height, (60, 52, 36), (82, 70, 46), (102, 86, 56))
    moss = _mix(_noise(32, seed + 5, 3), (56, 70, 36), (76, 90, 42), (98, 110, 54))
    g = _Ground(litter * (1 - mossy[..., None]) + moss * mossy[..., None], height + mossy * 0.35 * (0.6 + 0.4 * _noise(64, seed + 6, 2)))
    for _ in range(3800):  # needles
        x, y = rng.uniform(0, SIZE, 2)
        if mossy[int(y), int(x)] > 0.6 and rng.random() < 0.8:
            continue
        g.stroke(x, y, rng.uniform(0, math.pi), rng.uniform(3, 6), _around(rng, (138, 100, 62) if rng.random() < 0.6 else (58, 44, 32), 12), 0.03, strength=0.6)
    for _ in range(900):  # bilberry
        x, y = rng.uniform(0, SIZE, 2)
        if mossy[int(y), int(x)] > 0.25:
            g.dot(x, y, rng.uniform(1.2, 2.2), _around(rng, (78, 104, 46), 12), 0.12, 0.75)
    for _ in range(26):  # twigs
        g.stroke(*rng.uniform(0, SIZE, 2), rng.uniform(0, math.pi), rng.uniform(12, 30), _around(rng, (120, 100, 80)), 0.16, width=2, strength=0.85)
    for _ in range(18):  # cones
        g.dot(*rng.uniform(0, SIZE, 2), 2.6, _around(rng, (112, 76, 48)), 0.3)
    return g.image(1.5)


def swamp(seed):
    """Open bog: hummocks of peat moss in rust and pale green, brown water between."""
    rng = np.random.default_rng(seed)
    height = 0.65 * _noise(4, seed) + 0.35 * _noise(16, seed + 1)
    wet = np.clip((0.40 - height) / 0.09, 0, 1)
    peat = _mix(0.6 * _noise(8, seed + 2) + 0.4 * _noise(32, seed + 3, 3), (92, 72, 46), (112, 104, 56), (136, 134, 72), (124, 88, 54))
    g = _Ground(peat * (1 - wet[..., None]) + np.array([46, 52, 48]) * wet[..., None], np.maximum(height, 0.36) + 0.12 * (1 - wet) * _noise(64, seed + 4, 2))
    for _ in range(2200):
        x, y = rng.uniform(0, SIZE, 2)
        if wet[int(y), int(x)] < 0.5:
            g.stroke(x, y, rng.normal(-1.4, 0.4), rng.uniform(4, 11), _around(rng, (166, 152, 94) if rng.random() < 0.5 else (112, 122, 64)), 0.04, strength=0.55)
    return g.image(1.8)


def road(seed):
    """A sandy cart road: packed earth, gravel, a little grass where no wheel goes."""
    rng = np.random.default_rng(seed)
    height = 0.5 * _noise(8, seed) + 0.5 * _noise(32, seed + 1, 3)
    g = _Ground(_mix(0.5 * _noise(4, seed + 2) + 0.5 * height, (118, 94, 66), (144, 118, 84), (168, 142, 104)), height * 0.5)
    for _ in range(900):
        g.dot(*rng.uniform(0, SIZE, 2), rng.uniform(0.8, 2.3), _around(rng, [(150, 140, 124), (120, 108, 92), (178, 164, 140)][rng.integers(3)]), 0.22, 0.8)
    for _ in range(260):
        g.stroke(*rng.uniform(0, SIZE, 2), rng.normal(-1.3, 0.6), rng.uniform(3, 7), _around(rng, (112, 122, 62)), 0.05, strength=0.5)
    return g.image(1.1)


def water(seed):
    """Lake water: deep and cold, long soft ripples."""
    v = 0.6 * _noise(4, seed) + 0.4 * _noise(16, seed + 1)
    return Image.fromarray(np.clip(_lit(_mix(v, (36, 58, 68), (48, 76, 88), (64, 96, 106)), v, 2.0), 0, 255).round().astype(np.uint8), "RGB")


TEXTURES = {"grass": grass, "forest": forest, "swamp": swamp, "road": road, "water": water}
