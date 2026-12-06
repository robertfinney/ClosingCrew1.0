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

The boss size class (LEV-61: Colossal Tentacle Beast, Colossal Worm, Giant Werewolf, Bigfoot, Titan Lizard) is drawn
by boss_parts.py and merged in here; render only its parts with the prefix boss_.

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


def glow(rx, ry, gid):
    # Juice2 A13: no soft gradients. A glow is two hard-edged flat bands, each inked: the outer halo at 0.35, the
    # inner core at 0.8 (gid kept so call sites are unchanged; nothing references it now).
    return stepped_glow(rx, ry)


HALO_FILL = 0.38       # the halo band's fill opacity, times the glow's strength (op <= 1)
HALO_INK = 0.45        # the halo's thin ink ring
GLOW_CUT = 0.5         # gp's #outer filter: alpha under 0.5 is dropped (feFuncA discrete "0 0 1 1")
assert HALO_FILL < GLOW_CUT and HALO_INK < GLOW_CUT


def stepped_glow(rx, ry, cx=0, cy=0, col="#fff", op=0.9, ink=1.6):
    """A hard-edged, inked two-step glow (Juice2 A13: replaces every radial gradient). The outer band sits below the
    renderer's 0.5 alpha cut, so the A18 outer contour hugs the core, not the halo; the halo gets its own thin ink ring.
    R6: the halo's ink ring sits just outside its fill (centred at r + ink/2), not on the fill's edge. Where the two
    overlapped, the alpha was 0.34 + 0.45 x 0.66 = 0.64, over the cut, so the outer contour traced a ring round every
    halo. Now no pixel of the halo band is over 0.45 (fill <= 0.38, ring 0.45, never stacked)."""
    op = min(op, 1.0)
    return (f'<ellipse cx="{cx}" cy="{cy}" rx="{rx}" ry="{ry}" fill="{col}" fill-opacity="{op * HALO_FILL:.2f}"/>'
            f'<ellipse cx="{cx}" cy="{cy}" rx="{rx + ink / 2:.2f}" ry="{ry + ink / 2:.2f}" fill="none" stroke="{INK}" stroke-width="{ink}" stroke-opacity="{HALO_INK}"/>'
            f'<ellipse cx="{cx}" cy="{cy}" rx="{rx * 0.58:.1f}" ry="{ry * 0.58:.1f}" fill="{col}" fill-opacity="{op * 0.85:.2f}" stroke="{INK}" stroke-width="{ink}"/>')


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


# No ground mark under any enemy or boss: the user removed the rings (2026-12-06). R6 deleted the Juice2 A13 inked
# ground mark ("backlight") here and its sizing code in EnemyLook; the blob shadow (BlobShadow) still grounds every body.


# ------------------------------------------------------------------ giant worm (LEV-50)
# A huge eyeless worm rearing out of a hole: 6 ring segments on their own bone chain (WormSeg_1..6, base to neck), a
# head with a big toothed maw, two animated jaw elements, a trailing body hump breaching the ground behind it and a
# broken-earth lip around its base. Flesh (rings, head, petals, tail hump) is white base art tinted in Unity; the maw
# (throat + teeth), chitin spines and pincers and all earth keep their fixed colours on separate slots.
EARTH, EARTH_D, EARTH_L, HOLE = "#5a4028", "#3a2818", "#86643e", "#140d08"
THROAT, THROAT_D = "#5a0e16", "#1e0406"
CHITIN, CHITIN_H = "#2e2228", "#6a5660"
FANG = "#e2d6b8"
WORM_SEG = {"a": 112, "b": 96, "c": 82}   # ring widths, base to neck
WORM_STEP = 42                            # joint-to-joint length of a ring segment (art units)


def ell(cx, cy, rx, ry, n=18, a0=0.0):
    return [(cx + rx * math.cos(a0 + i / n * 2 * math.pi), cy + ry * math.sin(a0 + i / n * 2 * math.pi)) for i in range(n)]


def arc_through(p0, mid_y, p2, n=10):
    """Quadratic curve from p0 to p2 whose midpoint sits at height mid_y (x midway)."""
    cx = (p0[0] + p2[0]) / 2
    cy = 2 * mid_y - (p0[1] + p2[1]) / 2
    return quad(p0, (cx, cy), p2, n)


def chitin_spike(base, tip, w, bend=0.0):
    """A curved chitin spine / pincer blade: dark plate with a lighter ridge."""
    mx, my = (base[0] + tip[0]) / 2, (base[1] + tip[1]) / 2
    dx, dy = tip[0] - base[0], tip[1] - base[1]
    c = quad(base, (mx - dy * bend, my + dx * bend), tip, 8)
    o = P(tapered(c, w, 1.5), CHITIN, 4)
    o += f'<polygon points="{pts(tapered(c[:6], w * 0.35, 1))}" fill="{CHITIN_H}" opacity="0.85"/>'
    return o


def teeth_ring(cx, cy, rx, ry, n, depth, w, col=FANG, a0=0.0):
    """n fangs on an ellipse, pointing at its centre (a ring of teeth in a round maw)."""
    o = ""
    for i in range(n):
        a = a0 + i / n * 2 * math.pi
        bx, by = cx + rx * math.cos(a), cy + ry * math.sin(a)
        tx, ty = cx + (rx - depth) * math.cos(a), cy + (ry - depth) * math.sin(a)
        nx, ny = -math.sin(a) * w / 2, math.cos(a) * w / 2
        o += P([(bx + nx, by + ny), (tx, ty), (bx - nx, by - ny)], col, 1.6)
    return o


def worm_seg(w):
    """One ring segment. Pivot = its lower joint; the next ring's joint is WORM_STEP above. The bottom edge bulges
    down over the ring below (rings overlap like a real worm's annuli); the narrower ring above hides the top edge."""
    h = w / 2
    bottom = arc_through((h, -2), 9, (-h, -2), 8)
    top = arc_through((-h + 5, -WORM_STEP - 5), -WORM_STEP + 3, (h - 5, -WORM_STEP - 5), 8)
    poly = bottom + [(-h - 4, -20)] + top + [(h + 4, -20)]
    o = P(poly, WHITE, 6)
    o += slab([(h * 0.35, -WORM_STEP - 2), (h - 5, -WORM_STEP - 5), (h + 4, -20), (h, -2), (h * 0.4, 6)], 0.4)
    o += line("M" + " L".join(f"{x:.1f},{y:.1f}" for x, y in arc_through((-h + 6, -29), -23, (h - 6, -29), 8)), 3.5, 0.75)  # annulus fold
    for i, x in enumerate((-0.62, -0.3, 0.05, 0.4)):
        o += line(f"M{x * h:.1f},{2 - i % 2 * 2} L{x * h + 2:.1f},-9", 2.5, 0.55)                                            # wrinkles
    o += f'<polygon points="{pts([(h * 0.4, -WORM_STEP), (h + 2, -20), (h * 0.5, 4)])}" fill="url(#stip)" opacity="0.35"/>'
    return o


