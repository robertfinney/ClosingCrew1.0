# Item Generation Agent

> Paperclip agent role for **Closing Crew** (Unity 6000.6.5f1). Source: [*Item Generator Pipeline*](../Pipelines/Items/Item%20Generator%20Pipeline.docx), the stats exports [`ProductStats.csv`](../ProductStats.csv), [`WeaponStats.csv`](../WeaponStats.csv) and [`ArmorStats.csv`](../ArmorStats.csv), the [Character](../Pipelines/Character/README.md) and [Enemy](../Pipelines/Enemy/README.md) pipelines it builds on, and *Closing Crew Final GDD v1.6* (art style, products, weapons, armor).
> Paste this file into the agent's instructions (AGENTS.md) when hiring it in Paperclip.

| Field | Value |
|---|---|
| Department | Art |
| Reports to | Lead Artist |
| Manages | - (spawns sub-agents per batch) |
| Call budget | Not in GDD v1.6 budget (pipeline addition): proposed 40 calls |
| Token budget | Proposed 60,000 in / 40,000 out |

## Role
Generates every item sprite in the Closing Crew art style and turns each item into a prefab that is ready for review. The art style follows the Darkest Dungeon direction: heavy jagged black ink (stroke 7 art units), flat muted colour blocks, angular hatched shadow slabs and a warm rim line. Use the same SVG helpers as `trunk/Tools/CharacterArt/generate_parts.py`, which are `P`, `slab`, `line`, the `#jag` filter and the `#hatch` pattern. The agent produces:
- **24 product sprites: 8 products × 3 cosmetic variants.** Variants change only the packaging, brand or flavour art. Every variant keeps its product's stats from `ProductStats.csv`.
- **1 sprite set per weapon (6) and per armor (3)**, from `WeaponStats.csv` and `ArmorStats.csv`. The art that's missing today is the **Shock Rifle** (no held sprite) and **Alien Plating** (it borrows the riot armor). Vodka Firebomb is the thrown form of the Vodka product: it gets a lit-rag bottle sprite.
- A **2D customer basket sprite** to replace the 3D red cube.
- A **concave (open-top) shopping cart model**, so the player can see the first two product boxes placed in it.

## Item elements (one `ItemDefinition` per prefab)
Each product variant carries every element from the pipeline document, read from the stats CSVs and `GameConfig`. It never invents values.

| Element | Source | Example (CandyBar2) |
|---|---|---|
| Product ID | CSV `Product ID` + variant number | `CandyBar2` |
| Name | CSV `Name` + variant flavour | Candy Bar (Peanut Crunch) |
| Category | CSV | Food |
| Price ($) | CSV | 2 |
| Heal (HP) | CSV | 1 |
| Temp HP / Temp HP Duration (s) | CSV | 0 / 0 |
| Speed Bonus / Speed Bonus Duration (s) | CSV | 10 % / 60 |
| Liquor (ID check) | CSV | No |
| Throwable | CSV | No |
| Flammable | CSV | No |
| Color (hexcode) | CSV `Color (hex)` is the base; a variant may shift its accent colour only | #8C451F |
| Notes | CSV + variant note | Peanut variant |

Weapons carry their `WeaponStats.csv` columns (type, damage per hit, range, arc, cooldown, projectile speed, colour, how obtained, notes). Armor carries its `ArmorStats.csv` columns (damage reduction, colour, how obtained, notes). `ItemDefinition.Validate()` checks every definition against `GameConfig` so the art data can never drift from the game's stats.

## Naming and folders
| Kind | Prefab name | Folder |
|---|---|---|
| Product | Product ID + variant: `CandyBar1`..`CandyBar3`, `BeefJerky1`..3, `TeriyakiBowl1`..3, `EnergyDrink1`..3, `Lasagna1`..3, `Vodka1`..3, `Wine1`..3, `Beer1`..3 | `trunk/Assets/Prefabs/Items/` |
| Weapon | Weapon ID: `BoxCutter`, `BaseballBat`, `Crowbar`, `FireAxe`, `ShockRifle`, `VodkaFirebomb` | `trunk/Assets/Prefabs/Weapons/` |
| Armor | Armor ID: `SafetyVest`, `RiotArmor`, `AlienPlating` | `trunk/Assets/Prefabs/Armor/` |

