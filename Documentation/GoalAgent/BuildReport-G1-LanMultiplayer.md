# Goal Agent Build Report: G1, LAN multiplayer

**Built:** 19 Nov 2026 · **Approved by:** Studio Director · **Priority score:** 6.05 · **Status:** done, staged for review (branch `ticket/G1-lan-multiplayer`)

## What was built
LAN co-op as the GDD describes it. Procedures: *"From the main menu a player can create a new multiplayer game via the multiplayer button or join an existing public or private multiplayer lobby or game. Joining a private lobby or game requires knowing the password set by the host."* Technical Strategy: a client-hosted listen server for up to 4 players, now on **Unity Netcode for GameObjects (NGO) 2.13.3 and Unity Transport 6.6.0**.

- **Multiplayer screen:** the main-menu MULTIPLAYER (LAN) button opens a screen that shows **this PC's IP address** as soon as it opens (Studio Director request). It lists every active adapter, prefers the one with a gateway, and shows port 7777. It offers three options:
  - **Host game:** a lobby name, and public or private. A private lobby needs a password.
  - **Browse LAN games:** a live list of lobbies on the network, with players/4, public or private, and greyed-out rows for full, in-progress or other-version lobbies.
  - **Join by IP address.**
- **Joining:** the host turns a joiner away, with the reason on their screen, for:
  - a wrong password (passwords travel as a SHA-256 hash, never in plain text)
  - a full lobby
  - a work day that has already started
  - a different protocol version

  A join to an address with no host gives up after about 5 s and says why.
- **Discovery:** the host broadcasts a small UDP beacon every second on port 47777. Lobbies that go quiet drop off the list after 3.5 s.
- **Lobby:** the host's team huddle is the lobby. Each joiner plays one crew member with their own look and money from their own PC, and can switch to a gamepad with A. The host keeps couch co-op gamepads, up to 4 players in all. Only the host starts the work day.
- **One world:**
  - The host picks the map and a Random seed. Clients build the identical store from them, so a test checks every shelf position matches.
  - The host runs the whole simulation. A client only shows it: every simulation `Update` is guarded by `Net.Simulates`.
- **Input up, state down:**
  - **Input:** each client sends its controls every frame. Presses travel as counters, so a lost or merged frame never drops one. The host plays them through `PlayerInputSource`, so `CrewMember` runs unchanged.
  - **Snapshots:** the host sends 20 snapshots a second. They carry the crew, every runtime-spawned object, the shelves and tasks, the day clock and phase, sales, the checklist, store health, events and mist, and every sound effect and feed line.
  - **Objects:** objects are found in the game's own registries and given network ids. Clients build them with the same `Spawn()` the host used, and blend them 0.1 s behind the host.
- **Per-PC view:**
  - Each PC's camera follows its own player.
  - The shop, error and level-up pop-ups show only for the player at that PC, whose card says "(you)".
  - Opening the menu in a LAN game doesn't pause the work day for anyone.
- **Ending a day and leaving:**
  - After a win the crew returns to the huddle together, and each player's salary is saved on their own PC. The host never writes a LAN player's money into its own save slots.
  - A player who leaves mid-day goes down where they stood, and their slot frees up at the next huddle.
  - If the host leaves, clients return to the multiplayer screen with "The host ended the session."
- **Testing aids:**
  - The **Closing Crew > Build LAN Test Player** menu item builds a Windows player.
  - `NetSmoke` runs two copies headless from the command line (`-ccHost`, `-ccJoin`, `-ccPassword`, `-ccStartAfter`, `-ccEvent`, `-ccLog`) and logs what each side sees.
- **Fix found along the way:** crew members crawled at very high frame rates, because the CharacterController ignores moves under 1 mm. They now use `minMoveDistance = 0`, which is Unity's recommendation. This affects offline play too, at vsync-off frame rates.

