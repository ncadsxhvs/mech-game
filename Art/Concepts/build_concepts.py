"""
Draws five original mech concept sheets as SVG and renders each to PNG
with headless Chrome.

  Concept_LichFrame   hooded necromancer mech, on a cream character sheet
  Concept_Bastion     heavy artillery mech, on a dark spec card
  Concept_Vanguard    white assault mech with blade and shield
  Concept_Specter     slim mono-eye sniper
  Concept_Ronin       red lacquer samurai mech

Every figure is drawn front-on in a 600 x 900 frame centred on x = 300.
Symmetric parts are written as (dx, y) pairs for the left half and mirrored.

Run:  python3 Art/Concepts/build_concepts.py
"""

import os
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
CHROME = "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome"
SIZE = 1200
CX = 300


# ---------------------------------------------------------------- primitives

def _pts(pts):
    return " ".join(f"{x:.1f},{y:.1f}" for x, y in pts)


def poly(pts, fill, ink, sw=3, extra=""):
    return (f'<polygon points="{_pts(pts)}" fill="{fill}" stroke="{ink}" '
            f'stroke-width="{sw}" stroke-linejoin="round" {extra}/>')


def sym(dpts, fill, ink, sw=3, extra="", k=1.0):
    """A left-half part in (dx, y) form and its mirror image."""
    left = [(CX - dx * k, y) for dx, y in dpts]
    right = [(CX + dx * k, y) for dx, y in dpts]
    return poly(left, fill, ink, sw, extra) + poly(right, fill, ink, sw, extra)


def line(x1, y1, x2, y2, ink, sw=3, extra=""):
    return (f'<line x1="{x1:.1f}" y1="{y1:.1f}" x2="{x2:.1f}" y2="{y2:.1f}" '
            f'stroke="{ink}" stroke-width="{sw}" stroke-linecap="round" {extra}/>')


def symline(dx1, y1, dx2, y2, ink, sw=3, k=1.0):
    return (line(CX - dx1 * k, y1, CX - dx2 * k, y2, ink, sw)
            + line(CX + dx1 * k, y1, CX + dx2 * k, y2, ink, sw))


def path(d, fill, ink, sw=3, extra=""):
    return (f'<path d="{d}" fill="{fill}" stroke="{ink}" stroke-width="{sw}" '
            f'stroke-linejoin="round" stroke-linecap="round" {extra}/>')


def circle(x, y, r, fill, ink, sw=3, extra=""):
    return f'<circle cx="{x:.1f}" cy="{y:.1f}" r="{r:.1f}" fill="{fill}" stroke="{ink}" stroke-width="{sw}" {extra}/>'


def text(x, y, s, size, fill, family="Georgia", weight="normal", anchor="start", extra=""):
    return (f'<text x="{x}" y="{y}" font-family="{family}" font-size="{size}" '
            f'font-weight="{weight}" fill="{fill}" text-anchor="{anchor}" {extra}>{s}</text>')


GLOW = """
<filter id="glow" x="-50%" y="-50%" width="200%" height="200%">
  <feGaussianBlur stdDeviation="6" result="b"/>
  <feMerge><feMergeNode in="b"/><feMergeNode in="b"/><feMergeNode in="SourceGraphic"/></feMerge>
</filter>
<filter id="soft" x="-50%" y="-50%" width="200%" height="200%">
  <feGaussianBlur stdDeviation="14"/>
</filter>
"""


# ---------------------------------------------------------------- shared body

