# Goal Agent: Gap Report

The [Goal Agent](../Agents/27-GoalAgent.md) compared *Closing Crew Final GDD v1.5* with what `ClosingCrew.unity` actually does. The scene holds one `ClosingCrewBootstrap`, which builds the whole game at runtime, so the scan read the scripts in `trunk/Assets/ClosingCrew/Scripts`. Scan date: 15 Nov 2026.

The register is [`trunk/Tools/GoalAgent/gaps.json`](../../trunk/Tools/GoalAgent/gaps.json). To re-rank it, run `python trunk/Tools/GoalAgent/priority_score.py`.

## Confirmed gaps, ranked

`priority = 0.35 × impact + 0.25 × urgency + 0.25 × confidence − 0.15 × risk`

| ID | Gap | Impact | Urgency | Confidence | Risk | **Priority** | State |
|---|---|---:|---:|---:|---:|---:|---|
| G1 | LAN multiplayer: host/join lobby, public/private with password | 9 | 8 | 9 | 9 | **6.05** | **Done** ([build report](BuildReport-G1-LanMultiplayer.md)) |
| G2 | Load carried product boxes onto shopping carts | 6 | 6 | 9 | 3 | **5.40** | **Done** ([build report](BuildReport-G2-CartLoading.md)) |
| G3 | Vodka is throwable and flammable | 5 | 6 | 9 | 3 | **5.05** | **Done** ([build report](BuildReport-G3-VodkaThrow.md)) |
| G4 | Flattened cardboard loads onto the closest cart's lower shelf | 4 | 5 | 8 | 2 | **4.35** | **Done** ([build report](BuildReport-G4-CardboardOnCarts.md)) |
| G5 | Soundtrack, narrator voiceover and ambient audio | 6 | 4 | 8 | 5 | **4.35** | Ready, the only open gap (needs audio assets) |
| G6 | Pick one of several saved crew members, or be prompted to create one | 4 | 4 | 6 | 3 | **3.45** | **Done** ([build report](BuildReport-G6-CharacterRoster.md)) |

## Evidence

| ID | What the GDD says | What the code does |
|---|---|---|
| G1 | Procedures: create or join a public or private lobby (with a password). Technical Strategy: Unity Netcode for GameObjects (NGO), listen server. | The main menu shows a disabled "MULTIPLAYER (LAN) - coming soon" button. There is no netcode package in `Packages/manifest.json`. |
| G2 | "If the crew member moves near a cart while carrying a product box, they will put the box on the cart." | `ShoppingCart` could only be grabbed, pushed and parked. Carried boxes could only go on shelves. |
| G3 | Vodka: "Flammable", target "Self or throwable". | `CrewMember.UseItem` always drinks the item. Nothing in `Scripts/` throws an item or starts a fire. |
| G4 | "The empty cardboard product box will immediately be loaded on the lower shelf of the closest product cart, or the nearby ground." | `ProductBox` always drops the cardboard on the ground. |
| G5 | Sound: dark synthwave soundtrack, gruff narrator VO, eerie ambient cues. | `Sfx` plays procedural one-shot sound effects only. |
| G6 | "If a player has an existing crew member, they may choose which crew member they want to play as… If a player doesn't have a crew member, they are prompted to create a new character." | `SaveData` keeps exactly one look per player slot and fills in defaults, so there is nothing to choose from and no prompt to create one. |

## Unverified (not scored, not built)

Unverified doesn't mean missing. These items stay out of the ranking until the GDD defines them.

| ID | Item | Why it's unverified |
|---|---|---|
| U1 | Level-ups grant "new abilities" | The GDD never defines an ability. Level-ups raise Health and Movement Speed, which is all the level-up menu spec lists. |
| U2 | Events beyond the Events table (virus, hurricane, fanatics, skin walkers, cryptids) | They appear only as examples ("can range from… etc."). The Events table specifies six events, and all six are in `EventDirector`. The demon type is "Built; no event yet" by design. |

## Checked and implemented

Each of these was checked in the code and is not a gap: the work day phases and timer; the truck and pallets; the store loop (open, unload, flatten, bale); task progress bars; checkout with ID checks for liquor; the service desk shop with "not enough money" feedback; full item slots consuming purchases; all 8 products' heal, temp health and speed effects; the economy (goal, surplus repair, store funds, salary, $99,999 cap); store HP and 10 damage states on voxel walls; the six night events; enemy telegraph, dodge, aura and hit flash; crew animations, including push and downed; the controls and camera zoom; win and loss screens; and the three generated maps.
