"""LEV-65 misc art: the single-variant crafting and merchant items, the ammo boxes, the projectiles, the effect
flipbooks (smoke, flamethrower burst, explosion) and the u-boat cart and merchant caravan props.

Registered through generate_item_parts (imported as g): item() for the products and ammo boxes (build() scales them
to product size, pivot bottom centre), sprite() for proj_* / fx_* / prop_* (drawn as is, pivot at 0,0).
Colours of the products mirror GameConfig.cs (CraftItems, MerchantItems)."""
import math
import generate_item_parts as g

P, slab, line, path, ell, dot, flat, shade = g.P, g.slab, g.line, g.path, g.ell, g.dot, g.flat, g.shade
INK, RIM, WHITE = g.INK, g.RIM, g.WHITE


def C(r, gg, b):
    """A GameConfig Color(r, g, b) as hex."""
    return "#%02x%02x%02x" % (round(r * 255), round(gg * 255), round(b * 255))


def sw(w):
    return f'stroke-width="{w * g.K:.2f}"'


def wire(d, col, w=4.0, ink=8.0):
    """A cord, tube or wire: an ink stroke with a coloured core."""
    return line(d, ink, 1, INK) + line(d, w, 1, col)


def box(x0, x1, y0, y1, dx, dy, front, top=None, side=None):
    """A box in an oblique view: front face x0..x1 / y0 (top) .. y1 (bottom), back face offset by dx, dy."""
    top = top or shade(front, 1.18)
    side = side or shade(front, 0.7)
    s = [(x1, y1), (x1 + dx, y1 + dy), (x1 + dx, y0 + dy), (x1, y0)]
    return (P(s, side) + slab(s, 0.3) + P([(x0, y0), (x1, y0), (x1 + dx, y0 + dy), (x0 + dx, y0 + dy)], top)
            + P([(x0, y0), (x1, y0), (x1, y1), (x0, y1)], front))


def rot(pts_, a, cx=0.0, cy=0.0):
    c, s = math.cos(math.radians(a)), math.sin(math.radians(a))
    return [(cx + (x - cx) * c - (y - cy) * s, cy + (x - cx) * s + (y - cy) * c) for x, y in pts_]


def noise(i, seed):
    v = math.sin((i + 1) * 12.9898 + seed * 78.233) * 43758.5453
    return v - math.floor(v)


def jag(cx, cy, r, n=12, amp=0.14, seed=0, sy=1.0):
    """A jagged ink-style circle (deterministic)."""
    o = []
    for i in range(n):
        a = 2 * math.pi * i / n + seed * 0.37
        k = (1 + amp * (2 * noise(i, seed) - 1)) * (1.0 if i % 2 == 0 else 0.9)
        o.append((cx + r * k * math.cos(a), cy + r * k * math.sin(a) * sy))
    return o


def blob(shapes, fill, w=g.SW, op=1.0):
    """A union of polygons sealed in one ink outline: the ink layer first, then the fills over it."""
    ink = "".join(P(p, INK, w) for p in shapes)
    body = "".join(flat(p, fill) for p in shapes)
    o = ink + body
    return o if op >= 1 else f'<g opacity="{op}">{o}</g>'


def scale_pts(p, k, cx, cy, dx=0.0, dy=0.0):
    return [(cx + (x - cx) * k + dx, cy + (y - cy) * k + dy) for x, y in p]


# ------------------------------------------------------------------ crafting items (GameConfig.CraftItems)
@g.item("ToteBag", "Product", icon_angle=-8)
def totebag():
    # Gear Revision D7b: the rigid arch over a square body with a round badge read as a padlock. Now a slouched canvas
    # bag wider than it is tall, two soft strap handles splayed apart and the store logo off-centre.
    c = C(0.75, 0.68, 0.5)
    o = wire("M6,-46 C14,-80 44,-74 30,-48", shade(c, 0.7), 5, 10)                           # back strap, splayed right
    o += path("M-42,0 Q-47,-22 -38,-46 Q-20,-40 0,-44 Q20,-48 38,-48 Q47,-24 42,0 Q0,5 -42,0 Z", c)   # slouched body
    o += path("M-38,-46 Q-20,-40 0,-44 Q20,-48 38,-48 L37,-41 Q20,-41 0,-37 Q-20,-33 -37,-39 Z", shade(c, 0.82), 3.5)   # hem
    o += line("M-30,-6 Q-24,-22 -30,-34 M26,-4 Q32,-18 28,-30 M-4,-2 Q-2,-14 -8,-24", 2.5, 0.55)   # slouch creases
    o += wire("M-30,-40 C-44,-72 -16,-84 -6,-42", c, 5, 10)                                  # front strap, splayed left
    o += ell(17, -17, 11, 10, "#3f6e3a", 4)                                                 # store logo, off-centre
    o += path("M11,-12 Q10,-22 21,-25 Q23,-15 11,-12 Z", "#cfe6a8", 2.5) + line("M11,-12 L19,-21", 2, 1, "#3f6e3a")
    o += slab([(22, -46), (38, -48), (46, -24), (42, 0), (26, 2), (30, -24)], 0.28)
    o += line("M-38,-38 Q-44,-20 -39,-4", 3, 0.85, RIM)
    return o, (-50, -89, 50, 6)


@g.item("ClothStrips", "Product", icon_angle=-10)
def clothstrips():
    # Gear Revision D17: the folded stack read as paper. Now a rolled bandage lying on its side, its spiral end toward
    # the camera, a red stripe round it and a loose strip unrolling across the ground to a frayed end.
    c = C(0.85, 0.8, 0.65)
    o = P([(-8, -2), (6, -2), (34, 1), (40, -2), (38, 2), (44, 3), (39, 6), (43, 9), (30, 8), (-4, 6)], shade(c, 0.92), 4)   # loose strip
    o += line("M36,1 L41,4 M35,5 L40,8", 2, 0.7)                                                   # frays
    o += P([(-20, -42), (26, -42), (26, 0), (-20, 0)], c)                                          # the roll
    o += ell(26, -21, 9, 21, shade(c, 0.82), 5)                                                    # far end
    o += flat([(2, -42), (12, -42), (12, 0), (2, 0)], "#b8402e")                                   # red stripe
    o += line("M2,-42 L2,0 M12,-42 L12,0", 2.5, 0.8)
    o += slab([(6, -14), (26, -14), (26, 0), (6, 0)], 0.3)
    o += ell(-20, -21, 13, 21, shade(c, 1.12), 5)                                                  # near end, the spiral
    o += path("M-20,-21 Q-14,-24 -16,-30 Q-20,-36 -26,-28 Q-30,-18 -22,-10 Q-12,-6 -10,-20 Q-9,-34 -20,-38", "none", 2.5)
    o += line("M-31,-30 L-30,-12", 3, 0.85, RIM)
    return o, (-38, -48, 50, 12)


@g.item("Whetstone", "Product", icon_angle=-14)
def whetstone():
    # Gear Revision D17: the layered stone on a wooden base read as a black book. Now one grey bar with a lit top face,
    # grit hatching on its sides and bright sharpening scratches.
    c = C(0.45, 0.45, 0.5)
    o = box(-40, 24, -18, 0, 24, -22, c, shade(c, 1.6), shade(c, 0.78))
    for x0 in range(-34, 20, 8):                                                                 # grit hatching
        o += line(f"M{x0},-4 L{x0 + 5},-14", 2, 0.45)
    for x, y in ((-30, -6), (-20, -12), (-10, -5), (2, -11), (14, -6)):
        o += dot(x, y, 1.6, shade(c, 1.5))
    o += line("M-28,-24 L4,-30 M-12,-28 L20,-34", 2.2, 0.9, WHITE)                               # sharpening scratches
    o += line("M-37,-15 L-37,-4", 3, 0.85, RIM)
    return o, (-46, -46, 54, 4)