def body(P, k=1.0, arms=True, legs=True, torso=True):
    """Legs, hips, torso and arms of a standing mech. k widens everything."""
    ink = P["ink"]
    o = []
    if legs:
        o.append(sym([(22, 450), (70, 450), (76, 560), (30, 575)], P["main"], ink, k=k))
        o.append(sym([(28, 610), (86, 605), (96, 790), (40, 800)], P["main"], ink, k=k))
        o.append(sym([(60, 640), (84, 636), (90, 760), (70, 766)], P["light"], ink, 2, k=k))
        o.append(sym([(26, 570), (80, 560), (86, 612), (52, 628), (24, 606)], P["accent"], ink, k=k))
        o.append(sym([(18, 795), (106, 785), (132, 852), (12, 856)], P["dark"], ink, k=k))
        o.append(sym([(30, 820), (110, 812)], P["dark"], ink, 2, k=k))
    if torso:
        o.append(sym([(0, 418), (38, 418), (42, 470), (0, 502)], P["dark"], ink, k=k))
        o.append(sym([(0, 396), (72, 392), (66, 442), (0, 446)], P["dark"], ink, k=k))
        o.append(sym([(0, 208), (62, 204), (102, 230), (98, 330), (72, 400), (0, 410)], P["main"], ink, k=k))
        o.append(sym([(8, 230), (82, 236), (86, 300), (10, 312)], P["accent"], ink, k=k))
        for i in range(3):
            o.append(symline(16, 336 + i * 18, 60 - i * 6, 336 + i * 18, ink, 3, k=k))
        o.append(sym([(0, 178), (26, 178), (28, 212), (0, 214)], P["dark"], ink, k=k))
    if arms:
        o.append(sym([(120, 290), (156, 292), (160, 372), (126, 374)], P["dark"], ink, k=k))
        o.append(sym([(116, 370), (172, 366), (182, 472), (124, 480)], P["main"], ink, k=k))
        o.append(sym([(150, 386), (170, 384), (176, 456), (156, 460)], P["light"], ink, 2, k=k))
        o.append(sym([(122, 476), (178, 470), (180, 512), (152, 528), (126, 514)], P["dark"], ink, k=k))
        o.append(sym([(98, 200), (160, 208), (178, 270), (152, 302), (104, 292), (90, 240)], P["accent"], ink, k=k))
        o.append(sym([(110, 214), (156, 220), (166, 262)], "none", P["light"], 3, k=k))
    return o


# ---------------------------------------------------------------- figures

