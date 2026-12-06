"""Closing Crew - Item Generation Agent: item sprite generator.

Draws every item in the Closing Crew art style (Darkest Dungeon direction: heavy jagged black ink, flat muted
colour blocks, angular hatched shadow slabs, a warm rim line on the lit side) and renders each sprite to its own
transparent PNG through headless Microsoft Edge. Built on Tools/CharacterArt/generate_parts.py: same ink, helpers,
filters, render path, SCALE and PPU, so items sit at the crew's scale (1 art unit = 0.005 world units).

Per item it writes:
  world_<ID>  loot drop / shelf / held view, 3/4 front, pivot at the bottom centre.
              Products are ~0.3-0.45 world units; weapons are their true length (lying on the ground).
  icon_<ID>   UI icon: a 64 x 64 art-unit square rendered at 128 x 128 px, pivot centre, item filling ~80 %,
              angled for drama, with a heavier ink weight so it still reads at 64 px.
  gear_<ID>   weapons and armour only: the crew-rig sprite (grip at 0,0, blade up; armour pivot = Torso joint).
              The four melee weapons, the vest and the riot armour keep the exact bboxes and pivots of
              weapon_* / armor_* in CharacterArt/generate_parts.py so CrewBody.SetGear stays aligned.
plus basket and basket_empty (the customer's 2D hand basket).

World sprites and icons get a solid black ink rim (filters #halo / #haloi) that seals the silhouette in the
crew's ink, like the characters' outline. It replaced the earlier cream halo (user request 2026-11-27): dark items
now read on the night lot through their ground glow, not through a light border. Gear sprites get no rim.
Product world sprites also get a contact shadow under the rim (ground()); weapon world sprites do not (LEV-42, D5).

Juice pass 2 (LEV-84, audit A23-A27):
  A23  every weapon and armour drawing gets an ink silhouette underlay (inked()): each outer edge reads at the crew's
       SW 7 however thin its own stroke, while interior lines keep their 2.5-4.
  A24  item world sprites get a thin LOOT_RIM outside the black ink rim (filter #halol) so they lift off the night lot.
  A25  GEAR_OFFSET fits every hafted weapon's grip to the fist (see grip notes there).
  A26  the alien gear uses the shock greens of the VFX (SHOCK_*), and no other gear carries a cold accent.
  A27  warm(): cold blue-greys on weapons and armour become warm steel, slab shadows a warm umber.
Round 2 (R7, LEV-104): the loot rim is 6-8 units (about 2 screen px) and the contact shadow reaches past it, the filter
regions cover the whole canvas and the hatch line is centred (R5's D20), slabs multiply lit steel to STEEL_SHADOW, solid
dot() / flat() shapes and the knife pommel join the A23 contour, and every held weapon gets a finger layer
(gear_<ID>_fingers, FINGERS).

The item IDs and variant flavours here mirror Scripts/Items/ItemCatalog.cs (the C# source of truth for stats).

usage: python generate_item_parts.py <output dir> [name prefixes...]     (needs Microsoft Edge)
       python generate_item_parts.py <output dir> --json-only [prefixes]  (writes parts.json from the bboxes, no Edge)
       python generate_item_parts.py <output dir> --svg-only [prefixes]   (writes .svg previews, no Edge)
With prefixes only matching sprites are rendered; their entries are merged into an existing parts.json.
"""
import colorsys, json, math, os, re, subprocess, sys, concurrent.futures as cf

EDGE = r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"
SCALE = 2            # px per art unit (same as the crew parts)
PPU = 400            # Unity pixels per unit -> 1 art unit = 0.005 world units
INK = "#15110c"
SW = 7               # heavy ink outline (art units), the crew's weight
RIM = "#e07a4a"      # warm rim line on the lit (screen-left) side, as on the crew torso
HALO = INK          # outer rim around world sprites and icons: black ink, matching the crew outline (was cream)
WHITE = "#f4f2ee"
ICON_BOX = 32        # icon bbox half-size in art units -> 64 units x SCALE 2 = 128 px
ICON_FILL = 0.8      # share of the icon the item fills
ICON_INK = 4.6       # target ink width inside the icon (art units of the 128 px canvas) - heavier than world

K = 1.0              # ink multiplier while drawing (1 for world/gear, >1 for icons so lines survive 64 px)
SIL = False          # True while inked() draws the silhouette underlay: every shape turns into solid ink

def pts(p):
    return " ".join(f"{x:.1f},{y:.1f}" for x, y in p)

def sil_width(sw):
    """A23: underlay stroke of a shape drawn with stroke sw. Its outer half reaches SW - sw / 2 past the shape, so with
    the shape's own inner half the visible contour is SW wide whatever sw is."""
    return max(sw, 2 * SW - sw) * K

def P(p, fill, sw=SW, extra=""):
    if SIL:
        return f'<polygon points="{pts(p)}" fill="{INK}" stroke="{INK}" stroke-width="{sil_width(sw):.2f}" stroke-linejoin="round"/>' if sw else ""
    return f'<polygon points="{pts(p)}" fill="{fill}" stroke="{INK}" stroke-width="{sw * K:.2f}" stroke-linejoin="miter" stroke-miterlimit="3" {extra}/>'

def slab(p, op=0.38, hatch=True):
    if SIL:
        return ""
    o = f'<polygon points="{pts(p)}" fill="#000" opacity="{op}"/>'
    if hatch:
        o += f'<polygon points="{pts(p)}" fill="url(#hatch)"/>'
    return o

def line(d, w=3, op=1.0, col=INK):
    if SIL:   # only solid structural strokes (hoses, wire stocks, handles) are part of the silhouette
        return f'<path d="{d}" fill="none" stroke="{INK}" stroke-width="{max(w, SW) * K:.2f}" stroke-linecap="square"/>' if w >= 4 and op >= 1 else ""
    return f'<path d="{d}" fill="none" stroke="{col}" stroke-width="{w * K:.2f}" opacity="{op}" stroke-linecap="square"/>'

def path(d, fill, sw=SW, extra=""):
    if SIL:
        if not sw:
            return ""
        open_ = fill == "none"   # an open stroke (a stirrup, a loop) gains no fill and only reaches SW
        return (f'<path d="{d}" fill="{"none" if open_ else INK}" stroke="{INK}" '
                f'stroke-width="{(max(sw, SW) * K) if open_ else sil_width(sw):.2f}" stroke-linejoin="round"/>')
    return f'<path d="{d}" fill="{fill}" stroke="{INK}" stroke-width="{sw * K:.2f}" stroke-linejoin="miter" stroke-miterlimit="3" {extra}/>'

def ell(cx, cy, rx, ry, fill, sw=SW, extra=""):
    if SIL:
        return f'<ellipse cx="{cx}" cy="{cy}" rx="{rx}" ry="{ry}" fill="{INK}" stroke="{INK}" stroke-width="{sil_width(sw):.2f}"/>' if sw else ""
    return f'<ellipse cx="{cx}" cy="{cy}" rx="{rx}" ry="{ry}" fill="{fill}" stroke="{INK}" stroke-width="{sw * K:.2f}" {extra}/>'

def dot(cx, cy, r, fill, op=1.0):
    # R7 (A23): a solid dot gets the outer ink of a shape drawn at SW (SW / 2 past its edge); glows and see-through dots
    # stay unlined
    if SIL:
        return f'<circle cx="{cx}" cy="{cy}" r="{r + SW * K / 2:.2f}" fill="{INK}"/>' if op >= 1 and fill != INK else ""
    return f'<circle cx="{cx}" cy="{cy}" r="{r}" fill="{fill}" opacity="{op}"/>'

def flat(p, fill, op=1.0):
    if SIL:   # R7 (A23): as dot(); shadows, tints and highlights (op < 1) stay unlined
        return (f'<polygon points="{pts(p)}" fill="{INK}" stroke="{INK}" stroke-width="{SW * K:.2f}" stroke-linejoin="round"/>'
                if op >= 1 and fill != INK else "")
    return f'<polygon points="{pts(p)}" fill="{fill}" opacity="{op}"/>'

def inked(fn):
    """A23: fn() -> (svg, bbox) with an ink silhouette drawn under it. Gear outlines were 2.5-5.5 (the katana blade
    about a third of the arm's weight); the underlay brings every outer edge to the crew's SW 7 and is hidden
    everywhere inside the drawing, so interior lines keep their weights."""
    global SIL
    SIL = True
    try:
        under, _ = fn()
    finally:
        SIL = False
    body, tight = fn()
    return under + body, tight

# A27: weapons and armour in warm steel. Every low-saturation blue-grey (hue 180-260, saturation <= 0.25) keeps its
# lightness and turns to the steel hue of STEEL_LIT; the black of the slab shadows becomes a warm umber. Saturated
# colours are paint (the harpoon gun's blue, the football gear's navy) and stay.
# R7: the slabs were #2a1a0e at their 0.3-0.45 opacity, which left lit steel at #827a6e, not the audit's STEEL_SHADOW.
# They now multiply by STEEL_SHADOW, with the opacity scaled so the usual 0.38 slab turns STEEL_LIT into STEEL_SHADOW
# (opacity 0.8). A multiply only darkens: dark paint keeps its hue and never lifts toward the umber.
STEEL_LIT, STEEL_SHADOW = "#b8b4a8", "#5a5048"
SLAB_GAIN = 0.8 / 0.38
_SLAB = re.compile(r'fill="#000" opacity="([0-9.]+)"')

def _warm_slab(m):
    return f'fill="{STEEL_SHADOW}" opacity="{min(1.0, float(m.group(1)) * SLAB_GAIN):.2f}" style="mix-blend-mode:multiply"'

