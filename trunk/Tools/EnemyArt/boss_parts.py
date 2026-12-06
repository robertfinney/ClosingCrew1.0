"""Closing Crew - Enemy Generation Agent: the boss size class (LEV-61).

The five work-day-3 bosses, 2.5-3.5x a crew member's height, drawn by generate_enemy_parts.py (which merges PARTS,
LAYOUTS, EYES and the sockets below into its run and its parts.json):

  boss_beast_*     Colossal Tentacle Beast  5.0 units  8 massive tentacles (4 carry it, 4 strike), 8 eyes, 3-4 mouths,
                                                       scarred and barnacled hide (tinted from the beast palette)
  boss_worm_*      Colossal Worm            6.0 units  9 ring segments, a maw with four rings of teeth and two hooked
                                                       tusks, rising out of a wide broken-earth crater lip
  boss_werewolf_*  Giant Werewolf           5.0 units  hunched, digitigrade legs, long clawed arms, a long-snouted wolf
                                                       head with fangs, ragged ink fur tufts, glowing eyes, torn clothes
  boss_bigfoot_*   Bigfoot                  5.5 units  ape-like, shaggy fur, very long arms, huge flat feet, a heavy brow
                                                       ridge over small deep-set eyes
  boss_lizard_*    Titan Lizard             6.5 units  an original reptile carried low and long (LEV-71): a long flat
                                                       monitor-lizard head with a bony cheek frill and nose horns, thick
                                                       column legs, a heavy tail held up behind it, mossy green-brown
                                                       scaled hide over a tapered ochre belly; while it charges, its
                                                       throat sac swells and glows and its frill flares and lights up,
                                                       then it spits a fan of burning sap blobs that scorch the ground
  boss_impact, boss_shadow, boss_eye_*         shared: the heavy attack's ground shockwave, the contact shadow, eyes
  boss_stun_*                                  shared: the stun cue (LEV-71): orbiting stars and dazed eyes

Resolution and ink: every boss part is drawn at its full world size in the shared art space (1 art unit = 0.005 world
units, 2 px per art unit, 400 PPU), never a regular part blown up. A boss limb therefore has 2.5-3.5x the source pixels
of a regular enemy's, and its outlines keep the crew's SW = 7 art units (14 source px = 0.035 world units): the same
on-screen ink weight as every other enemy. No boss part exceeds 2048 px on a side (checked when the module loads).

Colours: fur, hide and flesh are white base art tinted in Unity (EnemyAppearance.skin); claws, teeth, clothing, plates,
glows, fire and earth keep their fixed colours (on their own slots where the body is tinted).
"""
import math

import generate_enemy_parts as ge

gp = ge.gp
P, slab, line, stipple, pts = gp.P, gp.slab, gp.line, gp.stipple, gp.pts
INK, WHITE, SW = gp.INK, gp.WHITE, gp.SW
tapered, quad, ell, arc_through, teeth_ring, clod = ge.tapered, ge.quad, ge.ell, ge.arc_through, ge.teeth_ring, ge.clod
IVORY, IVORY_D = ge.IVORY, ge.IVORY_D
EARTH, EARTH_D, EARTH_L, HOLE = ge.EARTH, ge.EARTH_D, ge.EARTH_L, ge.HOLE
THROAT, THROAT_D, FANG = ge.THROAT, ge.THROAT_D, ge.FANG

PARTS = {}            # name -> (svg body, bbox)
MAX_PX = 2048         # Unity's default max texture size: no boss part may be larger

# ------------------------------------------------------------------ hatched shadow slabs (LEV-71 D12)
# The shared slab (gp.slab) hatches with the crew's pattern: 4.5 art units = 0.0225 world units between strokes. On a
# regular enemy that hatch is reviewed at 200 px per world unit (EnemyLineup.png), where it reads as ink strokes 4.5 px
# apart. A boss is 2.5-3.5x taller and is framed at half that zoom or less (BossLineup.png 100 px/unit, the state
# sheets 60), so the same world spacing falls to ~2 px and merges into a flat grey plane: the bosses looked smoother
# and more cartoon-like than the cast. Boss slabs therefore hatch with the same pattern (angle, stroke-to-gap ratio,
# opacity) at twice the world spacing, so that they show the regular enemies' on-screen stroke spacing at the zoom the
# bosses are seen at. Spacing is set in world units and converted to art units (1 art unit = gp.SCALE / gp.PPU world).
ART_UNIT = gp.SCALE / gp.PPU                         # 0.005 world units per art unit
REGULAR_HATCH_WORLD = 4.5 * ART_UNIT                 # the shared #hatch pattern (generate_parts.DEFS): 0.0225 world
BOSS_HATCH_WORLD = 2.0 * REGULAR_HATCH_WORLD         # 0.045 world units between strokes
BOSS_HATCH = BOSS_HATCH_WORLD / ART_UNIT             # 9 art units (18 source px)
BOSS_HATCH_STROKE = BOSS_HATCH * 1.1 / 4.5           # the shared pattern's stroke-to-spacing ratio: 2.2 art units
BOSS_HATCH_DEFS = (f'<defs><pattern id="bhatch" width="{BOSS_HATCH:.2f}" height="{BOSS_HATCH:.2f}" patternUnits="userSpaceOnUse" '
                   f'patternTransform="rotate(35)"><line x1="0" y1="0" x2="0" y2="{BOSS_HATCH:.2f}" stroke="{INK}" '
                   f'stroke-width="{BOSS_HATCH_STROKE:.2f}" opacity="0.55"/></pattern></defs>')


def slab(p, op=0.38, hatch=True):
    """The shared shadow slab (gp.slab: a flat dark plane) hatched with the boss-spaced pattern. Rebinds `slab` for the
    whole module, so every boss part (all five bosses) gets it; add() injects the pattern into parts that use it."""
    o = gp.slab(p, op, False)
    if hatch:
        o += f'<polygon points="{pts(p)}" fill="url(#bhatch)"/>'
    return o


def add(name, bbox, body):
    # Grow the canvas right / down to a whole multiple of 4 px: Unity only block-compresses (EnemyPipelineBuilder.
    # BossTextureCompression) textures whose sides are multiples of 4. The joint stays at (0,0).
    x0, y0, x1, y1 = bbox
    w, h = math.ceil((x1 - x0) * gp.SCALE / 4) * 4, math.ceil((y1 - y0) * gp.SCALE / 4) * 4
    bbox = (x0, y0, x0 + w / gp.SCALE, y0 + h / gp.SCALE)
    if max(w, h) > MAX_PX:
        raise ValueError(f"{name}: {w:.0f} x {h:.0f} px exceeds {MAX_PX} px")
    if "url(#bhatch)" in body:
        body = BOSS_HATCH_DEFS + body
    PARTS[name] = (body, bbox)


CLAW, CLAW_H = "#1c1814", "#4a4038"       # dark claws and talons (read on any fur tint)
GUM, GUM_D = "#5a1418", "#2a0608"
DENIM, DENIM_D = "#34507a", "#22344e"
FLANNEL, FLANNEL_D = "#7a2a22", "#2a1010"
BASALT, BASALT_H, BASALT_D = "#4a3220", "#8a6232", "#24160c"
GLOW_HOT, GLOW_MID, GLOW_EDGE = "#fff2a8", "#ffb02a", "#e8601c"
DUST, DUST_D = "#b89a6a", "#7a6444"


# ------------------------------------------------------------------ helpers


def half(bbox, body):
    """Effect art authored at full size and stored at half scale (strokes halve with it): Unity draws the sprite 2x,
    so its on-screen ink weight is the boss's, at a quarter of the texture memory. Only for soft effects (fire, dust)."""
    return tuple(v * FX_SCALE for v in bbox), f'<g transform="scale({FX_SCALE})">{body}</g>'


FX_SCALE = 0.5   # mirrors EnemyLook.BossFxScale


def _hash(i, seed):
    return ((i * 7919 + seed * 104729) % 97) / 96.0


def jag(poly, amp=10.0, step=22.0, seed=0, closed=True):
    """A polygon whose edges break into outward-pointing tufts / shards: fur, crusted hide, broken earth."""
    n = len(poly)
    area = sum(poly[i][0] * poly[(i + 1) % n][1] - poly[(i + 1) % n][0] * poly[i][1] for i in range(n))
    sgn = 1.0 if area > 0 else -1.0
    out = []
    edges = n if closed else n - 1
    for i in range(edges):
        (x0, y0), (x1, y1) = poly[i], poly[(i + 1) % n]
        d = math.hypot(x1 - x0, y1 - y0) or 1.0
        nx, ny = (y1 - y0) / d * -sgn, -(x1 - x0) / d * -sgn
        k = max(1, int(d / step))
        for j in range(k):
            t0, tm = j / k, (j + 0.5) / k
            out.append((x0 + (x1 - x0) * t0, y0 + (y1 - y0) * t0))
            a = amp * (0.55 + 0.75 * _hash(i * 31 + j, seed))
            lean = (x1 - x0) / d * amp * 0.35, (y1 - y0) / d * amp * 0.35
            out.append((x0 + (x1 - x0) * tm + nx * a + lean[0], y0 + (y1 - y0) * tm + ny * a + lean[1]))
    if not closed:
        out.append(poly[-1])
    return out


def fur_strokes(cx, cy, w, h, n, seed, op=0.7, wid=3.0):
    """Short V-shaped fur strokes scattered over an area (ink texture inside a fur mass)."""
    o = ""
    for i in range(n):
        x = cx + (w * (_hash(i, seed) - 0.5))
        y = cy + (h * (_hash(i + 50, seed) - 0.5))
        s = 10 + 8 * _hash(i + 99, seed)
        o += line(f"M{x - s * 0.6:.1f},{y - s:.1f} L{x:.1f},{y:.1f} L{x + s * 0.3:.1f},{y - s * 1.1:.1f}", wid, op)
    return o


def limb(length, w0, w1, bulge=0.0, lean=0.0):
    """A limb outline from its joint (0,0) to the next joint (0,length): width w0 -> w1, a muscle bulge."""
    h0, h1 = w0 / 2, w1 / 2
    m = length * 0.38
    return [(-h0, -h0 * 0.35), (0, -h0 * 0.6), (h0, -h0 * 0.35), (h0 + bulge, m), (h1 + lean, length), (h1 * 0.4 + lean, length + h1 * 0.35),
            (-h1 * 0.4 + lean, length + h1 * 0.35), (-h1 + lean, length), (-h0 - bulge * 0.6, m)]


def shade_right(length, w0, w1, op=0.4):
    return slab([(w0 * 0.12, -w0 * 0.3), (w0 / 2, -w0 * 0.2), (w0 / 2 + 2, length * 0.38), (w1 / 2, length), (w1 * 0.1, length)], op)


def claw(base, tip, w, col=CLAW):
    """A hooked dark claw from base to tip."""
    bx, by = base
    tx, ty = tip
    mx, my = (bx + tx) / 2 + (ty - by) * 0.18, (by + ty) / 2 - (tx - bx) * 0.18
    c = quad(base, (mx, my), tip, 6)
    return P(tapered(c, w, 1.2), col, 3) + f'<polygon points="{pts(tapered(c[:4], w * 0.3, 1))}" fill="{CLAW_H}" opacity="0.8"/>'


def glow(rx, ry, gid, cx=0, cy=0, col="#fff", op=0.9, soft=False):
    """Juice2 A13: a hard-edged, inked two-step glow (no radial gradient), same size, colour and strength as before.
    soft=True keeps the original radial gradient: only the Titan Lizard's throat and frill use it, because its design is
    kept untouched apart from the halo (a Studio Director call, see T4_HandOff.md)."""
    if not soft:
        return ge.stepped_glow(rx, ry, cx, cy, col, op, ink=2.5)
    return (f'<defs><radialGradient id="{gid}" cx="50%" cy="50%" r="50%"><stop offset="0" stop-color="{col}" stop-opacity="{op}"/>'
            f'<stop offset="0.5" stop-color="{col}" stop-opacity="{op * 0.45:.2f}"/><stop offset="1" stop-color="{col}" stop-opacity="0"/></radialGradient></defs>'
            f'<ellipse cx="{cx}" cy="{cy}" rx="{rx}" ry="{ry}" fill="url(#{gid})"/>')


def scales(x0, y0, x1, y1, r, seed, op=0.55):
    """Rows of small overlapping scale arcs (reptile hide texture)."""
    o = ""
    row = 0
    y = y0
    while y < y1:
        x = x0 + (r if row % 2 else 0)
        while x < x1:
            if _hash(int(x * 3 + y), seed) > 0.25:
                o += line(f"M{x - r:.1f},{y:.1f} Q{x:.1f},{y + r * 1.1:.1f} {x + r:.1f},{y:.1f}", 2.5, op)
            x += r * 2
        y += r * 1.3
        row += 1
    return o


def barnacle(cx, cy, r, seed):
    """A crusted barnacle cone: grey plates with a dark slit at the top (drawn on tinted hide, so light grey)."""
    k = 7
    p = [(cx + r * (1 if (i + seed) % 2 else 0.78) * math.cos(i / k * 2 * math.pi + seed), cy + r * 0.8 * (1 if (i + seed) % 2 else 0.78) * math.sin(i / k * 2 * math.pi + seed)) for i in range(k)]
    o = P(p, "#c8c6c0", 3)
    o += P(ell(cx, cy - r * 0.1, r * 0.45, r * 0.3, 8), "#7a7874", 2.5)
    o += f'<polygon points="{pts([(cx - r * 0.3, cy - r * 0.1), (cx + r * 0.3, cy - r * 0.15), (cx, cy + r * 0.05)])}" fill="{INK}"/>'
    o += line(f"M{cx - r * 0.9:.1f},{cy:.1f} L{cx - r * 0.4:.1f},{cy - r * 0.1:.1f} M{cx + r * 0.9:.1f},{cy + r * 0.1:.1f} L{cx + r * 0.45:.1f},{cy - r * 0.05:.1f}", 2, 0.8)
    return o


