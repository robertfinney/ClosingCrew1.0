"""Closing Crew - Map Generation Agent: voxel texture atlas generator.

Draws every voxel surface of the map (asphalt, grass, brick, siding, shingles, checker tile, carpet, glass, metal,
product shelves, car paint, chrome, tyres, cardboard, cart wire...) in the Closing Crew art style shared with the
characters and enemies: heavy jagged black ink, flat muted colour blocks, angular hatched shadow slabs and grime. It
reuses the character generator's drawing helpers, ink weight and SVG filters (Tools/CharacterArt/generate_parts.py) and
renders one atlas through headless Edge.

Each tile is 64 art units (256 px at SCALE 4) drawn inside a 288 px cell: the art extends 16 px past the tile on every
side so mipmaps do not bleed neighbouring tiles. Unity samples only the inner 256 px (see atlas.json and
VoxelPalette.CellPx / TilePx / PadPx). The atlas is 8 columns wide and grows a row at a time (Juice2 T2: 9 rows, 71
tiles, 2304 x 2592 px). Tiles are only ever appended: index i keeps its meaning, so VoxelTile values stay valid (a new
row moves every tile's v, so baked meshes must be rebuilt: Map Pipeline > Build All does).

Style Guide batch 3 (item g): the resolution doubled (SCALE 2 -> 4) and every tile gained real surface detail - cracks
and oil stains on asphalt, mortar wear on brick, scuffs on tile, wood grain, rust and rivets on metal, labels on
products. Item o added 16 tiles (row 6-7) for the new car models, boxes and carts. Car paint, window and tyre tiles are
drawn as one picture that VoxelPalette.SideTileMetres stretches across a car's side, not repeated per voxel.
Juice2 T2 (A8, A10, A21) softened the asphalt stain and added row 8: two clean asphalt variants and a worn checker the
map mixes in per cell, flat lighter roof tops for the car paints, and the freight truck's cargo-box side.
Juice2 round 2 (R3) faded every per-voxel border() to a seam (A8b), quietened the concrete and checker tiles, filled
the atlas's last free cell with "concrete_worn" (72 tiles, still 8 x 9) and lifted the dark car paint and glass (D6).

usage: python generate_textures.py <output dir> [--json-only]     (needs Microsoft Edge; --json-only rewrites atlas.json from the current layout)
"""
import json, math, os, random, subprocess, sys, time

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "CharacterArt"))
import generate_parts as gp  # noqa: E402

INK = gp.INK
T = 64          # tile size in art units
PAD = 4         # gutter in art units (16 px)
SCALE = 4       # px per art unit: 256 px tiles in 288 px cells
COLS = 8

TILES = []      # (name, svg body)
ASPHALT = "#5c5853"   # asphalt base; the paint chips on stripes, dashes and crossings show it through

# Extra patterns on top of gp.DEFS. Every period divides the 64-unit tile so the patterns tile seamlessly.
EXTRA_DEFS = f"""<defs>
<pattern id="hatchf" width="2.4" height="2.4" patternUnits="userSpaceOnUse" patternTransform="rotate(35)">
  <line x1="0" y1="0" x2="0" y2="2.4" stroke="{INK}" stroke-width="0.6" opacity="0.5"/></pattern>
<pattern id="honey" width="8" height="9.142857" patternUnits="userSpaceOnUse">
  <rect width="8" height="9.142857" fill="#0e0e10"/>
  <polygon points="0.6,2.3 4,0.5 7.4,2.3 7.4,4.3 4,6.1 0.6,4.3" fill="#26262a" stroke="#4a4a50" stroke-width="0.6"/>
  <polygon points="-3.4,6.9 0,5.1 3.4,6.9 3.4,8.9 0,10.7 -3.4,8.9" fill="#26262a" stroke="#4a4a50" stroke-width="0.6"/>
  <polygon points="4.6,6.9 8,5.1 11.4,6.9 11.4,8.9 8,10.7 4.6,8.9" fill="#26262a" stroke="#4a4a50" stroke-width="0.6"/></pattern>
<pattern id="tread" width="8" height="8" patternUnits="userSpaceOnUse">
  <polygon points="1,3.2 3.2,1 3.9,1.7 1.7,3.9" fill="#a4a8ae" stroke="{INK}" stroke-width="0.35"/>
  <polygon points="4.8,4.1 5.5,3.4 7.7,5.6 7,6.3" fill="#a4a8ae" stroke="{INK}" stroke-width="0.35"/>
  <line x1="1.7" y1="3.9" x2="3.9" y2="1.7" stroke="#2a2c30" stroke-width="0.5"/>
  <line x1="5.5" y1="3.4" x2="7.7" y2="5.6" stroke="#2a2c30" stroke-width="0.5" transform="translate(0,0.5)"/></pattern>
<pattern id="wire" width="8" height="8" patternUnits="userSpaceOnUse">
  <path d="M4.7,0 L4.7,8 M0,4.7 L8,4.7" stroke="#000" stroke-width="1.2" opacity="0.7"/>
  <path d="M4,0 L4,8 M0,4 L8,4" stroke="#b4b8bc" stroke-width="1"/>
  <path d="M3.7,0 L3.7,8 M0,3.7 L8,3.7" stroke="#e8ecee" stroke-width="0.35"/>
  <circle cx="4" cy="4" r="0.9" fill="#d8dcde" stroke="{INK}" stroke-width="0.3"/></pattern>
</defs>"""


def tile(name):
    def deco(fn):
        TILES.append((name, fn()))
        return fn
    return deco


def rect(x, y, w, h, fill, op=1.0, stroke=None, sw=0):
    s = f' stroke="{stroke}" stroke-width="{sw}"' if stroke else ""
    return f'<rect x="{x:.1f}" y="{y:.1f}" width="{w:.1f}" height="{h:.1f}" fill="{fill}" opacity="{op}"{s}/>'


def poly(p, fill, op=1.0, stroke=None, sw=0):
    s = f' stroke="{stroke}" stroke-width="{sw}" stroke-linejoin="miter"' if stroke else ""
    return f'<polygon points="{gp.pts(p)}" fill="{fill}" opacity="{op:.2f}"{s}/>'


def bg(col):
    return rect(-PAD, -PAD, T + 2 * PAD, T + 2 * PAD, col)


def grime(seed, op=0.22, n=7, col="#000"):
    r = random.Random(seed)
    o = ""
    for _ in range(n):
        cx, cy = r.uniform(0, T), r.uniform(0, T)
        rx, ry = r.uniform(6, 18), r.uniform(4, 12)
        o += f'<ellipse cx="{cx:.1f}" cy="{cy:.1f}" rx="{rx:.1f}" ry="{ry:.1f}" fill="{col}" opacity="{op * r.uniform(0.4, 1):.2f}"/>'
    return o


def speckle(seed, col, n=60, op=0.5, size=1.2):
    r = random.Random(seed)
    return "".join(rect(r.uniform(-PAD, T + PAD), r.uniform(-PAD, T + PAD), size, size, col, op * r.uniform(0.4, 1)) for _ in range(n))


def dots(r, x, y, w, h, n, col, op=0.6, size=0.6):
    """Specks inside one rectangle (pits in a brick, granule loss on a shingle tab)."""
    return "".join(rect(r.uniform(x, x + w - size), r.uniform(y, y + h - size), size, size, col, op * r.uniform(0.5, 1)) for _ in range(n))


def hatch_rect(x, y, w, h, op=0.3):
    return f'<rect x="{x}" y="{y}" width="{w}" height="{h}" fill="url(#hatch)" opacity="{op}"/>'


def fine_hatch(x, y, w, h, op=0.4):
    return f'<rect x="{x}" y="{y}" width="{w}" height="{h}" fill="url(#hatchf)" opacity="{op}"/>'


# Juice2 A8b (round 2, R3): the per-voxel outline is now a faint seam, not ink. Two neighbouring faces drew 2 x 2.6
# units of full ink (about 3 px at play zoom), as strong as the InkEdge contour (#15110C, 2 px), so walls and shelves
# read as grids instead of outlined objects. Every border() is scaled to 0.7 x the width at 0.4 x the opacity; the
# object silhouette now comes from the ink pass.
BORDER_WIDTH = 0.7
BORDER_OPACITY = 0.4


def border(w=2.6, op=1.0):
    """Faint seam round the voxel face: blocks still read as blocks, but the object's ink contour dominates (A8b)."""
    w, op = w * BORDER_WIDTH, op * BORDER_OPACITY
    return f'<rect x="{w / 2:.2f}" y="{w / 2:.2f}" width="{T - w:.2f}" height="{T - w:.2f}" fill="none" stroke="{INK}" stroke-width="{w:.2f}" opacity="{op:.2f}"/>'


def line(d, w=2, op=1.0, col=INK):
    return gp.line(d, w, op, col)


# ------------------------------------------------------------------ detail helpers (the 4 px / unit layer)
def blob(r, cx, cy, rad, n=12, jitter=0.35, squash=1.0):
    """Irregular angular blob: points round (cx, cy), radius jittered - stains, chips, rust patches."""
    return [(cx + math.cos(a) * rad * r.uniform(1 - jitter, 1 + jitter), cy + math.sin(a) * rad * squash * r.uniform(1 - jitter, 1 + jitter))
            for a in (i * 2 * math.pi / n for i in range(n))]


def crack(seed, x, y, ang, length, w=0.9, op=0.85, col=INK, branch=2):
    """A jagged hairline crack: a random walk of short straight segments with a couple of forks."""
    r = random.Random(seed)
    o, d, left = "", f"M{x:.1f},{y:.1f}", length
    while left > 0:
        step = r.uniform(2, 4.5)
        ang += r.uniform(-0.6, 0.6)
        x, y = x + math.cos(ang) * step, y + math.sin(ang) * step
        d += f" L{x:.1f},{y:.1f}"
        left -= step
        if branch > 0 and r.random() < 0.18:
            o += crack(r.randrange(1 << 30), x, y, ang + r.choice((-1, 1)) * r.uniform(0.6, 1.2), left * 0.45, w * 0.7, op * 0.85, col, branch - 1)
            branch -= 1
    return line(d, w, op, col) + o


def stain(seed, cx, cy, rad, col="#000", op=0.3, sheen=None):
    """A soaked-in stain: a dark irregular blob with a darker core and (oil) a faint sheen ring."""
    r = random.Random(seed)
    o = poly(blob(r, cx, cy, rad, 14, 0.3, 0.7), col, op) + poly(blob(r, cx + r.uniform(-1, 1), cy, rad * 0.55, 10, 0.3, 0.7), col, op * 0.9)
    if sheen:
        o += f'<ellipse cx="{cx:.1f}" cy="{cy:.1f}" rx="{rad * 0.8:.1f}" ry="{rad * 0.5:.1f}" fill="none" stroke="{sheen}" stroke-width="0.5" opacity="0.35"/>'
    return o


