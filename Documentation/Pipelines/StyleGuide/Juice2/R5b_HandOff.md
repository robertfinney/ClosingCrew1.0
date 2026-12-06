# Juice Pass 2, Round 2, R5b: the two R5 test failures (LEV-105) — hand-off

**Owner:** Lead Artist. **Branch:** `ticket/LEV-105-crew-weapon-fix`, from `main` at `34d43816`.
**Fixes:** `ItemGameTests.Weapons_ShowOutsideTheCrewSilhouette_InEveryView` and `StyleGuideTests.CrewWearSlotPatchesAndShopperShadowsFollowTheBuild`.
**Kept from R5:** the 12-unit A18 contour, PAD 10, the profile armor art, the slot-coloured shoulder patch, and no ground rings. No art changed, so **no re-render is needed**.

Paths are relative to `trunk/`. `S/` = `Assets/ClosingCrew/Scripts/`. Unity was not run. The numbers below come from an offline replica of the test (`R5b_WeaponShareSim.py`, next to this file). It reads the rendered PNGs from `be713094` and reproduces the failing run exactly: **Box Cutter 19.8 % and 9 mm 57.6 %**, which the test printed as 20 % and 58 %.

## Files touched

| File | Change |
|---|---|
| `S/Characters/CharacterLook.cs` | Fix 1: the far arm's draw order (`OrderFor` and the `Slots` table) |
| `Assets/ClosingCrew/Tests/PlayMode/StyleGuideTests.cs` | Fix 2: the R5 test reads the side view it set |
| `Documentation/.../Juice2/R5b_WeaponShareSim.py`, **new** | the replica used to measure fix 1 |

## Fix 1: weapons hidden behind the body facing Down

- **Cause.** The weapon covers itself with nothing but the **far fist**, `Hand_R`.
  - Facing Down, the weapon is in the far (rig `_R`) hand. Its order was arm+2 (3), under the fist at arm+4 (5).
  - R5's A18 contour grew the hand sprite from 86 × 96 px to 110 × 120 px. At `HandScale` 1.2, the fist's ink now covers most of a small weapon's grip and body.
  - Hide only the far fist in the replica and the same frame shows Box Cutter 87 % and 9 mm 96 %. The hips, legs and torso were never the problem.
- **Options measured** (Down, male body; the test needs 35 % for the Box Cutter and 70 % for the 9 mm):

  | Option | Box Cutter | 9 mm |
  |---|---|---|
  | R5 as merged | 19.8 % | 57.6 % |
  | Fist without the A18 contour (hand in `NO_OUTER`, about a 10 px erosion) | 33.6 % | 74.2 % |
  | That plus the weapon nudged 0.015 out | 38.9 % | 77.8 % |
  | Pre-R5 art, for reference | 34.5 % | 75.9 % |
  | **Weapon drawn over the far fist (chosen)** | **87.2 %** | **96.4 %** |

  Dropping the fist's contour only brings the Box Cutter back to the pre-R5 knife edge, and it would undo A18 on every hand. Nudging the weapon moves the grip in every view and every attack swing. So I chose the draw order.
- **The change** (`CharacterLook.OrderFor`).
  - In the far arm block (behind the body), the order is now: sleeve +1, item +2, **hand +3, weapon +4**.
  - The near and front arm blocks are unchanged: weapon +2, item +3, hand +4. So the near fist still wraps the grip.
  - The `Slots` table's default (Down) orders match: Item 3, Hand_R 4, Weapon 5.
  - Everything else holds. The far arm, its weapon and item still draw behind the hips (8) and torso (14), as `CharacterPipelineTests` checks. The far fist still covers a carried item. The R5 shoulder patch (sleeve order) still draws under the weapon, item and hand.
- **Reach.** `EnemyLook.OrderFor` doubles `CharacterLook.OrderFor`, so a mob's pipe or baton in its far hand also draws over that fist now. That's the same reasoning, and it is consistent.
- **Look to check.** In front and 3/4 views, the far fist is shaded and mostly behind the hip. The weapon now crosses over it, so the hand reads as gripping from behind the handle. That's natural for a far hand. But it's a visual change for the Studio Director to judge in the captures.

## Fix 2: "front art squeezed": expected 0.74, got 0.90

- **The code is right; the test read the wrong view.**
  - The test turns the rig side-on (`Direction` Left, then Right), changes the armor, then waits two frames.
  - In those frames, `CrewBody.UpdateFacingVisual` (`S/Characters/CrewBody.cs:262-268`) turns the rig back to the crew's own facing.
  - 0.90 is exactly the `bodyX` of a 3/4 diagonal (`CharacterLook.cs`, `farSide ? 0.9f`). So the armor was read facing down-right or down-left, not side-on.
  - `ProfileArmorX` 0.74 is only applied in the side views, which is what R5 intended.
- **The change** (`StyleGuideTests.cs`, that one test only). After the two frames, the test turns the rig Left, then Right again, and checks `rig.View == Side` (as an `Assume`). Then it reads the Armor slot in the same frame. Both branches are unchanged: the profile art at x 1, or the front art at 0.74.

## Steps for the Studio Director (Windows)

1. Merge `ticket/LEV-105-crew-weapon-fix`.
2. No art render is needed: no PNG or `parts.json` changed.
   - Optional: **Closing Crew → Character Pipeline → Build All**, so the prefabs' baked orders match the `Slots` table. At runtime `ApplyDirection` sets every order anyway.
3. Run the PlayMode tests `ItemGameTests` and `StyleGuideTests`. Then run `CharacterPipelineTests` and `EnemyPipelineTests` too, since they assert layering.
4. Optional re-check of the replica, from the repo root: `python Documentation/Pipelines/StyleGuide/Juice2/R5b_WeaponShareSim.py`. It prints the R5 and R5b shares for the Box Cutter and the 9 mm.
5. Re-capture one crew member holding the Box Cutter, then the bat, facing Down and DownRight (`Game_Crew` or `CharacterLineup` with gear), so you can judge the weapon over the far fist.

## Not done

| Item | Why |
|---|---|
| Unity run, captures | This agent can't run Unity. Steps 3 and 5 above. |
| The replica covers Down only | That was the only failing view. The other views need 15 %, and the fix can only raise their share, since the far fist no longer covers the weapon. |
