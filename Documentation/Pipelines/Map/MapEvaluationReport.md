# Map Evaluation Report

**Pipeline:** Map Generator Pipeline · **Evaluator:** Map Evaluator Agent (QA) · **Date:** 2026-11-15
**Build evaluated:** the uncommitted working tree of `trunk/` on top of `19d2cebb` (all Map pipeline files untracked). The prefabs `Map1..3` and the captures in `Documentation/Pipelines/Map/Captures/` both date from the same 00:15 build. The full PlayMode suite ran in batch mode at 06:21 UTC. Evidence also comes from a script that read world positions out of the prefab YAML (street lights, driveways, parked cars) and from a voxel and face count of every `VoxelVolume`. This evaluation changed no source, asset, prefab or scene. The captures were not re-rendered: the existing set matches the build.

---

## 1. Summary verdict

**Not approved for human review yet. 0 Critical, 5 Major and 12 Minor defects are open.**

The build covers the whole document as data. All three prefabs (`Map1..3` in `Assets/Prefabs/Maps`) contain every biome and every store room: 10, 8 and 9 checkout lanes, 3 bathrooms, a break room, a liquor shop, 2 freezers, a back room with a delivery truck, and a generator. The neighbourhood has 13 to 20 homes with 3 or 4 bedrooms, a garage, a driveway and a mailbox. Each map has one or two first-storey office buildings with a lobby, a taped-off out-of-order elevator, and 68 fully itemised cubicles per building. Street lights stand at exactly 16 m intervals and switch on at night. Every building is a voxel `DestructibleBuilding`. **98/98 PlayMode tests pass** (15 map, 39 character, 39 enemy, 4 work-day, 1 event). The voxel/chunk/destruction architecture is sound: voxel data is serialized and chunk meshes are `DontSave` and regenerated on load.

The Major defects are things the tests do not look at. They show up in the captures and in the layout geometry:
- **D1:** Every building floor z-fights with the ground. Office carpet renders as grass, and house floors show grass through them.
- **D2:** 18 street lights stand on house driveways or in the mouths of neighbourhood streets.
- **D3:** On Map1 and Map3, the cubicle contents face away from the iso camera and are hidden.
- **D4:** The 4.5 m walls on the camera side hide the required break-room counter, sink and microwave, plus a 5 m strip of the sales floor.
- **D5:** At gameplay zoom the product shelves read as dark noise, not as the colourful stock in the mockups.

---

## 2. Requirements table

