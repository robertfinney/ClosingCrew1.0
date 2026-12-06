"""Closing Crew - Style Guide Generation Agent: VFX sprite-sheet generator (Style Guide batch 4, items p and q;
revision LEV-17: eval D10 scorch decal, I5 hatched contact shadow).

Draws the 2D effect flipbooks in the Closing Crew ink style shared with the characters, enemies and map atlas
(Darkest Dungeon direction: heavy jagged black ink, flat colour blocks, angular hatched shadow slabs). It reuses
the character generator's ink colour, SVG defs and #jag filter (Tools/CharacterArt/generate_parts.py) and
renders each sheet through headless Edge with a transparent background.

Sheets (frames run left to right, top to bottom; every frame is the same size and the art is centred in it):
  fire_flipbook.png    4 x 4 frames, 256 x 256 px  item q: one looping cycle of cartoon fire for the thrown, burning
                                                    Vodka. Pivot bottom-centre. Frame 15 flows back into frame 0.
  fire_embers.png      4 x 1 frames,  64 x  64 px  embers and sparks for the fire's particle system.
  electric_arcs.png    4 x 2 frames, 256 x 128 px  item p: green lightning crackling left to right for the Alien
                                                    Shock Rifle bolt. Both ends sit on the frame's mid-line so arcs
                                                    chain end to end.
  electric_orb.png     2 x 2 frames, 128 x 128 px  the bolt's head: a crackling green energy ball.
  electric_sparks.png  4 x 1 frames,  64 x  64 px  zap fragments shed off the bolt and burst on impact.
  scorch_decal.png     2 x 2 frames, 256 x 256 px  eval D10: the burning Vodka's floor decal seen from above - four
                                                    ink-edged scorch and spill stains with a glowing ember rim.
                                                    Pivot centre.
  shadow_hatch.png     1 x 1 frame,  256 x 128 px  eval I5: the contact shadow under every character - a soft oval
                                                    of angular ink hatching, densest at the centre and clear at the
                                                    edge. Black ink on transparent (the alpha carries the shape), so
                                                    alpha blending darkens the floor like a multiply. Pivot centre.
Juice pass 2 (LEV-85, audit A3 / A5 / A12 / A19), all alpha-blended so their ink survives bloom:
  muzzle_warm.png      2 x 2 frames, 128 x 128 px  A5: the muzzle flash of every gun but the shock rifle - an inked
                                                    4-point star, #FFF8E0 core, #FFA83A ring, heavy #15110C edge.
                                                    Also the 60 ms star flash of a landed hit (A12).
  hit_spark.png        4 x 1 frames,  64 x  64 px  A12: inked impact shards (#FFE27A core, ink edge), drawn pointing
                                                    right so a stretched billboard streaks them along their flight.
  shock_ring.png       2 x 1 frames, 128 x 128 px  A3: the dark-green (#0A3A1C) jagged edge ring drawn under the
                                                    additive shock orb and impact, so the shock effects keep an ink edge.
  ink_ring.png         2 x 1 frames, 128 x 128 px  A19: the 0.3 s ink shock-ring of an enemy death.
  ink_splat.png        2 x 2 frames, 256 x 256 px  A19: the splat left under a corpse, seen from above. Bone-white
                                                    fill (tinted at runtime: #3E0806, zombies #2A3A1C) under a heavy
                                                    ink edge that the tint keeps dark. Pivot centre.
vfx.json records columns, rows, frame size, frame count, the Unity pivot (0..1, origin bottom-left) and the
suggested blend: "alpha" for fire, the scorch decal and the shadow, "additive" for electric. The electric art keeps its dark-green ink thin and
only at the stroke edges, so it adds almost nothing under additive blending; the fire keeps the full heavy ink.

All animation is deterministic: random.Random(seed) only picks shapes and phases, and every looping motion is a
sine with a whole number of cycles per loop (or a life fraction taken mod 1), so the fire loops without a seam.

usage: python generate_vfx.py <output dir> [--svg-only]     (needs Microsoft Edge; --svg-only writes the sheet
                                                              SVGs instead of PNGs, for previews and checks)
"""
import json, math, os, random, shutil, struct, subprocess, sys, time

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "CharacterArt"))
import generate_parts as gp  # noqa: E402

INK = gp.INK
SCALE = 2           # px per art unit (as the characters): a 256 px fire frame is 128 art units
TAU = 2 * math.pi

# fire palette: deep red-orange outer flame, orange middle, yellow-white core
FIRE_OUT, FIRE_OUT_D, FIRE_MID, FIRE_MID_L, FIRE_CORE, FIRE_HOT = "#c8361a", "#5e1008", "#f07c1c", "#ffa83a", "#ffe27a", "#fff8e0"
# electric palette: mint-white core over saturated green glow, thin dark-green ink at the edges
ZAP_CORE, ZAP_HI, ZAP_LO, ZAP_INK = "#E8FFF0", "#3CFF7A", "#12B84A", "#0a3a1c"
# scorch palette: soot-black char, burnt brown edge, a translucent vodka spill (warm grey-amber wet stain), grey ash
CHAR, CHAR_D, BURNT, SPILL, ASH = "#2a1a10", "#120a06", "#4a2a16", "#3a2c1a", "#8a8072"
GOLD_RULE = "#8A6A3A"       # the aged-gold rule of the palette (death ring's inner line)

