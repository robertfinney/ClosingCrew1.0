# Juice Pass 2: Evaluation Round 1 (LEV-90)

**Author:** Style Guide Evaluator Agent (role file `Documentation/Agents/29-StyleGuideEvaluatorAgent.md`)
**Build judged:** `main` at `5535fd10`, which has all eight generation tickets merged (LEV-80 to LEV-87). After captures: `Documentation/Pipelines/StyleGuide/Captures/Juice2_After/` (`StyleGuideReview r27`, 23 shots). Before captures: `Juice2_Before/` (r25, same names).
**Measured against:** the 10/10 bars in `Juice2/AestheticsAudit.md` §1, and findings A1-A47 in §2.
**Scope:** report only. No art or code was changed.
**Conventions:** these are the same as in the audit. `S/` = `trunk/Assets/ClosingCrew/Scripts/`, `Sh/` = `trunk/Assets/ClosingCrew/Art/Shaders/Resources/`, `R/` = `trunk/Assets/Settings/`. Every result has a **SCORE (0-10)** and a **REASON**.
- For areas, the SCORE is the area score.
- For findings, the SCORE is the impact still left on the table: 0 means done, 10 means the whole lift is still missing.
- For defects and tickets, the SCORE is the expected lift once fixed.

**How this was judged:**
- All 23 capture pairs were compared side by side.
- The code for every finding was checked at HEAD against the audit's numbers and each hand-off's claims.
- Evidence is a capture name or a `file:line`.
- The PlayMode suite was not re-run: this agent can't run Unity. The Studio Director's result is used: 470 passed, 3 skipped, 2 failed.
  - Both failures are item art: TeriyakiBowl1/2 distinctness, and the `icon_TacticalBodyArmor` colour floor.
  - They are **pending in LEV-89** and are not raised again here.

> **Working-tree note (not on `main`).** `/workspace/ClosingCrew1.0` has an uncommitted change dated 2026-12-06 07:48 UTC:
> - It touches `S/Characters/CharacterLook.cs:298`, `S/Enemies/EnemyLook.cs:636-637` and `Tests/PlayMode/EnemyPipelineTests.cs`.
> - It removes the A45 crew foot ring and the A13 enemy/customer ground marks. The comment reads "the user removed the rings (2026-12-06)".
> - The r27 captures were taken **before** this change, so they still show the rings.
>
> This report treats the removal as the user's design decision. D5 below is therefore "resolved once committed". A13 and A45 are re-scored on that basis, and their bar items are flagged as **design calls** in §4.

---

## 1. Scorecard

| # | Area | Old | **New** | REASON (one line) |
|---|---|---|---|---|
| 1 | Map: lot, store, back room, lights | 6.5 | **7.5** | Lamps now glow, shelves cast night shadows, the lot stain is lighter and shows on 1 cell in 4, and the ink pass is on. But the per-voxel grid still dominates (A8b not done), the night pools don't visibly separate, the back-room floor still repeats a motif on every cell, and lamp cores blow out to white. |
| 2 | Vehicles | 5 | **6.5** | By day this is a big gain (04c, 10): no black slabs, roofs show steps, chrome lines, a voxel freight truck with livery (11). At night (10b) no head or tail light is visible, and the dark box vehicle is still a black slab. |
| 3 | Crew members and customers | 6 | **6.5** | Side-facing crew are wider, idle breathing is stronger, and customer builds vary. In play, shoppers still wear grey, navy and teal (04b, 05b). The hatch stroke is half-clipped by its SVG tile. The ring cue for crew vs customer vs mob was removed by the user, so that bar needs a new answer. |
| 4 | Enemies and bosses | 7 | **7.5** | The airbrushed halos are gone (14, 15 vs Before), the boss zone has an ink rim, and the families have their own death clips. But corpses still pop out (D3), robot sparks are missing, the Titan Lizard keeps soft gradients, and no death frame was captured. |
| 5 | Items, weapons, armor | 7 | **8** | Loot reads at play zoom with no rings carrying it (17, 17b). Weapon ink matches body ink, and the alien gear is consistently green. The bone rim is about 1 px, not 2. The general shadow slabs deviate from the audit. There is no finger overlap. |
| 6 | Visual effects | 5.5 | **6.5** | Shock now has small orbs with a dark-green ink ring (05c), and every weapon class has its own warm muzzle flash in code. But the corpse fade never runs in play (D3), melee feedback can fire on the wrong hit (D4), the melee shake is too small to see, there is no particle accounting on Mobile, and no melee, muzzle or death frame was captured. |
| 7 | Shaders and post-processing | 6.5 | **7.5** | The mist is warm with amber lamp light (07 vs Before), the grain and SSAO were raised, the ink pass is on both tiers, and Mobile has its own tier. But nothing is measured, Mobile ink is about 2 px rather than 1, and the ink pass forces a depth texture on every Mobile frame (D16). |
| 8 | Main-menu art | 6.5 | **8.5** | The backdrop is crisp at 1080p, inked and hatched, the sign reads "Shop N Drop", the tagline is clear, the studs no longer touch, and QUIT is now a quiet grey (01). Still open: "Shop N" is cramped against the sign frame, the menu mist is still cold, the backdrop is bilinear above 1080p, and the moon sits under the roster subtitle. |
| 9 | UI buttons, HUD, panels | 7 | **6.5** | Many items are fixed: the dial plate, the huddle cards, the checklist, the key plates, the frames, the value colours and Game Over (03, 04, 09). But a **Critical regression** came in: the grown ribbon plus the boss bar now cover the player and the boss (D1). Arrow clamping drags arrows into the play area (D2). Some text still sits over art or clips (D9-D11). |

**Overall: 7.2 / 10 (up from 6.3). No area is at 10.**
- **Approval:** not approved. One Critical defect (D1) and six Major defects are open.
- **Biggest lift for round 2:** D1/D2 (HUD layout), then A1/A8b (the per-voxel grid vs object contours), then the night lighting (A2 pools, A10 car lights).

### 1.1 Pass/fail per 10/10 bar item

**PASS** = met and visible in a capture. **PASS (code)** = met in code, with no capture to judge it. **FAIL** = not met. **OPEN** = needs a measurement or capture. **DESIGN** = waiting on a user decision.

