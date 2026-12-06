"""LEV-65: the 10 new armours (see Scripts/Items/ItemCatalog.cs Armor and GameConfig.AllArmors).

Each armour <ID> registers:
  gear_<ID>              the torso piece on the crew rig's Armor slot (Torso joint at 0,0, like riot()); for the
                         head-only MotorcycleHelmet it is the front helmet in the head frame (hidden on the rig)
  gear_<ID>_<piece>      one body part each, drawn in the crew part's own frame (CharacterArt/generate_parts.py) so
                         ArmorDress can swap it onto that part's slot:
                           back                         torso seen from behind (Torso frame)
                           head, head_side, head_back   helmet over the head, profile facing +x, back (Head frame;
                                                        replaces HairFront; covers the face on hidesFace helmets)
                           sleeve (sleeve_L), upperarm, forearm, hand        arm pieces
                           hips, thigh (thigh_R), shin (shin_L), boot        leg pieces (boot in the shoe frame)
  world_<ID>, icon_<ID>  from the set drawing (display()) when the armour covers more than the torso.
Pieces are drawn in full colour (ArmorDress only multiplies them by the far-limb shade). The rig never mirrors the
left limbs, so every piece is shaded on its right like the crew parts.
"""
import math
import re

import generate_item_parts as g

P, slab, line, ell, dot, flat, shade = g.P, g.slab, g.line, g.ell, g.dot, g.flat, g.shade
INK = g.INK
COLD = g.RIM       # A27: near-black materials read through the warm rim too (was the cold #7a86a0)
SHIRT = "#8a1a14"  # the crew's red shirt (CharacterArt SHIRT)
SHIRT_D = "#5e1210"


# ------------------------------------------------------------------ helpers
_NUM = re.compile(r"-?\d+(?:\.\d+)?")


def bb(svg):
    """Tight bbox of every coordinate in the drawing (polygon points, path coordinates, ellipses, circles, rects),
    grown by half the heaviest ink. Pieces use no nested transforms, so this holds."""
    xs, ys = [], []
    for attr in re.findall(r' (?:points|d)="([^"]+)"', svg):
        n = [float(v) for v in _NUM.findall(attr)]
        xs += n[0::2]
        ys += n[1::2]
    for m in re.finditer(r'<(ellipse|circle) cx="([-\d.]+)" cy="([-\d.]+)" (?:rx="([-\d.]+)" ry="([-\d.]+)"|r="([-\d.]+)")', svg):
        cx, cy = float(m.group(2)), float(m.group(3))
        rx = float(m.group(4) or m.group(6))
        ry = float(m.group(5) or m.group(6))
        xs += [cx - rx, cx + rx]
        ys += [cy - ry, cy + ry]
    pad = g.SW * g.K / 2 + 1
    if not xs:   # a drawing of flats only has no silhouette (g.SIL)
        return (0.0, 0.0, 0.0, 0.0)
    return (min(xs) - pad, min(ys) - pad, max(xs) + pad, max(ys) + pad)


def tr(svg, x=0.0, y=0.0, s=1.0, rot=0.0):
    return f'<g transform="translate({x:.2f},{y:.2f}) rotate({rot}) scale({s})">{svg}</g>'


def box_of(b, x, y, s, rot):
    a = math.radians(rot)
    c, sn = math.cos(a), math.sin(a)
    pts = [((px * c - py * sn) * s + x, (px * sn + py * c) * s + y) for px, py in ((b[0], b[1]), (b[2], b[1]), (b[2], b[3]), (b[0], b[3]))]
    return min(p[0] for p in pts), min(p[1] for p in pts), max(p[0] for p in pts), max(p[1] for p in pts)


def union(boxes):
    return (min(b[0] for b in boxes), min(b[1] for b in boxes), max(b[2] for b in boxes), max(b[3] for b in boxes))


def along(x, y, rot, dist):
    """The point dist units down a limb hanging from x, y and turned rot degrees clockwise (SVG rotate)."""
    a = math.radians(rot)
    return x - dist * math.sin(a), y + dist * math.cos(a)


def rim(d, col=g.RIM, w=4, op=0.85):   # A27: 4 units (was 3.5)
    return line(d, w, op, col)


def bar(x0, y0, x1, y1, col, w=3.5):
    """A strap / band: a thin inked quad (x0..x1, y0..y1)."""
    return P([(x0, y0), (x1, y0), (x1, y1), (x0, y1)], col, w)


def quad(a, b, c, d, col, w=3.5):
    return P([a, b, c, d], col, w)


def rivets(ps, col="#d8dce4", r=2.4):
    return "".join(dot(x, y, r, INK) + dot(x, y, r * 0.5, col) for x, y in ps)


def limb(tw, bw, y0, y1, fill, sop=0.4, rimcol=None, tl=None, bl=None):
    """A tapered limb segment around x = 0 (top half width tw, bottom bw), shaded on the right, rim on the left.
    tl / bl: optional left half widths (asymmetric)."""
    tl = tw if tl is None else tl
    bl = bw if bl is None else bl
    o = P([(-tl, y0), (tw, y0), (bw, y1), (-bl, y1)], fill)
    o += slab([(tw * 0.2, y0), (tw, y0), (bw, y1), (bw * 0.3, y1)], sop)
    if rimcol:
        o += rim(f"M{-tl + 3.5:.1f},{y0 + 5} L{-bl + 3.5:.1f},{y1 - 5}", rimcol, 3, 0.8)
    return o


def boot_shape(fill, top=-34, sole="#15110c", toe=36):
    """A boot in the crew shoe frame (ankle at 0,0, toe toward +x); the shaft climbs over the bottom of the shin."""
    o = P([(-16, top), (14, top), (15, 0), (toe - 4, 7), (toe, 14), (toe, 20), (-18, 20), (-18, 2)], fill)
    o += slab([(6, top), (14, top), (15, 0), (toe - 4, 7), (toe, 14), (toe, 20), (16, 20), (10, 2)], 0.38, False)
    o += P([(-19, 14), (toe + 1, 14), (toe + 1, 21), (-19, 21)], sole, 3.5)
    return o


# torso cover (a little bigger than the crew's torso_m so no red shirt shows)
TB = [(-37, 6), (37, 6), (39, -40), (45, -104), (49, -116), (18, -127), (0, -119), (-18, -127), (-49, -116), (-45, -104), (-39, -40)]
TB_SLAB = [(10, -123), (49, -116), (45, -104), (39, -40), (37, 6), (14, 6), (20, -50), (12, -90)]
TB_RIM = "M-46,-112 L-40,-44 L-37,2"

# the crew's head: front skull outline (HEAD), ears at +-31, profile nose at x 32 (head_side faces +x)
TORSO = {}   # id -> torso drawing (gear sprite)
PIECE = {}   # (id, piece) -> drawing


def armor(iid):
    """Registers the torso / gear drawing of an armour: GEAR_BBOX from its ink (+8), gear_<ID> through item()."""
    def deco(fn):
        b = g.grow(bb(fn()), 8)
        g.GEAR_BBOX[iid] = (math.floor(b[0]), math.floor(b[1]), math.ceil(b[2]), math.ceil(b[3]))
        TORSO[iid] = fn

        def gear():
            return fn(), g.GEAR_BBOX[iid]
        gear.__name__ = "gear_" + iid
        g.item(iid, "Armor", icon_angle=-6, world_angle=0, world_scale=0.6)(gear)
        return fn
    return deco


def piece(iid, name):
    """Registers gear_<ID>_<name> drawn in the crew part's own frame (tight bbox from its ink)."""
    def deco(fn):
        PIECE[(iid, name)] = fn

        def draw():
            o = fn()
            return o, bb(o)
        draw.__name__ = f"gear_{iid}_{name}"
        g.sprite(f"gear_{iid}_{name}", "piece", iid)(draw)
        return fn
    return deco


def kit(items):
    """A set drawing: items = [(drawing fn, x, y, scale, rot)] drawn in list order (back first)."""
    o, boxes = "", []
    for fn, x, y, s, r in items:
        body = fn()
        o += tr(body, x, y, s, r)
        boxes.append(box_of(bb(body), x, y, s, r))
    return o, union(boxes)


def set_display(iid, head=False, arm=True, leg=True, sleeve="sleeve", thigh="thigh", shin="shin", boot=False, hand=False,
                headpos=(-56, -14, 0.95, -12)):
    """The armour laid out as a set: an arm (sleeve over upper arm and forearm) leaning out on the left behind the
    torso piece, a leg (thigh over shin) on the right, the helmet in front at the lower left."""
    pc = lambda n: PIECE[(iid, n)]  # noqa: E731
    items = []
    if arm:
        ax, ay, ar, s = -50, -100, 14, 0.82
        fx, fy = along(ax, ay, ar, 64 * s)
        if hand and (iid, "hand") in PIECE:
            hx, hy = along(fx, fy, ar, 58 * s)
            items.append((pc("hand"), hx, hy, s * 1.1, ar))
        items += [(pc("forearm"), fx, fy, s, ar), (pc("upperarm"), ax, ay, s, ar), (pc(sleeve), ax, ay, s, ar)]
    if leg:
        lx, ly, lr, s = 60, -96, -8, 0.62
        sx, sy = along(lx, ly, lr, 90 * s)
        if boot and (iid, "boot") in PIECE:
            bx, by = along(sx, sy, lr, 88 * s)
            items.append((pc("boot"), bx, by, s, lr))
        items += [(pc(shin), sx, sy, s, lr), (pc(thigh), lx, ly, s, lr)]
    items.append((TORSO[iid], 0, 0, 1, 0))
    if head:
        hx, hy, hs, hr = headpos
        items.append((pc("head"), hx, hy, hs, hr))
    return kit(items)