def scuffs(seed, n, col="#000", op=0.3, x0=0, y0=0, x1=T, y1=T, w=0.6):
    """Short curved scuff and scratch strokes."""
    r = random.Random(seed)
    o = ""
    for _ in range(n):
        x, y = r.uniform(x0, x1), r.uniform(y0, y1)
        a = r.uniform(0, math.pi)
        l = r.uniform(2, 7)
        bx, by = x + math.cos(a) * l, y + math.sin(a) * l
        o += line(f"M{x:.1f},{y:.1f} Q{(x + bx) / 2 + r.uniform(-1.5, 1.5):.1f},{(y + by) / 2 + r.uniform(-1.5, 1.5):.1f} {bx:.1f},{by:.1f}", w, op * r.uniform(0.5, 1), col)
    return o


def chips(seed, n, col, op=0.8, x0=0, y0=0, x1=T, y1=T, size=1.6):
    """Small angular chips knocked out of a surface (showing what is under it)."""
    r = random.Random(seed)
    return "".join(poly(blob(r, r.uniform(x0, x1), r.uniform(y0, y1), size * r.uniform(0.5, 1.2), 5, 0.45), col, op) for _ in range(n))


def rivet(x, y, rad=1.4):
    return (f'<circle cx="{x:.1f}" cy="{y:.1f}" r="{rad}" fill="#3a3c40" stroke="{INK}" stroke-width="0.6"/>'
            f'<circle cx="{x - rad * 0.35:.1f}" cy="{y - rad * 0.35:.1f}" r="{rad * 0.35:.2f}" fill="#b8bcc2" opacity="0.8"/>')


def rust(seed, cx, cy, rad, drips=2):
    """A rust patch: brown-orange blob, darker pitted core, speckle and short streaks running down."""
    r = random.Random(seed)
    o = poly(blob(r, cx, cy, rad, 11, 0.4), "#6a3a1e", 0.75) + poly(blob(r, cx, cy, rad * 0.5, 8, 0.4), "#3e200e", 0.8)
    for _ in range(int(rad * 5)):
        o += rect(cx + r.uniform(-rad, rad), cy + r.uniform(-rad, rad), 0.7, 0.7, r.choice(("#a0582a", "#2a140a")), 0.8)
    for _ in range(drips):
        x = cx + r.uniform(-rad * 0.6, rad * 0.6)
        o += line(f"M{x:.1f},{cy:.1f} L{x + r.uniform(-0.5, 0.5):.1f},{cy + rad + r.uniform(3, 9):.1f}", 0.8, 0.5, "#5a2e14")
    return o


def grain(seed, y0, y1, n=6, col="#2a1a0e", op=0.45, x0=-PAD, x1=T + PAD, knots=1):
    """Wood grain: wavy lines between y0 and y1 plus inked knots the lines swerve round."""
    r = random.Random(seed)
    o = ""
    ks = [(r.uniform(x0 + 8, x1 - 8), r.uniform(y0 + 2, y1 - 2)) for _ in range(knots)]
    for i in range(n):
        y = y0 + (i + 0.5) * (y1 - y0) / n
        d = f"M{x0},{y:.1f}"
        for x in range(int(x0) + 6, int(x1) + 7, 6):
            dy = sum(2.2 * math.exp(-((x - kx) ** 2) / 30) * (1 if y < ky else -1) for kx, ky in ks if abs(y - ky) < 5)
            d += f" L{x},{y + dy + r.uniform(-0.6, 0.6):.1f}"
        o += line(d, r.uniform(0.4, 0.8), op * r.uniform(0.6, 1), col)
    for kx, ky in ks:
        o += (f'<ellipse cx="{kx:.1f}" cy="{ky:.1f}" rx="2.6" ry="1.3" fill="{col}" opacity="{op + 0.2:.2f}"/>'
              f'<ellipse cx="{kx:.1f}" cy="{ky:.1f}" rx="4" ry="2.2" fill="none" stroke="{col}" stroke-width="0.5" opacity="{op:.2f}"/>')
    return o


def stones(seed, n, cols, size=1.4):
    """Embedded aggregate: little angular inked stones."""
    r = random.Random(seed)
    o = ""
    for _ in range(n):
        p = blob(r, r.uniform(-PAD, T + PAD), r.uniform(-PAD, T + PAD), size * r.uniform(0.5, 1.1), 5, 0.4)
        o += poly(p, r.choice(cols), r.uniform(0.6, 0.95), INK, 0.3)
    return o


def text(x, y, s, size, col=INK, op=1.0, anchor="middle", weight="bold", spacing=0.3, extra=""):
    return (f'<text x="{x:.1f}" y="{y:.1f}" font-family="Georgia, \'Times New Roman\', serif" font-size="{size}" font-weight="{weight}" '
            f'letter-spacing="{spacing}" text-anchor="{anchor}" fill="{col}" opacity="{op}" {extra}>{s}</text>')


# ------------------------------------------------------------------ row 0: ground
def inner_grime(seed, op, n=7, col="#000"):
    """grime() kept inside the tile: no blotch is cut by the cell edge, so neighbouring cells of different asphalt
    variants meet without a hard seam (Juice2 A8)."""
    r = random.Random(seed)
    o = ""
    for _ in range(n):
        rx, ry = r.uniform(5, 12), r.uniform(3, 8)
        cx, cy = r.uniform(rx + 1, T - rx - 1), r.uniform(ry + 1, T - ry - 1)
        o += f'<ellipse cx="{cx:.1f}" cy="{cy:.1f}" rx="{rx:.1f}" ry="{ry:.1f}" fill="{col}" opacity="{op * r.uniform(0.4, 1):.2f}"/>'
    return o


def asphalt_base(grime_seed=3, grime_op=0.2):
    """Bare asphalt: aggregate, specks and soft grime, no stain or crack. Every asphalt tile starts from it.
    LEV-20 (D6): lifted from near-black #2b2b2e to a mid-dark warm grey (sRGB ~0.32 average after grime) so the day
    lot reads as daylit asphalt. Night stays dark: near-black ambient, so the brighter albedo shows only in lamp pools.
    The variants pass their own grime seed so the soft blotches don't line up from cell to cell either (Juice2 A8)."""
    return (bg(ASPHALT) + speckle(1, "#7c7872", 150, 0.5, 0.8) + speckle(2, "#34312d", 110, 0.55, 0.9) + speckle(101, "#9a968e", 70, 0.6, 0.5)
            + stones(102, 16, ("#6e6a64", "#848078", "#4c4844"), 1.1) + inner_grime(grime_seed, grime_op))


@tile("asphalt")
def _():
    # Juice2 A8: the stained, sealed-crack cell. MapGenerator paints it on about 1 lot cell in 4 (a hash of the cell
    # picks it, asphalt_clean or asphalt_patch), so the lip-shaped stain no longer sits on every 1 m cell; stain 0.3 -> 0.15.
    return (asphalt_base()
            + stain(103, 46, 50, 7, "#000", 0.15, "#7a6a9a")
            + line("M6,40 L18,34 L22,44 L34,40", 2.4, 0.7, "#1a1816") + line("M6,40 L18,34 L22,44 L34,40", 0.5, 0.35, "#8e8a82")   # sealed crack
            + crack(104, 38, 12, 0.3, 26, 0.8, 0.75) + crack(105, 4, 8, 1.2, 12, 0.6, 0.6))


# Stripes, dashes and crossings sit on bare asphalt (Juice2 A8): the stain and crack no longer repeat down every line.
@tile("asphalt_stripe_z")
def _():
    return (asphalt_base() + rect(29, -PAD, 6, T + 2 * PAD, "#c8bc8a", 0.9) + speckle(5, ASPHALT, 34, 0.6, 1.1)
            + chips(106, 6, ASPHALT, 0.85, 29, 0, 35, 64, 1.1) + line("M29,0 L29,64 M35,0 L35,64", 0.6, 0.5, "#3a3428"))


@tile("asphalt_stripe_x")
def _():
    return (asphalt_base() + rect(-PAD, 29, T + 2 * PAD, 6, "#c8bc8a", 0.9) + speckle(6, ASPHALT, 34, 0.6, 1.1)
            + chips(107, 6, ASPHALT, 0.85, 0, 29, 64, 35, 1.1) + line("M0,29 L64,29 M0,35 L64,35", 0.6, 0.5, "#3a3428"))


@tile("road_dash_x")
def _():
    return (asphalt_base() + rect(8, 29, 48, 6, "#c89a2a", 0.95) + speckle(7, ASPHALT, 24, 0.6, 1.1) + chips(108, 5, ASPHALT, 0.85, 8, 29, 56, 35, 1.2)
            + rect(8, 34, 48, 1, "#000", 0.25))


@tile("road_dash_z")
def _():
    return (asphalt_base() + rect(29, 8, 6, 48, "#c89a2a", 0.95) + speckle(8, ASPHALT, 24, 0.6, 1.1) + chips(109, 5, ASPHALT, 0.85, 29, 8, 35, 56, 1.2)
            + rect(34, 8, 1, 48, "#000", 0.25))


def concrete_base(grime_seed=11, grime_op=0.18):
    """Bare poured concrete: aggregate, specks, soft grime kept inside the tile. Every concrete tile starts from it."""
    return (bg("#77736b") + speckle(9, "#5a5650", 110, 0.5, 0.9) + speckle(10, "#9a958a", 70, 0.5, 0.8) + speckle(110, "#4a4640", 50, 0.6, 0.5)
            + stones(111, 10, ("#8a857a", "#625e56"), 0.9) + inner_grime(grime_seed, grime_op))


@tile("concrete")
def _():
    # Juice2 A8 (round 2, R3): the back-room floor showed the same lip mark, stain and corner joint on every 0.5 m
    # voxel (12_BackRoom). The lip mark and the full-ink joint along two edges are gone (a faint seam on one edge
    # stays), the stain is fainter and smaller; MapGenerator mixes in "concrete_worn" on 1 back-room voxel in 3.
    return (concrete_base() + stain(112, 20, 22, 4, "#2a2620", 0.08)
            + line("M0,0.8 L64,0.8", 1.0, 0.25) + crack(113, 24, 52, -0.4, 12, 0.6, 0.45)
            + scuffs(114, 3, "#3a362e", 0.22))


@tile("curb")
def _():
    return (bg("#8a857a") + speckle(12, "#5a5650", 80, 0.5, 0.9) + speckle(115, "#a8a294", 40, 0.5, 0.7) + chips(116, 5, "#5a5650", 0.8, 0, 32, 64, 40, 1.4)
            + rect(0, 0, 64, 2, "#c8c0a0", 0.25) + hatch_rect(0, 40, 64, 24, 0.5) + stain(117, 40, 52, 8, "#000", 0.25)
            + rect(0, 38, 64, 3, INK, 0.9) + crack(118, 20, 2, 1.4, 14, 0.7, 0.6) + border(2.2, 0.8))