**1. Map (7.5)**
| Bar item | Result | Evidence |
|---|---|---|
| Unbroken `#15110C` contour ≈2 px on every shelf, wall, pole and car | **FAIL / OPEN** | The ink pass is on (`S/Rendering/InkEdgeFeature.cs:24`, `R/PC_Renderer.asset`; 2 px at 1080p). But in 04, 05 and 11 the per-voxel tile grid (`Tools/MapArt/generate_textures.py:109`, still opacity 0.8-1.0) is as strong as the contour, so objects don't read as outlined shapes. An ink on/off pair is needed to judge it. |
| Night: ≥3 separate pools with ≥4:1 dark gaps | **FAIL / OPEN** | The code gives range 11.2 m and intensity 22 (`S/Maps/MapGenerator.cs:682`), about 4.9:1 by calculation. In 05_Night the floor still reads as an even wash, with no visible dark gaps between pools. |
| Shelves cast shadows | **PASS** | 05_Night, 05c: long shelf shadows (soft shadows when z < 32, `MapGenerator.cs:529-530`). |
| Every light source has a glowing core | **PASS (with D7)** | Lamp cores in 05, 06, 07, 10b and 14 (`S/Maps/NightGlow.cs`, `LampOn` HDR 2.4/1.7/0.9). They blow out to white discs about 110 px across (D7). |
| No floor motif visibly repeats at ≤2 m | **FAIL** | The lot passes (stain on 1 cell in 4, `MapGenerator.cs:217-228`; 10). The back-room floor still shows the same lip stain on every cell (12_BackRoom), and the checker squares still repeat. |

**2. Vehicles (6.5)**
| Bar item | Result | Evidence |
|---|---|---|
| ≥3 brightness steps plus an ink contour, by day | **PASS** | 04c and 10: the dark paint is `#4A3F38` (`MapGenerator.cs:360`), roofs are ×1.15, with chrome trim. |
| ≥3 brightness steps plus an ink contour, at night | **FAIL** | 10b, 06 and 07: the large dark box vehicle on the right is still a black slab. |
| Head and tail lights glow at night | **FAIL / OPEN** | They are in code (`S/Maps/MapProps.cs:277`, `MapGenerator.cs:401-415`, off on Mobile), but no glow is visible in 10b. Either the capture wasn't taken in play mode, or the glows don't render (D6). |
| Freight truck and box truck in the same voxel style | **PASS** | 11_DeliveryTruck: a voxel trailer with "SHOP N DROP" livery. `S/Gameplay/Truck.cs:29,47` reuses `MapProps.BoxTruck()`. |

**3. Crew members and customers (6.5)**
| Bar item | Result | Evidence |
|---|---|---|
| Contour ≥3 px at ortho 7 | **PASS (code)** | The outer dilation gives about 9.5 units, ≈3.7 px (`Tools/CharacterArt/generate_parts.py:607-611`). The audit asked for 12 units. No ortho-7 capture was refreshed. |
| Hatch lines ≥2 px apart | **FAIL** | The spacing of 9 is right (`generate_parts.py:26`), but the line is centred on the pattern-tile edge (`:603-604`), so half the stroke is clipped (D20). The hatching still reads as grey in 04b. |
| Side view ≥75 % as wide as front | **OPEN** | The parts are 83-88 % (`torso_m_side` 192 px vs 232), and `bodyX` 1 / `shoulderX` 0.45 / `hipX` 0.5 (`S/Characters/CharacterLook.cs:248,271-273`). In play Bob's side view still looks narrow (04, 17). `CharacterLineup` must be re-captured. |
| Crew, customer and mob told apart with no labels | **FAIL / DESIGN** | In play, customers still wear grey, navy and teal (04b, 05b, 05d), even though `S/Actors/Customer.cs:222-225` has the clean light palette (D22). The rings the pass added were removed by the user (working tree), so crew vs mob rests on the shirt alone. |
| Idle bob ≥2 px | **PASS (code)** | bob −0.028, 3°, 1.6 s, scale 1.03 (`S/Editor/CharacterPipelineBuilder.cs:274-279`). No clip capture. |

**4. Enemies and bosses (7.5)**
| Bar item | Result | Evidence |
|---|---|---|
| No soft gradient glows | **PASS except the Titan Lizard (DESIGN)** | The halos are gone in 14 and 15 (Before: green, blue and red fog). `stepped_glow` is in `Tools/EnemyArt/generate_enemy_parts.py:53-57`. The Titan Lizard keeps `soft=True` gradients (`boss_parts.py:311,315,1099,1253`). |
| Each family has its own death; corpses fade | **FAIL** | The clips exist (Human/Zombie 0.75 s, Alien/Demon 0.5 s, Robot 0.6 s; `S/Editor/EnemyPipelineBuilder.cs:313-369`). The corpse fade never runs in play (D3). Robot sparks are missing (`S/Enemies/EnemyController.cs:412-417`). No death frame was captured. |
| ≥10 enemies of 3 types picked out within 1 s at ortho 5.5-7 | **PASS (provisional)** | 14_EnemiesInPlay: 11 enemies, 4 families, each readable. This was judged with the rings still in place, so it must be re-checked after the ring removal (14b requested). |
| Boss danger zones have an ink edge | **PASS** | 07, 08, 15: an inked ring (`S/Actors/Enemy.Boss.cs:376-382`: rim 0.12, hatch 0.55, sortingOrder −20). |

**5. Items, weapons, armor (8)**
| Bar item | Result | Evidence |
|---|---|---|
| Every weapon named from its outline with the rings off at ortho 7 | **PASS (at 5.5) / OPEN (at 7)** | In 17 and 17b, the pistol, axe, katana, armor and shock rifle read clearly. `GameZoom_LootOnLot_Ortho12` is stale. Loot long side is 27.9 px, against the 28 px rule (`S/Items/ItemVisual.cs:122-128`). |
| Gear contour equals body contour | **PASS** | `sil_width = max(sw, 2·SW−sw)` (`Tools/ItemArt/generate_item_parts.py:58-61`). Small gaps: the knife pommel is 2.5 (`item_parts_weapons.py:275`), and `dot()`/`flat()` have no contour. |
| Held weapons sit in the fist | **PASS (partly)** | In 17b the pistol is in the fist, with per-weapon `GEAR_OFFSET` (`generate_item_parts.py:265-275`). No finger-overlap layer was drawn. The katana and flamethrower close-ups are stale. |
| No cold hue except alien gear | **FAIL (minor)** | The helmet rim `#8A96B0` is still cold (`item_parts_armor.py:266`). Everything else is warmed. |

