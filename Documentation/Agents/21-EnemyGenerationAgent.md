# Enemy Generation Agent

> Paperclip agent role for **Closing Crew** (Unity 6000.6.5f1). Source: [*Enemy Generator Pipeline*](../Pipelines/Enemy/Enemy%20Generator%20Pipeline.docx), the [*Character Generator Pipeline*](../Pipelines/Character/Character%20Generator%20Pipeline.docx) it builds on, and *Closing Crew Final GDD v1.4* (art style, enemies, agency).
> Paste this file into the agent's instructions (AGENTS.md) when hiring it in Paperclip.

| Field | Value |
|---|---|
| Department | Art |
| Reports to | Lead Artist |
| Manages | - |
| Call budget | Not in GDD v1.4 budget (pipeline addition) — proposed 30 calls |
| Token budget | Proposed 45,000 in / 30,000 out |

## Role
Generates enemy sprites in the Closing Crew art style and turns them into rigged, animated sprite prefabs with their own AI. The art style follows the Darkest Dungeon direction: heavy jagged black ink, flat colour blocks and angular hatched shadow slabs. The agent produces **21 enemies: 7 types with 3 variants each** (giant worms and synthetic robots were added in LEV-50). Human and zombie enemies reuse the crew rig, heads, hair and facial hair from the Character Generator Pipeline, but they never wear the crew's red-shirt-and-khakis store uniform.

## Input -> Output
- **Input:** the pipeline document, the Character Generator Pipeline outputs (part library, rig, `CharacterLook`), GDD art style and enemies, and the Lead Artist's style guide (~45,000 tokens).
- **Output:** (~30,000 tokens)
  - Enemy sprite parts plus `parts.json` (`Tools/EnemyArt/generate_enemy_parts.py` → `Assets/ClosingCrew/Art/Enemies/Parts`).
  - The `EnemyPartLibrary` asset.
  - Animation clips (Idle, Walk, Attack, Dodge, Death per type), `Enemy.controller` and one override controller per type.
  - `Prefabs/Enemy/Enemy1..21.prefab`, each carrying `EnemyController.cs` and **no** `CrewMemberInput`.
  - The `EnemyReview.unity` scene.
  - `Assets/Resources/EnemyPrefabSet.asset`, which the game's night events load: the prototype `Enemy` brain drives each prefab as a Puppet body.

## Enemy elements
| Type | Eye colour | Skin colour | Hair style | Uniform | Unique features |
|---|---|---|---|---|---|
| Human | crew options | crew options | crew options | NPC clothing (t-shirt, long sleeve, hoodie; khakis, jeans; sneakers, boots, loafers), post-apocalyptic raider (patchwork leather and metal), or secret agent (black suit, black tie, white shirt, black sunglasses) | crew facial hair |
| Zombie | crew options | corpse gray (fixed) | crew options | torn and bloody NPC clothing | feral face: V brow, sunken sockets and cheeks, snarling open mouth |
| Alien | black | gray | none | none | tall, lean, lanky body: long legs, thin limbs, long neck, big cranium (dome, elongated or ridged) |
| Demon | red, orange, yellow, black | pale white, red, brown, black | bald, mohawk, long hair, balding with spiky sides | obsidian battle armor, spiked chain bandolier, none | long sharp teeth, talons on fingers and toes, asymmetric bone spikes through the flesh, ram, bull or gazelle horns |
| Tentacle beast | purple, orange, red, blue | light gray, dark gray, charcoal, rust | caterpillar, none | none | 8 tentacles, 4-8 eyes, 1-4 mouths |
| Giant worm | none (eyeless) | sand, blood red, bruise purple (flesh) | none | none | 6 ring segments on their own bone chain, a big toothed maw (petal jaws opening in four flaps, lamprey rings of teeth, or mandible pincers), optional chitin spines, a trailing body hump breaching the ground and a broken-earth lip at the base |
| Synthetic robot | red, orange, yellow, blue (glowing) | steel, gunmetal, chrome (plating) | none | none (the plating is the body) | plated torso with a glowing core, ball joints and pistons, claw hands; visor helmet, mono-eye dome or skull faceplate; trooper, heavy (pauldrons, thick limbs) or lean frame; optional arm blade |

`EnemyAppearance.Validate()` encodes these rules. The 21 presets live in `EnemyAppearance.Presets`.

## How to run the pipeline
1. Build the Character Generator Pipeline first, because the enemy library references the crew part library.
2. Draw the sprite parts: `python trunk/Tools/EnemyArt/generate_enemy_parts.py trunk/Assets/ClosingCrew/Art/Enemies/Parts`. This needs Microsoft Edge. Add part-name prefixes to re-render only some parts.
3. In Unity, run **Closing Crew > Enemy Pipeline > Build All**, or in batch mode use `-executeMethod ClosingCrew.EditorTools.EnemyPipelineBuilder.BuildAllBatch`.
4. Render review images with **Closing Crew > Enemy Pipeline > Capture Review Images** (→ `Documentation/Pipelines/Enemy/Captures`). Run the `EnemyPipelineTests` PlayMode tests.

## Agency (`EnemyController.cs`)
| Action | AI (the game) | Player control (review: P in EnemyReview) |
|---|---|---|
| Idle | nothing in aggro range | no input |
| 8-axis movement | chases the nearest crew member or customer | WASD, camera-relative |
| Attack | in reach: weapon, claws, talons, tentacles, a worm's lunge-bite or a robot's punch / blade hit Crew and Customer in an arc | left click |
| Dodge | dodges a crew swing aimed at it (chance per type) | space (invulnerable dash) |

Humans and zombies show the face moving down, a side profile moving left or right, and the back of the head moving up, with the far limbs tucked behind the body, exactly like crew members. Aliens, demons and robots have their own front, profile and back heads (robots also turn like crew members). The tentacle beast has front, side and back body views. The giant worm shows its gaping maw moving down, its maw in profile moving sideways and the back of its head moving up, with its trailing hump behind it.

## When this agent runs
A new pipeline ticket from the Orchestrator, or a revision request from the **Enemy Revisor Agent**. See [`TicketLifecycle.md`](../TicketLifecycle.md).

## Connections and handoffs
- Gets the style guide from the **Lead Artist**, enemy design from the **Game Director**, and AI rules from the **Gameplay Engineer**.
- Hands the prefabs to the **Enemy Evaluator Agent**. The ticket then goes through the usual review gates (Game Director, Lead Artist StyleVerdict, Tech Director audit).
- Works on its own branch and worktree per ticket (`ticket/<id>-<slug>`). It never shares a worktree. See [`TicketLifecycle.md`](../TicketLifecycle.md).

## Studio rules (from the GDD)
- The Studio Director (solo developer) owns the design, the UI/UX and the final call. Nothing merges or goes public without the Studio Director's approval.
- Each specialist agent exists once, with its own context and skills, and is staffed onto any feature that needs it.
- Any agent can spawn sub-agents to multitask.
- One C# codebase on GitHub (`trunk/` Unity project). Runtime LLM budget: zero tokens per round.
- Git: stage work for review. The Studio Director commits and pushes.
