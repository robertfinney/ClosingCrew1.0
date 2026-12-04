# Enemy Generator Pipeline: Results

The [Enemy Generator Pipeline](Enemy%20Generator%20Pipeline.docx) ran end to end. The Generation Agent built the enemies, the Evaluator Agent reviewed them, and the Revisor Agent fixed what the Evaluator found. Agent roles: [`21`](../../Agents/21-EnemyGenerationAgent.md), [`22`](../../Agents/22-EnemyEvaluatorAgent.md), [`23`](../../Agents/23-EnemyRevisorAgent.md). Full detail is in the [Evaluation Report](EnemyEvaluationReport.md) and the [Revision Log](EnemyRevisionLog.md).

![Lineup](Captures/EnemyLineup.png)

## What was generated

| Content | Where |
|---|---|
| **21 rigged, animated enemy prefabs**, `Enemy1`–`Enemy21`: 7 types × 3 variants (giant worms and synthetic robots added in LEV-50) | `trunk/Assets/Prefabs/Enemy/` |
| Human: Looter (hoodie, jeans, sneakers), Raider (patchwork leather and metal, goggles, spiked pipe), Secret Agent (black suit, tie, white shirt, sunglasses, baton) | Enemy1–3 |
| Zombie: Shambler, Screamer, Rotter. Corpse-gray skin, feral snarling faces, torn and bloody NPC clothes | Enemy4–6 |
| Alien: Dome Grey, Tallhead, Ridgeback. Black eyes, gray skin, no hair or uniform, tall and lanky at three heights | Enemy7–9 |
| Demon: Warlord (obsidian armor, ram horns), Chainbearer (spiked chain bandolier, bull horns), Hollow (no uniform, gazelle horns). Fangs, talons, asymmetric bone spikes | Enemy10–12 |
| Tentacle beast: Watcher (6 eyes, 2 mouths), Maw (4, 1), Abomination (8, 4). 8 three-segment tentacles each | Enemy13–15 |
| Giant worm: Sandmaw (sand, petal jaws opening in four flaps), Lamprey (blood red, rings of teeth, chitin spines), Gnasher (bruise purple, mandible pincers). Eyeless; 6 ring segments on their own bone chain, a toothed maw, a trailing body hump breaching the ground and a broken-earth lip at the base | Enemy16–18 |
| Synthetic robot: Trooper (visor helmet, red eyes, steel), Enforcer (mono-eye dome with a slit eye, orange eye, gunmetal, pauldrons, thick limbs, taller), Stalker (skull faceplate, cyan eyes, chrome, lean, a large light-edged arm blade, a dark waist band). Plated torso with a glowing core, ball joints and pistons, claw hands | Enemy19–21 |
| **206 sprite parts** from a re-runnable generator that reuses the crew generator's ink style. Humans and zombies also use the crew's heads, hair, facial hair and limbs | `trunk/Tools/EnemyArt/generate_enemy_parts.py` → `Assets/ClosingCrew/Art/Enemies/Parts/` |
| **Every element** in the document as data, with a validator for each type's rules | `EnemyAppearance.cs`, `EnemyPartLibrary.asset` |
| **Rig.** `EnemyRig` extends the crew `CharacterRig`. Humans and zombies show their face, side profile or back of head across the 8 directions, with far limbs tucked behind the body, exactly like the crew | `Scripts/Enemies/EnemyRig.cs`, `EnemyLook.cs` |
| **35 animation clips**: Idle, Walk, Attack, Dodge and Death for each type (zombie shamble and claw, alien lanky stride and stab, demon stomp and talon slash, beast tentacle ripple and whip, worm undulating sway, rear-back lunge-bite, duck into its hole and collapse into its hole, robot servo march, piston punch / blade thrust, servo-snap dodge and stiff topple). One Animator Controller plus 6 override controllers | `Art/Enemies/Animations/` |
| **`EnemyController.cs`**: idle, 8-axis movement, attack and dodge. AI chases and attacks crew and customers, telegraphs its swings and dodges crew swings. Player and Scripted modes are for review and tests. No `CrewMemberInput` | `Scripts/Enemies/` |
| **Review scene**: one row per type with its variants side by side. **Tab** selects, **P** takes control (WASD, click, space), **H** makes everyone hunt a crew bait that fights back, **J** hits, **K** kills, **R** resets, **O** gives an overview, **G** switches to game zoom, the mouse wheel and **Z** zoom | `Assets/ClosingCrew/Scenes/EnemyReview.unity` |
| **In the game**: night events (panicked mob, rival store, zombie outbreak, alien invasion, mist, Hell on Earth for the demons, Giant Worms and Robot Uprising) spawn these prefabs. The prototype enemy brain keeps the pathing, targeting, store assault, loot and balance; the prefab is its animated body. Mobs and hordes get a random look per spawn | `Actors/Enemy.cs`, `Assets/Resources/EnemyPrefabSet.asset`; [night capture](Captures/GameNight_Events.png) |
| **48 enemy PlayMode tests** (40 passing before LEV-50; the 8 worm / robot tests and the 21-enemy updates still need a Unity run), including one that plays a real night in `ClosingCrew.unity`; a one-click builder and review captures | `Tests/PlayMode/EnemyPipelineTests.cs`; **Closing Crew › Enemy Pipeline › Build All / Capture Review Images**; `Captures/` |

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