**6. Visual effects (6.5)**
| Bar item | Result | Evidence |
|---|---|---|
| Every effect has an ink or dark-tone edge; white ≤15 % | **PASS (shock) / FAIL (lamp glow)** | 05c: the orbs are about 60 % of their old size, with a `#0A3A1C` edge ring (`S/Gameplay/Vfx.cs:253-278`). Their white core is near the bar. The lamp-glow discs are mostly white (D7). |
| Each weapon class has its own muzzle flash | **PASS (code)** | `Projectile.cs:132` passes the style; `muzzle_warm` is 0.6/0.8/1.0 (`Vfx.cs:393-420`). No 16b capture. |
| Every landed hit gives spark + flash + shake + hit-stop | **PARTLY** | `HitSpark` exists (`Vfx.cs:539-598`), with attacker hit-stop 40/70 ms. But the melee shake (trauma 0.12, squared, about 0.005 units) can't be seen, and the melee credit can be wrong (D4). |
| Every death plays a puff | **PASS (code)** | 3 smoke puffs + ink ring + splat (`EnemyController.cs:641-656`). The corpse fade is broken (D3). |
| Mobile: ≤150 particles, ≤2 extra lights with 30 enemies | **FAIL / OPEN** | Flash lights are capped at 2 (`Vfx.cs:61-68`). There is no particle accounting. The elite, firebomb and hell-portal lights have no Mobile switch (`S/Actors/Enemy.cs:394`, `Firebomb.cs:110`, `HellPortal.cs:75`). Shotgun pellets each spawn a flash and a light (D18). Not measured. |

**7. Shaders and post-processing (7.5)**
| Bar item | Result | Evidence |
|---|---|---|
| Ink-edge pass on (1 px on Mobile, or proven over budget and off) | **PARTLY** | On for PC and Mobile. Mobile lines are about 2 px, because the sample offset never goes below 1 (`InkEdgeFeature.cs:87-96`). Not measured. Open question Q3. |
| Warm-grey mist with amber lamp halos | **PASS** | 06 and 07 vs Before: `_Color` (0.55, 0.54, 0.50), `_LightGain` 0.9 (`Sh/ClosingCrewMist.shader:15-16`), filter (0.92, 0.90, 0.86) (`S/Juice/PostFxProfileFactory.cs:207`). |
| Film grain visible at 100 % zoom | **PASS (code)** | 0.25 / 0.32 / 0.34, response 0.6 (`PostFxProfileFactory.cs:29,183,191,199`). The PNG captures are too compressed to judge it. |
| Mobile tier has its own cheaper setup with a measured frame rate | **FAIL** | The tier exists (quarter-resolution bloom, 3 passes, FXAA; `PostFxProfileFactory.cs:54-69`, `S/Juice/PostFx.cs:172`). **No number has been measured** since r50, which had T1 only. |

**8. Main-menu art (8.5)**
| Bar item | Result | Evidence |
|---|---|---|
| Crisp at 1080p, 2-3 px ink, hatched store shadow | **PASS** | 01: painted at 1920×1080 (`S/UI/MenuBackdrop.cs:17`), ink 2-4 px (`:241,274,297,324`), hatch at 6 px (`:193`). It is bilinear, so it softens at 1440p and 4K (`:342`). |
| Neon sign reads "Shop N Drop" | **PASS (with D15)** | 01: readable, but "Shop N" crowds the right edge of the sign frame. Tube-stroke lettering was used instead of `UiSkin.TitleFont` (Q5). |
| No backdrop edge lines up with text | **PASS** | The roofline is at y 526 and the parapet at y 499, below the gold rule at y 478. The tagline is clear (01). |
| Logo drips have an irregular rhythm | **PASS** | 01, `T8_Previews/TitleLogo_Before_After.png`; `generate_title_logo.py:134-151`. |
| Stacked button studs never touch | **PASS** | 01: the step is 86 (`S/UI/GameHUD.cs:428`), and QUIT is grey, 48 px tall, with a 24 px gap (`:450-451`). |

**9. UI buttons, HUD, panels (6.5)**
| Bar item | Result | Evidence |
|---|---|---|
| No text below 14 px; no HUD text over art | **FAIL** | Text over art: the huddle hint (03, D9); the roster subtitle over the moon, and the "Drop" sign behind the roster list (02, D8); the boss state line over the player tag (07, D1). Text under 14 px: the U-boat cart panel (13, D11), and hotbar ammo "0/120" (17b). |
| Hover, pressed and focus states with a 100-150 ms ease | **PASS (IMGUI) / FAIL (roster)** | 120 ms ease, pressed ×0.8 plus 2 px, focus ring (`S/UI/UiSkin.cs:932-964`). The uGUI roster can't be navigated with a pad (D13). No 18 capture. |
| Frames hold up on the bright day floor | **PASS** | 04 and 04b: ink, then a 3 px rule, ink, and an inner rule (`UiSkin.cs:181-185`). |
| IMGUI and uGUI share one palette and tracked labels | **PASS (roster) / OPEN (others)** | 02: the UiSkin palette, tracked caps and a backdrop under a 60 % veil (`S/UI/RosterScreen.cs:19-24,129,178`). The other screens weren't captured (gap 19). |
| Off-screen arrows merge and never cross panels | **FAIL** | They merge (badges) and are ink-outlined. But clamping drags them into the play area and stacks them on panel edges, with badges overlapping (06, 07, 08, 15; D2). An arrow sits on the player's head in 05, 05c and 14. |

---

## 2. Findings A1-A47

The SCORE is the impact still left (0 = done). "Unity" = it needs a Studio Director capture or measurement to close.

