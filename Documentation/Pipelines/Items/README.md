# Item Generator Pipeline: Results

The [Item Generator Pipeline](Item%20Generator%20Pipeline.docx) draws every item in the Closing Crew ink style and turns each one into a prefab: one `ItemDefinition` per item, its world sprite, UI icon and (weapons and armor) crew-rig gear sprite. The Generation Agent drew the items, the Evaluator Agent reviewed them, and the Revisor Agent fixed what the Evaluator found. Full detail is in the [Generation Log](ItemGenerationLog.md), the LEV-65 [Gear Evaluation Report](GearEvaluationReport.md) and [Gear Revision Log](GearRevisionLog.md), the [Evaluation Report](ItemEvaluationReport.md), the [Revision Log](ItemRevisionLog.md) and the [Recheck Report](ItemRecheckReport.md).

![Lineup](Captures/ItemLineup.png)

## How to run it

1. Draw the sprites (Windows, needs Microsoft Edge): `python trunk/Tools/ItemArt/generate_item_parts.py trunk/Assets/ClosingCrew/Art/Items/Parts [name prefixes...]`. With prefixes only the matching sprites are rendered, and their `parts.json` entries are merged into the manifest. `--json-only` and `--svg-only` work without Edge.
2. In Unity: **Closing Crew > Item Pipeline > Build All** (batch: `-executeMethod ClosingCrew.EditorTools.ItemPipelineBuilder.BuildAllBatch`). It imports the sprites, builds the definitions, `Resources/ItemLibrary.asset`, the clips, the prefabs and `Scenes/ItemReview.unity`. It fails when a definition does not match `GameConfig`, a sprite is missing, or an armor has no art for a body part it covers.
3. Run the `ItemPipelineTests`, `ItemSpriteArtTests` and `ItemGameTests` PlayMode tests, then **Closing Crew > Item Pipeline > Capture Review Images** (writes `Captures/`).

## LEV-65: the new weapons, armor, crafting and merchant items, ammo, projectiles, u-boat cart and caravan

This pass draws everything the game added in `4691eea8` (weapons, armor, ammo), `5b724630` (crafting, u-boat carts) and `cf389362` (merchant caravan), which ran on placeholder boxes and colour blocks until now. All ids are `GameConfig`'s. No gameplay number, id, network table, HUD or event logic changed.

### What was drawn

The art lives in three modules next to the generator, which loads them at import time. They register through the generator's `item()`, `sprite()` and `display()`.

| Module | Sprites |
|---|---|
| `item_parts_weapons.py` | 26 weapons, each with `world_`, `icon_` and `gear_<ID>` (grip at 0,0, pointing up, like the first-pass melee weapons and the Shock Rifle): Pistol9mm, SubmachineGun, ScopedRifle (scope), Flamethrower (tank, nozzle, pilot flame), DoubleBarrelShotgun, CombatShotgun, RocketLauncher (warhead in the muzzle), Crossbow (bolt loaded), CompositeBow (recurve, horn tips), ThrowingKnives (a fanned bundle), RottenAvocados (bruised, oozing); Katana, GreatAxe, Morningstar, Warhammer, Axe, Glaive, Gladius; the crafted upgrades drawn over their base weapon with the same grip and length: SharpenedFireAxe (bright honed edge), SharpenedCrowbar (ground claw), RazorBat (razor blades taped into the barrel), BarbedWireBat (barbed wire wrap); merchant-only Chainsaw, Machete, NailGun, HarpoonGun. Guns put their grip, magazine and fuel tank on the drawing's +x side, which the catalog `gearAngle` (-75 to -80) turns downward. |
| `item_parts_armor.py` | 10 armors, each with `world_`, `icon_` (a set view: torso piece with its helmet and limb pieces), `gear_<ID>` (the torso piece on the rig's Armor slot) and **one piece per covered body part**, `gear_<ID>_<piece>`, drawn in the crew part's own frame: `head`, `head_side`, `head_back` (the helmet replaces the hair), `back` (torso from behind), `sleeve`, `upperarm`, `forearm`, `hand` (gloves), `hips`, `thigh`, `shin`, `boot`. A side suffix (`sleeve_L`) overrides one side: Road Warrior's single pauldron. |
| `item_parts_misc.py` | 12 single-variant items (`world_`, `icon_`): ToteBag, ClothStrips, Whetstone, RazorBlades, BarbedWire, DuctTape, Molotov (vodka bottle, burning cloth wick), Banana, BananaPeel, AdrenalineShot, MedKit, NapalmJar. 9 ammo boxes `world_Ammo<Kind>` / `icon_Ammo<Kind>` (Pistol, Rifle, Shells, Rockets, Fuel, Arrows, Bolts, Knives, Avocados). Projectiles `proj_<Style>` pointing +x (Bullet, Pellet, Arrow, Bolt, Rocket, Knife, Avocado), the rocket's `fx_smoke`, the flamethrower flipbook `fx_flame_0..` and the explosion flipbook `fx_blast_0..`. Props `prop_UBoatCart` (long side), `prop_UBoatCart_end` (end-on) and `prop_Caravan` (pivot at the counter's front edge). |