def razorblade(cx, cy, a, c):
    b = [(-26, -10), (-23, -13), (23, -13), (26, -10), (26, 10), (23, 13), (-23, 13), (-26, 10)]
    s = [(-15, -2), (-6, -2), (-6, -5), (6, -5), (6, -2), (15, -2), (15, 2), (6, 2), (6, 5), (-6, 5), (-6, 2), (-15, 2)]
    t = lambda p: [(cx + x, cy + y) for x, y in rot(p, a)]
    o = P(t(b), c, 5) + P(t(s), "#2a2a30", 2)
    e1, e2 = t([(-22, -9), (22, -9)]), t([(-22, 9), (22, 9)])
    o += line(f"M{e1[0][0]:.1f},{e1[0][1]:.1f} L{e1[1][0]:.1f},{e1[1][1]:.1f}", 2, 0.9, WHITE)
    o += line(f"M{e2[0][0]:.1f},{e2[0][1]:.1f} L{e2[1][0]:.1f},{e2[1][1]:.1f}", 2, 0.5)
    return o


@g.item("RazorBlades", "Product", icon_angle=-6)
def razorblades():
    c = C(0.8, 0.82, 0.86)
    o = razorblade(-15, -44, -24, c) + razorblade(15, -44, 24, c) + razorblade(0, -52, 0, c)
    o += box(-26, 26, -30, 0, 12, -10, "#2a5aa8")                                             # dispenser pack
    o += P([(-26, -20), (26, -12), (26, -4), (-26, -12)], WHITE, 3)                           # white stripe
    o += line("M-24,-26 L-24,-4", 3, 0.85, RIM)
    return o, (-48, -70, 48, 4)


@g.item("BarbedWire", "Product", icon_angle=-10)
def barbedwire():
    c = C(0.5, 0.45, 0.4)
    wood = "#8a5a32"
    o = ell(30, -34, 11, 34, shade(wood, 0.7))                                               # far flange
    o += P([(-28, -60), (30, -60), (30, -8), (-28, -8)], c)                                  # the wound wire
    for i in range(7):
        x = -26 + i * 9
        o += line(f"M{x},-58 L{x + 7},-10", 2.5, 0.7) + line(f"M{x + 3},-58 L{x + 9},-12", 1.6, 0.8, shade(c, 1.5))
    for x in (-20, -6, 8, 22):                                                               # barbs on the coil
        o += line(f"M{x - 4},-66 L{x + 4},-56 M{x + 4},-66 L{x - 4},-56", 3, 1)
    o += slab([(12, -60), (30, -60), (30, -8), (12, -8)], 0.3)
    o += ell(-30, -34, 11, 34, wood) + ell(-30, -34, 4, 8, INK, 2)                            # near flange + hole
    # the loose end trailing over the ground, with barbs
    o += wire("M30,-14 Q46,-6 40,2 Q30,6 16,2", shade(c, 1.35), 3.5, 7)
    for x, y in ((44, -6), (26, 4)):
        o += line(f"M{x - 4},{y - 4} L{x + 4},{y + 4} M{x + 4},{y - 4} L{x - 4},{y + 4}", 3, 1)
    o += line("M-38,-56 L-38,-14", 3, 0.85, RIM)
    return o, (-46, -72, 54, 10)


@g.item("DuctTape", "Product", icon_angle=-12)
def ducttape():
    c = C(0.6, 0.62, 0.65)
    o = path("M-38,-30 L-38,-14 A38,15 0 0 0 38,-14 L38,-30 Z", shade(c, 0.85))              # side of the roll
    o += slab([(14, -28), (38, -30), (38, -14), (20, -2)], 0.35)
    o += ell(0, -30, 38, 15, shade(c, 1.2))                                                  # top face
    o += f'<ellipse cx="0" cy="-30" rx="29" ry="11.4" fill="none" stroke="{INK}" {sw(1.8)} opacity="0.55"/>'
    o += ell(0, -30, 19, 7.5, "#b89a6a", 4) + ell(0, -30, 14, 5.4, "#2a2520", 2.5)            # cardboard core
    # the torn tail hanging off the front onto the ground
    o += P([(12, -16), (28, -18), (34, 2), (30, -1), (27, 3), (23, 0), (18, 4)], shade(c, 1.05), 4)
    o += line("M-35,-26 L-35,-14", 3, 0.85, RIM) + line("M-22,-36 Q-10,-41 4,-42", 2.5, 0.9, WHITE)
    return o, (-45, -50, 45, 9)


MOLOTOV = g.sym([(16, 0), (17, -36), (14, -48), (6, -56), (6, -74)])


@g.item("Molotov", "Product", icon_angle=14)
def molotov():
    # A squat green bottle full of orange fuel (the colour block), a red rag knotted round the neck with its tail
    # hanging down the side and a twist stuffed in the neck, burning. (VodkaFirebomb: clear tall bottle, navy label.)
    c = C(0.85, 0.5, 0.2)
    rag = "#a8261c"
    o = P(MOLOTOV, "#5e7a54")
    o += P([(-13, -4), (13, -4), (14, -34), (-14, -34)], c, 3)                               # fuel
    o += line("M-10,-30 L10,-30", 2, 0.8, shade(c, 1.4))
    o += slab([(6, 0), (16, 0), (17, -36), (14, -48), (6, -56), (6, -74), (3, -74), (9, -40)], 0.3)
    o += P([(-8, -64), (8, -64), (9, -56), (-9, -56)], rag, 3.5)                               # knot round the neck
    o += P([(-8, -60), (-14, -54), (-20, -36), (-16, -22), (-12, -34), (-6, -52)], rag, 3.5)   # tail down the side
    o += line("M-16,-46 L-11,-44 M-18,-36 L-13,-34", 1.8, 0.8, "#e8d8b0")
    o += P([(-5, -74), (5, -74), (8, -82), (2, -88), (-3, -84), (-8, -86)], rag, 3.5)          # twist in the neck
    o += path("M-14,-86 Q-20,-102 -10,-114 Q-9,-104 -3,-106 Q-4,-120 6,-130 Q6,-116 14,-112 Q22,-100 12,-86 Z", "#f07a1a", 4)
    o += path("M-7,-88 Q-9,-98 -3,-104 Q0,-98 4,-102 Q10,-96 6,-88 Z", "#ffd23a", 2.5)
    o += line("M-11,-42 L-11,-6", 3, 0.9, "#dfe8c8") + line("M-14,-44 L-14,-4", 2.5, 0.75, RIM)
    return o, (-26, -134, 26, 4)


def crescent(cx, cy, R, a0, a1, t, n=14):
    """A banana: a tapered arc of the circle (cx, cy, R) from angle a0 to a1 (degrees, svg y down)."""
    outer, inner = [], []
    for i in range(n + 1):
        s = i / n
        a = math.radians(a0 + (a1 - a0) * s)
        w = t * max(0.22, math.sin(math.pi * s) ** 0.6)
        outer.append((cx + (R + w) * math.cos(a), cy + (R + w) * math.sin(a)))
        inner.append((cx + (R - w * 0.6) * math.cos(a), cy + (R - w * 0.6) * math.sin(a)))
    return outer + inner[::-1], outer, inner