COLD_KEEP = {"ShockRifle", "AlienPlating", "MotorcycleHelmet"}   # the alien gear, and the helmet's navy paint (D5)
_HEX = re.compile(r"#([0-9a-fA-F]{6})\b")

def _warm_hex(m):
    r, g_, b = (int(m.group(1)[i:i + 2], 16) / 255 for i in (0, 2, 4))
    h, l, s = colorsys.rgb_to_hls(r, g_, b)
    if not (b > r + 0.01 and 180 <= h * 360 <= 260 and s <= 0.25):
        return m.group(0)
    c = colorsys.hls_to_rgb(45 / 360, l, min(max(s, 0.08), 0.14))
    return "#" + "".join(f"{int(round(v * 255)):02x}" for v in c)

def warm(svg, iid):
    if iid in COLD_KEEP:
        return svg
    return _SLAB.sub(_warm_slab, _HEX.sub(_warm_hex, svg))

def rgb(h):
    h = h.lstrip("#")
    return [int(h[i:i + 2], 16) for i in (0, 2, 4)]

def shade(h, f):
    """Darker (f < 1) or lighter towards white (f > 1) version of a hex colour."""
    c = rgb(h)
    c = [v * f for v in c] if f <= 1 else [v + (255 - v) * (f - 1) for v in c]
    return "#" + "".join(f"{max(0, min(255, int(round(v)))):02x}" for v in c)

def sym(half):
    """Mirror a half profile [(halfwidth, y), ...] listed bottom to top into a closed polygon."""
    return [(-w, y) for w, y in half] + [(w, y) for w, y in reversed(half)]

def cuboid(x0, x1, y0, y1, d, front, top=None, side=None):
    """A box in 3/4 view: front face x0..x1 / y0 (top) .. y1 (bottom), receding up-right by depth d."""
    ox, oy = d * 0.6, -d * 0.5
    top = top or shade(front, 1.18)
    side = side or shade(front, 0.7)
    o = P([(x1, y1), (x1 + ox, y1 + oy), (x1 + ox, y0 + oy), (x1, y0)], side)
    o += slab([(x1, y1), (x1 + ox, y1 + oy), (x1 + ox, y0 + oy), (x1, y0)], 0.3)
    o += P([(x0, y0), (x1, y0), (x1 + ox, y0 + oy), (x0 + ox, y0 + oy)], top)
    o += P([(x0, y0), (x1, y0), (x1, y1), (x0, y1)], front)
    return o

def can(cx, r, top, bot, body, lid="#b8bcc4", ry=None):
    """An upright cylinder (can or tub) with an elliptical lid; returns the body + lid svg."""
    ry = ry or r * 0.3
    x0, x1 = cx - r, cx + r
    o = path(f"M{x0},{top} L{x0},{bot - ry} A{r},{ry} 0 0 0 {x1},{bot - ry} L{x1},{top} Z", body)
    o += slab([(cx + r * 0.45, top + 2), (x1, top), (x1, bot - ry), (cx + r * 0.6, bot - ry * 0.2)], 0.38)
    o += ell(cx, top, r, ry, lid, SW * 0.8)
    return o

def ground(w, op=0.45, depth=4):
    """Contact shadow under a world sprite (drawn outside the halo), reaching depth units below the base. R7: under a
    loot rim it reaches past the rim (see build()), which otherwise hid all but its tips."""
    return flat([(-w * 0.55, 1), (-w * 0.35, -3), (w * 0.4, -3), (w * 0.58, 1), (w * 0.38, depth), (-w * 0.4, depth)], "#000", op)

# ------------------------------------------------------------------ registry
PARTS = {}   # name -> {"body", "bbox", "halo", "under", "kind", "item"}
ITEMS = []   # (id, kind, draw, icon angle, world angle, world scale)
EXTRAS = []  # (name, draw, kind, item, halo, shadow width, scale): sprites drawn as is (pivot 0,0), see sprite()

def add(name, body, bbox, kind, item, halo=None, under="", rim=0):
    PARTS[name] = {"body": body, "bbox": bbox, "halo": halo, "under": under, "kind": kind, "item": item, "rim": rim}

def item(iid, kind, icon_angle=-10, world_angle=0, world_scale=1.0):
    """Registers a drawing: fn() -> (svg body, tight bbox (minx, miny, maxx, maxy)) with the pivot/grip at 0,0.
    kind: Product (the shelf variants and the single-variant crafting and merchant items), Weapon, Armor, or Ammo (an
    ammo box: world sprite and icon only, sized like a product)."""
    def deco(fn):
        ITEMS.append((iid, kind, fn, icon_angle, world_angle, world_scale))
        return fn
    return deco

DISPLAY = {}  # id -> draw used for world_<ID> and icon_<ID> instead of the gear drawing (see display())

def display(iid):
    """Registers fn() -> (svg body, tight bbox) as the world sprite and icon of a weapon or armour whose gear drawing
    is only part of it: an armour set shows its helmet and limb pieces beside the torso piece."""
    def deco(fn):
        DISPLAY[iid] = fn
        return fn
    return deco

def sprite(name, kind, item, halo=None, shadow=0.0, scale=1.0):
    """Registers fn() -> (svg body, tight bbox) rendered as drawn: the pivot is the drawing's 0,0, and the drawing is
    scaled about it by scale (redrawn at K = 1 / scale so the ink stays SW). kind (parts.json):
      piece  armour art for one body part: gear_<ID>_<piece>, drawn in the crew part's own frame (no rim)
      proj   a projectile: proj_<Style>, pointing +x, pivot at its centre
      fx     an effect flipbook frame: fx_<name>_<n>, pivot at its centre
      prop   a world prop: prop_<name>, pivot at the bottom centre, with a contact shadow shadow units wide
    halo: "halo" seals world sprites in the black ink rim; None draws no rim."""
    def deco(fn):
        EXTRAS.append((name, fn, kind, item, halo, shadow, scale))
        return fn
    return deco

def rotated_box(bbox, angle, scale):
    minx, miny, maxx, maxy = bbox
    a = math.radians(angle)
    c, s = math.cos(a), math.sin(a)
    xs, ys = [], []
    for x, y in ((minx, miny), (maxx, miny), (maxx, maxy), (minx, maxy)):
        xs.append((x * c - y * s) * scale)
        ys.append((x * s + y * c) * scale)
    return min(xs), min(ys), max(xs), max(ys)

def place_world(body, bbox, angle, scale):
    """Rotate/scale the drawing so its bottom sits on y = 0 and it is centred on x = 0 (pivot bottom centre)."""
    minx, miny, maxx, maxy = rotated_box(bbox, angle, scale)
    tx, ty = -(minx + maxx) / 2, -maxy
    w, h = maxx - minx, maxy - miny
    g = f'<g transform="translate({tx:.2f},{ty:.2f}) rotate({angle}) scale({scale})">{body}</g>'
    return g, (-w / 2, -h, w / 2, 0.0)

def icon_transform(bbox, angle):
    minx, miny, maxx, maxy = bbox
    cx, cy = (minx + maxx) / 2, (miny + maxy) / 2
    rminx, rminy, rmaxx, rmaxy = rotated_box((minx - cx, miny - cy, maxx - cx, maxy - cy), angle, 1)
    k = ICON_FILL * 2 * ICON_BOX / max(rmaxx - rminx, rmaxy - rminy)
    return k, f"rotate({angle}) scale({k:.4f}) translate({-cx:.2f},{-cy:.2f})"

PRODUCT_MAX = 84     # longest side of a product world sprite in art units (0.42 world units)
BASKET_WIDTH = 120   # the customer's basket is ~0.6 world units wide (about torso width, so it reads as carried)
BASKET_HANDLE = 78   # height of the handle's peak above the basket floor, in basket drawing units (see basket())
MARGIN = 9   # half the ink + halo + jag, around every tight bbox
# A24: a bone rim outside the black ink rim of every item world sprite (loot, shelf stock), never on icons or gear.
# R7: the rim was 3 art units, which measured about 1 screen px. At ortho 12 on a 1080p screen 1 art unit is 0.225 px
# before ItemVisual.LootScale, so the width is set per kind for about 2 px on screen:
#   products, ammo and the small items (loot scale about 1.5): 6 units -> 2.0 px
#   weapons and armour (loot scale 1 for the long ones, up to 1.75 for the Box Cutter): 8 units -> 1.8-3.2 px
# None turns it off.
LOOT_RIM = "#e8d8b0"
LOOT_RIM_W = {"Weapon": 8, "Armor": 8}
LOOT_RIM_W_DEFAULT = 6
WORLD_PAD = 10       # extra margin of world sprites: the widest loot rim plus the A23 silhouette past a thin edge
                     # (MARGIN + WORLD_PAD = 19 art units = ItemVisual.WorldSpriteMargin 0.095)
GEAR_PAD = 4         # A23: margin round the measured GEAR_BBOX for the silhouette past a thin edge (pivot unchanged)

# Item Revision D9: gear drawn smaller than its world sprite (scaled about the grip at 0,0; the ink stays SW).
GEAR_SCALE = {"VodkaFirebomb": 0.75}   # the bottle ran from the fist to the shoulder