| ID | Status | SCORE left | REASON / evidence |
|---|---|---|---|
| A1 Ink contour on objects | **Partly fixed** | 6 | The feature is on both tiers (`InkEdgeFeature.cs:24-96`; `R/PC_Renderer.asset`, `R/Mobile_Renderer.asset`). Colour and thresholds are as asked. But in 04, 05 and 11 the voxel grid still competes with it, Mobile is ≈2 px rather than 1, and nothing is measured. An ink on/off capture pair is needed. |
| A2 Night store flat | **Partly fixed** | 5 | Range 11.2 m, intensity 22, soft shadows on PC (`MapGenerator.cs:529-530,682`). Shelf shadows are visible in 05_Night, but there are no visible dark gaps between pools. Unity: luminance probe. |
| A2b SSAO | **Fixed** | 0 | Intensity 0.9, radius 0.5 (`R/PC_Renderer.asset:81,83`). |
| A3 Shock blow-out | **Fixed** | 1 | Additive 1.0, 20 orbs/s, size 0.55-0.70, `#0A3A1C` edge ring, ink stroke 6 (`Vfx.cs:40,247,253-278`; `Tools/VfxArt/generate_vfx.py:263,338`). Visible in 05c. The white core still needs measuring. |
| A4 Cold mist | **Fixed** | 0.5 | Visible in 06 and 07 (`ClosingCrewMist.shader:15-16`, `PostFxProfileFactory.cs:207`). The menu mist is still cold (`MenuBackdrop.cs:37`), see D15. |
| A5 Green muzzle on all guns | **Fixed (code)** | 1 | `Projectile.cs:132`, `Vfx.cs:382-420`. There is a LAN position issue (D19). No 16b capture. |
| A6 Menu backdrop | **Fixed** | 1 | Visible in 01. Small leftovers: D15. |
| A7 Side crew sliver | **Partly fixed** | 3 | The side torso parts are 83-88 % of the front (`generate_parts.py:163,167`; `CharacterLook.cs:248,271-273`). Bob still looks narrow from the side in 04 and 17. Profile armor is the front sprite at 0.74. |
| A8 Asphalt repeat | **Partly fixed** | 3 | The lot passes: stain opacity 0.15, on 1 cell in 4 (`generate_textures.py:246`, `MapGenerator.cs:217-228`; 10). The back-room floor still repeats on every cell (12). |
| A8b Lower tile-border opacity | **Not fixed** | 6 | `border(w=2.6, op=1.0)` is unchanged (`generate_textures.py:109,288,362,378,530`). It waits on the A1 check. This is now the main blocker for area 1's contour bar. |
| A9 Lamp heads glow | **Fixed, with D7** | 2 | `LampOn` HDR 2.4/1.7/0.9 and `NightGlow` discs (05, 06, 14). The cores blow out to white. |
| A10 Dark cars black | **Partly fixed** | 4 | Fixed by day (04c, 10). At night (10b) there is no head or tail glow, and the dark box vehicle is still a slab (D6). |
| A11 Customers look like mob | **Partly fixed** | 5 | The shader formula and the 8 clean shirts are in code (`Sh/ClosingCrewSpriteRecolor.shader:68-70`, `Customer.cs:222-225`, `T3_Previews/A11_CustomerShirts_OldTop_NewBottom.png`). In play the shoppers still read grey, navy and teal (04b, 05b, 05d; D22). |
| A12 No impact effects | **Partly fixed** | 3 | `HitSpark` + 60 ms star, and attacker hit-stop 40/70 ms (`Vfx.cs:539-598`, `S/Gameplay/Health.cs:122-124`). The melee shake is too small to see (≈0.005 units, `S/Juice/ScreenShake.cs:56`). Wrong-hit attribution: D4. No 16 capture. |
| A13 Airbrushed halos | **Fixed (halo); rim superseded** | 1 | The halos are gone (14 and 15 vs Before). The ground mark with a hue rim was then removed by the user (working tree), so there is no per-type rim. Titan Lizard gradients: Q4. |
| A14 Dial label overlap | **Fixed** | 0 | A 116×26 plate under the dial (`GameHUD.cs:1282-1285`; 04). |
| A15 Arrow clutter | **Partly fixed / regressed** | 6 | Same-colour merge plus badge, and ink outline (`GameHUD.cs:240-273`). But clamping pushes arrows inward and stacks them (06, 07, 08, 15; D2). |
| A16 Button states | **Fixed (IMGUI)** | 2 | `UiSkin.cs:932-964`; step 86; QUIT grey (01). Not on the roster (D13). No 18 capture. |
| A17 Huddle panel | **Fixed** | 0.5 | Four player cards, sized to content (`GameHUD.cs:931-973`; 03). Bob is fully visible. The hint text is unbacked (D9). |
| A18 Hatch and contour too fine | **Partly fixed** | 4 | Spacing 9, width 2.4, opacity 0.7, slabs 0.5. But the edge is 9.5 units, not 12, and the hatch stroke is half-clipped (D20). |
| A19 Corpse pop, no puff | **Partly fixed** | 5 | The puff, ink ring and splat play (`EnemyController.cs:641-656`). The **fade never runs in play** (D3). |
| A20 Shared deaths | **Mostly fixed** | 2 | Per-family clips (`EnemyPipelineBuilder.cs:313-369,689-702`). The robot sparks are not called (`EnemyController.cs:412-417`), and the comment at `EnemyPipelineBuilder.cs:692` is stale. No capture. |
| A21 Primitive truck | **Fixed** | 0 | 11; `Truck.cs:29,47`, `MapProps.cs:241-262`. |
| A22 Roster off-style | **Fixed, with D8** | 1.5 | 02: palette, tracked caps, backdrop at 60 %. The backdrop shows through the panels (D8). |
| A23 Thin weapon ink | **Fixed** | 0.5 | `generate_item_parts.py:58-61`. Pommel, `dot()` and `flat()` are leftovers. |
| A24 Loot unreadable | **Partly fixed** | 2 | Ring alpha 0.4, loot scale 0.62 (27.9 px vs 28). The bone rim is 3 art units, ≈1 px, not 2 (`generate_item_parts.py:248`). The shadow and glow rings are sized to the unscaled sprite (`S/Editor/ItemPipelineBuilder.cs:698-702`). |
| A25 Floating weapons | **Partly fixed** | 2 | Per-weapon `GEAR_OFFSET`, hand drawn over the weapon (`CharacterLook.cs:195-197`; 17b). No finger-overlap layer. `CrewBody.cs` needed no change. |
| A26 Alien teal | **Fixed** | 0 | `#3CFF7A`/`#12B84A`, brass lens, yellow pilot light. |
| A27 Cold steel | **Partly fixed (deviates)** | 1.5 | Katana `#B8B4A8`/`#5A5048`, warm rim 4. The general slabs went to `#2A1A0E`, not `#5A5048`. The helmet rim `#8A96B0` is still cold. |
| A28 Boss zones flat | **Fixed** | 0 | 07, 08, 15; `Enemy.Boss.cs:376-382`. |
| A29 Red flash invisible | **Mostly fixed** | 1 | White 66 ms, then cream `#FFE6C0`; heavy hits 80 ms (`S/Characters/CharacterRig.cs:36-47`). Crew victims stay at 50 ms (`CrewBody.cs:141`). |
| A30 Weak explosion shake | **Fixed** | 0.5 | Rocket 0.8, avocado 0.25. Every PC shakes regardless of distance (minor). |
| A31 Thin flame stream | **Fixed** | 0 | 4 puffs, 0.4 s, end size 0.9, pooled cap 48 (`FlamePuff.cs:48-49,205-215`). |
| A32 Cramped ribbon | **Fixed, but causes D1** | 1 | `40 + 30×rows`, 18 px minimum (`GameHUD.cs:1298-1305`; 05d). Its growth pushes the boss bar onto the player. |
| A33 12 px checklist text | **Fixed** | 0.5 | 520 px wide, 170 px detail column, 14 px minimum plus ellipsis (04). At 720p, 14 virtual px is about 9 physical px. |
| A34 Thin frames | **Fixed** | 0 | `UiSkin.cs:153,181-185` (04). |
| A35 Value colours | **Fixed** | 0 | Sales bone/green, store green/gold/red (`GameHUD.cs:1249-1258`; 04). |
| A36 Bare prompts | **Fixed, with D10** | 1 | 34 px plate with a key cap (`GameHUD.cs:332-389`). The plates clip at screen edges and on panels. |
| A37 Flavour line fades out | **Fixed, with D12** | 1 | ≥0.5 alpha, 60 % backing (`GameHUD.cs:1537-1549`). The crossfade overlaps two lines (06). |
| A38 Game Over contrast | **Partly fixed** | 1.5 | Veil `#0E0606` at 0.82, headline with a 3 px ink outline (09). The boss and crew sprites still show behind and between the words. |
| A39 Hotbar letters, toasts | **Fixed** | 0 | 18 px in a 24×24 box. The toasts stay white, as the Studio Director decided. |
| A40 Logo drips, glow | **Fixed** | 0 | Generator plus glow 0.10 (`GameHUD.cs:423`). |
| A41 Invisible grain | **Fixed (code)** | 0.5 | The values are as asked. Needs a full-size PNG crop to confirm. |
| A42 Mobile post-processing | **Fixed (code), unmeasured** | 3 | The tier exists. The ink pass undoes the depth saving (D16). No frame-rate number. |
| A43 Static idle | **Fixed (code)** | 0.5 | `CharacterPipelineBuilder.cs:274-279`. No clip capture. |
| A44 Same customer build | **Fixed** | 0.5 | Seeded and LAN-safe (`Customer.cs:245,324-328`; 04b shows varied builds). The blob shadow doesn't follow the width. |
| A45 Crew told apart | **Superseded (DESIGN)** | 4 | The ring landed and was LAN-safe, then the user removed it (working tree). Crew still differ only by heads, and the P1 red merges with the neon (05b). Needs Q1. |
| A46 Purple/cyan glows | **Fixed** | 0 | `EnemyLook.cs:887-890`. The tests compare the function with itself (minor). |
| A47 Mobile VFX scaling | **Partly fixed** | 3 | Bolt light off, trail 35, fire 20, flash lights capped at 2. No particle accounting. Elite, firebomb and portal lights are unswitched. Shotgun: D18. |