def lich_frame(P):
    """Hooded necromancer mech with a bone banner and a floating tome."""
    ink = P["ink"]
    o = []
    # Cape behind the body, torn along the hem.
    hem = [(0, 770), (24, 820), (46, 772), (70, 846), (96, 790), (124, 870),
           (150, 800), (176, 880), (196, 810), (214, 860)]
    cape = [(0, 200), (110, 210), (176, 300), (222, 560)] + hem[::-1]
    o.append(sym(cape, P["cape"], ink))
    o.append(sym([(110, 230), (168, 320), (200, 560), (170, 520), (140, 640)], "none", P["capeLine"], 2))

    # Banner staff in the mech's right hand (viewer's left).
    sx = CX - 152
    o.append(poly([(sx - 7, 70), (sx + 7, 70), (sx + 9, 880), (sx - 9, 880)], P["dark"], ink))
    flag = [(sx - 6, 118), (sx - 118, 104), (sx - 128, 360), (sx - 104, 330),
            (sx - 96, 410), (sx - 70, 350), (sx - 52, 440), (sx - 34, 360), (sx - 6, 392)]
    o.append(poly(flag, P["banner"], ink))
    o.append(poly([(sx - 6, 132), (sx - 110, 120), (sx - 114, 150), (sx - 6, 160)], P["gold"], ink, 2))
    fx, fy = sx - 62, 248
    o.append(path(f"M{fx-30},{fy-6} Q{fx},{fy-52} {fx+30},{fy-6} L{fx+22},{fy+22} L{fx+10},{fy+22} "
                  f"L{fx+8},{fy+36} L{fx-8},{fy+36} L{fx-10},{fy+22} L{fx-22},{fy+22} Z",
                  P["bone"], ink, 2.5))
    o.append(poly([(fx - 20, fy - 6), (fx - 6, fy - 8), (fx - 8, fy + 8), (fx - 18, fy + 6)], ink, ink, 1))
    o.append(poly([(fx + 20, fy - 6), (fx + 6, fy - 8), (fx + 8, fy + 8), (fx + 18, fy + 6)], ink, ink, 1))
    o.append(poly([(sx - 34, 92), (sx + 34, 92), (sx + 30, 104), (sx - 30, 104)], P["gold"], ink, 2.5))
    o.append(poly([(sx, 18), (sx + 16, 58), (sx, 96), (sx - 16, 58)], P["gem"], ink, 2.5, 'filter="url(#glow)"'))

    o += body(P, legs=True, torso=True, arms=False)

    # Torn coat tails over the thighs.
    tail = [(34, 440), (100, 430), (126, 640), (104, 610), (110, 720), (84, 664),
            (66, 740), (50, 640), (36, 680)]
    o.append(sym(tail, P["cape"], ink))
    o.append(sym([(44, 470), (98, 462), (104, 500), (48, 508)], P["gold"], ink, 2))
    o.append(sym([(64, 520), (80, 520), (72, 560)], P["gem"], ink, 2))

    # Rib cage over the chest.
    o.append(sym([(0, 228), (14, 228), (14, 380), (0, 384)], P["bone"], ink, 2.5))
    for i in range(4):
        y = 246 + i * 30
        o.append(path(f"M{CX-16},{y} Q{CX-62},{y-4} {CX-74},{y+20}", "none", P["bone"], 7))
        o.append(path(f"M{CX+16},{y} Q{CX+62},{y-4} {CX+74},{y+20}", "none", P["bone"], 7))
    o.append(circle(CX, 300, 9, P["gem"], ink, 2, 'filter="url(#glow)"'))

    # Belt with gold plates.
    o.append(sym([(0, 398), (76, 392), (78, 420), (0, 426)], P["leather"], ink))
    o.append(poly([(CX - 18, 392), (CX + 18, 392), (CX + 22, 428), (CX, 444), (CX - 22, 428)], P["gold"], ink, 2.5))
    o.append(poly([(CX - 7, 402), (CX + 7, 402), (CX, 424)], P["gem"], ink, 1.5))

    o += body(P, legs=False, torso=False, arms=True)
    # Bony claws instead of fists.
    for side in (-1, 1):
        hx = CX + side * 150
        for f in range(4):
            x0 = hx + side * (-18 + f * 12)
            o.append(line(x0, 508, x0 + side * 2, 540 + (f % 2) * 6, P["bone"], 5))
    # Gold rims on the pauldrons.
    o.append(sym([(98, 200), (160, 208), (166, 222), (100, 214)], P["gold"], ink, 2))

    # Hood and skull face.
    o.append(sym([(0, 66), (44, 78), (76, 120), (86, 196), (66, 236), (40, 210),
                  (44, 150), (32, 112), (0, 102)], P["cape"], ink))
    o.append(sym([(44, 78), (76, 120), (86, 196), (80, 200), (70, 124), (40, 86)], P["gold"], ink, 2))
    o.append(sym([(0, 110), (30, 114), (44, 148), (38, 182), (20, 196), (0, 198)], P["bone"], ink))
    o.append(sym([(8, 140), (34, 136), (34, 154), (12, 160)], ink, ink, 1))
    o.append(sym([(14, 144), (30, 142), (28, 152), (16, 154)], P["glow"], P["glow"], 1, 'filter="url(#glow)"'))
    o.append(poly([(CX - 4, 164), (CX + 4, 164), (CX, 174)], ink, ink, 1))
    for i in range(-2, 3):
        o.append(line(CX + i * 6, 182, CX + i * 6, 194, ink, 2))
    o.append(line(CX - 16, 182, CX + 16, 182, ink, 2))
    o.append(circle(CX - 46, 100, 10, P["bone"], ink, 2))

    # Floating tome beside the left hand (viewer's right).
    bx, by = CX + 200, 330
    o.append(f'<g transform="rotate(-14 {bx} {by})">')
    o.append(circle(bx, by, 74, P["glow"], "none", 0, 'opacity="0.35" filter="url(#soft)"'))
    o.append(poly([(bx - 64, by - 46), (bx, by - 34), (bx + 64, by - 46), (bx + 64, by + 44),
                   (bx, by + 56), (bx - 64, by + 44)], P["leather"], ink))
    o.append(poly([(bx - 56, by - 40), (bx - 2, by - 28), (bx - 2, by + 46), (bx - 56, by + 36)], P["page"], ink, 2))
    o.append(poly([(bx + 56, by - 40), (bx + 2, by - 28), (bx + 2, by + 46), (bx + 56, by + 36)], P["page"], ink, 2))
    for i in range(4):
        o.append(line(bx - 46, by - 20 + i * 14, bx - 12, by - 12 + i * 14, P["capeLine"], 2))
    o.append(poly([(bx + 30, by - 14), (bx + 42, by + 4), (bx + 30, by + 22), (bx + 18, by + 4)], P["gem"], ink, 2, 'filter="url(#glow)"'))
    o.append('</g>')
    for i, (dx, dy, r) in enumerate([(-80, -60, 5), (70, -86, 4), (96, 40, 6), (-60, 90, 4), (20, -110, 3)]):
        o.append(circle(bx + dx, by + dy, r, P["glow"], "none", 0, 'filter="url(#glow)"'))
    return o


