"""
Draws the two hanging fortune slips, 上签 and 下签, as SVG and renders them to PNG with headless Chrome.

Run from the project root:
    python3 Art/Fortune/build_fortune_slips.py

Writes the SVGs next to this script and the PNGs into Assets/Mech/Textures/Fortune: the two slips, and the
pieces of the drawing animation (the bamboo cylinder, one stick and a soft glow). Also a side-by-side preview of
the slips next to this script.
"""
import math
import os
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
TEXTURES = os.path.join(ROOT, "Assets", "Mech", "Textures", "Fortune")
CHROME = "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome"

W, H = 300, 800          # the drawing's units
SCALE = 2                # PNG pixels per unit
CX = W / 2
FONT = "'Kaiti SC', 'STKaiti', 'KaiTi', serif"

# Board outline: chamfered corners, a gentle arch on top.
TOP, BOTTOM, LEFT, RIGHT, CUT = 62, 572, 52, 248, 18

# Each slip's colours.
UPPER = dict(
    name="Fortune_Upper", title="上签", seal="吉",
    board_light="#d4372a", board_dark="#8e1712", grain="#7a120e",
    metal="#f0c766", metal_dark="#b8872e", text="#f7d77e", text_shadow="#5e0c08",
    seal_fill="#f0c766", seal_text="#9e1a14",
    cord="#c8221a", cord_dark="#841310", tassel="#d0281e", tassel_dark="#8a1510",
    yang="#f0c766", yin="#8e1712",
)
LOWER = dict(
    name="Fortune_Lower", title="下签", seal="凶",
    board_light="#3a4459", board_dark="#161b27", grain="#11151e",
    metal="#b9c2cc", metal_dark="#6d7682", text="#dfe5ec", text_shadow="#07090d",
    seal_fill="#7d8792", seal_text="#1b2130",
    cord="#4a4f5c", cord_dark="#262a33", tassel="#3c4250", tassel_dark="#1c2029",
    yang="#b9c2cc", yin="#1d2332",
)

# The eight trigrams in the Fu Xi (earlier heaven) order, clockwise from the top, each from its bottom line
# up: 1 is a whole (yang) line, 0 a broken (yin) one. The bottom line sits nearest the middle.
TRIGRAMS = [
    ("乾", (1, 1, 1)), ("巽", (0, 1, 1)), ("坎", (0, 1, 0)), ("艮", (0, 0, 1)),
    ("坤", (0, 0, 0)), ("震", (1, 0, 0)), ("离", (1, 0, 1)), ("兑", (1, 1, 0)),
]


def board_path(inset=0.0):
    l, r, t, b, c = LEFT + inset, RIGHT - inset, TOP + inset, BOTTOM - inset, CUT - inset * 0.4
    arch = 10 - inset * 0.3
    return (f"M{l + c:.1f},{t:.1f} Q{CX:.1f},{t - arch:.1f} {r - c:.1f},{t:.1f} L{r:.1f},{t + c:.1f} "
            f"L{r:.1f},{b - c:.1f} L{r - c:.1f},{b:.1f} L{l + c:.1f},{b:.1f} L{l:.1f},{b - c:.1f} "
            f"L{l:.1f},{t + c:.1f} Z")


def corner_frets(p):
    """Two nested L-shaped brackets inside each corner of the inner border, in the manner of 回纹."""
    out = []
    l, r, t, b = LEFT + 17, RIGHT - 17, TOP + 19, BOTTOM - 17
    for x, y, sx, sy in ((l, t, 1, 1), (r, t, -1, 1), (l, b, 1, -1), (r, b, -1, -1)):
        tr = f"translate({x},{y}) scale({sx},{sy})"
        out.append(f'<path d="M0,18 V0 H18 M5,13 V5 H13" transform="{tr}" fill="none" stroke="{p["metal"]}" '
                   f'stroke-width="2" stroke-linecap="square" opacity="0.9"/>')
    return "\n".join(out)


