"""Closing Crew - Character Generation Agent: sprite part generator.

Draws every crew-member body part in the Closing Crew art style (Darkest Dungeon direction: heavy jagged
black ink, flat colour blocks, angular hatched shadow slabs) and renders each part to its own transparent
PNG through headless Microsoft Edge.

Parts whose colour the player chooses (skin, eyes, hair, facial hair) are drawn white/grey with black ink so
Unity can tint them by multiplying SpriteRenderer.color. Uniform parts (red short-sleeved shirt, khaki pants,
shoes) are drawn in their fixed colours.

Every part is authored in its own frame with the joint/pivot at (0,0); SVG y points down. The manifest
(parts.json) records pixel size and normalised Unity pivot for each sprite, plus the bone layout.

usage: python generate_parts.py <output dir>        (needs Microsoft Edge)
"""
import json, os, subprocess, sys, concurrent.futures as cf

EDGE = r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"
SCALE = 2            # px per art unit; the figure is ~400 art units tall -> 800 px
PPU = 400            # Unity pixels per unit -> figure is ~2 world units tall
INK = "#15110c"
SW = 7               # heavy ink outline (art units); revised up from 5 so lines survive gameplay zoom (eval D1)
OUTER_SW = 12        # silhouette-only outer contour (Juice2 A18): the part's outside edge reads as a 12-unit stroke
                     # (>=3 px at ortho 7), inner lines stay SW. Drawn by the #outer filter in render().
OUTER_GROW = OUTER_SW - SW   # R5 / A18: the visible edge band is SW/2 inside + SW/2 outside the path + the dilation, so
                             # a 12-unit band needs a 5-unit dilation (it was (OUTER_SW - SW) / 2 = 2.5: a 9.5-unit band)
PAD = 10             # art units added round every bbox in render() so the outer contour (SW/2 + OUTER_GROW = 8.5 units
                     # outside the path) and the #jag wobble are never clipped (R5: was 4, sized for the 2.5 dilation)
HATCH, HATCH_W, HATCH_OP = 9, 2.4, 0.7   # hatch spacing / line width / opacity (A18: was 4.5 / 1.1 / 0.55, grey at play zoom)
                                         # D20: the line sits mid-tile (x = HATCH/2), not on the tile edge where half of it was clipped
SLAB_LIFT, SLAB_MAX = 0.12, 0.58         # A18: every shadow slab is 0.12 darker (0.38 -> 0.5), capped

# fixed uniform colours (deep red short-sleeved shirt, khakis, dark shoes)
SHIRT, SHIRT_D, KHAKI, KHAKI_D, SHOE, BELT, TAG = "#8a1a14", "#5e1210", "#a89068", "#7a6446", "#2a1c12", "#1a120c", "#c8b890"
WHITE, GREY = "#f4f2ee", "#000"
RIM, RIM_W = "#e07a4a", 5    # warm rim light on the shirt: fully opaque and 5 units wide so the red shirt holds its edge
                             # against the red neon (Juice2 A45; was 4 units at 0.75)

def pts(p):
    return " ".join(f"{x:.1f},{y:.1f}" for x, y in p)

def P(p, fill, sw=SW, extra=""):
    return f'<polygon points="{pts(p)}" fill="{fill}" stroke="{INK}" stroke-width="{sw}" stroke-linejoin="miter" stroke-miterlimit="3" {extra}/>'

def slab(p, op=0.38, hatch=True):
    op = op if op >= SLAB_MAX else min(SLAB_MAX, op + SLAB_LIFT)
    o = f'<polygon points="{pts(p)}" fill="#000" opacity="{op:.2f}"/>'
    if hatch:
        o += f'<polygon points="{pts(p)}" fill="url(#hatch)"/>'
    return o

def line(d, w=3, op=1.0, col=INK):
    return f'<path d="{d}" fill="none" stroke="{col}" stroke-width="{w}" opacity="{op}" stroke-linecap="square"/>'

def stipple(p, op=0.9):
    return f'<polygon points="{pts(p)}" fill="url(#stip)" opacity="{op}"/>'

# ------------------------------------------------------------------ bone layout (art units, y down)
# Offsets are child joint relative to parent joint. Female: narrower shoulders, shorter limbs (shorter body).
BONES = {
    "male": {
        "Hips": (0, -196), "Torso": (0, 0), "Neck": (0, -122), "Head": (0, -8),
        "UpperArm_R": (40, -102), "Forearm_R": (0, 64), "Hand_R": (0, 58),
        "UpperArm_L": (-40, -102), "Forearm_L": (0, 64), "Hand_L": (0, 58),
        "Thigh_R": (13, 2), "Shin_R": (0, 90), "Foot_R": (0, 88),
        "Thigh_L": (-13, 2), "Shin_L": (0, 90), "Foot_L": (0, 88),
        "limbScale": 1.0, "torso": "torso_m",
    },
    "female": {
        "Hips": (0, -180), "Torso": (0, 0), "Neck": (0, -114), "Head": (0, -8),
        "UpperArm_R": (34, -95), "Forearm_R": (0, 59), "Hand_R": (0, 53),
        "UpperArm_L": (-34, -95), "Forearm_L": (0, 59), "Hand_L": (0, 53),
        "Thigh_R": (12, 2), "Shin_R": (0, 82), "Foot_R": (0, 80),
        "Thigh_L": (-12, 2), "Shin_L": (0, 82), "Foot_L": (0, 80),
        "limbScale": 0.915, "torso": "torso_f",
    },
}
EYES = {"Eye_L": (-10, -43.5), "Eye_R": (10, -43.5), "Eye_Side": (16.5, -43.5)}   # relative to Head joint; Eye_Side = profile eye

PARTS = {}  # name -> (svg body, (minx, miny, maxx, maxy))

def part(name, bbox):
    def deco(fn):
        PARTS[name] = (fn(), bbox)
        return fn
    return deco

# ------------------------------------------------------------------ uniform: legs, hips, torso, sleeves, shoes
@part("thigh", (-24, -10, 24, 100))
def _():
    return (P([(-18, -5), (18, -5), (14, 93), (-13, 93)], KHAKI) + slab([(4, -5), (18, -5), (14, 93), (6, 93)], 0.4)
            + line("M-6,10 L-3,60", 3, 0.7) + line("M-12,-2 L-10,40", 3, 0.5, "#e0c890"))

@part("shin", (-18, -8, 18, 96))
def _():
    return (P([(-14, -3), (14, -3), (11, 91), (-10, 91)], KHAKI) + slab([(3, -3), (14, -3), (11, 91), (4, 91)], 0.42)
            + line("M-4,20 L-2,70", 3, 0.6) + P([(-12, 74), (11, 74), (11, 91), (-10, 91)], KHAKI_D, 4))

@part("shoe", (-22, -12, 40, 24))
def _():
    return (P([(-13, -8), (11, -8), (17, 5), (34, 9), (35, 18), (-16, 18), (-16, 6)], SHOE)
            + line("M-15,14 L34,14", 3, 0.9, "#4a3424") + slab([(10, -8), (17, 5), (34, 9), (35, 18), (12, 18)], 0.35, False))

