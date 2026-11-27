# Item Generation Log

## Batch 1 (LEV-25): sprite generator and ItemDefinition data model

Branch `ticket/LEV-25-item-art-data`.

### Render command (Windows, needs Microsoft Edge)

```
python trunk/Tools/ItemArt/generate_item_parts.py trunk/Assets/ClosingCrew/Art/Items/Parts
```

- Add name prefixes to re-render only some sprites, for example `... Parts world_Vodka icon_Vodka`. Their `parts.json` entries are merged into the existing manifest.
- `--json-only` writes `parts.json` from the bboxes without Edge. `--svg-only` writes `.svg` previews without Edge.

### What was drawn (77 sprites)

| Set | Sprites | Notes |
|---|---|---|
| Products | 24 × `world_<ID>` + 24 × `icon_<ID>` | `CandyBar1`..`Beer3`. The longest side is capped at 84 art units (0.42 world units). Pivot at the bottom centre, with a 3/4 front view. |
| Weapons | 6 × `world_`, `icon_`, `gear_` | `BoxCutter`, `BaseballBat`, `Crowbar`, `FireAxe`, `ShockRifle`, `VodkaFirebomb`. The world sprite lies on the ground at its true length. |
| Armor | 3 × `world_`, `icon_`, `gear_` | `SafetyVest`, `RiotArmor`, `AlienPlating`. The world sprite is the gear art at 0.6 scale. |
| Basket | `basket`, `basket_empty` | A red hand basket 0.4 world units wide, with a wire handle. The full basket shows a vodka neck, an energy drink lid and a candy bar. |

- **Scale:** `SCALE = 2` and `PPU = 400`, the same as the crew, so 1 art unit is 0.005 world units.
- **Icons:** each icon is a 64-unit square rendered at 128 × 128 px with the pivot at the centre. The item fills 80 % of it. It is drawn with ink about 4.6 units wide in the final frame, which is heavier than the world sprites. Products are tilted -12°, 9° or -6° depending on the variant. Weapons point up and right at 35-45°.
- **Halo:** world sprites and icons get a light warm halo (`#efdcb4`, `feMorphology` dilate, 2.4 units in the world and 1.4 in icons). This keeps dark items (stout, Pinot Noir, riot armor, crowbar) readable on the 0.17-grey parking lot, which was Enemy defect D1. Gear sprites get no halo, matching the existing crew gear.
- **Ground shadow:** each world sprite has a contact shadow drawn outside the halo.
- **Manifest:** `parts.json` lists each sprite with its `kind` (`world`, `icon` or `gear`) and its `item` ID. It also has an `items` index that maps each ID to its sprite names.

### Design choices per item

The base colour of each product stays at its CSV hex. Variants change only the label, the accent colour, the flavour mark and in some cases the shape.

- **CandyBar**: a wrapper lying flat, with crimped foil ends and a flavour band.
  - Caramel Nougat: a gold band with a caramel drip.
  - Peanut Crunch: a chunkier bar with a red band, peanuts and chunks on top.
  - Dark Cocoa: a slim bar with a dark band, a cocoa bean and a cream pinstripe.
- **BeefJerky**: a stand-up zip pouch with a window onto the jerky strips.
  - Original: a kraft label with smoke.
  - Teriyaki: a black label with an orange sauce swoosh and sesame seeds.
  - Hot Pepper: a red label with a chili and a flame.
- **TeriyakiBowl**: a black bowl with a sleeve in the base colour, a clear dome lid and rice.
  - Chicken: glazed chunks and green onion.
  - Beef: dark strips and sesame seeds.
  - Tofu: tofu cubes and broccoli. The sleeve tab colour changes with each variant.
- **EnergyDrink**: a slim green can with a diagonal flavour stripe.
  - Lime Surge: a lime stripe and a lime wedge.
  - Berry Blitz: a purple stripe and berries.
  - Citrus Volt: an orange stripe and a lightning bolt.
- **Lasagna**: a frozen-meal box with a photo of the layered slice on its front.
  - Classic Beef: meat sauce layers.
  - Four Cheese: yellow layers and four cheese dots.
  - Spinach: green layers and a leaf.
- **Vodka**: a tall pale-blue bottle.
  - Classic: a navy label, a white chevron and a silver cap.
  - Citrus: a yellow label and cap with a lemon slice.
  - Pepper: a black label, a red cap and chili pods inside the glass.
