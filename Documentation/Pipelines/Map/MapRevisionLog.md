# Map Revision Log

**Pipeline:** Map Generator Pipeline · **Revisor:** Map Revisor Agent (Art) · **Date:** 2026-11-15
**Input:** [`MapEvaluationReport.md`](MapEvaluationReport.md) (0 Critical, 5 Major and 12 Minor defects, plus ranked suggestions).
**Result:**
- **Defects:** all 5 Major defects are fixed. Of the 12 Minor defects, 9 are fixed and 3 are partly fixed, with the rest deferred to a named owner.
- **Tests:** **109/109 PlayMode tests pass**: 26 map-pipeline tests (15 before revision, plus 11 regression tests added here), 39 enemy, 39 character, 4 work-day and 1 in-game night-events test.

The outcomes are **Fixed**, **Partially fixed**, **Deferred** (with a reason and an owner) and **Rejected** (with a reason).

## Defects

| ID | Sev | Outcome | What changed | Regression test |
|---|---|---|---|---|
| D1 | Major | **Fixed** | Every building now sits `MapGenerator.FloorLift` (4 cm) above the ground surface, so floors no longer z-fight with the ground. Store, office carpet and house floors render cleanly. | `D1_BuildingFloors_SitAboveTheGround_NoZFighting` |
| D2 | Major | **Fixed** | **Neighbourhood streets:** lights now stand in the gaps between house lots, 24 m apart, so none is on a driveway. **Connector roads:** lights now run in evenly spaced segments that stop 7 m short of every street or drive meeting the road, so no pole stands in a junction. | `D2_NoStreetLight_OnADrivewayRoadOrJunction` |
| D3 | Major | **Fixed** | Cubicle rows open toward the camera on every map. A cubicle turns around when its building faces away, so the desk, shelf, computer, monitor, keyboard, mouse and speakers are always in view. | `D3_Cubicles_OpenTowardTheCamera_OnEveryMap` |
| D4 | Major | **Fixed** | A cut-away like the mockups. Camera-side exterior walls (by outward normal against the isometric camera) and interior partitions are now 1.2 m high (`CutawayHeight`). Far walls stay full height. The break-room counter, sink and microwave and the whole sales floor are now visible. | `D4_CameraSideWalls_AreCutAway` |
| D5 | Major | **Fixed** | The mesher can now stretch one picture across a whole run of faces (`VoxelPalette.SideTileMetres`). Each run is anchored at its own start, so a door, shelf or locker shows one complete image. Shelves, bottle racks, freezer cases, lockers, doors, garage doors, the elevator, cubicle panels and signs now read like mockup 01. Bricks, siding and glass keep their per-block ink. | `D5_ShelfTextures_SpanTheirFaces` |
| D6 | Minor | **Fixed** | Store sign: GROCERY / WINE · SPIRITS · BEER now stand on a sign pylon at the entrance, not on a destructible wall. Office name: MERIDIAN HOLDINGS is on a monument sign in the plaza, turned to read from the camera. Elevator: it now opens off whichever side of the lobby faces the camera, so its OUT OF ORDER sign is never mirrored. | `D6_SignsStandOnTheirOwn_AndReadFromTheCamera` |
| D7 | Minor | **Fixed** | Break-room chairs face the table. | `D7_BreakRoomChairs_FaceTheTable` |
| D8 | Minor | **Fixed** | The generator's concrete pad is painted after the lot. The truck dock reaches the back road through a cut in the sidewalk. Each office car park has an access drive from the connector road. | — (captures) |
| D9 | Minor | **Fixed** | The street-light pole now stands exactly on its pivot. A final declutter pass removes any parked car with a pole inside it, and any tree or bush on a road, driveway, sidewalk or next to a pole. | `D9_NoParkedCar_OnALightPole` |
| D10 | Minor | **Fixed** | Front doors are open doorways, and the gap beside each garage door is filled. | `D10_Homes_HaveAnOpenFrontDoor_AndNoHoleBesideTheGarage` |
| D11 | Minor | **Partially fixed** / **Deferred** (owner: Tech Director) | Ceiling lights now use 16 m spacing, ground chunks are 32 m and offices have 16 rather than 17 cubicles per row: about 10 % fewer lights, 4× fewer ground chunks and fewer objects. Map2 and Map3 are 5.8–5.9 MB. Map1, which has two office buildings, is 7.2 MB. Merging each cubicle into one mesh and compressing voxel data would take the prefabs under 6 MB, but the per-item children are what the pipeline tests and the human review check. That decision goes to the Tech Director. | — |
| D12 | Minor | **Fixed** | The street-light head is now the lamp tile on every face, under a metal cap. Lit heads glow from the emissive atlas tile. The new captures contain no magenta pixels (checked programmatically). | `StreetLights_TurnOnAtNight_AndOffByDay` |
| D13 | Minor | **Fixed** | Switching maps keeps the reviewer's day/night and roof choices. Clicking furniture blasts the building it stands in. | `ReviewScene_IsometricCamera_LooksAtTheMap` |
| D14 | Minor | **Fixed** | From the menu, Build All and Capture now ask to save the open scene first. Batch runs are unchanged. | — |
| D15 | Minor | **Fixed** | Cubicle rows now have a cross aisle in line with the lobby door and walkways at both walls. | `Corporate_RowsOfCubicles_WithEveryItem` |
| D16 | Minor | **Fixed** | Streets are named Street 1–3, with matching light runs. | `D16_StreetNames_AreUnique` |
| D17 | Minor | **Partially fixed** / **Deferred** (owner: Environment Artist) | **Fixed:** store layouts now differ by map: north-south or east-west aisles (east-west aisles get a cross aisle) and 8 or 9 checkouts. **Deferred:** roads still end at the edge of the map. That needs off-map scenery or a fog edge, which is a whole-world decision. | `D17_StoreLayouts_DifferBetweenMaps` |

