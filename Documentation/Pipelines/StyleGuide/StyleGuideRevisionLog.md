# Style Guide Revision Log (LEV-9, PDF items 6-12)

**Revisor:** Style Guide Revisor Agent, run in the Windows Claude Code session, with the Style Guide Generation Agent (Paperclip, LEV-17) for the generator work. **Input:** [`StyleGuideEvaluationReport.md`](StyleGuideEvaluationReport.md) (LEV-8, build r16, SCORE 6.5, verdict REVISE FIRST). **Output build:** `Builds/StyleGuideReview r18`. **For:** the Style Guide Evaluator Agent (re-check), then the Studio Director through the Orchestrator.

![The mist and its fog-of-war reveal at night](Captures/Final_1_MistReveal.png)

## 1. Summary

All six Major defects (1-6) are fixed, each with a regression test where a test can catch it. Eight of the nine Minor defects are fixed. The ninth, D11 (pooling), is deferred with an owner. The remaining changes:
- **Juice:** muzzle flash, low-health and closing "breath" vignette, HDR neon letters, scorch decal and hatched shadows.
- **Tests:** the full PlayMode suite passes, **222 of 222** (212 before, 10 new Style Guide tests).
- **Frame rate:** the night mist scene runs at 180 fps (r16: 190), about 0.3 ms per frame more. That is well inside the 1 ms per change and 60 fps budgets.

Things to re-check:
- **The day car lot is still dark.** The sun and ambient light are brighter, but the asphalt tile in the atlas is very dark. This needs the Map Generation Agent (see D6).
- **The neon sign capture.** The sign shows in `05b` and behind the Game Over screen, but `05b` still frames it at the top-left edge.

Three final screenshots: [mist and reveal](Captures/Final_1_MistReveal.png), [fire, shock bolt and warm store](Captures/Final_2_FireAndShock.png), [warm store at night](Captures/Final_3_WarmStoreNight.png). The full r18 capture set is in [`Revision/Captures/`](Revision/Captures/).

## 2. Defects

