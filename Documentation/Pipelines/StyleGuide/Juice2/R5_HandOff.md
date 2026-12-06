# Juice Pass 2, Round 2, R5: Crew and customer read (LEV-101) — hand-off

**Owner:** Lead Artist. **Branch:** `ticket/LEV-101-crew-read`, from `main` at `2ebd3ccd`.
**Closes:** D20, D22, A7 (profile armor art), A18 (outer stroke 12), A44 (blob shadow follows width), A45 (via Q1: a slot-coloured shoulder patch), and the D5 clean-up (`CrewFootRing.cs` deleted).
**Measured against:** area 3 in `EvaluationRound1.md` §1.1: hatch ≥2 px apart, contour ≥3 px, side ≥75 %, and crew, customer and mob told apart.
**The user's decisions followed:** no ground ring under anyone (none added; the blob shadow stays). Q1 = a slot-coloured patch on the crew sprite.

Paths are relative to `trunk/`. `S/` = `Assets/ClosingCrew/Scripts/`. Unity was not run: this agent can't run Unity or Edge, and no SVG renderer was available, so there are **no previews** this time. Every visual claim below needs the Studio Director's render and capture.

## Files touched (all in R5's row, plus one new script for Q1)

| File | Change |
|---|---|
| `Tools/CharacterArt/generate_parts.py` | D20, A18, Q1 sprites, A7 profile armor |
| `Assets/ClosingCrew/Art/Shaders/Resources/ClosingCrewSpriteRecolor.shader` | D22 |
| `S/Characters/CharacterLook.cs` | A7 profile armor fit, Q1 hook |
| `S/Characters/CrewSlotPatch.cs` (+ `.meta`), **new** | Q1 patch (replaces the ring component) |
| `S/Characters/CrewFootRing.cs` (+ `.meta`), **deleted** | D5 clean-up |
| `S/Actors/Customer.cs` | A44 |
| `Documentation/.../Juice2/R5_StyleGuideTests.patch`, **new** | a PlayMode test for R5. It is a patch, not applied: `Tests/` is not in R5's row. |

`S/Editor/CharacterPipelineBuilder.cs` needed no change: Build All imports every sprite listed in `parts.json`, so the four new parts arrive with no extra code.

---

## Per item

### D22: customers' shirts don't reach the screen (Major). **Root cause found and fixed.**
- **Cause.** The project renders in **linear** colour space (`ProjectSettings/ProjectSettings.asset:49`, `m_ActiveColorSpace: 1`). The recolour shader's thresholds are sRGB numbers: `_InkLum` 0.05 and `_ClothLum` 0.2. But it measured luminance on the **linear** texel. Measured that way:
  - The navy tee (`#2C3C5C`, `Tools/EnemyArt/generate_enemy_parts.py:69`) has luminance 0.046. That is under `_InkLum`, so the whole shirt took the 0.12 **ink tone**: tint × 0.12, a near-black navy, olive or teal.
  - The tee's dark slab (`#1C2840`) is 0.022, which gives the same result.
  - The grey hoodie (`#5A5E68`) is 0.112, giving tone 0.38, a dark grey.
  - In sRGB the same pixels give tones 0.92 / 0.68 / 1.0, which is what the T3 preview (computed in sRGB) showed.
  - That matches the evaluation exactly: "dark grey, navy, olive and teal".
- **Fix** (`ClosingCrewSpriteRecolor.shader:41,70-84`):
  - Include `Color.hlsl`.
  - In linear projects, convert the texel and `_Tint` with `LinearToSRGB`, then do the luminance and the tone ramp in sRGB.
  - Convert the result back with `SRGBToLinear`.
  - In a gamma project the shader is unchanged (`UNITY_COLORSPACE_GAMMA`).
  - The flash term is unchanged.