def scar(pts_, seed, w=5):
    """A long jagged scar: a dark gash with pale raised edges and stitch-like ticks."""
    d = "M" + " L".join(f"{x:.1f},{y:.1f}" for x, y in pts_)
    o = line(d, w + 6, 0.55, "#f4f2ee") + line(d, w, 0.9)
    for i in range(1, len(pts_) - 1):
        x, y = pts_[i]
        o += line(f"M{x - 7:.1f},{y - 6:.1f} L{x + 7:.1f},{y + 6:.1f}", 2.5, 0.8)
    return o


def shard(base_l, base_r, tip, col, hi, op_hi=0.85, sw=4.5):
    """An angular basalt prism (the Titan Lizard's dorsal plates): parallel flanks rising from the base, then a
    slanted, broken top cut to a point; the lit flank is lighter. Not a fin or a leaf: a column of volcanic glass."""
    (lx, ly), (rx, ry), (tx, ty) = base_l, base_r, tip
    sh_l = (lx + (tx - (lx + rx) / 2) * 0.62, ly + (ty - ly) * 0.62)          # left shoulder of the column
    sh_r = (rx + (tx - (lx + rx) / 2) * 0.48, ry + (ty - ry) * 0.48)          # the right shoulder lower: a slanted cut
    mid_b = ((lx + rx) / 2, (ly + ry) / 2)
    ridge = (mid_b[0] + (tx - mid_b[0]) * 0.7, mid_b[1] + (ty - mid_b[1]) * 0.7)
    o = P([base_l, sh_l, tip, sh_r, base_r], col, sw)
    o += f'<polygon points="{pts([mid_b, ridge, tip, sh_l, base_l])}" fill="{hi}" opacity="{op_hi}"/>'
    o += line(f"M{mid_b[0]:.1f},{mid_b[1]:.1f} L{ridge[0]:.1f},{ridge[1]:.1f} L{tip[0]:.1f},{tip[1]:.1f} M{ridge[0]:.1f},{ridge[1]:.1f} L{sh_r[0]:.1f},{sh_r[1]:.1f}", 2.5, 0.75)
    return o


# ================================================================== shared boss parts


add("boss_shadow", (-330, -64, 330, 64),
    f'<polygon points="{pts([(-310, -8), (-200, -46), (-40, -56), (190, -48), (316, -6), (200, 42), (0, 54), (-210, 40)])}" fill="#000" opacity="0.6"/>')


def impact():
    # The heavy attack's shockwave on the ground: a ring of thrown dust and broken earth around a cracked floor, drawn
    # as a ground-projected circle (radius 300 art units = 1.5 world at full size, stored at FX_SCALE; the clips scale
    # it to the attack's radius, 4-7x). Its strokes are thin (~2 art units) so that, scaled up, its ink matches the
    # bodies' SW = 7 on screen at the largest radius.
    rx, ry = 300, 193
    o = f'<ellipse cx="0" cy="0" rx="{rx}" ry="{ry}" fill="{DUST_D}" opacity="0.28"/>'
    ring_o = ell(0, 0, rx, ry, 40)
    ring_i = ell(0, 0, rx * 0.78, ry * 0.74, 40)
    o += f'<polygon points="{pts(jag(ring_o, 26, 30, 3))}" fill="{DUST}" opacity="0.75" stroke="{INK}" stroke-width="2"/>'
    o += P(ring_i, "#5a4630", 1.6, 'fill-opacity="0.9"')
    for i in range(14):   # cracks radiating from the centre
        a = i / 14 * 2 * math.pi + 0.2 * _hash(i, 5)
        r0, r1 = 20 + 30 * _hash(i, 9), 0.74 + 0.2 * _hash(i, 11)
        x0, y0 = r0 * math.cos(a), r0 * 0.64 * math.sin(a)
        xm, ym = rx * r1 * 0.55 * math.cos(a + 0.12), ry * r1 * 0.55 * math.sin(a + 0.12)
        x1, y1 = rx * r1 * math.cos(a), ry * r1 * math.sin(a)
        o += line(f"M{x0:.1f},{y0:.1f} L{xm:.1f},{ym:.1f} L{x1:.1f},{y1:.1f}", 2, 0.95)
    for i in range(10):   # thrown chunks of earth on the ring
        a = i / 10 * 2 * math.pi + 0.3
        cx, cy, r = rx * 0.9 * math.cos(a), ry * 0.9 * math.sin(a), 16 + 8 * _hash(i, 3)
        chunk = [(cx + r * (1 if (k + i) % 3 else 0.6) * math.cos(k / 6 * 2 * math.pi + i), cy + r * 0.7 * math.sin(k / 6 * 2 * math.pi + i)) for k in range(6)]
        o += P(chunk, EARTH if i % 2 else EARTH_D, 1.6) + f'<polygon points="{pts(chunk[:3] + [(cx, cy)])}" fill="{EARTH_L}" opacity="0.7"/>'
    return o


# The canvas hugs the ring (its jagged edge never passes rx = 300, the stroke adds 1): the sprite's bounds are the
# shockwave's reach, so at the burst peak its half-width is the heavy attack's radius (EnemyLook.ImpactSpriteRadius,
# LEV-71 D1 / D17a: tested within 15 %).
add("boss_impact", *half((-306, -200, 306, 200), impact()))


# Stunned (LEV-71 D2): the cue that says "hit it now" in every facing. A ring of cartoon stars orbits above the head
# (EnemyLook "StunFx" / "StunStar1..4", fixed colours), and dazed eyes - a dark shut socket with a pale spiral - cover
# the boss's eyes ("StunEyes" / "StunEye1..8": boss_stun_eye on the humanoid heads, boss_stun_eye_beast on the beast's
# eight). Both rest hidden (scale 0) and are scaled in by the Stunned clips only.
STUN_GOLD, STUN_GOLD_H, STUN_SOCKET, STUN_SPIRAL = "#ffd54a", "#fff4b8", "#221a14", "#f4ead0"


def stun_star():
    outer, inner = 30, 13
    star = [((outer if i % 2 == 0 else inner) * math.sin(i * math.pi / 5), -(outer if i % 2 == 0 else inner) * math.cos(i * math.pi / 5)) for i in range(10)]
    o = P(star, STUN_GOLD, 4.5)
    o += f'<polygon points="{pts([star[9], star[0], star[1], (0, 0)])}" fill="{STUN_GOLD_H}" opacity="0.85"/>'
    return o + slab([(0, 0), star[3], star[4], star[5]], 0.3, False)


def spiral(r, turns, w, col):
    n = int(turns * 24)
    p = [(r * k / n * math.cos(k / n * turns * 2 * math.pi), r * k / n * math.sin(k / n * turns * 2 * math.pi) * 0.8) for k in range(1, n + 1)]
    d = "M0,0 L" + " L".join(f"{x:.1f},{y:.1f}" for x, y in p)
    return line(d, w + 3, 1.0) + line(d, w, 1.0, col)


def stun_eye(rx, ry, sw):
    o = P(ell(0, 0, rx, ry, 24), STUN_SOCKET, sw)
    o += spiral(min(rx, ry / 0.8) * 0.72, 2.2, sw * 0.6, STUN_SPIRAL)
    return o + line(f"M{-rx * 1.05:.1f},{-ry * 0.55:.1f} Q0,{-ry * 1.45:.1f} {rx * 1.05:.1f},{-ry * 0.55:.1f}", sw, 0.9)   # drooping lid


add("boss_stun_star", (-36, -36, 36, 32), stun_star())
add("boss_stun_eye", (-32, -28, 32, 24), stun_eye(26, 18, 4))
add("boss_stun_eye_beast", (-38, -40, 38, 34), stun_eye(30, 28, 6))


# Glowing eyes (white base, tinted by the eye colour): the werewolf's and the lizard's slit, Bigfoot's small eyes.
add("boss_eye_glow", (-34, -24, 34, 24),
    glow(32, 22, "beg") + P([(-20, 2), (-8, -9), (12, -8), (22, -1), (8, 7), (-10, 6)], WHITE, 2.5)
    + f'<polygon points="{pts([(-2, -7), (2, -7), (2.5, 6), (-2.5, 6)])}" fill="{INK}" opacity="0.85"/>')
add("boss_eye_glow_side", (-24, -20, 24, 20),
    glow(22, 18, "begs") + P([(-10, 1), (-2, -7), (12, -4), (14, 1), (4, 6), (-8, 5)], WHITE, 2.5)
    + f'<polygon points="{pts([(2, -6), (5, -6), (5, 5), (2, 5)])}" fill="{INK}" opacity="0.85"/>')
add("boss_eye_small", (-16, -14, 16, 14),
    glow(15, 13, "bes", op=0.7) + f'<circle cx="0" cy="0" r="6" fill="{WHITE}" stroke="{INK}" stroke-width="2.5"/><circle cx="0.5" cy="0.5" r="2.4" fill="{INK}"/>'
    + '<rect x="-3" y="-4" width="2.4" height="2.4" fill="#fff"/>')
add("boss_eye_slit", (-30, -20, 30, 20),
    glow(28, 18, "bsl", soft=True) + P([(-22, 0), (-10, -10), (10, -10), (22, 0), (10, 9), (-10, 9)], WHITE, 3)
    + f'<polygon points="{pts([(-1.6, -9), (1.6, -9), (2.2, 0), (1.6, 8), (-1.6, 8), (-2.2, 0)])}" fill="{INK}"/>'
    + line("M-24,-6 L-8,-14 L12,-13 L24,-5", 5))                                                   # heavy lid
add("boss_eye_slit_side", (-22, -18, 22, 18),
    glow(20, 16, "bsls", soft=True) + P([(-12, 0), (-4, -8), (10, -6), (14, 0), (6, 7), (-8, 6)], WHITE, 3)
    + f'<polygon points="{pts([(2, -7), (4.6, -7), (5, 6), (2, 6)])}" fill="{INK}"/>' + line("M-14,-5 L-2,-12 L14,-9", 5))


# ================================================================== Colossal Tentacle Beast (boss_beast)
# The tentacle beast grown huge: the same rig as the regular beast (8 x 3-segment tentacles: 4 legs carry it, 4 arms
# strike) on a layout ~2.7x larger. The hide is tinted from the beast palette; barnacles and scars are drawn into it.

# A lumpy, lopsided sack of hide, wider and heavier at the bottom.
BOSS_BEAST_BODY = [(-252, -20), (-284, -130), (-272, -262), (-242, -380), (-198, -470), (-150, -540), (-72, -602), (10, -626), (96, -598),
                   (170, -532), (222, -442), (258, -322), (278, -190), (264, -60), (222, 10), (110, 34), (0, 40), (-130, 30)]
BOSS_TENTACLE = {"a": (130, 70, 50), "b": (118, 50, 32), "c": (104, 32, 4)}   # segment: length, root width, end width


def boss_beast_crown(side=False):
    o = ""
    for i, (x, h) in enumerate(((-120, 40), (-70, 64), (-20, 78), (30, 70), (80, 52), (128, 34))):
        if side and x > 60:
            continue
        top = -606 - (628 - 606) * (1 - abs(x) / 160) if not side else -600 - 30 * (1 - abs(x + 30) / 150)
        o += P([(x - 22, top + 14), (x + 4, top - h), (x + 24, top + 14)], WHITE, 5)
        o += slab([(x + 2, top - h + 6), (x + 24, top + 14), (x + 8, top + 14)], 0.4, False)
    return o


def boss_beast_body(view):
    body = BOSS_BEAST_BODY if view != "side" else [(-206, -24), (-240, -150), (-236, -300), (-200, -440), (-140, -544), (-60, -612), (24, -626),
                                                   (110, -586), (178, -500), (220, -380), (232, -240), (214, -110), (170, -10), (70, 30), (-90, 26)]
    o = boss_beast_crown(view == "side") if view != "back" else ""
    o += P(jag(body, 9, 40, 7), WHITE, 7)
    o += slab([(40, -620), (164, -528), (218, -420), (252, -282), (256, -140), (232, -26), (128, 22), (80, 24), (150, -150), (130, -380), (90, -540)], 0.4)
    o += f'<polygon points="{pts(body)}" fill="url(#stip)" opacity="0.18"/>'
    # flesh folds and heavy wrinkles
    o += line("M-200,-90 Q-120,-40 -40,-84 M30,-70 Q120,-30 200,-80 M-220,-250 Q-170,-200 -120,-240 M120,-260 Q170,-206 222,-250", 4, 0.6)
    if view != "back":   # heavy folds of flesh under the eye cluster
        o += line("M-200,-330 Q-150,-300 -96,-334 M96,-336 Q150,-302 204,-334", 6, 0.8)
    if view == "back":
        for k in range(8):   # a ridge of bony knobs down the spine
            y = -590 + k * 74
            o += P([(-26, y + 22), (-14, y - 14), (4, y - 30), (24, y - 8), (28, y + 22)], WHITE, 5) + slab([(4, y - 30), (24, y - 8), (28, y + 22), (8, y + 22)], 0.4, False)
        o += scar([(-150, -470), (-110, -420), (-130, -360), (-90, -300)], 1) + scar([(110, -200), (150, -150), (130, -90)], 2)
        bar = ((-180, -200, 26), (-200, -150, 18), (170, -360, 24), (196, -310, 16), (60, -480, 20), (-60, -120, 22))
    elif view == "side":
        o += scar([(-150, -420), (-110, -360), (-140, -300), (-100, -230)], 3)
        bar = ((-190, -220, 28), (-210, -170, 20), (-170, -480, 22), (120, -520, 18), (-60, -580, 20))
    else:
        o += scar([(-190, -330), (-150, -300), (-160, -250), (-120, -210)], 1) + scar([(150, -470), (190, -420), (176, -360)], 2)
        o += scar([(60, -110), (100, -80), (90, -40)], 4, 4)
        bar = ((-200, -170, 28), (-226, -120, 20), (-176, -120, 16), (200, -320, 26), (222, -270, 18), (-110, -520, 22), (130, -560, 18), (-40, -40, 18))
    for x, y, r in bar:
        o += barnacle(x, y, r, int(x + y) % 5)
    return o


