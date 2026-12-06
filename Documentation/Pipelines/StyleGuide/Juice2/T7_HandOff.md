# Juice Pass 2, T7: HUD, buttons, panels, huddle, roster and Game Over (LEV-86): hand-off

**Owner:** UI/UX Designer · **Branch:** `ticket/LEV-86-t7-hud-juice` (rebased on main `74c57cfa`, after the T4 and T5 merges)
**Findings:** A14, A15, A16, A17, A22, A32 to A39, and the logo-glow alpha from A40 (`AestheticsAudit.md`).
**10/10 bar (area 9, UI buttons, HUD, panels):** no text below 14 px and no HUD text over art; buttons have hover, pressed and focus states with a 100-150 ms ease; frames hold up on the bright day floor; the IMGUI and uGUI screens share one palette and tracked labels; off-screen arrows merge and never cross panels.

All three files are in T7's row: `S/UI/UiSkin.cs`, `S/UI/GameHUD.cs`, `S/UI/RosterScreen.cs`. No other file was edited. `RosterScreen.cs` now reads `MenuBackdrop.Scene`, a public property in T8's file; it doesn't change that file.

**Studio Director decisions I kept:**
- **A32:** one teal ribbon that grows with the number of events.
- **A39:** toasts stay white.
- **Hotbar drag and drop:** `UpdateSlotDrag`, `TryStartDrag`, `SwapSlots`, `SlotAt` and the `slotRects` / `scale` fields are untouched (`HotbarDragTests` reads the fields by reflection). Only the slot drawing changed.

**What I could check.** There is no Unity and no C# compiler in this container, so I couldn't compile, render or capture anything. I reviewed every change by reading it against the code it calls: local-name clashes, the `UiSkin.Button` method vs the `UnityEngine.UI.Button` type, optional-parameter compatibility for every existing caller (including `ItemReviewDirector.cs` and the PlayMode tests), and the GameManager's own Enter/Start handling. **Compile errors are possible; please build first.**

---

## Per finding

### A14. "DAY 1/10" overlapped the dial's inner ring and the moon
- **Change:** the day count moved out of the dial face onto its own small framed plate under the dial: 116×26, 15 px tracked capitals (`GameHUD.cs:1282-1285`). The mutator line moved down below the plate (`:1287-1291`), and the ribbon and boss bar now stack under whatever is above them (`below`, `:1286-1308`). `DAY N/10` is cached per day by a small `DayLabel` helper, so no string is built per frame.
- **Needs Unity:** capture `04_DayHud` and `07_NightMist`. Check the plate sits just under the dial's rim and doesn't touch the ribbon.

### A15. Off-screen arrows cluttered the top edge and crossed the panels
- **Change:**
  - `EdgeArrowIfOffscreen` (`GameHUD.cs:224`) no longer draws. It queues the arrow, and an arrow within 40 px of a queued one of the same colour merges into it: the count goes up and the direction is averaged (`:212`, `:234-247`).
  - `DrawEdgeArrows` (`:256-276`) runs once at the end of `DrawWorldOverlays` (`:2071`). An arrow that would overlap a HUD rect (`blockers`: panels, dial, day plate, ribbon, log, hotbar) slides inward along its own direction in 8 px steps until it is clear, so it still points the right way. Merged arrows get a count badge.
  - New `UiSkin.CountBadge` (`UiSkin.cs:393`): an ink disc with a gold rim and a bone number, never below 14 px. The number strings are cached.
  - Arrow outline (`UiSkin.cs:351`, `Arrow`): 2 px of ink `#15110C` at full alpha, instead of 3 px of black at 75 %.
  - Task arrows are warm bone `TaskArrowColor` (`GameHUD.cs:1910`) instead of pure white, so they don't read as a cursor.
- **Needs Unity:** re-capture `07_NightMist` (15+ arrows before). Check that the arrows merge with badges and that none sits on the checklist or store panel.

### A16. Buttons had no pressed or focus state and no easing; studs collided; QUIT looked primary
- **Change (IMGUI, `UiSkin.Button`, `UiSkin.cs:911-970`):**
  - **Hover** eases in and out over 120 ms (`HoverEase`, `Mathf.MoveTowards(h, target, dt / 0.12)`). It blends the body toward the rule, brightens the rule and fades the warm glow in. The ease is keyed per button by position and label, and a newly shown button starts at rest.
  - **Pressed:** body ×0.8, label 2 px down, rule `#F2CC7A`. Pressed means the pointer is over the button while the mouse or a finger is held, or Space / gamepad A is held on the focused button.
  - **Focus:** hover plus a 2 px `#F2CC7A` ring 4 px outside the frame.
