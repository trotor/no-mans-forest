"""A small renderer for sprites seen from above: shapes in metres (x right, y forward, z up) go into a depth buffer and are
lit from the north-west by one low sun, with the shade they cast on each other and the dark between them. Everything on the
battlefield is made with it, so that the light falls on all of it from the same side."""
import math

import numpy as np
from PIL import Image

SS = 2  # supersampling
SUN = np.array([-0.56, 0.60, 0.57])  # x right, y up the screen, z toward the eye
SUN = SUN / np.linalg.norm(SUN)
SUN_COLOUR = np.array([1.30, 1.17, 0.88])
SKY_COLOUR = np.array([0.42, 0.50, 0.56])
NOTHING = -1e6


def blur(a, radius):
    """Box blur, twice: near enough to a soft one."""
    if radius < 1:
        return a
    n = 2 * radius + 1
    for _ in range(2):
        for axis in (0, 1):
            pad = [(0, 0)] * a.ndim
            pad[axis] = (radius + 1, radius)
            c = np.cumsum(np.pad(a, pad, mode="edge"), axis=axis)
            hi = np.take(c, np.arange(n, c.shape[axis]), axis=axis)
            lo = np.take(c, np.arange(0, c.shape[axis] - n), axis=axis)
            a = (hi - lo) / n
    return a