for _v in ("", "_side", "_back"):
    add(f"boss_beast_body{_v}", (-290, -720, 290, 52), boss_beast_body(_v[1:] or "front"))


def boss_tentacle_seg(length, w0, w1, tip=False, crust=0):
    """One segment of a colossal tentacle, joint (0,0) to the next joint (0,length) (LEV-71 D13: organic, not jointed
    metal). The centre line bows gently toward the back (+x) and leaves / meets its joints ~10 deg off the bone, so the
    rest pose's turns toward the underside (BOSS_TENTACLE_REST) join the segments into one smooth curl; the width
    swells a little mid-segment and tapers; the tip hooks toward the underside. Suckers are pale cups along the -x
    underside only (EnemyLook.BossTentacleSuckersFlipped mirrors the segments whose curl turns the other way); the back
    carries a light hatched shadow, soft creases and (thick segments) barnacles. White base art, tinted in Unity."""
    end = length + (24 if tip else 0)
    ctrl = (length * 0.09, end * 0.5)                      # ~10 deg off the bone at both joints
    c = quad((0, 0), ctrl, (-length * 0.2 if tip else 0.0, end), 16)
    n = len(c)

    def width(i):
        t = i / (n - 1)
        if tip:
            return w0 + (3.0 - w0) * t ** 0.85
        return (w0 + (w1 - w0) * t) * (1 + 0.07 * math.sin(math.pi * t))

    under, back, nrm, arc = [], [], [], [0.0]
    for i, (x, y) in enumerate(c):
        a, b = c[max(i - 1, 0)], c[min(i + 1, n - 1)]
        dx, dy = b[0] - a[0], b[1] - a[1]
        d = math.hypot(dx, dy) or 1.0
        nx, ny = -dy / d, dx / d                           # toward the underside (-x while the segment runs down)
        h = width(i) / 2
        nrm.append((nx, ny))
        under.append((x + nx * h, y + ny * h))
        back.append((x - nx * h, y - ny * h))
        if i:
            arc.append(arc[-1] + math.hypot(x - c[i - 1][0], y - c[i - 1][1]))

    def at(f, i):   # a point across the width at index i: f = +1 underside edge, -1 back edge
        (x, y), (nx, ny), h = c[i], nrm[i], width(i) / 2
        return x + nx * h * f, y + ny * h * f

    o = P(under + back[::-1], WHITE, 7)
    o += slab([at(-0.08, i) for i in range(n)] + back[::-1], 0.22)          # light hatched shadow on the back half
    o += line("M" + " L".join(f"{x:.1f},{y:.1f}" for x, y in (at(-0.4, i) for i in range(n))), 2.5, 0.3)   # soft back ridge
    for k in range(1, int(end / 34) + 1):                                   # fleshy creases across the back
        i = min(n - 2, int(k * 34 / end * (n - 1)))
        (nx, ny), h = nrm[i], width(i) / 2
        if h < 6:
            break
        tx, ty = ny, -nx
        p1, p2 = at(-0.15, i), at(-0.85, i)
        o += line(f"M{p1[0]:.1f},{p1[1]:.1f} Q{(p1[0] + p2[0]) / 2 + tx * h * 0.25:.1f},{(p1[1] + p2[1]) / 2 + ty * h * 0.25:.1f} "
                  f"{p2[0] + tx * h * 0.12:.1f},{p2[1] + ty * h * 0.12:.1f}", 2.5, 0.4)
    pos, i = width(0) * 0.32, 0                                             # suckers: pale cups on the underside only
    while pos < arc[-1] - 4:
        while i < n - 1 and arc[i] < pos:
            i += 1
        h = width(i) / 2
        if h < 8:       # no pin-head suckers near the tip
            break
        r = h * 0.36
        cx, cy = at(0.7, i)
        nx, ny = nrm[i]
        ang = math.degrees(math.atan2(-nx, ny))                             # along the tangent
        o += (f'<g transform="translate({cx:.1f},{cy:.1f}) rotate({ang:.1f})">'
              f'<ellipse cx="0" cy="0" rx="{r:.1f}" ry="{r * 0.78:.1f}" fill="#f6efe9" stroke="{INK}" stroke-width="2.2"/>'
              f'<ellipse cx="{-r * 0.08:.1f}" cy="0" rx="{r * 0.5:.1f}" ry="{r * 0.36:.1f}" fill="#b4a8a2" opacity="0.55"/></g>')
        pos += r * 2.4
    for k in range(crust):                                                  # barnacle crust on the back of the thick segments
        i = min(n - 1, int((22 + k * 40) / end * (n - 1)))
        bx, by = at(-0.38, i)
        o += barnacle(bx, by, 11 - k * 2, k)
    return o


for _k, (_l, _w0, _w1) in BOSS_TENTACLE.items():
    add(f"boss_tentacle_{_k}", (-_w0 / 2 - 22, -_w0 / 2 - 8, _w0 / 2 + 22, _l + 30), boss_tentacle_seg(_l, _w0, _w1, _k == "c", 2 if _k == "a" else 0))


add("boss_beast_eye", (-34, -34, 34, 34),
    f'<circle cx="0" cy="0" r="25" fill="{WHITE}" stroke="{INK}" stroke-width="6"/>'
    + f'<polygon points="{pts([(-3.5, -20), (3.5, -20), (4.5, 20), (-4.5, 20)])}" fill="{INK}"/>'
    + '<rect x="7" y="-14" width="6" height="6" fill="#fff"/>'
    + f'<path d="M-28,-14 Q0,-36 28,-14" fill="none" stroke="{INK}" stroke-width="7"/>'
    + f'<path d="M-24,18 Q0,30 24,18" fill="none" stroke="{INK}" stroke-width="4" opacity="0.8"/>')


def boss_beast_mouth():
    o = P(jag([(-62, 0), (-36, -26), (0, -32), (36, -26), (62, 0), (36, 26), (0, 32), (-36, 26)], 5, 20, 2), "#3a0a10", 6)
    for i in range(9):
        x = -48 + i * 12
        o += P([(x - 5, -24), (x + 5, -24), (x, -4)], IVORY, 2)
        o += P([(x + 1, 24), (x + 11, 24), (x + 6, 5)], IVORY, 2)
    return o + f'<polygon points="{pts([(-24, 2), (24, 2), (14, 16), (-14, 16)])}" fill="#7a1a2a" opacity="0.85"/>'


add("boss_beast_mouth", (-74, -44, 74, 44), boss_beast_mouth())


# Layout (art units, y down; child joint relative to parent). The tentacle roots are the regular beast's, ~2.75x.
BOSS_BEAST_LAYOUT = {
    "Hips": (0, -310), "Torso": (0, 0), "Neck": (0, -600), "Head": (0, -40),
    "TLegA_L": (-150, -10), "TLegB_L": (-56, 8), "TLegB_R": (56, 8), "TLegA_R": (150, -10),
    "TArmA_L": (-184, -396), "TArmB_L": (-218, -236), "TArmB_R": (218, -236), "TArmA_R": (184, -396),
    "Impact": (0, 0),
    "limbScale": 1.0, "limbWidth": 1.0, "headScale": 1.0, "torso": "boss_beast_body",
}
BOSS_TENTACLE_SEGS = {"1": (0, 0), "2": (0, BOSS_TENTACLE["a"][0]), "3": (0, BOSS_TENTACLE["b"][0])}
# Rest angles of the boss's tentacles (z degrees per segment; mirrors EnemyLook.BossTentacleRest): the legs splay a
# little wider than the regular beast's; the upper arms rear up and curl their tips in over the body, the lower arms
# reach out and hook upward, so the colossus looks poised to strike even when it idles.
# LEV-71 D5: the leg tips plant on the ground line instead of curling down through it. The outer legs' tips are
# flattened 10 deg; the inner legs splay out (they hung almost straight down, 1.84 units of tentacle under a 1.51-unit
# root). Forward kinematics on this layout, facing the camera, lowest corner of the drawn segment rects (the drawn
# tip): Idle -0.27 (-0.14), was -0.43 (-0.32); Stunned -0.18 (-0.01); HeavyCharge +0.19 (+0.35); Death +0.21.
BOSS_TENTACLE_REST = {"TLegA_L": (-48, 22, 14), "TLegB_L": (-38, 6, 8), "TLegB_R": (38, -6, -8), "TLegA_R": (48, -22, -14),
                      "TArmA_L": (-122, -26, -28), "TArmB_L": (-82, -20, -32), "TArmB_R": (82, 20, 32), "TArmA_R": (122, 26, 28)}
# Eye and mouth sockets on the body (relative to the Torso joint); the first N are used.
BOSS_BEAST_EYES = [(-64, -470), (66, -474), (-150, -392), (148, -398), (0, -560), (-104, -548), (104, -542), (0, -400)]
BOSS_BEAST_MOUTHS = [(0, -250), (-140, -150), (142, -156), (4, -86)]


# ================================================================== Colossal Worm (boss_worm)
# The giant worm grown huge: 9 ring segments (WormSeg_1..9) on the worm's bone chain, a head whose maw has four rings of
# teeth and two hooked tusks (the jaws), a breaching body hump, and a wide crater of broken earth around its base.

BOSS_WORM_STEP = 80
BOSS_WORM_SEG = {"a": 300, "b": 262, "c": 224}   # ring widths, base to neck


def boss_worm_seg(w):
    h = w / 2
    s = BOSS_WORM_STEP
    bottom = arc_through((h, -4), 18, (-h, -4), 10)
    top = arc_through((-h + 10, -s - 10), -s + 6, (h - 10, -s - 10), 10)
    poly = bottom + [(-h - 8, -s * 0.48)] + top + [(h + 8, -s * 0.48)]
    o = P(poly, WHITE, 7)
    o += slab([(h * 0.35, -s - 4), (h - 10, -s - 10), (h + 8, -s * 0.48), (h, -4), (h * 0.4, 12)], 0.4)
    o += line("M" + " L".join(f"{x:.1f},{y:.1f}" for x, y in arc_through((-h + 12, -s * 0.66), -s * 0.52, (h - 12, -s * 0.66), 10)), 4.5, 0.75)
    for i, x in enumerate((-0.7, -0.45, -0.18, 0.1, 0.38, 0.62)):
        o += line(f"M{x * h:.1f},{4 - i % 2 * 4} L{x * h + 4:.1f},-22", 3, 0.55)          # wrinkles
    o += scar([(-h * 0.5, -s * 0.3), (-h * 0.25, -s * 0.42), (-h * 0.05, -s * 0.28)], 2, 4) if w == BOSS_WORM_SEG["b"] else ""
    o += f'<polygon points="{pts([(h * 0.4, -s), (h + 4, -s * 0.48), (h * 0.5, 8)])}" fill="url(#stip)" opacity="0.35"/>'
    return o


for _k, _w in BOSS_WORM_SEG.items():
    add(f"boss_worm_seg_{_k}", (-_w / 2 - 20, -BOSS_WORM_STEP - 26, _w / 2 + 20, 34), boss_worm_seg(_w))

BOSS_WORM_MOUTH = (0, -210)        # front maw centre
BOSS_WORM_MOUTH_SIDE = (150, -214)  # side maw centre (edge-on)


def boss_worm_head(view):
    cx, cy = BOSS_WORM_MOUTH
    if view == "side":
        mx, my = BOSS_WORM_MOUTH_SIDE
        back = [(150 * math.cos(math.radians(a)), -205 + 205 * math.sin(math.radians(a))) for a in range(100, 271, 12)]
        shape = back + [(60, -408), (116, -380), (150, -330), (164, -260), (162, -170), (140, -90), (100, -30), (60, -6)]
        o = P(jag(shape, 6, 46, 3), WHITE, 7)
        o += slab(back[:9] + [(-60, -250), (-50, -100)], 0.38)
        o += line("M-110,-330 Q-170,-210 -116,-70 M-14,-380 Q-80,-220 -20,-40", 4.5, 0.6)
        o += P([(mx - 26, my - 150), (mx + 20, my - 136), (mx + 34, my), (mx + 20, my + 136), (mx - 26, my + 150), (mx - 12, my)], WHITE, 7)  # maw rim
        return o + scar([(-60, -320), (-30, -280), (-50, -240)], 4)
    dome = ell(0, -205, 172, 205, 30, math.pi / 30)
    o = P(jag(dome, 6, 46, 9), WHITE, 7.5)
    o += slab([(30, -404), (110, -380), (160, -300), (174, -200), (150, -90), (90, -16), (52, -14), (110, -150), (96, -330)], 0.38)
    if view == "back":
        for y in (-350, -260, -160, -70):
            o += line(f"M-150,{y} Q0,{y + 44} 150,{y}", 5, 0.7)
        return o + scar([(-80, -300), (-40, -250), (-70, -190)], 6) + f'<polygon points="{pts(dome)}" fill="url(#stip)" opacity="0.18"/>'
    lip = ell(cx, cy, 150, 144, 32)
    o += P(lip, WHITE, 7) + slab(ell(cx + 20, cy + 12, 124, 118, 14, -0.6)[:8], 0.3, False)
    for i in range(28):   # radial sucker folds round the lip
        a = i / 28 * 2 * math.pi
        o += line(f"M{cx + 128 * math.cos(a):.1f},{cy + 122 * math.sin(a):.1f} L{cx + 148 * math.cos(a):.1f},{cy + 142 * math.sin(a):.1f}", 3.5, 0.8)
    o += line("M-150,-360 Q0,-430 150,-360 M-160,-60 Q0,10 160,-60", 4.5, 0.6)
    return o + f'<polygon points="{pts(dome)}" fill="url(#stip)" opacity="0.18"/>'