- **Keyboard and gamepad focus (`UiSkin.BeginButtons`, `UiSkin.cs:869-900`):**
  - `GameHUD.OnGUI` calls `UiSkin.BeginButtons(menu)` every pass (`GameHUD.cs:105-111`). It is on for these screens: main menu, multiplayer, how to play, options, victory, defeat, and the pause menu.
  - It is off in gameplay (the d-pad is the item keys) and in the huddle (A joins).
  - **Controls:** up/down arrows, Tab and Shift+Tab, the d-pad and the left stick move focus. **Space** or gamepad **A** presses the focused button.
  - **Enter is not used:** `GameManager.UpdateMainMenu` already maps Enter to SINGLEPLAYER, and `EndScreenSkipPressed` maps it to the end-screen skip.
  - Focus is dropped when the mouse moves or clicks, when a text field has keyboard focus, while a control is being rebound, and on any screen change (`GameHUD.cs:101`, `:475`).
- **Spacing:**
  - Main-menu step 76 → 86 (`GameHUD.cs:428`), a 22 px gap against 15 px studs.
  - Without the logo, the step is 84 → 94.
  - **QUIT** is now Grey, 48 px tall, with a 24 px gap above it (`:449-451`).
  - The pause menu's **QUIT GAME** is Grey too (`:1009`), so Red is only the primary action. The client huddle's LEAVE and the multiplayer CANCEL stay Blood (destructive, not primary).
- **uGUI** (roster, and every screen that goes through `UiSkin.ApplyTo`): see A22.
- **Needs Unity:** the capture `18_ButtonStates.png` requested in audit §4 (normal, hover, pressed and gamepad focus on the main menu and the roster). Check the ease by eye at 60 fps. Check focus with a pad: d-pad down from nothing focuses SINGLEPLAYER, and A presses it.

### A17. The team-huddle panel covered the player's head and was mostly empty
- **Change (`GameHUD.DrawHuddle`, `GameHUD.cs:913-993`):**
  - The panel now starts at y 20. It holds the title, the goal line and (on a LAN or online client) one status line, then the **four player slots as cards side by side**, 244×64 each.
  - A filled card shows the portrait (or the slot colour), a slot-colour strip, `P1  NAME`, and the input plus money.
  - An empty card is dimmed: "P2 · Press A to join" (or "open" on a client).
  - The panel is 186 px tall on the host (bottom at y 206) and 214 px on a client (bottom at y 234). Before, it was 322 px with its bottom at y 356.
  - The panel is now a HUD blocker, so name tags move below it instead of under it.
  - The key hint line moved to the bottom, above START WORK DAY (`:990`). The host's join panel moved to the bottom (`:979`), with the WebGL tab warning above it.
- **Needs Unity:** `03_Huddle` and `20_FourPlayerHuddle`. The audit asks for the panel bottom to be at least 80 px above the player anchor. I couldn't measure where the head lands at the huddle camera. If the head top is above about y 290 on the host, the cards need to go to the bottom of the screen instead. That's a one-line move of `panel.y`.

### A22. The roster screen didn't match the menu style
- **Change (`RosterScreen.cs`):**
  - **Palette:** the local palette was removed and the screen now uses `UiSkin` colours (`:19-24`).
  - **Backdrop:** the background is the main-menu `MenuBackdrop.Scene`, cropped to cover the screen, under a 60 % black veil (`:68-77`). The empty left third now shows the store.
  - **Panels:** the preview and list panels use the lacquer grain sprite (`ApplyLacquer`, `:84`, `:94`, `:339`).
  - **PROCEED:** body `#54140E` with rule `#DB5C3D` (`:129`, `:178`). DELETE is Blood (`:179`).
  - **Hover:** button images are now white and the tint is the colour, so hover can brighten a dark body. `UiSkin.StyleButton` (`UiSkin.cs:1163`) sets normal = body, highlighted and selected = body blended 22 % toward the rule, pressed = body ×0.8 and fade = 120 ms. It frames the button in the tone's rule. This replaces the old `(1.15, 1.1, 1)` multiplier, which couldn't brighten. The selected roster row keeps its own fill and bright-gold rule.
  - **`ApplyTo` order:** `Refresh` now calls `ApplyTo` before `ShowSelected` (`:155-156`). Before, `ApplyTo` repainted every frame plain gold after the selection was drawn.
