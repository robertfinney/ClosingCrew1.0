## LEV-21 ready for the Windows session

**Branch:** `ticket/LEV-21-vfx-pool-prewarm` (not pushed)
**Clone:** `/paperclip/work/LEV-21` (based on `3addd3f2`)
**Code commit:** `1dcde1fd`. The hand-off note is in a second commit.

This was not compiled or run here: there is no Unity on Linux. The C# was checked by reading it against the surrounding code (C# 9, Unity 6000.6.5f1). All edited files stay LF.

### Files
- `Scripts/Gameplay/Vfx.cs`: the pool, cached gradients, and the new `VfxPooled` component (in the same file, the way `FirePatch` lives in `Firebomb.cs`).
- `Scripts/Gameplay/Projectile.cs`: 2 lines. Each `Destroy(gameObject)` in `Update` is now preceded by `Vfx.ReleaseShockBolt(transform)`.
- `Scripts/Actors/Enemy.cs`: pre-warm, plus the `EnemyPrewarm` driver component (in the same file).
- `Scripts/UI/StyleGuidePerf.cs`: the per-spawn table only. The stress-row spawn loops are wrapped in timers, and a nested `SpawnTimer` class was added. Nothing else in the file changed.
- `Tests/PlayMode/StyleGuideTests.cs`: 2 new tests, plus small updates to 3 existing ones.
- `EnemyController.cs`: **not changed.** It has nothing worth pre-warming (see 3).
- `TrailFollow.cs`: now unused (the pooled trail follows by itself). I left the file alone because it isn't in my list. It can be deleted later.

### What changed
1. **VFX pool.** Four kinds are pooled: impact burst, muzzle flash, the bolt's head (`Bolt Fx`: orb, arcs, flickering light) and the spark trail. The entry points haven't changed: `Vfx.ShockImpact`, `Vfx.MuzzleFlash`, `Vfx.BuildShockBolt`.
   - **When an effect goes back to the pool:**
     - Impact and muzzle flash: once all their particles are dead. They are one-shot now (`loop = false`, `duration = 0.1`), with the same bursts at t = 0, so `IsAlive` goes false. A 2 s backstop also applies.
     - Muzzle light: switched off at 0.07 s, as before (it used to be destroyed at that point).
     - Trail: follows its bolt. When the bolt is gone it stops emitting, then goes back once its sparks have faded, so the D3 fade is kept.
     - Bolt head: goes back when the host's `Projectile` calls `ReleaseShockBolt` (it is cleared, moved under the world and hidden).
   - **LAN client:** the bolt is destroyed by the snapshot, so its head dies with it and the pool skips the dead entry. The trail, muzzle flash and impact are reused on clients as well. What the client sees is the same as on the host.
   - **Lifetime:** pooled effects stay under the parent they last played in (`WorldRoot`), hidden. They die when `GameManager` destroys the world. `Take` skips dead entries, and `Vfx.PooledCount` counts only live ones. A parentless effect is never pooled; it is destroyed as before. `Vfx.ClearPool()` exists but nothing needs to call it.
   - **Fire (`BuildFire`) is not pooled.** `FirePatch` owns its flame and ember systems: it thins them out as it burns and destroys them with the fire. Pooling it would mean changing `Firebomb.cs`. Its gradients are cached now, though.
