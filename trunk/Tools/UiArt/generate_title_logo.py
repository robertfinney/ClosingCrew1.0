"""
Closing Crew title logo: an original grocery-store-chain sign that is melting.

Old-school Americana: a red enamel supermarket sign (block shadow, cream trim with an ink pinstripe, house hatching,
corner stars) with "Closing Crew" in a 1950s script (Lobster) under a baseball-tail swash, a vintage double outline
(ink, cream, ink) and a deep block shadow, a slab-serif (Alfa Slab One) "FRESH TILL THE END" ribbon and a leaf sprig.

The lettering, the swash and the sign's bottom edge melt. Each drip hangs from the lowest ink of the letter column it
starts in (read from the rendered text mask) and begins inside the letter. Letters, swash and drips are merged into
ONE alpha mask with a gooey blur-and-threshold pass (smooth fillets where a drip leaves a letter), then the original
crisp letters are laid back over it; every outline and shadow is grown from that single mask, so the drips flow out
of the letters with no seam.

Drawn on an HTML canvas and screenshotted by headless Microsoft Edge to a transparent PNG (the same renderer as the
item and character art). Usage, from the repo root:

    python trunk/Tools/UiArt/generate_title_logo.py [out.png]

On Linux or macOS set CC_BROWSER to a Chromium-family binary (Chrome, chrome-headless-shell). The drip layout is
seeded (default 1956, the shipped logo); CC_LOGO_SEED=<n> tries another layout without changing the default.

Default output: trunk/Assets/ClosingCrew/Art/UI/Resources/UiArt/TitleLogo.png
"""
import os
import subprocess
import sys
import tempfile
import time

# Headless Edge on Windows; set CC_BROWSER to any Chromium-family binary (Chrome, chrome-headless-shell) elsewhere.
EDGE = os.environ.get("CC_BROWSER") or r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"
HERE = os.path.dirname(os.path.abspath(__file__))
TRUNK = os.path.normpath(os.path.join(HERE, "..", ".."))
FONT = os.path.join(HERE, "fonts", "Lobster-Regular.ttf")              # SIL OFL 1.1 (fonts/OFL-lobster.txt)
FONT_BOLD = os.path.join(HERE, "fonts", "AlfaSlabOne-Regular.ttf")    # SIL OFL 1.1 (fonts/OFL-alfaslabone.txt)
DEFAULT_OUT = os.path.join(TRUNK, "Assets", "ClosingCrew", "Art", "UI", "Resources", "UiArt", "TitleLogo.png")
W, H = 1800, 800