## LEV-50: giant worms and synthetic robots

Two types were appended (`EnemyType.GiantWorm`, `EnemyType.Robot`; prefabs Enemy16–21; `EnemyPrefabSet.worms` / `.robots`), with stats from `GameConfig.GiantWorm` / `GameConfig.SyntheticRobot` and `Documentation/NightEventStats.csv`.

- **Giant worm** (`worm` layout): the crew bones stay hidden; `WormSeg_1`–`WormSeg_6` chain up from `Hips`, `WormHead` caps them, `WormJawA` / `WormJawB` open the maw, and `WormTail` (the hump) and `WormMound` (the earth lip) sit on the ground. Flesh is tinted (new skins `WormSand`, `WormBlood`, `WormBruise`). The maw, spines, pincers and earth keep fixed colours on their own slots. Facing or backing the camera, `EnemyRig.DampChain` straightens the side-on S-curve (`EnemyController.ChainSwingFor`).
- **Synthetic robot** (`robot`, `robot_heavy`, `robot_lean` layouts by `RobotFrame`): crew skeleton, robot parts, plating tinted by the new skins `RobotSteel`, `RobotGunmetal`, `RobotChrome`, eyes and the chest `Core` slot tinted by eye colour (robot glows: red, orange, yellow, or `EnemyEyeColor.Cyan`). Heads are `RobotHead.Visor`, `MonoEye` and `SkullFaceplate`; `EnemyWeapon.ArmBlade` is drawn on `ForearmOver_R` facing or backing the camera and on the near forearm on diagonals and in profile (`EnemyLook.BladeSlot`). The robot attack thrust is made by that same arm in every direction (`EnemyLook.ThrustSide`; LEV-54): `Robot_Attack` is authored on the right arm, and where the thrust side is the left arm `EnemyRig.MirrorThrust` swaps the arm and leg pairs after the Animator runs. Trooper and Enforcer have no blade, so they thrust with the near arm. `AttackDirections_Robots.png` shows all three robots at the hit frame in all 8 directions. The blade is a broad mid-steel sprite with a bright bevelled edge (`robot_armblade`, 112 x 396 px). `EnemyAppearance.plateBand` (robots only; the Stalker) draws a dark armoured waist band (`robot_band_lean`, `_back`) in the `Armor` slot, tinted `EnemyLook.RobotBand(plate)` = the plating colour x `RobotBandShade` (0.42).
- Attack / Dodge lengths: worm 0.6 / 0.45 s, robot 0.55 / 0.3 s.
- **To finish on Windows:** render only the new parts with `python trunk/Tools/EnemyArt/generate_enemy_parts.py trunk/Assets/ClosingCrew/Art/Enemies/Parts worm_ robot_` (existing parts are kept in `parts.json`), run **Build All**, then **Capture Review Images** and the `EnemyPipelineTests`.

