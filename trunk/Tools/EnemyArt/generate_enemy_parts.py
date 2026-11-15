"""Closing Crew - Enemy Generation Agent: enemy sprite part generator.

Draws every enemy-only body part in the Closing Crew art style (Darkest Dungeon direction: heavy jagged black ink,
flat colour blocks, angular hatched shadow slabs) and renders each part to its own transparent PNG through headless
Microsoft Edge. It reuses the Character Generator Pipeline's drawing helpers, ink weight, filters and renderer
(Tools/CharacterArt/generate_parts.py), so enemies and crew share one style.

Human and zombie enemies reuse the crew's heads, hair, facial hair and limbs (they are built "using the same
functionality and elements created by the character generator pipeline"). This script adds what crew members do not
have: NPC / raider / secret-agent clothing (clean and torn-and-bloody), the zombie's feral face, alien, demon and
tentacle-beast anatomy, horns, spikes, talons, teeth, extra eyes and mouths, head gear and enemy weapons.

Skin, eye and hair parts are drawn white/grey with black ink so Unity tints them (SpriteRenderer.color multiply).
Clothing, teeth, horns, spikes and gear are drawn in their fixed colours.

Every part is authored in its own frame with its joint/pivot at (0,0); SVG y points down. The manifest (parts.json)
records pixel size and normalised Unity pivot for each sprite, the enemy body layouts (alien, demon, tentacle beast),
eye positions per head, and the tentacle beast's eye and mouth sockets.

usage: python generate_enemy_parts.py <output dir> [part-name-prefix ...]   (needs Microsoft Edge)
"""
import json, math, os, sys, concurrent.futures as cf

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "CharacterArt"))
import generate_parts as gp  # noqa: E402  (shared style + renderer)

P, slab, line, stipple, pts = gp.P, gp.slab, gp.line, gp.stipple, gp.pts
INK, WHITE, SW = gp.INK, gp.WHITE, gp.SW

PARTS = {}  # name -> (svg body, bbox)


def part(name, bbox):
    def deco(fn):
        PARTS[name] = (fn(), bbox)
        return fn
    return deco


def add(name, bbox, body):
    PARTS[name] = (body, bbox)


# ------------------------------------------------------------------ palette (fixed colours)
BLOOD, BLOOD_D = "#6a0e0a", "#3e0806"
CORPSE = "#7c8676"          # skin seen through rips (zombie skin tint is close to this)
IVORY, IVORY_D = "#d8ccb0", "#8a7c62"
OBSIDIAN, OBSIDIAN_H = "#17141d", "#4a3a66"
CHAIN = "#6a6a72"

# garment -> (main, dark)
GARMENT = {
    "tshirt": ("#2c3c5c", "#1c2840"),       # navy tee
    "longsleeve": ("#4a5a2c", "#323e1c"),   # olive long-sleeved shirt
    "hoodie": ("#5a5e68", "#3c4048"),       # heather-grey hoodie
    "raider": ("#5a3a22", "#3a2414"),       # patchwork leather
    "suit": ("#141419", "#08080c"),         # black business suit
}
PANTS = {
    "khakis": ("#9c8a5e", "#6e5e3c"),       # NPC cargo khakis (warmer/greener than the crew's #a89068)
    "jeans": ("#2e4a72", "#1c3050"),
    "raider": ("#4e4232", "#342a1e"),
    "suit": ("#16161b", "#0a0a0e"),
}

# ------------------------------------------------------------------ generic helpers


def tapered(center, w0, w1):
    """Polygon around a centre polyline whose width tapers from w0 to w1 (a horn, spike or tentacle)."""
    n = len(center)
    left, right = [], []
    for i, (x, y) in enumerate(center):
        a = center[max(i - 1, 0)]
        b = center[min(i + 1, n - 1)]
        dx, dy = b[0] - a[0], b[1] - a[1]
        d = math.hypot(dx, dy) or 1.0
        nx, ny = -dy / d, dx / d
        w = (w0 + (w1 - w0) * i / (n - 1)) / 2.0
        left.append((x + nx * w, y + ny * w))
        right.append((x - nx * w, y - ny * w))
    return left + right[::-1]


def quad(p0, p1, p2, n=10):
    out = []
    for i in range(n + 1):
        t = i / n
        out.append(((1 - t) ** 2 * p0[0] + 2 * (1 - t) * t * p1[0] + t * t * p2[0],
                    (1 - t) ** 2 * p0[1] + 2 * (1 - t) * t * p1[1] + t * t * p2[1]))
    return out


def mirror(poly):
    return [(-x, y) for x, y in poly]


def rip(cx, cy, r, seed):
    """A jagged rip in cloth, showing corpse skin underneath."""
    k = 7
    pts_ = []
    for i in range(k):
        a = i / k * 2 * math.pi + seed
        rr = r * (1.0 if i % 2 == 0 else 0.45 + 0.2 * ((seed * 7 + i) % 3) / 2)
        pts_.append((cx + rr * math.cos(a) * 1.25, cy + rr * math.sin(a)))
    return P(pts_, CORPSE, 3) + f'<polygon points="{pts([(cx - r * 0.5, cy - r * 0.2), (cx + r * 0.6, cy - r * 0.4), (cx + r * 0.2, cy + r * 0.4)])}" fill="#000" opacity="0.35"/>'


def blood(cx, cy, r, seed):
    """An irregular dried-blood splat with a couple of drips."""
    k = 9
    pts_ = []
    for i in range(k):
        a = i / k * 2 * math.pi + seed
        rr = r * (1.0 if (i + int(seed * 3)) % 3 else 0.55)
        pts_.append((cx + rr * math.cos(a), cy + rr * math.sin(a)))
    o = f'<polygon points="{pts(pts_)}" fill="{BLOOD}" opacity="0.88"/>'
    o += f'<polygon points="{pts([(cx - 1.5, cy + r * 0.6), (cx + 1.5, cy + r * 0.6), (cx + 1, cy + r * 1.9), (cx - 1, cy + r * 1.9)])}" fill="{BLOOD_D}" opacity="0.9"/>'
    o += f'<circle cx="{cx + r * 1.3:.1f}" cy="{cy - r * 0.5:.1f}" r="{max(1.2, r * 0.22):.1f}" fill="{BLOOD}" opacity="0.85"/>'
    return o


def tatter(x0, x1, y, depth=8, step=7):
    """Ragged torn hem along y from x0 to x1 (drawn as ink zig-zag over a shadow)."""
    d = f"M{x0},{y}"
    x, up = x0, True
    while x < x1:
        x = min(x + step, x1)
        d += f" L{x},{y + (depth if up else 0)}"
        up = not up
    return line(d, 3.5, 0.95)


def grime(poly, op=0.35):
    return f'<polygon points="{pts(poly)}" fill="#2a1e10" opacity="{op}"/>'


# ------------------------------------------------------------------ shirts / jackets (torso)
TORSO = {"m": (46, 34), "f": (40, 28)}


def body_poly(shw, wst):
    return [(-wst, 4), (wst, 4), (wst + 2, -40), (shw - 4, -104), (shw, -114), (16, -124), (0, -116), (-16, -124),
            (-shw, -114), (-shw + 4, -104), (-wst - 2, -40)]


def light_slab(shw, wst, op=0.45):
    return slab([(8, -120), (shw, -114), (shw - 4, -104), (wst + 2, -40), (wst, 4), (12, 4), (18, -50), (10, -90)], op)