| # | Requirement (pipeline doc) | Result | Evidence |
|---|---|---|---|
| R1 | Create a new Map Generation Agent | **Pass** | `Documentation/Agents/24-MapGenerationAgent.md` |
| R2 | Create a new `MapReview.unity` scene | **Pass** | `Assets/ClosingCrew/Scenes/MapReview.unity`, built by `MapPipelineBuilder.cs:209-238` |
| R3 | A 3D textured voxel map in the Closing Crew art style | **Partial** | Voxel volumes and props share one 48-tile atlas (`VoxelPalette.cs`, `voxel_atlas.png`). The atlas's hand-inked tiles match the GDD. In use, z-fighting (D1) and per-voxel tiling (D5) spoil the result. |
| R4 | Multiple biomes: store, parking lot, neighbourhood, roads, corporate | **Pass** | `MapGenerator.cs:89-94`; test `EveryMap_HasEveryBiome`; `Map1..3_Overview_Day` |
| R5 | Large grocery store | **Pass** | 64 × 44 m (`MapGenerator.cs:353`) |
| R6 | 8–10 checkout lines | **Pass** | `MapGenerator.cs:391-398`. Map1, Map2 and Map3 have 10, 8 and 9 lanes. `GameplayZoom_Ortho12` |
| R7 | 3 bathrooms | **Pass** | `MapGenerator.cs:400-414`. Each has a toilet, a sink and a mirror. |
| R8 | Break room: lockers, table and chairs, sink and microwave on a countertop | **Partial** | All items are present (`MapGenerator.cs:416-428`). The chairs face away from the table (D7). The counter and microwave are hidden behind the wall in `Store_BackRooms` (D4). |
| R9 | 1 wine, spirits and beer shop | **Pass** | `MapGenerator.cs:460-472`; `Store_LiquorShop` |
| R10 | 2 freezers | **Pass** | `MapGenerator.cs:430-443` |
| R11 | Back room where the truck drops off pallets | **Partial** | The room has 8 pallets, a dock door and a box truck (`MapGenerator.cs:445-458`). The dock has no route to any road (D8). |
| R12 | 1 backup generator | **Pass** | `MapGenerator.cs:476-482`. Its concrete pad is painted over (D8). |
| R13 | Store surrounded by a large parking lot | **Pass** | Lot is x ±58, z −56…40 (`MapGenerator.cs:489-524`); test `ParkingLot_SurroundsTheStore` |
| R14 | Lot street lights at even intervals that turn on at night | **Partial** | 31 lights at 16 m spacing that turn on at night (`ParkingLot_Night`). The six "Lot Median" poles stand inside the stall rows and two of them pass through parked cars (D9). |
| R15 | Homes with 3–4 bedrooms, garages, driveways and mailboxes | **Pass** | `MapGenerator.cs:621-703`; test `Homes_Have3or4Bedrooms_…`; `Neighborhood_Home_NoRoof`. The homes cannot be entered (D10). |
| R16 | Neighbourhood street lights at even intervals that turn on at night | **Partial** | A run on every street (`MapGenerator.cs:600`). 13 poles stand on driveways (D2). Lights are on the north sidewalk only. |
| R17 | Road street lights at even intervals that turn on at night | **Partial** | Avenue, connector and back-road runs (`MapGenerator.cs:573-576`). 5 connector poles stand in the mouths of neighbourhood streets (D2). |
| R18 | Corporate: first storey only, lobby next to the entrance, out-of-order elevator off the lobby | **Pass** | `MapGenerator.cs:730-768`; `Corporate_Lobby_Elevator`; test `Corporate_FirstStoryOnly_…` |
| R19 | Rows of cubicles with desk, desk shelf, computer, monitor, keyboard, mouse and speakers | **Partial** | 4 rows × 17 per building, every item present (`MapGenerator.cs:772-795`). The items cannot be seen from the iso camera on Map1 and Map3 (D3; `Corporate_Cubicle`). |
| R20 | Textures match the character and enemy aesthetic | **Partial** | The atlas tiles (ink outlines, muted sepia) match the mockups. At gameplay zoom the result is noisy and dark (D1, D5), and the day lighting is murky (S-A4). |
| R21 | Destructibility for the store and every building | **Pass** | `DestructibleBuilding` on the store, every house (plus its roof as a dependent) and every office; tests `EveryBuilding_IsDestructible` and `Blast_…`; `Destruction_StoreFront`, `Destruction_HomeCollapsed`. Signs and props float after destruction (D6). |
| R22 | Prefab named `Map` + X | **Pass** | `Map1.prefab`, `Map2.prefab`, `Map3.prefab`; test `MapPrefabs_AreNamedMapX_…` |
| R23 | Prefab in `Prefabs/Maps`, ready for human review | **Partial** | The prefabs are there and load. The open Major defects and the 6.2–7.9 MB size (D11) mean they are not review-ready. |
| R24 | Create a new Map Evaluator Agent | **Pass** | `Documentation/Agents/25-MapEvaluatorAgent.md` (this report) |
| R25 | Create a new Map Revisor Agent | **Pass** | `Documentation/Agents/26-MapRevisorAgent.md` (this agent runs after this report) |
| R26 | Isometric camera on the prefab in `MapReview.unity` | **Pass** | Orthographic camera at 40°/45° (`MapReviewDirector.cs:165-183`); test `ReviewScene_IsometricCamera_LooksAtTheMap` |

---

## 3. Defects

