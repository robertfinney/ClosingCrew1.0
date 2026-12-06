# Juice Pass 2, Round 2, R1: HUD layout, player-safe zone, arrows, plates and text (LEV-97)

**Owner:** UI/UX Designer
**Branch:** `ticket/LEV-97-hud-layout` (from `main` at `2ebd3ccd`)
**Files touched:** only the R1 row in `EvaluationRound1.md` §4: `S/UI/GameHUD.cs`, `S/UI/UiSkin.cs`, `S/UI/RosterScreen.cs`, plus this note.
**Closes:** D1, D2, D8 (panels), D9, D10, D11, D12, D13, D14, D17 (the UiSkin/GameHUD part), D21; A15, A16 (roster), A38.
**User decisions applied (2026-12-06):** Q2: the boss bar stays at the **top**, and while a boss is alive the ribbon collapses to **one row with a "+N" chip**. No rings were touched.

> **Not compiled.** This agent can't run Unity or a C# compiler, so the code was checked by reading only. Please compile first; any error should be a typo-level fix inside these three files.
> The hotbar drag-and-drop logic (`UpdateSlotDrag`, `TryStartDrag`, `SwapSlots`, `SlotAt`, `slotRects`, `scale`) is unchanged. Only the hotbar's drawing and its x position changed. `HotbarDragTests` reads `slotRects` and `scale` by reflection, and both still exist with the same names and types.

`S/` = `trunk/Assets/ClosingCrew/Scripts/`. Line numbers are on the branch.

---

## 1. What changed, per item

### D1 (Critical): the player-safe zone and the top-centre stack
- **Safe zone.** `GameHUD.SafeZone` (`S/UI/GameHUD.cs:1466`) is `x ∈ [vw/2−220, vw/2+220]`, `y ∈ [vh/2−300, vh/2+80]`, which is x 740-1180, y 240-620 at 1080p. Nothing in the HUD is drawn there now: no panel, ribbon, bar, popup or edge arrow.
- **Why the dial had to give way.** The old stack was dial + day plate (to y 214), then the ribbon, then the boss bar. Even one ribbon row (70 px) reached y 284, which is inside the zone. The evaluator's two proposed fixes (Q2a and Q2b) also ended inside it (about y 312 and about y 366). Moving the boss bar alone wasn't enough, so the cluster is re-laid out (`DrawClockAndEvents`, `GameHUD.cs:1507`):
  - The **day plate** now sits **left of the dial**, and the **mutator** sits **right of it** on a small red-ruled plate. They are beside the dial instead of stacked under it. Both stay clear of the dial's ring and the moon, so A14 still holds.
  - The **dial** shrinks from 172 px down to at least 112 px, only as far as the ribbon and the boss bar need. Its phase and timer labels scale with it. It shrinks at once (so the stack never reaches the player) and eases back up when the room returns.
  - The **ribbon** fills the room that's left. Its rows tighten down to the 18 px type floor (a 20 px row pitch). Any events that still don't fit fold into a **"+N" chip** (`EventChip`, `:1583`) at the right end of the last row. The newest events are the ones shown.
  - **While a boss is alive (Q2):** the ribbon is one row, showing the newest event plus a "+N" chip for the others. The **boss bar** sits under it, at the top.
- **Boss bar** (`DrawBossBar`, `:1605`): 60 px tall (was 76). The name and the state ("CHARGING …!" / "STUNNED x2 - HIT IT NOW!") share one line *inside* the panel, with the name on the left and the pulsing state on the right. The health bar is under them. **The state line no longer hangs below the panel over the player tag.** The strings are built once per boss kind and state (`BossTitle`, `BossState`).
- **Worked budgets at 1080p.** The cluster always ends at y ≤ 234:

  | Case | Dial | Ribbon | Boss bar | Bottom |
  |---|---|---|---|---|
  | No events | 172 | — | — | 184 |
  | 1 event | 148 | 70 | — | 234 |
  | 3 events | 112 | 106 (3 rows at about 19 px) | — | 234 |
  | Boss + any events | 112 | 42 (1 row + "+N") | 60 | 234 |

- **Name tags** (`:2356`): a tag under a HUD panel is now **hidden**, not pushed down onto the body. When the tag is hidden, the health bar gets a 2 px **slot-colour rim**, so the crew member is still named by colour. If the bar itself is under a panel, it is hidden too.
- **Level-up card** (`:2240`): moved from screen centre (y 300, inside the safe zone) to the right side under the checklist, at 460×136.

### D2 / A15: edge arrows stay on the edge rail
`DrawEdgeArrows` (`:347`), with helpers `RailPoint`, `RailDistance`, `ArrowFits`, `MergeArrow` and `MergeClose` (`:265` onward):
1. Each arrow is projected onto the screen-edge rail (inset 34 px). Arrows closer than 40 px then merge **across colours**: counts add up and **red (enemy) wins**.
2. Placing an arrow: if its spot is under a panel, it **walks along the rail**, nearest spot first, both ways, up to 420 px. It steps in **no more than 48 px** (insets 34, 58 and 82). A spot only counts as free if the arrow **and its count badge** are clear of every blocker **and** the safe zone. An arrow that finds no free spot joins the nearest arrow already placed. Arrows are never drawn at a blocked spot (the old fallback did that).
3. After placement, arrows that ended up close **merge again**, still across colours with red winning.
4. The badge is tested against the blockers again. If a panel is in the way, it moves to either side of the arrow along the rail.
- Placement now runs once per frame, on the Repaint pass only.