def bastion(P):
    """Heavy artillery mech: twin back cannons, a gatling arm, a squat head."""
    ink = P["ink"]
    k = 1.22
    o = []
    for side in (-1, 1):
        x = CX + side * 92
        o.append(poly([(x - 24, 40), (x + 24, 40), (x + 30, 250), (x - 30, 250)], P["dark"], ink))
        o.append(poly([(x - 16, 10), (x + 16, 10), (x + 18, 44), (x - 18, 44)], P["main"], ink))
        o.append(poly([(x - 30, 150), (x + 30, 150), (x + 34, 210), (x - 34, 210)], P["accent"], ink))
        o.append(circle(x, 24, 7, ink, ink, 1))
    o += body(P, k=k)
    o.append(sym([(10, 238), (60, 240), (60, 262), (12, 262)], P["light"], ink, 2, k=k))
    # Armour skirt.
    o.append(sym([(40, 440), (100, 430), (112, 520), (54, 530)], P["main"], ink, k=k))
    o.append(sym([(48, 452), (96, 444)], P["accent"], ink, 2, k=k))
    # Huge pauldrons with hazard stripes.
    o.append(sym([(96, 190), (190, 200), (210, 290), (180, 320), (110, 300), (86, 236)], P["main"], ink))
    for i in range(4):
        o.append(symline(120 + i * 20, 210, 106 + i * 20, 290, P["accent"], 7))
    # Gatling on the mech's left arm (viewer's right).
    gx = CX + 220
    o.append(poly([(gx - 40, 380), (gx + 40, 380), (gx + 44, 520), (gx - 44, 520)], P["dark"], ink))
    for i in range(-2, 3):
        o.append(poly([(gx + i * 14 - 5, 520), (gx + i * 14 + 5, 520), (gx + i * 14 + 5, 680), (gx + i * 14 - 5, 680)], P["metal"], ink, 2))
    o.append(poly([(gx - 40, 600), (gx + 40, 600), (gx + 40, 620), (gx - 40, 620)], P["main"], ink, 2.5))
    o.append(poly([(gx - 30, 400), (gx + 30, 400), (gx + 30, 470), (gx - 30, 470)], P["accent"], ink, 2))
    # Squat head with a visor slit.
    o.append(sym([(0, 120), (40, 124), (54, 150), (50, 196), (0, 204)], P["main"], ink))
    o.append(sym([(0, 150), (46, 152), (44, 170), (0, 170)], ink, ink, 1))
    o.append(sym([(0, 156), (36, 157), (34, 165), (0, 165)], P["glow"], P["glow"], 1, 'filter="url(#glow)"'))
    o.append(sym([(18, 180), (40, 178), (36, 196), (20, 200)], P["dark"], ink, 2))
    o.append(line(CX + 40, 124, CX + 54, 70, ink, 4))
    return o


def vanguard(P):
    """White assault mech: forward crest, energy blade, hex shield."""
    ink = P["ink"]
    o = []
    # Back thrusters.
    o.append(sym([(50, 190), (150, 120), (176, 140), (100, 260)], P["dark"], ink))
    o.append(sym([(150, 120), (176, 140), (190, 112), (160, 96)], P["accent"], ink))
    # Energy blade in the mech's right hand (viewer's left), angled up.
    hx, hy = CX - 150, 500
    o.append(poly([(hx - 8, hy + 40), (hx + 8, hy + 40), (hx + 8, hy - 10), (hx - 8, hy - 10)], P["dark"], ink))
    o.append(poly([(hx - 24, hy - 10), (hx + 24, hy - 10), (hx + 24, hy - 24), (hx - 24, hy - 24)], P["accent"], ink, 2.5))
    o.append(poly([(hx - 12, hy - 24), (hx + 12, hy - 24), (hx + 4, 40), (hx - 4, 40)], P["blade"], P["blade"], 2, 'filter="url(#glow)"'))
    o.append(poly([(hx - 5, hy - 24), (hx + 5, hy - 24), (hx + 1, 60), (hx - 1, 60)], "#ffffff", "none", 0))
    o += body(P)
    o.append(poly([(CX - 26, 250), (CX + 26, 250), (CX + 30, 290), (CX, 304), (CX - 30, 290)], P["core"], ink, 2.5))
    o.append(circle(CX, 274, 9, "#ffd6d8", ink, 2, 'filter="url(#glow)"'))
    o.append(sym([(36, 440), (90, 432), (98, 500), (46, 506)], P["main"], ink))
    o.append(sym([(54, 450), (86, 446), (90, 480), (58, 484)], P["accent"], ink, 2))
    # Hex shield on the mech's left forearm (viewer's right).
    sx, sy = CX + 196, 440
    hexp = [(sx, sy - 120), (sx + 64, sy - 80), (sx + 64, sy + 60), (sx, sy + 140), (sx - 64, sy + 60), (sx - 64, sy - 80)]
    o.append(poly(hexp, P["main"], ink))
    o.append(poly([(sx, sy - 96), (sx + 46, sy - 66), (sx + 46, sy + 50), (sx, sy + 112), (sx - 46, sy + 50), (sx - 46, sy - 66)], P["accent"], ink, 2.5))
    o.append(poly([(sx - 8, sy - 60), (sx + 8, sy - 60), (sx + 8, sy + 80), (sx - 8, sy + 80)], P["core"], ink, 2))
    # Helmet with one forward blade crest and a visor band.
    o.append(sym([(0, 104), (36, 110), (50, 140), (46, 192), (24, 204), (0, 206)], P["main"], ink))
    o.append(sym([(0, 146), (46, 150), (44, 168), (0, 168)], ink, ink, 1))
    o.append(sym([(4, 152), (38, 155), (36, 163), (4, 163)], P["glow"], P["glow"], 1, 'filter="url(#glow)"'))
    o.append(sym([(0, 176), (22, 178), (18, 200), (0, 204)], P["core"], ink, 2))
    o.append(poly([(CX - 10, 110), (CX + 10, 110), (CX + 4, 30), (CX - 4, 30)], P["accent"], ink, 2.5))
    o.append(sym([(36, 110), (60, 84), (66, 90), (48, 132)], P["accent"], ink, 2.5))
    return o