- No outer garment or mask was involved. `Customer.DressClean` (`Customer.cs:349-364`) already recolours the torso, the sleeves and the long-sleeve forearms, and the hit flash keeps the material (`CharacterRig.BeginWhite` only swaps the plain sprite shader).
- **Needs Unity:** re-capture `04b_Customers`, `05b_StoreFrontNight` and `05d`. Shoppers should wear sand, wheat, sage, teal, lavender, bone, sky and straw. Check on one WebGL/Mobile build too: `LinearToSRGB` is a few ALU ops per shirt pixel.

### D20: the hatch stroke is half-clipped, and the filter region clips (Minor)
- `generate_parts.py:643`: the hatch line is at `x1 = x2 = HATCH/2` (it was 0, on the tile edge, so 1.2 of 2.4 units showed).
- `generate_parts.py:633-637, 662-666`: the filter regions.
  - **Why.** A percentage region is measured on the path geometry **without its stroke**. So the old ±10 % cut both the SW/2 ink and the dilation off small parts: a 22-unit neck kept 2.2 units of the 8.5 it needs.
  - **What changed.** `render()` now builds its defs with `defs_for()`, which sets **both** `#jag` and `#outer` to `filterUnits="userSpaceOnUse"` over the whole canvas (the viewBox). Nothing inside a sprite can be clipped by a filter any more.
  - The module-level `gp.DEFS` that other generators embed now defaults to ±25 % (it was ±10 %).
  - Applying this to `#jag` as well goes beyond the report's ask: the jag filter clipped the stroke in the same way.
- **The shared renderer, for R6 (enemies), R2/Juice (VFX), R3 (map) and R7 (items):**
  - **Enemies** (`generate_enemy_parts.py` calls `gp.render`) get everything automatically: the centred hatch, the full-canvas filter regions, the 12-unit contour (A18 below) and `PAD` 10. **Re-render all enemy sheets after merging R5.**
  - **But `Tools/EnemyArt/boss_parts.py:60`** has its own `bhatch` pattern with the same `x1="0"` defect. R6 should move it to `BOSS_HATCH/2`. The comment at `boss_parts.py:55` (`4.5 * ART_UNIT`) is also stale, since `gp.HATCH` is 9.
  - **VFX** (`generate_vfx.py:606`) and the **map** (`generate_textures.py:1054`) embed `gp.DEFS`. They get the centred hatch and the ±25 % jag region on the next run. Their own patterns are untouched: `generate_textures.py:41` `hatchf` still has `x1="0"` (that's R3's).
  - **Items** (`generate_item_parts.py:764-769`) carry a **separate copy** of DEFS: hatch `x1="0"` at spacing 4.5, and jag ±10 %. Nothing from R5 reaches them. If R7 wants the fix, it must apply the same two changes there.

### A18: the outer contour should be a 12-unit stroke (the report measured 9.5)
- `generate_parts.py:25-28, 648`.
  - **The bug.** The visible edge band is SW/2 inside the path + SW/2 outside + the dilation radius. The old radius `(OUTER_SW − SW)/2` = 2.5 gave 3.5 + 3.5 + 2.5 = 9.5 units.
  - **The fix.** The radius is now `OUTER_GROW = OUTER_SW − SW` = 5, giving a 12-unit band.
- **Expected size on screen.** 12 art units × 2 px/unit at PPU 400 = 0.06 world units. At ortho 7 and 1080p (77 px per unit) that is **≈4.6 px**, so the ≥3 px bar holds with margin.
- **`PAD`** went from 4 to 10 (`:27`). The ink now reaches 8.5 units outside the path, plus the jag wobble.
  - Every crew and enemy sprite grows by 12 px per side. Pivots are recomputed from the padded box (`render()`), so placement doesn't move.
  - Side-vs-front width is unchanged in art units. In pixels the A7 ratio is now `torso_m_side` 216 px against `torso_m` 256 px, about 84 %.
- **Needs Unity:** `CharacterLineup` and `GameplayZoom_Ortho12`, plus a crop at ortho 7. Watch for small parts (hands, the neck, the hair crests) turning into ink blobs. If one does, add it to `NO_OUTER`.