def shirt_torso(kind, g, back=False, torn=False):
    shw, wst = TORSO[g]
    col, dark = GARMENT[kind]
    o = P(body_poly(shw, wst), col)
    o += light_slab(shw, wst)
    if kind == "tshirt":
        if back:
            o += P([(-16, -124), (16, -124), (14, -117), (-14, -117)], dark, 3.5)
        else:
            o += P([(-16, -124), (0, -114), (16, -124), (12, -128), (0, -120), (-12, -128)], dark, 3.5)
            o += line("M-20,-92 L-6,-96 L-4,-82 L-18,-80 Z", 2.5, 0.6)  # faded print
    elif kind == "longsleeve":
        if back:
            o += P([(-16, -124), (16, -124), (14, -117), (-14, -117)], dark, 3.5)
        else:
            o += P([(-16, -124), (0, -114), (16, -124), (12, -128), (0, -120), (-12, -128)], dark, 3.5)
            o += line("M0,-114 L0,-92", 3.5)
            o += "".join(f'<circle cx="1.5" cy="{y}" r="2.2" fill="#c8c0a8" stroke="{INK}" stroke-width="1.2"/>' for y in (-108, -100))
    elif kind == "hoodie":
        if back:
            hood = [(-30, -124), (30, -124), (26, -98), (12, -84), (-12, -84), (-26, -98)]
            o += P(hood, col, 5) + slab([(4, -124), (30, -124), (26, -98), (12, -84), (6, -86)], 0.4) + line("M0,-122 L0,-88", 3, 0.6)
        else:
            o += P([(-28, -126), (-16, -112), (0, -106), (16, -112), (28, -126), (18, -132), (0, -120), (-18, -132)], dark, 4.5)  # hood bunched at the neck
            o += line("M-8,-108 L-10,-84 M8,-108 L10,-84", 2.5, 0.9, "#d8d4cc")                                               # drawstrings
            o += P([(-wst + 8, -46), (wst - 8, -46), (wst - 2, -10), (-wst + 2, -10)], col, 3.5) + line(f"M{-wst + 8},-44 L{-wst + 4},-12 M{wst - 8},-44 L{wst - 4},-12", 2.5, 0.6)
        o += P([(-wst - 2, -6), (wst + 2, -6), (wst, 4), (-wst, 4)], dark, 3.5)  # ribbed waistband
    elif kind == "raider":
        o += grime([(-shw + 6, -100), (-10, -112), (-4, -60), (-wst, -20)], 0.3)
        if back:
            o += P([(6, -118), (shw - 6, -110), (shw - 10, -78), (10, -74)], "#6a6e74", 4)  # metal plate on one shoulder blade
            o += "".join(f'<circle cx="{x}" cy="{y}" r="2.2" fill="#9a9ea4" stroke="{INK}" stroke-width="1.2"/>' for x, y in ((12, -112), (shw - 12, -106), (14, -80)))
            o += line(f"M{-shw + 6},-108 L{wst - 2},-10", 7, 1.0, "#2a1a0e") + line(f"M{-shw + 6},-108 L{wst - 2},-10", 3, 0.6, "#7a5232")
        else:
            o += P([(-28, -110), (6, -116), (10, -66), (-24, -60)], "#6a6e74", 4)  # dented chest plate
            o += slab([(0, -116), (6, -116), (10, -66), (2, -64)], 0.35, False)
            o += "".join(f'<circle cx="{x}" cy="{y}" r="2.2" fill="#9a9ea4" stroke="{INK}" stroke-width="1.2"/>' for x, y in ((-24, -106), (2, -110), (-20, -64), (6, -70)))
            o += P([(12, -56), (wst - 2, -58), (wst - 4, -30), (14, -28)], "#7a5232", 3)  # patch
            o += line(f"M14,-52 L{wst - 6},-52 M14,-34 L{wst - 6},-34", 2, 0.8, "#c8b890")   # stitches
            o += line(f"M{shw - 6},-108 L{-wst + 2},-10", 7, 1.0, "#2a1a0e") + line(f"M{shw - 6},-108 L{-wst + 2},-10", 3, 0.6, "#7a5232")  # strap
            o += P([(-wst - 2, -8), (-wst + 10, -8), (-wst + 10, 4), (-wst - 2, 4)], "#2a1a0e", 3)
        o += f'<polygon points="{pts(body_poly(shw, wst))}" fill="url(#stip)" opacity="0.25"/>'
    elif kind == "suit":
        if back:
            o += line("M0,-118 L0,-20 M0,-20 L0,2", 3, 0.6) + P([(-16, -124), (16, -124), (14, -116), (-14, -116)], "#e8e6e0", 3)
        else:
            vee = [(-14, -124), (14, -124), (4, -62), (-4, -62)]
            o += P(vee, "#e8e6e0", 3.5)                                                       # white shirt
            o += P([(-3, -120), (3, -120), (5, -76), (0, -66), (-5, -76)], "#0a0a0c", 2.5)  # black tie
            o += P([(-16, -124), (-4, -62), (-18, -80), (-26, -112)], col, 4) + P([(16, -124), (4, -62), (18, -80), (26, -112)], col, 4)  # lapels
            o += line("M-18,-80 L-4,-62 M18,-80 L4,-62", 2.5, 0.7, "#3a3a44")
            o += "".join(f'<circle cx="2" cy="{y}" r="2.4" fill="#2a2a30" stroke="{INK}" stroke-width="1.2"/>' for y in (-46, -28))
            o += line(f"M{-wst + 4},-40 L{-wst + 18},-40", 3, 0.8)  # pocket welt
    if kind != "raider":
        o += line(f"M{-shw + 2},-112 L{-wst - 1},-44 L{-wst + 1},0", 4, 0.6, "#e07a4a")  # warm DD rim light
    o += line("M-12,-60 L-6,-20 M14,-80 L20,-40", 3, 0.5)
    if g == "f" and not back and kind not in ("raider",):
        o += line(f"M{-wst + 4},-78 Q-8,-66 0,-74 Q8,-66 {wst - 4},-78", 3, 0.6)
    if torn:
        o += rip(-14, -72, 9, 0.3) + rip(18, -30, 7, 1.1) + rip(-26, -18, 5, 2.0)
        o += blood(10, -96, 8, 0.5) + blood(-20, -44, 6, 1.7) + blood(24, -60, 4, 2.6)
        o += tatter(-wst - 2, wst + 2, -2)
    return o


# ------------------------------------------------------------------ sleeves / forearms
def short_sleeve(kind, torn=False):
    col, dark = GARMENT[kind]
    o = P([(-17, -9), (15, -11), (20, 33), (-16, 37)], col) + slab([(2, -10), (15, -11), (20, 33), (6, 35)], 0.45)
    o += line("M-15,31 L19,27", 4) + line("M-15,-4 L-14,30", 3.5, 0.6, "#e07a4a")
    if torn:
        o += rip(0, 14, 6, 0.8) + blood(-6, 26, 4, 1.4) + tatter(-16, 20, 30, 7, 6)
    return o


def long_sleeve_upper(kind, torn=False):
    col, dark = GARMENT[kind]
    o = P([(-15, -10), (14, -12), (13, 67), (-12, 67)], col) + slab([(2, -11), (14, -12), (13, 67), (4, 67)], 0.45)
    o += line("M-13,-4 L-11,60", 3.5, 0.6, "#e07a4a") + line("M-4,20 L-2,50", 2.5, 0.5)
    if kind == "suit":
        o += line("M-12,64 L13,64", 3, 0.7, "#3a3a44")
    if torn:
        o += rip(1, 30, 6, 2.2) + blood(4, 50, 4, 0.9)
    return o


def long_sleeve_forearm(kind, torn=False):
    col, dark = GARMENT[kind]
    o = P([(-12, -4), (11, -4), (10, 54), (-10, 54)], col) + slab([(2, -4), (11, -4), (10, 54), (3, 54)], 0.45)
    cuff = "#e8e6e0" if kind == "suit" else dark
    o += P([(-11, 46), (10, 46), (10, 58), (-10, 58)], cuff, 3.5)
    o += line("M-4,10 L-2,36", 2.5, 0.5)
    if torn:
        o += rip(-1, 22, 5, 1.6) + blood(3, 40, 5, 0.2) + tatter(-10, 10, 50, 6, 5)
    return o


@part("sleeve_raider", (-26, -24, 28, 30))
def _():
    # Spiked metal pauldron strapped over a bare shoulder.
    o = P([(-20, -12), (-6, -20), (12, -20), (22, -8), (20, 18), (-18, 20)], "#6a6e74")
    o += slab([(6, -20), (12, -20), (22, -8), (20, 18), (8, 18)], 0.4, False)
    o += P([(-4, -18), (0, -30), (4, -18)], "#8a8e96", 3) + P([(10, -16), (16, -26), (16, -12)], "#8a8e96", 3)
    o += line("M-18,8 L20,6", 3, 0.8) + "".join(f'<circle cx="{x}" cy="12" r="2" fill="#9a9ea4" stroke="{INK}" stroke-width="1.2"/>' for x in (-12, 0, 12))
    return o


@part("bracer_raider", (-14, -2, 14, 52))
def _():
    o = P([(-11, 8), (10, 6), (9, 46), (-9, 46)], "#5a3a22", 4) + slab([(2, 7), (10, 6), (9, 46), (3, 46)], 0.4, False)
    return o + line("M-10,18 L9,15 M-10,28 L9,25 M-9,38 L9,35", 2.5, 0.8, "#2a1a0e")


# ------------------------------------------------------------------ pants: hips, thigh, shin
def hips(kind, torn=False):
    col, dark = PANTS[kind]
    o = P([(-33, -8), (33, -8), (36, 20), (-36, 20)], col) + slab([(8, -8), (33, -8), (36, 20), (12, 20)], 0.4)
    belt = "#1a120c" if kind != "raider" else "#3a2414"
    o += P([(-34, -18), (34, -18), (34, -6), (-34, -6)], belt, 4)
    if kind == "jeans":
        o += f'<rect x="-6" y="-17" width="12" height="10" fill="#9a9ea4" stroke="{INK}" stroke-width="2.5"/>' + line("M-28,-4 L-14,10 M28,-4 L14,10", 2, 0.8, "#c8822a")
    elif kind == "raider":
        o += "".join(f'<rect x="{x}" y="-18" width="7" height="12" fill="#6a6e74" stroke="{INK}" stroke-width="2"/>' for x in (-26, -10, 8)) + grime([(-30, -4), (-6, -6), (-10, 18), (-34, 18)])
    elif kind == "suit":
        o += f'<rect x="-6" y="-16" width="12" height="8" fill="#5a5a62" stroke="{INK}" stroke-width="2"/>'
    else:
        o += f'<rect x="-6" y="-17" width="12" height="10" fill="#6a6450" stroke="{INK}" stroke-width="2.5"/>'
    o += line("M2,-6 L4,18", 3)
    if torn:
        o += blood(-18, 6, 6, 0.4) + rip(20, 8, 5, 1.2)
    return o