def specter(P):
    """Slim sniper: mono-eye, antenna, rifle across the body, cloak tails."""
    ink = P["ink"]
    k = 0.86
    o = []
    o.append(sym([(0, 210), (96, 214), (150, 520), (120, 700), (90, 640), (60, 760), (0, 700)], P["cloak"], ink))
    o += body(P, k=k)
    o.append(sym([(10, 236), (66, 240), (70, 280), (12, 288)], P["light"], ink, 2, k=k))
    o.append(sym([(0, 300), (20, 300), (20, 380), (0, 384)], P["glow"], ink, 2, 'opacity="0.9"', k=k))
    # Long rifle held diagonally across the body.
    def rot(x, y):
        import math
        a = math.radians(-9)
        cx, cy = CX, 500
        dx, dy = x - cx, y - cy
        return (cx + dx * math.cos(a) - dy * math.sin(a), cy + dx * math.sin(a) + dy * math.cos(a))
    def rpoly(pts, fill, sw=3, extra=""):
        return poly([rot(x, y + 30) for x, y in pts], fill, ink, sw, extra)
    o.append(rpoly([(CX - 250, 462), (CX + 300, 462), (CX + 300, 474), (CX - 250, 474)], P["dark"]))
    o.append(rpoly([(CX - 170, 450), (CX + 60, 450), (CX + 70, 492), (CX - 150, 500)], P["main"]))
    o.append(rpoly([(CX - 260, 452), (CX - 170, 446), (CX - 160, 506), (CX - 250, 520)], P["dark"]))
    o.append(rpoly([(CX - 40, 420), (CX + 40, 420), (CX + 40, 446), (CX - 40, 446)], P["dark"]))
    o.append(rpoly([(CX + 30, 424), (CX + 44, 424), (CX + 44, 442), (CX + 30, 442)], P["glow"], 1.5, 'filter="url(#glow)"'))
    o.append(rpoly([(CX + 290, 456), (CX + 330, 456), (CX + 330, 480), (CX + 290, 480)], P["main"]))
    # Round head with a mono-eye slit.
    o.append(sym([(0, 112), (34, 118), (48, 150), (44, 190), (22, 206), (0, 208)], P["main"], ink))
    o.append(sym([(0, 146), (44, 148), (42, 166), (0, 166)], ink, ink, 1))
    o.append(circle(CX + 12, 156, 8, P["glow"], P["glow"], 1, 'filter="url(#glow)"'))
    o.append(sym([(0, 176), (30, 178), (24, 200), (0, 204)], P["dark"], ink, 2))
    o.append(line(CX - 34, 122, CX - 70, 40, ink, 4))
    o.append(circle(CX - 70, 40, 5, P["glow"], ink, 2))
    return o