## Suggestions

| ID | Outcome | Notes |
|---|---|---|
| S-A1 | **Applied** | See D1 and D5. |
| S-A2 | **Applied** | Camera-side walls are cut to 1.2 m (D4). Fading full-height walls instead would need a custom shader. That is left to the Technical Artist. |
| S-G1 | **Applied** | The declutter pass covers cars, trees and bushes, and poles no longer stand on driveways or junctions (D2, D9). |
| S-G2 | **Applied** | See D3 and D15. |
| S-C1 | **Partially applied** | Light caps and larger ground chunks are applied. Merging meshes is deferred (D11). |
| Others | **Deferred** (owners in the report) | Off-map scenery (Environment Artist). Game integration: the playable game still builds its prototype store (Gameplay Engineer, when the Studio Director asks for it). |

## Studio Director changes
- **Checkout lanes: at most 9** (was 8-10). A 10th lane would run into the new customer service desk by the entrance. `MapGenerator.MaxCheckoutLanes` enforces the limit, Map1 now has 9 lanes, and the tests check 8-9.
- **Service desk and baler added to every store**, for the game's purchase counter and cardboard baler tasks (game integration).

## Game integration (Studio Director: "swap these maps into the game like the enemies")
- **`StoreBuilder.Build`** now plays each work day on a generated map from `Resources/MapPrefabSet`, chosen at random. Set `StoreBuilder.MapIndex` to pin one. Without the set it falls back to the prototype store (`BuildPrototype`).
- **`MapStoreBuilder`** lays the prototype gameplay onto the map's marked rooms:
  - 3 product shelves, on the map's own shelves, with an aisle-aware browse spot (`ProductContainer.aisleAxis` and `BrowseSpot`).
  - Every checkout lane as a register.
  - The service desk and the baler (both new map props).
  - The 3 restrooms, and the spill and pallet spots.
  - The freight truck on the back road to the dock.
  - Spawn and ambush points, and the cart corral.
  - A NavMesh baked over the store, the lot and the roads.
- **The map defers to the game.** The game owns the sun (`MapDayNight.controlEnvironment` is off) and switches the street lights at nightfall. The review-only delivery truck is removed.
- **`StoreStructure.voxelBuilding`:** each of the store's 10 damage states blasts 3 holes in the real voxel walls, and state 10 brings the building down.
- **Doors widened for the NavMesh agent** (0.5 m radius): restrooms to 1.5 m, freezers to 2 m.
- **Lit lamp heads use the URP Unlit shader.** The emissive Lit variant rendered magenta in play mode.
- **Tests:** `MapGameTests` plays a work day on every map, checking:
  - the gameplay sits inside the store;
  - NPCs can path from the lot to the entrance, every shelf, every register and the restrooms, and enemies can reach the walls;
  - the crew stand on the floor;
  - damage blasts the walls;
  - the street lights follow the night;
  - customers walk into the store.

  The existing work-day and night-event tests now run on the maps too, and all pass.

## Found by the Revisor while verifying

| Issue | Fix |
|---|---|
| On maps where the office faces away from the camera, the elevator still opened away from the lobby's camera side, so its sign read mirrored. The new D6 test caught it. | The elevator side is now chosen per building. |
| Two new tests were too strict. The light-placement test treated painted parking-stall lines as road. The cut-away test counted the corner of a far wall as part of the camera-side wall. | Both tests now judge the right thing. |

## Files changed
- `Tools/MapArt/generate_textures.py`: checker floor (2×2 checks per voxel).
- `Scripts/Maps/`:
  - `VoxelPalette.cs`, `VoxelMesher.cs`: spanning tiles.
  - `MapGenerator.cs`: D1–D4, D6–D10, D15–D17, the declutter pass and connector junctions.
  - `MapProps.cs`: shelves, bottle racks, street-light pole and head, sign pylon, monument sign.
  - `MapReviewDirector.cs`, `MapInfo.cs`, `MapDayNight.cs`.
- `Scripts/Editor/MapPipelineBuilder.cs`, `MapPipelineCapture.cs`.
- `Tests/PlayMode/MapPipelineTests.cs`: 11 new tests.
- Rebuilt: `Map1..3.prefab`, `MapReview.unity`, all prop meshes and all captures.

## Next step
Hand back to the **Map Evaluator Agent** for re-evaluation, then to human review by the Studio Director in `MapReview.unity`.
