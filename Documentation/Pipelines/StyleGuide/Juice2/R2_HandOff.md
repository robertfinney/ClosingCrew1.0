# Juice Pass 2, Round 2, R2: Corpse fade, melee attribution, shotgun, LAN flash, Mobile VFX caps (LEV-98)

**Owner:** Juice Artist. **Branch:** `ticket/LEV-98-combat-vfx` (from `main` at `2ebd3ccd`).
**Closes (row R2 of `EvaluationRound1.md` §4):** D3, D4, D18, D19; A12 (visible melee shake), A19, A20 (robot sparks), A29 (crew heavy-hit stop), A47 (particle counter, Mobile switches for the elite, firebomb and portal lights).
**Conventions:** `S/` = `trunk/Assets/ClosingCrew/Scripts/`. Line numbers are at the branch head.
**Not run here:** Unity, compiling, and the PlayMode suite. This agent can't run Unity, and this container has no C# compiler. Every change was checked by reading it against the code it calls. The Studio Director needs to compile, run the tests and capture (see §3).

Only the ten files in row R2 were touched. Note that the row lists `S/Gameplay/HellPortal.cs`, but the file is at `S/Events/HellPortal.cs`.

---

## 1. Per item: what changed

### D3: the corpse fade never ran in play (A19). Fixed first.
- **Cause:** a game enemy's body runs in Puppet mode with `despawnDelay = 0`, and the fade was gated by `despawnDelay > 0`. As a result the corpse popped out when `Enemy` destroyed it at 1.5 s.
- `S/Enemies/EnemyController.cs:306`: the dead branch now also runs for a game corpse (`despawnDelay > 0f || IsGameCorpse`). The body only destroys itself when it has its own `despawnDelay` (`:308`), so removal stays with `Enemy`.
- `S/Enemies/EnemyController.cs:697-712`: `CorpseEnd()` no longer collapses to 0 for Puppet bodies. New `IsGameCorpse` (the body has an `Enemy`). For a game corpse, the end is `GameCorpseLinger` (1.5 s): it **holds 0.9 s, then fades over 0.6 s**, as the report asked.
- `S/Actors/Enemy.cs:482`: `Destroy(gameObject, EnemyController.GameCorpseLinger)`. This was a literal 1.5, so the two numbers can no longer drift apart.
- **LAN:** nothing new goes over the network.
  - Each PC starts its own death timer when the replicated health reaches 0, then holds and fades on that timer.
  - The host destroys the body at 1.5 s. Clients lose it when the host's despawn arrives.
  - The client learned of the death one snapshot late and gets the despawn one snapshot late. Its fade therefore ends just as the body is removed, the same as on the host.

### D4: melee feedback on the wrong hit (A12). Fixed first.
- **Cause:** `Health.MeleeStriker` credited *any* damage to an enemy to any crew member who was mid-swing nearby. That included another player's bullet, a fire tick and a blast.
- The guess is gone. **Host:**
  - `S/Actors/CrewMember.cs:421, 443-449`: a melee blow on a `Health` now calls `Health.ReceiveMeleeHit(damage, striker)`. Other `Hittable`s (pallets, boxes) still get `ReceiveHit`.
  - `S/Gameplay/Health.cs:53-59`: `ReceiveMeleeHit` marks the striker for exactly that one `TakeDamage` call.
  - `S/Gameplay/Health.cs:128-146`: `HitFx` hands the spark point (`MeleeSparkPoint`, `:149`) to the striker (`CrewMember.NoteMeleeHit`, `:459`). Only hits that drew damage count, so a dodge (invulnerable) gives no spark.
  - `S/Actors/CrewMember.cs:424, 472-480`: after the swing's hit test, `PlayMeleeHitFx()` runs **once per swing**. It plays a spark at each hit (up to 3), the striker's hit-stop (40 ms, or 70 ms if the swing killed) and the shake. The old code shook once per enemy hit, so a sweep through 3 enemies added up to 3× the trauma.
