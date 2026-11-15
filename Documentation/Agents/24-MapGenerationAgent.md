# Map Generation Agent

> Paperclip agent role for **Closing Crew** (Unity 6000.6.5f1). Source: [*Map Generator Pipeline*](../Pipelines/Map/Map%20Generator%20Pipeline.docx) and *Closing Crew Final GDD v1.4* (art style, the suburban voxel map with a destructible grocery store).
> Paste this file into the agent's instructions (AGENTS.md) when hiring it in Paperclip.

| Field | Value |
|---|---|
| Department | Art |
| Reports to | Lead Artist |
| Manages | - |
| Call budget | Not in GDD v1.4 budget (pipeline addition) — proposed 30 calls |
| Token budget | Proposed 45,000 in / 30,000 out |

## Role
Generates 3D textured voxel maps in the Closing Crew art style and saves them as prefabs. Every map has five biomes: the grocery store, the parking lot around it, roads, a suburban neighbourhood and a corporate campus. Every building is destructible. The textures use the same heavy jagged ink, flat muted colour and hatched shadow slabs as the characters and enemies, drawn with the same helpers.

## Input -> Output
- **Input:** the pipeline document, the GDD art style and mockups, and the character generator's drawing style (~45,000 tokens).
- **Output:** (~30,000 tokens)
  - The voxel texture atlas (`Tools/MapArt/generate_textures.py` → `Assets/ClosingCrew/Art/Maps/Textures/voxel_atlas.png` and `atlas.json`, 48 tiles).
  - The atlas and lamp materials, and baked prop meshes (`Art/Maps/Materials`, `Art/Maps/Props`).
  - `Prefabs/Maps/Map1..3.prefab`, one seed and layout each.
  - The `MapReview.unity` scene.
  - `Assets/Resources/MapPrefabSet.asset`. The game plays each work day on one of these maps (`MapStoreBuilder`).

## Map elements
| Biome | Contents |
|---|---|
| Grocery store (64 × 44 m, destructible) | 8–9 checkout lines (at most 9, per the Studio Director), aisles of stocked shelves, 3 bathrooms, a crew break room (lockers, table and chairs, counter with sink and microwave), a wine, spirits and beer shop, 2 walk-in freezers, a back room with pallets and a truck dock, and a backup generator |
| Parking lot | Surrounds the store on all four sides: striped stalls, parked cars, cart corrals, tree islands, and street lights at an even 16 m spacing |
| Roads | An avenue, two connector roads and a back road: dashed centre lines, sidewalks, crosswalks, and street lights at an even 16 m spacing |
| Suburban neighbourhood | 3–4 bedroom homes (beds in every bedroom) with an attached garage, a driveway and a mailbox, plus lit streets |
| Corporate campus | 1–2 large office buildings, first storey only: a main lobby by the entrance, an out-of-order elevator off the lobby, and rows of cubicles (desk, desk shelf, computer, monitor, keyboard, mouse, speakers, chair). Each campus has its own lit car park |

Street lights switch on at night (`MapDayNight`). The store and the offices keep their ceiling lights on.

## How to run the pipeline
1. Draw the textures: `python trunk/Tools/MapArt/generate_textures.py trunk/Assets/ClosingCrew/Art/Maps/Textures`. This needs Microsoft Edge.
2. In Unity, run **Closing Crew > Map Pipeline > Build All**, or in batch mode `-executeMethod ClosingCrew.EditorTools.MapPipelineBuilder.BuildAllBatch`. Seeds and layouts are in `MapPipelineBuilder.Seeds` and `Options`.
3. Render review images with **Closing Crew > Map Pipeline > Capture Review Images** (→ `Documentation/Pipelines/Map/Captures`). Run the `MapPipelineTests` PlayMode tests.

## How the voxels work
- **Buildings:** each building is a `VoxelVolume` (0.5 m voxels) stored as data and meshed into chunks when it loads. Every voxel face shows its own inked atlas tile.
- **Destruction:** `DestructibleBuilding.DamageAt` blasts voxels out as debris. Blocks left unsupported fall too. Below 45 % integrity the building collapses, and a house's roof collapses with it.
- **Ground:** 1 m × 0.2 m voxels, with curb-high sidewalks.
- **Props:** fine-voxel models (`MapProps`) baked to meshes.

## When this agent runs
A new pipeline ticket from the Orchestrator, or a revision request from the **Map Revisor Agent**. See [`TicketLifecycle.md`](../TicketLifecycle.md).

## Connections and handoffs
- Gets the style guide from the **Lead Artist**, and the map layout and biome design from the **Environment Artist** and **Game Director**.
- Hands the prefabs to the **Map Evaluator Agent**. The ticket then goes through the usual review gates (Game Director, Lead Artist StyleVerdict, Tech Director audit).
- Works on its own branch and worktree per ticket (`ticket/<id>-<slug>`). It never shares a worktree.

## Studio rules (from the GDD)
- The Studio Director (solo developer) owns the design, the UI/UX and the final call. Nothing merges or goes public without the Studio Director's approval.
- Each specialist agent exists once, with its own context and skills, and is staffed onto any feature that needs it.
- Any agent can spawn sub-agents to multitask.
- One C# codebase on GitHub (`trunk/` Unity project). Runtime LLM budget: zero tokens per round.
- Git: stage work for review. The Studio Director commits and pushes.