## Bosses (LEV-61): the boss size class

The pipeline now has a size class (`EnemySize { Regular, Boss }` on `EnemyAppearance`). A boss is a first-class enemy with its own art, layout, clips and Animator Controller, never a regular enemy scaled up. It is used for the five work-day-3 bosses (`EnemyAppearance.BossPresets`, in `BossKind` order). The game side (`GameConfig` boss defs, `Enemy.Boss.cs`, HUD, LAN) is the Studio Director's contract commit `c402a135`. Build All now fills `EnemyPrefabSet.bosses`, so the stand-in bodies are no longer used.

![Bosses](Captures/BossLineup.png)

| BossKind | Prefab | Type / size | Height | Design |
|---|---|---|---|---|
| TentacleBeast | `Boss_TentacleBeast` | TentacleBeast / Boss | 5.0 | The beast rig on the `boss_beast` layout. 8 massive tentacles: 4 legs carry it, and the 4 arms rear up and curl over the body at rest. 8 orange eyes, 3 mouths, scars and barnacles, dark-gray hide |
| Worm | `Boss_Worm` | GiantWorm / Boss | 6.0 | 9 ring segments (`WormSeg_1..9`). A maw with four rings of teeth, two hooked ivory tusks as jaws, a big breaching hump, and a wide broken-earth crater (`boss_worm_crater`, `_back`) |
| Werewolf | `Boss_Werewolf` | Werewolf / Boss | 5.0 | Hunched, with its head sunk into the shoulder mane. Digitigrade legs in profile and on the diagonals (`boss_werewolf_thigh_side`, `_shin_side`, `_foot_side` with profile joints). Long clawed arms, a long-snouted wolf head with fangs (Face slot), jagged ink fur, glowing yellow eyes, torn denim shorts and a shredded flannel shirt |
| Bigfoot | `Boss_Bigfoot` | Bigfoot / Boss | 5.5 | Ape-like, with shaggy brown fur and arms that hang below the knees. Short thick legs on huge flat feet, a conical crown, and a heavy brow ridge over small, deep-set orange eyes |
| Lizard | `Boss_Lizard` | Lizard / Boss | 6.5 | Titan Lizard, an original design (reworked in LEV-71). It carries its body low and long like a monitor stood on column legs: the back nearly level, the head and neck reaching out ahead of the chest, and the heavy 4-segment tail (`TailRoot`, `Tail_1..4`) held up off the ground behind it. A long, flat monitor-lizard head with a bony cheek frill and two short nose horns, heavy-lidded slit eyes, mossy green-brown scaled hide over a tapered ochre belly (`Belly`, fixed colours) and a low ridge of dark knobbed scutes down the back that never glow. Its tell is in front: the throat sac swells and glows through cracks (`ThroatGlow`) and the frill flares and lights up (`FrillGlow`). Its heavy attack is a fan of burning sap blobs (`Breath`, `boss_lizard_breath`) that scorches the cone on the ground (`Scorch`, `boss_lizard_scorch`) |

The bosses do not copy any film monster. The Studio Director's standing decision is that the lizard must be an original design: no upright saurian with a row of back plates that glow before a beam (the LEV-68 evaluation found the first version too close to Godzilla). Its posture is horizontal, its tell is the throat and frill, its attack is a spray of blobs rather than a beam, and its colours are mossy green-brown with an ochre belly.

**Data and rules.** `EnemyType` gains `Werewolf`, `Bigfoot` and `Lizard`, which are boss-only. `EnemySkinColor` gains `WerewolfFur`, `BigfootFur` and `LizardHide`. `EnemyAppearance.Validate` enforces these rules:
- Only the five boss kinds come in the boss size class, and the three new types come only in it.
- A boss's body scale stays 1.
- The colossal beast has 8 eyes and 3-4 mouths.
- The colossal worm has the rings-of-teeth maw.
- The werewolf, Bigfoot and lizard each have their own fur or hide and eye colours, no crew hair, gear or uniform.
- The werewolf's clothes are torn scraps.

