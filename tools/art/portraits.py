"""The men's faces, in the manner of the icon and the start page: flat planes, one hard light from the right, dusk behind.
Eight for each side, 128 px; drawn as SVG (`svg`) and rendered by headless Chrome (`strip`)."""
import tempfile
from pathlib import Path

import numpy as np
from PIL import Image

from .vector import render

SIZE, COUNT = 128, 8
# In shade and in light.
SKINS = [("#a56c49", "#eab488"), ("#98613f", "#dfa274"), ("#b27a58", "#f2c39c"), ("#8c5636", "#e0a06c")]
HAIR = ["#5a3d22", "#2a1c12", "#8a6a3c", "#b08a4e"]
DRESS = {
    "finnish": {"helmet": ("#2f3c2c", "#56684a", "#a3ab72"), "cloth": ("#454f45", "#7d8a78", "#353d36"), "sky": ("#1b3a42", "#c06a35")},
    "soviet": {"helmet": ("#33401f", "#5f6f36", "#b0ae62"), "cloth": ("#6d5630", "#b0905a", "#54421f"), "sky": ("#33272c", "#a4472c")},
}


def _hat(faction, kind, uid):
    dark, mid, light = DRESS[faction]["helmet"]
    if kind == "helmet":
        star = '<path d="M512,300 l11,33 h35 l-28,21 l11,33 l-29,-20 l-29,20 l11,-33 l-28,-21 h35 z" fill="#c23a28"/>' if faction == "soviet" else ""
        return (f'<path d="M256,512 Q246,206 512,196 Q778,206 768,512 Q790,524 794,546 Q776,562 748,552 Q632,508 512,508 Q392,508 276,552 Q248,562 230,546 Q234,524 256,512 Z" fill="url(#h{uid})"/>'
                f'<path d="M256,512 Q380,466 512,466 Q644,466 768,512 Q790,524 794,546 Q776,562 748,552 Q632,508 512,508 Q392,508 276,552 Q248,562 230,546 Q234,524 256,512 Z" fill="{dark}"/>'
                f'<path d="M654,236 Q748,300 748,470 Q730,464 712,460 Q712,322 654,236 Z" fill="#efe2a0" opacity=".8"/>{star}')
    cloth_dark, cloth, _ = DRESS[faction]["cloth"]
    if faction == "finnish":  # the field cap: a soft crown, a peak, the cockade
        return (f'<path d="M296,476 Q268,300 380,272 Q512,238 652,272 Q760,300 728,476 Z" fill="{cloth_dark}"/>'
                f'<path d="M540,252 Q600,256 652,272 Q760,300 728,476 L560,476 Q590,350 540,252 Z" fill="{cloth}"/>'
                f'<path d="M286,470 Q512,416 738,470 L734,506 Q512,456 290,506 Z" fill="{cloth_dark}"/>'
                f'<path d="M312,498 Q512,440 712,498 Q700,566 512,556 Q324,566 312,498 Z" fill="#20261f"/>'
                '<circle cx="512" cy="372" r="30" fill="#f2efe4"/><circle cx="512" cy="372" r="20" fill="#3f73a8"/><circle cx="512" cy="372" r="9" fill="#f2efe4"/>')
    return (f'<path d="M282,500 Q300,300 470,228 Q560,196 640,250 Q748,330 742,474 Q520,420 282,500 Z" fill="{cloth_dark}"/>'
            f'<path d="M500,216 Q580,204 640,250 Q748,330 742,474 Q660,452 590,452 Q610,320 500,216 Z" fill="{cloth}"/>'
            f'<path d="M282,500 Q340,372 520,366 Q690,362 742,474 Q520,420 282,500 Z" fill="{cloth_dark}" stroke="#2e2412" stroke-width="7"/>'
            '<path d="M512,352 l9,27 h29 l-23,17 l9,27 l-24,-16 l-24,16 l9,-27 l-23,-17 h29 z" fill="#c23a28"/>')