@g.item("Banana", "Product", icon_angle=-10)
def banana():
    c = C(1.0, 0.88, 0.3)
    o = ""
    R, t = 48, 11
    ends = []
    for i, (dy, da, col) in enumerate(((-24, 8, shade(c, 0.8)), (-12, 4, shade(c, 0.9)), (0, 0, c))):
        cy = -R - t + dy
        poly, outer, inner = crescent(0, cy, R, 32 + da, 150 + da, t)
        o += P(poly, col, 6)
        o += line("M" + " L".join(f"{x:.1f},{y:.1f}" for x, y in outer[3:-3]), 2.5, 0.7, shade(c, 1.4)) if i == 2 else ""
        tip = outer[-1]
        o += dot(tip[0], tip[1], 4.5, "#3a2a14")                                               # dark tip
        ends.append(outer[0])
    for x, y in ends:                                                                           # stems to the crown
        o += wire(f"M{x:.1f},{y:.1f} L52,-60", "#8a7a2a", 4.5, 9)
    o += P([(46, -66), (58, -64), (56, -54), (46, -56)], "#5a4a1a", 4)
    o += slab([(10, -8), (30, -16), (40, -26), (24, -12)], 0.35, False)
    o += line("M-36,-28 Q-30,-14 -16,-8", 3, 0.85, RIM)
    return o, (-60, -72, 62, 4)


@g.item("BananaPeel", "Product", icon_angle=-8)
def bananapeel():
    c = C(0.95, 0.85, 0.25)
    cx, cy = 0, -26
    o = ""
    for a, L in ((265, 36), (190, 50), (345, 50), (125, 46), (55, 46)):   # back flap first, front flaps last
        ar = math.radians(a)
        ux, uy = math.cos(ar), math.sin(ar) * 0.5
        px, py = -math.sin(ar), math.cos(ar) * 0.5
        n = math.hypot(px, py)
        px, py = px / n, py / n
        pt = lambda s, w: (cx + ux * L * s + px * w, cy + uy * L * s + py * w)
        o += P([pt(0, -10), pt(0.5, -15), pt(0.85, -9), pt(1.0, 0), pt(0.85, 9), pt(0.5, 15), pt(0, 10)], c, 4.5)
        o += flat([pt(0.15, -2), pt(0.5, -3.5), pt(0.75, -1.5), pt(0.75, 1.5), pt(0.5, 3.5), pt(0.15, 2)], "#f6eec4")   # pale inside
        o += P([pt(0.85, -9), pt(1.0, 0), pt(0.85, 9)], "#5a3a14", 2.5)                                    # brown tip
    o += P([(-12, -22), (-7, -50), (7, -50), (12, -22)], c, 5)                                # the stub still standing
    o += P([(-4, -50), (4, -50), (3, -60), (-3, -60)], "#5a4a1a", 3)
    o += slab([(3, -22), (12, -22), (7, -50), (3, -50)], 0.3, False)
    return o, (-60, -64, 60, 6)


# ------------------------------------------------------------------ merchant items (GameConfig.MerchantItems)
@g.item("AdrenalineShot", "Product", icon_angle=-35)
def adrenaline():
    c = C(0.9, 0.2, 0.3)
    y = -14
    o = P([(-50, y - 3), (-30, y - 3), (-30, y + 3), (-50, y + 3)], "#c8ccd4", 3)              # plunger rod
    o += P([(-56, y - 11), (-50, y - 11), (-50, y + 11), (-56, y + 11)], "#2a2a30", 4)          # thumb pad
    o += P([(-30, y - 10), (26, y - 10), (26, y + 10), (-30, y + 10)], "#dfeaf0")              # glass barrel
    o += P([(-24, y - 10), (20, y - 10), (20, y + 10), (-24, y + 10)], c, 4)                   # the dose
    o += line(f"M-14,{y - 10} L-14,{y - 4} M-4,{y - 10} L-4,{y - 4} M6,{y - 10} L6,{y - 4}", 2.5, 0.9)
    o += P([(-34, y - 14), (-29, y - 14), (-29, y + 14), (-34, y + 14)], "#2a2a30", 3.5)        # finger flange
    o += P([(26, y - 6), (34, y - 6), (34, y + 6), (26, y + 6)], "#ffd23a", 3.5)                # hub
    o += line(f"M34,{y} L60,{y}", 5, 1) + line(f"M35,{y} L58,{y}", 2, 1, "#d8dce4")            # needle
    o += line(f"M-20,{y - 6} L16,{y - 6}", 2.5, 0.9, WHITE)
    o += slab([(-30, y + 3), (26, y + 3), (26, y + 10), (-30, y + 10)], 0.3, False)
    return o, (-60, -32, 64, 4)


@g.item("MedKit", "Product", icon_angle=-10)
def medkit():
    c = C(0.95, 0.95, 0.95)
    o = wire("M-10,-50 L-10,-64 L16,-64 L16,-52", "#3a3a40", 5, 10)                            # handle
    o += box(-38, 30, -46, 0, 18, -12, c, "#ffffff", "#b4b4b8")
    o += P([(-38, -46), (30, -46), (30, -38), (-38, -38)], shade(c, 0.85), 3)                   # lid seam
    o += P([(-10, -36), (2, -36), (2, -28), (10, -28), (10, -16), (2, -16), (2, -8), (-10, -8),   # red cross
            (-10, -16), (-18, -16), (-18, -28), (-10, -28)], "#c8281e", 4)
    o += P([(-30, -44), (-24, -44), (-24, -36), (-30, -36)], "#3a3a40", 2.5) + P([(16, -44), (22, -44), (22, -36), (16, -36)], "#3a3a40", 2.5)
    o += line("M-35,-34 L-35,-4", 3, 0.85, RIM)
    return o, (-44, -70, 54, 4)


@g.item("NapalmJar", "Product", icon_angle=12)
def napalmjar():
    c = C(0.95, 0.45, 0.1)
    o = path("M-26,-64 L-26,-6 Q-26,0 -20,0 L20,0 Q26,0 26,-6 L26,-64 Z", "#d8e4e0")           # glass
    o += P([(-22, -4), (22, -4), (22, -54), (14, -57), (6, -53), (-4, -58), (-14, -54), (-22, -56)], c, 3)   # gel
    o += dot(-8, -50, 2.5, shade(c, 1.4)) + dot(10, -46, 2, shade(c, 1.4))
    o += P([(-26, -40), (26, -40), (26, -18), (-26, -18)], "#e8c23a", 4)                       # hazard label
    o += P([(-1, -37), (-9, -26), (-6, -21), (6, -21), (9, -27), (4, -32), (3, -26)], INK, 1.5)  # flame glyph
    o += P([(-24, -64), (24, -64), (24, -78), (-24, -78)], "#4a4a3a", 5)                        # screw lid
    o += line("M-24,-71 L24,-71", 2, 0.8, "#8a8a70")
    o += slab([(10, 0), (26, 0), (26, -64), (14, -64)], 0.3)
    o += line("M-20,-58 L-20,-44 M-20,-14 L-20,-6", 3, 0.9, WHITE) + line("M-23,-60 L-23,-4", 2.5, 0.75, RIM)
    return o, (-31, -82, 31, 4)


# ------------------------------------------------------------------ ammo boxes (Ammo<Kind>, see ItemCatalog.AmmoId)
BRASS, COPPER, STEELC = "#d8a83a", "#c0703a", "#a8aeb8"


