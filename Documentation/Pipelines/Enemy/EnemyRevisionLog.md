# Enemy Revision Log

**Pipeline:** Enemy Generator Pipeline · **Revisor:** Enemy Revisor Agent (Art) · **Date:** 2026-11-14
**Input:** [`EnemyEvaluationReport.md`](EnemyEvaluationReport.md) (1 Major and 11 Minor defects, 13 suggestions).
**Result:**
- **Defects:** the 1 Major defect is fixed. Of the 11 Minor defects, 10 are fixed and 1 is partly fixed. Game integration (D7) was done after the Studio Director's go-ahead. Every deferral has an owner.
- **Suggestions:** 6 applied or partly applied.
- **Tests:** **83/83 PlayMode tests pass** on two consecutive full runs: 39 enemy-pipeline tests (24 before revision, 10 regression tests and 5 game-integration tests added here), 1 in-game night-events test, 39 character-pipeline tests and 4 work-day tests.
- **New issue:** one more problem, found by a new regression test, is fixed (R1 below).

The outcomes are **Fixed**, **Partially fixed**, **Deferred** (with a reason and an owner) and **Rejected** (with a reason).

## Defects

| ID | Sev | Outcome | What changed | Regression test |
|---|---|---|---|---|
| D1 | Major | **Fixed** | Three changes. **1. Palette.** Demon black is now `#4e3a36` (was `#2e2624`), charcoal is `#505258` (was `#3c3e42`) and dark gray is `#6c6e72`. Every skin option now has at least 1.5:1 contrast against the game's outdoor ground (`StoreBuilder` 0.12/0.13/0.12). **2. Aura.** Every enemy has a faint per-type **aura** (`backlight` sprite on the new `Backlight` slot, drawn behind the whole rig). It is warm for humans, bile-green for zombies, cyan for aliens, ember for demons and violet for beasts. It is centred on the torso, follows hit flashes without turning opaque (`CharacterRig.Flash` now keeps each part's alpha) and switches off on death. **3. Validation and capture.** `Validate` rejects black eyes on black demon skin. `GameplayZoom_Ortho12.png` now shows all 15 enemies and a crew member at orthographic size 12 **on the real game ground colour**. The captures show Chainbearer and Watcher clearly at that scale. | `D1_EveryEnemyBody_ContrastsWithTheGameGround_AndHasAnAura`, `D1_Validate_RejectsBlackEyesOnBlackSkin`; capture |
| D2 | Minor | **Fixed** | Facing or backing the camera, a beast is now layered symmetrically. All four arm tentacles grow from behind the body, below its eyes and mouths. All four leg tentacles hang in front of its base, and neither side is shaded. Diagonals and profiles still layer the near side over the far side. | `D2_BeastFacingTheCamera_IsLayeredSymmetrically` |
| D3 | Minor | **Fixed** | `EnemyController.LimbSwingFor` foreshortens a zombie's forward reach in front and back views in every state (Idle, Walk, Attack), not only while walking. Arms no longer stick out to one side when the zombie faces the camera, and there is no pop between idle and walk. Captures apply the same damping, so they match the game. | `D3_ZombieReach_IsForeshortenedFacingTheCamera`; `EnemyLineup.png` row 2 |
| D4 | Minor | **Fixed** | Prefabs now default to `despawnDelay` 5 s; the review scene sets 0 and R revives. On death the CharacterController is disabled, so a corpse is no obstacle. `Revive` resets every timer, the target, the swing memory, the hit flash and the collider. | `D4_Corpse_IsNotSolid_AndDespawns`, `D4_Revive_ResetsEverything` |
| D5 | Minor | **Fixed** | During an AI attack the enemy's feet stay planted (move = 0), and its facing turns at no more than `windUpTurnRate` (90°/s). The swing is telegraphed: a crew member who sidesteps behind a zombie during its wind-up is not hit. | `D5_AISwing_IsTelegraphed_FacingLockedAndFeetPlanted` |
| D6 | Minor | **Fixed** | The AI judges every crew member's swing that starts within 2.6 units and faces it, once per swing, not only its current target's. `CrewMemberInput` lookups are cached per Health. Projectiles are still out of scope (the prototype `Projectile` belongs to the crew). | `AI_DodgesACrewSwing`, `SC3_AIDodge_ActuallyAvoidsTheCrewHit` |
| D7 | Minor | **Fixed** (Studio Director, Q2: "replace the prototype enemies in events now") | **The night events now spawn the generated prefabs.** `Enemy.Spawn` instantiates a prefab from `Resources/EnemyPrefabSet` (written by Build All) as the enemy's body, and the prototype `Enemy` stays the brain: NavMover pathing, crew-and-customer targeting, the store-wall assault, mist ambushers, `Enemy.All` (HUD health bars, the 70-enemy cap), loot, XP and the original `EnemyDef` health, speed and damage balance. The body runs `EnemyController` in the new **Puppet** mode. It animates from the brain's movement, faces its target, plays Attack when the brain strikes, flashes when hit, dies, and hops away from crew swings (the prototype `CrewMember` gained a read-only `IsSwinging`). **Mapping:** Panicked mob = humans with a random NPC look per spawn. Rival store crew = Raider or Secret Agent. Zombie outbreak = the 3 zombies with a random torn look per spawn. Alien invasion = the 3 aliens. Mist = the 3 beasts. Without the prefab set, the game falls back to the primitive look. Outside AI mode, `EnemyController` also idles unless the game is `Playing`. | `Events_*` (5 tests); `EnemyEventTests.NightEvents_SpawnTheGeneratedEnemies_WhichHuntAndFight` (real game scene); `Captures/GameNight_Events.png` |
| D8 | Minor | **Fixed** | **H (hunt):** the crew bait now fights back. Every 1.4 s it turns to the nearest enemy and swings, which shows AI dodges, hit flashes and deaths. New keys: **J** hits the selected enemy for 1 and **G** toggles the game's zoom (orthographic size 12). Each row now has a type label (HUMAN, ZOMBIE, ALIEN, DEMON, TENTACLE BEAST). | `ReviewScene_ArrangesTypesInRows_VariantsSideBySide` (modes) |
| D9 | Minor | **Fixed** (per-type deaths deferred, owner: Lead Artist) | The humanoid Death clip (0.7 s) now buckles at the knees and folds at the waist before the drop, and the body settles on the ground line (Bob −0.79, was −0.9). Animation-sheet cells are wider, so the corpse is no longer cropped. A zombie crumple and a demon kneel are art direction and are deferred. | `AnimationSheet_*.png` row 5 |
| D10 | Minor | **Fixed** | `CharacterRig.ApplyAppearance` is now virtual. `EnemyRig` overrides it to re-apply its enemy look, so a CharacterEditor or crew tool can never dress an enemy as crew. The unused inherited `appearance` field still shows in the Inspector. That is cosmetic: a custom editor is left to the Tech Director. | `D10_CrewAppearance_NeverOverwritesAnEnemy` |
| D11 | Minor | **Fixed** | In profile, beast eyes and mouths follow the 0.85-wide body (`x × 0.85 + 0.04`). Features on the far half are hidden, instead of all being squeezed into a column on the rim. | `Directions_AllEnemies.png` rows 13-15 |
| D12 | Minor | **Partially fixed** | (a) `__pycache__/` is now git-ignored and the caches were removed. (b) The Sprite Atlas is **Deferred** (owner: Tech Director). It needs the project-wide Sprite Packer setting, which is the same open item as the crew pipeline's D10. (c) The "2 event systems" warnings are **Deferred** (owner: Automation Tester). They come from `CharacterPipelineTests`, not from this pipeline. | — |