def _face(faction, index, x):
    rng = np.random.default_rng(100 * (1 if faction == "finnish" else 2) + index)
    uid = f"{faction[0]}{index}"
    shade, light = SKINS[index % 4]
    hair = HAIR[int(rng.integers(4))]
    cloth_dark, cloth, collar = DRESS[faction]["cloth"]
    dark, mid, shine = DRESS[faction]["helmet"]
    jaw = rng.uniform(-26, 24)
    chin = rng.uniform(-14, 26)
    eye_y, gap = 588 + rng.uniform(-6, 6), rng.uniform(-9, 9)
    brow = rng.uniform(-10, 14)   # frowning to open
    thick = rng.uniform(14, 26)
    kind = "helmet" if index % 3 != 2 else "cap"
    outline = (f"M340,470 L684,470 L{678 + jaw * 0.4:.0f},622 Q{662 + jaw:.0f},{738 + chin:.0f} 580,{790 + chin:.0f} "
               f"Q512,{826 + chin:.0f} 444,{790 + chin:.0f} Q{362 - jaw:.0f},{738 + chin:.0f} {346 - jaw * 0.4:.0f},622 Z")
    out = [f'<svg x="{x}" y="0" width="256" height="256" viewBox="182 176 660 660"><defs>'
           f'<linearGradient id="s{uid}" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="{DRESS[faction]["sky"][0]}"/><stop offset="1" stop-color="{DRESS[faction]["sky"][1]}"/></linearGradient>'
           f'<linearGradient id="h{uid}" x1="0" y1="0" x2="1" y2=".25"><stop offset="0" stop-color="{dark}"/><stop offset=".5" stop-color="{mid}"/><stop offset="1" stop-color="{shine}"/></linearGradient>'
           f'<clipPath id="f{uid}"><path d="{outline}"/></clipPath></defs>'
           f'<rect x="182" y="176" width="660" height="660" fill="url(#s{uid})"/>']
    # Shoulders and collar.
    out.append(f'<path d="M150,1040 Q160,880 330,806 L440,752 L584,752 L694,806 Q864,880 874,1040 Z" fill="{cloth_dark}"/>'
               f'<path d="M584,752 L694,806 Q864,880 874,1040 L640,1040 Q700,880 584,752 Z" fill="{cloth}"/>'
               f'<path d="M408,730 L512,880 L616,730 L664,800 L570,930 L512,890 L454,930 L360,800 Z" fill="{collar}"/>')
    # Ears, the face in its two planes, the shade of the brim.
    out.append(f'<ellipse cx="338" cy="604" rx="24" ry="42" fill="{shade}"/><ellipse cx="686" cy="604" rx="24" ry="42" fill="{light}"/>'
               f'<g clip-path="url(#f{uid})"><rect x="300" y="440" width="430" height="440" fill="{shade}"/>'
               f'<path d="M546,440 L730,440 L730,880 L520,880 Q572,730 538,662 L{566 + rng.uniform(-8, 10):.0f},622 Z" fill="{light}"/>'
               '<rect x="300" y="440" width="430" height="108" fill="#22160f" opacity=".55"/>')
    beard = rng.random()
    if beard < 0.45:  # some days from a razor
        out.append(f'<path d="M340,700 Q420,712 452,700 Q512,672 572,700 Q610,712 690,700 L690,880 L330,880 Z" fill="{hair}" opacity="{rng.uniform(0.25, 0.5):.2f}"/>')
    out.append('</g>')
    # Eyes, brows, nose, mouth.
    for side, white in ((-1, "#ecd9bd"), (1, "#fff0d8")):
        cx = 512 + side * (76 + gap)
        out.append(f'<path d="M{cx - 42:.0f},{eye_y:.0f} q42,-26 84,0 q-42,24 -84,0 z" fill="{white}"/><circle cx="{cx:.0f}" cy="{eye_y - 1:.0f}" r="14" fill="{["#27414f", "#1d2a30", "#4a3a22"][index % 3]}"/>'
                   f'<path d="M{cx + side * 58:.0f},{eye_y - 40 + brow * 0.3:.0f} L{cx - side * 48:.0f},{eye_y - 34 + brow:.0f} l0,{thick:.0f} L{cx + side * 58:.0f},{eye_y - 40 + brow * 0.3 + thick * 0.6:.0f} z" fill="{hair}"/>')
    nose = rng.uniform(-10, 12)
    out.append(f'<path d="M508,{eye_y:.0f} L{482 - nose * 0.4:.0f},{676 + nose:.0f} Q512,{694 + nose:.0f} {540 + nose * 0.3:.0f},{676 + nose:.0f} L524,{eye_y:.0f} Z" fill="{shade}" opacity=".85"/>')
    my, mw = 728 + chin * 0.4, rng.uniform(44, 62)
    out.append(f'<path d="M{512 - mw:.0f},{my:.0f} q{mw:.0f},{rng.uniform(-14, 10):.0f} {2 * mw:.0f},0 l-5,12 q{-mw + 5:.0f},-6 {-2 * mw + 10:.0f},0 z" fill="#5c2f22"/>')
    if beard > 0.72:
        out.append(f'<path d="M{512 - mw - 10:.0f},{my - 4:.0f} Q474,{my - 36:.0f} 512,{my - 28:.0f} Q550,{my - 36:.0f} {512 + mw + 10:.0f},{my - 4:.0f} Q512,{my - 16:.0f} {512 - mw - 10:.0f},{my - 4:.0f} Z" fill="{hair}"/>')
    if kind == "helmet":
        out.append(f'<path d="M340,520 L362,520 Q376,700 462,{790 + chin:.0f} L450,{802 + chin:.0f} Q352,716 340,520 Z M684,520 L662,520 Q650,700 562,{790 + chin:.0f} L574,{802 + chin:.0f} Q672,716 684,520 Z" fill="#2a1c12"/>')
    else:
        out.append(f'<path d="M334,470 L362,470 L352,590 L336,574 Z M690,470 L662,470 L672,590 L688,574 Z" fill="{hair}"/>')
    out.append(_hat(faction, kind, uid) + '</svg>')
    return "".join(out)


def svg(faction):
    return f'<svg xmlns="http://www.w3.org/2000/svg" width="{256 * COUNT}" height="256">{"".join(_face(faction, i, 256 * i) for i in range(COUNT))}</svg>'


def strip(faction):
    with tempfile.TemporaryDirectory() as folder:
        path = Path(folder) / "faces.png"
        render(svg(faction), path)
        return Image.open(path).convert("RGBA").resize((SIZE * COUNT, SIZE), Image.LANCZOS)