- **LAN clients** no longer infer melee hits from a health drop:
  - `S/Actors/CrewMember.cs:1124-1126` (write) and `:1140-1153, :1219` (read): the crew snapshot carries the last swing that landed. That is the swing number, the hit count with a kill bit, and up to 3 spark points.
  - When a client sees a new swing number, it calls the same `PlayMeleeHitFx()`, so every PC plays the same sparks at the same points.
  - The first snapshot only takes note of the swing, so a late joiner doesn't replay an old hit.
  - Cost: 2 bytes per crew member, plus 12 bytes per hit point of the last landed swing.
- **The same class of bug for crew victims** (a fire tick on a crew member used to spark from the nearest enemy):
  - On the host, the spark only plays when the blow came from `Team.Enemy` (`Health.cs:43-45`, `:138`).
  - A client only uses an enemy whose attack started within 1.2 s (`Health.cs:115, :159-174`). That time comes from `Enemy.LastAttackTime`, which is set when the replicated attack counter changes (`Enemy.cs:38, :450`).
- **Removed:** `Health.MeleeStriker` and `Health.MeleeReachSlack`. No test referenced them.

### A12: a melee shake you can see
- `S/Actors/CrewMember.cs:435`: `MeleeShake = 0.3` and `MeleeKillShake = 0.4`. That is about 0.03 units (2-3 px at ortho 7) and 0.056 units. The old value, 0.12, gave 0.005 units.
- The shake plays only on the PC that controls the striker.
- `ScreenShake.cs` isn't in R2's files, so `ScreenShake.MeleeHit` (0.12) and its comment are now unused and stale. Its owner can delete them.

### A20: robot sparks
- `S/Enemies/EnemyController.cs:661-680`: a robot's death throws cold (metal) `Vfx.HitSpark` from the chest at once. A second burst fires at 0.45 s, when it lands in its 0.6 s clip (`RobotLandSparkTime`).
- These are triggered by the death, which every PC sees through the replicated health.
- The stale comment at `S/Editor/EnemyPipelineBuilder.cs:692` belongs to R6.

### A29: crew heavy-hit stop
- `S/Characters/CrewBody.cs:142`: crew victims now use the enemies' rule (`EnemyController.IsHeavyHit`): 80 ms on a heavy hit, 50 ms otherwise.
- LAN clients get the same amount through `Health.SetReplicated`.

### D18: the shotgun gave 8 flashes and 8 lights per shot
- `S/Gameplay/Projectile.cs:170-198, :210`: the pellets of one shot form a *volley*.
  - On the host, a volley is the pellets fired in one frame by one crew member.
  - On a LAN client, it is the pellets that arrive in one snapshot for the same resolved shooter.
- The volley's first pellet makes the shot's **one** flash (size 0.8) and **one** flash light.
- Only the first **3** pellet hits throw a hit spark: `TakeSpark`, `:36` (client) and `:282` (host).
- The shooter's own pulse and small shake still add up per pellet, so a full spread kicks firmly.

### D19: the LAN muzzle flash was drawn at the first snapshot position
- `S/Net/NetEntities.cs:364` (muzzle spawn only): replicated shots go through `Projectile.FireReplica`.
- `S/Gameplay/Projectile.cs:135-167`: `FireReplica` finds the shooter. That is the living crew member whose muzzle (`CrewMember.MuzzlePoint`, `CrewMember.cs:428`) lies behind the shot on its line: up to 12 m back and 1 m to the side.
- It draws the flash there, at the same point the host uses. If no crew member matches, the flash is drawn where the shot appeared, as before.
- The resolved owner also replaces the old "nearest crew member" guess for "did I fire this?" (`Projectile.cs:266`).
- The sprite rig has no muzzle bone, so "the owner's muzzle" means the host's own muzzle point (body + 1 m up + 0.6 m along facing), with the replicated facing.

### A47: particle counter and Mobile switches
- `S/Gameplay/Vfx.cs:73-131`:
  - `LiveParticles` counts the particles of every playing pooled effect plus every fire system (vodka, Molotov, portal rim). Pooled effects are added on `Play` (`:883`) and removed on release or destroy (`:251`, `:936`). Fires are registered in `BuildFire` (`:815`).
  - `PeakParticles` and `ResetPeakParticles()` are there for the frame-rate capture.
  - `Budget(n)` and `Afford(n)` cap the Mobile tier at `MobileParticleBudget` = **150**.
