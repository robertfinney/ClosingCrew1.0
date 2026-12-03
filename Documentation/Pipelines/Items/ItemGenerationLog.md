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

## Batch 2 (LEV-26): item rig and animations, prefab builder, ItemReview scene, tests and captures

Branch `ticket/LEV-26-item-prefabs`, from `main` at 5f79008d (Batch 1 merged, sprites rendered).

### How to run (Windows, Unity 6000.6.5f1)

1. **Closing Crew > Item Pipeline > Build All**, or in batch mode `Unity.exe -batchmode -projectPath trunk -executeMethod ClosingCrew.EditorTools.ItemPipelineBuilder.BuildAllBatch -quit`. The batch exits with code 1 if any `ItemDefinition.Validate()` reports an error or a sprite fails to import. The Character and Enemy pipelines must have been built first, because the review scene uses `Character1` and `Enemy1`.
2. Run the `ItemPipelineTests` PlayMode tests.
3. **Closing Crew > Item Pipeline > Capture Review Images**, or `ClosingCrew.EditorTools.ItemPipelineCapture.CaptureAllBatch`. The images are written to `Documentation/Pipelines/Items/Captures/`.

### Item rig (`Scripts/Items/`)

- **`ItemPickup`** sits on every prefab root. It references the prefab's `ItemDefinition` and `ItemVisual`.
  - `InReach(point)` checks the pickup radius (1.2, measured flat).
  - `Collect()` plays Pickup with `Collected` set, so the item stays shrunk, then destroys the item after `ItemVisual.PickupLength`.
- **`ItemVisual`** holds the rig: `Root (ItemPickup, ItemVisual, Animator) > Shadow, Glow, Visual (CharacterBillboard) > Motion > Sprite`.
  - The sprite card stands upright facing the ortho camera, exactly like the crew. `depthBias` is 0.25 and the probe width follows the sprite.
  - **Shadow** is a soft ellipse lying flat on the ground (`Fx/item_shadow.png`).
  - **Glow** is a soft ring lying flat on the ground (`Fx/loot_glow.png`). Its colour is the CSV colour pulled 55 % toward the HUD gold, so dark items such as the Riot Armor still read. Its alpha pulses in code. `SetGlow(false)` turns it off for shelf, cart and basket use.
  - Shadow and Glow size is set on the renderers (sliced draw mode) at 0.9 × the sprite width, clamped to 0.3–1.1. This leaves the transform scale free for the clips.
  - `PlayUse()`, `PlayPickup(collected)` and `InState(state)` drive and query the animator.
