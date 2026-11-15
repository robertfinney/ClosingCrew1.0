"""Closing Crew - Map Generation Agent: voxel texture atlas generator.

Draws every voxel surface of the map (asphalt, grass, brick, siding, shingles, checker tile, carpet, glass, metal,
product shelves...) in the Closing Crew art style shared with the characters and enemies: heavy jagged black ink,
flat muted colour blocks, angular hatched shadow slabs and grime. It reuses the character generator's drawing helpers,
ink weight and SVG filters (Tools/CharacterArt/generate_parts.py) and renders one atlas through headless Edge.

Each tile is 64 art units (128 px) drawn inside a 144 px cell: the art extends 8 px past the tile on every side so
mipmaps do not bleed neighbouring tiles. Unity samples only the inner 128 px (see atlas.json).

usage: python generate_textures.py <output dir>     (needs Microsoft Edge)
"""
import json, math, os, random, subprocess, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "CharacterArt"))
import generate_parts as gp  # noqa: E402

INK = gp.INK
T = 64          # tile size in art units
PAD = 4         # gutter in art units (8 px)
SCALE = 2
COLS = 8

TILES = []      # (name, svg body)


def tile(name):
    def deco(fn):
        TILES.append((name, fn()))
        return fn
    return deco


def rect(x, y, w, h, fill, op=1.0, stroke=None, sw=0):
    s = f' stroke="{stroke}" stroke-width="{sw}"' if stroke else ""
    return f'<rect x="{x:.1f}" y="{y:.1f}" width="{w:.1f}" height="{h:.1f}" fill="{fill}" opacity="{op}"{s}/>'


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


def hatch_rect(x, y, w, h, op=0.3):
    return f'<rect x="{x}" y="{y}" width="{w}" height="{h}" fill="url(#hatch)" opacity="{op}"/>'


def border(w=2.6, op=1.0):
    """Heavy ink outline round the voxel face: each block reads as a block."""
    return f'<rect x="{w / 2}" y="{w / 2}" width="{T - w}" height="{T - w}" fill="none" stroke="{INK}" stroke-width="{w}" opacity="{op}"/>'


def line(d, w=2, op=1.0, col=INK):
    return gp.line(d, w, op, col)


# ------------------------------------------------------------------ row 0: ground
@tile("asphalt")
def _():
    return bg("#2b2b2e") + speckle(1, "#55555a", 90) + speckle(2, "#141416", 60) + grime(3, 0.25) + line("M6,40 L18,34 L22,44 L34,40", 1.2, 0.7)


@tile("asphalt_stripe_z")
def _():
    return TILES[0][1] + rect(29, -PAD, 6, T + 2 * PAD, "#c8bc8a", 0.9) + speckle(5, "#2b2b2e", 20, 0.6, 1.5)


@tile("asphalt_stripe_x")
def _():
    return TILES[0][1] + rect(-PAD, 29, T + 2 * PAD, 6, "#c8bc8a", 0.9) + speckle(6, "#2b2b2e", 20, 0.6, 1.5)


@tile("road_dash_x")
def _():
    return TILES[0][1] + rect(8, 29, 48, 6, "#c89a2a", 0.95) + speckle(7, "#2b2b2e", 14, 0.6, 1.5)


@tile("road_dash_z")
def _():
    return TILES[0][1] + rect(29, 8, 6, 48, "#c89a2a", 0.95) + speckle(8, "#2b2b2e", 14, 0.6, 1.5)


@tile("concrete")
def _():
    return (bg("#77736b") + speckle(9, "#5a5650", 70) + speckle(10, "#9a958a", 40) + grime(11, 0.18)
            + line("M0,0.8 L64,0.8 M0.8,0 L0.8,64", 2.5, 0.9) + line("M10,50 L20,46 L24,52", 1.2, 0.6))


@tile("curb")
def _():
    return bg("#8a857a") + speckle(12, "#5a5650", 50) + hatch_rect(0, 40, 64, 24, 0.5) + rect(0, 38, 64, 3, INK, 0.9) + border(2.2, 0.8)