@part("hips", (-40, -24, 40, 26))
def _():
    return (P([(-33, -8), (33, -8), (36, 20), (-36, 20)], KHAKI) + slab([(8, -8), (33, -8), (36, 20), (12, 20)], 0.4)
            + P([(-34, -18), (34, -18), (34, -6), (-34, -6)], BELT, 4) + f'<rect x="-6" y="-17" width="12" height="10" fill="#8a7a50" stroke="{INK}" stroke-width="2.5"/>'
            + line("M2,-6 L4,18", 3))

def torso(shw, wst, chest=False, back=False):
    body = [(-wst, 4), (wst, 4), (wst + 2, -40), (shw - 4, -104), (shw, -114), (16, -124), (0, -116), (-16, -124), (-shw, -114), (-shw + 4, -104), (-wst - 2, -40)]
    o = P(body, SHIRT)
    o += slab([(8, -120), (shw, -114), (shw - 4, -104), (wst + 2, -40), (wst, 4), (12, 4), (18, -50), (10, -90)], 0.45)
    if back:
        # Seen from behind: a collar band across the nape, a centre back seam, no placket, name tag or pocket.
        o += P([(-16, -124), (16, -124), (14, -116), (-14, -116)], SHIRT_D, 3.5)
        o += line("M0,-114 L1,-6", 3, 0.6)
        o += line(f"M{-shw + 8},-104 L{-wst + 4},-60 M{shw - 8},-104 L{wst - 4},-60", 3, 0.5)            # shoulder blades
    else:
        o += P([(-16, -124), (0, -116), (16, -124), (10, -128), (0, -122), (-10, -128)], SHIRT_D, 3.5)  # collar
        o += line("M0,-116 L-2,-80", 3.5)                                                               # placket
        o += f'<rect x="8" y="-106" width="16" height="9" fill="{TAG}" stroke="{INK}" stroke-width="2.5"/>'
        o += line(f"M{-wst + 6},-70 L{-wst + 22},-70 L{-wst + 22},-56", 3, 0.8)                         # pocket
    o += line(f"M{-shw + 2},-112 L{-wst - 1},-44 L{-wst + 1},0", RIM_W, 1.0, RIM)                       # warm rim (A45)
    o += line("M-12,-60 L-6,-20 M14,-80 L20,-40", 3, 0.6)
    if chest and not back:
        o += line(f"M{-wst + 4},-78 Q-8,-66 0,-74 Q8,-66 {wst - 4},-78", 3, 0.7)
    o += line(f"M{-wst},2 L{wst},2", 4)
    return o

def torso_side(back, front, chest=False):
    """The shirt in profile, facing +x (Juice2 A7): about 70 units deep instead of the front torso squashed to a sliver.
    back / front: x of the shoulder blade and the chest. Lit from the front like head_side, so the slab sits on the back."""
    body = [(-back + 4, 4), (front - 6, 4), (front - 3, -40), (front, -78 if not chest else -70), (front - 4, -104),
            (front - 18, -122), (6, -126), (-10, -124), (-back + 6, -116), (-back, -98), (-back + 3, -40)]
    if chest:
        body[3:3] = [(front + 6, -78), (front + 4, -92)]
    o = P(body, SHIRT)
    o += slab([(-back + 4, 4), (-6, 4), (-10, -50), (-12, -100), (-10, -124), (-back + 6, -116), (-back, -98), (-back + 3, -40)], 0.45)
    o += P([(-10, -124), (6, -126), (front - 18, -122), (front - 24, -114), (2, -116), (-8, -116)], SHIRT_D, 3.5)  # collar
    o += f'<rect x="{front - 20}" y="-106" width="13" height="9" fill="{TAG}" stroke="{INK}" stroke-width="2.5"/>'   # name tag
    o += line("M-2,-112 L0,-4", 3, 0.6)                                                                     # side seam
    o += line(f"M{-back + 8},-96 L{-back + 10},-60", 3, 0.5)                                                # shoulder blade
    o += line(f"M{front - 3},-100 L{front},-74 L{front - 3},-40 L{front - 6},0", RIM_W, 1.0, RIM)           # warm rim
    o += line(f"M10,-70 L16,-30 M{front - 14},-60 L{front - 10},-24", 3, 0.6)                               # folds
    if chest:
        o += line(f"M{front - 14},-84 Q{front - 2},-70 {front - 10},-64", 3, 0.7)
    o += line(f"M{-back + 4},2 L{front - 6},2", 4)
    return o

@part("torso_m", (-54, -134, 54, 10))
def _():
    return torso(46, 34)

@part("torso_f", (-48, -134, 48, 10))
def _():
    return torso(40, 28, chest=True)

@part("torso_m_back", (-54, -134, 54, 10))
def _():
    return torso(46, 34, back=True)

@part("torso_f_back", (-48, -134, 48, 10))
def _():
    return torso(40, 28, chest=True, back=True)

@part("torso_m_side", (-42, -134, 46, 10))
def _():
    return torso_side(34, 38)

@part("torso_f_side", (-38, -134, 46, 10))
def _():
    return torso_side(30, 32, chest=True)

@part("sleeve", (-24, -16, 26, 44))
def _():
    return (P([(-17, -9), (15, -11), (20, 33), (-16, 37)], SHIRT) + slab([(2, -10), (15, -11), (20, 33), (6, 35)], 0.45)
            + line("M-15,31 L19,27", 4) + line("M-15,-4 L-14,30", RIM_W, 1.0, RIM))

# ------------------------------------------------------------------ skin parts (white base, tinted in Unity)
@part("upperarm", (-16, -10, 16, 70))
def _():
    return P([(-10, -4), (10, -4), (9, 65), (-8, 65)], WHITE) + slab([(1, -4), (10, -4), (9, 65), (3, 65)], 0.4)

@part("forearm", (-15, -8, 15, 64))
def _():
    return (P([(-9, -2), (9, -2), (7, 59), (-7, 59)], WHITE) + slab([(1, -2), (9, -2), (7, 59), (2, 59)], 0.4)
            + line("M-4,14 L-2,36", 2.5, 0.6))

@part("hand", (-17, -10, 18, 30))
def _():
    return (P([(-11, -3), (8, -5), (13, 9), (9, 23), (-6, 23), (-12, 12)], WHITE) + slab([(3, -4), (8, -5), (13, 9), (9, 23), (2, 23)], 0.4, False)
            + line("M-8,10 L8,8 M-7,16 L8,15", 2.5, 0.8))

@part("neck", (-16, -20, 16, 10))
def _():
    return P([(-11, 5), (11, 5), (10, -15), (-10, -15)], WHITE) + slab([(1, 5), (11, 5), (10, -15), (3, -15)], 0.45, False)

HEAD = [(-24, -60), (-20, -74), (0, -79), (19, -74), (25, -60), (25, -40), (21, -20), (12, -6), (0, -1), (-12, -6), (-21, -20), (-25, -40)]

