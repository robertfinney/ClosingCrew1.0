# Juice Pass 2, T8 hand-off: main-menu backdrop and title logo (LEV-87)

**Owner:** Technical Artist · **Findings:** A6, A40 (generator part) · **Branch:** `ticket/LEV-87-menu-backdrop-logo`
**Files touched** (all in the T8 row of `AestheticsAudit.md` section 3):
- `trunk/Assets/ClosingCrew/Scripts/UI/MenuBackdrop.cs`
- `trunk/Tools/UiArt/generate_title_logo.py`
- `trunk/Assets/ClosingCrew/Art/UI/Resources/UiArt/TitleLogo.png` (re-rendered; same 1800×800 size, so the `.meta` is unchanged)
- This hand-off and `T8_Previews/`.

The previews in `T8_Previews/` come from the real code, not mock-ups:
- **Backdrop:** `MenuBackdrop.cs` compiled with .NET 8 against small UnityEngine stand-ins (same `Color.Lerp` clamping and `Color32` rounding) and its `Paint()` written to PNG.
- **Logo:** the generator run with headless Chromium (`chrome-headless-shell`) on Linux.
- **Menu mock:** the menu text didn't render in the mock (headless Chromium has no fonts), so its labels, tagline and button captions are blank. Their boxes and the gold rule are at the `GameHUD.DrawMainMenu` coordinates.

| Preview | What it shows |
|---|---|
| `MainMenu_Mock_After.png` | The backdrop and new logo with `GameHUD.DrawMainMenu`'s layout: the 945×420 logo, the 0.18 glow, the tagline band, the gold rule at y 478 and the buttons from y 496. Compare with `Captures/Juice2_Before/01_MainMenu.png`. |
| `Backdrop_After_1920x1080.png` | The painted scene at 1:1, without the drifting mist layers or the centre veil. |
| `Backdrop_Detail_Sign_2x.png` | The "Shop N Drop" neon sign at 2×. |
| `Backdrop_Detail_StoreLeft_1to1.png` | Ink, hatching, awning, shelves, lamps and cars at 1:1. |
| `TitleLogo_Before_After.png` | Left: the shipped logo. Right: the new one (same sign, new drip rhythm). |

---

## A6. Main-menu backdrop: blurry, ink-free, plate behind the tagline, "minus" sign

**What changed** (`MenuBackdrop.cs`):
- **Resolution** (`:17`, `:330-374`): the scene is painted once at **1920×1080** (was 768×432 stretched 2.5×), so it is 1:1 on a 1080p menu.
  - The smooth part (lamp halos and cones, neon glow, store spill, moon halo, ground mist; `Air`, `:119-139`) is sampled every 4 px and interpolated.
  - The inked shapes (`Base`, `:143-328`) are evaluated at every pixel, with 1 px antialiasing.
- **Film grain** (`Compose`, `:104-115`): ±1.5 %, monochrome. Ink keeps most of its weight through the mist and takes little of the added light, so edges stay crisp.
- **Ink edge** in `#15110C` on every shape (`Inked`/`Line` helpers, `:462-480`):
  - 3 px on the store silhouette, windows and moon
  - 4 px on the sign box
  - 2.5 px on the cars and awning
  - 2 px on the lamp heads
  - lamp poles, arms and pylon posts are solid `#0A0908` ink
- **Hatching** at a 6 px pitch (`Hatch`, `:483`):
  - under the roof on the store front, about 25 % at the top, fading out lower down (`:193`)
  - on the moon's shadow side (`:177`)
  - on the cars' lower flanks (`:271`)
  - plus brick courses on the wall (`:192`)
- **Store** (`:182-244`):
  - brick front with a moonlit cornice lip and pilasters
  - crew-red and bone **striped awning** with a scalloped hem (Americana grocery)
  - lit windows with stocked shelves behind ink mullions
  - double doors with push bars
- **Layout vs text** (`:56`): the roofline moved from y 443 (exactly behind the tagline) to **v 0.487 (y 526)**, behind the middle of the first button. The raised step is now a low parapet at the left (x 211-422, top y 499), clear of all text. **No backdrop edge sits in the tagline band y 402-480.**
- **Neon sign reads "Shop N Drop"** (`:301-327`, glyphs `:395-457`):
  - an inked enamel box (x 1469-1718, y 216-389) on two posts
  - a neon border tube around "Shop N" over "Drop" in tube lettering
  - tubes in `#FF3A2A` with a **2 px white-hot core** and their red light on the enamel
  - see the deviation below on why tube strokes replace `UiSkin.TitleFont`
- **Street lamps** (`:277-299`): angled, ink-outlined cobra heads with a sodium rim and a glowing lens, on curved arms. Poles are 3 px: 2 px `#0A0908` plus a 1 px warm rim light on the store side. The two inner lamps sit at u 0.21 and 0.95 (was 0.27 and 0.73), so no pole runs through the tagline or subtitle.
- **Cars** (`:245-275`): inked body, cabin and wheels, a sodium rim on the shoulder, dark glass with a reflection, hatched flanks, contact shadows, and parking-lot lines. They moved so no lamp pole crosses a car (`:53`).
- **Moon and stars** (`:150-180`): a hatched, inked moon top-left and sparse stars, kept out of the title column.
- **Drifting mist** (`Draw`, `:75-78`): 0.30/0.22 → 0.24/0.18 alpha, starting lower (h 0.42/0.55), so the tagline band stays clean and the ink isn't fogged. The centre veil is unchanged.

