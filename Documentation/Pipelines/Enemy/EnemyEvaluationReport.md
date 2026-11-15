# Enemy Evaluation Report

**Pipeline:** Enemy Generator Pipeline · **Evaluator:** Enemy Evaluator Agent (QA) · **Date:** 2026-11-14
**Build evaluated:** the uncommitted working tree of `trunk/` on top of `cbf6e8b8` (Enemy pipeline files untracked; `CharacterRig.cs` modified). Captures are the 13:40 render in `Documentation/Pipelines/Enemy/Captures/`. Full PlayMode suite run at 19:38 UTC in batch mode. No source, asset, prefab or scene was changed by this evaluation.

---

## 1. Summary verdict

**Not approved for human review yet: 1 open Major defect. No Critical defects. 10 Minor defects.**

The build works and covers the document. All 15 prefabs (`Enemy1..Enemy15`, 5 types × 3 variants) exist in `Assets/Prefabs/Enemy`, are rigged and animated, carry an `EnemyController` and no `CrewMemberInput`, and every element option in the document exists in the enums, the validator and the art. The four agency actions (idle, 8-axis movement, attack, dodge) work under scripted input, player input and AI. Humans and zombies show the back of the head moving up and a profile moving sideways, as the crew do, and the other three types get the same 8-way treatment. **67/67 PlayMode tests pass** (24 enemy, 39 character, 4 work-day), so the `CharacterRig` hook change did not regress the crew pipeline.

The one Major defect is about **how the enemies will read in the real game**, not about what the tests check:
- **D1:** The near-black variants have almost no value contrast against the game's outdoor ground. Chainbearer's skin (demon black `#2e2624`) is 1.06:1 against the ground, and the charcoal beast (`#3c3e42`) is 1.31:1. Their black ink outline does not separate them either. At gameplay zoom, Chainbearer reads as horns, eyes and a chain floating in the dark.

The Minor defects are polish and robustness: asymmetric tentacle layering in the front and back views, zombie arms pointing sideways when facing the camera, corpses that never despawn and stay solid, AI swings that track the target through the wind-up, a review scene that cannot show the AI dodge, and a few latent code hazards.

One requirement needs a decision from the Studio Director (**Q1**): the document asks for a "tall, lean, and lanky **endomorph** physique" for aliens. Endomorph means stocky and round, which contradicts the other three words. The build implements a tall, thin *ectomorph*. I treat that as the intended reading.

---

## 2. Requirements table