@part("head", (-34, -88, 34, 6))
def _():
    o = P([(-25, -46), (-31, -44), (-30, -30), (-24, -28)], WHITE, 4) + P([(25, -46), (31, -44), (30, -30), (24, -28)], WHITE, 4)
    o += P(HEAD, WHITE, 5.5)
    o += slab([(5, -79), (19, -74), (25, -60), (25, -40), (21, -20), (12, -6), (0, -1), (8, -20), (6, -40), (9, -60)], 0.32)
    o += f'<polygon points="{pts([(-22, -50), (22, -50), (21, -37), (6, -39), (0, -35), (-6, -39), (-21, -37)])}" fill="#000" opacity="0.42"/>'
    o += f'<polygon points="{pts([(-15, -47), (-5, -48), (-4, -40), (-15, -40)])}" fill="#ece6d8"/>'
    o += f'<polygon points="{pts([(5, -48), (15, -47), (15, -40), (4, -40)])}" fill="#e0d8c8"/>'
    o += line("M-22,-56 L-4,-50 M22,-57 L4,-50", 5)
    o += line("M-12,-66 L-4,-68 M4,-67 L12,-65 M-8,-62 L2,-63", 2.5, 0.75)
    o += line("M0,-37 L5,-24 L-2,-22", 3.5)
    o += line("M-10,-13 L-3,-15 L10,-12", 4)
    o += line("M-17,-22 L-13,-10 M17,-22 L13,-10", 2.5, 0.7)
    o += f'<polygon points="{pts([(-22, -34), (-12, -28), (-16, -18)])}" fill="#000" opacity="0.28"/>'
    return o

@part("iris", (-7, -7, 7, 7))
def _():
    return (f'<circle cx="0" cy="0" r="4.2" fill="{WHITE}" stroke="{INK}" stroke-width="1.4"/>'
            f'<circle cx="0" cy="0" r="1.5" fill="{INK}"/><rect x="0.4" y="-2.2" width="1.2" height="1.2" fill="#fff"/>')

# ------------------------------------------------------------------ hair styles (white base; pivot = head joint)
SKULL_CAP = [(-25, -54), (-21, -75), (0, -81), (20, -75), (25, -54), (20, -63), (0, -68), (-20, -63)]

@part("hair_bald", (-4, -4, 4, 4))
def _():
    return ""

@part("hair_shaved", (-32, -90, 32, -46))
def _():
    return stipple(SKULL_CAP, 1.0) + line("M-25,-54 L-21,-75 L0,-81 L20,-75 L25,-54", 2.5, 0.8)

@part("hair_mohawk", (-32, -112, 32, -46))
def _():
    return (stipple(SKULL_CAP, 0.9)
            + P([(-7, -70), (-10, -98), (-3, -88), (1, -108), (6, -90), (13, -100), (10, -70), (0, -76)], WHITE)
            + slab([(1, -108), (6, -90), (13, -100), (10, -70), (2, -74)], 0.35, False))

@part("hair_crewcut", (-34, -92, 34, -46))
def _():
    return P([(-27, -52), (-26, -72), (-15, -84), (14, -84), (25, -73), (27, -52), (21, -64), (8, -68), (-8, -68), (-21, -64)], WHITE) + \
        slab([(8, -84), (14, -84), (25, -73), (27, -52), (21, -64), (12, -68)], 0.35) + line("M-14,-80 L-10,-70 M-2,-82 L0,-70 M8,-82 L8,-70", 2.5, 0.7)

@part("hair_long", (-36, -94, 38, 18))
def _():
    return (P([(-27, -52), (-25, -77), (0, -86), (25, -77), (29, -48), (31, 10), (18, 2), (20, -48), (11, -67), (-12, -67), (-20, -48), (-20, 8), (-33, 12)], WHITE)
            + slab([(18, 2), (31, 10), (29, -48), (25, -77), (12, -84), (20, -48)], 0.38) + line("M-14,-74 L-24,-40 M6,-80 L14,-60", 2.5, 0.7))

@part("hairback_long", (-40, -74, 40, 40))
def _():
    return P([(-31, -62), (31, -62), (37, 34), (-37, 34)], WHITE) + slab([(4, -62), (31, -62), (37, 34), (8, 34)], 0.5)

@part("hair_cornrows", (-34, -90, 34, -40))
def _():
    # Five raised braids running front-to-back, separated by dark scalp partings (eval S-A3).
    cap = [(-26, -46), (-24, -70), (-12, -80), (0, -82), (12, -80), (24, -70), (26, -46), (21, -56), (12, -62), (-12, -62), (-21, -56)]
    o = f'<polygon points="{pts(cap)}" fill="#000" opacity="0.55" stroke="{INK}" stroke-width="4.5"/>'
    for x in (-18, -9, 0, 9, 18):
        x0, x1 = x * 1.2, x * 0.6
        braid = [(x0 - 3.6, -50 if abs(x) > 12 else -61), (x1 - 3, -81), (x1 + 3, -81), (x0 + 3.6, -50 if abs(x) > 12 else -61)]
        o += P(braid, WHITE, 3)
        for k in range(4):
            yy = -76 + k * (6 if abs(x) <= 12 else 7.5)
            o += line(f"M{x1 + (x0 - x1) * (k + 0.5) / 4.5 - 3},{yy} L{x1 + (x0 - x1) * (k + 0.5) / 4.5 + 3},{yy + 3}", 2, 0.85)
    return o

def bumpy(cx, cy, rx, ry, n=22, amp=4):
    import math
    out = []
    for i in range(n):
        a = i / n * 2 * math.pi
        r = 1 + (amp / rx if i % 2 == 0 else 0)
        out.append((cx + rx * r * math.cos(a), cy + ry * r * math.sin(a)))
    return out

@part("hair_afro", (-36, -98, 36, -46))
def _():
    return (P([(-28, -50), (-27, -74), (-14, -88), (0, -92), (14, -88), (27, -74), (28, -50), (20, -64), (0, -70), (-20, -64)], WHITE)
            + slab([(10, -90), (27, -74), (28, -50), (20, -64), (12, -68)], 0.35) + line("M-14,-82 L-10,-76 M2,-86 L4,-78 M14,-80 L12,-72", 3, 0.7))

@part("hairback_afro", (-58, -120, 58, -4))
def _():
    b = bumpy(0, -62, 50, 50)
    return P(b, WHITE) + slab([p for p in b if p[0] > 6] + [(6, -10), (6, -114)], 0.5)

@part("hair_receding", (-34, -86, 34, -38))
def _():
    # Hair at the temples and a horseshoe band over the crown, with a bare, high forehead (eval S-A3).
    return (P([(-27, -46), (-27, -66), (-21, -76), (-8, -82), (8, -82), (21, -76), (27, -66), (27, -46), (21, -48), (22, -64), (16, -72), (6, -76), (-6, -76), (-16, -72), (-22, -64), (-21, -48)], WHITE)
            + slab([(8, -82), (21, -76), (27, -66), (27, -46), (21, -48), (22, -64), (16, -72), (8, -76)], 0.35, False)
            + line("M-24,-58 L-22,-50 M24,-58 L22,-50 M-12,-80 L-10,-76 M10,-80 L10,-76", 2.5, 0.7))

