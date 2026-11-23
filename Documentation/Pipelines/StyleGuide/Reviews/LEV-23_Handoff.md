# LEV-23 hand-off: Revisor follow-ups (rule a, N2, N3, N4)

Branch `ticket/LEV-23-revisor-followups`, from `main` at 3addd3f2. Not pushed or merged. Not compiled or run here (no Unity): the Windows session builds, runs PlayMode, captures and measures.

## What changed

| Item | File | Change |
|---|---|---|
| Rule a: tracked capitals on buttons | `Scripts/UI/UiSkin.cs` (`Button`, new `ButtonLabel`, `ButtonTracking`) | Button labels are drawn with `UiSkin.Tracked` (bold PT Serif, upper-cased, tracking 0.13, ink shadow) instead of `Text`. `Tracked` shrinks the size until the label fits the button. The upper-cased label is cached per distinct text, so there is no new string each frame. Nothing else in `UiSkin` changed. |
| N2: balanced flavour-line wrap | `Scripts/UI/GameHUD.cs` (`DrawHotbar` quote line, new `QuoteLine` and `BalancedTwoLines` just above it) | If the line is wider than 800 px at 28 px, it is broken at the space nearest the middle. The result is cached per `NightEvent` in an array: one string per event, built once. On the six current lines the two halves differ by 0 to 2 characters (for example "…rolled up in vans. / This town only needs one grocery store…"). |
| N3: repeatable perf runs | `Scripts/Events/EventDirector.cs` (`suppressRandomEvents`), `Scripts/UI/StyleGuidePerf.cs` (scenario setup only) | New review-only `EventDirector.suppressRandomEvents`. When it is on, `StartNight` triggers no opening events and `Update` fires no escalation event. `Trigger(e)` still works. The perf run sets it right after `GoToHuddle` builds the world, and seeds `UnityEngine.Random` with a fixed seed before each scenario. The first seed is set before `GoToHuddle`, so the map and store layout are the same every run. Only the events each scenario names are triggered (Mist, then 30 zombies and 6 fires for the stress row). `Measure` and the table are untouched, so the Tech Director's per-spawn row can merge next to this. |
| N4: LAN bolt at day end | `Scripts/Gameplay/Projectile.cs` (`OnDestroy` only) | The client-side impact burst plays only while `gm.State == GameState.Playing`, so it never plays over the Victory or Defeat screen. |

Tests added at the end of `Tests/PlayMode/StyleGuideTests.cs`:
- `ButtonLabelsAreWideTrackedCapitals`: labels are upper-cased and cached, and tracking is 0.12-0.14.
- `FlavourLinesBreakIntoTwoBalancedLines`: for every event, two lines whose lengths differ by less than the longest word, and no single word alone on the second line.
- `SuppressedDirectorStartsANightWithNoEvents`: no opening events and no escalation at 125 s, but a named `Trigger` still works.
- `LanClientBoltDestroyedAfterTheDayEndsPlaysNoBurst`: a client bolt destroyed in Defeat adds no "Shock Impact".

## Line endings
In the repo these five scripts are stored as LF (`git ls-files --eol`: `i/lf`, `* text=auto`). The CRLF in the Windows checkout comes from autocrlf on checkout, so the edits keep the stored LF and nothing changes on Windows.

## What to check in the build
1. **Buttons**: main menu, pause, options, LAN home/host/join/browse, end screens. Labels should be wide-spaced capitals that fit inside the frame. The narrowest are:
   - the HUD-set `JOIN` buttons (200x44) on LAN browse;
   - `PUBLIC` / `PRIVATE` (250x50);
   - `POST-PROCESSING: OFF` / `SCREEN SHAKE: OFF` (400x54) in Options. This is the longest label: it should shrink a little, not clip.
2. **Roster screen**: its buttons (`CREATE NEW`, `DELETE`, `PROCEED`, `BACK`) are uGUI `Text` built in `RosterScreen.MakeButton`, not `UiSkin.Button`, so this change doesn't track them. They are already in capitals. uGUI `Text` has no letter spacing, so tracking them would mean a separate change in `RosterScreen.cs`, which is outside this ticket's files.
3. **Flavour line**: with Rival Store or Zombie Outbreak running, the bottom-centre quote should be two lines of about equal length, with no lone word on line 2.
4. **Perf**: run `-ccStylePerf` twice. The rows should now be close between runs. The "Night, store interior" row no longer includes random opening events, so it won't match the older LEV-3/LEV-18 numbers exactly. Some variance remains because AI and particles still draw from `Random` once per frame, and the frame count differs between runs.
5. **LAN**: as a client, end a day with a Shock Rifle bolt in flight. No green burst should appear over the Victory or Game Over screen. During play, bursts still show (the existing `LanClientSeesTheShockBoltBurstWhenTheHostDespawnsIt`).

## Cost
- Button labels: `Tracked` draws one `GUI.Label` per character, with glyph widths cached, which is the same path the HUD headings already use. It adds about 10-20 labels per button on menu screens only, and none during gameplay HUD apart from the pause menu.
- Flavour line: there is no per-frame allocation (the cached array replaces the same string reference). Perf and the director change cost nothing in play.