def ronin(P):
    """Samurai mech: crescent crest, layered sode, tassets and a katana."""
    ink = P["ink"]
    o = []
    # Sheath at the left hip, behind.
    o.append(poly([(CX + 60, 420), (CX + 76, 410), (CX + 250, 700), (CX + 236, 712)], P["dark"], ink))
    o += body(P)
    o.append(sym([(8, 230), (82, 236), (86, 300), (10, 312)], P["main"], ink))
    for i in range(3):
        o.append(symline(12, 246 + i * 20, 80, 250 + i * 20, P["gold"], 3))
    # Layered tassets.
    for r in range(3):
        y = 430 + r * 34
        o.append(sym([(30, y), (100 + r * 6, y - 6), (106 + r * 6, y + 34), (34, y + 40)], P["main"], ink))
        o.append(symline(34, y + 34, 104 + r * 6, y + 28, P["gold"], 3))
    o.append(poly([(CX - 26, 430), (CX + 26, 430), (CX + 22, 540), (CX - 22, 540)], P["dark"], ink))
    # Layered sode on the shoulders.
    for r in range(3):
        y = 206 + r * 30
        o.append(sym([(96, y), (178, y + 10), (186, y + 46), (102, y + 38)], P["main"], ink))
        o.append(symline(102, y + 36, 184, y + 44, P["gold"], 3))
    # Katana in the mech's right hand (viewer's left), pointing down.
    hx = CX - 150
    o.append(poly([(hx - 6, 470), (hx + 6, 470), (hx + 6, 530), (hx - 6, 530)], P["dark"], ink))
    o.append(poly([(hx - 20, 528), (hx + 20, 528), (hx + 20, 538), (hx - 20, 538)], P["gold"], ink, 2))
    o.append(path(f"M{hx-5},{538} L{hx+5},{538} Q{hx+14},{720} {hx-14},{872} Q{hx-6},{720} {hx-5},{538} Z", P["steel"], ink, 2.5))
    o.append(path(f"M{hx+1},{548} Q{hx+8},{720} {hx-10},{850}", "none", "#ffffff", 2))
    # Kabuto: wide flaps, crescent crest, dark mask with eyes.
    o.append(sym([(0, 96), (42, 100), (62, 130), (58, 150), (0, 148)], P["main"], ink))
    o.append(sym([(40, 140), (96, 160), (104, 186), (54, 178)], P["main"], ink))
    o.append(sym([(44, 152), (96, 168)], P["gold"], ink, 2))
    o.append(sym([(0, 146), (40, 148), (38, 196), (20, 210), (0, 212)], P["dark"], ink))
    o.append(sym([(10, 162), (32, 164), (30, 172), (12, 172)], P["glow"], P["glow"], 1, 'filter="url(#glow)"'))
    o.append(sym([(6, 186), (24, 184)], "none", P["gold"], 2))
    o.append(poly([(CX - 6, 70), (CX + 6, 70), (CX + 6, 100), (CX - 6, 100)], P["gold"], ink, 2))
    o.append(path(f"M{CX-84},{20} Q{CX},{110} {CX+84},{20} Q{CX},{80} {CX-84},{20} Z", P["gold"], ink, 2.5))
    o.append(circle(CX, 104, 10, P["main"], ink, 2.5))
    return o


# ---------------------------------------------------------------- sheets

LICH = dict(ink="#1c1730", main="#2e2a44", dark="#1f1c30", light="#4a4566", accent="#3f3462",
            cape="#5a4a94", capeLine="#3a2f66", banner="#6c5aa8", gold="#c9a253", gem="#b07cff",
            glow="#d6b3ff", bone="#ece4d0", leather="#5a4032", page="#efe4c8")


def lineart(P):
    paper = "#f7f4ec"
    return {k: (paper if k not in ("ink",) else "#6b6878") for k in P}


