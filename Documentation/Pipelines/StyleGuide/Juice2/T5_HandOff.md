# Juice Pass 2, T5 hand-off: items, weapons and armor (LEV-84)

**Owner:** Item Generation Agent · **Branch:** `ticket/LEV-84-juice2-items` · **Findings:** A23, A24, A25, A26, A27
(`AestheticsAudit.md`) · **Files touched:** `trunk/Tools/ItemArt/generate_item_parts.py`, `item_parts_weapons.py`,
`item_parts_armor.py`, `trunk/Assets/ClosingCrew/Scripts/Items/ItemVisual.cs`. No other file was changed. `CrewBody.cs`
needs no change.

The sprites are **not re-rendered** in this branch. Production renders need Edge on Windows, so `Art/Items/Parts/*.png`
and `parts.json` are untouched and must be regenerated together (steps at the end). Until then, Unity still shows the
old art.

## What I could check here (no Unity, no Edge)
- The generator runs clean: `--json-only` and `--svg-only` for all 323 sprites.
- I rendered previews with resvg (`/paperclip/work/tools/check84`: crew hold close-ups `zoom.py`, contact sheets, a
  simulated ortho-12 loot strip). resvg skips the `#jag` turbulence, so edges in the previews are clean where Edge's are jagged.
- I measured every sprite against the PlayMode art tests with `check84/stats.js` (resvg), before and after:
  - No world, gear or icon sprite falls under the 15 % / 7 % colour floor (`Lev65Sprites_RenderedAndReadThroughTheirInk`).
    The largest drop is `gear_Crowbar`, from 50 % to 35 %.
  - Every Motorcycle Helmet view is ≥ 19 % colour (test floor 15 %).
  - Weapon world sprites have 0 baked-shadow px (test < 20).
  - Product contact shadow is 1142 px in total (test > 200; it was 4636 before, because the new bone rim covers part of it).
  - Item and ammo shadow is > 150.
  - Crafted upgrades stay within 15 % of their base weapon's height.
  - `gear_VodkaFirebomb` pivotY is 0.104 (test < 0.12).
- C#: the runtime assembly and `ItemPipelineTests.cs` type-check against the player DLLs (`check84/compile50.sh`).

## A23: weapon ink is thinner than body ink
**Changed**
- `generate_item_parts.py:53-118`: a silhouette mode (`SIL`, `sil_width()`, `inked()`). Every weapon and armour drawing
  is drawn twice. The first pass is an ink underlay in which every shape becomes solid ink with stroke
  `max(sw, 2·SW − sw)`. The real drawing then goes on top. Each **outer** edge therefore shows exactly the crew's SW 7
  of ink (the underlay's outer half plus the shape's own inner half). Inside the drawing the underlay is hidden, so
  interior lines keep their 2.5-4 weight. Lines count as silhouette only if they are solid and ≥ 4 wide (hoses, wire
  stocks); open strokes reach SW and are not filled.
- It is applied in `build()` through `gear_draw()` (`:280`): to the gear, world and icon sprites of every Weapon and
  Armor, and to every armour body piece (`:338`).
- Gear canvases grow by `GEAR_PAD = 4` (`:250`, `:296`) so the heavier contour isn't clipped. Pivots come from
  `parts.json`, so they don't move in the world.

**Needs Unity:** the Lead Artist's StyleVerdict on `Gear_*` captures: the gear contour should equal the arm contour.

## A24: loot is hard to read at play zoom; the rings dominate
**Changed**
- `ItemVisual.cs:45-50`, `:122-129`, `:156-159`: **loot size.**
  - `LootScale()` scales the item's `Sprite` node (not the animated `Motion` bone, so the clips still squash and pop it)
    until its art is at least `LootLongSide = 0.62` world units long. That is 28 px at ortho 12 on a 1080p screen, the audit's rule.
  - The scale is capped at 1.7× (the Box Cutter, the smallest item, needs 1.7). Products come out about 1.48× and
    short weapons 1.4-1.7×; long weapons stay 1×.
  - The scale applies through `OnEnable`, `Apply` and `ApplyLootSize()`, behind a new `lootSize` toggle (default on).
  - Shelf stock and baskets are bare `ItemCard`s and keep their true size.
  - It does not follow `SetGlow`. `ItemPickup.Collect` turns the glow off, and the item would otherwise snap back to
    true size during its pickup pop.
