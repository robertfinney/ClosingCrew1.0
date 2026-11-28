# Item Re-check Report (Item Generator Pipeline, after LEV-29 and the Studio Director follow-ups)

> Item Evaluator Agent, LEV-33. Evaluated build: `main` at `774cff02` (Studio Director follow-ups: black ink rim, carried basket, flush cart corners, regenerated captures). `27f984a6`, the current head, only adds `.gitignore` lines.
> Baseline: [`ItemEvaluationReport.md`](ItemEvaluationReport.md) (LEV-32, overall 7/10, 0 Critical, 1 Major, 10 Minor) and [`ItemRevisionLog.md`](ItemRevisionLog.md) (LEV-29).
> Sources: the code diff `0014c6c2..774cff02` plus the LEV-29 code, every capture in `Captures/` (regenerated in `774cff02`), the 33 definitions and prefabs, the three stats CSVs, and the Studio Director's Windows PlayMode run on `774cff02`: **274/274 passed** (273 after LEV-29, plus the new `CartBasketCornersAreFlush`).
> **The container has no Unity**, so I could not run the PlayMode suite here. The 274/274 figure is the Studio Director's run. I made **no code or art changes** in this pass, so the suite is unaffected and nothing needs re-rendering because of this ticket. The sprites my recommendations would touch are listed in §6.
> Contrast figures are measured on the capture pixels (WCAG relative luminance, contrast ratio "CR" against the median background of the crop).

## Overall

**SCORE: 8/10** (up from 7). **REASON:** The Major defect is closed. Loot now spawns the item prefabs (`LootDrop.cs:109-113`), so the rig, the tinted flat glow, the Idle bob and the Pickup clip reach players. The 3D cylinder is gone (`LootDrop.cs:130` is fallback only). The lineup is uncut, the glows are capped, the data still matches the CSVs exactly, and the cart and basket follow-ups are clean. It is not a 9 for four reasons:
- The thin dark line across weapon glows (D5) is still there, and I found its real cause: a contact shadow baked into every world sprite.
- The black ink rim costs the dark items their edge in UI slots (new, N1).
- The carried basket does not mirror when a shopper faces screen-left (new, N2).
- The four gameplay captures (I4) are still missing.

| Severity | Open now | Was (LEV-32) |
|---|---|---|
| Critical | 0 | 0 |
| Major | 0 | 1 |
| Minor | 9: D5, D7, D8, D9 (rest), D10 (rest), N1, N2, N3, N4 | 10 |

**Approval: approved for the Studio Director.** No Critical or Major defect is open. My recommendation is to fix N1, D5 and N2 (all small) before calling the items final. §5 lists them in order.

**Stat check:** no `ItemDefinition`, `ItemLibrary`, CSV or `GameConfig` file changed in `0014c6c2..774cff02`. The LEV-29 rebuild (`6f90da72..0014c6c2`) changed only two definition fields: the new `prefab` reference on all 33 and the Shock Rifle's `gearAngle` (-90 to -75, a hold pose, not a stat). The LEV-32 result therefore stands: **0 stat mismatches across 33 definitions**, and the variants are cosmetic only.

---

## 1. Defects D1-D11