def lich_sheet():
    W = SIZE
    o = [f'<rect width="{W}" height="{W}" fill="#efebe2"/>',
         f'<rect x="18" y="18" width="{W-36}" height="{W-36}" fill="none" stroke="#2a3050" stroke-width="3"/>']
    o.append(text(40, 128, "LICH-FRAME", 118, "#232a4a", "Didot", "bold"))
    o.append(line(40, 150, 760, 150, "#232a4a", 3))
    o.append(text(44, 186, "Necromancer type  -  Ward of the Hollow Choir", 24, "#3a3f5c", "Georgia", "normal", "start", 'font-style="italic"'))

    # Left column.
    def tag(x, y, w, s):
        return (f'<rect x="{x}" y="{y}" width="{w}" height="46" fill="#2b3156"/>'
                + text(x + 16, y + 33, s, 28, "#f3efe4", "Georgia"))
    o.append(tag(40, 230, 260, "Introduction"))
    intro = ["A grave-bell unit that", "fights from the back line:", "curses that wear armour",
             "down, drones raised from", "wreckage, and wards for", "its own squad."]
    for i, s in enumerate(intro):
        o.append(text(44, 312 + i * 32, s, 23, "#2a2d40"))
    o.append(tag(40, 520, 200, "Skill"))
    for i in range(4):
        cx = 76 + i * 64
        o.append(circle(cx, 610, 26, "#3a2f66", "#c9a253", 3))
        o.append(circle(cx, 610, 13, LICH["gem"], "none", 0, 'filter="url(#glow)"'))
    traits = [("Offence", ["Curse fields over time,", "raised wreck drones."]),
              ("Defence", ["Bone shields, drone", "screen, armour leech."])]
    y = 690
    for title, lines in traits:
        o.append(text(44, y, title, 28, "#232a4a", "Georgia", "bold"))
        for j, s in enumerate(lines):
            o.append(text(44, y + 34 + j * 30, s, 22, "#2a2d40"))
        y += 140

    # Figure.
    fig = lich_frame(LICH)
    o.append(f'<g transform="translate(298 228) scale(1.0)">' + "".join(fig) + "</g>")

    # Right column: character box with a line-art turnaround.
    o.append(tag(890, 230, 270, "Character"))
    o.append(f'<rect x="890" y="290" width="270" height="380" fill="#f7f4ec" stroke="#2b3156" stroke-width="2"/>')
    art = lich_frame(lineart(LICH))
    o.append(f'<g transform="translate(860 300) scale(0.40)" opacity="0.9">' + "".join(art).replace('filter="url(#glow)"', "") + "</g>")
    o.append(text(1025, 662, "front", 18, "#6b6878", "Georgia", "normal", "middle"))
    note = ["A field commander that", "turns the wrecks of a", "battle into its army."]
    for i, s in enumerate(note):
        o.append(text(894, 720 + i * 30, s, 22, "#2a2d40"))

    o.append(tag(890, 840, 270, "Equipment"))
    eq = []
    # Mini banner staff.
    eq.append(poly([(900, 990), (1150, 960), (1152, 966), (902, 996)], "#1f1c30", "#1c1730", 2))
    eq.append(poly([(1030, 974), (1120, 962), (1124, 1000), (1100, 994), (1090, 1012), (1070, 996), (1040, 1006)], LICH["banner"], "#1c1730", 2))
    eq.append(poly([(1150, 952), (1166, 962), (1152, 974), (1140, 964)], LICH["gem"], "#1c1730", 2))
    # Mini tome and bone shield.
    eq.append(poly([(910, 1020), (960, 1030), (960, 1090), (910, 1080)], LICH["leather"], "#1c1730", 2))
    eq.append(poly([(924, 1046), (946, 1050), (946, 1066), (924, 1062)], LICH["gem"], "#1c1730", 1.5))
    eq.append(path("M990,1020 L1050,1020 L1048,1060 Q1020,1100 992,1060 Z", LICH["bone"], "#1c1730", 2.5))
    eq.append(circle(1020, 1050, 8, LICH["gem"], "#1c1730", 1.5))
    eq.append(poly([(1080, 1030), (1150, 1030), (1146, 1090), (1084, 1090)], LICH["cape"], "#1c1730", 2))
    eq.append(text(1115, 1068, "III", 22, LICH["gold"], "Georgia", "bold", "middle"))
    o += eq

    o.append(text(44, 1150, "AIMLESS MECH", 30, "#232a4a", "Didot", "bold"))
    o.append(text(44, 1176, "concept sheet 01", 18, "#6b6878", "Georgia", "normal", "start", 'font-style="italic"'))
    return o


def spec_card(no, name, zh, role, P, figure, stats, notes):
    W = SIZE
    o = [f'<rect width="{W}" height="{W}" fill="{P["bg"]}"/>']
    for i in range(0, W, 40):
        o.append(line(i, 0, i, W, P["grid"], 1))
        o.append(line(0, i, W, i, P["grid"], 1))
    o.append(circle(470, 640, 380, P["accent"], "none", 0, 'opacity="0.12" filter="url(#soft)"'))
    o.append(text(60, 120, name, 104, P["title"], "Copperplate", "bold"))
    o.append(text(64, 172, f"{zh}  ·  {role}", 34, P["sub"], "PingFang SC"))
    o.append(text(W - 60, 120, f"No.{no:02d}", 40, P["sub"], "Copperplate", "normal", "end"))
    o.append(line(60, 196, W - 60, 196, P["sub"], 2))
    o.append(f'<g transform="translate(150 230) scale(1.0)">' + "".join(figure(P)) + "</g>")

    x0 = 860
    o.append(text(x0, 290, "参数", 30, P["title"], "PingFang SC", "bold"))
    for i, (label, v) in enumerate(stats):
        y = 340 + i * 72
        o.append(text(x0, y, label, 24, P["sub"], "PingFang SC"))
        o.append(f'<rect x="{x0}" y="{y+14}" width="280" height="14" fill="{P["grid"]}" stroke="{P["sub"]}" stroke-width="1"/>')
        o.append(f'<rect x="{x0}" y="{y+14}" width="{28*v}" height="14" fill="{P["accent"]}"/>')
        o.append(text(x0 + 280, y, f"{v}/10", 22, P["sub"], "Copperplate", "normal", "end"))
    o.append(text(x0, 740, "设定", 30, P["title"], "PingFang SC", "bold"))
    for i, s in enumerate(notes):
        o.append(text(x0, 786 + i * 38, s, 22, P["sub"], "PingFang SC"))
    o.append(text(60, W - 50, "AIMLESS MECH  ·  CONCEPT", 24, P["sub"], "Copperplate"))
    return o


