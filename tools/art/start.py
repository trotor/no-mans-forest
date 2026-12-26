"""The start page's pictures (spec 2026-12-25-touch-ui-tips-design §7): the icon's forest wide enough for any screen, and
the icon's soldier on his own, so that a phone and a tablet can each put them where they fit. Drawn as SVG and rendered by
headless Chrome, as icon-1024.png is. Usage: python3 -m tools.art.start"""
import random
import re
import sys
from pathlib import Path

from .vector import render

HERE = Path(__file__).resolve().parent
GAME = HERE.parents[1] / "src" / "Nmf.Game"

BACK = (2400, 1400)
SUN = (1680, 620)  # StartView.Sun: the soldier stands before it
SOLDIER = (90, 170, 890, 854)  # his part of the icon: left, top, width, height


def spruce(x, base, height, colour, half, rng):
    """One spruce as in the icon: a jagged outline, wider towards the ground."""
    tiers = max(8, int(height / 38))
    left, right = [], []
    for i in range(tiers):
        t = i / tiers
        y = base - height * t
        reach = (1 - t) ** 0.85 * height * half
        out, inner = reach * rng.uniform(0.86, 1.08) + 3, reach * rng.uniform(0.5, 0.62) + 2
        step = height / tiers
        right += [(x + out, y), (x + inner, y - step * 0.55)]
        left += [(x - out * rng.uniform(0.92, 1.08), y), (x - inner, y - step * 0.55)]
    points = left + [(x, base - height - height / tiers)] + right[::-1]
    return f'<polygon fill="{colour}" points="{" ".join(f"{a:.0f},{b:.0f}" for a, b in points)}"/>'


def row(base, low, high, colour, gap, half, rng):
    trees, x = [], -80.0
    while x < BACK[0] + 80:
        trees.append(spruce(x, base + rng.uniform(-12, 12), rng.uniform(low, high), colour, half, rng))
        x += gap * rng.uniform(0.75, 1.25)
    return "".join(trees)


def defs():
    return re.search(r"<defs>.*?</defs>", (HERE / "icon.svg").read_text(), re.S).group(0)


def back():
    w, h = BACK
    rng = random.Random(1942)
    near = "".join(spruce(x, h + 60, height, "#10201e", 0.21, rng)
                   for x, height in ((-10, 1150), (210, 860), (420, 1010), (700, 640), (2290, 1130), (2090, 800), (2420, 900)))
    return (f'<svg xmlns="http://www.w3.org/2000/svg" width="{w}" height="{h}" viewBox="0 0 {w} {h}">{defs()}'
            f'<rect width="{w}" height="{h}" fill="url(#sky)"/><circle cx="{SUN[0]}" cy="{SUN[1]}" r="430" fill="url(#sun)"/>'
            f'{row(1200, 380, 560, "#b45d33", 118, 0.17, rng)}{row(1300, 480, 700, "#5a4230", 175, 0.17, rng)}{near}'
            f'<rect y="{h - 130}" width="{w}" height="130" fill="#10201e"/></svg>')


def soldier():
    icon = (HERE / "icon.svg").read_text()
    figure = icon[icon.index('<g transform="rotate(17'):icon.rindex("</svg>")]
    x, y, w, h = SOLDIER
    return f'<svg xmlns="http://www.w3.org/2000/svg" width="{w}" height="{h}" viewBox="{x} {y} {w} {h}">{defs()}{figure}</svg>'


def main():
    from PIL import Image
    for name, svg in (("start_back.png", back()), ("start_soldier.png", soldier())):
        path = GAME / name
        render(svg, path)
        image = Image.open(path)
        image = image.convert("RGB") if name == "start_back.png" else image.convert("RGBA")
        image.save(path, optimize=True)
        print(f"wrote {path} {image.size}")


if __name__ == "__main__":
    sys.exit(main())
