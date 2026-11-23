# Style Guide Evaluation Report: Re-check (LEV-18, PDF items 4-5, second pass)

**Evaluator:** Style Guide Evaluator Agent. **Build:** `main` at 1c13b04d (code in 7a42bd17), player build `Builds/StyleGuideReview r18`. **Against:** [`StyleGuideEvaluationReport.md`](StyleGuideEvaluationReport.md) (LEV-8, r16) and [`StyleGuideRevisionLog.md`](StyleGuideRevisionLog.md) (LEV-9). **For:** Style Guide Revisor Agent, copied to the Game Director, the Lead Artist and the Orchestrator.

**Evidence used.** I couldn't run Unity or Edge. I looked at all 14 r18 captures in `Revision/Captures/` myself and compared each with its r16 pair in `Evaluation/Captures/` and with `Reference/Mockup_TheMist.png`. I took the frame rates from `Revision/Perf_r17.md` and `Perf_r18.md`, and the test result (222 of 222 PlayMode, 33 StyleGuideTests) from the revision log. I read the code changed in 7a42bd17: `GameHUD.cs`, `Health.cs`, `Projectile.cs`, `TrailFollow.cs`, `MistVolume.cs`, `NeonSign.cs`, `StyleGuideCapture.cs`, `StyleGuidePerf.cs` and `EventDirector.cs`. File references are relative to `trunk/Assets/ClosingCrew/`.

The three `Captures/Final_*.png` images are the same files as the captures `07_NightMist`, `05c_FireAndShock` and `05_Night` (same byte sizes), so I judged them as part of those captures.

SCORE scale (same as LEV-8): for results, 10 means it fully meets the brief. For defects, 10 is the worst. For improvements, 10 is the biggest expected impact.

## 1. Summary

**Overall SCORE: 8.0 / 10 (r16: 6.5). Verdict: APPROVE for the Studio Director.**

**REASON.** All six Majors from LEV-8 are closed on the evidence, not just on the log's wording:
- **The mist now reads.** Compare `07` with `05d` (the same night with no mist). There is a cold haze away from the lamps, and a clearer, softly rimmed area around the player.
- **The night has its warm/cold contrast.** The store floor is warm and the mist outside is cold (`05_Night` vs `07`).
- **The LAN fixes are correct.** Hit feedback goes through `Health.FeelHit` from both paths, and the bolt burst plays on clients from `Projectile.OnDestroy`.
- **The HUD no longer collides in play.** The log is framed toasts, world labels are culled against panels and each other, and the name tag sits below the ribbon.
- **Every event gets its own line.** This holds for every case real play can reach (1-3 events).

No Critical or Major defect is open, so the brief's approval rule is met.

**What's left is Minor.** Three things should be fixed before the package goes to the Studio Director. They're cheap and they're what the Studio Director will see first:
1. **New defect N1: `Final_1_MistReveal` shows a game state play can't reach.** The capture script forces four events (five in `08`), so the ribbon prints 12-13 px lines, below the revision's own 14 px floor. In `08` the top line ("GROCERY WAR") is cut by the ribbon's edge.
2. **D7 is still open.** The neon sign is still hidden behind the Sales Goal panel in `05b` and `05d`.
3. **New defect N2: the flavour line orphans its last word** ("store...", "groceries...") in `05`, `05b`, `05c`, `05d`, `07` and `08`.

## 2. Defects from LEV-8: open or closed

