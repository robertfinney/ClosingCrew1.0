# Style Guide Evaluation Report (LEV-8, PDF items 4-5)

**Evaluator:** Style Guide Evaluator Agent. **Build:** `main` at d84927b2 (player build r16). **For:** Style Guide Revisor Agent (LEV-9), copied to the Game Director, the Lead Artist and the Orchestrator.

**Evidence used.** I couldn't run Unity or Edge. I looked at all 13 captures in `Evaluation/Captures/` myself and compared them with `Reference/Mockup_TheMist.png`, the three car references and the earlier batch captures. I took the frame-rate table and test results from `Evaluation/EvaluationEvidence.md` (212 of 212 PlayMode tests pass, run on the Studio Director's PC). I read the Style Guide code at d84927b2 and decoded the brief's text from `Style Guide Agent.pdf`. File references are relative to `trunk/Assets/ClosingCrew/`.

SCORE scale: for results, 10 means fully meets the brief. For defects, 10 is the worst. For improvements, 10 is the biggest expected impact.

## 1. Summary

**Overall SCORE: 6.5 / 10. Verdict: REVISE FIRST, not ready for the Studio Director.**

**REASON.** The UI layer is strong and close to the mockup: the gold-framed panels, the ribbon, the dial, the fonts, the hotbar and the checklist (`04_DayHud`, `07_NightMist`). The fire and shock-rifle effects read well (`05c_FireAndShock`). The post stack costs nothing measurable.

The atmosphere, though, is the heart of the mockup, and it falls short:
- The mist barely shows in r16. `07_NightMist` and `06_MistFadingIn` look almost the same as `05_Night`, and the fog-of-war circle can't be seen.
- Compared with `Batch3_07_LitMist`, the Batch 4 colour grade has made the mist worse.
- The night store reads cold navy instead of a warm interior against cold fog.
- Text and labels still overlap each other.
- Two LAN bugs mean clients miss visible effects: hit pulse and screen shake, and the shock-bolt impact.

That leaves six open Major defects. The brief's approval rule (no open Critical or Major) isn't met.

## 2. Items table