def bagua(p, cy, radius=68):
    out = []
    # Octagon frame.
    def octagon(rad):
        pts = []
        for i in range(8):
            a = math.radians(-90 + 22.5 + 45 * i)
            pts.append(f"{CX + rad * math.cos(a):.2f},{cy + rad * math.sin(a):.2f}")
        return " ".join(pts)
    out.append(f'<polygon points="{octagon(radius)}" fill="{p["board_dark"]}" fill-opacity="0.35" '
               f'stroke="{p["metal"]}" stroke-width="2.4"/>')
    out.append(f'<polygon points="{octagon(radius - 5)}" fill="none" stroke="{p["metal"]}" stroke-width="0.9" '
               f'opacity="0.7"/>')
    out.append(f'<polygon points="{octagon(31)}" fill="none" stroke="{p["metal"]}" stroke-width="1.2" '
               f'opacity="0.8"/>')

    # Trigrams: drawn at the top, then turned into place.
    bar_len, bar_h, gap = 30, 4.6, 6
    for i, (_, lines) in enumerate(TRIGRAMS):
        bars = []
        for j, yang in enumerate(lines):
            y = cy - (37 + j * 8.2) - bar_h / 2
            x0 = CX - bar_len / 2
            if yang:
                bars.append(f'<rect x="{x0:.2f}" y="{y:.2f}" width="{bar_len}" height="{bar_h}" rx="0.8"/>')
            else:
                half = (bar_len - gap) / 2
                bars.append(f'<rect x="{x0:.2f}" y="{y:.2f}" width="{half:.2f}" height="{bar_h}" rx="0.8"/>')
                bars.append(f'<rect x="{x0 + half + gap:.2f}" y="{y:.2f}" width="{half:.2f}" height="{bar_h}" rx="0.8"/>')
        out.append(f'<g transform="rotate({45 * i} {CX} {cy})" fill="{p["metal"]}">' + "".join(bars) + "</g>")

    # Taiji in the middle.
    r = 21
    out.append(f'<circle cx="{CX}" cy="{cy}" r="{r + 2}" fill="{p["metal"]}"/>')
    out.append(f'<circle cx="{CX}" cy="{cy}" r="{r}" fill="{p["yin"]}"/>')
    out.append(f'<path d="M{CX},{cy - r} A{r},{r} 0 0 1 {CX},{cy + r} A{r / 2},{r / 2} 0 0 1 {CX},{cy} '
               f'A{r / 2},{r / 2} 0 0 0 {CX},{cy - r} Z" fill="{p["yang"]}"/>')
    out.append(f'<circle cx="{CX}" cy="{cy - r / 2}" r="{r / 6.5:.2f}" fill="{p["yin"]}"/>')
    out.append(f'<circle cx="{CX}" cy="{cy + r / 2}" r="{r / 6.5:.2f}" fill="{p["yang"]}"/>')
    return "\n".join(out)


def divider(p, y):
    w = 54
    return (f'<g stroke="{p["metal"]}" stroke-width="1.4" opacity="0.9">'
            f'<line x1="{CX - w - 14}" y1="{y}" x2="{CX - 12}" y2="{y}"/>'
            f'<line x1="{CX + 12}" y1="{y}" x2="{CX + w + 14}" y2="{y}"/></g>'
            f'<rect x="{CX - 5}" y="{y - 5}" width="10" height="10" transform="rotate(45 {CX} {y})" '
            f'fill="{p["metal"]}"/>')


def cord_and_ring(p):
    hole_y = 104
    return f"""
  <path d="M{CX - 3},0 C{CX - 6},40 {CX - 14},62 {CX - 9},{hole_y}" fill="none" stroke="{p['cord_dark']}" stroke-width="5" stroke-linecap="round"/>
  <path d="M{CX + 3},0 C{CX + 6},40 {CX + 14},62 {CX + 9},{hole_y}" fill="none" stroke="{p['cord']}" stroke-width="5" stroke-linecap="round"/>
  <circle cx="{CX}" cy="{hole_y}" r="9.5" fill="{p['metal_dark']}"/>
  <circle cx="{CX}" cy="{hole_y}" r="8" fill="none" stroke="{p['metal']}" stroke-width="2.6"/>
  <circle cx="{CX}" cy="{hole_y}" r="5.4" fill="#000" fill-opacity="0.55"/>
  <path d="M{CX - 9},{hole_y} Q{CX},{hole_y - 9} {CX + 9},{hole_y}" fill="none" stroke="{p['cord']}" stroke-width="4" stroke-linecap="round"/>"""