- These cosmetic bursts shrink or skip past the budget:
  - hit sparks (`:629`)
  - shock-impact sparks (`:546`; the counts moved to `ImpactSparks` 22 / `ImpactSparksMobile` 12)
  - enemy death smoke: 1 puff instead of 3 (`EnemyController.cs:656`)

  The ring, flash and splat always play.
- **Elite light** (`S/Actors/Enemy.cs:397-402`): on Mobile it adds no light. Its `Backlight` sprite is tinted `EliteGold` instead.
- **Firebomb light** (`S/Gameplay/Firebomb.cs:109`): off on Mobile.
- **Hell portal light** (`S/Events/HellPortal.cs:76`): off on Mobile. The portal also no longer raises its rim flames to 64 particles and 1.6× the rate on Mobile (`:70`). It keeps the fire's halved Mobile cap.
- With these three lights off, the only extra lights on Mobile are the existing flash lights, capped at 2 (`Vfx.MobileFlashLights`). That meets "≤2 extra lights".
- **Limit:** `FlamePuff` smoke and flame cards are sprites, not particles. `LiveParticles` doesn't count them, and `FlamePuff.cs` isn't in R2's files. They stay capped by their own pools (64 smoke cards, 48 flame cards).

### User decision applied in an R2 file
- `S/Actors/Enemy.cs:395-396`: the elite's gold **ground ring is removed**, following the user's decision (2026-12-06) that there is no ground ring under anyone. The elite still stands out by its scale and its warm glow (or the gold backlight on Mobile).

---

## 2. What needs Unity to verify

| Item | Check |
|---|---|
| Compile | Open the project. No C# compiler ran in this container. |
| D3 | A zombie killed in play holds for about 0.9 s, fades out over 0.6 s and is gone at 1.5 s, with no pop. Check the same on a LAN client. |
| D4 | Two players: P2 shoots an enemy that P1 is swinging next to (out of reach of the swing). There should be no melee spark and no P1 hit-stop or shake. A fire tick on an enemy next to a swinging player: the same. A real melee hit: a spark, the striker freezes 40 ms, and the striker's screen shakes visibly. |
| D4 on LAN | A client's own melee hit plays the spark and the shake on the client, and the spark on the host, once per swing. A late-joining client doesn't flash an old spark. |
| A20 | A robot death throws bone-to-gold sparks at the chest, then again as it lands. |
| A29 | A crew member hit for a heavy blow (≥¼ of their health, or ≥2) freezes about 80 ms. |
| D18 | One shotgun shot gives one warm flash and one light. A point-blank shot into a crowd gives at most 3 sparks. |
| D19 | On a LAN client, another player's pistol and shotgun flash at their gun, not 1-2 m down the shot's line. |
| A47 | Mobile quality level, night, about 30 enemies, a Molotov and a hell portal. Log `Vfx.PeakParticles` and `Vfx.LitFlashLights`. Expect a peak of 150 or less (plus FlamePuff cards) and 2 lit lights or fewer. An elite on Mobile shows a gold backlight and no light. **Confirm that the `Backlight` tint isn't overwritten by `EnemyLook`.** |