| Item | Requirement (brief) | Result | SCORE | REASON |
|---|---|---|---|---|
| a | All buttons use the mockup button art | Pass | 8 | Gold double rule, diamond studs and tones on every screen (`01_MainMenu`, `02_Roster`, `03_Huddle`). Menu labels are bold PT Serif with normal spacing, not the wide-tracked small caps in the rules. |
| a.i | Any width/height, colour variants | Pass | 9 | 9-sliced and drawn in code (`UiSkin.cs`), with six tones. The captures show 260-520 px wide buttons in gold, red and blood. Covered by the test `ButtonSetsAreNineSlicedForAnySize`. |
| a.ii | Two sets: menu and HUD | Pass | 9 | The menu set has a double rule. The HUD set has a single rule, studs and key hints (`W`, `A`, `1`-`3` in `04_DayHud`). |
| b | Title font Kingsthings Serifique | Pass | 9 | "CLOSING CREW" in `01_MainMenu` is in Kingthings over a red glow. |
| c | Game Over text in Bloody | Pass (weak) | 7 | The "GAME OVER" headline is in Bloody (`09_GameOver`). The "YOU LOSE" line under it is PT Serif Bold (`GameHUD.cs:546`). The ribbon and the "Shazbot" name tag show through the headline. |
| d | All other UI text and tooltips in PT Serif | Partial | 7 | All IMGUI and uGUI text is PT Serif. World text built by `MapGenerator.Text` (`MapGenerator.cs:151-166`, e.g. the sign's "WINE · SPIRITS · BEER", line 496) uses the default sans font (`Batch3_04b_Customers`). |
| e | Customers: random humans, friendly and clean | Pass | 8 | `04b_Customers` shows varied hair, skin, beards and clean tees and hoodies, and they read as harmless. The palette (teal, grey, navy, maroon) is more muted than the "bright, clean" shirts in the log. |
| e.i | Customers animate by facing/moving direction | Pass | 8 | Walking poses face the way they move (`04b_Customers`). Covered by a test. The look comes from two replicated bytes (`NetEntities.cs:308`). |
| f | Detailed textures on 3D objects | Pass | 7 | Atlas tiles on boxes, carts and pallets (`PropsUseDetailedAtlasTiles`). No r16 capture shows a prop close up, so the visual result is unchecked here. |
| g | Detailed map textures | Pass | 7 | 2x atlas with real detail, e.g. the asphalt pattern in `05b`. The day checkerboard floor is loud and high-contrast (`04_DayHud`) and competes with the sprites. The mockup floor is muted. |
| g.i | 'Shop N Drop' in red neon, title font | Partial | 6 | Done and good-looking in `Batch3_04b_Customers`. It isn't visible in **any** r16 capture: `05b_StoreFrontNight` frames the car lot, not the sign. The sub-line font is off-style (see d). |
| h | Top-centre banner, one line per event, text resizes, banner fixed size | Partial | 6 | The ribbon matches the mockup. But `GameHUD.cs:625-628` shows at most two lines, so a third event becomes "+2 MORE" and its name is hidden (`08_Closing`). The brief wants each event as its own line. At most 3 events can run at once (`EventDirector.cs:42,50-54`), so all of them fit. |
| i | Quoted, unique, narrative event lines | Pass | 8 | Each event has its own line, and the mist line is the brief's wording (`06`). Long lines shrink to fit 740 px (`GameHUD.cs:748`), so the type size jumps between events (`06` vs `07`). |
| j | Circular time-of-day dial as in the mockup | Pass | 8 | Gold rim, phase-tinted face, sun, moon and a gold hand. The dial counts the whole work day (2:50) while the checklist shows "Survive to close: 1:50" (`07`): two timers 1:00 apart on screen. |
| k | Mist fades in smoothly over 3 s | Partial | 6 | The code is right: smoothstep over 3 s (`MistVolume.cs:90-99`), with a test. Visually the mist is so faint that `06_MistFadingIn` (1.2 s) can't be told from `07` or `05_Night`. |
| l | Local 10 ft fog-of-war reveal with soft edges | Fail (visual) | 4 | The maths is right: 3.048 m, ±0.9 m soft edge, local slots only (`MistVolume.cs:20-21,106-111`; shader `:99-108`). In `07_NightMist` no circle can be seen. LEV-10 finding 2 is still open. |
| m | Lights work at night and are light sources | Pass | 9 | Sodium pools on the asphalt (`07`, `05b`), point lights on fire and bolts (`05c`), and failing lamps stutter. |
| n | Lighting matches the mockup mood | Partial | 6 | Closing's red cast is right (`08`). But the night store is cold navy blue with no warm pools (`05_Night`, `05c`), and the day car lot reads like night (`04c_CarLotDay`). The mockup is a warm store against cold fog. |
| o | Car models and paint jobs from the references | Partial | 6 | Four models. The SUV (tan cap) and the black van with red stripes read. The red sedan is a flat box that reads as a pickup, not the swoopy sedan in the reference. The dark day lot hides the paint (`04c`). |
| p | Green electrical particles for the shock rifle | Pass | 8 | Orb, arcs, sparks and a green light (`05c`). LAN clients never see the impact burst (Defect 3). |
| q | Animated 2D fire sprites for vodka | Pass | 8 | Inked flipbook flames and embers (`05c`). The spill is a flat 3D cylinder that cuts across the shelf (`Firebomb.cs:105`). |
| r | All UI elements and buttons updated | Partial | 7 | Every screen is restyled. The left-hand event log is still unframed white text in every HUD capture (LEV-10 finding 8 is still open). World labels are plain grey or red. Roster and huddle titles aren't letter-spaced. |
| s | Work-day HUD matches the mockup composition | Pass | 8 | Every block sits where the mockup has it (`07` vs the mockup). The bottom-right crew panel only appears with 2+ crew and isn't in any capture. |
| t | All characters, enemies and customers cast shadows | Partial | 6 | Contact blobs exist and work (`BlobShadow.cs`). They show on asphalt (`07`) but hardly show on the day checkerboard (`04b`). No ink-hatched slab style as in the art direction. |
| u | No text cut off in any field | Partial | 5 | Fitting works, but text collides: world labels over the event log (`06`: "Register" over "EVENT: Zombie outbreak!"; `05b`). The log is clipped by the Game Over panel ("clean the ba", `09`). Labels ghost through panels (checklist in `04b`, huddle in `03`). The name tag sits on the ribbon (`06-08`). "0 boxes, 0 cardboard" shrinks to about 11 px. "+N MORE" hides event names. |
| v | Juice: post, lighting, shaders, VFX | Partial | 7 | Post runs in builds: grade, half-res bloom, grain, vignette, mood blends and failing lamps. The grade washed out the mist, and LAN clients get no hit pulse or shake (Defect 2). |
| w | Generation Agent finds and fixes violations itself | Partial | 6 | The log lists self-found fixes for each batch. The Lead Artist still found 5 Majors in batches 1-2, and after batch 4 the mist regression and the missing sign capture went unnoticed. |
| 9 | Efficient, no heavy frame-rate hit | Pass | 8 | Post and mist cost about 0 fps (see section 5). There's a 465 ms spawn hitch in the stress row, and nothing was measured on a low-end PC. |

## 3. Defects

| # | Severity | Evidence | SCORE | REASON | Suggested fix |
|---|---|---|---|---|---|
| 1 | **Major** | `07_NightMist`, `06_MistFadingIn` vs `Batch3_07_LitMist`. `ClosingCrewMist.shader:123,135-136`; `PostFxProfileFactory.cs:157-166` | 8 | The mist is the brief's signature effect (k, l, n). It is lit only by ambient light (about 0.09 at night, `GameManager.cs:1001`) plus nearby lamps, so away from lamps it is dark grey on near-black. The mist grade (contrast -6, saturation -12) then flattens it further. As a result the fade and the reveal can't be seen. | Add the main (moon) light and a scatter floor (`_MistFloor` about 0.12) to the mist colour. Raise sheet alpha slightly. Add a faint brighter rim at the reveal edge so the circle reads. Keep the mist grade's contrast at no less than -2. Re-capture `06` and `07` away from lamps. |
| 2 | **Major** | `Gameplay/Health.cs:57-63` vs `:78-90` | 7 | The hit pulse and screen shake only fire in `TakeDamage`, which runs on the host. A LAN client's own crew member takes damage through `SetReplicated`, which never pulses. So clients never feel hits, and the host sees the effects only for host-local slots. | In `SetReplicated`, when `lost > 0`, `team == Crew` and `Net.IsLocalSlot(slot)`, call the same `PostFx.Hit` and `ScreenShake.Add`. Add a LAN test. |
| 3 | **Major** | `Gameplay/Projectile.cs:35,46,53` | 6 | `Vfx.ShockImpact` only runs in the host's `Update`. On clients the bolt just disappears on despawn, and its world-space trail sparks vanish with it. Clients never see the burst and flash the brief calls for (p). | Spawn the impact from `OnDestroy` when `!Net.Simulates` and the world is still alive. Unparent the spark trail with `stopAction = Destroy` so it fades out instead of popping. |
| 4 | **Major** | `06`, `05b`, `03`, `04b`, `09`. `GameHUD.cs` world labels (about lines 920-935) and the log | 6 | Rule u: text fields overlap and clip, which looks broken (details under item u). | Skip world labels whose rect overlaps a HUD panel, the log or the ribbon. Move the log into a framed toast stack that fades after 6 s. Push the local name tag below the ribbon when they overlap. Hide world labels and name tags on Victory and Defeat. Use a 14 px minimum and truncate with an ellipsis. |
| 5 | **Major** | `GameHUD.cs:625-628`; `StyleGuideTests.cs:88-100` | 5 | Brief h says each event gets its own line and the text auto-resizes. The HUD caps at 2 lines. The test proves `FitSize` can fit four lines, but not that the HUD draws them, so it passes while the HUD doesn't comply. | Draw every active event, up to 3 (the possible maximum), as its own shrinking line. Test the HUD's line list. This reverses the Lead Artist's 2-line cap, so flag it to the Studio Director. |
| 6 | **Major** | `05_Night`, `05c`, `04c_CarLotDay`, mockup | 5 | Brief n: the mockup's mood is warm interior light against cold mist. The night store is uniformly cold navy, and the day lot is as dark as night. | Ceiling lights at about 2700 K, small range and visible floor pools, with the night grade's cold split-tone kept out of the highlights. Brighten day sun and ambient outdoors, or confirm that the lot is shadowed by design. |
| 7 | Minor | `05b_StoreFrontNight`; `MapGenerator.cs:151-166,496` | 4 | The neon sign (g.i) is never shown in the r16 evidence, and world text uses a non-PT Serif font (d). | Frame the sign in the capture script, at night and by day. Set world `TextMesh` text to `UiSkin.BodyBoldFont`. |
| 8 | Minor | `09_GameOver`; `GameHUD.cs:532-552` | 4 | "YOU LOSE" isn't in Bloody (c is ambiguous). The HUD and name tag sit under the headline. A 290 px panel holds two lines. | Set the reason line in Bloody at a smaller size. Hide the ribbon and tags. Size the panel to its text. |
| 9 | Minor | `04c_CarLotDay`; `MapProps.cs` sedan | 3 | The sedan's silhouette doesn't match the reference (o). | Slope the hood and windscreen, drop the roof line and add the honeycomb grille face. Show the lot in a brighter capture. |
| 10 | Minor | `05c`; `Firebomb.cs:105` | 3 | The spill is an untextured 3D cylinder that clips through shelves, against the spirit of q. | Use a ground decal quad with a scorch sprite from the VFX sheet, clamped to the floor. |
| 11 | Minor | `Vfx.cs:54-83,104-204`; `GameHUD.cs:624-630` | 3 | Every bolt, impact and fire builds new GameObjects, particle systems and gradients. This feeds spawn hitches (section 5). The banner also builds strings with `Split` on every OnGUI pass. | Pool the bolt, impact and fire prefabs (build once, then reuse). Cache the banner string by the active-event hash. |
| 12 | Minor | `GameHUD.cs:748`; `07` | 3 | The flavour-line size jumps when lines rotate (i). | Fixed size; wrap long lines to two lines. |
| 13 | Minor | `07` (dial 2:50, checklist 1:50) | 2 | Two different countdowns confuse players. | Show the current phase's time left in the dial, or label both. |
| 14 | Minor | `MistVolume.cs:55-59` | 2 | The depth texture is forced on and never reverted, so it costs a depth prepass for the rest of the session. | Restore the previous option in `OnDestroy`. |
| 15 | Minor | `NeonSign.cs:97,115` | 2 | Changing `tube.color` every frame rebuilds the TextMesh mesh every frame. The letters use the font's LDR material, so only the halo blooms, not the tubes. | Flicker through a material colour (HDR, intensity above 1) instead of `TextMesh.color`. |

**Earlier review gates.**
- **LEV-11** (Tech Director):
  - Fixed: 1 (capture hooks are skipped on LAN, `StyleGuideCapture.cs:27`), 3 (`MistVolume.cs:58`), 4 (portrait cache cleared, `GameManager.cs:126`; dial texture destroyed, `UiSkin.cs:475`), 5 (struct key, `UiSkin.cs:567`), 6, 7 (`EventDirector.cs:141-161`), 8, 9 and 10.
  - Open by choice: 2 (5-sheet overdraw).
- **LEV-10** (Lead Artist):
  - Fixed: 3 (sodium pools), 6 (notched banner), 9 (dial, mostly) and 10 (roster).
  - Partial: 1 (the mist is now lit but over-darkened, Defect 1), 4 (now too cold, Defect 6), 5 (Defect 4), 7 (headings are tracked, buttons aren't) and 11 (shadows are faint on light floors).
  - Open: 2 (reveal not visible) and 8 (log unstyled, labels show through panels).

**Test gaps.** No test covers what the client sees for hit pulses or shock impacts. The banner test checks `FitSize`, not the HUD. Mist and reveal tests check the C# copy of the maths (`ClearFactorAt`), not how visible the mist is. One idea is a test that the mist's luminance at night beats the background by a margin, using a 64 px readback.

## 4. Suggested improvements (ranked)

| Rank | Improvement | SCORE (impact) | REASON | Effort | Where |
|---|---|---|---|---|---|
| 1 | Make the mist and its reveal read as in the mockup (Defect 1) | 9 | It's the defining image of the brief and the mockup. Right now it's invisible. | M | `ClosingCrewMist.shader`, `PostFxProfileFactory.For` |
| 2 | Warm interior pools against cold exterior fog (Defect 6) | 8 | The warm/cold contrast is what makes the mockup feel like Darkest Dungeon. It also makes the store read as the safe zone. | M | `MapGenerator` light values, `GameManager.ApplyLighting` |
| 3 | De-clutter the screen: framed toast log, label culling, tag placement (Defect 4) | 7 | It removes the most visible amateur tells, which show in every HUD capture. | M | `GameHUD.cs` |
| 4 | **Juice plan: white damage flash** with a MaterialPropertyBlock (agree) | 6 | Hits currently only squash. A flash makes damage readable on dark floors, with no allocations. | S | `CrewMember`, `Enemy` |
| 5 | Ink-hatched contact shadows (an oval with a hatch texture and a slight offset away from the main light) | 6 | Matches the art direction's "hatched shadow slabs" and fixes the faint blobs on light floors (t). | S | `ClosingCrewBlobShadow.shader` |
| 6 | **Juice plan: muzzle flash** on the shock rifle and guns (agree) | 5 | Firing currently has no frame of light. Cheap if pooled (see 12). | S | weapon fire code, `Vfx` |
| 7 | **Juice plan: low-health vignette** (0.1 below 25 % HP) and **closing alarm breath** (agree) | 5 | It adds tension at no cost, and `PostFx` already supports it. Make sure it runs on LAN clients (Defect 2). | S | `PostFx`, `GameManager` |
| 8 | Calm the day floor: lower the checker contrast and value | 5 | The floor fights the sprites in `04_DayHud`. The mockup's floor is quiet. | S | atlas tile or material tint |
| 9 | Main menu backdrop: a dim, misty store silhouette behind the buttons, plus tracked caps on button labels | 5 | The menu is a flat gradient, the first impression is weak, and the labels break the small-caps rule (a). | M | main menu in `GameHUD`, `UiSkin` |
| 10 | **Juice plan: green and gold pulses** for shock hits, loot and end-of-day cash (agree, weak 0.15) | 4 | Good feedback with no frame-rate cost. | S | `PostFx.Hit` callers |
| 11 | **Juice plan: hit-stop.** Agree only if it is local and visual. Disagree with `Time.timeScale` | 4 | `timeScale` on the host slows the simulation for every LAN player, and on a client it desyncs interpolation. Freeze the hit actor's sprite animation for 50 ms instead. | S | `CrewMember`, `Enemy` animation |
| 12 | Pool VFX and pre-warm enemy rigs (Defect 11) | 4 | It removes spawn hitches as horde size grows. | M | `Vfx.cs`, `Enemy.Spawn` |
| 13 | HDR neon letters, plus a faint red reflection on the asphalt | 4 | The sign is the store's landmark at night, and the bloom currently skips its letters. | S | `NeonSign.cs` |
| 14 | Re-model the sedan from the reference (Defect 9) | 3 | One of three references reads wrong. | M | `MapProps.cs` |
| 15 | Complete the capture set: the sign at night, 2-4 crew (crew panel), a long character name, 3 events at once, a prop close-up | 3 | Brief step 4 requires these checks, and r16 doesn't cover them. | S | `StyleGuideCapture.cs` |

The **light flicker** item in the Juice plan is already partly done (failing lamps, `LightFlicker` on bolts). Extending it to fire lights is cheap; I fold it into item 6.

## 5. Performance

**SCORE: 8 / 10. Pass, with one issue to fix.**

**REASON.** On an RTX 3050 Laptop at 1080p, every scenario averages 186-277 fps, and the 1 % lows are 131 fps or better, far above 60.
- **Mist:** 190 fps, the same as plain night (186). The 5 sheets cost nothing measurable on this GPU.
- **Post-processing:** 190 fps on, 191 off. The post stack costs nothing measurable.
- **Night lights:** going from day (277) to night (186) costs about 1.8 ms per frame. That's the night lights, and it's acceptable.
- **Requested "before and after":** the post-OFF row is the only baseline. There's no measurement from before the Style Guide work.

Two concerns:
1. **The stress row's worst frame is 465 ms.** That's a visible freeze. It comes from spawning 30 enemies and 6 fires in one frame, roughly 13 ms per spawn on average. Real hordes spawn one enemy every 0.25-0.35 s, so play won't freeze for half a second. But a per-spawn cost above 16 ms would drop a frame at each spawn, and the 1 % low falling from 148 to 131 fps hints at that. The day row's 108 ms worst frame looks like a first-frame or shader warm-up hitch. Pooling (improvement 12) and shader warm-up at load are the fixes.
2. **No low-end check.** The 5-sheet mist (LEV-11 finding 2) and the depth prepass (Defect 14) will matter on integrated GPUs. The Revisor should measure the Mobile or low quality tier, or cut it to 3 sheets.

Measure per-spawn cost in milliseconds before and after pooling.

## 6. Revision (LEV-9)

The Revisor's answer to this report, item by item, with before and after frame rates, is in [`StyleGuideRevisionLog.md`](StyleGuideRevisionLog.md) (build r18). All six Majors are marked fixed and are waiting for this Evaluator's re-check. The new look:

![Final 1: the mist and its reveal](Captures/Final_1_MistReveal.png)
![Final 2: fire, shock bolt and a warm store](Captures/Final_2_FireAndShock.png)
![Final 3: the warm store at night](Captures/Final_3_WarmStoreNight.png)
![Final 4: the Shop N Drop neon sign at night](Captures/Final_4_NeonSign.png)
