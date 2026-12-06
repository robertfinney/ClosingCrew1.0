# Juice Pass 2, Round 2, R3: Map grid, night pools, car lights, lamp cores, back-room floor (LEV-99)

**Owner:** Environment Artist. **Branch:** `ticket/LEV-99-map-night` (from `main` at `815407ac`).
**Closes (row R3 of `EvaluationRound1.md` §4):** A8b, A2 (pool contrast), A8 (back-room concrete and checker variety), A10/D6, D7.
**Conventions:** `S/` = `trunk/Assets/ClosingCrew/Scripts/`, `T/` = `trunk/Tools/`. Line numbers are at the branch head.
**Not run here:** Unity, compiling, the PlayMode suite and the atlas render. This container has no C# compiler, no Edge and no SVG renderer, and `voxel_atlas.png` is an LFS pointer in the clone. Every C# change was checked by reading it against the code it calls. The generator was imported and its tile list built with Python (72 tiles, 8 × 9 cells). The Studio Director needs to render, build, test and capture (see §3).

Touched: `T/MapArt/generate_textures.py`, `S/Maps/MapGenerator.cs`, `S/Maps/MapProps.cs`, `S/Maps/VoxelPalette.cs`, `S/Maps/NightGlow.cs`. `S/Gameplay/MapStoreBuilder.cs` and `S/Editor/MapPipelineBuilder.cs` needed no change. One test outside the row needs a one-line change: it is shipped as `R3_StyleGuideTests.patch` (see §2). The u-boat cart code in `LotPropModels.cs` was not touched.

---

## 1. Per item: what changed

### A8b: the per-voxel tile border is now a faint seam (the main area-1 blocker)
- `T/MapArt/generate_textures.py:111-121`: `border()` now draws at **0.7 × the width and 0.4 × the opacity** (`BORDER_WIDTH`, `BORDER_OPACITY`). The default border was 2.6 units of full ink: two neighbouring faces made a line about 3 px wide at play zoom, as strong as the InkEdge contour. It is now 1.8 units at 0.4 opacity, a seam that keeps blocks readable while the ink pass outlines the objects. All 30+ tiles that call `border()` (brick, siding, drywall, metal, products, lockers, cardboard…) change together.
- `:293-300` (concrete): the full-ink joint on two edges (2.5 units, 0.9) is now one faint edge (1.0, 0.25).
- `:708` (driveway): the control joint is 1.4 / 0.4 (was 2 / 0.8).
- Not changed: the truck box's ink frame (one picture per whole side, not per voxel), and car roofs (they never had a border).
- **Why now:** the ticket allows A8b because T1's ink pass is merged and on. The evaluation's ink on/off capture pair (gap A) is still useful to confirm the balance (§3).

### A8: the back-room floor and the checker no longer repeat a motif
- **Concrete** `:287-300`: new `concrete_base()`. The base tile lost the lip-shaped ink mark that sat on every 0.5 m voxel (12_BackRoom). Its stain is smaller and fainter (radius 6 → 4, 0.15 → 0.08), it has fewer scuffs, and its grime stays inside the tile (`inner_grime`) so blotches aren't cut at voxel edges.
- **New tile `concrete_worn`** `:1060-1070`: a pale trowel patch, a pallet-jack tyre track and an oil spot, all placed away from the base tile's marks. It fills the **one free cell** of the 8 × 9 atlas (index 71). So the atlas keeps its size and **every other tile keeps its UVs**: meshes baked before the re-render stay valid.
  - `S/Maps/VoxelPalette.cs:20, 35, 53`: `VoxelTile.ConcreteWorn`, `TileCount` 72, and curb sides like `Concrete`.
  - `S/Maps/MapGenerator.cs:569`: the store's back room mixes it in on 1 voxel in 3, by a cell hash (`VaryFloor`). `:872` (house garages) and `:978` (office lobbies) do the same. The hash doesn't use the shared rng, so map layouts are unchanged.
  - Ground concrete (sidewalks, plazas) is **not** varied, because `MapPipelineTests:162` and `:469` expect `VoxelTile.Concrete` there. It still gains the quieter base tile.
- **Checker** `:364-374`: the chipped grout corner at the **centre** of every voxel and the 14 dark scuffs were the repeating motif. Now there are 6 faint scuffs and inside-the-tile grime. The chip moved to `checker_worn` (`:1006`), off-centre. The sales floor keeps its 1-in-3 `checker_worn` mix (`MapGenerator.cs:568`).