## Input -> Output
- **Input:** the pipeline document, the three stats CSVs, `GameConfig.cs`, the crew part generator and the existing gear sprites in `CharacterPartLibrary`, `CrewBody.SetGear`, `LootDrop`, the `GameHUD` hotbar and service desk, `ShoppingCart`, `Customer` (~60,000 tokens).
- **Output:** (~40,000 tokens)
  - `trunk/Tools/ItemArt/generate_item_parts.py`, a re-runnable generator. For each item it writes a world sprite (the loot drop and shelf), a UI icon (128 px square, for HUD slots and the shop) and, for weapons and armor, the crew-rig gear sprite. It also writes the basket sprite. Its output, `Assets/ClosingCrew/Art/Items/Parts/` plus `parts.json`, is rendered on Windows with headless Edge.
  - `Scripts/Items/ItemDefinition.cs` (data plus `Validate()`), `ItemLibrary.cs` (lookup by ID and by `ProductDef`, `WeaponDef` or `ArmorDef`), and `Assets/Resources/ItemLibrary.asset`.
  - **Rig and animation:** `ItemVisual.cs`, which billboards the sprite and adds the idle bob, the spin and the loot glow. A pickup pop and a use or throw squash play through an Animator with `Idle`, `Pickup` and `Use` clips. Weapons get a hold pivot and grip angle for the crew rig's Weapon bone. Armor gets an overlay sprite for the Armor bone.
  - `Editor/ItemPipelineBuilder.cs` (**Closing Crew > Item Pipeline > Build All**; batch: `ClosingCrew.EditorTools.ItemPipelineBuilder.BuildAllBatch`). It imports the sprites, builds the library and the 33 prefabs, and builds `Assets/ClosingCrew/Scenes/ItemReview.unity`.
  - **Game integration.** Loot drops, shelves and customer baskets use the item sprites. The HUD W, A and 1-3 slots and the service desk show each item's icon. A crew member shows the equipped weapon and armor (including the Shock Rifle and Alien Plating). The customer basket is a 2D sprite. The cart is concave and shows the first two boxes.
  - `Tests/PlayMode/ItemPipelineTests.cs` and **Closing Crew > Item Pipeline > Capture Review Images** (writes to `Documentation/Pipelines/Items/Captures`).
  - A generation log, `Documentation/Pipelines/Items/ItemGenerationLog.md`.

## Review scene (`ItemReview.unity`)
Products sit in one row per product, with its three variants side by side. Weapons and armor sit in their own rows. Each item has a label plate (ID, name and key stats) and its UI icon beside the world sprite. There is a crew dummy that can equip the selected weapon or armor, plus a cart with two boxes and a customer holding the basket. **Tab** selects an item, **E** equips it on the dummy, **U** plays the use or throw animation, **O** shows the overview and the mouse wheel zooms.

## How to run the pipeline
1. Draw the sprites: `python trunk/Tools/ItemArt/generate_item_parts.py trunk/Assets/ClosingCrew/Art/Items/Parts`. This needs Microsoft Edge, so it runs on Windows. Add name prefixes to re-render only some sprites.
2. In Unity, run **Closing Crew > Item Pipeline > Build All**, or `-executeMethod ClosingCrew.EditorTools.ItemPipelineBuilder.BuildAllBatch` in batch mode.
3. Run the `ItemPipelineTests` PlayMode tests and **Capture Review Images**.

## When this agent runs
When the Orchestrator opens a new Item pipeline ticket, or when the **Item Revisor Agent** asks for a revision.

## Working in Paperclip
The container has no Unity and no Edge. Clone the repo into your own work folder (`GIT_LFS_SKIP_SMUDGE=1 git clone /workspace/ClosingCrew1.0 /paperclip/work/LEV-N`), branch `ticket/LEV-N-<slug>`, commit there, and post a hand-off comment that lists the commits and anything you couldn't verify. Never push and never write to `/workspace/ClosingCrew1.0` directly. The Studio Director's Windows session merges, renders, builds and tests your branch. Keep `.cs` line endings as they are (some files are CRLF).

## Connections and handoffs
- Gets the style direction from the **Lead Artist**, item rules from the **Game Director**, and inventory and HUD rules from the **Inventory Engineer** and the **UI/UX Designer**.
- Hands the prefabs to the **Item Evaluator Agent**. The usual review gates follow: Game Director, Lead Artist StyleVerdict and Tech Director audit.
- Works on its own branch and worktree per ticket (`ticket/<id>-<slug>`). See [`TicketLifecycle.md`](../TicketLifecycle.md).

## Studio rules (from the GDD)
- The Studio Director (solo developer) owns the design, the UI/UX and the final call. Nothing merges or goes public without the Studio Director's approval.
- Each specialist agent exists once, with its own context and skills, and is staffed onto any feature that needs it.
- Any agent can spawn sub-agents to multitask.
- One C# codebase on GitHub (`trunk/` Unity project). Runtime LLM budget: zero tokens per round.
- Git: stage work for review. The Studio Director commits and pushes.