# ------------------------------------------------------------------ facial hair (white base; pivot = head joint)
MUST = [(-13, -22), (0, -25), (13, -22), (14, -16), (0, -19), (-14, -16)]

@part("facial_shaved", (-4, -4, 4, 4))
def _():
    return ""

@part("facial_stubble", (-30, -44, 30, 6))
def _():
    return stipple([(-25, -38), (-21, -16), (-12, -4), (0, 0), (12, -4), (21, -16), (25, -38), (18, -26), (10, -20), (-10, -20), (-18, -26)], 1.0)

@part("facial_shortbeard", (-32, -44, 32, 8))
def _():
    b = [(-26, -38), (-22, -15), (-12, -3), (0, 2), (12, -3), (22, -15), (26, -38), (18, -27), (10, -11), (-10, -11), (-18, -27)]
    return P(b, WHITE) + P(MUST, WHITE, 4) + slab([(10, -11), (18, -27), (26, -38), (22, -15), (12, -3), (4, 0)], 0.35, False) + line("M-14,-14 L-10,-6 M0,-8 L0,0 M12,-14 L9,-6", 2.5, 0.7)

@part("facial_longbeard", (-32, -44, 32, 36))
def _():
    b = [(-26, -38), (-23, -10), (-13, 14), (0, 30), (13, 14), (23, -10), (26, -38), (17, -25), (10, -11), (-10, -11), (-17, -25)]
    return P(b, WHITE) + P(MUST, WHITE, 4) + slab([(10, -11), (17, -25), (26, -38), (23, -10), (13, 14), (0, 30), (6, 4)], 0.35) + line("M-10,-4 L-6,16 M0,-6 L0,22 M10,-4 L6,16", 2.5, 0.7)

@part("facial_goatee", (-18, -30, 18, 10))
def _():
    return P([(-9, -13), (9, -13), (11, -3), (0, 6), (-11, -3)], WHITE) + P(MUST, WHITE, 4) + line("M-6,-20 L-8,-12 M6,-20 L8,-12", 3)

@part("facial_mustache", (-20, -30, 20, -10))
def _():
    return P(MUST, WHITE, 4) + slab([(2, -24), (13, -22), (14, -16), (2, -19)], 0.3, False)

@part("facial_hungarian", (-30, -32, 30, -8))
def _():
    m = [(-25, -19), (-13, -27), (0, -25), (13, -27), (25, -19), (21, -12), (8, -17), (0, -16), (-8, -17), (-21, -12)]
    return P(m, WHITE, 4.5) + line("M-16,-22 L-12,-16 M-6,-24 L-4,-18 M6,-24 L4,-18 M16,-22 L12,-16", 2.5, 0.7)

@part("facial_handlebar", (-32, -40, 32, -10))
def _():
    return (P(MUST, WHITE, 4)
            + f'<path d="M-13,-19 Q-24,-18 -26,-28 Q-25,-34 -21,-32" fill="none" stroke="{INK}" stroke-width="7"/>'
            + f'<path d="M-13,-19 Q-24,-18 -26,-28 Q-25,-34 -21,-32" fill="none" stroke="{WHITE}" stroke-width="3"/>'
            + f'<path d="M13,-19 Q24,-18 26,-28 Q25,-34 21,-32" fill="none" stroke="{INK}" stroke-width="7"/>'
            + f'<path d="M13,-19 Q24,-18 26,-28 Q25,-34 21,-32" fill="none" stroke="{WHITE}" stroke-width="3"/>')

@part("facial_english", (-36, -30, 36, -12))
def _():
    return P([(-31, -21), (-11, -24), (0, -23), (11, -24), (31, -21), (11, -18), (0, -19), (-11, -18)], WHITE, 4)

@part("facial_imperial", (-28, -40, 28, 12))
def _():
    m = [(-14, -21), (0, -25), (14, -21), (22, -30), (24, -34), (16, -18), (0, -18), (-16, -18), (-24, -34), (-22, -30)]
    return P(m, WHITE, 4) + P([(-4, -11), (4, -11), (3, 8), (0, 11), (-3, 8)], WHITE, 4)

# ------------------------------------------------------------------ head views: side profile and back of head
# Side parts face screen-right (+x); the rig mirrors them for screen-left. Back parts are the back of the skull.
# Hair/facial names: <front sprite>_side and <front sprite>_back (pivot = head joint, like the front parts).
HEAD_SIDE = [(-22, -72), (-6, -80), (12, -77), (21, -67), (23, -52), (25, -46), (32, -33), (31, -29), (25, -28), (26, -22),
             (23, -18), (24, -11), (17, -3), (5, 0), (-6, -6), (-14, -15), (-24, -30), (-27, -50)]
HEAD_BACK = [(-24, -60), (-20, -74), (0, -79), (19, -74), (25, -60), (25, -40), (22, -22), (12, -10), (0, -6), (-12, -10), (-22, -22), (-25, -40)]

@part("head_side", (-36, -88, 40, 8))
def _():
    o = P(HEAD_SIDE, WHITE, 5.5)
    o += slab([(-22, -72), (-6, -80), (-8, -60), (-12, -36), (-10, -16), (-14, -15), (-24, -30), (-27, -50)], 0.32)
    o += f'<polygon points="{pts([(8, -50), (24, -49), (25, -38), (12, -37), (6, -42)])}" fill="#000" opacity="0.42"/>'   # eye socket
    o += f'<polygon points="{pts([(12, -47), (21, -47), (22, -40), (13, -40)])}" fill="#ece6d8"/>'                      # eye white
    o += line("M8,-52 L25,-49", 5)                                                                                    # brow
    o += line("M25,-46 L32,-33 L25,-29", 3.5)                                                                         # nose
    o += line("M17,-19 L25,-20", 4)                                                                                   # mouth
    o += line("M4,-26 L10,-12 M10,-66 L18,-63", 2.5, 0.7)                                                             # cheek, forehead
    o += P([(-10, -47), (-1, -49), (3, -39), (0, -28), (-9, -30)], WHITE, 4)                                          # ear
    o += line("M-5,-43 L-2,-37 L-5,-33", 2.5, 0.8)
    return o

@part("head_back", (-34, -88, 34, 6))
def _():
    o = P([(-25, -46), (-31, -44), (-30, -30), (-24, -28)], WHITE, 4) + P([(25, -46), (31, -44), (30, -30), (24, -28)], WHITE, 4)
    o += P(HEAD_BACK, WHITE, 5.5)
    o += slab([(5, -79), (19, -74), (25, -60), (25, -40), (22, -22), (12, -10), (0, -6), (8, -24), (6, -44), (9, -62)], 0.32)
    o += line("M-12,-14 L-4,-10 L4,-10 L12,-14", 3, 0.7)                                                              # nape
    return o