# ================================================================== BulletproofVest (Torso)
BV, BV_L, BV_D = "#334033", "#4a5a44", "#232c23"


def bv_vest(back=False):
    v = [(-37, 2), (37, 2), (39, -40), (43, -100), (34, -120), (17, -116), (12, -100), (0, -96), (-12, -100), (-17, -116), (-34, -120), (-43, -100), (-39, -40)]
    if back:
        # Gear Revision D10: narrower at the shoulders from behind, so the far sleeve (behind the torso there) shows as
        # much as on the bare crew instead of disappearing under the vest.
        v = [(-36, 2), (36, 2), (37, -40), (38, -100), (31, -120), (17, -118), (0, -114), (-17, -118), (-31, -120), (-38, -100), (-37, -40)]
    o = P(v, BV)
    o += bar(-40, -32, 40, -14, BV_D, 4)                                                       # cummerbund
    if back:
        o += P([(-26, -98), (26, -98), (28, -40), (-28, -40)], BV_L, 4.5)                      # back plate pocket
        o += P([(-10, -112), (10, -112), (8, -100), (-8, -100)], BV_D, 3.5)                    # drag handle
        o += line("M-20,-80 L20,-80 M-20,-64 L20,-64", 2.5, 0.7)
    else:
        o += P([(-26, -90), (26, -90), (28, -36), (-28, -36)], BV_L, 4.5)                      # front plate pocket
        o += P([(-20, -84), (-2, -84), (-2, -72), (-20, -72)], BV_D, 3)                        # name patch (velcro)
        o += line("M-22,-60 L22,-60 M-22,-48 L22,-48", 2.5, 0.7)                               # webbing rows
        o += P([(10, -84), (22, -84), (22, -66), (10, -66)], BV_D, 3)                          # radio pouch
    o += rivets([(-34, -23), (34, -23)], "#8a8e78", 2.6)
    o += slab([(14, -112), (34, -120), (43, -100), (39, -40), (37, 2), (16, 2), (20, -50), (18, -96)], 0.42)
    o += rim("M-40,-98 L-37,-42 L-35,-2", "#a8b890", 3.5, 0.8)
    return o


@armor("BulletproofVest")
def bulletproofvest():
    return bv_vest()


@piece("BulletproofVest", "back")
def bulletproofvest_back():
    return bv_vest(True)


# ================================================================== Breastplate (Torso)
BP, BP_L, BP_D, STRAP = "#a6a6b2", "#d4d6de", "#6e7080", "#5a3a22"


def bp_plate(back=False):
    o = bar(-38, -12, 38, 0, BP_D, 4) + P([(-40, 0), (40, 0), (42, 12), (-42, 12)], BP_D, 4)     # faulds (two lames)
    o += quad((-40, -2), (40, -2), (40, -12), (-40, -12), shade(BP, 0.85), 4)
    o += P([(-28, -126), (-16, -128), (-12, -108), (-24, -106)], STRAP, 4) + P([(28, -126), (16, -128), (12, -108), (24, -106)], STRAP, 4)
    if back:
        plate = [(-36, -10), (36, -10), (38, -50), (39, -100), (28, -118), (0, -114), (-28, -118), (-39, -100), (-38, -50)]   # D10: narrower
    else:
        plate = [(-36, -10), (36, -10), (40, -50), (44, -100), (30, -114), (12, -108), (0, -102), (-12, -108), (-30, -114), (-44, -100), (-40, -50)]
    o += P(plate, BP)
    if back:
        o += line("M0,-110 L0,-14", 3, 0.6) + line("M-30,-96 L-10,-60 M30,-96 L10,-60", 2.5, 0.5)
    else:
        o += line("M0,-100 L0,-12", 4, 0.9)                                                    # medial ridge
        o += line("M-36,-60 Q0,-48 36,-60", 3, 0.6)                                            # chest curve
        o += flat([(-28, -96), (-20, -98), (-12, -60), (-22, -40), (-30, -60)], BP_L, 0.9)     # polished highlight
        o += line("M-24,-92 L-16,-62", 2.5, 0.95, "#ffffff")
    o += P([(-34, -112), (-30, -114), (-12, -108), (0, -102) if not back else (0, -114), (12, -108), (30, -114), (34, -112), (14, -100), (0, -94) if not back else (0, -106), (-14, -100)], BP_L, 3.5)  # rolled neck edge
    o += rivets([(-38, -6), (38, -6), (-40, 6), (40, 6), (-36, -100), (36, -100)], "#ece8dc", 2.2)
    o += slab([(10, -104), (30, -114), (44, -100), (40, -50), (36, -10), (14, -10), (20, -56), (14, -90)], 0.4)
    o += rim("M-41,-96 L-37,-50 L-34,-14", g.RIM, 3.5, 0.85)
    return o


@armor("Breastplate")
def breastplate():
    return bp_plate()


@piece("Breastplate", "back")
def breastplate_back():
    return bp_plate(True)


# ================================================================== MotorcycleHelmet (Head; full face, dark visor)
MH, MH_L, VISOR = "#262633", "#454560", "#0e0e16"
# Gear Revision D5: the navy shell (GameConfig colour) sits within 40 of the ink, so the helmet read as a black head on
# the night lot (10 % colour against the 15 % floor). It keeps the shell and adds a bold red racing stripe with white
# pinstripes, a lighter crown panel on the lit side and a lit visor rim.
MH_STRIPE, MH_PIN, MH_RIM = "#c8321e", "#e8e4dc", "#aba48f"   # R7 (A27): the visor rim in warm steel (was cold #8a96b0)
MH_FRONT = [(-34, -48), (-32, -72), (-21, -89), (0, -95), (21, -89), (32, -72), (34, -48), (33, -18), (27, -2), (12, 6), (-12, 6), (-27, -2), (-33, -18)]
MH_SIDE = [(-35, -48), (-31, -74), (-15, -91), (8, -94), (26, -84), (35, -64), (37, -36), (39, -12), (32, 2), (10, 7), (-14, 5), (-28, -8), (-35, -28)]
MH_BACK = [(-34, -48), (-32, -72), (-21, -89), (0, -95), (21, -89), (32, -72), (34, -48), (33, -16), (24, -2), (0, 4), (-24, -2), (-33, -16)]


def mh_stripe(x0, x1, y0, y1, xb0=None, xb1=None):
    """The red racing stripe from y0 down to y1 with a white pinstripe down each edge (xb0 / xb1: bottom edges)."""
    xb0 = x0 if xb0 is None else xb0
    xb1 = x1 if xb1 is None else xb1
    o = P([(x0, y0), (x1, y0), (xb1, y1), (xb0, y1)], MH_STRIPE, 3.5)
    o += line(f"M{x0 + 3},{y0 + 3} L{xb0 + 3},{y1 - 2} M{x1 - 3},{y0 + 3} L{xb1 - 3},{y1 - 2}", 2, 0.95, MH_PIN)
    return o


def mh_front():
    o = P(MH_FRONT, MH)
    o += flat([(-31, -70), (-20, -86), (-8, -91), (-10, -68), (-26, -62)], MH_L)               # lit crown panel
    o += mh_stripe(-12, 12, -94, -64)                                                         # racing stripe
    o += P([(-25, -24), (25, -24), (26, -8), (12, 1), (-12, 1), (-26, -8)], MH_L, 3.5)         # chin guard
    o += P([(-30, -65), (30, -65), (32, -37), (23, -27), (-23, -27), (-32, -37)], MH_RIM, 3.5)  # lit visor rim
    o += P([(-27, -62), (27, -62), (29, -38), (21, -30), (-21, -30), (-29, -38)], VISOR, 4)
    o += flat([(-22, -58), (-8, -58), (-18, -36), (-24, -40)], "#5a6a8a", 0.8)                # visor glare
    o += line("M-20,-56 L-12,-56", 2, 0.9, "#ffffff")
    o += line("M-12,-18 L12,-18 M-10,-11 L10,-11", 3, 0.9, MH_RIM)                            # chin vents
    o += slab([(6, -94), (21, -89), (32, -72), (34, -48), (33, -18), (27, -2), (12, 6), (16, -26), (22, -62), (14, -88)], 0.4)
    o += rim("M-31,-70 L-32,-48 L-31,-20", COLD, 3.5, 0.9)
    return o


@armor("MotorcycleHelmet")
def motorcyclehelmet():
    return mh_front()


@piece("MotorcycleHelmet", "head")
def motorcyclehelmet_head():
    return mh_front()