@tile("grass")
def _():
    o = bg("#34402a") + speckle(13, "#4a5a34", 120, 0.8, 1.4) + speckle(14, "#1e2818", 80, 0.7, 1.3) + speckle(119, "#5e6e40", 40, 0.6, 0.8)
    r = random.Random(15)
    for _ in range(44):
        x, y = r.uniform(0, 64), r.uniform(0, 64)
        o += line(f"M{x:.1f},{y:.1f} L{x + r.uniform(-2, 2):.1f},{y - r.uniform(3, 6):.1f}", r.uniform(0.6, 1.2), 0.8, "#1a2214")
    for _ in range(14):   # lit blade tips
        x, y = r.uniform(0, 64), r.uniform(0, 64)
        o += line(f"M{x:.1f},{y:.1f} L{x + r.uniform(-1.5, 1.5):.1f},{y - r.uniform(2, 4):.1f}", 0.6, 0.7, "#6e7e48")
    for _ in range(3):    # clover clumps
        x, y = r.uniform(6, 58), r.uniform(6, 58)
        o += "".join(f'<circle cx="{x + dx:.1f}" cy="{y + dy:.1f}" r="1.3" fill="#3e5030" stroke="{INK}" stroke-width="0.4"/>' for dx, dy in ((0, -1.2), (-1.1, 0.6), (1.1, 0.6)))
    return o + poly(blob(r, 44, 20, 4, 9, 0.4), "#4a3826", 0.5) + grime(16, 0.15)


# ------------------------------------------------------------------ row 1
@tile("dirt")
def _():
    r = random.Random(120)
    o = bg("#4a3826") + speckle(17, "#6a5236", 100, 0.8, 1.4) + speckle(18, "#2a1e14", 90, 0.6, 1.0) + stones(121, 14, ("#7a6a52", "#5a4a36", "#8a7a62"), 1.2)
    for _ in range(4):    # root threads and footprint scrapes
        x, y = r.uniform(0, 60), r.uniform(0, 60)
        o += line(f"M{x:.1f},{y:.1f} q{r.uniform(3, 6):.1f},{r.uniform(-3, 3):.1f} {r.uniform(8, 14):.1f},{r.uniform(-2, 2):.1f}", 0.6, 0.5, "#1e140c")
    return o + crack(122, 10, 30, 0.1, 20, 0.7, 0.55, "#1a120a") + grime(19, 0.2)


@tile("brick")
def _():
    r = random.Random(123)
    o = bg("#4a2a20") + speckle(124, "#7a6a5a", 70, 0.6, 0.8)        # mortar with sand grains
    for r_ in range(8):
        y = r_ * 8
        off = 0 if r_ % 2 == 0 else 8
        for c in range(-1, 5):
            x = c * 16 + off
            shade = ["#6a3424", "#5e2e22", "#723a28", "#62301e"][(r_ * 3 + c) % 4]
            o += rect(x + 0.8, y + 0.8, 14.4, 6.4, shade)
            o += rect(x + 0.8, y + 0.8, 14.4, 0.8, "#a06048", 0.35)  # lit top edge
            o += rect(x + 0.8, y + 5.2, 14.4, 2, "#000", 0.25)
            o += dots(r, x + 1, y + 1, 14, 6, 6, "#3a1a12")                              # fired pits
            if r.random() < 0.3:   # chipped corner
                cx_, cy_ = x + r.choice((1.5, 13.7)), y + r.choice((1.5, 5.6))
                o += poly(blob(r, cx_, cy_, 1.4, 5, 0.4), "#3a2018", 0.9)
            if r.random() < 0.12:  # cracked brick
                o += line(f"M{x + r.uniform(4, 11):.1f},{y + 0.8:.1f} L{x + r.uniform(5, 10):.1f},{y + 4:.1f} L{x + r.uniform(4, 11):.1f},{y + 7.2:.1f}", 0.6, 0.8)
    o += f'<g opacity="0.9">{line("M0,8 L64,8 M0,16 L64,16 M0,24 L64,24 M0,32 L64,32 M0,40 L64,40 M0,48 L64,48 M0,56 L64,56", 1.2, 0.8)}</g>'
    for _ in range(5):     # eroded mortar: dark recessed gaps along the joints
        y = r.randrange(1, 8) * 8
        x = r.uniform(0, 56)
        o += rect(x, y - 0.6, r.uniform(3, 8), 1.4, "#1a0c08", 0.7)
    return o + stain(125, 20, 60, 9, "#000", 0.25) + grime(20, 0.25) + hatch_rect(40, 0, 24, 64, 0.25) + border(2.6)


@tile("checker")
def _():
    # 2 x 2 checks per voxel face (a 25 cm tile at 0.5 m voxels). Eval I8: a quiet floor behind the sprites, as in the
    # mockup - muted cream and warm grey a small value step apart, soft grout, the scuffs and chips kept.
    o = bg("#9c9178") + rect(0, 0, 32, 32, "#827766") + rect(32, 32, 32, 32, "#827766")
    o += speckle(126, "#ada288", 40, 0.35, 0.6) + speckle(127, "#706656", 40, 0.3, 0.6)     # terrazzo flecks
    o += rect(1, 1, 30, 1, "#928876", 0.4) + rect(33, 33, 30, 1, "#928876", 0.4)            # bevel light on the grey checks
    o += line("M0,32 L64,32 M32,0 L32,64", 1.0, 0.4) + line("M0,32.8 L64,32.8 M32.8,0 L32.8,64", 0.5, 0.25, "#b8ae94")
    # Juice2 A8 (round 2, R3): the chipped grout corner at the centre and the 14 dark scuffs were the same mark on every
    # 0.5 m voxel; 6 faint scuffs stay, the chip moved to "checker_worn"'s off-centre crack.
    o += scuffs(128, 6, "#2a261c", 0.22, w=0.6)
    return o + inner_grime(21, 0.1, 6, "#3a2a14") + speckle(22, "#000", 40, 0.2, 0.8)


@tile("drywall")
def _():
    return (bg("#8a8270") + speckle(23, "#6a6250", 60, 0.5, 0.8) + speckle(130, "#a29a86", 40, 0.4, 0.6) + grime(24, 0.18, 6, "#3a2a14")
            + line("M20,0 L20,64", 0.6, 0.3, "#5a5240") + line("M18,0 L18,64 M22,0 L22,64", 2.4, 0.08, "#c8c0aa")   # taped seam
            + scuffs(131, 6, "#3a3020", 0.35) + f'<circle cx="46" cy="22" r="1" fill="#3a3020" opacity="0.6"/><circle cx="12" cy="44" r="0.8" fill="#3a3020" opacity="0.5"/>'
            + stain(132, 50, 8, 6, "#5a4a2a", 0.18) + hatch_rect(44, 0, 20, 64, 0.2) + border(2.2, 0.85))


@tile("bath_tile")
def _():
    r = random.Random(133)
    o = bg("#b4b8b4")
    for i in range(8):
        for j in range(8):
            if r.random() < 0.18:
                o += rect(i * 8 + 0.6, j * 8 + 0.6, 6.8, 6.8, r.choice(("#a6aaa6", "#c2c6c2")))
            o += rect(i * 8 + 1.2, j * 8 + 1.2, 2.4, 0.7, "#e8ecea", 0.6)              # glaze glint
    for i in range(1, 8):
        o += line(f"M0,{i * 8} L64,{i * 8} M{i * 8},0 L{i * 8},64", 0.9, 0.55, "#5a605c")
    o += line("M0,48 L64,48 M0,56 L64,56", 1.2, 0.35, "#4a4a2a")                          # grimy low grout
    o += line("M40.5,8.5 L43,12 L42,15.5", 0.5, 0.7) + chips(134, 2, "#7a7e7a", 0.8, 8, 40, 24, 48, 1)
    return o + grime(25, 0.12, 5, "#4a4a2a") + border(2.2, 0.8)


@tile("carpet")
def _():
    o = bg("#2e3644") + speckle(26, "#46506a", 220, 0.7, 0.9) + speckle(27, "#1a1e28", 160, 0.7, 0.9) + speckle(135, "#5a6480", 60, 0.5, 0.5)
    for i in range(0, 64, 8):  # faint looped pile rows
        o += line(f"M0,{i + 2} L64,{i + 2}", 0.5, 0.15, "#5a6480")
    return o + stain(136, 22, 40, 7, "#14100c", 0.3) + stain(137, 50, 14, 4, "#14100c", 0.2) + grime(28, 0.15)


@tile("wood_floor")
def _():
    o = bg("#5a3e26")
    for i in range(4):
        y = i * 16
        o += rect(0, y, 64, 15, ["#6a4a2e", "#5e4028", "#664630", "#5a3c24"][i])
        o += grain(140 + i, y + 1, y + 14, 4, "#2a1a0e", 0.4, knots=i % 2)
        o += line(f"M{(i * 23) % 64},{y} L{(i * 23) % 64},{y + 15}", 1.2, 0.7)
        o += line(f"M4,{y + 5} Q30,{y + 2} 60,{y + 6}", 0.8, 0.35)
        o += rect(0, y, 64, 1, "#8a6a46", 0.4)                                            # board edge catching light
        o += f'<circle cx="{(i * 23 + 4) % 64}" cy="{y + 4}" r="0.8" fill="{INK}"/><circle cx="{(i * 23 + 4) % 64}" cy="{y + 11}" r="0.8" fill="{INK}"/>'
    o += scuffs(144, 8, "#1a0e06", 0.3)
    return o + line("M0,16 L64,16 M0,32 L64,32 M0,48 L64,48", 1.4, 0.8) + grime(29, 0.15)


def siding(base, light, seed):
    r = random.Random(seed * 7)
    o = bg(base)
    for i in range(8):
        y = i * 8
        o += rect(0, y, 64, 6, light, 0.9) + rect(0, y + 6, 64, 2, "#000", 0.35) + rect(0, y, 64, 0.7, "#ffffff", 0.08)
        o += line(f"M0,{y + 3:.1f} L64,{y + 3.4:.1f}", 0.4, 0.15)                         # faux wood-grain emboss
    for _ in range(3):        # cracked / warped boards
        x, y = r.uniform(4, 56), r.randrange(8) * 8
        o += line(f"M{x:.1f},{y + 1} L{x + r.uniform(4, 9):.1f},{y + 4} L{x + r.uniform(8, 14):.1f},{y + 5}", 0.6, 0.7)
    o += "".join(f'<circle cx="{x}" cy="{y + 4}" r="0.6" fill="{INK}" opacity="0.8"/>' for x in (16, 48) for y in range(0, 64, 8))   # nail heads at the studs
    o += chips(seed * 3, 4, base, 0.9, 0, 0, 64, 64, 1.2)
    return (o + line("M0,8 L64,8 M0,16 L64,16 M0,24 L64,24 M0,32 L64,32 M0,40 L64,40 M0,48 L64,48 M0,56 L64,56", 1, 0.7) + grime(seed, 0.2)
            + rect(0, 54, 64, 10, "#1a1408", 0.18) + hatch_rect(44, 0, 20, 64, 0.25) + border(2.4))