## Suggestions

| ID | Outcome | Notes |
|---|---|---|
| S-A1 | **Applied** | Per-type aura and a gameplay-zoom capture on the real ground (D1). Emissive eyes would need an unlit or additive material. That is deferred to the Technical Artist. |
| S-A2 | **Deferred** (owner: Lead Artist) | Stronger human silhouettes (hunch, stance) and bigger teeth and talons are art direction. The aura already separates enemies from crew, who have none. |
| S-A3 | **Applied** | New `EnemyAppearance.bodyScale` (applied to the `Bob` bone). Aliens are Dome Grey 0.92, Tallhead 1.0 and Ridgeback 1.1. |
| S-A4 | **Deferred** (owner: Lead Artist) | Obsidian "glass" facets and a review row showing the unused options. The combination test already covers every option's art. |
| S-A5 | **Partially applied** | "Bloater" is renamed **Rotter** to match its thin body. The receding grey hair still renders dark because of the shared crew sprite's ink mass. That is the crew's open S-A3 item (Lead Artist). |
| S-G1 | **Applied** | Facing is locked during the wind-up and the feet are planted (D5). A visual pre-swing flash is deferred to the Juice Artist. |
| S-G2 | **Applied** | Game integration, see D7. The **demons** are in the prefab set but no night event spawns them yet. A demon event is a design call (owner: Game Director). |
| S-G3 | **Deferred** (owner: Game Director) | Per-type behaviours (zombie lunge, alien keeping its distance, demon charge, beast area sweep) are a design call. Today the types differ by stats, reach, arc, speed and dodge chance. |
| S-G4 | **Applied via D7** | In game, event enemies move with NavMeshAgents, which avoid each other. The review scene's direct-movement AI still has no separation. That is review-only. |
| S-C1 | **Applied** | Regression tests for D1, D2, D3, D4 (×2), D5, D10 and S-A3. |
| S-C2 | **Partially applied** | Added a body-versus-ground contrast test. A pixel-sampling test is deferred: the part textures are not CPU-readable, the same reason as the crew's S-C2. |
| S-C3 | **Applied** | `SC3_AIDodge_ActuallyAvoidsTheCrewHit` asserts that the enemy's health is unchanged after the crew swing lands. |
| S-C4 | **Deferred** (owner: Automation Tester) | A Player-mode test with a virtual keyboard, like the crew's `SC1`. Player mode reuses the crew's tested `PlayerCharacterInput`. |