def thigh(kind, torn=False):
    col, dark = PANTS[kind]
    o = P([(-18, -5), (18, -5), (14, 93), (-13, 93)], col) + slab([(4, -5), (18, -5), (14, 93), (6, 93)], 0.4)
    if kind == "jeans":
        o += line("M-14,0 L-10,90", 2, 0.8, "#c8822a") + line("M-6,10 L-3,60", 3, 0.5)
    elif kind == "khakis":
        o += P([(-17, 34), (-2, 33), (-2, 60), (-16, 61)], dark, 3) + line("M-6,10 L-3,30", 3, 0.6)  # cargo pocket
    elif kind == "raider":
        o += P([(-10, 20), (6, 18), (8, 40), (-8, 42)], "#7a5232", 3) + grime([(-14, 50), (10, 48), (12, 90), (-12, 90)], 0.3)
    elif kind == "suit":
        o += line("M-2,0 L0,92", 2, 0.7, "#3a3a44")
    if torn:
        o += rip(-4, 50, 7, 0.6) + blood(6, 74, 5, 2.1)
    return o


def shin(kind, torn=False):
    col, dark = PANTS[kind]
    o = P([(-14, -3), (14, -3), (11, 91), (-10, 91)], col) + slab([(3, -3), (14, -3), (11, 91), (4, 91)], 0.42)
    if kind == "raider":
        o += P([(-13, -6), (13, -8), (12, 26), (-12, 28)], "#6a6e74", 4) + line("M-10,8 L10,6", 2.5, 0.7)  # metal knee pad
    elif kind == "jeans":
        o += line("M-10,4 L-7,88", 2, 0.8, "#c8822a") + P([(-12, 76), (11, 76), (11, 91), (-10, 91)], dark, 3.5)
    elif kind == "suit":
        o += line("M-1,0 L0,90", 2, 0.7, "#3a3a44")
    else:
        o += line("M-4,20 L-2,70", 3, 0.6) + P([(-12, 74), (11, 74), (11, 91), (-10, 91)], dark, 4)
    if torn:
        o += rip(2, 40, 6, 1.9) + blood(-4, 64, 4, 0.7) + tatter(-10, 11, 84, 8, 5)
    return o


for _k in ("khakis", "jeans", "raider", "suit"):
    add(f"hips_{_k}", (-40, -24, 40, 26), hips(_k))
    add(f"thigh_{_k}", (-24, -10, 24, 100), thigh(_k))
    add(f"shin_{_k}", (-18, -10, 18, 96), shin(_k))
for _k in ("khakis", "jeans"):
    add(f"hips_{_k}_torn", (-40, -24, 40, 30), hips(_k, True))
    add(f"thigh_{_k}_torn", (-24, -10, 24, 100), thigh(_k, True))
    add(f"shin_{_k}_torn", (-18, -10, 18, 104), shin(_k, True))

for _k in ("tshirt", "longsleeve", "hoodie", "raider", "suit"):
    for _g in ("m", "f"):
        add(f"torso_{_k}_{_g}", (-54, -136, 54, 10), shirt_torso(_k, _g))
        add(f"torso_{_k}_{_g}_back", (-54, -136, 54, 10), shirt_torso(_k, _g, back=True))
        if _k in ("tshirt", "longsleeve", "hoodie"):
            add(f"torso_{_k}_{_g}_torn", (-54, -136, 54, 16), shirt_torso(_k, _g, torn=True))
            add(f"torso_{_k}_{_g}_torn_back", (-54, -136, 54, 16), shirt_torso(_k, _g, back=True, torn=True))
add("sleeve_tshirt", (-24, -16, 26, 44), short_sleeve("tshirt"))
add("sleeve_tshirt_torn", (-24, -16, 26, 44), short_sleeve("tshirt", True))
for _k in ("longsleeve", "hoodie", "suit"):
    add(f"sleeve_{_k}", (-20, -16, 20, 72), long_sleeve_upper(_k))
    add(f"forearmsleeve_{_k}", (-16, -8, 16, 62), long_sleeve_forearm(_k))
    if _k != "suit":
        add(f"sleeve_{_k}_torn", (-20, -16, 20, 72), long_sleeve_upper(_k, True))
        add(f"forearmsleeve_{_k}_torn", (-16, -8, 16, 64), long_sleeve_forearm(_k, True))

# ------------------------------------------------------------------ shoes (toe points +x like the crew shoe)


@part("shoe_sneakers", (-22, -12, 40, 24))
def _():
    return (P([(-13, -8), (11, -8), (17, 4), (34, 8), (35, 18), (-16, 18), (-16, 6)], "#d8d4c8")
            + P([(-16, 12), (35, 12), (35, 18), (-16, 18)], "#3a3a3e", 3) + line("M2,-4 L10,4 M6,-6 L14,2", 2.5, 0.9)
            + slab([(10, -8), (17, 4), (34, 8), (35, 12), (12, 12)], 0.3, False))


@part("shoe_boots", (-22, -34, 40, 24))
def _():
    return (P([(-14, -30), (12, -30), (14, 2), (34, 8), (35, 18), (-16, 18), (-16, 0)], "#5a3a20")
            + line("M-15,14 L34,14", 3, 0.9, "#2a1a0e") + line("M-2,-26 L8,-22 M-2,-18 L8,-14 M-2,-10 L8,-6", 2.5, 0.85, "#c8b890")
            + slab([(6, -30), (12, -30), (14, 2), (34, 8), (35, 18), (10, 18)], 0.35, False))


@part("shoe_loafers", (-22, -10, 40, 24))
def _():
    return (P([(-13, -4), (13, -6), (20, 6), (34, 9), (35, 18), (-16, 18), (-16, 6)], "#4a1a14")
            + line("M4,0 L16,4", 3, 0.9, "#c8a23c") + line("M-15,15 L34,15", 3, 0.9, "#1a0a08")
            + slab([(12, -6), (20, 6), (34, 9), (35, 18), (14, 18)], 0.35, False))


@part("shoe_raiderboots", (-24, -36, 42, 26))
def _():
    return (P([(-16, -32), (13, -32), (15, 0), (36, 6), (37, 20), (-18, 20), (-18, 0)], "#1e1a18")
            + P([(22, 4), (37, 8), (37, 20), (22, 20)], "#6a6e74", 3)
            + line("M-17,-22 L14,-24 M-17,-10 L14,-12", 4, 1.0, "#5a3a22") + line("M-17,16 L36,16", 3, 0.9, "#4a4440")
            + slab([(6, -32), (13, -32), (15, 0), (22, 4), (22, 20), (8, 20)], 0.35, False))


@part("shoe_dress", (-22, -10, 40, 24))
def _():
    return (P([(-13, -5), (12, -6), (19, 5), (34, 9), (35, 18), (-16, 18), (-16, 6)], "#0e0e12")
            + line("M16,6 L30,9", 3, 0.9, "#8a8a98") + line("M-15,15 L34,15", 3, 0.9, "#2a2a30"))


# ------------------------------------------------------------------ bare skin parts (white base, tinted in Unity)
def bare_torso(shw, wst, h=124, back=False, ribs=False, muscle=False):
    top = -h
    body = [(-wst, 4), (wst, 4), (wst + 3, -40), (shw - 4, top + 20), (shw, top + 10), (14, top), (0, top + 6), (-14, top),
            (-shw, top + 10), (-shw + 4, top + 20), (-wst - 3, -40)]
    o = P(body, WHITE)
    o += slab([(8, top + 4), (shw, top + 10), (shw - 4, top + 20), (wst + 3, -40), (wst, 4), (12, 4), (18, -50), (10, top + 34)], 0.4)
    if back:
        o += line(f"M0,{top + 10} L0,-6", 3, 0.6)
        o += line(f"M{-shw + 10},{top + 22} L{-wst + 6},{top + 60} M{shw - 10},{top + 22} L{wst - 6},{top + 60}", 3, 0.6)
    else:
        if muscle:
            o += line(f"M{-shw + 8},{top + 30} Q-14,{top + 52} -2,{top + 40} M{shw - 8},{top + 30} Q14,{top + 52} 2,{top + 40}", 3.5, 0.85)
            o += line("M-12,-56 L12,-56 M-11,-36 L11,-36 M-10,-18 L10,-18 M0,-66 L0,-8", 3, 0.75)
        if ribs:
            for k in range(4):
                y = top + 34 + k * 12
                o += line(f"M{-wst + 2},{y} Q-8,{y + 6} -3,{y + 2} M{wst - 2},{y} Q8,{y + 6} 3,{y + 2}", 2.5, 0.7)
            o += line("M0,-30 L0,-14", 2.5, 0.6)
    return o


