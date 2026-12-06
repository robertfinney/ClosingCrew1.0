# Juice Pass 2 · T2 hand-off: map lighting, floor variety, lamps, vehicles and truck (LEV-81)

**Owner:** Environment Artist · **Branch:** `ticket/LEV-81-T2-map-lighting-vehicles` (from `main` at `f66c3f63`)
**Findings:** A2, A8, A9, A10, A21 from `AestheticsAudit.md`. **A8b is not in this run** (see "Left undone").
**Scorecard targets:** Map (1) and Vehicles (2), 10/10 bars in the audit's section 1.

Paths are relative to `trunk/`. `S/` = `Assets/ClosingCrew/Scripts/`.

I can't run Unity here. Everything below was checked by reading the code against the engine code it calls. The Python generator ran, and the changed atlas tiles were rendered as previews. **Nothing C# has been compiled.** The first Unity import is the compile check.

---

## What the Studio Director needs to do (in order)

1. **Merge** the branch.
2. **Re-render the atlas with Edge (Windows):**
   `python Tools/MapArt/generate_textures.py Assets/ClosingCrew/Art/Maps/Textures`
   This is required: the atlas grew from 8 to 9 rows (64 → 71 tiles, 2304 × 2592 px). The committed `voxel_atlas.png` is a stand-in that I built on Linux. It is the current Edge atlas with only the changed cells re-rendered by resvg and pasted in (cells 0-4, 40, 49, 50, 52 and the new row 8). It matches the new `VoxelPalette` layout, so the branch works even before the re-render, but Edge is the reference renderer. In particular, the truck-box lettering is set in PT Serif here and in Georgia under Edge.
3. **Unity: Closing Crew > Map Pipeline > Build All.** This is required: the new atlas row moves every tile's v, so every baked prop mesh and every map prefab must be rebuilt. Build All also rewrites `Art/Maps/Materials/LampOn.mat` with the HDR colour (A9).
4. **Run the PlayMode suite.** Three assertions changed (see "Tests").
5. **Re-capture:** `04_DayHud`, `04b_Customers`, `04c_CarLotDay`, `05_Night`, `06`, `07_NightMist`, and the gap shots `10_VehiclesCloseDay`, `10b_VehiclesCloseNight` and `11_DeliveryTruck` (audit §4). Use night captures from play mode: the new lamp glows are built in play mode only (see A9).
6. **Mobile check (WebGL, Mobile quality level):** night with mist, average and 1 % low frame rate. The new cost is about 70 small additive discs (street-light heads and checkout lamps). Parked-car glows are already off on Mobile. Sales-floor shadows cost nothing there, because `Mobile_RPAsset` has additional-light shadows off.

---

## A2 · Night store lighting: separate pools, shelf shadows

**Changed**
- `S/Maps/MapGenerator.cs:682`: the store's ceiling grid is now `CeilingLights(b, 4f, 16f, 8f, 0.7f, 22f, 32f)`.
  - Range is 0.7 × 16 = **11.2 m** (was 15.2) and intensity is **22** (was 18).
  - Fixtures in the two front rows (store z 8 and 24, the sales floor) get **Soft shadows** (`shadowStrength` 0.85). The back-room row stays unshadowed.
- `S/Maps/MapGenerator.cs:511-531`: `CeilingLights` takes range factor, intensity and a shadow cut-off. The office call (`:1013`, `CeilingLights(b, 4f, 16f, 7f)`) keeps the old values.
- The lights stay **Point** lights on purpose:
  - `GameManager.cs:881` collects the store's Point lights for its blackout event.
  - `WorkDayTests` / `MapStoreBuilder.HasCeilingLight` look for Point lights.

**Expected result (URP falloff, worked by hand)**
- Pool centre, 4 m under a fixture: about 1.33.
- Midway between two fixtures (8 m out): about 0.2 in total.
- With the night ambient (0.1) added, that is about **4.8 : 1**, which clears the ≥4 : 1 bar.
- The old values gave about 3.2 : 1.
- There are 8 sales-floor pools (the bar asks for ≥3).