@tile("siding_blue")
def _():
    return siding("#2a3644", "#3c4c5e", 30)


# ------------------------------------------------------------------ row 2
@tile("siding_tan")
def _():
    return siding("#5e5034", "#7a6a48", 31)


@tile("siding_gray")
def _():
    return siding("#3e3e3c", "#5a5a56", 32)


def shingles(base, light, seed):
    r = random.Random(seed * 5)
    o = bg(base)
    for r_ in range(6):
        y = r_ * 11
        off = 0 if r_ % 2 == 0 else 6
        for c in range(-1, 6):
            x = c * 12 + off
            col = light if r.random() > 0.2 else base
            o += gp.P([(x, y), (x + 12, y), (x + 11, y + 10), (x + 1, y + 10)], col, 1.4)
            o += dots(r, x + 1.5, y + 1, 9, 7, 5, "#8a8478", 0.5)                         # granule loss
            o += rect(x + 1, y + 8, 10, 2, "#000", 0.3)                                   # shadow under the tab
            if r.random() < 0.12:   # curled / torn tab
                o += poly([(x + 7, y + 10), (x + 11, y + 10), (x + 11.5, y + 6)], INK, 0.85)
    o += stain(seed * 11, 20, 50, 8, "#2a3a1a", 0.3)                                       # moss
    return o + grime(seed, 0.3) + hatch_rect(0, 0, 64, 64, 0.18)


@tile("roof_dark")
def _():
    return shingles("#1c1a1c", "#2e2a2c", 33)


@tile("roof_red")
def _():
    return shingles("#2a1210", "#4a1e18", 34)


@tile("corp_panel")
def _():
    return (bg("#5e6266") + speckle(35, "#44484c", 60, 0.5, 0.8) + rect(0, 0, 64, 1, "#8a8e92", 0.5) + rect(0, 30, 64, 4, "#3a3e42")
            + line("M0,32 L64,32 M32,0 L32,64", 1.4, 0.8) + "".join(rivet(x, y, 1) for x in (4, 28, 36, 60) for y in (4, 28, 36, 60))
            + line("M10,40 L10,62 M50,2 L50,26", 3, 0.12, "#000") + stain(145, 46, 56, 6, "#000", 0.2)            # rain streaks
            + grime(36, 0.15) + hatch_rect(44, 0, 20, 64, 0.2) + border(2.6))


@tile("glass")
def _():
    return (bg("#18222e") + rect(0, 0, 64, 24, "#2a3a4a", 0.5) + f'<polygon points="6,64 30,0 42,0 18,64" fill="#5a7890" opacity="0.35"/>'
            + f'<polygon points="36,64 52,0 56,0 40,64" fill="#8aa8c0" opacity="0.25"/>' + line("M10,10 L18,6", 0.6, 0.5, "#c8dce8")
            + speckle(146, "#8aa8c0", 30, 0.25, 0.6) + rect(3, 56, 58, 5, "#000", 0.25)                          # dust and grime along the sill
            + hatch_rect(0, 0, 64, 64, 0.15) + line("M3.5,3.5 L60.5,3.5 L60.5,60.5 L3.5,60.5 Z", 0.8, 0.5, "#8a9098") + border(3.2))


@tile("metal")
def _():
    o = bg("#5a5e64")
    for i in range(0, 64, 4):
        o += line(f"M0,{i} L64,{i + 1}", 0.6, 0.25, "#8a8e96")
    o += scuffs(147, 10, "#c8ccd2", 0.3, w=0.4) + rust(148, 50, 46, 4, 2) + rust(149, 12, 20, 2, 1)
    o += line("M4,4 L60,4 M4,60 L60,60", 0.8, 0.5, "#2a2c30") + "".join(rivet(x, y, 1) for x in range(14, 54, 10) for y in (6, 58))
    return o + grime(37, 0.2) + hatch_rect(40, 0, 24, 64, 0.25) + border(2.4) + "".join(rivet(x, y, 1.6) for x, y in ((6, 6), (58, 6), (6, 58), (58, 58)))


@tile("frost")
def _():
    r = random.Random(150)
    o = bg("#9aa8b2") + speckle(38, "#d8e4ea", 140, 0.8, 1.2) + speckle(39, "#6a7a86", 60, 0.5, 0.9)
    for _ in range(6):        # ice crystals
        x, y = r.uniform(6, 58), r.uniform(6, 58)
        s = r.uniform(1.5, 3)
        o += line(f"M{x - s:.1f},{y:.1f} L{x + s:.1f},{y:.1f} M{x - s / 2:.1f},{y - s:.1f} L{x + s / 2:.1f},{y + s:.1f} M{x + s / 2:.1f},{y - s:.1f} L{x - s / 2:.1f},{y + s:.1f}", 0.5, 0.7, "#f4f8fa")
    return o + line("M8,10 L20,16 M40,40 L54,46 M10,48 L18,54", 1, 0.5, "#e8f0f4") + rect(0, 56, 64, 8, "#6a7a86", 0.25) + border(2.4, 0.8)


# ------------------------------------------------------------------ row 3
@tile("garage_door")
def _():
    o = bg("#6a6458")
    for i in range(4):
        o += rect(2, i * 16 + 2, 60, 12, "#7e7868") + rect(2, i * 16 + 2, 60, 1, "#9a9484", 0.6) + hatch_rect(46, i * 16 + 2, 16, 12, 0.3)
        o += rect(6, i * 16 + 5, 24, 6, "#000", 0.12) + rect(34, i * 16 + 5, 24, 6, "#000", 0.12)      # pressed panels
    o += rect(28, 54, 8, 3, "#3a3a3a", 1, INK, 0.6) + rust(151, 8, 60, 2.5, 1) + scuffs(152, 6, "#2a261e", 0.4, 0, 40, 64, 64)
    return o + line("M0,16 L64,16 M0,32 L64,32 M0,48 L64,48", 2, 0.9) + grime(40, 0.2) + rect(0, 58, 64, 6, "#000", 0.2) + border(2.6)


@tile("door")
def _():
    return (bg("#3e2818") + grain(153, 0, 64, 8, "#1e120a", 0.35) + rect(8, 6, 48, 22, "#4e3420", 1, INK, 1.4) + rect(8, 34, 48, 24, "#4e3420", 1, INK, 1.4)
            + grain(154, 8, 27, 3, "#2a1a0e", 0.35, 9, 55, 0) + grain(155, 35, 57, 3, "#2a1a0e", 0.35, 9, 55, 0)
            + rect(9, 7, 46, 1, "#6e4e30", 0.6) + rect(9, 35, 46, 1, "#6e4e30", 0.6)
            + rect(49, 37, 6, 14, "#b89a4a", 0.18) + scuffs(156, 5, "#1a0e06", 0.4, 40, 24, 60, 44)                # worn round the knob
            + f'<circle cx="52" cy="32" r="2.4" fill="#b89a4a" stroke="{INK}" stroke-width="1"/><circle cx="51.3" cy="31.3" r="0.7" fill="#f0e0a0"/>'
            + rect(51, 36, 2, 1.2, INK) + hatch_rect(40, 0, 24, 64, 0.25) + rect(0, 58, 64, 6, "#000", 0.2) + border(2.6))


@tile("wood")
def _():
    o = bg("#5e4028")
    r = random.Random(41)
    for i in range(7):
        y = i * 9 + r.uniform(-1, 1)
        o += line(f"M0,{y:.1f} Q32,{y + r.uniform(-3, 3):.1f} 64,{y:.1f}", 0.9, 0.45, "#2a1a0e")
    o += grain(157, 0, 64, 12, "#3a2414", 0.3, knots=2) + speckle(158, "#7a5a3a", 40, 0.4, 0.6)
    return o + scuffs(159, 4, "#1a0e06", 0.35) + grime(42, 0.15) + hatch_rect(44, 0, 20, 64, 0.2) + border(2.2, 0.9)


@tile("plastic_white")
def _():
    return (bg("#b4b0a4") + rect(0, 0, 64, 10, "#d4d0c4", 0.5) + rect(6, 4, 30, 1.2, "#f0ece0", 0.7) + speckle(160, "#8a8678", 30, 0.3, 0.6)
            + scuffs(161, 8, "#5a5244", 0.35) + stain(162, 40, 54, 7, "#6a5a3a", 0.18) + grime(43, 0.15, 5, "#4a4030")
            + hatch_rect(44, 0, 20, 64, 0.2) + border(2.2, 0.9))


@tile("plastic_black")
def _():
    return (bg("#1e1e22") + rect(4, 4, 56, 56, "#2a2a30") + rect(4, 4, 56, 1, "#44444c", 0.8) + line("M8,10 L24,10", 1.4, 0.6, "#5a5a66")
            + scuffs(163, 8, "#6a6a76", 0.3, 4, 4, 60, 60, 0.4) + speckle(164, "#3a3a42", 50, 0.5, 0.6) + rect(4, 54, 56, 6, "#000", 0.3) + border(2.2))


@tile("cubicle")
def _():
    o = bg("#3e4652") + speckle(44, "#56606e", 170, 0.7, 0.9) + speckle(45, "#262c36", 110, 0.7, 0.9)
    o += rect(0, 0, 64, 5, "#8a8e94") + rect(0, 0, 64, 1, "#b8bcc2", 0.7) + rect(0, 4, 64, 1, INK, 0.6)
    o += rect(14, 16, 12, 9, "#d8c890", 1, INK, 0.6) + line("M16,19 L24,19 M16,21.5 L22,21.5", 0.5, 0.6)         # pinned memo
    o += rect(38, 26, 9, 9, "#c8c060", 1, INK, 0.5) + f'<circle cx="20" cy="16.5" r="0.9" fill="#a02a1a"/><circle cx="42.5" cy="26.5" r="0.9" fill="#2a4a8a"/>'
    return o + stain(165, 30, 52, 6, "#14100c", 0.2) + border(2.2)


@tile("locker")
def _():
    o = bg("#3e4a40") + rect(4, 4, 56, 56, "#4a584c", 1, INK, 1.4) + rect(5, 5, 54, 1, "#6a7a6c", 0.7)
    for y in (10, 14, 18, 46, 50):
        o += rect(14, y, 36, 1.8, INK, 0.9) + rect(14, y + 1.8, 36, 0.6, "#6a7a6c", 0.6)
    o += rect(14, 26, 14, 8, "#c8bc98", 1, INK, 0.6) + line("M16,29 L26,29 M16,31.5 L23,31.5", 0.5, 0.7)          # name card
    o += scuffs(166, 8, "#1a221c", 0.4, w=0.6) + chips(167, 5, "#7a7a6a", 0.7, 6, 40, 58, 58, 1) + rust(168, 10, 56, 2, 1)
    return o + rect(48, 28, 4, 10, "#9a9a8a", 1, INK, 1) + rect(49, 31, 2, 3, INK) + hatch_rect(44, 0, 20, 64, 0.25) + border(2.4)