@piece("MotorcycleHelmet", "head_side")
def motorcyclehelmet_side():
    o = P(MH_SIDE, MH)
    o += flat([(-30, -72), (-14, -88), (-4, -84), (-12, -62), (-28, -52)], MH_L)               # lit crown panel
    o += P([(-14, -93), (8, -95), (28, -85), (21, -73), (6, -81), (-14, -79)], MH_STRIPE, 3.5)   # stripe over the crown
    o += line("M-12,-90 L8,-92 L25,-83", 2, 0.95, MH_PIN)
    o += P([(9, -67), (37, -65), (40, -33), (11, -29)], MH_RIM, 3.5)                          # lit visor rim
    o += P([(12, -64), (35, -62), (37, -36), (14, -32)], VISOR, 4)                            # visor
    o += flat([(18, -60), (26, -60), (20, -38), (16, -40)], "#5a6a8a", 0.8)
    o += ell(4, -48, 6, 6, MH_RIM, 3)                                                         # visor pivot
    o += P([(12, -24), (38, -22), (37, -6), (28, 1), (10, 3)], MH_L, 3.5)                     # chin guard
    o += line("M20,-18 L34,-16 M18,-10 L32,-8", 3, 0.9, MH_RIM)
    o += slab([(-15, -91), (-31, -74), (-35, -48), (-35, -28), (-28, -8), (-14, 5), (-18, -30), (-20, -66)], 0.4)
    o += rim("M-4,-90 L14,-88", COLD, 3, 0.9)
    return o


@piece("MotorcycleHelmet", "head_back")
def motorcyclehelmet_back():
    o = P(MH_BACK, MH)
    o += flat([(-31, -70), (-20, -86), (-8, -91), (-10, -60), (-28, -50)], MH_L)               # lit crown panel
    o += mh_stripe(-10, 10, -94, -32, -9, 9)
    o += P([(-24, -32), (24, -32), (28, -18), (-28, -18)], MH_RIM, 3.5)                         # rear vent / spoiler
    o += line("M-16,-25 L16,-25", 3, 0.9, INK)
    o += slab([(6, -94), (21, -89), (32, -72), (34, -48), (33, -16), (24, -2), (6, 2), (14, -30), (18, -70)], 0.4)
    o += rim("M-31,-70 L-32,-48 L-31,-20", COLD, 3.5, 0.9)
    return o


# ================================================================== FootballGear (Torso + Head: pads, no jersey; helmet)
FB, FB_L, FB_D, NAVY, MASK = "#d9d9cc", "#f0f0e6", "#a8a89a", "#2a3a6a", "#8a8e98"


def fb_pads(back=False):
    """The chest / back plate. Gear Revision D6: the domed shoulder caps moved to the "sleeve" piece (fb_pad), which
    ArmorDress puts on the Sleeve slots (ArmorEntry.shoulderPads), so the crew's sleeves no longer draw over them."""
    o = ""
    if not back:   # straps under the arms, over the shirt (seen from behind they hid under the arms and floated, D6)
        o += P([(-42, -78), (-24, -70), (-24, -62), (-44, -70)], "#1e1e1e", 3.5) + P([(42, -78), (24, -70), (24, -62), (44, -70)], "#1e1e1e", 3.5)
        o += rivets([(-26, -66), (26, -66)], "#b8bcc4", 2.2)
    if back:
        plate = [(-44, -82), (-42, -116), (-18, -126), (0, -120), (18, -126), (42, -116), (44, -82), (24, -74), (0, -72), (-24, -74)]
    else:
        plate = [(-44, -82), (-42, -116), (-18, -126), (-10, -114), (10, -114), (18, -126), (42, -116), (44, -82), (24, -70), (0, -76), (-24, -70)]
    o += P(plate, FB)                                                                          # chest / back plate
    if not back:
        o += line("M0,-110 L0,-78", 3, 0.6) + rivets([(-6, -100), (6, -100)], "#b8bcc4", 2)     # laced front
    o += line("M-36,-90 L36,-90", 2.5, 0.5)
    o += slab([(14, -120), (42, -116), (44, -82), (24, -72), (18, -96)], 0.32)
    o += rim("M-40,-112 L-42,-86", g.RIM, 3, 0.8)
    o += line("M-34,-118 L-20,-122", 2.5, 0.9, "#ffffff")
    return o


def fb_pad(shirt=True):
    """One domed shoulder pad in the crew sleeve's frame (shoulder joint at 0,0), symmetric so the same piece fits both
    shoulders in every view, with the epaulet flap tucked under its rim. shirt: the crew's red short sleeve under it
    (the rig piece replaces the sleeve; the item display leaves it out, so the set shows no jersey)."""
    o = ""
    if shirt:
        o += P([(-17, -9), (15, -11), (20, 33), (-16, 37)], SHIRT) + slab([(2, -10), (15, -11), (20, 33), (6, 35)], 0.45)
        o += line("M-15,31 L19,27", 4)
    cap = [(-26, 6), (-25, -18), (-12, -31), (12, -31), (25, -18), (26, 6), (14, 14), (-14, 14)]
    o += P([(-20, 4), (20, 4), (17, 20), (-17, 20)], FB_D, 3.5)                                # epaulet flap under the rim
    o += P(cap, FB)
    o += P([(-4, -31), (4, -31), (4, 14), (-4, 14)], NAVY, 3.5)                                # stripe
    o += slab([(8, -31), (12, -31), (25, -18), (26, 6), (14, 14), (10, 14)], 0.38)
    o += rim("M-22,-14 L-23,4", g.RIM, 3.5, 0.85) + line("M-18,-24 L-8,-28", 2.5, 0.9, "#ffffff")
    return o


@armor("FootballGear")
def footballgear():
    return fb_pads()


@piece("FootballGear", "back")
def footballgear_back():
    return fb_pads(True)


@piece("FootballGear", "sleeve")
def footballgear_pad():
    return fb_pad()


def fb_mask_bar(d):
    return line(d, 7, 1, INK) + line(d, 3.2, 1, MASK)


@piece("FootballGear", "head")
def footballgear_head():
    shell = [(-35, -44), (-33, -72), (-21, -91), (0, -97), (21, -91), (33, -72), (35, -44), (34, -20), (26, -12),
             (22, -32), (22, -56), (0, -61), (-22, -56), (-22, -32), (-26, -12), (-34, -20)]
    o = P(shell, FB)
    o += P([(-5, -96), (5, -96), (5, -61), (-5, -60)], NAVY, 3.5)
    o += ell(-29, -34, 3.5, 4.5, INK, 2) + ell(29, -34, 3.5, 4.5, INK, 2)                      # ear holes
    o += slab([(8, -95), (21, -91), (33, -72), (35, -44), (34, -20), (26, -12), (22, -32), (22, -56), (14, -60), (16, -88)], 0.35)
    o += fb_mask_bar("M-26,-30 L26,-30 M-24,-18 L24,-18 M-9,-30 L-9,-4 M9,-30 L9,-4 M-25,-30 L-22,-8 L22,-8 L25,-30")
    o += P([(-16, -6), (16, -6), (12, 2), (-12, 2)], FB_D, 3)                                  # chin cup
    o += rim("M-32,-70 L-34,-44 L-32,-24", g.RIM, 3.5, 0.85) + line("M-16,-86 L-6,-92", 2.5, 0.9, "#ffffff")
    return o


@piece("FootballGear", "head_side")
def footballgear_side():
    shell = [(-35, -44), (-31, -74), (-15, -93), (8, -96), (25, -85), (32, -66), (30, -56), (14, -54), (12, -30),
             (10, -14), (-4, -8), (-22, -14), (-33, -28)]
    o = P(shell, FB)
    o += P([(-14, -92), (8, -96), (25, -85), (22, -79), (6, -89), (-14, -87)], NAVY, 3.5)
    o += ell(0, -36, 4, 5, INK, 2)
    o += slab([(-15, -93), (-31, -74), (-35, -44), (-33, -28), (-22, -14), (-18, -40), (-16, -70)], 0.35)
    o += fb_mask_bar("M12,-48 L36,-44 L38,-30 L36,-12 L18,-6 L10,-12 M12,-32 L37,-30 M12,-20 L37,-20")
    o += rim("M-2,-91 L14,-90", g.RIM, 3, 0.85)
    return o


@piece("FootballGear", "head_back")
def footballgear_back_head():
    o = P([(-35, -44), (-33, -72), (-21, -91), (0, -97), (21, -91), (33, -72), (35, -44), (34, -20), (26, -8), (0, -4), (-26, -8), (-34, -20)], FB)
    o += P([(-5, -96), (5, -96), (5, -8), (-5, -8)], NAVY, 3.5)
    o += slab([(8, -95), (21, -91), (33, -72), (35, -44), (34, -20), (26, -8), (8, -6), (16, -50)], 0.35)
    o += rim("M-32,-70 L-34,-44 L-32,-24", g.RIM, 3.5, 0.85)
    return o


@g.display("FootballGear")
def footballgear_display():
    pad = lambda: fb_pad(False)  # noqa: E731
    return kit([(TORSO["FootballGear"], 0, 0, 1, 0), (pad, -40, -102, 1, -8), (pad, 40, -102, 1, 8),
                (PIECE[("FootballGear", "head")], -2, -112, 1.0, -8)])


# ================================================================== RoadWarrior (Torso + Arms + Legs, asymmetric)
RW, RW_D, RW_L, SCRAP, RUST, BUCKLE = "#664026", "#3e2616", "#8a5a36", "#7a7f8a", "#8a4a22", "#c8b070"


def scrap(p, col=SCRAP):
    """A riveted scrap plate."""
    xs, ys = [q[0] for q in p], [q[1] for q in p]
    o = P(p, col, 4.5)
    o += rivets([(min(xs) + 4, min(ys) + 4), (max(xs) - 4, max(ys) - 4)], "#d8d8d0", 2)
    return o