**Tally (A1-A47):**
| Status | Count |
|---|---|
| Fixed (incl. fixed in code and fixed with a follow-up defect) | 28 |
| Partly or mostly fixed | 17 (A15 is partly fixed and also regressed, via D2) |
| Superseded by a user decision | 2 (A13 rim, A45) |
| **Total** | **47** |

The two sub-items are counted separately: A2b is fixed, and A8b is not fixed.

---

## 3. New defects introduced by the pass

Severity: **Critical** = hides gameplay information; **Major** = fails a 10/10 bar item; **Minor** = polish or risk. SCORE = the expected lift once fixed.

| ID | Sev. | SCORE | Defect and evidence | Concrete fix | Owner |
|---|---|---|---|---|---|
| **D1** | **Critical** | 9 | **The centre HUD stack covers the player and the boss.** The stack is dial + day plate + ribbon (130 px with 3 events) + boss bar (76 px), ending at about y 430 at 1080p. That is over the player anchor. Bob is invisible in 07 and 08 and hidden from the chest up in 06 and 15 (Before 15 showed his torso). The name tag is pushed below the stack onto the body (`GameHUD.cs:2006-2015`; 05d, 10b). The boss state line ("STUNNED x2 DAMAGE - HIT IT NOW!") is drawn under the bar, on top of the player tag (07). Root cause: `GameHUD.cs:1285-1308` stacks everything with `below`. | Keep a **player-safe zone**: no HUD in `x ∈ [vw/2−220, vw/2+220], y ∈ [vh/2−300, vh/2+80]`. Move the boss bar to bottom centre, just above the flavour line (`y = vh − 250`), with the state line inside the panel. Cap the ribbon at 2 rows plus a "+N" chip (or see Q2). Never push a name tag into its own body: when a tag is blocked, hide it and tint the health bar instead. | UI/UX Designer |
| **D2** | Major | 7 | **Arrow clamping drags arrows into the play area and stacks them.** Columns of 6-10 badges overlap on the checklist's left edge (06, 07, 08, 15). Arrows float mid-screen near the toasts (06: (320,720), (570,840)). An arrow and badge sit on the player's head (05, 05c, 14). An arrow sits over the "E Shock Rifle" plate (06, 08). The cause: arrows slide inward up to r 120, and if every step is blocked they are drawn at the last blocked spot. They are never re-merged after sliding, they merge only with the same colour, and the badge isn't checked against blockers (`GameHUD.cs:240-273`). | Clamp along the **screen-edge rail only**: walk along the border to the nearest free slot, and never more than 48 px inward. Re-merge after clamping, across colours (red wins, and the badge shows the total). Test the badge rect against blockers. Never draw inside the D1 safe zone. | UI/UX Designer |
| **D3** | Major | 7 | **The A19 corpse fade never runs in play.** Puppet bodies set `despawnDelay = 0` (`EnemyController.cs:212`; `Enemy.cs:86`). The fade is gated by `if (despawnDelay > 0f)` (`EnemyController.cs:303-307`), and corpses pop at 1.5 s (`Enemy.cs:470`). The test passes because it uses a standalone body. | Run `UpdateCorpseFade` for Puppet bodies, driven by `Enemy`'s linger timer. Hold 0.9 s, then fade over 0.6 s. Add a PlayMode test through `Enemy.Spawn`. | Juice Artist |
| **D4** | Major | 5 | **Melee feedback fires on the wrong hit.** `Health.MeleeStriker` credits any damage to any crew member who is mid-swing within reach + 0.6 (`Health.cs:137-153`; `CrewMember.cs:378`). Another player's bullet, a fire tick or a blast gets a second spark, attacker hit-stop and shake. | Pass the attacker, or a `DamageKind.Melee` flag, through `TakeDamage`. Remove the guess. | Juice Artist |
| **D5** | Major | 6 | **Everyone stood on a ring** (r27 captures). Customers, mob, crew and enemies all had coloured rings, and the red P1 ring matched the customer and mob rings (04b, 05b, 05d, 06, 14, 15). The crew/customer/mob bar failed. | **Resolved by the user's uncommitted change** (`CharacterLook.cs:298`, `EnemyLook.cs:636-637`, `EnemyPipelineTests.cs`). Commit it, then re-capture 04b, 14 and 15. The replacement cue is Q1. Also delete the now-unused `CrewFootRing.cs` and `PlaceBossAura`, or keep them behind a flag. | Studio Director (commit); Lead Artist / Enemy Gen (clean-up) |
| **D6** | Major | 5 | **No vehicle light at night.** In 10b no head or tail glow shows, although `MapProps.cs:277` and `MapGenerator.cs:401-415` add `NightGlow`. The dark box vehicle is still a slab (06, 07, 10b). | First check whether the capture ran on the Mobile tier (glows are off on Mobile) or outside play mode. If it was PC in play mode, debug `NightGlow` on cars. Lift the box truck's dark faces to ≥`#3A302A` and give its roof the ×1.15 top tile. | Environment Artist |
| **D7** | Minor | 4 | **Lamp cores blow out to white discs** about 110 px across (06, 07, 10b, 14, 15). This breaks the area-6 "white ≤15 %" rule and reads as a flat sticker. | Core radius 0.55 → 0.3, HDR ×2.4 → ×1.6. Add a 2 px ink ring around the lamp head, and a second, larger amber disc at 0.25 alpha for the halo. | Environment Artist |
| **D8** | Minor | 3 | **Roster: the backdrop bleeds through the panels.** The car and store sit behind Bob's preview, the "Drop" sign sits under the roster row, and the moon touches the subtitle (02). | Panel fill opacity to 0.92 (the `HudPanel` value) in `RosterScreen.cs`. Move the moon to x ≥ 300, y ≥ 180 when the backdrop is under the roster (a `MenuBackdrop` parameter). | UI/UX Designer (panels); Technical Artist (moon) |
| **D9** | Minor | 2.5 | **The huddle hint text floats over the world** ("Gamepads: press A to join…", 03, y 925), unbacked over a register. | Move it into the huddle panel footer, or onto a 60 % ink plate. | UI/UX Designer |
| **D10** | Minor | 2.5 | **Interaction plates clip at screen edges and on panels**: the top edge (05b, 06, 07, 08; 13 "Pallet - attack!"), the bottom edge (05b, 05d), and "E Katana" on the Bob panel (05b). The blocker check uses a rect 8 px shorter than the plate (`GameHUD.cs:361`). | Test the full 34 px plate rect. Clamp plates inside a 12 px screen margin and outside blockers. If a plate can't fit, hide it. | UI/UX Designer |
| **D11** | Minor | 3 | **Text clips or is too small.** The hotbar label is "9mm Pistol (3..." (17b). In the U-boat cart panel, labels are about 13 px and "Razor Blad." is cut (13). Hotbar ammo "0/120" is about 13 px (17b). | Hotbar: shorten to "9mm 3/3", or widen the label column. U-boat panel: 14 px minimum, two-line item names, panel +60 px. Ammo: 14 px. | UI/UX Designer |
| **D12** | Minor | 2 | **The flavour crossfade overlaps two quotes in one rect**, which garbles them (06). | Fade the old line out to 0 over 0.4 s, then fade the new one in, or slide the old one up 12 px while it fades. | UI/UX Designer |
| **D13** | Minor | 3 | **The roster (uGUI) can't be navigated with a gamepad.** Nothing is selected on open (`RosterScreen.cs`; the only `SetSelectedGameObject` is in `CharacterEditor.cs:143`). | Select PROCEED (or the first roster row) on open. Set explicit navigation. | UI/UX Designer |
| **D14** | Minor | 1.5 | **Game Over:** the boss and crew sprites still show between and behind "GAME OVER" / "YOU LOSE" (09). | Add a soft ink band (0.7 alpha, 260 px tall) behind the headline block. | UI/UX Designer |
| **D15** | Minor | 2 | **Menu leftovers** (01): "Shop N" is cramped against the right of the sign frame; the menu mist is still cold (0.55, 0.60, 0.64) (`MenuBackdrop.cs:37`); the texture is bilinear with no mips (`:342`), so it softens at 1440p and 4K; the synchronous paint takes about 340 ms on desktop and is unmeasured on WebGL; 8.3 MB is never released (`:21`). | Centre the sign lettering and add 6 % inner padding. Mist to (0.55, 0.54, 0.50). Paint at `Screen.height` up to 2160, or point-filter. Paint in slices over 3 frames behind the logo fade. Release the texture when leaving the menu and roster. | Technical Artist |
| **D16** | Minor (perf risk) | 3 | **The Mobile ink pass forces a depth texture on every frame** (`InkEdgeFeature.cs:73-76`). That cancels the D14 mist-only depth saving (`MistVolume.cs:61-62,128`; `R/Mobile_RPAsset.asset:22`), and may break native render-pass merging. With a 16-bit depth buffer, the crease test may speckle flat floors (step ≈2.3 mm against the 0.35 threshold). | Measure with InkEdge on and off (gap 21). If it's over budget, turn it off on Mobile (Q3). Check the depth format on WebGL and Android. If it's 16-bit, raise the Mobile crease threshold to 0.6. | Style Guide Generation Agent |
| **D17** | Minor | 1.5 | **Per-hit and per-frame allocations on PC**: `IsMobileTier` allocates `QualitySettings.names` on every hit, spark and splat (`PostFxProfileFactory.cs:44`); `Tracked` allocates a string per glyph (`UiSkin.cs:780`); `Ellipsize` is uncached (`:830-832`); `DrawHuddle` builds strings every OnGUI event (`GameHUD.cs:963-971`). | Cache the tier bool at bind time. Cache single-character strings in a static table. Cache ellipsized results per (text, width). Cache the huddle strings when the roster changes. | Style Guide Gen (`PostFxProfileFactory`); UI/UX (`UiSkin`/`GameHUD`) |
| **D18** | Minor | 2 | **Shotgun = 8 muzzle flashes plus 8 lights per shot** (`CrewMember.cs:387-394`). This is missing from the Mobile budget table. | Make one flash for the shot (pellet size 0.8 already exists), and send sparks from the first 3 pellet hits only. | Juice Artist |
| **D19** | Minor | 1.5 | **LAN clients draw the muzzle flash at the first snapshot position, not at the gun** (`S/Net/NetEntities.cs:364`). | Spawn the client flash at the owner's muzzle bone when the owner is known. | Juice Artist |
| **D20** | Minor | 4 | **The hatch stroke is half-clipped by its SVG pattern tile.** The line is at `x1="0"` (`generate_parts.py:603-604`), so 1.2 of 2.4 units show. Enemy and VFX sheets inherit this. The `#outer` filter region is ±10 %, which clips the dilation on small parts (`:607`). | Draw the line at `x1=x2=HATCH/2`. Widen the filter region to ±25 %. Re-render the Character, Enemy and VFX sheets. | Lead Artist (then Enemy Gen and Juice re-render) |
| **D21** | Minor | 2 | **At 4:3 the ribbon overlaps the checklist**: ribbon x 480-960, checklist x 896-1416 (`GameHUD.cs:1298`). | Let the checklist take its x from `max(vw−540, ribbon.xMax+16)`, or narrow the ribbon to `min(480, vw−1100)`. | UI/UX Designer |
| **D22** | Major | 5 | **Customers' shirts don't reach the screen.** The palette is light sand, sage and sky in code and in the preview, but in play the shoppers wear dark grey, navy, olive and teal (04b, 05b, 05d). The likely cause is an outer garment (hoodie or jacket) or a mask layer that is not recoloured, or the recolour gain on dark base cloth. | Trace which part carries the visible colour on `FriendlyLook`. Recolour the outer layer with `CleanShirts`, or drop the outerwear on customers. Verify against the bar "crew, customer and mob told apart". | Lead Artist |
| **D23** | Minor | 1 | Boss-zone meshes (`Fan`, `Outline`, `Ring`) leak on every boss spawn (`Enemy.Boss.cs`). The T4 colour tests compare `WarmEye`/`WarmSkin` with themselves, so they can't catch a wrong target. | Destroy the meshes in `OnDestroy`. Assert the literal hex in the tests. | Enemy Generation Agent |