### D10 / A36: interaction plates
`WorldLabel` (`:495`) now builds the **full 34 px plate** first, then:
- clamps it inside a **12 px screen margin** (`PlateMargin`) on all four sides;
- tests the **whole plate** against the blockers (the old test used a rect 8 px shorter);
- hides the plate if it can't fit.

The task progress bar and the loot icon now position from the drawn plate (`lastPlate`), so they follow a clamped plate.

### D9: huddle hint
The huddle key hint (`:1175`) and the WebGL "keep this tab in front" warning are drawn with the new `PlatedText` (`:529`): a 60 % ink plate sized to the text. The plate is also registered as a blocker, so world prompts keep off it.

### D11: text that clipped or was too small
- **Hotbar** (`DrawHotbar`, `:1834`; `HotbarWidth` = 720, `:1949`). The panel is 80 px wider, so the money and weapon column is **182 px** (was 102). The weapon name has its own 28 px line, and "(3/3)" became **weapon pips** under the name, because it read like ammo.
- **Ammo** (`:1883`): "0/120" is on a 70 % ink strip, in the bold key-cap face at up to 18 px (never under 14). It is cached per value (`AmmoLabel`).
- **Item and armor slot labels:** they get a 24 px line instead of 20, and the full name shrinks to 14 px and then ellipsizes. The `Abbrev(…, 11)` cut is gone.
- **U-boat cart panel** (`:1334`): 60 px taller (660), with cells 100 px tall. Item names and "store from you" names are **two-line wrapped, 14-15 px** (`tinyWrap`), with no `Abbrev` cut ("Razor Blad." is gone). The width is capped so the panel never enters the safe zone at 4:3, and the cells size to fit.

### D12: flavour line crossfade
The two lines no longer share the rect. The old line fades out over 0.4 s while rising 10 px, then the new one fades in over 0.4 s. The 60 % ink backing stays, and its width eases from the old line's width to the new one's.

### D14 / A38: Game Over
`UiSkin.SoftBand` (`S/UI/UiSkin.cs:526`) draws a full-width ink band, 0.7 alpha and 260 px tall, behind "GAME OVER" / "YOU LOSE" (`GameHUD.cs:1231`). Its edges fade out over 44 px in 8 steps: a stepped fade rather than an airbrushed one.

### D21: the ribbon vs the checklist at 4:3
- `TopHalfWidth` (`:1480`) caps the top-centre cluster so it stays clear of the store panel on the left and of a checklist at least 400 px wide on the right.
- `ChecklistWidth` narrows the checklist (from 520 down to 400) only where the cluster needs the room. At 1440×1080 (4:3), the ribbon and boss bar are 480 wide (x 480-960) and the checklist is 440 wide (x 976-1416). At 16:9 nothing changes: the checklist stays 520 and the ribbon 480.
- **Also for 4:3 (not a listed defect):**
  - The hotbar moves right of the player card instead of overlapping it.
  - The crew panel lifts above the hotbar's row if they would overlap.
  - The flavour line's width follows the hotbar.

### D8 (panels) / A22: roster
In `S/UI/RosterScreen.cs`:
- The preview fill and the list lacquer are now **opaque** (`:24`). The list viewport is opaque too (`:107`).
- A 75 % ink header plate sits behind the title and subtitle (`:84`), so the subtitle no longer sits on the moon.
- The moon's position belongs to R8 (`MenuBackdrop.cs`) and was not touched.

### D13 / A16 (roster): gamepad navigation
- On open, the roster selects **PROCEED** (or **CREATE NEW** when the roster is empty) (`:154`). After a delete, the selection moves back to a button that still exists (`:171`).
- `WireNavigation` (`:178`) sets **explicit navigation**:
  - The rows go up and down, then down into CREATE NEW, which goes right to DELETE.
  - Left from the list goes to PROCEED.
  - Along the bottom: BACK ↔ PROCEED ↔ CREATE NEW.
  - Up from PROCEED goes to the selected row.
- `KeepSelectedRowVisible` (`:200`) scrolls the list so a row reached with the pad stays in view.
- The focus look is the existing `StyleButton` selected colour and `UiButtonFx`.

### D17 (UiSkin/GameHUD part): per-frame allocations
- `UiSkin.Tracked` used a new string per glyph. It now uses a one-character string cache (`CharString`, `UiSkin.cs:821`).
- `UiSkin.Ellipsize` is cached per (text, size, width, font) (`:866`). The cache is cleared above 2000 entries.
- `DrawHuddle`'s strings are built in `HuddleStrings` (`GameHUD.cs:1074`). They are rebuilt only when a signature changes (day, goal, mutator, client state, crew, money, inputs).
- The boss bar strings and the ammo label are cached as well.
- **Not changed:** the `PostFxProfileFactory` part of D17 belongs to R4.