# Gear Revision (LEV-73) D3 / D18: gear drawn shifted against its grip, in drawing units (x across, y along the weapon,
# -y toward the muzzle). It moves the pivot (where the fist closes) without touching the world sprite or icon, which
# centre on the bbox. A gun at gearAngle -75..-80 turns -y to screen right (away from the body) and +x to screen down.
#
# A25 (LEV-84): the fist (the hand part x HandScale 1.2) is about 29 x 42 units round the pivot, and the weapon draws on
# the far arm, behind the legs. A hafted weapon gripped at its butt therefore showed nothing below the fist and seemed
# to sprout from the fist's corner. Each one now shows its haft or grip on both sides of the fist: at least 3 units of
# butt past the fist edge, clear of the leg (+x pushes it away from the leg), and at least 5 units of haft or grip
# between the fist and the head. The values are the smallest offsets meeting that at the catalog gearAngle.
# The upgrades share their base weapon's offset. The fist is the front layer: CharacterLook draws Hand_R over Weapon.
GEAR_OFFSET = {
    "Pistol9mm": (6, -10),       # D3: the grip shows below the fist and the slide clears the hip and torso
    "SubmachineGun": (6, -8),    # D18: the fist closes on the pistol grip, not the rear of the receiver
    "RocketLauncher": (-10, -6), # D18: the tube rests on the fist, which holds the pistol grip under it
    "ShockRifle": (-8, 0),       # A25: the receiver rides on the fist, the new pistol grip shows below it
    "Flamethrower": (-4, 0),     # A25: the wand rides on the fist, the longer grip shows below it
    "BoxCutter": (6, 13), "BaseballBat": (7, 8), "Crowbar": (7, 12), "FireAxe": (6, 10),
    "Katana": (8, -9), "GreatAxe": (3, -1), "Morningstar": (6, 7), "Warhammer": (3, 6), "Axe": (6, 8),
    "Glaive": (8, -19), "Gladius": (8, -11), "Machete": (7, -6),   # short grips: guard at the fist edge
    "SharpenedFireAxe": (6, 10), "SharpenedCrowbar": (7, 12), "RazorBat": (7, 8), "BarbedWireBat": (7, 8),
}

# R7 (A25): the finger overlap. CharacterLook draws Hand_R over the Weapon slot, so the fist hid the grip: nothing showed
# the fingers closing round it. gear_<ID>_fingers is a front layer for the crew rig, drawn in the gear sprite's frame and
# with its pivot (the fist centre), so it rides the Weapon bone exactly: four curled fingers across the grip, white for
# the skin tint like the hand part. They reach FINGER_OVERLAP past the grip's ink on both sides (5 sprite px), so the
# fingertips show wrapping the haft where it leaves the fist. The rig draws it over the hand (see R7_HandOff.md).
# Per weapon: (cx, cy, rotation, half): the grip axis crosses (cx, cy) in the drawing frame (before GEAR_OFFSET), the
# rotation turns the finger stack from a haft along y onto the grip axis, and half is half the grip's width to the
# outer edge of its ink. The hafts and stock wrists were measured on the row through the fist centre (resvg render of
# gear_<ID>); the pistol grips follow their _pgrip() polygon (fingers_on_pgrip()).
FINGER_OVERLAP = 2.5
FINGER_COUNT, FINGER_H = 4, 6.0

def fingers_on_pgrip(iid, x0, top, w, h, rake):
    """Fingers across a pistol grip hanging toward +x from (x0, top) (see item_parts_weapons._pgrip): centred where its
    axis passes closest to the fist centre, at least 6 units inside the grip's ends."""
    dx, dy = GEAR_OFFSET.get(iid, (0, 0))
    ax, ay = x0, top + h / 2
    n = math.hypot(w, rake)
    ux, uy = w / n, rake / n
    t = min(max((-dx - ax) * ux + (-dy - ay) * uy, 6), n - 6)
    half = h * w / n / 2 + 4.5   # the grip's own half width plus its outer ink (SW - sw / 2 for sw 5)
    return (round(ax + ux * t, 1), round(ay + uy * t, 1), round(math.degrees(math.atan2(-ux, uy)), 1), round(half, 1))

FINGERS = {
    "BoxCutter": (0, -13, 0, 8.5), "BaseballBat": (0, -8, 0, 10), "Crowbar": (0, -12, 0, 10.5), "FireAxe": (0, -10, 0, 7.5),
    "Katana": (0, 9, 0, 10), "GreatAxe": (0, 1, 0, 11), "Morningstar": (0, -7, 0, 11), "Warhammer": (0, -6, 0, 11),
    "Axe": (-0.2, -8, 0, 9.3), "Glaive": (0, 19, 0, 8.5), "Gladius": (0, 11, 0, 9.5), "Machete": (0.3, 6, 0, 11.8),
    "SharpenedFireAxe": (0, -10, 0, 7.5), "SharpenedCrowbar": (0, -12, 0, 10.5), "RazorBat": (0, -8, 0, 11),
    "BarbedWireBat": (0, -8, 0, 10),
    # stock wrists and the bow's grip (no GEAR_OFFSET: the fist closes at 0,0)
    "ScopedRifle": (-4.3, 0, 0, 13.3), "DoubleBarrelShotgun": (-6.8, 0, 0, 15.3), "CombatShotgun": (-6.3, 0, 0, 14.8),
    "Crossbow": (-4.5, 0, 0, 13), "CompositeBow": (-5, 0, 0, 12.5),
    # pistol grips
    "Pistol9mm": fingers_on_pgrip("Pistol9mm", -12, -14, 26, 16, 8),
    "SubmachineGun": fingers_on_pgrip("SubmachineGun", -8, -12, 22, 15, 7),
    "Flamethrower": fingers_on_pgrip("Flamethrower", -6, -10, 32, 14, 6),
    "RocketLauncher": fingers_on_pgrip("RocketLauncher", 4, -12, 20, 16, 6),
    "HarpoonGun": fingers_on_pgrip("HarpoonGun", 0, -12, 20, 16, 7),
    "ShockRifle": fingers_on_pgrip("ShockRifle", 10, -14, 18, 16, 6),
    "NailGun": fingers_on_pgrip("NailGun", -8, -16, 28, 18, 9),
}
# Not fingered: the Chainsaw (a loop handle), and the thrown weapons, which the hand holds round rather than across
# (Throwing Knives, Rotten Avocados, Vodka Firebomb).

def fingers(iid):
    """The finger layer of a weapon: () -> (svg, tight bbox) in its drawing frame."""
    cx, cy, rot, half = FINGERS[iid]
    def draw():
        x = half + FINGER_OVERLAP
        y0 = -FINGER_COUNT * FINGER_H / 2
        y1 = -y0
        o = path(f"M{-x + 3},{y0} L{x - 3},{y0} Q{x},{y0} {x},{y0 + 3} L{x},{y1 - 3} Q{x},{y1} {x - 3},{y1} "
                 f"L{-x + 3},{y1} Q{-x},{y1} {-x},{y1 - 3} L{-x},{y0 + 3} Q{-x},{y0} {-x + 3},{y0} Z", WHITE, 5)
        o += slab([(x * 0.35, y0 + 1), (x - 1, y0 + 1), (x - 1, y1 - 1), (x * 0.35, y1 - 1)], 0.4, False)
        for i in range(1, FINGER_COUNT):   # the creases between the fingers, curling at the tips
            y = y0 + i * FINGER_H
            o += line(f"M{-x + 2},{y} L{x - 4},{y} Q{x - 1},{y} {x - 1},{y - 2}", 2.5, 0.85)
        o += line(f"M{x - 2.5},{y0 + 2} L{x - 2.5},{y1 - 2}", 2, 0.5)   # knuckle ridge over the tips
        corners = rotated_box((-x, y0, x, y1), rot, 1)
        return (f'<g transform="translate({cx},{cy}) rotate({rot})">{o}</g>',
                (corners[0] + cx, corners[1] + cy, corners[2] + cx, corners[3] + cy))
    return draw

def grow(b, m=MARGIN):
    return (b[0] - m, b[1] - m, b[2] + m, b[3] + m)

def gear_draw(fn, iid):
    """A weapon or armour drawing with its A23 silhouette, in A27 warm steel."""
    def draw():
        body, tight = inked(fn)
        return warm(body, iid), tight
    return draw