def worm_spines(w, seed):
    """Chitin spines jutting from the flanks of one ring (lamprey worm). Fixed colours."""
    h = w / 2
    o = chitin_spike((-h + 6, -14), (-h - 32, -34 - seed * 4), 16, 0.15) + chitin_spike((h - 6, -16), (h + 30, -38 + seed * 3), 16, -0.15)
    if seed % 2 == 0:
        o += chitin_spike((-h * 0.3, -30), (-h * 0.45, -58), 11, 0.1)
    else:
        o += chitin_spike((h * 0.25, -30), (h * 0.4, -58), 11, -0.1)
    return o


for _k, _w in WORM_SEG.items():
    add(f"worm_seg_{_k}", (-_w / 2 - 10, -WORM_STEP - 14, _w / 2 + 10, 16), worm_seg(_w))
    add(f"worm_spines_{_k}", (-_w / 2 - 40, -70, _w / 2 + 40, 4), worm_spines(_w, len(_k) + "abc".index(_k)))
# Rings 1 and 2 are both size a: ring 2 gets its own seed (dorsal spine on the other side, flank tips swapped in
# height) so the two stacked base rings do not repeat (LEV-58). Same width, box and spine count as worm_spines_a.
add("worm_spines_a2", (-WORM_SEG["a"] / 2 - 40, -70, WORM_SEG["a"] / 2 + 40, 4), worm_spines(WORM_SEG["a"], 0))

# Heads. Pivot = the neck joint (top of WormSeg_6). Front: the maw faces the camera. Side: it opens forward (+x).
WORM_MOUTH = (0, -60)        # front maw centre
WORM_MOUTH_SIDE = (34, -62)  # side maw centre (seen edge-on)


def worm_head_front(kind):
    cx, cy = WORM_MOUTH
    o = ""
    if kind == "petal":
        # top and bottom petals (the side petals are the animated jaws), folded open around the maw
        o += P([(-16, cy - 26), (-10, cy - 52), (0, cy - 66), (10, cy - 52), (16, cy - 26)], WHITE, 5)
        o += slab([(0, cy - 66), (10, cy - 52), (16, cy - 26), (4, cy - 30)], 0.4, False) + line(f"M0,{cy - 30} L0,{cy - 60}", 2.5, 0.7)
    dome = ell(0, -56, 46 if kind != "lamprey" else 50, 56, 22, math.pi / 22)
    o += P(dome, WHITE, 6.5)
    o += slab([(8, -112), (30, -104), (44, -80), (47, -50), (40, -22), (24, -4), (14, -4), (30, -40), (26, -90)], 0.38)
    if kind == "lamprey":
        lip = ell(cx, cy, 42, 40, 24)
        o += P(lip, WHITE, 6) + slab(ell(cx + 6, cy + 4, 34, 32, 12, -0.6)[:7], 0.3, False)
        for i in range(16):  # radial sucker folds
            a = i / 16 * 2 * math.pi
            o += line(f"M{cx + 34 * math.cos(a):.1f},{cy + 32 * math.sin(a):.1f} L{cx + 41 * math.cos(a):.1f},{cy + 39 * math.sin(a):.1f}", 2.5, 0.8)
        o += line("M-40,-100 Q0,-122 40,-100 M-46,-16 Q0,6 46,-16", 3, 0.6)
    else:
        lip = ell(cx, cy, 33, 31, 20)
        o += P(lip, WHITE, 5.5)
        o += line("M-34,-104 Q0,-120 34,-104", 3, 0.6) + line("M-40,-22 Q0,-6 40,-22", 3, 0.6)
        if kind == "mandible":
            # heavy ridged brow plates over the maw
            o += P([(-40, -90), (-12, -98), (0, -94), (12, -98), (40, -90), (36, -82), (12, -88), (0, -84), (-12, -88), (-36, -82)], WHITE, 5)
            o += slab([(0, -94), (12, -98), (40, -90), (36, -82), (12, -88), (0, -84)], 0.4, False)
    if kind == "petal":
        o += P([(-14, cy + 26), (-8, cy + 44), (0, cy + 52), (8, cy + 44), (14, cy + 26)], WHITE, 5) + line(f"M0,{cy + 28} L0,{cy + 48}", 2.5, 0.7)
    o += f'<polygon points="{pts(dome)}" fill="url(#stip)" opacity="0.18"/>'
    return o


def worm_head_side(kind):
    mx, my = WORM_MOUTH_SIDE
    back = [(40 * math.cos(math.radians(a)), -56 + 56 * math.sin(math.radians(a))) for a in range(100, 271, 17)]
    shape = back + [(14, -112), (32, -102), (42, -86), (46, -62), (42, -40), (34, -20), (20, -4)]
    o = P(shape, WHITE, 6.5)
    o += slab(back[:8] + [(-18, -70), (-14, -30)], 0.38)
    o += line("M-30,-90 Q-46,-58 -32,-20", 3, 0.6) + line("M-4,-104 Q-22,-60 -6,-10", 3, 0.6)   # annulus folds wrapping round
    if kind == "lamprey":
        o += P([(mx - 8, my - 40), (mx + 8, my - 36), (mx + 12, my), (mx + 8, my + 36), (mx - 8, my + 40), (mx - 4, my)], WHITE, 5.5)  # sucker disc rim
    elif kind == "mandible":
        o += P([(-12, -104), (14, -108), (34, -96), (38, -86), (14, -94), (-10, -92)], WHITE, 5) + slab([(14, -108), (34, -96), (38, -86), (14, -94)], 0.4, False)
    else:
        o += P([(mx - 6, my - 32), (mx + 6, my - 28), (mx + 8, my), (mx + 6, my + 28), (mx - 6, my + 32), (mx - 2, my)], WHITE, 5)
    if kind == "petal":
        o += P([(-6, my + 30), (14, my + 44), (24, my + 52), (14, my + 36)], WHITE, 4.5)   # near lower petal, folded back
    return o


def worm_head_back(kind):
    dome = ell(0, -56, 46 if kind != "lamprey" else 50, 56, 22, math.pi / 22)
    o = P(dome, WHITE, 6.5)
    o += slab([(8, -112), (30, -104), (44, -80), (47, -50), (40, -22), (24, -4), (14, -4), (30, -40), (26, -90)], 0.38)
    for y in (-96, -70, -42):
        o += line(f"M-40,{y} Q0,{y + 14} 40,{y}", 3.5, 0.7)                  # rings wrapping round the back of the head
    if kind == "mandible":
        o += P([(-40, -90), (-12, -100), (0, -96), (12, -100), (40, -90), (36, -82), (0, -88), (-36, -82)], WHITE, 5)
    if kind == "petal":
        o += P([(-16, -100), (-10, -122), (0, -130), (10, -122), (16, -100)], WHITE, 5)   # top petal folded back over the crown
    return o