def boss_worm_maw(view):
    if view == "side":
        mx, my = BOSS_WORM_MOUTH_SIDE
        r = 140
        o = P([(mx - 10, my - r), (mx + 24, my - r + 14), (mx + 34, my), (mx + 24, my + r - 14), (mx - 10, my + r), (mx + 2, my)], THROAT, 5)
        for row, (dx, n, ln) in enumerate(((18, 11, 38), (2, 9, 26))):   # two rows of fangs fringing the opening, pointing forward
            for i in range(n):
                y = my - r + 18 + i * (2 * r - 36) / (n - 1)
                o += P([(mx + dx, y - 9), (mx + dx + ln, y + (3 if y > my else -3)), (mx + dx, y + 9)], FANG, 2.5)
        return o
    cx, cy = BOSS_WORM_MOUTH
    o = P(ell(cx, cy, 136, 130, 32), THROAT, 6)
    for k, (rx, n, depth, w) in enumerate(((134, 26, 30, 20), (106, 22, 26, 17), (80, 18, 22, 14), (55, 13, 17, 11))):
        o += teeth_ring(cx, cy, rx, rx * 0.96, n, depth, w, a0=0.13 * k)
    return o + P(ell(cx, cy, 26, 24, 14), THROAT_D, 4)


def boss_worm_tusk(view):
    # A hooked tusk (the jaw), hinge at (0,0) beside the maw. Front: rises and hooks in over the maw (+x is inward for
    # the left jaw; the right one is mirrored). Side: projects forward from the upper / lower rim of the maw.
    c = [(0, 0), (-28, -70), (-20, -150), (20, -214), (78, -238)] if view == "front" else [(0, 0), (70, -24), (140, -12), (190, 24), (206, 70)]
    o = P(tapered(c, 54, 6), IVORY, 6)
    o += f'<polygon points="{pts(tapered(c[:4], 18, 4))}" fill="{IVORY_D}" opacity="0.7"/>'
    for i in range(1, 4):
        x, y = c[i]
        o += line(f"M{x - 12:.1f},{y + 6:.1f} L{x + 12:.1f},{y - 6:.1f}", 3, 0.7)
    return o


for _v in ("", "_side", "_back"):
    add(f"boss_worm_head{_v}", (-200, -444, 200, 30) if _v != "_side" else (-174, -440, 210, 22), boss_worm_head(_v[1:] or "front"))
add("boss_worm_maw", (-158, -360, 158, -58), boss_worm_maw("front"))
add("boss_worm_maw_side", (120, -376, 230, -52), boss_worm_maw("side"))
add("boss_worm_jaw", (-70, -262, 110, 36), boss_worm_tusk("front"))
add("boss_worm_jaw_side", (-34, -60, 236, 104), boss_worm_tusk("side"))


def boss_worm_tail():
    c = arc_through((-120, 0), -126, (120, 0), 14)
    o = P(tapered(c, 96, 84), WHITE, 7)
    o += f'<polygon points="{pts(tapered(c[7:], 56, 84))}" fill="#000" opacity="0.32"/>'
    for i in range(2, 13, 2):
        (x0, y0), (x1, y1) = c[i - 1], c[i + 1]
        nx, ny = -(y1 - y0), x1 - x0
        d = math.hypot(nx, ny) or 1
        x, y = c[i]
        o += line(f"M{x + nx / d * 44:.1f},{y + ny / d * 44:.1f} L{x - nx / d * 44:.1f},{y - ny / d * 44:.1f}", 4, 0.7)
    return o


add("boss_worm_tail", (-186, -196, 186, 52), boss_worm_tail())


def boss_worm_tail_dirt():
    o = ""
    for sx in (-1, 1):
        o += P([(sx * 176, 14), (sx * 160, -16), (sx * 130, -38), (sx * 92, -28), (sx * 70, 0), (sx * 82, 22)], EARTH, 6)
        o += clod(sx * 128, -26, 18, 1 + sx) + clod(sx * 162, 4, 13, 3) + clod(sx * 84, 10, 13, 2)
    return o


add("boss_worm_tail_dirt", (-196, -62, 196, 40), boss_worm_tail_dirt())


def boss_worm_crater():
    # The broken-earth lip in front of the worm: a wide arc of upturned slabs, boulders and cracks (fixed colours).
    rim = arc_through((-404, -6), 70, (404, -6), 20)
    o = P(jag([(-420, -18)] + rim + [(420, -18), (360, -50), (240, -30), (120, -20), (0, -16), (-120, -20), (-240, -30), (-360, -50)], 10, 40, 4), EARTH, 7)
    o += slab([(40, -16), (240, -30), (360, -50), (420, -18), (330, 40), (150, 60)], 0.4)
    for x, y, h, w in ((-330, -40, 70, 60), (-200, -24, 92, 70), (-60, -14, 64, 54), (90, -18, 84, 64), (240, -28, 96, 72), (360, -46, 66, 54)):
        o += P([(x - w / 2, y + 6), (x - w * 0.2, y - h), (x + w * 0.35, y - h * 0.8), (x + w / 2, y + 4)], EARTH_D if int(x) % 3 else EARTH, 6)   # upturned slabs
        o += f'<polygon points="{pts([(x - w * 0.2, y - h), (x + w * 0.35, y - h * 0.8), (x + w * 0.1, y)])}" fill="{EARTH_L}" opacity="0.6"/>'
    for x, y, r, s in ((-380, 10, 22, 1), (-260, 30, 28, 2), (-120, 44, 22, 3), (20, 50, 26, 4), (170, 40, 24, 5), (300, 24, 28, 6), (400, 0, 18, 7)):
        o += clod(x, y, r, s, EARTH_D if s % 3 == 0 else EARTH)
    o += line("M-300,52 L-280,30 L-262,46 M-60,66 L-40,46 M120,62 L144,40 L160,56 M280,48 L300,30", 4, 0.85)
    return o


def boss_worm_crater_back():
    o = P(ell(0, 0, 380, 96, 36), HOLE, 7)
    o += f'<polygon points="{pts(ell(0, 10, 300, 60, 24))}" fill="#000" opacity="0.5"/>'
    far = [(-410, 0), (-380, -50), (-260, -90), (-110, -112), (60, -114), (220, -96), (360, -60), (410, 0), (300, -30), (120, -50), (-120, -50), (-300, -30)]
    o += P(jag(far, 9, 40, 8), EARTH_D, 6)
    for x, y, r, s in ((-300, -64, 26, 2), (-150, -92, 30, 4), (20, -100, 26, 5), (180, -86, 28, 1), (320, -52, 22, 3)):
        o += clod(x, y, r, s, EARTH)
    return o


add("boss_worm_crater", (-450, -136, 450, 110), boss_worm_crater())
add("boss_worm_crater_back", (-450, -152, 450, 120), boss_worm_crater_back())

BOSS_WORM_LAYOUT = dict(
    {"Hips": (0, -40), "Torso": (0, 0), "Neck": (0, -300), "Head": (0, -40), "WormSeg_1": (0, 0), "WormHead": (0, -BOSS_WORM_STEP),
     "WormTail": (0, 0), "WormMound": (0, 0), "Impact": (0, 0)},
    **{f"WormSeg_{k}": (0, -BOSS_WORM_STEP) for k in range(2, 10)},
    limbScale=1.0, limbWidth=1.0, headScale=1.0, torso="boss_worm_seg_a")


# ================================================================== Giant Werewolf (boss_werewolf)
# Hunched over on digitigrade legs, long clawed arms hanging to its knees, a wolf head with a long snout and fangs,
# ragged fur in jagged ink tufts, glowing eyes, and the scraps of the clothes it burst out of (torn denim shorts, a
# shredded flannel shirt). Fur is tinted (EnemySkinColor.WerewolfFur); claws, fangs and clothes keep their colours.

def ww_torso(view):
    if view == "side":
        # hunched profile: a high hump of fur over the shoulders, the chest thrust forward, a tucked belly
        body = [(-70, 6), (-100, -60), (-130, -170), (-146, -280), (-126, -380), (-60, -436), (20, -420), (78, -380), (120, -320), (160, -250),
                (170, -170), (136, -100), (90, -50), (70, 6)]
        o = P(jag(body, 16, 30, 11), WHITE, 7)
        o += slab([(-132, -280), (-108, -370), (-50, -424), (-60, -300), (-80, -150), (-70, 6), (-104, -60), (-126, -170)], 0.4)
        o += fur_strokes(-60, -300, 90, 160, 10, 3) + fur_strokes(70, -220, 80, 140, 8, 4)
        o += line("M120,-240 Q86,-200 112,-150 M100,-150 Q70,-120 88,-80", 4, 0.6)                  # chest fur
        return o
    shw = 214
    body = [(-84, 6), (-96, -80), (-150, -200), (-shw, -282), (-204, -330), (-140, -380), (-84, -420), (0, -396), (84, -420), (140, -380),
            (204, -330), (shw, -282), (150, -200), (96, -80), (84, 6)]
    o = P(jag(body, 18, 28, 5 if view == "front" else 8), WHITE, 7)
    o += slab([(10, -400), (84, -420), (140, -380), (204, -330), (shw, -282), (150, -200), (96, -80), (84, 6), (40, 6), (90, -160), (60, -300)], 0.4)
    if view == "back":
        o += line("M0,-380 L0,-20", 4, 0.6) + fur_strokes(0, -240, 300, 300, 22, 9)
        o += line("M-130,-300 Q-70,-240 -30,-300 M130,-300 Q70,-240 30,-300", 4, 0.6)            # shoulder blades
        return o
    o += fur_strokes(-90, -260, 120, 160, 10, 1) + fur_strokes(110, -240, 90, 140, 8, 2)
    o += line("M-80,-300 Q-40,-250 0,-290 Q40,-250 80,-300", 5, 0.75)                               # pectoral ridge
    o += line("M-40,-200 L-34,-120 M40,-200 L34,-120 M-46,-160 L46,-160 M-40,-110 L40,-110", 3.5, 0.6)   # gaunt ribs / abs
    o += P(jag([(-46, -300), (0, -250), (46, -300), (30, -200), (0, -180), (-30, -200)], 10, 20, 3), WHITE, 4)   # chest ruff
    return o


for _v in ("", "_side", "_back"):
    add(f"boss_werewolf_torso{_v}", (-230, -450, 230, 40) if _v != "_side" else (-170, -460, 200, 40), ww_torso(_v[1:] or "front"))


def ww_rags(view):
    # A shredded flannel shirt clinging to the left shoulder and a strip across the chest (fixed colours).
    plaid = lambda poly: f'<polygon points="{pts(poly)}" fill="url(#stip)" opacity="0.15"/>'
    if view == "side":
        rag = [(-100, -360), (-40, -380), (40, -360), (50, -300), (20, -280), (0, -230), (-30, -270), (-60, -220), (-90, -280)]
    elif view == "back":
        rag = [(-180, -330), (-90, -370), (20, -360), (40, -300), (10, -250), (-20, -200), (-60, -240), (-100, -180), (-140, -250), (-176, -230)]
    else:
        rag = [(-182, -330), (-110, -372), (-40, -340), (-20, -280), (-50, -240), (-70, -180), (-100, -230), (-130, -160), (-160, -240), (-186, -220)]
    o = P(jag(rag, 8, 26, 4, False) + [rag[-1]], FLANNEL, 6)
    o += line(" ".join(f"M{x:.0f},{rag[0][1] + 4} L{x + 30:.0f},{rag[0][1] + 150}" for x in range(int(rag[0][0]) + 20, int(rag[3][0]), 34)), 4, 0.7, FLANNEL_D)
    o += plaid(rag)
    if view != "side":
        strip = [(-60, -230), (60, -270), (80, -244), (-40, -200)] if view == "front" else [(-40, -270), (80, -240), (70, -214), (-50, -244)]
        o += P(strip, FLANNEL, 5) + line(f"M{strip[0][0] + 20},{strip[0][1]} L{strip[0][0] + 26},{strip[0][1] + 30}", 3, 0.7, FLANNEL_D)
    return o


for _v in ("", "_side", "_back"):
    add(f"boss_werewolf_rags{_v}", (-230, -420, 130, -130) if _v != "_side" else (-140, -420, 90, -180), ww_rags(_v[1:] or "front"))


def ww_shorts():
    o = P([(-112, -28), (112, -28), (120, 30), (126, 92), (100, 80), (84, 104), (60, 84), (20, 40), (0, 30), (-20, 40), (-60, 84), (-84, 104), (-100, 80), (-126, 92), (-120, 30)], DENIM, 7)
    o += P([(-114, -40), (114, -40), (114, -18), (-114, -18)], DENIM_D, 5)                                   # waistband
    o += slab([(30, -28), (112, -28), (120, 30), (126, 92), (100, 80), (84, 104), (60, 84), (40, 30)], 0.38)
    o += line("M0,-18 L0,28 M-80,-10 L-60,60 M78,-6 L64,56", 3, 0.75, "#c8822a")                             # stitching
    o += line("M-110,84 L-96,70 L-84,96 L-70,74 M70,74 L84,96 L96,70 L110,84", 3.5, 0.9, "#c8c0a8")          # frayed threads
    return o + ge.rip(-60, 30, 12, 0.7) + ge.rip(70, 12, 10, 1.9)