def build():
    global K
    for iid, kind, fn, ia, wa, ws in ITEMS:
        gear = kind in ("Weapon", "Armor")
        if gear:   # A23 silhouette, A27 warm steel
            fn = gear_draw(fn, iid)
        K = 1.0
        body, tight = fn()
        if gear:
            gear_bbox = grow(GEAR_BBOX[iid], GEAR_PAD)
            gs = GEAR_SCALE.get(iid, 1.0)
            if gs == 1.0:
                gbody = body
            else:
                K = 1.0 / gs
                gbody, _ = fn()
                K = 1.0
                gbody, gear_bbox = f'<g transform="scale({gs})">{gbody}</g>', tuple(v * gs for v in gear_bbox)
            dx, dy = GEAR_OFFSET.get(iid, (0, 0))
            if dx or dy:
                gbody = f'<g transform="translate({dx},{dy})">{gbody}</g>'
                gear_bbox = (gear_bbox[0] + dx, gear_bbox[1] + dy, gear_bbox[2] + dx, gear_bbox[3] + dy)
            add("gear_" + iid, gbody, gear_bbox, "gear", iid)
            if iid in FINGERS and gs == 1.0:   # R7 (A25): the finger layer, with the gear's offset (so the same pivot)
                fbody, fbox = fingers(iid)()
                if dx or dy:
                    fbody = f'<g transform="translate({dx},{dy})">{fbody}</g>'
                    fbox = (fbox[0] + dx, fbox[1] + dy, fbox[2] + dx, fbox[3] + dy)
                add("gear_" + iid + "_fingers", fbody, grow(fbox), "piece", iid)
        if iid in DISPLAY:   # world sprite and icon from the set drawing
            fn = gear_draw(DISPLAY[iid], iid)
            body, tight = fn()
        if kind in ("Product", "Ammo"):   # products fit the 0.3-0.45 world-unit target; redraw so the ink stays SW after scaling
            ws = min(1.0, PRODUCT_MAX / max(tight[2] - tight[0], tight[3] - tight[1]))
            K = 1.0 / ws
            body, _ = fn()
            K = 1.0
        wbody, wbox = place_world(body, tight, wa, ws)
        # LEV-42 (D5): weapons get no baked contact shadow. On a long weapon it showed as a dark line over the
        # prefab's own Shadow and Glow and rotated with the Swing / Fire / Throw clips. Products keep it: they also
        # stand as bare cards on shelves, with no Shadow node.
        rim = LOOT_RIM_W.get(kind, LOOT_RIM_W_DEFAULT) if LOOT_RIM else 0
        under = "" if kind == "Weapon" else ground(wbox[2] - wbox[0], depth=(1.5 + rim + 4) if rim else 4)
        add("world_" + iid, wbody, grow(wbox, MARGIN + WORLD_PAD), "world", iid, halo="halol" if rim else "halo", under=under, rim=rim)
        k, tr = icon_transform(tight, ia)
        K = max(1.0, ICON_INK / (SW * k))
        ibody, _ = fn()
        K = 1.0
        add("icon_" + iid, f'<g transform="{tr}">{ibody}</g>', (-ICON_BOX, -ICON_BOX, ICON_BOX, ICON_BOX), "icon", iid, halo="haloi")
    for name, fn in BASKETS:
        _, tight = fn()
        ws = BASKET_WIDTH / (tight[2] - tight[0])
        K = 1.0 / ws
        body, _ = fn()
        K = 1.0
        wbody, wbox = place_world(body, tight, 0, ws)
        add(name, wbody, grow(wbox), "world", "Basket", halo="halo")   # held in the hand: no contact shadow
    for name, fn, kind, iid, halo, shadow, scale in EXTRAS:
        if kind == "piece":   # armour on the body parts: the same silhouette and steel as its torso piece
            fn = gear_draw(fn, iid)
        K = 1.0 / scale
        body, tight = fn()
        K = 1.0
        if scale != 1.0:
            body = f'<g transform="scale({scale})">{body}</g>'
            tight = tuple(v * scale for v in tight)
        add(name, body, grow(tight), kind, iid, halo=halo, under=ground(shadow) if shadow > 0 else "")

# ------------------------------------------------------------------ product variants (IDs mirror ItemCatalog.cs)
BASE = {"CandyBar": "#8C451F", "BeefJerky": "#73331F", "TeriyakiBowl": "#BF7326", "EnergyDrink": "#33B24C",
        "Lasagna": "#B2331F", "Vodka": "#CCD9E6", "Wine": "#730D1F", "Beer": "#D9991A"}
FLAVOURS = {
    "CandyBar": ("Caramel Nougat", "Peanut Crunch", "Dark Cocoa"),
    "BeefJerky": ("Original", "Teriyaki", "Hot Pepper"),
    "TeriyakiBowl": ("Chicken", "Beef", "Tofu"),
    "EnergyDrink": ("Lime Surge", "Berry Blitz", "Citrus Volt"),
    "Lasagna": ("Classic Beef", "Four Cheese", "Spinach"),
    "Vodka": ("Classic", "Citrus", "Pepper"),
    "Wine": ("Cabernet", "Merlot", "Pinot Noir"),
    "Beer": ("Lager", "Amber", "Stout"),          # can, long-neck bottle, stubby bottle
}

# Item Revision I7: at ortho 12 a product is ~20 px tall (about 4 art units per screen pixel), so only flat colour
# areas of ~12+ art units survive. Each variant therefore carries one large flavour block (label, band, sleeve or cap)
# in a colour picked to sit far from its siblings in hue and value. The small flavour motifs stay for the close-up and
# icon views. Energy Drink (stripe hue) and Beer (can / long-neck / stubby) already read and are unchanged. The tight
# bboxes do not change, so parts.json, pivots and prefabs stay as they are.
CUE = {
    "CandyBar": ("#e8b23a", "#d8321e", "#e8dcc0"),      # caramel gold, peanut red, cream band on the slim dark bar
    "BeefJerky": ("#e2cf9c", "#e8862a", "#c41e16"),     # kraft, teriyaki orange, hot pepper red
    "TeriyakiBowl": ("#e8b02a", "#c8281e", "#4a9a2a"),  # chicken gold, beef red, tofu green (the sleeve band)
    "Lasagna": ("#6a2410", "#f0c83a", "#4a9a2a"),       # beef brown, cheese yellow, spinach green
    "Vodka": ("#3a6ac8", "#e8c23a", "#c8281e"),         # classic blue, citrus yellow, pepper red (label and cap)
    "Wine": ("#efe3c8", "#f0b83a", "#2c3450"),          # cabernet cream, merlot gold, pinot noir blue-black label
}
# LEV-89: the A24 loot rim (LOOT_RIM) is the same bone in every variant and is 30-60 % of a product's cue pixels, so
# it pulled the three variants' mean colours together (Teriyaki Bowl 0.049, Energy Drink 0.044, Wine 0.051; I7 floor
# 0.06). The flavour blocks grew instead of the rim shrinking: the Teriyaki Bowl gains a flavour sticker on its dome
# lid and loses the black brand tab over its sleeve, the Energy Drink's stripe doubles in height (Citrus Volt red-orange,
# further from Lime Surge), and the Pinot Noir label is blue-black (pure ink black dropped out of the cue colour).
# R7: the wider rim (6 units) pulled them together again (Lasagna 1/3 0.057, Beer 1/2 0.056). The Lasagna lid takes the
# flavour colour and its beef panel is a lighter brown (#6a2410, was #3a1a10, which counted as ink), and the Amber's
# label is red with a gold stripe (it was gold like the Lager can). The lowest pair is now Candy Bar 1/3 at 0.072.

def product(base):
    def deco(fn):
        for v in (1, 2, 3):
            item(f"{base}{v}", "Product", icon_angle=(-12, 9, -6)[v - 1])(lambda v=v: fn(v))
        return fn
    return deco

# --- Candy Bar: a wrapped bar lying on its back, crimped ends, a flavour band across the middle
@product("CandyBar")
def candybar(v):
    c = BASE["CandyBar"]
    band = CUE["CandyBar"][v - 1]
    h = (20, 24, 16)[v - 1]                        # shape accent: standard, chunky peanut bar, slim dark bar
    o = cuboid(-36, 34, -h, 0, 16, c)
    for x0, s in ((-36, -1), (34, 1)):              # crimped foil ends
        xs = x0 + s * 7
        o += P([(x0, -h - 1), (xs, -h - 3), (xs - s * 2, -h * 0.66), (xs, -h * 0.33), (xs - s * 2, 1), (x0, 0)], "#c8c0b0", 4)
    o += P([(-22, -h), (20, -h), (20, 0), (-22, 0)], band, 4)                 # front of the label band (I7: 42 wide)
    o += P([(-22, -h), (20, -h), (29.6, -h - 8), (-12.4, -h - 8)], shade(band, 1.2), 4)
    if v == 1:   # caramel nougat: caramel drip off the band, nougat cream stripe
        o += path(f"M-30,-{h} L-22,-{h} L-22,-{h - 6} Q-24,-{h - 10} -26,-{h - 6} Q-28,-{h - 12} -30,-{h - 6} Z", "#c88a2a", 3)
        o += line(f"M-10,-{h * 0.5:.1f} L8,-{h * 0.5:.1f}", 4, 1, "#f6e2b0")
    elif v == 2:  # peanut crunch: peanuts on the band, bumpy chunks along the top face
        o += ell(-5, -h * 0.5, 4.5, 3, "#d8a868", 2.5) + ell(4, -h * 0.5, 4.5, 3, "#d8a868", 2.5)
        for x in (-26, -20, 18, 24):
            o += P([(x, -h - 2), (x + 3, -h - 7), (x + 6, -h - 2)], "#c89050", 2.5)
    else:         # dark cocoa: cocoa bean on the band, a cream pinstripe
        o += ell(-1, -h * 0.5, 6, 4, "#6a3a1e", 2.5) + line(f"M-6,-{h * 0.5:.1f} L4,-{h * 0.5:.1f}", 1.6, 0.9, "#c8a080")
        o += line(f"M-18,-3 L-8,-3 M6,-3 L16,-3", 2.5, 0.9, "#3a1e12")
    o += line(f"M-34,-{h - 3} L-34,-3", 3, 0.85, RIM)
    return o, (-44, -h - 10, 54, 1)