def worm_maw_front(kind):
    cx, cy = WORM_MOUTH
    if kind == "lamprey":
        o = P(ell(cx, cy, 34, 32, 24), THROAT, 4)
        o += teeth_ring(cx, cy, 33, 31, 18, 9, 6.5) + teeth_ring(cx, cy, 23, 21, 14, 7, 5.5, a0=0.2) + teeth_ring(cx, cy, 14, 13, 9, 5, 4.5, a0=0.4)
        return o + P(ell(cx, cy, 7, 6, 12), THROAT_D, 2.5)
    o = P(ell(cx, cy, 26, 24, 20), THROAT, 4)
    o += f'<polygon points="{pts(ell(cx + 2, cy + 3, 15, 13, 14))}" fill="{THROAT_D}"/>'
    o += teeth_ring(cx, cy, 25, 23, 14 if kind == "petal" else 10, 8, 6.5) + teeth_ring(cx, cy, 14, 12, 8, 5, 4.5, a0=0.3)
    if kind == "mandible":
        o += P([(cx - 4, cy + 24), (cx, cy + 10), (cx + 4, cy + 24)], FANG, 1.6)
    return o


def worm_maw_side(kind):
    mx, my = WORM_MOUTH_SIDE
    r = 36 if kind == "lamprey" else 28
    o = P([(mx - 4, my - r), (mx + 6, my - r + 4), (mx + 8, my), (mx + 6, my + r - 4), (mx - 4, my + r), (mx, my)], THROAT, 3.5)
    n = 7 if kind == "lamprey" else 5
    for i in range(n):  # fangs fringing the opening, pointing forward
        y = my - r + 6 + i * (2 * r - 12) / (n - 1)
        o += P([(mx + 4, y - 3.5), (mx + 18 + (4 if kind == "lamprey" else 0), y + (1 if y > my else -1)), (mx + 4, y + 3.5)], FANG, 1.6)
    return o


def petal_jaw():
    # A side petal, hinge at (0,0) on the lower rim, leaf leaning in over the maw. Flesh (tinted).
    leaf = [(-7, 4), (-15, -16), (-12, -42), (-2, -66), (10, -78), (14, -60), (12, -32), (7, -8), (5, 4)]
    return P(leaf, WHITE, 5) + slab([(10, -78), (14, -60), (12, -32), (7, -8), (5, 4), (2, -30)], 0.4, False) + line("M0,0 Q-2,-40 9,-72", 2.5, 0.7)


def petal_jaw_side():
    # The upper petal in profile, hinge at (0,0), curling forward and down in front of the maw (the lower is mirrored).
    leaf = [(0, -7), (20, -16), (44, -12), (60, 2), (64, 18), (52, 12), (34, 6), (14, 6), (0, 6)]
    return P(leaf, WHITE, 5) + slab([(14, 6), (34, 6), (52, 12), (64, 18), (44, 0)], 0.4, False) + line("M2,0 Q36,-6 58,12", 2.5, 0.7)


def mandible_jaw():
    # A pincer mandible, hinge at (0,0) beside the maw: rises, then hooks in over it. Chitin (fixed colour).
    c = [(0, 0), (-12, -26), (-8, -52), (6, -70), (26, -76)]
    o = P(tapered(c, 20, 3), CHITIN, 4.5)
    o += f'<polygon points="{pts(tapered(c[:4], 7, 2))}" fill="{CHITIN_H}" opacity="0.8"/>'
    for x, y in ((-2, -30), (2, -48), (12, -64)):   # serrated inner edge
        o += P([(x + 4, y - 3), (x + 12, y + 2), (x + 4, y + 4)], FANG, 1.4)
    return o


def mandible_jaw_side():
    c = [(0, 0), (24, -10), (48, -4), (62, 12), (64, 30)]
    o = P(tapered(c, 20, 3), CHITIN, 4.5) + f'<polygon points="{pts(tapered(c[:4], 7, 2))}" fill="{CHITIN_H}" opacity="0.8"/>'
    for x, y in ((26, -2), (44, 4)):
        o += P([(x - 3, y + 4), (x + 2, y + 13), (x + 4, y + 3)], FANG, 1.4)
    return o


for _k in ("petal", "lamprey", "mandible"):
    add(f"worm_head_{_k}", (-62, -136, 62, 12), worm_head_front(_k))
    add(f"worm_head_{_k}_side", (-50, -124, 62, 8), worm_head_side(_k))
    add(f"worm_head_{_k}_back", (-58, -138, 58, 8), worm_head_back(_k))
    add(f"worm_maw_{_k}", (-42, -100, 42, -20), worm_maw_front(_k))
    add(f"worm_maw_{_k}_side", (20, -106, 64, -18), worm_maw_side(_k))
add("worm_jaw_petal", (-22, -86, 22, 10), petal_jaw())
add("worm_jaw_petal_side", (-6, -24, 72, 26), petal_jaw_side())
add("worm_jaw_mandible", (-26, -86, 34, 14), mandible_jaw())
add("worm_jaw_mandible_side", (-10, -24, 74, 38), mandible_jaw_side())


# LEV-57: the stroked hump reaches x -62.8..61.0, y -59.0..12.8 (the mitered base corners poke out below and to the
# sides); the box keeps 5+ units clear on every side so lifting poses never show a flat cut. The joint stays at (0,0).
@part("worm_tail", (-68, -64, 68, 18))
def _():
    # The trailing body breaching the ground behind the worm: an arched hump of rings (flesh, tinted).
    c = arc_through((-44, 0), -40, (44, 0), 12)
    o = P(tapered(c, 34, 30), WHITE, 6)
    o += f'<polygon points="{pts(tapered(c[6:], 20, 30))}" fill="#000" opacity="0.32"/>'
    for i in range(2, 11, 2):
        (x0, y0), (x1, y1) = c[i - 1], c[i + 1]
        nx, ny = -(y1 - y0), x1 - x0
        d = math.hypot(nx, ny) or 1
        x, y = c[i]
        o += line(f"M{x + nx / d * 16:.1f},{y + ny / d * 16:.1f} L{x - nx / d * 16:.1f},{y - ny / d * 16:.1f}", 3, 0.7)
    return o


def clod(cx, cy, r, seed, col=EARTH):
    k = 7
    p = [(cx + r * (1 if (i + seed) % 3 else 0.62) * math.cos(i / k * 2 * math.pi + seed), cy + r * 0.7 * (1 if (i + seed) % 2 else 0.7) * math.sin(i / k * 2 * math.pi + seed)) for i in range(k)]
    return P(p, col, 3.5) + f'<polygon points="{pts(p[:3] + [(cx, cy)])}" fill="{EARTH_L}" opacity="0.7"/>'


@part("worm_tail_dirt", (-70, -24, 70, 14))
def _():
    # Broken earth where the hump dives in and out of the ground (fixed colours).
    o = ""
    for sx in (-1, 1):
        o += P([(sx * 62, 6), (sx * 56, -6), (sx * 46, -14), (sx * 34, -10), (sx * 26, 0), (sx * 30, 8)], EARTH, 4)
        o += clod(sx * 46, -10, 7, 1 + sx) + clod(sx * 58, 2, 5, 3) + clod(sx * 30, 4, 5, 2)
    return o


