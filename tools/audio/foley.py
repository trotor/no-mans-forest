"""Synthesise the small sounds of the battlefield and the forest itself (spec 2026-12-26-first-battle-design §5).

Nothing is recorded or downloaded: filtered noise, short clicks and a few tones, always the same from the same seed. Usage:
    python3 -m tools.audio.foley <output folder>
    python3 -m tools.audio <output folder> --service "Synthesised by tools/audio/foley.py" --licence CC0 --note "synthesised"
"""
import pathlib
import sys

import numpy as np
import soundfile as sf
from scipy import signal

RATE = 48000


def noise(rng, seconds, low=None, high=None):
    """White noise between two frequencies (Hz), about one in level."""
    out = rng.standard_normal(round(seconds * RATE))
    if low:
        out = signal.sosfilt(signal.butter(2, low, "high", fs=RATE, output="sos"), out)
    if high:
        out = signal.sosfilt(signal.butter(2, high, "low", fs=RATE, output="sos"), out)
    return out / (np.sqrt(np.mean(out ** 2)) + 1e-9)


def swell(seconds, attack, decay):
    """Up in `attack` seconds, then dying away with the time constant `decay`."""
    t = np.arange(round(seconds * RATE)) / RATE
    return np.minimum(1, t / attack) * np.exp(-np.maximum(0, t - attack) / decay)


def put(out, clip, at, gain=1.0):
    """Add a clip at a time (s), as far as it fits."""
    i = int(at * RATE)
    n = min(len(clip), len(out) - i)
    if n > 0:
        out[i:i + n] += gain * clip[:n]


def thump(freq, seconds, decay, fall=0.6):
    """A dull blow: a low tone sinking in pitch."""
    t = np.arange(round(seconds * RATE)) / RATE
    pitch = freq * (fall + (1 - fall) * np.exp(-t / 0.02))
    return np.sin(2 * np.pi * np.cumsum(pitch) / RATE) * np.minimum(1, t / 0.002) * np.exp(-t / decay)


def clink(rng, freqs, decay=0.03):
    """Metal on metal: a few tones out of tune with each other and a tick."""
    t = np.arange(round(decay * 6 * RATE)) / RATE
    out = sum(np.sin(2 * np.pi * f * rng.uniform(0.97, 1.03) * t + rng.uniform(0, 6)) * np.exp(-t / (decay * rng.uniform(0.6, 1.2))) for f in freqs)
    return out / len(freqs) + 0.5 * noise(rng, len(t) / RATE, 2500)[:len(t)] * np.exp(-t / 0.003)


def crackle(rng, seconds, count, low=1500, high=8000):
    """Twigs, needles, gravel: many tiny snaps, thinning out."""
    out = np.zeros(round(seconds * RATE))
    for _ in range(count):
        length = rng.uniform(0.002, 0.009)
        put(out, noise(rng, length, low, high) * np.hanning(round(length * RATE)), rng.beta(1.3, 2.5) * seconds * 0.9, rng.uniform(0.2, 1))
    return out


def droplets(rng, seconds, count):
    """Water falling back: short chirps rising in pitch."""
    out = np.zeros(round(seconds * RATE))
    for _ in range(count):
        t = np.arange(int(rng.uniform(0.015, 0.04) * RATE)) / RATE
        f = rng.uniform(500, 1600)
        put(out, np.sin(2 * np.pi * (f * t + f * 6 * t ** 2)) * np.hanning(len(t)), rng.uniform(0.05, 0.8) * seconds, rng.uniform(0.1, 0.5))
    return out


def rustle(rng, seconds, strokes, low=700, high=5000):
    """Cloth over cloth or moss: soft strokes one after another."""
    out = np.zeros(round(seconds * RATE))
    for k in range(strokes):
        length = seconds / strokes * rng.uniform(0.8, 1.3)
        put(out, noise(rng, length, low, high) * np.hanning(round(length * RATE)) ** 1.5, k * seconds / strokes, rng.uniform(0.5, 1))
    return out


def step(rng, body, body_decay, grain, seconds=0.3):
    """A boot: the heel's soft blow and what it treads on."""
    out = np.zeros(round(seconds * RATE))
    put(out, thump(rng.uniform(70, 95), 0.15, body_decay), 0, body)
    put(out, grain, rng.uniform(0, 0.02))
    return out


