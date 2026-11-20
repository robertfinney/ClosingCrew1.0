# Goal Agent Build Report: G6, choosing a saved crew member

**Built:** 20 Nov 2026 · **Requested by:** Studio Director · **Priority score:** 3.45 · **Status:** done (commit `20370395`)

## What was built
The GDD's Procedures section says: *"If a player has an existing crew member, they may choose which crew member they want to play as in this game. The existing crew member starts the game with default statistics and inventory. If a player doesn't have a crew member, they are prompted to create a new character."*

- **Character roster:** SINGLEPLAYER and MULTIPLAYER (LAN) open the roster.
  - The saved crew members are a vertical scroll list on the right. Each button shows the character's headshot and name.
  - The selected crew member is previewed full-body in the middle. The first one is selected when the roster opens.
  - The screen has CREATE NEW, DELETE (asks once more), PROCEED (bottom centre) and BACK (to the main menu).
- **Choosing:** PROCEED plays as the selected crew member, with its look and name. The name shows above the head in game, and the look and name are sent to LAN games.
  - Singleplayer and local co-op go to the team huddle.
  - MULTIPLAYER (LAN) opens the LAN menu. Its BACK returns to the roster.
- **Default statistics and inventory:** unchanged. The chosen crew member spawns with base Health and Movement Speed and a box cutter, as every crew member always has.
- **Prompt to create:** an empty roster shows "No crew members yet. Click CREATE NEW to make one." PROCEED stays disabled until there is one.
- **Creating:**
  - CREATE NEW opens the Character Editor. Its EXPORT adds the character to the roster, and a second export in the same session updates that entry.
  - CLOSE returns to the roster with the new character selected.
  - The main menu's CHARACTER EDITOR also adds to the roster.
- **Existing players:** a character exported before the roster existed becomes its first entry.

| File | Change |
|---|---|
| `Scripts/Characters/CharacterRoster.cs` (new) | The saved roster (PlayerPrefs): add, replace, delete, select, migrate the old single look |
| `Scripts/UI/RosterScreen.cs` (new) | The roster screen (uGUI, in the Character Editor's style). Previews and flattened headshots copy the editor prefab's preview |
| `Scripts/Core/GameManager.cs` | `OpenRoster`, `ProceedFromRoster`, the editor's EXPORT to the roster, CLOSE back to the roster |
| `Scripts/UI/GameHUD.cs` | SINGLEPLAYER and MULTIPLAYER (LAN) open the roster; the LAN menu's BACK returns to it |
| `Scripts/Characters/CharacterEditor.cs` | EXPORT can hand the character to the roster |
| `Tests/PlayMode/RosterTests.cs` (new) | 8 PlayMode tests |

## How it was checked
- **Re-scan:** I re-read the GDD sentence against the new code. All three of its clauses are met: choose a crew member, default statistics and inventory, and a prompt to create one when there is none.
- **Tests** (`RosterTests`, 8 of 8 passing):
  - the empty roster prompts to create and can't proceed
  - entries show a headshot and the name to its right, with the first selected and previewed
  - selecting an entry changes the preview
  - DELETE asks once, then removes the selected crew member
  - CREATE NEW, then EXPORT, then CLOSE adds a selectable crew member
  - singleplayer PROCEED reaches the huddle and plays as the chosen crew member
  - multiplayer PROCEED opens the LAN menu, and BACK returns to the roster
  - BACK returns to the main menu
  - an old saved look migrates into the roster
- **Regression:** the full PlayMode suite passes, 173 of 173.
- **Visual check:** the roster in a full-screen 1080p Windows build (r5) showed the headshot, the name and the preview.

## What's next
After the re-rank, **G5, soundtrack, narrator VO and ambient audio (4.35)**, is the only open gap. It needs audio files, or approved generated placeholders.