@tile("counter")
def _():
    return (bg("#6e6656") + speckle(46, "#8a8270", 80, 0.5, 0.8) + speckle(47, "#4a4436", 60, 0.5, 0.8) + speckle(169, "#b0a890", 30, 0.5, 0.5)
            + rect(0, 0, 64, 6, "#8a826e") + rect(0, 0, 64, 1, "#b0a890", 0.7) + rect(0, 5, 64, 1, INK, 0.6)
            + f'<ellipse cx="40" cy="30" rx="5" ry="3.4" fill="none" stroke="#3a3226" stroke-width="0.7" opacity="0.5"/>'   # mug ring
            + scuffs(170, 10, "#3a3226", 0.35) + stain(171, 16, 46, 6, "#2a2418", 0.2) + border(2.2))


# ------------------------------------------------------------------ row 4
@tile("caution")
def _():
    o = bg("#c8a02a")
    for i in range(-2, 6):
        o += f'<polygon points="{i * 16},64 {i * 16 + 8},64 {i * 16 + 72},0 {i * 16 + 64},0" fill="{INK}"/>'
    o += chips(172, 10, "#5a5040", 0.8, 0, 0, 64, 64, 1.1) + scuffs(173, 8, "#e8d070", 0.4, w=0.5) + rust(174, 52, 12, 2.2, 1)
    return o + grime(48, 0.2) + border(2.2)


def products(seed):
    r = random.Random(seed)
    cols = ["#7a2a1e", "#2a4a6a", "#8a6a1e", "#3a5a2a", "#6a3a5a", "#a0702a", "#2a5a5a", "#8a3a2a", "#c8b48a"]
    o = bg("#2a2620")
    for row in range(3):
        y = row * 21 + 2
        x = 2
        while x < 62:
            w = r.choice([5, 6, 7, 8])
            h = r.choice([12, 14, 16])
            wd, top = min(w, 62 - x), y + 17 - h
            col = r.choice(cols)
            o += rect(x, top, wd, h, col, 1, INK, 0.9)
            # label detail: a pale label band with a brand stripe and print lines, a cap or lid, a lit edge
            lab = r.choice(("#e8dcc0", "#d8c8a0", "#f0ece0", col))
            o += rect(x + 0.6, top + h * 0.35, wd - 1.2, h * 0.4, lab, 0.85)
            o += rect(x + 0.6, top + h * 0.35, wd - 1.2, 0.9, r.choice(cols), 0.9)
            o += line(f"M{x + 1.2:.1f},{top + h * 0.55:.1f} L{x + wd - 1.2:.1f},{top + h * 0.55:.1f}", 0.4, 0.6)
            if r.random() < 0.5:
                o += f'<circle cx="{x + wd / 2:.1f}" cy="{top + h * 0.62:.1f}" r="{min(wd, h) * 0.12:.2f}" fill="{r.choice(cols)}" opacity="0.9"/>'
            o += rect(x + 0.6, top - 0.8, wd - 1.2, 1.2, r.choice(("#c8c8c0", "#3a3a3a", col)), 1, INK, 0.4)
            o += rect(x + 0.5, top + 0.5, 0.8, h - 1, "#ffffff", 0.18)
            x += w + 0.6
        o += rect(0, y + 17, 64, 3, "#6a6458", 1, INK, 1)   # shelf lip
        for px in (6, 26, 46):                              # price tags on the lip
            o += rect(px + (row * 5) % 9, y + 17.6, 5, 1.8, "#e8e0b0", 1, INK, 0.3) + rect(px + (row * 5) % 9 + 0.6, y + 18.2, 2.4, 0.5, "#a02a1a")
    return o + hatch_rect(44, 0, 20, 64, 0.22) + border(2.2)


@tile("products_a")
def _():
    return products(49)


@tile("products_b")
def _():
    return products(50)


@tile("bottles")
def _():
    r = random.Random(51)
    o = bg("#1e1a16")
    for row in range(3):
        y = row * 21 + 2
        for i in range(9):
            x = 3 + i * 6.8
            col = r.choice(["#2a4a2a", "#5a1a1a", "#6a4a1a", "#c8b070", "#1a2a3a"])
            o += f'<rect x="{x}" y="{y + 6}" width="5" height="11" rx="1.5" fill="{col}" stroke="{INK}" stroke-width="0.9"/>'
            o += rect(x + 1.6, y + 1, 1.8, 5, col, 1, INK, 0.7) + rect(x + 0.8, y + 9, 3.4, 3.4, "#d8c8a0", 0.8)
            o += rect(x + 1.4, y + 0.4, 2.2, 1.4, r.choice(("#c8a040", "#8a1a14", "#d8d8d0")), 1, INK, 0.4)   # foil / cork
            o += rect(x + 1.1, y + 10.2, 2.8, 0.5, r.choice(("#8a1a14", "#1a2a4a", "#3a3a30")), 0.9)          # label print
            o += rect(x + 0.9, y + 6.8, 0.7, 8.5, "#ffffff", 0.3)                                           # glass glint
        o += rect(0, y + 17, 64, 3, "#4a3a28", 1, INK, 1) + grain(175 + row, y + 17.4, y + 19.6, 1, "#1a120a", 0.4, 0, 64, 0)
    return o + border(2.2)


@tile("sign_red")
def _():
    return (bg("#6a1410") + rect(0, 0, 64, 12, "#8a2018", 0.6) + rect(4, 20, 56, 24, "#d8c090", 0.25) + line("M10,32 L54,32", 4, 0.6, "#e8d0a0")
            + chips(176, 7, "#3a0c08", 0.8, 0, 0, 64, 64, 1) + scuffs(177, 6, "#e8a080", 0.25, w=0.4) + rust(178, 56, 56, 2.4, 2)
            + rivet(5, 5, 1.1) + rivet(59, 5, 1.1) + rivet(5, 59, 1.1) + rivet(59, 59, 1.1)
            + hatch_rect(44, 0, 20, 64, 0.25) + border(2.6))


@tile("lamp")
def _():
    return (bg("#e8c878") + f'<circle cx="32" cy="32" r="22" fill="#fff4c8" opacity="0.8"/>' + f'<circle cx="32" cy="32" r="12" fill="#ffffff" opacity="0.8"/>'
            + "".join(line(f"M{x},6 L{x},58", 0.5, 0.15, "#a08040") for x in range(8, 60, 6))                   # prismatic diffuser ribs
            + f'<circle cx="32" cy="32" r="28" fill="none" stroke="#a08040" stroke-width="0.6" opacity="0.4"/>'
            + speckle(179, "#6a5020", 12, 0.5, 0.8) + border(2.2, 0.8))                                           # dead bugs


@tile("pallet_wood")
def _():
    o = bg("#3a2a18")
    for i in range(4):
        y = i * 16 + 2
        o += rect(0, y, 64, 11, "#7a5a36", 1, INK, 1.2) + grain(180 + i, y + 1, y + 10, 3, "#3a2410", 0.45, knots=i % 2)
        o += rect(0, y, 64, 1, "#9a7a52", 0.5)
        o += "".join(f'<circle cx="{x}" cy="{y + c}" r="0.7" fill="{INK}"/>' for x in (4, 30, 60) for c in (3, 8))   # nails
    o += chips(184, 4, "#3a2a18", 0.9, 0, 0, 64, 64, 1.4) + stain(185, 40, 40, 6, "#000", 0.25)
    return o + grime(52, 0.2)


@tile("cardboard")
def _():
    return (bg("#8a6a3e") + "".join(line(f"M{x},0 L{x},64", 0.4, 0.12, "#3a2a14") for x in range(2, 64, 3))   # corrugation showing through
            + rect(0, 28, 64, 8, "#b8a070", 0.9) + rect(0, 28, 64, 0.6, "#e0c890", 0.6) + line("M32,0 L32,28", 1.2, 0.6) + speckle(53, "#5a4426", 40, 0.5, 0.9)
            + scuffs(186, 6, "#4a3418", 0.4) + stain(187, 46, 50, 5, "#4a3418", 0.25)
            + hatch_rect(44, 0, 20, 64, 0.22) + border(2.2))


# ------------------------------------------------------------------ row 5
@tile("crosswalk")
def _():
    return (asphalt_base() + "".join(rect(4 + i * 16, -PAD, 8, T + 2 * PAD, "#c8c0a0", 0.85) for i in range(4))
            + chips(188, 14, ASPHALT, 0.85, 0, 0, 64, 64, 1.1) + speckle(189, ASPHALT, 40, 0.5, 0.9))


@tile("driveway")
def _():
    return (bg("#6a665e") + speckle(54, "#4a4640", 90, 0.5, 0.9) + speckle(55, "#8a857a", 60, 0.5, 0.8) + stones(190, 8, ("#8a857a", "#5a564e"), 0.9)
            + grime(56, 0.2) + stain(191, 30, 36, 9, "#000", 0.25, "#6a5a8a") + crack(192, 2, 50, -0.2, 30, 0.8, 0.6)
            + line("M2,30 L62,30", 1, 0.5) + line("M0,1 L64,1", 1.4, 0.4))                                      # control joint (A8b: was 2 / 0.8)


@tile("hedge")
def _():
    o = bg("#1e2a18")
    r = random.Random(57)
    for _ in range(60):
        x, y = r.uniform(-4, 68), r.uniform(-4, 68)
        rad = r.uniform(2.4, 5)
        o += f'<circle cx="{x:.1f}" cy="{y:.1f}" r="{rad:.1f}" fill="{r.choice(["#2e3e22", "#3a4a2a", "#263420"])}" stroke="{INK}" stroke-width="0.8"/>'
        o += f'<circle cx="{x - rad * 0.3:.1f}" cy="{y - rad * 0.3:.1f}" r="{rad * 0.35:.1f}" fill="#4e6236" opacity="0.6"/>'
    for _ in range(4):
        x, y = r.uniform(4, 60), r.uniform(4, 60)
        o += line(f"M{x:.1f},{y:.1f} l{r.uniform(-3, 3):.1f},{r.uniform(2, 4):.1f}", 0.8, 0.8, "#1a120a")             # twigs
    return o + hatch_rect(0, 0, 64, 64, 0.2)


@tile("leaves")
def _():
    o = bg("#202c1a")
    r = random.Random(58)
    for _ in range(64):
        x, y = r.uniform(-4, 68), r.uniform(-4, 68)
        o += f'<polygon points="{x:.1f},{y - 4:.1f} {x + 4:.1f},{y:.1f} {x:.1f},{y + 4:.1f} {x - 4:.1f},{y:.1f}" fill="{r.choice(["#34462a", "#2a3a22", "#4a5a30"])}" stroke="{INK}" stroke-width="0.7"/>'
        o += line(f"M{x:.1f},{y - 3:.1f} L{x:.1f},{y + 3:.1f}", 0.35, 0.5, "#1a2414")                                 # leaf vein
    for _ in range(5):
        x, y = r.uniform(0, 64), r.uniform(0, 64)
        o += f'<polygon points="{x:.1f},{y - 3:.1f} {x + 3:.1f},{y:.1f} {x:.1f},{y + 3:.1f} {x - 3:.1f},{y:.1f}" fill="#7a6a2a" stroke="{INK}" stroke-width="0.6"/>'   # turning leaves
    return o + hatch_rect(0, 0, 64, 64, 0.2)