@part("worm_mound", (-92, -30, 92, 34))
def _():
    # The broken-earth lip in front of the worm's base: upturned slabs of dirt and clods (fixed colours).
    rim = arc_through((-80, -2), 24, (80, -2), 12)
    o = P([(-84, -6)] + rim + [(84, -6), (70, -14), (40, -4), (0, 0), (-40, -4), (-70, -14)], EARTH, 5)
    o += slab([(10, 0), (40, -4), (70, -14), (84, -6), (66, 16), (30, 22)], 0.4)
    for x, y, r, s in ((-62, -10, 12, 1), (-30, -4, 14, 2), (6, 0, 12, 3), (38, -6, 14, 4), (66, -12, 11, 5), (-48, 10, 8, 6), (24, 14, 8, 7)):
        o += clod(x, y, r, s, EARTH_D if s % 3 == 0 else EARTH)
    o += line("M-70,14 L-60,8 M-14,22 L-6,16 M44,18 L52,12", 2.5, 0.8)
    return o


# LEV-59: the stroked hole ellipse reaches y 22.5 and the far rim x -87.8..87.2, y -33.7; the old box (-92, -40, 92, 20)
# cut 2.5 units off the hole's lower outline. The box keeps 5+ units clear on every side. The joint stays at (0,0).
@part("worm_mound_back", (-94, -40, 94, 28))
def _():
    # The hole behind / under the body and the far rim of broken earth (drawn behind the rings).
    o = P(ell(0, 0, 80, 20, 20), HOLE, 5)
    o += P([(-84, 0), (-78, -16), (-50, -26), (-14, -30), (20, -30), (52, -26), (80, -16), (84, 0), (60, -8), (20, -14), (-20, -14), (-60, -8)], EARTH_D, 4.5)
    for x, y, r, s in ((-56, -18, 10, 2), (-18, -24, 11, 4), (24, -24, 10, 5), (60, -16, 9, 1)):
        o += clod(x, y, r, s, EARTH)
    return o


# ------------------------------------------------------------------ synthetic robot (LEV-50)
# Original humanoid war machines on their own "robot" layouts: plated torso with a glowing core socket, ball joints
# and hydraulic pistons on metal limbs, claw hands, armoured feet, three heads (visor helmet, mono-eye dome, skull
# faceplate). Plating is white base art tinted in Unity (steel / gunmetal / chrome); joints and gaps are drawn dark
# grey so they stay dark under any tint. Eyes and the chest core are white glows tinted by the eye colour.
JOINT, JOINT_D, ROD = "#4a4e56", "#24262c", "#d8dce2"


def rivets(points, r=2.2):
    return "".join(f'<circle cx="{x}" cy="{y}" r="{r}" fill="{ROD}" stroke="{INK}" stroke-width="1.2"/>' for x, y in points)


def ball(cx, cy, r):
    return (f'<circle cx="{cx}" cy="{cy}" r="{r}" fill="{JOINT}" stroke="{INK}" stroke-width="4"/>'
            f'<circle cx="{cx - r * 0.3:.1f}" cy="{cy - r * 0.3:.1f}" r="{r * 0.35:.1f}" fill="{ROD}" opacity="0.6"/>')


def piston(x0, y0, x1, y1, w=5):
    return line(f"M{x0},{y0} L{x1},{y1}", w + 3.5) + line(f"M{x0},{y0} L{x1},{y1}", w, 1.0, ROD)


def robot_torso(shw, wst, back=False, heavy=False):
    body = [(-wst, 4), (wst, 4), (wst + 4, -36), (shw - 2, -100), (shw, -116), (18, -126), (0, -122), (-18, -126),
            (-shw, -116), (-shw + 2, -100), (-wst - 4, -36)]
    o = P(body, WHITE, 7)
    # dark mechanical gaps between the abdomen plates (stay dark under the tint)
    o += P([(-wst + 2, -58), (wst - 2, -58), (wst, -6), (-wst, -6)], JOINT_D, 4)
    for i, y in enumerate((-54, -36, -18)):
        ww = wst - 3 - i * 1.5
        o += P([(-ww, y), (ww, y), (ww - 2, y + 12), (-ww + 2, y + 12)], WHITE, 4)
    if back:
        o += P([(-7, -120), (7, -120), (7, -60), (-7, -60)], JOINT_D, 3.5)                      # spine housing
        for y in (-112, -98, -84, -70):
            o += P([(-11, y), (11, y), (9, y + 9), (-9, y + 9)], WHITE, 3)                      # vertebra plates
        for sx in (-1, 1):
            for y in (-104, -92, -80):
                o += P([(sx * 18, y), (sx * (shw - 12), y - 2), (sx * (shw - 12), y + 4), (sx * 18, y + 5)], JOINT_D, 2.5)  # vents
    else:
        for sx in (-1, 1):  # angular chest plates around the core socket
            o += P([(sx * 6, -120), (sx * (shw - 6), -112), (sx * (shw - 10), -86), (sx * (wst + 2), -64), (sx * 14, -66), (sx * 18, -88)], WHITE, 5)
        o += f'<circle cx="0" cy="-88" r="17" fill="{JOINT_D}" stroke="{INK}" stroke-width="5"/>'   # core socket (the glow is its own slot)
        o += rivets([(-shw + 12, -108), (shw - 12, -108), (-wst - 2, -70), (wst + 2, -70)])
        if heavy:
            o += P([(-shw + 4, -118), (-shw + 22, -126), (-18, -126), (-22, -114), (-shw + 10, -108)], WHITE, 4)
            o += P([(shw - 4, -118), (shw - 22, -126), (18, -126), (22, -114), (shw - 10, -108)], WHITE, 4)
    o += slab([(8, -122), (shw, -116), (shw - 2, -100), (wst + 4, -36), (wst, 4), (12, 4), (18, -50), (12, -96)], 0.4)
    o += line(f"M{-shw + 3},-110 L{-wst - 3},-40", 3.5, 0.55, ROD)   # cold rim light
    return o


for _n, (_shw, _wst, _hv) in {"robot_torso": (50, 32, False), "robot_torso_heavy": (62, 40, True), "robot_torso_lean": (40, 24, False)}.items():
    add(_n, (-_shw - 10, -138, _shw + 10, 12), robot_torso(_shw, _wst, heavy=_hv))
    add(_n + "_back", (-_shw - 10, -138, _shw + 10, 12), robot_torso(_shw, _wst, back=True, heavy=_hv))


@part("robot_core", (-32, -120, 32, -56))
def _():
    # The chest core glow, drawn where the torso's socket is (pivot = the torso joint). Tinted by eye colour.
    # Juice2 A13: a hard-edged, inked two-step glow instead of the radial gradient.
    return (stepped_glow(28, 28, 0, -88, op=0.95)
            + f'<circle cx="0" cy="-88" r="11" fill="#fff" stroke="{INK}" stroke-width="2.5"/>'
            f'<path d="M-6,-88 L6,-88 M0,-94 L0,-82" stroke="{INK}" stroke-width="1.6" opacity="0.5"/>')