### A2: night pools with dark gaps
- `S/Maps/MapGenerator.cs:686-693`: `CeilingLights(b, 4f, 16f, 8f, 0.6f, 26f, 32f)`. This is the evaluation's fallback: range 0.6 × 16 = **9.6 m** (was 11.2) and intensity **26** (was 22).
- URP smooth-window falloff on the floor 4 m below a fixture:

  | Floor point | Old (11.2 m, 22) | New (9.6 m, 26) |
  |---|---|---|
  | Under a fixture | 1.33 | 1.53 |
  | 4 m out | 0.60 | 0.63 |
  | 6 m out | 0.29 | 0.23 |
  | Midway between two fixtures (8 m), both counted | 0.19 | 0.04 |

  The old pool stayed bright far out, so the 8 m gaps were barely darker than the rims, which matches the "even wash" in 05_Night. Now, with the night ambient, the centre-to-gap ratio is about 11 : 1 (bar ≥ 4 : 1).
- The two front rows still cast soft shadows (shelves, `z < 32`). Fixture positions didn't move, so `MapStoreBuilder.LightEveryStoreRoom` behaves as before.

### D7: lamp cores no longer blow out to white
- `S/Maps/NightGlow.cs:187-235`: each spot is now drawn as:
  - a **core** (full strength);
  - an optional **ink ring** (#15110C, 0.035 m ≈ 2 px at play zoom, alpha-blended with `ClosingCrewParticleAlpha` as a second submesh);
  - a flat, larger **halo** at **0.25 alpha** (was a 0.4 ring).

  The ring and the halo don't overlap, so the draw order doesn't matter. `Spot` gained `core` (radius; 0 = half the radius, so old saved data still works) and `ink` (`:29-30`).
- `S/Maps/MapGenerator.cs:265`: street light heads have a **0.15 m core** (it was a 0.55 m disc whose inner 0.275 m was full strength), an ink ring, and a 0.6 m amber halo.
- `:437`: `SodiumGlow` HDR × **1.6** (was × 2.4), so the core tonemaps to amber instead of clipping to white. `StoreLampGlow` × **2** (was × 3).
- `:609`: checkout lane lamps have a 0.1 m inked core inside a 0.3 m halo.
- `:419-433`: `LampGlow(t, local, pull, core, halo, color)` takes the core and halo sizes separately and sets `ink = true`.

### D6 / A10: head and tail lights at night, and the dark vehicles
The cause of "no glow in 10b" can't be proven without Unity. The code points to these likely causes, and each one is now handled:
1. **The Mobile tier.** Vehicle glows were switched off when `QualitySettings` is at Mobile, and that is the default for WebGL (`ProjectSettings/QualitySettings.asset`, `WebGL: 0`). An Editor whose build target is WebGL therefore captures with no car lights.
   - Vehicle glows now share **one material** whose level is set once a frame (`NightGlow.cs:117-131`), with no per-car property block, so the SRP Batcher draws them cheaply.
   - They **stay on in the Mobile tier** (`VehicleGlowsOnMobile`, `:47`; set it to `false` to restore the old rule). Vehicles don't get the ink ring (it would be a second draw per car), so the cost is about 100 small batched additive discs and no lights.
2. **Too small, seen edge-on.** Discs were 0.12-0.3 m, flat on the lamp face, so at the 40°/45° camera they showed as thin slivers.
   - `S/Maps/MapProps.cs:300-305`: the halo is now 0.18-0.4 m and the core is the lamp's own size.
   - `NightGlow.cs:199-205`: a lamp that faces the camera tilts 0.6 toward it and moves out by half its radius, so it reads as a dot and doesn't sink into the body. Lamps facing away stay hidden behind the car, as before.
3. **The tail light was too dim** on a dark flank: `MapProps.cs:278` `TaillightGlow` is now (2.6, 0.35, 0.2) (was 2.0, 0.3, 0.2).
4. **A vehicle outside its map** had no `MapDayNight` and stayed dark. It now falls back to the scene's map (`NightGlow.cs:71`).
- **The dark "box vehicle" slab** (the custom van and black SUV; the T2 paint was already above the report's `#3A302A`, but still crushed to black under the near-black ambient):
  - `T/MapArt/generate_textures.py:783-788`: `DARK_PAINT` `#4a3f38` → **`#5c4f45`**, `DARK_SHOULDER` `#6a5a50` → **`#806e60`**.
  - `:1031`: `car_roof_dark` → **`#6a5b4f`** (× 1.15 of the new paint). The van and SUV tops already use this roof tile (`VoxelPalette.Faces`).
  - `:920`: the car glass base `#18202c` → **`#222c3a`**, so the glasshouse stays a step above black.
  - The freight truck (`BoxTruck`) is a red cab and a warm-white box, not dark. It needed no change.

---

## 2. Tests

- **`StyleGuideTests.cs:308`** asserts `TileCount == 71`. It is not in R3's files, so the change is shipped as `Documentation/Pipelines/StyleGuide/Juice2/R3_StyleGuideTests.patch` (71 → 72). Apply it with `git apply Documentation/Pipelines/StyleGuide/Juice2/R3_StyleGuideTests.patch` from the repo root.
- **`MapPipelineTests.cs:326`** (`TileCount == atlas.tiles.Length`) passes only after the atlas re-render rewrites `atlas.json` (step 2).
- No test reads the ceiling-light range or intensity, the glow colours, or `NightGlow` fields (checked with grep).

---

## 3. What the Studio Director needs to do (in order)

1. **Merge** the branch and apply `R3_StyleGuideTests.patch`.
2. **Re-render the atlas with Edge (Windows), from `trunk/`. This is required:**
   `python Tools/MapArt/generate_textures.py Assets/ClosingCrew/Art/Maps/Textures`
   It rewrites `voxel_atlas.png` and `atlas.json` (72 tiles, still 2304 × 2592). Until you do this, cell 71 of the committed atlas is empty, so a third of the back-room, garage and lobby floor voxels would sample a blank cell. All other tiles keep their place.
3. **Unity: Closing Crew > Map Pipeline > Build All.** This is required. It re-bakes the props (the car lamp spot sizes) and rebuilds the three map prefabs (the concrete variants, the ceiling-light values, the new `NightGlow` spot data).
4. **Compile and run the PlayMode suite.**
5. **Re-capture (play mode, PC quality level, Editor build target Standalone):**
   - `04c_CarLotDay` and `05_Night`, each with InkEdge **on and off** (gap A, `PC_Renderer` > InkEdge unticked). This judges A8b against A1.
   - `05_Night`, `06`, `07_NightMist`: the pools (A2) and lamp cores (D7). For A2, a luminance probe at a pool centre and midway between two fixtures should be ≥ 4 : 1.
   - `10b_VehiclesCloseNight` (gap C): head or tail glow on the close car, and the van/SUV steps.
   - `12_BackRoom`: the concrete mix (A8).
   - Map pipeline shots: `GameplayZoom_Ortho12`, `Game_Map1_Night`, `ParkingLot_Night`, `Store_Interior`, `Store_BackRooms`.
   - Also capture `10b` once at the **Mobile** quality level, to confirm the vehicle glows there.
6. **Mobile check (gap 21):** WebGL, Mobile level, night with mist. Vehicle glows are **new on Mobile** (about 100 batched additive discs, no lights). If they cost a measurable amount, set `NightGlow.VehicleGlowsOnMobile` to `false`.

---

## 4. Needs Unity to verify / left undone

- **All visual results are unverified:** the seam strength (is 0.4 right next to the 2 px ink?), the pool ratio in the image, the core colour after bloom (white share ≤ 15 %), and the vehicle dots at play zoom. The tuning knobs are `BORDER_OPACITY`/`BORDER_WIDTH` (generator), `CeilingLights` args, `SodiumGlow`, `NightGlow.HaloAlpha/InkWidth/CameraBias`.
- **D6 root cause not proven.** If 10b at PC level in play mode still shows no car lights after this, the next step is to check, in the Inspector, that a `Parked Car`'s `NightGlow` built a "Lamp Glow" child at night and that `Vehicle Lamp Glow` `_Intensity` is above 0.
- **The ink ring on lamp heads doesn't fade:** it appears when the lamp starts to fade up and flickers with a failing lamp's stutter. It is the lamp's outline, so this should read fine; check it in the dusk blend.
- **Ground concrete isn't varied** (sidewalks, plazas), because of `MapPipelineTests:162,469`. It gets the quieter base tile only. To vary it as well, those two assertions would need to accept `ConcreteWorn`.
- **The checker itself** still has its 25 cm checks on every voxel by design (it's a checker floor). What repeated was the centre chip and the scuff set, and those are gone or varied now.