@tile("bark")
def _():
    r = random.Random(193)
    o = bg("#2e2218")
    for i in range(0, 64, 7):
        o += line(f"M{i},0 Q{i + 3},32 {i - 1},64", 1.4, 0.8)
        o += line(f"M{i + 2.5},0 Q{i + 5.5},32 {i + 1.5},64", 0.5, 0.35, "#5a4632")                                   # lit ridge
    for _ in range(10):       # cross fissures
        x, y = r.uniform(0, 60), r.uniform(0, 64)
        o += line(f"M{x:.1f},{y:.1f} l{r.uniform(3, 6):.1f},{r.uniform(-1, 1):.1f}", 0.8, 0.7)
    o += stain(194, 18, 20, 5, "#3a4a2a", 0.35)                                                                         # lichen
    return o + speckle(59, "#4a3a28", 60, 0.5, 0.9)


@tile("bedding")
def _():
    return (bg("#5a4a6a") + rect(0, 0, 64, 18, "#c8bca4", 1, INK, 1.2) + line("M4,9 Q32,6 60,9", 0.6, 0.4) + rect(0, 17, 64, 1.4, "#e8dcc4", 0.6)
            + "".join(line(f"M0,{y} L64,{y}", 0.4, 0.2, "#3a2e4a") for y in range(22, 64, 4))                        # quilting
            + line("M0,30 Q32,26 64,32 M0,46 Q32,42 64,48", 1.2, 0.6) + line("M10,38 Q22,34 30,40 M40,54 Q50,50 60,56", 0.6, 0.4)
            + hatch_rect(44, 0, 20, 64, 0.25) + border(2.2))


@tile("freezer_glass")
def _():
    return (bg("#2a3e4a") + products(60).replace(bg("#2a2620"), "") + rect(0, 0, 64, 64, "#9ac8e0", 0.25) + f'<polygon points="8,64 26,0 34,0 16,64" fill="#e0f0f8" opacity="0.25"/>'
            + speckle(195, "#e8f4fa", 80, 0.45, 0.8) + rect(0, 0, 64, 6, "#e0f0f8", 0.25) + rect(0, 58, 64, 6, "#e0f0f8", 0.2)   # condensation fog at the edges
            + rect(56, 20, 3, 24, "#9aa0a8", 1, INK, 0.8) + border(3.2))                                                     # door handle


@tile("elevator")
def _():
    o = bg("#6a6e74")
    for i in range(0, 64, 3):
        o += line(f"M{i},0 L{i},64", 0.5, 0.25, "#9aa0a8")
    o += scuffs(196, 8, "#d8dce2", 0.3, w=0.4) + "".join(f'<ellipse cx="{x}" cy="{y}" rx="1.6" ry="2.2" fill="#3a3e44" opacity="0.25"/>' for x, y in ((26, 30), (38, 32), (24, 36)))   # fingerprints
    return o + rect(31, 0, 2, 64, INK) + rect(0, 0, 64, 2, "#2a2c30") + hatch_rect(44, 0, 20, 64, 0.25) + border(2.8)


# ------------------------------------------------------------------ rows 6-7: cars, boxes, carts (Style Guide item o)
# Car side tiles are drawn as one picture: VoxelPalette.SideTileMetres stretches them over a span of the car's side
# (bottom of the picture = bottom of the panel), so the lower ~30 % stays plain where wheels cut the panel.
# Juice2 A10: the darkest car paint (the black SUV and vans) is a warm near-black, not #121014, so dark cars keep three
# brightness steps (roof, flank, rocker shadow) under the night grade. Roof tiles are the flank base x 1.15.
# Juice2 round 2 (R3, D6): at night the van and SUV in #4a3f38 still crushed to one slab under the near-black ambient
# (10b, 06, 07); the paint is lifted again to #5c4f45 with a #806e60 shoulder and a #6a5b4f roof, so the night grade
# still leaves roof / shoulder / flank / rocker steps.
DARK_PAINT = "#5c4f45"
DARK_SHOULDER = "#806e60"


def paint_panel(base, light, dark, seed, seams=True):
    """A painted body panel: shoulder highlight, character crease, door seam and handle, darker rocker, hatched slab."""
    o = bg(base) + rect(-PAD, -PAD, T + 2 * PAD, 18, light, 0.55) + rect(-PAD, 8, T + 2 * PAD, 3, "#ffffff", 0.25)
    o += line("M-4,24 L68,24", 0.9, 0.7) + line("M-4,22.8 L68,22.8", 0.6, 0.5, "#ffffff")
    o += rect(-PAD, 44, T + 2 * PAD, 24, dark, 0.55) + fine_hatch(-PAD, 50, T + 2 * PAD, 18, 0.5)
    if seams:
        o += line("M31,2 L31,60", 0.9, 0.85) + line("M63,2 L63,60", 0.9, 0.85)
        o += rect(22, 27, 6, 1.6, INK, 0.9) + rect(22, 27, 6, 0.5, "#ffffff", 0.4) + rect(54, 27, 6, 1.6, INK, 0.9)
    return o + scuffs(seed, 5, "#000", 0.25, 0, 30, 64, 60, 0.4) + speckle(seed + 1, "#000", 30, 0.25, 0.6)


@tile("car_body")
def _():
    # neutral light paint, made to be tinted by the map's CarPaint colours
    return paint_panel("#c8c4bc", "#e4e0d8", "#8a867e", 197) + chips(199, 3, "#6a665e", 0.7, 0, 30, 64, 60, 0.8)


def flame(x, y, length, height, fill, edge):
    """One swept flame lick pointing +x (towards the back of the car), pinstriped."""
    p = [(x, y), (x + length * 0.3, y - height * 0.5), (x + length * 0.55, y - height * 0.35), (x + length * 0.75, y - height * 0.6),
         (x + length, y - height * 0.15), (x + length * 0.7, y + height * 0.05), (x + length * 0.85, y + height * 0.4),
         (x + length * 0.45, y + height * 0.3), (x + length * 0.25, y + height * 0.5)]
    return poly(p, fill, 0.95, edge, 0.6)


@tile("van_flames")
def _():
    # 70s custom van: warm near-black (DARK_PAINT, Juice2 A10), stripe band under the roof, pinstriped orange / red /
    # brown flames, ghost flames low
    o = bg(DARK_PAINT) + rect(-PAD, -PAD, T + 2 * PAD, 10, DARK_SHOULDER, 0.8)
    for y, c in ((8, "#d0742a"), (10.5, "#a0281a"), (13, "#5a2e1a")):
        o += rect(-PAD, y, T + 2 * PAD, 2.5, c)
    o += line("M-4,7.8 L68,7.8 M-4,15.7 L68,15.7", 0.4, 0.9, "#f0c070")
    for i, (x, y) in enumerate(((-6, 28), (10, 32), (26, 27), (40, 33), (54, 29))):
        o += flame(x, y, 22, 9, ("#d0742a", "#a0281a", "#c85a22")[i % 3], "#f0c070")
        o += flame(x + 4, y, 12, 4, "#e8a050", "#f0c070")
    for x in (-2, 20, 42):
        o += flame(x, 47, 24, 6, "#3a1e12", "#6a3a1e")
    o += fine_hatch(-PAD, 57, T + 2 * PAD, 11, 0.6)          # plain low panel: the picture restarts above side windows
    o += f'<polygon points="0,64 14,0 20,0 6,64" fill="#ffffff" opacity="0.07"/>'
    return o + scuffs(200, 4, "#4a4448", 0.4, 0, 36, 64, 60, 0.4)


@tile("van_stripes")
def _():
    # the same van in stripe bands: wide orange / red / brown bands with gold pinstripes that kick up at the back
    o = bg(DARK_PAINT) + rect(-PAD, -PAD, T + 2 * PAD, 10, DARK_SHOULDER, 0.8)
    for y, c in ((18, "#d0742a"), (23, "#a0281a"), (28, "#5a2e1a")):
        o += poly([(-PAD, y), (40, y), (48, y - 12), (68, y - 12), (68, y - 7), (50, y - 7), (42, y + 5), (-PAD, y + 5)], c)
    o += line("M-4,17.4 L39.6,17.4 L47.6,5.4 L68,5.4 M-4,33.6 L42.4,33.6 L50.4,21.6 L68,21.6", 0.5, 0.9, "#f0c070")
    o += rect(-PAD, 42, T + 2 * PAD, 2.5, "#d0742a") + line("M-4,41.6 L68,41.6 M-4,44.9 L68,44.9", 0.4, 0.9, "#f0c070")
    o += fine_hatch(-PAD, 57, T + 2 * PAD, 11, 0.6)          # plain low panel: the picture restarts above side windows
    o += f'<polygon points="0,64 14,0 20,0 6,64" fill="#ffffff" opacity="0.07"/>'
    return o + scuffs(201, 4, "#4a4448", 0.4, 0, 36, 64, 60, 0.4)


@tile("sedan_red")
def _():
    # modern red sedan with a sunset streak across its flank
    o = paint_panel("#8a1a12", "#b8301c", "#4e0c08", 202)
    o += poly([(-PAD, 30), (68, 25), (68, 33), (-PAD, 40)], "#e8902a", 0.55) + poly([(-PAD, 33), (68, 28), (68, 30), (-PAD, 35.5)], "#f8c870", 0.5)
    return o + line("M-4,46 L68,42", 0.6, 0.5, "#000")


@tile("suv_stripe")
def _():
    # 70s two-door SUV: warm near-black with a tan / brown pinstripe band low on the flank. Juice2 A10: the paint is
    # lifted from #16141a to DARK_PAINT and the shoulder is a clear step lighter, so it no longer crushes to a black slab.
    o = bg(DARK_PAINT) + rect(-PAD, -PAD, T + 2 * PAD, 14, DARK_SHOULDER, 0.8) + rect(-PAD, 8, T + 2 * PAD, 2, "#ffffff", 0.18)
    o += rect(-PAD, 34, T + 2 * PAD, 4, "#b08a5a") + rect(-PAD, 38, T + 2 * PAD, 3, "#6a4026") + rect(-PAD, 41, T + 2 * PAD, 1.6, "#c87a3a")
    o += line("M-4,33.4 L68,33.4 M-4,38 L68,38 M-4,43.2 L68,43.2", 0.4, 0.9, "#e8c890")
    o += line("M31,2 L31,58", 0.8, 0.9, "#000") + rect(22, 22, 6, 1.6, "#9a9ca0", 1, INK, 0.4)
    o += fine_hatch(-PAD, 50, T + 2 * PAD, 18, 0.6) + f'<polygon points="4,64 20,0 25,0 9,64" fill="#ffffff" opacity="0.06"/>'
    return o + scuffs(203, 4, "#4a4650", 0.4, 0, 44, 64, 62, 0.4)