add("torso_demon", (-70, -146, 70, 10), bare_torso(60, 40, 132, muscle=True))
add("torso_demon_back", (-70, -146, 70, 10), bare_torso(60, 40, 132, back=True))
add("torso_alien", (-40, -140, 40, 10), bare_torso(30, 18, 128, ribs=True))
add("torso_alien_back", (-40, -140, 40, 10), bare_torso(30, 18, 128, back=True))


@part("hips_bare", (-44, -14, 44, 26))
def _():
    return P([(-34, -8), (34, -8), (38, 18), (14, 22), (0, 16), (-14, 22), (-38, 18)], WHITE) + slab([(8, -8), (34, -8), (38, 18), (14, 22)], 0.4)


@part("hips_alien", (-30, -14, 30, 24))
def _():
    return P([(-22, -8), (22, -8), (25, 14), (0, 20), (-25, 14)], WHITE) + slab([(6, -8), (22, -8), (25, 14), (8, 18)], 0.4)


@part("thigh_bare", (-22, -10, 22, 100))
def _():
    return P([(-16, -5), (16, -5), (12, 93), (-11, 93)], WHITE) + slab([(3, -5), (16, -5), (12, 93), (5, 93)], 0.4) + line("M-6,14 Q-10,40 -4,64", 2.5, 0.6)


@part("shin_bare", (-18, -8, 18, 96))
def _():
    return P([(-12, -3), (12, -3), (9, 91), (-8, 91)], WHITE) + slab([(2, -3), (12, -3), (9, 91), (3, 91)], 0.42) + line("M-5,6 Q-9,24 -4,40", 2.5, 0.6)


@part("neck_alien", (-12, -36, 12, 10))
def _():
    return P([(-8, 6), (8, 6), (6, -32), (-6, -32)], WHITE) + slab([(1, 6), (8, 6), (6, -32), (2, -32)], 0.45, False)


@part("neck_demon", (-24, -22, 24, 10))
def _():
    return P([(-18, 5), (18, 5), (14, -18), (-14, -18)], WHITE) + slab([(2, 5), (18, 5), (14, -18), (4, -18)], 0.45, False) + line("M-10,2 L-6,-14 M10,2 L6,-14", 2.5, 0.6)


@part("hand_talon", (-20, -10, 24, 46))
def _():
    o = P([(-12, -3), (9, -5), (14, 9), (10, 23), (-7, 23), (-13, 12)], WHITE) + slab([(3, -4), (9, -5), (14, 9), (10, 23), (2, 23)], 0.4, False)
    for x0, x1 in ((-8, -12), (-2, -4), (4, 4), (9, 14)):     # long dark talons at the finger tips
        o += P([(x0 - 3, 20), (x0 + 3, 20), (x1 + 1, 42), (x1 - 1, 40)], "#1a1418", 2.5)
    return o + line("M-8,10 L8,8", 2.5, 0.8)


@part("foot_talon", (-26, -12, 50, 26))
def _():
    o = P([(-14, -8), (10, -8), (16, 4), (30, 8), (31, 16), (-16, 16), (-16, 6)], WHITE) + slab([(8, -8), (16, 4), (30, 8), (31, 16), (10, 16)], 0.35, False)
    for y in (6, 11, 15):
        o += P([(28, y - 3), (30, y + 1), (46, y + 3), (44, y - 1)], "#1a1418", 2.5)   # toe talons
    return o + P([(-16, 2), (-16, 10), (-24, 12)], "#1a1418", 2.5)                    # heel spur


@part("hand_alien", (-16, -8, 16, 50))
def _():
    o = P([(-8, -3), (8, -3), (10, 12), (-10, 12)], WHITE)
    for x0, x1 in ((-7, -11), (0, 0), (7, 11)):       # three long fingers
        o += P([(x0 - 2.5, 10), (x0 + 2.5, 10), (x1 + 2, 44), (x1 - 2, 44)], WHITE, 3.5)
    return o


@part("foot_alien", (-18, -10, 44, 22))
def _():
    o = P([(-10, -6), (8, -6), (14, 6), (22, 10), (22, 16), (-12, 16)], WHITE)
    for y in (8, 12, 16):
        o += P([(20, y - 2.5), (20, y + 1.5), (38, y + 1), (38, y - 2)], WHITE, 3)
    return o


# ------------------------------------------------------------------ heads (pivot = head joint, like the crew head)
HEAD = gp.HEAD
HEAD_SIDE = gp.HEAD_SIDE
HEAD_BACK = gp.HEAD_BACK


@part("head_zombie", (-34, -88, 34, 6))
def _():
    # Feral corpse face: heavy V brows, sunken cheeks and sockets, a gash, a slack jaw. The open mouth is the Face part.
    jaw = [(-24, -60), (-20, -74), (0, -79), (19, -74), (25, -60), (25, -40), (22, -18), (13, -2), (0, 3), (-14, -2), (-22, -18), (-25, -40)]
    o = P([(-25, -46), (-31, -44), (-30, -30), (-24, -28)], WHITE, 4) + P([(25, -46), (31, -40), (29, -30), (24, -28)], WHITE, 4)
    o += P(jaw, WHITE, 5.5)
    o += slab([(5, -79), (19, -74), (25, -60), (25, -40), (22, -18), (13, -2), (0, 3), (8, -20), (6, -40), (9, -60)], 0.38)
    o += f'<polygon points="{pts([(-23, -52), (23, -52), (22, -35), (6, -38), (0, -33), (-6, -38), (-22, -35)])}" fill="#000" opacity="0.55"/>'  # deep sockets
    o += f'<polygon points="{pts([(-15, -47), (-5, -47), (-4, -40), (-15, -40)])}" fill="#d8d0a0"/>'                                         # jaundiced whites
    o += f'<polygon points="{pts([(5, -47), (15, -47), (15, -40), (4, -40)])}" fill="#d0c898"/>'
    o += line("M-23,-60 L-4,-48 M23,-60 L4,-48", 6.5)                                  # furious V brow
    o += line("M-3,-49 L0,-56 L3,-49", 3, 0.9)                                         # brow crease
    o += line("M0,-36 L4,-26 L-1,-24", 3.5)
    o += f'<polygon points="{pts([(-22, -34), (-10, -26), (-14, -12), (-22, -18)])}" fill="#000" opacity="0.4"/>'   # sunken cheeks
    o += f'<polygon points="{pts([(22, -34), (10, -26), (14, -12), (22, -18)])}" fill="#000" opacity="0.4"/>'
    o += line("M-16,-70 L-6,-62 M-14,-64 L-12,-70 M-10,-66 L-8,-72", 2.5, 0.9, BLOOD)  # stitched gash
    o += line("M-17,-70 L-5,-61", 3, 0.9)
    return o


@part("head_zombie_side", (-36, -88, 40, 10))
def _():
    side = [(-22, -72), (-6, -80), (12, -77), (21, -67), (23, -52), (25, -46), (32, -33), (31, -29), (25, -28), (27, -18),
            (24, -6), (17, 4), (5, 4), (-6, -6), (-14, -15), (-24, -30), (-27, -50)]
    o = P(side, WHITE, 5.5)
    o += slab([(-22, -72), (-6, -80), (-8, -60), (-12, -36), (-10, -16), (-14, -15), (-24, -30), (-27, -50)], 0.38)
    o += f'<polygon points="{pts([(8, -52), (24, -50), (25, -37), (12, -36), (6, -42)])}" fill="#000" opacity="0.55"/>'
    o += f'<polygon points="{pts([(13, -47), (21, -47), (22, -41), (14, -41)])}" fill="#d8d0a0"/>'
    o += line("M6,-58 L25,-48", 6.5) + line("M25,-46 L32,-33 L25,-29", 3.5)
    o += f'<polygon points="{pts([(4, -30), (16, -26), (12, -12), (2, -16)])}" fill="#000" opacity="0.4"/>'
    o += P([(-10, -47), (-1, -49), (2, -42), (-2, -34), (-9, -30)], WHITE, 4)   # chewed ear
    o += line("M8,-70 L16,-62 M10,-64 L14,-70", 2.5, 0.9, BLOOD)
    return o


