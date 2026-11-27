# Item Evaluation Report (Item Generator Pipeline, batches 1-3)

> Item Evaluator Agent, LEV-32. Evaluated build: `main` at `52b48fa1` (merges LEV-25 `871a8459`, LEV-26 `fe69cc2f`, LEV-27 `01167c34`).
> Sources: the 33 `ItemDefinition` assets, `Resources/ItemLibrary.asset`, the 33 prefabs, `ItemReview.unity`, the item and integration scripts, every capture in `Captures/`, `ProductStats.csv` / `WeaponStats.csv` / `ArmorStats.csv`, `GameConfig.cs`, and the Studio Director's Windows PlayMode run (**268/268 passed**, 281 s, Unity 6000.6.5f1). The container has no Unity, so nothing was run here; every finding below cites a file and line, a capture, or a test.

## Overall

**SCORE: 7/10.** **REASON:** The data is exact: all 33 definitions match the CSVs field for field. Every item has a world sprite, an icon and (for gear) a rig sprite. Naming, folders, the 2D basket and the open-top cart all meet the pipeline document. The art matches the crew style. The score loses points because **the game never spawns the 33 prefabs** (D1): loot, shelves, the basket and the HUD read sprites straight from `ItemDefinition`, so the prefab rig, its glow and its Pickup/Use animations are only ever seen in `ItemReview.unity`. The review lineup also clips the weapons row, and the long-weapon glows are oversized.

| Severity | Open |
|---|---|
| Critical | 0 |
| Major | 1 (D1) |
| Minor | 10 (D2-D11) |

**Approval:** not yet. One Major defect (D1) is open. Per my role I approve only when no Critical or Major defects remain.

### Scoring conventions
- **Results** (table rows, checklist): SCORE = quality, where 10 means it fully meets the requirement.
- **Defects**: SCORE = impact, where 10 means it most urgently needs fixing.
- **Improvements**: SCORE = expected impact if done.

---

## 1. Per-prefab results (33 rows)

Column key:
- **Works**: the prefab and its in-game use behave correctly (PlayMode `ItemPipelineTests` and `ItemGameTests`).
- **CSV**: every pipeline element is present and equal to its CSV row. Checked by script against all 3 CSVs. The only difference is the variant flavour suffix in `displayName` (for example "Candy Bar (Caramel Nougat)"), which is cosmetic and allowed.
- **Zoom**: reads at gameplay zoom in `GameZoom_LootOnLot_Ortho12.png`.
- **Icon**: has an icon in the UI slot. Verified from `GameHUD.DrawHotbar` (`GameHUD.cs:1008-1041`) and `ItemGameTests` lines 133-154. A HUD capture does not exist yet; see §5.
- **Equip**: shows on the crew rig in the `Gear_<ID>.png` captures (weapons and armor only).

