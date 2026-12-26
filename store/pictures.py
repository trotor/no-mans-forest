#!/usr/bin/env python3
"""Makes the App Store pictures: a headline over a picture of the game, in the colours of the start page.

    python3 store/pictures.py <raw folder>            all of them
    python3 store/pictures.py <raw folder> --shoot    takes the raw pictures first (build the game before)

The raw ones are <en|fi>-<iphone|ipad|mac>-<name>.png, taken without a window by tools/picture.py; the finished ones go to
store/<language>/<device>/<n>.jpg, which store/upload.mjs sends.
"""
import argparse
import pathlib
import subprocess
from concurrent.futures import ThreadPoolExecutor

from PIL import Image, ImageDraw, ImageFilter, ImageFont

HERE = pathlib.Path(__file__).resolve().parent
FONT = ("/System/Library/Fonts/Avenir Next.ttc", 0)  # Bold
SIZES = {"iphone": (2868, 1320, 210, 112), "ipad": (2752, 2064, 300, 150), "mac": (2880, 1800, 240, 126)}  # width, height, room for the headline, letters
LANGUAGES = {"en": "en-US", "fi": "fi"}

# In the order of the store: the first two are seen in the search. Name, headlines, and what the game is told to do.
SPOT = {"iphone": "560,215", "ipad": "800,470"}  # bare ground above the men
ATTACK = {"en": "#Attack", "fi": "#Hyökkää"}
SHOTS = [
    ("hold", {"en": "Hold the knoll until help comes", "fi": "Pidä kumpare, kunnes apu tulee"},
     lambda l, d: ["--mission=vastaisku", "--touch-do=tap:#×1/tap:#×2/wait:42/shot"]),
    ("plan", {"en": "See the attack before it starts", "fi": "Näe hyökkäys ennen kuin se alkaa"},
     lambda l, d: ["--mission=iskuosasto", "--demo=attack", f"--touch-do=contact/look:@enemy/tap:@enemy/wait:0.5/tap:{ATTACK[l]}/wait:1/shot"]),
    ("orders", {"en": "Tap, and the men go", "fi": "Napauta, ja miehet lähtevät"},
     lambda l, d: ["--mission=iskuosasto", f"--touch-do=wait:2/tap:{SPOT[d]}/wait:0.5/shot"]),
    ("winter", {"en": "An ambush in the snow", "fi": "Väijytys lumessa"},
     lambda l, d: ["--mission=latu", "--touch-do=wait:3/shot"]),
    ("fight", {"en": "Two squads. One forest.", "fi": "Kaksi ryhmää. Yksi metsä."},
     lambda l, d: ["--mission=iskuosasto", "--demo=attack", "--touch-do=contact/wait:16/shot"]),
    ("map", {"en": "Maps made from real ground", "fi": "Kartat oikeasta maastosta"},
     lambda l, d: ["--mission=hylky", "--open=orders", "--touch-do=wait:2/shot"]),
    # What a tip opens is said to come with one; all the tips given, so that no prices show.
    ("outfits", {"en": "New outfits, as thanks for a tip", "fi": "Uudet asut tipin kiitoksena"},
     lambda l, d: ["--menu", "--shop=all", "--outfit=finnish_snow", "--open=support", "--touch-do=wait:2/shot"]),
    # Not "free": Apple wants no prices in the pictures (guideline 2.3.7).
    ("start", {"en": "No ads. No locked missions.", "fi": "Ei mainoksia. Ei lukittuja tehtäviä."},
     lambda l, d: ["--menu", "--shop=trial", "--touch-do=wait:2/shot"]),
]

# The Mac has the mouse view: seconds of the battle instead of taps.
MAC_SHOTS = [
    ("fight", SHOTS[4][1], lambda l, d: ["--mission=iskuosasto", "--demo=attack", "--screenshot-on=MuzzleFlash"]),
    ("plan", SHOTS[1][1], lambda l, d: ["--mission=iskuosasto", "--demo=attack", "--open=plan", "--screenshot-frame=1100"]),
    ("hold", SHOTS[0][1], lambda l, d: ["--mission=vastaisku", "--screenshot-at=3"]),
    ("winter", SHOTS[3][1], lambda l, d: ["--mission=latu", "--screenshot-at=3"]),
    ("map", SHOTS[5][1], lambda l, d: ["--mission=hylky", "--open=orders", "--screenshot-at=0"]),
    ("outfits", SHOTS[6][1], lambda l, d: ["--menu", "--shop=all", "--outfit=finnish_snow", "--open=support", "--screenshot-frame=120"]),
    ("start", SHOTS[7][1], lambda l, d: ["--menu", "--shop=trial", "--screenshot-frame=120"]),
]