@g.item("AmmoPistol", "Ammo", icon_angle=-10)
def ammo_pistol():
    # A small red cardboard box of 9mm rounds, lid flipped open, brass and copper tips in rows.
    red = "#8a2a1e"
    o = P([(-22, -40), (42, -40), (46, -66), (-18, -66)], shade(red, 1.2))                     # open lid
    o += box(-34, 30, -30, 0, 12, -10, red)
    o += flat([(-29, -32), (29, -32), (37, -39), (-21, -39)], "#1e1410")                        # inside
    for r_, (y, dx) in enumerate(((-38, 4), (-33, 0))):
        for i in range(6):
            x = -24 + i * 10 + dx
            o += ell(x, y, 4.2, 3, BRASS, 2) + dot(x, y - 0.6, 2, COPPER)
    o += P([(-28, -24), (24, -24), (24, -8), (-28, -8)], "#efe3c8", 3.5)                        # label band
    o += P([(-20, -19), (4, -19), (12, -16), (4, -13), (-20, -13)], BRASS, 2.5)                 # a round on the label
    o += line("M-32,-28 L-32,-3", 3, 0.85, RIM)
    return o, (-40, -71, 52, 4)


@g.item("AmmoRifle", "Ammo", icon_angle=-10)
def ammo_rifle():
    # An olive military ammo can with a folding handle, and two long rifle cartridges leaning on it.
    olive = "#4a5a2e"
    o = box(-40, 24, -44, 0, 14, -10, olive)
    o += P([(-40, -44), (24, -44), (24, -36), (-40, -36)], shade(olive, 0.8), 3.5)               # lid lip
    o += wire("M-20,-50 L-20,-56 L10,-56 L10,-50", "#2a2e20", 4, 9)                              # handle
    o += P([(18, -40), (24, -40), (24, -26), (18, -26)], "#2a2e20", 3)                          # latch
    o += P([(-34, -24), (10, -24), (10, -16), (-34, -16)], "#d8c23a", 3)                        # stencil band
    for x0 in (22, 32):                                                                          # leaning cartridges
        cart = [(x0, 0), (x0 + 8, 0), (x0 + 12, -30), (x0 + 10, -34), (x0 + 11, -44), (x0 + 7, -44), (x0 + 5, -34), (x0 + 2, -30)]
        o += P(cart, BRASS, 3.5) + P([(x0 + 7, -44), (x0 + 11, -44), (x0 + 10, -54), (x0 + 9, -54)], COPPER, 3)
    o += line("M-37,-32 L-37,-4", 3, 0.85, RIM)
    return o, (-46, -62, 50, 4)


@g.item("AmmoShells", "Ammo", icon_angle=-10)
def ammo_shells():
    # A green box of red shotgun shells standing in rows, one lying in front showing its brass head.
    grn = "#2a5a3a"
    red, crimp = "#b8281e", "#7a1410"
    o = box(-36, 28, -26, 0, 16, -12, grn)
    for row, (yb, dx) in enumerate(((-32, 6), (-24, 0))):
        for i in range(5):
            x = -30 + i * 12 + dx
            o += P([(x, yb), (x + 10, yb), (x + 10, yb - 24), (x, yb - 24)], red if row else shade(red, 0.85), 3)
            o += ell(x + 5, yb - 24, 5, 2.4, crimp, 2.5)
    o += P([(-36, -26), (28, -26), (28, 0), (-36, 0)], grn)                                      # front face again
    o += P([(-30, -20), (2, -20), (2, -6), (-30, -6)], "#e8c23a", 3)                             # label
    o += P([(10, -12), (42, -12), (42, 0), (10, 0)], red, 3.5) + P([(4, -12), (12, -12), (12, 0), (4, 0)], BRASS, 3.5)
    o += line("M-33,-22 L-33,-3", 3, 0.85, RIM)
    return o, (-42, -66, 48, 4)


@g.item("AmmoRockets", "Ammo", icon_angle=-10)
def ammo_rockets():
    # An open olive crate with two rocket warheads standing in it.
    crate = "#5a6a3a"
    o = box(-40, 30, -30, 0, 16, -12, crate)
    for x in (-18, 10):
        b = -34
        cone = [(x - 10, b), (x - 10, b - 18), (x - 5, b - 32), (x, b - 38), (x + 5, b - 32), (x + 10, b - 18), (x + 10, b)]
        o += P(cone, "#3e4a2a") + P([(x - 10, b - 14), (x + 10, b - 14), (x + 10, b - 20), (x - 10, b - 20)], "#c8281e", 3)
        o += line(f"M{x - 6},{b - 4} L{x - 6},{b - 26}", 2.5, 0.85, RIM)
    o += P([(-40, -30), (30, -30), (30, 0), (-40, 0)], crate)
    o += line("M-40,-15 L30,-15", 3, 0.8) + P([(-28, -26), (18, -26), (18, -19), (-28, -19)], "#e8c23a", 3)
    o += line("M-36,-27 L-36,-4", 3, 0.85, RIM)
    return o, (-46, -78, 52, 4)


@g.item("AmmoFuel", "Ammo", icon_angle=-10)
def ammo_fuel():
    # A red jerry can: three-bar handle, spout cap, the embossed X.
    red = "#b0281e"
    o = P([(24, -4), (36, -12), (36, -74), (24, -66)], shade(red, 0.68)) + slab([(24, -4), (36, -12), (36, -74), (24, -66)], 0.3)
    o += P([(-24, -66), (24, -66), (36, -74), (-12, -74)], shade(red, 1.15))
    o += P([(-28, -60), (-22, -66), (24, -66), (24, -4), (20, 0), (-24, 0), (-28, -4)], red)
    o += line("M-20,-56 L16,-10 M16,-56 L-20,-10", 4, 0.75, shade(red, 0.6))                    # embossed X
    o += line("M-21,-57 L15,-11", 1.6, 0.6, shade(red, 1.4))
    o += P([(-6, -70), (26, -70), (26, -88), (-6, -88)], red, 5)                                 # handle block
    for x in (-2, 8, 18):
        o += flat([(x, -74), (x + 6, -74), (x + 6, -84), (x, -84)], INK)
    o += P([(-26, -70), (-14, -78), (-20, -88), (-30, -80)], "#3a3a40", 4)                       # spout cap
    o += line("M-25,-54 L-25,-6", 3, 0.85, RIM)
    return o, (-36, -94, 42, 4)


@g.item("AmmoArrows", "Ammo", icon_angle=-6)
def ammo_arrows():
    # A leather quiver leaning right, arrow shafts with red and cream fletching out of its mouth.
    leather = "#6a3a1e"
    o = ""
    for i in range(4):
        x0, x1 = 2 + i * 6, 14 + i * 8
        o += wire(f"M{x0},-60 L{x1},-104", "#c8a070", 3, 7)
        col = "#c8281e" if i % 2 == 0 else "#efe3c8"
        o += P([(x1 - 2, -102), (x1 - 9, -94), (x1 - 6, -82), (x1 - 3, -90)], col, 3)
        o += P([(x1 + 1, -102), (x1 + 7, -95), (x1 + 5, -83), (x1 + 1, -90)], col, 3)
    o += P([(-18, 0), (8, 0), (30, -62), (0, -68)], leather)
    o += P([(-1, -68), (30, -62), (28, -54), (-3, -59)], shade(leather, 1.3), 4)                 # mouth band
    o += P([(-10, -34), (16, -30), (14, -24), (-12, -28)], shade(leather, 1.3), 3.5)             # strap
    o += slab([(0, 0), (8, 0), (30, -62), (20, -64)], 0.35)
    o += line("M-14,-6 L-2,-56", 3, 0.85, RIM)
    return o, (-24, -110, 50, 4)