2. **Gradients.** `FadeGreen`, `FadeCore`, `FadeWhite` and the flame alpha gradient are `static readonly MinMaxGradient`s. Building a system allocates no gradients.
3. **Enemy pre-warm.**
   - **Per-spawn cost (by reading the code):** the prefab `Instantiate` (a deep sprite rig and an Animator) is the big one. The first spawn of each prefab also pays the asset load. The rest is small: rig materials are already shared (`SpriteRenderer`s from the prefab, no `new Material`), and the `GetComponent` calls are about 4 per spawn.
   - **Not touched:** `BlobShadow.Attach` (2 GameObjects per enemy) and `NavMover`'s `AddComponent<NavMeshAgent>`. Both are in other people's files.
   - **The driver:** `EnemyPrewarm` is a hidden `DontDestroyOnLoad` component, installed by `RuntimeInitializeOnLoadMethod`. While a world exists and the state is Huddle or Playing, it instantiates one spare body every 3 frames until each generated prefab has 2 (`Enemy.PrewarmPerPrefab`). It tops them up as spawns take them.
   - **Where the spares live:** under an **inactive** holder, `WorldRoot/Enemy Prewarm`. Their scripts never wake: no Awake, no OnEnable registration (`Hittable.All`, `Enemy.All`), no `Random` calls. They die with the world.
   - **Spawning:** `SpawnBody` rolls the variant exactly as before, then takes a spare of that prefab if there is one. It moves the spare under the requested parent, sets its position and rotation while it is still inactive, then activates it. Awake and OnEnable therefore run at the same point `Instantiate` ran them. Otherwise it falls back to `Instantiate`.
   - **No gameplay or LAN change:** Random usage, variant and look rolls, and replication are untouched. Clients pre-warm too, because they build bodies through `Enemy.Spawn`.
   - **Why the driver isn't hooked to `EventDirector.StartNight`:** that only runs on the host, and its opening events (mist: 5-10 beasts) spawn in that same frame. Pre-warming during the huddle and the day avoids both problems and needs no edit outside my files.
4. **Measure.** The perf report gets a second table after the main one:
   `| Per-spawn cost | Spawns | Avg ms | Max ms | First ms |`
   It has one row for the 30 stress-row `Enemy.Spawn` calls and one for the 6 `FirePatch.Ignite` calls. Each call is timed alone with a `Stopwatch`.
5. **Tests.**
   - `ShockBoltEffectsArePooledAndDieWithTheWorld`:
     - Fires a short-range bolt and waits for the impact to go back to the pool (inactive, not destroyed).
     - Fires a second bolt. It gets the **same** `Bolt Fx` head and the **same** `Shock Impact` instance.
     - After `OpenMainMenu()`, `Vfx.PooledCount == 0` and both objects are gone.
   - `EnemyBodiesArePrewarmedAndDieWithTheWorld`:
     - Waits for `Enemy.PrewarmFull`, then spawns a zombie.
     - The spare count drops by 1, `Hittable.All` grows by exactly 1 (the spares are asleep), and the body is in Puppet mode, under `WorldRoot`, at the requested spot.
     - After `OpenMainMenu()`, `Enemy.PrewarmedCount == 0`.
     - It is skipped (`Assume`) if there is no `EnemyPrefabSet`.
   - **Updated:** `ShockRifleBoltIsGreenElectricalParticles` now finds the trail as a `VfxPooled` (not `TrailFollow`) and accepts "destroyed or back in the pool" at the end. The LAN-client burst test and the muzzle-flash test now count only **active** `Shock Impact` / `Muzzle Flash` children, so a pooled, hidden one can't make them pass.

### What to check in the build
- **Compile:** first, because none of this was compiled here. Then run the PlayMode suite, especially `StyleGuideTests` and `EnemyEventTests` (enemy spawning now goes through the pre-warm path).
- **Perf run (`-ccStylePerf`):** read the new per-spawn table, and the stress row's worst frame (it was 84-465 ms).
  - The first 2 spawns per zombie prefab come from spares; the rest still `Instantiate` (with the assets already loaded).
  - If the hitch stays high, try `PrewarmPerPrefab` = 4-6. The cost is more hidden rigs and more pre-warm frames during the day.
- **Day row:** the Day frame-rate row should not move. Pre-warming is about 30 instantiates of inactive rigs, one every 3 frames, mostly during the huddle and the first second of the day.
- **Visual check:**
  - Fire the shock rifle a few times in a row. The orb, arcs, light, trail and burst should look as before.
  - The muzzle light should still be a short blip.
  - Nothing should be left behind at old hit spots: hidden pool items carry no light and no particles.
  - On a LAN client, bolts, bursts and muzzle flashes should look the same as on the host.
- **Hierarchy check:** after returning to the main menu, check that no `Shock Impact`, `Muzzle Flash`, `Sparks` or `Enemy Prewarm` objects are left. The only object meant to persist is the hidden `Enemy Prewarm Driver`.