**Open defects: Critical 1 (D1). Major 6** (D2, D3, D4, D6, D22, plus D5 until the working-tree change is committed). **Minor 16.**

---

## 4. Revise plan: round-2 tickets (one owner each, no shared files)

All paths are relative to `trunk/`. Each ticket touches only the files it lists. Generated outputs belong to the ticket that owns the generator.

**Order:** the Studio Director first commits the ring removal (D5). **R1** goes first, because it closes the only Critical. R2 to R8 can run in parallel.

| Ticket | Owner | Closes | Files it may touch | Bar items it closes | SCORE / REASON | Waits for |
|---|---|---|---|---|---|---|
| **R1: HUD layout, player-safe zone, arrows, plates and text** | UI/UX Designer | D1, D2, D8 (panels), D9, D10, D11, D12, D13, D14, D17 (UiSkin/GameHUD part), D21; A15, A16 (roster), A38 | `S/UI/GameHUD.cs`, `S/UI/UiSkin.cs`, `S/UI/RosterScreen.cs` | Area 9: "no text below 14 px / no text over art", "arrows merge and never cross panels", focus states on the roster. Area 4: the boss is visible in play. | 9: it removes the only Critical, and the HUD is in every frame. | Q2 (boss-bar placement; the default is bottom centre) |
| **R2: Corpse fade, melee attribution, shotgun, LAN flash, Mobile VFX caps** | Juice Artist | D3, D4, D18, D19; A12 (a visible melee shake: trauma 0.12 → 0.3), A19, A20 (robot `HitSpark` call), A29 (crew 80 ms on heavy hits), A47 (particle counter plus Mobile switches for the elite, firebomb and portal lights) | `S/Enemies/EnemyController.cs`, `S/Actors/Enemy.cs`, `S/Gameplay/Health.cs`, `S/Actors/CrewMember.cs`, `S/Gameplay/Vfx.cs`, `S/Gameplay/Projectile.cs`, `S/Net/NetEntities.cs` (muzzle spawn only), `S/Characters/CrewBody.cs`, `S/Gameplay/Firebomb.cs`, `S/Gameplay/HellPortal.cs` | Area 6: "every landed hit…", "every death plays a puff, corpses fade", Mobile ≤150 particles and ≤2 lights. Area 4: corpses fade, robot sparks. | 7: combat feel, and it fixes a promised feature that is silently broken. | none |
| **R3: Map grid, night pools, car lights, lamp cores, back-room floor** | Environment Artist | A8b, A2 (pool contrast), A8 (back-room concrete and checker variety), A10/D6, D7 | `Tools/MapArt/*`, `S/Maps/MapGenerator.cs`, `S/Maps/MapProps.cs`, `S/Maps/VoxelPalette.cs`, `S/Maps/NightGlow.cs`, `S/Gameplay/MapStoreBuilder.cs`, `S/Editor/MapPipelineBuilder.cs` | Area 1: contour (with R4), pools ≥4:1, no repeat at ≤2 m, glowing cores without blow-out. Area 2: night steps, head and tail lights. | 7: night is half of every run, and the voxel grid is in every frame. | A8b: the ink on/off capture pair (gap A below). If A2 still fails at 11.2 m, try intensity 26 and `spacing*0.6`. |
| **R4: Ink pass tuning and Mobile cost** | Style Guide Generation Agent | A1 (Mobile 1 px via a half-pixel offset or a single-sided cross), D16, D17 (`PostFxProfileFactory` part), A42 measurement follow-up | `S/Rendering/InkEdgeFeature.cs`, `Sh/ClosingCrewInkEdge.shader`, `R/PC_Renderer.asset`, `R/Mobile_Renderer.asset`, `R/Mobile_RPAsset.asset`, `S/Juice/PostFx.cs`, `S/Juice/PostFxProfileFactory.cs` | Area 7: "ink pass on (1 px Mobile, or proven over budget and off)", Mobile tier "with a measured frame rate". | 5: correctness and the perf gate, with little visible change on PC. | Q3, and the Mobile numbers (gap 21) |
| **R5: Crew and customer read** | Lead Artist | D20, D22, A7 (profile armor art), A18 (outer stroke 12), A44 (blob shadow follows width), A45 replacement per Q1, D5 clean-up (`CrewFootRing.cs`) | `Tools/CharacterArt/*`, `S/Characters/CharacterLook.cs`, `S/Characters/CrewFootRing.cs`, `S/Actors/Customer.cs`, `Sh/ClosingCrewSpriteRecolor.shader`, `S/Editor/CharacterPipelineBuilder.cs` | Area 3: hatch ≥2 px apart, contour ≥3 px, side ≥75 %, crew/customer/mob told apart. | 6: readability of the player's own avatar and the shopper vs mob call. | Q1. Then R6 and R2 re-render their sheets after D20. |
| **R6: Enemy sheets after D20, boss clean-up** | Enemy Generation Agent | D23; A13 (Titan Lizard per Q4; the halo-band ink and fill overlap, ≤0.5 alpha); re-render after D20; stale comment at `EnemyPipelineBuilder.cs:692`; `PlaceBossAura` clean-up | `Tools/EnemyArt/*`, `S/Enemies/EnemyLook.cs`, `S/Enemies/EnemyLook.Boss.cs`, `S/Editor/EnemyPipelineBuilder.cs`, `S/Actors/Enemy.Boss.cs`, `Tests/PlayMode/EnemyPipelineTests.cs` | Area 4: "no soft gradient glows" (except per Q4). | 3: polish and test integrity. | R5 (D20 renderer fix); Q4 |
| **R7: Item leftovers** | Item Generation Agent | A24 (`LootLongSide` 0.63, bone rim 6-8 units ≈2 px, rings sized to the scaled sprite), A25 (finger overlap), A27 (slabs `#5A5048`, helmet rim warm), A23 leftovers | `Tools/ItemArt/*`, `S/Items/ItemVisual.cs`, `S/Editor/ItemPipelineBuilder.cs` | Area 5: all four bar items. | 3: small but it closes area 5. | **LEV-89** (it shares `Tools/ItemArt/*`), then R5's D20 if the item art imports the shared renderer |
| **R8: Menu backdrop leftovers** | Technical Artist | D15, D8 (moon position) | `S/UI/MenuBackdrop.cs` | Area 8: crisp at every resolution, cold mist gone, sign layout. | 2: area 8 is close to 10. | Q5 |