def tassel(p):
    top = BOTTOM
    knot_y = top + 46
    out = [f'<line x1="{CX}" y1="{top - 4}" x2="{CX}" y2="{knot_y - 16}" stroke="{p["cord"]}" stroke-width="4"/>']
    # A Chinese knot, simplified: a diamond of woven loops.
    out.append(f'<g transform="rotate(45 {CX} {knot_y})">'
               f'<rect x="{CX - 13}" y="{knot_y - 13}" width="26" height="26" rx="4" fill="{p["cord"]}" '
               f'stroke="{p["cord_dark"]}" stroke-width="1.5"/>'
               f'<path d="M{CX - 13},{knot_y - 4} h26 M{CX - 13},{knot_y + 4} h26 M{CX - 4},{knot_y - 13} v26 '
               f'M{CX + 4},{knot_y - 13} v26" stroke="{p["cord_dark"]}" stroke-width="1.4"/></g>')
    for dx in (-1, 1):
        out.append(f'<circle cx="{CX + dx * 21}" cy="{knot_y}" r="6" fill="none" stroke="{p["cord"]}" stroke-width="3.2"/>')
    out.append(f'<circle cx="{CX}" cy="{knot_y + 21}" r="5.5" fill="none" stroke="{p["cord"]}" stroke-width="3.2"/>')
    # Bead, cap and strands.
    bead_y = knot_y + 40
    out.append(f'<line x1="{CX}" y1="{knot_y + 26}" x2="{CX}" y2="{bead_y + 14}" stroke="{p["cord"]}" stroke-width="3"/>')
    out.append(f'<circle cx="{CX}" cy="{bead_y}" r="7.5" fill="{p["metal"]}" stroke="{p["metal_dark"]}" stroke-width="1.5"/>')
    cap_y = bead_y + 14
    out.append(f'<path d="M{CX - 9},{cap_y} h18 l3,12 h-24 Z" fill="{p["metal"]}" stroke="{p["metal_dark"]}" stroke-width="1.2"/>')
    strands_top, strands_bottom = cap_y + 12, H - 10
    for k in range(-9, 10):
        x0 = CX + k * 1.15
        x1 = CX + k * 2.15
        colour = p["tassel"] if k % 3 else p["tassel_dark"]
        out.append(f'<path d="M{x0:.2f},{strands_top} Q{x0 + k * 0.3:.2f},{(strands_top + strands_bottom) / 2} '
                   f'{x1:.2f},{strands_bottom - abs(k) * 0.9:.2f}" fill="none" stroke="{colour}" '
                   f'stroke-width="2.2" stroke-linecap="round"/>')
    out.append(f'<rect x="{CX - 12.5}" y="{strands_top + 10}" width="25" height="5" rx="1.5" fill="{p["metal"]}"/>')
    return "\n".join(out)