@part("robot_hips", (-44, -24, 44, 32))
def _():
    o = P([(-36, -16), (36, -16), (38, 10), (16, 26), (0, 20), (-16, 26), (-38, 10)], WHITE, 6)
    o += P([(-34, -18), (34, -18), (34, -8), (-34, -8)], JOINT_D, 4)                               # waist servo ring
    o += P([(-10, -4), (10, -4), (8, 18), (0, 22), (-8, 18)], WHITE, 4)                            # groin plate
    o += slab([(10, -16), (36, -16), (38, 10), (16, 26)], 0.4) + rivets([(-26, 2), (26, 2)])
    return o


@part("robot_upperarm", (-20, -16, 20, 72))
def _():
    o = P([(-12, 6), (12, 6), (10, 62), (-10, 62)], WHITE, 6) + slab([(2, 6), (12, 6), (10, 62), (3, 62)], 0.4)
    o += piston(-8, 12, -6, 56, 4) + line("M-12,34 L12,32", 2.5, 0.7)
    return ball(0, 0, 12) + o


@part("robot_forearm", (-18, -14, 18, 64))
def _():
    o = P([(-9, 6), (9, 6), (12, 50), (-12, 50)], WHITE, 6) + slab([(2, 6), (9, 6), (12, 50), (3, 50)], 0.4)
    o += P([(-12, 48), (12, 48), (11, 58), (-11, 58)], JOINT_D, 3.5) + piston(6, 10, 8, 44, 3.5)
    return ball(0, 0, 10) + o


@part("robot_hand", (-20, -10, 22, 46))
def _():
    # Claw hand: a palm block and three hooked talons (dark steel, stays dark under the tint).
    o = ""
    for x0, x1 in ((-9, -14), (0, 0), (9, 15)):
        o += P([(x0 - 3.5, 16), (x0 + 3.5, 16), (x1 + 3, 36), (x1 - 1, 42), (x1 - 3, 34)], JOINT_D, 3)
    o += P([(-12, -4), (11, -6), (14, 10), (10, 20), (-9, 20), (-14, 10)], WHITE, 5.5)
    o += slab([(3, -5), (11, -6), (14, 10), (10, 20), (2, 20)], 0.4, False) + line("M-10,8 L10,6", 2.5, 0.8)
    return o


@part("robot_thigh", (-24, -18, 24, 100))
def _():
    o = P([(-16, 8), (16, 8), (13, 92), (-12, 92)], WHITE, 6.5) + slab([(4, 8), (16, 8), (13, 92), (6, 92)], 0.4)
    o += piston(10, 16, 8, 82, 5) + line("M-14,48 L14,46", 2.5, 0.7) + rivets([(-8, 18), (-7, 80)])
    return ball(0, 0, 14) + o


@part("robot_shin", (-22, -16, 22, 98))
def _():
    o = P([(-13, 6), (14, 6), (11, 90), (-9, 90)], WHITE, 6.5) + slab([(3, 6), (14, 6), (11, 90), (4, 90)], 0.42)
    o += P([(4, 10), (16, 14), (14, 60), (6, 54)], WHITE, 4)                                       # shin guard ridge
    o += P([(-11, 78), (12, 78), (11, 90), (-9, 90)], JOINT_D, 3.5) + piston(-8, 14, -6, 72, 3.5)
    return ball(0, 0, 12) + o


@part("robot_foot", (-24, -16, 46, 24))
def _():
    o = P([(-15, -12), (11, -12), (17, 2), (36, 8), (37, 18), (-17, 18), (-17, 4)], WHITE, 6)
    o += P([(-17, 12), (37, 12), (37, 18), (-17, 18)], JOINT_D, 3)
    o += P([(30, 8), (42, 12), (40, 18), (30, 16)], JOINT_D, 2.5) + slab([(10, -12), (17, 2), (36, 8), (37, 12), (12, 12)], 0.35, False)
    return o + line("M-4,-8 L4,4", 2.5, 0.7)


@part("robot_neck", (-14, -24, 14, 10))
def _():
    return (P([(-6, 6), (6, 6), (5, -20), (-5, -20)], JOINT_D, 4) + piston(-8, 4, -7, -18, 3.5) + piston(8, 4, 7, -18, 3.5))


@part("robot_pauldron", (-32, -32, 32, 32))
def _():
    # Heavy layered shoulder armour (the enforcer's frame), plating tinted.
    o = P([(-24, -12), (-8, -24), (16, -24), (27, -10), (23, 24), (-22, 24)], WHITE, 6)
    o += P([(-22, 6), (24, 4), (23, 24), (-22, 24)], WHITE, 4) + slab([(8, -24), (16, -24), (27, -10), (23, 24), (10, 24)], 0.4, False)
    return o + rivets([(-14, 14), (0, 14), (14, 14), (-10, -10), (10, -12)]) + line("M-18,-6 L20,-8", 2.5, 0.7)


@part("robot_armblade", (-20, -10, 36, 188))
def _():
    # The stalker's forearm blade: a bracket on the forearm and a long, broad steel blade well past the claw (fixed
    # colours). Mid-steel body with a bright bevelled cutting edge so it reads against the pale chrome plating at
    # gameplay zoom (eval D5: the old thin, pale blade vanished into the body).
    o = P([(2, 14), (16, 20), (28, 110), (26, 150), (14, 180), (10, 140), (4, 60)], "#8c95a1", 5)
    o += f'<polygon points="{pts([(2, 14), (9, 17), (14, 110), (14, 176), (10, 140), (4, 60)])}" fill="#4e5662" opacity="0.75"/>'  # spine-side shade
    o += P([(16, 20), (28, 110), (26, 150), (14, 180), (21, 148), (22, 110), (12, 26)], "#f4f8ff", 2.5)                      # light edge bevel
    o += line("M7,36 L13,150", 3, 0.85, "#2e333a")                                                                          # fuller groove
    o += P([(-12, 18), (12, 16), (13, 40), (-12, 42)], "#3a3e46", 4) + line("M-9,21 L10,19", 2, 0.7, ROD)
    o += rivets([(-5, 30), (6, 29)], 2)
    return o


def robot_band(shw, wst, back=False):
    """A dark armoured waist band over the abdomen plates (Unity tints it a darker plating shade, eval D5)."""
    top, mid = shw - 7, wst + 5
    o = P([(-top, -62), (top, -62), (mid, -36), (mid - 1, -6), (-mid + 1, -6), (-mid, -36)], WHITE, 6)
    o += line(f"M{-top + 3},-44 L{top - 3},-44 M{-mid + 1},-26 L{mid - 1},-26", 2.5, 0.8)                                  # segment seams
    o += line(f"M{-top + 4},-58 L{top - 4},-58", 2, 0.7, ROD)                                                                # cold top rim
    if back:
        o += line("M0,-60 L0,-8", 2.5, 0.7)
    else:
        o += P([(-8, -56), (8, -56), (7, -14), (-7, -14)], JOINT_D, 3)                                                       # centre plate
    o += slab([(10, -62), (top, -62), (mid, -36), (mid - 1, -6), (12, -6)], 0.4, False)
    return o + rivets([(-top + 8, -52), (top - 8, -52), (-mid + 5, -14), (mid - 5, -14)])


