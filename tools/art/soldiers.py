"""The soldiers: a jointed figure in the round, posed for each step and seen from above and a little from the south, so that
a man has a helmet, shoulders and legs and not only a hat. Rendered to 8-direction animation sheets."""
import math

import numpy as np
from PIL import Image

from .solid import Solid

CELL = 96
PER_METRE = 48  # art pixels to a metre: a cell is 2 x 2 m
TILT = 32       # degrees from straight above
DROP = 0.42     # his feet this far below the middle of the cell, or his helmet would not fit
DIRECTIONS = ["N", "NE", "E", "SE", "S", "SW", "W", "NW"]
ANIMATIONS = [("idle", 1, 0), ("walk", 6, 120), ("run", 6, 180), ("crouch", 1, 0), ("prone", 1, 0), ("crawl", 4, 60), ("dead", 1, 0)]
MAX_FRAMES = 6

SKIN = (214, 160, 122)
STOCK, METAL = (134, 84, 48), (70, 74, 80)

FACTIONS = {
    # The Finn in field grey with a grey-green helmet and a leather belt and boots; the Red Army man in khaki with a
    # rolled coat over his shoulder and an olive helmet.
    "finnish": {"cloth": (122, 134, 118), "legs": (102, 112, 100), "helmet": (92, 108, 88), "boot": (62, 50, 40), "belt": (108, 72, 42), "bag": (150, 142, 112)},
    "soviet": {"cloth": (186, 156, 98), "legs": (162, 134, 84), "helmet": (84, 104, 58), "boot": (54, 46, 40), "belt": (112, 80, 46), "bag": (152, 122, 78)},
}

# What a supporter may dress our men in (spec 2026-12-26-tips-design §7), for the eye only. Beside the colours: the hat, a long
# coat, and patches on the cloth. All of them keep away from the khaki of the other side.
OUTFITS = {
    "finnish_summer": {"cloth": (196, 204, 196), "legs": (132, 142, 136), "helmet": (150, 162, 150), "boot": (62, 50, 40), "belt": (108, 72, 42), "bag": (150, 142, 112)},
    "finnish_snow": {"cloth": (236, 240, 246), "legs": (226, 231, 240), "helmet": (232, 237, 244), "boot": (74, 64, 56), "belt": (112, 80, 52), "bag": (206, 210, 214)},
    "finnish_winter": {"cloth": (92, 102, 108), "legs": (80, 88, 94), "helmet": (128, 104, 80), "boot": (52, 44, 38), "belt": (104, 70, 42), "bag": (140, 134, 112)},
    "finnish_camouflage": {"cloth": (112, 130, 78), "legs": (96, 104, 88), "helmet": (84, 100, 66), "boot": (62, 50, 40), "belt": (92, 64, 40), "bag": (118, 114, 82)},
}
STYLES = {
    "soviet": {"roll": True},
    "finnish_summer": {"hat": "cap"},
    "finnish_winter": {"hat": "fur", "coat": True},
    "finnish_camouflage": {"hat": "twigs", "patches": ((66, 84, 50), (128, 98, 62))},
}
LOOKS = {**FACTIONS, **OUTFITS}