| # | Severity | Result | What changed | Where | Test |
|---|---|---|---|---|---|
| 1 | Major | **Fixed** | The mist is lit by the moon (the main light, gain 1.6) plus a scatter floor of 0.14, so it reads away from the lamps. Sheet alpha is up 25 %. A faint bright rim marks the edge of the 10 ft reveal circle. The mist grade's contrast is now -2 (was -6) and saturation -8 (was -12). The circle can now be seen in `07_NightMist`. | `ClosingCrewMist.shader`, `PostFxProfileFactory.For` | Mist fade and reveal tests (unchanged), captures `06`, `07` |
| 2 | Major | **Fixed** | Hit pulse and screen shake moved into `Health.FeelHit`, which runs from `TakeDamage` (host) and from `SetReplicated` (LAN client), for crew played on this PC. | `Gameplay/Health.cs` | `LanClientFeelsItsOwnCrewMembersHits` |
| 3 | Major | **Fixed** | On LAN clients the bolt plays its impact burst when the host despawns it (skipped while the world is torn down). The spark trail is no longer a child of the bolt. It follows the bolt (`TrailFollow`) and fades out after it, instead of popping. | `Projectile.OnDestroy`, `Vfx.BuildShockBolt`, `TrailFollow.cs` | `LanClientSeesTheShockBoltBurstWhenTheHostDespawnsIt`, `ShockRifleBoltIsGreenElectricalParticles` |
| 4 | Major | **Fixed** | Clutter control on the HUD:<br>- Every HUD panel registers its rect. World labels that would overlap a panel, the log, the ribbon or another label are skipped.<br>- Name tags move just clear of the ribbon and panels.<br>- The log is a stack of framed toasts that fade after 6 s.<br>- World labels and toasts don't shrink below 14 px, and long text ends in "…".<br>- Cart labels are wider, so they no longer shrink to about 11 px.<br>- Victory and Game Over draw no world labels, tags, ribbon or log. | `GameHUD.cs` (`Block`, `WorldLabel`, `DrawFeed`), `UiSkin.Ellipsize` | `LongTextIsEllipsizedToFit`, captures `04`-`09` |
| 5 | Major | **Fixed** (Studio Director approved, reverses LEV-10's 2-line cap) | Every running event gets its own line on the fixed-size ribbon. The type size steps down with the line count. The line list is cached by the active events, so OnGUI builds no strings. | `GameHUD.BannerLines`, `DrawClockAndEvents` | `EventBannerShowsEveryRunningEventOnItsOwnLine`, capture `05d_ThreeEvents` |
| 6 | Major | **Fixed (night), partly fixed (day)** | Night: the store's ceiling lights are about 2700 K (1, 0.72, 0.42) at intensity 18, with a shorter range, so warm pools sit under the fixtures. The night grade is less blue (colour filter 0.95, 0.96, 1), with warm highlights (0.64, 0.5, 0.36). Day: the sun went from 1.05 to 1.4 and the ambient light from 0.4 to 0.47. **Open:** the day car lot still reads dark (`04c`), because the asphalt tile in the atlas is very dark. Deferred to the **Map Generation Agent**: lift the asphalt tile's value in `generate_textures.py`. | `MapGenerator` (store lights), `GameManager.ApplyLighting`, `PostFxProfileFactory` | `NightStoreLightsAreWarmPools` |
| 7 | Minor | **Fixed** (r19) | World `TextMesh` text (sign sub-line, labels) uses PT Serif Bold. The capture now measures where the sign lands on screen and moves the crew member so the sign sits in the clear band left of centre, away from the HUD panels. [Sign at night](Captures/Final_4_NeonSign.png). | `MapGenerator.Text`, `StyleGuideCapture.FrameOnScreen` | capture `05b` |
| 8 | Minor | **Fixed** | The Game Over reason line is in Bloody, at 52 px under the headline. The details panel is sized to its text (110-290 px). The ribbon and tags are hidden (see D4). | `GameHUD.DrawEnd` | capture `09` |
| 9 | Minor | **Fixed** (LEV-17) | The Generation Agent re-modelled the sedan from the reference: sloped hood and windscreen, low fastback roof, honeycomb face. The maps were rebuilt with the same seeds. | `MapProps.cs` | `MapsParkTheNewCarModels` |
| 10 | Minor | **Fixed** (LEV-17 sheet) | The spill is a flat scorch decal quad on the floor, one of four frames from the new `scorch_decal` sheet, randomly rotated. It no longer cuts through shelves. | `Firebomb.ScorchDecal`, `generate_vfx.py` | `BurningVodkaLeavesAFlatScorchDecalNotACylinder` |
| 11 | Minor | **Banner part fixed, pooling deferred** | The banner string cache is done (D5). VFX pooling and pre-warmed enemy rigs are deferred. Owner: the **Tech Director**, with the Revisor. Reason: pooling touches the LAN spawn path, and the stress row's worst frame varies a lot between runs (r17: 84 ms, r18: 447 ms; both spawn 30 enemies and 6 fires in one frame, which play never does), so it needs a per-spawn profile first. | `Vfx.cs`, `Enemy.Spawn` | - |
| 12 | Minor | **Fixed** | The flavour line keeps a fixed 28 px and wraps to two lines in an 800 x 66 box, instead of shrinking as lines rotate. | `GameHUD` quote style | captures |
| 13 | Minor | **Fixed** | The dial counts down the current phase under its name (DAY: time to nightfall, NIGHT: time to closing). The checklist keeps "Survive to close", so at night both show the same number. | `GameHUD.PhaseTimeLeft` | `DialCountsDownTheCurrentPhase` |
| 14 | Minor | **Fixed** | The mist remembers the camera's depth-texture option and restores it when it is destroyed, so there's no depth prepass after the mist. | `MistVolume` | `MistGivesTheDepthTextureBackWhenItEnds` |
| 15 | Minor | **Fixed** | The outer neon tube is an additive HDR glow material (intensity 2.6, above the bloom threshold), shaped by the font atlas, so the letters bloom. It flickers through the material, not `TextMesh.color`, so the text mesh is no longer rebuilt every frame. | `NeonSign.cs` | `NeonLettersAreHdrSoTheyBloom` |

**Earlier gates.** LEV-10 finding 2 (reveal not visible) and finding 8 (unstyled log, labels through panels) are closed by D1 and D4. Finding 11 (faint shadows on light floors) is closed by the hatched shadows (improvement 5). LEV-11 finding 2 (5-sheet mist overdraw) stays open by choice. The measured mist cost is about 0.3 ms on the dev PC (see section 4).

## 3. Improvements (ranked by the report)

| Rank | Improvement | Result |
|---|---|---|
| 1 | Mist and reveal read as in the mockup | **Done** (D1). |
| 2 | Warm interior pools against cold fog | **Done at night** (D6). Day lot: see D6. |
| 3 | De-clutter: toast log, label culling, tag placement | **Done** (D4). |
| 4 | White damage flash | **Deferred.** Owner: **Juice Artist**. The rigs already flash, but toward red, through `SpriteRenderer.color`. A colour multiply can only darken a sprite, so a true white flash needs an additive term in a sprite shader shared by the crew, enemy and customer rigs. That shader change needs the Lead Artist's StyleVerdict. |
| 5 | Ink-hatched contact shadows with a slight offset from the light | **Done.** `shadow_hatch` sheet (LEV-17), and a small offset away from the sun by day. |
| 6 | Muzzle flash | **Done** for the shock rifle: a one-burst orb and a 0.07 s green light, on host and LAN clients (`Vfx.MuzzleFlash`). The melee weapons have no muzzle. Test: `LowHealthBreathesARedVignetteAndFiringFlashesTheMuzzle`. |
| 7 | Low-health vignette and closing alarm breath | **Done.** `PostFx.Danger`: a red breathing vignette below 25 % health for any crew member played on this PC, and a faint breath during closing. It reads health on LAN clients too, and allocates nothing. Same test as 6. |
| 8 | Calm the day floor | **Done** (LEV-17): muted cream and warm grey, with a small value step. See `04_DayHud`. |
| 9 | Main menu backdrop and tracked button caps | **Deferred.** Owner: **Studio Director**, who owns the UI/UX. A misty store silhouette is a design call. |
| 10 | Green and gold pulses (shock hits, loot, cash) | **Deferred.** Owner: **Juice Artist**. `PostFx.Hit` already takes any tint. Wiring the callers is a small follow-up. |
| 11 | Hit-stop (local, visual only) | **Deferred.** Owner: **Juice Artist**. It needs a per-actor animation freeze in both rigs. The report rules out `Time.timeScale` for LAN. |
| 12 | Pool VFX, pre-warm enemy rigs | **Deferred** (see D11). |
| 13 | HDR neon letters and asphalt reflection | **Letters done** (D15). The red reflection on the asphalt is deferred to the Map Generation Agent with the asphalt tile (D6). |
| 14 | Re-model the sedan | **Done** (D9). |
| 15 | Complete the capture set | **Partly done.** Added `05d_ThreeEvents` (three events at once) and the sign at night. Still missing: 2-4 crew (crew panel), a long name and a prop close-up. Deferred to the next capture pass. |

## 4. Frame rate (`-ccStylePerf`, 1920x1080, vsync off, RTX 3050 6 GB Laptop, Core Ultra 9 185H)

| Scenario | r16 before (avg / 1 % low fps) | r18 after (avg / 1 % low fps) | Change in avg frame time |
|---|---|---|---|
| Day, store interior | 277 / 204 | 289 / 208 | -0.15 ms |
| Night, store interior | 186 / 141 | 262 / 187 | -1.56 ms (shorter ceiling-light range) |
| Night + mist (5 lit sheets, reveal) | 190 / 148 | 180 / 142 | **+0.31 ms** |
| Night + mist, post OFF | 191 / 142 | 202 / 155 | -0.29 ms |
| Night + mist + 30 enemies + 6 fires (stress) | 202 / 131 | 158 / 115 | +1.38 ms, see note |

Full tables: [r17](Revision/Perf_r17.md), [r18](Revision/Perf_r18.md).

**Reading the numbers:**
- **Mist scene:** it stays at about 3x the 60 fps floor. The mist's extra lighting and the HDR neon cost about 0.3 ms.
- **Post-processing cost:** now about 0.6 ms (180 fps on, 202 off).
- **Night store:** faster, because the ceiling lights cover fewer pixels.
- **Stress row:** it is noisy because it spawns everything in one frame before measuring. The same code gave 234 fps, 1 % low 170, worst 84 ms in r17, and 158 fps, worst 447 ms in r18. The only change between the two builds was light and HUD values. Per-spawn profiling comes before pooling (D11).
- **Not measured:** low-end hardware (no low-end PC here). Owner: **Studio Director**.

## 5. Tests

The full PlayMode suite passes, 222 of 222, including 33 `StyleGuideTests`. New tests:
- `LanClientFeelsItsOwnCrewMembersHits`
- `LanClientSeesTheShockBoltBurstWhenTheHostDespawnsIt`
- `EventBannerShowsEveryRunningEventOnItsOwnLine`
- `LongTextIsEllipsizedToFit`
- `BurningVodkaLeavesAFlatScorchDecalNotACylinder`
- `NeonLettersAreHdrSoTheyBloom`
- `MistGivesTheDepthTextureBackWhenItEnds`
- `DialCountsDownTheCurrentPhase`
- `LowHealthBreathesARedVignetteAndFiringFlashesTheMuzzle`
- `NightStoreLightsAreWarmPools`

`ShockRifleBoltIsGreenElectricalParticles` now finds the spark trail through `TrailFollow`, and checks that the trail outlives the bolt and then removes itself.

## 6. Violations found and fixed during the revision
- **Banner overflow.** The capture forced three events and then the mist, so the ribbon had to fit four lines. The banner now steps the size down for any number of lines.
- **World labels printed over each other** ("Register" over "Unload box into Snacks Aisle"). Labels now skip a spot already taken by another label.
- **The warm-light test failed at first.** The store lights live in the pre-built map prefabs, so the maps had to be rebuilt (`MapPipelineBuilder.BuildAllBatch`). The rebuild also picked up the LEV-17 sedan and floor.
- **Warm pools too weak at first.** r17 still read navy, so the r18 pass raised the ceiling lights to intensity 18 and pulled the blue out of the night colour filter.

## 7. Builds
- `Builds/StyleGuideReview r17`: first revision build (captures and frame rate used for tuning).
- `Builds/StyleGuideReview r18`: the revision build the Evaluator approved in LEV-18.
- `Builds/StyleGuideReview r19`: r18 plus the capture fixes in section 8 (no game change). The captures in `Revision/Captures/` and the Final screenshots are from r19.

## 8. After the re-check (LEV-18: APPROVE, SCORE 8.0)

The Evaluator recommended two fixes before the package goes out. Both were in the capture script only, so the game build is the same as r18:
- **N1, fixed.** The capture forced 4-5 events, more than real play can reach (1-2 at nightfall plus one at 2:00, so at most 3). That gave a tiny 4-line ribbon in `Final_1`, `07` and `08`, and in `08` the top line was cut off. The capture now trims the event list back to real play's 3, always keeping the mist. The ribbon in `07` and `08` shows 3 readable lines.
- **D7, fixed.** The capture frames the neon sign from its measured screen position ([Final 4](Captures/Final_4_NeonSign.png)).
- **Re-captured in r19:** all 14 shots and the Final screenshots, with a fourth Final for the sign. The capture run played the roster's second character ("Bob") rather than "Bob Shazbot". The look is otherwise unchanged.
- **Still open (Minor):** N2 (the flavour line can wrap a single word onto its second line), N3 (non-repeatable perf runs), N4 (a bolt in flight on a LAN client when the day ends), D6 day lot (Map Generation Agent), D11 pooling (Tech Director).

## 9. Follow-ups after sign-off (LEV-19 to LEV-23, build r21)

The Studio Director signed off on the style pass (LEV-3, LEV-8, LEV-9, LEV-17 and LEV-18 closed). They approved the main menu backdrop and the proposed owners for the remaining Minor items. Each owner got a Paperclip ticket under parent LEV-19. Hand-offs are in `Reviews/LEV-20_Handoff.md` to `LEV-23_Handoff.md`.

| Item | Ticket / owner | Result |
|---|---|---|
| Main menu backdrop (improvement 9) | Windows session | **Done.** A dim, misty store silhouette at night: warm lit store front, red neon pylon, sodium lamps with pools, parked cars and two drifting mist layers. A soft veil keeps the buttons readable. It is painted in code once (`MenuBackdrop.cs`), with no per-frame cost. [Main menu](Captures/Final_5_MainMenu.png). |
| D6 day lot | LEV-20, Style Guide Generation Agent (the Map Generation Agent isn't hired) | **Fixed.** Asphalt tiles lifted from about 0.17 to 0.31 sRGB average (measured on the rendered atlas). Streets lift with them. The day lot reads as daylit asphalt ([car lot](Captures/Final_6_CarLotDay.png)), and the night lot stays dark outside the lamp pools. |
| Neon reflection on the asphalt (improvement 13) | LEV-20 | **Done.** A faint additive red streak on the ground in front of the pylon, flickering with the sign. |
| D11 pooling | LEV-21, Tech Director | **Done.** The shock impact, muzzle flash and bolt particle sets are pooled, gradients are cached, and enemy bodies are pre-warmed (2 per prefab) at nightfall. Per-spawn cost: **1.5 ms per enemy** (max 2.1), fire 4.0 ms average (first one 23 ms). `TrailFollow` is removed (the pooled trail replaces it). Fire stays unpooled (`FirePatch` owns its systems). |
| White hit flash (improvement 4) | LEV-22, Juice Artist | **Done.** A new `ClosingCrewSpriteFlash` shader adds a true white term for the first 40 % of the flash, then the existing red tint takes over. Plain sprite parts borrow one shared flash material only while flashing. Customers' recolour shader got the same term. |
| Hit-stop (improvement 11) | LEV-22 | **Done.** Freezes only the hit actor's animator for 50 ms, never `Time.timeScale`. It runs on LAN clients through `Health.SetReplicated`. |
| Green and gold pulses (improvement 10) | LEV-22 | **Done.** A weak green pulse when the local player's bolt hits, and gold for loot pickups and end-of-day cash. On LAN clients they use position checks (the host doesn't send who fired or picked up), noted in the hand-off. |
| Tracked capitals on button labels (rule a) | LEV-23, Revisor | **Done** for every `UiSkin.Button`. The roster screen's uGUI buttons were already capitals; uGUI text has no letter spacing. |
| N2 one-word wrap | LEV-23 | **Fixed.** Two-line flavour lines break at the space nearest the middle, cached per line. |
| N3 repeatable perf runs | LEV-23 | **Fixed.** Each scenario seeds the random generator, and random night events are suppressed while measuring. Two r20 runs now agree within 1-3 fps on the first four rows. |
| N4 LAN bolt at day end | LEV-23 | **Fixed.** Client bolts only burst while the game is Playing. |

**Merging.** The four branches merged cleanly apart from two spots: `Projectile.cs` (LEV-21's pool release and LEV-22's green pulse; both kept) and `StyleGuideTests.cs` (both sides added tests; both kept). The PlayMode suite passed **234 of 234** on the first compile of the merged code, and again on r21.

**Frame rate (r20, second run, 1080p):**

| Scenario | Avg fps | 1 % low | Worst frame |
|---|---|---|---|
| Day, store interior | 269 | 189 | 23.6 ms |
| Night, store interior | 260 | 184 | 6.0 ms |
| Night + mist | 192 | 155 | 6.8 ms |
| Night + mist, post OFF | 197 | 157 | 8.2 ms |
| Stress (30 enemies + 6 fires at once) | 169 | 134 | 439 ms |

- The day row's worst frame dropped from about 100 ms to 24 ms, thanks to pre-warming.
- The first r20 run showed a one-off 2.6 s stall in the stress row. It didn't repeat.
- The stress row still has one hitch of about 440 ms when 36 objects appear in a single frame. Spawning itself is only about 70 ms, so the rest is probably first-use cost, such as GPU pipeline creation for the new materials. Real play spawns one enemy every 0.25-0.35 s. Owner if it matters: Tech Director, with a shader warm-up at load.

**Builds:** `StyleGuideReview r20` (merge build, frame rate) and `StyleGuideReview r21` (final, with the refined menu sign). The captures in `Revision/Captures/` and the Final screenshots are from r21.

## 10. Shader warm-up at load (stress hitch, build r23)

**What changed.**
- `ShaderWarmup` runs each time a world is built (huddle, work day, LAN join). For about 1 s it draws a speck-sized copy, in front of the camera, of everything that first appears at night: every enemy sprite and mesh material (copied renderers; the prefabs are never instantiated, so nothing joins gameplay), the white hit-flash material, the fire (scorch decal, flames, embers) and the shock impact and muzzle flash. Then it removes them. This builds their GPU pipelines during the huddle, not during the first horde. Test: `WorldLoadWarmsUpTheNightsShadersWithoutTouchingGameplay`.
- The stress measurement now keeps the crew alive. Before, 30 zombies and 6 fires could kill the crew mid-window, and the Game Over screen and world restart were measured as a stress frame.
- The frame-rate report now notes, for each scenario, when the worst frame happened, how many GC collections ran, and whether the game left Playing.

**Result.**
- The first fire now costs **1.4 ms** (was 23 ms).
- In the clean r23 run the stress row's worst frame is **9.1 ms** (was 439-472 ms), at 160 fps with a 127 fps 1 % low ([run b](Revision/Perf_r23b.md)).

**Still open.** An intermittent multi-second stall in the stress row:
- 2.5-3.4 s, seen in about 1 of 2 runs (r20 run a, r22 run b, r23 run a at 5.6 s into the window; [run a](Revision/Perf_r23a.md)).
- Ruled out:
  - shader first use: the warm-up is in place and the clean run has no hitch;
  - Game Over: the game stayed in Playing;
  - GC: no burst of collections;
  - store damage: timed at 6-14 ms per damage state plus about 2 ms remesh.
- Next diagnostic: Unity's frame timing stats (main thread vs render thread vs GPU) on the stalled frame, or a profiler capture from a development build.

### Stall investigation (build r24)

**Instrumentation.**
- `FrameStallProbe`, review-only, created only by the `-ccStylePerf` run, splits every main-thread frame into physics/FixedUpdate, the physics simulation before Update, scripts (Update to LateUpdate), rendering, and "other" (OnGUI, GPU/present wait, GC, OS).
- On any frame over 200 ms it records that breakdown, Unity's frame timings (main thread, render thread, GPU), GC collections, log messages, and the live enemies, fires, loot and projectiles. The records are written into the frame-rate report.
- Test `FrameStallProbeRecordsWhereAStalledFrameSpentItsTime` forces a 260 ms stall and checks that it is recorded under scripts.
- Frame Timing Stats is now on in Player Settings, so the probe gets GPU and render-thread times.

**Result: the stall did not reproduce.**
- **8 of 8 instrumented runs were clean:** stress worst frame 8.1-11.0 ms, 163-177 fps, and no frame over 200 ms anywhere from the first window on. Examples: [run 1](Revision/Perf_r24_run1.md), [run 8](Revision/Perf_r24_run8.md).
- **Not a Game Over restart.** A full world rebuild takes about 300 ms in the editor, and the Game Over to restart sequence never had a frame over 15 ms. So the r20 and r22 stalls weren't restarts, even though those runs didn't keep the crew alive.
- **Nothing in Windows.** The Windows System log has no driver, power or hardware events around any of the three stalled runs.
- **The one stall with the crew alive was a noisy run throughout.** r23 run A also had a 142 ms worst frame in the day scene, where every other run sits around 24 ms. That points to something outside the game on that machine at that moment, such as background I/O or scanning after a fresh build, or another process.

**Status.** Not reproducible in the current build. The probe stays in the frame-rate run, so if the stall appears again its report will show which phase it was in.

**Also fixed.** `MistGivesTheDepthTextureBackWhenItEnds` was flaky. Nightfall opens with 1-2 random events, and when one was the mist, the test read the camera's depth setting after the mist had already changed it. The test now ends any running mist before it reads the starting value.