- **Wine**: dark red glass.
  - Cabernet: a Bordeaux bottle with a cream label and grapes.
  - Merlot: a Bordeaux bottle with a gold capsule and an oval label.
  - Pinot Noir: a sloped Burgundy bottle with a black capsule and a tall black label.
- **Beer**:
  - Lager: a gold can with a white band and a hop.
  - Amber: a long-neck amber bottle with a gold label.
  - Stout: a stubby near-black bottle with a cream label.
- **Melee weapons** (`gear_BoxCutter`, `gear_BaseballBat`, `gear_Crowbar`, `gear_FireAxe`): the geometry, bbox and pivot are identical to `weapon_boxcutter`, `weapon_bat`, `weapon_crowbar` and `weapon_fireaxe`. The colours moved toward the CSV hex values, and a warm rim and a blade glint were added.
- **ShockRifle**: an alien two-hand rifle.
  - Its grip is at (0,0), with the stock below and a receiver holding a teal power cell. A front grip takes the second hand.
  - The barrel has three `#33E699` coils and ends in a forked emitter with glowing tips.
  - Its bbox is `(-28,-186,30,50)`. `gearAngle` is -90, so the barrel points forward from the hip.
- **VodkaFirebomb**: the Classic vodka bottle held round the body (grip at 0,0), with a rag stuffed in the neck and an orange and yellow flame. `gearAngle` is 0.
- **SafetyVest** and **RiotArmor**: the same polygons and bboxes as `armor_vest` and `armor_riot`.
  - The vest uses the CSV `#E6801A` and has reflective stripes.
  - The riot armor uses `#262633` with a cold blue rim so the black plate reads.
- **AlienPlating**: has its own art, so it no longer borrows the riot armor. It uses the riot armor's bbox `(-52,-136,52,10)`.
  - Four overlapping chevron segments in `#4CCCB2` over a dark teal base, with glowing seams and a glowing core.

### Data model (`trunk/Assets/ClosingCrew/Scripts/Items/`)

- `ItemCatalog.cs`:
  - Holds `ItemKind` and the static table of IDs, flavours, variant notes, categories, notes, how-obtained text and gear hold angles.
  - Stats are always read from `GameConfig`. The vest and riot drop shares come from `LootDrop.VestShare`.
  - Provides `IdOf(ProductDef/WeaponDef/ArmorDef)`, `ProductId(def, variant)`, `TryParse(id, ...)` and the sprite-name helpers `world_`, `icon_` and `gear_`.
- `ItemDefinition.cs`:
  - A `ScriptableObject` that holds every pipeline element, plus the weapon and armor columns, the sprites and `gearAngle`.
  - `Product`, `Weapon` and `Armor` resolve the live GameConfig def.
  - `Validate()` lists every field that differs from GameConfig. Colours must match within 0.02 per channel.
  - **VodkaFirebomb has no `WeaponDef`.** Its `Weapon` is null and `Product` is Vodka. It validates against `FireDamagePerSecond`, `ThrowRange`, `ThrowSpeed` and Vodka's flags and colour.
- `ItemLibrary.cs`:
  - Loaded from `Resources/ItemLibrary`.
  - Provides static `Load`/`Reload`, `Get`, `Variants`, `For(...)` and `Icon(...)`. Each returns null, or an empty array, when the library, the item or its sprite is missing.

### Not verified in the container (no Edge, no Unity)

- **No real PNG render yet.** The SVGs were rendered with resvg on a 0.17-grey background to check the art, and the result looked as intended. The real PNG render through Edge has not been run, and Edge's `feMorphology` and `feTurbulence` output may differ slightly.
- **C# not compiled.** It was written against `UnityEngine` APIs only (`ScriptableObject`, `Resources.Load`, `ColorUtility`, `Mathf`) and reviewed by hand.
- **Gear alignment on the crew rig not checked.** The four melee weapons and two armors keep the old bboxes, so they should line up as before. `CrewBody.SetGear` still uses the old `weapon_*`/`armor_*` names until Batch 3.
- **ShockRifle hold angle (-90°) not tested** in the front and back views.
- **No `.asset` files built.** Batch 2 builds `Resources/ItemLibrary.asset` and the item definitions. The `.meta` GUIDs for the new scripts were generated here.