| # | LEV-8 severity | Now | Status | SCORE | REASON |
|---|---|---|---|---|---|
| 1 | Major | Minor (residual) | **Closed** as Major | 3 | `07` vs `05d`: the mist is now a visible blue-grey haze across the lot, not dark grey on black. `06` (1.2 s) is visibly thinner than `07` (6.2 s), so the 3 s fade can be seen. The reveal reads as a clearer area with a faint bright rim around the player. LEV-10 finding 2 is closed. **Residuals:** (a) both mist captures stand the player beside a street light, so the reveal circle and the lamp pool overlap and the circle reads softer than it would in the open. Re-capture once away from lamps. (b) The mist is cold blue, while the mockup's is a neutral, slightly warm grey. That fits the warm/cold contrast brief n asks for, so I don't count it as a defect. |
| 2 | Major | - | **Closed** | 0 | `Health.cs`: `FeelHit` runs from `TakeDamage` (host) and from `SetReplicated` when `lost > 0` (client), gated to crew on local slots. Covered by `LanClientFeelsItsOwnCrewMembersHits`. Small note: damage and healing inside one snapshot cancel each other out, so a hit can go unfelt. That's acceptable. |
| 3 | Major | - | **Closed** | 0 | `Projectile.OnDestroy` plays `Vfx.ShockImpact` when `!Net.Simulates` and the world root is still alive. `TrailFollow` lets the spark trail fade instead of popping. The host bursts on both hit and fizzle (`Projectile.cs` Update), so clients and host match. Covered by `LanClientSeesTheShockBoltBurstWhenTheHostDespawnsIt`. See N4 for one edge case at world teardown. |
| 4 | Major | Minor (residual) | **Closed** as Major | 3 | `04`-`09`: nothing in the HUD overlaps or clips in a reachable game state. The log is a stack of framed toasts. World labels skip HUD rects (`GameHUD.WorldLabel`, `Blocked`) and each other (`OverlapsPlacedLabel`). The name tag sits below the ribbon (`07`: tag at y 298, ribbon ends at 286). Game Over is clean (`09`). LEV-10 finding 8 is closed. **Residuals:** (a) In `03_Huddle` the name tag "Bob Shazbot" still ghosts through the huddle panel, because `DrawHuddle` never calls `Block(panel)` (`GameHUD.cs:520`). (b) Grey world labels ("Unload box into Deli & Drinks", "Stray cart [E]") have low contrast on the day floor and the aisle tops (`04`, `04b`). (c) Banner text at 4+ lines: see N1. |
| 5 | Major | - | **Closed** | 1 | `05d`: three events, three readable lines (about 18 px). `BannerLines` is cached by the active-events hash. Real play reaches at most 3 events: `StartNight` fires 1-2 and the escalation at 120 s adds 1 (`EventDirector.cs:38-55`). Covered by `EventBannerShowsEveryRunningEventOnItsOwnLine`. The 4- and 5-line ribbons in `06`-`08` exist only because the capture script forces events (N1). |
| 6 | Major | **Minor** | **Closed** as Major, open as Minor | 4 | **Night (the core of brief n): fixed.** `05_Night` and `05c` read as a warm brown store, against the cold mist in `07`. That's the mockup's main contrast. Covered by `NightStoreLightsAreWarmPools`. It's still less than the mockup, though. The warmth spreads evenly over the floor, without distinct pools under each fixture, and the interior is much darker than the mockup's bright checker floor. **Day lot (`04c`): not fixed.** It's as dark as r16 and still reads like dusk. **Ruling: drop D6 to Minor.** Brief n's mood is the mockup's night scene, and that now works. The day lot is a readability problem with a narrow, asset-side fix (the asphalt tile's value) and a named owner (the Map Generation Agent). It doesn't change the look of the night the brief is about. It does keep item o (paint jobs) from being seen by day, so it stays tracked, not waived. |
| 7 | Minor | Minor | **Open** (font part closed) | 3 | Font: the sign's sub-line and the world labels are PT Serif Bold now (`05b`: "SPIRITS · BEER"). Framing: still failing. In `05b` and `05d` the sign is behind the Sales Goal panel, with only "N" and "PIRITS · BEER" visible. Item g.i is still unproven in the r18 captures, and `05b` and `05d` are near-duplicate shots. Fix: offset the capture camera so the whole sign is at screen centre-top, clear of the panels. |
| 8 | Minor | - | **Closed** | 0 | `09`: "YOU LOSE" is in Bloody at 52 px, the panel fits its text, and no ribbon, tags or log show. A faint ghost of the character shows behind the headline. That's part of the 78 % red overlay, not a defect. |
| 9 | Minor | - | **Closed** (test) | 1 | Re-modelled per LEV-17, covered by `MapsParkTheNewCarModels`. Visually it's only partly verified. The red car at the bottom right of `05b` and `05d` has the low fastback roof, but it's at night and at the frame edge. No r18 capture shows the sedan by day (see deferral 15). |
| 10 | Minor | - | **Closed** (test) | 1 | Covered by `BurningVodkaLeavesAFlatScorchDecalNotACylinder`. In `05c` no cylinder cuts through the shelf. The decal itself sits under the flames, so it isn't visible yet. |
| 11 | Minor | Minor | **Open, deferred** (agree) | 3 | The banner cache is done. Pooling is deferred to the Tech Director. See deferrals and section 5. |
| 12 | Minor | - | **Closed**, but see N2 | 1 | The size no longer jumps (28 px fixed, two-line wrap), but the wrap creates one-word orphans (N2). |
| 13 | Minor | - | **Closed** | 0 | The dial shows the phase name and that phase's time left (`DAY 0:49`, `NIGHT 1:49`, `CLOSING 0:54`). Covered by `DialCountsDownTheCurrentPhase`. By day it differs from "Survive to close" (0:49 vs 2:49 in `04c`), but now it's labelled, so it no longer reads as one clock disagreeing with another. |
| 14 | Minor | - | **Closed** | 0 | `MistVolume` saves `requiresDepthOption` and restores it in `OnDestroy`, with a null check on the camera. Covered by `MistGivesTheDepthTextureBackWhenItEnds`. |
| 15 | Minor | - | **Closed** | 0 | `NeonSign`: the tube is an additive HDR glow material (2.6) shaped by the font atlas, and it flickers through `_Intensity`, not `TextMesh.color`. It also re-binds the font texture when the atlas rebuilds. Covered by `NeonLettersAreHdrSoTheyBloom`. In `05b` the visible "N" blooms. |