# --- Beef Jerky: a stand-up resealable pouch with a jerky window
@product("BeefJerky")
def jerky(v):
    c = BASE["BeefJerky"]
    label = CUE["BeefJerky"][v - 1]
    o = P([(28, 0), (36, -6), (34, -80), (26, -76)], shade(c, 0.65)) + slab([(28, 0), (36, -6), (34, -80), (26, -76)], 0.3)   # gusset
    o += P([(-28, 0), (28, 0), (26, -76), (-26, -76)], c)
    o += P([(-26, -76), (26, -76), (26, -86), (-26, -86)], shade(c, 1.15), 4)   # zip strip
    o += line("M-26,-79 L26,-79", 2.5, 0.8) + P([(18, -86), (22, -86), (20, -81)], INK, 2)   # zip + tear notch
    o += P([(-26, -72), (26, -72), (26, -36), (-26, -36)], label, 4)             # flavour label (I7: full width)
    o += path("M-16,-30 Q0,-36 16,-30 L14,-10 Q0,-6 -14,-10 Z", "#3a1a10", 4)   # window on the jerky strips
    o += line("M-11,-28 L-6,-12 M-2,-30 L2,-10 M7,-28 L10,-12", 3, 0.9, "#8a4a2a")
    if v == 1:   # original: smoke wisps + brand bars
        o += line("M-18,-58 L10,-58 M-18,-50 L4,-50", 4, 0.9, INK) + line("M14,-62 Q20,-56 14,-50 Q8,-46 16,-42", 2.5, 0.8)
    elif v == 2:  # teriyaki: dark sauce swoosh + sesame on the orange label
        o += path("M-24,-48 Q0,-62 24,-58 L24,-52 Q0,-54 -24,-42 Z", "#5a2a12", 2.5)
        for x, y in ((-14, -60), (-6, -62), (4, -60), (12, -62)):
            o += f'<ellipse cx="{x}" cy="{y}" rx="1.8" ry="1" fill="#f0e2c0"/>'
    else:         # hot pepper: chili + flame
        o += path("M-16,-50 Q-4,-48 6,-58 Q10,-62 8,-56 Q2,-44 -14,-46 Z", "#7a0e0a", 2.5) + line("M6,-58 L10,-63", 2.5, 1, "#2a6a1a")
        o += path("M14,-44 Q10,-54 16,-62 Q18,-54 22,-56 Q22,-48 18,-44 Z", "#f0a020", 2.5)
    o += slab([(10, 0), (28, 0), (26, -76), (14, -76), (18, -40)], 0.32)
    o += line("M-25,-72 L-26,-6", 3, 0.85, RIM)
    return o, (-30, -88, 38, 1)

# --- Teriyaki Bowl: a takeout bowl with a clear dome lid, rice and a topping
@product("TeriyakiBowl")
def bowl(v):
    c = BASE["TeriyakiBowl"]
    sleeve = CUE["TeriyakiBowl"][v - 1]
    o = P([(-40, -28), (40, -28), (30, 0), (-30, 0)], "#221c1a")                # black bowl
    o += P([(-38.5, -22), (38.5, -22), (32, -3), (-32, -3)], sleeve, 4)          # I7: the sleeve wraps the whole bowl
    o += line("M-6,-9 L6,-9", 3, 0.9)                                            # brand mark (LEV-89: was a black tab)
    o += slab([(14, -28), (40, -28), (30, 0), (12, 0)], 0.35)
    o += ell(0, -28, 41, 10, "#f4f0e4", SW * 0.8)                                 # rice
    if v == 1:   # chicken: glazed chunks + green onion
        for x, y in ((-20, -30), (-8, -33), (6, -31), (18, -29), (-2, -26)):
            o += P([(x - 5, y + 2), (x - 3, y - 4), (x + 4, y - 4), (x + 6, y + 1), (x + 1, y + 4)], shade(c, 0.85), 2.5)
        o += dot(-14, -26, 1.8, "#3a9a2a") + dot(12, -25, 1.8, "#3a9a2a") + dot(0, -36, 1.8, "#3a9a2a")
    elif v == 2:  # beef: dark strips + sesame
        for x, y in ((-22, -30), (-6, -33), (10, -30)):
            o += P([(x - 8, y + 2), (x + 8, y - 3), (x + 9, y + 1), (x - 7, y + 5)], "#5a2a14", 2.5)
        for x, y in ((-12, -26), (2, -27), (16, -26), (-2, -36)):
            o += f'<ellipse cx="{x}" cy="{y}" rx="1.8" ry="1" fill="#f0e2c0"/>'
    else:         # tofu: pale cubes + broccoli
        for x, y in ((-20, -30), (-6, -32), (8, -30)):
            o += P([(x - 4, y + 3), (x - 4, y - 3), (x + 4, y - 3), (x + 4, y + 3)], "#efe3c0", 2.5)
        o += ell(20, -31, 6, 4, "#3a8a2a", 2.5) + ell(-2, -26, 5, 3, "#3a8a2a", 2.5)
    o += path("M-41,-28 Q-38,-56 0,-60 Q38,-56 41,-28", "#dfeaf0", SW * 0.7, 'fill-opacity="0.28"')   # dome lid
    o += ell(6, -45, 17, 8.5, sleeve, 3.5)                                       # LEV-89: flavour sticker on the lid
    o += line("M-2,-45 L14,-45", 2.5, 0.85, shade(sleeve, 0.55))
    o += line("M-28,-44 Q-18,-54 -14,-55", 3, 0.9, "#ffffff")
    o += line("M-38,-26 L-29,-3", 3, 0.85, RIM)
    return o, (-46, -64, 46, 1)

# --- Energy Drink: a tall slim can in the base green with a flavour stripe
@product("EnergyDrink")
def energy(v):
    c = BASE["EnergyDrink"]
    acc = ("#d8e83a", "#7a2a8c", "#f05a1a")[v - 1]
    o = can(0, 16, -80, 0, c)
    o += path("M-16,-34 L16,-52 L16,-24 L-16,-6 Z", acc, 3.5)                   # flavour stripe (LEV-89: 28 tall, was 14)
    if v == 1:   # lime wedge
        o += path("M-10,-62 A10,10 0 0 0 10,-62 Z", "#9ad03a", 3) + line("M0,-62 L-5,-55 M0,-62 L5,-55", 2, 0.9, "#f4f8d0")
    elif v == 2:  # berries
        o += dot(-5, -60, 5, INK) + dot(-5, -60, 3.6, "#5a1a7a") + dot(5, -62, 5, INK) + dot(5, -62, 3.6, "#8a2a9a") + dot(0, -54, 5, INK) + dot(0, -54, 3.6, "#6a1a6a")
    else:         # citrus volt: lightning bolt
        o += P([(2, -72), (-7, -58), (-1, -58), (-4, -48), (7, -63), (1, -63)], "#ffd23a", 3)
    o += f'<rect x="-4" y="-84" width="8" height="4" fill="#8a8e98" stroke="{INK}" stroke-width="{2 * K:.2f}"/>'   # tab
    o += line("M-13,-76 L-13,-8", 3, 0.85, RIM) + line("M-9,-74 L-9,-60", 2.5, 0.8, "#ffffff")
    return o, (-24, -90, 24, 1)