@part("teeth_zombie", (-16, -24, 16, 2))
def _():
    o = P([(-11, -16), (11, -15), (9, -4), (0, -1), (-9, -5)], "#2a0806", 3.5)   # gaping maw
    for x, h in ((-7, 6), (-3, 4), (1, 7), (5, 5)):
        o += P([(x - 1.8, -16), (x + 1.8, -16), (x + 0.6, -16 + h), (x - 0.4, -16 + h)], "#c8b880", 1.5)
    for x, h in ((-5, 4), (2, 5), (6, 3)):
        o += P([(x - 1.6, -2), (x + 1.6, -2), (x + 0.4, -2 - h), (x - 0.4, -2 - h)], "#b8a870", 1.5)
    return o + f'<polygon points="{pts([(4, -4), (7, -4), (6, 2), (5, 2)])}" fill="{BLOOD}"/>'


@part("teeth_zombie_side", (10, -28, 32, 0))
def _():
    o = P([(16, -21), (28, -22), (28, -8), (18, -6)], "#2a0806", 3)
    for x in (19, 23, 26):
        o += P([(x - 1.5, -21), (x + 1.5, -21), (x, -15)], "#c8b880", 1.2) + P([(x - 1.5, -7), (x + 1.5, -7), (x, -12)], "#b8a870", 1.2)
    return o


@part("eye_zombie", (-7, -7, 7, 7))
def _():
    return (f'<circle cx="0" cy="0" r="4.2" fill="{WHITE}" stroke="{INK}" stroke-width="1.4"/>'
            f'<circle cx="0" cy="0" r="0.9" fill="{INK}"/>'
            f'<path d="M-4,-1 L-2,0 M3.5,1.5 L2,0.5" stroke="#5a0a08" stroke-width="0.8"/>')


DEMON_HEAD = [(-23, -60), (-19, -74), (0, -80), (18, -74), (24, -60), (25, -42), (22, -24), (14, -6), (0, 2), (-14, -6), (-22, -24), (-25, -42)]


@part("head_demon", (-46, -90, 46, 8))
def _():
    o = P([(-24, -50), (-42, -66), (-30, -34), (-24, -30)], WHITE, 4) + P([(24, -50), (42, -66), (30, -34), (24, -30)], WHITE, 4)  # pointed ears
    o += P(DEMON_HEAD, WHITE, 5.5)
    o += slab([(5, -80), (18, -74), (24, -60), (25, -42), (22, -24), (14, -6), (0, 2), (8, -22), (6, -42), (9, -62)], 0.38)
    o += f'<polygon points="{pts([(-22, -52), (22, -52), (21, -37), (6, -40), (0, -36), (-6, -40), (-21, -37)])}" fill="#000" opacity="0.5"/>'
    o += line("M-24,-58 L-3,-48 M24,-58 L3,-48", 6.5)                      # heavy angular brow ridge
    o += line("M-18,-30 L-12,-20 M18,-30 L12,-20", 3, 0.8)                 # cheekbones
    o += line("M0,-38 L5,-26 L-2,-24", 3.5)
    o += line("M-14,-70 L-6,-62 M14,-70 L6,-62", 2.5, 0.7)
    return o


@part("head_demon_side", (-40, -90, 42, 10))
def _():
    side = [(-22, -72), (-6, -81), (12, -78), (22, -66), (24, -52), (26, -46), (33, -33), (31, -29), (26, -28), (27, -20),
            (25, -10), (18, -1), (5, 2), (-6, -6), (-14, -15), (-24, -30), (-27, -50)]
    o = P(side, WHITE, 5.5)
    o += slab([(-22, -72), (-6, -81), (-8, -60), (-12, -36), (-10, -16), (-14, -15), (-24, -30), (-27, -50)], 0.38)
    o += f'<polygon points="{pts([(8, -52), (24, -50), (25, -37), (12, -37), (6, -42)])}" fill="#000" opacity="0.5"/>'
    o += line("M6,-58 L27,-50", 6.5) + line("M26,-46 L33,-33 L26,-29", 3.5)
    o += P([(-8, -46), (-30, -66), (-6, -32)], WHITE, 4)   # swept-back pointed ear
    return o


@part("head_demon_back", (-46, -90, 46, 8))
def _():
    o = P([(-24, -50), (-42, -66), (-30, -34), (-24, -30)], WHITE, 4) + P([(24, -50), (42, -66), (30, -34), (24, -30)], WHITE, 4)
    o += P(HEAD_BACK, WHITE, 5.5)
    o += slab([(5, -79), (19, -74), (25, -60), (25, -40), (22, -22), (12, -10), (0, -6), (8, -24), (6, -44), (9, -62)], 0.38)
    return o + line("M-12,-14 L-4,-10 L4,-10 L12,-14", 3, 0.7)


@part("teeth_demon", (-20, -26, 20, 4))
def _():
    o = P([(-15, -17), (15, -17), (12, -7), (0, -3), (-12, -7)], "#2a0806", 3.5)  # wide grin
    for i, x in enumerate((-12, -8, -4, 0, 4, 8, 12)):
        h = 11 if i in (1, 5) else 6                                             # long sharp fangs
        o += P([(x - 1.8, -17), (x + 1.8, -17), (x, -17 + h)], IVORY, 1.4)
    for x in (-9, -3, 3, 9):
        o += P([(x - 1.8, -5), (x + 1.8, -5), (x, -11 if abs(x) > 5 else -9)], IVORY, 1.4)
    return o


@part("teeth_demon_side", (10, -30, 34, 2))
def _():
    o = P([(15, -23), (30, -23), (28, -11), (17, -8)], "#2a0806", 3)
    for x, h in ((18, 7), (22, 10), (26, 6)):
        o += P([(x - 1.6, -23), (x + 1.6, -23), (x, -23 + h)], IVORY, 1.2)
    return o + P([(20, -9), (23, -9), (21.5, -16)], IVORY, 1.2)


@part("eye_demon", (-7, -6, 7, 6))
def _():
    return (f'<polygon points="{pts([(-5.5, 0), (-2, -3.6), (3, -3.6), (5.5, 0), (2, 3.2), (-3, 3.2)])}" fill="{WHITE}" stroke="{INK}" stroke-width="1.4"/>'
            f'<polygon points="{pts([(-0.8, -3.2), (0.8, -3.2), (0.6, 3), (-0.6, 3)])}" fill="{INK}"/>')


def alien_head(kind, view):
    """Huge inverted-teardrop cranium, narrow chin, no ears or nose bridge."""
    top = {"dome": -112, "elongated": -138, "ridged": -116}[kind]
    w = {"dome": 38, "elongated": 32, "ridged": 38}[kind]
    if view == "side":
        shape = [(-30, top + 26), (-12, top + 2), (10, top + 6), (22, -66), (24, -48), (22, -30), (14, -12), (6, -2), (-2, -4), (-10, -14), (-26, -40),
                 (-42, top + 52 if kind != "elongated" else -96), (-40, top + 36)]
        o = P(shape, WHITE, 5.5)
        o += slab([(-30, top + 26), (-12, top + 2), (-14, -60), (-10, -14), (-26, -40), (-42, top + 52 if kind != "elongated" else -96)], 0.32)
        o += line("M20,-26 L16,-24", 3, 0.9) + line("M23,-38 L24,-34", 2.5, 0.8)
    else:
        shape = [(-w + 6, top + 22), (-w + 18, top + 4), (0, top), (w - 18, top + 4), (w - 6, top + 22), (w, -66), (w - 6, -44), (16, -20), (6, -4),
                 (0, 0), (-6, -4), (-16, -20), (-w + 6, -44), (-w, -66)]
        o = P(shape, WHITE, 5.5)
        o += slab([(6, top), (w - 18, top + 4), (w - 6, top + 22), (w, -66), (w - 6, -44), (16, -20), (6, -4), (10, -40), (12, -80)], 0.32)
        if view == "front":
            o += line("M-3,-28 L-2,-26 M3,-28 L2,-26", 2.5, 0.9) + line("M-5,-14 L5,-14", 3, 0.9)  # nostril slits, lipless mouth
            o += f'<polygon points="{pts([(-w + 6, -54), (-12, -36), (-14, -26), (-w + 12, -40)])}" fill="#000" opacity="0.22"/>'
    if kind == "ridged":
        if view == "side":
            o += line(f"M-28,{top + 30} Q-14,{top - 4} 8,{top + 8} M-34,{top + 44} Q-20,{top + 12} 0,{top + 20}", 3.5, 0.85)
        else:
            o += line(f"M0,{top + 2} L0,-82 M-14,{top + 8} Q-20,{top + 30} -22,-80 M14,{top + 8} Q20,{top + 30} 22,-80", 3.5, 0.85)
    if kind == "elongated" and view != "back":
        o += line(f"M-8,{top + 18} L-4,{top + 40} M6,{top + 16} L4,{top + 40}", 2.5, 0.6)
    if view == "back":
        o += line("M-10,-12 L0,-6 L10,-12", 3, 0.6)
    return o