### D1 — Major — Building floors z-fight with the ground on every building
- **Evidence:** Building volumes put floor layer 0 at y −0.5…0 (`MapGenerator.cs:320`, origin `(0, −V, 0)`). The ground's surface layer also ends at y = 0 (`MapGenerator.cs:165`). The two coplanar top faces flicker against each other.
  - In `Corporate_Interior`, `Corporate_Lobby_Elevator` and `Corporate_Cubicle` the office carpet shows as green, mottled grass. The atlas carpet tile (index 13) is dark blue, and the offices sit on grass.
  - In `Neighborhood_Home_NoRoof` and `Destruction_HomeCollapsed`, the house wood floors show as grass with brown flecks.
  - In `Store_Interior` and `GameplayZoom_Ortho12`, the checker floor carries the oval concrete pattern of the pad underneath.
- **Fix:** Pick one of these:
  - Clear the ground cells under each building footprint (paint them `Empty` in layer 0).
  - Lift building floors to the curb height of 0.2, which also removes the step down at the doors from the 0.2 m sidewalk ring.
  - Skip the ground's top faces where a building covers them.

  Then add a test that probes the ground under each `DestructibleBuilding` footprint.

### D2 — Major — Street lights stand on driveways and in street mouths
- **Evidence:** The positions come from the prefabs.
  - **On a driveway (13):**
    - Map1: (165, 40.5) and (165, −19.5).
    - Map2: (−149, 17.5), (−149, −32.5), (−101, −32.5), (−149, 67.5) and (−101, 17.5).
    - Map3: (165, 17.5), (117, −32.5), (117, 17.5), (165, −32.5), (117, 67.5) and (165, 67.5).
    - Visible in `Destruction_HomeCollapsed`, where a pole stands in the driveway beside the car.
  - **In a street mouth (5):** the connector runs (`MapGenerator.cs:575`, x = ±72, 16 m from z = −48) land at z = 16, 32 or 64 inside the 8 m neighbourhood streets: Map1 z 32, Map2 z 16 and 64, Map3 z 16 and 64.
  - **Cause:** the street runs (`MapGenerator.cs:600`) start at `x0 + 5` with 16 m spacing, while the garages repeat every 24 m at `cx + 4.5…9.5`. Nothing checks the runs against driveways or crossings.
- **Fix:**
  - Let `LightRun` take a list of exclusion intervals (driveway spans, street crossings) and nudge a light along the run, or skip it.
  - Or lay out the houses and the lights on a shared 24 m or 48 m grid.
  - Add a test that no `StreetLight` lies inside a `Driveway` or `Road` `MapRoom`.

### D3 — Major — Cubicle equipment is hidden from the iso camera on Map1 and Map3
- **Evidence:**
  - Offices are rotated `c > 0 ? 90 : −90` (`MapGenerator.cs:716`). When the campus is west (`neighborhoodSide = 1`, Map1 and Map3), each cubicle's 1.5 m back panel (local +z) faces the camera at 45°.
  - In `Corporate_Cubicle` you see only the panels, the shelf tops and the chair backs. The computer, monitor, keyboard, mouse and speakers cannot be seen.
  - Map2's campus faces the other way and does show the desks.
  - In the same orientation the "MERIDIAN HOLDINGS" facade faces away from the camera (see D6).
- **Fix:**
  - Mirror the cubicle layout (open side toward −x/−z in world space), or derive it from the camera direction.
  - Or rotate the west campus 180° about its own centre so the front faces the camera on every map.

### D4 — Major — Full-height walls on the camera side hide the play space and required fixtures
- **Evidence:**
  - Every wall is 4.5 m (store and office) or 3 m (house). From the 40° camera, a 4.5 m wall hides about 5.4 m of floor behind it.
  - In `Store_BackRooms`, the break-room counter with sink and microwave sits against the west wall (`MapGenerator.cs:427-428`, x 12.85–13.45) and cannot be seen. The bathroom sinks against the stall walls are hidden the same way.
  - In `Store_Interior` and `GameplayZoom_Ortho12`, the entrance band behind the south wall is hidden, and so is the west aisle behind the west wall.
  - Mockups 01 and 04 show low, cut-away walls on the camera side. The review scene has no wall-fade or cutaway toggle; only house roofs can be hidden.
