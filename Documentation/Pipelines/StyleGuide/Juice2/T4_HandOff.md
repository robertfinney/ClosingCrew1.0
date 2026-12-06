# Juice Pass 2, T4: Enemy and boss art and deaths (LEV-83): hand-off

**Owner:** Enemy Generation Agent · **Branch:** `ticket/LEV-83-enemy-boss-art-deaths` (from main `f66c3f63`, which already has T3's A18 renderer)
**Findings:** A13, A20, A28, A46 from `AestheticsAudit.md` · **Bar (Enemies and bosses, area 4):** no soft gradient glows, every accent hard-edged and inked; each family has its own death; boss danger zones have an ink edge.

Files touched are all in T4's row: `Tools/EnemyArt/generate_enemy_parts.py`, `Tools/EnemyArt/boss_parts.py`, `S/Enemies/EnemyLook.cs`, `S/Enemies/EnemyLook.Boss.cs`, `S/Editor/EnemyPipelineBuilder.cs`, `S/Actors/Enemy.Boss.cs`. One extra file is in this folder: `T4_EnemyPipelineTests.patch`. **It is not applied.** The test file isn't in T4's row, so the Studio Director applies it (see "Tests" below).

**What I could check here.** I had no Unity, no Edge and no C# compiler, so I couldn't render PNGs or compile. What I did check:
- All 308 part SVGs (enemy and boss) import and parse as XML.
- The only radial gradients left are the Titan Lizard's own parts (see A13).
- I reviewed the C# by reading it against the code it calls.

Everything else, including how the new art looks, needs the steps at the end.

---

## A13. Airbrushed radial halos replaced by an inked ground mark; every glow made hard-edged

**What changed**
- **Halo sprite redrawn.** `Tools/EnemyArt/generate_enemy_parts.py:955-969`: the `backlight` part (same name, so its `.meta`/GUID and the `Backlight` slot are kept) is no longer a 220×262-unit radial gradient. It is now:
  - the ground mark the audit asked for: an ellipse 1.1 × 0.35 units, `#15110C` at 0.6;
  - a 6-unit white rim just inside its outline (about 2 px at ortho 5.5-7), which Unity tints with the type's hue;
  - a solid SW 7 ink contour.
  - The tint multiplies the ink as well, and the ink stays ink. The part stays in `gp.NO_OUTER` (T3 already listed it), so its contour isn't dilated.
- **Glows are now stepped.** `generate_enemy_parts.py:47-57`: a new `stepped_glow()`, two flat bands with ink edges:
  - The halo band sits under the renderer's 0.5 alpha cut, so the A18 outer contour hugs the core and not the halo.
  - `glow()` now calls it. That covers the robot eye glows (visor, mono, skull: `:1467-1492`). The robot chest core (`:1297-1304`) uses it too.
- **Boss glows.** `Tools/EnemyArt/boss_parts.py:166-175`: the boss `glow()` is now stepped as well, which covers the werewolf and Bigfoot eye glows.
  - **Titan Lizard exception:** its throat (`:1099`), frill (`:1253`) and slit eye (`:311`, `:315`) pass `soft=True` and keep the original gradient. The brief says to keep its design "untouched apart from the halo".
  - **Studio Director call:** if you'd rather it meet the "no soft glows" bar too, delete those four `soft=True` arguments. The shapes, colours and strength stay the same; only the falloff becomes two flat bands.
- **Rig placement and tint.** `S/Enemies/EnemyLook.cs`:
  - `:151`: the `Backlight` slot now hangs off `Visual` instead of `Bob`, so a ground mark doesn't bob with the idle.
  - `:634-644`: it sits at the feet (`localPosition` 0) and is scaled uniformly to the footprint by `GroundMarkWidth()` (`:855-867`: alien 0.9, human/zombie 1.0, robot 1.05/1.25 heavy, demon 1.25, worm 1.35, beast 1.45).
  - `:832-853`: `Aura()` is now the rim's hue, opaque (it was a 0.12-0.26 alpha tint). Humans now get fire red `#C8361A`; they used to fall to the default.
  - EnemyController (T6) still hides the slot on death, so the coloured rim keeps meaning "living threat".
- **Boss ground marks.** `S/Enemies/EnemyLook.Boss.cs:510-527`: `PlaceBossAura` scales the boss mark uniformly to its footprint (beast 3.6, lizard 3.4, worm 2.6, Bigfoot 2.5, werewolf 2.3), centred under the feet. At beast size, its ink is about 0.12 units, the same as the danger-zone rim.

**Still needs Unity to verify**
- `EnemyLineup` / `BossLineup`: no coloured fog behind any figure; an inked ellipse with a coloured rim under each.
- **The 1-second pick-out test on the lit lot (capture gap 5, `14_EnemiesInPlay.png`).** The audit's fallback applies if separation suffers on the dark lot. In that case, re-add a halo at ≤ 0.08 alpha with a hard 2-step falloff, but don't go back to the gradient.
- **The lower half of the ground mark is drawn below the feet line on the billboard card.** It should clear the floor like the existing in-card ground decals (`Impact`, `WormMound`) do, thanks to the card's depth slide. If the floor clips it, set `aura.localPosition = new Vector3(0, 0.175f * w, 0)` in `EnemyLook.cs:643` (and the same in `PlaceBossAura`).
- **Possible double shadow.** The prefab's flat `Shadow` child and the in-game `BlobShadow` still sit under the feet. If the three darks stack up too heavily, hide the prefab `Shadow` sprite for regular enemies (`EnemyPipelineBuilder.cs:792-798`). I left it alone because the captures and boss tests rely on that child.

## A20. Each family dies its own way

**What changed** (`S/Editor/EnemyPipelineBuilder.cs:311-371`, `:410-518`, `:688-702`). Every death opens on a 2-frame (0.067 s) beat.
- **Human** `Death` (0.75 s): the knees buckle first (2 frames: thighs +34/+24, shins −62/−48, Bob −0.12), then the original waist-fold fall onto the ground line.
- **Zombie** `Zombie_Death` (new, 0.75 s): the same buckle and fall, but the arms stay raised and reaching until it lands, and the head snaps back on the buckle, then lolls.
- **Alien** `Alien_Death` (new, 0.5 s): a shudder, then it crumbles into ash:
  - The Hips squash to 0.06 high (x 1.18 wide).
  - Bob drops by `AlienHipHeight × (1 − squash)` (`:293-304`), so the feet stay on the ground line.
  - The new `death_ash` heap grows over it, with a 1.08 overshoot at 0.42 s.
- **Demon** `Demon_Death` (new, 0.5 s): it rears back with the arms thrown up, then burns down. The body sinks into the ground the same way, while the new `death_embers` heap flares to 1.45 high at 0.22 s and settles to a 0.85 smoulder.
- **Robot** `Robot_Death` (0.6 s, was a 0.9 s plank topple): the servos twitch (head and arm), the knees drop it into a kneel, the torso folds forward over the hips and clanks (overshoot at 0.5 s), and the head hangs. Bob drops slightly past the kneel; `EnemyRig.RestOnGround` (already called every frame by the game) lifts it back so no plate ends up below the ground line.
- **Tentacle beast and giant worm** already had their own deaths; unchanged.
- **ClipName** (`:290-298`): the "shared humanoid Death" special case is gone. `EnemyPipelineCapture` resolves the new clip names through it, so the animation sheets pick them up.
- **The heaps (art).** `generate_enemy_parts.py:1494-1565`: `death_ash` is a grey ash mound with a lighter crust, a hatched shadow side, cinders and drifting flakes. `death_embers` is a charred mound split by ember cracks, with three-band flame tongues in the fire-flipbook palette and rising embers. Both are fixed colours, hard-edged and inked, with no glows.
- **The heaps (rig).** `S/Enemies/EnemyLook.cs`:
  - `:133`: a new `DeathFx` bone on every regular rig (under `Visual`, so it doesn't bob).
  - `:154`: a `DeathFx` slot on aliens and demons only.
  - `:334`: sorting order 60, over the collapsed body.
  - `:436-438`: the bone rests at scale 0 (the Animator's default value). Only the Death clip scales it up, and Idle's write-defaults puts it back to 0 on revive.
  - `:644`, `:869-876`: `DeathFxSprite()` picks the heap for each type.

**Left undone, with the reason**
- **Robot sparks.** The audit has them come from T6's `Vfx.HitSpark`, called by name. **It doesn't exist on main or in this clone** (no T6 branch has landed). Per the brief, T4 ships without the sparks.
  - Follow-up once T6 lands: call `Vfx.HitSpark(rig.transform, chestPosition, true)` at the start of the robot's death. The natural place is T6's own `EnemyController.OnDied` (`if (enemyType == EnemyType.Robot)`), because an animation event would need a receiver in a file T4 doesn't own.
- **Corpse fade and death puff (A19)** belong to T6. Its fade will fade the new heaps with the rest of the rig, because they are ordinary rig sprites.

**Still needs Unity to verify**
- The animation sheets for Alien, Demon, Zombie, Robot and Human (Death row).
- `16c_EnemyDeath.png` timing.
- **The alien and demon collapse assumes bodyScale 1.** The 0.92-1.1 variants (Dome Grey, Ridgeback) land within about 0.1 units of the ground line, which the heap should hide. Check Ridgeback (1.1) in particular.
- **The robot fold rotates the legs in the card plane.** Facing or backing the camera, the kneel will read as legs folding sideways. Check the four facings in the robot death test (`WR_D2`), and check that the corpse's top drops below 75 % of its standing height.

## A28. Boss danger zones get an ink rim and a hatch

**What changed** (`S/Actors/Enemy.Boss.cs:359-584`)
- **Ink rim.** A 0.12-unit `#15110C` band (`RimWidth`, `:376`) runs round the zone's curved edge. On a wedge (the lizard's breath cone) it also runs along both straight edges: `Outline()`, `:484-517`.
- **Hatch.** A diagonal ink hatch at alpha 0.55 (`HatchAlpha`, `:378`): one hard stripe every 0.45 m, a quarter of the period wide. It's a 32×32 stripe texture made at runtime (`HatchMaterial`, `:445-460`).
  - The hatch is fixed to the zone and drawn over both the dark zone and the growing fill, so the stripes stay still while the fill grows under them. If they were on the scaled fill, they would swim.
- **Shader.** The rim and the hatch use the existing `ClosingCrewParticleAlpha` (unlit, alpha) through `LotPropArt.Fx`, with ink vertex colours (`Build()`, `:519-535`).
- **Draw order.** Every piece gets `sortingOrder −20` (`:429`): below the enemy shadows (−10) and every character.
- **Stun ring.** The gold stun ring also gets a thin ink edge on both sides (`:405-408`).
- **Visibility.** `Show()` (`:574`) turns the hatch and the rim on and off with the zone.

**Still needs Unity to verify**
- `Boss_GameplayZoom_Ortho12` and capture gap 6 (`15_BossInPlay.png`): a red-shirted crew member standing inside a zone keeps its contrast; the rim reads at ortho 5.5-7.
- If the hatch looks too busy at ortho 12, raise `HatchPeriod` (`:380`) to 0.6.

## A46. Saturated purple and cyan glows warmed

**What changed**
- `S/Enemies/EnemyLook.cs:836-853`, the rim hues:
  - Tentacle beast violet (0.75, 0.45, 0.95) becomes a muted mauve (0.68, 0.5, 0.72).
  - Robot ice blue becomes a warm steel (0.8, 0.8, 0.76).
  - Werewolf cold moonlight becomes a bone moonlight (0.86, 0.84, 0.76).
  - Alien cyan is kept: the audit allows small cold accents on aliens.
- `EnemyLook.cs:878-899` (`WarmEye` `:880`, `WarmSkin` `:887`, `Desaturate` `:892`), `WarmEye()` / `WarmSkin()`, applied in `Dress()` (`:491`):
  - Purple eyes (the beast's Watcher) and cyan eyes (the robot's Stalker) lose 30 % saturation (`#8A3AC0` → `#9A62C0`, `#46C8FF` → `#7ED8FF`).
  - The giant worm's bruise purple flesh becomes the audit's `#6E4A6A`.
- The library colour table (`S/Enemies/EnemyPartLibrary.cs`) is outside T4's row, so I left it alone. The look applies the warmer colours on top of it, and the D1 contrast test, which reads the library, is unaffected (`#6E4A6A` still contrasts with the ground at about 2.2:1).
- The generators had no fixed purple or cyan glows. The only cold-hued art left is clothing (denim, navy tee), which is fine.

**Still needs Unity to verify:** `EnemyLineup`, the Watcher, the Stalker and the Gnasher worm.

---

## Tests (`T4_EnemyPipelineTests.patch`, for the Studio Director)

Two existing PlayMode assertions pin down the old halo, so they will fail until the patch is applied. From the repo root: `git apply Documentation/Pipelines/StyleGuide/Juice2/T4_EnemyPipelineTests.patch`. The patch:
- **`D1_..._AndHasAnAura` → `..._AndHasAGroundMark`:** checks for an opaque mark with the type's hue, under the feet and behind the enemy. It used to check `alpha in [0.05, 0.4]`.
- **`Bosses_...` size check:** `Backlight.bounds.size.x > 2` (it was `size.y > want × 0.6`, which measured the tall halo).
- **`GroundSlots`:** now includes `DeathFx`, so the death heap never counts as body in the ground-line and fall assertions.
- **Robot death test:** the comment now says 0.6 s. Its 1.2 s window still covers the clip.

## Render and build steps (Studio Director, Windows)

1. Merge after T3 (A18 is already on main, so no wait).
2. Re-render every enemy and boss part, since the shared renderer changed with A18:
   `python trunk/Tools/EnemyArt/generate_enemy_parts.py trunk/Assets/ClosingCrew/Art/Enemies/Parts`
   - A full run is needed: the eye glows and chest core changed, and `death_ash` and `death_embers` are new.
   - For a quick T4-only pass instead, add the prefixes `backlight robot_ death_ boss_eye`.
3. In Unity, let the PNGs import, then run **Closing Crew > Enemy Pipeline > Build All**. It rebuilds the library, the clips (new `Zombie_Death`, `Alien_Death`, `Demon_Death`), the override controllers, `Enemy1..21` and the bosses.
4. Apply `T4_EnemyPipelineTests.patch`, then run the `EnemyPipelineTests` and `BossTests` PlayMode suites.
5. Run **Closing Crew > Enemy Pipeline > Capture Review Images** and the boss captures. Capture `14_EnemiesInPlay`, `14b_EnemiesInMist`, `15_BossInPlay` and `16c_EnemyDeath` for the re-score.

## LAN

All changes are in clips and looks:
- The ground mark and heaps follow the replicated enemy type and death state.
- The danger zone pieces are built by `BossTelegraph.Create` on each client from the `BossDef` and shown with the replicated zone.

So every client sees the same thing, and nothing new is replicated.

## Mobile

Effect on the frame budget:
- **Regular enemies are cheaper.** The halo was a 456×540 px gradient covering the whole body, drawn as transparent overdraw. The new ground mark is a 472×172 px sprite (at SCALE 2, PAD 4), so overdraw drops.
- **The death heap** is one sprite, drawn only on aliens and demons; while they're alive it sits at scale 0.
- **The boss zone** adds two transparent meshes for one boss at a time.

There are no new lights and no particles.
