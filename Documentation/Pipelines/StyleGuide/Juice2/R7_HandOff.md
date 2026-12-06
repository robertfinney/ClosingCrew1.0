# Juice Pass 2, Round 2, R7: Item leftovers (LEV-104): hand-off

**Owner:** Item Generation Agent. **Branch:** `ticket/LEV-104-items-r7`, from `main` at `4379af5b` (LEV-89 and R5 are merged).
**Closes:** A24 (loot size, bone rim, ring size), A25 (finger overlap), A27 (slabs `#5A5048`, helmet rim), the A23 leftovers, and R5's D20 for the item renderer's own copy of the defs.
**Measured against:** area 5 in `EvaluationRound1.md` §1.1. The four bar items are: weapons named from their outline at ortho 7, gear contour = body contour, held weapons sit in the fist, and no cold hue except the alien gear.
**The user's decisions followed:** no ground ring under any character. The loot glow ring under items isn't a character ring, and it stays at alpha 0.4.

Paths are relative to `trunk/`, and `S/` = `Assets/ClosingCrew/Scripts/`. This agent can't run Unity or Edge. I generated the SVGs with `--svg-only`, then rendered and measured them with **resvg**. resvg crashes on the `#jag` displacement filter, so the previews and numbers below were rendered without the jag wobble. Edge output will differ slightly (LEV-89 saw about −0.5 points of colour share). Previews are in `R7_Previews/`.

## Files touched

| File | In R7's row? |
|---|---|
| `Tools/ItemArt/generate_item_parts.py` | yes |
| `Tools/ItemArt/item_parts_weapons.py` | yes |
| `Tools/ItemArt/item_parts_armor.py` | yes |
| `S/Items/ItemVisual.cs` | yes |
| `S/Editor/ItemPipelineBuilder.cs` | yes |
| `Documentation/.../Juice2/R7_GripFingers.patch`, **new, not applied** | no. It is a patch for `S/Characters/CrewBody.cs` (outside the row, see A25). |
| `Documentation/.../Juice2/R7_HandOff.md`, `R7_Previews/*.png`, **new** | docs |

No test file was changed. The `Tests/` folder isn't in R7's row.

---

## A24: loot size, bone rim, rings sized to the scaled sprite

**`LootLongSide` 0.62 → 0.63.**
- Where: `S/Items/ItemVisual.cs:46`.
- 0.62 measured 27.9 px against the 28 px rule. 0.63 is 28.4 px at ortho 12 / 1080p.
- `LootScaleMax` 1.7 → 1.75 (`:48`), because the Box Cutter now needs 1.73.
- In the resvg measure, every loot item reaches 0.630 wu and none hits the cap.

**Bone rim 3 → 6 / 8 art units.**
- Where: `generate_item_parts.py:261-272` and `:414`.
- The width is set per kind, for about 2 screen px. At ortho 12 / 1080p, 1 art unit = 0.225 px before loot scale.

  | Kind | Rim | Loot scale | On screen |
  |---|---|---|---|
  | Products, ammo, single items | 6 units | about 1.5 | 2.0 px |
  | Weapons and armour | 8 units | 1 (long weapons) to 1.75 (Box Cutter) | 1.8-3.2 px |

- `WORLD_PAD` 5 → 10, and `ItemVisual.WorldSpriteMargin` 0.07 → 0.095 to match (`ItemVisual.cs:51`). Every `world_` sprite grows by 10 px per side, and the pivot stays at the base.
- Not changed: the rim colour `#E8D8B0`, and no rim on icons, gear or the basket.

**Side effects of the wider rim, both fixed:**