- **`UiSkin.ApplyTo` (`UiSkin.cs:1096`), which also affects the Character Editor:**
  - Text never shrinks below 14 px.
  - Upper-case labels (bold, or inside a button) get **0.13 letter tracking** through a new `UiTracking` mesh effect (`UiSkin.cs:1200`), which moves each glyph quad apart line by line and keeps the alignment.
  - Button frames use the aged rule `#8A6A3A`.
  - Every button gets the 120 ms fade and a `UiButtonFx` (`UiSkin.cs:1248`). Pressed drops the label 2 px and lights the frame `#F2CC7A`. Keyboard or gamepad selection (not a click) shows a 2 px `#F2CC7A` ring 7 px outside the button.
- **Needs Unity:** `02_Roster` and `18_ButtonStates`. Check three things:
  - `UiTracking` spaces "PROCEED", "CREATE NEW" and "CHARACTER ROSTER" evenly.
  - A best-fit label doesn't spill out of its button now that it's wider. If it does, lower `UiTracking.tracking` to 0.08.
  - The Character Editor still looks right, since it goes through `ApplyTo` too.

### A32. The event ribbon became a cramped 3-line stack
- **Change:** one teal ribbon (Studio Director's call), 480 wide and **40 + 30 × rows** tall (`GameHUD.cs:1298`). The text sits inside the cloth band. The sizes are 30 / 26 / 22 px for 1 / 2 / 3 events, and `Tracked` now takes a minimum, here **18 px** (`:1302-1304`). `UiSkin.Tracked` gained an optional `minSize` (default 14) and tightens the tracking before going below it (`UiSkin.cs:753`).
- **Needs Unity:** `07_NightMist` with 3 events. The ribbon texture is stretched to 130 px, so check the swallowtail ink outline still reads.

### A33. The checklist detail text rendered at about 12 px
- **Change:** the panel is 470 → 520 wide, with a 170 px detail column (`GameHUD.cs:1385`, `:1395`, `:1403`).
  - **`UiSkin.Text` (`UiSkin.cs:697-710`):** no text goes below `MinTextSize` = 14 px. A single line that still doesn't fit at 14 px ends in an ellipsis instead of shrinking further. Every IMGUI `Label` goes through this, so it also covers the crew panel, hotbar captions and popups. Wrapped and multi-line text keeps its height fit.
  - **`UiSkin.Tracked`** stops at 14 px as well.
- **Needs Unity:** `04_DayHud`. "0 boxes, 0 cardboard" should be at 14 px or more. At 4:3 the 520 px checklist comes closer to the ribbon, so check a 1440×1080 window too.

### A34. Frames were too thin on the bright day floor
- **Change (`UiSkin.FrameTex`, `UiSkin.cs:164-190`):**
  - **Menu set:** a 1 px ink line outside, a 3 px rule, a 1 px ink line, then a 1 px inner rule at 6 px. `MenuBorder` goes from 9 to 11 (`:153`).
  - **HUD set:** a 1 px ink line, a 2 px rule, a 1 px ink line, then a faint inner rule.
  - The ink pixels are black, so they stay ink under any tint.
  - Panels use the new `UiSkin.GoldRule` `#8A6A3A` (`:36`, `:480`), and so does `Rule(UiTone.Gold)`. `Gold` `#BD9452` is now for highlights (studs, key caps, hover).
- **Needs Unity:** `04_DayHud`. The panel edges should read as ink-and-brass, not thin wire.

### A35. HUD value colours carried no meaning
- **Change:**
  - **Sales:** the figure is bone until the goal is met, then MoneyGreen (`GameHUD.cs:1249`).
  - **Store bar and HP figure:** `#7FA048` above 60 %, gold from 30 to 60 %, red below 30 % (`:1255-1259`, `UiSkin.HealthyGreen` at `UiSkin.cs:41`).
- **Needs Unity:** a frame with store damage. A quick check is to lower `store.health` in the inspector.

### A36. Interaction prompts were bare floating text
- **Change (`GameHUD.WorldLabel`, `GameHUD.cs:360-389`):**
  - Every world prompt is now a 34 px framed HUD plate (aged rule, 88 % lacquer), sized to its text.
  - A prompt that names a key ("Stray cart [E]", loot "… [E]") shows the key as a 22×22 `#BD9452` key cap with an ink letter, left of the text, like the mockup's "E | Stock Shelf".
  - `SplitKey` (`:343`) caches the split per distinct text, so no strings are built per frame.
  - The overlap and HUD-blocker checks now use the plate.
  - The task progress bar moved 6 px down, under the plate (`:1938`). The loot icon moved 4 px up, above the plate (`:1967`).
- **Needs Unity:** `04_DayHud` / `05*` near a register, a stray cart and loot. Check that dense areas don't skip more prompts than before. The plate is wider than the text, so the nearer-prompt rule can hide a neighbour sooner.

### A37. The flavour line faded to nothing every 7 s
- **Change (`GameHUD.DrawHotbar`, `GameHUD.cs:1533-1549`):**
  - The lines still take turns every 7 s, but now **crossfade** over the last 0.8 s: the outgoing line goes 1 → 0 while the incoming one goes 0 → 1. The brighter of the two never drops below 0.5, which is above the audit's 0.35.
  - The line sits on a **60 % ink backing** sized to its width.
- **Needs Unity:** `08` with two or more events. Watch one switch.

### A38. The Game Over headline had low contrast, and the crew sprite showed through it
- **Change:**
  - **Veil:** `#0E0606` at 0.82 (`GameHUD.cs:1036`).
  - **Headline:** `#C8221A` (`:44`), drawn by the new `UiSkin.OutlinedText` (`UiSkin.cs:729`) with a **3 px ink outline**. That is 16 offset passes in ink `#15110C`, at 3 px and 1.5 px.
  - **Glow:** the red glow behind it is halved to 0.16 (`GameHUD.cs:1045`), since a soft halo is what the audit wants gone elsewhere.
- **Needs Unity:** `09_GameOver`. The crew sprite shouldn't show between the words.

### A39. Hotbar key letters were about 12 px; toasts were pure white
- **Change:**
  - **Key letters:** W, A, 1, 2 and 3 are now **18 px letters in a 24×24 ink box** with the slot's rule as a frame. The box sits on the slot's top-left corner, at 4 px outside it (`HotKey`, `GameHUD.cs:1623-1632`). The digit strings are static.
  - **Toasts stay white,** per the Studio Director's earlier call (`:1438`, unchanged). Switching them to bone `#E8DBBD` is a one-word change on that line if you change your mind.
- **Needs Unity:** a hotbar close-up. The key box overlaps the icon area by about 2-8 px at the corner. If an icon touches it, move `SlotArt` 4 px right.

### A40. Logo-glow alpha (T7's part)
- **Change:** the main-menu logo glow alpha goes from 0.18 to **0.10** (`GameHUD.cs:423`). The drip spacing and lengths are T8's job, in `generate_title_logo.py`.
- **Needs Unity:** `01_MainMenu`, after T8 lands.

---

## Steps for the Studio Director

1. **Merge.** Fetch `ticket/LEV-86-t7-hud-juice` from this workspace's clone and merge it into main. It only touches the three UI scripts and this hand-off, so it shouldn't conflict with T1-T6 or T8.
2. **Compile.** Open the project in Unity 6000.6.5f1 and let it compile. Nothing needs re-rendering: T7 has no generator and no art assets. Everything is drawn in code at runtime.
3. **Build All.** Run Build All as usual. There are no new assets or prefabs to rebuild.
4. **PlayMode suite.** The tests most likely to notice T7 are:
   - `StyleGuideTests`: `ButtonSetsAreNineSlicedForAnySize`, `RosterGetsStyleFrames`, the banner and `Ellipsize` tests, and `ButtonLabel`.
   - `HotbarDragTests`: its fields are unchanged.
   - `CrewGameTests`.
   No test asserts the old sizes or colours that changed. `FitSize`'s own default minimum is still 9, so `EventBannerTextShrinksToFitFourEvents` behaves as before.
5. **Re-capture.** Capture `01_MainMenu`, `02_Roster`, `03_Huddle`, `04_DayHud`, `05*`, `07_NightMist`, `08`, `09_GameOver`, plus the requested `18_ButtonStates` and `20_FourPlayerHuddle`. Also take one 1440×1080 window for the checklist-ribbon spacing.
6. **Gamepad focus check by hand.** On the main menu, press d-pad down, then A. On pause, press d-pad, then A. Check the huddle still joins with A and never activates a button.

## Left undone, and why

- **Huddle camera anchor (A17):** I couldn't measure where the crew's head lands at the huddle camera without Unity. The compact layout should clear it, but the 80 px margin is unverified (see A17).
- **Focus in uGUI screens other than the roster:** `UiButtonFx` shows the ring wherever the EventSystem selects a button. But the Character Editor's explicit navigation order (`Navigation` on each `Selectable`) wasn't checked, because that prefab isn't in T7's row.
- **Pressed visual for a touch drag that starts off a button:** IMGUI shows pressed whenever a finger or the mouse is held over a button, even if the press began elsewhere. That's cosmetic, and fixing it would need hot-control tracking.
- **Mobile frame budget:** T7 adds no per-frame allocations in steady state:
  - the hover dictionary grows only with distinct buttons;
  - prompt splits, badge numbers and the day label are cached;
  - the Game Over outline is 16 label draws on a static screen.
  No effect needed turning off on the Mobile tier.
