# Gear Evaluation Report (LEV-72: evaluating LEV-65)

Item Evaluator Agent, 2026-12-04. Build evaluated: `main` at **3e6f18c8** (LEV-65 merged as 2e43cd0a; 320 sprites rendered in Edge; Item Build All gave 81 definitions and prefabs). This is a read-only review: nothing was re-rendered or rebuilt.

## Score: 6 / 10

**Reason:** The new art is consistently in the house ink style: heavy rough outline, flat colour and diagonal hatching, on every weapon, armor, item, ammo box, effect and prop. The armor system (`ArmorDress`) dresses exactly the body parts `ArmorDef.covers` lists, and no gameplay number or network table changed. The score is held down by:

- 1 Critical defect: the Composite Bow is invisible on the crew.
- 6 Major defects: Road Warrior's asymmetry flips between front and back, the 9 mm pistol is hidden by the leg, two PlayMode tests are red, the Motorcycle Helmet is below the colour floor, the Football Gear pads are layered wrong, and two items misread (the Sharpened Crowbar no longer reads as a Crowbar, and the Tote Bag reads as a padlock).

The items are **not approved** until D1 to D7 are fixed.

| Severity | Count |
|---|---|
| Critical | 1 (D1) |
| Major | 6 (D2 to D7) |
| Minor | 14 (D8 to D21) |

## What was checked and how

| Check | Method | Result |
|---|---|---|
| Style matches existing items | Every `Gear_*`, `Row10` to `Row28` and `AmmoProjectilesFxProps.png`, compared with the approved first-pass weapons (`Row09_Weapons.png`, `Gear_BaseballBat/Crowbar/FireAxe/ShockRifle`), armor (`Gear_SafetyVest/RiotArmor/AlienPlating*`) and products (`Row01` to `Row08`) | **Pass.** Same ink weight, flat fills and hatching. No gradients, holes or black blobs. Katana and GreatAxe use slightly softer shading (D20). |
| Every weapon reads at game zoom | `GameZoom_LootOnLot_Ortho12.png`, `Row10` to `Row19` | **Mostly pass.** Hardest to read: Pistol9mm (D3), ThrowingKnives, and Gladius vs Machete vs Katana (D20). |
| Crafted upgrades read as the base weapon upgraded | `Row17`/`Row18` vs `Row09`, `Gear_*` | SharpenedFireAxe, RazorBat and BarbedWireBat **pass**. SharpenedCrowbar **fails** (D6). |
| Armor covers exactly `ArmorDef.covers` | Front, side and back captures for all 10 armors; `ArmorDress.cs`; the piece inventory in `Art/Items/Parts` | **Pass** for front, side and back: no extra parts are covered and none are missed. The other 5 directions are covered only by the `ItemGameTests` 8-direction test; there is no capture of them (D12). |
| Road Warrior asymmetric | `Gear_RoadWarrior*.png`, piece list (`sleeve_L`, `shin_L`, `thigh_R`) | Asymmetric: **pass**. Consistent between front and back: **fail** (D2). |
| Tactical: gas mask and combat helmet | `Gear_TacticalBodyArmor*.png` | **Pass.** Twin-lens gas mask with filter, helmet with NVG mount, in front, side and back. |
| Football gear has no jersey | `Gear_FootballGear*.png` | **Pass.** Pads and helmet only, over the crew's own red shirt. Pad layering fails (D5). |
| Every id resolves art | `ItemPipelineTests`, Build All result (81 defs), offline pass over the 160 LEV-65 world/icon/gear/proj/prop sprites | **Pass.** Every sprite exists and decodes. |
| No gameplay numbers or network tables changed | `git diff 9f634b61 3e6f18c8 -- Scripts/Core Scripts/Net` | **Pass.** Empty diff. `GameConfig`, `NetDefs` and `NetEntities` are untouched. Ammo loot and projectiles reuse the existing net messages (`NetEntities.cs:350`, `:364`). |
| Test results | Build commit 3e6f18c8 reports 44/46 item tests passing | **2 red** (D4, D5). |

### Colour share, recomputed offline