- **Fix:** Generate the south and west outer walls, and the interior walls whose faces point at the camera, at about 1–1.2 m above the windows (a "cutaway" height). Or add a camera-side wall fade, and a review toggle (C) next to R. As a stopgap, move the fixtures to walls the camera can see (north or east).

### D5 — Major — Per-voxel tiling makes object textures unreadable at gameplay zoom
- **Evidence:**
  - Each voxel face draws a whole 128 px tile (`VoxelMesher.cs:206-216`). Props use 0.25 m voxels (ShelfRun, BottleShelf, WineRack) or smaller (`MapProps.cs:17-56`), so one 1.75 m × 2 m shelf face repeats the "products" tile 7 × 8 times.
  - At ortho 12 (`GameplayZoom_Ortho12`, `Store_LiquorShop`), shelves and bottle racks read as dark brown bars with coloured specks. Mockup 01 shows clearly stocked, colourful shelves.
  - The same happens to doors (mini doors on the house front, `Neighborhood_Home_NoRoof`), lockers and windows.
  - Every 0.5 m wall voxel also draws its own inked border, so brick, siding and drywall become a dense grid that competes with the characters.
- **Fix:** Give "object" tiles (products, bottles, freezer glass, doors, lockers, elevator, garage door, glass) face-level UVs. Either stretch one tile across the whole face of a prop or wall run (greedy-merged quads with UVs scaled to the face), or author per-prop textures. Keep per-voxel tiling only for floors, ground and brick.

### D6 — Minor — Signs float, are not destructible, and show mirrored from behind
- **Evidence:**
  - The signs are `TextMesh` objects outside the voxel volume (`MapGenerator.cs:139-155, 384-385, 747, 768`). They use the built-in font material, which has no back-face cull, so they draw mirrored from behind.
  - In `Corporate_Interior`, "MERIDIAN HOLDINGS" reads mirrored on Map1 and Map3.
  - In `Destruction_StoreFront`, "GROCERY" floats in the air after its red sign voxels are blasted away.
  - The mirror (`MapGenerator.cs:413`), the out-of-order sign and the 31 ceiling lights also stay in place when their walls fall or the building collapses.
- **Fix:**
  - Hook `DestructibleBuilding.Damaged`/`CollapsedEvent` to remove the attachments whose anchor voxel is gone (signs, mirror, sign plate, lights). Or bake the signs into the atlas as voxels.
  - Use a depth-tested, back-face-culled text material.

### D7 — Minor — The break-room chairs face away from the table
- **Evidence:** The chair backrest is at model +z (`MapProps.cs:39-42`). The south chairs use yaw 0 and the north chairs yaw 180 (`MapGenerator.cs:423-426`), so all four face outward. The office chairs (yaw 180 toward the desk) are correct.
- **Fix:** Swap the yaws: 180 for the chairs at local z −1.4, and 0 for those at z +0.4.

### D8 — Minor — Paint order and access bugs around the store and offices
- **Evidence:**
  - The generator's concrete pad (`MapGenerator.cs:482`) is painted in `BuildStore` before `BuildParkingLot` covers it with asphalt (`:495`). The generator ends up on bare asphalt in the lot's north aisle.
  - The truck dock and apron (z 22–34) cannot reach a road: the back-road sidewalk (`:558`, z 40–44) is a continuous raised curb with no cut.
  - The office car parks have no curb cut to the avenue either (the sidewalk at z −58…−56 runs unbroken). Their 4 m asphalt link (`:720`) ends at the back of the office, which has no door.
- **Fix:** Paint the generator pad after the lot. Cut driveways through the back-road sidewalk at x ≈ 18–26 and through the avenue sidewalk for each office car park.