@g.item("AmmoBolts", "Ammo", icon_angle=-20)
def ammo_bolts():
    # Three short, heavy crossbow bolts tied in a bundle with two leather straps.
    o = ""
    for x0, y in ((4, -32), (-6, -21), (2, -10)):
        o += P([(x0 - 40, y - 2), (x0 - 36, y - 11), (x0 - 20, y - 10), (x0 - 18, y - 2)], "#c8281e", 3)    # vanes
        o += P([(x0 - 38, y - 4.5), (x0 + 22, y - 4.5), (x0 + 22, y + 4.5), (x0 - 38, y + 4.5)], "#7a5a32", 3.5)
        o += P([(x0 + 20, y - 8), (x0 + 42, y), (x0 + 20, y + 8), (x0 + 24, y)], STEELC, 3.5)
    for x in (-20, 8):
        o += P([(x, -40), (x + 10, -40), (x + 10, -3), (x, -3)], "#4a2a14", 4)
        o += line(f"M{x + 2},-36 L{x + 2},-6", 2, 0.85, RIM)
    return o, (-52, -48, 50, 4)


@g.item("AmmoKnives", "Ammo", icon_angle=-6)
def ammo_knives():
    # A leather knife roll band with four throwing knives standing in its pockets.
    leather = "#5a3420"
    o = ""
    for i, x in enumerate((-24, -8, 8, 24)):
        b = [(x - 6, -26), (x - 7, -50), (x, -74 + (i % 2) * 6), (x + 7, -50), (x + 6, -26)]
        o += P(b, "#c4c8d0", 4) + line(f"M{x},-30 L{x},{-66 + (i % 2) * 6}", 2, 0.6) + line(f"M{x - 3},-32 L{x - 4},-52", 2, 0.9, WHITE)
    o += P([(-36, -30), (36, -30), (38, 0), (-38, 0)], leather)                                  # the roll
    for x in (-16, 0, 16):
        o += line(f"M{x},-28 L{x},-2", 2.5, 0.8)                                                 # pocket stitching
    o += P([(-38, -18), (38, -18), (38, -12), (-38, -12)], shade(leather, 1.4), 3)               # tie
    o += P([(36, -18), (48, -10), (44, -4), (36, -12)], shade(leather, 1.4), 3)
    o += slab([(18, 0), (38, 0), (36, -30), (20, -30)], 0.3)
    o += line("M-34,-26 L-36,-4", 3, 0.85, RIM)
    return o, (-44, -78, 52, 4)


@g.item("AmmoAvocados", "Ammo", icon_angle=-8)
def ammo_avocados():
    # A slatted fruit crate of dark, rotten avocados, one cut open, a stink line over it.
    wood, avo = "#b08a5a", "#3c4d1a"
    o = box(-38, 30, -24, 0, 16, -12, wood)
    for x, y, a in ((-20, -34, -20), (12, -38, 15), (-2, -42, 0)):
        o += P([(x + px, y + py) for px, py in rot(jag(0, 0, 14, 10, 0.05, 3, 1.25), a)], avo, 5)
        o += dot(x - 3, y + 4, 2.5, "#5a3a1a") + dot(x + 5, y - 3, 2, "#5a3a1a")
    o += ell(22, -26, 12, 9, "#d8d070", 4) + ell(22, -26, 5, 5, "#6a3a1a", 3)                     # the cut half
    o += P([(-38, -24), (30, -24), (30, 0), (-38, 0)], wood)
    o += line("M-38,-12 L30,-12", 3, 0.9) + line("M-28,-24 L-28,0 M20,-24 L20,0", 2.5, 0.6)
    o += line("M-8,-60 Q-14,-66 -8,-72 Q-2,-78 -8,-84 M8,-58 Q2,-64 8,-70 Q14,-76 8,-82", 3, 0.9, "#9ab03a")
    o += line("M-35,-21 L-35,-4", 3, 0.85, RIM)
    return o, (-44, -88, 50, 4)


# ------------------------------------------------------------------ projectiles (proj_<Style>, +x, pivot centre)
def proj(style):
    return g.sprite("proj_" + style, "proj", style, halo="halo")


@proj("Bullet")
def proj_bullet():   # ~70 units: a tracer streak behind a brass round
    o = P([(-34, 0), (12, -4.5), (12, 4.5)], "#ffe9a0", 3)
    o += flat([(-20, 0), (12, -2), (12, 2)], WHITE)
    o += P([(10, -5), (24, -5), (34, 0), (24, 5), (10, 5)], BRASS, 3.5) + P([(24, -5), (34, 0), (24, 5)], COPPER, 3)
    return o, (-38, -8, 37, 8)


@proj("Pellet")
def proj_pellet():   # ~36 units
    o = P([(-18, 0), (8, -3.5), (8, 3.5)], "#ffe9a0", 3)
    o += ell(10, 0, 6.5, 6.5, "#a8a8a0", 3.5) + dot(8, -2, 1.8, WHITE)
    return o, (-21, -9, 20, 9)


@proj("Arrow")
def proj_arrow():    # ~160 units
    o = P([(-76, -2.5), (60, -2.5), (60, 2.5), (-76, 2.5)], "#9a6a3a", 3)
    o += P([(-80, -2), (-74, -12), (-52, -10), (-48, -2)], "#c8281e", 3) + P([(-80, 2), (-74, 12), (-52, 10), (-48, 2)], "#efe3c8", 3)
    o += P([(56, -8), (80, 0), (56, 8), (60, 0)], STEELC, 3.5)
    return o, (-84, -16, 84, 16)


@proj("Bolt")
def proj_bolt():     # ~100 units
    o = P([(-46, -3.5), (32, -3.5), (32, 3.5), (-46, 3.5)], "#5a3e22", 3.5)
    # LEV-89: fletching in dark tan (was #2a2420, within the ink tolerance), so the bolt keeps margin over its 15 % colour
    o += P([(-50, -2), (-46, -12), (-30, -10), (-28, -2)], "#7a6446", 3) + P([(-50, 2), (-46, 12), (-30, 10), (-28, 2)], "#7a6446", 3)
    o += P([(28, -9), (52, 0), (28, 9), (32, 0)], STEELC, 4)
    o += line("M-40,-1 L28,-1", 1.6, 0.7, RIM)
    return o, (-54, -16, 56, 16)


@proj("Rocket")
def proj_rocket():   # ~120 units with the exhaust flame
    o = P([(-30, -8), (-44, -12), (-52, -6), (-62, -9), (-56, 0), (-64, 7), (-50, 6), (-42, 12), (-30, 8)], "#f07a1a", 3.5)
    o += flat([(-32, -4), (-44, -5), (-50, 0), (-44, 5), (-32, 4)], "#ffd23a")
    o += P([(-34, -7), (-28, -7), (-28, 7), (-34, 7)], "#2a2a2e", 3)                              # nozzle
    o += P([(-28, -10), (-38, -22), (-26, -22), (-14, -10)], "#3a4a2a", 3.5)                      # fins
    o += P([(-28, 10), (-38, 22), (-26, 22), (-14, 10)], "#3a4a2a", 3.5)
    o += P([(-28, -10), (40, -10), (40, 10), (-28, 10)], "#4c6138")                               # body
    o += P([(40, -10), (52, -6), (60, 0), (52, 6), (40, 10)], "#3a4a2a", 4.5)                     # warhead
    o += P([(30, -10), (36, -10), (36, 10), (30, 10)], "#d8c23a", 2.5)                            # band
    o += slab([(-28, 3), (40, 3), (40, 10), (-28, 10)], 0.35, False)
    o += line("M-24,-6 L36,-6", 3, 0.85, RIM)
    return o, (-68, -26, 64, 26)