for _k in ("dome", "elongated", "ridged"):
    _top = {"dome": -112, "elongated": -138, "ridged": -116}[_k]
    add(f"head_alien_{_k}", (-46, _top - 10, 46, 8), alien_head(_k, "front"))
    add(f"head_alien_{_k}_side", (-50, _top - 10, 30, 8), alien_head(_k, "side"))
    add(f"head_alien_{_k}_back", (-46, _top - 10, 46, 8), alien_head(_k, "back"))


@part("eye_alien", (-16, -10, 16, 10))
def _():
    # Big tilted almond (left eye; the right eye is mirrored in Unity). Tinted black.
    return f'<polygon points="{pts([(-13, -5), (-4, -8), (8, -6), (14, 1), (6, 6), (-6, 4)])}" fill="{WHITE}" stroke="{INK}" stroke-width="2.5"/>'


@part("eye_alien_side", (-8, -10, 10, 10))
def _():
    return f'<polygon points="{pts([(-6, -6), (4, -7), (8, 0), (2, 6), (-5, 3)])}" fill="{WHITE}" stroke="{INK}" stroke-width="2.5"/>'


# ------------------------------------------------------------------ hair (enemy-only styles; white base, tinted)
@part("hair_baldingspiky", (-44, -96, 44, -30))
def _():
    o = ""
    for sx in (-1, 1):   # wild spiky tufts on the sides of the head, bare crown
        tuft = [(sx * 22, -36), (sx * 27, -46), (sx * 40, -50), (sx * 30, -56), (sx * 42, -66), (sx * 28, -66), (sx * 34, -82), (sx * 20, -72), (sx * 18, -62), (sx * 20, -44)]
        o += P(tuft, WHITE, 4.5)
    o += slab([(22, -36), (27, -46), (40, -50), (30, -56), (42, -66), (28, -66), (34, -82), (20, -72)], 0.35, False)
    return o + line("M-8,-80 L-4,-76 M6,-80 L4,-76", 2.5, 0.6)


@part("hair_baldingspiky_side", (-48, -96, 10, -28))
def _():
    tuft = [(-10, -34), (-20, -42), (-36, -40), (-28, -52), (-44, -60), (-28, -64), (-38, -82), (-20, -72), (-14, -60), (-8, -46)]
    return P(tuft, WHITE, 4.5) + slab([(-20, -42), (-36, -40), (-28, -52), (-44, -60), (-28, -64)], 0.35, False)


@part("hair_baldingspiky_back", (-44, -96, 44, -20))
def _():
    o = P([(-27, -30), (-27, -50), (-20, -60), (20, -60), (27, -50), (27, -30), (14, -22), (-14, -22)], WHITE, 4.5)
    for sx in (-1, 1):
        o += P([(sx * 24, -44), (sx * 40, -50), (sx * 30, -58), (sx * 42, -68), (sx * 28, -66), (sx * 32, -82), (sx * 18, -64)], WHITE, 4.5)
    return o + slab([(4, -60), (20, -60), (27, -50), (27, -30), (14, -22)], 0.35, False)


@part("hair_caterpillar", (-50, -40, 50, 24))
def _():
    # A fuzzy, segmented caterpillar ridge running over the beast's crown (pivot = the crown).
    o = ""
    for i in range(7):
        x = -36 + i * 12
        y = -6 - 10 * math.sin(i / 6 * math.pi)
        o += P(gp.bumpy(x, y, 10, 11, 12, 3), WHITE, 4)
    o += slab([(10, -18), (46, -6), (40, 6), (10, -4)], 0.3, False)
    return o + "".join(line(f"M{-36 + i * 12},{-14 - 10 * math.sin(i / 6 * math.pi):.1f} L{-34 + i * 12},{-24 - 10 * math.sin(i / 6 * math.pi):.1f}", 2.5, 0.8) for i in range(7))


@part("hair_caterpillar_side", (-50, -40, 30, 24))
def _():
    o = ""
    for i in range(5):
        x = -34 + i * 12
        y = -4 - 8 * math.sin(i / 4 * math.pi)
        o += P(gp.bumpy(x, y, 9, 10, 12, 3), WHITE, 4)
    return o


@part("hair_caterpillar_back", (-50, -40, 50, 24))
def _():
    return PARTS["hair_caterpillar"][0]


# ------------------------------------------------------------------ horns (fixed ivory, pivot = head joint)
def horn(center, w0, w1, ridges=4):
    poly = tapered(center, w0, w1)
    o = P(poly, IVORY, 4.5)
    n = len(center)
    o += f'<polygon points="{pts(tapered(center[n // 2:], w0 * 0.5, w1))}" fill="{IVORY_D}" opacity="0.8"/>'  # darker tips
    for k in range(1, ridges + 1):
        i = int(k * (n - 2) / (ridges + 1))
        a, b = center[i], center[i + 1]
        dx, dy = b[0] - a[0], b[1] - a[1]
        d = math.hypot(dx, dy) or 1
        w = (w0 + (w1 - w0) * i / (n - 1)) / 2
        nx, ny = -dy / d * w, dx / d * w
        o += line(f"M{a[0] + nx:.1f},{a[1] + ny:.1f} L{a[0] - nx:.1f},{a[1] - ny:.1f}", 2.5, 0.8)
    return o


def ram(sx):
    c = quad((sx * 18, -74), (sx * 46, -96), (sx * 50, -60), 8) + quad((sx * 50, -60), (sx * 52, -30), (sx * 32, -38), 6)[1:]
    return horn(c, 18, 7, 6)


def bull(sx):
    return horn(quad((sx * 20, -70), (sx * 58, -74), (sx * 62, -112), 12), 16, 3, 4)


def gazelle(sx):
    return horn(quad((sx * 10, -78), (sx * 14, -128), (sx * 30, -160), 12), 9, 2, 7)


add("horns_ram", (-62, -104, 62, -24), ram(-1) + ram(1))
add("horns_ram_back", (-62, -104, 62, -24), ram(-1) + ram(1))
add("horns_ram_side", (-30, -104, 34, -24), horn(quad((-4, -76), (24, -98), (26, -60), 8) + quad((26, -60), (26, -30), (8, -40), 6)[1:], 18, 7, 6))
add("horns_bull", (-74, -122, 74, -56), bull(-1) + bull(1))
add("horns_bull_back", (-74, -122, 74, -56), bull(-1) + bull(1))
add("horns_bull_side", (-30, -122, 30, -56), horn(quad((-2, -72), (16, -76), (14, -116), 12), 16, 3, 4))
add("horns_gazelle", (-40, -168, 40, -70), gazelle(-1) + gazelle(1))
add("horns_gazelle_back", (-40, -168, 40, -70), gazelle(-1) + gazelle(1))
add("horns_gazelle_side", (-50, -168, 20, -70), horn(quad((0, -78), (-6, -130), (-36, -160), 12), 9, 2, 7))


# ------------------------------------------------------------------ demon spikes (bone jutting out of flesh)
def spike(base, tip, w):
    return horn([base, ((base[0] * 2 + tip[0]) / 3, (base[1] * 2 + tip[1]) / 3), ((base[0] + tip[0] * 2) / 3, (base[1] + tip[1] * 2) / 3), tip], w, 1.5, 1)


@part("spikes_torso", (-80, -170, 90, 10))
def _():
    # Asymmetric: a crown of spikes from the right shoulder, one off the left ribs, one low on the right flank.
    o = spike((40, -112), (62, -162), 13) + spike((50, -104), (86, -128), 11) + spike((30, -118), (34, -164), 9)
    o += spike((-34, -66), (-74, -82), 10) + spike((32, -30), (60, -22), 8)
    o += f'<circle cx="40" cy="-112" r="7" fill="{BLOOD}" opacity="0.7"/><circle cx="-34" cy="-66" r="5" fill="{BLOOD}" opacity="0.7"/>'  # split flesh
    return o


@part("spikes_torso_back", (-80, -170, 90, 10))
def _():
    o = spike((-40, -112), (-62, -162), 13) + spike((-50, -104), (-86, -128), 11) + spike((-6, -100), (-10, -140), 8) + spike((2, -70), (4, -104), 7)
    return o + spike((34, -66), (74, -82), 10)


@part("spikes_arm", (-40, -4, 10, 60))
def _():
    return spike((-8, 14), (-34, 2), 9) + spike((-8, 32), (-30, 26), 7) + spike((-7, 46), (-22, 50), 5)


# ------------------------------------------------------------------ demon uniforms: obsidian armor, spiked chain bandolier
def obsidian_plate(poly):
    return P(poly, OBSIDIAN, 5) + f'<polygon points="{pts(poly[:3] + [poly[0]])}" fill="{OBSIDIAN_H}" opacity="0.45"/>'