### D9 — Minor — The lot median lights stand inside the stall rows and through parked cars
- **Evidence:**
  - "Lot Median" (`MapGenerator.cs:523`) runs along z = −35, where two stall rows meet back to back with no island. The poles sit at z = −35.5, inside the southern row.
  - The YAML check found 2 parked cars per map with a pole through them: Map1 at x 32 and −16, Map2 at x 16 and −32, Map3 at x 48 and 0.
  - Visible in `ParkingLot_Night` and in the bottom right of `GameplayZoom_Ortho12`.
- **Fix:** Leave a 1–2 m planted median between the two front rows and put the run on it. Or skip any stall whose rectangle holds a pole when placing cars.

### D10 — Minor — Homes cannot be entered, and the garage front has a hole
- **Evidence:**
  - The front door is a solid `Door` voxel (`MapGenerator.cs:649`) and the garage door is solid (`:643`). The only interior opening, garage to house (`:645`), is sealed in behind them, so no character can walk into a home.
  - The front wall stops at x 14 (`:636`) and the garage door starts at x 14.5 (`:643`). That leaves an empty 0.5 m × 2.5 m slot in the facade next to every garage door.
- **Fix:**
  - Clear the doorway (`b.Clear(6, 0, 0, 7, 2.2f, 0.5f)`) and draw the door as an open or openable prop.
  - Start the garage door at x 14, or fill x 14–14.5 with siding.

### D11 — Minor — Prefab size and object and light counts are high
- **Evidence:**
  - **Prefab size:** Map1 is 7.87 MB, Map2 6.25 MB and Map3 6.35 MB. Map1 is over the ~5–6 MB target.
  - **Map1 contents:** 2,583 GameObjects, 1,981 prop `MeshRenderer`s, 910 `BoxCollider`s and 137 `Light`s.
    - The lights are 105 spot street lights, 31 always-on point ceiling lights and the sun.
    - Two offices add 1,360 cubicle props, 10 GameObjects per cubicle.
  - **Voxel meshes at load:** 468–514 chunks per map, each with its own renderer and `MeshCollider`. That is 1.08–1.18 M vertices and 0.54–0.59 M triangles of voxel mesh, all generated in `OnEnable`: when the map loads, at every `SetActive` in review, and at every domain reload in edit mode (`VoxelVolume.cs:98, 115-124`).
  - **Mobile:** `Mobile_RPAsset` uses Forward with `m_AdditionalLightsPerObjectLimit: 4`, and URP caps visible additional lights on mobile. Most street lights would drop out there; PC uses Forward+.
- **Fix:** See S-C1 to S-C3: merge each cubicle into one mesh, greedy-mesh, and give lights a distance cull and a cap per area.

### D12 — Minor — Lit lamp heads do not read as glowing
- **Evidence:** The emissive `Lamp` tile is only on the head's underside (`MapProps.cs:78-79`). The iso camera sees the metal top, so at ortho 34 (`ParkingLot_Night`) the heads look grey-white. In the overview (`Map1_Overview_Night`) they render as magenta specks, most likely mip bleed from the emissive atlas at distance.
- **Fix:** Make the head's top or sides partly `Lamp`, or add a small unlit emissive quad or halo. Disable mipmaps on the emission lookup, or widen the atlas gutter.

### D13 — Minor — The review scene's state goes out of sync
- **Evidence:**
  - `SelectMap` resets `roofsHidden = false` but does not re-show the roofs on the map it leaves (`MapReviewDirector.cs:49-50`). `RebuildCurrent` leaves the flag stale for the fresh instance (`:91-102`).
  - Night/day is per map, so switching maps silently returns to day.
  - Left-clicking a prop, such as a shelf or desk, does nothing: props are not children of the voxel GameObject, so `GetComponentInParent<DestructibleBuilding>` (`:109`) returns null.
  - In edit mode the scene's ambient light is skybox mode with no skybox; `MapDayNight` is not `[ExecuteAlways]`. So the opened scene looks different from Play.