class _Body:
    """The man in his own space: x to his right, y ahead, z up, in metres."""

    def __init__(self, solid, colours, style=None):
        self.s, self.c, self.style = solid, colours, style or {}
        self.hat, self.patches, self.shade = self.style.get("hat", "helmet"), self.style.get("patches", ()), 1.0

    def cloth(self, a, b, ra, rb, part="cloth"):
        """A sleeve or a side of the blouse, with its patches."""
        self.s.limb(a, b, ra, rb, self.c[part])
        if not self.patches:
            return
        a, b = np.array(a, float), np.array(b, float)
        along = b - a
        length = np.linalg.norm(along)
        if length < 1e-6:
            return
        along /= length
        one = np.cross(along, (0, 0, 1) if abs(along[2]) < 0.9 else (0, 1, 0))
        one /= np.linalg.norm(one)
        other = np.cross(along, one)
        for i in range(max(3, int(length / 0.045))):
            t, turn = (i * 0.37 + 0.13) % 1, i * 2.4
            r = ra + (rb - ra) * t
            tone = tuple(v * self.shade for v in self.patches[i % len(self.patches)])
            self.s.ball(tuple(a + along * length * t + (one * math.cos(turn) + other * math.sin(turn)) * r * 0.56), r * 0.54, tone)

    def leg(self, side, foot, knee, hip):
        c = self.c
        self.s.limb(hip, knee, 0.1, 0.078, c["legs"])
        if self.style.get("coat"):  # its skirts, down over the knee
            h, k = np.array(hip), np.array(knee)
            self.s.limb(hip, tuple(h + (k - h) * 1.12), 0.125, 0.135, c["cloth"])
        self.s.limb(knee, foot, 0.074, 0.062, c["boot"])
        fx, fy, fz = foot
        self.s.limb((fx, fy - 0.03, fz), (fx + side * 0.02, fy + 0.15, fz), 0.062, 0.05, c["boot"])

    def torso(self, hip, neck):
        c, s = self.c, self.s
        hx, hy, hz = hip
        nx, ny, nz = neck
        for side in (-1, 1):
            self.cloth((hx + side * 0.075, hy, hz), (nx + side * 0.1, ny, nz - 0.1), 0.125, 0.135)
        self.cloth((nx - 0.17, ny, nz - 0.06), (nx + 0.17, ny, nz - 0.06), 0.1, 0.1)
        # The belt, and the braces up from it.
        at = 0.18
        bx, by, bz = hx + (nx - hx) * at, hy + (ny - hy) * at, hz + (nz - hz) * at
        s.limb((bx - 0.09, by, bz), (bx + 0.09, by, bz), 0.142, 0.142, c["belt"])

    def arm(self, side, neck, elbow, hand):
        shoulder = (neck[0] + side * 0.2, neck[1], neck[2] - 0.07)
        self.cloth(shoulder, elbow, 0.08, 0.066)
        self.cloth(elbow, hand, 0.064, 0.05)
        self.s.ball(hand, 0.055, SKIN)

    def head(self, at, down=(0.0, 0.0)):
        """The face under the rim, the dome, and the rim flared out over the neck and ears."""
        x, y, z = at
        self.s.ball((x + down[0], y + 0.035 + down[1], z - 0.05), 0.108, SKIN)
        helmet = self.c["helmet"]
        dark = tuple(v * 0.82 for v in helmet)
        if self.hat == "cap":  # the field cap: a soft crown and a peak over the eyes
            for side in (-1, 0, 1):
                self.s.ball((x + side * 0.05, y + 0.135 - abs(side) * 0.02, z + 0.005), 0.05, tuple(v * 0.62 for v in helmet))
            self.s.limb((x, y - 0.03, z + 0.015), (x, y + 0.03, z + 0.02), 0.115, 0.112, helmet)
            self.s.limb((x, y - 0.03, z + 0.055), (x, y + 0.03, z + 0.06), 0.095, 0.09, helmet)
            return
        if self.hat == "fur":  # the flaps tied up, the fur all round
            for i in range(12):
                a = i * 2 * math.pi / 12
                self.s.ball((x + 0.105 * math.cos(a), y + 0.115 * math.sin(a), z + 0.03), 0.055, dark if i % 2 else helmet)
            self.s.ball((x, y, z + 0.07), 0.105, self.c["cloth"])
            return
        for i in range(14):
            a = i * 2 * math.pi / 14
            self.s.ball((x + 0.125 * math.cos(a), y + 0.14 * math.sin(a), z + 0.0), 0.038, dark)
        self.s.limb((x, y - 0.012, z + 0.03), (x, y + 0.012, z + 0.03), 0.142, 0.142, helmet)
        if self.hat == "twigs":
            for i in range(9):
                a, far = i * 2.4, 0.05 + 0.1 * (i % 3) / 2
                tone = ((92, 128, 54), (118, 148, 66), (66, 98, 46))[i % 3]
                self.s.leaf((x + far * math.cos(a), y + far * math.sin(a), z + 0.185 - far * 0.35), 0.034, tone, lean=(0.4 * math.cos(a), 0.4 * math.sin(a)), long=2.0, turn=a)

    def rifle(self, butt, muzzle):
        b, m = np.array(butt), np.array(muzzle)
        at = lambda q: tuple(b + (m - b) * q)
        self.s.limb(at(0), at(0.24), 0.048, 0.032, STOCK)
        self.s.limb(at(0.24), at(0.68), 0.036, 0.03, STOCK)
        self.s.limb(at(0.66), at(1), 0.021, 0.019, METAL)

    def kit(self, hip, neck):
        """Behind and beside: the bread bag, and the Red Army man's rolled coat from shoulder to hip."""
        s, c = self.s, self.c
        hx, hy, hz = hip
        nx, ny, nz = neck
        s.limb((hx + 0.16, hy - 0.1, hz + 0.02), (hx + 0.1, hy - 0.16, hz + 0.02), 0.075, 0.075, c["bag"])
        if self.style.get("roll"):
            roll = tuple(v * 0.88 for v in c["cloth"])
            s.limb((nx - 0.17, ny - 0.02, nz + 0.0), (nx + 0.02, ny - 0.14, nz - 0.16), 0.062, 0.062, roll)
            s.limb((nx + 0.02, ny - 0.14, nz - 0.16), (hx + 0.17, hy - 0.06, hz + 0.1), 0.062, 0.062, roll)
        else:
            s.limb((nx - 0.09, ny - 0.13, nz - 0.18), (nx + 0.09, ny - 0.13, nz - 0.18), 0.09, 0.09, c["bag"])