# side-view hair: front edge is the hairline above the brow, the rest wraps the back of the skull
SIDE_CAP = [(-29, -48), (-24, -72), (-6, -82), (12, -79), (22, -68), (24, -58), (16, -64), (2, -68), (-10, -62), (-18, -44)]
BACK_CAP = [(-27, -34), (-27, -62), (-21, -76), (0, -82), (20, -76), (27, -62), (27, -34), (16, -26), (0, -22), (-16, -26)]

@part("hair_bald_side", (-4, -4, 4, 4))
def _():
    return ""

@part("hair_bald_back", (-4, -4, 4, 4))
def _():
    return ""

@part("hair_shaved_side", (-36, -90, 32, -36))
def _():
    return stipple(SIDE_CAP, 1.0) + line("M-29,-48 L-24,-72 L-6,-82 L12,-79 L22,-68 L24,-58", 2.5, 0.8)

@part("hair_shaved_back", (-34, -90, 34, -14))
def _():
    return stipple(BACK_CAP, 1.0) + line("M-27,-34 L-27,-62 L-21,-76 L0,-82 L20,-76 L27,-62 L27,-34", 2.5, 0.8)

@part("hair_mohawk_side", (-40, -116, 32, -36))
def _():
    crest = [(20, -70), (16, -94), (6, -84), (-2, -106), (-10, -86), (-22, -100), (-22, -80), (-34, -86), (-26, -64), (-6, -78)]  # swept back
    return stipple(SIDE_CAP, 0.9) + P(crest, WHITE) + slab([(-22, -100), (-22, -80), (-34, -86), (-26, -64), (-12, -76)], 0.35, False)

@part("hair_mohawk_back", (-34, -112, 34, -14))
def _():
    strip = [(-7, -70), (-10, -98), (-3, -88), (1, -108), (6, -90), (13, -100), (10, -70), (7, -24), (-7, -24)]
    return stipple(BACK_CAP, 0.9) + P(strip, WHITE) + slab([(1, -108), (6, -90), (13, -100), (10, -70), (7, -24), (2, -24)], 0.35, False)

@part("hair_crewcut_side", (-38, -92, 34, -34))
def _():
    c = [(-30, -44), (-27, -70), (-10, -85), (12, -84), (24, -72), (27, -56), (20, -62), (8, -70), (-6, -68), (-14, -58), (-20, -40)]
    return P(c, WHITE) + slab([(-30, -44), (-27, -70), (-14, -82), (-16, -62), (-20, -40)], 0.35) + line("M-14,-80 L-10,-70 M0,-83 L2,-72 M12,-82 L12,-72", 2.5, 0.7)

@part("hair_crewcut_back", (-36, -94, 36, -14))
def _():
    c = [(-29, -32), (-28, -64), (-18, -82), (0, -86), (18, -82), (28, -64), (29, -32), (16, -24), (0, -20), (-16, -24)]
    return P(c, WHITE) + slab([(6, -86), (18, -82), (28, -64), (29, -32), (16, -24), (10, -24), (14, -60)], 0.35) + line("M-14,-74 L-12,-36 M0,-80 L0,-30 M14,-74 L12,-36", 2.5, 0.7)

@part("hair_long_side", (-38, -96, 34, -30))
def _():
    c = [(-30, -44), (-28, -72), (-8, -88), (14, -84), (26, -70), (28, -52), (20, -62), (6, -70), (-8, -64), (-14, -52), (-18, -38)]
    return P(c, WHITE) + slab([(-30, -44), (-28, -72), (-14, -84), (-16, -60), (-18, -38)], 0.38) + line("M8,-80 L-10,-66 M-4,-84 L-20,-60", 2.5, 0.7)

@part("hairback_long_side", (-46, -80, 4, 40))
def _():
    b = [(-14, -70), (-4, -66), (-6, -20), (-12, 30), (-40, 34), (-36, -20), (-32, -56)]
    return P(b, WHITE) + slab([(-24, -66), (-14, -70), (-4, -66), (-6, -20), (-12, 30), (-24, 32)], 0.5) + line("M-22,-40 L-26,20 M-14,-30 L-18,24", 2.5, 0.7)

@part("hair_long_back", (-42, -96, 42, 44))
def _():
    c = [(-29, -52), (-25, -78), (0, -88), (25, -78), (29, -52), (33, 2), (36, 36), (12, 30), (0, 38), (-12, 30), (-36, 36), (-33, 2)]
    return (P(c, WHITE) + slab([(4, -88), (25, -78), (29, -52), (33, 2), (36, 36), (12, 30), (8, -20)], 0.42)
            + line("M-18,-70 L-22,24 M-6,-80 L-6,28 M8,-78 L10,26 M20,-66 L24,24", 2.5, 0.7))

@part("hair_cornrows_side", (-36, -90, 32, -34))
def _():
    o = f'<polygon points="{pts(SIDE_CAP)}" fill="#000" opacity="0.55" stroke="{INK}" stroke-width="4.5"/>'
    # braids run front to back along the skull, so in profile they are long arcs from hairline to nape
    for k, (y0, y1) in enumerate(((-80, -66), (-74, -58), (-67, -50), (-61, -44))):
        x0 = 16 - k * 5
        o += f'<path d="M{x0},{y0 + 2} Q-6,{y0 - 4} {-26 + k * 2},{y1 + 14}" fill="none" stroke="{INK}" stroke-width="8"/>'
        o += f'<path d="M{x0},{y0 + 2} Q-6,{y0 - 4} {-26 + k * 2},{y1 + 14}" fill="none" stroke="{WHITE}" stroke-width="4"/>'
    return o

@part("hair_cornrows_back", (-34, -90, 34, -14))
def _():
    o = f'<polygon points="{pts(BACK_CAP)}" fill="#000" opacity="0.55" stroke="{INK}" stroke-width="4.5"/>'
    for x in (-18, -9, 0, 9, 18):
        top, bot = x * 0.6, x * 0.9
        braid = [(top - 3, -80 + abs(x) * 0.3), (top + 3, -80 + abs(x) * 0.3), (bot + 3.6, -28), (bot - 3.6, -28)]
        o += P(braid, WHITE, 3)
        for k in range(6):
            yy = -72 + k * 8
            xx = top + (bot - top) * (k + 0.5) / 6
            o += line(f"M{xx - 3},{yy} L{xx + 3},{yy + 3}", 2, 0.85)
    return o

@part("hair_afro_side", (-36, -98, 34, -40))
def _():
    c = [(-28, -48), (-26, -76), (-8, -92), (12, -88), (26, -74), (28, -54), (20, -64), (4, -70), (-10, -62), (-16, -46)]
    return P(c, WHITE) + slab([(-28, -48), (-26, -76), (-14, -88), (-14, -60), (-16, -46)], 0.35) + line("M-6,-84 L-2,-76 M10,-82 L10,-74", 3, 0.7)

@part("hairback_afro_side", (-70, -120, 40, -4))
def _():
    b = bumpy(-14, -62, 50, 50)
    return P(b, WHITE) + slab([p for p in b if p[0] < -24] + [(-24, -112), (-24, -12)], 0.5)