def slip_svg(p):
    title_top, title_bottom = p["title"][0], p["title"][1]
    seal_y = 512
    grain = "".join(
        f'<path d="M{LEFT + 6 + i * 13.5:.1f},{TOP} C{LEFT + 2 + i * 13.5:.1f},{TOP + 160} '
        f'{LEFT + 12 + i * 13.5:.1f},{TOP + 330} {LEFT + 6 + i * 13.5:.1f},{BOTTOM}" '
        f'stroke="{p["grain"]}" stroke-width="{0.6 + (i % 3) * 0.35:.2f}" fill="none" opacity="0.35"/>'
        for i in range(14))
    return f"""<svg xmlns="http://www.w3.org/2000/svg" width="{W * SCALE}" height="{H * SCALE}" viewBox="0 0 {W} {H}">
  <defs>
    <linearGradient id="board" x1="0" y1="0" x2="1" y2="0">
      <stop offset="0" stop-color="{p['board_dark']}"/>
      <stop offset="0.28" stop-color="{p['board_light']}"/>
      <stop offset="0.62" stop-color="{p['board_light']}"/>
      <stop offset="1" stop-color="{p['board_dark']}"/>
    </linearGradient>
    <linearGradient id="sheen" x1="0" y1="0" x2="0" y2="1">
      <stop offset="0" stop-color="#fff" stop-opacity="0.16"/>
      <stop offset="0.35" stop-color="#fff" stop-opacity="0"/>
      <stop offset="1" stop-color="#000" stop-opacity="0.22"/>
    </linearGradient>
    <clipPath id="clip"><path d="{board_path()}"/></clipPath>
    <filter id="shadow" x="-20%" y="-10%" width="140%" height="120%">
      <feDropShadow dx="0" dy="3" stdDeviation="3" flood-color="#000" flood-opacity="0.45"/>
    </filter>
  </defs>
  {tassel(p)}
  <g filter="url(#shadow)">
    <path d="{board_path()}" fill="url(#board)" stroke="{p['metal_dark']}" stroke-width="3"/>
  </g>
  <g clip-path="url(#clip)">{grain}<rect x="0" y="0" width="{W}" height="{H}" fill="url(#sheen)"/></g>
  <path d="{board_path(7)}" fill="none" stroke="{p['metal']}" stroke-width="2.2"/>
  <path d="{board_path(11)}" fill="none" stroke="{p['metal']}" stroke-width="0.9" opacity="0.75"/>
  {corner_frets(p)}
  {bagua(p, 190)}
  {divider(p, 276)}
  <g font-family="{FONT}" font-size="98" text-anchor="middle" font-weight="bold">
    <text x="{CX + 2.5}" y="{376 + 3}" fill="{p['text_shadow']}" opacity="0.8">{title_top}</text>
    <text x="{CX + 2.5}" y="{478 + 3}" fill="{p['text_shadow']}" opacity="0.8">{title_bottom}</text>
    <text x="{CX}" y="376" fill="{p['text']}">{title_top}</text>
    <text x="{CX}" y="478" fill="{p['text']}">{title_bottom}</text>
  </g>
  <g transform="rotate(-4 {CX} {seal_y + 15})">
    <rect x="{CX - 17}" y="{seal_y - 2}" width="34" height="34" rx="3" fill="{p['seal_fill']}"/>
    <rect x="{CX - 14}" y="{seal_y + 1}" width="28" height="28" rx="2" fill="none" stroke="{p['seal_text']}" stroke-width="1.6"/>
    <text x="{CX}" y="{seal_y + 24.5}" font-family="{FONT}" font-size="23" font-weight="bold" text-anchor="middle" fill="{p['seal_text']}">{p['seal']}</text>
  </g>
  {cord_and_ring(p)}
</svg>
"""


# ---- The pieces of the drawing animation ----

BAMBOO_LIGHT, BAMBOO, BAMBOO_DARK = "#e6c27a", "#c99a4b", "#7d5826"
LACQUER, LACQUER_DARK, GOLD, GOLD_DARK = "#b8241b", "#7a120e", "#f0c766", "#b8872e"


def stick_shape(x, top, length, width, tilt):
    """A bamboo fortune stick standing in the cylinder, its tip painted red."""
    return (f'<g transform="rotate({tilt} {x} {top + length})">'
            f'<rect x="{x - width / 2:.1f}" y="{top:.1f}" width="{width}" height="{length}" rx="{width / 2:.1f}" '
            f'fill="{BAMBOO}" stroke="{BAMBOO_DARK}" stroke-width="1.2"/>'
            f'<rect x="{x - width / 2 + 1.5:.1f}" y="{top + 2:.1f}" width="{width * 0.28:.1f}" height="{length - 4}" '
            f'rx="1" fill="#fff" opacity="0.25"/>'
            f'<rect x="{x - width / 2:.1f}" y="{top:.1f}" width="{width}" height="{length * 0.16:.1f}" '
            f'rx="{width / 2:.1f}" fill="{LACQUER}"/>'
            f'</g>')


