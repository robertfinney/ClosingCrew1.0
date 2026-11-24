# Enemy Generator Pipeline: Results

The [Enemy Generator Pipeline](Enemy%20Generator%20Pipeline.docx) ran end to end. The Generation Agent built the enemies, the Evaluator Agent reviewed them, and the Revisor Agent fixed what the Evaluator found. Agent roles: [`21`](../../Agents/21-EnemyGenerationAgent.md), [`22`](../../Agents/22-EnemyEvaluatorAgent.md), [`23`](../../Agents/23-EnemyRevisorAgent.md). Full detail is in the [Evaluation Report](EnemyEvaluationReport.md) and the [Revision Log](EnemyRevisionLog.md).

![Lineup](Captures/EnemyLineup.png)

## What was generated

| Content | Where |
|---|---|
| **15 rigged, animated enemy prefabs**, `Enemy1`–`Enemy15`: 5 types × 3 variants | `trunk/Assets/Prefabs/Enemy/` |
| Human: Looter (hoodie, jeans, sneakers), Raider (patchwork leather and metal, goggles, spiked pipe), Secret Agent (black suit, tie, white shirt, sunglasses, baton) | Enemy1–3 |
| Zombie: Shambler, Screamer, Rotter. Corpse-gray skin, feral snarling faces, torn and bloody NPC clothes | Enemy4–6 |
| Alien: Dome Grey, Tallhead, Ridgeback. Black eyes, gray skin, no hair or uniform, tall and lanky at three heights | Enemy7–9 |
| Demon: Warlord (obsidian armor, ram horns), Chainbearer (spiked chain bandolier, bull horns), Hollow (no uniform, gazelle horns). Fangs, talons, asymmetric bone spikes | Enemy10–12 |
| Tentacle beast: Watcher (6 eyes, 2 mouths), Maw (4, 1), Abomination (8, 4). 8 three-segment tentacles each | Enemy13–15 |
| **146 sprite parts** from a re-runnable generator that reuses the crew generator's ink style. Humans and zombies also use the crew's heads, hair, facial hair and limbs | `trunk/Tools/EnemyArt/generate_enemy_parts.py` → `Assets/ClosingCrew/Art/Enemies/Parts/` |
| **Every element** in the document as data, with a validator for each type's rules | `EnemyAppearance.cs`, `EnemyPartLibrary.asset` |
| **Rig.** `EnemyRig` extends the crew `CharacterRig`. Humans and zombies show their face, side profile or back of head across the 8 directions, with far limbs tucked behind the body, exactly like the crew | `Scripts/Enemies/EnemyRig.cs`, `EnemyLook.cs` |
| **25 animation clips**: Idle, Walk, Attack, Dodge and Death for each type (zombie shamble and claw, alien lanky stride and stab, demon stomp and talon slash, beast tentacle ripple and whip). One Animator Controller plus 4 override controllers | `Art/Enemies/Animations/` |
| **`EnemyController.cs`**: idle, 8-axis movement, attack and dodge. AI chases and attacks crew and customers, telegraphs its swings and dodges crew swings. Player and Scripted modes are for review and tests. No `CrewMemberInput` | `Scripts/Enemies/` |
| **Review scene**: one row per type with its variants side by side. **Tab** selects, **P** takes control (WASD, click, space), **H** makes everyone hunt a crew bait that fights back, **J** hits, **K** kills, **R** resets, **O** gives an overview, **G** switches to game zoom, the mouse wheel and **Z** zoom | `Assets/ClosingCrew/Scenes/EnemyReview.unity` |
| **In the game**: night events (panicked mob, rival store, zombie outbreak, alien invasion, mist, and Hell on Earth for the demons) spawn these prefabs. The prototype enemy brain keeps the pathing, targeting, store assault, loot and balance; the prefab is its animated body. Mobs and hordes get a random look per spawn | `Actors/Enemy.cs`, `Assets/Resources/EnemyPrefabSet.asset`; [night capture](Captures/GameNight_Events.png) |
| **40 enemy PlayMode tests** (83 in the full suite, all passing), including one that plays a real night in `ClosingCrew.unity`; a one-click builder and review captures | `Tests/PlayMode/EnemyPipelineTests.cs`; **Closing Crew › Enemy Pipeline › Build All / Capture Review Images**; `Captures/` |

## Does it look and play like your game?

**Mostly yes.** The enemies use the crew's Darkest Dungeon ink style: heavy jagged outlines, flat colour, hatched shadow slabs. Humans and zombies are literally built on the crew rig, so they move and turn like the crew, but they never wear the red store shirt. Each type has its own motion and its own reach, speed and dodge personality. Each enemy carries a faint aura in its type's colour, which separates enemies from crew and from the dark parking-lot ground at gameplay zoom ([capture](Captures/GameplayZoom_Ortho12.png)).

**Where it falls short:**
- **Demons have no night event yet.** They are built and registered, but the GDD's events have no demon night (Game Director).
- **The game's crew are still the prototype's primitives.** The generated enemies now fight the prototype `CrewMember`. Swapping in the generated crew prefabs is a separate task.
- **Performance.** A full night can put up to 70 sprite enemies (32–68 sprite parts each) on screen. The Sprite Atlas is still pending the Tech Director's project setting.
- **Same behaviour for every type.** All five types use the same chase-and-swing AI with different stats. Type-specific moves (zombie lunge, demon charge, beast sweep) are a Game Director call.
- **Small details at game zoom.** Fangs and talons are 1–3 px in play, as with the crew's faces.
- These are procedurally drawn placeholders in the target style, not final hand-painted art.

## What did the review catch?

The **Evaluator** reported 1 Major and 11 Minor defects (D1–D12; its summary line says 10 Minor, but the defect table lists 11). The most important were:
- **The darkest variants vanished on the game's dark ground** (Major), now fixed with lighter palettes, auras and a contrast test.
- The front-facing beast was lopsided.
- Zombie arms pointed sideways toward the camera.
- Corpses were solid and never despawned.
- AI swings tracked their target through the wind-up.
- The review scene could not show dodges.

The **Revisor** fixed all of them and added 10 regression tests. After your go-ahead, the Revisor also wired the prefabs into the night events (D7), with 6 more tests. One of those tests caught a new problem: enemies dodged *after* a hit had already landed. That is fixed too.

**Studio Director decisions (2026-11-14):** the alien's "endomorph" in the pipeline document meant *ectomorph*, so tall and thin as built is correct. The prefabs replace the prototype enemies in events now (see the Revision Log, D7).