@part("hair_afro_back", (-58, -120, 58, -4))
def _():
    b = bumpy(0, -62, 50, 50)
    return P(b, WHITE) + slab([p for p in b if p[0] > 6] + [(6, -10), (6, -114)], 0.45) + line("M-24,-80 L-18,-72 M-6,-96 L-2,-88 M-30,-50 L-24,-44 M-12,-34 L-8,-26", 3, 0.7)

@part("hair_receding_side", (-36, -86, 10, -34))
def _():
    c = [(-30, -42), (-27, -66), (-18, -76), (-6, -78), (-10, -70), (-14, -62), (-14, -50), (-16, -40)]
    return P(c, WHITE) + slab([(-30, -42), (-27, -66), (-20, -74), (-20, -56), (-16, -40)], 0.35, False) + line("M-24,-62 L-22,-50", 2.5, 0.7)

@part("hair_receding_back", (-36, -82, 36, -14))
def _():
    c = [(-29, -32), (-28, -60), (-18, -70), (0, -72), (18, -70), (28, -60), (29, -32), (16, -24), (0, -20), (-16, -24)]
    return (P(c, WHITE) + slab([(6, -72), (18, -70), (28, -60), (29, -32), (16, -24), (10, -24), (14, -56)], 0.35)
            + line("M-14,-64 L-12,-36 M0,-66 L0,-30 M14,-64 L12,-36", 2.5, 0.7))

# side-view facial hair (profile mouth ~(24,-20), chin ~(20,-6))
MUST_SIDE = [(15, -27), (28, -28), (29, -22), (17, -21)]

@part("facial_shaved_side", (-4, -4, 4, 4))
def _():
    return ""

@part("facial_stubble_side", (-14, -44, 32, 6))
def _():
    return stipple([(-8, -38), (-6, -20), (4, -4), (16, -3), (23, -12), (22, -17), (14, -22), (6, -30), (-2, -38)], 1.0)

@part("facial_shortbeard_side", (-14, -44, 34, 8))
def _():
    b = [(-8, -38), (-6, -18), (4, -2), (18, 1), (26, -10), (25, -17), (15, -16), (6, -26), (-2, -38)]
    return P(b, WHITE) + P(MUST_SIDE, WHITE, 4) + slab([(-8, -38), (-6, -18), (4, -2), (6, -26), (-2, -38)], 0.35, False) + line("M8,-12 L12,-4 M16,-12 L18,-4", 2.5, 0.7)

@part("facial_longbeard_side", (-14, -44, 34, 38))
def _():
    b = [(-8, -38), (-6, -14), (4, 14), (14, 32), (22, 10), (27, -10), (25, -17), (15, -16), (6, -26), (-2, -38)]
    return P(b, WHITE) + P(MUST_SIDE, WHITE, 4) + slab([(-8, -38), (-6, -14), (4, 14), (14, 32), (8, 0), (4, -24)], 0.35) + line("M8,-6 L12,18 M16,-8 L18,16", 2.5, 0.7)

@part("facial_goatee_side", (6, -34, 32, 10))
def _():
    return P([(14, -15), (26, -15), (26, -6), (19, 5), (13, -4)], WHITE) + P(MUST_SIDE, WHITE, 4)

@part("facial_mustache_side", (8, -34, 34, -14))
def _():
    return P(MUST_SIDE, WHITE, 4) + slab([(22, -28), (28, -28), (29, -22), (22, -21)], 0.3, False)

@part("facial_hungarian_side", (8, -34, 42, -12))
def _():
    m = [(14, -28), (29, -29), (37, -21), (33, -17), (27, -22), (16, -21)]
    return P(m, WHITE, 4.5) + line("M20,-26 L22,-22 M27,-26 L28,-22", 2.5, 0.7)

@part("facial_handlebar_side", (8, -42, 44, -14))
def _():
    return (P(MUST_SIDE, WHITE, 4)
            + f'<path d="M27,-23 Q37,-22 38,-31 Q37,-37 33,-35" fill="none" stroke="{INK}" stroke-width="7"/>'
            + f'<path d="M27,-23 Q37,-22 38,-31 Q37,-37 33,-35" fill="none" stroke="{WHITE}" stroke-width="3"/>')

@part("facial_english_side", (8, -32, 48, -16))
def _():
    return P([(15, -26), (28, -28), (42, -25), (28, -22), (16, -22)], WHITE, 4)

@part("facial_imperial_side", (8, -44, 40, 14))
def _():
    m = [(15, -27), (28, -28), (34, -36), (36, -34), (30, -22), (17, -21)]
    return P(m, WHITE, 4) + P([(19, -12), (25, -12), (24, 8), (21, 11), (18, 8)], WHITE, 4)

# ------------------------------------------------------------------ gear: weapons, armour overlays, items, cart
@part("weapon_boxcutter", (-10, -60, 12, 10))
def _():
    return P([(-5, 4), (5, 4), (5, -34), (-5, -34)], "#c8902a") + P([(-4, -34), (4, -34), (2, -54), (-4, -46)], "#9a9a96", 3.5) + slab([(1, 4), (5, 4), (5, -34), (1, -34)], 0.35, False)

@part("weapon_bat", (-12, -150, 12, 14))
def _():
    return P([(-4, 10), (4, 10), (9, -110), (9, -140), (0, -146), (-9, -140), (-9, -110)], "#7a5232") + slab([(1, 10), (4, 10), (9, -110), (9, -140), (2, -144)], 0.4) + P([(-5, 10), (5, 10), (5, -6), (-5, -6)], "#1a120c", 3.5)

@part("weapon_crowbar", (-26, -150, 12, 10))
def _():
    return (P([(-3.5, 6), (3.5, 6), (3.5, -130), (-3.5, -130)], "#2c2e34", 4.5) + P([(-3.5, -130), (3.5, -130), (-8, -146), (-20, -144), (-18, -138), (-8, -138)], "#2c2e34", 4.5)
            + line("M-1,0 L-1,-124", 2.5, 0.8, "#8a8e98") + P([(-4, 6), (4, 6), (4, -10), (-4, -10)], "#7a1a12", 3))

@part("weapon_fireaxe", (-14, -142, 46, 12))
def _():
    return (P([(-4, 8), (4, 8), (4, -126), (-4, -126)], "#4a2e1a") + P([(4, -136), (36, -142), (42, -110), (4, -112)], "#7a1a12")
            + P([(30, -141), (40, -142), (44, -108), (36, -110)], "#8a8680", 3.5) + P([(-4, -132), (-14, -126), (-12, -118), (-4, -118)], "#7a1a12", 4)
            + slab([(1, 8), (4, 8), (4, -126), (1, -126)], 0.35, False))

@part("armor_vest", (-50, -134, 50, 10))
def _():
    v = [(-34, -6), (34, -6), (36, -40), (42, -104), (30, -118), (14, -110), (12, -60), (-12, -60), (-14, -110), (-30, -118), (-42, -104), (-36, -40)]
    return (P(v, "#b8541c") + slab([(14, -110), (30, -118), (42, -104), (36, -40), (34, -6), (16, -6), (20, -50)], 0.4)
            + f'<rect x="-36" y="-44" width="72" height="9" fill="#c8c0a8" stroke="{INK}" stroke-width="2.5"/>'
            + f'<rect x="-36" y="-24" width="72" height="9" fill="#c8c0a8" stroke="{INK}" stroke-width="2.5"/>')