1. **The rim hid the product contact shadow** (24-product total 145 px, against the test's > 200).
   - `ground()` now takes a `depth` (`generate_item_parts.py:188`). On rimmed world sprites it reaches 4 units past the rim (`:415`).
   - Now: 5067 px. Before T5 added the rim it was 4636 px.
2. **The rim pulled the product variants together again.** Lasagna 1/3 fell to 0.057 and Beer 1/2 to 0.056, against the I7 floor of 0.06. LEV-89's approach was used again: grow the flavour blocks, not shrink the rim.
   - **Lasagna:** the lid takes the flavour colour (`:586`). The beef panel is `#6a2410` (`:464`); it was `#3a1a10`, which counted as ink.
   - **Amber beer:** the label is red with a gold stripe (`:672`); it was gold, like the Lager can.

   | Variant pairs (lowest per product) | Before R7 (rim 3) | After R7 |
   |---|---|---|
   | Candy Bar | 0.110 | 0.072 |
   | Beef Jerky | 0.098 | 0.073 |
   | Teriyaki Bowl | 0.101 | 0.074 |
   | Energy Drink | 0.142 | 0.101 |
   | Lasagna | 0.084 | 0.082 |
   | Vodka | 0.167 | 0.109 |
   | Wine | 0.116 | 0.076 |
   | Beer | 0.100 | 0.079 |

   Every product is at least 20 % over the 0.06 floor.

**Rings sized to the scaled sprite.**
- `ItemPipelineBuilder.ShadowWidth` (`S/Editor/ItemPipelineBuilder.cs:703-708`) multiplies the sprite width by `ItemVisual.LootScale` (it used the unscaled width). `GlowWidth` follows it.
- The caps grew in proportion: `ShadowMax` 0.6 → 0.75 and `GlowMax` 0.8 → 1.0 (`ItemVisual.cs:38`).
- `GlowAndShadow_CappedToTheFootprint_NoSlicedSeam`, simulated: glow > shadow everywhere (glow/shadow ≥ 1.33), and the widest glow is 1.0 against the product glow 1.0, within the 1.8× limit.

**D20 (R5's renderer fix, in the item renderer's own copy).** Items don't import `gp.render`, so this was applied here.
- `defs_for()` (`generate_item_parts.py:862`) gives every filter (`#jag`, `#halo`, `#halol`, `#haloi`) a `userSpaceOnUse` region covering the whole canvas. The old −10 / −15 % regions clipped the ink and the rim on thin items.
- The hatch line is centred in its tile (`x = HATCH/2`).
- The hatch spacing stays 4.5, because items are drawn smaller than the crew.

## A25: finger overlap

**Art.** `generate_item_parts.py:298-367, :396-401`.
- Each held weapon gets a new piece, **`gear_<ID>_fingers`**: four curled fingers across the grip, white for the skin tint, with the hand part's 0.4 slab and creases.
- It is drawn in the gear sprite's frame, with the same `GEAR_OFFSET` and the **same pivot** (the fist centre), so it rides the Weapon part's transform unchanged.
- The fingers reach `FINGER_OVERLAP` 2.5 units (5 sprite px) past the grip's ink on both sides. The tips show wrapping the haft where it leaves the fist.
- How the grips were placed (`FINGERS`):
  - **Hafts and stock wrists:** their centre and half-width were measured on the row through the fist centre of the resvg render.
  - **Pistol grips** (Pistol, SMG, Flamethrower, Rocket Launcher, Harpoon, Shock Rifle, Nail Gun): `fingers_on_pgrip()` puts the fingers across the `_pgrip` polygon's axis, at its closest point to the fist.
- 28 weapons get fingers. **None** for the Chainsaw (loop handle) or the thrown weapons (Throwing Knives, Rotten Avocados, Vodka Firebomb), which the hand holds round rather than across.
- Preview: `R7_Previews/A25_GripFingers.png`. Each weapon is shown at its catalog `gearAngle` in the hand frame (1.2× hand, Weapon at (0.005, −0.065)).

**Data.** `ItemPipelineBuilder.cs:121, :260-263`: Build All puts the sprite on each weapon's `ItemDefinition.pieces` as `"fingers"` (`FingersPiece`).

**Runtime: the patch, not applied.**
- Why it's needed: the finger layer must draw over `Hand_R`, and the only code that can place it is `S/Characters/CrewBody.cs`, which isn't in R7's row. The audit says CrewBody changes go to the Studio Director as a follow-up.
- `R7_GripFingers.patch` (+44 lines, `git apply --check` passes on `main`) adds a `GripFingers` SpriteRenderer under the Weapon part:
  - It takes Hand_R's sorting layer, order, colour (skin tint and far-arm shade) and material (hit flash).
  - It is nudged 0.002 toward the camera to win the sorting tie with the hand. Every other order in the arm block is taken by a body part.
  - It shows only while the weapon and the hand show. It is set in `ApplyGear` and synced at the end of `LateUpdate`.
- **It has not been compiled.** Apply it with `git apply Documentation/Pipelines/StyleGuide/Juice2/R7_GripFingers.patch`.
- Until it is applied, the art and data are inert, and A25 stays open. Everything else works without the patch.

## A27: warm slabs and the helmet rim

**Slabs.** `generate_item_parts.py:126-153`.
- `warm()` turns each black slab into a `mix-blend-mode:multiply` of `STEEL_SHADOW #5A5048`.
- The opacity is scaled by `SLAB_GAIN = 0.8/0.38`, so the usual 0.38 slab turns lit steel `#B8B4A8` into exactly `#5A5048`. Before, `#2A1A0E` at 0.38 left it at `#827A6E`.
- A multiply only darkens: dark paint keeps its hue and never lifts toward the umber.
- The exempt gear is unchanged (Shock Rifle, Alien Plating, and the Motorcycle Helmet's navy paint).
- Preview: `R7_Previews/A27_Slabs_Before.png` / `_After.png`.
- Cost: dark guns lose some colour share (Pistol 0.226 → 0.178, SMG 0.287 → 0.195). Every `Lev65Sprites()` entry and helmet view is still above **its floor +10 %** (LEV-89's margin rule):

  | Lowest sprites | Colour share | Floor +10 % |
  |---|---|---|
  | `gear_Pistol9mm` | 0.178 | 0.165 |
  | `icon_TacticalBodyArmor` | 0.092 | 0.077 |
  | `icon_RazorBat` | 0.086 | 0.077 |

- The Crowbar light share is 0.60 (test ≥ 0.25). The Sharpened Crowbar is still no redder than the Crowbar.
- **Check in Edge:** headless Edge supports `mix-blend-mode` in SVG, but confirm the slabs aren't flat `#5A5048` patches. If they are, the blend didn't apply.

**Helmet rim.** `item_parts_armor.py:266`: `MH_RIM #8A96B0` → `#ABA48F`, the warm-steel mapping of the same lightness.

## A23 leftovers

- **`dot()` / `flat()`** (`generate_item_parts.py:99-113`): a solid one (opacity 1, not ink) now joins the silhouette underlay with the outer ink of a shape drawn at SW (SW/2 past its edge). Glows, tints and the contact shadow (opacity < 1) stay unlined. Rivets, lenses and studs on outer edges now carry the contour. No sprite grew past its canvas (the edge-touch count is unchanged).
- **Knife pommel** (`item_parts_weapons.py:275`): it was a raw `<circle>` with a 2.5 stroke. It is now a `path` ring (sw 4), so it gets the SW 7 underlay.

---

## What needs Unity / Windows

1. Merge `ticket/LEV-104-items-r7`.
2. *(Studio Director's call)* Apply the CrewBody patch for A25: `git apply Documentation/Pipelines/StyleGuide/Juice2/R7_GripFingers.patch`.
3. Re-render **all** item sprites. Every world, gear and icon sprite changed (rim, pad, defs, slabs), and there are 28 new `gear_*_fingers` sprites (323 → 351 PNGs):
   `python trunk/Tools/ItemArt/generate_item_parts.py trunk/Assets/ClosingCrew/Art/Items/Parts`
4. Run **Closing Crew > Item Pipeline > Build All**, or `-executeMethod ClosingCrew.EditorTools.ItemPipelineBuilder.BuildAllBatch`. It re-imports the pivots, rebuilds the rings at the scaled size, and fills the `fingers` pieces.
5. PlayMode: `ItemSpriteArtTests`, `ItemPipelineTests` (especially `ProductVariants_TellApartAtGameZoom` and `GlowAndShadow_CappedToTheFootprint_NoSlicedSeam`), and `ItemGameTests`.
6. Re-capture:
   - `GameZoom_LootOnLot_Ortho12`. Check that the rim reads at about 2 px, that the loot reaches ≥ 28 px, and that the ring sits round the scaled item.
   - `17_LootAndHeldWeapons`, plus `Gear_*` in the Down, side and back views. Check that the fingers draw over the fist, take the skin colour and the far-arm shade, and flash white on a hit.
   - `ItemLineup`, `Row*`.

## Left undone / risks

- **A25 needs the patch** (see above). Without it, area 5's "held weapons sit in the fist" stays partly open.
- **Sorting tie:** the finger layer shares Hand_R's sorting order and relies on the 0.002 camera-ward offset. If the project's transparency sort mode ignores that offset, flicker is possible. The fallback is order `hand + 1`, but that ties with the far thigh (order 6) when the right arm is the far arm.
- **The ItemReview rows** may overlap more (loot is about 1.5× and the rings are bigger). `ItemReviewDirector.cs` (slot 0.62) isn't in my row. Widen its spacing there, or set `lootSize = false` on the review items.
- **Catalog armour side art** (R5's `gear_<ID>_side` contract) isn't drawn. It belongs to A7 (area 3), not R7's row.
- **Numbers come from resvg without `#jag`.** Edge with the jag may differ by about ±0.5 points. The smallest margins are the pistol's 1.3 points over floor +10 %, and Candy Bar's 0.012 over the 0.06 variant floor.