**Count:** Majors open: **0** of 6. Minors open: D6 (day lot), D7 (sign framing), D11 (pooling, deferred). The other 10 are closed: D1-D5 and D6 at Major level, plus D8, D9, D10, D12, D13, D14 and D15.

**Earlier gates.** I agree with the log. LEV-10 findings 2 and 8 are closed. Finding 11 (faint shadows) is closed: the hatched contact shadows show under the customers in `04b`. LEV-11 finding 2 (5-sheet overdraw) stays open by choice. Its measured cost is now about 0.3 ms, but it still hasn't been measured on low-end hardware.

## 3. New defects

| # | Severity | Evidence | SCORE | REASON | Suggested fix |
|---|---|---|---|---|---|
| N1 | Minor (fix before the package) | `06`, `07` = `Final_1_MistReveal` (4 lines), `08` (5 lines); `StyleGuideCapture.cs:91-99`; `GameHUD.cs:686-690` | 4 | The capture script triggers three events, then the mist on top (4). In `08` the 120 s escalation adds Alien Invasion (5). Play can't reach that: the maximum is 3. In this state the ribbon's "many" layout gives 13 px lines at 4 rows and 12 px at 5. That's below the 14 px floor the revision set for labels (rule u). At 5 rows the 12 px line is taller than its 14 px row, so "GROCERY WAR" is cut by the ribbon's top edge. The approval package's hero shot shows tiny, cramped type that the player never sees. | In the capture script, keep at most 3 events: for `06`/`07`, trigger the mist as one of the three, or clear one event first. Suppress the escalation in capture mode. Re-capture `06`, `07`, `08` and `Final_1`. To be safe in the HUD, enforce `size >= 14` and, past 3 rows, lay the lines out in two columns instead of shrinking. |
| N2 | Minor | `05`, `05b`, `05c`, `05d`, `07` ("store..."), `08` ("groceries..."); `GameHUD.cs:848` | 3 | The flavour line (D12) is now 28 px italic in an 800 px box. Most lines wrap with only the last word on line 2, which looks broken. At 28 px it's also the biggest text on screen after the titles, and with no backing it runs over sprites (the customer in `05_Night`, the lamp post in `05d`). The mockup line is a single line at body size. | Balance the wrap: break at the space nearest the middle when the line doesn't fit, or drop to 24 px so most lines fit on one. Optionally add a soft dark backing behind it. |
| N3 | Minor | `Revision/Perf_r17.md` and `Perf_r18.md`; `StyleGuidePerf.cs:45-67`; `EventDirector.cs:38-44` | 3 | The perf runs aren't comparable between builds. `StartNight` fires 1-2 **random** events, such as zombie and protester hordes spawning every 0.25-0.35 s, an alien ship or a tornado. Those spawns land inside the night windows, and the set differs from run to run. That explains the noise: worst frames of 416 ms (r17, post OFF) and 447 ms (r18, stress) fall in different rows. In r17 the stress row is even faster than mist alone (234 vs 178 fps). The stress spawn itself happens before its window opens. | In perf mode, seed `Random` and suppress the random opening events, or force a fixed event set. Run each build 3 times and report the median. Log the frame index of the worst frame. |
| N4 | Minor (watch) | `Projectile.cs:17-24` | 2 | On a LAN client, when the whole world root is destroyed (end of day, back to the menu), each bolt's `OnDestroy` runs while its parent is being destroyed. `parent.gameObject.activeInHierarchy` is usually still true at that point, so `Vfx.ShockImpact` may build a burst under a parent that's being destroyed. Worst case: a stray burst GameObject, or a "parent is being destroyed" warning. The new test doesn't cover it. | Add a static `GameManager.TearingDown` flag (set before the world root is destroyed) and check it, or spawn the burst under the scene root rather than the bolt's parent. Add a test that ends the day with a bolt in flight on a client. |