@part("armor_riot", (-52, -136, 52, 10))
def _():
    return (P([(-36, -4), (36, -4), (40, -60), (46, -110), (16, -124), (-16, -124), (-46, -110), (-40, -60)], "#3a3c42")
            + P([(-30, -110), (30, -110), (28, -64), (-28, -64)], "#4c4e56", 4) + P([(-28, -58), (28, -58), (26, -10), (-26, -10)], "#4c4e56", 4)
            + slab([(10, -122), (46, -110), (40, -60), (36, -4), (14, -4), (18, -60)], 0.45) + line("M-20,-96 L20,-96 M-18,-40 L18,-40", 3, 0.7, "#8a8e98"))

# Profile armor (Juice2 A7 / R5): drawn over torso_m_side (back 34, chest 38, facing +x) instead of the front sprite
# squashed to 0.74. CharacterLook.FitProfileArmor puts "<armor sprite>_side" on the Armor slot in the side views.
@part("armor_vest_side", (-44, -134, 50, 10))
def _():
    v = [(-36, -6), (40, -6), (42, -40), (44, -100), (34, -118), (20, -112), (14, -60), (-6, -60), (-14, -114), (-30, -118), (-40, -100), (-38, -40)]
    return (P(v, "#b8541c") + slab([(-36, -6), (-14, -6), (-18, -60), (-14, -114), (-30, -118), (-40, -100), (-38, -40)], 0.4)
            + f'<rect x="-38" y="-44" width="82" height="9" fill="#c8c0a8" stroke="{INK}" stroke-width="2.5"/>'
            + f'<rect x="-38" y="-24" width="80" height="9" fill="#c8c0a8" stroke="{INK}" stroke-width="2.5"/>')

@part("armor_riot_side", (-46, -136, 52, 10))
def _():
    return (P([(-38, -4), (42, -4), (44, -60), (46, -104), (30, -124), (-22, -124), (-40, -106), (-40, -60)], "#3a3c42")
            + P([(4, -110), (38, -110), (38, -64), (4, -64)], "#4c4e56", 4) + P([(4, -58), (38, -58), (36, -10), (4, -10)], "#4c4e56", 4)
            + slab([(-38, -4), (-10, -4), (-14, -60), (-12, -122), (-22, -124), (-40, -106), (-40, -60)], 0.45)
            + line("M8,-96 L34,-96 M8,-40 L32,-40", 3, 0.7, "#8a8e98"))

# Crew slot patch (Juice2 A45 / Q1, the user's pick 2026-12-06): a small patch on each shoulder in the player's HUD colour.
# Drawn in the sleeve's frame (shoulder joint at 0,0) so CrewSlotPatch can put it straight on the Sleeve part. Two sprites:
# the rim stays bone-on-ink whatever the slot, so P1's red still reads on the red shirt; the fill is white and is tinted
# with Art.SlotColors in Unity.
PATCH = [(-12, 1), (12, -1), (15, 25), (-11, 28)]
PATCH_IN = [(-7, 6), (7.5, 5), (9.5, 21), (-6.5, 23)]

@part("slot_patch_rim", (-18, -6, 20, 34))
def _():
    return P(PATCH, "#e8dcc0", 4)

@part("slot_patch", (-18, -6, 20, 34))
def _():
    return f'<polygon points="{pts(PATCH_IN)}" fill="{WHITE}"/>' + line("M-6,21 L9,19", 2.5, 0.35)

@part("item_energydrink", (-12, -24, 12, 24))
def _():
    return P([(-8, -18), (8, -18), (8, 18), (-8, 18)], "#24365a") + P([(-8, -6), (8, -10), (8, -2), (-8, 2)], "#c8a23c", 3) + f'<rect x="-6" y="-21" width="12" height="4" fill="#8a8e98" stroke="{INK}" stroke-width="2"/>'

@part("item_candybar", (-22, -10, 22, 10))
def _():
    return P([(-18, -6), (18, -6), (18, 6), (-18, 6)], "#7a1e16") + P([(-6, -6), (6, -6), (6, 6), (-6, 6)], TAG, 3)

@part("item_jerky", (-18, -16, 18, 18))
def _():
    return P([(-14, -12), (6, -14), (14, 0), (10, 14), (-10, 12), (-6, 0)], "#5e3a22") + line("M-6,-4 L6,6", 2.5, 0.7)

@part("cart", (-70, -120, 84, 6))
def _():
    o = P([(-60, -96), (54, -96), (44, -44), (-50, -44)], "none", 7)
    for i in range(1, 8):
        x = -60 + i * 14
        o += line(f"M{x},-96 L{x - i * 1.2 + 4},-44", 3, 0.9, "#6a6a6e")
    o += line("M-56,-70 L50,-70", 3, 0.9, "#6a6a6e") + P([(-60, -96), (54, -96), (44, -44), (-50, -44)], "none", 4.5, 'stroke="#6a6a6e"')
    o += P([(54, -96), (74, -114), (80, -110), (60, -92)], "#7a1a12", 4) + line("M-50,-44 L-44,-12 L40,-12 L44,-44", 5)
    o += f'<circle cx="-38" cy="-6" r="8" fill="{INK}"/><circle cx="32" cy="-6" r="8" fill="{INK}"/>'
    return o

@part("shadow", (-60, -18, 60, 18))
def _():
    return f'<polygon points="{pts([(-54, -4), (-30, -14), (28, -14), (56, -2), (32, 12), (-30, 12)])}" fill="#000" opacity="0.6"/>'

@part("eye_preview", (-60, -34, 60, 34))
def _():
    return (P([(-56, -10), (-30, -28), (12, -30), (54, -12), (56, 6), (30, 26), (-20, 28), (-52, 10)], "#c89a7a", 6)
            + P([(-40, -6), (-16, -18), (18, -18), (40, -4), (20, 12), (-18, 12)], "#e8e0d0", 5)
            + line("M-50,-20 L-20,-30 L20,-30 L52,-18", 6))

@part("iris_preview", (-20, -20, 20, 20))
def _():
    return (f'<circle cx="0" cy="0" r="15" fill="{WHITE}" stroke="{INK}" stroke-width="4"/><circle cx="0" cy="0" r="6.5" fill="{INK}"/>'
            f'<rect x="3" y="-9" width="5" height="5" fill="#fff"/>')

@part("ui_lock", (-20, -26, 20, 22))
def _():
    return P([(-15, -4), (15, -4), (15, 20), (-15, 20)], "#c9a45a", 4) + f'<path d="M-9,-4 L-9,-14 Q0,-26 9,-14 L9,-4" fill="none" stroke="{INK}" stroke-width="9"/><path d="M-9,-4 L-9,-14 Q0,-26 9,-14 L9,-4" fill="none" stroke="#c9a45a" stroke-width="4"/>'