def rw_torso(back=False):
    o = P(TB, RW)
    o += P([(-37, 6), (37, 6), (37, -4), (-37, -4)], RW_D, 4)                                  # belt line
    if back:
        # Gear Revision D2: seen from behind the body's sides swap screen sides, so the bandolier and the shoulder plate
        # are mirrored: both stay on the pauldron's shoulder (which ArmorDress moves to the other rig slot from behind).
        o += line("M0,-118 L0,-6", 3, 0.6)
        o += scrap([(-36, -100), (-10, -104), (-8, -72), (-32, -68)])
        o += P([(46, -112), (34, -118), (-36, -14), (-24, -8)], RW_D, 3.5)                     # bandolier, back run
        o += P([(49, -116), (30, -122), (26, -104), (45, -100)], SCRAP, 4)                    # shoulder plate
    else:
        o += line("M2,-118 L-2,-8", 3.5, 0.8)                                                 # lacing seam
        o += line("M-4,-108 L4,-100 M-4,-92 L4,-84 M-4,-76 L4,-68", 2.5, 0.8, "#c8a070")
        o += scrap([(10, -104), (40, -108), (40, -76), (14, -72)])                            # right chest plate
        o += scrap([(16, -60), (38, -62), (36, -30), (18, -34)], shade(SCRAP, 0.85))
        o += P([(-46, -112), (-34, -118), (36, -14), (24, -8)], RW_D, 3.5)                     # bandolier
        for i in range(4):                                                                     # shells on it
            x, y = -24 + i * 13, -96 + i * 18
            o += P([(x - 3, y - 6), (x + 3, y - 6), (x + 3, y + 6), (x - 3, y + 6)], "#b8281e", 2.5)
        o += P([(-12, -2), (2, -2), (2, 10), (-12, 10)], BUCKLE, 3)
        o += P([(-49, -116), (-30, -122), (-26, -104), (-45, -100)], SCRAP, 4)                # pauldron-side shoulder plate
    o += slab(TB_SLAB, 0.38) + rim(TB_RIM, g.RIM, 3.5, 0.85)
    return o


@armor("RoadWarrior")
def roadwarrior():
    return rw_torso()


@piece("RoadWarrior", "back")
def roadwarrior_back():
    return rw_torso(True)


@piece("RoadWarrior", "sleeve_L")
def roadwarrior_pauldron():
    o = P([(-18, -8), (16, -10), (19, 26), (-16, 30)], RW_D)                                  # leather under it
    for x0, x1, tip in ((-20, -8, (-30, -44)), (-6, 6, (0, -52)), (8, 18, (24, -44))):        # spikes
        o += P([(x0, -18), (x1, -20), tip], "#c8ccd4", 4)
    o += P([(-28, -14), (-6, -26), (20, -20), (28, 10), (8, 16), (-24, 18)], SCRAP)           # pauldron
    o += P([(-22, 12), (24, 6), (22, 18), (-20, 24)], RUST, 4)                                 # lower lame
    o += rivets([(-18, -10), (0, -18), (16, -14), (-14, 6), (16, 2)], "#e8e8e0", 2.2)
    o += slab([(6, -22), (20, -20), (28, 10), (8, 16), (12, -6)], 0.4)
    o += rim("M-24,-10 L-21,12", g.RIM, 3, 0.85) + line("M-4,-20 L-16,-2", 2.5, 0.9, "#ffffff")
    return o


@piece("RoadWarrior", "sleeve")
def roadwarrior_sleeve():
    o = P([(-17, -10), (15, -12), (18, 24), (-15, 28)], RW_D)
    o += bar(-17, 10, 18, 17, RW, 3.5) + P([(-4, 9), (4, 9), (4, 18), (-4, 18)], BUCKLE, 2.5)
    o += slab([(4, -11), (15, -12), (18, 24), (8, 26)], 0.4) + rim("M-14,-6 L-12,22", g.RIM, 3, 0.8)
    return o


@piece("RoadWarrior", "upperarm")
def roadwarrior_upperarm():
    o = limb(11, 10, -5, 66, RW_D, 0.4, g.RIM)
    for y in (18, 40):
        o += bar(-12, y, 12, y + 7, RW, 3)
    return o


@piece("RoadWarrior", "forearm")
def roadwarrior_forearm():
    o = limb(10, 8, -3, 60, RW_D, 0.4)
    o += P([(-12, 10), (12, 10), (11, 50), (-11, 50)], RW)                                    # bracer
    o += bar(-12, 18, 12, 23, RW_D, 2.5) + bar(-12, 36, 12, 41, RW_D, 2.5)
    o += rivets([(5, 20), (5, 38)], BUCKLE, 2.2)
    o += slab([(3, 10), (12, 10), (11, 50), (4, 50)], 0.38) + rim("M-9,14 L-8,46", g.RIM, 3, 0.8)
    return o


@piece("RoadWarrior", "hips")
def roadwarrior_hips():
    o = P([(-34, -10), (34, -10), (37, 22), (-37, 22)], RW_D)
    o += bar(-35, -18, 35, -6, "#1e140c", 4) + P([(-7, -19), (7, -19), (7, -5), (-7, -5)], BUCKLE, 3)
    # Gear Revision D2: a tasset on each hip. The hips piece has no back view, so a one-sided tasset swapped sides
    # whenever the crew turned around; the asymmetry stays in the pauldron, thigh plate and knee guard.
    o += scrap([(-40, -8), (-18, -8), (-22, 26), (-42, 30)], RUST)
    o += scrap([(18, -8), (40, -8), (42, 30), (22, 26)], RUST)
    o += slab([(8, -10), (34, -10), (37, 22), (12, 22)], 0.4)
    return o


def rw_thigh(plate):
    o = limb(19, 15, -6, 95, RW_D, 0.4, g.RIM, bl=14)
    o += line("M-6,10 L-3,60", 3, 0.6)
    o += bar(-20, 24, 20, 30, RW, 3) + bar(-17, 62, 17, 68, RW, 3)
    if plate:
        o += scrap([(-14, 32), (14, 32), (12, 60), (-12, 60)])
    return o


@piece("RoadWarrior", "thigh")
def roadwarrior_thigh():
    return rw_thigh(False)


@piece("RoadWarrior", "thigh_R")
def roadwarrior_thigh_r():
    return rw_thigh(True)


def rw_shin(guard):
    o = limb(15, 12, -4, 92, RW_D, 0.42, g.RIM, bl=11)
    o += bar(-14, 40, 14, 46, RW, 3) + bar(-13, 66, 13, 72, RW, 3)
    if guard:
        o += scrap([(-12, 2), (12, 2), (10, 62), (-10, 62)], SCRAP)
        o += P([(-14, -6), (14, -6), (12, 12), (-12, 12)], RUST, 4)                            # knee cop
    return o


@piece("RoadWarrior", "shin")
def roadwarrior_shin():
    return rw_shin(False)


@piece("RoadWarrior", "shin_L")
def roadwarrior_shin_l():
    return rw_shin(True)


@piece("RoadWarrior", "boot")
def roadwarrior_boot():
    o = boot_shape("#2a1a10")
    o += bar(-17, -22, 15, -16, RW, 3) + bar(-17, -8, 15, -2, RW, 3)
    return o


@g.display("RoadWarrior")
def roadwarrior_display():
    return set_display("RoadWarrior", sleeve="sleeve_L", thigh="thigh_R", shin="shin_L")


# ================================================================== MotorcycleLeatherSuit (Torso + Arms + Legs)
ML, ML_A, ML_L, ML_RED = "#1a1a1a", "#34343c", "#4a4a54", "#a8281e"


def ml_torso(back=False):
    o = P(TB, ML)
    o += P([(-49, -116), (-18, -127), (-14, -112), (-44, -100)], ML_A, 4) + P([(49, -116), (18, -127), (14, -112), (44, -100)], ML_A, 4)
    if back:
        o += P([(-30, -104), (30, -104), (24, -40), (0, -30), (-24, -40)], ML_A, 4.5)          # spine protector hump
        for y in (-88, -72, -56):
            o += line(f"M-22,{y} L22,{y}", 2.5, 0.8, "#15110c")
        o += line("M-34,-20 L34,-20", 4, 0.9, ML_RED)
    else:
        o += P([(-18, -127), (0, -119), (18, -127), (14, -136), (0, -128), (-14, -136)], ML_A, 3.5)   # collar
        o += P([(-34, -96), (-8, -96), (-10, -56), (-32, -60)], ML_A, 4) + P([(34, -96), (14, -96), (16, -56), (32, -60)], ML_A, 4)
        o += line("M-2,-118 L12,-70 L4,2", 3, 0.95, "#b8bcc4")                               # zip
        o += line("M-37,-30 L-6,-24 M16,-22 L37,-28", 4, 0.95, ML_RED)                        # race stripe
        o += line("M-26,-88 L-14,-88", 2.5, 0.8, "#8a8e98")
    o += P([(-37, 6), (37, 6), (37, -6), (-37, -6)], ML_A, 4)                                  # waist band
    o += slab(TB_SLAB, 0.35) + rim(TB_RIM, COLD, 3.5, 0.9)
    return o


@armor("MotorcycleLeatherSuit")
def leathersuit():
    return ml_torso()