@proj("Knife")
def proj_knife():    # ~75 units
    o = P([(-2, -6), (20, -6), (36, 0), (20, 6), (-2, 6)], "#c4c8d0", 4)
    o += line("M2,0 L30,0", 2, 0.55) + line("M2,-3 L20,-3", 2, 0.9, WHITE)
    o += P([(-30, -4.5), (-2, -4.5), (-2, 4.5), (-30, 4.5)], "#3a2a20", 4)
    o += line("M-24,-4 L-22,4 M-16,-4 L-14,4 M-8,-4 L-6,4", 2, 0.8, "#8a6a4a")
    o += f'<circle cx="-35" cy="0" r="5" fill="none" stroke="{INK}" {sw(6)}/><circle cx="-35" cy="0" r="5" fill="none" stroke="#c4c8d0" {sw(2.5)}/>'
    return o, (-44, -10, 40, 10)


@proj("Avocado")
def proj_avocado():  # ~68 units
    o = path("M34,0 C34,-12 20,-15 8,-20 C-12,-28 -34,-22 -34,0 C-34,22 -12,28 8,20 C20,15 34,12 34,0 Z", "#3c4d1a")
    o += dot(-12, -8, 4, "#5a3a1a") + dot(4, 10, 3, "#5a3a1a") + dot(-18, 10, 2.5, "#5a3a1a")
    o += slab([(-30, 8), (0, 12), (30, 6), (20, 14), (-12, 24), (-28, 16)], 0.35, False)
    o += line("M-26,-12 Q-14,-22 2,-18", 3, 0.85, RIM)
    o += P([(33, -3), (40, -4), (40, 2), (33, 3)], "#5a3a1a", 3)                                    # stem nub
    return o, (-40, -28, 44, 28)


# ------------------------------------------------------------------ effects (fx_*, pivot centre, no rim)
def puff(circles, base, dark, light, w=g.SW, op=1.0, seed=0):
    shapes = [jag(x, y, r, 12, 0.16, seed + i) for i, (x, y, r) in enumerate(circles)]
    o = "".join(P(p, INK, w) for p in shapes) + "".join(flat(p, base) for p in shapes)
    o += "".join(flat(jag(x + r * 0.12, y + r * 0.16, r * 0.72, 12, 0.16, seed + i + 9), dark) for i, (x, y, r) in enumerate(circles))
    o += "".join(flat(jag(x - r * 0.18, y - r * 0.22, r * 0.42, 10, 0.2, seed + i + 21), light) for i, (x, y, r) in enumerate(circles))
    return o if op >= 1 else f'<g opacity="{op}">{o}</g>'


@g.sprite("fx_smoke", "fx", "Smoke")
def fx_smoke():
    o = puff([(-18, 8, 26), (16, 10, 24), (0, -14, 28), (-28, -10, 16), (26, -12, 17)], "#8c8884", "#6e6a66", "#b6b2aa")
    return o, (-50, -50, 50, 42)


FLAME_BOX = (-74, -112, 74, 58)
FL_RED, FL_ORANGE, FL_YELLOW, FL_HOT = "#d8441a", "#f08a1a", "#ffd23a", "#fff4c0"


def tongue(x, base, w, h, lean=0.0):
    return [(x - w, base), (x - w * 0.55 + lean * 0.3, base - h * 0.55), (x + lean, base - h), (x + w * 0.45 + lean * 0.6, base - h * 0.5),
            (x + w, base)]


def flame(body, tongues, seed=0, core=True):
    """A flame blob: jagged body circles plus tongues, sealed in one ink line, with orange and yellow inner layers."""
    shapes = [jag(x, y, r, 14, 0.2, seed + i) for i, (x, y, r) in enumerate(body)] + [tongue(*t) for t in tongues]
    o = "".join(P(p, INK, g.SW) for p in shapes) + "".join(flat(p, FL_RED) for p in shapes)
    cx = sum(b[0] for b in body) / len(body)
    cy = sum(b[1] for b in body) / len(body) + 8
    o += "".join(flat(scale_pts(p, 0.72, cx, cy), FL_ORANGE) for p in shapes)
    if core:
        o += "".join(flat(scale_pts(p, 0.42, cx, cy), FL_YELLOW) for p in shapes)
        o += flat(jag(cx, cy - 4, min(b[2] for b in body) * 0.3, 10, 0.2, seed + 40), FL_HOT)
    return o


def ember(x, y, r, col=FL_YELLOW):
    return P(jag(x, y, r, 6, 0.25, int(x * 3 + y)), col, 3)


FLAMES = [
    # 0: a small blob lighting up
    lambda: flame([(0, 18, 22), (-10, 24, 14), (12, 24, 14)], [(0, 6, 12, 40, 4)], 1),
    # 1: swelling, tongues reaching up
    lambda: flame([(0, 14, 34), (-22, 26, 20), (22, 24, 20)], [(-16, 0, 14, 56, -6), (6, -4, 16, 80, 6), (24, 4, 10, 48, 8)], 2),
    # 2: the biggest burst
    lambda: flame([(0, 10, 44), (-32, 26, 24), (32, 24, 24), (0, 34, 28)],
                  [(-30, 0, 14, 62, -10), (-8, -10, 18, 100, -4), (16, -6, 16, 86, 10), (36, 6, 12, 54, 10)], 3),
    # 3: flickering: tongues split and a lick breaks away
    lambda: flame([(-4, 14, 40), (-30, 28, 22), (30, 26, 22)],
                  [(-24, 0, 16, 74, 8), (2, -8, 14, 60, -10), (22, -2, 16, 84, -6)], 4)
    + flame([(12, -82, 9)], [(12, -86, 7, 22, 2)], 5, core=False),
    # 4: dying down under a dark smoke cap
    lambda: puff([(-10, -52, 18), (14, -58, 16), (0, -72, 14)], "#4a4440", "#3a3430", "#6a625a", seed=7)
    + flame([(0, 22, 28), (-20, 30, 14), (18, 30, 14)], [(-10, 10, 12, 42, -4), (10, 8, 12, 50, 6)], 6, core=False),
    # 5: burnt out: embers and a last wisp
    lambda: puff([(-6, -40, 12), (8, -52, 9)], "#5a524c", "#4a4440", "#7a726a", seed=8, op=0.85)
    + ember(-22, 30, 6) + ember(4, 36, 7, FL_ORANGE) + ember(24, 26, 5) + ember(-6, 18, 4, FL_RED) + ember(14, 6, 3.5),
]

for _i, _f in enumerate(FLAMES):
    g.sprite(f"fx_flame_{_i}", "fx", "Flame")(lambda f=_f: (f(), FLAME_BOX))

BLAST_BOX = (-118, -118, 118, 118)


def star(cx, cy, n, r0, r1, seed, rot0=0.0):
    o = []
    for i in range(2 * n):
        a = math.pi * i / n + rot0
        r = (r0 if i % 2 == 0 else r1) * (1 + 0.25 * (2 * noise(i, seed) - 1))
        o.append((cx + r * math.cos(a), cy + r * math.sin(a)))
    return o


def ring(n, R, r, seed, skip=(), dr=0.0):
    out = []
    for i in range(n):
        if i in skip:
            continue
        a = 2 * math.pi * i / n + seed * 0.3
        rr = r * (1 + 0.3 * (2 * noise(i, seed) - 1))
        out.append((R * math.cos(a), R * math.sin(a) * 0.92 + dr, rr))
    return out


