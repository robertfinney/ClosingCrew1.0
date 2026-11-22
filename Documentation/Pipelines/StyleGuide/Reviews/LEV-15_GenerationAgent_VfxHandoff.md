**Batch 4a: VFX sprite-sheet generator is ready for review**

- Clone: `/paperclip/work/LEV-13b`. The old `/paperclip/work/LEV-13` has been removed.
- Branch: `ticket/LEV-13b-vfx-art`. Not pushed.
- Commit: `28e20a0e` "Style Guide batch 4a (items p, q): VFX sprite-sheet generator"
- Changed files: one new file, `trunk/Tools/VfxArt/generate_vfx.py`. Nothing else is touched.

**What it does**
- It reuses the CharacterArt helpers the same way `generate_textures.py` does: `gp.DEFS`, `#jag`, `gp.INK`, `gp.pts`, `gp.EDGE`.
- SCALE is 2 px per art unit.
- Each sheet renders through headless Edge with `--default-background-color=00000000` and `html,body{background:transparent}`. I also added `--force-device-scale-factor=1` so Windows display scaling can't change the PNG size.
- `subprocess.run` is wrapped in `try/except TimeoutExpired`, and the run still succeeds if Edge wrote a fresh PNG before timing out. After each render it reads the PNG header and warns if the size is wrong.

**Sheets**
| Sheet | Layout | Content |
|---|---|---|
| `fire_flipbook.png` | 4x4 @ 256 px (1024x1024) | 4 inked tongues over an orange middle and a yellow core, with a white-hot sliver and a hatched shadow slab on the right flank plus one at the base. Licks tear off the tips and rise, and embers drift up. Every motion is a whole number of sine cycles per loop, so frame 15 flows back into frame 0. |
| `fire_embers.png` | 4x1 @ 64 px | An ember chip, a small flare, a 4-point spark and a cluster of 3 chips. |
| `electric_arcs.png` | 4x2 @ 256x128 | 8 different bolts built by midpoint displacement, each with 1-3 forks and the occasional twig. Both ends sit on the mid-line, so arcs chain end to end. Strokes are layered as blurred `#12B84A` glow, thin `#0a3a1c` edge ink, `#3CFF7A`, then a `#E8FFF0` core. |
| `electric_orb.png` | 2x2 @ 128 px | A radial alpha halo, two soft jagged rings, 6-8 radial forked sparks per frame, a green ball and a mint star with a white centre. |
| `electric_sparks.png` | 4x1 @ 64 px | A zigzag zap, a forked Y, an impact starburst and a small crackle with flecks. |

`vfx.json` holds each sheet's file, columns, rows, frameWidth, frameHeight, frames, pivot and blend. Fire and embers use `alpha`; the electric sheets use `additive`.
- Fire pivot is `(0.5, 0.0547)`, which sits exactly on the flame base at art y = 121 of 128.
- Arc pivot is `(0, 0.5)`, the left end of the bolt.
- Orb and sparks pivot at the centre.

**Self-checks (here, without Edge)**
- `py_compile` passes.
- All 5 sheet SVGs were written to /tmp and parse with `xml.etree`.
- Sheet sizes and frame counts match the brief.
- Each frame cell sits at `x = (i % cols) * fw`, `y = (i // cols) * fh`.
- Frame 16 produces exactly the same SVG as frame 0, so the loop has no seam.
- Output is deterministic across runs.
- I previewed the sheets with resvg (installed under /tmp, not in the repo) on dark backgrounds and adjusted tongue width, valley depth, the glow filter region and the bolt height limits until nothing clipped.

**What to check on Windows**
1. Run `python trunk/Tools/VfxArt/generate_vfx.py trunk/Assets/ClosingCrew/Art/VFX`. It should produce 5 PNGs and `vfx.json`, and print no size warnings.
2. Check that the PNGs have alpha. The fire should read at 60-120 px on screen.
3. Check that the `#glow` blur (`feGaussianBlur`) looks soft in Edge, the same as in my resvg preview.
4. Import settings: Sprite (Multiple), grid slice by frame size, no compression artefacts on the glow. In the shader, use alpha blend for the fire sheets and additive for the electric ones.
5. `--svg-only` writes the SVGs instead of PNGs if you want a quick look in a browser.