- **Fix:** Re-apply the roof and night state after `SelectMap` and `RebuildCurrent`. For blasts, find the nearest `DestructibleBuilding` under the pivot (e.g. `hit.collider.GetComponentInParent<MapRoom>()` → building root). Save flat ambient into the scene.

### D14 — Minor — Build All and Capture throw away unsaved scene edits and change the open scene's lighting
- **Evidence:**
  - `MapPipelineBuilder.cs:211` and `MapPipelineCapture.cs:26` call `NewScene(…, Single)` without `SaveCurrentModifiedScenesIfUserWantsTo()`. `ClosingCrewMenu.cs:19` does make that call. The Character and Enemy builders share this pattern.
  - `MapGenerator.Build` → `MapDayNight.Apply` (`MapDayNight.cs:31-32`) writes `RenderSettings.ambientMode` and the ambient colour of whatever scene is open while the maps generate.
- **Fix:** Prompt to save the open scenes first, and generate into a temporary scene.

### D15 — Minor — Office navigation is cramped
- **Evidence:**
  - Each of the 4 rows is 17 cubicles of 2.4 m in one unbroken 40.8 m run, starting at x 0.4. That is 0.1 m inside the west wall (`MapGenerator.cs:780`), so there is no aisle on that end and every row aisle opens from one end only.
  - Row 1's openings face a 1 m corridor along the lobby wall (z 10.5–11.5).
  - In Map1, the plaza planters at z ±32/−33 (`:725`) stand 1.5 m in front of the 6 m entrances.
- **Fix:** Split each row into two runs of 8 with a 2 m cross aisle that lines up with the lobby door, start at x 1.5, and keep the planters out of the entrance spans.

### D16 — Minor — Duplicate street names weaken a test
- **Evidence:** With 3 streets (Map2 and Map3), z 12 and z 62 are both named "Street North" (`MapGenerator.cs:599-600`). `StreetLights_AreEvenlySpaced_…` matches runs to streets by label, so a missing run on either of them would still pass.
- **Fix:** Name the streets by index ("Street 1..3"), or match runs to streets by position.

### D17 — Minor — The store layout is identical across maps, and the map edges are bare
- **Evidence:**
  - In `Map1..3_Overview_Day`, the store, lot, roads and dock are the same in all three maps. Only the mirroring, the lane count, the office count and the house dressing change.
  - A 122 × 32 m empty field sits behind the back road, and every road runs straight into the black void at the map edge.
- **Fix:** See S-G4 and S-A5.

---

## 4. Ranked suggestions

**Art**
1. **S-A1 (D1, D5):** Fix the floor z-fighting first. Then add face-level UVs or greedy-merged quads for object tiles, so shelves, bottle racks and freezers show readable products like mockup 01. This is the single biggest step toward the mockup look.
2. **S-A2 (D4):** Cut the camera-side walls down to about 1.2 m, or fade them, as in mockups 01 and 04.
3. **S-A3 (D12):** Make lamp heads and lit store windows glow (emissive tops, warm window panes at night). At night the store should read as the lit "keep" of mockup 02.
4. **S-A4:** Brighten the day pass. With sun 1.1 and ambient 0.42, `Map1_Overview_Day` looks like dusk. Use a little more ambient and a cooler shadow tint, and keep the sepia grade for the night maps.
5. **S-A5 (D17):** Dress the edges with tree lines, fences or fog, and end roads at a barrier, so the map doesn't stop at a black void. Fill the field behind the back road (e.g. a strip mall or water tower) and add lights or variation to the houses at night.

**Gameplay and layout**
1. **S-G1 (D2, D9):** Add a placement validator that runs after generation. It should reject or nudge any pole, tree, planter or car that overlaps a driveway, road, crosswalk, entrance span, car or wall, and log what it changed.
2. **S-G2 (D3, D15):** Orient the cubicle rows toward the camera on every map, and add cross aisles in line with the lobby door.
3. **S-G3 (D8, D10):** Make every building reachable on foot and by vehicle: open doorways on the homes, a dock driveway to the back road, and curb cuts for the office car parks. Bake a runtime `NavMeshSurface` after the chunks exist, as `StoreBuilder.cs:260` does today, and re-bake or carve after destruction, so NPC `NavMover`s work on these maps.
4. **S-G4 (D17):** Vary the store per seed: mirror the side rooms, move the liquor shop, change aisle orientation or entrances.