### A7: side crew read narrow; profile armor was the front sprite at 0.74
- **Art.** `generate_parts.py:560-575` adds **`armor_vest_side`** and **`armor_riot_side`**: the Safety Vest and Riot Armor drawn in profile over `torso_m_side`, facing +x, with the shadow slab on the back like the side torso.
- **Code.** `CharacterLook.cs:72-74, 300-336`:
  - `ArmorSidePiece = "side"`.
  - `ProfileArmorSprite(rig)` looks first for a catalog armor's **`side`** piece (`ItemDefinition.Piece("side")`), then for the library's `<front sprite>_side`.
  - `FitProfileArmor(rig)` puts that sprite on the Armor slot at **full width** in the side views. If there is none, it keeps the old 0.74 squeeze.
  - It runs at the end of `ApplyDirection`.
  - `ArmorDress.Apply` (not R5's file) puts the front sprite back on every gear refresh. So `CrewSlotPatch.LateUpdate` re-fits when it sees the Armor sprite change (`CrewSlotPatch.cs:101-108`).
- **Left for R7 / Item Gen.** Catalog armors (`gear_<ID>`, `Tools/ItemArt/item_parts_armor.py`) still have no profile art, so they keep the 0.74 squeeze. **The contract:** a `gear_<ID>_side` piece in the `torso_m_side` frame (Torso joint at 0,0, back at x −34, chest at +38, facing +x). The code picks it up with no further change.
- The body side ratio (83-88 %, `bodyX`/`shoulderX`/`hipX`) is unchanged. The bar is met in the art; the "looks narrow in play" note needs the `CharacterLineup` / `Directions_AllCharacters` re-capture to judge.

### A45 via Q1: crew told apart by a slot-coloured shoulder patch
- **Art.** `generate_parts.py:577-590` adds two sprites in the **sleeve's frame** (shoulder joint at 0,0). Both are in `NO_OUTER`, so they keep a thin ink line and don't get the 12-unit blob.
  - `slot_patch_rim`: bone `#E8DCC0` with a 4-unit ink line. It looks the same for every slot, so **P1's red patch still separates from the red shirt** (the report's "P1 red merges" note).
  - `slot_patch`: a white inset with a faint fold line, tinted in Unity.
- **Code: the new `S/Characters/CrewSlotPatch.cs`.**
  - `CharacterLook.ApplyDirection` calls `CrewSlotPatch.Ensure(rig)` (`CharacterLook.cs:306`).
  - `Ensure` only acts while playing, only on a rig under a `CrewMember`, and only when the library has `slot_patch` (before the re-render it does nothing).
  - It adds a rim renderer and a fill renderer as children of **both** `Sleeve_L` and `Sleeve_R`.
  - **Every frame** it:
    - copies the sleeve's `sortingOrder`;
    - colours the fill `Art.SlotColors[slot] × sleeve.color`, so it follows the far-arm BackShade, the red hit tint and the corpse fade;
    - stays visible when armor hides the sleeve but the upper arm shows.
  - **Sorting.** The patches share the sleeve's order and sit −0.001/−0.002 local z toward the camera (the card faces the camera along −z; `CharacterBillboard.cs:100`). So they draw over the sleeve and still under the weapon, item and hand, which are the next orders up.
  - **LAN.** The colour comes from `CrewMember.slot`, which every PC already gets from the host, so nothing new is replicated.
  - **Not covered:** the patch doesn't go white in the hit flash, since it isn't one of the rig's registered parts. That is minor.
- **Size on screen.** About 27 × 27 art units ≈ 0.07 world ≈ **5 px at ortho 7**, plus the bone rim. It is small, as the user asked. If it doesn't read in `20_FourPlayerHuddle`, scale it up: `PATCH`/`PATCH_IN` in the generator.
- **Needs Unity:**
  - capture gap 20: `20_FourPlayerHuddle` and `20b_FourPlayerNight`;
  - a P1 close-up in front of the red neon (`05b`);
  - a check that the patch is on the near sleeve in all 8 directions, and on the far sleeve where it shows.