PAGE = r"""<!DOCTYPE html><html><head><meta charset="utf-8"><style>
@font-face { font-family: Script; src: url("FONT_URL"); }
@font-face { font-family: Slab; src: url("FONT_BOLD_URL"); }
html, body { margin: 0; padding: 0; background: transparent; overflow: hidden; }
canvas { display: block; }
</style></head><body><canvas id="c" width="WIDTH" height="HEIGHT"></canvas><script>
const W = WIDTH, H = HEIGHT;
const INK = '#15110c', RED = '#c8321f', RED_DARK = '#7e1a12', CREAM = '#f4e7c6', CARAMEL = '#e2bd7c', GREEN = '#4f8f34', GREEN_DARK = '#2f5c1f';
let seed = SEED;
function rnd() { seed = (seed * 1664525 + 1013904223) % 4294967296; return seed / 4294967296; }

// ------------------------------------------------------------------ mask helpers (every shape is an alpha mask)
function mk() { const c = document.createElement('canvas'); c.width = W; c.height = H; return c; }
function shape(fn) { const c = mk(), x = c.getContext('2d'); x.fillStyle = '#000'; x.strokeStyle = '#000'; x.lineJoin = 'round'; x.lineCap = 'round'; fn(x); return c; }
function union() { const c = mk(), x = c.getContext('2d'); for (const m of arguments) x.drawImage(m, 0, 0); return c; }
// Gooey merge: blur, then a steep alpha ramp. Concave joints (where a drip meets a letter) fill with a smooth fillet.
function goo(mask, blur, cut) {
  const c = mk(), x = c.getContext('2d');
  x.filter = 'blur(' + blur + 'px)'; x.drawImage(mask, 0, 0); x.filter = 'none';
  const d = x.getImageData(0, 0, W, H), a = d.data;
  for (let i = 3; i < a.length; i += 4) { const v = (a[i] - cut) * 10 + 128; a[i] = v < 0 ? 0 : v > 255 ? 255 : v; a[i - 3] = a[i - 2] = a[i - 1] = 0; }
  x.putImageData(d, 0, 0); return c;
}
function tint(mask, color) { const c = mk(), x = c.getContext('2d'); x.drawImage(mask, 0, 0); x.globalCompositeOperation = 'source-in'; x.fillStyle = color; x.fillRect(0, 0, W, H); return c; }
// Outline ring: the mask grown by r px (stamped round a few circles), in one colour.
function grow(mask, r, color) {
  const t = tint(mask, color), c = mk(), x = c.getContext('2d');
  x.drawImage(t, 0, 0);
  for (const f of [1, 0.72, 0.42]) for (let a = 0; a < 360; a += 10) x.drawImage(t, Math.cos(a * Math.PI / 180) * r * f, Math.sin(a * Math.PI / 180) * r * f);
  return c;
}
function paintOn(layer, fn) { const x = layer.getContext('2d'); x.save(); x.globalCompositeOperation = 'source-atop'; fn(x); x.restore(); return layer; }
function hatchLines(x, spacing, alpha) { x.strokeStyle = 'rgba(21,17,12,' + alpha + ')'; x.lineWidth = 3; for (let i = -H; i < W + H; i += spacing) { x.beginPath(); x.moveTo(i, H); x.lineTo(i + H * 0.8, 0); x.stroke(); } }

// A drip hanging from (x, y): a neck of width w that sags down len px and ends in a round bulb.
function drip(x, cx, y, w, len) {
  const hw = w / 2, neck = hw * 0.6, bulb = hw * 0.92, yEnd = y + len;
  x.beginPath(); x.moveTo(cx - hw, y);
  x.bezierCurveTo(cx - hw, y + len * 0.25, cx - neck, y + len * 0.45, cx - neck, yEnd - bulb);
  x.arc(cx, yEnd - bulb * 0.35, bulb, Math.PI * 1.1, Math.PI * -0.1, true);
  x.bezierCurveTo(cx + neck, y + len * 0.45, cx + hw, y + len * 0.25, cx + hw, y);
  x.closePath(); x.fill();
}
function droplet(x, cx, cy, r) { x.beginPath(); x.moveTo(cx, cy - r * 2.2); x.quadraticCurveTo(cx + r * 1.05, cy - r * 0.5, cx + r, cy); x.arc(cx, cy, r, 0, Math.PI); x.quadraticCurveTo(cx - r * 1.05, cy - r * 0.5, cx, cy - r * 2.2); x.fill(); }
function star(x, cx, cy, r) { x.beginPath(); for (let i = 0; i < 10; i++) { const a = -Math.PI / 2 + i * Math.PI / 5, rr = i % 2 ? r * 0.45 : r; x.lineTo(cx + Math.cos(a) * rr, cy + Math.sin(a) * rr); } x.closePath(); x.fill(); }
function lowestIn(mask, x0, yMax) { const d = mask.getContext('2d').getImageData(Math.round(x0), 0, 1, H).data; for (let y = Math.min(H - 1, yMax); y > 0; y--) if (d[y * 4 + 3] > 200) return y; return -1; }

// ------------------------------------------------------------------ the sign
const S = { x0: 110, x1: 1690, yTop: 112, ySide: 186, yBot: 540, r: 46 };
function signPath(x, inset) {
  const x0 = S.x0 + inset, x1 = S.x1 - inset, yb = S.yBot - inset, ys = S.ySide + inset, yt = S.yTop + inset, r = S.r;
  x.beginPath(); x.moveTo(x0 + r, yb);
  x.lineTo(x1 - r, yb); x.quadraticCurveTo(x1, yb, x1, yb - r);
  x.lineTo(x1, ys + r); x.quadraticCurveTo(x1, ys, x1 - r, ys - 4);
  x.quadraticCurveTo((x0 + x1) / 2, yt - (ys - yt) * 0.9, x0 + r, ys - 4);
  x.quadraticCurveTo(x0, ys, x0, ys + r);
  x.lineTo(x0, yb - r); x.quadraticCurveTo(x0, yb, x0 + r, yb); x.closePath();
}

function leaf(x, px, py, len, ang, fill) {
  x.save(); x.translate(px, py); x.rotate(ang);
  x.beginPath(); x.moveTo(0, 0);
  x.bezierCurveTo(len * 0.3, -len * 0.42, len * 0.75, -len * 0.38, len, 0);
  x.bezierCurveTo(len * 0.75, len * 0.3, len * 0.3, len * 0.34, 0, 0); x.closePath();
  x.lineWidth = 12; x.strokeStyle = INK; x.lineJoin = 'round'; x.stroke(); x.fillStyle = fill; x.fill();
  x.beginPath(); x.moveTo(len * 0.08, 0); x.quadraticCurveTo(len * 0.5, -len * 0.06, len * 0.9, 0); x.lineWidth = 5; x.stroke();
  x.restore();
}

async function draw() {
  await document.fonts.load('200px Script'); await document.fonts.load('48px Slab');
  const ctx = document.getElementById('c').getContext('2d');

  // ---- the name's masks and drip plan come first, so the sign's drips can keep clear of the name's
  const text = 'Closing Crew', tx = W / 2, ty = 392;
  let size = 250; ctx.font = size + 'px Script';
  size = Math.round(size * 1180 / ctx.measureText(text).width);
  const font = size + 'px Script';
  ctx.font = font; const tw = ctx.measureText(text).width, left = tx - tw / 2, right = tx + tw / 2;
  const letters = shape(x => { x.font = font; x.textAlign = 'center'; x.textBaseline = 'alphabetic'; x.fillText(text, tx, ty); });
  // the tail: leaves the bottom of the "C", sweeps under the word and tapers to a point past the "w"
  const swash = shape(x => {
    const y0 = ty + 26;
    x.beginPath(); x.moveTo(left + 40, y0 - 22);
    x.bezierCurveTo(left + 160, y0 + 44, right - 380, y0 + 24, right + 20, y0 - 30);
    x.arc(right + 22, y0 - 22, 8, -Math.PI / 2, Math.PI / 2);
    x.bezierCurveTo(right - 380, y0 + 52, left + 170, y0 + 74, left + 40, y0 - 22);
    x.closePath(); x.fill();
  });
  const word = union(letters, swash);
  // Name drips in an irregular rhythm (no picket fence): uneven gaps, half short, a quarter medium, a quarter long,
  // the long ones fatter and some shedding a droplet. Each hangs from the lowest ink in its column: the swash where it
  // runs under the word, else a letter that reaches the baseline.
  const namePlan = [];
  for (let px = left + 36 + rnd() * 30; px < right - 30;) {
    const yL = lowestIn(letters, px, ty + 20), yS = lowestIn(swash, px, H - 1);
    const yLow = Math.max(yS, yL > ty - 26 ? yL : -1);
    if (yLow < 0) { px += 6; continue; }
    const r = rnd(), kind = r < 0.5 ? 0 : r < 0.75 ? 1 : 2;
    const len = kind === 0 ? 40 + rnd() * 50 : kind === 1 ? 100 + rnd() * 60 : 180 + rnd() * 80;
    const w = kind === 0 ? 16 + rnd() * 8 : kind === 1 ? 20 + rnd() * 10 : 28 + rnd() * 10;
    namePlan.push({ px, y: yLow - 22, w, len, drop: kind === 2 && rnd() < 0.6 && yLow + len < 700 });
    px += 90 + rnd() * 120;
  }

  // ---- sign + its melting bottom edge, merged into one shape
  const plate = shape(x => { signPath(x, 0); x.fill(); });
  // sign drips stay at least 30 px (plus both half-widths) from every name drip, so no cream bulb lands on a red root
  const clear = (px, w) => namePlan.every(d => Math.abs(d.px - px) >= 30 + (w + d.w) / 2);
  const plateDrips = shape(x => {
    for (let px = S.x0 + 70 + rnd() * 40; px < S.x1 - 70;) {
      const big = rnd() < 0.35, w = big ? 42 + rnd() * 16 : 22 + rnd() * 14, len = big ? 140 + rnd() * 70 : 50 + rnd() * 70;
      if (!clear(px, w)) { px += 8; continue; }
      drip(x, px, S.yBot - 24, w, len);
      px += 60 + rnd() * 150;
    }
  });
  const signAll = union(plate, goo(union(plate, plateDrips), 7, 110));
  const signRing = grow(signAll, 8, INK);
  for (let k = 14; k >= 1; k--) ctx.drawImage(signRing, k * 0.75, k);   // block shadow
  ctx.drawImage(signRing, 0, 0);
  const signFill = tint(signAll, RED);
  paintOn(signFill, x => {
    hatchLines(x, 22, 0.15);
    const g = x.createLinearGradient(0, S.yBot - 130, 0, S.yBot + 200); g.addColorStop(0, 'rgba(126,26,18,0)'); g.addColorStop(1, 'rgba(126,26,18,0.9)');
    x.fillStyle = g; x.fillRect(0, S.yBot - 130, W, 400);
  });
  ctx.drawImage(signFill, 0, 0);
  // enamel sign trim: a cream border with an ink pinstripe inside it
  ctx.lineJoin = 'round';
  signPath(ctx, 24); ctx.lineWidth = 10; ctx.strokeStyle = CREAM; ctx.stroke();
  signPath(ctx, 38); ctx.lineWidth = 3; ctx.strokeStyle = INK; ctx.stroke();
  // corner stars on the sign
  ctx.fillStyle = INK; star(ctx, 206, 270, 30); star(ctx, 1594, 470, 30);
  ctx.fillStyle = CREAM; star(ctx, 206, 270, 22); star(ctx, 1594, 470, 22);

  // ---- the name: retro script with a baseball-tail swash, lettering + swash + drips as ONE shape
  const drips = shape(x => {
    for (const d of namePlan) {
      drip(x, d.px, d.y, d.w, d.len);
      if (d.drop) droplet(x, d.px + (rnd() - 0.5) * 4, d.y + d.len + 26 + rnd() * 18, d.w * 0.3);
    }
  });
  const nameAll = union(word, goo(union(word, drips), 5, 115));
  // vintage double outline (ink, cream, ink) and a deep block shadow
  const outer = grow(nameAll, 15, INK);
  for (let k = 14; k >= 1; k--) ctx.drawImage(outer, k * 0.7, k);
  ctx.drawImage(outer, 0, 0);
  ctx.drawImage(grow(nameAll, 10, CREAM), 0, 0);
  ctx.drawImage(grow(nameAll, 5, INK), 0, 0);
  // two-tone fill: cream at the top melting into caramel at the bottom, with a glint along the top edges
  const fill = tint(nameAll, CREAM);
  paintOn(fill, x => {
    const g = x.createLinearGradient(0, ty - 90, 0, ty + 160); g.addColorStop(0, 'rgba(226,189,124,0)'); g.addColorStop(1, 'rgba(226,189,124,1)');
    x.fillStyle = g; x.fillRect(0, ty - 90, W, H);
  });
  ctx.drawImage(fill, 0, 0);
  const glint = tint(nameAll, '#ffffff'), gx = glint.getContext('2d');
  gx.globalCompositeOperation = 'destination-out'; gx.drawImage(nameAll, 5, 6);  // keep only a sliver along the top-left edges
  ctx.globalAlpha = 0.85; ctx.drawImage(glint, 0, 0); ctx.globalAlpha = 1;

  // ---- leaf sprig on the sign's top right shoulder (the fresh-produce mark)
  leaf(ctx, 1548, 200, 120, -2.2, GREEN); leaf(ctx, 1554, 198, 104, -1.15, '#6aae47'); leaf(ctx, 1550, 202, 84, -2.95, GREEN_DARK);
  ctx.beginPath(); ctx.moveTo(1550, 204); ctx.quadraticCurveTo(1558, 236, 1542, 256); ctx.lineWidth = 10; ctx.strokeStyle = INK; ctx.lineCap = 'round'; ctx.stroke();

  // ---- the ribbon over the top of the sign, in a slab serif
  const rw = 680, rh = 78, rx = W / 2 - rw / 2, ry = 46;
  function tail(dir) {
    const bx = dir < 0 ? rx + 30 : rx + rw - 30, ox = dir * 116;
    ctx.beginPath(); ctx.moveTo(bx, ry + 22); ctx.lineTo(bx + ox, ry + 22); ctx.lineTo(bx + ox - dir * 36, ry + 22 + rh / 2); ctx.lineTo(bx + ox, ry + 22 + rh); ctx.lineTo(bx, ry + 22 + rh); ctx.closePath();
    ctx.lineWidth = 12; ctx.strokeStyle = INK; ctx.stroke(); ctx.fillStyle = GREEN_DARK; ctx.fill();
  }
  tail(-1); tail(1);
  ctx.beginPath(); ctx.moveTo(rx, ry); ctx.quadraticCurveTo(W / 2, ry - 26, rx + rw, ry); ctx.lineTo(rx + rw, ry + rh); ctx.quadraticCurveTo(W / 2, ry + rh - 26, rx, ry + rh); ctx.closePath();
  ctx.lineWidth = 12; ctx.strokeStyle = INK; ctx.stroke(); ctx.fillStyle = GREEN; ctx.fill();
  ctx.font = '40px Slab'; ctx.textAlign = 'center'; ctx.textBaseline = 'middle'; ctx.lineJoin = 'round';
  const tag = 'FRESH TILL THE END', tagY = ry + rh / 2 - 6, sx = ctx.measureText(tag).width / 2 + 34;
  ctx.lineWidth = 9; ctx.strokeStyle = INK; ctx.strokeText(tag, W / 2, tagY);
  ctx.fillStyle = CREAM; ctx.fillText(tag, W / 2, tagY);
  // the flanking stars are drawn, not typed: the slab font has no star glyph, so a fallback font varied by OS
  for (const d of [-1, 1]) { ctx.fillStyle = INK; star(ctx, W / 2 + d * sx, tagY + 1, 21); ctx.fillStyle = CREAM; star(ctx, W / 2 + d * sx, tagY + 1, 14); }
  document.title = 'done';
}
draw();
</script></body></html>"""


