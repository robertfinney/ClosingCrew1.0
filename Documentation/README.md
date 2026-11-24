# Closing Crew: Agent Crew Documentation

**Closing Crew** is a co-op survival, post-apocalyptic roguelite for 1-4 players: *the crew of a grocery store must survive the end of the world.*
It targets PC (Steam) first and mobile later, and is built in Unity 6000.6.5f1 (URP, new Input System).

This folder documents the **Paperclip agent crew** that builds Closing Crew: who is on the crew, how the agents connect, and what they produce.

| File | What it is |
|---|---|
| [`Closing Crew Final GDD v1.6 Finney Robert.pdf`](Closing%20Crew%20Final%20GDD%20v1.6%20Finney%20Robert.pdf) | The game design document. It is the source of truth for every agent. Version 1.6 (20 Nov 2026) adds LAN multiplayer on Unity NGO, the character roster, the main menu Character Editor (names, EXPORT), OPTIONS, boxes and cardboard on carts, throwable Vodka and the Goal Agent. |
| [`AgentCrewDiagram.md`](AgentCrewDiagram.md) | Mermaid diagram of agent roles, reporting lines, data flow and approval gates, plus the token budget. |
| [`TicketLifecycle.md`](TicketLifecycle.md) | How one ticket moves through the crew: states, review gates, fail loops and the Studio Director's merge gate. |
| [`Agents/`](Agents/) | One Paperclip role file per agent, starting with [`00-Orchestrator.md`](Agents/00-Orchestrator.md). |
| [`GoalAgent/`](GoalAgent/) | Output of the [Goal Agent](Agents/27-GoalAgent.md) (role 27). It compares the GDD with the game, scores the confirmed gaps with `priority_score()`, and builds the one the Studio Director approves. Holds the [gap report](GoalAgent/GapReport.md) and one build report per gap. |
| [`Pipelines/`](Pipelines/) | Production pipelines. [`Character Generator Pipeline.docx`](Pipelines/Character%20Generator%20Pipeline.docx) is run by the Character Generation, Evaluator and Revisor agents (roles 18-20); its evaluation report, revision log and review captures live here too. |

## What this crew produces

The crew turns the GDD into a shippable Unity game for **Closing Crew** and promotes it. Its deliverables:

1. **A playable Unity build** in `trunk/`, one C# codebase on GitHub. The Programming department delivers game states, timers, events, enemies, NPCs, the three C's (character, camera, controls), inventory and LAN co-op (Unity Netcode for GameObjects, up to 4 players).
2. **Art and UI.** A style guide and StyleVerdicts, a suburban voxel map with a destructible grocery store and parking lot, shaders, sprites, juice (VFX, post-processing, feedback), and Canvas UI for the HUD, menus, lobby and match list.
3. **Audio.** A dark synthwave score, sci-fi SFX, eerie ambience and a gruff narrator voiceover (`.wav` lists).
4. **QA reports.** Unit, play and regression tests on every build, fuzzing (BugReports), profiling, and AnalyticsReports (heatmaps, deaths, stats, events and work days survived).
5. **Production reports.** JSON task specs, EvalReports, token-spend tracking, and a status brief to the Studio Director.
6. **Media.** Department timelapses, 4K screenshots, Shorts and longer videos. Promotional posts go to YouTube, X, Bluesky, Reddit, Instagram, TikTok, the studio website and itch.io, only after the Studio Director approves each post.

The crew has **18 agents in 7 departments**, with a budget of **680 calls / 1,430,000 tokens**:

The Character Generator Pipeline adds three pipeline agents (not in the GDD v1.4 budget): the **Character Generation Agent** (Art), the **Character Evaluator Agent** (QA) and the **Character Revisor Agent** (Art). The Enemy Generator Pipeline adds three more: the **Enemy Generation Agent** (Art), the **Enemy Evaluator Agent** (QA) and the **Enemy Revisor Agent** (Art), roles [`21`](Agents/21-EnemyGenerationAgent.md)-[`23`](Agents/23-EnemyRevisorAgent.md). The Map Generator Pipeline adds the **Map Generation Agent** (Art), the **Map Evaluator Agent** (QA) and the **Map Revisor Agent** (Art), roles [`24`](Agents/24-MapGenerationAgent.md)-[`26`](Agents/26-MapRevisorAgent.md). The [Style Guide pipeline](Pipelines/StyleGuide/README.md) adds the **Style Guide Generation Agent** (Art), the **Style Guide Evaluator Agent** (QA) and the **Style Guide Revisor Agent** (Art), roles [`28`](Agents/28-StyleGuideGenerationAgent.md)-[`30`](Agents/30-StyleGuideRevisorAgent.md), hired in Paperclip.

- **Production:** Orchestrator, Game Director, Tech Director
- **Programming:** Gameplay, Player, Inventory and Multiplayer Engineers
- **UI/UX:** UI/UX Designer
- **Art:** Lead, Environment, Technical and Juice Artists
- **Audio:** Audio Designer
- **QA:** Automation Tester, Data Analyst
- **Media:** Timelapse Tracker, Film Crew, Publisher