- `ItemVisual.cs:63`: **ring alpha 0.6 → 0.4.** The field is renamed `glowAlpha` → `ringAlpha` because Build All reuses
  each prefab's existing `ItemVisual`, which would keep the old serialized 0.6. A read-only `glowAlpha` property keeps
  every caller and test compiling. Dark items still get the 1.45× boost (now 0.58).
- `generate_item_parts.py:248-249`, filter `#halol` (`:767`): **a 3-art-unit bone `#E8D8B0` rim** outside the black ink
  rim, on item world sprites only (no icons, gear or basket). 3 art units are 6 sprite px, about 2 screen px on loot at
  play zoom. The audit's "2 px" can't mean sprite px, which are about 0.3 screen px at play zoom.
  - The filter region is wider than `#halo`'s ±15 %, which clipped the rim on short and thin items.
  - World sprites get `WORLD_PAD = 5` more margin.
- Preview (resvg, simulated ortho 12 at 1080p): bottles, cans, the Box Cutter and the knives went from 8-15 px blobs
  to 20-30 px readable shapes. The ring sits under the item instead of carrying the read.

**Decision for the Studio Director:** the bone rim partly reverses your 2026-11-27 call, which replaced the cream halo
with black ink. The black ink rim stays inside it, but on the dark lot the bone line is what lifts the silhouette, and it
also shows on shelf stock. To turn it off, set `LOOT_RIM = None` (`generate_item_parts.py:248`) and re-render `world_`.
The loot scale and the 0.4 ring work without it.

**Needs Unity:**
- Re-capture `GameZoom_LootOnLot_Ortho12` and `17_LootAndHeldWeapons`.
- The ItemReview rows may now overlap, since products are about 1.5× wider. If they do, set `lootSize = false` on the
  review items or widen the row spacing. The builder isn't in my file list.

## A25: held weapons float beside the fist
**Cause** (reproduced in `check84/zoom.py`, which matches `Gear_Katana`, `Gear_Morningstar`, `Gear_ShockRifle` and
`Gear_Flamethrower`): the weapon draws on the far arm, behind the legs, and the 1.2× fist (about 29 × 42 units) covers
the whole grip. Nothing showed below the fist, and the blade or haft sprouted from its corner.

**Changed**
- `generate_item_parts.py:257-276`: **`GEAR_OFFSET` for every hafted weapon.** Each value is the smallest offset that
  shows ≥ 3 units of butt past the fist, clear of the leg, and ≥ 5 units of haft or grip between the fist and the head,
  at its catalog `gearAngle`. Crafted upgrades share their base weapon's offset.
- **Shock Rifle** (`:633-655`): it had no grip. It gets a raked pistol grip and a trigger guard (bbox maxx 30 → 31),
  and offset (−8, 0) so the receiver rides on the fist with the grip showing below it.
- **Flamethrower:** its grip is longer (`item_parts_weapons.py:162`, w 20 → 32), offset (−4, 0).
- **Gladius and Machete** grips are 8 units longer (`item_parts_weapons.py:401`, `:414`, bboxes `:43-44`) so the pommel
  clears the fist.
- **"Finger overlap on a front layer":** `CharacterLook` already draws `Hand_R` (order arm + 4) over `Weapon` (arm + 2),
  so with the grip under the fist the fingers overlap it. **No `CrewBody.cs` or sorting change is needed.**
- Preview: the Katana now shows its wrapped tsuka above the fist and the kashira below. The Morningstar, axes, bats and
  Glaive show their butt below the fist. The Gladius pommel shows below the fist.

**Needs Unity:**
- Re-capture the `Gear_*` dummy shots and `17_LootAndHeldWeapons` in the Down, side and back views.
- The fist model (−14..15 × −23..18.6 units round the pivot) comes from the Pistol capture and the hand part. If a
  weapon still floats, change only its `GEAR_OFFSET` pair: +x pushes the butt away from the leg, +y slides the hand up
  toward the head.
- The Swing clip rotates the whole Weapon bone, so the fit holds through the swing.

## A26: the alien gear teal doesn't match its own bolt
**Changed**
- `generate_item_parts.py:626-631`: `SHOCK_*` = the VFX shock greens `#E8FFF0 / #3CFF7A / #12B84A / #0A3A1C`.
  `TEAL` = `#3CFF7A` (it was `#33E699`).