**Design calls for the user** (§4 questions; work continues on the defaults shown):
- **Q1 (A45, area 3): how should crew be told apart now that the rings are gone?** Options:
  - (a) A slot-coloured health bar and name tag only. That exists today, so it costs nothing.
  - (b) A small slot-coloured shoulder patch or cap band on the sprite. Lead Artist.
  - (c) Accept heads-only for crew, and rely on the shirt for crew vs customer vs mob.
  - **Default: (b).**
- **Q2 (D1): where should the boss bar go?**
  - (a) Bottom centre, above the flavour line. **Default.**
  - (b) Top, with the ribbon collapsed to one row plus "+N" chips while a boss is alive.
- **Q3 (A1/D16): is "ink off on Mobile" acceptable if the measured cost is over budget?** This is still open from the audit.
- **Q4 (A13): Titan Lizard soft gradients.** Keep them as a design exception (it was "kept as designed"), or harden them to stepped glows?
- **Q5 (A6/D15): main-menu sign lettering.** Keep T8's neon tube strokes (they read well), or switch to `UiSkin.TitleFont` as the audit asked? **Default: keep the tube strokes and fix the spacing.**

---

## 5. Capture gaps and measurements for round 2

| Gap | Status | Needed for round 2? | Why |
|---|---|---|---|
| **16** `16_MeleeHit`, `16b_GunfireMuzzle`, `16c_EnemyDeath` (+ a contact sheet or short clip) | Still open | **Yes** | It is the only way to close A5, A12, A19/D3, A20, A29 and A30, and the area-6 bar. Please include one robot death and one alien death. |
| **18** `18_ButtonStates` (normal, hover, pressed, pad focus; main menu + roster) | Still open | **Yes** | A16 and D13. |
| **19** `19_CharacterEditor`, `19b_Pause`, `19c_Options`, `19d_HowToPlay`, `19e_Lobby`, `19f_Victory` | Still open | **Yes** | The "one palette across IMGUI and uGUI" bar can't pass unseen. |
| **20** `20_FourPlayerHuddle`, `20b_FourPlayerNight` (LAN if possible) | Still open | **Yes** | A17 with 4 cards, the Q1 crew-separation answer, and the LAN look of corpses, customers and muzzle flashes. |
| **21** `21_Mobile_NightMist` + frame-rate table | Still open | **Yes (perf gate)** | No number since r50, which had T1 only. See the table below. |