@piece("MotorcycleLeatherSuit", "back")
def leathersuit_back():
    return ml_torso(True)


@piece("MotorcycleLeatherSuit", "sleeve")
def leathersuit_sleeve():
    o = P([(-19, -12), (17, -14), (21, 36), (-18, 40)], ML)
    o += P([(-21, -14), (0, -22), (19, -16), (22, 10), (0, 16), (-20, 12)], ML_A)              # shoulder armour cup
    o += line("M-14,-4 L14,-6 M-14,6 L15,4", 2.5, 0.85, "#15110c")
    o += line("M-17,34 L20,30", 4, 0.95, ML_RED)
    o += slab([(4, -20), (19, -16), (22, 10), (21, 36), (8, 38), (10, 0)], 0.4) + rim("M-17,-8 L-16,30", COLD, 3, 0.9)
    return o


@piece("MotorcycleLeatherSuit", "upperarm")
def leathersuit_upperarm():
    return limb(12, 11, -6, 67, ML, 0.35, COLD) + line("M-6,10 L-5,56", 2.5, 0.8, ML_L)


@piece("MotorcycleLeatherSuit", "forearm")
def leathersuit_forearm():
    o = limb(11, 10, -4, 60, ML, 0.35, COLD)
    o += P([(-12, -8), (12, -8), (11, 14), (0, 18), (-11, 14)], ML_A, 4.5)                     # elbow cup
    o += P([(-8, 22), (8, 22), (7, 44), (-7, 44)], ML_A, 3.5)                                  # forearm plate
    o += line("M-11,52 L10,52", 3.5, 0.95, ML_RED)
    return o


@piece("MotorcycleLeatherSuit", "hand")
def leathersuit_hand():
    o = P([(-12, -4), (9, -6), (14, 9), (10, 24), (-7, 24), (-13, 12)], ML, 6)
    o += P([(-9, 2), (8, 0), (10, 8), (-8, 10)], ML_A, 3)                                       # knuckle armour
    o += line("M-8,14 L8,13 M-7,19 L8,19", 2.5, 0.8, ML_L)
    return o


@piece("MotorcycleLeatherSuit", "hips")
def leathersuit_hips():
    o = P([(-35, -12), (35, -12), (38, 22), (-38, 22)], ML)
    o += slab([(8, -12), (35, -12), (38, 22), (12, 22)], 0.35) + line("M-2,-8 L2,18", 3, 0.8, ML_L)
    o += rim("M-33,-8 L-35,18", COLD, 3, 0.85)
    return o


@piece("MotorcycleLeatherSuit", "thigh")
def leathersuit_thigh():
    o = limb(20, 15, -6, 95, ML, 0.35, COLD, bl=14)
    o += line("M17,-2 L13,90", 3.5, 0.95, ML_RED)                                             # side stripe
    o += P([(-14, 20), (12, 20), (10, 54), (-12, 54)], ML_A, 3.5)                              # thigh panel
    return o


@piece("MotorcycleLeatherSuit", "shin")
def leathersuit_shin():
    o = limb(16, 12, -4, 92, ML, 0.35, COLD, bl=11)
    o += P([(-16, -10), (16, -10), (14, 18), (0, 24), (-14, 18)], ML_A)                         # knee slider
    o += line("M-10,4 L10,4", 2.5, 0.8, "#15110c") + line("M-10,-2 L-4,-4", 2.5, 0.8, "#8a8e98")
    return o


@piece("MotorcycleLeatherSuit", "boot")
def leathersuit_boot():
    o = boot_shape("#202024", top=-40)
    o += P([(-14, -32), (8, -32), (8, -12), (-14, -12)], ML_A, 3) + line("M-17,-20 L15,-20", 3, 0.9, ML_RED)
    return o


@g.display("MotorcycleLeatherSuit")
def leathersuit_display():
    return set_display("MotorcycleLeatherSuit", boot=True, hand=True)


# ================================================================== KevlarTrenchCoat (Torso + Arms + Legs, long coat)
KC, KC_L, KC_D, TROUSER = "#403326", "#5c4a38", "#2a2018", "#2e2c2a"


def kc_torso(back=False):
    o = P(TB, KC)
    if back:
        o += P([(-22, -128), (22, -128), (26, -114), (-26, -114)], KC_L, 4)                     # turned-up collar
        o += line("M0,-112 L0,6", 3, 0.6)
        o += P([(-26, -96), (26, -96), (30, -78), (-30, -78)], KC_L, 3.5)                       # storm yoke
    else:
        o += P([(-12, -122), (12, -122), (0, -88)], SHIRT, 4)                                  # shirt in the V
        o += P([(-18, -127), (-12, -122), (0, -88), (-4, -78), (-28, -100), (-26, -132)], KC_L, 4)   # lapels
        o += P([(18, -127), (12, -122), (0, -88), (4, -78), (28, -100), (26, -132)], KC_L, 4)
        o += line("M2,-80 L6,4", 3, 0.8)                                                      # front edge
        for y in (-66, -46):
            o += dot(-10, y, 3.4, KC_D) + dot(16, y, 3.4, KC_D)
    o += P([(-39, -30), (39, -30), (39, -20), (-39, -20)], KC_D, 4)                            # belt
    if not back:
        o += P([(-8, -32), (6, -32), (6, -18), (-8, -18)], "#a89060", 3)
    o += slab(TB_SLAB, 0.4) + rim(TB_RIM, g.RIM, 3.5, 0.85)
    return o


@armor("KevlarTrenchCoat")
def trenchcoat():
    return kc_torso()


@piece("KevlarTrenchCoat", "back")
def trenchcoat_back():
    return kc_torso(True)


@piece("KevlarTrenchCoat", "sleeve")
def trenchcoat_sleeve():
    o = P([(-20, -12), (17, -14), (22, 38), (-19, 42)], KC)
    o += P([(-16, -12), (14, -14), (14, -5), (-16, -3)], KC_L, 3.5) + rivets([(10, -9)], "#a89060", 2)   # epaulette
    o += slab([(3, -13), (17, -14), (22, 38), (8, 40)], 0.42) + rim("M-16,-4 L-15,34", g.RIM, 3, 0.85)
    return o


@piece("KevlarTrenchCoat", "upperarm")
def trenchcoat_upperarm():
    return limb(13, 12, -6, 67, KC, 0.42, g.RIM) + line("M-5,12 L-4,58", 2.5, 0.6)


@piece("KevlarTrenchCoat", "forearm")
def trenchcoat_forearm():
    o = limb(12, 12, -5, 58, KC, 0.42, g.RIM)
    o += P([(-13, 44), (13, 44), (13, 60), (-13, 60)], KC_L, 4)                                 # cuff
    o += bar(-13, 48, 13, 53, KC_D, 2.5)
    return o


@piece("KevlarTrenchCoat", "hips")
def trenchcoat_hips():
    # Gear Revision D8: the skirt flared to 46 and covered the far hand hanging beside the hip; it now falls straight.
    o = P([(-38, -12), (38, -12), (39, 44), (-39, 44)], KC)                                   # coat skirt top
    o += line("M2,-8 L3,42", 3, 0.8)
    o += slab([(10, -12), (38, -12), (39, 44), (14, 44)], 0.4) + rim("M-36,-8 L-37,40", g.RIM, 3, 0.85)
    return o


@piece("KevlarTrenchCoat", "thigh")
def trenchcoat_thigh():
    o = P([(-24, -8), (24, -8), (30, 100), (-28, 100)], KC)                                   # coat skirt panel
    o += line("M-4,10 L-6,96", 2.5, 0.55)
    o += slab([(6, -8), (24, -8), (30, 100), (10, 100)], 0.4) + rim("M-22,-2 L-25,94", g.RIM, 3, 0.85)
    return o


@piece("KevlarTrenchCoat", "shin")
def trenchcoat_shin():
    o = limb(14, 11, -3, 91, TROUSER, 0.42, bl=10)
    # coat hem down to mid-shin: no ink along its top, so it runs on from the thigh's skirt panel
    o += flat([(-29, -8), (29, -8), (31, 32), (-30, 32)], KC)
    o += P([(-30, 25), (31, 25), (31, 32), (-30, 32)], KC_D, 3)
    o += slab([(8, -8), (29, -8), (31, 25), (12, 25)], 0.4) + rim("M-26,-4 L-27,22", g.RIM, 3, 0.85)
    o += line("M-29,-8 L-30,32 L31,32 L29,-8", g.SW, 1)
    return o


@g.display("KevlarTrenchCoat")
def trenchcoat_display():
    return set_display("KevlarTrenchCoat")


# ================================================================== TacticalBodyArmor (all four)
TA, TA_SH, TA_L, TA_D, PAD, BOOT_T, BALA = "#404733", "#2a2d24", "#59614a", "#262a1e", "#1c1e1a", "#5a4a36", "#24261f"
# LEV-89 (audit D11): at 128 px the set's dark fills sit under its icon ink and the icon read 6.7 % colour (floor 7 %).
# The straps, pouch flaps and pads' webbing are a light coyote (WEB) and the mag pouches a lighter olive (TA_P), so
# the carrier front and the limb guards keep colour through the heavy icon ink.
WEB, TA_P = "#8a7f5a", "#76805c"