The **Studio Director** (the solo human developer) owns the design, the UI/UX and the final call. Nothing merges or goes public without the Studio Director's approval.

## Current output: the playable prototype

The first deliverable is a single-work-day prototype in `trunk/Assets/ClosingCrew/`.

**To play:** open `trunk/` in Unity 6000.6.5f1, open `Assets/ClosingCrew/Scenes/ClosingCrew.unity` (or use the menu **Closing Crew > Play Prototype**), then press Play.

### Flow
Main Menu -> SINGLEPLAYER -> Character Roster -> PROCEED -> Team Huddle (lobby inside the store; gamepads press A to join, up to 4) -> Work Day -> Victory menu (3 s, back to the main menu) or "You Lose" menu (3 s, the work day starts over).
Main Menu -> MULTIPLAYER (LAN) -> Character Roster -> PROCEED -> LAN menu (Host game, Browse LAN games, Join by IP address; BACK returns to the roster) -> Team Huddle as the LAN lobby. The host starts the work day, and after a win the crew goes back to the huddle together.

**Character Roster:** your saved crew members, as a scroll list on the right. Each button shows the character's headshot and name. The selected crew member is previewed full-body in the middle (the first one is selected when the roster opens).
- **CREATE NEW** opens the Character Editor. Its **EXPORT** adds the character to the roster (exporting again in the same session updates it), and CLOSE returns to the roster with the new character selected. The main menu's CHARACTER EDITOR also adds to the roster.
- **DELETE** removes the selected crew member after a second click (CONFIRM DELETE).
- **PROCEED** plays as the selected crew member: its look and name (shown above the head in game, and sent to LAN games).
- **BACK** returns to the main menu.
- The roster is saved on this PC (PlayerPrefs). A character exported before the roster existed becomes its first entry.

### Work day (4:00)
- **Daytime (1:00):** A freight truck arrives about 3 s in and drops 3 product pallets at the back door. Customers start shopping.
- **Nighttime (3:00):** The event director fires 1-2 random events, then adds another one at the 2:00 mark. The seven events are panicked mob (15-30), alien invasion (troopers 1-3 at a time, tractor beam abducts customers), the mist (fog + 5-10 tentacle beasts ambushing outside), zombie outbreak (20-40), EF4 tornado (30 s), fight with another grocery store (10-20 rival crew in vans), and Hell on Earth (2-5 demons in 1-3 groups climb out of fiery portals to hell that open in the ground, then hunt every crew member and customer; the portals burn with the Vodka fire and seal once their demons are out).
- **Closing (the final minute of nighttime):** Mop spills, clean bathrooms and face products. To win, every item on the closing checklist must be done with at least one crew member alive.

### Store loop
1. Attack a pallet to break it into boxes.
2. Walk into a box to carry it, then walk up to a shelf to set it on the edge.
   Or walk the box into a shopping cart to load it (up to 4 boxes), then push the cart (E) up to a shelf to unload the boxes onto its edge. A loaded cart can't be returned to the corral.
3. Attack the box to open it, then stand by the shelf to unload it. Two boxes fill a shelf.
4. Attack the empty box to flatten it. The cardboard lands on the lower shelf of the closest cart within 6 m (up to 6 sheets), or on the floor if no cart has room. Cardboard you carry (up to 3) also lands on a cart's lower shelf as soon as you're within 6 m of a cart with room. Carry the cardboard to the baler, or push the cart there to hand over its whole shelf, and stand there to bale it. Cardboard on a cart stays there until the cart reaches the baler, and a cart with cardboard can't be returned to the corral.

Alongside that:
- Ring up customers at a register. Liquor sales need an ID check and take longer.
- Assist confused customers.
- Share expired products (you get a free item).
- Push stray carts into the corral.

### Economy
- The sales goal is $1000 and sales start at $0.
- Surplus over the goal repairs the store ($1 = 1 HP) and goes to store funds.
- Each surviving crew member earns a $40 salary.
- Crew members can spend their own money at the service desk. Purchases count toward sales. If all 3 item slots are full, the item is consumed immediately.
- Money is capped at $99,999. Money, store funds and character details persist (PlayerPrefs).

### Combat and progression
- Every crew member starts with a box cutter.
- Killed enemies drop weapons (bat, crowbar, fire axe, shock rifle), armor (safety vest, riot armor, alien plating) and products.
- Products follow the GDD table: Candy Bar, Beef Jerky, Teriyaki Bowl, Energy Drink, Lasagna, Vodka, Wine, Beer.
- Vodka is flammable: tap its item key to drink it, or hold the key to throw the bottle at the cursor. It bursts into a fire that burns enemies for 6 seconds. Crew members and customers don't burn.
- Crew members earn XP for kills. Each level-up shows a popup with the Health and Movement Speed increase.
- When a crew member dies, they lose all their gear.

### Store
The store has 10,000 HP and 10 damage states. Walls darken and tilt and rubble piles up as it is damaged. At 0 HP it collapses and the day is lost.