@tile("chrome")
def _():
    # horizontal bands only, so it stays seamless along a bumper; sky above, dark horizon, warm ground glow below
    return (bg("#8a8c90") + rect(-PAD, 4, T + 2 * PAD, 14, "#e8eaec", 0.9) + rect(-PAD, 9, T + 2 * PAD, 2, "#ffffff")
            + rect(-PAD, 30, T + 2 * PAD, 8, "#2e3034") + rect(-PAD, 38, T + 2 * PAD, 4, "#c89a6a", 0.7) + rect(-PAD, 50, T + 2 * PAD, 18, "#4a4c50")
            + speckle(204, "#3a3c40", 30, 0.4, 0.5) + scuffs(205, 4, "#ffffff", 0.3, w=0.3))


@tile("tire")
def _():
    # one whole wheel, stretched over the wheel's 0.7 m side: tread blocks, raised white letters, chrome rim, lug nuts
    o = bg("#121012") + f'<circle cx="32" cy="32" r="31" fill="#201e20" stroke="{INK}" stroke-width="1.4"/>'
    for i in range(36):
        a = i * math.pi / 18
        o += line(f"M{32 + math.cos(a) * 29:.1f},{32 + math.sin(a) * 29:.1f} L{32 + math.cos(a) * 31:.1f},{32 + math.sin(a) * 31:.1f}", 1.2, 0.9)
    for i in range(10):    # white letters along the upper sidewall
        a = math.pi * (1.15 + i * 0.07)
        o += rect(32 + math.cos(a) * 24 - 0.6, 32 + math.sin(a) * 24 - 1, 1.2, 2, "#d8d4c8", 0.75)
    o += f'<circle cx="32" cy="32" r="19" fill="#a8aaae" stroke="{INK}" stroke-width="1.2"/><circle cx="32" cy="32" r="16" fill="#d8dade"/>'
    for i in range(5):     # slotted mag spokes
        a = i * 2 * math.pi / 5 - math.pi / 2
        o += poly([(32 + math.cos(a - 0.22) * 7, 32 + math.sin(a - 0.22) * 7), (32 + math.cos(a - 0.3) * 14, 32 + math.sin(a - 0.3) * 14),
                   (32 + math.cos(a + 0.3) * 14, 32 + math.sin(a + 0.3) * 14), (32 + math.cos(a + 0.22) * 7, 32 + math.sin(a + 0.22) * 7)], "#2a2a2e", 1, INK, 0.5)
    o += f'<circle cx="32" cy="32" r="5" fill="#c8cace" stroke="{INK}" stroke-width="0.8"/>'
    o += "".join(f'<circle cx="{32 + math.cos(a) * 3:.1f}" cy="{32 + math.sin(a) * 3:.1f}" r="0.7" fill="{INK}"/>' for a in (i * 2 * math.pi / 5 for i in range(5)))
    o += line("M20,22 Q26,16 34,15", 1, 0.7, "#ffffff")
    return o + f'<path d="M58,22 A27,27 0 0 1 22,58 L40,40 Z" fill="#000" opacity="0.25"/>' + f'<path d="M58,22 A27,27 0 0 1 22,58 L40,40 Z" fill="url(#hatch)"/>'


@tile("headlight")
def _():
    # a lamp cell with reflector rings; repeats per 10 cm voxel into a lamp cluster
    return (bg("#9a9ca0") + rect(5, 5, 54, 54, "#f0e8c8", 1, INK, 1.6) + f'<circle cx="32" cy="32" r="20" fill="#fff8e0" stroke="#c8b888" stroke-width="1"/>'
            + f'<circle cx="32" cy="32" r="12" fill="none" stroke="#c8b888" stroke-width="0.8"/><circle cx="32" cy="32" r="5" fill="#ffffff"/>'
            + poly([(10, 14), (24, 9), (14, 26)], "#ffffff", 0.7) + rect(5, 50, 54, 9, "#000", 0.12))


@tile("taillight")
def _():
    o = bg("#9a9ca0") + rect(5, 5, 54, 54, "#a01810", 1, INK, 1.6)
    o += "".join(rect(6, y, 52, 2, "#600c08", 0.8) for y in range(10, 58, 6))                                         # ribbed lens
    return o + rect(10, 9, 30, 6, "#e85a3a", 0.6) + poly([(10, 14), (22, 9), (14, 24)], "#ffd0b8", 0.5) + rect(5, 48, 54, 11, "#000", 0.2)


@tile("grille")
def _():
    # honeycomb mesh, seamless (pattern period divides the tile) so it can repeat across a grille opening
    return bg("#0e0e10") + rect(-PAD, -PAD, T + 2 * PAD, T + 2 * PAD, "url(#honey)") + rect(-PAD, -PAD, T + 2 * PAD, 10, "#9a9ca0", 0.12)


@tile("car_window")
def _():
    # tinted glass stretched over 1.2 m x 0.6 m: sky band, slanted reflections, headrests, a dark pillar at the left
    # (R3, D6: the glass base #18202c -> #222c3a, so the glasshouse stays a step above the night black)
    return (bg("#222c3a") + rect(-PAD, -PAD, T + 2 * PAD, 22, "#3e5266", 0.8) + rect(-PAD, 18, T + 2 * PAD, 4, "#e8a050", 0.25)
            + f'<path d="M18,64 L18,46 Q18,38 26,38 L32,38 Q38,38 38,46 L38,64 Z" fill="#0a0c10" opacity="0.8"/>'
            + poly([(10, 64), (26, -PAD), (36, -PAD), (20, 64)], "#a8c0d4", 0.25) + poly([(40, 64), (50, -PAD), (53, -PAD), (43, 64)], "#c8dce8", 0.2)
            + rect(-PAD, -PAD, 6, T + 2 * PAD, "#08080a") + rect(-PAD, 60, T + 2 * PAD, 8, "#9a9ca0", 0.9) + line("M-4,60 L68,60", 0.8, 0.9)
            + fine_hatch(-PAD, 40, T + 2 * PAD, 20, 0.35))


@tile("cardboard_tape")
def _():
    # box top: two flaps meeting under a strip of packing tape
    o = bg("#9a7644") + "".join(line(f"M{x},0 L{x},64", 0.4, 0.12, "#3a2a14") for x in range(2, 64, 3))
    o += line("M32,0 L32,64", 1.4, 0.8) + rect(24, -PAD, 16, T + 2 * PAD, "#d8c08a", 0.75)
    o += line("M24,-4 L24,68 M40,-4 L40,68", 0.6, 0.7, "#6a5230") + rect(25, -PAD, 3, T + 2 * PAD, "#ffffff", 0.2)
    o += line("M26,12 L31,16 L28,22 M34,40 L38,46", 0.5, 0.5, "#8a7040")                                              # tape wrinkles
    o += line("M8,44 L16,52 M16,44 L8,52", 1.2, 0.8, "#2a1e14") + speckle(206, "#5a4426", 40, 0.5, 0.9)              # marker cross
    return o + stain(207, 50, 14, 6, "#4a3418", 0.25) + scuffs(208, 5, "#4a3418", 0.4) + hatch_rect(44, 0, 20, 64, 0.18) + border(2.2)


def up_arrow(x, y, s=1.0):
    return poly([(x, y), (x + 4 * s, y + 5 * s), (x + 1.6 * s, y + 5 * s), (x + 1.6 * s, y + 11 * s), (x - 1.6 * s, y + 11 * s), (x - 1.6 * s, y + 5 * s), (x - 4 * s, y + 5 * s)], "#2a1e14", 0.85)


@tile("cardboard_print")
def _():
    # box side: THIS SIDE UP arrows, a Shop N Drop logo, a hand hole and a barcode label
    o = bg("#8a6a3e") + "".join(line(f"M{x},0 L{x},64", 0.4, 0.12, "#3a2a14") for x in range(2, 64, 3))
    o += up_arrow(8, 6) + up_arrow(18, 6) + text(32, 26, "THIS SIDE UP", 5.4, "#2a1e14", 0.85)
    o += f'<rect x="38" y="6" width="18" height="6" rx="3" fill="#2a1e14" opacity="0.9"/>'                             # hand hole
    o += f'<circle cx="16" cy="44" r="9" fill="none" stroke="#2a1e14" stroke-width="1.4" opacity="0.85"/>' + text(16, 46.5, "SND", 6.4, "#2a1e14", 0.85, spacing=0)
    o += rect(34, 38, 22, 16, "#e8e0cc", 1, INK, 0.6) + "".join(rect(36 + i * 1.3, 41, 0.6 if i % 3 else 1, 8, INK) for i in range(14))
    o += text(45, 52.5, "0 48213 7", 2.4, INK, 0.9, spacing=0.1, weight="normal")
    return o + scuffs(209, 6, "#4a3418", 0.4) + stain(210, 50, 60, 6, "#4a3418", 0.25) + hatch_rect(44, 0, 20, 64, 0.22) + border(2.2)


@tile("cart_wire")
def _():
    # shopping-cart wire grid over a near-black backing (reads as see-through at gameplay zoom)
    return (bg("#0e1012") + rect(-PAD, -PAD, T + 2 * PAD, T + 2 * PAD, "url(#wire)") + rust(211, 44, 20, 1.2, 1)
            + rect(-PAD, -PAD, T + 2 * PAD, 12, "#ffffff", 0.06))


@tile("cart_plastic")
def _():
    # red moulded handle / bumper plastic
    return (bg("#a82018") + rect(-PAD, -PAD, T + 2 * PAD, 18, "#d8402a", 0.6) + rect(-PAD, 8, T + 2 * PAD, 2.4, "#f8a080", 0.5)
            + speckle(212, "#701008", 80, 0.4, 0.6) + f'<ellipse cx="32" cy="36" rx="14" ry="6" fill="#701008" opacity="0.5" stroke="{INK}" stroke-width="0.5"/>'
            + scuffs(213, 10, "#f0d0c0", 0.35, w=0.4) + rect(-PAD, 48, T + 2 * PAD, 20, "#000", 0.25) + fine_hatch(-PAD, 50, T + 2 * PAD, 18, 0.5)
            + border(1.8, 0.8))


@tile("tread_plate")
def _():
    # diamond tread plate (truck steps, loading ramps): raised lozenges, grime in the recesses, worn shiny path
    return (bg("#6e7278") + rect(-PAD, -PAD, T + 2 * PAD, T + 2 * PAD, "url(#tread)") + grime(214, 0.25, 6)
            + f'<ellipse cx="32" cy="34" rx="14" ry="22" fill="#c8ccd2" opacity="0.12"/>' + scuffs(215, 8, "#e0e4e8", 0.3, w=0.4)
            + rust(216, 8, 54, 2.4, 1) + border(2.2))