@tile("grass")
def _():
    o = bg("#34402a") + speckle(13, "#4a5a34", 80, 0.8, 1.8) + speckle(14, "#1e2818", 50, 0.7, 1.6)
    r = random.Random(15)
    for _ in range(26):
        x, y = r.uniform(0, 64), r.uniform(0, 64)
        o += line(f"M{x:.1f},{y:.1f} L{x + r.uniform(-2, 2):.1f},{y - r.uniform(3, 6):.1f}", 1.2, 0.8, "#1a2214")
    return o + grime(16, 0.15)


# ------------------------------------------------------------------ row 1
@tile("dirt")
def _():
    return bg("#4a3826") + speckle(17, "#6a5236", 70, 0.8, 1.8) + speckle(18, "#2a1e14", 60) + grime(19, 0.2)


@tile("brick")
def _():
    o = bg("#4a2a20")
    for r_ in range(8):
        y = r_ * 8
        off = 0 if r_ % 2 == 0 else 8
        for c in range(-1, 5):
            x = c * 16 + off
            shade = ["#6a3424", "#5e2e22", "#723a28", "#62301e"][(r_ * 3 + c) % 4]
            o += rect(x + 0.8, y + 0.8, 14.4, 6.4, shade)
            o += rect(x + 0.8, y + 5.2, 14.4, 2, "#000", 0.25)
    o += f'<g opacity="0.9">{line("M0,8 L64,8 M0,16 L64,16 M0,24 L64,24 M0,32 L64,32 M0,40 L64,40 M0,48 L64,48 M0,56 L64,56", 1.2, 0.8)}</g>'
    return o + grime(20, 0.25) + hatch_rect(40, 0, 24, 64, 0.25) + border(2.6)


@tile("checker")
def _():
    # 2 x 2 checks per voxel face (a 25 cm tile at 0.5 m voxels) so the pattern reads at gameplay zoom
    o = bg("#b8ae94") + rect(0, 0, 32, 32, "#4a4a36") + rect(32, 32, 32, 32, "#4a4a36")
    o += line("M0,32 L64,32 M32,0 L32,64", 1.2, 0.7)
    return o + grime(21, 0.2, 9, "#3a2a14") + speckle(22, "#000", 30, 0.3)


@tile("drywall")
def _():
    return bg("#8a8270") + speckle(23, "#6a6250", 40) + grime(24, 0.18, 6, "#3a2a14") + hatch_rect(44, 0, 20, 64, 0.2) + border(2.2, 0.85)


@tile("bath_tile")
def _():
    o = bg("#b4b8b4")
    for i in range(1, 8):
        o += line(f"M0,{i * 8} L64,{i * 8} M{i * 8},0 L{i * 8},64", 0.9, 0.55, "#5a605c")
    return o + grime(25, 0.12, 5, "#4a4a2a") + border(2.2, 0.8)


@tile("carpet")
def _():
    return bg("#2e3644") + speckle(26, "#46506a", 140, 0.7, 1.4) + speckle(27, "#1a1e28", 90, 0.7, 1.4) + grime(28, 0.15)


@tile("wood_floor")
def _():
    o = bg("#5a3e26")
    for i in range(4):
        y = i * 16
        o += rect(0, y, 64, 15, ["#6a4a2e", "#5e4028", "#664630", "#5a3c24"][i])
        o += line(f"M{(i * 23) % 64},{y} L{(i * 23) % 64},{y + 15}", 1.2, 0.7)
        o += line(f"M4,{y + 5} Q30,{y + 2} 60,{y + 6}", 0.8, 0.35)
    return o + line("M0,16 L64,16 M0,32 L64,32 M0,48 L64,48", 1.4, 0.8) + grime(29, 0.15)