| File | Change |
|---|---|
| `Packages/manifest.json`, `ClosingCrew.asmdef`, test asmdef | NGO 2.13.3, Transport 6.6.0, Collections references |
| `Scripts/Net/` (new) | `Net` (mode flags), `NetSession` (NGO host/join/approval, messages), `LanDiscovery` (beacons, local IPs), `NetProtocol` (join request, beacon, input frame, crew roster, ids), `NetReplication` + `NetFx` (snapshots, sounds, feed), `NetEntities` (object ids, spawn/despawn/state, tasks), `NetReplica` + `NetClock` (smoothing), `NetSmoke` (two-process harness) |
| `Scripts/Core/GameManager.cs` | Seeded world for LAN, remote players, client world and roster, snapshot globals, LAN pause, departures, salary save |
| `Scripts/Core/PlayerInputSource.cs` | Remote players (input frames replayed on the host), client sampling |
| `Scripts/Actors/CrewMember.cs` | Spawn from a LAN identity, replicated state, replica mode, `minMoveDistance` fix |
| `Scripts/UI/GameHUD.cs` | Multiplayer screen with IP, LAN huddle, "(you)" cards and per-PC pop-ups, end screens, How to Play |
| Simulation scripts (`Customer`, `Enemy`, `EnemyController`, carts, boxes, events, fire, ...) | `Net.Simulates` guards and small `ApplyNet` hooks. Customer colours and enemy looks record what was rolled. Offline rolls are unchanged |
| `Scripts/Editor/BuildTools.cs` (new) | Build LAN Test Player |
| `Tests/PlayMode/LanMultiplayerTests.cs` (new) | 24 PlayMode tests |

## Why this gap
1. **It had the highest score: 6.05.** It was blocked only by the GDD's choice of Unity Coherence, which needs an SDK and an account. On 19 Nov the Studio Director moved the netcode to Unity NGO, which comes from the Unity registry and needs no account. The GDD v1.5 and the docs were updated to match, and that unblocked G1.
2. **The GDD is explicit (confidence 9).** It names the multiplayer button, public and private lobbies, the password, a listen server and a 4-player cap, and the code had none of it.
3. **The risk (9) was handled in five steps, each committed with the full suite green:**
   1. packages and client guards
   2. lobby
   3. crew input and sync
   4. the whole store
   5. leaving, winning and docs

**Design calls the GDD leaves open:**
- A client machine plays one crew member.
- LAN only, with no internet relay.
- Clients see the world about 0.1 s behind the host, with no prediction.
- Joining is allowed in the huddle only.
- The host's open menu doesn't pause a LAN game.
- After a LAN win the crew returns to the huddle instead of the main menu.
- Cosmetic randomness may differ between PCs (rubble positions, debris physics).

## How it was checked
- **Re-scan:** I re-read the GDD Procedures and Technical Strategy text against the new code. Every point is met: multiplayer button, create, join, public and private, password, listen server, 4 players.
- **New tests** (`LanMultiplayerTests`, 24 of 24 passing):
  - protocol round trips
  - password hashing and every approval rule
  - beacons and the browse list
  - this PC's IP on the multiplayer screen
  - hosting and broadcasting a lobby
  - an unreachable host
  - the same store from map + seed
  - remote presses replayed once
  - a LAN player moving and fighting on the host, and still playing while the host's menu is open
  - a host-to-client loopback of the crew, and of the whole store (one of every object, plus a despawn)
  - the feed and sounds relay
  - leaving mid-day
  - salary saved on each player's own PC
  - offline unchanged
- **Two real processes on one PC** (`NetSmoke`):
  - A wrong password is refused, and the right one joins as P2 on the same map, seed and shelf positions.
  - The client's scripted input walked P2 10.7 m on the host and 10.5 m as drawn on the client, ending on the same spot, swinging.
  - **Zombie outbreak:** host and client logs were identical at every sample (32 enemies, customers, truck, 3 pallets, 3 carts, store HP falling, the same feed lines), with no client errors.
  - The client leaving mid-day put P2 down on the host, and the day went on. The host leaving sent the client back to the multiplayer screen with "The host ended the session."
- **Regression:** the full PlayMode suite passes, 156 of 156.
- **Not yet checked:** two separate PCs on a real LAN (broadcast through a router, Windows Firewall prompts). This needs the Studio Director's playtest.

## What's next
After the re-rank, **G5, soundtrack, narrator VO and ambient audio (4.35)**, is the next gap that isn't blocked. It needs audio files or approved generated placeholders. **G6, choosing between saved crew members (3.45)**, needs no new files. The GDD v1.5's Progress line still lists LAN multiplayer as "still to do". The Studio Director may want to update it for the next GDD version.