def cylinder_svg():
    """The bamboo cylinder the sticks are shaken out of, with a red lacquer band and a bagua on its front."""
    w, h = 300, 520
    cx, top, bottom, half = w / 2, 210, 500, 92
    sticks = []
    for i, (dx, rise, tilt) in enumerate(((-58, 150, -11), (-40, 178, -7), (-22, 160, -3), (-6, 196, 0),
                                          (10, 170, 3), (26, 188, 6), (42, 156, 9), (58, 140, 12),
                                          (-30, 132, -5), (34, 128, 5))):
        sticks.append(stick_shape(cx + dx, top - rise, rise + 40, 13, tilt))
    # A mini bagua: the eight trigrams round a taiji, in gold on the band.
    bagua_lines = []
    by, br = 368, 50
    for i, (_, lines) in enumerate(TRIGRAMS):
        bars = []
        for j, yang in enumerate(lines):
            y = by - (25 + j * 6) - 1.8
            if yang:
                bars.append(f'<rect x="{cx - 10}" y="{y:.1f}" width="20" height="3.6"/>')
            else:
                bars.append(f'<rect x="{cx - 10}" y="{y:.1f}" width="8" height="3.6"/>'
                            f'<rect x="{cx + 2}" y="{y:.1f}" width="8" height="3.6"/>')
        bagua_lines.append(f'<g transform="rotate({45 * i} {cx} {by})">' + "".join(bars) + "</g>")
    r = 15
    taiji = (f'<circle cx="{cx}" cy="{by}" r="{r + 1.5}" fill="{GOLD}"/>'
             f'<circle cx="{cx}" cy="{by}" r="{r}" fill="{LACQUER_DARK}"/>'
             f'<path d="M{cx},{by - r} A{r},{r} 0 0 1 {cx},{by + r} A{r / 2},{r / 2} 0 0 1 {cx},{by} '
             f'A{r / 2},{r / 2} 0 0 0 {cx},{by - r} Z" fill="{GOLD}"/>'
             f'<circle cx="{cx}" cy="{by - r / 2}" r="2.3" fill="{LACQUER_DARK}"/>'
             f'<circle cx="{cx}" cy="{by + r / 2}" r="2.3" fill="{GOLD}"/>')
    return f"""<svg xmlns="http://www.w3.org/2000/svg" width="{w * SCALE}" height="{h * SCALE}" viewBox="0 0 {w} {h}">
  <defs>
    <linearGradient id="tube" x1="0" y1="0" x2="1" y2="0">
      <stop offset="0" stop-color="{BAMBOO_DARK}"/><stop offset="0.3" stop-color="{BAMBOO_LIGHT}"/>
      <stop offset="0.55" stop-color="{BAMBOO}"/><stop offset="1" stop-color="{BAMBOO_DARK}"/>
    </linearGradient>
    <linearGradient id="band" x1="0" y1="0" x2="1" y2="0">
      <stop offset="0" stop-color="{LACQUER_DARK}"/><stop offset="0.32" stop-color="{LACQUER}"/>
      <stop offset="0.6" stop-color="{LACQUER}"/><stop offset="1" stop-color="{LACQUER_DARK}"/>
    </linearGradient>
  </defs>
  <ellipse cx="{cx}" cy="{top}" rx="{half - 6}" ry="16" fill="#3b2410"/>
  {''.join(sticks)}
  <path d="M{cx - half},{top} L{cx - half + 6},{bottom} A{half - 6},18 0 0 0 {cx + half - 6},{bottom} L{cx + half},{top}
           A{half},20 0 0 1 {cx - half},{top} Z" fill="url(#tube)" stroke="{BAMBOO_DARK}" stroke-width="2"/>
  <path d="M{cx - half + 2},{top + 82} A{half - 2},16 0 0 0 {cx + half - 2},{top + 82}" fill="none" stroke="{BAMBOO_DARK}" stroke-width="2.5" opacity="0.7"/>
  <path d="M{cx - half + 3},{top + 86} L{cx - half + 5},{top + 236} A{half - 5},17 0 0 0 {cx + half - 5},{top + 236}
           L{cx + half - 3},{top + 86} A{half - 3},16 0 0 1 {cx - half + 3},{top + 86} Z" fill="url(#band)"/>
  <path d="M{cx - half + 3},{top + 96} A{half - 3},16 0 0 0 {cx + half - 3},{top + 96}" fill="none" stroke="{GOLD}" stroke-width="2"/>
  <path d="M{cx - half + 5},{top + 226} A{half - 5},17 0 0 0 {cx + half - 5},{top + 226}" fill="none" stroke="{GOLD}" stroke-width="2"/>
  <g fill="{GOLD}">{''.join(bagua_lines)}</g>
  {taiji}
  <path d="M{cx - half},{top} A{half},20 0 0 0 {cx + half},{top}" fill="none" stroke="{BAMBOO_LIGHT}" stroke-width="5"/>
  <path d="M{cx - half},{top} A{half},20 0 0 1 {cx + half},{top}" fill="none" stroke="{BAMBOO_DARK}" stroke-width="3"/>
</svg>
"""


