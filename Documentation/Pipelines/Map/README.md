# Map Generator Pipeline: Results

The [Map Generator Pipeline](Map%20Generator%20Pipeline.docx) ran end to end. The Generation Agent built the maps, the Evaluator Agent reviewed them, and the Revisor Agent fixed what the Evaluator found. Agent roles: [`24`](../../Agents/24-MapGenerationAgent.md), [`25`](../../Agents/25-MapEvaluatorAgent.md), [`26`](../../Agents/26-MapRevisorAgent.md). Full detail is in the [Evaluation Report](MapEvaluationReport.md) and the [Revision Log](MapRevisionLog.md).

![Map1 by day](Captures/Map1_Overview_Day.png)

## What was generated

| Content | Where |
|---|---|
| **3 different 3D textured voxel maps**, `Map1`–`Map3`. They differ in neighbourhood side, office count, checkout lanes, aisle layout and street count, and the seed varies the homes, roofs, sidings, cars and trees | `trunk/Assets/Prefabs/Maps/` |
| **Grocery store** (64 × 44 m): 8–9 checkout lines (at most 9, per the Studio Director), stocked aisles, 3 bathrooms, a crew break room (lockers, table and chairs, counter with sink, microwave), a wine, spirits and beer shop, 2 walk-in freezers, a back room with pallets and a truck at the dock, a backup generator, and a sign pylon | [interior](Captures/Store_Interior.png), [back rooms](Captures/Store_BackRooms.png), [liquor shop](Captures/Store_LiquorShop.png) |
| **Parking lot** on all four sides of the store: striped stalls, parked cars, cart corrals, and street lights 16 m apart | [at night](Captures/ParkingLot_Night.png) |
| **Roads**: an avenue, connector roads and a back road, with sidewalks, crosswalks, and evenly spaced street lights that stop short of every junction | overview captures |
| **Suburbs**: 3–4 bedroom homes (a bed in every bedroom) with garages, driveways and mailboxes, and lit streets | [homes](Captures/Neighborhood_Homes.png), [without roof](Captures/Neighborhood_Home_NoRoof.png), [at night](Captures/Neighborhood_Night.png) |
| **Corporate campus**: 1–2 first-storey office buildings, each with a main lobby at the entrance, an out-of-order elevator off the lobby, and rows of cubicles (desk, desk shelf, computer, monitor, keyboard, mouse, speakers), plus an office car park | [interior](Captures/Corporate_Interior.png), [lobby and elevator](Captures/Corporate_Lobby_Elevator.png), [cubicle](Captures/Corporate_Cubicle.png) |
| **Textures**: a 48-tile atlas drawn with the character and enemy pipelines' ink, hatching and grime helpers | `trunk/Tools/MapArt/generate_textures.py` → `Art/Maps/Textures/voxel_atlas.png` |
| **Day and night**: street lights switch on at night, and the store and offices keep warm ceiling lights | `Map*_Overview_Night.png` |
| **Destructible buildings**: blasts carve voxels out as debris, unsupported blocks fall, buildings collapse below 45 % integrity, and a home's roof comes down with its walls | [store front](Captures/Destruction_StoreFront.png), [collapsed home](Captures/Destruction_HomeCollapsed.png) |
| **`MapReview.unity`**: an isometric camera on the map. **1–3** switch map, **F** focuses each biome, **N** toggles day and night, **R** hides roofs, **left click** blasts, **Z** gives gameplay zoom, **O** gives an overview, **X** rebuilds the map | `Assets/ClosingCrew/Scenes/MapReview.unity` |
| **In the game**: every work day is played on one of the maps, chosen at random. The prototype's gameplay sits on the map: shelves customers shop from, every checkout lane as a register, the service desk, the baler, restrooms, the freight truck on the back road, and spawns in the lot and on the roads. Store damage states blast the real voxel walls, and the street lights come on at nightfall | `Gameplay/MapStoreBuilder.cs`, `Assets/Resources/MapPrefabSet.asset`; [day](Captures/Game_Map1_Day.png), [night](Captures/Game_Map1_Night.png) |
| **28 map PlayMode tests**, including 2 that play real work days in `ClosingCrew.unity` on every map (111 in the full suite, all passing), a one-click builder and captures | `Tests/PlayMode/MapPipelineTests.cs`, **Closing Crew › Map Pipeline** |

## Does it look like your game?

**Mostly yes.** Seen from the game's isometric angle, the store matches the mockups' layout: a cut-away interior, a checker floor, stocked shelves, checkout lanes with lane lights, and dark asphalt with pools of warm street light at night. Every surface uses the same inked, grimy texture language as the crew and enemies.

**Where it falls short:**
- **Everything on screen is generated.** The playable crew wear the generated crew prefabs (see the Character pipeline README), the enemies are the generated enemies, and the world is the generated map.
- **Store damage can't be repaired visually.** Repairs restore the store's health, but blasted voxels stay blasted.
- **Checkout lanes are capped at 9** (your decision). A tenth lane would run into the service desk.
- **Big prefabs.** Map1 is 7.2 MB and the others are about 5.8 MB. Merging the cubicle meshes would shrink them; that decision is the Tech Director's.
- **Roads end at the map edge.** There is no off-map scenery yet.
- The voxel art is procedural placeholder in the target style, not final hand-made levels.