def siding(base, light, seed):
    o = bg(base)
    for i in range(8):
        y = i * 8
        o += rect(0, y, 64, 6, light, 0.9) + rect(0, y + 6, 64, 2, "#000", 0.35)
    return o + line("M0,8 L64,8 M0,16 L64,16 M0,24 L64,24 M0,32 L64,32 M0,40 L64,40 M0,48 L64,48 M0,56 L64,56", 1, 0.7) + grime(seed, 0.2) + hatch_rect(44, 0, 20, 64, 0.25) + border(2.4)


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
    o = bg(base)
    for r_ in range(6):
        y = r_ * 11
        off = 0 if r_ % 2 == 0 else 6
        for c in range(-1, 6):
            x = c * 12 + off
            o += gp.P([(x, y), (x + 12, y), (x + 11, y + 10), (x + 1, y + 10)], light, 1.4)
    return o + grime(seed, 0.3) + hatch_rect(0, 0, 64, 64, 0.18)


@tile("roof_dark")
def _():
    return shingles("#1c1a1c", "#2e2a2c", 33)


@tile("roof_red")
def _():
    return shingles("#2a1210", "#4a1e18", 34)


@tile("corp_panel")
def _():
    return (bg("#5e6266") + speckle(35, "#44484c", 40) + rect(0, 30, 64, 4, "#3a3e42") + line("M0,32 L64,32 M32,0 L32,64", 1.4, 0.8)
            + grime(36, 0.15) + hatch_rect(44, 0, 20, 64, 0.2) + border(2.6))


@tile("glass")
def _():
    return (bg("#18222e") + f'<polygon points="6,64 30,0 42,0 18,64" fill="#5a7890" opacity="0.35"/>'
            + f'<polygon points="36,64 52,0 56,0 40,64" fill="#8aa8c0" opacity="0.25"/>' + hatch_rect(0, 0, 64, 64, 0.15) + border(3.2))


@tile("metal")
def _():
    o = bg("#5a5e64")
    for i in range(0, 64, 4):
        o += line(f"M0,{i} L64,{i + 1}", 0.6, 0.25, "#8a8e96")
    return o + grime(37, 0.2) + hatch_rect(40, 0, 24, 64, 0.25) + border(2.4) + "".join(f'<circle cx="{x}" cy="{y}" r="1.6" fill="#2a2a2e"/>' for x, y in ((6, 6), (58, 6), (6, 58), (58, 58)))


@tile("frost")
def _():
    return bg("#9aa8b2") + speckle(38, "#d8e4ea", 90, 0.8, 1.6) + speckle(39, "#6a7a86", 40) + line("M8,10 L20,16 M40,40 L54,46 M10,48 L18,54", 1, 0.5, "#e8f0f4") + border(2.4, 0.8)


# ------------------------------------------------------------------ row 3
@tile("garage_door")
def _():
    o = bg("#6a6458")
    for i in range(4):
        o += rect(2, i * 16 + 2, 60, 12, "#7e7868") + hatch_rect(46, i * 16 + 2, 16, 12, 0.3)
    return o + line("M0,16 L64,16 M0,32 L64,32 M0,48 L64,48", 2, 0.9) + grime(40, 0.2) + border(2.6)


@tile("door")
def _():
    return (bg("#3e2818") + rect(8, 6, 48, 22, "#4e3420", 1, INK, 1.4) + rect(8, 34, 48, 24, "#4e3420", 1, INK, 1.4)
            + f'<circle cx="52" cy="32" r="2.4" fill="#b89a4a" stroke="{INK}" stroke-width="1"/>' + hatch_rect(40, 0, 24, 64, 0.25) + border(2.6))


@tile("wood")
def _():
    o = bg("#5e4028")
    r = random.Random(41)
    for i in range(7):
        y = i * 9 + r.uniform(-1, 1)
        o += line(f"M0,{y:.1f} Q32,{y + r.uniform(-3, 3):.1f} 64,{y:.1f}", 0.9, 0.45, "#2a1a0e")
    return o + grime(42, 0.15) + hatch_rect(44, 0, 20, 64, 0.2) + border(2.2, 0.9)


@tile("plastic_white")
def _():
    return bg("#b4b0a4") + grime(43, 0.15, 5, "#4a4030") + hatch_rect(44, 0, 20, 64, 0.2) + border(2.2, 0.9)


