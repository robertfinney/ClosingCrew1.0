# Closing Crew Playtest Report (LEV-2)

Prototype: `trunk/Assets/ClosingCrew` (commit c7bec545). Unity 6000.6.5f1, URP, new Input System.
Method: a desk playtest that traces a full session through the code, plus automated PlayMode tests. Unity can't run in the agent container, so this report was not checked in the Editor.
Crew: Gameplay Engineer (store loop), Player Engineer (menus, input, combat, night events), Tech Director (review of the assemblies and tests). Orchestrator compiled the results.

Line numbers refer to the original commit (c7bec545).

## Summary

| Severity | Found | Fixed | Left |
|---|---|---|---|
| Blocker | 0 | 0 | 0 |
| Major | 3 | 1 | 2 (design calls) |
| Minor | 12 | 3 | 9 |

No path throws an exception or NullReference, leaves the time scale stuck at 0, or leaves Victory or Defeat hanging. One major softlock was found and fixed: a dropped box could become impossible to pick up, which made the day unwinnable.

## Session trace (what was checked)

- **Main menu.** Enter, numpad Enter or a gamepad Start goes to the huddle. The Character Creator and How to Play are opened and closed with the mouse.
- **Huddle.** The store is built and the NavMesh is baked at runtime (inside try/catch, with a fallback to straight-line movement). Gamepads join with A or Start, up to 4 players. Enter or Start begins the day, and Esc goes back to the menu.
- **Day.** Daytime runs 0–60s and the truck arrives at 3s. Nighttime runs 60–180s: `EventDirector.StartNight` starts 1–2 events, and another one is added at 120s. Closing runs 180–240s: the closing tasks spawn and customers stop spawning.
- **Store tasks.**
  - Pallets need 3 hits each, which gives 2 boxes per pallet.
  - Boxes are carried, staged, opened, unloaded and flattened. 36 units exactly fill 3 shelves of 12.
  - Cardboard goes to the baler.
  - Carts go to the corral.
  - Customers are assisted and checked out. Liquor gets an ID check.
  - At closing: mop, bathrooms, face products.
- **Night events.** The Panicked Mob, Alien Invasion (ship, abduction), Mist, Zombie Outbreak, Tornado and Rival Store all run without an error path, and they clean up when they finish or when the world is rebuilt.
- **Win.** The full checklist is completed during closing, which leads to Victory. After 3 unscaled seconds the game returns to the main menu, and salary and store funds are saved.
- **Loss.** Any of these ends the day: all crew dead, store health at 0, or the 240s timer running out. "YOU LOSE" shows for 3 unscaled seconds, then the work day starts again.
- **Input.** `activeInputHandler: 1` (Input System only). No code uses the old `UnityEngine.Input`. Every device read is null-checked, and the pause key is still read while paused.
- **Static registries.** No leaks across a world rebuild: `DestroyWorld` deactivates the world before destroying it, so every OnDisable runs.
- **One keyboard player can finish the whole checklist.** Day tasks take about 100–110s of the first 180s. Closing needs about 36–60s of the 60s window, so it is tight when the checkout queue is full (see "Needs a human" below).

## Findings

### MAJOR-1: a dropped box can land where it can never be picked up again, making the day unwinnable (FIXED)
- **Where:** `Scripts/Actors/CrewMember.cs:482` (`DropBox`). The pickup radius is 1.1 (`CrewMember.cs:419`), and the baler collider is at `Gameplay/StoreBuilder.cs:134`.
- **Repro:**
  1. Carry a box to the baler.
  2. Aim at the baler's centre.
  3. Left-click.

  The box lands 1.4m ahead, inside the baler or behind it against the wall, where the player can't get within 1.1m. A parked car does the same thing. The truck brings exactly 6 boxes and the shelves need all 6, so "Unload products" and "Flatten & bale" can never complete.
- **Fix:** `DropBox` now tests the drop spot with `Physics.CheckBox`. If the spot ahead is blocked it tries behind the player, and if that is blocked too it drops the box at the player's feet. Dying while carrying uses the same path, so a box is never stuck on a body.

### MAJOR-2: keyboard player 1 always has a crew member, so a pad-only crew keeps an idle P1 alive (LEFT, design call)
- **Where:** `Scripts/Core/GameManager.cs:92`, `:212`; loss check at `:319-321`.
- **Repro:**
  1. Leave the keyboard alone.
  2. On a pad, press Start, then A to join.
  3. Start the day and let the pad player die.

  The idle P1 body still counts as alive, so the day runs on with nobody in control until P1 is killed or the timer runs out. The day can still be lost; it just takes longer.
- **Suggested change:** if the keyboard and mouse were never used in the menu or huddle, drop P1 when the day starts. This needs the slots re-indexed, so the Studio Director should decide.

### MAJOR-3: no revive; in solo play a single death loses the day (LEFT, design call)
- **Where:** `Scripts/Actors/CrewMember.cs:276-291`, `GameManager.cs:321`.
- **Detail:** this matches the How to Play text ("at least one crew member must be alive"), so it may be intended. In co-op, a dead player watches for the rest of the 4-minute day.
- **Suggested change:** a living crew member stands within 1.5m of a body for 3s, and the dead player comes back at 50% health.

### MINOR-1: no kill plane (FIXED)
- **Where:** `CrewMember.cs:190-195`. The ground collider only covers x ±55, z −60..50 (`StoreBuilder.cs:48`).
- **Repro:** walk about 55m away from the store. The player falls forever and never dies, and in solo play the day hangs until the timer runs out.
- **Fix:** a crew member who falls below y = −5 is teleported to the huddle point. `Teleport` also resets vertical velocity now.