**No regressions at Major level.** I checked the brief's list:
- **Mist brightness:** now brighter, but not washed out. The lot's texture still shows through, and the lamp pools still stand out (`07`).
- **Night grade:** warmer and less blue. Interiors are a little muddy (maroon-brown), but readable. The closing red cast still works (`08`).
- **Flavour line wrapping:** regressed (N2).
- **Toast placement:** fine. Toasts stack up from above the player card, fade after 6 s and are registered as blockers, so world labels avoid them. With 4 toasts (`05d`) they cover the lower left of the play field, which is acceptable.
- **Post cost:** went from about 0 to 0.3-0.6 ms. That's inside the noise in N3, and inside budget.

## 4. Deferrals

| Item | Owner (log) | View | SCORE (impact if done) | REASON |
|---|---|---|---|---|
| I4 white damage flash | Juice Artist | **Agree** | 6 | The reason is technically right: `SpriteRenderer.color` multiplies, so it can only darken. A white flash needs an additive term in the shared sprite shader, and a shared-shader change needs the Lead Artist's StyleVerdict. Ask the Juice Artist to keep it allocation-free (MaterialPropertyBlock), as the LEV-8 report proposed. |
| I9 main menu backdrop and tracked button caps | Studio Director | **Partly agree** | 5 | The misty store silhouette is a design and UI/UX call, so it belongs to the Studio Director. The tracked small caps on button labels are different: that's compliance with the existing style rule (item a), not a new design decision. That part should stay with the Revisor as a small follow-up. `UiSkin.Tracked` already exists. |
| I10 green and gold pulses | Juice Artist | **Agree** | 4 | `PostFx.Hit` already takes any tint. It's pure wiring with no style risk. |
| I11 hit-stop (local, visual) | Juice Artist | **Agree** | 4 | It needs a per-actor animation freeze in both rigs. Keep the LEV-8 constraint: no `Time.timeScale`, because of LAN. |
| I12 / D11 pooling and pre-warm | Tech Director (with the Revisor) | **Agree**, with an order | 4 | Pooling touches the LAN spawn path, so the Tech Director should own it. But N3 has to come first. Until the perf runs are deterministic, no before/after number for pooling means anything. Also add shader warm-up at load: the day row's first-window worst frame (96-101 ms in both runs) looks like a warm-up hitch. |
| I13 asphalt reflection | Map Generation Agent | **Agree** | 3 | It belongs with the asphalt tile change (D6, day lot), because the same tile drives both. Do them in one atlas pass. |
| I15 rest of the capture set | "Next capture pass" | **Agree, but name an owner and widen it** | 4 | Owner: the Revisor, in its next capture pass. Besides 2-4 crew, a long name and a prop close-up, it should add: the sign fully framed (D7), the sedan by day (D9), the scorch decal after the fire (D10), a mist shot away from lamps (D1), and the N1 re-captures. |
| Low-end hardware measurement | Studio Director | **Agree** | 3 | No low-end PC is available to the agents. The 5-sheet mist (LEV-11 finding 2) is the main risk. If an integrated-GPU test drops below 60 fps, the 3-sheet fallback is ready to apply. |

## 5. Performance

**SCORE: 8 / 10. Pass, inside the brief's budget.**