| ID | Was | Status | SCORE | REASON (code and capture) |
|---|---|---|---|---|
| D1 | Major | **Fixed** | 9 | `LootDrop.Spawn` instantiates `def.prefab` under the loot root (`LootDrop.cs:109-113`). Pickup goes through `LootDrop.Collect` and `ItemPickup.Collect` (`LootDrop.cs:160-178`), so the Pickup clip outlives the loot. Gear comes from the prefab's `GearMount`. All 33 prefabs carry `ItemCard` and none carry `CharacterBillboard` (grep over `Prefabs/Items,Weapons,Armor`). Tests `Loot_IsTheItemsPrefab_WithItsFlatTintedGlow`, `PickingUpLoot_PlaysThePrefabsPickupClip` and `Gear_ComesFromThePrefabsGearMount` pass in the 274 run. One point off: real in-game loot has still never been captured. `GameZoom_LootOnLot_Ortho12.png` is the empty-scene mock (I4). |
| D2 | Minor | **Fixed** | 9 | `ItemLineup.png` shows 11 rows of at most 3, with weapons in two rows of three and nothing clipped. `ItemPipelineCapture.FitAll` (`ItemPipelineCapture.cs:124-149`) frames every renderer. About 15% of the frame is empty border, so items render slightly smaller than they could, which is cosmetic. |
| D3 | Minor | **Fixed** | 8 | Glow and shadow are capped at 0.8 and 0.6 world units, and the Pickup swell is 1.2 (`ItemVisual` constants, test `GlowAndShadow_CappedToTheFootprint_NoSlicedSeam`). In `AnimationSheet.png` the Fire Axe and Shock Rifle glows are about 1.25x a product's, down from about 3x. In `Row09_Weapons.png` the bat and crowbar glows still look about 1.5x the box cutter's, but they read as pickup rings, not effects. |
| D4 | Minor | **Fixed** | 10 | The gold cylinder exists only on the no-prefab fallback path (`LootDrop.cs:122-130`). The test asserts no `MeshRenderer` on loot. |
| D5 | Minor | **Not fixed** (root cause found) | 4 (impact, up from 3) | The line is still visible: diagonal across the glow in every Fire Axe Swing frame and horizontal under the Shock Rifle (`AnimationSheet.png` rows 7-8), and it pokes past both ends of the bat and crowbar in `Row09_Weapons.png`. **It rotates with the sprite during Swing, so it is not glow/shadow z-fighting, which is what LEV-29 fixed.** The cause is `generate_item_parts.py:191`: every world sprite gets `under=ground(width)`, a black, 45%-opacity contact sliver 1.13x the item's width, baked into the PNG. On long, thin weapons that sliver shows as a dark line over the prefab's own Shadow and Glow. It is a double shadow. Since D1, every weapon drop in a round shows it. Fix: see §5, item 2. |
| D6 | Minor | **Fixed** | 10 | `ArmorStats.csv` AlienPlating now says "Uses its own teal alien plate model on the crew body". `StatsCsvExporter` writes the same text. |
| D7 | Minor | **Deferred** (Inventory Engineer + Lead Artist) | 2 (impact) | `BasketVariant` is still replicated and never drawn. The full `basket` sprite now shows a fixed set of product tops (vodka, energy drink, candy bar, `generate_item_parts.py:538-541`), whatever the shopper holds. Still harmless. |
| D8 | Minor | **Deferred** (Multiplayer Engineer) | 2 (impact) | Unchanged: shelf units are still sent in every snapshot. LEV-29's reasoning holds: send-on-change needs an ack scheme and a protocol bump. |
| D9 | Minor | **Partly fixed** | 6 | Shock Rifle at -75 deg (`Gear_ShockRifle.png`): the muzzle is up and the stock starts at the fist, so it reads as a hip carry and no longer floats flat. The 0.75-scale firebomb (`Gear_VodkaFirebomb.png`) is no longer fist-to-shoulder, but the bottle body now draws behind the forearm, and only the neck and flame show above the fist. It reads as "holding something on fire", not as a bottle. The rifle grip-pivot work is still deferred to the Lead Artist and is not needed at -75. |
| D10 | Minor | **Partly fixed** | 5 | On the lot, the boosted glow (alpha 0.87, luminance at least 0.62, test `DarkItems_GlowBrighterAndStronger`) gives every dark item a visible ring (`GameZoom_LootOnLot_Ortho12.png`):<br>- **Wine** reads well: the pink label and the bottle silhouette stand out against the gold ring.<br>- **Riot Armor** reads as a dark slab only where the ring sits behind it.<br>- **Crowbar** is the weak one: at ortho 12 its dark-steel shaft under the black rim nearly disappears (the CSV colour `#991A1A` shows only on the tip), and only the red tip and the ring show.<br>The black rim also reverted LEV-29's art half: `halod` now equals `halo` (both radius 1.5, `generate_item_parts.py:562-569`), so `DARK_WORLD` only grows the bbox by 2 units for nothing. In UI slots there is no glow at all, so the icons regress (N1). |
| D11 | Minor | **Fixed** (item code) | 9 | No `FindObjectsSortMode` call remains in item or editor code. Three remain in `StyleGuideTests.cs:338-349`, which are test-only and outside this pipeline (LEV-29 noted this). |

## 2. Improvements I1-I12