**Needs Unity to verify**
- The pool/gap ratio in `05_Night` (read the floor luminance at a pool centre and midway between two pools).
- Shelf shadows visible on the PC tier.
- Shadow cost:
  - 8 shadowed point lights = 48 cube faces in the 2048 additional-light atlas.
  - Pipeline settings: Medium tier is 512 and Low is 256.
  - URP shrinks the slices if they don't fit. If the shadows look too soft, set `Light.shadowResolution` per light. If PC frame time suffers, shadow only the 4 lights at z 24.

**Not changed:** `MapStoreBuilder.AddCeilingLight` (intensity 10, no shadows). Those lights are the small rooms' own fixtures (restrooms, break room, freezers, baler, pallet boxes), and the audit's change list for A2 doesn't touch them. SSAO (A2b) belongs to T1.

---

## A8 · Floor variety: asphalt and checker

**Changed**
- `Tools/MapArt/generate_textures.py:220-246`:
  - New `asphalt_base(grime_seed, grime_op)`.
  - New `inner_grime` keeps every grime blotch inside its cell, so cells of different variants meet without a hard seam.
  - The `asphalt` tile keeps its stain and sealed crack, with the **stain at 0.15** (was 0.3).
  - Stripes, dashes and the crosswalk now sit on bare asphalt (`:252-274`, crosswalk `:677`), so the stain no longer runs down every stall line.
- New tiles (row 8): `asphalt_clean` (`:954`), `asphalt_patch` (a faint older patch, `:961`) and `checker_worn` (same 2 × 2 checks, different scuffs, a buffed path and no chipped centre, `:971`).
- `S/Maps/VoxelPalette.cs:19`: `AsphaltClean`, `AsphaltPatch` and `CheckerWorn` appended. `Rows` is 9 and `TileCount` is 71 (`:33-34`). The variants inherit their side and bottom tiles in `Faces` (`:47-53`).
- `S/Maps/VoxelPalette.cs:107`: new `IsAsphalt(tile)` helper.
- `S/Maps/MapGenerator.cs:206-228`: `CellHash` (seeded by the map seed, not the shared rng, so layouts are byte-identical to before) and `VaryAsphalt()`, called at `:110`. Every plain asphalt cell becomes:
  - **stained on 1 cell in 4**
  - clean on 5 in 8
  - patched on 1 in 8
- `S/Maps/MapGenerator.cs:474` (`Bld.VaryFloor`) and `:562`: 1 checker voxel in 3 becomes `CheckerWorn`.

**Checked here:** `Documentation/Pipelines/StyleGuide/Juice2/T2_Previews/T2_LotAndCheckerMix.png` is a 20 × 10 m stall row plus a strip of checker floor laid out with the same hash as the C#. The measured split is 22 % stained, 64 % clean and 14 % patch. No motif lines up in rows or columns, and no grime seam shows. `T2_ChangedTiles.png` shows the old tiles (top) and the new ones (bottom).

**Honest limit on the 10/10 bar:** the bar says "no floor motif visibly repeats at ≤2 m".
- On the lot this now holds as "no regular repeat": a given variant still recurs, but at random cells rather than every 1 m.
- The checker is a 0.5 m tile, so a 2 m patch shows 16 cells drawn from 2 variants. The scuffs no longer form a grid, but the checks themselves repeat by design.

Judge it in `04c` and `04b`. If the checker still reads as wallpaper, the next step is a third checker variant (one more appended tile).

---

## A9 · Lamp heads glow