# Extra defs on top of gp.DEFS: a soft glow blur for the electric strokes and an alpha-falloff halo for the orb.
EXTRA_DEFS = f"""<defs>
<filter id="glow" filterUnits="userSpaceOnUse" x="-16" y="-16" width="160" height="160" color-interpolation-filters="sRGB">
  <feGaussianBlur stdDeviation="2.4"/></filter>
<filter id="glowsoft" x="-50%" y="-50%" width="200%" height="200%" color-interpolation-filters="sRGB">
  <feGaussianBlur stdDeviation="1.2"/></filter>
<radialGradient id="halo">
  <stop offset="0" stop-color="{ZAP_HI}" stop-opacity="0.75"/>
  <stop offset="0.35" stop-color="{ZAP_HI}" stop-opacity="0.38"/>
  <stop offset="0.7" stop-color="{ZAP_LO}" stop-opacity="0.12"/>
  <stop offset="1" stop-color="{ZAP_LO}" stop-opacity="0"/></radialGradient>
<radialGradient id="emberglow">
  <stop offset="0" stop-color="{FIRE_CORE}" stop-opacity="0.55"/>
  <stop offset="1" stop-color="{FIRE_MID}" stop-opacity="0"/></radialGradient>
</defs>"""


# ------------------------------------------------------------------ drawing helpers
def poly(p, fill, op=1.0, stroke=None, sw=0, extra=""):
    s = f' stroke="{stroke}" stroke-width="{sw}" stroke-linejoin="miter" stroke-miterlimit="3"' if stroke else ""
    return f'<polygon points="{gp.pts(p)}" fill="{fill}" opacity="{op:.2f}"{s} {extra}/>'


def path(p, col, w, op=1.0, extra=""):
    """An open polyline (a lightning stroke)."""
    d = "M" + " L".join(f"{x:.1f},{y:.1f}" for x, y in p)
    return (f'<path d="{d}" fill="none" stroke="{col}" stroke-width="{w:.2f}" opacity="{op:.2f}" '
            f'stroke-linejoin="miter" stroke-miterlimit="4" stroke-linecap="round" {extra}/>')


def wave(t, amp, cyc, ph):
    """A looping wobble: a whole number of cycles per loop, so t = 0 and t = 1 match."""
    return amp * math.sin(TAU * cyc * t + ph)


def diamond(cx, cy, rx, ry, rot=0.0):
    c, s = math.cos(rot), math.sin(rot)
    return [(cx + x * c - y * s, cy + x * s + y * c) for x, y in ((0, -ry), (rx, 0), (0, ry), (-rx, 0))]


def teardrop(cx, cy, r, h, lean=0.0):
    """A small flame lick: round bottom, pointed top leaning sideways, drawn as an angular polygon."""
    p = [(cx + math.cos(a) * r, cy + math.sin(a) * r * 0.85) for a in (math.radians(d) for d in (-10, 30, 70, 110, 150, 190))]
    p.append((cx - r * 0.55 + lean * 0.4, cy - h * 0.5))
    p.append((cx + lean, cy - h))
    p.append((cx + r * 0.6 + lean * 0.4, cy - h * 0.45))
    return p


def star(cx, cy, r_out, r_in, n, rot=0.0):
    return [(cx + math.cos(rot + i * math.pi / n) * (r_out if i % 2 == 0 else r_in),
             cy + math.sin(rot + i * math.pi / n) * (r_out if i % 2 == 0 else r_in)) for i in range(2 * n)]


# ------------------------------------------------------------------ fire
FIRE_W = FIRE_H = 128       # art units per frame (256 px)
FIRE_FRAMES = 16
BASE_Y = 121                # flame base: bottom centre of the frame, above the ink and jag margin
CX = 64


class Tongue:
    """One flame tongue: a base slot across the flame and a looping height, sway and side kink."""

    def __init__(self, r, pos, height):
        self.pos, self.height = pos, height
        self.h_amp, self.h_cyc, self.h_ph = r.uniform(0.12, 0.22), r.choice((1, 2, 2, 3)), r.uniform(0, TAU)
        self.s_amp, self.s_cyc, self.s_ph = r.uniform(3, 6), r.choice((1, 2, 3)), r.uniform(0, TAU)
        self.k_amp, self.k_cyc, self.k_ph = r.uniform(2, 4.5), r.choice((2, 3, 4)), r.uniform(0, TAU)

    def tip(self, t, cx, half_w, scale):
        h = self.height * scale * (1 + wave(t, self.h_amp, self.h_cyc, self.h_ph))
        x = cx + self.pos * half_w * 0.72 + wave(t, self.s_amp, self.s_cyc, self.s_ph) * scale
        return x, BASE_Y - h, h

    def kink(self, t, scale):
        return wave(t, self.k_amp, self.k_cyc, self.k_ph) * scale


def flame_outline(t, tongues, half_w, scale, bulb=0.45):
    """The silhouette of one flame layer: a rounded angular base, a body that swells at the shoulders, then the
    tongues left to right with V valleys between them. Every tongue side gets a looping S kink so the edges flicker."""
    cx = CX + wave(t, 1.5, 1, 0.4) * scale
    bh = half_w * bulb
    # left edge -> down round the base -> right edge
    out = [(cx + math.cos(math.radians(a)) * half_w, BASE_Y - bh + math.sin(math.radians(a)) * bh) for a in (180, 150, 120, 90, 60, 30, 0)]
    tips = [tg.tip(t, cx, half_w, scale) for tg in tongues]
    # right shoulder, then tongues right to left, then left shoulder (keeps the polygon winding one way)
    sh_r = tips[-1][2] * 0.32
    out.append((cx + half_w * 1.04, BASE_Y - bh - sh_r))
    for i in range(len(tongues) - 1, -1, -1):
        x, y, h = tips[i]
        k, tw = tongues[i].kink(t, scale), 6.5 * scale
        # each tongue: a shoulder on its right, the tip, a shoulder on its left (the kink bends both one way)
        out.append((x + tw + k, BASE_Y - h * 0.74))
        out.append((x, y))
        out.append((x - tw + k * 0.7, BASE_Y - h * 0.7))
        if i > 0:
            nh = tips[i - 1][2]
            out.append(((x + tips[i - 1][0]) / 2 + k * 0.3, BASE_Y - min(h, nh) * (0.52 + wave(t, 0.05, 2, i))))
    out.append((cx - half_w * 1.04, BASE_Y - bh - tips[0][2] * 0.32))
    return out