| ID | Status | SCORE | REASON |
|---|---|---|---|
| I1 prefab is the game asset | **Done** | 9 | See D1. |
| I2 `ItemCard` on the prefab | **Done** | 9 | `Visual` uses `ItemCard` (33/33 prefabs), so loot does no per-frame raycasts. Shelves and baskets keep bare cards. `ItemCard.Place` allocates nothing per frame. |
| I3 glow sizing and seam | **Partly done** | 6 | The sizing half is done (D3). The seam half fixed the wrong cause (D5): the Simple-mode `Fx` children and the 0.025 offset are good hygiene, but the line is in the sprite. |
| I4 gameplay captures | **Deferred**, still open | 6 (impact) | `Captures/` still has no HUD hotbar, no service desk strip, no real `LootDrop` loot on Map1 at night, and no loaded cart from the gameplay camera. One more is now needed: an **in-game shopper carrying the basket, facing left and right** (N2). The lineup's customer uses `ItemReviewDirector`'s Hand_R parenting, not the game's `Customer.BasketHand` path. |
| I5 dark-item contrast | **Partly done** | 5 | See D10 and N1. |
| I6 wrap the weapons row | **Done** | 9 | See D2. |
| I7 variants distinct at ortho 12 | **Deferred** (Lead Artist), not fixed | 4 (impact) | At ortho 12 only Energy Drink and Beef Jerky 3 are told apart. The three Vodkas and three Wines still differ only by label accents (`GameZoom_LootOnLot_Ortho12.png`). |
| I8 hold poses | **Partly done** | 5 | See D9. |
| I9 basket shows contents | **Deferred** | 3 (impact) | See D7. The 1.5x basket now has room for 2-3 real icons. |
| I10 Alien Plating note | **Done** | 10 | See D6. |
| I11 shelf units on change | **Deferred** | 2 (impact) | See D8. |
| I12 non-obsolete find | **Done** | 9 | See D11. |

---

## 3. The Studio Director's follow-up changes

| Change | SCORE | REASON |
|---|---|---|
| **Black ink rim** (`HALO = INK`, radius 1.5 / icon 1.0, opacity 1) | Style: 9<br>Dark items on the lot: 6<br>Dark icons in UI: 4 | **Style:** this is the right call. Items are now sealed in the same ink as the crew and enemy outline, and the cream "sticker" border, which read as a UI treatment on a world object, is gone (`ItemLineup.png`, every row capture).<br>**On the lot:** the ground glow does the lifting now, and it does so for Wine and mostly for Riot Armor (D10). The Crowbar shaft still disappears at ortho 12, with only the tip and the ring showing.<br>**In UI slots:** there is no ground glow, and the HUD slot fill `(0.10, 0.08, 0.06)` (`UiSkin.cs:458`) is almost the same colour as `INK #15110c`. The rim therefore adds no separation and the dark icons lose their edge. Measured on the review plates, whose background luminance (0.0069) matches the HUD fill (0.0075): Riot Armor's brightest pixel reaches only CR 4.07, the Crowbar 4.00 and the Baseball Bat 4.78. Safety Vest reaches 17.7 and Alien Plating 18.5. Wine is fine at 14.5 through its label. See N1. |
| **Basket 1.5x, no contact shadow, handle in the fist** | 7 | **Size:** at 120 art units (0.6 world) the basket is about torso width, so it now reads as carried rather than as a token (lineup customer: basket about 40 px, torso about 38 px). Dropping the contact shadow is correct for a held object.<br>**Handle height:** `BasketHandleHeight` 0.468 is right. The handle's quadratic peaks at y -78 of the 100-unit-wide drawing, and 78 x 1.2 x 0.005 = 0.468. The rendered `basket_empty` sprite rises 0.543 above its pivot, which is the peak plus the wire stroke plus the margin. In the review capture the handle meets the fist's lower edge, and the basket hangs a little screen-right of it.<br>**What costs points:** (a) the in-game offset is fixed to screen-right and never mirrors (N2); (b) `Customer.Fist` was measured on the Enemy1 rig only, while shoppers roll random bodies; (c) the constant mirrors the Python by hand and is untested: `CustomerBasket_IsABillboardedSprite` allows ±0.65 in height, so it cannot catch a misaligned handle (N3). |
| **Cart corners flush** (`SideRim = FrontRim = 0.8`, butt joints, handle flush behind the back wall) | 9 | The geometry is right. Front and back walls span the full 0.6 width, the sides fit between them (inner length 0.90, the same as before, so the box slots are unaffected), and nothing rises above the front rim at the front corners. The handle's top is level with the 1.0 back rim and its front face lies on the back wall's outer face (`ShoppingCart.cs:87-117`).<br>`CartBasketCornersAreFlush` checks every one of these constraints from the constants, not from magic numbers, so it is a good regression test. In the lineup capture the walls meet cleanly, the red handle bar sits flush on the back, and both boxes show over the low front rim. One point off: there is still no gameplay-camera capture of a loaded cart (I4). |
| **Lineup frames every renderer** (`FitAll`) | 9 | It fixes D2 for good. Skipping renderers larger than 15 units correctly excludes the backdrop, and the debug line logs the frame. |