add("robot_band_lean", (-44, -72, 44, 4), robot_band(40, 24))
add("robot_band_lean_back", (-44, -72, 44, 4), robot_band(40, 24, back=True))


ROBOT_HEADS = {
    # name: (front outline, side outline)
    "visor": ([(-26, -58), (-22, -78), (0, -86), (22, -78), (26, -58), (26, -30), (20, -14), (10, -4), (-10, -4), (-20, -14), (-26, -30)],
              [(-24, -70), (-6, -86), (14, -82), (26, -68), (28, -52), (30, -30), (24, -12), (10, -2), (-8, -4), (-22, -16), (-28, -40)]),
    "mono": ([(-31, -56), (-27, -80), (0, -90), (27, -80), (31, -56), (31, -26), (24, -8), (-24, -8), (-31, -26)],
             [(-28, -72), (-8, -90), (16, -86), (30, -70), (33, -50), (32, -24), (26, -8), (-14, -8), (-26, -20), (-32, -44)]),
    "skull": ([(-24, -60), (-21, -78), (0, -86), (21, -78), (24, -60), (22, -40), (16, -28), (14, -14), (8, -4), (-8, -4), (-14, -14), (-16, -28), (-22, -40)],
              [(-24, -72), (-6, -86), (14, -82), (24, -68), (26, -50), (24, -36), (18, -28), (20, -14), (12, -2), (-6, -4), (-20, -16), (-28, -42)]),
}


def robot_head(kind, view):
    front, side = ROBOT_HEADS[kind]
    if view == "side":
        o = P(side, WHITE, 6.5)
        o += slab([(-24, -70), (-6, -86), (-8, -60), (-12, -30), (-8, -4), (-20, -16), (-28, -40)], 0.38)
        o += P([(-12, -52), (-2, -52), (-2, -34), (-12, -34)], JOINT, 3) + line("M-10,-47 L-4,-47 M-10,-43 L-4,-43 M-10,-39 L-4,-39", 1.5, 0.8)  # ear vent
        if kind == "visor":
            o += P([(8, -54), (29, -50), (29, -38), (10, -38)], JOINT_D, 3.5)
            o += line("M16,-22 L26,-22 M16,-16 L25,-16", 2.5, 0.8)
            o += line("M-20,-76 Q4,-92 22,-74", 3, 0.6)
        elif kind == "mono":
            o += P([(14, -64), (32, -62), (33, -52), (15, -52)], JOINT_D, 4)                                # eye slot, high in the dome
            o += P([(12, -30), (32, -28), (30, -12), (12, -12)], JOINT, 3.5) + line("M16,-26 L28,-25 M16,-20 L28,-19", 2, 0.8)
        else:
            o += P([(10, -52), (22, -52), (24, -40), (12, -38)], JOINT_D, 3)
            o += P([(19, -34), (25, -30), (19, -27)], JOINT_D, 2) + line("M10,-12 L10,-4 M14,-12 L14,-4", 2, 0.9)
        return o
    o = P(front, WHITE, 6.5)
    o += slab([(6, -86), (22, -78), (front[4][0], front[4][1]), (front[5][0], front[5][1]), (10, -4), (8, -40)], 0.36)
    if view == "back":
        o += line("M0,-84 L0,-10", 3, 0.6) + line("M-20,-56 L20,-56 M-18,-34 L18,-34", 2.5, 0.6)
        o += P([(-6, -88), (6, -88), (4, -100), (-4, -100)], JOINT_D, 3)                                     # antenna stub
        return o + "".join(P([(-14, y), (14, y), (14, y + 4), (-14, y + 4)], JOINT_D, 2) for y in (-26, -18))
    if kind == "visor":
        o += P([(-25, -54), (0, -48), (25, -54), (24, -38), (0, -34), (-24, -38)], JOINT_D, 4)               # visor band
        o += line("M0,-86 L0,-60", 4, 0.8) + line("M-12,-22 L12,-22 M-11,-16 L11,-16 M-9,-10 L9,-10", 2.5, 0.85)
        o += P([(-31, -48), (-26, -50), (-26, -34), (-31, -36)], JOINT, 3) + P([(31, -48), (26, -50), (26, -34), (31, -36)], JOINT, 3)
    elif kind == "mono":
        # A horizontal eye slot set high in the dome (eval D4: a round lens matched the round chest core below it and
        # the pair read as a two-lamp snowman); the brow ridges sit above it.
        o += P([(-22, -66), (22, -66), (26, -58), (22, -50), (-22, -50), (-26, -58)], JOINT_D, 5)
        o += P([(-18, -30), (18, -30), (16, -12), (-16, -12)], JOINT, 4) + line("M-10,-27 L-10,-15 M-3,-27 L-3,-15 M4,-27 L4,-15 M11,-27 L11,-15", 2.5, 0.85)
        o += line("M-28,-76 L-14,-72 M28,-76 L14,-72", 3, 0.8)
    else:
        for sx in (-1, 1):  # angular eye sockets, cheekbones
            o += P([(sx * 3, -52), (sx * 18, -54), (sx * 20, -44), (sx * 6, -38)], JOINT_D, 3.5)
            o += line(f"M{sx * 20},-34 L{sx * 10},-28", 3, 0.85)
        o += P([(0, -36), (-4, -28), (4, -28)], JOINT_D, 2.5)                                                 # nasal cut-out
        o += P([(-10, -20), (10, -20), (8, -8), (-8, -8)], JOINT, 3) + line("M-5,-19 L-5,-9 M0,-19 L0,-9 M5,-19 L5,-9", 2, 0.9)  # teeth grille
    return o


for _k in ROBOT_HEADS:
    add(f"robot_head_{_k}", (-40, -106, 40, 6), robot_head(_k, "front"))
    add(f"robot_head_{_k}_side", (-40, -100, 44, 6), robot_head(_k, "side"))
    add(f"robot_head_{_k}_back", (-40, -106, 40, 6), robot_head(_k, "back"))


@part("robot_eye_visor", (-34, -14, 34, 14))
def _():
    return glow(32, 12, "gv") + f'<polygon points="{pts([(-20, -3), (0, 0), (20, -3), (19, 3), (0, 5), (-19, 3)])}" fill="#fff" stroke="{INK}" stroke-width="1.5"/>'


@part("robot_eye_visor_side", (-16, -14, 16, 14))
def _():
    return glow(14, 11, "gvs") + f'<polygon points="{pts([(-6, -3), (8, -2), (8, 4), (-5, 4)])}" fill="#fff" stroke="{INK}" stroke-width="1.5"/>'


# R6b: the mono eyes keep their own thin ink, not the 12-unit A18 contour, which swelled the slit back into a lamp.
gp.NO_OUTER.update({"robot_eye_mono", "robot_eye_mono_side"})