def make_tongues(seed, n, heights, spread):
    r = random.Random(seed)
    return [Tongue(r, (i / (n - 1) * 2 - 1) * spread, heights[i]) for i in range(n)]


OUTER = make_tongues(401, 4, (62, 96, 82, 54), 1.0)
MID = make_tongues(402, 3, (50, 68, 46), 0.85)
CORE = make_tongues(403, 2, (34, 40), 0.7)


def licks_and_embers(t, seed):
    """Flame licks that tear off the tips and rise, and embers that drift up. Each one lives a life fraction
    u = (t * cycles + offset) mod 1, so it loops with the rest of the flame."""
    r = random.Random(seed)
    o = ""
    for k in range(3):                                   # detached licks
        off, cyc = r.uniform(0, 1), r.choice((1, 2))
        x0, drift = CX + r.uniform(-18, 18), r.uniform(-10, 10)
        u = (t * cyc + off) % 1
        if u > 0.8:
            continue
        s = (1 - u / 0.8) * r.uniform(4.2, 5.6) + 1.2
        x, y = x0 + drift * u + wave(u, 3, 1, k), 34 - u * 30 - k * 4
        lean = wave(u, 3, 1, k + 1)
        o += poly(teardrop(x, y, s, s * 2.8, lean), FIRE_OUT, 1, INK, 2.4)
        o += poly(teardrop(x, y + s * 0.15, s * 0.5, s * 1.5, lean * 0.6), FIRE_CORE, 1)
    for k in range(7):                                   # embers
        off, cyc = r.uniform(0, 1), r.choice((1, 2, 3))
        x0, drift = CX + r.uniform(-30, 30), r.uniform(-14, 14)
        u = (t * cyc + off) % 1
        if u > 0.9:
            continue
        x, y = x0 + drift * u + wave(u, 4, 2, k), 80 - u * 72
        s = 1.6 + (1 - u) * 1.6
        o += poly(diamond(x, y, s, s * 1.3, u * 3 + k), r.choice((FIRE_MID, FIRE_CORE, FIRE_MID_L)), 1, INK, 1.1)
    return o


def fire_frame(i):
    t = i / FIRE_FRAMES
    clip = f"fclip{i}"
    outer = flame_outline(t, OUTER, 40, 1.0, 0.35)
    mid = flame_outline((t + 0.06) % 1, MID, 28, 0.95, 0.4)
    core = flame_outline((t + 0.12) % 1, CORE, 16, 0.85, 0.5)
    sway = wave(t, 3, 1, 1.3)
    # angular shadow slabs: the right flank and the fuel-starved base
    slab_side = [(CX + 6 + sway, BASE_Y + 4), (CX + 12 + sway, BASE_Y - 46), (CX + 30 + sway * 1.5, BASE_Y - 92), (CX + 60, BASE_Y - 60), (CX + 60, BASE_Y + 4)]
    slab_base = [(CX - 50, BASE_Y - 4), (CX - 18, BASE_Y - 10 + wave(t, 2, 2, 0)), (CX + 20, BASE_Y - 8), (CX + 50, BASE_Y - 13), (CX + 50, BASE_Y + 6), (CX - 50, BASE_Y + 6)]
    o = f'<clipPath id="{clip}">{poly(outer, "#fff")}</clipPath>'
    o += poly(outer, FIRE_OUT)
    o += f'<g clip-path="url(#{clip})">'
    o += poly(slab_side, FIRE_OUT_D, 0.55) + poly(slab_side, "url(#hatch)", 0.8)
    o += poly(slab_base, FIRE_OUT_D, 0.5) + poly(slab_base, "url(#hatch)", 0.7)
    o += poly(mid, FIRE_MID, 1, INK, 2.6)
    o += poly(core, FIRE_CORE, 1, INK, 1.8)
    # white-hot sliver inside the core and a lit edge on the mid flame's left side
    cx_core = sum(x for x, _ in core) / len(core)
    o += poly(diamond(cx_core - 1, BASE_Y - 15, 3.4, 9 + wave(t, 2, 2, 0.7)), FIRE_HOT, 0.95)
    o += '</g>'
    o += poly(outer, "none", 1, INK, 4.6)                # the heavy outer ink goes on top of the clipped layers
    return o + licks_and_embers(t, 404)


# ------------------------------------------------------------------ embers (64 x 64 px = 32 art units)
def ember_frame(i):
    c = 16
    glow = f'<circle cx="{c}" cy="{c}" r="11" fill="url(#emberglow)"/>'
    if i == 0:      # angular ember chip
        return glow + poly([(c - 5, c - 2), (c - 1, c - 7), (c + 6, c - 3), (c + 4, c + 5), (c - 3, c + 6)], FIRE_MID, 1, INK, 1.2) + poly(diamond(c, c, 2.4, 2.8, 0.4), FIRE_CORE, 1)
    if i == 1:      # little rising flare
        return glow + poly(teardrop(c, c + 5, 4.2, 13, 1.5), FIRE_OUT, 1, INK, 1.3) + poly(teardrop(c, c + 5.5, 2, 6, 0.8), FIRE_CORE, 1)
    if i == 2:      # four-point spark
        return glow + poly(star(c, c, 9, 2.2, 4, 0.3), FIRE_CORE, 1, INK, 1.0) + poly(star(c, c, 4, 1.2, 4, 0.3), FIRE_HOT, 1)
    r = random.Random(410)    # a scatter of three small chips
    o = glow
    for dx, dy, s in ((-6, 3, 2.6), (3, -5, 2.0), (6, 5, 1.6)):
        o += poly(diamond(c + dx, c + dy, s, s * 1.4, r.uniform(0, 3)), r.choice((FIRE_MID, FIRE_CORE)), 1, INK, 0.9)
    return o