---

## 4. New findings

| ID | Severity | Defect | Evidence | SCORE (impact) | REASON |
|---|---|---|---|---|---|
| N1 | Minor | Dark item icons (Riot Armor, Crowbar, and partly the Baseball Bat) have no edge in UI slots since the black rim replaced the cream halo. | `generate_item_parts.py:37,570-573` (`haloi` is now INK); `UiSkin.cs:458` (slot fill about INK); measured CRs in §3; `Row09_Weapons.png` and `Row11_Armor.png` icon plates. | 5 | The HUD hotbar is where players check their weapon and armor mid-fight. A navy vest or a thin grey bar on a near-black slot is the hardest thing to read in the UI. |
| N2 | Minor | The carried basket does not follow the shopper's facing. `Customer.BasketHand` is a fixed screen-right offset (`Customer.cs:48-51`), and `ItemCard` applies it as `viewRight * screenOffset.x` with no facing (`ItemCard.cs:51`). `EnemyController` mirrors the rig whenever the shopper moves screen-left (`EnemyController.cs:404-405`, `CharacterRig.Facing`). | Code path above. Not captured (I4). | 4 | When a shopper walks left, their right fist goes to about x -0.23, but the basket stays at +0.23, so it hangs about 0.46 world units from any hand. Shoppers walk left about half the time. The new exact fist alignment makes the miss more visible than the old loose offset did. |
| N3 | Minor | `ItemCatalog.BasketHandleHeight` (0.468) hand-mirrors `BASKET_HANDLE` and `BASKET_WIDTH` in the generator, and no test ties the two together. | `ItemCatalog.cs:178-180`; `ItemGameTests.cs:315-316` (±0.65 tolerance). | 2 | The next basket resize in the generator will silently drop the basket out of the fist. |
| N4 | Minor | Build All regenerates every local fileID, so a sprite-only change rewrites all 33 prefabs, `Item.controller` (244 lines, reordered parameters) and `ItemReview.unity` (3,752 lines). Hand edits to a prefab are also overwritten on the next Build All. | `git show --stat 774cff02`. A `Beer2.prefab` diff changes only fileIDs. | 2 | The review diffs are noise, which makes real prefab changes hard to see. The pipeline document's "revise the prefab" loop only works through `ItemCatalog` and the builder, which is not written down anywhere. |

Also checked, no bug found:
- **LAN replication of the follow-ups:** the basket offset, sprite size and cart geometry are all derived locally on every peer from constants and the replicated customer and cart state, so no protocol change is needed.
- **Per-frame allocations:** `FitAll` allocates, but it runs in the editor only, so it doesn't affect the game. `ItemCard.Place` and `Customer.RefreshBasket` allocate nothing.

---

## 5. Still worth fixing (prioritised)