def ta_torso(back=False):
    o = P(TB, TA_SH)                                                                           # combat shirt
    o += P([(-18, -127), (0, -119), (18, -127), (14, -134), (0, -128), (-14, -134)], TA_SH, 3.5)
    carrier = [(-36, -2), (36, -2), (38, -40), (40, -98), (32, -118), (18, -116), (14, -100), (0, -96), (-14, -100), (-18, -116), (-32, -118), (-40, -98), (-38, -40)]
    if back:
        carrier = [(-36, -2), (36, -2), (38, -40), (40, -98), (32, -118), (0, -114), (-32, -118), (-40, -98), (-38, -40)]
    o += P(carrier, TA)
    if back:
        o += P([(-22, -92), (22, -92), (24, -44), (-24, -44)], TA_L, 4.5)                     # hydration pouch
        o += P([(-10, -112), (10, -112), (8, -100), (-8, -100)], PAD, 3.5)
    else:
        for y in (-84, -72):
            o += line(f"M-30,{y} L30,{y}", 3, 0.9, WEB)                                         # MOLLE
        o += P([(-20, -94), (-4, -94), (-4, -80), (-20, -80)], WEB, 2.5)                       # patch (LEV-89: was PAD)
        for x in (-26, -8, 10):                                                                 # mag pouches
            o += P([(x, -44), (x + 16, -44), (x + 16, -14), (x, -14)], TA_P, 4)
            o += P([(x - 1, -48), (x + 17, -48), (x + 17, -38), (x - 1, -38)], WEB, 3)
    o += bar(-39, -36, 39, -30, WEB, 3)
    o += slab([(14, -112), (32, -118), (40, -98), (38, -40), (36, -2), (16, -2), (22, -60), (18, -96)], 0.42)
    o += rim("M-41,-96 L-37,-40 L-35,-6", "#a8b890", 3.5, 0.8)
    return o


@armor("TacticalBodyArmor")
def tactical():
    return ta_torso()


@piece("TacticalBodyArmor", "back")
def tactical_back():
    return ta_torso(True)


TA_HELM = [(-35, -50), (-34, -74), (-21, -92), (0, -97), (21, -92), (34, -74), (35, -50), (30, -46), (26, -58), (0, -63), (-26, -58), (-30, -46)]


@piece("TacticalBodyArmor", "head")
def tactical_head():
    o = P([(-27, -60), (27, -60), (28, -24), (20, -4), (0, 4), (-20, -4), (-28, -24)], BALA)                   # balaclava
    o += P([(-37, -54), (-26, -54), (-26, -22), (-36, -22)], PAD, 4) + P([(37, -54), (26, -54), (26, -22), (36, -22)], PAD, 4)   # headset cups
    o += P([(-27, -60), (27, -60), (29, -30), (18, -8), (0, -2), (-18, -8), (-29, -30)], "#2c2e2a")   # gas mask
    o += ell(-12, -42, 9, 9, "#8a7a5a", 4.5) + ell(12, -42, 9, 9, "#8a7a5a", 4.5)             # lenses (A27: smoked amber, was teal)
    o += line("M-16,-46 L-12,-48", 2, 0.9, "#ffffff") + line("M8,-46 L12,-48", 2, 0.9, "#ffffff")
    o += P([(-11, -22), (11, -22), (13, -4), (8, 4), (-8, 4), (-13, -4)], "#4a4e44", 4.5)       # filter canister
    o += line("M-8,-14 L8,-14 M-8,-7 L8,-7", 2.5, 0.85)
    o += P(TA_HELM, TA)                                                                        # combat helmet
    o += P([(-7, -94), (7, -94), (8, -80), (-8, -80)], PAD, 3)                                 # NVG mount
    o += line("M-30,-66 L30,-66", 2.5, 0.6, TA_D)
    o += slab([(8, -96), (21, -92), (34, -74), (35, -50), (30, -46), (26, -58), (14, -62), (16, -88)], 0.4)
    o += rim("M-32,-72 L-33,-52", "#a8b890", 3.5, 0.85)
    return o


@piece("TacticalBodyArmor", "head_side")
def tactical_side():
    o = P([(-30, -62), (10, -62), (28, -40), (30, -14), (18, 2), (-6, 2), (-20, -10), (-30, -30)], BALA)           # balaclava
    o += P([(-6, -48), (6, -48), (6, -24), (-6, -24)], PAD, 4)                                 # headset cup
    o += P([(8, -60), (30, -58), (34, -38), (30, -20), (18, -6), (4, -6), (10, -30)], "#2c2e2a")   # mask
    o += ell(26, -44, 5, 8, "#8a7a5a", 4)
    o += P([(24, -24), (36, -28), (44, -18), (40, -6), (28, -6)], "#4a4e44", 4.5)              # canister forward
    o += line("M32,-22 L40,-12", 2.5, 0.85)
    o += line("M-4,-36 L10,-36", 4, 1, PAD)                                                   # mask strap
    o += P([(-36, -50), (-32, -76), (-15, -94), (8, -97), (26, -86), (34, -64), (30, -56), (10, -60), (-12, -58), (-24, -46)], TA)
    o += P([(18, -92), (28, -86), (24, -78), (16, -84)], PAD, 3)                               # NVG mount
    o += slab([(-15, -94), (-32, -76), (-36, -50), (-24, -46), (-20, -70)], 0.4)
    o += rim("M-2,-93 L14,-92", "#a8b890", 3, 0.85)
    return o


@piece("TacticalBodyArmor", "head_back")
def tactical_back_head():
    o = P([(-27, -60), (27, -60), (28, -24), (20, -6), (0, -2), (-20, -6), (-28, -24)], BALA)                   # balaclava
    o += line("M-30,-40 L30,-40 M-28,-24 L28,-24", 5, 1, PAD)                                   # mask straps
    o += P([(-37, -54), (-26, -54), (-26, -22), (-36, -22)], PAD, 4) + P([(37, -54), (26, -54), (26, -22), (36, -22)], PAD, 4)
    o += P([(-35, -50), (-34, -74), (-21, -92), (0, -97), (21, -92), (34, -74), (35, -50), (24, -46), (0, -44), (-24, -46)], TA)
    o += P([(-10, -62), (10, -62), (10, -52), (-10, -52)], PAD, 3)                             # strobe pouch
    o += slab([(8, -96), (21, -92), (34, -74), (35, -50), (24, -46), (14, -60), (16, -88)], 0.4)
    o += rim("M-32,-72 L-33,-52", "#a8b890", 3.5, 0.85)
    return o


@piece("TacticalBodyArmor", "sleeve")
def tactical_sleeve():
    o = P([(-18, -10), (16, -12), (20, 34), (-17, 38)], TA_SH)
    o += P([(-21, -16), (0, -22), (19, -16), (21, 18), (-20, 20)], TA)                          # shoulder guard
    o += P([(-12, -6), (8, -8), (8, 6), (-12, 8)], WEB, 2.5)                                   # flag patch (LEV-89: was PAD)
    o += slab([(4, -20), (19, -16), (21, 18), (8, 19)], 0.42) + rim("M-17,-10 L-17,14", "#a8b890", 3, 0.8)
    return o


@piece("TacticalBodyArmor", "upperarm")
def tactical_upperarm():
    o = limb(12, 11, -6, 67, TA_SH, 0.4)
    o += P([(-13, 14), (13, 14), (12, 50), (-12, 50)], TA, 4.5)                                # arm guard
    o += slab([(4, 14), (13, 14), (12, 50), (5, 50)], 0.38) + rim("M-10,18 L-9,46", "#a8b890", 3, 0.8)
    return o


@piece("TacticalBodyArmor", "forearm")
def tactical_forearm():
    o = limb(11, 10, -4, 60, TA_SH, 0.4)
    o += P([(-12, 18), (12, 18), (10, 50), (-10, 50)], TA, 4.5)                                 # forearm guard
    o += P([(-13, -10), (13, -10), (12, 12), (0, 16), (-12, 12)], PAD)                          # elbow pad
    o += slab([(4, 18), (12, 18), (10, 50), (4, 50)], 0.38)
    return o


@piece("TacticalBodyArmor", "hand")
def tactical_hand():
    o = P([(-12, -4), (9, -6), (14, 9), (10, 24), (-7, 24), (-13, 12)], PAD, 6)
    o += line("M-8,10 L8,8 M-7,16 L8,15", 2.5, 0.8, "#4a4e44") + P([(-12, -6), (9, -8), (9, 0), (-12, 2)], TA, 3)
    return o


@piece("TacticalBodyArmor", "hips")
def tactical_hips():
    o = P([(-35, -10), (35, -10), (38, 22), (-38, 22)], "#3c4232")
    o += bar(-37, -20, 37, -6, TA, 4) + P([(-6, -20), (6, -20), (6, -6), (-6, -6)], PAD, 3)    # battle belt
    o += P([(20, -14), (34, -14), (34, 8), (20, 8)], TA_L, 3.5)                                 # dump pouch
    o += slab([(8, -10), (35, -10), (38, 22), (12, 22)], 0.4)
    return o


@piece("TacticalBodyArmor", "thigh")
def tactical_thigh():
    o = limb(20, 15, -6, 95, "#3c4232", 0.4, None, bl=14)
    o += line("M-6,10 L-3,60", 3, 0.6)
    o += P([(-15, 20), (14, 20), (12, 66), (-13, 66)], TA, 4.5)                                 # leg guard
    o += bar(-19, 30, 19, 35, WEB, 2.5) + bar(-17, 56, 17, 61, WEB, 2.5)        # LEV-89: webbing straps (were PAD)
    o += slab([(5, 20), (14, 20), (12, 66), (5, 66)], 0.38) + rim("M-12,24 L-10,62", "#a8b890", 3, 0.8)
    return o