**Code and tests**
1. **S-C1 (D11):** Bake each cubicle, and each bathroom or break-room set, into one combined mesh with one collider. That cuts about 1,200 GameObjects from Map1 and brings it under 6 MB.
2. **S-C2 (D11):** Greedy-mesh flat ground and walls, or at least the ground, which is ~57 k quads. Build `MeshCollider`s from a simplified box mesh, and spread chunk building over several frames to avoid the load hitch.
3. **S-C3 (D11):** Cull street lights by distance to the camera, or cap them per screen, with a budget the mobile Forward renderer can carry. Turn off the ceiling lights by day if they are not needed.
4. **S-C4 (test gaps):** Add tests for these cases:
   - Nothing sits on driveways, streets or entrances (D2, D8, D9).
   - No building floor is coplanar with the ground (D1).
   - Every doorway in the store, offices and homes is at least 0.9 m clear, and every room can be reached from an exterior door (flood fill on the voxel grid).
   - A camera visibility check for required fixtures (D3, D4).
   - Budgets: lights ≤ N, renderers ≤ N, prefab ≤ 6 MB.
   - Chunks are destroyed on disable, with no mesh leak across `SetActive` cycles.
   - The sign above the blasted wall falls. The comment at `MapPipelineTests.cs:412` claims this, but nothing asserts it.
5. **S-C5 (D6, D13, D14):** Remove attachments when the voxel they hang on is destroyed. Fix the review-state sync. Prompt to save scenes before Build All and Capture.

---

## 5. Test results

**Full PlayMode suite: 98/98 passed, 0 failed, 0 skipped (92.6 s).**

| Fixture | Tests | Result |
|---|---|---|
| MapPipelineTests | 15 | 15 passed |
| CharacterPipelineTests | 39 | 39 passed |
| EnemyPipelineTests | 39 | 39 passed |
| WorkDayTests | 4 | 4 passed |
| EnemyEventTests | 1 | 1 passed |

The map tests:
- `MapPrefabs_AreNamedMapX_InPrefabsMaps_AndDiffer`
- `EveryMap_HasEveryBiome`
- `Store_IsLarge_WithEveryRequiredRoom`
- `ParkingLot_SurroundsTheStore`
- `StreetLights_AreEvenlySpaced_OnLotRoadsAndNeighborhoodStreets`
- `StreetLights_TurnOnAtNight_AndOffByDay`
- `Homes_Have3or4Bedrooms_Garage_Driveway_Mailbox`
- `Corporate_FirstStoryOnly_LobbyAtEntrance_OutOfOrderElevator`
- `Corporate_RowsOfCubicles_WithEveryItem`
- `Map_IsTexturedVoxels_InTheSharedArtStyle`
- `VoxelMesher_CullsHiddenFaces`
- `Map_LoadsAsMeshedVoxelChunks_WithColliders`
- `EveryBuilding_IsDestructible`
- `Blast_RemovesVoxels_DropsUnsupported_AndCollapses`
- `ReviewScene_IsometricCamera_LooksAtTheMap`

**Log:** The map tests wrote no warnings or errors. The 9,651 "There are 2 event systems in the scene" warnings all come from `CharacterPipelineTests.ReviewZoom_CharacterReviewSceneStopsAtSeven`, which predates this pipeline.

**What the tests do not cover:**
- They check that rooms and props exist, not where they are. The light placement on driveways and streets (D2, D9), the camera visibility (D3, D4), the z-fighting (D1), navigation (D8, D10, D15) and performance budgets (D11) are all untested.
- The street-light test matches runs to streets by label, and the labels are duplicated (D16).
- The art-style test only checks that every renderer uses the `voxel_atlas` texture.