@part("armor_obsidian", (-72, -150, 72, 12))
def _():
    o = obsidian_plate([(-46, -4), (46, -4), (52, -60), (62, -126), (30, -140), (-30, -140), (-62, -126), (-52, -60)])
    o += obsidian_plate([(-34, -126), (0, -110), (34, -126), (30, -76), (0, -64), (-30, -76)])
    o += line("M-40,-40 L40,-40 M-38,-22 L38,-22", 3.5, 0.9, OBSIDIAN_H)
    o += P([(-8, -64), (8, -64), (0, -48)], "#7a1a12", 3)                          # ember sigil
    o += P([(-62, -126), (-72, -150), (-48, -134)], OBSIDIAN, 4) + P([(62, -126), (70, -146), (48, -134)], OBSIDIAN, 4)
    return o + slab([(10, -140), (62, -126), (52, -60), (46, -4), (16, -4), (22, -60)], 0.4)


@part("armor_obsidian_back", (-72, -150, 72, 12))
def _():
    o = obsidian_plate([(-46, -4), (46, -4), (52, -60), (62, -126), (30, -140), (-30, -140), (-62, -126), (-52, -60)])
    o += line("M0,-136 L0,-8 M-40,-100 L40,-100 M-40,-50 L40,-50", 3.5, 0.9, OBSIDIAN_H)
    return o + slab([(10, -140), (62, -126), (52, -60), (46, -4), (16, -4), (22, -60)], 0.4)


@part("sleeve_obsidian", (-30, -30, 30, 30))
def _():
    return (obsidian_plate([(-22, -12), (-8, -22), (14, -22), (24, -8), (20, 22), (-20, 22)])
            + P([(-4, -20), (2, -30), (8, -20)], OBSIDIAN, 3.5) + P([(12, -18), (22, -28), (20, -12)], OBSIDIAN, 3.5)
            + line("M-18,10 L20,8", 3, 0.9, OBSIDIAN_H))


@part("hips_obsidian", (-46, -22, 46, 46))
def _():
    o = P([(-36, -16), (36, -16), (36, -4), (-36, -4)], OBSIDIAN, 4)
    for x in (-30, -10, 10):
        o += obsidian_plate([(x - 2, -6), (x + 22, -6), (x + 20, 38), (x + 10, 44), (x, 38)])  # tassets
    return o


def chain(p0, p1, n):
    o = ""
    for i in range(n + 1):
        t = i / n
        x, y = p0[0] + (p1[0] - p0[0]) * t, p0[1] + (p1[1] - p0[1]) * t
        o += f'<ellipse cx="{x:.1f}" cy="{y:.1f}" rx="5.5" ry="4" fill="none" stroke="{INK}" stroke-width="5"/>'
        o += f'<ellipse cx="{x:.1f}" cy="{y:.1f}" rx="5.5" ry="4" fill="none" stroke="{CHAIN}" stroke-width="2.4"/>'
        if i % 2 == 0:
            o += P([(x - 3, y - 2), (x + 3, y - 2), (x + 1, y - 13)], "#9a9aa2", 2)
    return o


@part("armor_bandolier", (-64, -150, 64, 12))
def _():
    return chain((-44, -120), (36, -4), 13) + chain((-40, -6), (40, -6), 9)


@part("armor_bandolier_back", (-64, -150, 64, 12))
def _():
    return chain((44, -120), (-36, -4), 13) + chain((-40, -6), (40, -6), 9)


# ------------------------------------------------------------------ head gear (fixed colours)
@part("glasses_agent", (-30, -54, 30, -32))
def _():
    o = P([(-24, -48), (-3, -48), (-5, -37), (-21, -37)], "#08080c", 3) + P([(3, -48), (24, -48), (21, -37), (5, -37)], "#08080c", 3)
    o += line("M-3,-46 L3,-46", 3) + line("M-24,-47 L-30,-45 M24,-47 L30,-45", 3)
    return o + line("M-20,-46 L-14,-40 M8,-46 L14,-40", 2, 0.7, "#8a9ab0")  # glint


@part("glasses_agent_side", (-12, -54, 30, -32))
def _():
    return P([(10, -48), (25, -48), (24, -38), (12, -37)], "#08080c", 3) + line("M10,-46 L-10,-44", 3.5) + line("M14,-46 L19,-40", 2, 0.7, "#8a9ab0")


@part("goggles_raider", (-34, -80, 34, -56))
def _():
    o = line("M-30,-66 L30,-66", 7, 1.0, "#2a1a0e")
    for sx in (-1, 1):
        o += f'<circle cx="{sx * 12}" cy="-68" r="9" fill="#4a6a5a" stroke="{INK}" stroke-width="4"/>'
        o += f'<circle cx="{sx * 12}" cy="-68" r="9" fill="none" stroke="#8a8e96" stroke-width="2"/>'
        o += line(f"M{sx * 12 - 4},-72 L{sx * 12 + 1},-66", 2, 0.8, "#c8e0d0")
    return o


@part("goggles_raider_side", (-30, -80, 30, -56))
def _():
    return line("M-28,-64 L18,-68", 7, 1.0, "#2a1a0e") + f'<circle cx="18" cy="-68" r="8" fill="#4a6a5a" stroke="{INK}" stroke-width="4"/>'


@part("goggles_raider_back", (-34, -80, 34, -56))
def _():
    return line("M-30,-64 L30,-64", 7, 1.0, "#2a1a0e") + f'<rect x="-6" y="-69" width="12" height="9" fill="#8a8e96" stroke="{INK}" stroke-width="2.5"/>'


# ------------------------------------------------------------------ enemy weapons (pivot = grip, like crew weapons)
@part("weapon_spikedpipe", (-18, -150, 18, 12))
def _():
    o = P([(-5, 8), (5, 8), (6, -134), (-6, -134)], "#5a5a62") + slab([(1, 8), (5, 8), (6, -134), (2, -134)], 0.35, False)
    o += P([(-6, 8), (6, 8), (6, -12), (-6, -12)], "#3a2414", 3)                       # tape grip
    for y, sx in ((-120, -1), (-104, 1), (-92, -1), (-76, 1), (-128, 1)):               # nails
        o += line(f"M0,{y} L{sx * 16},{y - 4}", 3.5, 1.0, "#9a9ea4")
    return o + P([(-8, -134), (8, -134), (8, -144), (-8, -144)], "#6a4a2a", 3) + blood(2, -110, 4, 1.0)


@part("weapon_baton", (-8, -96, 8, 10))
def _():
    return (P([(-4, 6), (4, 6), (4, -20), (-4, -20)], "#1a1a1e") + P([(-3, -20), (3, -20), (2.5, -86), (-2.5, -86)], "#2a2a30", 3.5)
            + f'<circle cx="0" cy="-88" r="4" fill="#3a3a42" stroke="{INK}" stroke-width="2.5"/>' + line("M-1,-24 L-1,-80", 1.5, 0.7, "#8a8a98"))


# ------------------------------------------------------------------ tentacle beast
BEAST_BODY = [(-80, -18), (-88, -64), (-78, -110), (-58, -150), (-30, -182), (0, -192), (30, -182), (58, -150), (78, -110), (88, -64), (80, -18), (46, 6), (0, 10), (-46, 6)]


@part("beast_body", (-96, -202, 96, 18))
def _():
    o = P(BEAST_BODY, WHITE, 6.5)
    o += slab([(20, -188), (58, -150), (78, -110), (88, -64), (80, -18), (46, 6), (30, 6), (52, -60), (44, -130)], 0.38)
    o += line("M-60,-40 Q-30,-24 -6,-36 M10,-30 Q40,-16 64,-34 M-70,-90 Q-56,-70 -40,-84 M40,-96 Q56,-76 72,-92", 3, 0.6)  # flesh folds
    o += f'<polygon points="{pts(BEAST_BODY)}" fill="url(#stip)" opacity="0.2"/>'
    return o


@part("beast_body_side", (-96, -202, 96, 18))
def _():
    side = [(-70, -18), (-84, -64), (-80, -112), (-60, -152), (-28, -184), (6, -190), (36, -176), (62, -140), (74, -96), (76, -52), (64, -14), (30, 8), (-30, 8)]
    o = P(side, WHITE, 6.5)
    o += slab([(-60, -152), (-28, -184), (-30, -120), (-50, -40), (-70, -18), (-84, -64), (-80, -112)], 0.38)
    return o + line("M-40,-60 Q-10,-46 20,-58 M-50,-110 Q-30,-96 -10,-112", 3, 0.6)


@part("beast_body_back", (-96, -202, 96, 18))
def _():
    o = P(BEAST_BODY, WHITE, 6.5)
    o += slab([(20, -188), (58, -150), (78, -110), (88, -64), (80, -18), (46, 6), (30, 6), (52, -60), (44, -130)], 0.38)
    for k in range(5):  # a ridge of knobbly vertebrae down the back
        o += P(gp.bumpy(0, -170 + k * 32, 9, 9, 10, 2), WHITE, 3.5)
    return o + line("M-60,-60 Q-40,-40 -20,-60 M20,-60 Q40,-40 60,-60", 3, 0.6)