### MINOR-2: E near the service desk always buys, so a pushed cart can't be released there (FIXED)
- **Where:** `CrewMember.cs:174-177`.
- **Repro:** push a cart past the service desk and press E. You buy a product and keep pushing the cart.
- **Fix:** E only buys when you are not pushing a cart.

### MINOR-3: joined gamepads are never removed (LEFT)
- **Where:** `GameManager.cs:114-133`.
- **Detail:** an unplugged pad keeps an idle crew slot, even after going back to the menu. A re-plugged pad might join as a new player (unconfirmed).
- **Suggested change:** in `GoToHuddle`, add `JoinedInputs.RemoveAll(j => !j.keyboardMouse && !j.IsConnected)`.

### MINOR-4: Character Creator and How to Play can only be left with the mouse (LEFT)
- **Where:** `UI/GameHUD.cs:188`, `:221`.
- **Detail:** these screens can only be opened with the mouse, so nobody is actually stuck on them. Esc and B support would still be nice.

### MINOR-5: a gamepad can resume from pause but can't quit to the menu (LEFT)
- **Where:** `UI/GameHUD.cs:247-249`.

### MINOR-6: clicking RESUME or START WORK DAY makes P1 swing (LEFT)
- **Where:** `CrewMember.cs:162`. The attack check reads `leftButton.isPressed` on the frames right after the click.
- **Detail:** harmless unless P1 is carrying a box, in which case the box is dropped.

### MINOR-7: the HUD keeps listing night events that have finished (LEFT)
- **Where:** `EventDirector.cs:62`, `GameHUD.cs:286-291`.
- **Detail:** the tornado and alien ship stay in the `active` list after they leave. Removing them would also let them be picked again at the 120s escalation, so this is a design choice.

### MINOR-8: Mist never lifts before closing (LEFT, possibly intended)
- **Where:** `EventDirector.cs:112-118`.

### MINOR-9: customers being abducted can still be attacked mid-air (LEFT)
- **Where:** `Customer.cs:235-244`, `Enemy.cs:148-156`, `Tornado.cs:64-70`.
- **Repro:** an enemy or the tornado kills a customer while they are being beamed up. The body is left hanging in the air. Cosmetic only.

### MINOR-10: a shader fallback could throw if both shader lookups return null (LEFT, unlikely)
- **Where:** `Art.cs:49-54`.
- **Detail:** in URP the cube's default material is always present, so this shouldn't happen in practice.

### MINOR-11: memory and a frame hitch on every world rebuild (LEFT, unconfirmed)
- **Where:** `StoreBuilder.cs:256-269`.
- **Detail:** the NavMesh is re-baked synchronously on every huddle and every Defeat restart. The old NavMesh data and the wall material are probably not destroyed. Check this in the Profiler.

### MINOR-12: assisting a customer interrupts unloading (LEFT, UX)
- **Where:** `Customer.cs:101`, `CrewMember.cs:501-506`.
- **Detail:** shoppers stand at the shelf anchor, so the nearest-task logic switches to the 1.5s assist. Unload progress is kept, so it only delays you.

## Automated PlayMode tests

`trunk/Assets/ClosingCrew/Tests/PlayMode/WorkDayTests.cs` (assembly `ClosingCrew.Tests.PlayMode`). Any `Debug.LogError` or unhandled exception during a test fails it.

| Test | Checks |
|---|---|
| `SceneLoads_AndBootstrapsToMainMenu` | The scene contains the bootstrap. GameManager, CameraRig and HUD are created, and the game reaches MainMenu. Menu → creator → how-to → menu → huddle builds the store, crew, shelves and carts. |
| `FullDay_RunsToTheEnd_WithoutExceptions` | At 20× time scale, with crew and store invulnerable, the day passes through night and closing to 240s and ends in Defeat ("work day ended"). |
| `LosePath_ReachesYouLose_ThenDayRestarts` | An untouched day reaches "YOU LOSE". After 3s the work day restarts in the Playing state. |
| `WinPath_ClosingTheStore_ReachesVictory_ThenMainMenu` | Runs at 20× until closing, then forces every checklist item to done, reaches Victory ("STORE CLOSED"), and returns to MainMenu. This tests the checklist → Victory wiring, not whether a human can do the tasks in time. |

To make the tests possible, the game scripts now compile into a `ClosingCrew` runtime assembly, and the menu script compiles into an editor-only `ClosingCrew.Editor` assembly.

Batch run (Windows):

```
Unity.exe -batchmode -projectPath <repo>\trunk -runTests -testPlatform PlayMode -testResults <repo>\playmode-results.xml -logFile <repo>\playmode.log
```

Notes:
- A Victory writes salary and store funds to PlayerPrefs (`SaveData`), so running the win test changes the local save.
- In batch mode the HUD (drawn in `OnGUI`) barely runs, so the tests don't cover how the HUD looks.

## Needs a human at the keyboard

- **Closing pace in solo play.** The closing work fits in 60s only when the checkout queue is short. Consider spawning the closing tasks about 10s early, or lowering the customer cap in solo play.
- **Feel.** Movement and dodge, melee arcs and cooldowns, how readable the box drop is, and the cart pushing.
- **Visuals.** Night lighting, how dense the Mist fog is, the tornado and alien ship, URP materials in a player build.
- **Gamepad hot-plug.** Unplug and re-plug a pad during a session.
- **Performance.** The frame hitch on the huddle and Defeat restarts (NavMesh re-bake).
- **Design calls.** MAJOR-2 (idle keyboard P1) and MAJOR-3 (revive).