| # | Requirement (pipeline doc) | Result | Evidence |
|---|---|---|---|
| R1 | Create a new Enemy Generation Agent | **Pass** | `Documentation/Agents/21-EnemyGenerationAgent.md` |
| R2 | Create a new `EnemyReview.unity` scene | **Pass** | `Assets/ClosingCrew/Scenes/EnemyReview.unity`, built by `EnemyPipelineBuilder.cs:629-697` |
| R3 | 15 enemy sprites in the Closing Crew style (5 types × 3 variants) | **Pass** (readability: D1) | `EnemyAppearance.cs:190-223` (15 presets in prefab order); `EnemyLineup.png`; test `FiveTypes_ThreeVariantsEach_InPrefabOrder`. Heavy ink, flat fills and hatching match the crew art. |
| R4 | Human: same functionality and elements as the character pipeline | **Pass** | Body, eye, skin, hair style, hair colour and facial hair reuse the crew enums and art (`EnemyAppearance.cs:41-46`, `EnemyLook.cs:117-128,427`); body layout comes from `crewParts.Layout` (`EnemyLook.cs:232-236`). |
| R5 | Human uniforms differ from crew: NPC clothing / post-apocalyptic raider / secret agent | **Pass** | `EnemyAppearance.cs:22-25,103-106`. Looter = hoodie, jeans, sneakers. Raider = patchwork leather and metal armor, goggles, spiked pipe. Secret Agent = black suit, black tie, white shirt, black sunglasses (`EnemyLineup.png` row 1). Tests `HumanUniforms_NpcRaiderAndSecretAgent` and `HumansAndZombies_NeverWearTheCrewUniform`. |
| R5a | NPC clothing options (t-shirt, long sleeve, khakis, jeans, hoodie, sneakers, boots, loafers) | **Pass** | All 8 are in `EnemyTop`/`EnemyBottom`/`EnemyShoes` and have art (`EveryOptionCombination_HasArt`). The three zombies between them wear all 8. |
| R6 | Zombie: same functionality and elements as the character pipeline | **Pass** | Same path as R4 (`UsesCrewHead`, `EnemyAppearance.cs:65`). |
| R7 | Zombie: torn and/or bloody NPC clothing | **Pass** | `_torn` torso, sleeve, thigh, shin and hips variants (`EnemyLook.cs:314,341,378`); `Validate` requires `torn` (`EnemyAppearance.cs:114`); `EnemyLineup.png` row 2 shows rips and blood. |
| R8 | Zombie: distinct gray, corpse-like skin | **Pass** | `CorpseGray` `#8e9a86` (grey-green) at `EnemyPartLibrary.cs:55`; it reads clearly as corpse skin at gameplay zoom (`GameplayZoom_Ortho12.png`). |
| R9 | Zombie: angrier, more feral face | **Pass** | `head_zombie` (heavy angled brows, sunken cheeks) plus `teeth_zombie` (bloody fangs), `EnemyLook.cs:134,146,430`. Close crop of the lineup confirms it. The Bloater's grey receding hair renders almost black and reads as a dark hair band (S-A5). |
| R10 | Alien: black eyes, gray skin, no hair, no uniform | **Pass** | `EnemyAppearance.cs:116-121,162-169`; test `Aliens_BlackEyes_GraySkin_NoHair_NoUniform_TallAndLanky`. |
| R11 | Alien: "tall, lean, and lanky endomorph physique" | **Pass, with question Q1** | Implemented as tall and thin (CharacterController height 2.5 vs 2.0, `EnemyPipelineBuilder.cs:540`; thin limbs). "Endomorph" contradicts the rest of the phrase, so the Studio Director should confirm. The three variants differ only in head shape (S-A3). |
| R12 | Demon eye colour: red, orange, yellow or black | **Pass** | `EnemyAppearance.cs:77`. Presets use red, yellow and orange. Black is supported but would be invisible on black skin (D1). |
| R13 | Demon skin: pale white, red, brown or black | **Pass** | `EnemyAppearance.cs:78`; colours at `EnemyPartLibrary.cs:57`. Presets use red, black and pale white. Brown is supported but not shown. |
| R14 | Demon hair: bald, mohawk, long hair, or balding with spiky sides | **Pass** | `EnemyAppearance.cs:79`; `hair_baldingspiky*` art. Presets use bald, mohawk and balding-spiky. Long hair has art (combination test) but no preset shows it. |
| R15 | Demon uniform: obsidian battle armor, spiked chain bandolier, or none | **Pass** | One of each across Warlord, Chainbearer and Hollow (`EnemyAppearance.cs:214-216`). The obsidian armor reads as navy or violet rather than black glass (S-A4). |
| R16 | Demon: long sharp teeth, talons on fingers and toes, asymmetric spikes, ram/bull/gazelle horns | **Pass** | `teeth_demon`, `hand_talon`, `foot_talon`, `spikes_torso` and `spikes_arm` on the left forearm only, plus `horns_ram/bull/gazelle` (`EnemyLook.cs:329,400,431,435-440`). Teeth and talons are only 1–3 px at gameplay zoom. |
| R17 | Tentacle beast: eye purple/orange/red/blue, skin light gray/dark gray/charcoal/rust, hair caterpillar or none, no uniform | **Pass** | `EnemyAppearance.cs:83-85,129-133`. Presets use purple, blue and red eyes and charcoal, light gray and rust skin. Orange eyes and dark gray skin are supported but not shown. |
| R18 | Tentacle beast: 8 tentacles, 4–8 eyes, 1–4 mouths | **Pass** (layering: D2, D11) | 8 × 3-segment tentacle bones (`EnemyLook.cs:25,41-54`). Eyes/mouths: Watcher 6/2, Maw 4/1, Abomination 8/4, all counted in the lineup. Test `TentacleBeasts_EightTentacles_FourToEightEyes_OneToFourMouths`. |
| R19 | Add the components needed to animate and rig the sprite | **Pass** | Root: CharacterController, Health, EnemyController. `Visual`: CharacterBillboard, SortingGroup, Animator (+ per-type override controller), EnemyRig (`EnemyPipelineBuilder.cs:535-604`). Test `FifteenPrefabs_NamedRiggedAndAnimated_WithoutCrewMemberInput`. |
| R20 | Prefab naming "Enemy" + X | **Pass** | `Assets/Prefabs/Enemy/Enemy1..Enemy15.prefab`. |
| R21 | `CrewMemberInput` removed from the enemy | **Pass** | Never added, and stripped defensively (`EnemyPipelineBuilder.cs:596`). Test asserts there is none. |
| R22 | Sprite animations and an `EnemyController.cs` for enemy agency | **Pass** | 5 clips per type (Idle, Walk, Attack, Dodge, Death) in `Art/Enemies/Animations`, one base controller plus 4 override controllers (`EnemyPipelineBuilder.cs:224-500`); `Scripts/Enemies/EnemyController.cs`. Test `EachTypePlaysItsOwnClips`. |
| R23 | Back of head moving up, profile moving left/right (humans and zombies) | **Pass** | `EnemyLook.Dress` per `HeadView` (`EnemyLook.cs:403-434`); `Directions_AllEnemies.png` rows 1-6; test `HumansAndZombies_ShowBackOfHeadMovingUp_ProfileMovingSideways`. Aliens, demons and beasts also have side and back art. |
| R24a | Agency: Idle | **Pass** (zombie front pose: D3) | Test `Idle_WithNoInput`; `AnimationSheet_*` row 1. |
| R24b | Agency: 8-axis movement | **Pass** | Camera-relative movement (`EnemyController.cs:156`); `Moves_InAllEightDirections_ForEveryType`. Walk speed is driven by `MoveSpeed`, so there is no foot-slide at normal speed. |
| R24c | Agency: Attack | **Pass** (AI tracking: D5) | Delayed arc hit (`EnemyController.cs:300-331`); `Attack_DamagesCrewInFront_NotBehind`; `AI_ChasesAndAttacksCrew`. |
| R24d | Agency: Dodge | **Pass** (AI scope: D6) | Invulnerable dash (`EnemyController.cs:286-298`); `Dodge_DashesFastAndIsInvulnerable`; AI dodge in `AI_DodgesACrewSwing`. |
| R25 | Prefabs in `Prefabs/Enemy`, ready for human review | **Partial** | The location is correct. D1 (dark variants unreadable in game) and D8 (the review scene cannot show the AI dodge or damage reactions) undercut "ready". |
| R26 | Create an Enemy Evaluator Agent; it tests the prefabs and reports | **Pass** | `Documentation/Agents/22-EnemyEvaluatorAgent.md`; this report. |
| R27 | Create an Enemy Revisor Agent that revises from this report | **Pass** (revision pending) | `Documentation/Agents/23-EnemyRevisorAgent.md`. No revision has run yet. |
| R28 | Types and variants arranged adjacent to each other in `EnemyReview.unity` | **Pass** (usability: D8) | One row per type with its 3 variants side by side on a darker strip (`EnemyPipelineBuilder.cs:607-613,659-679`); test `ReviewScene_ArrangesTypesInRows_VariantsSideBySide`. |