- **`GearMount`** is on every weapon (6) and armor (3) prefab. It holds `slot` (Weapon or Armor), `gearSprite` (`gear_<ID>`), `gripPivot` (the sprite's imported pivot, normalised) and `holdAngle` (`ItemCatalog` `gearAngle`; armor uses 0).
  - `ApplyTo(CharacterRig)` and `Clear(rig, slot)` are the calls `CrewBody.SetGear` can use in Batch 3.

### Animations (`Art/Items/Animations/`)

There is one `Item.controller` with states **Idle** (default), **Pickup** and **Use**:

- Parameters: `Pickup` (trigger), `Use` (trigger) and `Collected` (bool).
- Pickup and Use are entered from Any State.
- Use returns to Idle on exit time.
- Pickup returns to Idle only when `Collected` is false, which is how the review replays it.

| Clip | Length | What it does |
|---|---|---|
| `Idle` | 2.4 s loop | Bobs the sprite 0.08 up. A slow ±3.5° 2D wobble rocks it about its base, so a flat sprite never spins edge-on. The shadow shrinks to 0.86 as the item rises. |
| `Pickup` | 0.45 s | Pops up 0.36 and swells to 1.3, then shrinks to 0 while rising. The shadow fades out by 0.3 s. The glow flares to 1.6, then goes out. |
| `Use` | 0.6 s | Eat, drink or put on: squashes to 1.22 × 0.78, stretches to 0.86 × 1.18, tips 18° toward the mouth, then settles. |
| `Use_Throw` | 0.95 s | Vodka Firebomb: a wind-up squash, then an arc 1.0 across and 0.55 up with two full spins. It bursts (1.5 → 0) on landing, then reappears in hand. |
| `Use_Swing` | 0.5 s | Melee weapons: winds back 40°, chops to −75°, follows through, then recovers. |
| `Use_Fire` | 0.4 s | Shock Rifle: kicks back 0.12 and up 10°, then settles. |

- **Use clip per item.** The base controller's own Use clip covers products and armor. The weapons get `ItemThrow`, `ItemSwing` and `ItemFire` `.overrideController` assets that replace Use, so every prefab has the same state names. `ItemVisual.StyleOf(def)` picks the controller.
- **Vodka.** The product's Use is the drink. Its throw form is the `VodkaFirebomb` prefab, which uses `Use_Throw`.

### Builder (`Editor/ItemPipelineBuilder.cs`)

1. **Imports** `Art/Items/Parts/*.png` with the pivots from `parts.json`, at PPU 400.
   - It uses the **same filter as the crew parts**: `CharacterPipelineBuilder` imports with trilinear filtering and mipmaps, not point filtering. Point filtering aliases badly when game zoom shows 400 PPU art about 9× smaller.
   - This is one constant, `ItemPipelineBuilder.SpriteFilter`, if the Studio Director wants point filtering.
2. **Draws** `Art/Items/Fx/item_shadow.png` and `loot_glow.png` in code and imports them.
3. **Creates** `Art/Items/Definitions/<ID>.asset` for all 33 items with `ItemPipelineBuilder.Fill`. Every value comes from `ItemCatalog` and the live `GameConfig` defs:
   - **Products:** the name is `Candy Bar (Peanut Crunch)`. Notes are the catalog note plus the variant note.
   - **Vodka Firebomb:** named `Vodka (thrown)`, as in WeaponStats.csv. Its values come from `FireDamagePerSecond`, `ThrowRange`, `ThrowSpeed` and Vodka's flags and colour.
   - **Sprites:** `world_`, `icon_`, and `gear_` for weapons and armor.
4. **Validates** every definition and checks its sprites. On any error it throws, which makes the batch exit with code 1.
5. **Builds** `Assets/Resources/ItemLibrary.asset` with the items in review order.
6. **Builds** the clips, `Item.controller` and the three overrides.
7. **Builds** the prefabs: `Prefabs/Items/CandyBar1`..`Beer3` (24), `Prefabs/Weapons/<WeaponID>` (6) and `Prefabs/Armor/<ArmorID>` (3).
8. **Builds** `Assets/ClosingCrew/Scenes/ItemReview.unity`.
   - It uses the same ortho camera (40°/45°) and dark lot ground as EnemyReview, plus darker row strips.
   - Products get one row each with the three variants side by side, followed by a weapons row and an armor row.
   - On the right are the crew dummy (`Character1`, input None), a customer (`Enemy1`, the customers' body, in Hold) holding the basket, and a cart spot.

### Generated files and in-place rebuilds (LEV-45, LEV-33 N4)

**The item prefabs, definitions, `ItemLibrary`, clips, `Item.controller`, the three overrides and `ItemReview.unity` are generated.** Change items in `ItemCatalog` (and the `GameConfig` defs) or in `ItemPipelineBuilder`, then run Build All. Do not hand-edit a value the builder sets: the next Build All writes it back.

Build All updates these files in place instead of recreating them, so a rebuild keeps every GUID and fileID and a rebuild with no changes leaves every file as it was:

- **Prefabs:** an existing prefab is opened with `PrefabUtility.LoadPrefabContents` and saved back. Children are matched by name and components by type; a missing one is added. Each child's local transform is reset before the builder sets it. A product loses a stray `GearMount`. Extra children or components added by hand survive.
- **Clips and overrides:** the `.anim` files and the `.overrideController` files are loaded and rewritten, not deleted and recreated, so their GUIDs stay the same.
- **`Item.controller`:** the parameters are written in a fixed order (`Pickup`, `Use`, `Collected`), which ends the parameter reshuffle. States are matched by name and transitions by target. Duplicates and unknown states or transitions are removed.
- **`ItemReview.unity`:** the existing scene is opened (not `NewScene`). Its root objects are matched by name (prefab instances also by source prefab). Roots the builder no longer makes are deleted, and the rest are put back in build order.

The first Build All after this change can still touch files built by the old builder (for example, the controller's parameter order). After that, a sprite-only change should only diff the affected sprites, definitions and prefabs.

**Check:** **Closing Crew > Item Pipeline > Check Build All Is Deterministic**, or `-executeMethod ClosingCrew.EditorTools.ItemPipelineRebuildCheck.CheckBatch`. It runs Build All twice, hashes every generated file and its `.meta`, and fails (batch exit code 1) with the list of files the second run changed. `ItemRebuildTests` (PlayMode) checks that in-place updates never pile up: one of each controller parameter, state and transition, overrides that replace only Use, no duplicate children or components on a prefab, and one of each root in the review scene.

### Review scene (`Items/ItemReviewDirector.cs`)

- **Built in `BuildDecor()` at Start.** Each item's UI icon sits in a `UiSkin` HUD slot frame (sliced `UiSkin.FrameSprite(Hud)` over the panel fill) to the left of the world sprite. A label plate below shows the ID, the name and the key stats from the definition. Row labels use the title font.
  - These pieces use UiSkin's runtime sprites and fonts and `ShoppingCart.Spawn`, so they are not saved in the scene. The capture tool calls `BuildDecor()` in edit mode.
- **Cart and basket:**
  - The cart is the game's `ShoppingCart.Spawn` loaded with two `ProductBox`es, so LEV-27's concave cart shows up here after the merge.
  - The customer holds the `basket` sprite in the rig's Item slot, hung so the handle sits in the hand.
- **Controls:**
  - **Tab** / **Shift+Tab** or **←/→** select an item, and **↑/↓** move to the same column in another row.
  - **E** equips the selected weapon or armor on the dummy and focuses the camera on it. Products answer "used, not equipped".
  - **U** plays Use and **P** plays Pickup.
  - **O** toggles the overview (ortho 8.6). **G** switches to game zoom (ortho 12).
  - The mouse wheel zooms (1.2–10), and **Z** resets the zoom.
- **HUD:** the header shows the full definition (kind, category, stats, colour swatch, notes), the current animator state and the dummy's gear.

### Captures (`Editor/ItemPipelineCapture.cs`)

All of these go to `Documentation/Pipelines/Items/Captures/`:

- `ItemLineup.png` shows the whole scene.
- `Row01_CandyBar.png` … `Row10_Armor.png` show each row close up.
- `Gear_<ID>.png` shows the dummy wearing each weapon and armor (9 images).
- `AnimationSheet.png` shows Idle, Pickup, Use (Candy Bar, Vodka), Throw, Swing and Fire at 6 frames each.
- `GameZoom_LootOnLot_Ortho12.png` shows all 33 items scattered round a crew member on the lot colour at ortho 12.

### Tests (`Tests/PlayMode/ItemPipelineTests.cs`)

- **Prefabs:** all 33 exist with the right names, in the right folders, with exact folder counts (24, 6 and 3). Each has ItemPickup, ItemVisual, Animator and controller, a billboard, a shadow and a glow.
- **Definitions:** every definition validates and is the same object as its library entry. Validation catches a drifted price.
- **Sprites:** every icon and world sprite is non-null and shown by its prefab.
- **Variants:** the three variants of each product have distinct sprites and textures, distinct flavours and identical stats.
- **Gear:** the gear sprites and `GearMount`s are correct for all 6 weapons and 3 armor, and Alien Plating has its own sprite.
- **Clips:** all clips exist, Idle loops, and the Use style mapping is correct.
- **Animation playback:** Idle bobs and wobbles, Use squashes and stretches and returns to Idle, and Pickup pops and shrinks. The firebomb arcs and spins, the axe swings and the rifle kicks. `Collect()` destroys the item.
- **Review scene:** it contains every item in order and in rows, plus the dummy, the customer with the basket and the cart with two boxes. E puts the Shock Rifle and Alien Plating on the dummy, products don't equip, and U plays Use.

### Scope and ownership

- **New files only:** `ItemVisual`, `ItemPickup`, `GearMount`, `ItemReviewDirector`, `ItemPipelineBuilder`, `ItemPipelineCapture` and `ItemPipelineTests`.
- `ItemDefinition`, `ItemLibrary` and `ItemCatalog` are **unchanged**.
- No gameplay, UI or net file was touched (those belong to LEV-27).

### Not verified in the container (no Unity)

- **C# not compiled.** It was checked by hand against the project's sources and Unity 6 APIs.
- **The builder, the tests and the captures have not been run.** No `.asset`, `.prefab`, `.anim`, `.controller` or `.unity` files are in this branch. The builder creates them on Windows.
- **Layout constants are untuned.** TextMesh line heights (`characterSize = lineHeight * 10 / 64`), the slot and plate sizes, the basket hang offset on the customer's hand and the capture framings were set from the sprite sizes in `parts.json` and still need a look in the captures.

## Batch 3 (LEV-27): game integration

The game now draws items with the pipeline's sprites. Every call site keeps today's primitive drawing as a fallback when `Resources/ItemLibrary`, the item or its sprite is missing.

### Shared helpers (`trunk/Assets/ClosingCrew/Scripts/Gameplay/`)

- `ItemSprites.cs`:
  - The game's lookups for world sprites, icons, gear sprites and hold angles, the firebomb and the basket.
  - It caches results per library, so it never allocates and OnGUI can call it every frame. It drops the cache when the library is rebuilt.
  - It rolls the variant (`RollVariant`, 1-3) and maps an unrolled 0 to variant 1 (`Shown`).
  - `Card(...)` makes a billboarded `SpriteRenderer`. `DrawIcon(rect, sprite)` draws a GUI icon through the sprite's rect UVs.
- `ItemCard.cs`:
  - A light billboard: it stands upright toward the camera and is stretched by 1 / cos(pitch), like `CharacterBillboard`, but it never raycasts.
  - It has an optional fixed slide toward the camera and an optional screen-space hold offset (for the customer's hand).
  - The view is computed once per frame for all cards.
  - This is a stand-in for Batch 2's `ItemVisual`, as the Studio Director asked. The two can be unified at merge.

### Product variants in play (cosmetic only)

- **Shelf** (`ProductContainer`):
  - Each of the 12 stock slots holds a unit (product and variant).
  - The variant is rolled when the truck's box is unloaded (`OnCompleted`).
  - `TakeUnit(out product, out variant)` takes a random unit and moves the top unit into the gap. The product mix is still random, as before.
- **Customer:** `basketVariants` runs in step with `basket`.
- **Loot:** `LootDrop.variant`. `Spawn(..., variant = 0)` rolls the variant when it is 0, which covers enemy drops.
- **Crew:**
  - `CrewMember.itemVariants` runs alongside `items`.
  - A purchase or an expired product rolls the variant. Picking up loot keeps the loot's variant.
  - Use, throw and death clear the slot's variant.
  - The new `DropItem(i)` drops the slot as product loot with the same variant. No key is bound to it yet; that is a Game Director decision.
- **LAN, protocol 5** (`GameConfig.NetProtocolVersion`): the variant byte is sent with every crew item, every customer basket item and every product loot spawn. Each shelf also sends its units, one byte each (`NetDefs` product id << 2 | variant), after its stock.

### Visuals

- **Loot:** the world sprite on a card that bobs over the gold glow. Only the primitive fallback spins.
- **Shelves:** product world sprites standing on the shelf in two rows, each showing its unit's variant. A sprite is only reassigned when the unit changes.
- **HUD:**
  - Hotbar: the W slot shows the weapon icon, the A slot the armor icon, and slots 1-3 each unit's variant icon. A charging Vodka shows the firebomb icon.
  - Labels, key hints and the throw charge bar are unchanged.
  - The service desk panel shows the current product's three variant icons, since a purchase gets one of them.
  - The loot `[E]` prompt draws the item's icon above its label.
- **Equipped gear** (`CrewBody.SetGear`):
  - The `name.Contains` chain is gone. Gear comes from the library's `gearSprite` and `gearAngle`, so the Shock Rifle and Alien Plating show their own sprites.
  - While any item key charges a Vodka throw, the hand shows `gear_VodkaFirebomb`.
  - Without the library it falls back to the character library's sprites by catalog ID, which matches the old behaviour.
- **Customer basket:**
  - A billboarded `SpriteRenderer` at screen-right of the customer, at hand height. It slides 0.6 toward the camera so it draws over the body card, whose slide is at most 0.5.
  - It shows `basket_empty` while the basket is empty and `basket` once it holds a product.
  - It is held from when the customer enters until they pay, leave, die or are abducted.
- **Cart** (`ShoppingCart.Spawn`):
  - An open-top wire basket: a floor (top at y 0.54) and four 0.03-thick `CartWire` walls. The back rim is at 1.0, the sides at 0.9 and the front at 0.8.
  - First-layer boxes (y 0.55, 0.39 tall) stand on the floor, inside the walls, and stick out above the front rim.
  - The handle, base and wheels are unchanged. LAN clients build the cart with the same `Spawn`.

### Data model changes (additive only)

- `ItemLibrary` gets the new fields `basket` and `basketEmpty` and a static `Basket(bool empty)`.
- **The Batch 2 builder must fill them** from `Art/Items/Parts/basket.png` and `basket_empty.png`. Until it does, customers keep the red box basket, and `ItemGameTests.CustomerBasket_IsABillboardedSprite` fails with "ItemLibrary.basket is not set by the builder".

### Tests

- New file: `Tests/PlayMode/ItemGameTests.cs`. It checks:
  - Loot uses a sprite (with the glow kept).
  - The hotbar, the loot prompt and the firebomb resolve an icon for every product variant, weapon and armor.
  - `SetGear` gives the Shock Rifle and Alien Plating their own sprites and angle, and shows the firebomb while a throw charges.
  - The customer basket is a billboarded `SpriteRenderer`, using `basket_empty` and then `basket`.
  - The cart is open-topped: rays from straight above, and along the camera's view, onto slots 0 and 1 hit the box, not the cart.
  - Shelf units keep their variant when taken.
  - A variant survives the trip from shelf to customer, and from loot to slot to drop to slot.
- Updated tests:
  - `CartLoadingTests`: first-layer boxes sit between the floor and the rim.
  - `LanMultiplayerTests`: the variants of a crew item, a basket item, product loot and shelf units come across.
  - `CrewGameTests`: the expected gear sprite is the library's `gear_*` when it is built, otherwise the old name.

### Verified / not verified

- **Type-checked, not run.** The runtime assembly and the changed test files compile with Roslyn against the Windows player's managed DLLs. Unity has not been run, so the tests have not run.
- **Not seen in Unity:**
  - Sprite sizes on the shelves and in the hand.
  - Whether the 0.6 slide keeps the basket in front of the body.
  - Wire-tile tiling on the thin walls.
- **LAN risks:**
  - Protocol 5 cannot join a protocol 4 game; the version check refuses it.
  - Each snapshot grows by up to 13 bytes per shelf, plus 3 per crew member and 1 per basket item. Snapshots are reliable-fragmented.
  - A client shows a customer's basket from spawn, while the host only shows it once the customer is inside (`entered` is not replicated).
- **OnGUI:** the new icon calls allocate nothing per frame. The loot label's existing string concatenation is unchanged.

## LEV-65: new weapons, armor, crafting and merchant items, ammo, projectiles, u-boat cart and caravan

Branch `ticket/LEV-65-new-gear-art`. The [README](README.md#lev-65-the-new-weapons-armor-crafting-and-merchant-items-ammo-projectiles-u-boat-cart-and-caravan) has the full summary.

- **Art modules:** the generator loads `item_parts_weapons.py` (26 weapons), `item_parts_armor.py` (10 armors with their `gear_<ID>_<piece>` body-part pieces) and `item_parts_misc.py` (12 single items, 9 ammo boxes, 7 projectiles, smoke and the flame and blast flipbooks, 3 props). They register through the new `sprite()` (pieces, projectiles, effects, props drawn as is) and `display()` (an armor set's world sprite and icon) hooks.
- **How it was checked:** `--json-only` builds clean. Contact sheets and a crew compositor (front, side and back, with armor pieces on the bones) were rendered with resvg. resvg skips the `#jag` turbulence, so the Edge render will be slightly rougher. The colour-share and size thresholds in `ItemSpriteArtTests` were calibrated on those resvg renders. The runtime, editor and test C# type-check against the player DLLs; the only editor errors are the known Unity 2021-vs-6 API differences in files this pass did not touch.
- **Not verified here (needs Windows):** the Edge render, Build All, the PlayMode tests and the captures.
