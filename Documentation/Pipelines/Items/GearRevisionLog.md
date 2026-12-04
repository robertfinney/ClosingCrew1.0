# Gear Revision Log (LEV-73: revising LEV-65 after the LEV-72 gear evaluation)

Item Revisor Agent, 2026-12-04. Input: [GearEvaluationReport.md](GearEvaluationReport.md) (score 6/10: 1 Critical, 6 Major, 14 Minor), taken from `main` at **aa826630**. Branch `ticket/LEV-73-gear-revision`.

Numbering follows the report's **defect sections**: D5 is the Motorcycle Helmet and D6 is the Football Gear. The summary has these two the other way round.

**Not verified here.** The container has no Unity and no Edge. The art was checked with resvg previews: a compositor that mirrors `CharacterLook` and `ArmorDress`, including the Weapon slot, and the colour-share metric of `ItemSpriteArtTests`. resvg matches the evaluator's Edge figures to within about 1 point. The C# was type-checked against the player DLLs. No sprite was re-rendered, Item Build All was not run, no PlayMode test was run, and no capture was retaken. See **Render, build and test on Windows** below.

## Summary

| # | Severity | Status | Where | Test |
|---|---|---|---|---|
| D1 | Critical | **Fixed** | `ItemCatalog` (Composite Bow `gearAngle` -10 → 180) | `ItemGameTests.Weapons_ShowOutsideTheCrewSilhouette_InEveryView` |
| D2 | Major | **Fixed** | `ArmorDress.PieceFor` / `PieceSide` (back views swap the side), `item_parts_armor.py` (Road Warrior back sash and shoulder plate mirrored, hip tassets on both hips) | `ItemGameTests.Armor_CoversItsBodyParts_InAllEightDirections` (Road Warrior block) |
| D3 | Major | **Fixed** | `generate_item_parts.py` `GEAR_OFFSET` (Pistol9mm grip offset), `item_parts_weapons.py` (light slide edge) | `Weapons_ShowOutsideTheCrewSilhouette_InEveryView` (pistol ≥ 70 % visible in front) |
| D4 | Major | **Fixed** | `ItemPipelineTests.DarkItems_GlowBrighterAndStronger` (dark set derived from `GameConfig` colours) | the test itself |
| D5 | Major | **Fixed** | `item_parts_armor.py` (Motorcycle Helmet: stripe, crown panel, chin guard, visor rim; all three views) | `ItemSpriteArtTests.MotorcycleHelmet_ReadsThroughItsInk_InEveryView` |
| D6 | Major | **Fixed** | `ItemCatalog.ArmorEntry.shoulderPads`, `ArmorDress.Apply` / `PadsShoulders`, `item_parts_armor.py` (pads became the `sleeve` piece) | `Armor_CoversItsBodyParts_InAllEightDirections` (Football Gear block), `ItemPipelineTests.Armor_HasArtForEveryBodyPartItCovers` |
| D7a | Major | **Fixed** | `item_parts_weapons.py` (Sharpened Crowbar) | `ItemSpriteArtTests.SharpenedCrowbar_KeepsTheCrowbarsGreyShaft` |
| D7b | Major | **Fixed** | `item_parts_misc.py` (Tote Bag) | `ItemSpriteArtTests.ToteBagWhetstoneAndClothStrips_AreWiderThanTall` |
| D8 | Minor | **Fixed** | `item_parts_armor.py` (Kevlar Trench Coat hips skirt no longer flares over the hand) | none (visual) |
| D9 | Minor | Deferred: **Lead Artist** | Full Plate back helm, second elbow guard, stray pixel | none |
| D10 | Minor | **Fixed** (partly rig behaviour, see below) | `item_parts_armor.py` (Bulletproof Vest and Breastplate back pieces narrower at the shoulders) | none (visual) |
| D11 | Minor | Deferred: **Lead Artist** | Tactical strap accents, Leather Suit red panels | covered by the existing 7 % / 15 % colour floors |
| D12 | Minor | Deferred: **Studio Director** (capture tooling, Windows) | 8-direction armor sheet in Capture Review Images | none |
| D13 | Minor | Deferred: **Studio Director** | gear capture camera headroom | none |
| D14 | Minor | Deferred: **Studio Director** | `Row19_Weapons11` capture width | none |
| D15 | Minor | Deferred: **Lead Artist** | U-boat cart end-on casters, box shear and count | none |
| D16 | Minor | Deferred: **Lead Artist** | ammo box kinds, Bullet / Pellet tracer core | none |
| D17 | Minor | **Fixed** | `item_parts_misc.py` (Whetstone, Cloth Strips) | `ToteBagWhetstoneAndClothStrips_AreWiderThanTall` (shape guard only) |
| D18 | Minor | **Fixed** | `GEAR_OFFSET` (SubmachineGun, RocketLauncher) | `Weapons_ShowOutsideTheCrewSilhouette_InEveryView` |
| D19 | Minor | **Fixed** | `FlamePuff.Smoke` (pooled cards, cached frames array) | `ItemGameTests.RocketSmoke_ReusesItsCards` |
| D20 | Minor | Deferred: **Lead Artist** | Warhammer, DoubleBarrelShotgun, NailGun, GreatAxe and Katana silhouette and shading nits | none |
| D21 | Minor | Deferred: **Studio Director** | game-zoom capture with ammo, projectiles and effects; re-run the in-game captures | none |