# ------------------------------------------------------------------ render
# Filter regions (Juice2 D20). A percentage region is measured on the path geometry without its stroke, so +-10 % cut
# the SW/2 ink and the dilation off small parts (a 22-unit neck kept 2.2 units of the 8.5 it needs). DEFS keeps a wider
# +-25 % default for the map, VFX and item sheets that embed it; render() swaps in the part's whole viewBox.
JAG_REGION = OUTER_REGION = 'x="-25%" y="-25%" width="150%" height="150%"'
DEFS = f"""<defs>
<filter id="jag" {JAG_REGION} color-interpolation-filters="sRGB">
  <feTurbulence type="turbulence" baseFrequency="0.12" numOctaves="1" seed="2" result="n"/>
  <feDisplacementMap in="SourceGraphic" in2="n" scale="1.6" xChannelSelector="R" yChannelSelector="G"/></filter>
<pattern id="hatch" width="{HATCH}" height="{HATCH}" patternUnits="userSpaceOnUse" patternTransform="rotate(35)">
  <line x1="{HATCH / 2}" y1="0" x2="{HATCH / 2}" y2="{HATCH}" stroke="{INK}" stroke-width="{HATCH_W}" opacity="{HATCH_OP}"/></pattern>
<pattern id="stip" width="4" height="4" patternUnits="userSpaceOnUse" patternTransform="rotate(20)">
  <rect width="4" height="4" fill="{WHITE}" opacity="0.0"/><rect x="0.6" y="0.6" width="1.8" height="1.8" fill="{WHITE}" stroke="{INK}" stroke-width="0.6"/></pattern>
<filter id="outer" {OUTER_REGION} color-interpolation-filters="sRGB">
  <feComponentTransfer in="SourceAlpha" result="solid"><feFuncA type="discrete" tableValues="0 0 1 1"/></feComponentTransfer>
  <feMorphology in="solid" operator="dilate" radius="{OUTER_GROW}" result="grown"/>
  <feFlood flood-color="{INK}"/><feComposite in2="grown" operator="in" result="ink"/>
  <feMerge><feMergeNode in="ink"/><feMergeNode in="SourceGraphic"/></feMerge></filter>
</defs>"""

# Parts that keep only the SW line: the contact shadow, stipple / see-through hair whose gaps the dilation would fill
# with ink, the small interior face features (eyes, facial hair) and the flat UI / preview icons.
NO_OUTER = {"shadow", "iris", "eye_preview", "iris_preview", "ui_lock", "backlight",  # backlight: the enemy halo (A13, T4)
            "slot_patch", "slot_patch_rim"}   # R5 Q1: the small sleeve patch keeps its own thin ink, not a 12-unit blob

def outer_contour(name):
    """True when render() draws the A18 silhouette contour round this part (enemy/VFX generators may extend NO_OUTER)."""
    return not (name in NO_OUTER or name.startswith(("facial_", "hair_shaved", "hair_mohawk")))

def defs_for(minx, miny, w, h):
    """DEFS with the #jag and #outer filter regions set to the whole canvas in user space (D20): nothing inside the
    sprite is ever clipped by a filter, whatever the part's size."""
    region = f'filterUnits="userSpaceOnUse" x="{minx}" y="{miny}" width="{w}" height="{h}"'
    return DEFS.replace(JAG_REGION, region)

def render(name, body, bbox, outdir):
    minx, miny, maxx, maxy = bbox[0] - PAD, bbox[1] - PAD, bbox[2] + PAD, bbox[3] + PAD
    w, h = maxx - minx, maxy - miny
    pw, ph = int(round(w * SCALE)), int(round(h * SCALE))
    g = f'<g filter="url(#jag)">{body}</g>'
    if body and outer_contour(name):
        g = f'<g filter="url(#outer)">{g}</g>'
    svg = (f'<svg xmlns="http://www.w3.org/2000/svg" width="{pw}" height="{ph}" viewBox="{minx} {miny} {w} {h}">'
           f'{defs_for(minx, miny, w, h)}{g}</svg>')
    html = os.path.join(outdir, "_" + name + ".html")
    with open(html, "w", encoding="utf-8") as f:
        f.write('<!doctype html><html><head><meta charset="utf-8"><style>html,body{margin:0;background:transparent;overflow:hidden}svg{display:block}</style></head><body>' + svg + "</body></html>")
    png = os.path.join(outdir, name + ".png")
    if os.path.exists(png):
        os.remove(png)
    # Headless Edge can write the screenshot and then never exit: wait for the PNG to appear and settle, then kill
    # only this Edge process tree (never every msedge.exe: that would close the user's browser).
    proc = subprocess.Popen([EDGE, "--headless=new", "--disable-gpu", "--hide-scrollbars", "--default-background-color=00000000",
                             f"--user-data-dir={os.path.join(outdir, '_edge_' + name)}",
                             f"--window-size={pw},{ph}", f"--screenshot={png}", "file:///" + html.replace("\\", "/")],
                            stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    import time
    deadline, last = time.time() + 120, -1
    while time.time() < deadline and proc.poll() is None:
        size = os.path.getsize(png) if os.path.exists(png) else -1
        if size > 0 and size == last:
            break
        last = size
        time.sleep(0.5)
    if proc.poll() is None:
        subprocess.run(["taskkill", "/F", "/T", "/PID", str(proc.pid)], capture_output=True)
        proc.wait()
    os.remove(html)
    import shutil
    shutil.rmtree(os.path.join(outdir, "_edge_" + name), ignore_errors=True)
    if not os.path.exists(png):
        raise RuntimeError("render failed: " + name)
    return name, {"file": name + ".png", "width": pw, "height": ph,
                  "pivotX": round((0 - minx) / w, 5), "pivotY": round(1 - (0 - miny) / h, 5)}

def main():
    outdir = os.path.abspath(sys.argv[1])
    os.makedirs(outdir, exist_ok=True)
    sprites = {}
    with cf.ThreadPoolExecutor(max_workers=6) as ex:
        for name, meta in ex.map(lambda kv: render(kv[0], kv[1][0], kv[1][1], outdir), PARTS.items()):
            sprites[name] = meta
            print("rendered", name, meta["width"], "x", meta["height"])
    unit = 1.0 / (PPU / SCALE)   # art units -> world units (0.005); Unity y is up, SVG y is down
    def offsets(d):
        return [{"name": k, "x": round(v[0] * unit, 5), "y": round(-v[1] * unit, 5)} for k, v in d.items() if isinstance(v, tuple)]
    manifest = {"ppu": PPU, "scale": SCALE, "artUnit": unit,
                "sprites": [dict(name=k, **v) for k, v in sorted(sprites.items())],
                "bodies": [{"name": k, "limbScale": b["limbScale"], "torso": b["torso"], "bones": offsets(b)} for k, b in BONES.items()],
                "eyes": offsets(EYES)}
    with open(os.path.join(outdir, "parts.json"), "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=1, sort_keys=True)
    print("wrote", len(sprites), "sprites + parts.json")

if __name__ == "__main__":
    main()