BLASTS = [
    # 0: white flash
    lambda: P(star(0, 0, 9, 74, 28, 1), "#fffbe8") + P(star(0, 0, 9, 40, 20, 2, 0.3), FL_YELLOW, 4) + flat(jag(0, 0, 14, 10, 0.2, 3), WHITE),
    # 1: the fireball forms, still white hot inside
    lambda: P(star(0, 0, 11, 88, 56, 4), FL_ORANGE) + flat(jag(0, 0, 58, 14, 0.18, 5), FL_YELLOW)
    + flat(jag(0, 0, 32, 12, 0.2, 6), FL_HOT),
    # 2: the full orange fireball, smoke starting at its edge
    lambda: puff(ring(10, 84, 18, 7), "#5a524c", "#463e38", "#7a726a", seed=10)
    + flame([(0, 0, 80), (-40, 30, 40), (40, 30, 40), (0, -40, 44)], [], 11),
    # 3: the fireball sinks into a dark smoke ring
    lambda: puff(ring(12, 82, 26, 8), "#4a4440", "#3a3430", "#6a625a", seed=12)
    + blob([jag(-20, 10, 30, 12, 0.25, 13), jag(18, -6, 26, 12, 0.25, 14), jag(4, 24, 20, 10, 0.25, 15)], FL_RED)
    + "".join(flat(jag(x, y, r, 10, 0.3, s), FL_ORANGE) for x, y, r, s in ((-18, 12, 16, 16), (16, -4, 13, 17))),
    # 4: the ring breaks up
    lambda: puff(ring(10, 90, 22, 9, skip=(2, 6)), "#5a5450", "#46403c", "#7a726a", seed=14)
    + ember(-10, 6, 6, FL_ORANGE) + ember(16, -10, 4.5, FL_RED) + ember(4, 22, 4),
    # 5: last scraps of smoke drifting apart
    lambda: puff(ring(7, 100, 14, 10, skip=(1, 4)), "#6a645e", "#5a5450", "#8a847c", seed=16, op=0.8) + ember(8, 8, 3.5, FL_RED),
]

for _i, _f in enumerate(BLASTS):
    g.sprite(f"fx_blast_{_i}", "fx", "Blast")(lambda f=_f: (f(), BLAST_BOX))


# ------------------------------------------------------------------ props (pivot bottom centre, contact shadow)
CART_STEEL, CART_DARK = C(0.55, 0.57, 0.6), C(0.2, 0.2, 0.22)
CARDBOARD = "#b48c5a"


def caster(x, y):
    """A swivel caster whose wheel touches the ground at y."""
    o = P([(x - 6, y - 34), (x + 6, y - 34), (x + 8, y - 16), (x - 8, y - 16)], CART_STEEL, 4)
    o += ell(x, y - 13, 13, 13, CART_DARK, 5) + dot(x, y - 13, 3.5, "#8a8e98")
    return o


def post(x0, y0, x1, y1, w=9):
    return P([(x0 - w / 2, y0), (x0 + w / 2, y0), (x1 + w / 2, y1), (x1 - w / 2, y1)], CART_STEEL, 4.5)


@g.sprite("prop_UBoatCart", "prop", "UBoatCart", halo="halo", shadow=330)
def prop_uboatcart():
    # From its long side, 3/4 view: the far side sits 30 right / 40 up. Deck at ~0.35 world, end frames to ~1.15-1.35.
    dx, dy = 30, -40
    fx0, fx1 = -165, 135                         # front deck edge
    o = caster(-110, dy) + caster(140, dy)       # far casters
    for x in (fx0 + 6, fx1 - 6):                 # far posts and the crossbars of both end frames
        o += post(x + dx, -76 + dy, x + dx, -232 + dy)
        o += wire(f"M{x},{-232} L{x + dx},{-232 + dy}", CART_STEEL, 5, 10) + wire(f"M{x},-160 L{x + dx},{-160 + dy}", CART_STEEL, 5, 10)
    o += P([(fx0, -76), (fx1, -76), (fx1 + dx, -76 + dy), (fx0 + dx, -76 + dy)], shade(CART_STEEL, 1.15))   # deck top
    o += P([(fx0, -76), (fx1, -76), (fx1, -62), (fx0, -62)], CART_STEEL)                               # deck edge
    o += slab([(fx1 - 90, -76), (fx1, -76), (fx1, -62), (fx1 - 90, -62)], 0.3, False)
    # stock: three cardboard boxes, one with a strip of tape
    o += box(-130, -30, -150, -80, 22, -28, CARDBOARD)
    o += box(-112, -54, -196, -150, 16, -20, shade(CARDBOARD, 0.92))
    o += box(-8, 96, -134, -80, 22, -28, shade(CARDBOARD, 0.86))
    o += line("M-130,-122 L-30,-122 M-112,-178 L-54,-178", 4, 0.8, "#d8c49a") + line("M44,-134 L44,-80", 4, 0.8, "#d8c49a")
    o += line("M-127,-146 L-127,-84 M-109,-192 L-109,-154 M-5,-130 L-5,-84", 3, 0.85, RIM)
    for x in (fx0 + 6, fx1 - 6):                 # near posts with a handle bar at the top
        o += post(x, -62, x, -232)
    o += caster(-140, 0) + caster(110, 0)
    o += line(f"M{fx0 + 3},-70 L{fx1 - 30},-70", 2.5, 0.8, RIM) + line(f"M{fx0 + 4},-80 L{fx0 + 4},-226", 2.5, 0.85, RIM)
    return o, (-176, -284, 176, 4)


@g.sprite("prop_UBoatCart_end", "prop", "UBoatCart", halo="halo", shadow=170)
def prop_uboatcart_end():
    # End-on: the near end frame face on, the deck running away up the screen to the far frame.
    dx, dy = 10, -96
    x0, x1 = -75, 65
    o = ""
    for x in (x0 + 6, x1 - 6):                   # far frame
        o += post(x + dx, -76 + dy, x + dx, -232 + dy)
    o += wire(f"M{x0 + dx},{-232 + dy} L{x1 + dx},{-232 + dy}", CART_STEEL, 5, 10)
    o += P([(x0, -76), (x1, -76), (x1 + dx, -76 + dy), (x0 + dx, -76 + dy)], shade(CART_STEEL, 1.15))  # deck top
    o += box(-56, 44, -168, -124, 8, -60, shade(CARDBOARD, 0.86))                                    # far box
    o += box(-60, 40, -130, -80, 10, -60, CARDBOARD)                                                 # near box
    o += line("M-10,-130 L-10,-80", 4, 0.8, "#d8c49a") + line("M-57,-126 L-57,-84", 3, 0.85, RIM)
    o += P([(x0, -76), (x1, -76), (x1, -62), (x0, -62)], CART_STEEL)                                 # deck end
    for x in (x0 + 6, x1 - 6):                   # near frame
        o += post(x, -62, x, -232)
    o += wire(f"M{x0},-232 L{x1},-232", CART_STEEL, 5, 10) + wire(f"M{x0},-160 L{x1},-160", CART_STEEL, 5, 10)
    o += caster(x0 + 18, 0) + caster(x1 - 18, 0)
    o += line(f"M{x0 + 4},-80 L{x0 + 4},-226", 2.5, 0.85, RIM)
    return o, (-82, -340, 82, 4)


CAR_RED, CAR_GOLD, CAR_WOOD = C(0.6, 0.12, 0.1), C(0.85, 0.65, 0.2), C(0.45, 0.3, 0.18)


def wheel(cx, cy, r):
    o = ell(cx, cy, r, r, shade(CAR_WOOD, 0.8), 9)
    o += ell(cx, cy, r - 13, r - 13, "none", 4)
    for i in range(8):
        a = math.pi * i / 4
        o += line(f"M{cx:.1f},{cy:.1f} L{cx + (r - 12) * math.cos(a):.1f},{cy + (r - 12) * math.sin(a):.1f}", 7, 1)
        o += line(f"M{cx:.1f},{cy:.1f} L{cx + (r - 12) * math.cos(a):.1f},{cy + (r - 12) * math.sin(a):.1f}", 3, 1, CAR_WOOD)
    o += ell(cx, cy, 14, 14, CAR_GOLD, 5)
    return o