No gameplay number, id, `GameConfig` value, network table, HUD or event logic changed. `ArmorDef.covers` is unchanged, and the new `shoulderPads` flag is visual only.

## Critical and Major

**D1: the Composite Bow was invisible.** The Weapon slot sits in the far hand, so in the front views it draws behind the torso and legs. At -10° the bow stood upright beside the hip, with its belly toward the body. The bow is symmetric about its grip, so at -80° half of it would still have gone behind the hip. It is now held at **180°**: carried upright at the side, belly outward, limbs clear of the leg. Measured with the compositor (share of the gear sprite not covered by any body part drawn above it):

| View | Before (-10°) | After (180°) |
|---|---|---|
| Front | 8 % | 73 % |
| 3/4 | 4 % | 73 % |
| Profile | 10 % | 44 % |
| Back | 73 % | 73 % |

- **Test:** the new `Weapons_ShowOutsideTheCrewSilhouette_InEveryView` reads each gear sprite's PNG and maps every second pixel through the rig's transforms into the body parts drawn above the Weapon slot. It requires every catalog weapon to show at least 35 % in the front view and 15 % in the 3/4, profile, back-3/4 and back views. Screen-left directions are mirror images and are not tested separately. Compositor baseline: Box Cutter 45 % front and Throwing Knives 24 % profile are the lowest that pass. This is the report's suggested improvement 1.

**D2: Road Warrior's asymmetry changed sides from behind.**
- `ArmorDress.PieceFor(d, piece, slot, view)` swaps the `_L`/`_R` suffix in back views (`ArmorDress.PieceSide`). The rig keeps each limb slot on the same screen side when the crew turns around, so from behind `sleeve_L` now dresses Sleeve_R.
- The rig facing screen-right has the character's right side nearest the camera in every view. So the pauldron and knee guard (`_L` in the front view) are always on the near side, and the thigh plate on the far side. From behind, the pauldron is on the near arm (sort order 26), so it draws over the torso armor (15) instead of under it.
- `gear_RoadWarrior_back` mirrors the bandolier and the shoulder plate, so they run from the pauldron's shoulder.
- The hips piece has no back view, so its one-sided tasset would still have swapped sides. It now has a tasset on each hip. The asymmetry stays in the pauldron, thigh plate and knee guard.
- Screen-left directions mirror the whole rig, as every crew sprite does. A one-sided piece mirrors with it, as the sash already did before this change.
- **Test:** the Road Warrior block of `Armor_CoversItsBodyParts_InAllEightDirections` checks, in Down, DownRight, Right, UpRight and Up, that the pauldron is on `NearSide(d)`, the other sleeve is the plain one, the knee guard is on the near shin, the thigh plate is on the far thigh, and the pauldron sorts above the Armor slot.

