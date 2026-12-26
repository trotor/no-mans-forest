"""Tileable noise for the ground's textures."""
import numpy as np


def periodic_noise(size, cells, seed, octaves=4, persistence=0.5):
    """Tileable value noise in 0..1; the first octave has `cells` lattice cells across."""
    rng = np.random.default_rng(seed)
    total = np.zeros((size, size))
    amplitude, norm = 1.0, 0.0
    for octave in range(octaves):
        n = cells * (2 ** octave)
        if n > size:
            break
        lattice = rng.random((n, n))
        coords = np.arange(size) * n / size
        i0 = np.floor(coords).astype(int)
        f = coords - i0
        f = f * f * (3 - 2 * f)
        i1 = (i0 + 1) % n
        a, b = lattice[np.ix_(i0, i0)], lattice[np.ix_(i0, i1)]
        c, d = lattice[np.ix_(i1, i0)], lattice[np.ix_(i1, i1)]
        fy, fx = f[:, None], f[None, :]
        total += ((a * (1 - fx) + b * fx) * (1 - fy) + (c * (1 - fx) + d * fx) * fy) * amplitude
        norm += amplitude
        amplitude *= persistence
    total /= norm
    lo, hi = total.min(), total.max()
    return (total - lo) / max(hi - lo, 1e-9)