@piece("TacticalBodyArmor", "shin")
def tactical_shin():
    o = limb(15, 12, -4, 92, "#3c4232", 0.42, None, bl=11)
    o += P([(-11, 18), (11, 18), (9, 66), (-9, 66)], TA, 4.5)                                   # shin guard
    o += P([(-16, -10), (16, -10), (15, 14), (0, 20), (-15, 14)], PAD)                          # knee pad
    o += rim("M-8,22 L-7,62", "#a8b890", 3, 0.8)
    return o


@piece("TacticalBodyArmor", "boot")
def tactical_boot():
    o = boot_shape(BOOT_T, top=-36)
    o += line("M-12,-28 L10,-28 M-12,-18 L10,-18", 2.5, 0.8)
    return o


@g.display("TacticalBodyArmor")
def tactical_display():
    return set_display("TacticalBodyArmor", head=True, boot=True, hand=True)


# ================================================================== FullPlate (all four)
FP, FP_L, FP_D, FP_S = "#b3b8c7", "#dde1ea", "#7c8290", "#4a2e1a"


def fp_torso(back=False):
    o = P(TB, FP_D)                                                                            # mail / arming layer
    o += P([(-24, -132), (24, -132), (30, -114), (0, -106), (-30, -114)], FP, 4.5)             # gorget
    for i, y in enumerate((-10, 2)):                                                           # faulds
        w = 40 + i * 3
        o += P([(-w, y - 2), (w, y - 2), (w + 2, y + 12), (-w - 2, y + 12)], shade(FP, 0.88 - i * 0.06), 4)
    plate = [(-37, -10), (37, -10), (41, -50), (45, -100), (32, -116), (0, -108), (-32, -116), (-45, -100), (-41, -50)]
    o += P(plate, FP)
    if back:
        o += line("M0,-104 L0,-14", 3, 0.6)
    else:
        o += line("M0,-106 L0,-12", 4.5, 0.9) + line("M-38,-56 Q0,-42 38,-56", 3, 0.6)
        o += flat([(-30, -98), (-20, -100), (-12, -62), (-22, -44), (-32, -62)], FP_L, 0.95)
        o += line("M-26,-94 L-18,-64", 2.5, 0.95, "#ffffff")
    o += rivets([(-34, -104), (34, -104), (-38, -16), (38, -16), (-18, -122), (18, -122)], "#f4f2ee", 2.2)
    o += slab([(12, -110), (32, -116), (45, -100), (41, -50), (37, -10), (14, -10), (20, -56), (14, -96)], 0.4)
    o += rim("M-42,-96 L-38,-50 L-35,-14", g.RIM, 3.5, 0.85)
    return o


@armor("FullPlate")
def fullplate():
    return fp_torso()


@piece("FullPlate", "back")
def fullplate_back():
    return fp_torso(True)


FP_HELM = [(-33, -48), (-31, -76), (-18, -93), (0, -98), (18, -93), (31, -76), (33, -48), (31, -14), (20, 2), (0, 8), (-20, 2), (-31, -14)]


@piece("FullPlate", "head")
def fullplate_head():
    o = P(FP_HELM, FP)
    o += line("M0,-96 L0,6", 4.5, 0.9)                                                         # ridge
    o += P([(-26, -54), (26, -54), (26, -42), (-26, -42)], INK, 2)                             # eye slit
    o += P([(-2, -55), (2, -55), (2, -41), (-2, -41)], FP_D, 1.5)
    for x, y in ((8, -26), (14, -26), (8, -18), (14, -18), (20, -22), (8, -10), (14, -10)):     # breaths
        o += dot(x, y, 1.8, INK)
    o += flat([(-24, -86), (-14, -90), (-14, -60), (-26, -62)], FP_L, 0.95) + line("M-22,-84 L-18,-64", 2.5, 0.95, "#ffffff")
    o += rivets([(-29, -48), (29, -48)], "#f4f2ee", 2.2)
    o += slab([(6, -96), (18, -93), (31, -76), (33, -48), (31, -14), (20, 2), (6, 6), (12, -40), (10, -80)], 0.38)
    o += rim("M-30,-72 L-31,-48 L-29,-18", g.RIM, 3.5, 0.85)
    return o


@piece("FullPlate", "head_side")
def fullplate_side():
    o = P([(-36, -48), (-31, -78), (-14, -96), (8, -98), (26, -88), (34, -66), (37, -40), (38, -14), (28, 2), (6, 8), (-18, 4), (-32, -10), (-38, 2), (-37, -26)], FP)
    o += P([(14, -54), (37, -54), (37, -42), (16, -42)], INK, 2)                               # eye slit
    o += line("M4,-98 L34,-60 L38,-14", 3, 0.6)                                                # visor edge
    o += ell(0, -48, 5, 5, FP_L, 3) + rivets([(0, -48)], "#f4f2ee", 2)                         # visor pivot
    for x, y in ((24, -26), (30, -26), (24, -18), (30, -18)):
        o += dot(x, y, 1.8, INK)
    o += slab([(-14, -96), (-31, -78), (-36, -48), (-37, -26), (-38, 2), (-32, -10), (-24, -40), (-20, -76)], 0.38)
    o += line("M10,-92 L20,-86", 2.5, 0.95, "#ffffff")
    return o


@piece("FullPlate", "head_back")
def fullplate_back_head():
    o = P([(-33, -48), (-31, -76), (-18, -93), (0, -98), (18, -93), (31, -76), (33, -48), (33, -16), (38, 0), (0, 4), (-38, 0), (-33, -16)], FP)
    o += line("M0,-96 L0,2", 4.5, 0.9) + line("M-34,-16 L34,-16", 3, 0.7)                     # ridge, neck guard
    o += rivets([(-26, -20), (26, -20), (-14, -20), (14, -20)], "#f4f2ee", 2)
    o += slab([(6, -96), (18, -93), (31, -76), (33, -48), (33, -16), (38, 0), (8, 2), (12, -50)], 0.38)
    o += rim("M-30,-72 L-31,-48 L-31,-18", g.RIM, 3.5, 0.85)
    return o


@piece("FullPlate", "sleeve")
def fullplate_sleeve():
    o = ""
    for i, (y0, y1, w) in enumerate(((14, 26, 19), (4, 16, 21))):                              # lower lames
        o += P([(-w, y0), (w, y0 - 2), (w + 1, y1), (-w + 1, y1 + 2)], shade(FP, 0.9 - i * 0.05), 4)
    o += P([(-25, -14), (-6, -26), (14, -24), (25, -10), (25, 8), (-24, 10)], FP)               # pauldron dome
    o += line("M-18,-4 L20,-6", 3, 0.6)
    o += flat([(-18, -12), (-8, -20), (-10, -6), (-18, -2)], FP_L, 0.95)
    o += rivets([(-18, 4), (18, 2)], "#f4f2ee", 2)
    o += slab([(6, -24), (14, -24), (25, -10), (25, 8), (21, 16), (20, 26), (8, 28), (10, -6)], 0.38)
    o += rim("M-22,-10 L-21,6", g.RIM, 3, 0.85)
    return o


@piece("FullPlate", "upperarm")
def fullplate_upperarm():
    o = limb(12, 11, -6, 67, FP_D, 0.4)
    o += P([(-13, 6), (13, 6), (12, 60), (-12, 60)], FP)                                       # rerebrace
    o += line("M-12,32 L12,32", 2.5, 0.7)
    o += slab([(4, 6), (13, 6), (12, 60), (5, 60)], 0.38) + rim("M-10,10 L-9,56", g.RIM, 3, 0.85)
    return o


@piece("FullPlate", "forearm")
def fullplate_forearm():
    o = P([(-12, 10), (12, 10), (11, 58), (-11, 58)], FP)                                       # vambrace
    o += line("M-11,52 L11,52", 2.5, 0.7)
    o += slab([(4, 10), (12, 10), (11, 58), (4, 58)], 0.38) + rim("M-9,14 L-8,54", g.RIM, 3, 0.85)
    o += P([(-17, -6), (-6, -12), (6, -12), (14, -4), (12, 14), (0, 20), (-12, 14)], FP)        # couter (elbow)
    o += ell(0, 2, 6, 6, FP_L, 3)
    return o


@piece("FullPlate", "hand")
def fullplate_hand():
    o = P([(-13, -6), (10, -8), (15, 9), (11, 25), (-8, 25), (-14, 12)], FP, 6)
    o += line("M-10,4 L11,2 M-10,11 L12,10 M-8,18 L10,18", 2.5, 0.85)
    o += slab([(3, -7), (10, -8), (15, 9), (11, 25), (3, 25)], 0.38, False)
    return o


@piece("FullPlate", "hips")
def fullplate_hips():
    o = P([(-34, -10), (34, -10), (37, 20), (-37, 20)], FP_D)
    for i, y in enumerate((-12, 2, 14)):                                                       # fauld hoops / tassets
        w = 38 + i * 3
        o += P([(-w, y), (w, y), (w + 2, y + 14), (-w - 2, y + 14)], shade(FP, 1.0 - i * 0.08), 4.5)
    o += rivets([(-34, 6), (34, 6), (-36, 20), (36, 20)], "#f4f2ee", 2)
    o += slab([(10, -12), (44, -12), (46, 28), (14, 28)], 0.38)
    return o