def _upright(b, swing, lean, bob=0.0):
    """Standing, walking, running: the rifle across the chest at the ready."""
    hip, neck = (0, 0, 0.88 + bob), (0, 0.05 + lean, 1.42 + bob - lean * 0.3)
    for side in (-1, 1):
        step = swing * -side
        lift = max(0.0, -step) * 0.35 if swing else 0.0
        foot = (side * 0.11, step, 0.07 + lift)
        knee = (side * 0.115, step * 0.5 + (0.1 if swing else 0.03) + lift * 0.3, 0.47)
        b.leg(side, foot, knee, (side * 0.09, 0, hip[2] - 0.02))
    b.torso(hip, neck)
    b.kit(hip, neck)
    n, z = neck[1], neck[2]
    b.arm(1, neck, (0.3, n + 0.02, z - 0.3), (0.13, n + 0.2, z - 0.3))
    b.arm(-1, neck, (-0.27, n + 0.14, z - 0.26), (-0.1, n + 0.36, z - 0.22))
    b.rifle((0.21, n + 0.02, z - 0.28), (-0.27, n + 0.72, z - 0.12))
    b.head((0, n + 0.03, z + 0.2))


def _crouch(b):
    """On one knee, rifle at the shoulder."""
    hip, neck = (0, -0.06, 0.5), (0, 0.08, 1.0)
    b.leg(-1, (-0.13, 0.3, 0.07), (-0.14, 0.26, 0.5), (-0.09, -0.04, 0.5))
    b.leg(1, (0.13, -0.42, 0.07), (0.14, -0.02, 0.09), (0.09, -0.06, 0.48))
    b.torso(hip, neck)
    b.kit(hip, neck)
    b.arm(1, neck, (0.31, 0.16, 0.8), (0.1, 0.3, 0.94))
    b.arm(-1, neck, (-0.2, 0.3, 0.78), (0.0, 0.52, 0.95))
    b.rifle((0.13, 0.12, 1.0), (0.04, 0.98, 1.02))
    b.head((0.02, 0.12, 1.2))


def _prone(b, phase=None):
    """Flat on the ground behind the rifle; crawling, the knees and elbows work by turns."""
    swing = 0.0 if phase is None else 0.15 * math.sin(phase)
    for side, s in ((-1, swing), (1, -swing)):
        spread = 0.14 + abs(max(s, 0)) * 0.9
        b.leg(side, (side * (spread + 0.07), -0.86 + s, 0.07), (side * spread, -0.45 + s * 1.2, 0.09), (side * 0.09, -0.08, 0.13))
    hip, neck = (0, -0.08, 0.14), (0, 0.4, 0.22)
    b.torso(hip, neck)
    b.s.limb((0.12, -0.02, 0.24), (0.02, -0.06, 0.26), 0.07, 0.07, b.c["bag"])
    b.arm(1, neck, (0.31, 0.46 - swing, 0.09), (0.08, 0.62 - swing * 0.6, 0.16))
    b.arm(-1, neck, (-0.29, 0.56 + swing, 0.09), (-0.03, 0.78 + swing * 0.6, 0.16))
    b.rifle((0.12, 0.42, 0.2), (0.02, 1.1, 0.2))
    b.head((0.0, 0.52, 0.34), down=(0, 0.02))