---

## 3. Defects

| ID | Severity | Description | Evidence | Repro / suggested fix |
|---|---|---|---|---|
| D1 | **Major** | **The near-black variants do not read on the game's dark ground.** The outdoor ground is `(0.12, 0.13, 0.12)` and the parking lot is 0.17 grey, which is where event enemies arrive. Body-fill contrast against that ground is 1.06:1 for demon-black skin (Chainbearer) and 1.31:1 for charcoal (Watcher). The silhouette edge is black ink, so nothing separates the figure from the floor. Chainbearer reads as floating horns, eyes and a chain. The allowed combination of black demon eyes on black skin would show no eyes at all. The capture backgrounds are the same near-black, but the review scene camera never shows the real game ground. | `EnemyPartLibrary.cs:57-58` (`#2e2624`, `#3c3e42`); `StoreBuilder.cs:48-49`; `EnemyLineup.png` Chainbearer; WCAG-style luminance ratios computed from those hex values | Add a warm rim or edge light (a 2–3 px lighter inner edge on the silhouette side, as the crew's orange stripe already does), lift demon-black to about `#3a2c2a` with a red-brown hatch, make eyes emissive or haloed, or use a lighter outline colour for dark-skinned variants. Add a gameplay-zoom capture on the actual store ground and parking lot. Have `Validate` reject black eyes on black skin. |
| D2 | Minor | **Tentacle layering is asymmetric in the front and back views.** `NearSide` is `_L` for front views and `_R` for back views, so in a symmetric front view the left tentacles draw over the body (orders 43/45, above the beast eyes 33 and mouths 35) and stay bright, while the right tentacles draw behind the body and are shaded with `BackShade`. A front-facing beast looks lopsided, and an upper arm tentacle overlaps the edge eye. | `EnemyLook.cs:211-216,455-459`; `CharacterLook.cs:155-158`; `EnemyLineup.png` Maw (screen-left arm root over the body and left eye; screen-right arms dark and behind) | For `HeadView.Front`/`Back`, put both arm pairs behind the torso (or both legs in front) and skip the far-side shade. Keep near/far layering for diagonal and side views only. |
| D3 | Minor | **Zombie arms point sideways when the zombie faces the camera.** The forward-reaching arms in Zombie_Idle and Zombie_Attack (UpperArm 54–84°) are a profile pose. Limb swing is damped only in the Walk state (`limbSwing = 1` otherwise), so in Down, Up and diagonal views both arms stick out horizontally to one screen side. Walking toward the camera the same arms hang at about 27°, so the pose also pops between idle and walk. | `EnemyController.cs:182`; `EnemyPipelineBuilder.cs:284-289`; `EnemyLineup.png` row 2; `AnimationSheet_Zombie.png` row 1 vs `Directions_AllEnemies.png` col 1 | Apply `WalkSwingFor(direction)` (or a per-view arm factor) in Idle and Attack too, or author a front-view arm pose (forearms foreshortened toward the camera). |
| D4 | Minor | **Corpses never despawn and stay solid.** Every prefab ships with `despawnDelay: 0` ("stays down"), and the CharacterController stays enabled after death. In the game, dead enemies would pile up as invisible-height obstacles that block crew and customers. `Revive` also leaves `attackCooldownTimer`, `dodgeCooldownTimer`, `hitFlash` and `Target` from the previous life. | `Enemy1.prefab:3392` (all 15 the same); `EnemyController.cs:142-148,342-362` | Default prefabs to a despawn of about 4–6 s (the review scene already overrides modes and can set 0). Disable the CharacterController, or switch it to a trigger, on death and re-enable it in `Revive`. Reset all timers in `Revive`. |
| D5 | Minor | **AI swings track the target through the wind-up, and the attacker slides.** While the target is in range, `Think` sets `WorldFacing` every frame, including during `attackLock`, and the hit uses the facing at `hitDelay`. With arcs of 100–160°, a crew member cannot sidestep a telegraphed swing, only out-range it. If the target backs off mid-swing, the enemy moves at 0.25× speed while the planted-feet Attack clip plays, so the feet slide. | `EnemyController.cs:171-176,220-225,311-331` | Lock the facing at `StartAttack` (allow at most a small turn rate during the wind-up), and set `move = 0` while `attackLock > 0` in AI mode. |
| D6 | Minor | **AI only dodges its current target's melee swing.** Other crew members attacking the enemy, and projectiles, never trigger a dodge. The dodge check also calls `GetComponent<CrewMemberInput>()` every frame. | `EnemyController.cs:207-217` | Scan nearby crew (`Hittable.All` with team Crew and a cached `CrewMemberInput`) for a swing aimed at this enemy, and cache components per target. |
| D7 | Minor | **The prefabs are not yet game-ready, only review-ready.** `EnemyController` has no pathfinding (the prototype `Enemy` uses `NavMover`), so it walks straight into walls and shelves. It ignores `GameManager.State` (the prototype returns unless `Playing`), it does not register in `Enemy.All` (event clean-up and counts), it has no store-wall assault or ambusher behaviour, and it gives no kill credit or loot. The document only requires review readiness, so this is Minor, but the gap should be tracked before the prefabs replace `Enemy.Spawn`. | `Actors/Enemy.cs:12,24-25,42-45,94-140` vs `EnemyController.cs:133-226`; `EventDirector.cs:91,126` still spawn the prototype | Move to `NavMover` for locomotion, gate `Update` on the game state, and add an adapter (or make `EnemyController` register with `Enemy.All` and accept an `EnemyDef`). |
| D8 | Minor | **The review scene cannot show several behaviours.** (a) The crew bait is passive (`InputMode.None`), so the AI dodge, the enemy hit flash and damage reactions never appear in hunt mode. The only damage key is K (instant kill). (b) There is no key for gameplay zoom: zoom is clamped to 3–7 and the overview is 9, while the game uses 12, the lesson of the character report's D1. (c) Rows have no type labels; only the selected enemy's type appears, in the HUD. | `EnemyReviewDirector.cs:18-24,44,93-100`; `EnemyPipelineBuilder.cs:681-693` | Let the bait swing on a timer (or add a key to make the reviewer control the bait), add a "hit 1" key, add a key that jumps to orthographic size 12, and add world-space row labels. |
| D9 | Minor | **The death animation is one rigid plank fall for all four humanoid types.** The whole body rotates −90° about the hips. The corpse lies offset from its collider, and its arm and head sink about 0.05–0.1 units below the foot line. The capture cells crop the corpse (alien and human row 5). | `EnemyPipelineBuilder.cs:229-237`; `AnimationSheet_Human.png`, `AnimationSheet_Alien.png` row 5 | Bend at the knees and waist before the fall, clamp the lowest part to the ground (or raise `Bob`), give zombies a crumple and demons a kneel, and widen the capture cells. |
| D10 | Minor | **Latent hazard: an `EnemyRig` can be dressed as a crew member.** `EnemyRig` inherits the non-virtual `CharacterRig.ApplyAppearance` and a serialized, unused `appearance` (CharacterAppearance) field. Anything that finds a `CharacterRig` and calls `ApplyAppearance` would overwrite the enemy with crew art and desync `look`, for example `CharacterEditor.Bind` or `CharacterPipelineCapture`. Its Inspector also shows two appearance blocks. | `CharacterRig.cs:22,158-164`; `EnemyRig.cs:12-33`; callers `CharacterEditor.cs:138,149,171`, `CharacterPipelineCapture.cs:79` | Make `ApplyAppearance` virtual (EnemyRig re-applies `look`), or extract a common `RigBase` with crew and enemy subclasses. Hide `appearance` on EnemyRig with `[HideInInspector]` or a custom editor. |
| D11 | Minor | **Beast side view: features hang off the edge.** In profile, `PlaceBeastFeature` squeezes the eyes into a vertical column on the front edge (`x*0.55+0.12`), so they read as a row of buttons partly outside the silhouette, and mouths on the far half disappear (Watcher shows 3 of 6 eyes and 1 of 2 mouths). | `EnemyLook.cs:498-502`; `AnimationSheet_TentacleBeast.png` rows 2-4 | Use a side-specific feature layout from the art generator (eyes wrapping round the front curve), or keep the body at about 0.85 width and simply hide the far-half features without moving the rest to the rim. |
| D12 | Minor | **Housekeeping and performance.** (a) `Tools/CharacterArt/__pycache__/` and `Tools/EnemyArt/__pycache__/` are untracked and not git-ignored. (b) A beast has 68 SpriteRenderers (humanoids 32) and there is still no Sprite Atlas for the enemy parts, so 15 enemies on screen can mean roughly 500–1,000 sprite draws before batching. (c) The test log has 9,386 "There are 2 event systems" warnings (from the crew editor tests, not the enemy suite), which hides real warnings. | `git status`; `Enemy13.prefab` (68 `SpriteRenderer:`); no `*.spriteatlas`; `eval_all.log` | Add `__pycache__/` to `.gitignore`, pack `Art/Enemies/Parts` and `Art/Characters/Parts` into a Sprite Atlas, and destroy the extra EventSystem in the editor tests' TearDown. |

