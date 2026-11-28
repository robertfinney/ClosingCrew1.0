# Item Revision Log (Item Generator Pipeline, LEV-29)

> Item Revisor Agent, LEV-29, branch `ticket/LEV-29-item-revision` from `main` at `6f90da72`.
> Input: [`ItemEvaluationReport.md`](ItemEvaluationReport.md) (LEV-32): overall 7/10, 0 Critical, 1 Major (D1), 10 Minor (D2-D11), improvements I1-I12.
> Studio Director's priority: D1 / I1 (with D4), then I2, I3 (with D5), I6 (the final review layout), I5, then the rest.
> The container has no Unity and no Edge. Nothing here was compiled, run or rendered. Every change needs the Windows steps in [Rebuild and verify](#rebuild-and-verify) before it counts as verified.

## Summary

| ID | Severity / SCORE | Status | Where |
|---|---|---|---|
| D1 / I1 | Major, 8 / 9 | **Fixed** | `LootDrop` spawns the item's prefab; pickup plays its Pickup clip; gear comes from `GearMount` |
| D4 | Minor, 5 | **Fixed** (with I1) | The lit gold cylinder is gone from real loot; the prefab's flat, item-tinted `loot_glow` ring shows instead |
| I2 | 7 | **Done** | The prefab's `Visual` uses `ItemCard` (no raycasts) instead of `CharacterBillboard` |
| D3 / I3 | Minor, 4 / 6 | **Fixed** | Glow and shadow capped (0.8 / 0.6 world units), Pickup swell 1.6 to 1.2 |
| D5 / I3 | Minor, 3 | **Fixed (pending a render to confirm)** | Glow and shadow drawn in Simple mode on an `Fx` child, glow 0.015 above the shadow |
| D2 / I6 | Minor, 4 / 5 | **Fixed** | Review rows wrap at 3; weapons are two rows of three; final `ItemReview.unity` layout |
| D10 / I5 | Minor, 3 / 5 | **Fixed in code; art needs a render** | Dark items get a brighter, stronger glow; wider halo on their world sprites |
| D6 / I10 | Minor, 2 / 2 | **Fixed** | Alien Plating note in `ArmorStats.csv` and `StatsCsvExporter` |
| D9 / I8 | Minor, 3 / 3 | **Partly fixed; art needs a render** | Shock Rifle hold -90 to -75 deg; firebomb gear drawn at 0.75 scale. Grip pivot deferred |
| D11 / I12 | Minor, 1 / 1 | **Fixed** | The obsolete `FindObjectsSortMode` call is gone from `ItemPipelineCapture` |
| I4 | 6 | **Harness done (LEV-34); captures need a Windows run** (Studio Director) | `ItemInGameCapture` (menu *Closing Crew > Item Pipeline > Capture In-Game Images (Play Mode)*, or windowed `-executeMethod ClosingCrew.EditorTools.ItemInGameCapture.CaptureAllBatch` without `-batchmode`) plays Map1 and writes `Captures/InGame_1_Hotbar`, `_2_ServiceDeskStrip`, `_3_CustomerBasket`, `_4_LoadedCart`, `_5_NightLootMap1`. The staging is in `ItemInGameCaptureRunner`, `CrewMember.EquipForReview` is new, and there are 6 new tests in `ItemInGameCaptureTests` |
| I7 | 4 | **Fixed in the generator; art needs a render** (Lead Artist, LEV-35) | A large flavour colour block per variant on 6 products; see [I7](#i7-lead-artist-lev-35-product-variants-tell-apart-at-ortho-12) |
| D7 / I9 | Minor, 2 / 3 | Deferred: Inventory Engineer + Lead Artist | Products peeking out of the basket |
| D8 / I11 | Minor, 2 / 2 | Done (LEV-38): Multiplayer Engineer, Tech Director review pending | Shelf units sent only on change, plus a round-robin refresh (each shelf about once a second) and a full resend on join; `NetProtocolVersion` 6 |

New and changed tests: **5 new tests** and 2 changed tests (see each entry). The suite should be **273** after the rebuild (268 + 5).

---

## D1 / I1 (Major): the game spawns the prefabs. D4 fixed with it.

**What changed**
- `ItemDefinition` gains `prefab` (the `ItemPickup` on its prefab). Build All sets it after it builds the prefabs (`LinkPrefabs`) and fails the build if a prefab is missing or holds another definition. The definitions are in `Resources/ItemLibrary`, so the prefabs ship with the game.
- `LootDrop.Spawn` instantiates `definition.prefab` under the loot root (named `Item`). That gives loot the prefab's rig, its item-tinted flat glow, its random-phase Idle bob and its Pickup clip. `LootDrop.Item` exposes the prefab instance, and `LootDrop.Sprite` is now the prefab's sprite renderer, so `GameHUD`, the net code and the tests keep working. The old sprite card, primitive box and gold **cylinder** remain only as a fallback for when the prefabs have not been built yet. With the pipeline built, no 3D primitive is left on loot (**D4**).
- `LootDrop.Collect()` replaces `Destroy(l.gameObject)` in `CrewMember.PickUpLoot`. The loot leaves `LootDrop.All`, and so the host's next snapshot, at once, exactly as before. The prefab instance is unparented and runs `ItemPickup.Collect()`, which turns off the glow, plays the Pickup clip and destroys the instance after 0.5 s.
- LAN client: `NetEntities` calls `LootDrop.OnNetDespawn()` before it removes loot. Unless the loot timed out, the client plays the same Pickup clip.
- Gear: `ItemSprites.Gear` (which `CrewBody` uses for the crew rig) reads the prefab's `GearMount` (sprite and hold angle) through a cached `ItemDefinition.Mount`. It falls back to the definition only when there is no prefab. An edit to a weapon or armor prefab's mount now reaches the game.
- Pickup reach is unchanged: `LootDrop.PickupReach` (1.8) still decides what a crew member can take. `ItemPickup.pickupRadius` (1.2) is used only in the review scene.

**Files:** `Scripts/Items/ItemDefinition.cs`, `Scripts/Gameplay/LootDrop.cs`, `Scripts/Gameplay/ItemSprites.cs`, `Scripts/Actors/CrewMember.cs`, `Scripts/Net/NetEntities.cs`, `Scripts/Editor/ItemPipelineBuilder.cs` (`LinkPrefabs`), `Scripts/Items/ItemVisual.cs` (doc).

**Tests**
- `ItemGameTests.Loot_IsTheItemsPrefab_WithItsFlatTintedGlow` replaces `Loot_IsTheItemsWorldSprite_WithTheGoldGlow`. It checks that loot is the right prefab (weapon, armor and the product variant), its Idle clip plays, there is no `MeshRenderer` anywhere on the loot (D4), and its glow is on and has the item's tint.
- `ItemGameTests.PickingUpLoot_PlaysThePrefabsPickupClip` (new): pickup removes the loot from `LootDrop.All` at once, calls `ItemPickup.Collect`, the Pickup clip plays and the item is destroyed after it. It also checks that the LAN-client despawn path plays the clip.
- `ItemGameTests.Gear_ComesFromThePrefabsGearMount` (new): the rig's gear is the prefab mount's sprite and angle, and a mount that differs from its definition wins.
- `ItemPipelineTests.ThirtyThreePrefabs_NamedAndFiledByKind` (changed): every `ItemDefinition.prefab` is its own prefab.

**Deferred:** to the **Tech Director**, performance. Each loot drop now carries an Animator and an `ItemVisual` Update. Loot counts are small and drops despawn after 60 s, so I added no pooling. `FrameStallProbe` already logs the loot count if this ever shows up. **LEV-39:** the `-ccStylePerf` run now measures it (A/B rows and a spawn-cost row); see [`LootPerf.md`](LootPerf.md).

## I2: one billboard component for prefabs and bare cards

**What changed:** the prefab's `Visual` node has `ItemCard` (`depthBias` 0.25, the old value) instead of `CharacterBillboard`. This removes the per-frame raycast probes for each loot item. Shelves and baskets keep their bare `ItemCard` sprites with no Animator and no glow. `ItemCard` is not `[ExecuteAlways]`, so the builder bakes the camera-facing yaw and the 1/cos(40 deg) stretch into `Visual`, and the scene and edit-mode captures look right before `ItemCard` places it. `ItemCard.ViewFrom(camera)` (new) lets the capture tool place cards for its own camera.

**Files:** `Scripts/Editor/ItemPipelineBuilder.cs`, `Scripts/Gameplay/ItemCard.cs`, `Scripts/Editor/ItemPipelineCapture.cs`.

**Test:** `ItemPipelineTests.ThirtyThreePrefabs_NamedAndFiledByKind` (changed): `Visual` has an `ItemCard` and no `CharacterBillboard` remains on any prefab.

## D3 / D5 / I3: glow and shadow sizing, the seam line

**What changed**
- Size comes from the footprint, with caps: shadow = 0.9 x sprite width, clamped to 0.3..**0.6**. Glow = 1.35 x shadow, clamped to 0.45..**0.8** (it was up to 1.1 and 1.49). A weapon's glow is now about 1.3x a product's (it was about 3x). The constants are `ItemVisual.ShadowMax`, `GlowMax`, `PickupGlowSwell`, `ShadowHeight` and `GlowHeight`.
- The Pickup clip swells the glow to **1.2** (it was 1.6).
- D5: shadow and glow no longer use Sliced draw mode on borderless FX sprites. Each is a flat node that the clips scale, with an `Fx` child that draws the sprite in **Simple** mode and is sized by its transform. The glow sits at y 0.025 over the shadow's 0.01 (it was 0.012, almost coplanar), and its sorting order stays above the shadow's. The evaluator could not confirm the cause, so this fixes both candidates. **Not confirmed without a render:** check that the line is gone from `AnimationSheet.png` and the weapons rows.

**Files:** `Scripts/Editor/ItemPipelineBuilder.cs` (`FlatFx`, `ShadowWidth`, `GlowWidth`, Pickup clip), `Scripts/Items/ItemVisual.cs` (constants).

**Test:** `ItemPipelineTests.GlowAndShadow_CappedToTheFootprint_NoSlicedSeam` (new). Every prefab's glow is at most 0.8 and its shadow at most 0.6. Both use Simple mode on an `Fx` child, the glow is at least 0.01 above the shadow and sorts over it, the widest glow is at most 1.8x the largest product glow, and the Pickup clip's glow curve peaks at 1.2 or below.

## D2 / I6: the final `ItemReview.unity` arrangement

**What changed:** `ItemReviewDirector.Layout(definitions)` is the one row layout, and the builder, the director and the capture tool all use it. Every product gets its own row with its 3 variants side by side. A row never holds more than `MaxPerRow` = 3 items, so the 6 weapons wrap into **WEAPONS** (Box Cutter, Baseball Bat, Crowbar) and **WEAPONS (2)** (Fire Axe, Shock Rifle, Vodka Firebomb), followed by **ARMOR**. That makes 11 rows of at most 3 (`Rows` = 11), all left-aligned on the same 3 columns. A human can read a whole row at a glance, and the lineup no longer runs into the crew dummy, cart and customer on the right. Each row strip in the scene is named after its row (`Row 9 Weapons2`). Arrow up and down still moves between rows. The row captures are now `Row01_CandyBar.png` … `Row09_Weapons.png`, `Row10_Weapons2.png` and `Row11_Armor.png`. `CaptureAll` deletes old `Row*.png` files first, so the stale `Row10_Armor.png` does not linger.

**Files:** `Scripts/Items/ItemReviewDirector.cs`, `Scripts/Editor/ItemPipelineBuilder.cs` (`BuildReviewScene`), `Scripts/Editor/ItemPipelineCapture.cs` (`Rows`).

**Tests**
- `ItemPipelineTests.ReviewLayout_EveryRowAtMostThree_WeaponsWrap` (new): 11 rows of 1-3 items, in review order, with no mixed groups. The weapons split 3 + 3, and the last column's label plate clears the cart and the dummy.
- `ItemPipelineTests.ReviewScene_ContainsEveryItem_DummyEquipsGear` (extended): every item in the saved scene stands on its `GridPosition(row, column)` from `Layout`.

## D10 / I5: dark items on the night lot

**What changed**
- In code (works without a render): `ItemVisual.IsDark` is true when the CSV colour's luminance is below 0.22. That is exactly Wine 1-3 (0.14), Riot Armor (0.15) and the Crowbar (0.21). The Fire Axe (0.24) reads well and is left alone. Dark items get 1.45x the glow alpha (0.6 to 0.87). Every glow colour is now at least 0.62 in luminance (Wine went from 0.51 to 0.62, still wine-tinted gold). The capture tool now calls `ItemVisual.Apply` before it poses items, because edit mode runs no `OnEnable`. Until now the review captures drew every glow white, not tinted.
- In art (needs a render): `generate_item_parts.py` gives the world sprites of `DARK_WORLD` = Wine, RiotArmor and Crowbar a wider (3.8 vs 2.4) and brighter (0.95 vs 0.8) bone halo (`halod`), and grows their bbox by 2 art units. Icons and gear are unchanged. A `--svg-only` diff against the old generator shows that only these five world sprites and `gear_VodkaFirebomb` change size or pivot. Every other SVG differs only in the shared `<defs>` block (the new, unused filter), so their PNGs render the same.

**Files:** `Scripts/Items/ItemVisual.cs`, `Scripts/Editor/ItemPipelineCapture.cs`, `Tools/ItemArt/generate_item_parts.py`.

**Test:** `ItemPipelineTests.DarkItems_GlowBrighterAndStronger` (new). Exactly those 5 items are dark, every item's glow is at least 0.62 in luminance, and only the dark items have a boosted alpha. The halo itself needs the Studio Director's look at `GameZoom_LootOnLot_Ortho12.png`.

## D9 / I8: hold poses

**What changed**
- Shock Rifle `gearAngle` goes from -90 to **-75** (`ItemCatalog`), which lifts the muzzle 15 degrees. The definition, its `GearMount` and the rig all pick this up on Build All.
- `gear_VodkaFirebomb` is drawn at **0.75** scale about the grip (`GEAR_SCALE` in the generator, ink kept at full weight), so the bottle no longer runs from fist to shoulder. Only the gear sprite changes. The world sprite and icon stay as they are.

**Files:** `Scripts/Items/ItemCatalog.cs`, `Tools/ItemArt/generate_item_parts.py`.

**Tests:** the existing `ItemPipelineTests.WeaponsAndArmor_HaveGearSpritesAndMounts` (catalog angle = mount angle) and `ItemGameTests.SetGear_ShockRifleAndAlienPlating_ShowTheirOwnSprites` (rig angle = definition angle) cover the new angle once the project is rebuilt. Whether it *looks* right needs `Gear_ShockRifle.png` and `Gear_VodkaFirebomb.png`.

**Deferred:** to the **Lead Artist**, the Shock Rifle grip pivot at the stock, if -75 deg still floats. That is an art call: it moves the gear frame's grip point (`GEAR_BBOX`), which also changes where the second hand sits.

## D6 / I10: the Alien Plating note

**What changed:** `StatsCsvExporter` no longer writes "Has no model of its own: shows the riot armor model". It writes "Uses its own teal alien plate model on the crew body", and I changed the same text in `Documentation/ArmorStats.csv` by hand. The `AlienPlating` definition's `notes` already came from `ItemCatalog` ("Teal segmented alien chest plate (its own gear sprite)") and was correct.

**Files:** `Scripts/Editor/StatsCsvExporter.cs`, `Documentation/ArmorStats.csv`.

**Test:** none, since this is documentation data. Re-running Export Stats CSVs should leave `ArmorStats.csv` unchanged.

## D11 / I12: the compiler warning

**What changed:** `ItemPipelineCapture` finds scene components with `Resources.FindObjectsOfTypeAll`, filtered to objects that are in an open scene and active, instead of the obsolete `FindObjectsByType(FindObjectsSortMode)`. I avoided the newer `FindObjectsByType` overload on purpose, because I could not confirm its exact signature on 6000.6 without a compiler. `StyleGuideTests` still uses the obsolete overload in three places (test-only warnings, not part of the item work).

**Files:** `Scripts/Editor/ItemPipelineCapture.cs`. **Test:** the build log (check for zero CS0618 warnings from `ItemPipelineCapture`).

## I7 (Lead Artist, LEV-35): product variants tell apart at ortho 12

> Lead Artist, LEV-35, from `main` at `774cff02` (black ink rim, carried basket, flush cart corners). Nothing here was rendered with Edge. The previews are resvg renders of the same SVGs, which measure within 0.003 of the Edge PNGs on the metric below.

**The problem, measured.** At ortho 12 (1080 px) a product is about 20 px tall: about 4 art units per screen pixel. Anything under ~12 art units (caramel drips, peanuts, lemon slices, 6-unit caps, capsules) falls below a pixel, so what is left is each sprite's large flat colour areas. On the old art these were the same for all three variants of the Teriyaki Bowl (black bowl, base-orange sleeve), the Wine (cream labels) and the Beef Jerky (brown bag, mid-tone label). The Candy Bar and the Vodka differed only in a small band or cap.

**What changed** (`Tools/ItemArt/generate_item_parts.py`, new `CUE` table): each variant now carries **one large flavour colour block**. The three colours of a product sit far apart in hue and in value. The small flavour motifs stay for the close-up, shelf and icon views. The black ink rim (`HALO = INK`), the hatch slabs, the rim line, every stat and the product base colours (`BASE`, the CSV colour) are unchanged.

| Product | Cue block | Variant 1 / 2 / 3 |
|---|---|---|
| Candy Bar | Label band widened from 26 to 42 units (60 % of the front) | caramel gold / peanut red / cream (was near-black on the dark bar) |
| Beef Jerky | Label is the full bag width, 36 units tall (was 48 x 26) | kraft / teriyaki orange (was black) / hot pepper red |
| Teriyaki Bowl | The sleeve wraps the whole bowl in the flavour colour (was a base-orange band with an 8-unit flavour tab) | chicken gold / beef red / tofu green |
| Lasagna | Flavour panel is the whole right of the box face, 25 x 26 (was 22 x 10) | beef dark brown / cheese yellow / spinach green |
| Vodka | Label 34 units tall, and a 14 x 18 cap in the label colour (was 11 x 12) | classic blue (was navy) / citrus yellow / pepper red (was black) |
| Wine | Full-width label, 34 units tall; the glass shine no longer crosses the label; a larger capsule | cabernet cream / merlot gold label and capsule / pinot noir black label, cream capsule |
| Energy Drink, Beer | Unchanged: the stripe hue and the can / long-neck / stubby silhouettes already read | - |

Every tight bbox is unchanged, so `parts.json`, every sprite size and pivot, the prefabs and the definitions' sprite references stay as they are. A `--svg-only` and `--json-only` diff against the `774cff02` generator confirms it: exactly the 36 sprites below change, and `parts.json` is byte-identical.

**Variant notes:** `ItemCatalog.variantNotes` for the 6 products now describe the cue (for example "Beef variant: red sleeve, dark strips, sesame"). I patched the same text into the 17 affected `Definitions/*.asset` `notes` lines (Vodka2's note did not change), so a Build All writes exactly what is there now. Notes show only in the `ItemReview` HUD.

**Test:** `ItemPipelineTests.ProductVariants_TellApartAtGameZoom` (new) reads each product's three world PNGs and averages the opaque, non-ink pixels (luminance 0.12 or more). The mean survives downscaling, so it is what the variant adds up to at ortho 12. Every pair must be at least **0.06** apart in RGB.

| Product | Old art (Edge PNGs at `774cff02`) | I7 art (resvg preview) |
|---|---|---|
| Candy Bar | 0.128 | 0.218 |
| Beef Jerky | **0.055 (fails)** | 0.144 |
| Teriyaki Bowl | **0.020 (fails)** | 0.083 |
| Energy Drink | 0.074 | 0.076 (unchanged art) |
| Lasagna | 0.111 | 0.147 |
| Vodka | 0.134 | 0.292 |
| Wine | **0.033 (fails)** | 0.120 |
| Beer | 0.119 | 0.116 (unchanged art) |

The metric is coarse: it would not catch two different blocks that happen to average to the same colour. It does catch the regression that matters here, a variant cue that is too small or too close in colour. **This test fails until the 36 sprites are re-rendered.** That is expected, and it confirms the render happened. The suite should be **275** (274 + 1).

**Previews (resvg, not Edge):** `Captures/I7_VariantCue_Preview.png` shows the old and new art side by side at game zoom (scaled 5x, nearest neighbour). `Captures/I7_VariantCue_Closeup.png` shows the new world sprites at 2/3 of full size.

### Rebuild and verify (I7)

1. **Re-render the 36 sprites** (needs Edge). The prefixes match only these:
   ```
   python trunk/Tools/ItemArt/generate_item_parts.py trunk/Assets/ClosingCrew/Art/Items/Parts world_CandyBar icon_CandyBar world_BeefJerky icon_BeefJerky world_TeriyakiBowl icon_TeriyakiBowl world_Lasagna icon_Lasagna world_Vodka1 world_Vodka2 world_Vodka3 icon_Vodka1 icon_Vodka2 icon_Vodka3 world_Wine icon_Wine
   ```
   That is `world_` and `icon_` for CandyBar1-3, BeefJerky1-3, TeriyakiBowl1-3, Lasagna1-3, Vodka1-3 and Wine1-3. The Vodka prefixes carry the variant number on purpose: a bare `world_Vodka` would also match `world_VodkaFirebomb`, which does not change. I checked that this list matches exactly 36 sprites. No weapon, armor, gear or basket sprite changes. `parts.json` is rewritten with the same contents.
2. Let Unity reimport. **Build All is not required**: no bbox, pivot, prefab or definition field other than the patched notes changes. Running it is harmless and should leave the definitions unchanged.
3. **Capture Review Images** (`ItemPipelineCapture.CaptureAllBatch`), then look at `GameZoom_LootOnLot_Ortho12.png`. The six products' three variants should each read by a single colour block: the gold, red and green bowl sleeves, the cream, gold and black wine labels, the blue, yellow and red vodka caps and labels. Also look at `Row01`-`Row03`, `Row05`-`Row07` and the HUD icons.
4. **PlayMode tests:** expect **275/275**.

## D5 and D10 lot half (Lead Artist, LEV-42): no baked sliver on weapons, a readable Crowbar

Source: `ItemRecheckReport.md` §5, items 2 and 4. All changes are in `generate_item_parts.py`.

- **D5:** weapon world sprites no longer bake `ground()`, the 45% black contact sliver 1.13x the item width. On long weapons it was the thin dark line over the prefab's own Shadow and Glow, and it rotated with Swing, Fire and Throw. Products keep it, because they also stand as bare cards on shelves.
- **Crowbar:** the shaft was 7 art units of `#2c2e34` under a 4.5 ink stroke, so at ortho 12 it was almost all ink. It is now 11 units of steel `#7a7f8a` under a 3.5 stroke, with a shadow slab on the right, the warm `RIM` line on the lit side (as on the other weapons and the crew torso), and steel in the hook. The red `#991A1A` grip is unchanged. The gear bbox is unchanged, so `CrewBody.SetGear` stays aligned.
- **Dead code:** `halod` had been identical to `halo` since the black ink rim, so `DARK_WORLD`, `DARK_MARGIN`, `is_dark` and the `halod` filter are deleted. Dark items read through their ground glow (`ItemVisual.IsDark`, C#, unchanged). Wine1-3 and RiotArmor therefore lose 2 art units of empty padding per side; their pixels are otherwise the same.

**Measured** on resvg renders of the generator's SVG (`--svg-only`, before and after): contact-sliver pixels per weapon went from 767-6,250 to 0, the 24 products are unchanged at 4,265, and the Crowbar's light share (opaque pixels with luminance ≥ 0.12) went from 11% to 31% (the Baseball Bat is at 18%). An `--svg-only` diff shows that only the 12 sprites below change. Every other SVG differs only by the deleted filter in `<defs>`, so their PNGs render the same.

**Tests:** new `ItemSpriteArtTests` (2 tests) reads the PNGs directly: `WeaponWorldSprites_HaveNoBakedContactShadow_ProductsKeepIt` and `Crowbar_ShaftReadsLighterThanItsInk`. **Both fail until the sprites are re-rendered.** That is expected, and it confirms the render happened.

### Rebuild and verify (LEV-42)

1. **Re-render the 12 sprites** (needs Edge):
   ```
   python trunk/Tools/ItemArt/generate_item_parts.py trunk/Assets/ClosingCrew/Art/Items/Parts world_BoxCutter world_BaseballBat world_Crowbar world_FireAxe world_ShockRifle world_VodkaFirebomb icon_Crowbar gear_Crowbar world_Wine world_RiotArmor
   ```
   That is the 6 weapon world sprites, `icon_Crowbar`, `gear_Crowbar`, `world_Wine1`-`3` and `world_RiotArmor`. `parts.json` gets the new sizes and pivots of `world_Crowbar`, `world_Wine1`-`3` and `world_RiotArmor`.
2. **Build All** (the sprite sizes and pivots changed), then **Capture Review Images**.
3. **PlayMode tests:** the current suite plus the 2 new tests.
4. Look at: `AnimationSheet.png` (no line across the Fire Axe and Shock Rifle glows), `Row09_Weapons.png` (nothing poking past the bat and crowbar), `GameZoom_LootOnLot_Ortho12.png` (the Crowbar's shaft reads, not just its tip), and `Gear_Crowbar.png`.

## D9 rest (Lead Artist, LEV-43): the firebomb in hand shows its body

Source: `ItemRecheckReport.md` §5, item 7. Sorting was already right (Weapon = arm + 2, over the forearm), but the hand (arm + 4) draws over the Weapon. The Weapon pivot sits 13 art units into the hand, so the fist covers about x -13..12, y -18..10 around the grip. With the grip at the middle of the 0.75-scaled body (21 units wide), the fist hid the body and label at any angle, and at `gearAngle` 0 the neck lay up the forearm.

- **Grip at the base** (`generate_item_parts.py`): the bottle's base now sits 6 units below the grip (it was 28), so the fingers wrap the bottom and the body, label, neck and flame stand clear of the fist. `GEAR_BBOX["VodkaFirebomb"]` goes from `(-22, -112, 24, 34)` to `(-22, -134, 24, 12)`, the same shift as the drawing. `GEAR_SCALE` stays 0.75.
- **Tilted outward:** `ItemCatalog` `gearAngle` goes from 0 to **-40**, in the melee family's range (-30 to -35) and a little further out as a wind-up. `VodkaFirebomb.asset` `gearAngle` and the prefab's `GearMount.holdAngle` are set to -40 by hand so the catalog-vs-mount test stays green before Build All. Build All writes the same values.
- **World and icon unchanged:** both frame on the bbox, so the shifted drawing renders the same. `--json-only` gives the same `world_VodkaFirebomb` entry (128 x 328, pivot 0.05488). Only `gear_VodkaFirebomb` changes: same 69 x 219 px, pivot y 0.23288 to **0.08219**.

**Measured** (point-in-polygon on the generator's bottle polygon against the `hand` and `forearm` polygons from `CharacterArt/generate_parts.py`, at the rig's Weapon offset; there is no rasteriser in the container): body visible 42% to **61%**, label visible 0% to **71%**, body lying over the forearm 24% to **0%**. Angle alone (-40 deg, grip unchanged) only reached label 2%.

**Test:** `ItemPipelineTests.FirebombGear_GrippedAtTheBase_TiltedOutward` checks that the angle is in -45..-30, that the definition matches, and that the gear pivot is below 0.12. **The pivot assert fails until `gear_VodkaFirebomb` is re-rendered and Build All runs.**

### Rebuild and verify (LEV-43)

1. **Re-render 1 sprite** (needs Edge): `python trunk/Tools/ItemArt/generate_item_parts.py trunk/Assets/ClosingCrew/Art/Items/Parts gear_VodkaFirebomb` (writes the PNG and merges the new pivot into `parts.json`).
2. **Build All** (the pivot changed), then **Capture Review Images**.
3. **PlayMode tests:** the current suite plus 1 new test (287).
4. Look at: `Gear_VodkaFirebomb.png` (body and label show past the fist, tilted forward off the forearm) and the Throw clip in `AnimationSheet.png` / in play (charge a Vodka throw: the bottle should not clip the head or torso at -40 deg).

## Deferred

| Item | To | Why |
|---|---|---|
| I4: captures of the HUD hotbar (weapon, armor, 3 items, a charging Vodka), the service-desk variant strip, real `LootDrop` loot on Map1's lot at night, and a loaded cart from the gameplay camera | **Studio Director** (Windows PlayMode `ScreenCapture`) | IMGUI and in-game views cannot be rendered in batch mode or in this container. Real night loot is now the prefab, so that capture also confirms D1, D4 and D10 in game. |
| D7 / I9: show 1-2 product icons peeking out of the full basket, using the replicated `BasketVariant`s | **Inventory Engineer** (what the basket shows) + **Lead Artist** (the peek art) | It touches `Customer` basket rules and needs new basket art. The bytes are already sent, so nothing breaks in the meantime. |
| D8 / I11: send shelf units only when a container changes | **Multiplayer Engineer** (with the **Tech Director**) | Snapshots are unacknowledged state, so "send on change" needs a resend or ack scheme and a `NetProtocolVersion` bump. That is a LAN protocol change, not item work. The cost is at most 12 bytes per container per snapshot. |
| D9 remainder: Shock Rifle grip pivot at the stock | **Lead Artist** | See D9 above. Do it only if the -75 deg hold still floats. |
| An Animator per loot drop; pooling | **Tech Director** | **Closed (LEV-39), no change:** 60 drops' Animators + ItemVisual cost 0.195 ms a frame. Spawns avg 0.18 ms, and only the first (cold) spawn is over 2 ms (4.36 ms), so there is no pool and no pre-warm. See [`LootPerf.md`](LootPerf.md). |

## Rebuild and verify

On the Studio Director's Windows session, in this order:

1. **Re-render the 6 changed sprites** (needs Edge):
   ```
   python trunk/Tools/ItemArt/generate_item_parts.py trunk/Assets/ClosingCrew/Art/Items/Parts world_Wine world_RiotArmor world_Crowbar gear_VodkaFirebomb
   ```
   This renders `world_Wine1`, `world_Wine2`, `world_Wine3`, `world_RiotArmor`, `world_Crowbar` and `gear_VodkaFirebomb`, and merges their new sizes and pivots into `parts.json`.
2. **Build All** (Closing Crew > Item Pipeline > Build All, or `-executeMethod ClosingCrew.EditorTools.ItemPipelineBuilder.BuildAllBatch`). **This step is required:** it rebuilds the 33 prefabs (the ItemCard, the new Shadow/Glow hierarchy and the glow sizes), the Pickup clip (swell 1.2), the definitions (with `prefab` and the -75 deg rifle angle) and `ItemReview.unity` (11 rows). I did not hand-edit any prefab, definition or scene YAML. Until Build All runs, loot falls back to the old sprite card and several item tests fail.
3. **Capture Review Images** (`ItemPipelineCapture.CaptureAllBatch`). It deletes the old `Row*.png` files and writes 11 row captures, `ItemLineup.png`, the gear captures, `AnimationSheet.png` and `GameZoom_LootOnLot_Ortho12.png`.
4. **PlayMode tests:** expect **273/273**.
5. Look at: `ItemLineup.png` (nothing clipped, weapons in two rows), `AnimationSheet.png` (no diagonal line, D5), `GameZoom_LootOnLot_Ortho12.png` (Wine, Riot Armor and Crowbar halos and glows, weapon glows no longer oversized), `Gear_ShockRifle.png` and `Gear_VodkaFirebomb.png` (D9).

*Hand-off: back to the Item Evaluator Agent for a re-check after the rebuild. Cc: Lead Artist (I7, D9 pivot), Inventory Engineer (D7/I9), Multiplayer Engineer and Tech Director (D8/I11, loot Animator cost).*