- **Shock Rifle:** coils `#12B84A` with `#3CFF7A` lines, cell and emitter `#3CFF7A` / `#E8FFF0`, on a green-black alloy
  (it was blue-grey slate).
- **Alien Plating** (`:695`): `#12B84A` chevrons on `#0A3A1C`, with a `#3CFF7A` glow (it was teal `#4CCCB2`).
- Scoped rifle lens → brass `#C8A86A` (`item_parts_weapons.py:154`). Flamethrower pilot light → `#FFD23A` (`:179`).

**Needs Unity:** a side-by-side capture of the Shock Rifle firing next to its bolt (T6's VFX).

## A27: steel weapons and armor read cold blue-grey
**Changed**
- `generate_item_parts.py:119-136`, **`warm()`**, applied to all weapon and armour sprites through `gear_draw()`:
  - Every low-saturation blue-grey (hue 180-260°, saturation ≤ 0.25) keeps its lightness and takes the hue of
    `STEEL_LIT #B8B4A8`.
  - Slab shadows turn from black to a warm umber `#2A1A0E`.
  - The Shock Rifle, the Alien Plating and the Motorcycle Helmet (its navy paint, Gear Revision D5) are exempt.
  - This covers every hard-coded gunmetal, steel edge, plate and rim across the three modules without hand-editing
    about 150 literals.
- **Katana** (`item_parts_weapons.py:308-313`): blade `#B8B4A8` (GameConfig's `#CCD1E0` read cold), a solid
  `#5A5048` shadow flat, a warm hamon and a 4-unit warm rim. **Full Plate** is warmed by the pass.
- **Rims:** the cold rims (`COLD`) are gone. The weapons' `_rim` and the armour's `rim()` default to 4 units in
  `#E07A4A` (`item_parts_weapons.py:57`, `item_parts_armor.py:24`, `:74`). The Riot Armor rim is warm, and the base melee
  rims are 4 units wide.
- `BRIGHT` honed steel is warm `#F0E8DA`. The Tactical armour lenses are smoked amber `#8A7A5A` (they were teal).
- **Left cold on purpose** (data or paint identity colours, not steel):
  - the Vodka Firebomb glass and label: the Vodka product's CSV colour `#CCD9E6`
  - the Harpoon Gun barrel: GameConfig `#406680`
  - the Football Gear navy and the Motorcycle Helmet shell
  - To warm these too, the colours in GameConfig and the CSV would have to change. That's a call for the Game Director.

**Needs Unity:** captures of the Katana, Full Plate, Crowbar and Riot Armor under day and night grades.

## Render and build steps (Studio Director, Windows)
1. Merge `ticket/LEV-84-juice2-items`.
2. Re-render every item sprite. Every weapon and armour sprite and every world sprite changed, so render them all:
   `python trunk/Tools/ItemArt/generate_item_parts.py trunk/Assets/ClosingCrew/Art/Items/Parts`
   This writes 323 PNGs plus `parts.json` and needs Edge. Pivots and sizes change, so don't render only part of the set.
3. In Unity, run **Closing Crew > Item Pipeline > Build All** (or `-executeMethod
   ClosingCrew.EditorTools.ItemPipelineBuilder.BuildAllBatch`). It re-imports the pivots from `parts.json` and rebuilds
   the prefabs. The rebuilt prefabs get `ringAlpha` 0.4 and the loot size.
4. Run the PlayMode suite, especially `ItemSpriteArtTests`, `ItemPipelineTests` and `ItemGameTests`.
5. Re-capture: `Items/Captures/Gear_*`, `ItemLineup`, `Row*`, `GameZoom_LootOnLot_Ortho12`, and the requested
   `17_LootAndHeldWeapons.png`.

## Left undone
- The audit's "no item's long side under 28 px at ortho 12" is met in code (`LootLongSide`), but only a Unity capture
  can confirm it, since the camera's foreshortening of the card isn't modelled here.
- Saturated cold identity colours: see A27.
- Mobile: no new runtime cost. The rim and silhouette are baked into the textures (the sprites grow by about 10-20 px
  per side), and the loot scale is a one-time transform change.