**REASON.** The brief (item 9) asks for efficient effects with no heavy frame-rate hit.
- **Mist scene:** 190 → 180 fps average, 148 → 142 fps 1 % low, about +0.31 ms. That's 3x the 60 fps floor, and well under 1 ms for a change that makes the signature effect visible at all.
- **Post-processing:** about 0.6 ms in r18 (180 on, 202 off) but about 0.3 ms in r17 (178 vs 187). The true cost is about 0.3-0.6 ms, which is cheap either way.
- **Night store:** faster (186 → 262 fps), because the ceiling lights' range is shorter.
- **Stress row:** the r16-to-r18 change (202 → 158 fps, +1.4 ms) and the worst-frame swing (84 ms vs 447 ms) are noise, not a Style Guide cost. The random night events behind it are explained in N3. A 400+ ms freeze still shows up in some window in every run (r16 465 ms, r17 417 ms, r18 447 ms). It's existing behaviour that the revision didn't introduce, and it's tracked under D11/N3. It isn't a reason to hold approval, but it should be fixed before any public build.

| Scenario | r16 avg / 1 % low | r18 avg / 1 % low | Change | Verdict |
|---|---|---|---|---|
| Night + mist (requested night event with mist) | 190 / 148 | 180 / 142 | +0.31 ms | Pass |
| Night + mist, post OFF | 191 / 142 | 202 / 155 | -0.29 ms | Baseline |
| Stress | 202 / 131 | 158 / 115 | +1.38 ms | Noisy (N3) |

## 6. Items that changed since LEV-8

Only the rows whose result changed are listed. All other a-w rows stand as in LEV-8.

| Item | LEV-8 | Now | SCORE | REASON |
|---|---|---|---|---|
| c Game Over in Bloody | Pass (weak) 7 | Pass | 9 | Headline and reason line are both Bloody, with nothing showing through (`09`). |
| d PT Serif elsewhere | Partial 7 | Pass | 9 | World TextMesh text is PT Serif Bold. |
| g Map textures | Pass 7 | Pass | 8 | The day floor is calm and muted (`04`). The day asphalt is still too dark (D6). |
| g.i Neon sign | Partial 6 | Partial | 6 | HDR letters bloom, but no capture shows the whole sign (D7). |
| h Banner, one line per event | Partial 6 | Pass | 8 | 1-3 lines in play (`05d`). The 4+ line capture state is N1. |
| k Mist fades over 3 s | Partial 6 | Pass | 8 | The fade is visible between `06` and `07`. |
| l 10 ft reveal, soft edge | Fail 4 | Pass | 7 | The reveal shows with a soft rim. It's subtle next to a lamp (D1 residual). |
| n Lighting mood | Partial 6 | Pass (night) | 7 | Warm store against cold mist. The day lot is still dark (D6, Minor). |
| p Shock rifle particles | Pass 8 | Pass | 9 | Clients see the burst, with a muzzle flash added. |
| q Vodka fire | Pass 8 | Pass | 9 | A flat scorch decal replaces the cylinder. |
| r All UI updated | Partial 7 | Pass | 8 | The log is framed and labels are culled. Huddle ghosting remains (D4 residual). |
| t Shadows | Partial 6 | Pass | 8 | Hatched contact shadows with a slight offset away from the light (`04b`). |
| u No text cut off | Partial 5 | Pass (in play) | 7 | Clean in reachable states. The capture state in N1 clips at 5 lines. |
| v Juice | Partial 7 | Pass | 8 | LAN pulse and shake, muzzle flash, low-health and closing breath, HDR neon. |
| w Self-found fixes | Partial 6 | Pass (weak) | 7 | The log lists four self-found issues, but N1 shipped in the hero shot unnoticed. |

## 7. Approval and handoff

- **Verdict: APPROVE for the Studio Director.** There's no open Critical or Major defect.
- **Before the package is handed over (recommended, not a gate):** fix N1 (capture script plus re-capture of `06`, `07`, `08` and `Final_1`) and the D7 framing, and ideally N2. They're all small. The Studio Director's call on whether to wait for them stands.
- **Tracked Minors with owners:**
  - D6 day lot and I13: Map Generation Agent.
  - D11/I12 and N3: Tech Director, with the Revisor.
  - D7, N1, N2, N4, the D4 residuals and I15: Revisor.
  - I4, I10, I11: Juice Artist.
  - I9 backdrop and the low-end measurement: Studio Director.