### D5 clean-up
- `S/Characters/CrewFootRing.cs` and `.meta` are **deleted** (`git rm`). No code or test referenced them: `CharacterLook` no longer calls them.
- The recolour shader's header no longer mentions it.
- `PlaceBossAura` belongs to R6 and was not touched.

### A44: the blob shadow follows the build
- `Customer.cs:246-248, 305, 310-327`: `SpawnBody` returns the rolled width as an `out` value, and the shadow is `BlobShadow.Attach(c.transform, 1.0f * width)`. Its diameter is now 0.9-1.15 m with the build.
- The RNG draw order is unchanged, so looks and builds stay LAN-identical and the existing "same seed, same look" test is unaffected.
- The fallback with no body uses width 1.

---

## Render and build steps for the Studio Director (Windows)

1. Merge `ticket/LEV-101-crew-read`.
2. Re-render **all** crew parts. Every part changes: the contour, PAD and hatch all changed, and four parts are new.
   `python trunk/Tools/CharacterArt/generate_parts.py trunk/Assets/ClosingCrew/Art/Characters/Parts`
   It should print `wrote 85 sprites + parts.json`.
3. In Unity: **Closing Crew → Character Pipeline → Build All**. This imports the new parts and `parts.json`, and rebuilds the library and the crew prefabs.
4. Unity recompiles the shader on import. No material asset holds the recolour shader: customers create theirs at runtime.
5. Tell **R6** (Enemy Gen) and **R2** (Juice, VFX) that D20/A18 have landed, so they can do their final re-renders:
   - enemies: `python trunk/Tools/EnemyArt/generate_enemy_parts.py trunk/Assets/ClosingCrew/Art/Enemies/Parts`, then the Enemy Pipeline **Build All**. Customers and the mob use these parts.
   - VFX: `generate_vfx.py`. The map (R3) picks up the hatch change on its next texture run.
   - Pass on the `boss_parts.py:60` (R6) and `generate_item_parts.py:764-769` (R7) notes above.
6. Optional: apply `Documentation/Pipelines/StyleGuide/Juice2/R5_StyleGuideTests.patch` (`git apply`).
   - It adds `StyleGuideTests.CrewWearSlotPatchesAndShopperShadowsFollowTheBuild`, which checks the Q1 patch's order and colour, the A7 armor fit and the A44 shadow width.
   - It was written without running Unity, so treat its first run as a check of the test too.
7. Run the PlayMode suite. No existing test references the deleted `CrewFootRing` or a changed signature. `Customer.SpawnBody` is private.
8. Re-capture:
   - `04b_Customers`, `05b_StoreFrontNight` and `05d` (D22 shirts)
   - `20_FourPlayerHuddle` and `20b_FourPlayerNight` (Q1)
   - `CharacterLineup`, `Directions_AllCharacters`, `GameplayZoom_Ortho12` and `Game_Crew` (A7, A18, D20), plus one crew member in riot armor facing sideways
   - a 100 % crop at ortho 7 of a crew member's shirt slab (the hatch lines should be ≥2 px apart and full width)

## Left undone, with reasons

| Item | Why |
|---|---|
| Profile art for **catalog** armors (`gear_<ID>_side`) | `Tools/ItemArt/*` belongs to R7/LEV-89. The code is ready for it (contract in A7 above). |
| Hatch fixes in `boss_parts.py`, `generate_item_parts.py` and the map's `hatchf` | They are other tickets' files (R6, R7, R3). Exact lines are listed in D20. |
| Patch white hit flash | It would need `CharacterRig` (not in R5's row) to register extra renderers. The patch already takes the red hit tint. |
| Previews, renders, captures, tests | This environment has no Unity, Edge or SVG renderer. Steps 2-8 above. |
| Tests in the repo | `Tests/` is not in R5's row, so the test ships as a patch (step 6). |