---

## 4. Suggested improvements, ranked

**Art**
1. **S-A1 (top):** Fix D1 with a consistent "enemy read" treatment: a rim light on the silhouette edge away from the light, emissive or haloed eyes for every type, and a capture on the real store ground and parking lot at orthographic size 12. Enemies should stand out more than the crew.
2. **S-A2:** Give each type a stronger silhouette at gameplay zoom. The Looter is the crew's body in a hoodie, and at about 120 px only the shirt colour separates enemy from crew. Add a hunch, a wider stance or a weapon for humans, and enlarge demon horns, teeth and talons (today 1–3 px in play).
3. **S-A3:** Differentiate the three aliens beyond head shape: height (2.3 / 2.5 / 2.8), arm length, posture (stooped vs upright), or skin markings within "gray". Today they are near-identical in `Directions_AllEnemies.png` rows 7-9.
4. **S-A4:** Make the obsidian armor read as black volcanic glass (near-black with violet or teal specular facets) instead of navy cloth. Show the unused allowed options (demon brown skin and long hair, beast orange eyes and dark-gray skin, demon black eyes on a light skin) in future variants or in a review-only "options" row.
5. **S-A5:** Name and shape match. The "Bloater" zombie uses the standard thin male body, so add a belly torso, or rename it. The receding grey hair renders as a black band, so lighten the receding sprite's ink mass (the crew report raised the same issue in its S-A3).