@piece("FullPlate", "thigh")
def fullplate_thigh():
    o = limb(19, 15, -6, 95, FP_D, 0.4, None, bl=14)
    o += P([(-20, 2), (20, 2), (16, 84), (-15, 84)], FP)                                       # cuisse
    o += line("M-2,8 L0,78", 3, 0.6)
    o += flat([(-16, 8), (-8, 8), (-8, 60), (-14, 60)], FP_L, 0.9)
    o += slab([(6, 2), (20, 2), (16, 84), (7, 84)], 0.38) + rim("M-17,6 L-13,80", g.RIM, 3, 0.85)
    return o


@piece("FullPlate", "shin")
def fullplate_shin():
    o = P([(-15, 10), (15, 10), (12, 92), (-11, 92)], FP)                                       # greave
    o += line("M0,16 L0,86", 3.5, 0.75)
    o += slab([(5, 10), (15, 10), (12, 92), (5, 92)], 0.38) + rim("M-12,14 L-9,88", g.RIM, 3, 0.85)
    o += P([(-20, -4), (-8, -12), (8, -12), (20, -4), (16, 14), (0, 20), (-16, 14)], FP)        # poleyn (knee)
    o += ell(0, 3, 6, 6, FP_L, 3)
    return o


@piece("FullPlate", "boot")
def fullplate_boot():
    o = boot_shape(FP, top=-30, sole=FP_D)
    o += line("M14,2 L16,18 M22,5 L24,18 M30,8 L31,18", 2.5, 0.85)                            # sabaton lames
    o += line("M-16,-14 L14,-14", 2.5, 0.7)
    return o


@g.display("FullPlate")
def fullplate_display():
    return set_display("FullPlate", head=True, boot=True, hand=True)


# ================================================================== HazmatSuit (all four)
HZ, HZ_D, HZ_L, BLK, VIS = "#e6cc26", "#b89e1a", "#f4e27a", "#1e1e1e", "#a8c4c8"


def hz_torso(back=False):
    o = P(TB, HZ)
    o += P([(-30, -134), (30, -134), (40, -114), (0, -108), (-40, -114)], HZ, 5)                # hood skirt / collar
    if back:
        o += line("M0,-106 L0,4", 3, 0.5) + line("M-30,-90 L-20,-60 M30,-90 L20,-60", 2.5, 0.45)
        o += P([(-14, -94), (14, -94), (14, -76), (-14, -76)], BLK, 3)                          # back label
        o += P([(-8, -90), (8, -90), (0, -80)], HZ, 2)
    else:
        o += P([(-6, -108), (8, -108), (8, 2), (-6, 2)], HZ_D, 4)                              # zip storm flap
        o += line("M1,-104 L1,-2", 2.5, 0.7, "#5a5a5a")
        o += line("M-34,-60 L-14,-50 M34,-62 L18,-48 M-30,-24 L-12,-18", 2.5, 0.5)              # folds
        o += P([(-30, -94), (-14, -94), (-14, -80), (-30, -80)], BLK, 3)                        # hazard badge
        o += P([(-26, -84), (-18, -84), (-22, -92)], HZ, 2)
    o += P([(-38, -30), (38, -30), (38, -22), (-38, -22)], BLK, 3)                             # waist tape
    o += slab(TB_SLAB, 0.32) + rim(TB_RIM, "#ffffff", 3, 0.7)
    return o


@armor("HazmatSuit")
def hazmat():
    return hz_torso()


@piece("HazmatSuit", "back")
def hazmat_back():
    return hz_torso(True)


@piece("HazmatSuit", "head")
def hazmat_head():
    hood = [(-37, -46), (-35, -74), (-21, -93), (0, -98), (21, -93), (35, -74), (37, -46), (37, -10), (31, 8), (-31, 8), (-37, -10)]
    o = P(hood, HZ)
    o += P([(-25, -68), (25, -68), (27, -26), (19, -14), (-19, -14), (-27, -26)], VIS, 5)       # visor
    o += flat([(-25, -36), (27, -36), (27, -26), (19, -14), (-19, -14), (-27, -26)], "#5a7a80", 0.6)
    o += line("M-18,-62 L-8,-62 M-20,-54 L-14,-54", 2.5, 0.95, "#ffffff")
    o += P([(-9, -10), (9, -10), (11, 4), (-11, 4)], BLK, 3.5)                                  # exhale valve
    o += line("M-30,-80 L-20,-88 M30,-82 L24,-60", 2.5, 0.5)
    o += slab([(8, -97), (21, -93), (35, -74), (37, -46), (37, -10), (31, 8), (24, 8), (27, -26), (25, -68), (14, -82)], 0.32)
    o += rim("M-34,-72 L-35,-46 L-35,-14", "#ffffff", 3, 0.7)
    return o


@piece("HazmatSuit", "head_side")
def hazmat_side():
    o = P([(-38, -46), (-33, -76), (-16, -95), (6, -98), (24, -88), (35, -70), (39, -42), (40, -12), (34, 8), (-32, 8), (-40, -20)], HZ)
    o += P([(16, -68), (37, -66), (39, -22), (20, -16)], VIS, 5)
    o += flat([(18, -36), (38, -36), (39, -22), (20, -16)], "#5a7a80", 0.6)
    o += line("M22,-62 L28,-62", 2.5, 0.95, "#ffffff")
    o += P([(30, -12), (42, -12), (42, 2), (30, 2)], BLK, 3.5)
    o += line("M-26,-70 L-10,-40 M-20,-20 L0,-10", 2.5, 0.5)
    o += slab([(-16, -95), (-33, -76), (-38, -46), (-40, -20), (-32, 8), (-20, 8), (-24, -40), (-22, -76)], 0.32)
    return o


@piece("HazmatSuit", "head_back")
def hazmat_back_head():
    o = P([(-37, -46), (-35, -74), (-21, -93), (0, -98), (21, -93), (35, -74), (37, -46), (37, -10), (31, 8), (-31, 8), (-37, -10)], HZ)
    o += line("M0,-96 L0,6", 3, 0.6) + line("M-26,-70 L-16,-30 M26,-70 L16,-30", 2.5, 0.45)
    o += slab([(8, -97), (21, -93), (35, -74), (37, -46), (37, -10), (31, 8), (10, 8), (14, -50)], 0.32)
    o += rim("M-34,-72 L-35,-46 L-35,-14", "#ffffff", 3, 0.7)
    return o


@piece("HazmatSuit", "sleeve")
def hazmat_sleeve():
    o = P([(-21, -12), (18, -14), (24, 38), (-20, 42)], HZ)
    o += line("M-14,10 L10,18 M-12,26 L14,30", 2.5, 0.5)
    o += slab([(4, -13), (18, -14), (24, 38), (10, 40)], 0.32) + rim("M-17,-6 L-16,34", "#ffffff", 3, 0.7)
    return o


@piece("HazmatSuit", "upperarm")
def hazmat_upperarm():
    return limb(14, 13, -6, 67, HZ, 0.32, "#ffffff") + line("M-8,20 L6,26 M-8,44 L6,50", 2.5, 0.5)


@piece("HazmatSuit", "forearm")
def hazmat_forearm():
    o = limb(13, 12, -5, 52, HZ, 0.32, "#ffffff")
    o += P([(-13, 40), (13, 40), (12, 61), (-12, 61)], BLK, 5)                                  # glove gauntlet
    o += bar(-14, 36, 14, 44, "#3a3a3a", 3)                                                     # tape
    return o


@piece("HazmatSuit", "hand")
def hazmat_hand():
    o = P([(-12, -5), (9, -7), (14, 9), (10, 24), (-7, 24), (-13, 12)], BLK, 6)
    o += line("M-8,10 L8,8 M-7,16 L8,15", 2.5, 0.7, "#4a4a4a") + line("M-9,0 L-10,12", 2.5, 0.8, "#6a6a6a")
    return o


@piece("HazmatSuit", "hips")
def hazmat_hips():
    o = P([(-36, -12), (36, -12), (39, 22), (-39, 22)], HZ)
    o += slab([(8, -12), (36, -12), (39, 22), (12, 22)], 0.32) + line("M0,-8 L2,18", 3, 0.6)
    return o


@piece("HazmatSuit", "thigh")
def hazmat_thigh():
    return limb(21, 17, -6, 96, HZ, 0.32, "#ffffff", bl=16) + line("M-8,20 L6,30 M-6,58 L8,66", 2.5, 0.5)


@piece("HazmatSuit", "shin")
def hazmat_shin():
    return limb(17, 14, -4, 92, HZ, 0.32, "#ffffff", bl=13) + line("M-6,20 L6,28", 2.5, 0.5)


@piece("HazmatSuit", "boot")
def hazmat_boot():
    o = boot_shape(BLK, top=-44, sole="#3a3a3a")
    o += bar(-18, -46, 16, -38, "#3a3a3a", 3)                                                   # tape over the cuff
    o += line("M-14,-30 L-14,0", 2.5, 0.7, "#5a5a5a")
    return o


@g.display("HazmatSuit")
def hazmat_display():
    return set_display("HazmatSuit", head=True, boot=True, hand=True)