class Solid:
    """`turn` (degrees clockwise from north) turns the thing, `tilt` (degrees) looks at it from a little to the south."""

    def __init__(self, size, per_metre, turn=0.0, tilt=0.0, drop=0.0):
        self.size, self.n, self.k = size, size * SS, per_metre * SS
        self.drop = drop  # metres down the picture
        self.back = 0.0  # metres toward its own rear
        a, t = math.radians(turn), math.radians(tilt)
        self.ca, self.sa, self.ct, self.st = math.cos(a), math.sin(a), math.cos(t), math.sin(t)
        self.z = np.full((self.n, self.n), NOTHING)
        self.normal = np.zeros((self.n, self.n, 3))
        self.colour = np.zeros((self.n, self.n, 3))

    def view(self, p):
        x, y, z = p
        y -= self.back
        x, y = x * self.ca + y * self.sa, y * self.ca - x * self.sa
        return x, y * self.ct + z * self.st - self.drop, z * self.ct - y * self.st

    def _window(self, x0, y0, x1, y1):
        c = self.n / 2
        left, right = int(max(0, math.floor(c + x0 * self.k))), int(min(self.n, math.ceil(c + x1 * self.k) + 1))
        top, bottom = int(max(0, math.floor(c - y1 * self.k))), int(min(self.n, math.ceil(c - y0 * self.k) + 1))
        if left >= right or top >= bottom:
            return None
        xs = (np.arange(left, right) + 0.5 - c) / self.k
        ys = (c - np.arange(top, bottom) - 0.5) / self.k
        return (slice(top, bottom), slice(left, right)), xs[None, :], ys[:, None]

    def _put(self, at, inside, z, nx, ny, nz, colour):
        front = inside & (z > self.z[at])
        if not front.any():
            return
        self.z[at] = np.where(front, z, self.z[at])
        normal = np.stack([np.broadcast_to(n, front.shape) for n in (nx, ny, nz)], axis=-1)
        self.normal[at][front] = normal[front]
        self.colour[at][front] = colour

    def limb(self, a, b, ra, rb, colour):
        """A rounded stick from a to b, ra thick at a and rb at b."""
        ax, ay, az = self.view(a)
        bx, by, bz = self.view(b)
        r = max(ra, rb)
        w = self._window(min(ax, bx) - r, min(ay, by) - r, max(ax, bx) + r, max(ay, by) + r)
        if w is None:
            return
        at, xs, ys = w
        dx, dy = bx - ax, by - ay
        length = dx * dx + dy * dy
        t = np.clip(((xs - ax) * dx + (ys - ay) * dy) / length, 0, 1) if length > 1e-9 else np.full((ys.shape[0], xs.shape[1]), 1.0 if bz > az else 0.0)
        rad = ra + (rb - ra) * t
        ox, oy = (xs - ax - dx * t) / rad, (ys - ay - dy * t) / rad
        q = 1 - ox * ox - oy * oy
        up = np.sqrt(np.maximum(q, 0))
        self._put(at, q > 0, az + (bz - az) * t + rad * up, ox, oy, up, colour)

    def ball(self, p, r, colour):
        self.limb(p, p, r, r, colour)

    def leaf(self, p, r, colour, lean=(0.0, 0.0), long=1.0, turn=0.0):
        """A flat scrap of foliage, leaning its own way so that it catches the light in its own way."""
        x, y, z = self.view(p)
        reach = r * max(1.0, long)
        w = self._window(x - reach, y - reach, x + reach, y + reach)
        if w is None:
            return
        at, xs, ys = w
        c, s = math.cos(turn), math.sin(turn)
        u, v = ((xs - x) * c + (ys - y) * s) / (r * long), ((ys - y) * c - (xs - x) * s) / r
        n = np.array([lean[0], lean[1], 1.0])
        n /= np.linalg.norm(n)
        self._put(at, u * u + v * v < 1, z - (xs - x) * lean[0] - (ys - y) * lean[1], n[0], n[1], n[2], colour)

    def plate(self, points, z, colour, lean=(0.0, 0.0)):
        """A flat polygon at a height (metres), for things that lie on the ground."""
        from PIL import ImageDraw
        c = self.n / 2
        mask = Image.new("L", (self.n, self.n), 0)
        shape = [self.view((x, y, z)) for x, y in points]
        ImageDraw.Draw(mask).polygon([(c + x * self.k, c - y * self.k) for x, y, _ in shape], fill=255)
        n = np.array([lean[0], lean[1], 1.0])
        n /= np.linalg.norm(n)
        whole = (slice(None), slice(None))
        self._put(whole, np.array(mask) > 0, np.full((self.n, self.n), shape[0][2]), n[0], n[1], n[2], colour)

    def face(self, points, colour):
        """A flat polygon anywhere in space: a wall, a slope of a roof, the side of a box. Only the side toward the eye shows."""
        from PIL import ImageDraw
        v = np.array([self.view(p) for p in points])
        a, b = v[1] - v[0], v[2] - v[0]
        n = np.cross(a, b)
        if abs(n[2]) < 1e-3 * np.linalg.norm(n):
            return  # seen edge on
        n = n / np.linalg.norm(n) * math.copysign(1, n[2])
        w = self._window(v[:, 0].min(), v[:, 1].min(), v[:, 0].max(), v[:, 1].max())
        if w is None:
            return
        at, xs, ys = w
        c = self.n / 2
        mask = Image.new("L", (xs.shape[1], ys.shape[0]), 0)
        ImageDraw.Draw(mask).polygon([(c + x * self.k - at[1].start, c - y * self.k - at[0].start) for x, y, _ in v], fill=255)
        z = v[0][2] - (n[0] * (xs - v[0][0]) + n[1] * (ys - v[0][1])) / n[2]
        self._put(at, np.array(mask) > 0, z, n[0], n[1], n[2], colour)

    def box(self, centre, size, colour, turn=0.0, top=None):
        """A box standing at `centre` (its foot): `size` = (across, along, high)."""
        c, s = math.cos(math.radians(turn)), math.sin(math.radians(turn))
        (x, y, z), (w, l, h) = centre, size
        foot = [(x + px * w / 2 * c + py * l / 2 * s, y - px * w / 2 * s + py * l / 2 * c) for px, py in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        for i in range(4):
            a, b = foot[i], foot[(i + 1) % 4]
            self.face([(*a, z), (*b, z), (*b, z + h), (*a, z + h)], colour)
        self.face([(*p, z + h) for p in foot], top or colour)

    def snow(self, amount=1.0):
        """Snow on whatever faces up."""
        lies = np.clip((self.normal[..., 2] - 0.4) / 0.2, 0, 1) * amount
        self.colour = self.colour * (1 - lies[..., None]) + np.array([226, 234, 246]) * lies[..., None]

    def render(self, grain=0.0, seed=0, rim=0.0, depth=0.35, cast=0.9, wrap=0.25):
        """The lit picture. `rim`: strength of a dark line round it; `depth`: how dark it is down between things (metres of
        depth for full dark); `cast`: strength of the shade parts throw on each other."""
        solid = self.z > NOTHING / 2
        floor = self.z[solid].min() if solid.any() else 0.0
        z = np.where(solid, self.z, floor)
        direct = np.clip((self.normal @ SUN + wrap) / (1 + wrap), 0, 1)
        # The shade: toward the sun, is anything higher than the ray?
        shade = np.zeros_like(z)
        step = 0.045
        for i in range(1, 15):
            d = step * i
            sx, sy = int(round(SUN[0] / SUN[2] * d * self.k)), int(round(SUN[1] / SUN[2] * d * self.k))
            moved = np.full_like(z, floor)
            h, w = z.shape
            y0, y1, x0, x1 = max(0, sy), min(h, h + sy), max(0, -sx), min(w, w - sx)
            moved[y0:y1, x0:x1] = z[y0 - sy:y1 - sy, x0 + sx:x1 + sx]
            shade = np.maximum(shade, np.clip((moved - z - d) / 0.06, 0, 1))
        shade = blur(shade, 1) * cast
        sunk = np.clip((blur(z, max(1, int(0.12 * self.k))) - z) / depth, 0, 1)
        light = SKY_COLOUR * (1 - 0.75 * sunk)[..., None] + SUN_COLOUR * (direct * (1 - shade))[..., None]
        rgb = np.clip(self.colour / 255.0, 0, 1) * light
        if grain:
            rgb = rgb * (1 + np.random.default_rng(seed).normal(0, grain, z.shape))[..., None]
        rgb = np.clip(rgb, 0, None)
        rgb = rgb / (1 + 0.18 * rgb) * 1.12  # the brightest do not burn out
        alpha = solid.astype(float)
        s = self.size
        small_a = alpha.reshape(s, SS, s, SS).mean(axis=(1, 3))
        small = (rgb * alpha[..., None]).reshape(s, SS, s, SS, 3).mean(axis=(1, 3))
        small = small / np.maximum(small_a, 1e-6)[..., None]
        if rim:
            grown = np.clip(blur(small_a, 1) * 2.2, 0, 1)
            edge = np.clip(grown - small_a, 0, 1) * rim
            total = small_a + edge * (1 - small_a)
            dark = np.array([0.06, 0.07, 0.05])
            small = (small * small_a[..., None] + dark * (edge * (1 - small_a))[..., None]) / np.maximum(total, 1e-6)[..., None]
            small_a = total
        out = np.dstack([np.clip(small, 0, 1) * 255, np.clip(small_a, 0, 1) * 255]).round().astype(np.uint8)
        out[out[..., 3] == 0] = 0
        return Image.fromarray(out, "RGBA")