**D3: the 9 mm pistol hid behind the leg.**
- A new `GEAR_OFFSET` table in `generate_item_parts.py` shifts a gear drawing against its grip, which moves the pivot. The world sprite and icon are unchanged, because they centre on the bbox.
- The pistol moves (6, -10): the grip now shows below the fist, and the slide clears the hip and torso.
- The slide gets a light top edge (#b4bed2 with a white line). The GameConfig colour of the slide stays.
- Front-view visibility went from 61 % to 78 %. The test requires at least 70 % for the pistol.

**D4: `DarkItems_GlowBrighterAndStronger` had a stale dark list.** The expected dark set is now derived per item from its `GameConfig` colour: luminance below `ItemVisual.DarkLuminance` after the builder's 8-bit hex round trip. The Vodka Firebomb takes the Vodka's colour. The derivation picks up Pistol9mm, SubmachineGun, CombatShotgun, MotorcycleHelmet, MotorcycleLeatherSuit and KevlarTrenchCoat without naming them. The first-pass five (Wine1-3, RiotArmor, Crowbar) are still asserted as a sanity check on the derivation. This is the report's suggested improvement 3.

**D5: the Motorcycle Helmet was below the colour floor.** The navy shell (#262633, the GameConfig colour) is within 40 of the ink in every channel, so it counted as ink. The shell stays, and the helmet gains a red racing stripe with white pinstripes, a lighter crown panel on the lit side, a lighter chin guard and a lit visor rim, in the front, profile and back pieces. Colour share in resvg:

| Sprite | Before | After |
|---|---|---|
| `world_` | 10.0 % | 27.5 % |
| `gear_` / `head` | 10.3 % | 30.9 % |
| `head_side` | 5.9 % | 20.1 % |
| `head_back` | 8.0 % | 31.4 % |
| `icon_` | 12.7 % | 25.6 % |

- **Test:** `MotorcycleHelmet_ReadsThroughItsInk_InEveryView` requires at least 15 % for the world, gear and all three head views.

**D6: Football Gear's pads were layered wrong.** Football Gear covers Torso and Head only (unchanged), so the crew's own sleeves drew over the shoulder caps of the torso sprite.
- The caps moved to a symmetric `gear_FootballGear_sleeve` piece: a domed pad over the crew's red short sleeve, with the epaulet flap tucked under its rim. The new catalog flag `ArmorEntry.shoulderPads` makes `ArmorDress` dress both Sleeve slots with it.
- The pads therefore take the sleeves' per-view layering: the near pad is over the chest plate, and the far one tucks behind it.
- The chest plate lost the caps, the detached flap and (from behind) the floating under-arm strap. Both pads are now the same drawing.
- The world sprite and icon draw the pads without the shirt sleeve, so the set still shows no jersey.
- **Tests:**
  - The Football Gear block of `Armor_CoversItsBodyParts_InAllEightDirections`: both sleeves show the pad, the near pad sorts above Armor, and the upper arms keep the crew's art.
  - `Armor_HasArtForEveryBodyPartItCovers`: a `shoulderPads` armor must have a `sleeve` piece, and is exempt from the "no arm art without Arms" rule for that piece only.

**D7a: the Sharpened Crowbar no longer read as a Crowbar.** It is the Crowbar again (grey shaft, red grip, J-hook), with bright ground bevels up the hook and on the flat end, and glints, in the manner of the SharpenedFireAxe. Red share of the world sprite went from 17.4 % to 2.3 % (Crowbar: 3.2 %).
- **Test:** `SharpenedCrowbar_KeepsTheCrowbarsGreyShaft` requires the world, gear and icon to be no more red than the Crowbar × 1.3 + 1 point. The old art fails it.

**D7b: the Tote Bag read as a padlock.** It is now a slouched canvas bag wider than it is tall, with curved sides, a hem and creases. Two soft strap handles splay apart, and the store logo is small and off-centre at the lower right. The world sprite went from 169 × 204 px to 204 × 196 px.
- **Test:** `ToteBagWhetstoneAndClothStrips_AreWiderThanTall`. The old Tote Bag fails it.

## Minor

- **D8 (Fixed).** The trench coat's hips skirt flared from ±38 to ±46 and covered the far hand hanging beside the hip. It now falls nearly straight (±39). The thigh panels are unchanged.
- **D9 (Deferred, Lead Artist).** The Full Plate back helm silhouette, a second elbow guard on the back view, and the stray white pixel at the hip need a look at the Edge render. The helm piece is drawn in the head frame, so it is an art-only change in `item_parts_armor.py`.
- **D10 (Fixed, partly rig behaviour).** From behind, the far arm is behind the torso, so the far sleeve is partly hidden. This is true on the bare crew too, while the near sleeve sits on top. That is the asymmetry the captures show; no offset is involved, and both back pieces were already centred. The Bulletproof Vest and Breastplate back pieces are now narrower at the shoulders (±43/44 → ±38/39), so the far sleeve shows about as much as on the bare crew. Riot Armor is first-pass art and is unchanged.
- **D11 (Deferred, Lead Artist).** `icon_TacticalBodyArmor` is at 7.7 % in resvg (7.1 % in Edge) against the 7 % floor. Lighter strap and pouch accents and wider Leather Suit red panels are an art call.
- **D12, D13, D14, D21 (Deferred, Studio Director).** These are capture changes that need Unity on Windows: an 8-direction armor sheet, gear-camera headroom, the `Row19` capture width, and the game-zoom and in-game recaptures (u-boat cart, caravan, rocket blast, ammo and projectiles). The Capture Review Images tooling is untouched in this pass.
- **D15, D16, D20 (Deferred, Lead Artist).** The u-boat cart end-on casters, box shear and box count; distinct ammo boxes (a red rocket band, a bolt crate) and tracer cores; and the silhouette nits (a square Warhammer face, two distinct shotgun muzzles, the NailGun magazine, a steel GreatAxe head, flat hatched Katana steel). Each is a drawing change in the art modules, with no code impact.
- **D17 (Fixed).**
  - Whetstone: one grey bar with a lit top face, grit hatching and bright scratches, replacing the layered stone on a wooden base that read as a book.
  - Cloth Strips: a rolled bandage on its side, with a spiral end, a red stripe and a loose strip running to a frayed end.
  - The shape test only guards the new shapes, since the old ones were also wider than tall. The fix is visual.
- **D18 (Fixed).** The fist already sat on each gun's pistol grip, but it hid the grip completely, so the stick magazine (SubmachineGun) and the fore grip (RocketLauncher) read as the grip. With `GEAR_OFFSET`:
  - SubmachineGun (6, -8): the grip shows below the fist next to the magazine.
  - RocketLauncher (-10, -6): the tube rests on the fist, which holds the grip under it.
  - Visibility stays well above the floors (SubmachineGun 73 % front, RocketLauncher 58 %).
- **D19 (Fixed).** `FlamePuff.Smoke` parks finished smoke cards (inactive, up to 64) and reuses them. It also caches the one-element frames array, so a rocket no longer builds a GameObject, SpriteRenderer, ItemCard and array every 0.05 s. Parked cards stay under the world root they last flew in and go with it at the end of a round; a destroyed card is skipped when popped. Visual only.
  - **Test:** `RocketSmoke_ReusesItsCards`: three puffs finish and are parked; the next three take the parked cards; no new cards are built; a reused card starts opaque.

## Render, build and test on Windows

1. Render the changed sprites:

   ```
   python trunk/Tools/ItemArt/generate_item_parts.py trunk/Assets/ClosingCrew/Art/Items/Parts world_Pistol9mm icon_Pistol9mm gear_Pistol9mm gear_SubmachineGun gear_RocketLauncher world_SharpenedCrowbar icon_SharpenedCrowbar gear_SharpenedCrowbar world_MotorcycleHelmet icon_MotorcycleHelmet gear_MotorcycleHelmet world_FootballGear icon_FootballGear gear_FootballGear gear_RoadWarrior gear_KevlarTrenchCoat_hips gear_BulletproofVest_back gear_Breastplate_back world_ToteBag icon_ToteBag world_Whetstone icon_Whetstone world_ClothStrips icon_ClothStrips
   ```

   - The Composite Bow needs no re-render: only its hold angle changed, and Build All picks that up.
   - `gear_RoadWarrior` covers `gear_RoadWarrior_back` and `gear_RoadWarrior_hips`.
   - `gear_MotorcycleHelmet` covers its `_head*` pieces.
   - `gear_FootballGear` covers `_back` and the new `_sleeve`.

2. Run **Item Build All**. It picks up the new hold angle, the new grip pivots, the Football Gear `sleeve` piece and `parts.json`.
3. Run the `ItemPipelineTests`, `ItemSpriteArtTests` and `ItemGameTests` PlayMode suites.
4. Run **Capture Review Images** and check `Gear_CompositeBow`, `Gear_Pistol9mm`, `Gear_SubmachineGun`, `Gear_RocketLauncher`, `Gear_RoadWarrior*`, `Gear_FootballGear*`, `Gear_MotorcycleHelmet*`, `Gear_KevlarTrenchCoat*`, `Gear_BulletproofVest_back`, `Gear_Breastplate_back`, `Row17`, `Row21` and `Row25`.

The review scene arrangement (`ItemReview.unity`) has no new items. Build All rebuilds it unchanged in layout.

Then hand the build back to the **Item Evaluator Agent** for a re-check.