**Changed**
- `S/Editor/MapPipelineBuilder.cs:134-152, 166`: `LampOn` (the lit street-light head, unlit) now has `_BaseColor` **HDR (2.4, 1.7, 0.9)**, which is `#FFAD5C × 2.4`, above the 1.0 bloom threshold. Build All writes it into `LampOn.mat`.
- **New file** `S/Maps/NightGlow.cs` (+ `.meta`, GUID `7c3e19a05d4b4f2e9a61b8d2f0e4c517`):
  - A hard-edged additive HDR disc per lamp (`ClosingCrewGlow`): a full core inside one flat 40 % ring, with no airbrushed gradient (in line with A13), so the bloom makes the halo.
  - Spots are serialized data on the map. The discs are built in play mode only, so nothing generated ends up in the prefabs.
  - Night glows take their level from a steady street light of the same map, so they track the game's 6 s day → night blend, the 4 s dawn blend and instant switches exactly, without touching `MapDayNight` or `StreetLight`. A glow can follow one specific street light, including its stutter.
  - Vehicle glows are off on the Mobile tier.
- `S/Maps/MapGenerator.cs:264`: every street light gets a camera-facing sodium core at the head (`#FFAD5C × 2.4`, radius 0.55 m) that follows that lamp, including its failing-lamp stutter. The lens faces down and the camera looks down at 40°, so the lit cap plus this core is what reads as "the lamp is on".
- `S/Maps/MapGenerator.cs:602`: each checkout lane lamp gets a core of `#FFB86B × 3` (radius 0.3 m) that fades in with the night.

**Why a new file:** A9 needs a component that is saved in the map prefabs, and Unity only serializes a MonoBehaviour whose file name matches its class. No other ticket touches `S/Maps/NightGlow.cs`, so it can't collide. The audit pointed the checkout fade at `MapStoreBuilder.cs`, but putting it in the generator gives the review map the glow too.

**Needs Unity to verify**
- The cores bloom and are not clipped inside the lamp voxels (each core is pulled 0.3-0.6 m toward the iso camera).
- They stay hidden by day.
- They fade with the street lights in a day → night transition.
- `MapPipelineCapture`'s edit-mode night shots won't show the discs (play mode only). Use play-mode captures.

---

## A10 · Dark cars keep their form; head and tail lights at night

**Changed**
- `S/Maps/MapGenerator.cs:360`: the darkest `CarPaint` is now **#4A3F38** (was `#2E2E33`).
- `generate_textures.py:762`: `DARK_PAINT = #4a3f38` and `DARK_SHOULDER = #6a5a50`. The baked black jobs (`suv_stripe`, `van_flames`, `van_stripes`) are lifted from `#121014` / `#16141a` to it, with a clearer shoulder step. Their stripes and flames are unchanged.
- New roof tiles `car_roof`, `car_roof_red` and `car_roof_dark` (`generate_textures.py:984-1005`): each is the flank base **× 1.15**, flat, with no ink border.
  - Why flat: the tile repeats on every 10 cm voxel top, and before this change the tops showed the side picture shrunk into a 10 cm mosaic.
  - Wiring in `VoxelPalette.Faces` (`:68-71`):
    - CarBody → CarRoof (tinted with the paint)
    - SedanRed → CarRoofRed
    - SUV and vans → CarRoofDark (undersides stay black)
- `S/Maps/MapProps.cs:164, 189, 209`: a chrome trim line under the glass on the hatchback, the sedan and the SUV (the van already has chrome side pipes).
- Every car now has ≥3 brightness steps: light roof, flank with shoulder highlight, dark hatched rocker, plus a chrome highlight.
- `S/Maps/MapProps.cs:269` (`LampSpots`): finds each model's head and tail lamp faces.
- `S/Maps/MapGenerator.cs:401, 408`: every parked car gets a `NightGlow`: headlights **(2.5, 2.2, 1.6)** and tail lights **(2.0, 0.3, 0.2)**, night only, off on Mobile.