**Gameplay / AI**
1. **S-G1:** Lock the attack facing at wind-up (D5) and add a readable telegraph, such as a 0.1 s pre-swing pose or flash, so crew can learn to dodge enemy swings. This matters most for the slow zombie and the wide-arc beast.
2. **S-G2:** Plan the game integration (D7): `NavMover` locomotion, the `GameManager` state gate, `Enemy.All` registration, the store-wall assault and ambusher behaviour from `EnemyDef`, loot and kill credit. Then retire the primitive `Enemy.BuildLook`.
3. **S-G3:** Add per-type behaviour beyond stats. Zombies could lunge, aliens could keep their distance and dodge more, demons could charge, and beasts could hit everything around them with tentacles. Today all five use the same chase-then-swing loop.
4. **S-G4:** Add separation steering so that 15 hunting enemies do not stack into one capsule pile on the bait.

**Code / tests**
1. **S-C1:** Add tests for the defects above: front-view tentacle layering is symmetric (D2), corpses are not solid and despawn (D4), facing is locked during the attack wind-up (D5), `Revive` resets the timers, and `ApplyAppearance` on an `EnemyRig` keeps the enemy look (D10).
2. **S-C2:** Add a pixel test that samples the rendered colour of skin, uniform and eyes per preset (as with the crew's uniform test gap), and a contrast test of body fill against the ground colour (D1).
3. **S-C3:** Test that the AI dodge actually avoids the crew hit (crew hit lands during the invulnerability window, enemy health unchanged), not only that `DodgesStarted > 0`.
4. **S-C4:** Add a Player-mode smoke test (`ControlMode.Player` constructs input and moves under simulated keyboard), since that is the mode the human reviewer will use.

---

## 5. Test results summary

Command: `Unity.exe -batchmode -projectPath trunk -runTests -testPlatform PlayMode` (full suite; exit 0). Duration 83.6 s.

| Fixture | Tests | Passed | Failed |
|---|---|---|---|
| EnemyPipelineTests | 24 | 24 | 0 |
| CharacterPipelineTests (crew regression check) | 39 | 39 | 0 |
| WorkDayTests | 4 | 4 | 0 |
| **Total** | **67** | **67** | **0** |

Enemy tests: FifteenPrefabs_NamedRiggedAndAnimated_WithoutCrewMemberInput, FiveTypes_ThreeVariantsEach_InPrefabOrder, EveryPreset_FollowsThePipelineRules, Validate_RejectsOffSpecElements, HumansAndZombies_NeverWearTheCrewUniform, HumanUniforms_NpcRaiderAndSecretAgent, Zombies_GrayCorpseSkin_FeralFace_TornBloodyClothes, Aliens_BlackEyes_GraySkin_NoHair_NoUniform_TallAndLanky, Demons_HornsSpikesTalonsTeeth_AndSpecColours, TentacleBeasts_EightTentacles_FourToEightEyes_OneToFourMouths, EveryOptionCombination_HasArt, HumansAndZombies_ShowBackOfHeadMovingUp_ProfileMovingSideways, FarLimbs_TuckBehindTheBody_LikeCrew, Animator_HasEveryAgencyState_ForEveryType, EachTypePlaysItsOwnClips, ClipLengths_MatchGameplayLocks, Idle_WithNoInput, Moves_InAllEightDirections_ForEveryType, Attack_DamagesCrewInFront_NotBehind, Dodge_DashesFastAndIsInvulnerable, AI_ChasesAndAttacksCrew, AI_DodgesACrewSwing, Death_PlaysDeathAndStops_HitFlashOnDamage, ReviewScene_ArrangesTypesInRows_VariantsSideBySide. All passed.

**Crew regression:** the `CharacterRig` change adds only a `protected virtual OnDirectionChanged()` (the old inline `CharacterLook.ApplyDirection` call) and makes `Awake` `protected virtual`. Crew behaviour is unchanged, and all 39 character tests pass. The latent risk is D10.

**Test gaps** (not covered by the suite): the visual layering of the beast front view (D2), the zombie arm pose per view (D3), corpse collision and despawn (D4), attack facing during wind-up (D5), whether the AI dodge actually avoids damage, Player-mode input, `Revive` state reset, colour and contrast at the pixel level (D1), and that captures reflect the current build.

**Captures inspected:** `EnemyLineup.png` (all 15 front idle), `AnimationSheet_{Human,Zombie,Alien,Demon,TentacleBeast}.png` (Idle / Walk / Attack / Dodge / Death), `Directions_AllEnemies.png` (15 × 8 directions; adjacent beast tentacles overlap neighbouring cells, which is a capture-layout issue only), `GameplayZoom_Ortho12.png` (one per type plus a crew member: every type reads by silhouette and colour except the dark variants, which this image does not include).

**Questions for the Studio Director**
- **Q1:** For aliens, should "endomorph" read as *ectomorph* (tall, thin, as built)?
- **Q2:** Should the enemy prefabs eventually replace the prototype `Enemy.Spawn` in events (D7), or stay a review and showcase set for now?