add("boss_werewolf_hips", (-140, -56, 140, 122), ww_shorts())


def furry_limb(length, w0, w1, seed, bulge=8, tuft_at=None, op=0.4):
    poly = limb(length, w0, w1, bulge)
    o = P(jag(poly, 12, 26, seed), WHITE, 7) + shade_right(length, w0, w1, op)
    o += fur_strokes(-w0 * 0.1, length * 0.45, w0 * 0.6, length * 0.7, max(3, int(length / 45)), seed)
    if tuft_at is not None:   # a ragged tuft sticking out at the elbow / heel
        y = length * tuft_at
        o += P([(-w1 / 2, y - 20), (-w1 / 2 - 34, y + 6), (-w1 / 2 - 16, y + 4), (-w1 / 2 - 26, y + 26), (-w1 / 2 + 4, y + 16)], WHITE, 5)
    return o


add("boss_werewolf_upperarm", (-70, -40, 70, 250), furry_limb(215, 92, 72, 2, 10, 0.9))
add("boss_werewolf_forearm", (-62, -30, 62, 262), furry_limb(230, 72, 52, 3, 6))


def ww_hand():
    palm = jag([(-36, -8), (34, -10), (44, 40), (40, 84), (-38, 86), (-46, 40)], 8, 22, 6)
    o = P(palm, WHITE, 7) + slab([(8, -9), (34, -10), (44, 40), (40, 84), (12, 84)], 0.4, False)
    for i, (x0, x1) in enumerate(((-30, -44), (-10, -14), (10, 14), (28, 44))):   # four long fingers ending in black claws
        o += P([(x0 - 9, 76), (x0 + 9, 76), (x1 + 7, 126), (x1 - 7, 124)], WHITE, 5)
        o += claw((x1, 120), (x1 + (6 if i > 1 else -6), 176), 15)
    o += P([(36, 20), (54, 30), (64, 66), (50, 70), (40, 44)], WHITE, 5) + claw((60, 64), (70, 96), 11)   # thumb
    return o


add("boss_werewolf_hand", (-70, -24, 86, 196), ww_hand())
add("boss_werewolf_thigh", (-80, -40, 80, 240), furry_limb(200, 122, 88, 4, 14))
add("boss_werewolf_shin", (-62, -30, 62, 230), furry_limb(205, 84, 56, 5, 4, 0.55))