# ------------------------------------------------------------------ electric
def bolt(r, a, b, depth, rough):
    """Midpoint displacement: a jagged polyline from a to b, each split pushed sideways by a shrinking amount."""
    p = [a, b]
    for d in range(depth):
        q = [p[0]]
        for (x0, y0), (x1, y1) in zip(p, p[1:]):
            dx, dy = x1 - x0, y1 - y0
            ln = math.hypot(dx, dy) or 1
            off = r.uniform(-1, 1) * rough * ln
            q += [((x0 + x1) / 2 - dy / ln * off, (y0 + y1) / 2 + dx / ln * off), (x1, y1)]
        p = q
    return p


ZAP_INK_W = 6.0             # A3: the dark-green edge ink under every lightning stroke (was 4.6)


def zap(strokes, w=1.0):
    """Layer a set of lightning polylines: blurred green glow, thin dark-green edge ink, saturated green, mint core.
    strokes: [(points, weight)]; weight scales the stroke widths (main bolt 1, branches thinner)."""
    glow = "".join(path(p, ZAP_LO, 7 * s * w, 0.55) for p, s in strokes)
    o = f'<g filter="url(#glow)">{glow}</g>'
    o += "".join(path(p, ZAP_INK, ZAP_INK_W * s * w, 0.9) for p, s in strokes)
    o += "".join(path(p, ZAP_HI, 3.2 * s * w) for p, s in strokes)
    o += "".join(path(p, ZAP_CORE, 1.5 * s * w) for p, s in strokes)
    return o


ARC_W, ARC_H = 128, 64      # art units per arc frame (256 x 128 px)


def arc_frame(i):
    r = random.Random(500 + i * 17)
    mid = ARC_H / 2
    main = bolt(r, (0, mid), (ARC_W, mid), 5, 0.24)
    reach = max(abs(y - mid) for _, y in main)
    main = [(x, mid + (y - mid) * min(1, 18 / reach)) for x, y in main]   # keep the bolt (and its glow) inside the frame
    strokes = [(main, 1.0)]
    for _ in range(r.choice((1, 2, 2, 3))):              # forks break off forwards and fizzle out
        j = r.randrange(4, len(main) - 8)
        x, y = main[j]
        ang = r.uniform(0.35, 0.9) * r.choice((-1, 1))
        ln = r.uniform(22, 44)
        end = (x + math.cos(ang) * ln, max(5, min(ARC_H - 5, y + math.sin(ang) * ln)))
        fork = [(fx, max(6, min(ARC_H - 6, fy))) for fx, fy in bolt(r, (x, y), end, 3, 0.35)]
        strokes.append((fork, 0.6))
        if r.random() < 0.5:                              # a twig off the fork
            k = r.randrange(1, len(fork) - 2)
            fx, fy = fork[k]
            twig = bolt(r, (fx, fy), (fx + r.uniform(8, 14), fy + r.uniform(-8, 8)), 2, 0.4)
            strokes.append(([(tx, max(6, min(ARC_H - 6, ty))) for tx, ty in twig], 0.4))
    o = zap(strokes)
    for _ in range(3):                                    # loose sparks along the bolt
        x, y = main[r.randrange(2, len(main) - 2)]
        o += poly(diamond(x + r.uniform(-4, 4), y + r.uniform(-9, 9), 1.3, 2.2, r.uniform(0, 3)), ZAP_CORE, 1, ZAP_INK, 0.5)
    return o