def _dead(b):
    """On his back as he fell, one arm out, the helmet off him and the rifle beside him."""
    c = dict(b.c)
    b.c, b.shade = {k: tuple(v * 0.86 for v in tone) for k, tone in c.items()}, 0.86
    b.leg(-1, (-0.2, -0.78, 0.07), (-0.16, -0.38, 0.12), (-0.09, 0, 0.12))
    b.leg(1, (0.3, -0.66, 0.07), (0.32, -0.3, 0.16), (0.09, 0, 0.12))
    neck = (0, 0.5, 0.14)
    b.torso((0, 0.02, 0.13), neck)
    b.arm(1, neck, (0.42, 0.58, 0.08), (0.64, 0.74, 0.06))
    b.arm(-1, neck, (-0.32, 0.28, 0.1), (-0.2, 0.08, 0.2))
    b.s.ball((0.02, 0.68, 0.14), 0.105, SKIN)
    b.s.ball((0.02, 0.715, 0.13), 0.1, (112, 82, 54))
    b.s.ball((-0.36, 0.78, 0.09), 0.135 if b.hat in ("helmet", "twigs") else 0.115, b.c["helmet"])
    b.s.ball((-0.36, 0.76, 0.17), 0.085, (58, 50, 42))
    b.rifle((0.44, -0.46, 0.05), (0.62, 0.34, 0.05))


def frame(look, animation, direction, index, scale=1):
    """One man, by his side or his outfit; `scale` for a bigger picture of him than the battlefield's."""
    frames = {name: n for name, n, _ in ANIMATIONS}[animation]
    phase = 2 * math.pi * index / frames
    lying = animation in ("prone", "crawl", "dead")
    solid = Solid(CELL * scale, PER_METRE * scale, turn=45 * direction, tilt=TILT, drop=0.02 if lying else DROP)
    if animation in ("prone", "crawl"):
        solid.back = 0.13  # man and rifle together are as long as the cell
    body = _Body(solid, LOOKS[look], STYLES.get(look))
    if animation == "idle":
        _upright(body, 0.0, 0.0)
    elif animation == "walk":
        _upright(body, 0.3 * math.sin(phase), 0.03, 0.02 * abs(math.cos(phase)))
    elif animation == "run":
        _upright(body, 0.46 * math.sin(phase), 0.17, 0.05 * abs(math.cos(phase)))
    elif animation == "crouch":
        _crouch(body)
    elif animation == "dead":
        _dead(body)
    else:
        _prone(body, phase if animation == "crawl" else None)
    return solid.render(rim=0.75, depth=0.3, cast=0.75, wrap=0.35)


# The outfits on show on the support page: one row for each, three men large.
SHOW_SCALE = 3
SHOW_POSES = [("idle", 4, 0), ("walk", 3, 1), ("crouch", 5, 0)]


def show():
    side = CELL * SHOW_SCALE
    rows = ["finnish", *OUTFITS]
    out = Image.new("RGBA", (side * len(SHOW_POSES), side * len(rows)), (0, 0, 0, 0))
    for y, look in enumerate(rows):
        for x, (animation, direction, index) in enumerate(SHOW_POSES):
            out.paste(frame(look, animation, direction, index, SHOW_SCALE), (x * side, y * side))
    return out


def sheet(faction):
    out = Image.new("RGBA", (CELL * MAX_FRAMES, CELL * 8 * len(ANIMATIONS)), (0, 0, 0, 0))
    for a, (name, frames, _) in enumerate(ANIMATIONS):
        for d in range(8):
            for f in range(frames):
                out.paste(frame(faction, name, d, f), (f * CELL, (a * 8 + d) * CELL))
    return out


def sheet_meta():
    return {
        "cellSize": CELL,
        "pixelsPerMetre": PER_METRE,
        "directions": DIRECTIONS,
        "animations": {name: {"row": a * 8, "frames": frames, "strideCm": stride}
                       for a, (name, frames, stride) in enumerate(ANIMATIONS)},
    }