**Also needed for round 2:**
- **A.** An ink on/off pair: `04c_CarLotDay` and `05_Night` with InkEdge unticked on `PC_Renderer`. This judges A1 and unblocks A8b.
- **B.** A boss fight with 1 and with 3 events, after R1, to confirm D1.
- **C.** `10b_VehiclesCloseNight` re-taken on PC in play mode (D6).
- **D.** `14b_EnemiesInMist` (requested in the audit, never taken). Re-take 04b, 14 and 15 after the ring removal is committed.
- **E.** HUD at **4:3, 21:9 and 1280×720** (D21, A33's 720p minimum, menu layout).
- **F.** Full-size 100 % crops of `07_NightMist` (grain, A41) and of `05c` (shock white-core share, A3).

**Pipeline captures to refresh.** Every PNG in these folders predates its re-render: Characters `7a83d8f6`, Enemies `d48a6513`, Items `b935a3ab`, Map `4cec4125`.
- **Character:** `CharacterLineup`, `Directions_AllCharacters`, `GameplayZoom_Ortho12`, `Game_Crew` (also checks the old "white silhouette" question).
- **Enemy:** `EnemyLineup`, `BossLineup`, `GameplayZoom_Ortho12`, `Boss_GameplayZoom_Ortho12`, every `AnimationSheet_*` (the death rows).
- **Items:** `GameZoom_LootOnLot_Ortho12`, `ItemLineup`, `Gear_Katana`, `Gear_ShockRifle`, `Gear_Flamethrower`, `Gear_Morningstar`, `Gear_FullPlate`.
- **Map:** `GameplayZoom_Ortho12`, `Game_Map1_Night`, `ParkingLot_Night`, `Store_Interior`, `Store_BackRooms`.

### Frame-time numbers (Night with mist, Mobile quality level)

| Build | Content | Avg fps day | Avg fps night | 1 % low | Note |
|---|---|---|---|---|---|
| r42 | before Juice2 | 2.8 | 2.1 | — | headless software rendering; compare only |
| r50 | T1 only | 2.9 | 2.6 | — | same rig |
| `main` 5535fd10 (T1-T8) | all tickets | **not measured** | **not measured** | **not measured** | **needed** |

**What to measure:**
- The WebGL build from `5535fd10` at the Mobile level, night with mist, about 30 enemies, InkEdge **on** and **off** (use the checkbox: WebGL doesn't receive `-ccInkOff`).
- Average and 1 % low fps, and the peak live particles and lights if `-ccStylePerf` can log them.
- One Android device if available.
- The menu's first-frame paint time on WebGL (D15).
- Headless software numbers are only good for relative comparison. A GPU-backed browser run is needed to judge the budget.

---

## 6. Summary for the hand-off

- **Score:** 6.3 → **7.2**. The biggest wins:
  - the main menu (6.5 → 8.5)
  - items (7 → 8)
  - the warm mist
  - vehicles by day
  - HUD panels and type
- **Not approved:** one Critical (D1: the HUD stack hides the player and the boss in boss fights) and six Major defects (D2, D3, D4, D5 until committed, D6, D22).
- **Round 2:** eight one-owner tickets, R1-R8. R1 (UI/UX) comes first. R7 waits for LEV-89.
- **Five design calls for the user:** Q1-Q5.
- **Round 2 needs** capture gaps 16, 18, 19, 20 and 21, the extra shots A-F, the pipeline captures above, and the Mobile numbers.