def lantern(x, y):
    o = line(f"M{x},{y - 30} L{x},{y - 14}", 3, 1)
    o += P([(x - 8, y - 14), (x + 8, y - 14), (x + 11, y - 8), (x - 11, y - 8)], "#2a2420", 4)
    o += P([(x - 11, y - 8), (x + 11, y - 8), (x + 9, y + 16), (x - 9, y + 16)], "#ffc84a", 4.5)
    o += flat([(x - 4, y - 4), (x + 4, y - 4), (x + 3, y + 12), (x - 3, y + 12)], "#fff4c0")
    o += P([(x - 10, y + 16), (x + 10, y + 16), (x + 6, y + 22), (x - 6, y + 22)], "#2a2420", 4)
    return o


@g.sprite("prop_Caravan", "prop", "Caravan", halo="halo", shadow=640)
def prop_caravan():
    # The painted wagon behind, an awning over a counter of crates in front, lanterns under the awning's edge.
    # Pivot: the counter's front edge on the ground (the counter is 2.4 x 1 world, the wagon 3.2 wide, ~0.9 behind).
    o = path("M-332,-560 Q-326,-640 0,-652 Q326,-640 332,-560 Z", "#3a2620")                        # arched roof
    o += line("M-300,-584 Q0,-626 300,-584", 3, 0.7, "#6a4a3a") + line("M-310,-570 Q-300,-624 -200,-632", 3, 0.85, RIM)
    o += P([(-320, -560), (320, -560), (320, -110), (-320, -110)], CAR_RED)                          # wagon body
    o += P([(-326, -562), (326, -562), (326, -546), (-326, -546)], CAR_GOLD, 5)                     # gold trim
    for x0 in (-300, -110, 110):                                                                    # painted panels
        o += line(f"M{x0 + 10},-534 L{x0 + 180},-534 L{x0 + 180},-500 L{x0 + 10},-500 Z", 4, 1, CAR_GOLD)
    o += P([(-40, -540), (40, -540), (40, -496), (-40, -496)], "#2a1a18", 5)                         # window
    o += flat([(-36, -536), (36, -536), (36, -500), (-36, -500)], "#ffc84a", 0.85)
    o += line("M0,-540 L0,-496 M-40,-518 L40,-518", 4, 1)
    o += slab([(200, -546), (320, -546), (320, -110), (220, -110)], 0.32)
    o += line("M-314,-540 L-314,-130", 3.5, 0.85, RIM)
    o += flat([(-320, -390), (320, -390), (320, -110), (-320, -110)], "#000", 0.35)                  # shade under the awning
    for x0 in (-300, -110, 110):
        o += line(f"M{x0 + 10},-370 L{x0 + 180},-370 L{x0 + 180},-250 L{x0 + 10},-250 Z", 4, 0.6, CAR_GOLD)
    o += wheel(-250, -170, 88) + wheel(250, -170, 88)
    # the awning: red and gold stripes, a scalloped valance on its front edge
    back, front = -492, -390
    o += P([(-300, back), (300, back), (312, front), (-312, front)], CAR_RED)
    for i in range(8):
        if i % 2 == 0:
            a0, a1 = -300 + i * 75, -300 + (i + 1) * 75
            b0, b1 = -312 + i * 78, -312 + (i + 1) * 78
            o += flat([(a0, back), (a1, back), (b1, front), (b0, front)], CAR_GOLD)
    o += line(f"M-300,{back} L300,{back} L312,{front} L-312,{front} Z", 5, 1)
    o += slab([(160, back), (300, back), (312, front), (180, front)], 0.25)
    for i in range(8):
        x = -312 + i * 78
        o += path(f"M{x},{front} L{x + 78},{front} Q{x + 39},{front + 34} {x},{front} Z", CAR_GOLD if i % 2 else CAR_RED, 5)
    o += line(f"M-306,{back + 8} L-310,{front - 6}", 3, 0.85, RIM)
    for x in (-292, 292):                                                                            # poles
        o += P([(x - 6, front + 10), (x + 6, front + 10), (x + 6, 0), (x - 6, 0)], CAR_WOOD, 5)
    for x in (-180, 0, 180):
        o += lantern(x, front + 50)
    # wares on the counter: a crate of bottles, a crate of fruit, jars
    o += box(-200, -100, -276, -222, 16, -12, CARDBOARD)
    for i, col in enumerate(("#3a7a4a", "#8a1a24", "#3a5aa8", "#d8a83a")):
        x = -190 + i * 22
        o += P([(x, -276), (x + 14, -276), (x + 14, -296), (x + 10, -302), (x + 10, -314), (x + 4, -314), (x + 4, -302), (x, -296)], col, 4)
    o += P([(-200, -276), (-100, -276), (-100, -222), (-200, -222)], CARDBOARD)
    o += line("M-200,-250 L-100,-250", 3, 0.7)
    o += box(80, 200, -262, -222, 16, -12, shade(CARDBOARD, 0.85))
    for x, y, col in ((100, -272, "#d84a1a"), (124, -276, "#e8a020"), (150, -272, "#d84a1a"), (176, -274, "#3c4d1a"), (138, -288, "#e8a020")):
        o += ell(x, y, 12, 11, col, 4)
    o += P([(80, -262), (200, -262), (200, -222), (80, -222)], shade(CARDBOARD, 0.85))
    o += P([(-40, -222), (-40, -262), (-34, -268), (-14, -268), (-8, -262), (-8, -222)], "#d8e4e0", 4)
    o += flat([(-37, -226), (-11, -226), (-11, -250), (-37, -250)], "#F2731A")
    o += P([(-38, -268), (-10, -268), (-10, -278), (-38, -278)], "#4a4a3a", 4)
    o += P([(10, -222), (50, -222), (50, -246), (10, -246)], "#f2f2f2", 4) + P([(26, -242), (34, -242), (34, -226), (26, -226)], "#c8281e", 2)
    # the counter: two rows of crates under a plank top, a red runner with a gold fringe
    o += P([(-252, -200), (252, -200), (262, -226), (-242, -226)], shade(CAR_WOOD, 1.25))             # plank top
    o += P([(-252, -200), (252, -200), (252, -190), (-252, -190)], shade(CAR_WOOD, 0.9), 4)
    for row, (y0, y1) in enumerate(((-190, -96), (-96, 0))):
        for i in range(3):
            x0 = -240 + i * 160
            col = shade(CAR_WOOD, (1.0, 0.88, 0.94)[(i + row) % 3])
            o += P([(x0, y0), (x0 + 160, y0), (x0 + 160, y1), (x0, y1)], col, 6)
            o += line(f"M{x0 + 8},{y0 + 8} L{x0 + 152},{y1 - 8} M{x0 + 152},{y0 + 8} L{x0 + 8},{y1 - 8}", 5, 0.75)
    o += P([(-70, -192), (70, -192), (70, -100), (40, -84), (0, -100), (-40, -84), (-70, -100)], CAR_RED, 5)
    o += line("M-64,-96 L-40,-86 L0,-102 L40,-86 L64,-96", 4, 1, CAR_GOLD)
    o += dot(0, -146, 14, CAR_GOLD) + dot(0, -146, 7, CAR_RED)
    o += slab([(120, -190), (240, -190), (240, 0), (140, 0)], 0.3)
    o += line("M-236,-186 L-236,-6", 3.5, 0.85, RIM)
    return o, (-346, -662, 346, 6)