@part("robot_eye_mono", (-32, -10, 32, 10))
def _():
    # A horizontal slit with a small lens at its centre: a different shape from the round chest core (eval D4).
    # R6b: the canvas is the bbox plus gp.PAD (10) a side, so a (64 x 28) bbox gave a 1.75 sprite (84 x 48) once PAD went
    # from 4 to 10 in R5; the slit is lower now (64 x 20 -> 84 x 40 = 2.1, test D4 asks > 1.8) and its halo fits the slot.
    return (glow(30, 8, "gm") + f'<polygon points="{pts([(-21, -2.5), (0, -4), (21, -2.5), (21, 2.5), (0, 4), (-21, 2.5)])}" fill="#fff" stroke="{INK}" stroke-width="1.8"/>'
            f'<ellipse cx="0" cy="0" rx="4.5" ry="2.2" fill="none" stroke="{INK}" stroke-width="1.3" opacity="0.6"/>')


@part("robot_eye_mono_side", (-16, -12, 16, 12))
def _():
    return glow(14, 10, "gms") + f'<polygon points="{pts([(-6, -3), (8, -4), (8, 4), (-6, 3)])}" fill="#fff" stroke="{INK}" stroke-width="1.8"/>'


@part("robot_eye_skull", (-16, -16, 16, 16))
def _():
    return glow(14, 14, "gs") + f'<circle cx="0" cy="0" r="4.6" fill="#fff" stroke="{INK}" stroke-width="1.6"/>'


# ------------------------------------------------------------------ family deaths (Juice2 A20)
# Each family has its own death. Humans and zombies fall (with a knee buckle); robots fold. Aliens crumble into a heap of
# ash and demons burn down to embers: the body collapses into the ground while one of these heaps grows over it on the
# DeathFx slot (EnemyLook.DeathFxSprite; scaled from 0 by the type's Death clip). Fixed colours, hard-edged and inked
# like everything else (no glows). Pivot = the feet, on the ground line.
ASH, ASH_L, ASH_D = "#8a847a", "#b8b0a0", "#4e4a44"
CHAR, CHAR_L = "#2a201a", "#4a3a2e"
FIRE_R, FIRE_O, FIRE_A, FIRE_Y = "#c8361a", "#f07c1c", "#ffa83a", "#ffe27a"   # the fire flipbook's palette


def heap(rx, ry, seed, lumps=9):
    """The outline of a low lumpy mound on the ground line (y = 0), rx wide, ry tall."""
    out = [(-rx, 0)]
    for i in range(1, lumps):
        t = i / lumps
        x = -rx + 2 * rx * t
        h = ry * math.sin(math.pi * t) ** 0.8 * (0.82 + 0.3 * ((i * 7 + seed) % 5) / 4)
        out.append((x, -h))
    out.append((rx, 0))
    return out


@part("death_ash", (-104, -150, 104, 16))
def _():
    # The alien crumbles: a grey ash heap with a lighter crust, a hatched shadow side, a few cinders of its grey skin
    # and dark flakes still drifting down onto it.
    rx, ry = 92, 40
    mound = heap(rx, ry, 3)
    o = P(mound + [(rx * 0.6, 10), (-rx * 0.6, 10)], ASH)
    o += slab([(rx * 0.15, -ry * 0.75), (rx * 0.62, -ry * 0.55), (rx, 0), (rx * 0.6, 10), (rx * 0.1, 10)], 0.42)
    o += P([(-rx * 0.62, -ry * 0.5), (-rx * 0.3, -ry * 0.92), (rx * 0.05, -ry * 0.98), (-rx * 0.1, -ry * 0.62)], ASH_L, 3)
    for i, (x, y, r) in enumerate([(-44, -18, 9), (30, -24, 7), (-8, -36, 6), (58, -10, 8)]):
        o += P([(x - r, y), (x - r * 0.2, y - r), (x + r, y - r * 0.4), (x + r * 0.4, y + r * 0.6)], ASH_D, 2.5)
    for i, (x, y, r) in enumerate([(-60, -84, 6), (-18, -118, 5), (22, -96, 6), (64, -70, 5), (4, -66, 4), (-38, -140, 4)]):
        a = i * 1.3
        o += P([(x + r * math.cos(a), y + r * math.sin(a)), (x + r * math.cos(a + 2.2), y + r * 0.6 * math.sin(a + 2.2)),
                (x + r * math.cos(a + 4.1), y + r * math.sin(a + 4.1))], ASH_L if i % 2 else ASH_D, 2)
    return o


def flame(x, h, w, seed):
    """One inked flame tongue standing on y = 0: a red outer, an orange body and a yellow core, each a hard flat band."""
    lean = ((seed * 5) % 7 - 3) * 2.0
    def tongue(s):
        return [(x - w * s, 0), (x - w * 0.55 * s + lean * 0.3, -h * 0.45 * s), (x + lean, -h * s),
                (x + w * 0.5 * s + lean * 0.5, -h * 0.5 * s), (x + w * s, 0)]
    return P(tongue(1.0), FIRE_R, 4) + P(tongue(0.7), FIRE_O, 2.5) + P(tongue(0.4), FIRE_Y, 2)


@part("death_embers", (-104, -168, 104, 16))
def _():
    # The demon burns down: a heap of charred black remains split by hard ember cracks, short flame tongues licking up
    # from it, and a few embers rising. The clip flares it tall, then settles it down to the heap.
    rx, ry = 88, 36
    mound = heap(rx, ry, 1)
    o = ""
    for i, (x, h, w) in enumerate([(-50, 96, 20), (-14, 150, 26), (26, 118, 22), (60, 78, 16)]):
        o += flame(x, h, w, i)
    o += P(mound + [(rx * 0.6, 10), (-rx * 0.6, 10)], CHAR)
    o += slab([(rx * 0.2, -ry * 0.7), (rx * 0.65, -ry * 0.5), (rx, 0), (rx * 0.6, 10), (rx * 0.15, 10)], 0.4)
    for c in [[(-60, -6), (-40, -20), (-26, -14), (-8, -28)], [(4, -6), (16, -22), (36, -18), (50, -30)], [(-30, -4), (-12, -10), (6, -4)]]:
        o += line("M" + " L".join(f"{x},{y}" for x, y in c), 7) + line("M" + " L".join(f"{x},{y}" for x, y in c), 3.5, col=FIRE_A)
    o += P([(-46, -24), (-30, -32), (-14, -26), (-28, -18)], CHAR_L, 2.5)
    for i, (x, y, r) in enumerate([(-34, -124, 4), (8, -160, 3.5), (44, -136, 4), (-62, -110, 3)]):
        o += P([(x, y - r), (x + r, y), (x, y + r), (x - r, y)], FIRE_A if i % 2 else FIRE_Y, 1.8)
    return o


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