def footstep(surface, rng):
    if surface == "forest":
        return step(rng, 0.9, 0.03, 0.25 * noise(rng, 0.2, 400, 2500) * swell(0.2, 0.01, 0.04) + 0.5 * crackle(rng, 0.2, 9))
    if surface == "grass":
        return step(rng, 0.5, 0.025, 0.35 * noise(rng, 0.25, 1500, 7000) * swell(0.25, 0.04, 0.05))
    if surface == "road":
        return step(rng, 0.8, 0.02, 0.3 * noise(rng, 0.2, 800, 5000) * swell(0.2, 0.004, 0.025) + 0.7 * crackle(rng, 0.2, 26, 2000, 9000))
    if surface == "swamp":
        wobble = 1 + 0.6 * np.sin(2 * np.pi * rng.uniform(16, 24) * np.arange(int(0.28 * RATE)) / RATE)
        return step(rng, 0.7, 0.05, 0.45 * noise(rng, 0.28, 200, 1100) * swell(0.28, 0.05, 0.07) * wobble + 0.4 * droplets(rng, 0.28, 5))
    if surface == "water":
        return step(rng, 0.4, 0.04, 0.5 * noise(rng, 0.28, 500, 4500) * swell(0.28, 0.02, 0.07) + 0.6 * droplets(rng, 0.28, 10))
    if surface == "snow":  # the creak of packed snow: noise in quick grains
        t = np.arange(int(0.26 * RATE)) / RATE
        grains = np.clip(signal.sawtooth(2 * np.pi * (150 * t - 120 * t ** 2)), 0, 1)
        return step(rng, 0.3, 0.03, 0.5 * noise(rng, 0.26, 900, 4000) * grains * swell(0.26, 0.05, 0.08))
    raise ValueError(surface)


def impact(what, rng):
    out = np.zeros(int(0.35 * RATE))
    if what == "ground":
        put(out, thump(110, 0.2, 0.03), 0, 0.9)
        put(out, noise(rng, 0.3, 300, 3000) * swell(0.3, 0.002, 0.035), 0, 0.4)
        put(out, crackle(rng, 0.28, 14, 800, 5000), 0.04, 0.35)
    elif what == "wood":
        for f in (410, 730, 1180):
            put(out, thump(f * rng.uniform(0.9, 1.1), 0.12, 0.018, 0.95), 0, 0.5)
        put(out, noise(rng, 0.05, 1500) * swell(0.05, 0.001, 0.006), 0, 0.5)
        put(out, crackle(rng, 0.2, 8, 2500, 9000), 0.02, 0.4)
    elif what == "water":
        put(out, noise(rng, 0.3, 400, 5000) * swell(0.3, 0.008, 0.06), 0, 0.5)
        put(out, thump(170, 0.2, 0.05, 1.5), 0.01, 0.5)
        put(out, droplets(rng, 0.3, 12), 0.04, 0.5)
    else:  # wool and webbing: only a dull thud
        put(out, thump(95, 0.2, 0.035), 0, 1)
        put(out, noise(rng, 0.12, 150, 900) * swell(0.12, 0.003, 0.02), 0, 0.35)
    return out


# When (s) each part of a reload is heard, how hard, and whether it is a slide (True) or a click.
RELOADS = {
    "rifle": (1.8, [(0.05, 0.6, False), (0.16, 0.5, True), (0.62, 0.5, True), (0.86, 0.9, False), (1.25, 0.6, True), (1.4, 1.0, False)]),
    "smg": (1.5, [(0.05, 0.8, False), (0.2, 0.35, True), (0.75, 1.0, False), (1.15, 0.6, True), (1.27, 0.9, False)]),
    "lmg": (2.0, [(0.05, 0.9, False), (0.22, 0.5, True), (0.95, 1.0, False), (1.08, 0.6, False), (1.5, 0.7, True), (1.7, 1.0, False)]),
}


def reload(weapon, rng):
    seconds, parts = RELOADS[weapon]
    out = 0.05 * rustle(rng, seconds, 5)
    low = {"rifle": 1.0, "smg": 1.15, "lmg": 0.75}[weapon]
    for at, gain, slide in parts:
        at += rng.uniform(-0.02, 0.02)
        if slide:
            put(out, noise(rng, 0.09, 1200 * low, 5500 * low) * np.hanning(round(0.09 * RATE)), max(0, at), 0.28 * gain)
        else:
            put(out, clink(rng, [1450 * low, 2380 * low, 3900 * low], 0.018), max(0, at), 0.6 * gain)
            put(out, thump(240 * low, 0.06, 0.012), max(0, at), 0.4 * gain)
    return out


def body_fall(rng):
    out = np.zeros(int(0.7 * RATE))
    put(out, thump(75, 0.3, 0.06), 0.05, 1)
    put(out, thump(90, 0.25, 0.04), rng.uniform(0.16, 0.22), 0.6)
    put(out, rustle(rng, 0.5, 3, 300, 2500), 0.02, 0.18)
    put(out, crackle(rng, 0.4, 16), 0.06, 0.35)
    put(out, clink(rng, [900, 1700, 2600], 0.03), rng.uniform(0.2, 0.28), 0.18)
    return out


def scuffle(rng):
    out = 0.25 * rustle(rng, 1.6, 9, 300, 3000)
    for at in np.sort(rng.uniform(0.05, 1.35, 6)):
        put(out, thump(rng.uniform(80, 130), 0.2, 0.035), at, rng.uniform(0.5, 1))
    for at in rng.uniform(0.2, 1.3, 2):
        put(out, thump(rng.uniform(380, 520), 0.08, 0.014, 0.95), at, 0.5)
    put(out, crackle(rng, 1.5, 30), 0, 0.3)
    return out


def loot(rng):
    out = 0.5 * rustle(rng, 1.0, 5, 900, 6000)
    put(out, clink(rng, [2100, 3400], 0.02), rng.uniform(0.35, 0.6), 0.3)
    return out