`EnemyAppearance.BossHeights` and `BossRadii` hold each boss's world height and footprint.

**Stats.** `EnemyStats.ForBoss(kind)` takes health, speed, damage, attack interval and aggro from the GameConfig boss def (`FromDef`), and reach from `BossDef.reach`. Dodge chance is 0. Attack lock and hit frame per boss:

| Boss | Attack lock / hit frame |
|---|---|
| Colossal Tentacle Beast | 1.0 / 0.5 s |
| Colossal Worm | 0.9 / 0.45 s |
| Giant Werewolf | 0.7 / 0.32 s |
| Bigfoot | 1.0 / 0.5 s |
| Titan Lizard | 1.1 / 0.55 s |

The prefabs set `neverDodges`.

**Art: resolution and ink.** Boss parts are drawn in `Tools/EnemyArt/boss_parts.py`, which `generate_enemy_parts.py` merges into its run. They are drawn at full world size in the shared art space (400 PPU), so a boss limb has 2.5–3.5× the source pixels of a regular part. The outlines stay at the crew's `SW = 7` art units (14 source px, 0.035 units), which gives the same on-screen ink weight as every other enemy.

The soft effects are stored at half scale (`FX_SCALE` / `EnemyLook.BossFxScale`) with strokes thinned for the size Unity draws them at: the shockwave `boss_impact`, the lizard's spray and its scorch. Every boss part is at most 2048 px and a multiple of 4 px. Boss shadow slabs are hatched at twice the regular world spacing, so the strokes read at the zoom the bosses are seen at (LEV-71). When a prefix is re-rendered, the generator removes parts it no longer draws from `parts.json` and the folder.

**Rig.** `EnemyLook.Boss.cs` has the boss bones, slots, dressing, layering and auras. `EnemyPipelineBuilder.Boss.cs` has the clips, controller, prefabs and review row.
- **Layouts.** The `boss_*` layouts set the joints, and the `boss_*_side` layouts move them in profile: the hunched head, the lizard's forward neck and breath point, and the werewolf's digitigrade knee and hock.
- **Lean damping.** The humanoid bosses lean in their clips the way a pose reads in profile. Facing or backing the camera, `EnemyRig.DampLean` damps that lean (`EnemyController.LeanFor`) so they don't tip sideways.
- **Lizard tail.** It is held up, full length in profile and foreshortened on the diagonals. Facing or backing the camera it swings out to the side behind the legs (`LizardFrontTailSwing`), behind the body from the front and in front of it seen from behind.
- **Effect bones.** Every boss has a ground `Impact` bone for the shockwave (`boss_impact`, drawn under the body) and a stun cue: a ring of stars (`StunFx`, `StunStar1..4`) and dazed-eye overlays (`StunEyes`, `StunEye1..n`; none on the eyeless worm). The effect bones (`EnemyLook.BossFxBones`: `Impact`, `Breath`, `Scorch`, `ThroatGlow`, `FrillGlow`, `StunFx`, `StunEyes`) rest at scale 0, and the clips scale them in.
- **Lizard spray.** `EnemyLook.PlaceBreath` stretches the spray from the mouth to the far ground edge of the 50° cone for the current pose (`EnemyRig.AimBreath`, every frame after the pose), and `PlaceScorch` lays the scorch wedge on the cone, foreshortened for the view.