| # | Prefab | Works | CSV | Zoom | Icon | Equip | SCORE | REASON |
|---|---|---|---|---|---|---|---|---|
| 1 | Items/CandyBar1 | yes | yes | yes (small) | yes | - | 7 | Clean wrapper art. At ortho 12 it is a thin ~20 px sliver, the smallest product on the lot. |
| 2 | Items/CandyBar2 | yes | yes | yes (small) | yes | - | 7 | Same as CandyBar1. The peanut accent is invisible at gameplay zoom. |
| 3 | Items/CandyBar3 | yes | yes | yes (small) | yes | - | 7 | Same as CandyBar1. |
| 4 | Items/BeefJerky1 | yes | yes | yes | yes | - | 8 | Tall bag silhouette reads well. Bone outline gives contrast on the lot. |
| 5 | Items/BeefJerky2 | yes | yes | yes | yes | - | 8 | As BeefJerky1. The variant is told apart only by label colour. |
| 6 | Items/BeefJerky3 | yes | yes | yes | yes | - | 8 | The red label is the most distinct jerky variant. |
| 7 | Items/TeriyakiBowl1 | yes | yes | yes | yes | - | 8 | Round bowl with a white lid is unique and bright on the dark ground. |
| 8 | Items/TeriyakiBowl2 | yes | yes | yes | yes | - | 8 | As TeriyakiBowl1. |
| 9 | Items/TeriyakiBowl3 | yes | yes | yes | yes | - | 8 | As TeriyakiBowl1. |
| 10 | Items/EnergyDrink1 | yes | yes | yes | yes | - | 8 | Saturated green can is the clearest drink at zoom. |
| 11 | Items/EnergyDrink2 | yes | yes | yes | yes | - | 8 | The purple stripe variant is clearly different. |
| 12 | Items/EnergyDrink3 | yes | yes | yes | yes | - | 8 | As EnergyDrink1. |
| 13 | Items/Lasagna1 | yes | yes | yes | yes | - | 8 | Tray box reads. It looks close to the candy bar at zoom (both are flat brown boxes). |
| 14 | Items/Lasagna2 | yes | yes | yes | yes | - | 8 | As Lasagna1. |
| 15 | Items/Lasagna3 | yes | yes | yes | yes | - | 8 | The green spinach accent helps tell it apart. |
| 16 | Items/Vodka1 | yes | yes | yes | yes | - | 7 | Pale bottle has strong contrast. The three vodkas are hard to tell apart at ortho 12 (label accents only). |
| 17 | Items/Vodka2 | yes | yes | yes | yes | - | 7 | Gold citrus seal visible up close (`Row06_Vodka.png`), lost at zoom. |
| 18 | Items/Vodka3 | yes | yes | yes | yes | - | 7 | As Vodka1. |
| 19 | Items/Wine1 | yes | yes | partly | yes | - | 6 | Dark maroon (#730D1F) bottle on the dark lot is the lowest-contrast product. Only the outline carries it. |
| 20 | Items/Wine2 | yes | yes | partly | yes | - | 6 | As Wine1. |
| 21 | Items/Wine3 | yes | yes | partly | yes | - | 6 | As Wine1. |
| 22 | Items/Beer1 | yes | yes | yes | yes | - | 8 | The amber can and bottles read well. |
| 23 | Items/Beer2 | yes | yes | yes | yes | - | 8 | As Beer1. |
| 24 | Items/Beer3 | yes | yes | yes | yes | - | 8 | The stout's darker body still reads through the cream label. |
| 25 | Weapons/BoxCutter | yes | yes | yes (small) | yes | yes | 7 | Correct, but tiny on the ground and in hand (`Gear_BoxCutter.png`). It is the starting weapon, so this is acceptable. |
| 26 | Weapons/BaseballBat | yes | yes | yes | yes | yes | 7 | Good hold at -35 deg (`Gear_BaseballBat.png`). The ground glow is oversized (D3). |
| 27 | Weapons/Crowbar | yes | yes | partly | yes | yes | 6 | Thin grey-red shaft is hard to read on the lot. The glow is oversized (D3). |
| 28 | Weapons/FireAxe | yes | yes | yes | yes | yes | 8 | The red head is the most readable weapon, in hand and on the ground. Its glow is oversized (D3). |
| 29 | Weapons/ShockRifle | yes | yes | yes | yes | yes | 7 | Distinct alien silhouette. It is held flat at the hip with the grip past the fist, so it floats (D9). The green glow is oversized (D3). |
| 30 | Weapons/VodkaFirebomb | yes | yes (range 9 = CSV max of "2-9") | yes | yes (shows while a throw charges) | yes | 7 | Lit-rag bottle reads well. Its plate is clipped in `ItemLineup.png` (D2), and in hand it runs from fist to shoulder (D9). |
| 31 | Armor/SafetyVest | yes | yes | yes | yes | yes | 9 | High-vis orange with reflective bands reads well everywhere. Overlays the torso cleanly. |
| 32 | Armor/RiotArmor | yes | yes | partly | yes | yes | 7 | Navy (#262633) slab is low contrast on the dark lot. On the body it reads well against the red shirt. |
| 33 | Armor/AlienPlating | yes | yes | yes | yes | yes | 9 | It has its own teal chevron plate now (the CSV still says it reuses the riot armor; see D6). Strong read. |

**Stat check:** the script diffed price, heal, temp HP and duration, speed bonus and duration, liquor, throwable, flammable, colour, category, damage, range, arc, cooldown, projectile speed, type and damage reduction. Result: **0 mismatches across 33 definitions.** Variants differ only in `flavour`, `displayName` and art. This confirms LEV-30's finding independently.

---

## 2. Pipeline checklist

| Requirement | Met | SCORE | REASON |
|---|---|---|---|
| Every pipeline element (Product ID .. Notes) on each item | yes | 10 | `ItemDefinition` has a field for every CSV column, and `Validate()` checks them against GameConfig (`ItemDefinition.cs:98-162`). The diff found 0 mismatches. |
| Naming convention | yes | 10 | Products use the existing Product ID plus a variant number (`CandyBar1..3`). Weapons and armor use their CSV IDs. Definitions, prefabs and sprites share the ID. |
| Folders (`Prefabs/Items` 24, `Prefabs/Weapons` 6, `Prefabs/Armor` 3) | yes | 10 | Counts are exact, with no strays. |
| Rig / animation components | yes, review only | 6 | Each prefab has Animator, ItemVisual, Shadow, Glow, Visual, Motion and Sprite, with Idle, Pickup and Use clips (Consume, Swing, Fire, Throw), shown in `AnimationSheet.png`. The game never instantiates these prefabs (D1), so players never see the clips. |
| Art preview when equipped (weapons, armor) | yes | 8 | All 9 `Gear_*.png` captures show the gear on the crew rig. The Shock Rifle and Alien Plating now have their own sprites (`CrewBody.ApplyGear`, `CrewBody.cs:327-340`). Hold-pose issues are in D9. |
| Art preview in a UI slot (W, A, items 1-3, service desk, loot prompt) | yes (code and tests) | 7 | `ItemSprites.DrawIcon` feeds every hotbar slot, the three-variant service-desk strip and the loot-prompt icon. A charging Vodka switches to the firebomb icon. Tests assert the right sprite, but there is no capture of the HUD yet (see §5). |
| 2D basket sprite | yes | 8 | The customer holds a billboarded `ItemCard` basket (`basket_empty` until it has stock) in front of the body (`Customer.cs:177-189`, test `CustomerBasket_IsABillboardedSprite`, lineup capture). The full basket is one fixed sprite whatever it holds (D7). |
| Concave cart, first two boxes visible | yes | 8 | `ShoppingCart.BuildBasket` (`ShoppingCart.cs:635-651`) builds an open-top wire basket with a lowered front rim. Test `Cart_IsOpenTopped_TheFirstTwoBoxesShowFromAboveAndFromTheCamera` passes, and the lineup shows two boxes in the cart. There is no gameplay-camera capture of a loaded cart on the lot. |
| Review-scene layout (all items and variants adjacent) | mostly | 6 | One row per product with its 3 variants side by side, then a weapons row and an armor row, plus a crew dummy, customer and cart. The 6-item weapons row runs off the right edge of `ItemLineup.png` (D2). |
| Validators and tests | yes | 9 | 268/268 PlayMode tests pass, including 12 item tests. The variant round-trips (shelf to customer, loot to slot to drop) are covered. The one gap is that no test spawns a prefab through gameplay code, which is consistent with D1. |

### ItemCard vs ItemVisual (merge decision)
**SCORE: 5/10.** **REASON:** Two separate responsibilities are fine: a rig and animator for the authored prefab, and a cheap billboard renderer for many instances. The way they were split is the problem. They do not share a path:
- `ItemVisual` prefabs use `CharacterBillboard`, which ray-probes each frame, and a sliced `loot_glow` sprite.
- Gameplay builds bare `ItemCard` sprites and a 3D gold cylinder glow (`LootDrop.cs:103-111`).

The prefab is therefore not the single source of truth, which the pipeline requires ("test using the prefab"). **Recommendation:** keep both components, but nest them. Swap `CharacterBillboard` for `ItemCard` on the prefab's `Visual` node, and have `LootDrop` instantiate the prefab from `ItemLibrary`. Shelves and baskets can keep bare `ItemCard`s, with no Animator and no glow. See I1 and I2.

---

## 3. Defects

| ID | Severity | Defect | Evidence | SCORE (impact) | REASON |
|---|---|---|---|---|---|
| D1 | **Major** | The 33 prefabs are never used by the game. Loot, shelf stock, the basket and the HUD read `ItemDefinition` sprites directly, so the prefab's ItemVisual rig, its tinted glow, its Idle bob and its Pickup and Use clips never play in a round. `GearMount` on weapon and armor prefabs is also unused (`CrewBody` reads `ItemSprites.Gear`). | `LootDrop.cs:103-111` (builds `ItemSprites.Card`). A grep shows `ItemVisual`, `ItemPickup` and `GearMount` are referenced only by `Items/*`, `Editor/ItemPipeline*` and `ItemPipelineTests`. | 8 | Edits the Revisor or Lead Artist make to a prefab will not reach the game. The animation work is invisible to players. The pipeline step "test using the prefab" cannot be met in gameplay. |
| D2 | Minor | The review lineup clips the weapons row. The VodkaFirebomb plate runs off the right edge, and the long weapons overlap their neighbours' plates. | `Captures/ItemLineup.png` (bottom right). `ItemReviewDirector.cs:79` lays every row out in one left-aligned line at `ColumnPitch` 2.3. `ItemPipelineCapture.cs:30` frames at ortho 8.6. | 4 | The human-review deliverable cuts off an item. The scene itself can pan, so the problem is limited to the capture and the overview framing. |
| D3 | Minor | Glow and shadow under long weapons are oversized: about 3x a product's glow, and the Pickup clip swells the glow to 1.6x on top of that. | `ItemPipelineBuilder.cs:509-529` sizes both from sprite width (`ground = clamp(width*0.9, 0.3, 1.1)`, glow = `ground*1.35`). Line 405 has the Pickup glow at 1.6. Visible in `Row09_Weapons.png`, `AnimationSheet.png` and `GameZoom_LootOnLot_Ortho12.png`. | 4 | A bat or rifle glow reads as a rarity or effect marker, not a pickup ring. It also crowds nearby loot. |
| D4 | Minor | In-game loot still draws the old lit 3D gold cylinder "Glow" primitive under the new sprite, instead of the flat item-tinted `loot_glow` ring. | `LootDrop.cs:111` | 5 | It breaks the flat-colour, ink-outline style. It also makes loot look different in game from the review scene (`ItemVisual.GlowColor`). |
| D5 | Minor | A thin dark diagonal line cuts across the glow ellipse under weapons. | `AnimationSheet.png` (Swing and Fire rows) and `ItemLineup.png` weapons row. The likely cause is z-fighting between the Shadow (y 0.01) and Glow (y 0.012) flat sprites, or sliced draw mode on an FX sprite with no 9-slice border (`ItemPipelineBuilder.cs:519,528`). Not confirmed without Unity. | 3 | It looks like a rendering artifact and draws the eye. |
| D6 | Minor | The CSV and definition notes are out of date. `ArmorStats.csv` (and the copied `notes`) says Alien Plating "has no model of its own: shows the riot armor model", but it now has its own gear sprite. | `Documentation/ArmorStats.csv` (AlienPlating row). `Art/Items/Definitions/AlienPlating.asset` `notes`. | 2 | The data contradicts the build and will mislead the next agent. |
| D7 | Minor | Customer basket variants are replicated over LAN but never drawn. The full basket is one fixed sprite whatever it contains. | `NetEntities.cs:207,380-388` write and read `BasketVariant`. Nothing renders them (grep). `Customer.RefreshBasket` (`Customer.cs:141-153`). | 2 | Bytes are spent with no visible effect, and the basket does not show what the shopper is buying. |
| D8 | Minor | Shelf units (product and variant) are re-sent in every task snapshot at 20 Hz, even when nothing has changed. | `NetEntities.cs:476-481` (up to 12 bytes per container per snapshot). `GameConfig.NetSnapshotRate = 20`. | 2 | A small but steady LAN bandwidth cost that grows with the store size. A dirty flag would remove it. |
| D9 | Minor | Hold poses: the Shock Rifle is held flat at hip height with its stock beyond the fist, so it floats. The firebomb bottle is oversized in hand (fist to shoulder). | `Gear_ShockRifle.png`, `Gear_VodkaFirebomb.png`. `ShockRifle.asset gearAngle -90`. | 3 | Equipped previews are a pipeline requirement, and these two read the weakest of the 9. |
| D10 | Minor | Wine (all 3), Riot Armor and Crowbar have low contrast at gameplay zoom on the dark lot. | `GameZoom_LootOnLot_Ortho12.png` | 3 | Players may miss these drops at night. Only the bone outline carries them. |
| D11 | Minor | Compiler warning CS0618: `FindObjectsSortMode` is obsolete. | `ItemPipelineCapture.cs:73` | 1 | Editor-only noise, but it is the one warning in the build. |

No Critical defects. No bugs were found in the variant replication code: crew slots, loot, the basket and shelf units round-trip, and `NetProtocolVersion` was bumped to 5. No new code allocates per frame: `ItemSprites` lookups are cached, `DrawIcon` allocates nothing, `ItemCard` resolves the camera once per frame, and `CrewBody` re-applies gear only when the throw-charge state changes. Throw charge is replicated (`CrewMember.cs:849,906`), so remote clients also see the lit firebomb in hand.

---

## 4. Suggested improvements (ranked)

| Rank | Improvement | Fixes | SCORE (impact) | REASON |
|---|---|---|---|---|
| I1 | Make the prefab the game asset. `LootDrop.Spawn` instantiates the item's prefab (`ItemLibrary` gains a prefab reference per definition), calls `ItemPickup.Collect` on pickup, and gear comes from `GearMount`. | D1, D4 | 9 | This closes the Major. The animations and glow reach players, and the prefab becomes the single source of truth the pipeline asks for. |
| I2 | Swap the prefab's `CharacterBillboard` (raycast probes) for `ItemCard`, so one billboard component serves both the prefab and bare shelf and basket cards. | ItemCard/ItemVisual split | 7 | Removes per-frame raycasts per loot item and keeps the two components complementary rather than parallel. |
| I3 | Size glow and shadow from the footprint, not the sprite width: cap the glow at about 0.8 world units and keep the Pickup swell at 1.2 or below. Offset Shadow and Glow by at least 0.01 or render the glow above the shadow without a sliced mode. | D3, D5 | 6 | Weapons will read as pickups rather than effects, and the artifact line goes away. |
| I4 | Add the missing captures (see §5): HUD hotbar, service desk, real loot on the night lot, and a loaded cart from the gameplay camera. | Evidence gaps | 6 | Four checklist scores rest on code and tests only. Captures would let the next pass confirm them. |
| I5 | Raise contrast for dark items: a brighter rim or thicker bone outline on Wine, Riot Armor and Crowbar, or a minimum glow value. | D10 | 5 | Night readability is the core gameplay case for loot. |
| I6 | Wrap the weapons row (2 rows of 3) or widen the lineup framing to fit the longest row. | D2 | 5 | The review scene should show every item uncut. |
| I7 | Make product variants distinct at gameplay zoom: a larger cap or label colour block per variant. | Rows 1-24 | 4 | Variants are a selling point, but at ortho 12 only Energy Drink and Beef Jerky variants are told apart. |
| I8 | Fix the hold poses: Shock Rifle at about -75 deg with the grip pivot at the stock, and the firebomb gear at about 0.75 scale. | D9 | 3 | Improves the two weakest equipped previews. |
| I9 | Show 1-2 product icons peeking out of the full basket, using the variants already replicated. | D7 | 3 | Gives the replicated data a purpose and lets crew see what a shopper is carrying. |
| I10 | Update the AlienPlating note in `ArmorStats.csv` and regenerate the definitions. | D6 | 2 | Keeps the data truthful. |
| I11 | Send shelf units only when a container changes (dirty flag or hash). | D8 | 2 | Cuts LAN bandwidth for no visual cost. |
| I12 | Use the non-obsolete `FindObjectsByType` overload. | D11 | 1 | Gives a warning-free build. |

---

## 5. Captures needed for the next pass
These IMGUI and in-game views cannot be rendered in batch mode. A PlayMode `ScreenCapture` from the Studio Director's Windows session would cover them:
1. The HUD hotbar with a weapon, armor and three items (one of them a charging Vodka).
2. The service desk strip with the three variant icons.
3. Real `LootDrop` loot on Map1's lot at night, at the gameplay camera. `GameZoom_LootOnLot_Ortho12.png` is an empty-scene mock that uses the prefabs, not in-game loot (`ItemPipelineCapture.cs:194-224`).
4. A loaded cart at the gameplay camera, showing boxes 1 and 2.

---

*Handoff: to the Item Revisor Agent. Cc: Game Director, Lead Artist, Orchestrator.*
