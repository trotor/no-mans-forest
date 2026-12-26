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


class _Body:
    """The man in his own space: x to his right, y ahead, z up, in metres."""

    def __init__(self, solid, colours):
        self.s, self.c = solid, colours

    def leg(self, side, foot, knee, hip):
        c = self.c
        self.s.limb(hip, knee, 0.1, 0.078, c["legs"])
        self.s.limb(knee, foot, 0.074, 0.062, c["boot"])
        fx, fy, fz = foot
        self.s.limb((fx, fy - 0.03, fz), (fx + side * 0.02, fy + 0.15, fz), 0.062, 0.05, c["boot"])

    def torso(self, hip, neck):
        c, s = self.c, self.s
        hx, hy, hz = hip
        nx, ny, nz = neck
        for side in (-1, 1):
            s.limb((hx + side * 0.075, hy, hz), (nx + side * 0.1, ny, nz - 0.1), 0.125, 0.135, c["cloth"])
        s.limb((nx - 0.17, ny, nz - 0.06), (nx + 0.17, ny, nz - 0.06), 0.1, 0.1, c["cloth"])
        # The belt, and the braces up from it.
        at = 0.18
        bx, by, bz = hx + (nx - hx) * at, hy + (ny - hy) * at, hz + (nz - hz) * at
        s.limb((bx - 0.09, by, bz), (bx + 0.09, by, bz), 0.142, 0.142, c["belt"])

    def arm(self, side, neck, elbow, hand):
        shoulder = (neck[0] + side * 0.2, neck[1], neck[2] - 0.07)
        self.s.limb(shoulder, elbow, 0.08, 0.066, self.c["cloth"])
        self.s.limb(elbow, hand, 0.064, 0.05, self.c["cloth"])
        self.s.ball(hand, 0.055, SKIN)

    def head(self, at, down=(0.0, 0.0)):
        """The face under the rim, the dome, and the rim flared out over the neck and ears."""
        x, y, z = at
        self.s.ball((x + down[0], y + 0.035 + down[1], z - 0.05), 0.108, SKIN)
        helmet = self.c["helmet"]
        dark = tuple(v * 0.82 for v in helmet)
        for i in range(14):
            a = i * 2 * math.pi / 14
            self.s.ball((x + 0.125 * math.cos(a), y + 0.14 * math.sin(a), z + 0.0), 0.038, dark)
        self.s.limb((x, y - 0.012, z + 0.03), (x, y + 0.012, z + 0.03), 0.142, 0.142, helmet)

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
        if c is FACTIONS["soviet"]:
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
    b.c = {k: tuple(v * 0.86 for v in tone) for k, tone in c.items()}
    b.leg(-1, (-0.2, -0.78, 0.07), (-0.16, -0.38, 0.12), (-0.09, 0, 0.12))
    b.leg(1, (0.3, -0.66, 0.07), (0.32, -0.3, 0.16), (0.09, 0, 0.12))
    neck = (0, 0.5, 0.14)
    b.torso((0, 0.02, 0.13), neck)
    b.arm(1, neck, (0.42, 0.58, 0.08), (0.64, 0.74, 0.06))
    b.arm(-1, neck, (-0.32, 0.28, 0.1), (-0.2, 0.08, 0.2))
    b.s.ball((0.02, 0.68, 0.14), 0.105, SKIN)
    b.s.ball((0.02, 0.715, 0.13), 0.1, (112, 82, 54))
    b.s.ball((-0.36, 0.78, 0.09), 0.135, b.c["helmet"])
    b.s.ball((-0.36, 0.76, 0.17), 0.085, (58, 50, 42))
    b.rifle((0.44, -0.46, 0.05), (0.62, 0.34, 0.05))


def frame(faction, animation, direction, index):
    colours = FACTIONS[faction]
    frames = {name: n for name, n, _ in ANIMATIONS}[animation]
    phase = 2 * math.pi * index / frames
    lying = animation in ("prone", "crawl", "dead")
    solid = Solid(CELL, PER_METRE, turn=45 * direction, tilt=TILT, drop=0.02 if lying else DROP)
    if animation in ("prone", "crawl"):
        solid.back = 0.13  # man and rifle together are as long as the cell
    body = _Body(solid, colours)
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