@tile("plastic_black")
def _():
    return bg("#1e1e22") + rect(4, 4, 56, 56, "#2a2a30") + line("M8,10 L24,10", 1.4, 0.6, "#5a5a66") + border(2.2)


@tile("cubicle")
def _():
    return bg("#3e4652") + speckle(44, "#56606e", 110, 0.7, 1.4) + speckle(45, "#262c36", 70, 0.7, 1.4) + rect(0, 0, 64, 5, "#8a8e94") + border(2.2)


@tile("locker")
def _():
    o = bg("#3e4a40") + rect(4, 4, 56, 56, "#4a584c", 1, INK, 1.4)
    for y in (10, 14, 18, 46, 50):
        o += rect(14, y, 36, 1.8, INK, 0.9)
    return o + rect(48, 28, 4, 10, "#9a9a8a", 1, INK, 1) + hatch_rect(44, 0, 20, 64, 0.25) + border(2.4)


@tile("counter")
def _():
    return bg("#6e6656") + speckle(46, "#8a8270", 50) + speckle(47, "#4a4436", 40) + rect(0, 0, 64, 6, "#8a826e") + border(2.2)


# ------------------------------------------------------------------ row 4
@tile("caution")
def _():
    o = bg("#c8a02a")
    for i in range(-2, 6):
        o += f'<polygon points="{i * 16},64 {i * 16 + 8},64 {i * 16 + 72},0 {i * 16 + 64},0" fill="{INK}"/>'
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
            o += rect(x, y + 17 - h, min(w, 62 - x), h, r.choice(cols), 1, INK, 0.9)
            x += w + 0.6
        o += rect(0, y + 17, 64, 3, "#6a6458", 1, INK, 1)   # shelf lip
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
        o += rect(0, y + 17, 64, 3, "#4a3a28", 1, INK, 1)
    return o + border(2.2)


@tile("sign_red")
def _():
    return bg("#6a1410") + rect(4, 20, 56, 24, "#d8c090", 0.25) + line("M10,32 L54,32", 4, 0.6, "#e8d0a0") + hatch_rect(44, 0, 20, 64, 0.25) + border(2.6)


@tile("lamp")
def _():
    return (bg("#e8c878") + f'<circle cx="32" cy="32" r="22" fill="#fff4c8" opacity="0.8"/>' + f'<circle cx="32" cy="32" r="12" fill="#ffffff" opacity="0.8"/>' + border(2.2, 0.8))


@tile("pallet_wood")
def _():
    o = bg("#3a2a18")
    for i in range(4):
        o += rect(0, i * 16 + 2, 64, 11, "#7a5a36", 1, INK, 1.2)
    return o + grime(52, 0.2)


@tile("cardboard")
def _():
    return (bg("#8a6a3e") + rect(0, 28, 64, 8, "#b8a070", 0.9) + line("M32,0 L32,28", 1.2, 0.6) + speckle(53, "#5a4426", 30)
            + hatch_rect(44, 0, 20, 64, 0.22) + border(2.2))


# ------------------------------------------------------------------ row 5
@tile("crosswalk")
def _():
    return TILES[0][1] + "".join(rect(4 + i * 16, -PAD, 8, T + 2 * PAD, "#c8c0a0", 0.85) for i in range(4))


@tile("driveway")
def _():
    return bg("#6a665e") + speckle(54, "#4a4640", 60) + speckle(55, "#8a857a", 40) + grime(56, 0.2) + line("M0,1 L64,1", 2, 0.8)


@tile("hedge")
def _():
    o = bg("#1e2a18")
    r = random.Random(57)
    for _ in range(40):
        x, y = r.uniform(-4, 68), r.uniform(-4, 68)
        o += f'<circle cx="{x:.1f}" cy="{y:.1f}" r="{r.uniform(3, 6):.1f}" fill="{r.choice(["#2e3e22", "#3a4a2a", "#263420"])}" stroke="{INK}" stroke-width="0.8"/>'
    return o + hatch_rect(0, 0, 64, 64, 0.2)