### Armor on the crew rig (all 8 directions)

The crew rig only drew torso armor. `ArmorDress` (Scripts/Characters) now dresses every body part `ArmorDef.covers` lists. It reuses the rig's own body-part slots rather than adding new ones, so the pieces keep the crew's 8-way layering (far limbs tucked behind the body), far-limb shading, limb scale and hit flash:

| Covers | Rig slots dressed |
|---|---|
| Torso | `Armor` (the gear sprite; its `back` piece seen from behind). Armor that leaves the torso bare (the motorcycle helmet) hides the slot. |
| Head | `HairFront` gets `head` / `head_side` / `head_back` for the view, `HairBack` is hidden. A full-face helmet (`ArmorEntry.hidesFace`: motorcycle helmet, tactical gas mask, full plate helm, hazmat hood) also hides the eyes and facial hair. |
| Arms | `Sleeve_L/R`, `UpperArm_L/R`, `Forearm_L/R`, and `Hand_L/R` when the armor has gloves |
| Legs | `Hips`, `Thigh_L/R`, `Shin_L/R`, and `Foot_L/R` when it has boots |

`CharacterLook.ApplyDirection` calls `ArmorDress.Apply` after every re-dress, so the pieces follow the facing. `CharacterRig.DressArmor` (called by `CrewBody.SetGear` and `GearMount`) puts the crew's own parts back when the armor comes off.

### Game integration (visuals only)

- **Catalog.** `ItemCatalog` has weapon and armor entries for every new `GameConfig` weapon and armor (`def = GameConfig.<id>`, notes, `gearAngle`, `covers`), and an `Items` table for the single-variant items: their item id is `ProductDef.id` and every variant number resolves to it, so `ItemSprites.Def(product, variant)` and `ItemSprites.Icon(...)` work for them. The shelf products keep their 3 variants. `ItemDefinition` gained `covers` (validated against `GameConfig`) and `pieces`.
- **Ammo loot.** `LootKind.Ammo` drops show their kind's ammo box instead of the olive box.
- **Projectiles.** `Projectile.BuildLook` puts the style's sprite on a camera-facing `ProjectileCard`: it points along the flight on screen, knives and avocados tumble, and rockets trail smoke. The Shock Rifle's bolt stays a Vfx.
- **Effects.** `FlamePuff` plays the flame and blast flipbooks on camera-facing cards. The flat spheres stay as the fallback without the library.
- **Props.** `UBoatCart.Build` and `MerchantCaravan.Build` show the cart (long side or end-on, whichever the camera sees more of) and the caravan as sprite cards. The deck, wagon and counter keep their colliders unseen, and `StallPoint` stays in front of the counter.
- The gameplay logic and the public signatures of these classes are unchanged. Without the `ItemLibrary`, every one falls back to its old placeholder.

### Build All, tests and captures

- **Build All** now also builds the prefabs for the 12 single items (`Prefabs/Items/<ID>`), fills armor `covers` and `pieces`, uses each weapon's own projectile speed, fills the library's ammo, projectile, effect and prop sprites, and fails on missing armor pieces or library sprites. With the 81 prefabs the review scene's rows wrap at three, with a new **Items** row, and the overview widens to fit them.
- **Tests:**
  - `ItemPipelineTests`: every `GameConfig` weapon, armor and item has a catalog entry under its id and a prefab. Single items resolve for every variant number. Every armor has art for each part it covers, and none for parts it leaves bare. The library has every ammo box, projectile, effect and prop. The prefab counts are now 36 / 32 / 13.
  - `ItemSpriteArtTests`: every new sprite is rendered and is not mostly ink. The ammo boxes and items keep the contact shadow. The crafted upgrades keep their base weapon's length. Every flipbook frame shares one canvas.
  - `ItemGameTests`: the hotbar icons of the single items. The armor covers the head, arms and legs in all 8 directions, Road Warrior is asymmetric, and taking the armor off restores the crew's parts. Ammo loot, projectiles, effects, the u-boat cart and the caravan use their sprites.
- **Captures** (Capture Review Images): the lineup and one close-up per row (the new weapons wrap over several `Row..._Weapons*` images, the items are in `Row..._Items`), `Gear_<ID>.png` for each weapon, and `Gear_<ID>.png` / `_side.png` / `_back.png` for each armor on the crew dummy. `AmmoProjectilesFxProps.png` shows the ammo boxes, projectiles, flipbooks and props.

### Render and build on Windows

The container that drew this has no Edge and no Unity. The art was checked with resvg previews (which skip the `#jag` turbulence) and the C# type-checked against the player DLLs. Render these part prefixes, then run Build All:

```
python trunk/Tools/ItemArt/generate_item_parts.py trunk/Assets/ClosingCrew/Art/Items/Parts world_ icon_ gear_ proj_ fx_ prop_
```

The prefixes `world_`, `icon_` and `gear_` cover the new weapons, armor and armor pieces (`gear_<ID>_<piece>`), the single items and the ammo boxes. They also re-render the first-pass items unchanged. To render only the new sprites, list their names: `world_Pistol9mm icon_Pistol9mm gear_Pistol9mm ...`.