### Tests to add (`Tests/PlayMode/StyleGuideTests.cs` is not an R2 file; paste them in when merging)
```csharp
[UnityTest]
public IEnumerator GameEnemyCorpseHoldsThenFadesBeforeItIsRemoved() // R2 / D3, through Enemy.Spawn
{
    GameManager gm = GameManager.Instance;
    yield return StartNight(gm);
    Enemy e = Enemy.Spawn(gm.WorldRoot, gm.Crew[0].transform.position + Vector3.forward * 8f, GameConfig.Zombie, false);
    yield return null;
    Assert.IsNotNull(e.Body, "sprite body");
    Assert.AreEqual(EnemyController.ControlMode.Puppet, e.Body.mode);
    CharacterRig rig = e.Body.rig;
    e.GetComponent<Health>().TakeDamage(9999f, null);
    yield return new WaitForSeconds(0.6f);
    Assert.AreEqual(1f, rig.Fade, 1e-3f, "holds about 0.9 s");
    yield return new WaitForSeconds(0.6f); // about 1.2 s
    Assert.That(rig.Fade, Is.InRange(0.05f, 0.9f), "fading");
    yield return new WaitForSeconds(0.5f);
    Assert.IsTrue(e == null, "removed at 1.5 s");
}

[UnityTest]
public IEnumerator ShotNextToASwingGivesNoMeleeFeedback() // R2 / D4
{
    GameManager gm = GameManager.Instance;
    yield return StartNight(gm);
    CrewMember c = gm.Crew[0];
    Enemy e = Enemy.Spawn(gm.WorldRoot, c.transform.position + Vector3.forward * 1.2f, GameConfig.Zombie, false);
    yield return null;
    // c mid-swing (IsSwinging) with a melee weapon, then a non-melee hit on e:
    e.GetComponent<Health>().ReceiveHit(0.5f, Team.Crew, null);
    Assert.IsFalse(c.Body.rig.IsHitStopped, "no attacker hit-stop for a hit that was not the swing");
    e.GetComponent<Health>().ReceiveMeleeHit(0.5f, c);
    // the striker's feedback plays from its swing (CrewMember.Attack); a direct test can call Attack via reflection
}
```

## 3. Render, build and test steps (Studio Director, Windows)
1. `git fetch` this clone's branch `ticket/LEV-98-combat-vfx`, then check it out or merge it on top of the D5 ring-removal commit. No file overlaps with it: the ring change touches `CharacterLook.cs` and `EnemyLook.cs`.
2. Open `trunk/` in Unity 6000.6.5f1 and let it compile. No assets, prefabs or sheets changed, so there's nothing to re-render or rebuild for R2.
3. Test Runner → PlayMode → run all. Expect the same 470/3/2 as before (the 2 item-art failures are LEV-89), plus the two tests above if added. The LAN tests also exercise the crew snapshot change: write and read are symmetric in `CrewMember.cs`.
4. Captures (gap 16, see `EvaluationRound1.md` §5):
   - `16_MeleeHit`: Bob with a katana hitting a zombie. Take the frame of the spark.
   - `16b_GunfireMuzzle`: pistol and shotgun. A single flash for the shotgun.
   - `16c_EnemyDeath`: one robot death (sparks) and one alien death. Take frames at 0.3 s, 1.0 s and 1.4 s to show the hold and fade.
   - `20b_FourPlayerNight` on LAN, if possible, for the client-side corpse fade, melee sparks and muzzle flashes.
5. Mobile (gap 21): WebGL build at the Mobile quality level, night with mist, about 30 enemies. Record average and 1 % low fps, and log `Vfx.PeakParticles` and `Vfx.LitFlashLights` (with `-ccStylePerf`, if it is extended to print them; that file isn't in R2).

## 4. Left undone, and why
- **The PlayMode tests for D3 and D4** are in §2 but not in the test file: `Tests/` isn't in R2's file list.
- **`ScreenShake.MeleeHit` (0.12) and its comment** are now unused and stale. `S/Juice/ScreenShake.cs` isn't an R2 file.
- **FlamePuff cards aren't in `LiveParticles`.** `S/Gameplay/FlamePuff.cs` isn't an R2 file, and its own pools cap the cards. The next owner can add a live-card count to it and sum it into `Vfx.LiveParticles`.
- **The perf overlay and `-ccStylePerf` don't print the counter yet** (those files aren't in R2). `Vfx.LiveParticles`, `Vfx.PeakParticles` and `Vfx.LitFlashLights` are public and ready for that.
- **Multi-swing gaps on LAN:** if one crew member lands two melee swings between two snapshots, clients play only the later one. Swing cooldowns are longer than the snapshot interval, so this shouldn't happen in practice.
- **Nothing was compiled or run** (see the top). A compile slip is the most likely problem to look for first.