def ww_leg_side(c, w0, w1, seed, tuft=False):
    """A profile leg segment along the centre line c (joint at c[0], next joint at c[-1])."""
    poly = tapered(c, w0, w1)
    o = P(jag(poly, 10, 26, seed), WHITE, 7)
    o += f'<polygon points="{pts(tapered([(x + w0 * 0.18, y) for x, y in c], w0 * 0.4, w1 * 0.4))}" fill="#000" opacity="0.3"/>'
    if tuft:   # a ragged tuft at the hock
        x, y = c[-1]
        o += P([(x - 10, y - 30), (x - 52, y - 10), (x - 30, y - 2), (x - 46, y + 18), (x - 8, y + 8)], WHITE, 5)
    return o + fur_strokes(c[len(c) // 2][0], c[len(c) // 2][1], w1 * 0.6, 60, 3, seed)


# Digitigrade in profile (the side layout moves the joints): the thigh angles forward to the knee, the shin runs back
# up to a high hock, and the foot is the long metatarsus down to the paw standing on its toes.
add("boss_werewolf_thigh_side", (-80, -50, 130, 230), ww_leg_side([(0, 0), (16, 60), (32, 120), (44, 175)], 122, 84, 4))
add("boss_werewolf_shin_side", (-130, -40, 70, 200), ww_leg_side([(0, 0), (-18, 50), (-38, 100), (-56, 150)], 84, 56, 5, True))


def ww_paw(view):
    if view == "side":
        # metatarsus from the hock (0,0) down and forward, then the paw on its toes; the sole is at y = 99
        o = P(jag([(-26, -6), (24, -10), (44, 60), (70, 78), (100, 86), (108, 99), (6, 99), (-6, 70)], 8, 22, 2), WHITE, 7)
        o += slab([(24, -10), (44, 60), (70, 78), (100, 86), (108, 99), (60, 99), (20, 50)], 0.35, False)
        for y in (82, 92, 99):
            o += claw((102, y - 2), (128, y + 6), 10)
        return o + line("M50,80 L56,97 M70,84 L74,98 M86,88 L90,99", 3, 0.7)
    o = P(jag([(-52, -14), (52, -14), (60, 16), (-60, 16)], 6, 20, 3), WHITE, 7)
    o += slab([(10, -14), (52, -14), (60, 16), (20, 16)], 0.35, False)
    for x in (-42, -16, 12, 38):   # four toes toward the viewer with claws
        o += P(ell(x, 12, 15, 11, 10), WHITE, 4.5) + claw((x, 18), (x + (4 if x > 0 else -4), 40), 10)
    return o


add("boss_werewolf_foot", (-74, -30, 74, 52), ww_paw("front"))
add("boss_werewolf_foot_side", (-50, -30, 146, 124), ww_paw("side"))
add("boss_werewolf_neck", (-70, -70, 70, 20), P(jag([(-54, 10), (54, 10), (44, -60), (-44, -60)], 10, 20, 1), WHITE, 6) + slab([(4, 10), (54, 10), (44, -60), (10, -60)], 0.45, False))

WW_HEAD = [(-92, -60), (-104, -110), (-90, -160), (-56, -190), (0, -200), (56, -190), (90, -160), (104, -110), (92, -60)]


def ww_head(view):
    if view == "side":
        # A long wolf snout forward (+x), ears swept back, the lower jaw dropped open.
        skull = [(-86, -60), (-104, -120), (-80, -176), (-30, -200), (30, -196), (76, -170), (120, -148), (170, -128), (196, -110), (200, -92),
                 (184, -78), (120, -70), (110, -56), (186, -44), (176, -26), (100, -12), (30, -6), (-30, -10), (-70, -30)]
        o = P(jag(skull, 9, 26, 4), WHITE, 7)
        o += slab([(-86, -60), (-104, -120), (-80, -176), (-50, -160), (-56, -80), (-70, -30)], 0.4)
        o += P([(-60, -170), (-100, -250), (-20, -192)], WHITE, 6) + P([(-64, -186), (-88, -226), (-42, -194)], "#5a5450", 0)   # ear
        o += P([(186, -122), (206, -112), (204, -94), (186, -96)], INK, 2)                                   # nose
        o += line("M60,-160 L126,-142 M30,-140 Q60,-130 80,-142", 7) + line("M20,-60 Q-20,-30 -60,-50", 4, 0.6)   # brow, cheek ruff
        o += fur_strokes(-40, -110, 80, 100, 8, 5)
        return o
    ears = P([(-90, -150), (-112, -258), (-36, -188)], WHITE, 6) + P([(90, -150), (112, -258), (36, -188)], WHITE, 6)
    if view == "back":
        o = ears + P(jag([(-100, -40), (-108, -120), (-86, -176), (-40, -200), (40, -200), (86, -176), (108, -120), (100, -40), (60, 0), (-60, 0)], 12, 26, 6), WHITE, 7)
        o += slab([(20, -200), (86, -176), (108, -120), (100, -40), (60, 0), (40, -60)], 0.4)
        return o + fur_strokes(0, -110, 160, 140, 14, 8) + line("M-60,-30 L-30,-10 L0,-20 L30,-10 L60,-30", 4, 0.7)
    o = ears + P([(-88, -164), (-104, -236), (-58, -186)], "#8a8480", 0) + P([(88, -164), (104, -236), (58, -186)], "#8a8480", 0)   # inner ears
    ruff = jag([(-92, -150), (-130, -80), (-112, -20), (-60, 14), (0, 22), (60, 14), (112, -20), (130, -80), (92, -150)], 14, 24, 2)
    o += P(ruff, WHITE, 7) + P(jag(WW_HEAD, 6, 30, 3), WHITE, 7)
    o += slab([(10, -200), (56, -190), (90, -160), (104, -110), (130, -80), (112, -20), (60, 14), (40, -40), (60, -120)], 0.38)
    # the snout, foreshortened toward the viewer: a broad wedge down the middle with the nose at its tip
    o += P([(-46, -150), (46, -150), (54, -84), (30, -58), (-30, -58), (-54, -84)], WHITE, 6)
    o += P([(-24, -96), (24, -96), (18, -74), (-18, -74)], INK, 2)                                                 # nose
    o += line("M-80,-150 L-20,-124 M80,-150 L20,-124", 9)                                                         # snarling V brow
    o += line("M-46,-150 L-30,-104 M46,-150 L30,-104", 3, 0.6) + fur_strokes(0, -40, 200, 60, 10, 7)
    return o


for _v in ("", "_side", "_back"):
    add(f"boss_werewolf_head{_v}", (-140, -280, 140, 40) if _v != "_side" else (-130, -270, 220, 20), ww_head(_v[1:] or "front"))


def ww_fangs(view):
    # The open mouth: gums, a dark throat and long fangs (fixed colours, the Face slot).
    if view == "side":
        o = P([(40, -62), (176, -66), (172, -40), (100, -20), (40, -26)], GUM_D, 4)
        for x in (60, 92, 124, 156):
            o += P([(x - 7, -64), (x + 7, -64), (x, -64 + (24 if x in (92, 156) else 13))], IVORY, 2.5)
            o += P([(x - 6, -26), (x + 6, -26), (x - 2, -26 - (20 if x == 124 else 11))], IVORY, 2.5)
        return o + line("M40,-44 L170,-52", 3, 0.6, GUM)
    o = P([(-54, -60), (54, -60), (46, -10), (0, 8), (-46, -10)], GUM_D, 6)
    o += f'<polygon points="{pts([(-26, -30), (26, -30), (14, -6), (-14, -6)])}" fill="{GUM}" opacity="0.9"/>'
    for i, x in enumerate((-40, -24, -8, 8, 24, 40)):
        h = 38 if i in (0, 5) else 16
        o += P([(x - 6, -58), (x + 6, -58), (x, -58 + h)], IVORY, 2.5)
    for x in (-32, -12, 12, 32):
        h = 30 if abs(x) > 20 else 14
        o += P([(x - 6, -6), (x + 6, -6), (x, -6 - h)], IVORY, 2.5)
    return o


add("boss_werewolf_fangs", (-66, -74, 66, 24), ww_fangs("front"))
add("boss_werewolf_fangs_side", (28, -80, 190, -8), ww_fangs("side"))

BOSS_WEREWOLF_LAYOUT = {
    "Hips": (0, -430), "Torso": (0, 0), "Neck": (0, -300), "Head": (0, -10),
    "UpperArm_R": (168, -300), "Forearm_R": (0, 215), "Hand_R": (0, 230),
    "UpperArm_L": (-168, -300), "Forearm_L": (0, 215), "Hand_L": (0, 230),
    "Thigh_R": (70, 6), "Shin_R": (0, 200), "Foot_R": (0, 204),
    "Thigh_L": (-70, 6), "Shin_L": (0, 200), "Foot_L": (0, 204),
    "Impact": (0, 0),
    "limbScale": 1.0, "limbWidth": 1.0, "headScale": 1.0, "torso": "boss_werewolf_torso",
}
# In profile the hunched head juts forward of the shoulders.
BOSS_WEREWOLF_SIDE = {"Neck": (76, -290), "Head": (26, -6), "Shin_R": (44, 175), "Foot_R": (-56, 150), "Shin_L": (44, 175), "Foot_L": (-56, 150)}


# ================================================================== Bigfoot (boss_bigfoot)
# Ape-like: a massive shaggy torso, very long arms that hang to the ground, short thick legs on huge flat feet, a
# conical crown, a heavy brow ridge shading small deep-set eyes, a leathery face. Fur is tinted (BigfootFur).

LEATHER = "#8e8880"     # bare skin (face, palms, soles): drawn mid-grey so the fur tint darkens it to leather


def fur_edge(path, depth, step, seed):
    """A ragged fur edge along a polyline: tufts hang down (+y) by up to depth between the path's points."""
    out = []
    for i in range(len(path) - 1):
        (x0, y0), (x1, y1) = path[i], path[i + 1]
        k = max(1, int(math.hypot(x1 - x0, y1 - y0) / step))
        for j in range(k):
            t, tm = j / k, (j + 0.5) / k
            out.append((x0 + (x1 - x0) * t, y0 + (y1 - y0) * t))
            out.append((x0 + (x1 - x0) * tm + depth * 0.25, y0 + (y1 - y0) * tm + depth * (0.6 + 0.4 * _hash(i * 13 + j, seed))))
    out.append(path[-1])
    return out


def pec_shadow(edge, lower, seed, op=0.34):
    """LEV-71 D13: Bigfoot's chest is fur, not a plate: the shadow under a pectoral mass, its top a ragged fur edge
    overhanging the hatched shadow band (lower = the band's soft bottom, from the edge's end back to its start)."""
    top = fur_edge(edge, 12, 15, seed)
    o = slab(top + lower, op)
    return o + line("M" + " L".join(f"{x:.1f},{y:.1f}" for x, y in top), 3.5, 0.75)


def bf_torso(view):
    if view == "side":
        body = [(-90, 8), (-130, -80), (-160, -200), (-170, -320), (-140, -410), (-60, -460), (30, -450), (96, -400), (130, -320), (150, -220),
                (160, -130), (130, -40), (90, 8)]
        o = P(jag(body, 20, 28, 12), WHITE, 7)
        o += slab([(-170, -320), (-140, -410), (-60, -460), (-70, -300), (-90, -120), (-90, 8), (-130, -80), (-160, -200)], 0.4)
        o += pec_shadow([(60, -300), (96, -284), (140, -270)], [(144, -240), (100, -236), (64, -268)], 14)   # fur-edged pectoral
        return o + fur_strokes(-60, -260, 140, 300, 16, 6) + fur_strokes(100, -330, 60, 50, 4, 15)
    body = [(-118, 8), (-150, -100), (-200, -230), (-232, -350), (-210, -404), (-150, -436), (-80, -470), (0, -456), (80, -470), (150, -436),
            (210, -404), (232, -350), (200, -230), (150, -100), (118, 8)]
    o = P(jag(body, 22, 28, 4 if view == "front" else 7), WHITE, 7)
    o += slab([(20, -460), (80, -470), (150, -436), (210, -404), (232, -350), (200, -230), (150, -100), (118, 8), (60, 8), (130, -200), (90, -380)], 0.4)
    if view == "back":
        return o + fur_strokes(0, -260, 360, 380, 30, 11) + line("M0,-440 L0,-40", 4, 0.5)
    # The chest is shaggy fur like the rest (LEV-71 D13: no bare leather plate): two pectoral masses read only through
    # the fur-edged, hatched shadow each casts below it, a shallow cleft between them and fur strokes over them.
    pec_l = ([(-126, -304), (-96, -284), (-58, -272), (-24, -278), (-8, -294)], [(-12, -266), (-52, -246), (-94, -256), (-126, -280)])
    o += pec_shadow(*pec_l, 16)
    o += pec_shadow([(-x, y) for x, y in pec_l[0][::-1]], [(-x, y) for x, y in pec_l[1][::-1]], 17, 0.4)
    o += line("M0,-376 L-4,-336 L0,-296", 3, 0.45)                                                                 # sternum cleft
    o += P(jag([(-80, -200), (80, -200), (96, -100), (60, -30), (-60, -30), (-96, -100)], 8, 30, 3), WHITE, 5)       # pot belly
    o += fur_strokes(-64, -334, 100, 50, 5, 13) + fur_strokes(64, -334, 100, 50, 5, 14)
    return o + fur_strokes(-150, -260, 90, 260, 12, 2) + fur_strokes(150, -250, 90, 260, 12, 3)


for _v in ("", "_side", "_back"):
    add(f"boss_bigfoot_torso{_v}", (-270, -510, 270, 44) if _v != "_side" else (-210, -500, 200, 44), bf_torso(_v[1:] or "front"))

add("boss_bigfoot_upperarm", (-90, -54, 90, 290), furry_limb(250, 126, 100, 6, 14, 0.92))
add("boss_bigfoot_forearm", (-82, -40, 82, 322), furry_limb(280, 102, 84, 7, 8, 0.15))


def bf_hand():
    palm = [(-46, -10), (44, -10), (56, 40), (52, 96), (-50, 98), (-58, 40)]
    o = P(jag(palm[:3], 12, 22, 3, False) + palm[3:], WHITE, 7)
    o += P([(-44, 40), (48, 40), (48, 96), (-46, 98)], LEATHER, 5)                                    # leathery knuckles
    for x0 in (-36, -12, 12, 36):   # thick blunt fingers curled under
        o += P([(x0 - 11, 90), (x0 + 11, 90), (x0 + 10, 136), (x0 - 10, 138)], LEATHER, 5) + P([(x0 - 7, 132), (x0 + 7, 132), (x0 + 6, 142), (x0 - 6, 142)], "#3a3430", 2.5)
    o += P([(46, 24), (70, 36), (76, 76), (60, 80), (50, 52)], LEATHER, 5)                               # thumb
    return o + slab([(10, -10), (44, -10), (56, 40), (52, 96), (20, 96)], 0.35, False)


add("boss_bigfoot_hand", (-80, -30, 96, 160), bf_hand())
add("boss_bigfoot_thigh", (-96, -40, 96, 210), furry_limb(168, 160, 122, 8, 16))
add("boss_bigfoot_shin", (-82, -30, 82, 214), furry_limb(172, 122, 96, 9, 6, 0.8))


def digit(base, tip, w0, w1, bend=4.0, col=LEATHER, sw=4.5):
    """A long ape toe from base to tip: a slightly bowed, tapering digit with a rounded end, a knuckle crease and a dark
    nail (LEV-71 D13)."""
    (bx, by), (tx, ty) = base, tip
    d = math.hypot(tx - bx, ty - by) or 1.0
    ux, uy = (tx - bx) / d, (ty - by) / d
    c = quad(base, ((bx + tx) / 2 - uy * bend, (by + ty) / 2 + ux * bend), tip, 6)
    poly = tapered(c, w0, w1)
    k = len(c)
    o = P(poly[:k] + [(tx + ux * w1 * 0.5, ty + uy * w1 * 0.5)] + poly[k:], col, sw)
    mx, my = c[3]
    o += line(f"M{mx - uy * w0 * 0.3:.1f},{my + ux * w0 * 0.3:.1f} L{mx + uy * w0 * 0.3:.1f},{my - ux * w0 * 0.3:.1f}", 2.5, 0.6)   # knuckle crease
    nx_, ny_ = tx - ux * w1 * 0.05, ty - uy * w1 * 0.05
    return o + P([(nx_ - uy * w1 * 0.28, ny_ + ux * w1 * 0.28), (nx_ + ux * w1 * 0.42, ny_ + uy * w1 * 0.42), (nx_ + uy * w1 * 0.28, ny_ - ux * w1 * 0.28)], "#3a3430", 2)


def bf_foot(view):
    """Ape feet (LEV-71 D13: not a row of round toes on a bar): a broad sole that spreads toward long fanned toes, the
    big toe set apart and splayed to the inner side like a thumb. Front: the big toe is on +x (the inner side of the
    left foot; EnemyLook mirrors Foot_R facing / backing the camera). Profile: long curled toes, the big toe branching
    lower and behind."""
    if view == "side":
        o = digit((70, 6), (114, 14), 26, 20, -3)                                                           # big toe, far side
        sole = [(-64, -24), (40, -30), (100, -16), (130, -6), (136, 22), (-70, 24), (-76, 0)]
        o += P(sole, LEATHER, 7)
        for base, tip in (((120, -4), (178, 8)), ((124, 6), (184, 17)), ((124, 14), (176, 20))):            # long curled toes
            o += digit(base, tip, 22, 15, 5)
        o += P(jag([(-60, -24), (40, -30), (60, -10), (-70, -6)], 10, 20, 2), WHITE, 6)                       # hair over the ankle
        o += slab([(40, -30), (100, -16), (130, -6), (136, 22), (90, 24)], 0.35, False)
        return o + line("M-60,16 Q30,24 120,14", 3, 0.5)                                                      # sole pad
    o = P([(-70, -22), (66, -22), (96, -4), (100, 16), (-112, 18), (-104, -2)], LEATHER, 7)                   # sole spreading forward
    o += slab([(24, -22), (66, -22), (96, -4), (100, 16), (52, 16)], 0.35, False)
    for base, tip, w0, w1 in (((-90, 2), (-118, 18), 26, 18), ((-58, 4), (-72, 21), 26, 18),                  # four toes fanning out
                              ((-24, 6), (-30, 21), 26, 19), ((10, 6), (12, 21), 27, 20)):
        o += digit(base, tip, w0, w1, 3)
    o += digit((70, -2), (118, 8), 36, 26, -4)                                                                # the splayed big toe
    o += line("M-100,16 Q-10,24 60,18", 3, 0.5)                                                               # sole pad
    return o + P(jag([(-96, -24), (90, -24), (66, -6), (-70, -6)], 10, 20, 4), WHITE, 5)


add("boss_bigfoot_foot", (-140, -46, 140, 50), bf_foot("front"))
add("boss_bigfoot_foot_side", (-90, -48, 200, 44), bf_foot("side"))
add("boss_bigfoot_neck", (-90, -60, 90, 24), P(jag([(-70, 12), (70, 12), (60, -50), (-60, -50)], 12, 22, 5), WHITE, 6))


def bf_head(view):
    if view == "side":
        skull = [(-80, -40), (-100, -120), (-90, -190), (-40, -262), (10, -250), (50, -200), (96, -168), (122, -150), (110, -130), (126, -100), (140, -64),
                 (126, -20), (80, 4), (0, 8), (-50, -10)]
        o = P(jag(skull, 12, 26, 6), WHITE, 7)
        o += P([(60, -164), (124, -146), (112, -128), (128, -98), (142, -64), (126, -22), (80, 0), (40, -30), (50, -120)], LEATHER, 6)   # face
        o += f'<polygon points="{pts([(60, -150), (118, -140), (106, -118), (70, -118)])}" fill="#000" opacity="0.55"/>'                # eye socket shadow
        o += line("M44,-176 L130,-150", 12) + line("M120,-60 L84,-46", 4, 0.9)                                                          # brow shelf, mouth
        o += slab([(-90, -190), (-40, -262), (-50, -150), (-60, -40), (-80, -40), (-100, -120)], 0.4)
        return o + fur_strokes(-30, -150, 90, 160, 10, 4)
    if view == "back":
        o = P(jag([(-110, -40), (-120, -120), (-100, -190), (-50, -250), (0, -276), (50, -250), (100, -190), (120, -120), (110, -40), (60, 10), (-60, 10)], 14, 26, 9), WHITE, 7)
        o += slab([(10, -270), (50, -250), (100, -190), (120, -120), (110, -40), (60, 10), (40, -100)], 0.4)
        return o + fur_strokes(0, -140, 190, 200, 18, 10)
    skull = [(-108, -40), (-120, -110), (-104, -180), (-56, -238), (0, -272), (56, -238), (104, -180), (120, -110), (108, -40), (60, 12), (-60, 12)]
    o = P(jag(skull, 14, 26, 3), WHITE, 7)
    face = [(-76, -150), (76, -150), (84, -100), (70, -30), (36, 0), (-36, 0), (-70, -30), (-84, -100)]
    o += P(face, LEATHER, 6)
    o += f'<polygon points="{pts([(-74, -146), (74, -146), (68, -112), (-68, -112)])}" fill="#000" opacity="0.6"/>'                     # deep sockets
    o += P([(-96, -160), (0, -176), (96, -160), (88, -138), (0, -150), (-88, -138)], WHITE, 7)                                          # heavy brow ridge
    o += slab([(0, -176), (96, -160), (88, -138), (0, -150)], 0.4, False)
    o += P([(-22, -98), (22, -98), (30, -72), (14, -66), (-14, -66), (-30, -72)], LEATHER, 4.5) + line("M-10,-74 L-4,-70 M10,-74 L4,-70", 3, 0.9)   # flat nose
    o += line("M-46,-38 Q0,-24 46,-38", 5.5) + line("M-34,-30 Q0,-12 34,-30", 3, 0.6)                                                  # wide mouth
    o += slab([(10, -270), (56, -238), (104, -180), (120, -110), (108, -40), (70, -30), (84, -100), (76, -150)], 0.38)
    return o + fur_strokes(-96, -90, 30, 120, 6, 1) + fur_strokes(96, -90, 30, 120, 6, 2) + fur_strokes(0, -220, 120, 60, 7, 6)


for _v in ("", "_side", "_back"):
    add(f"boss_bigfoot_head{_v}", (-150, -300, 150, 40) if _v != "_side" else (-130, -300, 170, 34), bf_head(_v[1:] or "front"))

BOSS_BIGFOOT_LAYOUT = {
    "Hips": (0, -370), "Torso": (0, 0), "Neck": (0, -446), "Head": (0, -16),
    "UpperArm_R": (210, -390), "Forearm_R": (0, 250), "Hand_R": (0, 280),
    "UpperArm_L": (-210, -390), "Forearm_L": (0, 250), "Hand_L": (0, 280),
    "Thigh_R": (86, 6), "Shin_R": (0, 168), "Foot_R": (0, 172),
    "Thigh_L": (-86, 6), "Shin_L": (0, 168), "Foot_L": (0, 172),
    "Impact": (0, 0),
    "limbScale": 1.0, "limbWidth": 1.0, "headScale": 1.0, "torso": "boss_bigfoot_torso",
}
BOSS_BIGFOOT_SIDE = {"Neck": (50, -424), "Head": (12, -12)}


# ================================================================== Titan Lizard (boss_lizard)
# An original giant reptile (LEV-71 D3: no upright saurian with glowing back plates). It carries its body low and
# long like a monitor or a crocodile stood up on column legs: the back runs nearly level from the shoulders to the
# hips, the head and neck reach out ahead of the chest, and the heavy tail is held up off the ground behind it as a
# counterweight (EnemyLook.LizardTailRest). A long flat head with a bony frill flaring behind the jaw and two short
# horns on the nose; mossy green-brown scaled hide (tinted, LizardHide) over a tapered ochre belly of broad scutes
# (Belly slot, fixed colours) and a low ridge of dark knobbed scutes down the back that never glow. Its tell is in
# front: while it charges its heavy attack the throat sac swells and glows through cracks in the hide (ThroatGlow)
# and the frill flares out and lights up (FrillGlow); then it spits a fan of burning sap blobs (Breath), which
# splash and scorch the ground in the 50-degree cone (Scorch).
LZ_OCHRE, LZ_OCHRE_D, LZ_OCHRE_H = "#c8902e", "#7a5418", "#e8b860"   # the belly scutes and the throat sac
LZ_SCUTE = "#3a3424"                                                 # dark knobbed dorsal scutes (never glow)

# The profile body: the back nearly level from the shoulders (+x, forward) to the hips (the Hips joint at 0,0) and
# the tail root (-x); the chest hangs forward, the belly tapers up into the groin.
LZ_SIDE_BODY = [(-120, 10), (-176, -60), (-196, -150), (-150, -236), (-60, -300), (40, -350), (130, -400), (200, -396), (246, -340),
                (250, -250), (220, -160), (156, -84), (80, -24), (20, 12)]
LZ_SIDE_BELLY = [(244, -330), (252, -250), (222, -160), (158, -84), (84, -26), (24, 10), (44, -40), (124, -110), (184, -184), (214, -262)]
# The front body tapers from broad shoulders to narrow hips, the belly a tapering shield of scutes down the middle.
LZ_FRONT_BODY = [(-120, 10), (-150, -100), (-196, -230), (-224, -350), (-196, -420), (-124, -468), (-60, -496), (60, -496), (124, -468),
                 (196, -420), (224, -350), (196, -230), (150, -100), (120, 10)]
LZ_FRONT_BELLY = [(-96, -444), (96, -444), (118, -360), (104, -250), (70, -130), (30, -30), (0, -8), (-30, -30), (-70, -130), (-104, -250),
                  (-118, -360)]


def dorsal_scutes(path, r, seed):
    """A low ridge of rounded dark scutes along a polyline (the back): knobbed armour, not plates; no glow."""
    o = ""
    for i in range(len(path) - 1):
        (x0, y0), (x1, y1) = path[i], path[i + 1]
        k = max(1, int(math.hypot(x1 - x0, y1 - y0) / (r * 1.7)))
        for j in range(k):
            t = (j + 0.5) / k
            rr = r * (0.8 + 0.3 * _hash(i * 7 + j, seed))
            o += P(ell(x0 + (x1 - x0) * t, y0 + (y1 - y0) * t - rr * 0.3, rr, rr * 0.7, 9), LZ_SCUTE, 3.5)
    return o


def lz_torso(view):
    if view == "side":
        o = P(jag(LZ_SIDE_BODY, 6, 40, 13), WHITE, 7)
        o += slab([(-176, -60), (-196, -150), (-150, -236), (-60, -300), (-50, -200), (-90, -80), (-120, 10)], 0.4)
        o += slab([(40, -350), (130, -400), (200, -396), (120, -330), (30, -300)], 0.3)                         # under the dorsal ridge
        o += scales(-170, -330, 200, -60, 14, 3)
        return o + dorsal_scutes([(-170, -150), (-120, -250), (-40, -310), (60, -364), (170, -404)], 20, 3)
    o = P(jag(LZ_FRONT_BODY, 6, 40, 5 if view == "front" else 8), WHITE, 7)
    if view == "back":
        o += scales(-190, -460, 190, -10, 15, 7)
        o += slab([(20, -496), (124, -468), (196, -420), (224, -350), (196, -230), (150, -100), (120, 10), (60, 10), (110, -200), (80, -400)], 0.4)
        return o + dorsal_scutes([(0, -480), (0, -40)], 22, 7)
    o += scales(-214, -420, -96, -40, 14, 1) + scales(96, -420, 214, -40, 14, 2)
    o += slab([(20, -496), (124, -468), (196, -420), (224, -350), (196, -230), (150, -100), (120, 10), (60, 10), (80, -150), (104, -300), (96, -444)], 0.4)
    return o


for _v in ("", "_side", "_back"):
    add(f"boss_lizard_torso{_v}", (-250, -530, 250, 40) if _v != "_side" else (-230, -440, 280, 40), lz_torso(_v[1:] or "front"))


def lz_belly(view):
    """The ochre belly (fixed colours, the Belly slot over the torso): broad curved scutes, a tapered shield facing the
    camera (wide at the chest, narrowing to the groin), a tapering strip under the chest and belly in profile."""
    poly = LZ_SIDE_BELLY if view == "side" else LZ_FRONT_BELLY
    o = P(poly, LZ_OCHRE, 6)
    if view == "side":
        for k in range(7):   # scute seams across the strip
            t = (k + 1) / 8
            a, b = poly[int(t * 5)], poly[9 - int(t * 5)]
            o += line(f"M{a[0]:.0f},{a[1]:.0f} Q{(a[0] + b[0]) / 2 + 10:.0f},{(a[1] + b[1]) / 2 + 8:.0f} {b[0]:.0f},{b[1]:.0f}", 3.5, 0.7)
        o += slab([(24, 10), (44, -40), (124, -110), (184, -184), (214, -262), (244, -330), (252, -250), (222, -160), (158, -84), (84, -26)], 0.22, False)
        return o
    for y in range(-404, -40, 44):   # broad scutes, narrowing with the shield
        w = 100 - max(0, y + 300) * 0.36 if y > -300 else 100 + (y + 300) * 0.08
        o += line(f"M{-w:.0f},{y} Q0,{y + 18} {w:.0f},{y}", 4, 0.75)
    o += P([(-60, -430), (60, -430), (40, -400), (-40, -400)], LZ_OCHRE_H, 0, 'opacity="0.6"')                       # light on the chest
    return o + slab([(10, -444), (96, -444), (118, -360), (104, -250), (70, -130), (30, -30), (0, -8), (30, -130), (60, -300)], 0.25, False)


add("boss_lizard_belly", (-130, -460, 130, 10), lz_belly("front"))
add("boss_lizard_belly_side", (10, -350, 270, 30), lz_belly("side"))


def lz_throat(view):
    """ThroatGlow (fixed colours, on the Neck joint): the throat sac swollen under the jaw, glowing through a web of
    cracks in the hide. The charge clip scales it in from 0, so it reads as the throat swelling."""
    cx, cy, rx, ry = (110, 24, 96, 70) if view == "side" else (0, -4, 104, 76)
    o = glow(rx * 1.5, ry * 1.5, f"tg{view[0]}", cx, cy, GLOW_MID, 0.7, soft=True)
    o += P(ell(cx, cy, rx, ry, 28), LZ_OCHRE, 6)
    o += P(ell(cx, cy + ry * 0.15, rx * 0.72, ry * 0.62, 24), GLOW_EDGE, 0, 'opacity="0.55"')
    for i in range(9):   # the web of glowing cracks
        a0 = i * 2 * math.pi / 9 + 0.3 * _hash(i, 5)
        r0, r1 = 0.15 + 0.2 * _hash(i, 6), 0.8 + 0.15 * _hash(i, 7)
        p0 = (cx + math.cos(a0) * rx * r0, cy + math.sin(a0) * ry * r0)
        pm = (cx + math.cos(a0 + 0.25) * rx * (r0 + r1) / 2, cy + math.sin(a0 + 0.25) * ry * (r0 + r1) / 2)
        p1 = (cx + math.cos(a0 + 0.1) * rx * r1, cy + math.sin(a0 + 0.1) * ry * r1)
        d = f"M{p0[0]:.0f},{p0[1]:.0f} L{pm[0]:.0f},{pm[1]:.0f} L{p1[0]:.0f},{p1[1]:.0f}"
        o += line(d, 9, 0.9, GLOW_MID) + line(d, 3.5, 1.0, GLOW_HOT)
    o += scales(cx - rx * 0.8, cy - ry * 0.7, cx + rx * 0.8, cy + ry * 0.6, 13, 11, 0.35)
    return o + slab([(cx + rx * 0.1, cy - ry), (cx + rx, cy), (cx + rx * 0.2, cy + ry), (cx + rx * 0.5, cy)], 0.25, False)


add("boss_lizard_throat", (-180, -130, 180, 120), lz_throat("front"))
add("boss_lizard_throat_side", (-60, -110, 280, 140), lz_throat("side"))


def scaly_limb(length, w0, w1, seed, bulge=10, spikes=0):
    poly = limb(length, w0, w1, bulge)
    o = P(jag(poly, 5, 40, seed), WHITE, 7) + shade_right(length, w0, w1)
    o += scales(-w0 * 0.42, w0 * 0.1, w0 * 0.3, length * 0.9, 12, seed, 0.5)
    for k in range(spikes):   # dark spines along the back of the limb
        y = length * (0.25 + 0.22 * k)
        x = -(w0 + (w1 - w0) * y / length) / 2
        o += P([(x + 2, y - 14), (x - 30, y - 4), (x + 2, y + 12)], CLAW, 4)
    return o


add("boss_lizard_upperarm", (-80, -50, 80, 230), scaly_limb(190, 110, 84, 2, 10))
add("boss_lizard_forearm", (-96, -36, 70, 216), scaly_limb(180, 84, 64, 3, 6, 3))


def lz_hand():
    o = P([(-40, -8), (38, -10), (48, 40), (-46, 42)], WHITE, 7) + slab([(8, -9), (38, -10), (48, 40), (12, 41)], 0.4, False)
    for i, x in enumerate((-32, 0, 32)):   # three heavy hooked claws
        o += P([(x - 15, 36), (x + 15, 36), (x + 12, 80), (x - 12, 80)], WHITE, 5)
        o += claw((x, 76), (x + (8 if i == 2 else -8 if i == 0 else 0), 136), 22)
    return o + scales(-34, 0, 34, 34, 10, 4, 0.45)


add("boss_lizard_hand", (-70, -24, 70, 156), lz_hand())
add("boss_lizard_thigh", (-126, -56, 126, 270), scaly_limb(230, 220, 140, 4, 18))
add("boss_lizard_shin", (-92, -40, 92, 280), scaly_limb(250, 150, 118, 5, 6))


def lz_foot(view):
    if view == "side":
        o = P([(-56, -24), (36, -30), (100, -14), (136, -2), (140, 22), (-60, 22)], WHITE, 7)
        o += slab([(36, -30), (100, -14), (136, -2), (140, 22), (60, 22)], 0.35, False)
        for y in (0, 12, 22):
            o += claw((130, y - 2), (166, y + 6), 16)
        return o + claw((-56, 6), (-84, 18), 14) + scales(-40, -20, 90, 14, 10, 2, 0.45)
    o = P([(-96, -18), (96, -18), (104, 22), (-104, 22)], WHITE, 7)
    o += slab([(20, -18), (96, -18), (104, 22), (40, 22)], 0.35, False)
    for x in (-64, 0, 64):   # three thick toes toward the viewer with claws
        o += P(ell(x, 14, 28, 16, 10), WHITE, 5) + claw((x, 22), (x + (8 if x > 0 else -8 if x < 0 else 0), 46), 18)
    return o


add("boss_lizard_foot", (-120, -34, 120, 60), lz_foot("front"))
add("boss_lizard_foot_side", (-96, -44, 186, 46), lz_foot("side"))
add("boss_lizard_neck", (-120, -90, 120, 24), P([(-104, 16), (104, 16), (90, -80), (-90, -80)], WHITE, 7) + scales(-80, -70, 80, 10, 12, 6) + slab([(10, 16), (104, 16), (90, -80), (20, -80)], 0.4, False))

LIZARD_TAIL = [(214, 176, 138), (194, 138, 100), (170, 100, 62), (156, 62, 8)]   # segment: length, root width, end width


def lz_tail(k):
    length, w0, w1 = LIZARD_TAIL[k - 1]
    # Points along -x from the joint (0,0); the next joint is at (-length, 0). Overlaps the previous segment a little.
    c = [(18, 0), (-length * 0.33, 3), (-length * 0.66, -3), (-length - (30 if k == 4 else 0), 0)]
    poly = tapered(c, w0, w1 if k < 4 else 4)
    o = P(poly, WHITE, 7)
    o += f'<polygon points="{pts(tapered(c, w0 * 0.42, w1 * 0.4)[len(c):] + [(-length, w1 * 0.5), (18, w0 * 0.5)])}" fill="#000" opacity="0.32"/>'
    o += scales(-length, -w0 * 0.38, 10, w0 * 0.3, 12, k, 0.5)
    for i in range(3 if k < 4 else 2):   # the dorsal ridge's dark knobbed scutes continue along the top of the tail
        x = -length * (0.2 + 0.3 * i)
        w = (w0 + (w1 - w0) * (-x / length)) / 2
        r = max(8.0, 22 - k * 3.5)
        o += P(ell(x, -w + 2 - r * 0.3, r, r * 0.7, 9), LZ_SCUTE, 3.5)
    return o


for _k in range(1, 5):
    _l, _w0, _w1 = LIZARD_TAIL[_k - 1]
    add(f"boss_lizard_tail_{_k}", (-_l - 60, -_w0 / 2 - 50, 40, _w0 / 2 + 24), lz_tail(_k))


def lz_head(view):
    if view == "side":
        # a long, flat monitor head forward (+x): the snout tip at x 250, two short horns on the nose, a heavy-lidded eye,
        # and a bony frill of spines fanning out behind the jaw
        frill = [(-40, -40), (-150, -60), (-120, -110), (-176, -150), (-120, -180), (-160, -240), (-90, -230), (-90, -290), (-30, -230)]
        o = P(frill, WHITE, 6) + slab([(-40, -40), (-150, -60), (-120, -110), (-90, -100)], 0.4, False)
        o += line("M-40,-60 L-140,-70 M-50,-110 L-150,-160 M-60,-170 L-110,-260", 3.5, 0.6)
        skull = [(-60, -40), (-74, -120), (-40, -200), (30, -226), (110, -210), (180, -170), (236, -132), (262, -110), (262, -84), (240, -70), (160, -64),
                 (240, -58), (246, -40), (180, -20), (60, -10), (-20, -16)]
        o += P(jag(skull, 5, 50, 4), WHITE, 7)
        o += P([(200, -146), (222, -196), (236, -138)], CLAW, 4) + P([(150, -172), (164, -212), (178, -164)], CLAW, 4)   # nose horns
        o += line("M30,-196 Q90,-206 120,-176", 7) + line("M240,-74 L60,-62", 4.5)                                      # brow, mouth line
        o += slab([(-74, -120), (-40, -200), (30, -226), (0, -120), (-20, -16), (-60, -40)], 0.4)
        return o + scales(-40, -190, 200, -90, 13, 7, 0.45)
    frill = jag([(-60, -60), (-176, -90), (-160, -160), (-200, -220), (-110, -230), (-100, -300), (0, -250), (100, -300), (110, -230), (200, -220),
                 (160, -160), (176, -90), (60, -60)], 12, 34, 3)
    o = P(frill, WHITE, 6)
    for x in (-150, -110, -60, 60, 110, 150):
        o += line(f"M{x * 0.35:.0f},-120 L{x:.0f},{-200 - abs(x) * 0.3:.0f}", 3.5, 0.6)                                  # frill ribs
    if view == "back":
        o += P(jag([(-110, -40), (-120, -140), (-80, -220), (0, -240), (80, -220), (120, -140), (110, -40), (60, 0), (-60, 0)], 5, 40, 6), WHITE, 7)
        return o + scales(-100, -220, 100, -20, 14, 8) + slab([(20, -240), (80, -220), (120, -140), (110, -40), (60, 0), (40, -120)], 0.4)
    skull = [(-110, -60), (-118, -140), (-86, -210), (0, -232), (86, -210), (118, -140), (110, -60), (80, -10), (40, 16), (-40, 16), (-80, -10)]
    o += P(jag(skull, 5, 50, 2), WHITE, 7)
    o += P([(-70, -110), (70, -110), (80, -40), (50, 8), (-50, 8), (-80, -40)], WHITE, 6)                                  # snout toward the viewer
    o += P([(-36, -100), (-44, -160), (-18, -104)], CLAW, 4) + P([(36, -100), (44, -160), (18, -104)], CLAW, 4)           # nose horns
    o += P(ell(-26, -70, 9, 6, 8), INK, 0) + P(ell(26, -70, 9, 6, 8), INK, 0)                                           # nostrils
    o += line("M-110,-170 L-40,-140 M110,-170 L40,-140", 8)                                                                # brow ridges
    o += line("M-80,-24 Q0,0 80,-24", 4.5)                                                                                # jaw line
    o += slab([(10, -232), (86, -210), (118, -140), (110, -60), (80, -10), (40, 16), (60, -60), (70, -150)], 0.38)
    return o + scales(-100, -220, 100, -120, 13, 9, 0.45)


for _v in ("", "_side", "_back"):
    add(f"boss_lizard_head{_v}", (-230, -330, 230, 40) if _v != "_side" else (-200, -310, 290, 20), lz_head(_v[1:] or "front"))


def lz_teeth(view):
    if view == "side":
        o = ""
        for x in range(70, 241, 24):   # a row of jagged teeth along the jaw line
            o += P([(x - 8, -70), (x + 8, -70), (x + 1, -48 if x % 48 else -42)], IVORY, 2.5)
        return o
    o = ""
    for x in range(-70, 71, 20):
        h = 26 if abs(x) in (50, 70) else 16
        o += P([(x - 8, -28 + abs(x) * 0.06), (x + 8, -28 + abs(x) * 0.06), (x, -28 + abs(x) * 0.06 + h)], IVORY, 2.5)
    return o


add("boss_lizard_teeth", (-90, -44, 90, 20), lz_teeth("front"))
add("boss_lizard_teeth_side", (50, -84, 260, -28), lz_teeth("side"))


LZ_FRILL_FRONT = [(-60, -60), (-176, -90), (-160, -160), (-200, -220), (-110, -230), (-100, -300), (0, -250), (100, -300), (110, -230), (200, -220),
                  (160, -160), (176, -90), (60, -60)]
LZ_FRILL_SIDE = [(-40, -40), (-150, -60), (-120, -110), (-176, -150), (-120, -180), (-160, -240), (-90, -230), (-90, -290), (-30, -230)]


def lz_frill(view):
    """FrillGlow (fixed colours, on the Head joint, behind the skull): the frill flared out wide (1.35x) and lit from
    within, hot ribs fanning from the jaw. The charge clip scales it in from 0, so it reads as the frill spreading."""
    side = view == "side"
    base, root = (LZ_FRILL_SIDE, (-50, -110)) if side else (LZ_FRILL_FRONT, (0, -120))
    flared = [(root[0] + (x - root[0]) * 1.35, root[1] + (y - root[1]) * 1.35) for x, y in base]
    o = glow(230 if not side else 170, 190, f"fg{view[0]}", root[0], root[1] - 60, GLOW_MID, 0.6, soft=True)
    o += P(jag(flared, 12, 34, 3), GLOW_EDGE, 6)
    inner = [(root[0] + (x - root[0]) * 0.72, root[1] + (y - root[1]) * 0.72) for x, y in flared]
    o += P(inner, GLOW_MID, 0)
    for x, y in flared[1:-1:2] if side else flared[1:-1]:   # hot ribs from the root out to the spines
        o += line(f"M{root[0]:.0f},{root[1]:.0f} L{x:.0f},{y:.0f}", 7, 0.9, GLOW_HOT) + line(f"M{root[0]:.0f},{root[1]:.0f} L{x:.0f},{y:.0f}", 2.5, 0.6)
    return o


add("boss_lizard_frill", (-320, -420, 320, 0), lz_frill("front"))
add("boss_lizard_frill_back", (-320, -420, 320, 0), lz_frill("front"))
add("boss_lizard_frill_side", (-260, -370, 130, 30), lz_frill("side"))


def lz_breath():
    # The heavy attack (LEV-71 D3): a spray of burning sap spat in a fan, not a beam. Globs leave the mouth (0,0) along
    # +x, spread across the 50-degree fan (+-25 deg, as BossDef.coneAngle) and swell as they fly, each a molten blob
    # with an ink edge, a hot core and a short streak back toward the mouth; spatter and smoke at the far end. 980 art
    # units long at full size (stored at FX_SCALE; EnemyLook.PlaceBreath stretches it from the mouth to the cone's far
    # ground edge). Fixed colours. Its strokes are half the bodies' (Unity draws it ~2x its full art size).
    L, half_ang = 980, math.radians(25)
    o = f'<polygon points="0,-14 {L * 0.32:.0f},{-L * 0.32 * math.tan(half_ang) * 0.5:.0f} {L * 0.32:.0f},{L * 0.32 * math.tan(half_ang) * 0.5:.0f} 0,14" fill="{GLOW_MID}" opacity="0.35"/>'
    for i in range(30):
        t = 0.08 + 0.86 * (i + 0.5 * _hash(i, 11)) / 30
        side = (_hash(i, 12) * 2 - 1) * 0.92
        x = L * t * math.cos(side * half_ang)
        y = L * t * math.sin(side * half_ang)
        r = 12 + 34 * t * (0.7 + 0.5 * _hash(i, 13))
        sx, sy = x / (L * t) * r * 2.2, y / (L * t) * r * 2.2                      # streak back toward the mouth
        o += line(f"M{x - sx:.0f},{y - sy:.0f} L{x:.0f},{y:.0f}", r * 0.7, 0.55, GLOW_EDGE)
        blob = [(x + math.cos(a) * r * (0.85 + 0.3 * _hash(i * 5 + j, 14)), y + math.sin(a) * r * (0.85 + 0.3 * _hash(i * 5 + j, 15)))
                for j, a in enumerate(k * 2 * math.pi / 9 for k in range(9))]
        o += f'<polygon points="{pts(blob)}" fill="{GLOW_EDGE}" stroke="{INK}" stroke-width="3.5" stroke-linejoin="round"/>'
        o += P(ell(x - r * 0.1, y - r * 0.1, r * 0.6, r * 0.5, 10), GLOW_MID, 0)
        o += P(ell(x - r * 0.2, y - r * 0.2, r * 0.28, r * 0.22, 8), GLOW_HOT, 0)
    for i in range(14):   # spatter drops
        t = 0.55 + 0.45 * _hash(i, 16)
        side = (_hash(i, 17) * 2 - 1)
        x, y = L * t * math.cos(side * half_ang), L * t * math.sin(side * half_ang)
        o += P(ell(x, y, 7, 6, 6), GLOW_HOT, 2)
    for i, s in enumerate((-0.8, -0.35, 0.15, 0.6, 0.9)):   # smoke at the far end
        o += P(ell(L * 0.92 - 18 * i, L * 0.92 * math.sin(s * half_ang), 40, 26, 9), "#3a3430", 2, 'opacity="0.7"')
    return o


add("boss_lizard_breath", *half((-24, -440, 1000, 440), lz_breath()))


def lz_scorch():
    # The ground the spray lands on (LEV-71 D4): a charred 50-degree wedge from the feet (0,0) along +x, 980 art units
    # long at full size like the breath (EnemyLook.PlaceScorch lays it on the cone the game draws, foreshortened for the
    # view), its far edge ragged, burning splashes and embers on it. Fixed colours; a ground decal under the body.
    L, half_ang = 980, math.radians(25)
    edge = [(L * math.cos(a), L * math.sin(a)) for a in (half_ang * (k / 8 - 1) * 2 + half_ang for k in range(9))]
    wedge = [(0, 0)] + edge
    o = f'<polygon points="{pts(wedge)}" fill="#1e1410" opacity="0.55" stroke="{INK}" stroke-width="3" stroke-opacity="0.5"/>'
    o += f'<polygon points="{pts([(0, 0)] + [(x * 0.94, y * 0.94) for x, y in edge])}" fill="{GLOW_EDGE}" opacity="0.14"/>'
    for i in range(16):   # burning splashes
        t = 0.2 + 0.72 * _hash(i, 21)
        side = (_hash(i, 22) * 2 - 1) * 0.9
        x, y = L * t * math.cos(side * half_ang), L * t * math.sin(side * half_ang)
        r = 14 + 26 * t
        o += P(ell(x, y, r * 1.4, r, 10), GLOW_EDGE, 2.5, 'opacity="0.85"') + P(ell(x, y, r * 0.6, r * 0.42, 8), GLOW_HOT, 0)
    return o


add("boss_lizard_scorch", *half((-24, -440, 1000, 440), lz_scorch()))

BOSS_LIZARD_LAYOUT = {
    "Hips": (0, -500), "Torso": (0, 0), "Neck": (0, -480), "Head": (0, -40),
    "UpperArm_R": (180, -400), "Forearm_R": (0, 190), "Hand_R": (0, 180),
    "UpperArm_L": (-180, -400), "Forearm_L": (0, 190), "Hand_L": (0, 180),
    "Thigh_R": (112, 0), "Shin_R": (0, 230), "Foot_R": (0, 252),
    "Thigh_L": (-112, 0), "Shin_L": (0, 230), "Foot_L": (0, 252),
    "TailRoot": (-50, -60), "Tail_1": (0, 0), "Tail_2": (-LIZARD_TAIL[0][0], 0), "Tail_3": (-LIZARD_TAIL[1][0], 0), "Tail_4": (-LIZARD_TAIL[2][0], 0),
    "ThroatGlow": (0, 0), "FrillGlow": (0, 0), "Breath": (0, -60), "Impact": (0, 0), "Scorch": (0, 0),
    "limbScale": 1.0, "limbWidth": 1.0, "headScale": 1.0, "torso": "boss_lizard_torso",
}
# In profile the lizard carries its body low and long (LEV-71 D3): the neck leaves the front of the chest and the head
# reaches out well ahead of the hips; the arms hang from the forward chest; the breath leaves the snout tip. The neck
# stays high enough for the 6.5-unit height in profile (feet to frill top ~6.05, the test's floor is 5.85).
BOSS_LIZARD_SIDE = {"Neck": (210, -410), "Head": (60, -10), "Breath": (250, -70), "UpperArm_R": (160, -300), "UpperArm_L": (150, -300)}

LAYOUTS = {
    "boss_beast": BOSS_BEAST_LAYOUT, "boss_worm": BOSS_WORM_LAYOUT,
    "boss_werewolf": BOSS_WEREWOLF_LAYOUT, "boss_werewolf_side": BOSS_WEREWOLF_SIDE,
    "boss_bigfoot": BOSS_BIGFOOT_LAYOUT, "boss_bigfoot_side": BOSS_BIGFOOT_SIDE,
    "boss_lizard": BOSS_LIZARD_LAYOUT, "boss_lizard_side": BOSS_LIZARD_SIDE,
}
for _side in ("boss_werewolf_side", "boss_bigfoot_side", "boss_lizard_side"):
    LAYOUTS[_side] = dict(LAYOUTS[_side], limbScale=1.0, limbWidth=1.0, headScale=1.0, torso=LAYOUTS[_side.replace("_side", "")]["torso"] + "_side")

# Eye positions relative to the Head joint per head art (L, R, side profile), the worm's tusk hinges relative to
# WormHead, and the lizard's mouth (where the breath leaves) relative to its Head joint.
EYES = {
    "boss_werewolf": {"L": (-46, -122), "R": (46, -122), "Side": (70, -140)},
    "boss_bigfoot": {"L": (-38, -130), "R": (38, -130), "Side": (100, -134)},
    "boss_lizard": {"L": (-88, -150), "R": (88, -150), "Side": (82, -170)},
    "boss_worm": {"JawFront": (-150, -120), "JawSideUpper": (150, -330), "JawSideLower": (150, -96)},
}
