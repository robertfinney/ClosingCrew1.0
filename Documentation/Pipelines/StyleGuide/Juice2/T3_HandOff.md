# Juice Pass 2, T3: Crew and customer art (LEV-82): hand-off

**Author:** Lead Artist
**Branch:** `ticket/LEV-82-crew-customer-art` (based on `ticket/LEV-79-aesthetics-audit` at `a6d14103`)
**Findings:** A18, A7, A45, A43, A11, A44 (from `AestheticsAudit.md`)
**Files touched** (only the T3 row of the audit's section 3 table):
- `trunk/Tools/CharacterArt/generate_parts.py`
- `trunk/Assets/ClosingCrew/Scripts/Characters/CharacterLook.cs`
- new `trunk/Assets/ClosingCrew/Scripts/Characters/CrewFootRing.cs` (+ `.meta`)
- `trunk/Assets/ClosingCrew/Scripts/Actors/Customer.cs`
- `trunk/Assets/ClosingCrew/Art/Shaders/Resources/ClosingCrewSpriteRecolor.shader`
- `trunk/Assets/ClosingCrew/Scripts/Editor/CharacterPipelineBuilder.cs`
- this hand-off and the previews in `T3_Previews/`

No Unity was run. Nothing in `Art/Characters/Parts` was re-rendered: the production renderer needs Microsoft Edge on Windows. All art was judged with resvg previews built from the same SVG the generator writes (see **Previews**).

---

## A18 (do this first): shared renderer, heavier contour and hatching

**This changes the renderer shared with T4 (enemies) and T6 (VFX).** They inherit it automatically. They don't need to edit anything, but they must re-render after this branch is merged.

What changed in `Tools/CharacterArt/generate_parts.py`:

| Change | Where | Before → after |
|---|---|---|
| Hatch pattern | constants `:26`, pattern in `DEFS` (search `id="hatch"`) | spacing 4.5 → **9**, width 1.1 → **2.4**, opacity 0.55 → **0.7** |
| Shadow slabs | `SLAB_LIFT, SLAB_MAX` `:27`, `slab()` `:41-42` | every slab is **+0.12 darker**, capped at 0.58 (0.38 → 0.50, 0.45 → 0.57, head 0.32 → 0.44). Slabs already at 0.58 or above are unchanged. |
| Silhouette outer contour | `OUTER_SW` `:23`, filter `#outer` `:607-611`, `NO_OUTER` / `outer_contour()` `:616-620`, `render()` `:623-628` | New. Every rendered part gets an ink `#15110C` band round its **outside edge only**. The edge reads as a **12-unit** stroke (6 units outside the polygon edge); inner lines stay `SW = 7`. How it works: the part's alpha is thresholded at 0.5, dilated by `(OUTER_SW - SW) / 2` = 2.5 units, flooded with ink and put under the art. |
| Bbox padding | `PAD = 4` `:25`, `render()` `:623` | Every sprite is 4 art units (8 px) larger on each side, so the thicker contour is never clipped. Pivots are still computed from the padded bbox and written to `parts.json`, so bone positions don't move. |

Parts that keep only the 7-unit line (`NO_OUTER`, `outer_contour()`):
- the contact `shadow`
- eyes and `iris`
- every `facial_*` (interior face features)
- `hair_shaved*` and `hair_mohawk*`: their stipple gaps would fill with ink
- the UI and preview icons
- the enemy `backlight` halo, which T4 is removing under A13

**For T4 / T6:**
- `generate_enemy_parts.py` calls `gp.render`, so every enemy part gets the outer contour. Any part that must not have it can be added from the enemy generator with `gp.NO_OUTER.add("name")` (or `|=` a set).
- `generate_vfx.py` has its own `render()`, so it only inherits the new hatch pattern through `gp.DEFS`. It does not get the outer contour unless T6 wraps its cells in `filter="url(#outer)"`.
- I previewed enemy parts through the new renderer (tee torsos, zombie heads, worm head) and they render cleanly.

Numbers at the 10/10 bar (ortho 7, 1080p → 77 px per world unit; 1 art unit = 0.005 world units = 0.39 px):
- outer contour: 3.5 units inside + 6 units outside = 9.5 units ≈ **3.7 px** (bar: ≥3 px)
- hatch gap: (9 - 2.4) × 0.39 ≈ **2.5 px** (bar: ≥2 px)

**Needs Unity:** a re-render, then a capture at ortho 5.5 and 7 (`04b_Customers`, `GameplayZoom_Ortho12`, the night shots). Customers draw with enemy-pipeline parts, so their contour arrives with T4's re-render.

## A7: side-facing crew no longer shrink to a sliver

- `generate_parts.py`:
  - new `torso_side(back, front, chest)` `:127-153` draws the shirt in profile, facing +x, with a collar, a name tag on the chest, a side seam, a shoulder blade, folds, the shadow slab on the back half (lit from the front like `head_side`) and a warm rim on the chest edge.
  - new parts `torso_m_side` (≈76 units deep, `:163`) and `torso_f_side` (≈68 units deep with a bust, `:167`).
- `CharacterLook.cs`:
  - `:247-249`: in side view the torso slot uses `<torso>_side` when the library has it (`profileTorso`).
  - `:271-273`: with the profile torso, `bodyX 1.0`, `shoulderX 0.45`, `hipX 0.5`, as the audit asked.
  - `:276-281`: the front-view armor and hips are squeezed to the profile depth. `ProfileArmorX = 0.74` and `ProfileHipsX = 0.8` are at `:69-70`.
  - A library built before the new parts falls back to the old squash values, so nothing breaks before the re-render.
- Preview: the side figure is about **76 %** of the front figure's width (bar: ≥75 %). Before, it was about 50 %.

**Needs Unity:**
- check `CharacterLineup` and `05_Night` / `07_NightMist` side-on.
- **ArmorDress has no profile armor art** (not a T3 file): a vest or riot armor in profile is the front sprite at 0.74 width. If it looks wrong, it is a follow-up for the armor/item owner (a `_side` piece).

## A45: crew are told apart at a glance

- **Foot ring:** new component `Characters/CrewFootRing.cs`.
  - A ring 0.6 m across at 60 % alpha in the HUD swatch colour (`Art.SlotColors[slot]`), with an ink edge inside and out. It is drawn flat on the ground 0.045 above the feet, just over the blob shadow.
  - It hides when the crew member is dead.
  - The ring texture is built procedurally, and it draws with `ClosingCrewSpriteRecolor` with `_Amount 0` as a plain unlit sprite. That shader lives in `Resources`, so it ships in builds and needs no new asset.
  - It is attached by `CrewFootRing.Ensure(rig)` at the end of `CharacterLook.ApplyDirection` (`CharacterLook.cs:299`). Only a rig whose parent has a `CrewMember` gets one, so customers, enemies and editor previews never do, and nothing is added in edit mode.
  - **LAN:** the colour is read from `CrewMember.slot`, which every PC already gets from the host's crew identity (`NetSession`: `c.Identity.slot = c.slot`). No new replication is needed, and a late slot change is picked up in `LateUpdate`.
- **Warm rim** `#E07A4A`: fully opaque and 5 units wide (`RIM, RIM_W` `:32`) on the front torso (`:120`), the new side torso (`:140`) and the sleeve (`:174`). Before, it was 4 units at 0.75.

**Needs Unity:**
- `05b_StoreFrontNight` (red shirt against the red neon)
- `20_FourPlayerHuddle` / `20b_FourPlayerNight`: four rings, and LAN on a second PC to confirm the colours match
- whether the ring sorts over the blob shadow and under the feet (it should, by distance, like the shadow)

## A43: crew idle breathes

`CharacterPipelineBuilder.cs:272-279` (the `Idle` clip):

| | Before | After |
|---|---|---|
| Loop | 2 s | **1.6 s** |
| Bob | 0.008 | **0.028** |
| Torso sway | 1.2° | **3°** |
| Breathing scale Y | 1.015 | **1.03** |
| Head counter-tilt | | -3.5° |
| Arms | | swing a few degrees more |

The audit asked for a bob of 0.025. I used **0.028** because 0.025 is only 1.9 px at ortho 7, under the ≥2 px bar. 0.028 gives 2.2 px at ortho 7 and 2.7 px at 5.5. Only the crew clip changed; `EnemyPipelineBuilder` is T4's file.

**Needs Unity:** Character Pipeline **Build All** regenerates `Idle.anim`. Then check that the idle doesn't look jittery next to the walk blend.

## A11: customers no longer look like the mob

- **Shader** `ClosingCrewSpriteRecolor.shader:68-70`. Three tones replace `clean = _Tint * saturate(lum * _Gain)`:
  - the **cloth** is `lerp(_Floor 0.7, 1, saturate(lum * _Gain))` of the tint, as the audit asked
  - pixels between `_InkLum 0.05` and `_ClothLum 0.2` blend down to `_InkTone 0.12` of the tint, so the ink lines and hatching stay near ink. The audit's formula alone would have turned the ink into 77 % of the tint and lost the outlines.
  - I measured the NPC tee, hoodie and long-sleeve sprites: ink ≈0.05, slabs ≈0.13-0.15, cloth 0.22-0.35.
  - New properties: `_Floor`, `_InkLum`, `_ClothLum`, `_InkTone` (`:17-20`).
- **Shirts** `Customer.cs:219-229`: `#C9B98A #D9C27A #A8B07A #7FA3A8 #9C8FB0 #E2DCC4 #8FB0C8 #B8AC7A`. **Two changes from the audit**, both because its own rule is ≥40° of hue from crew red `#8A1A14`:
  - its `#B8A07A` is only 34° away, so I used `#B8AC7A` (45°)
  - its `#E6DCC6` is only 38° away, so I used `#E2DCC4` (45°, the same bone at a glance; the preview still shows `#E6DCC6`)
  - all eight are now 42°-176° from the red
- The salmon and pink shirts that darkened toward crew red are gone.
- The basket stays the secondary cue (unchanged).
- Preview: `T3_Previews/A11_CustomerShirts_OldTop_NewBottom.png` (the NPC tee recoloured through both formulas in Python).

**Needs Unity:** `04b_Customers` next to `Enemy/Captures/EnemyLineup.png`. The grey-tee shopper vs the Looter must be told apart with no labels.

## A44: every customer has their own build

`Customer.cs:230-232` (constants), `:322-328` (`SpawnBody`):
- each customer's sprite body is scaled by height ×0.92-1.08 and width ×0.90-1.15
- this is drawn from the same `System.Random` as the look (seed `shirt × 256 + skin + 911`), **after** the shirt draw, so every earlier draw (and so the look) is unchanged
- **LAN:** clients spawn with the host's shirt/skin indices, so they roll the same build
- the scale goes on the rig's own transform; `CharacterRig.Facing` keeps `|x|` when it mirrors

**Needs Unity:** a crowd capture (`04b_Customers`). Check that the basket card still sits at the hand on wide customers.

---

## Render and build steps for the Studio Director (Windows)

1. Merge `ticket/LEV-82-crew-customer-art`.
2. Re-render **all** crew parts. Every part changed under A18, and the two side torsos are new:
   `python trunk/Tools/CharacterArt/generate_parts.py trunk/Assets/ClosingCrew/Art/Characters/Parts`
3. In Unity: **Closing Crew → Character Pipeline → Build All**. This imports the new parts and `parts.json`, and regenerates `Idle.anim` and the crew prefabs.
4. Tell T4 and T6 that A18 has landed, so they can do their final re-renders:
   - enemies: `python trunk/Tools/EnemyArt/generate_enemy_parts.py trunk/Assets/ClosingCrew/Art/Enemies/Parts`, then the Enemy Pipeline **Build All**. Customers use these parts, so their contour and hatching arrive here.
   - VFX: T6's `generate_vfx.py` run.
5. Run the PlayMode suite. Nothing in T3 changes a test-facing API.
6. Re-capture:
   - `04b_Customers`, `05_Night`, `05b_StoreFrontNight`, `05c_FireAndShock`, `07_NightMist`
   - `GameplayZoom_Ortho12`, `CharacterLineup`
   - the requested `20_FourPlayerHuddle` / `20b_FourPlayerNight` (rings, and LAN if possible)
   - a fresh `Character/Captures/Game_Crew.png`

## Previews (resvg, not the production Edge render)

- `T3_Previews/A7_A18_A45_CrewParts_Before.png` / `_After.png`: a front figure, a side figure, the front torso, the side torsos (male, female), the head and the sleeve, before and after.
- `T3_Previews/A11_CustomerShirts_OldTop_NewBottom.png`: old shirts and shader on top, new on the bottom.

## Left undone, with reasons

- **No production PNGs or `parts.json`:** Edge is Windows-only (step 2 above).
- **Profile armor art:** `ArmorDress.cs` and the item art are outside T3's files. See the A7 note.
- **The customer body itself** is enemy-pipeline art, so its contour and hatching come from T4's re-render with this renderer. T3 changes only its shirt colour, shader and build.