# LEV-50 layouts. Giant worm: Hips = the base of the ring chain just above the ground; WormSeg_1..6 chain up from it
# (WORM_STEP apart), WormHead caps the chain, WormTail (the breaching hump) and WormMound (the earth lip) sit on the
# ground (children of Visual). Its crew bones stay unused. Robots: humanoid frames on the crew skeleton.
LAYOUTS.update({
    "worm": dict({"Hips": (0, -22), "Torso": (0, 0), "Neck": (0, -120), "Head": (0, -20),
                  "WormSeg_1": (0, 0), "WormHead": (0, -WORM_STEP), "WormTail": (0, 0), "WormMound": (0, 0)},
                 **{f"WormSeg_{k}": (0, -WORM_STEP) for k in range(2, 7)},
                 limbScale=1.0, limbWidth=1.0, headScale=1.0, torso="worm_seg_a"),
    "robot": {"Hips": (0, -204), "Torso": (0, 0), "Neck": (0, -128), "Head": (0, -14),
              "UpperArm_R": (46, -108), "Forearm_R": (0, 66), "Hand_R": (0, 60),
              "UpperArm_L": (-46, -108), "Forearm_L": (0, 66), "Hand_L": (0, 60),
              "Thigh_R": (16, 4), "Shin_R": (0, 92), "Foot_R": (0, 90),
              "Thigh_L": (-16, 4), "Shin_L": (0, 92), "Foot_L": (0, 90),
              "limbScale": 1.03, "limbWidth": 1.15, "headScale": 1.1, "torso": "robot_torso"},
    # The enforcer: broad, heavy limbs (its extra height is the preset's bodyScale).
    "robot_heavy": {"Hips": (0, -206), "Torso": (0, 0), "Neck": (0, -128), "Head": (0, -12),
                    "UpperArm_R": (58, -106), "Forearm_R": (0, 66), "Hand_R": (0, 60),
                    "UpperArm_L": (-58, -106), "Forearm_L": (0, 66), "Hand_L": (0, 60),
                    "Thigh_R": (20, 4), "Shin_R": (0, 92), "Foot_R": (0, 90),
                    "Thigh_L": (-20, 4), "Shin_L": (0, 92), "Foot_L": (0, 90),
                    "limbScale": 1.03, "limbWidth": 1.5, "headScale": 1.12, "torso": "robot_torso_heavy"},
    # The stalker: narrow, long-limbed.
    "robot_lean": {"Hips": (0, -214), "Torso": (0, 0), "Neck": (0, -128), "Head": (0, -14),
                   "UpperArm_R": (37, -108), "Forearm_R": (0, 70), "Hand_R": (0, 64),
                   "UpperArm_L": (-37, -108), "Forearm_L": (0, 70), "Hand_L": (0, 64),
                   "Thigh_R": (13, 4), "Shin_R": (0, 97), "Foot_R": (0, 95),
                   "Thigh_L": (-13, 4), "Shin_L": (0, 97), "Foot_L": (0, 95),
                   "limbScale": 1.09, "limbWidth": 0.92, "headScale": 1.08, "torso": "robot_torso_lean"},
})

# Robot eye positions per head (relative to the Head joint; single-eye heads use L for the front view), and the worm's
# jaw hinges relative to WormHead (JawFront = the left jaw's hinge in the front view; the right one is mirrored).
EYES.update({
    "robot_visor": {"L": (0, -45), "R": (0, -45), "Side": (20, -45)},
    "robot_mono": {"L": (0, -58), "R": (0, -58), "Side": (24, -57)},
    "robot_skull": {"L": (-11, -46), "R": (11, -46), "Side": (17, -46)},
    "worm": {"JawFront": (-30, -40), "JawSideUpper": (26, -86), "JawSideLower": (26, -38)},
})


def main():
    # LEV-61: the boss size class (boss_parts.py: the five work-day-3 bosses and their shared effects).
    import boss_parts
    PARTS.update(boss_parts.PARTS)
    LAYOUTS.update(boss_parts.LAYOUTS)
    EYES.update(boss_parts.EYES)
    # Juice2 A13 / Q4 (R6): no soft gradient glow on any enemy or boss, the Titan Lizard included.
    soft = [k for k, (body, _) in PARTS.items() if "Gradient" in body]
    if soft:
        sys.exit("soft gradients (use stepped_glow): " + ", ".join(sorted(soft)))
    outdir = os.path.abspath(sys.argv[1])
    only = sys.argv[2:]
    os.makedirs(outdir, exist_ok=True)
    todo = {k: v for k, v in PARTS.items() if not only or any(k.startswith(o) for o in only)}
    manifest_path = os.path.join(outdir, "parts.json")
    sprites = {}
    if only and os.path.exists(manifest_path):
        with open(manifest_path, encoding="utf-8") as f:
            sprites = {s["name"]: {k: v for k, v in s.items() if k != "name"} for s in json.load(f)["sprites"]}
        # A part the generator no longer draws (LEV-71: the lizard's dorsal plates) leaves the manifest and the folder
        # when its prefix is re-rendered, so Build All never looks for it.
        for name in [n for n in sprites if n not in PARTS and any(n.startswith(o) for o in only)]:
            del sprites[name]
            for stale in (name + ".png", name + ".png.meta"):
                if os.path.exists(os.path.join(outdir, stale)):
                    os.remove(os.path.join(outdir, stale))
            print("removed", name)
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
        if k in ("beast", "boss_beast"):
            segs = TENTACLE_SEGS if k == "beast" else boss_parts.BOSS_TENTACLE_SEGS
            for t in ("TLegA_L", "TLegB_L", "TLegB_R", "TLegA_R", "TArmA_L", "TArmB_L", "TArmB_R", "TArmA_R"):
                for s, v in segs.items():
                    if s != "1":
                        bones.append(dict(name=f"{t}_{s}", **off(v)))
        bodies.append({"name": k, "limbScale": b["limbScale"], "limbWidth": b["limbWidth"], "headScale": b["headScale"], "torso": b["torso"], "bones": bones})
    eyes = [dict(name=f"{h}.{s}", **off(v)) for h, d in EYES.items() for s, v in d.items()]
    manifest = {"ppu": gp.PPU, "scale": gp.SCALE, "artUnit": unit,
                "sprites": [dict(name=k, **v) for k, v in sorted(sprites.items())],
                "bodies": bodies, "eyes": eyes,
                "beastEyes": [dict(name=f"eye{i + 1}", **off(v)) for i, v in enumerate(BEAST_EYES)],
                "beastMouths": [dict(name=f"mouth{i + 1}", **off(v)) for i, v in enumerate(BEAST_MOUTHS)],
                "bossBeastEyes": [dict(name=f"eye{i + 1}", **off(v)) for i, v in enumerate(boss_parts.BOSS_BEAST_EYES)],
                "bossBeastMouths": [dict(name=f"mouth{i + 1}", **off(v)) for i, v in enumerate(boss_parts.BOSS_BEAST_MOUTHS)]}
    with open(manifest_path, "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=1, sort_keys=True)
    print("wrote", len(todo), "sprites (", len(sprites), "in manifest ) + parts.json")


if __name__ == "__main__":
    main()