# --- Lasagna: a frozen meal box with a photo of the slice on the front
@product("Lasagna")
def lasagna(v):
    c = BASE["Lasagna"]
    band = CUE["Lasagna"][v - 1]
    o = cuboid(-40, 32, -32, 0, 24, c, top=band)   # R7: the lid carries the flavour colour too (see CUE)
    o += P([(-36, -28), (2, -28), (2, -6), (-36, -6)], "#f0e2c0", 4)          # photo frame
    layers = {1: ("#e8c468", "#8a1a10", "#e8c468", "#6a2a14"), 2: ("#e8c468", "#f4e8b0", "#e8c468", "#f0d060"),
              3: ("#e8c468", "#3a7a2a", "#e8c468", "#5a9a3a")}[v]
    for i, col in enumerate(layers):                                            # the slice, layer by layer
        y = -24 + i * 4.5
        o += flat([(-32, y), (-2, y), (-2, y + 4.5), (-32, y + 4.5)], col)
    o += line("M-32,-24 L-2,-24 L-2,-6 L-32,-6 Z", 2.5, 1)
    o += P([(5, -30), (30, -30), (30, -4), (5, -4)], band, 3.5)                  # flavour block (I7: the whole right panel)
    if v == 1:
        o += dot(-24, -19, 1.6, "#4a1a0a") + dot(-12, -20, 1.6, "#4a1a0a") + dot(-18, -11, 1.6, "#4a1a0a")
        o += line("M9,-22 L26,-22 M9,-15 L20,-15", 3, 0.9, "#f0e2c0")
    elif v == 2:  # four cheese: four cheese wedges
        for i in range(4):
            o += dot(11 + (i % 2) * 12, -22 + (i // 2) * 10, 3, "#a8781a")
    else:         # spinach leaf
        o += path("M9,-8 Q13,-24 28,-22 Q24,-6 9,-8 Z", "#a8e078", 2.5) + line("M9,-8 L26,-21", 1.6, 0.9, "#2a5a1a")
    o += line("M-38,-30 L-38,-2", 3, 0.85, RIM)
    return o, (-46, -54, 52, 1)

# --- Vodka: tall clear-blue glass, a coloured cap and a flavour label
VODKA = sym([(14, 0), (14, -58), (12, -64), (6, -72), (5, -88)])

@product("Vodka")
def vodka(v):
    c = BASE["Vodka"]
    cap = label = CUE["Vodka"][v - 1]
    o = P(VODKA, c)
    o += flat([(-11, -6), (11, -6), (11, -52), (-11, -52)], "#e8f0f8", 0.55)   # spirit inside
    o += P([(-7, -82), (7, -82), (7, -100), (-7, -100)], cap, 4)                # I7: a tall cap in the label colour
    o += P([(-14, -52), (14, -52), (14, -18), (-14, -18)], label, 4)
    if v == 1:   # classic: white crest chevron + star
        o += P([(-8, -42), (0, -46), (8, -42), (8, -38), (0, -42), (-8, -38)], "#f4f2ee", 2)
        o += line("M-8,-28 L8,-28", 3, 0.9, "#f4f2ee")
    elif v == 2:  # citrus: lemon slice
        o += ell(0, -35, 8, 8, "#fff09a", 3) + line("M0,-43 L0,-27 M-7,-35 L7,-35 M-5,-41 L5,-29 M5,-41 L-5,-29", 1.6, 0.8, "#e8c23a")
    else:         # pepper: red chili pod floating in the bottle, black label stripe
        o += line("M-14,-30 L14,-30", 3, 1, "#1e1a18")
        o += P([(-2, -66), (3, -64), (6, -58), (4, -51), (1, -50), (2, -57), (-1, -62)], "#c8281e", 2.5) + line("M-2,-66 L-4,-69", 2.5, 1, "#2a6a1a")
        o += P([(-3, -16), (2, -14), (5, -9), (3, -4), (0, -4), (1, -9), (-2, -12)], "#c8281e", 2.5)
    o += slab([(6, 0), (14, 0), (14, -58), (12, -64), (6, -72), (5, -88), (2, -88), (8, -58)], 0.3)
    o += line("M-10,-56 L-10,-6", 3, 0.9, "#ffffff") + line("M-13,-62 L-13,-4", 2.5, 0.75, RIM)
    return o, (-20, -102, 20, 1)

# --- Wine: dark red glass; Cabernet and Merlot in Bordeaux bottles, Pinot Noir in a sloped Burgundy bottle
BORDEAUX = sym([(13, 0), (13, -58), (11, -64), (5, -70), (4.5, -96)])
BURGUNDY = sym([(15, 0), (15, -44), (11, -58), (5, -72), (4.5, -96)])

@product("Wine")
def wine(v):
    c = BASE["Wine"]
    shape = BURGUNDY if v == 3 else BORDEAUX
    label = CUE["Wine"][v - 1]
    capsule = ("#5a0a14", "#f0b83a", "#efe3c8")[v - 1]     # I7: gold and cream capsules on the two darker labels
    o = P(shape, c)
    o += P([(-6, -78), (6, -78), (6, -99), (-6, -99)], capsule, 4)
    lw = 15 if v == 3 else 13
    o += P([(-lw, -50), (lw, -50), (lw, -16), (-lw, -16)], label, 4)            # I7: a full-width label block
    if v == 1:   # cabernet: cream label, grape cluster
        for x, y in ((-4, -38), (4, -38), (0, -32), (-4, -26), (4, -26)):
            o += dot(x, y + 2, 3, INK) + dot(x, y + 2, 2.1, "#5a0a24")
    elif v == 2:  # merlot: gold label with a cream oval, leaf
        o += ell(-1, -33, 6, 8, "#efe3c8", 2.5) + path("M-5,-30 Q-1,-40 4,-36 Q1,-29 -5,-30 Z", "#6a8a2a", 2)
    else:         # pinot noir: black label, gold pinstripe
        o += line("M-9,-44 L9,-44 M-9,-22 L9,-22", 1.8, 1, "#c8a23a") + dot(0, -33, 3, "#c8a23a")
    o += slab([(5, 0), (14, 0), (14, -50), (5, -70), (4.5, -96), (2, -96), (8, -50)], 0.35)
    o += line("M-9,-56 L-9,-52 M-9,-14 L-9,-6", 3, 0.9, "#ff9aa8") + line("M-12,-60 L-12,-52 M-12,-14 L-12,-4", 2.5, 0.75, RIM)   # glass shine, not over the label
    return o, (-21, -102, 21, 1)

# --- Beer: a lager can, an amber long-neck, a dark stubby stout
LONGNECK = sym([(12, 0), (12, -46), (8, -56), (4, -64), (4, -80)])
STUBBY = sym([(14, 0), (14, -42), (10, -52), (5, -58), (5, -70)])

@product("Beer")
def beer(v):
    c = BASE["Beer"]
    if v == 1:   # lager can: gold can, white band with hop cone
        o = can(0, 16, -64, 0, c)
        o += P([(-16, -44), (16, -44), (16, -26), (-16, -26)], "#f4f0e4", 3.5)
        o += path("M0,-42 Q6,-38 4,-30 L0,-28 L-4,-30 Q-6,-38 0,-42 Z", "#5a8a2a", 2)
        o += f'<rect x="-4" y="-68" width="8" height="4" fill="#8a8e98" stroke="{INK}" stroke-width="{2 * K:.2f}"/>'
        o += line("M-13,-60 L-13,-8", 3, 0.85, RIM)
        return o, (-24, -74, 24, 1)
    glass, shape, top = (("#8a4a14", LONGNECK, -80), ("#2a1a10", STUBBY, -70))[v - 2]
    o = P(shape, glass)
    o += P([(-5.5, top + 2), (5.5, top + 2), (5.5, top - 6), (-5.5, top - 6)], "#c8c0b0", 3.5)   # crown cap
    if v == 2:   # amber: red label, gold stripe, neck label (R7: the label was gold like the lager can)
        o += P([(-12, -40), (12, -40), (12, -16), (-12, -16)], "#b2231a", 4) + line("M-12,-28 L12,-28", 4, 1, c)
        o += P([(-4.5, -66), (4.5, -66), (4.5, -58), (-4.5, -58)], c, 2.5)
    else:         # stout: cream label in a gold frame, black harp-ish band
        o += P([(-14, -38), (14, -38), (14, -12), (-14, -12)], "#efe3c8", 4) + line("M-12,-36 L12,-36 L12,-14 L-12,-14 Z", 2, 1, c)
        o += P([(-6, -30), (6, -30), (6, -20), (-6, -20)], INK, 2)
    o += slab([(5, 0), (13, 0), (13, -44), (5, -60), (4, top), (2, top), (8, -44)], 0.32)
    o += line("M-8,-46 L-8,-6", 3, 0.9, "#ffd890" if v == 2 else "#8a6a50") + line("M-11,-44 L-11,-4", 2.5, 0.8, RIM)
    return o, (-20, top - 10, 20, 1)

# ------------------------------------------------------------------ weapons (gear frame: grip at 0,0, blade up)
GEAR_BBOX = {
    "BoxCutter": (-10, -60, 12, 10),          # == weapon_boxcutter
    "BaseballBat": (-12, -150, 12, 14),       # == weapon_bat
    "Crowbar": (-26, -150, 12, 10),           # == weapon_crowbar
    "FireAxe": (-14, -142, 46, 12),           # == weapon_fireaxe
    "ShockRifle": (-28, -186, 31, 50),    # A25: + the pistol grip
    "VodkaFirebomb": (-22, -134, 24, 12),   # LEV-43: grip at the base (was -112..34, grip mid-body)
    "SafetyVest": (-50, -134, 50, 10),        # == armor_vest
    "RiotArmor": (-52, -136, 52, 10),         # == armor_riot
    "AlienPlating": (-52, -136, 52, 10),      # same frame as armor_riot
}

@item("BoxCutter", "Weapon", icon_angle=40, world_angle=80)
def boxcutter():
    o = P([(-5, 4), (5, 4), (5, -34), (-5, -34)], "#c8902a") + P([(-4, -34), (4, -34), (2, -54), (-4, -46)], "#9a9a96", 3.5)
    o += slab([(1, 4), (5, 4), (5, -34), (1, -34)], 0.35, False)
    o += line("M-2,-36 L-2,-46", 1.6, 0.9, "#ffffff") + line("M-3,0 L-3,-30", 4, 0.8, RIM) + line("M-5,-14 L5,-14 M-5,-20 L5,-20", 2, 0.6)
    return o, GEAR_BBOX["BoxCutter"]

@item("BaseballBat", "Weapon", icon_angle=40, world_angle=82)
def bat():
    o = P([(-4, 10), (4, 10), (9, -110), (9, -140), (0, -146), (-9, -140), (-9, -110)], "#996633")
    o += slab([(1, 10), (4, 10), (9, -110), (9, -140), (2, -144)], 0.4) + P([(-5, 10), (5, 10), (5, -6), (-5, -6)], "#1a120c", 3.5)
    o += line("M-6,-108 L-6,-136", 4, 0.85, RIM) + line("M-3,-60 L-5,-100", 2.5, 0.6)
    return o, GEAR_BBOX["BaseballBat"]

# LEV-42 (D10, lot half): the shaft was 7 units of #2c2e34 under a 4.5 ink stroke, so at ortho 12 it was almost all
# ink and only the red tip and the glow showed. It is now 11 units of lighter steel under a 3.5 stroke, shaded on the
# right and with the warm rim line on the lit side, as on the other weapons and the crew torso.
STEEL = "#7a7f8a"

@item("Crowbar", "Weapon", icon_angle=40, world_angle=82)
def crowbar():
    o = P([(-5.5, 6), (5.5, 6), (5.5, -130), (-5.5, -130)], STEEL, 3.5) + P([(-5.5, -130), (5.5, -130), (-8, -146), (-20, -144), (-18, -138), (-8, -138)], STEEL, 3.5)
    o += slab([(2.5, 6), (5.5, 6), (5.5, -130), (2.5, -130)], 0.35, False)
    o += line("M-3,0 L-3,-126", 4, 0.85, RIM) + P([(-5, 6), (5, 6), (5, -10), (-5, -10)], "#991A1A", 3)
    return o, GEAR_BBOX["Crowbar"]

@item("FireAxe", "Weapon", icon_angle=35, world_angle=80)
def fireaxe():
    o = P([(-4, 8), (4, 8), (4, -126), (-4, -126)], "#4a2e1a") + P([(4, -136), (36, -142), (42, -110), (4, -112)], "#BF1A0D")
    o += P([(30, -141), (40, -142), (44, -108), (36, -110)], "#8a8680", 3.5) + P([(-4, -132), (-14, -126), (-12, -118), (-4, -118)], "#8a1a12", 4)
    o += slab([(1, 8), (4, 8), (4, -126), (1, -126)], 0.35, False) + slab([(6, -122), (40, -124), (42, -110), (4, -112)], 0.3, False)
    o += line("M38,-136 L41,-114", 2, 0.9, "#ffffff") + line("M-2,-4 L-2,-120", 4, 0.8, RIM)
    return o, GEAR_BBOX["FireAxe"]

# A26: the alien gear in the shock greens of its own bolt (the VFX palette #E8FFF0 / #3CFF7A / #12B84A / #0A3A1C),
# on green-black alloy. TEAL keeps its name for the modules that import it.
SHOCK_HOT, SHOCK_GLOW, SHOCK_MID, SHOCK_DEEP = "#e8fff0", "#3cff7a", "#12b84a", "#0a3a1c"
TEAL = SHOCK_GLOW
ALLOY, ALLOY_L, ALLOY_D = "#1e2a20", "#2c3c2e", "#18221a"

@item("ShockRifle", "Weapon", icon_angle=45, world_angle=84)
def shockrifle():
    # Alien two-hand rifle: stock below, receiver + power cell, three glowing coils, forked emitter. A25: a raked pistol
    # grip hangs under the receiver (+x, screen down at gearAngle -75) and GEAR_OFFSET puts the fist on it.
    o = P([(-6, 6), (8, 6), (14, 44), (-8, 46), (-12, 30)], ALLOY)                            # stock
    o += slab([(2, 6), (8, 6), (14, 44), (4, 45)], 0.35)
    o += P([(10, -14), (28, -8), (28, 8), (10, 2)], ALLOY_D, 5)                               # pistol grip
    o += line("M15,-8 L24,-5 M15,-2 L24,1", 2, 0.8, ALLOY_L)
    o += line("M12,-24 L20,-22 L20,-14", 3, 1)                                                # trigger guard
    o += P([(-12, 8), (12, 6), (15, -66), (-11, -70)], ALLOY_L)                               # receiver
    o += P([(-7, -14), (7, -14), (7, -44), (-7, -44)], SHOCK_DEEP, 4)                         # power cell window
    o += flat([(-4, -18), (4, -18), (4, -40), (-4, -40)], SHOCK_GLOW, 0.9) + line("M-2,-20 L-2,-38", 2, 1, SHOCK_HOT)
    o += P([(-11, -52), (-26, -48), (-26, -38), (-11, -40)], ALLOY, 4)                        # front grip (second hand)
    o += P([(-5, -70), (5, -70), (4, -160), (-4, -160)], ALLOY_D, 5)                          # barrel
    for y in (-84, -106, -128):                                                               # coils
        o += P([(-11, y + 5), (11, y + 3), (11, y - 5), (-11, y - 3)], SHOCK_MID, 4)
        o += line(f"M-8,{y} L8,{y - 2}", 2.5, 1, SHOCK_GLOW)
    o += P([(-4, -158), (-11, -166), (-9, -182), (-5, -168), (5, -168), (9, -182), (11, -166), (4, -158)], ALLOY_L, 4)   # emitter fork
    o += dot(-9, -181, 3.2, SHOCK_GLOW) + dot(9, -181, 3.2, SHOCK_GLOW) + dot(0, -170, 3.6, SHOCK_HOT, 0.9)
    o += slab([(4, 6), (12, 6), (15, -66), (5, -68)], 0.38)
    o += line("M-9,4 L-8,-62", 4, 0.85, RIM)
    return o, GEAR_BBOX["ShockRifle"]

@item("VodkaFirebomb", "Weapon", icon_angle=20, world_angle=0)
def firebomb():
    # The thrown form of Vodka: bottle held round the base (grip at 0,0), a lit rag stuffed in the neck.
    # LEV-43 (D9 rest): the grip was at the middle of the body, so the fist (drawn over the Weapon slot) hid the body
    # and label and only the neck and flame showed. The base now sits 6 units below the grip: the fingers wrap the
    # bottom of the bottle and the body, label, neck and flame stand clear of the fist. ItemCatalog tilts it outward
    # (gearAngle -40) so it no longer lies up the forearm. World and icon framing is unchanged (they centre on the bbox).
    c = BASE["Vodka"]
    body = [(x, y + 6) for x, y in VODKA]
    o = P(body, c) + flat([(-11, 0), (11, 0), (11, -36), (-11, -36)], "#e8f0f8", 0.55)
    o += P([(-14, -42), (14, -42), (14, -16), (-14, -16)], "#24365a", 4) + line("M-8,-30 L8,-30", 3, 0.9, "#f4f2ee")
    o += P([(-5, -80), (5, -80), (9, -88), (3, -92), (-2, -86), (-9, -90)], "#c8b48a", 4)   # rag in the neck
    o += P([(-9, -90), (-14, -100), (-8, -98), (-4, -92)], "#a8946a", 3.5)                    # loose rag end
    o += path("M-12,-92 Q-18,-108 -8,-118 Q-8,-110 -2,-112 Q-4,-124 6,-132 Q6,-120 14,-116 Q20,-104 12,-92 Z", "#f07a1a", 4)   # flame
    o += path("M-6,-94 Q-8,-104 -2,-108 Q0,-102 4,-106 Q10,-100 6,-94 Z", "#ffd23a", 2.5)
    o += slab([(6, 6), (14, 6), (14, -52), (12, -58), (6, -66), (5, -80), (2, -80), (8, -52)], 0.3)
    o += line("M-10,-50 L-10,0", 3, 0.9, "#ffffff") + line("M-13,-56 L-13,2", 2.5, 0.75, RIM)
    return o, GEAR_BBOX["VodkaFirebomb"]

# ------------------------------------------------------------------ armour (gear frame: Torso joint at 0,0)
@item("SafetyVest", "Armor", icon_angle=-6, world_angle=0, world_scale=0.6)
def vest():
    v = [(-34, -6), (34, -6), (36, -40), (42, -104), (30, -118), (14, -110), (12, -60), (-12, -60), (-14, -110), (-30, -118), (-42, -104), (-36, -40)]
    o = P(v, "#E6801A") + slab([(14, -110), (30, -118), (42, -104), (36, -40), (34, -6), (16, -6), (20, -50)], 0.4)
    for y in (-44, -24):                                                                      # reflective stripes
        o += f'<rect x="-36" y="{y}" width="72" height="9" fill="#d8d4c8" stroke="{INK}" stroke-width="{2.5 * K:.2f}"/>'
        o += line(f"M-32,{y + 3} L30,{y + 3}", 1.6, 0.9, "#ffffff")
    o += line("M0,-60 L0,-8", 3, 0.8) + line("M-38,-100 L-34,-44 L-33,-10", 3.5, 0.8, "#ffc07a")
    return o, GEAR_BBOX["SafetyVest"]

@item("RiotArmor", "Armor", icon_angle=-6, world_angle=0, world_scale=0.6)
def riot():
    o = P([(-36, -4), (36, -4), (40, -60), (46, -110), (16, -124), (-16, -124), (-46, -110), (-40, -60)], "#262633")
    o += P([(-30, -110), (30, -110), (28, -64), (-28, -64)], "#3a3c4a", 4) + P([(-28, -58), (28, -58), (26, -10), (-26, -10)], "#3a3c4a", 4)
    o += slab([(10, -122), (46, -110), (40, -60), (36, -4), (14, -4), (18, -60)], 0.45) + line("M-20,-96 L20,-96 M-18,-40 L18,-40", 3, 0.7, "#8a8e98")
    o += line("M-42,-106 L-37,-60 L-34,-8", 4, 0.85, RIM)                                     # A27: warm rim (was cold) so the black plate reads
    return o, GEAR_BBOX["RiotArmor"]

@item("AlienPlating", "Armor", icon_angle=-6, world_angle=0, world_scale=0.6)
def alienplating():
    a, dark, glow = SHOCK_MID, SHOCK_DEEP, SHOCK_GLOW                                          # A26 (was teal #4CCCB2)
    o = P([(-36, -4), (36, -4), (40, -60), (46, -110), (16, -124), (-16, -124), (-46, -110), (-40, -60)], dark)
    for i, y in enumerate((-110, -88, -66, -44)):                                              # overlapping chevron segments
        w = 40 - i * 3
        o += P([(-w, y), (0, y + 8), (w, y), (w - 2, y + 16), (0, y + 24), (-w + 2, y + 16)], a, 4.5)
        o += line(f"M{-w + 6},{y + 14} L0,{y + 21} L{w - 6},{y + 14}", 2, 0.9, glow)
    o += P([(-24, -24), (24, -24), (22, -8), (-22, -8)], a, 4)                                 # belly plate
    o += ell(0, -96, 7, 7, glow, 3.5) + dot(0, -96, 3, SHOCK_HOT)                              # core
    o += slab([(12, -122), (46, -110), (40, -60), (36, -4), (14, -4), (20, -60)], 0.42)
    o += line("M-42,-106 L-37,-60 L-34,-8", 3.5, 0.85, glow)
    return o, GEAR_BBOX["AlienPlating"]

# ------------------------------------------------------------------ customer hand basket
def basket(full):
    red, dark = "#c8281e", "#7a1410"
    o = line("M-30,-52 Q0,-104 30,-52", 9) + line("M-30,-52 Q0,-104 30,-52", 3.5, 1, "#b8bcc4")   # wire handle
    o += P([(-44, -44), (-38, -54), (38, -54), (44, -44)], dark)                               # inside back wall
    if full:   # product tops: a vodka neck, an energy-drink lid, a candy bar
        o += P(sym([(5, -40), (5, -76)]), BASE["Vodka"], 4) + P([(-5.5, -74), (5.5, -74), (5.5, -84), (-5.5, -84)], "#b8bcc4", 3)
        o += P([(-34, -40), (-34, -62), (-10, -62), (-10, -40)], BASE["EnergyDrink"], 4) + ell(-22, -62, 12, 4, "#b8bcc4", 4)
        o += P([(8, -52), (34, -72), (40, -64), (16, -42)], BASE["CandyBar"], 4) + P([(18, -58), (26, -64), (30, -58), (22, -52)], "#e0a93a", 2.5)
    else:      # the empty floor
        o += P([(-38, -44), (38, -44), (34, -40), (-34, -40)], shade(dark, 0.7), 4)
    o += P([(-44, -44), (44, -44), (34, 0), (-34, 0)], red)                                    # front wall
    for i in range(5):                                                                         # moulded slots
        x = -26 + i * 13
        o += P([(x - 4, -36), (x + 4, -36), (x + 3, -10), (x - 3, -10)], dark, 3)
    o += P([(-46, -48), (46, -48), (45, -41), (-45, -41)], shade(red, 1.15), 4)               # rim
    o += slab([(14, -44), (44, -44), (34, 0), (12, 0)], 0.35)
    o += line("M-42,-38 L-33,-4", 3, 0.85, RIM)
    return o, (-50, -84 if full else -82, 50, 1)

BASKETS = [("basket", lambda: basket(True)), ("basket_empty", lambda: basket(False))]

def basket_handle_height():
    """World height of the handle's peak above the basket's base (pivot), written to parts.json so ItemCatalog's
    BasketHandleHeight can be checked against it (LEV-44). Both basket sprites share BASKET_WIDTH and the handle."""
    _, tight = basket(False)
    return round(BASKET_HANDLE * BASKET_WIDTH / (tight[2] - tight[0]) / (PPU / SCALE), 4)

# ------------------------------------------------------------------ LEV-65 extensions
# The art added after the first pass lives in sibling modules that register through item() / sprite() above:
#   item_parts_weapons  the 25 new weapons (guns, bows, launchers, throwables, melee, crafted upgrades, merchant-only)
#   item_parts_armor    the 10 new armours with their head, arm and leg pieces (gear_<ID>_<piece>)
#   item_parts_misc     the single-variant crafting and merchant items, ammo boxes, projectiles, effect flipbooks
#                       and the u-boat cart and merchant caravan props
EXTENSIONS = ("item_parts_weapons", "item_parts_armor", "item_parts_misc")

def load_extensions():
    """Imports the extension modules once. They `import generate_item_parts as g`, which must be this module even
    when it runs as __main__, so it is registered under its own name first."""
    import importlib
    sys.modules.setdefault("generate_item_parts", sys.modules[__name__])
    here = os.path.dirname(os.path.abspath(__file__))
    if here not in sys.path:
        sys.path.insert(0, here)
    for m in EXTENSIONS:
        importlib.import_module(m)

load_extensions()

# ------------------------------------------------------------------ render
HATCH = 4.5          # hatch spacing (art units)

def defs_for(bbox, rim=0):
    """The filters and the hatch of one sprite. R7 (R5's D20 for the shared renderer, which items keep a copy of):
    every filter region is the whole canvas in user space. A percentage region is measured on the geometry without its
    stroke, so the old -10 % jag and -15 % halo regions clipped the ink, the halo and the loot rim off short and thin
    items. The hatch line sits in the middle of its tile (it was on the edge, so half of it was cut off)."""
    minx, miny, maxx, maxy = bbox
    reg = f'filterUnits="userSpaceOnUse" x="{minx}" y="{miny}" width="{maxx - minx}" height="{maxy - miny}"'
    return f"""<defs>
<filter id="jag" {reg} color-interpolation-filters="sRGB">
  <feTurbulence type="turbulence" baseFrequency="0.12" numOctaves="1" seed="2" result="n"/>
  <feDisplacementMap in="SourceGraphic" in2="n" scale="1.6" xChannelSelector="R" yChannelSelector="G"/></filter>
<pattern id="hatch" width="{HATCH}" height="{HATCH}" patternUnits="userSpaceOnUse" patternTransform="rotate(35)">
  <line x1="{HATCH / 2}" y1="0" x2="{HATCH / 2}" y2="{HATCH}" stroke="{INK}" stroke-width="1.1" opacity="0.55"/></pattern>
<filter id="halo" {reg} color-interpolation-filters="sRGB">
  <feMorphology in="SourceAlpha" operator="dilate" radius="1.5" result="d"/>
  <feFlood flood-color="{HALO}" flood-opacity="1"/><feComposite in2="d" operator="in" result="h"/>
  <feMerge><feMergeNode in="h"/><feMergeNode in="SourceGraphic"/></feMerge></filter>
<filter id="halol" {reg} color-interpolation-filters="sRGB">
  <feMorphology in="SourceAlpha" operator="dilate" radius="{1.5 + rim}" result="o"/>
  <feFlood flood-color="{LOOT_RIM}" flood-opacity="1"/><feComposite in2="o" operator="in" result="r"/>
  <feMorphology in="SourceAlpha" operator="dilate" radius="1.5" result="d"/>
  <feFlood flood-color="{HALO}" flood-opacity="1"/><feComposite in2="d" operator="in" result="h"/>
  <feMerge><feMergeNode in="r"/><feMergeNode in="h"/><feMergeNode in="SourceGraphic"/></feMerge></filter>
<filter id="haloi" {reg} color-interpolation-filters="sRGB">
  <feMorphology in="SourceAlpha" operator="dilate" radius="1.0" result="d"/>
  <feFlood flood-color="{HALO}" flood-opacity="1"/><feComposite in2="d" operator="in" result="h"/>
  <feMerge><feMergeNode in="h"/><feMergeNode in="SourceGraphic"/></feMerge></filter>
</defs>"""

def svg_of(p):
    minx, miny, maxx, maxy = p["bbox"]
    w, h = maxx - minx, maxy - miny
    pw, ph = int(round(w * SCALE)), int(round(h * SCALE))
    inner = f'<g filter="url(#jag)">{p["body"]}</g>'
    if p["halo"]:
        inner = f'{p["under"]}<g filter="url(#{p["halo"]})">{inner}</g>'
    return pw, ph, (f'<svg xmlns="http://www.w3.org/2000/svg" width="{pw}" height="{ph}" viewBox="{minx} {miny} {w} {h}">'
                    f'{defs_for(p["bbox"], p.get("rim", 0))}{inner}</svg>')

def meta(name, p):
    minx, miny, maxx, maxy = p["bbox"]
    w, h = maxx - minx, maxy - miny
    return {"file": name + ".png", "width": int(round(w * SCALE)), "height": int(round(h * SCALE)),
            "pivotX": round((0 - minx) / w, 5), "pivotY": round(1 - (0 - miny) / h, 5), "kind": p["kind"], "item": p["item"]}

def render(name, p, outdir):
    pw, ph, svg = svg_of(p)
    html = os.path.join(outdir, "_" + name + ".html")
    with open(html, "w", encoding="utf-8") as f:
        f.write('<!doctype html><html><head><meta charset="utf-8"><style>html,body{margin:0;background:transparent;overflow:hidden}svg{display:block}</style></head><body>' + svg + "</body></html>")
    png = os.path.join(outdir, name + ".png")
    if os.path.exists(png):
        os.remove(png)
    # Headless Edge can write the screenshot and then never exit: wait for the PNG to appear and settle, then kill it.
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
    return name, meta(name, p)

def main():
    args = sys.argv[1:]
    if not args:
        sys.exit(__doc__)
    outdir = os.path.abspath(args[0])
    json_only, svg_only = "--json-only" in args, "--svg-only" in args
    prefixes = [a for a in args[1:] if not a.startswith("--")]
    os.makedirs(outdir, exist_ok=True)
    build()
    todo = {k: v for k, v in PARTS.items() if not prefixes or any(k.startswith(x) for x in prefixes)}
    sprites = {}
    manifest_path = os.path.join(outdir, "parts.json")
    if prefixes and os.path.exists(manifest_path):   # partial re-render: keep the other sprites' entries
        with open(manifest_path, encoding="utf-8") as f:
            for s in json.load(f).get("sprites", []):
                sprites[s.pop("name")] = s
    if json_only:
        for name, p in todo.items():
            sprites[name] = meta(name, p)
    elif svg_only:
        for name, p in todo.items():
            with open(os.path.join(outdir, name + ".svg"), "w", encoding="utf-8") as f:
                f.write(svg_of(p)[2])
            sprites[name] = meta(name, p)
        print("wrote", len(todo), "svg previews")
    else:
        with cf.ThreadPoolExecutor(max_workers=6) as ex:
            for name, m in ex.map(lambda kv: render(kv[0], kv[1], outdir), todo.items()):
                sprites[name] = m
                print("rendered", name, m["width"], "x", m["height"])
    items = {}
    for name, m in sprites.items():
        if m.get("kind") in ("world", "icon", "gear") and m.get("item") != "Basket":
            items.setdefault(m["item"], {})[m["kind"]] = name
    manifest = {"ppu": PPU, "scale": SCALE, "artUnit": 1.0 / (PPU / SCALE), "iconSize": 2 * ICON_BOX * SCALE,
                "basketHandleHeight": basket_handle_height(),
                "sprites": [dict(name=k, **v) for k, v in sorted(sprites.items())],
                "items": [dict(id=k, **v) for k, v in sorted(items.items())]}
    with open(manifest_path, "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=1, sort_keys=True)
    print("wrote", len(todo), "sprites" if not json_only else "sprite entries", "+ parts.json (" + str(len(sprites)) + " total)")

if __name__ == "__main__":
    main()