| # | Fix | Fixes | SCORE (impact) | REASON |
|---|---|---|---|---|
| 1 | **Back-light icons in UI slots (code only, no re-render).** In `ItemSprites.DrawIcon`, or around the hotbar and desk calls, draw a soft radial `UiSkin.Glow` behind the icon in the item's `ItemVisual` glow colour at about 0.25 alpha, boosted for `IsDark` items like on the lot. Add a test that every icon rect gets a backlight for the dark items. | N1, D10 (UI half) | 5 | It keeps the unified ink rim and mirrors how the lot already solves it. That restores edge contrast without bringing back the cream sticker look. The alternative is a light `haloi` for icons only, which needs 33 icon re-renders and splits the style. |
| 2 | **Drop the baked contact sliver from weapon world sprites.** In `generate_item_parts.py:191`, pass `under=""` for `kind == "Weapon"`, as the basket already does. The prefab's own Shadow node does the job. Keep it on products, which also stand as bare cards on shelves. | D5 | 4 | It removes the line that has survived two passes, and the Swing, Fire and Throw clips stop rotating a shadow with the item. **Needs re-rendering:** `world_BoxCutter`, `world_BaseballBat`, `world_Crowbar`, `world_FireAxe`, `world_ShockRifle`, `world_VodkaFirebomb`, then Build All and Capture Review Images. |
| 3 | **Mirror the basket with the shopper.** In `Customer.RefreshBasket` (or a LateUpdate), set `card.screenOffset = new Vector2(BasketHand.x * rig.Facing, BasketHand.y)` when facing changes, or parent the card to the rig's `Hand_R` as `ItemReviewDirector` does. Add a PlayMode test: set `rig.Facing = -1`, step a frame, and assert the basket is on the screen-left side within 0.08 of the fist. | N2 | 4 | A basket floating beside a shopper is visible in every round. The test locks the behaviour in. |
| 4 | **Crowbar readability.** Lighten the shaft's steel (or add a light rim line along the lit edge, as on the crew torso) so the shaft is not carried only by the tip. Optionally make `halod` actually differ again (a 2.5 radius rim) or delete `DARK_WORLD` and `halod` as dead code. | D10 (lot half) | 3 | It is the one item still hard to spot at ortho 12. **Needs re-rendering:** `world_Crowbar`, `icon_Crowbar` (plus `gear_Crowbar` if the shaft colour changes). |
| 5 | **Take the missing captures** (Studio Director, Windows PlayMode `ScreenCapture`): the HUD hotbar (weapon, armor, three items, one charging Vodka), the service desk strip, real `LootDrop` loot on Map1 at night, a loaded cart from the gameplay camera, and a shopper with the basket walking left and right. | I4, N2 evidence | 4 | Four checklist rows still rest on code and tests only, and N1 and N2 are best confirmed on screen. |
| 6 | **Tie `BasketHandleHeight` to the art.** A PlayMode or EditMode test asserting `0 <= lib.basketEmpty.bounds.max.y - ItemCatalog.BasketHandleHeight <= 0.1` (today 0.075). Or have the generator write the handle height into `parts.json` and the builder read it. | N3 | 2 | It turns a silent drift into a red test. |
| 7 | **Firebomb in hand:** draw `gear_VodkaFirebomb` over the forearm (sorting), or angle it outward, so the bottle body shows and not just the flame. | D9 rest | 2 | It is the weakest of the nine equipped previews. |
| 8 | **Deterministic Build All:** reuse the existing fileIDs when rebuilding (load and update the prefab instead of recreating it), or at least document in the pipeline doc that prefabs are generated, so edits go in `ItemCatalog` or the builder. | N4 | 2 | Cleaner review diffs, and no lost hand edits. |
| 9 | Deferred, unchanged: I7 variant distinction (Lead Artist), D7/I9 basket contents (Inventory Engineer + Lead Artist), D8/I11 shelf units on change (Multiplayer Engineer). | D7, D8, I7 | 2-4 | No new information. Still worth doing, but none of them blocks the items. |

## 6. Re-render list (for the Studio Director's Windows session)

This ticket changed **no** sprite or code, so nothing needs re-rendering for LEV-33 itself. If fixes 2 and 4 above are accepted, re-render:

```
python trunk/Tools/ItemArt/generate_item_parts.py trunk/Assets/ClosingCrew/Art/Items/Parts world_BoxCutter world_BaseballBat world_Crowbar world_FireAxe world_ShockRifle world_VodkaFirebomb icon_Crowbar
```

Then Build All, Capture Review Images and PlayMode. Fix 1 (the icon backlight) and fix 3 (the basket mirror) are code only.

---

*Hand-off: to the Item Revisor Agent (fixes 1-4, 6-8). Cc: Game Director, Lead Artist (fixes 2, 4, 7 and I7), Orchestrator. Captures (fix 5) to the Studio Director.*