**Animation.** `Boss.controller` has the regular parameters plus `HeavyCharge` (bool), `HeavyAttack` (trigger) and `Stunned` (bool), the names the brain sets. Each boss has an override controller (`Boss_<Kind>.overrideController`) and plays Idle, Walk, Attack, HeavyCharge (loop), HeavyAttack, Stunned (loop) and Death.
- **Transitions.** HeavyCharge is entered over a 0.3 s crossfade (the rear-up or the dive). The HeavyAttack trigger plays the landing in full, and then the boss is Stunned while the bool holds.
- **Wind-up and landing.**
  - Tentacle storm: all arms rise and tremble, then slam down and out with a 5.5-unit shockwave.
  - Eruption: the worm straightens and dives under its crater lip while the earth churns, then bursts up out of a new crater at the target with a 3.5-unit shockwave.
  - Pounce: a sprinter's coil (lower than the landing, head tucked, arms pulled back, hard tremble), then a crash landing out of the air with the arms thrown forward and the claws planted, and a 3-unit shockwave.
  - Ground pound: both fists overhead, then a slam with a 5-unit shockwave.
  - Spray (the game calls it "searing breath"): the throat swells and pulses, the frill flares, then it thrusts forward and spits the fan of blobs onto the 10-unit cone while the ground scorches; the throat empties and the frill folds.
  - The worm hides its head, maw and tusks while it is dived under the crater lip, and they burst out with the eruption.
- **Stunned.** Every boss slumps (the torso squashes, so it shows facing the camera too) and sways, dazed. Stars circle its head (held level against the lean) and dazed eyes cover its eyes; the worm flops its head flat on the crater lip with the tusks splayed.

**Prefabs.** `Prefabs/Enemy/Boss_<Kind>.prefab` is built at full size.
- `CharacterController` height is the boss height, and its radius is 1.0–1.4.
- `EnemyController.navRadius` and `navHeight` hold the same footprint. A puppet body applies it to the brain's `NavMeshAgent` when it is spawned (`EnemyController.SizeAgent`), because `NavMover` adds the agent at its default 0.35 radius.
- The aura, shadow and billboard probe are sized with the body.
- Boss textures import with `BossTextureCompression` (CompressedHQ). There are about 39 Mpx of boss parts, against 7.8 Mpx for all regular enemies, and `EnemyPrefabSet` loads all five bosses with the game.

**Review scene.** The bosses stand in a row behind the grid, each with a crew member beside it for scale, and come after the 21 enemies in the Tab order. A selected boss is framed whole, from its feet to the top of its 6.5-unit body. **C** winds up its heavy attack and **V** lands it, after which it is stunned for its `stunTime`. **O** shows the grid and the boss row.

**Captures.** `Captures/BossLineup.png` shows the five bosses beside a crew member. `Captures/Boss_<Kind>_States.png` shows each boss facing the camera and in profile at four moments, labelled under the columns: the Attack hit frame, HeavyCharge, HeavyAttack and Stunned. `Captures/Boss_GameplayZoom_Ortho12.png` shows each boss at the game camera charging its heavy attack (60 %) at two crew members, over its ground telegraph.

**Tests.** 12 new `EnemyPipelineTests` cover:
- The 5 prefabs in `EnemyPrefabSet.bosses` in `BossKind` order.
- The 7 clips and 3 parameters, no `CrewMemberInput`, dodge chance 0.
- Stats from GameConfig.
- Clip lengths against the locks.
- The validator rules.
- Each height within 10% of its target in two views, with the collider and footprint radius in range.
- The footprint applied to the brain's agent.
- The charge → land → stun → idle flow.
- The shockwave and breath.
- The lizard's throat and frill glow.

LEV-71 adds `EnemyPipelineTests.BossRevision.cs`: the shockwave drawn at the heavy radius, the stun cue in two views, the lizard's design (no plates, tail held up, belly, tail swung out facing the camera), the spray and scorch ending on the cone's far edge facing down, up and in profile, the werewolf's charge against its landing, the worm's hidden head, the boss import settings and a guard that every script has a `.meta` with a GUID.
- Face, profile and back views.
- A boss spawned by the game uses its generated body unscaled.

The review-scene test also checks the boss row.

**Known limits.**
- The werewolf's pounce and the worm's eruption land where the brain warps them. The clip shows the landing, not a flight across the gap.

**To finish on Windows:**
1. Render the boss parts: `python trunk/Tools/EnemyArt/generate_enemy_parts.py trunk/Assets/ClosingCrew/Art/Enemies/Parts boss_` (existing parts are kept in `parts.json`).
2. Run **Build All**.
3. Run **Capture Review Images**.
4. Run the `EnemyPipelineTests` and `BossTests`.