@tile("leaves")
def _():
    o = bg("#202c1a")
    r = random.Random(58)
    for _ in range(46):
        x, y = r.uniform(-4, 68), r.uniform(-4, 68)
        o += f'<polygon points="{x:.1f},{y - 4:.1f} {x + 4:.1f},{y:.1f} {x:.1f},{y + 4:.1f} {x - 4:.1f},{y:.1f}" fill="{r.choice(["#34462a", "#2a3a22", "#4a5a30"])}" stroke="{INK}" stroke-width="0.7"/>'
    return o + hatch_rect(0, 0, 64, 64, 0.2)


@tile("bark")
def _():
    o = bg("#2e2218")
    for i in range(0, 64, 7):
        o += line(f"M{i},0 Q{i + 3},32 {i - 1},64", 1.4, 0.8)
    return o + speckle(59, "#4a3a28", 40)


@tile("bedding")
def _():
    return bg("#5a4a6a") + rect(0, 0, 64, 18, "#c8bca4", 1, INK, 1.2) + line("M0,30 Q32,26 64,32 M0,46 Q32,42 64,48", 1.2, 0.6) + hatch_rect(44, 0, 20, 64, 0.25) + border(2.2)


@tile("freezer_glass")
def _():
    return bg("#2a3e4a") + products(60).replace(bg("#2a2620"), "") + rect(0, 0, 64, 64, "#9ac8e0", 0.25) + f'<polygon points="8,64 26,0 34,0 16,64" fill="#e0f0f8" opacity="0.25"/>' + border(3.2)


@tile("elevator")
def _():
    o = bg("#6a6e74")
    for i in range(0, 64, 3):
        o += line(f"M{i},0 L{i},64", 0.5, 0.25, "#9aa0a8")
    return o + rect(31, 0, 2, 64, INK) + hatch_rect(44, 0, 20, 64, 0.25) + border(2.8)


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
        # Unity UV rect of the inner tile (origin bottom-left)
        u0 = (cx + PAD) / (COLS * cell)
        u1 = (cx + PAD + T) / (COLS * cell)
        v1 = 1 - (cy + PAD) / (rows * cell)
        v0 = 1 - (cy + PAD + T) / (rows * cell)
        tiles.append({"name": name, "index": i, "u0": round(u0, 6), "v0": round(v0, 6), "u1": round(u1, 6), "v1": round(v1, 6)})
    svg = (f'<svg xmlns="http://www.w3.org/2000/svg" width="{W}" height="{H}" viewBox="0 0 {COLS * cell} {rows * cell}">'
           f'{gp.DEFS}{"".join(parts)}</svg>')
    html = os.path.join(outdir, "_atlas.html")
    with open(html, "w", encoding="utf-8") as f:
        f.write('<!doctype html><html><head><meta charset="utf-8"><style>html,body{margin:0;background:#000;overflow:hidden}svg{display:block}</style></head><body>' + svg + "</body></html>")
    png = os.path.join(outdir, "voxel_atlas.png")
    subprocess.run([gp.EDGE, "--headless=new", "--disable-gpu", "--hide-scrollbars", f"--user-data-dir={os.path.join(outdir, '_edge_atlas')}",
                    f"--window-size={W},{H}", f"--screenshot={png}", "file:///" + html.replace("\\", "/")], capture_output=True, timeout=180)
    os.remove(html)
    import shutil
    shutil.rmtree(os.path.join(outdir, "_edge_atlas"), ignore_errors=True)
    if not os.path.exists(png):
        raise RuntimeError("atlas render failed")
    with open(os.path.join(outdir, "atlas.json"), "w", encoding="utf-8") as f:
        json.dump({"columns": COLS, "rows": rows, "tilePx": T * SCALE, "cellPx": cell * SCALE, "tiles": tiles}, f, indent=1)
    print("atlas", W, "x", H, len(TILES), "tiles")


if __name__ == "__main__":
    main()