### Controls
| Action | Keyboard + Mouse (P1) | Gamepad (P2-P4) |
|---|---|---|
| Move (8-axis) | WASD / arrows | Left stick |
| Aim | Mouse | Right stick |
| Attack (drops a carried box) | Left click | X / RT |
| Dodge | Space | A |
| Pick up / equip / grab cart / buy | E | Y |
| Use item 1-3 | 1 / 2 / 3 | D-pad left / up / right |
| Throw Vodka | Hold 1 / 2 / 3 (aims at the cursor) | Hold the d-pad direction (throws straight ahead) |
| Switch weapon | Mouse wheel | LB / RB |
| Next product at the service desk | Q | D-pad down |
| Pause | Esc | Start |

### LAN multiplayer (Unity Netcode for GameObjects)
Up to 4 players on the same local network. No account or internet connection is needed.
- **Main menu > MULTIPLAYER (LAN)** shows this PC's IP address (every adapter, port 7777) as soon as it opens, with three options:
  - **Host game:** a lobby name, and public or private. A private lobby needs a password, which is sent hashed, never in plain text.
  - **Browse LAN games:** lobbies on the network appear by themselves (UDP broadcast on port 47777), with players/4 and public or private. A private one asks for its password.
  - **Join by IP address:** for networks that block broadcast.
- The host turns a joiner away, with the reason, for a wrong password, a full lobby, a work day that has already started, or a different game version.
- The host's team huddle is the lobby. Each joiner plays one crew member with their own look and money from their PC, and can press A on a gamepad to play with it. The host can still add couch players with gamepads.
- **The host's PC runs the work day.** Each client sends its controls to the host every frame and draws what the host sends 20 times a second, blended 0.1 s behind: crew, enemies, customers, boxes, carts, loot, events, the checklist, store health, sounds and the feed.
- Each PC's camera follows its own player. The shop, error and level-up pop-ups show only for the player at that PC. Opening the menu doesn't pause a LAN game.
- After a win every player's salary is saved on their own PC. A player who leaves mid-day goes down where they stood, and their slot frees up at the next huddle. If the host leaves, everyone returns to the multiplayer screen with "The host ended the session."
- Windows Firewall asks to allow Closing Crew the first time a PC hosts. Allow it on private networks.
- **Testing two copies on one PC:** **Closing Crew > Build LAN Test Player** builds `trunk/Builds/LanTest/ClosingCrew.exe`. Start one copy with `-ccHost` and another with `-ccJoin 127.0.0.1`. Add `-batchmode -nographics -ccSmoke 20 -ccLog out.jsonl` to run headless and log what each side sees (`NetSmoke.cs` lists every option).

### Not in the prototype yet (owner agent)
- Voxel map and per-voxel destruction (Environment Artist).
- Canvas UI and drag-and-drop inventory (UI/UX Designer, Inventory Engineer). The prototype uses IMGUI placeholders.
- 2.5D illustrated sprites, shaders and post-processing (Lead, Technical and Juice Artists).
- Score, VO and ambience (Audio Designer). SFX are procedural placeholders.
- Automated tests and analytics (Automation Tester, Data Analyst).

## Code layout (`trunk/Assets/ClosingCrew/`)
| Folder | Contents |
|---|---|
| `Scenes/ClosingCrew.unity` | Prototype scene: one GameObject with `ClosingCrewBootstrap`. Listed first in Build Settings. |
| `Scripts/Core` | `GameManager` (flow, timer, checklist, economy), `GameConfig` (all GDD numbers), `CameraRig`, `PlayerInputSource`, `SaveData`, `Art`, `Sfx`, bootstrap |
| `Scripts/Gameplay` | Store loop: `StoreBuilder`, `TaskZone`, `ProductContainer`, `ProductPallet`, `ProductBox`, `Cardboard`, `Baler`, `CheckoutLane`, `PurchaseCounter`, `ShoppingCart`, `Truck`, `StoreStructure`, `LootDrop`, `Projectile`, `Firebomb` (thrown Vodka and fire), `Health` |
| `Scripts/Actors` | `CrewMember`, `CrewLook`, `Customer`, `Enemy`, `NavMover` |
| `Scripts/Events` | `EventDirector`, `Tornado`, `AlienShip` |
| `Scripts/UI` | `GameHUD` (all screens, including the multiplayer screen) |
| `Scripts/Net` | LAN multiplayer: `Net` (mode), `NetSession` (NGO host/join and approval), `LanDiscovery` (lobby beacons, this PC's IP), `NetProtocol` (messages), `NetReplication` and `NetEntities` (snapshots), `NetReplica` (smoothing), `NetSmoke` (command-line test harness) |
| `Scripts/Editor` | `Closing Crew` menu: open/play the scene, rebuild it, add it to Build Settings, build the LAN test player |

Everything is built at runtime from primitives, so the prototype has no prefab or art dependencies. NPCs use a NavMesh baked at runtime (AI Navigation package). If the bake fails, they fall back to straight-line movement.