The `Lev65Sprites_RenderedAndReadThroughTheirInk` test stops at its first failure. To see the full picture I re-ran its metric (`ItemSpriteArtTests.cs:116`: the share of opaque pixels more than 40 away from ink #15110c) over all 160 LEV-65 sprites, using a stand-alone PNG decoder.

- Only the Motorcycle Helmet fails: `gear_MotorcycleHelmet` 10.3 % and `world_MotorcycleHelmet` 10.2 %, against a 15 % floor.
- Closest to failing: `icon_TacticalBodyArmor` 7.1 % (floor 7 %), `icon_RazorBat` 8.7 %, `icon_ScopedRifle` 10.6 %.

## Defects

### Critical

**D1: Composite Bow is invisible when equipped.**
- Evidence:
  - `Captures/Gear_CompositeBow.png`: the dummy looks unarmed. The bow's icon and ground sprite in `Row16_Weapons8.png` are fine.
  - `ItemCatalog.cs:109`: hold angle `-10f`. Every other ranged weapon uses -75 to -80, e.g. Crossbow at `:108`.
  - `Art/Items/Parts/gear_CompositeBow.png.meta:52`: pivot (0.81, 0.5), so the bow stands upright and most of it extends toward the body.
  - `Gear_Pistol9mm.png` shows that in the front view the Weapon slot draws behind the leg and torso, so an upright bow beside the hip is fully covered.
- Fix: hold the bow like the other ranged weapons (gearAngle about -80, limbs clear of the body), or move the pivot so the limbs extend away from the body. Re-capture. Add a capture or test check that each weapon's gear sprite shows pixels outside the crew silhouette.

### Major

**D2: Road Warrior's asymmetry jumps to the other shoulder when the crew turns around.**
- Evidence:
  - `Gear_RoadWarrior.png` vs `Gear_RoadWarrior_back.png`: the single spiked pauldron, the leg patches and the sash all stay on the same side of the screen. From behind, they are on the character's other side.
  - The back torso sprite also draws over the pauldron, and the sash runs the same diagonal as in front.
  - Cause: `ArmorDress.PieceFor` (`ArmorDress.cs:64`) picks `_L`/`_R` pieces by rig slot. The rig keeps each limb slot on the same screen side in the back view, so any one-sided piece swaps anatomical side.
  - The `ItemGameTests` asymmetry test only checks that the two sides differ, not that they agree between views.
- Fix:
  - In back views, swap the side suffix in `PieceFor`.
  - Redraw `gear_RoadWarrior_back` with the sash mirrored, and sort the pauldron above the Armor slot from behind.
  - Extend the test to assert the pauldron sits on the same anatomical side in the front, side and back views.

**D3: The 9 mm pistol is hidden behind the leg and reads as a floating slide.**
- Evidence:
  - `Gear_Pistol9mm.png`: the grip and the rear of the slide are covered by the leg and torso. Only a blue-grey slide shows past the hand.
  - `Row13_Weapons5.png`: a small dark icon on a dark slot.
  - `GameZoom_LootOnLot_Ortho12.png`: one of the hardest weapons to find.
- Fix: change the pivot or hold angle so the grip sits in the fist and the gun clears the body. Add a light edge highlight to the slide (the GameConfig colour stays).

**D4: `DarkItems_GlowBrighterAndStronger` is red because its expected list is stale.**
- Evidence:
  - `ItemPipelineTests.cs:350` lists only Wine1-3, RiotArmor and Crowbar as dark.
  - `ItemVisual.IsDark` (`ItemVisual.cs:89`, luminance < 0.22) is correctly true for six new ids, from their `GameConfig` colours: Pistol9mm 0.20, SubmachineGun 0.15, CombatShotgun 0.12, MotorcycleHelmet 0.15, MotorcycleLeatherSuit 0.10 and KevlarTrenchCoat 0.21.
  - The test aborts on Pistol9mm, so the other five are masked. The runtime glow boost works as intended.
- Fix: add the six ids to the test's dark set (or derive the set from `GameConfig` colours). The suite should be green before approval.

**D5: Motorcycle Helmet fails the colour-share test (and so does its gear sprite).**
- Evidence:
  - `ItemSpriteArtTests.cs:158` reports `world_MotorcycleHelmet` at about 10 % colour, below the 15 % floor.
  - The offline recompute shows `gear_MotorcycleHelmet` also fails, at 10.3 %.
  - `Gear_MotorcycleHelmet*.png` and `Row21_Armor2.png` show a near-black head on the dark lot.
- Fix: keep the dark navy shell (GameConfig colour), but add a bold racing stripe or a lighter shell highlight and a lit visor rim, so at least 15 % of the sprite is colour.

**D6: Football Gear pads are layered wrongly.**
- Evidence:
  - `Gear_FootballGear_side.png`: the crew's red sleeve draws over the shoulder pad, so the pad sits under the sleeve.
  - `Gear_FootballGear.png`: a grey flap hangs off the right pad and looks detached.
  - `Gear_FootballGear_back.png`: the two pads are drawn differently, and a small strap floats at the lower left.
  - Cause: Football Gear covers Torso and Head only, so the sleeves stay crew parts, and in profile `OrderFor` puts the sleeves above the Armor slot.
- Fix: redraw the pads inside the torso silhouette so no sleeve covers them, or (without changing `covers`) sort the Armor slot above the sleeves for armors with shoulder pads. Make the pads symmetric and remove the stray flap and strap.

**D7: Two items misread.**
- **(a) The Sharpened Crowbar no longer reads as a Crowbar.**
  - Evidence: `Row17_Weapons9.png` and `Gear_SharpenedCrowbar.png` vs `Row09_Weapons.png`. The shaft turned from the Crowbar's grey steel to solid red, and the J-hook shrank to a small blade.
  - The length test passes, but the read fails.
  - Fix: keep the grey shaft, red grip and J-hook, and show the upgrade as a bright ground bevel on the hook and the flat end, as SharpenedFireAxe does.
- **(b) The Tote Bag reads as a padlock.**
  - Evidence: `Row25_Items.png` and `GameZoom_LootOnLot_Ortho12.png`. A rigid arched handle over a square body with a round badge.
  - Fix: two soft strap handles, a slouched fabric body wider than it is tall, and the logo off-centre.

### Minor

| # | Defect | Evidence | Fix |
|---|---|---|---|
| D8 | Kevlar Trench Coat skirt draws over one hand (front and back) | `Gear_KevlarTrenchCoat.png`, `_back.png` | Narrow the skirt at the hand, or sort the near hand above the Hips/Armor piece |
| D9 | Full Plate back view: the helm silhouette doesn't match the front, there is an elbow guard on one arm only, and a stray white pixel at the hip | `Gear_FullPlate_back.png` | Redraw the back helm to the front silhouette, add the second guard, and remove the pixel |
| D10 | Bulletproof Vest and Breastplate back panels cover one sleeve only | `Gear_BulletproofVest_back.png`, `Gear_Breastplate_back.png` | Centre and narrow the `back` piece. Check the rig offset, since Riot Armor shows a similar overlap |
| D11 | Dark sets read as silhouettes on the night lot: Tactical icon at 7.1 % colour (floor 7 %), Leather Suit near-black apart from its pinstripes | `Gear_TacticalBodyArmor*.png`, `Row23_Armor4.png`, `Gear_MotorcycleLeatherSuit*.png` | Lighter strap and pouch accents on Tactical; wider red panels on the Leather Suit |
| D12 | Only front, side and back are captured. The diagonals and the mirrored side are verified only by `ItemGameTests`; `AnimationSheet.png` shows dropped items, not crew | `Captures/` | Add an 8-direction sheet per armor (Road Warrior first) to Capture Review Images |
| D13 | Captures clip helmets and the Glaive tip at the top edge. The sprites are complete (each `gear_*_head*` has a 20 px transparent top margin), so this is camera framing | `Gear_FootballGear.png`, `Gear_HazmatSuit*.png`, `Gear_Glaive.png` | Lower the gear capture camera or add headroom |
| D14 | `Row19_Weapons11.png` cuts the Machete column off at the right edge | `Row19_Weapons11.png` | Widen the row capture |
| D15 | U-boat cart: the end-on casters float about 60 px below the deck and the boxes are sheared past the upright; the long side has a small caster gap; the box count differs between views (3 vs 2) | `AmmoProjectilesFxProps.png`, `prop_UBoatCart_end.png` | Add caster stems up to the deck, square the boxes, and match the box count |
| D16 | Ammo kinds: Rifle and Rockets are both olive boxes, Bolts is an unboxed dark bundle, and the Bullet and Pellet projectiles are mostly an ink streak | `AmmoProjectilesFxProps.png`, `proj_Bullet.png`, `proj_Pellet.png` | Rockets get a red or yellow warhead band; Bolts go in a small crate; Bullet and Pellet get a pale tracer core |
| D17 | Whetstone reads as a black book and Cloth Strips as a stack of paper | `Row25_Items.png` | Whetstone: one grey bar with a lit top face and grit hatching. Cloth Strips: a rolled bandage with frayed ends |
| D18 | Guns are held by the rear of the receiver, with the grip about one hand-width forward (SubmachineGun, RocketLauncher) | `Gear_SubmachineGun.png`, `Gear_RocketLauncher.png` | Move the pivot to the pistol grip |
| D19 | Rocket smoke allocates per puff. Every 0.05 s per rocket, `ProjectileCard.LateUpdate` spawns a new GameObject + SpriteRenderer + ItemCard + FlamePuff, and `FlamePuff.Smoke` allocates a `new[] { s }` array | `ProjectileCard.cs:466-471`, `FlamePuff.cs:222` | Cache a one-element frames array and pool the smoke cards |
| D20 | Silhouette and shading nits: Warhammer reads as an axe on the crew, DoubleBarrelShotgun looks like a pump gun on the ground, the NailGun on the crew is unclear, GreatAxe shares the FireAxe red with softer shading, the Katana sheen is near-gradient, and Gladius, Machete and Katana are close at game zoom | `Gear_Warhammer.png`, `Row14`, `Gear_NailGun.png`, `Row12`, `Row11`, game-zoom capture | Hammer: a square face. Shotgun: two distinct muzzles. NailGun: show the magazine. GreatAxe: a steel head. Katana: flat steel with hatching |
| D21 | Review evidence gaps: the game-zoom capture has no ammo, projectiles or effects, and the `InGame_*.png` captures are from the earlier pass (old cart, no new loot) | `GameZoom_LootOnLot_Ortho12.png`, `InGame_4_LoadedCart.png` | Add ammo boxes and projectiles to the ortho-12 capture, and re-run the in-game captures with the u-boat cart, caravan and a rocket blast |

## Not defects (checked)

- **Flame flipbook ends in embers.** `FlamePuff.Update` plays it once over each puff's 0.35 s life (`FrameAt`), so it never loops or pulses.
- **Caravan collisions are unchanged.** The sprite path adds the same `Counter` collider box the fallback builds, and `StallPoint` stays at z -1.4, in front of the counter edge at -0.6.
- **U-boat cart physics and NavMesh are unchanged.** The deck collider is kept and only its renderer is hidden. The long-side/end-on choice uses the fixed 45° camera yaw (`CameraRig.cs:106`).
- **LAN.** Ammo loot sends its kind in the existing `def` byte, projectiles their style and direction, and armor dressing runs from `CrewBody.SetGear` on every peer. No new messages, no new per-peer state.
- **Required details.** Tactical has the gas mask and combat helmet; Football Gear has no jersey; Road Warrior is asymmetric (one pauldron, one-sided thigh and shin pieces); full-face helmets hide eyes and facial hair (`ArmorDress.cs:129`).

## Suggested improvements (ranked by expected impact)

1. **Weapon visibility check (impact 9/10).** Add a capture-time assert that every weapon's gear sprite shows at least N pixels outside the crew silhouette in each direction. This would have caught D1 and D3.
2. **View-aware sided pieces (8/10).** Swap `_L`/`_R` in back views in `ArmorDress.PieceFor`, and test that the anatomical side is consistent across views (D2).
3. **Derive the "dark" test set from `GameConfig` (6/10).** Removes D4-type drift every time new gear is added.
4. **8-direction armor sheet in Capture Review Images (6/10).** Closes the evidence gap in D12.
5. **Pool rocket smoke (3/10)** (D19).