**Needs Unity to verify:** `10_VehiclesCloseDay` / `10b_VehiclesCloseNight`, with ≥3 steps on the dark SUV and van at night under the warm grade and `lift -0.015`. If the dark jobs still crush, lift `DARK_PAINT` one more step. The ink contour on cars comes from T1's edge pass.

---

## A21 · Freight truck and parked box truck

**Changed**
- `S/Maps/MapProps.cs:241` (`BoxTruck`): rebuilt at **0.1 m voxels** with `Wheels()`. Front at z = 0 like every prop; 2.5 × 3.5 × 9 m.
  - **SignRed cab** with windscreen and door glass, grille, headlights, chrome bumper, mirrors and an exhaust stack.
  - Cargo box in the new **`truck_box`** tile, one picture stretched over each 6.4 × 2.7 m side (`VoxelPalette.SideTileMetres`, `:101`): warm white ribbed panels, rails, a crew-red band with a gold pinstripe, "SHOP N DROP" and rust weeps.
  - Roll-up rear door, tall tail lights, a chrome fuel tank, frame rails and two rear axles.
  - Ink: no per-voxel border grid on the box, because the picture spans the whole side.
- `S/Maps/MapGenerator.cs:663`: the parked dock truck is the new model, cab north and box backed to the dock door, with night lamp glows.
- `S/Gameplay/Truck.cs:23-47`: `Truck.Spawn` reuses that model.
  - It uses the lot props' atlas material (`LotPropArt.AtlasOr`, flat warm white if no map set is built) and turns it 180° to drive cab-first.
  - The primitive trailer, stripe, `DeepBlue` cab and cylinder wheels are gone.
  - Its lamps (HDR head **(2.5, 2.2, 1.6)** and tail) are always on, because it drives by day.
  - Truck logic, speed, stop and pallet points are unchanged.

**Needs Unity to verify:** `11_DeliveryTruck` (arriving and parked). The truck is about 0.5 m longer than the primitive one; check that it clears the dock apron and the back-road curbs on the way in and out. The truck has no collider, as before.

---

## Tests touched (outside the ticket's file row; no other ticket lists them)
The audit's own change ("append the new tiles in VoxelPalette") changes `TileCount`, and the lot now holds asphalt variants. Three assertions pinned the old values:
- `Tests/PlayMode/StyleGuideTests.cs:308`: `64` → `71`.
- `Tests/PlayMode/MapPipelineTests.cs:162` and `:468`: "is lot asphalt" now uses `VoxelPalette.IsAsphalt(t)` (plain, clean, patch, stripes).

`Map_IsTexturedVoxels_InTheSharedArtStyle` checks `atlas.json` against the enum by name. The new names (`asphalt_clean` ↔ `AsphaltClean`, …, `truck_box` ↔ `TruckBox`) match its rule.

## Files changed
`Tools/MapArt/generate_textures.py`, `Assets/ClosingCrew/Art/Maps/Textures/voxel_atlas.png` and `atlas.json` (generated), `S/Maps/VoxelPalette.cs`, `S/Maps/MapProps.cs`, `S/Maps/MapGenerator.cs`, `S/Maps/NightGlow.cs` (+ `.meta`, new), `S/Gameplay/Truck.cs`, `S/Editor/MapPipelineBuilder.cs`, the three test lines above, and this hand-off plus `T2_Previews/`.
**Not touched:** `LotPropModels.cs` (the user's u-boat carts), `MapStoreBuilder.cs` (no change needed), `MapDayNight.cs`, `StreetLight.cs`, every T1 file.

## Left undone
- **A8b (tile-border opacity ≈0.35 on shelf tops, walls and floor):** waits for T1's ink-edge pass to be verified in Unity, as the ticket says. T1 is merged on `main`, but I have no evidence it has been verified in Unity, so A8b is not in this run.
- **Lighting ratios, glow look, shadow cost and Mobile frame rate:** all need Unity on Windows (see the steps at the top).
- **Edge re-render of the atlas:** see step 2.