## Found by the Revisor while verifying

| Issue | Fix |
|---|---|
| **R1.** The new SC3 test showed that an AI enemy in the middle of its own swing ignored a crew swing, then dodged *after* that swing had already landed. That dodge was pointless and looked wrong. | Swings seen while the enemy is committed to its own attack are now consumed. The enemy is committed, so it takes the hit and does not dodge late. The two dodge tests keep the alien out of its own attack range, so they measure the dodge alone. |
| **R2.** The beast's aura sat around its tentacles and read as a purple skirt. Humanoid auras centred on the legs. | The aura is now centred and scaled per type, on the torso or body mass. |

## Files changed in this revision
- `trunk/Tools/EnemyArt/generate_enemy_parts.py`: new `backlight` part (rendered on its own).
- `Assets/ClosingCrew/Scripts/Enemies/`: `EnemyController.cs` (D3–D7, R1), `EnemyLook.cs` (D1 aura, D2, D11, body scale), `EnemyRig.cs` (D10), `EnemyAppearance.cs` (D1 rule, S-A3, S-A5), `EnemyPartLibrary.cs` (D1 palette), `EnemyReviewDirector.cs` (D8).
- `Assets/ClosingCrew/Scripts/Characters/CharacterRig.cs`: `ApplyAppearance` is now virtual (D10), and `Flash` keeps part alpha. Both are additive, and all 39 crew tests pass.
- `Assets/ClosingCrew/Scripts/Editor/EnemyPipelineBuilder.cs` (D9 death, D4 review despawn) and `EnemyPipelineCapture.cs` (D1 ground capture, D9 cells, in-game damping).
- Rebuilt: 25 clips, `Enemy.controller` and 4 override controllers, `Enemy1..15.prefab`, `EnemyReview.unity`. All captures were refreshed.
- `Assets/ClosingCrew/Tests/PlayMode/EnemyPipelineTests.cs`: 10 new tests, plus a setup fix in `AI_DodgesACrewSwing` (R1).
- `trunk/.gitignore`: `__pycache__/`.
- Game integration (D7):
  - `Scripts/Actors/Enemy.cs`: spawns the prefab body, falling back to primitives.
  - `Scripts/Enemies/EnemyPrefabSet.cs` and the generated `Assets/Resources/EnemyPrefabSet.asset`.
  - `EnemyController` Puppet mode.
  - `EnemyAppearance.RandomNpc`.
  - `Scripts/Actors/CrewMember.cs`: adds `IsSwinging` (additive).
  - `Tests/PlayMode/EnemyEventTests.cs`.

## Next step
Hand back to the **Enemy Evaluator Agent** for re-evaluation. Then the build goes to human review (Studio Director) through the ticket lifecycle. Open questions for the Studio Director:
- **Q1 (answered):** the Studio Director confirmed that "endomorph" meant *ectomorph*, so the tall, thin build is correct.
- **Q2 (answered):** the Studio Director asked for the prefabs to replace the prototype enemies in events now. This is done, see D7.

The deferred art items (S-A2, S-A4, per-type deaths) go to the Lead Artist.