def throw(rng):
    """The pin's click and an arm through the air."""
    out = np.zeros(int(0.5 * RATE))
    put(out, clink(rng, [2600, 4100], 0.012), 0.01, 0.4)
    put(out, noise(rng, 0.3, 500, 2200) * np.hanning(round(0.3 * RATE)) ** 2, 0.15, 0.45)
    return out


def paper(rng):
    out = 0.35 * rustle(rng, 0.4, 3, 2000, 9000)
    put(out, crackle(rng, 0.38, 30, 2500, 10000), 0, 0.5)
    return out


def tick(rng):
    out = np.zeros(int(0.08 * RATE))
    put(out, noise(rng, 0.03, 1500, 6000) * swell(0.03, 0.001, 0.005), 0.002, 0.6)
    put(out, thump(320, 0.05, 0.01), 0.002, 0.5)
    return out


def faded(clip, seconds=0.04):
    """No sound is cut short at its end."""
    n = round(seconds * RATE)
    clip[-n:] *= np.linspace(1, 0, n)
    return clip


def bird(rng):
    """One phrase of some small bird: a few whistled notes sliding in pitch, the same note over again or a falling row."""
    base, notes = rng.uniform(2600, 4600), int(rng.integers(2, 7))
    length, gap, slide = rng.uniform(0.06, 0.16), rng.uniform(0.05, 0.12), rng.uniform(-0.25, 0.25)
    fall = rng.choice([1.0, 1.0, 0.94])
    out = np.zeros(int((notes * (length + gap) + 0.1) * RATE))
    t = np.arange(int(length * RATE)) / RATE
    for k in range(notes):
        f = base * fall ** k * (1 + slide * t / length)
        put(out, np.sin(2 * np.pi * np.cumsum(f) / RATE) * np.hanning(len(t)), k * (length + gap))
    return out


def forest(rng, seconds=40.0, birds=14, seam=3.0):
    """The forest around the battle, stereo and without a seam: wind in the pines, coming and going, and now and then a bird."""
    n, over = round(seconds * RATE), int(seam * RATE)
    channels, whole = [], (n + over + 1) / RATE
    for _ in range(2):
        gusts = np.interp(np.arange(n + over) / RATE, np.arange(0, seconds + seam + 4, 4), rng.uniform(0.35, 1, len(np.arange(0, seconds + seam + 4, 4))))
        channels.append((noise(rng, whole, 180, 700)[:n + over] + 0.35 * noise(rng, whole, 1200, 4500)[:n + over] * gusts) * gusts)
    out = np.stack(channels, axis=1)
    # The end runs on under the beginning.
    ramp = np.linspace(0, np.pi / 2, over)[:, None]
    out[:over] = out[:over] * np.sin(ramp) + out[n:n + over] * np.cos(ramp)
    out = out[:n] * 0.22
    for _ in range(birds):
        call = bird(rng)
        i, side, near = int(rng.uniform(0, seconds - 2.5) * RATE), rng.uniform(0.15, 0.85), rng.uniform(0.02, 0.09)
        echo = np.concatenate([call, np.zeros(int(0.25 * RATE))])
        echo[int(0.11 * RATE):int(0.11 * RATE) + len(call)] += 0.25 * call  # off the trees behind
        out[i:i + len(echo), 0] += near * (1 - side) * echo
        out[i:i + len(echo), 1] += near * side * echo
    return out


def sounds(seed=1942):
    """Every cue with its versions."""
    def made(cue, versions, make):
        # Its own seed for each cue: a change in one leaves the others as they were.
        rng = np.random.default_rng([seed, *cue.encode()])
        return [(f"{cue}.{k}", make(rng) if cue.startswith("ambience.") else faded(make(rng))) for k in range(1, versions + 1)]

    out = []
    for surface in ("forest", "grass", "road", "swamp", "water", "snow"):
        out += made(f"footstep.{surface}", 4, lambda rng: footstep(surface, rng))
    for what in ("ground", "wood", "water", "body"):
        out += made(f"impact.{what}", 3, lambda rng: impact(what, rng))
    for weapon in RELOADS:
        out += made(f"reload.{weapon}", 2, lambda rng: reload(weapon, rng))
    out += made("crawl.rustle", 4, lambda rng: rustle(rng, 0.8, 3, 400, 3000) + 0.4 * crackle(rng, 0.8, 14))
    out += made("grenade.throw", 2, throw) + made("body.fall", 3, body_fall) + made("melee.scuffle", 2, scuffle) + made("loot.rustle", 2, loot)
    out += made("ui.click", 2, tick) + made("ui.paper", 2, paper)
    out += made("ambience.forest", 1, forest) + made("ambience.wind", 1, lambda rng: forest(rng, birds=0))
    return out


def build(out):
    out = pathlib.Path(out)
    out.mkdir(parents=True, exist_ok=True)
    for name, clip in sounds():
        sf.write(out / f"{name}.wav", clip / (np.max(np.abs(clip)) * 1.02), RATE)


if __name__ == "__main__":
    if len(sys.argv) != 2:
        sys.exit(__doc__)
    build(sys.argv[1])
