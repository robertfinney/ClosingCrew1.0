# Juice pass 2 T5b: item test fixes after the LEV-84 render (LEV-89)

Branch `ticket/LEV-89-item-test-fixes`, from `main` at `6ebe21fe` (it has the LEV-84 render `b935a3ab`).
Files changed: `trunk/Tools/ItemArt/generate_item_parts.py`, `item_parts_armor.py`, `item_parts_weapons.py` and
`item_parts_misc.py`. `ItemVisual.cs` did not need a change. The sprites are **not re-rendered** here: production renders
need Edge on Windows.

## Why the tests failed

- **I7 variant test.** The A24 loot rim (`LOOT_RIM` `#e8d8b0`) is the same bone colour on every variant. It is 28-59 % of
  each product's "cue" pixels, the non-ink pixels that `MeanCueColour` averages, so it pulls the three variants' means
  together. The bowl's translucent dome also sits over the black ink halo now, which makes it one grey slab in every
  variant. The test stops at its first failure, so it reported only TeriyakiBowl1/2. Two more pairs were also below 0.06
  and hidden behind it: **EnergyDrink1/3 at 0.0435** and **Wine1/3 at 0.0507**. Wine3's black label is darker than the
  test's ink cut-off (luminance 0.12), so it dropped out of the mean entirely.
- **`icon_TacticalBodyArmor`.** At 128 px the set display (torso, arm, leg, helmet, boot and glove) gets the icon's heavy
  ink. About 80 % of its opaque pixels are pure ink, and the straps, pads and pouch flaps are darker than the 40-step
  colour threshold.

## What changed

| Sprite | Change | Before (Edge) | After (resvg) |
|---|---|---|---|
| TeriyakiBowl1-3 | Each lid gets an oval flavour sticker in its sleeve colour (gold, red or green). The black brand tab over the sleeve is now a thin ink brand mark. The lid shine is shortened so it stays clear of the sticker. | 0.049 / 0.069 / 0.079 | 0.099 / 0.131 / 0.153 |
| EnergyDrink1-3 | The flavour stripe is twice as tall (28 units, was 14). Citrus Volt's stripe is red-orange `#f05a1a` (was `#f08a1a`, close to Lime Surge). | 0.113 / **0.044** / 0.090 | 0.237 / 0.141 / 0.173 |
| Wine1-3 | Pinot Noir's label is blue-black `#2c3450` (was `#1e1a18`, below the ink cut-off). It still reads as a black label, with gold pinstripes and a cream capsule. | 0.124 / **0.051** / 0.075 | 0.122 / 0.209 / 0.165 |
| icon_TacticalBodyArmor | Applies the audit's D11 lighter strap and pouch accents. A light coyote webbing colour `WEB #8a7f5a` is used for the cummerbund strap, pouch flaps, MOLLE rows, chest and shoulder patches, and leg-guard straps (these were `TA_D` or `PAD`). The mag pouches are a lighter olive `TA_P #76805c` (was `TA_L`). | **6.7 %** | 10.1 % (about 9.5 % in Edge) |
| icon_RazorBat (7.1 %, within 10 % of the 7 % floor) | The razor blades are bigger (14 x 17, were 10 x 14). The tape bands are wider and lighter, and the grip is taped grey. | 7.1 % | 8.5 % (about 8.2 % in Edge) |
| proj_Bolt (15.6 %, within 10 % of the 15 % floor) | The fletching is dark tan `#7a6446` (was `#2a2420`, inside the ink tolerance). | 15.6 % | 26.8 % |

The pairs in "Before" and "After" are 1/2, 1/3 and 2/3. The cosmetic-variant rule holds: only flavour art changed, with
no stat, ID or base colour changes. No tight bbox changed: `--json-only` produces a `parts.json` identical to the one on
`main`, so pivots, sizes and prefabs stay as they are, and a partial re-render is safe.

**Note on the wording in `ItemCatalog.cs` (outside this ticket's files).** Wine3's `variantNotes` still says "black
label". The new label is a blue-black that reads black on screen. If you want the note to be exact, change it to
"blue-black label".

## How I checked it (no Unity, no Edge)

I rendered the generator's `--svg-only` output with resvg (`@resvg/resvg-js`) and measured each sprite with a Python
port of `ColourShare` and `MeanCueColour`. Run on the unchanged generator, this reproduces the Edge PNGs on `main`:
TeriyakiBowl 0.0481 vs 0.0487, EnergyDrink1/3 0.0443 vs 0.0435, Wine1/3 0.0505 vs 0.0507. Icon shares read about
0.3-0.6 points higher in resvg than in Edge, so the icon targets above allow for that.

**Full sweep after the change:**
- The lowest product variant pair is Lasagna1/3 at 0.083 (floor 0.06).
- Every sprite in `Lev65Sprites()` and the Motorcycle Helmet views is above its floor plus 10 %.

**Still low, but not covered by any colour test:** these are armour rig pieces (`gear_<ID>_<piece>`), so I left them
unchanged:
- `gear_MotorcycleLeatherSuit_hips` 5.6 %
- `gear_RoadWarrior_boot` 5.6 %
- `gear_HazmatSuit_boot` 10 %
- `gear_TacticalBodyArmor_forearm` 15 %
- `gear_TacticalBodyArmor_hand` 15 %

## Render and test steps (Windows)

1. Render only the changed sprites (bboxes are unchanged, so a partial render is safe, and the prefixes merge into
   `parts.json`):
   ```
   python trunk/Tools/ItemArt/generate_item_parts.py trunk/Assets/ClosingCrew/Art/Items/Parts world_TeriyakiBowl icon_TeriyakiBowl world_EnergyDrink icon_EnergyDrink world_Wine icon_Wine world_TacticalBodyArmor icon_TacticalBodyArmor gear_TacticalBodyArmor world_RazorBat icon_RazorBat gear_RazorBat proj_Bolt
   ```
   `gear_TacticalBodyArmor` also matches the `_back`, `_sleeve`, `_thigh` and other pieces. The AmmoBolts box has its
   own drawing and is unchanged.
2. In Unity, run **Closing Crew > Item Pipeline > Build All** (or `-executeMethod
   ClosingCrew.EditorTools.ItemPipelineBuilder.BuildAllBatch`).
3. Run the PlayMode tests `ItemPipelineTests` (especially `ProductVariants_TellApartAtGameZoom`) and
   `ItemSpriteArtTests` (especially `Lev65Sprites_RenderedAndReadThroughTheirInk` and
   `CraftedUpgrades_KeepTheirBaseWeaponsShape`).