@part("beast_eye", (-14, -14, 14, 14))
def _():
    return (f'<circle cx="0" cy="0" r="10" fill="{WHITE}" stroke="{INK}" stroke-width="3.5"/>'
            f'<polygon points="{pts([(-1.4, -8), (1.4, -8), (1.6, 8), (-1.6, 8)])}" fill="{INK}"/>'
            f'<path d="M-11,-6 Q0,-14 11,-6" fill="none" stroke="{INK}" stroke-width="3"/>')


@part("beast_mouth", (-28, -18, 28, 18))
def _():
    o = P([(-24, 0), (-14, -10), (0, -12), (14, -10), (24, 0), (14, 10), (0, 12), (-14, 10)], "#3a0a10", 4)
    for i in range(7):
        x = -18 + i * 6
        o += P([(x - 2.4, -9), (x + 2.4, -9), (x, -1)], IVORY, 1.5)
        o += P([(x - 2.4 + 3, 9), (x + 2.4 + 3, 9), (x + 3, 2)], IVORY, 1.5)
    return o + f'<polygon points="{pts([(-10, 2), (10, 2), (6, 8), (-6, 8)])}" fill="#7a1a2a" opacity="0.8"/>'


def tentacle_seg(length, w0, w1, tip=False):
    c = [(0, 0), (1.5, length * 0.33), (-1.5, length * 0.66), (0, length + (6 if tip else 0))]
    o = P(tapered(c, w0, w1 if not tip else 1.5), WHITE, 4.5)
    o += f'<polygon points="{pts([(w0 * 0.15, 0), (w0 * 0.5, 0), (w1 * 0.5, length), (w1 * 0.1, length)])}" fill="#000" opacity="0.35"/>'
    n = int(length / 13)
    for k in range(n):  # suckers on the inner edge
        y = 8 + k * (length - 12) / max(n, 1)
        w = (w0 + (w1 - w0) * y / length) / 2
        o += f'<circle cx="{-w * 0.45:.1f}" cy="{y:.1f}" r="{max(2.0, w * 0.32):.1f}" fill="#000" opacity="0.4" stroke="{INK}" stroke-width="1.4"/>'
    return o


add("tentacle_a", (-20, -6, 20, 66), tentacle_seg(58, 28, 20))
add("tentacle_b", (-16, -6, 16, 60), tentacle_seg(52, 20, 13))
add("tentacle_c", (-12, -6, 12, 62), tentacle_seg(46, 13, 3, tip=True))


@part("enemy_shadow", (-110, -24, 110, 24))
def _():
    return f'<polygon points="{pts([(-100, -6), (-56, -20), (52, -20), (104, -4), (58, 18), (-56, 18)])}" fill="#000" opacity="0.6"/>'


@part("backlight", (-110, -250, 110, 12))
def _():
    # Soft white aura behind the whole enemy (tinted per type in Unity): separates dark silhouettes from the dark
    # ground at gameplay zoom (eval D1). Pivot = feet.
    return ('<defs><radialGradient id="bl" cx="50%" cy="55%" r="50%"><stop offset="0" stop-color="#fff" stop-opacity="0.9"/>'
            '<stop offset="0.55" stop-color="#fff" stop-opacity="0.45"/><stop offset="1" stop-color="#fff" stop-opacity="0"/></radialGradient></defs>'
            '<ellipse cx="0" cy="-118" rx="108" ry="128" fill="url(#bl)"/>')


# ------------------------------------------------------------------ body layouts (art units, y down; child joint relative to parent)
LAYOUTS = {
    "alien": {"Hips": (0, -238), "Torso": (0, 0), "Neck": (0, -126), "Head": (0, -28),
              "UpperArm_R": (26, -112), "Forearm_R": (0, 84), "Hand_R": (0, 76),
              "UpperArm_L": (-26, -112), "Forearm_L": (0, 84), "Hand_L": (0, 76),
              "Thigh_R": (10, 2), "Shin_R": (0, 116), "Foot_R": (0, 114),
              "Thigh_L": (-10, 2), "Shin_L": (0, 116), "Foot_L": (0, 114),
              "limbScale": 1.27, "limbWidth": 0.62, "headScale": 1.0, "torso": "torso_alien"},
    "demon": {"Hips": (0, -204), "Torso": (0, 0), "Neck": (0, -132), "Head": (0, -10),
              "UpperArm_R": (54, -112), "Forearm_R": (0, 68), "Hand_R": (0, 62),
              "UpperArm_L": (-54, -112), "Forearm_L": (0, 68), "Hand_L": (0, 62),
              "Thigh_R": (17, 2), "Shin_R": (0, 92), "Foot_R": (0, 92),
              "Thigh_L": (-17, 2), "Shin_L": (0, 92), "Foot_L": (0, 92),
              "limbScale": 1.04, "limbWidth": 1.35, "headScale": 1.12, "torso": "torso_demon"},
    # Tentacle beast: Hips = base of the body mass, Torso = the mass, Head = its crown (caterpillar hair).
    # TLeg* hang from the base and carry it; TArm* grow out of its flanks. Each tentacle is 3 chained segments.
    "beast": {"Hips": (0, -150), "Torso": (0, 0), "Neck": (0, -150), "Head": (0, -40),
              "TLegA_L": (-54, -6), "TLegB_L": (-20, 2), "TLegB_R": (20, 2), "TLegA_R": (54, -6),
              "TArmA_L": (-62, -118), "TArmB_L": (-74, -70), "TArmB_R": (74, -70), "TArmA_R": (62, -118),
              "limbScale": 1.0, "limbWidth": 1.0, "headScale": 1.0, "torso": "beast_body"},
}
TENTACLE_SEGS = {"1": (0, 0), "2": (0, 58), "3": (0, 52)}   # segment joint offsets (root, mid, tip)

# Eye positions relative to the Head joint, per head art (L, R, side profile).
EYES = {
    "human": {"L": (-10, -43.5), "R": (10, -43.5), "Side": (16.5, -43.5)},
    "demon": {"L": (-10, -44), "R": (10, -44), "Side": (16.5, -44)},
    "alien": {"L": (-15, -50), "R": (15, -50), "Side": (14, -50)},
}

# Tentacle beast sockets on the body (relative to the Torso joint). The first N are used for N eyes / mouths.
BEAST_EYES = [(-22, -148), (24, -150), (-54, -118), (52, -120), (0, -176), (-32, -172), (32, -170), (-2, -120)]
BEAST_MOUTHS = [(0, -76), (-46, -46), (46, -48), (2, -30)]


def main():
    outdir = os.path.abspath(sys.argv[1])
    only = sys.argv[2:]
    os.makedirs(outdir, exist_ok=True)
    todo = {k: v for k, v in PARTS.items() if not only or any(k.startswith(o) for o in only)}
    manifest_path = os.path.join(outdir, "parts.json")
    sprites = {}
    if only and os.path.exists(manifest_path):
        with open(manifest_path, encoding="utf-8") as f:
            sprites = {s["name"]: {k: v for k, v in s.items() if k != "name"} for s in json.load(f)["sprites"]}
    with cf.ThreadPoolExecutor(max_workers=8) as ex:
        for name, meta in ex.map(lambda kv: gp.render(kv[0], kv[1][0], kv[1][1], outdir), todo.items()):
            sprites[name] = meta
            print("rendered", name, meta["width"], "x", meta["height"])
    unit = 1.0 / (gp.PPU / gp.SCALE)

    def off(v):
        return {"x": round(v[0] * unit, 5), "y": round(-v[1] * unit, 5)}

    bodies = []
    for k, b in LAYOUTS.items():
        bones = [dict(name=n, **off(v)) for n, v in b.items() if isinstance(v, tuple)]
        if k == "beast":
            for t in ("TLegA_L", "TLegB_L", "TLegB_R", "TLegA_R", "TArmA_L", "TArmB_L", "TArmB_R", "TArmA_R"):
                for s, v in TENTACLE_SEGS.items():
                    if s != "1":
                        bones.append(dict(name=f"{t}_{s}", **off(v)))
        bodies.append({"name": k, "limbScale": b["limbScale"], "limbWidth": b["limbWidth"], "headScale": b["headScale"], "torso": b["torso"], "bones": bones})
    eyes = [dict(name=f"{h}.{s}", **off(v)) for h, d in EYES.items() for s, v in d.items()]
    manifest = {"ppu": gp.PPU, "scale": gp.SCALE, "artUnit": unit,
                "sprites": [dict(name=k, **v) for k, v in sorted(sprites.items())],
                "bodies": bodies, "eyes": eyes,
                "beastEyes": [dict(name=f"eye{i + 1}", **off(v)) for i, v in enumerate(BEAST_EYES)],
                "beastMouths": [dict(name=f"mouth{i + 1}", **off(v)) for i, v in enumerate(BEAST_MOUTHS)]}
    with open(manifest_path, "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=1, sort_keys=True)
    print("wrote", len(todo), "sprites (", len(sprites), "in manifest ) + parts.json")


if __name__ == "__main__":
    main()
