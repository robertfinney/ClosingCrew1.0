# Closing Crew — Automated Flow Description

28 Nov 2026 · Studio Director · Live doc: https://claude.ai/artifact/QozRHHf4Nx5YShQShUBih1

## Overview

Every agent output reaches a playable scene through the same six steps; the only human actions are running commands, never converting files.

![Agent source becomes a working scene through one build command](AutomatedFlow_Overview.png)

*Closing Crew content flow · 6 steps, 1 revise loop.*

Agents never hand over finished Unity assets. They change source, a builder regenerates the assets from it, and the game loads them by convention, so the output works in a scene as soon as it is built.

## Per-pipeline flow

Each pipeline's agents write source (a generator script and C# data), never finished Unity assets; one editor builder turns that source into everything the game loads.

| Pipeline | Agent output | Engine import (one command) | What the game loads |
| --- | --- | --- | --- |
| Character | `Tools/CharacterArt/generate_parts.py` (SVG parts) + rig and look C# | `CharacterPipelineBuilder`, `CrewPrefabSetBuilder` | `Resources/CrewPrefabSet` → crew prefabs and roster looks |
| Enemy | `Tools/EnemyArt/generate_enemy_parts.py` + enemy definitions | `EnemyPipelineBuilder` | `Resources/EnemyPrefabSet` → enemy prefabs, pooled at spawn |
| Map | `Tools/MapArt/generate_textures.py` (voxel atlas) + `MapGenerator`, seeds in `MapBuildSpec` | `MapPipelineBuilder.BuildAllBatch` | `Resources/MapPrefabSet` → 3 map prefabs; `MapStoreBuilder` wires shelves, lanes and tasks at run time |
| Style Guide | Shaders, `UiSkin`, VFX via `Tools/VfxArt/generate_vfx.py`, post-processing settings | `PostFxProfileBuilder` | `Resources/ClosingCrewPostFx` + shaders loaded by name |
| Item | `Tools/ItemArt/generate_item_parts.py` (77 sprites + `parts.json`) + `ItemCatalog` stats | `ItemPipelineBuilder.BuildAllBatch` | `Resources/ItemLibrary` → 33 definitions and prefabs for loot, shelves, HUD and gear |

Each pipeline also has a capture command (`*PipelineCapture`, `ItemInGameCapture`) that renders the result in its review scene or a real work day, so the evaluator agent judges what a player would see.

## Why no manual reformatting

Five contracts mean an agent's output is already in the engine's format; nobody re-saves, renames or re-wires anything by hand.

1. **Generators emit engine-ready files.** Sprites come out as PNGs at the engine's scale (2 px per art unit, 400 pixels per unit) with a `parts.json` that records each sprite's size and pivot. The builder sets import settings from that file, so a re-rendered sprite lands with the right pivot and size.
2. **One C# source of truth for data.** Stats live in `ItemCatalog` and `GameConfig` and match the design CSVs field for field (`StatsCsvExporter` writes the CSVs back out). Builders create the ScriptableObject definitions from that code, so stats are never typed into the editor.
3. **Builders own every generated asset, deterministically.** `ItemPipelineBuilder` and `MapPipelineBuilder` update prefabs, animation controllers and review scenes in place, keeping their IDs. A rebuild with no changes leaves all 320 item files and 145 map files unchanged, and a check command fails if one moves.
4. **The game finds content by convention, not by hand-wired references.** Each pipeline publishes one set into `Resources` (`ItemLibrary`, `MapPrefabSet`, `CrewPrefabSet`, `EnemyPrefabSet`). Runtime code loads that set by name and looks items up by ID and variant, so a new item or map works in loot, shelves, the HUD and LAN play without any scene edit.
5. **Tests and captures prove it works in a scene.** 309 PlayMode tests load the real game scene and check behaviour (loot spawns the item prefab, the basket follows the hand, street lights reach full brightness at night). Capture commands render the review scenes and a live work day for the evaluator agent.

## Where people still step in

The flow is hands-off for formatting, but not for running Unity: the agents' container has no Unity editor or Edge, so these steps run on the Studio Director's Windows machine.

- **Rendering sprites:** the generators need Microsoft Edge to rasterise SVG, so the agent lists the sprites to re-render and the Studio Director runs one command.
- **Building and testing:** Build All, the PlayMode suite and the capture commands run in Unity on Windows (about 15 to 25 minutes per merge pass).
- **In-game captures:** the HUD is drawn with IMGUI, so `ItemInGameCapture` needs a visible editor window rather than batch mode.
- **Merging and judgement:** a person reviews the captures, splits agents' staged changes into commits and decides what ships.

These are run steps, not reformatting steps: each is a single command, and none of them edits an agent's output by hand.