**Checked here:**
- Compiles with zero warnings (C# 9, against UnityEngine stand-ins).
- All of `StyleGuideTests.MainMenuBackdropIsAMistyStoreAtNight` passes on the real code:

  | Assertion | Threshold | Value |
  |---|---|---|
  | Texture size | `Width`×`Height` | ✓ |
  | Sky max at (0.5, 0.05) | < 0.06 | 0.025 |
  | Neon r−g at (0.83, 0.285) | > 0.3 | 0.385 |
  | Lamp r at (0.05, 0.36) | > 0.5 | 0.951 |
  | Mist wrap mode | `Repeat` | ✓ |

- `Draw` still allocates nothing per frame.

**Deviation from the audit's wording:** the audit asked for "Shop N Drop" in `UiSkin.TitleFont`. A dynamic font's glyph atlas lives on the GPU and can't be read back for the one-time CPU paint. Drawing a GUI label over the texture would sit above the mist and veil, and would drift from the art under `ScaleAndCrop` at other aspect ratios. Real neon signs are bent tubes anyway, so the sign uses tube-stroke lettering painted into the scene. If you want the Kingthings Serifique face on the sign, it needs a baked glyph mask (a small generated PNG). Say if you want that.

**Needs Unity to verify:**
1. **Paint time at menu load:** about **340 ms** warm on desktop .NET 8 (about 600 ms on the first, JIT-compiled call); the old 768×432 paint took about 150-250 ms. Please measure the first menu frame on the **WebGL build and the Mobile quality level**.
   - If the hitch is too long there, the fix stays inside this file: paint rows over a few frames, or paint 1280×720 on Mobile. Either needs `StyleGuideTests` to read `Scene.width` rather than the const, which is outside T8's row.
   - Memory: the texture is 8.3 MB (RGBA32), plus an 8.3 MB temporary array during the paint.
2. Re-capture `01_MainMenu` at 1920×1080, plus one ultrawide and one 4:3 window. `ScaleAndCrop` crops the sides at 4:3, so the right lamp at u 0.95 goes off-screen there; the sign stays on screen.
3. Run the PlayMode suite (`StyleGuideTests`, `MainMenuLogoTests`).

---

## A40 (generator part). Logo drips read as a picket fence; cream bulbs land on red roots

**What changed** (`generate_title_logo.py`, single merged alpha mask kept):
- **Order** (`:112-143`): the name's masks and its drip plan are now built **before** the sign, so the sign's drips can avoid the name's.
- **Name-drip rhythm** (`:129-142`):
  - gaps are `90 + rnd()*120` px (was `64 + rnd()*90`)
  - lengths: **50 % short (40-90 px), 25 % medium (100-160 px), 25 % long (180-260 px)**
  - long drips are fatter (28-38 px), and 60 % of them shed a separate droplet
  - every planned drip is drawn (the old 15 % skip is gone)
  - long drips are capped at 260 px (the audit said up to 280) and droplets only fall above y 700, so nothing reaches the tagline under the logo
- **Sign drips stay clear** (`:146-155`): at least **30 px plus both half-widths** from every name-drip x, so no cream bulb lands on a red root.
- **Merged mask unchanged** (`:182`): letters, swash, drips and droplets are still one mask (`union(word, goo(union(word, drips)))`), and every outline and shadow is grown from it, so the drips flow out of the letters with no seam. Droplets sit inside the same mask, so they get the same double outline.
- **Seed** (`:47`, `:229`): the drip layout is seeded with **1956**, picked from 8 seeds for the best asymmetry: one long drip with a droplet under "Clo", medium drips under "si" and "ew", and short drips between. `CC_LOGO_SEED` tries others without editing the file.
- **Ribbon stars drawn as shapes** (`:215-219`): the slab font has no ★ glyph, so Edge used a fallback font and the stars varied by machine. They are now inked cream stars, so the render is the same on every OS.
- **Portable renderer** (`:31`, `:250-255`): `CC_BROWSER` overrides the hard-coded Edge path, and the stuck-browser kill uses `taskkill` on Windows and `proc.kill()` elsewhere. The Windows default behaviour is unchanged.

**Checked here:**
- Rendered with headless Chromium. Re-running the generator gives a byte-identical `TitleLogo.png`.
- The output is 1800×800 RGBA, so `MainMenuLogoTests` (Resources path, width > 512, aspect 1800/800) is unaffected.
- Before regenerating, I confirmed the unchanged script reproduced the shipped logo on Linux apart from the ★ fallback glyphs.

**Left for T7 (not my file):** the audit's other A40 item, lowering the logo glow alpha from 0.18 to 0.10, is a one-line change in `GameHUD.cs:323`, which belongs to T7. With the new backdrop, the glow is subtle against the dark sky either way.

**Needs Unity to verify:** a Unity import of the new PNG, then the `01_MainMenu` re-capture.

---

## Steps for the Studio Director

1. Merge `ticket/LEV-87-menu-backdrop-logo`. It only touches the T8 files.
2. Optional: re-render the logo on Windows to confirm it matches. From the repo root, run `python trunk/Tools/UiArt/generate_title_logo.py`. It should reproduce the committed `TitleLogo.png`; on Windows, Edge's anti-aliasing may differ by a pixel or two.
3. In Unity: let `TitleLogo.png` re-import, then run **Build All** and the **PlayMode suite**. Check that `StyleGuideTests.MainMenuBackdropIsAMistyStoreAtNight` and `MainMenuLogoTests` pass.
4. Note the main menu's first-frame time on **WebGL** and on the **Mobile quality level** (see A6, item 1).
5. Re-capture `01_MainMenu` (1920×1080) for the evaluator.

## Nothing else left undone
Both findings are implemented in full except the two items above that belong to T7 or need your call: the glow alpha (T7) and the Kingthings face on the sign (optional).