---

## 2. What needs Unity to verify

1. **Compile, then run the full PlayMode suite.**
   - The tests that touch these files: `HotbarDragTests` (reflection on `slotRects`/`scale`), `StyleGuideTests.EventBannerShowsEveryRunningEventOnItsOwnLine` (`BannerLines` still returns every event; only the drawing collapses), `StyleGuideTests.LongTextIsEllipsizedToFit` (now through the cache), `ItemGameTests` (`SlotIcon`/`SlotDef` unchanged), `MusicTests` (`PauseOptionsOpen`), `MainMenuLogoTests`.
   - Expected: the same 470 pass / 3 skipped / 2 failed (LEV-89 item art) as before.
2. **Capture B (from §5):** a boss fight with 1 event and with 3 events, at 1920×1080. Check:
   - the dial is at 112 and the ribbon is 1 row + "+2";
   - the boss bar is under the ribbon and ends at y ≤ 234;
   - Bob is fully visible with his name tag;
   - the boss is visible;
   - the state text is inside the boss panel.
3. **Night with 3 events, no boss** (05d/06 setup): the ribbon shows 3 rows at about 19 px type with no clipping, the dial is at 112, and nothing is below y 234 in the centre band.
4. **Arrows** (06, 07, 08, 15 setups):
   - no badge columns on the checklist edge;
   - no arrow mid-screen or on the player;
   - mixed red and bone arrows merge into one red arrow with the total count;
   - badges are not on panels.
5. **Plates** (05b, 06, 13 setups): no plate clipped at the screen top or bottom, and no "E Katana" on the player card.
6. **Hotbar close-up** (17b): "9mm Pistol" is whole, the weapon pips show, and the ammo reads at 16-18 px.
7. **U-boat cart panel** (13): two-line names, nothing under 14 px, and the panel fits the screen at 1080p and 720p.
8. **Huddle** (03): the hint sits on an ink plate.
9. **Game Over** (09): the ink band sits behind the headline block.
10. **Roster with a gamepad (gap 18):**
    - PROCEED is focused on open;
    - the d-pad walks the rows, CREATE NEW / DELETE, PROCEED and BACK;
    - the list scrolls to follow the focus;
    - no backdrop shows through the panels;
    - the subtitle sits on its plate.
11. **Shot E:** the HUD at **4:3 (1440×1080)**, **21:9 (2520×1080)** and **1280×720**. At 4:3, check:
    - the ribbon and checklist don't overlap;
    - the hotbar is clear of the player card;
    - the crew panel sits above the hotbar row;
    - the cart panel stays clear of the centre.
12. **Flavour line with 2+ events:** watch one 7 s swap. The old line fades out and rises, then the new one fades in, and the two are never both visible.

**How to render and build:** open `trunk/` in Unity 6000.6.5f1, let it compile, then run:
- *Test Runner → PlayMode → Run All*;
- the `StyleGuideReview` capture run (`Juice2_After`, r28) for the shots above;
- extra shots `B_Boss1Event`, `B_Boss3Events`, `E_HUD_4x3`, `E_HUD_21x9`, `E_HUD_720p`, `18_ButtonStates` (roster with pad focus).

No asset, prefab or scene changed, so no pipeline builder needs to run.

---

## 3. Left undone, and why

- **The start-of-day countdown ("3, 2, 1, Go!")** is still drawn big at screen centre (`DrawCountdown`), inside the safe zone. It is on screen for about 3 s before any enemy spawns. It is the one deliberate exception and was not flagged in the evaluation. If the Studio Director wants it moved, raising `cy` from 0.42 to 0.18 is enough.
- **Service desk, merchant and error popups** stack upward from y 766. With four of them at once (desk + merchant + error + a second local player), the fourth would reach y 594, inside the safe zone. They were left alone because this needs 2 local players at the desk next to the caravan.
- **Edge-arrow placement cost:** in the worst case (many arrows, all blocked) it tests about 300 spots per arrow, on the Repaint pass only. Same-colour merging happens before that, so typical frames place under 10 arrows with only a few tests each. If the Mobile numbers (gap 21) show a cost here, lower `EdgeArrowMaxSlide` from 420 to 240.
- **Roster moon position (D8 second half):** owned by R8 (`MenuBackdrop.cs`). The header plate removes the text-over-art overlap anyway.
- **Q2 dial sizing is a UI/UX call.** The user chose top placement. Meeting the safe zone at the top needs the dial to shrink to 112 px while events or a boss are on. If the Studio Director would rather keep the dial at 172, the only top layout that respects the safe zone is a boss bar with no ribbon row while the boss is alive (chips only). That is a small change in `DrawClockAndEvents`: set `rows` to 0 when `boss != null`, and draw the chip beside the boss name.