CLOSER = {("ipad", "outfits"): 0.64, ("mac", "outfits"): 0.6}  # how much of the picture is used, from its middle


def shots(device):
    return MAC_SHOTS if device == "mac" else SHOTS


def shoot(raw, language, device, name, options):
    out = raw / f"{language}-{device}-{name}.png"
    kind = ["--device", "iphone-max", "--scale", "3"] if device == "iphone" else ["--device", "ipad-pro"] if device == "ipad" else ["--window", "2880x1800"]
    done = subprocess.run([str(HERE.parent / "tools/picture.py"), str(out), *kind, "--lang", language, "--timeout", "80", "--", *options(language, device)],
                          capture_output=True, text=True)
    return out.name, (done.stderr + done.stdout).strip()


def dusk(width, height):
    """The evening sky of the start page, down to the spruces."""
    stops = [(0, (92, 46, 34)), (0.45, (178, 84, 40)), (1, (226, 146, 62))]
    column = Image.new("RGB", (1, height))
    for y in range(height):
        t = y / (height - 1)
        (a, low), (b, high) = next((p, q) for p, q in zip(stops, stops[1:]) if t <= q[0])
        k = (t - a) / (b - a)
        column.putpixel((0, y), tuple(round(m + (n - m) * k) for m, n in zip(low, high)))
    return column.resize((width, height))


def compose(raw, language, device, n, name, headline):
    width, height, room, letters = SIZES[device]
    picture = dusk(width, height)
    shot = Image.open(raw / f"{language}-{device}-{name}.png").convert("RGB")
    if part := CLOSER.get((device, name)):
        w, h = shot.size
        shot = shot.crop((round(w * (1 - part) / 2), round(h * (1 - part) / 2), round(w * (1 + part) / 2), round(h * (1 + part) / 2)))
    tall = height - room - round(height * 0.04)
    shot = shot.resize((round(shot.width * tall / shot.height), tall), Image.LANCZOS)
    x, y, corner, edge = (width - shot.width) // 2, room, 56, 12
    shade = Image.new("L", (width, height), 0)
    ImageDraw.Draw(shade).rounded_rectangle((x - 16, y + 6, x + shot.width + 16, y + tall + 22), corner, fill=130)
    picture.paste((24, 14, 10), (0, 0), shade.filter(ImageFilter.GaussianBlur(24)))
    draw = ImageDraw.Draw(picture)
    draw.rounded_rectangle((x - edge, y - edge, x + shot.width + edge, y + tall + edge), corner + edge, fill=(18, 32, 30))
    mask = Image.new("L", shot.size, 0)
    ImageDraw.Draw(mask).rounded_rectangle((0, 0, shot.width - 1, tall - 1), corner, fill=255)
    picture.paste(shot, (x, y), mask)
    font = ImageFont.truetype(FONT[0], letters, index=FONT[1])
    if draw.textlength(headline, font) > width * 0.92:
        raise SystemExit(f"too long: {headline}")
    draw.text((width // 2, (room - edge) // 2 + 4), headline, font=font, fill=(251, 243, 223), anchor="mm")
    out = HERE / LANGUAGES[language] / device
    out.mkdir(parents=True, exist_ok=True)
    picture.save(out / f"{n}.jpg", quality=93, subsampling=0)


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("raw", type=pathlib.Path)
    parser.add_argument("--shoot", action="store_true")
    parser.add_argument("--only", help="one language, device or name, or several with commas")
    args = parser.parse_args()
    args.raw.mkdir(parents=True, exist_ok=True)
    only = args.only.split(",") if args.only else []
    jobs = [(l, d, n, name, heads[l], options) for l in LANGUAGES for d in SIZES for n, (name, heads, options) in enumerate(shots(d), 1)
            if all(o in (l, d, name) for o in only)]
    if args.shoot:
        with ThreadPoolExecutor(3) as pool:
            for name, said in pool.map(lambda j: shoot(args.raw, j[0], j[1], j[3], j[5]), jobs):
                print(name, said.splitlines()[0] if said else "")
    for language, device, n, name, headline, _ in jobs:
        compose(args.raw, language, device, n, name, headline)


if __name__ == "__main__":
    main()