def render(out):
    page = (PAGE.replace("FONT_URL", "file:///" + FONT.replace("\\", "/"))
            .replace("FONT_BOLD_URL", "file:///" + FONT_BOLD.replace("\\", "/"))
            .replace("SEED", os.environ.get("CC_LOGO_SEED", "1956")).replace("WIDTH", str(W)).replace("HEIGHT", str(H)))
    work = tempfile.mkdtemp(prefix="cc_logo_")
    html = os.path.join(work, "logo.html")
    with open(html, "w", encoding="utf-8") as f:
        f.write(page)
    png = os.path.join(work, "logo.png")
    # Headless Edge can write the screenshot and then never exit: wait for the PNG to settle, then kill only this one.
    proc = subprocess.Popen([EDGE, "--headless=new", "--disable-gpu", "--hide-scrollbars", "--default-background-color=00000000",
                             "--allow-file-access-from-files", "--virtual-time-budget=4000",
                             f"--user-data-dir={os.path.join(work, '_edge')}",
                             f"--window-size={W},{H}", f"--screenshot={png}", "file:///" + html.replace("\\", "/")],
                            stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    last, stable, deadline = -1, 0, time.time() + 90
    while time.time() < deadline:
        if proc.poll() is not None and os.path.exists(png):
            break
        size = os.path.getsize(png) if os.path.exists(png) else -1
        stable = stable + 1 if size > 0 and size == last else 0
        last = size
        if stable >= 4:
            break
        time.sleep(0.5)
    if proc.poll() is None:
        if os.name == "nt":
            subprocess.run(["taskkill", "/PID", str(proc.pid), "/T", "/F"], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        else:
            proc.kill()
    if not os.path.exists(png):
        raise SystemExit("Edge wrote no screenshot")
    os.makedirs(os.path.dirname(os.path.abspath(out)), exist_ok=True)
    with open(png, "rb") as src, open(out, "wb") as dst:
        dst.write(src.read())
    print("wrote", out, W, "x", H)


if __name__ == "__main__":
    render(sys.argv[1] if len(sys.argv) > 1 else DEFAULT_OUT)
