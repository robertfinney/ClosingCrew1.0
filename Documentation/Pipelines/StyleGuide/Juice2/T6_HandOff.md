# Juice Pass 2, T6: Hit feedback, muzzle flashes, shock, deaths and Mobile VFX (LEV-85)

**Owner:** Juice Artist · **Branch:** `ticket/LEV-85-t6-hit-feedback-vfx` (on `main` at `f66c3f63`, so T3's A18 renderer change is already in)
**Findings:** A3, A5, A12, A19, A29, A30, A31, A47 from `AestheticsAudit.md`
**Files touched (all in the T6 row of the audit's section 3):** `Tools/VfxArt/generate_vfx.py`, `S/Gameplay/Vfx.cs`, `S/Gameplay/Projectile.cs`, `S/Gameplay/FlamePuff.cs`, `S/Gameplay/Health.cs`, `S/Characters/CharacterRig.cs`, `S/Enemies/EnemyController.cs`, `S/Juice/ScreenShake.cs`. `S/Actors/CrewMember.cs` is not changed: the melee hit feedback runs from `Health` (see A12).
Paths are relative to `trunk/` (`S/` = `trunk/Assets/ClosingCrew/Scripts/`), as in the audit.

**What I could and couldn't check.** There is no Unity, C# compiler or SVG rasterizer on the agent side. I checked:
- `generate_vfx.py --svg-only` runs, and all 12 sheets parse as valid XML.
- The SVG previews of the new and changed sheets are in `Juice2/T6_Previews/`.
- Every PlayMode test that touches this code was read against the change (list under "Tests" below).

The C# has **not been compiled**. Build All is the first check.

---

## Per finding

### A3: Shock effects blow out to white and lose their ink
**Changed**
- `Vfx.cs:40` `AdditiveIntensity` 1.6 → **1.0** (used by `Mat`, `Vfx.cs:~95`).
- `Vfx.cs:247` orb rate 40 → **20/s** and size 0.75-0.95 → **0.55-0.70** (`BuildBoltHead`).
- `Vfx.cs:253` new `EdgeRing`: a non-additive `#0A3A1C` ring from the new `shock_ring` sheet (2-frame flipbook, alpha-blended, drawn behind the additive layers with `sortingFudge` 10). It appears in three places:
  - the bolt head: 0.85, emitted with the orb;
  - the shock muzzle flash: 1.3, burst;
  - the impact: a burst that swells **1.4 → 2.5** over 0.16 s.
- `generate_vfx.py:263` `ZAP_INK` stroke 4.6 → **6** (`ZAP_INK_W`, used by `zap()`).
- `generate_vfx.py:338` orb halo opacity → **0.5** (`ORB_HALO`).
- `generate_vfx.py:331` orb body: the ink rim goes 1.4 → 2.6, and the near-white `#b8ffd0` body becomes `#7dffa6`. The mint star shrinks from 7.5/4.4 to 5.4/3.0 and the white dot from r 3.6 to 2.2.
- `generate_vfx.py:411` new `shock_ring` sheet.

**White core, by geometry:** the near-white area (mint star plus white dot) is ≈49 art units² against the green ball's ≈415. That is about **12 %, under the 15 % bar**. Before, star plus `#b8ffd0` body covered ≈67 %.

**Needs Unity:** confirm in `05c_FireAndShock` that the orb reads green with a dark rim under bloom, and that the white is ≤15 % of the orb area.

### A5: Every gun used the shock rifle's green muzzle flash
**Changed**
- `Projectile.cs:132` now passes the style: `Vfx.MuzzleFlash(parent, origin, style)`.
- `Vfx.cs:380` new overload:
  - Shock keeps the green flash (the old 2-argument `MuzzleFlash`, still used by `ShaderWarmup` and the tests).
  - Bullet, pellet and rocket get the warm flash at size **0.6 / 0.8 / 1.0** (`WarmMuzzleSize`, `Vfx.cs:393`), with a 50 ms life.
  - Bows, crossbows, knives and avocados get no flash, as before.
- `Vfx.cs:404` `BuildWarmMuzzle`: pooled (`Kind.MuzzleWarm`, object "Muzzle Flash Warm"). Its light is `#FFB050`, intensity 3, range 3, for **40 ms**.
- `generate_vfx.py:368` new `muzzle_warm` 2×2 sheet: an inked 4-point star with a `#FFF8E0` core, a `#FFA83A` ring, a heavy `#15110C` edge (stroke 5), a short diagonal back-star and inked flecks. It is alpha-blended, so the ink survives bloom.
- `Projectile.cs:46`: a hit from a non-shock shot now pulses warm (`HitPulseWarm`). It used to pulse the shock green.

**Needs Unity:** `16b_GunfireMuzzle`: pistol, SMG, rifle, shotgun and rocket each show the warm star, and only the shock rifle is green.

### A12: Melee, bullet, arrow and knife hits had no impact effect; only the victim got hit-stop
**Changed**
- **`Vfx.HitSpark(parent, at, warm)`** at `Vfx.cs:550`. This is the name T4 calls. There is also a 2-argument overload, which is warm.
  - 8 inked shards (5 on Mobile), speed 3-5, life 120-200 ms, size 0.14-0.22.
  - Stretched billboards with gravity 0.5. The colour cools from the sprite's `#FFE27A` to `#C8361A` (warm), or from bone to aged gold (`warm: false`, for metal or robots).
  - A **60 ms inked star flash at size 0.5** (the `muzzle_warm` art). Pooled (`Kind.HitSpark`).
- `generate_vfx.py:386` new `hit_spark` sheet: four inked shard shapes, drawn pointing +x.
- **Melee:** `Health.cs:107` `HitFx`, called after every damage at `:63` (host, `TakeDamage`) and `:89` (LAN client, `SetReplicated`). When an enemy is hurt while a crew member swings a melee weapon within reach + 0.6 (`MeleeStriker`, `:137`):
  - a hit spark between the two;
  - attacker hit-stop **40 ms (70 ms on a kill)** via `CharacterRig.HitStop` on the attacker's rig (per Animator, never `Time.timeScale`);
  - **`ScreenShake.Add(0.12f)`** on the attacker's PC only (`ScreenShake.MeleeHit`).
- **Crew (or customer) hurt** with an enemy at arm's length (`NearestEnemy`, `:155`): a hit spark at the body. The crew's own red pulse and shake are unchanged.
- **Bullets, pellets, arrows, bolts, knives:**
  - The host sparks at the hit (`Projectile.cs:203`).
  - LAN clients spark when the projectile is despawned on a target (`Projectile.cs:36`, the same `NearATarget` test the shock burst already uses).
  - The shooter's PC gets a 0.05 shake per landed shot (`ScreenShake.ShotHit`; a full shotgun spread sums to about 0.4).
  - Projectile hits are never doubled by the melee path, because a gun is not a melee swing.
- Why the melee feedback runs from `Health` and not from `CrewMember.Attack`: the hit test only runs on the host. A LAN client sees only the health drop and the crew's `IsSwinging` flag (in the same snapshot), so putting it in `Health` makes the host and every client play the same spark.

**Needs Unity:**
- `16_MeleeHit`: spark, flash, shake and both hit-stops.
- Check that the stretched shards streak *along* their flight. If they look sideways, rotate the `hit_spark` art 90° in `hit_spark_frame` or set the renderer's `flip`.
- On LAN, a melee hit on a client shows the spark once.

### A19: Corpses popped out with no fade; enemy deaths left no puff
**Changed**
- `EnemyController.cs:641` `PlayDeathFx`, played once when the body goes down (`:302`):
  - **3× pooled `FlamePuff.Smoke`** (size 0.15 → 0.45, life 0.6 s; the smoke pool cap stays 64);
  - a **0.3 s ink ring** on the floor (`Vfx.InkRing`, `Vfx.cs:606`, swells 0.6 → 2.0);
  - an **ink splat decal** (`Vfx.InkSplat`, `Vfx.cs:648`): `#3E0806`, or `#2A3A1C` for zombies. It lies for 8 s (4 s on Mobile), fades over the last 15 %, and draws with the scorch decals under the bodies.
  - Bosses get everything at 2.5× size.
- `generate_vfx.py:423` `ink_ring` and `:439` `ink_splat` (bone fill under a heavy ink edge, tinted at runtime).
- `EnemyController.cs:664` `UpdateCorpseFade` plus `CharacterRig.SetFade` (`CharacterRig.cs:298`): the corpse holds, then fades alpha 1 → 0 over **600 ms**.
  - **On its own** (`despawnDelay` 5 s, e.g. a body outside the game): hold 4 s, fade 4.0-4.6 s, removed at 5 s.
  - **In the game:** `Enemy.OnDied` destroys the body at **1.5 s** (`S/Actors/Enemy.cs:470`, not a T6 file), so the fade is fitted inside that: hold 0.9 s, fade 0.9-1.5 s (`CorpseEnd`, `GameCorpseLinger`). The audit's "after 4 s" needs a one-line follow-up (below).
- `Revive` resets the fade and the death effects.

**LAN: how it looks the same on every client.**
- Nothing new is sent over the network.
- The trigger on every PC is the enemy's health reaching 0, which clients already get in the enemy snapshot (`Enemy.ApplyNet` → `Health.SetReplicated`).
- From that moment each PC runs the same timeline: death effects at t = 0, fade over [`end` − 0.6, `end`].
- The host removes the body at 1.5 s, and the client loses it with the despawn in the snapshot after that. Both events trail the death by the same snapshot latency, so the client's fade ends about when its despawn arrives.
- Only the puff drift and the splat frame/rotation are random, and they are cosmetic.

**Needs Unity:**
- `16c_EnemyDeath`: puff, ring and splat.
- The corpse fades with no pop, on the host and on a second LAN PC (capture 20b).
- The splat draws under the corpse and over the floor.

### A29: The red hit flash was invisible on red enemies
**Changed**
- `CharacterRig.cs:36` `WhiteShare` 0.4 → **0.37**: white for ≈66 ms of the 180 ms flash, 2 frames at 30 fps.
- `CharacterRig.cs:47` the tint after the white is now cream **`#FFE6C0`** (was red 1, 0.25, 0.18).
- Hit-stop is **50 ms for light hits and 80 ms for heavy ones** (`HeavyHitStopTime`, `CharacterRig.cs:41`). A heavy hit takes ≥¼ of max health or ≥2 damage (`EnemyController.IsHeavyHit`, `:628`; applied at `:624`).
- Crew victims keep 50 ms. Their hit-stop call is in `CrewBody.cs`, a T-less file I did not touch.

**Needs Unity:** a flash on a red enemy (demon) and on a crew member's red shirt. Also check that `HitCrewMemberFlashesWhiteThenGetsItsOwnLookBack` still passes.

### A30: Explosion shake was too weak
**Changed**
- `Projectile.cs:180`: rocket **0.8** (≈0.22 units), avocado **0.25**, via `BlastShake` and the `ScreenShake.Rocket` / `Avocado` constants (`ScreenShake.cs:57`). `MaxOffset` stays 0.35.
- LAN clients now shake on a blast as well (`Projectile.cs:33`). Before, only the host's view shook.

**Needs Unity:** feel check on a rocket at ortho 5.5 and 7.

### A31: Thin flamethrower stream; flame cards not pooled
**Changed**
- `FlamePuff.cs:48`: **4 puffs** a shot, **end size 0.9**, **life 0.4 s**. The puffs fan evenly across the ±15° cone, and their speed is range / 0.4, so the reach is unchanged.
- Flame cards are now pooled like the smoke cards: `flamePool` (cap 48), `Reuse` (`FlamePuff.cs:78`), parking at `:210`. `ClearSmokePool` clears both pools, and `PooledFlames` exists for tests.

**Needs Unity:** the flamethrower in play (no capture covers it yet), and `ItemGameTests` (`RocketSmoke_ReusesItsCards`, `AmmoProjectilesEffectsAndProps_UseTheirSprites`).

### A47: VFX lights and particle counts didn't scale down on Mobile
**Changed**
- `Vfx.Mobile` is `PostFxProfileFactory.IsMobileTier`, T1's Mobile-tier test.
- **Bolt light off on Mobile**, checked per bolt (`Vfx.cs:232`).
- **Trail 70 → 35/s** on Mobile (`Vfx.cs:244`).
- **Fire `maxParticles` 40 → 20** on Mobile (`Vfx.cs:750`), embers 12 → 6/s with a cap of 10.
- Shock impact sparks 22 → 12, hit spark shards 8 → 5, and the splat lies 4 s instead of 8.
- **Flash lights capped at 2 on Mobile** (`MobileFlashLights`, `Vfx.cs:42`; counted in `VfxPooled.Play` / `PutOutLight`):
  - the muzzle lights keep their 70 ms (shock) / 40 ms (warm);
  - a third flash in the same instant flashes unlit;
  - a flash released or destroyed mid-light hands its slot back (`OnDisable`).
- `Vfx.LitFlashLights` is exposed for the perf overlay and tests.

**Mobile budget plan (≤150 live particles, ≤2 extra lights, 30 enemies on screen).** Peak live particles per effect on Mobile:

| Effect | Live particles (Mobile) | Lights |
|---|---|---|
| Shock bolt in flight | edge 2 + orb 2 + arcs 3 + trail ≈10 = **17** | 0 (bolt light off) |
| Shock impact (0.45 s) | 1 + 12 + 2 = **15** | 0 |
| Shock muzzle / warm muzzle | **2** / **1** | 1 for 70 / 40 ms (capped) |
| Hit spark (0.2 s) | 5 + 1 = **6** | 0 |
| Death ring (0.3 s) / corpse splat (4 s) | **1** / **1** | 0 |
| Vodka fire patch | 20 + ≤10 = **30** | (FirePatch's own glow: not a T6 file) |
| Flamethrower, death smoke | sprite cards (pooled), not particles | 0 |

Worst case, with 30 enemies on screen and 4 crew fighting:
- one shock rifle with 3 bolts in flight: 51
- one impact: 15
- 3 hit sparks: 18
- 2 muzzles: 2
- one fire patch: 30
- 8 splats and 2 rings: 10

That totals **≈126 live particles, ≤150**, with **≤2 VFX lights** (the flash cap). The Studio Director measures the frame rate (see below).

**Outside T6 (lights that can break the 2-light budget):**
- the elite enemy glow (`S/Actors/Enemy.cs:394`, one light per elite);
- the vodka fire glow (`S/Gameplay/Firebomb.cs:110`);
- the hell portal glow (`S/Events/HellPortal.cs:75`).

These need a Mobile switch from their owners, or a Studio Director one-liner. On URP the per-object additional-light limit in `Mobile_RPAsset` (T1) still clips what each object receives.

---

## Tests to watch (read against the change, not run)
- `StyleGuideTests.LowHealthBreathesARedVignetteAndFiringFlashesTheMuzzle`: fires a Shock projectile and looks for an active "Muzzle Flash". The shock path and its name are unchanged.
- `StyleGuideTests.ShockBoltEffectsArePooledAndDieWithTheWorld`: the bolt head now has 3 systems (edge, orb, arcs). All are in `VfxPooled.systems`, so all of them play again on reuse. `PooledCount` covers the new kinds.
- `StyleGuideTests.HitCrewMemberFlashesWhiteThenGetsItsOwnLookBack` and `HitStopFreezesOnlyTheHitActorsAnimationBriefly`: the enemy takes 1 damage of 5 max (light, 50 ms), and the test checks again after 150 ms.
- `EnemyPipelineTests.D4_Corpse_IsNotSolid_AndDespawns`: `despawnDelay` 0.4, so the fade runs over 0 to 0.4 s and the body is destroyed at 0.4 s, as before.
- `ItemGameTests.RocketSmoke_ReusesItsCards`: unaffected unless an enemy dies during that test, which nothing in it causes.
- Suggested new tests (not added: the test files are not in the T6 row):
  - `Vfx.HitSpark` builds a pooled "Hit Spark";
  - a pistol `Projectile.Fire` spawns "Muzzle Flash Warm" and no green "Muzzle Flash";
  - a killed enemy's rig `Fade` reaches 0 by `CorpseEnd()`;
  - on Mobile, `Vfx.LitFlashLights` never exceeds 2.

---

## Steps for the Studio Director (Windows)
1. **Wait for T3's A18 to be merged.** It already is on `main` at `f66c3f63`, the base of this branch. `generate_vfx.py` imports `Tools/CharacterArt/generate_parts.py`.
2. Merge `ticket/LEV-85-t6-hit-feedback-vfx`.
3. Re-render the VFX sheets from `trunk/`:
   - Everything: `python Tools\VfxArt\generate_vfx.py Assets\ClosingCrew\Art\VFX\Resources`
   - Or only the new and changed sheets (≈5 min saved): `python Tools\VfxArt\generate_vfx.py Assets\ClosingCrew\Art\VFX\Resources --only electric_orb,electric_arcs,electric_sparks,muzzle_warm,hit_spark,shock_ring,ink_ring,ink_splat`
   - This writes 5 new PNGs (`muzzle_warm`, `hit_spark`, `shock_ring`, `ink_ring`, `ink_splat`), re-renders the 3 electric sheets and rewrites `vfx.json`.
4. Open Unity and let it import. The 5 new PNGs get default texture `.meta` files, which is what `Resources.Load<Texture2D>` needs. Optionally set them like `electric_orb.png.meta`: Default type, sRGB on, mipmaps on, bilinear.
   - Until they exist, `Vfx.Get` falls back to the soft glow, so nothing breaks, but the new effects won't have their ink.
5. Run **Build All**, then the **PlayMode suite** (see "Tests to watch").
6. Re-capture:
   - `05c_FireAndShock`, `Final_2_FireAndShock`;
   - the requested `16_MeleeHit`, `16b_GunfireMuzzle`, `16c_EnemyDeath`;
   - `20b_FourPlayerNight` with a second LAN PC (hit sparks and corpse fade on the client);
   - `21_Mobile_NightMist` with the `-ccStylePerf` table: average and 1 % low frame rate on the Mobile level, before and after this branch, with ≈30 enemies.
   - If Mobile misses budget, the next things to switch off on that tier are the death ink ring and the bolt's edge ring.

## Left undone, and why
- **Corpse hold of 4 s in the game.** `Enemy.OnDied` destroys the body at 1.5 s (`S/Actors/Enemy.cs:470`), and that file is not in the T6 row. For the audit's full 4 s hold plus 0.6 s fade, change it to `Destroy(gameObject, Mathf.Max(1.5f, Body != null ? Body.CorpseEnd() : 1.5f))` and raise `EnemyController.GameCorpseLinger` to 4.6. Until then the corpse holds 0.9 s and fades by 1.5 s.
- **Crew-victim hit-stop 80 ms on heavy hits.** That call is in `S/Characters/CrewBody.cs:141` (not a T6 file), so crew victims stay at 50 ms.
- **Mobile switches for the elite, fire and portal lights**: not T6 files (see A47).
- **`ShaderWarmup` for the new sheets.** They use the same `ClosingCrewParticleAlpha` shader the fire already warms, so no new variant is expected. `S/Gameplay/ShaderWarmup.cs` is not a T6 file.
- **PNG renders.** There is no Edge or rasterizer on the agent side, so the SVG previews are in `Juice2/T6_Previews/` and the PNGs come from step 3.
- **Robot death sparks (A20)** are T4's: they call `Vfx.HitSpark(parent, at, false)` for the cold metal palette.