# ------------------------------------------------------------------ row 8 (Juice2 T2): floor variety, car roofs, truck box
@tile("asphalt_clean")
def _():
    # A8: bare lot asphalt with only hairline cracks; MapGenerator paints it on 5 lot cells in 8
    return (asphalt_base(242, 0.16) + crack(217, 50, 20, 2.2, 14, 0.6, 0.55) + crack(218, 10, 52, -0.5, 10, 0.5, 0.45)
            + speckle(219, "#2a2724", 18, 0.6, 1.4))                                                              # tar spots


@tile("asphalt_patch")
def _():
    # A8: an older patch (1 cell in 8) - a faintly darker rectangle of newer asphalt with a sealed seam, and a different crack
    r = random.Random(220)
    o = asphalt_base(243, 0.18) + poly([(8, 14), (40, 12), (42, 40), (10, 42)], "#4e4a46", 0.35)
    o += line("M8,14 L40,12 L42,40 L10,42 Z", 1.2, 0.35, "#1a1816") + line("M8,14 L40,12 L42,40 L10,42 Z", 0.4, 0.2, "#8e8a82")
    o += speckle(221, "#34312d", 30, 0.5, 0.9) + stones(222, 4, ("#6e6a64", "#4c4844"), 0.9)
    return o + crack(223, 46, 50, -2.6, 18, 0.8, 0.7) + crack(224, 58, 6, 2.0, 9, 0.6, 0.55) + scuffs(225, 3, "#2a2724", 0.3)


@tile("checker_worn")
def _():
    # A8 (checker floor, 04b): the same 2 x 2 checks as "checker" so the floor still tiles, with different scuffs, a
    # worn traffic sheen and no chipped centre; MapGenerator mixes it into the sales floor by a hash of the cell
    o = bg("#9c9178") + rect(0, 0, 32, 32, "#827766") + rect(32, 32, 32, 32, "#827766")
    o += speckle(226, "#ada288", 40, 0.35, 0.6) + speckle(227, "#706656", 40, 0.3, 0.6)
    o += rect(1, 1, 30, 1, "#928876", 0.4) + rect(33, 33, 30, 1, "#928876", 0.4)
    o += line("M0,32 L64,32 M32,0 L32,64", 1.0, 0.4) + line("M0,32.8 L64,32.8 M32.8,0 L32.8,64", 0.5, 0.25, "#b8ae94")
    o += f'<ellipse cx="22" cy="40" rx="20" ry="11" fill="#c8bea4" opacity="0.12"/>'                               # buffed path
    o += scuffs(228, 8, "#2a261c", 0.3, w=0.7) + scuffs(229, 3, "#2a261c", 0.4, 40, 4, 60, 24, 1.0)
    o += chips(129, 2, "#4a4436", 0.6, 30, 46, 36, 52, 1.2)                                                     # chipped grout (R3: off the centre)
    return o + inner_grime(230, 0.1, 6, "#3a2a14") + speckle(231, "#000", 30, 0.2, 0.8)


def roof(base, seed):
    """A10: the top of a painted body - one flat colour 15 % lighter than the flank, a faint speck, no ink border (the
    tile repeats on every 10 cm voxel top, so any detail would read as a grid)."""
    return bg(base) + speckle(seed, "#ffffff", 14, 0.12, 0.8) + speckle(seed + 1, "#000", 10, 0.1, 0.8)


@tile("car_roof")
def _():
    # tinted with the car's paint like car_body: #c8c4bc x 1.15
    return roof("#e6e1d8", 232)


@tile("car_roof_red")
def _():
    # sedan_red's #8a1a12 x 1.15
    return roof("#9f1e15", 234)


@tile("car_roof_dark")
def _():
    # DARK_PAINT #5c4f45 x 1.15: the black SUV and van tops (they were plastic_black; R3 lifted them from #554840)
    return roof("#6a5b4f", 236)


@tile("truck_box")
def _():
    # A21: the freight truck's cargo box side, one picture stretched over the whole 6.4 m x 2.7 m side
    # (VoxelPalette.SideTileMetres): warm white panels with ink ribs, rails top and bottom, a crew-red band with a gold
    # pinstripe and the Shop N Drop name, rust weeping from the rivets, a hatched shadow slab low. The picture is
    # squashed 2.4 : 1 across, so vertical ink is drawn thinner than horizontal ink to land at the same width in the world.
    o = bg("#d8d2c4") + rect(-PAD, -PAD, T + 2 * PAD, 10, "#ece6d8", 0.6)
    for x in range(8, 64, 8):                                                                                    # panel ribs
        o += line(f"M{x},4 L{x},58", 0.5, 0.75) + line(f"M{x + 0.5},4 L{x + 0.5},58", 0.3, 0.5, "#ffffff")
    o += rect(-PAD, 0, T + 2 * PAD, 4, "#8a8c90") + line("M-4,4 L68,4", 1.2, 0.9)                              # top rail
    o += rect(-PAD, 58, T + 2 * PAD, 6, "#5a5e64") + line("M-4,58 L68,58", 1.2, 0.9)                            # bottom rail
    o += rect(-PAD, 38, T + 2 * PAD, 8, "#8a1a14") + rect(-PAD, 38, T + 2 * PAD, 1.4, "#c8402a", 0.7)          # crew-red band
    o += line("M-4,37.2 L68,37.2 M-4,46.6 L68,46.6", 0.5, 0.9, "#f2cc7a")                                       # gold pinstripe
    o += (f'<g transform="translate(32,30) scale(0.42,1)">'
          + text(0, 0, "SHOP N DROP", 14, "#8a1a14", 0.95, spacing=1.2, extra=f'stroke="{INK}" stroke-width="0.9" paint-order="stroke"')
          + "</g>")
    o += f'<g transform="translate(32,35.2) scale(0.42,1)">' + text(0, 0, "GROCERY · DELIVERY", 3.6, "#3a2a1a", 0.85, spacing=1.0) + "</g>"
    r = random.Random(238)
    for x in range(8, 64, 8):                                                                                    # rust weeps
        if r.random() < 0.5:
            o += line(f"M{x + 0.6},4 L{x + 0.6 + r.uniform(-0.3, 0.3):.1f},{4 + r.uniform(4, 12):.1f}", 0.5, 0.45, "#6a3a1e")
    o += scuffs(239, 6, "#5a5244", 0.35, 0, 10, 64, 36) + grime(240, 0.12, 6, "#4a4030") + stain(241, 52, 52, 5, "#6a5a3a", 0.18)
    o += rect(-PAD, 48, T + 2 * PAD, 10, "#000", 0.14) + fine_hatch(-PAD, 48, T + 2 * PAD, 10, 0.45)          # shadow slab
    return (o + line("M-4,1 L68,1 M-4,63 L68,63", 2.4, 1.0) + line("M0.5,0 L0.5,64 M63.5,0 L63.5,64", 1.0, 1.0))  # ink frame


# ------------------------------------------------------------------ row 8, last cell (Juice2 round 2, R3)
@tile("concrete_worn")
def _():
    # A8: the back room's second concrete voxel (MapGenerator mixes it in on 1 voxel in 3 by a hash): a pale trowel
    # patch, a pallet-jack tyre track and an oil spot, all at different places from "concrete"'s marks. It fills the
    # one free cell of the 8 x 9 atlas, so the atlas keeps its size and every other tile keeps its UVs.
    o = concrete_base(244, 0.16) + poly([(30, 6), (58, 8), (56, 30), (32, 28)], "#8a857a", 0.25)
    o += line("M30,6 L58,8 L56,30 L32,28 Z", 0.6, 0.25, "#4a463e")
    o += line("M6,44 Q30,40 58,46", 2.2, 0.12, "#1a1610") + line("M6,50 Q30,46 58,52", 2.2, 0.12, "#1a1610")    # tyre track
    return o + stain(245, 14, 18, 4, "#14100c", 0.14, "#6a5a8a") + crack(246, 50, 58, -2.8, 12, 0.6, 0.45) + scuffs(247, 3, "#3a362e", 0.22)


# ------------------------------------------------------------------ render
def main():
    outdir = os.path.abspath(sys.argv[1])
    os.makedirs(outdir, exist_ok=True)
    cell = T + 2 * PAD
    rows = (len(TILES) + COLS - 1) // COLS
    W, H = COLS * cell * SCALE, rows * cell * SCALE
    parts = []
    tiles = []
    for i, (name, body) in enumerate(TILES):
        cx, cy = (i % COLS) * cell, (i // COLS) * cell
        parts.append(f'<svg x="{cx}" y="{cy}" width="{cell}" height="{cell}" viewBox="{-PAD} {-PAD} {cell} {cell}">'
                     f'<g filter="url(#jag)">{body}</g></svg>')
        # Unity UV rect of the inner tile (origin bottom-left); resolution-independent, so SCALE does not change it
        u0 = (cx + PAD) / (COLS * cell)
        u1 = (cx + PAD + T) / (COLS * cell)
        v1 = 1 - (cy + PAD) / (rows * cell)
        v0 = 1 - (cy + PAD + T) / (rows * cell)
        tiles.append({"name": name, "index": i, "u0": round(u0, 6), "v0": round(v0, 6), "u1": round(u1, 6), "v1": round(v1, 6)})
    svg = (f'<svg xmlns="http://www.w3.org/2000/svg" width="{W}" height="{H}" viewBox="0 0 {COLS * cell} {rows * cell}">'
           f'{gp.DEFS}{EXTRA_DEFS}{"".join(parts)}</svg>')
    html = os.path.join(outdir, "_atlas.html")
    with open(html, "w", encoding="utf-8") as f:
        f.write('<!doctype html><html><head><meta charset="utf-8"><style>html,body{margin:0;background:#000;overflow:hidden}svg{display:block}</style></head><body>' + svg + "</body></html>")
    png = os.path.join(outdir, "voxel_atlas.png")
    json_only = "--json-only" in sys.argv
    if not json_only:
        started = time.time()
        try:
            subprocess.run([gp.EDGE, "--headless=new", "--disable-gpu", "--hide-scrollbars", f"--user-data-dir={os.path.join(outdir, '_edge_atlas')}",
                            f"--window-size={W},{H}", f"--screenshot={png}", "file:///" + html.replace("\\", "/")], capture_output=True, timeout=300)
        except subprocess.TimeoutExpired:
            # At 2304 px headless Edge sometimes lingers after writing the screenshot; a fresh PNG is a success.
            if not (os.path.exists(png) and os.path.getmtime(png) >= started - 1):
                raise
            print("Edge timed out after writing the atlas; continuing")
    os.remove(html)
    import shutil
    shutil.rmtree(os.path.join(outdir, "_edge_atlas"), ignore_errors=True)
    if not os.path.exists(png):
        raise RuntimeError("atlas render failed")
    with open(os.path.join(outdir, "atlas.json"), "w", encoding="utf-8") as f:
        json.dump({"columns": COLS, "rows": rows, "tilePx": T * SCALE, "cellPx": cell * SCALE, "padPx": PAD * SCALE, "tiles": tiles}, f, indent=1)
    print("atlas", W, "x", H, len(TILES), "tiles")


if __name__ == "__main__":
    main()