def stick_svg():
    w, h = 40, 420
    return (f'<svg xmlns="http://www.w3.org/2000/svg" width="{w * SCALE}" height="{h * SCALE}" viewBox="0 0 {w} {h}">'
            + stick_shape(w / 2, 6, h - 12, 22, 0) + "</svg>\n")


def glow_svg():
    w = 256
    return (f'<svg xmlns="http://www.w3.org/2000/svg" width="{w * SCALE}" height="{w * SCALE}" viewBox="0 0 {w} {w}">'
            f'<defs><radialGradient id="g"><stop offset="0" stop-color="#fff" stop-opacity="1"/>'
            f'<stop offset="0.35" stop-color="#fff" stop-opacity="0.45"/><stop offset="1" stop-color="#fff" stop-opacity="0"/>'
            f'</radialGradient></defs><circle cx="{w / 2}" cy="{w / 2}" r="{w / 2}" fill="url(#g)"/></svg>\n')


def render(svg_path, png_path, width, height):
    subprocess.run([CHROME, "--headless", "--disable-gpu", "--hide-scrollbars", "--force-device-scale-factor=1",
                    "--default-background-color=00000000", f"--window-size={width},{height}",
                    f"--screenshot={png_path}", "file://" + svg_path],
                   check=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)


def main():
    for p in (UPPER, LOWER):
        svg = os.path.join(HERE, p["name"] + ".svg")
        with open(svg, "w", encoding="utf-8") as f:
            f.write(slip_svg(p))
        render(svg, os.path.join(TEXTURES, p["name"] + ".png"), W * SCALE, H * SCALE)
        print("wrote", p["name"])

    for name, svg_text, size in (("Fortune_Cylinder", cylinder_svg(), (300, 520)),
                                 ("Fortune_Stick", stick_svg(), (40, 420)),
                                 ("Fortune_Glow", glow_svg(), (256, 256))):
        svg = os.path.join(HERE, name + ".svg")
        with open(svg, "w", encoding="utf-8") as f:
            f.write(svg_text)
        render(svg, os.path.join(TEXTURES, name + ".png"), size[0] * SCALE, size[1] * SCALE)
        print("wrote", name)

    # A preview of both on a dark backdrop, for looking at.
    preview = os.path.join(HERE, "preview.html")
    with open(preview, "w", encoding="utf-8") as f:
        f.write(f"""<!DOCTYPE html><html><body style="margin:0;background:#2a2622;display:flex;gap:60px;
justify-content:center;align-items:center;height:100vh">
<img src="Fortune_Cylinder.svg" style="height:420px"><img src="Fortune_Stick.svg" style="height:340px">
<img src="Fortune_Upper.svg" style="height:720px"><img src="Fortune_Lower.svg" style="height:720px">
</body></html>""")
    render(preview, os.path.join(HERE, "preview.png"), 1300, 780)
    os.remove(preview)


if __name__ == "__main__":
    sys.exit(main())