def orb_frame(i):
    r = random.Random(600 + i * 31)
    c = 32
    o = f'<circle cx="{c}" cy="{c}" r="31" fill="url(#halo)" opacity="{ORB_HALO}"/>'
    for k, (rad, op) in enumerate(((26, 0.32), (20, 0.5))):     # soft jagged glow rings
        ring = [(c + math.cos(a) * rad * r.uniform(0.94, 1.06), c + math.sin(a) * rad * r.uniform(0.94, 1.06))
                for a in (j * TAU / 18 + r.uniform(0, 0.2) for j in range(18))]
        o += f'<g filter="url(#glowsoft)">{poly(ring, "none", op, ZAP_HI, 1.6 - k * 0.3)}</g>'
    strokes = []
    rot = r.uniform(0, TAU)
    for k in range(r.choice((6, 7, 8))):                         # radial sparks
        a = rot + k * TAU / 7 + r.uniform(-0.25, 0.25)
        r0, r1 = 9, r.uniform(19, 29)
        p = bolt(r, (c + math.cos(a) * r0, c + math.sin(a) * r0), (c + math.cos(a) * r1, c + math.sin(a) * r1), 3, 0.3)
        strokes.append((p, r.uniform(0.45, 0.7)))
        if r.random() < 0.4:
            fx, fy = p[len(p) // 2]
            b = a + r.choice((-1, 1)) * r.uniform(0.5, 0.9)
            strokes.append((bolt(r, (fx, fy), (fx + math.cos(b) * 7, fy + math.sin(b) * 7), 2, 0.4), 0.35))
    o += zap(strokes)
    ball = [(c + math.cos(a) * 11.5 * r.uniform(0.86, 1.12), c + math.sin(a) * 11.5 * r.uniform(0.86, 1.12))
            for a in (j * TAU / 14 + rot for j in range(14))]
    # A3: a heavier ink rim, a saturated green body and a small mint core (the old near-white #b8ffd0 body and
    # 7.5-unit star blew out to a white disc under additive blending and bloom)
    o += poly(ball, ZAP_HI, 1, ZAP_INK, 2.6)
    o += poly([(c + (x - c) * 0.66, c + (y - c) * 0.66) for x, y in ball], ZAP_MID, 1)
    o += poly(star(c, c, 5.4, 3.0, 6, rot), ZAP_CORE, 1)
    o += f'<circle cx="{c}" cy="{c}" r="2.2" fill="#ffffff"/>'
    return o


ORB_HALO = 0.5              # A3: the orb's radial halo at half opacity
ZAP_MID = "#7dffa6"         # A3: the orb body between ZAP_HI and the core


def spark_frame(i):
    r = random.Random(700 + i * 13)
    c = 16
    if i == 0:      # short zigzag zap
        strokes = [(bolt(r, (4, 20), (28, 11), 3, 0.35), 0.55)]
    elif i == 1:    # forked Y zap
        p = bolt(r, (5, 24), (17, 15), 2, 0.3)
        strokes = [(p, 0.55), (bolt(r, p[-1], (28, 6), 2, 0.35), 0.45), (bolt(r, p[-1], (28, 21), 2, 0.35), 0.4)]
    elif i == 2:    # impact burst: short rays from the centre
        strokes = [(bolt(r, (c + math.cos(a) * 3, c + math.sin(a) * 3), (c + math.cos(a) * r.uniform(10, 14), c + math.sin(a) * r.uniform(10, 14)), 2, 0.3), 0.45)
                   for a in (k * TAU / 6 + r.uniform(-0.2, 0.2) for k in range(6))]
    else:           # tiny crackle: a bent zap with flecks
        strokes = [(bolt(r, (8, 8), (24, 25), 3, 0.45), 0.45)]
    o = f'<circle cx="{c}" cy="{c}" r="14" fill="url(#halo)" opacity="0.55"/>' + zap(strokes)
    if i == 2:
        o += poly(star(c, c, 5, 2, 4, 0.4), ZAP_CORE, 1, ZAP_INK, 0.6)
    if i == 3:
        for dx, dy in ((-7, 4), (6, -6), (9, 8)):
            o += poly(diamond(c + dx, c + dy, 1.2, 2, r.uniform(0, 3)), ZAP_CORE, 1, ZAP_INK, 0.5)
    return o


# ------------------------------------------------------------------ juice pass 2 (LEV-85): alpha-blended, inked
INK_RING_W = 7.0            # the ink-ring stroke at 64 art units per frame (about 14 px of a 128 px frame)


def muzzle_frame(i):
    """A5: the warm muzzle flash (64 art units). An inked 4-point star: #FFA83A body ring round a #FFF8E0 core,
    a heavy ink edge, a shorter diagonal star behind it and a few inked flecks thrown forward. Every frame turns the
    star a little so the random-frame flash never repeats exactly."""
    r = random.Random(1000 + i * 7)
    c = 32
    rot = (i * 0.21 + r.uniform(-0.06, 0.06)) + math.pi / 4 * (i % 2)
    o = poly(star(c, c, 17, 5, 4, rot + math.pi / 4), FIRE_OUT, 1, INK, 4.2)          # the short diagonal star behind
    o += poly(star(c, c, 29, 7.5, 4, rot), FIRE_MID_L, 1, INK, 5.0)                    # #FFA83A ring, heavy edge
    o += poly(star(c, c, 18, 4.6, 4, rot), FIRE_CORE, 1)                               # yellow between ring and core
    o += poly(star(c, c, 11, 3.2, 4, rot), FIRE_HOT, 1)                                # #FFF8E0 core
    for k in range(3):                                                                 # flecks off the long arms
        a = rot + r.choice((0, 1, 2, 3)) * math.pi / 2 + r.uniform(-0.35, 0.35)
        d = r.uniform(19, 25)
        o += poly(diamond(c + math.cos(a) * d, c + math.sin(a) * d, 1.6, 2.6, a), FIRE_CORE, 1, INK, 1.2)
    return o


def hit_spark_frame(i):
    """A12: one impact shard (32 art units), pointing right (+x) so a stretched billboard streaks it along its
    velocity: a long inked sliver with a #FFE27A core and a hot tip. Four shapes: straight, kinked, forked, chip."""
    r = random.Random(1100 + i * 11)
    c = 16
    if i == 0:      # long straight sliver
        o = poly([(3, c), (12, c - 2.6), (29, c), (12, c + 2.6)], FIRE_MID_L, 1, INK, 1.6)
        o += poly([(9, c), (14, c - 1.1), (26, c), (14, c + 1.1)], FIRE_CORE, 1)
    elif i == 1:    # kinked sliver
        o = poly([(3, c + 2), (11, c - 1.5), (17, c + 0.5), (29, c - 2), (17, c + 3), (11, c + 1.8)], FIRE_MID_L, 1, INK, 1.6)
        o += poly([(10, c + 0.6), (17, c + 1.4), (25, c - 1.4), (17, c + 2.2)], FIRE_CORE, 1)
    elif i == 2:    # forked: a short Y
        o = poly([(3, c), (14, c - 2), (28, c - 6), (17, c), (28, c + 6), (14, c + 2)], FIRE_MID_L, 1, INK, 1.6)
        o += poly([(9, c), (15, c - 0.8), (22, c - 2.8), (16, c)], FIRE_CORE, 1)
    else:           # chunky chip with a short tail
        o = poly([(5, c + 1), (13, c - 4), (25, c - 2.5), (28, c + 1), (20, c + 4.5), (11, c + 3.5)], FIRE_MID, 1, INK, 1.8)
        o += poly(diamond(19, c + 0.3, 4.2, 2.2, r.uniform(-0.2, 0.2)), FIRE_CORE, 1)
    return o + poly(diamond(26.5 if i != 3 else 24, c, 1.6, 1.1), FIRE_HOT, 1)


def jag_ring(r, c, rad, n, jitter):
    return [(c + math.cos(a) * rad * r.uniform(1 - jitter, 1 + jitter), c + math.sin(a) * rad * r.uniform(1 - jitter, 1 + jitter))
            for a in (k * TAU / n + r.uniform(-0.08, 0.08) for k in range(n))]


def shock_ring_frame(i):
    """A3: the shock effects' ink edge (64 art units): a jagged dark-green ring with a thin saturated inner line,
    drawn alpha-blended under the additive orb so the edge stays dark under bloom. Frame 1 is the broken (later) ring."""
    r = random.Random(1200 + i * 5)
    c = 32
    ring = jag_ring(r, c, 24, 20, 0.07)
    dash = '' if i == 0 else f'stroke-dasharray="{r.uniform(16, 22):.1f} {r.uniform(4, 7):.1f}"'
    o = poly(ring, "none", 1, ZAP_INK, INK_RING_W, dash)
    o += poly(shrink(ring, c, c, 0.86), "none", 0.9, ZAP_LO, 1.6, dash)
    return o


def ink_ring_frame(i):
    """A19: a death's ink shock-ring (64 art units): a jagged ink ring (frame 0) that breaks up into arcs (frame 1),
    with a thin aged-gold inner rule so it reads on the dark night floor too."""
    r = random.Random(1300 + i * 3)
    c = 32
    ring = jag_ring(r, c, 24, 22, 0.06)
    dash = '' if i == 0 else f'stroke-dasharray="{r.uniform(12, 18):.1f} {r.uniform(5, 9):.1f}"'
    o = poly(ring, "none", 1, INK, INK_RING_W, dash)
    o += poly(shrink(ring, c, c, 0.84), "none", 0.85, GOLD_RULE, 1.3, dash)
    return o


SPLAT = 128
SPLAT_FILL = "#E8DBBD"      # bone: tinted at runtime (#3E0806 blood, #2A3A1C zombie ichor); the ink edge stays dark


def ink_splat_frame(i):
    """A19: the splat under a corpse, seen from above (128 art units): a bone-white blob with flung droplets, a
    hatched shadow slab and a heavy ink edge. Runtime colour multiplies the fill to blood red or zombie green."""
    r = random.Random(1400 + i * 17)
    c = SPLAT / 2
    rad = (34, 28, 38, 30)[i]
    o = ""
    for _ in range(r.choice((5, 6, 7))):                                 # droplets flung outwards
        a, d = r.uniform(0, TAU), rad * r.uniform(1.05, 1.5)
        d = min(d, 54)
        o += poly(blob(r, c + math.cos(a) * d, c + math.sin(a) * d, r.uniform(2, 4.5), 7, 0.3), SPLAT_FILL, 1, INK, 1.6)
    for _ in range(r.choice((2, 3))):                                    # lobes splashed out of the main pool
        a = r.uniform(0, TAU)
        d = rad * r.uniform(0.55, 0.8)
        o += poly(blob(r, c + math.cos(a) * d, c + math.sin(a) * d, r.uniform(10, 15), 10, 0.3), SPLAT_FILL, 1, INK, 2.6)
    outer = blob(r, c, c, rad, 20, 0.2)
    o += poly(outer, SPLAT_FILL, 1)
    ang = r.uniform(0, TAU)
    slab = [(c + math.cos(ang + da) * rad * k, c + math.sin(ang + da) * rad * k) for da, k in ((-1.1, 0.2), (-0.7, 1.1), (0.5, 1.1), (0.9, 0.3))]
    o += f'<clipPath id="spclip{i}">{poly(outer, "#fff")}</clipPath>'
    o += f'<g clip-path="url(#spclip{i})">{poly(slab, "#8a7e68", 0.55)}{poly(slab, "url(#hatch)", 0.8)}</g>'
    o += poly(outer, "none", 1, INK, 3.6)
    return o


# ------------------------------------------------------------------ scorch decal (256 x 256 px = 128 art units)
SCORCH = 128


def blob(r, cx, cy, rad, n=16, jitter=0.25, squash=1.0):
    """An irregular angular blob round (cx, cy): stains, char patches, spill splashes."""
    return [(cx + math.cos(a) * rad * r.uniform(1 - jitter, 1 + jitter), cy + math.sin(a) * rad * squash * r.uniform(1 - jitter, 1 + jitter))
            for a in (i * TAU / n + r.uniform(-0.12, 0.12) for i in range(n))]


def shrink(p, cx, cy, k):
    return [(cx + (x - cx) * k, cy + (y - cy) * k) for x, y in p]


def scorch_frame(i):
    """One stain seen from above: a vodka spill splashed round a burnt patch. The burn is soot-black with a heavy
    ink edge, a broken band of glowing embers just inside the edge, glowing cracks in the char and grey ash flecks.
    Frames 0 and 2 are mostly scorch, frames 1 and 3 have a wider spill; every frame stays inside a 6-unit margin."""
    r = random.Random(800 + i * 23)
    c = SCORCH / 2
    rad = (40, 30, 44, 33)[i]
    o = ""
    # the spill: wet splashes and droplets spreading past the burn, thin ink edge
    n_spl = (2, 4, 2, 5)[i]
    for k in range(n_spl):
        a = r.uniform(0, TAU)
        d = rad * r.uniform(0.55, 0.85)
        sr = r.uniform(15, 22) if i in (1, 3) else r.uniform(11, 16)
        sx, sy = c + math.cos(a) * d, c + math.sin(a) * d
        sr = min(sr, 58 - d)
        o += poly(blob(r, sx, sy, sr, 12, 0.3, r.uniform(0.7, 1.0)), SPILL, 0.55, INK, 1.4, 'stroke-opacity="0.7"')
        for _ in range(r.choice((2, 3))):                 # droplets flung further out
            dd = min(d + sr + r.uniform(3, 7), 56)
            b = a + r.uniform(-0.35, 0.35)
            o += poly(blob(r, c + math.cos(b) * dd, c + math.sin(b) * dd, r.uniform(1.5, 3), 6, 0.3), SPILL, 0.65, INK, 0.9, 'stroke-opacity="0.7"')
    # the burn: soot field with the heavy ink edge
    outer = blob(r, c, c, rad, 22, 0.22)
    o += poly(outer, BURNT, 0.9)
    o += poly(shrink(outer, c, c, 0.86), CHAR, 0.95)
    # angular hatched shadow slab across one side of the char
    ang = r.uniform(0, TAU)
    slab = [(c + math.cos(ang + da) * rad * k, c + math.sin(ang + da) * rad * k) for da, k in ((-1.1, 0.2), (-0.7, 1.0), (0.5, 1.0), (0.9, 0.3))]
    o += f'<clipPath id="sclip{i}">{poly(shrink(outer, c, c, 0.86), "#fff")}</clipPath>'
    o += f'<g clip-path="url(#sclip{i})">{poly(slab, CHAR_D, 0.6)}{poly(slab, "url(#hatch)", 0.9)}</g>'
    o += poly(shrink(blob(r, c + r.uniform(-4, 4), c + r.uniform(-4, 4), rad * 0.45, 12, 0.3), c, c, 1.0), CHAR_D, 0.85)
    # the ember rim: a broken glowing band just inside the edge (blurred orange under a bright core line)
    rim = shrink(outer, c, c, 0.9)
    dash = f'stroke-dasharray="{r.uniform(9, 14):.1f} {r.uniform(3, 6):.1f} {r.uniform(4, 8):.1f} {r.uniform(2, 4):.1f}"'
    o += f'<g filter="url(#glowsoft)">{poly(rim, "none", 0.9, FIRE_OUT, 5.5, dash)}</g>'
    o += poly(rim, "none", 1, FIRE_MID, 2.6, dash)
    o += poly(rim, "none", 1, FIRE_CORE, 1.0, dash)
    # glowing cracks running in from the rim
    for _ in range(r.choice((3, 4, 5))):
        a = r.uniform(0, TAU)
        p0 = (c + math.cos(a) * rad * 0.82, c + math.sin(a) * rad * 0.82)
        p1 = (c + math.cos(a + r.uniform(-0.3, 0.3)) * rad * r.uniform(0.25, 0.5), c + math.sin(a + r.uniform(-0.3, 0.3)) * rad * r.uniform(0.25, 0.5))
        cr = bolt(r, p0, p1, 2, 0.3)
        o += path(cr, FIRE_OUT, 1.8, 0.85) + path(cr, FIRE_CORE, 0.7)
    # ember chips on the rim and grey ash flecks in the char
    for _ in range(7):
        x, y = rim[r.randrange(len(rim))]
        o += poly(diamond(x + r.uniform(-2, 2), y + r.uniform(-2, 2), r.uniform(1.2, 2.2), r.uniform(1.6, 2.8), r.uniform(0, 3)), r.choice((FIRE_CORE, FIRE_MID_L)), 1, INK, 0.7)
    for _ in range(9):
        a, d = r.uniform(0, TAU), rad * r.uniform(0.1, 0.65)
        o += poly(diamond(c + math.cos(a) * d, c + math.sin(a) * d, r.uniform(0.8, 1.6), r.uniform(1, 2), r.uniform(0, 3)), ASH, 0.7)
    o += poly(outer, "none", 1, INK, 3.4)                # heavy ink edge on top
    return o


# ------------------------------------------------------------------ hatched contact shadow (256 x 128 px = 128 x 64 art units)
SHADOW_W, SHADOW_H = 128, 64


def shadow_frame(i):
    """Black ink on transparent. A soft oval (radial alpha falloff) carries a 35-degree hatch over the whole shadow
    and a crossing hatch over its core, both drawn as short angular broken strokes and masked by the same falloff,
    so the hatching is densest at the centre and fades to clear at the edge."""
    r = random.Random(900 + i)
    cx, cy, rx, ry = SHADOW_W / 2, SHADOW_H / 2, 58, 26
    o = ('<radialGradient id="shfall"><stop offset="0" stop-color="#fff" stop-opacity="1"/>'
         '<stop offset="0.45" stop-color="#fff" stop-opacity="0.8"/><stop offset="0.8" stop-color="#fff" stop-opacity="0.3"/>'
         '<stop offset="1" stop-color="#fff" stop-opacity="0"/></radialGradient>'
         '<radialGradient id="shbody"><stop offset="0" stop-color="' + INK + '" stop-opacity="0.42"/>'
         '<stop offset="0.6" stop-color="' + INK + '" stop-opacity="0.22"/><stop offset="1" stop-color="' + INK + '" stop-opacity="0"/></radialGradient>'
         f'<mask id="shmask" maskUnits="userSpaceOnUse" x="0" y="0" width="{SHADOW_W}" height="{SHADOW_H}">'
         f'<ellipse cx="{cx}" cy="{cy}" rx="{rx}" ry="{ry}" fill="url(#shfall)"/></mask>')
    o += f'<ellipse cx="{cx}" cy="{cy}" rx="{rx}" ry="{ry}" fill="url(#shbody)"/>'

    def hatch(ang, gap, w, op, sx, sy):
        """Parallel broken strokes at ang (radians) across an sx x sy oval round the centre."""
        dx, dy = math.cos(ang), math.sin(ang)
        nx, ny = -dy, dx
        span = math.hypot(sx, sy)
        h = ""
        k = -span
        while k <= span:
            t = -span
            while t < span:
                ln = r.uniform(10, 24)
                x0, y0 = cx + nx * k + dx * t, cy + ny * k + dy * t
                x1, y1 = x0 + dx * ln, y0 + dy * ln
                # keep strokes whose midpoint is inside the oval
                mx, my = (x0 + x1) / 2, (y0 + y1) / 2
                if ((mx - cx) / sx) ** 2 + ((my - cy) / sy) ** 2 <= 1:
                    h += f'<line x1="{x0:.1f}" y1="{y0:.1f}" x2="{x1:.1f}" y2="{y1:.1f}" stroke="{INK}" stroke-width="{w * r.uniform(0.85, 1.15):.2f}" opacity="{op * r.uniform(0.75, 1):.2f}" stroke-linecap="butt"/>'
                t += ln + r.uniform(1.5, 4)
            k += gap * r.uniform(0.85, 1.15)
        return h

    strokes = hatch(math.radians(-35), 3.6, 1.4, 0.9, rx, ry)
    strokes += hatch(math.radians(35), 4.2, 1.1, 0.8, rx * 0.6, ry * 0.6)          # cross-hatch in the core
    o += f'<g mask="url(#shmask)">{strokes}</g>'
    return o


# ------------------------------------------------------------------ sheets
# name, columns, rows, frame width / height (art units), frame fn, pivot (Unity, 0..1 from bottom-left), blend
SHEETS = [
    ("fire_flipbook", 4, 4, FIRE_W, FIRE_H, fire_frame, (0.5, round((FIRE_H - BASE_Y) / FIRE_H, 4)), "alpha"),   # pivot on the flame base
    ("fire_embers", 4, 1, 32, 32, ember_frame, (0.5, 0.5), "alpha"),
    ("electric_arcs", 4, 2, ARC_W, ARC_H, arc_frame, (0.0, 0.5), "additive"),
    ("electric_orb", 2, 2, 64, 64, orb_frame, (0.5, 0.5), "additive"),
    ("electric_sparks", 4, 1, 32, 32, spark_frame, (0.5, 0.5), "additive"),
    ("scorch_decal", 2, 2, SCORCH, SCORCH, scorch_frame, (0.5, 0.5), "alpha"),
    ("shadow_hatch", 1, 1, SHADOW_W, SHADOW_H, shadow_frame, (0.5, 0.5), "alpha"),
    ("muzzle_warm", 2, 2, 64, 64, muzzle_frame, (0.5, 0.5), "alpha"),
    ("hit_spark", 4, 1, 32, 32, hit_spark_frame, (0.5, 0.5), "alpha"),
    ("shock_ring", 2, 1, 64, 64, shock_ring_frame, (0.5, 0.5), "alpha"),
    ("ink_ring", 2, 1, 64, 64, ink_ring_frame, (0.5, 0.5), "alpha"),
    ("ink_splat", 2, 2, SPLAT, SPLAT, ink_splat_frame, (0.5, 0.5), "alpha"),
]


def sheet_svg(cols, rows, fw, fh, frame):
    """One SVG holding every frame in its own clipped cell, each cell inked through gp's #jag filter."""
    cells = []
    for i in range(cols * rows):
        x, y = (i % cols) * fw, (i // cols) * fh
        cells.append(f'<svg x="{x}" y="{y}" width="{fw}" height="{fh}" viewBox="0 0 {fw} {fh}">'
                     f'<g filter="url(#jag)">{frame(i)}</g></svg>')
    W, H = cols * fw * SCALE, rows * fh * SCALE
    return W, H, (f'<svg xmlns="http://www.w3.org/2000/svg" width="{W}" height="{H}" viewBox="0 0 {cols * fw} {rows * fh}">'
                  f'{gp.DEFS}{EXTRA_DEFS}{"".join(cells)}</svg>')


def png_size(png):
    with open(png, "rb") as f:
        head = f.read(24)
    return struct.unpack(">II", head[16:24])


def render(name, W, H, svg, outdir):
    html = os.path.join(outdir, "_" + name + ".html")
    with open(html, "w", encoding="utf-8") as f:
        f.write('<!doctype html><html><head><meta charset="utf-8"><style>html,body{margin:0;background:transparent;overflow:hidden}svg{display:block}</style></head><body>' + svg + "</body></html>")
    png = os.path.join(outdir, name + ".png")
    profile = os.path.join(outdir, "_edge_" + name)
    started = time.time()
    try:
        subprocess.run([gp.EDGE, "--headless=new", "--disable-gpu", "--hide-scrollbars", "--default-background-color=00000000",
                        "--force-device-scale-factor=1", f"--user-data-dir={profile}",
                        f"--window-size={W},{H}", f"--screenshot={png}", "file:///" + html.replace("\\", "/")], capture_output=True, timeout=180)
    except subprocess.TimeoutExpired:
        # Headless Edge sometimes lingers after writing the screenshot; a fresh PNG is a success.
        if not (os.path.exists(png) and os.path.getmtime(png) >= started - 1):
            raise
        print("Edge timed out after writing", name, "; continuing")
    os.remove(html)
    shutil.rmtree(profile, ignore_errors=True)
    if not os.path.exists(png):
        raise RuntimeError("render failed: " + name)
    if png_size(png) != (W, H):
        print(f"warning: {name}.png is {png_size(png)}, expected {(W, H)}")


def main():
    outdir = os.path.abspath(sys.argv[1])
    os.makedirs(outdir, exist_ok=True)
    svg_only = "--svg-only" in sys.argv
    # --only a,b renders just those sheets (vfx.json still lists every sheet); unchanged sheets need no 5-minute re-render.
    only = set(sys.argv[sys.argv.index("--only") + 1].split(",")) if "--only" in sys.argv else None
    meta = {"sheets": {}}
    for name, cols, rows, fw, fh, frame, pivot, blend in SHEETS:
        W, H, svg = sheet_svg(cols, rows, fw, fh, frame)
        if svg_only:
            with open(os.path.join(outdir, name + ".svg"), "w", encoding="utf-8") as f:
                f.write(svg)
        elif only is None or name in only:
            render(name, W, H, svg, outdir)
        meta["sheets"][name] = {"file": name + ".png", "columns": cols, "rows": rows, "frameWidth": fw * SCALE, "frameHeight": fh * SCALE,
                                "frames": cols * rows, "pivot": {"x": pivot[0], "y": pivot[1]}, "blend": blend}
        print(name, W, "x", H, cols * rows, "frames")
    with open(os.path.join(outdir, "vfx.json"), "w", encoding="utf-8") as f:
        json.dump(meta, f, indent=1)


if __name__ == "__main__":
    main()