BASTION = dict(ink="#16180f", main="#6b7546", dark="#3c4230", light="#9aa36a", accent="#e07a2a",
               metal="#8d8f88", glow="#ffb04a", bg="#141711", grid="#20251a", title="#f1e6cf", sub="#b9b49c")
VANGUARD = dict(ink="#141a26", main="#e9edf2", dark="#3a3f4a", light="#ffffff", accent="#2f5fb8",
                core="#c8323a", blade="#7fe8ff", glow="#7fe8ff", bg="#0d1422", grid="#17223a", title="#eef3fb", sub="#9fb0cc")
SPECTER = dict(ink="#11161b", main="#7d8794", dark="#2d333b", light="#a9b3bf", accent="#2bc1b4",
               cloak="#3b4450", glow="#5ff5e4", bg="#0e1215", grid="#182026", title="#e3f2f0", sub="#93a7a6")
RONIN = dict(ink="#150c0e", main="#b3242c", dark="#1d1b20", light="#e0565c", accent="#d4a640",
             gold="#d4a640", steel="#d9dde3", glow="#ff5a4a", bg="#170d0e", grid="#261517", title="#f6e7d0", sub="#c9a99a")

SHEETS = {
    "Concept_LichFrame": lich_sheet,
    "Concept_Bastion": lambda: spec_card(2, "BASTION", "堡垒", "重装炮击", BASTION, bastion,
        [("装甲", 10), ("机动", 3), ("火力", 9), ("射程", 7), ("近战", 4)],
        ["背负双联加农炮,", "左臂换装六管机炮。", "站定之后火力最猛,", "代价是转身很慢。"]),
    "Concept_Vanguard": lambda: spec_card(3, "VANGUARD", "先锋", "近身突击", VANGUARD, vanguard,
        [("装甲", 6), ("机动", 8), ("火力", 5), ("射程", 3), ("近战", 10)],
        ["光束长刃配六角盾,", "背部双推进器冲刺。", "额前单刃冠饰,", "胸口红色核心外露。"]),
    "Concept_Specter": lambda: spec_card(4, "SPECTER", "幽影", "远程狙击", SPECTER, specter,
        [("装甲", 3), ("机动", 7), ("火力", 7), ("射程", 10), ("近战", 2)],
        ["单眼头部和长天线,", "斗篷遮住机体轮廓。", "长管狙击枪斜持,", "胸口青色冷却条。"]),
    "Concept_Ronin": lambda: spec_card(5, "RONIN", "浪人", "居合斩", RONIN, ronin,
        [("装甲", 7), ("机动", 7), ("火力", 2), ("射程", 2), ("近战", 10)],
        ["朱漆层叠大袖和草摺,", "金色新月前立。", "右手长刀,", "左腰挂鞘。"]),
}


def svg(parts):
    return (f'<svg xmlns="http://www.w3.org/2000/svg" width="{SIZE}" height="{SIZE}" viewBox="0 0 {SIZE} {SIZE}">'
            f"<defs>{GLOW}</defs>" + "".join(parts) + "</svg>")


def main():
    only = sys.argv[1:]
    for name, build in SHEETS.items():
        if only and name not in only:
            continue
        src = os.path.join(HERE, name + ".svg")
        with open(src, "w") as f:
            f.write(svg(build()))
        png = os.path.join(HERE, name + ".png")
        subprocess.run([CHROME, "--headless", "--disable-gpu", "--hide-scrollbars",
                        f"--window-size={SIZE},{SIZE}", f"--screenshot={png}", "file://" + src],
                       check=True, capture_output=True)
        print(png)


if __name__ == "__main__":
    main()
