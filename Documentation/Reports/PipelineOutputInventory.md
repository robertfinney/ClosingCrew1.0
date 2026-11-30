# What the pipelines produced — content in the playable build

As of 29 Nov 2026, `main` at 5ce6a23f (Windows player r23; WebGL r25). Everything below is loaded by the game scene `ClosingCrew.unity` in a normal work day unless marked otherwise. **Origin** says who made it: a content pipeline (agents generating assets), or the design documents and code written outside the pipelines. Review scenes and editor tools are listed separately at the end because players never see them.

## Characters (Character Generator Pipeline)

| Asset | Count | Detail |
|---|---|---|
| Crew prefabs | 5 | `Character1` … `Character5`, rigged 2D sprite bodies, 8 screen directions |
| Crew animations | 10 | Idle, Walk, Attack, Dodge, Action, Pickup, Push, PushIdle, UseItem, Downed |
| Character Editor | 1 | `Prefabs/UI/CharacterEditor`: body, skin, hair, facial hair, eyes, clothes; saved roster |
| Sprite parts | 47 | Heads, hair, torsos, limbs, clothing (rendered from SVG) |

Customers reuse the crew bodies with random NPC looks.

## Enemies (Enemy Generator Pipeline: round 1 in session, round 2 in Paperclip)

21 enemy prefabs (`Enemy1` … `Enemy21`), 8 types, each with Idle, Walk, Attack, Dodge and Death (32 animation clips, some shared), 209 sprite parts.

| Enemy | Variants (names) | Night event |
|---|---|---|
| Angry protester | random NPC look per spawn | Panicked Mob |
| Rival store crew | Raider, Secret Agent | Grocery War |
| Frenzied zombie | Shambler, Screamer, Rotter | Zombie Outbreak |
| Alien shock trooper | Dome Grey, Tallhead, Ridgeback | Alien Invasion |
| Tentacle flesh beast | Watcher, Maw, Abomination | The Mist |
| Hellspawn demon | Warlord, Chainbearer, Hollow | Hell on Earth |
| Giant worm *(round 2)* | Sandmaw, Lamprey, Gnasher | Giant Worms |
| Synthetic robot *(round 2)* | Trooper, Enforcer, Stalker | Robot Uprising |

## Levels (Map Generator Pipeline)

| Map | Content |
|---|---|
| `Map1`, `Map2`, `Map3` | Destructible voxel town around the grocery store, each from its own seed: suburbs on either side, 1–2 office buildings, 8–9 checkout lanes, parking lot, roads, street lights |
| Store interior (all maps) | Sales-floor aisles, 3 restrooms, break room, liquor room, freezer, back room, loading dock, service desk, baler, backup generator |
| Texture atlas | 64 voxel tiles; voxel props (shelves, checkouts, toilets, lockers, cars, …) |

## Items (Item Generator Pipeline)

33 item definitions with world sprites, UI icons and prefabs; 77 sprites.

| Kind | Items |
|---|---|
| Products (8 × 3 cosmetic variants) | Candy Bar, Beef Jerky, Teriyaki Bowl, Energy Drink, Lasagna, Vodka, Wine, Beer |
| Weapons (6) | Box Cutter, Baseball Bat, Crowbar, Fire Axe, Shock Rifle, Vodka Firebomb |
| Armor (3) | Safety Vest, Riot Armor, Alien Plating |
| Shelves stocked | Snacks Aisle, Deli & Drinks, Liquor Aisle |

Also: back-lit icons in the HUD and service-desk shop, gear sprites on the crew, a carried 2D customer basket, loot drops as item prefabs.

## Look and feel (Style Guide Pipeline)

| Asset | Detail |
|---|---|
| Fonts | Kingthings Serifique (4 weights), PT Serif (4 styles), Bloody (event banners) |
| Shaders | Blob shadow, glow, mist, particle alpha, sprite hit-flash, sprite recolor |
| VFX sheets | Fire flipbook, embers, scorch decal, electric arcs, orb and sparks, shadow hatch |
| Post-processing | Moods for day, night, closing and the mist; hit pulses |
| Juice | Hit flash, hit-stop, screen shake, failing street lamps |
| Night lighting | Sodium street lights, store ceiling lights, neon store sign (the dawn transition between work days is game code, not this pipeline) |
| Task markers | Expired-products pile, wavy puddles (spills, restrooms), see-through facing row |

## Dialogue and on-screen text

**Origin: the design documents (`NightEventStats.csv`) and game code, not a content pipeline.** No pipeline generated dialogue, and there is no recorded voice.

Night-event banners and narrator flavour lines (shown when the event starts):

| Banner | Flavour line | Work days |
|---|---|---|
| PANICKED MOB | "They heard we still had bread. Now the whole town wants in, and nobody's waiting in line..." | 1–3 |
| ZOMBIE OUTBREAK | "The regulars are back, and they're hungrier than ever. Check every face before you ring them up..." | 1–3 |
| EF4 TORNADO | "The sky's gone green and the sirens won't stop. Grab something heavy and hold on..." | 1–3 |
| GROCERY WAR | "Value Barn's night shift rolled up in vans. This town only needs one grocery store..." | 1–3 |
| GIANT WORMS | "Creeping out of the ground, ancient giant worms hunger for human flesh..." | 1–3 |
| ALIEN INVASION | "Lights over the parking lot. Whatever they came shopping for, it isn't groceries..." | 2–5 |
| THE MIST | "The fog has teeth tonight. Keep the doors closed..." | 2–5 |
| HELL ON EARTH | "A portal to hell opens and demons spill forth..." | 2–5 |
| ROBOT UPRISING | "A regimented robotic army appears on the horizon. The time of humanity has come to an end..." | 4–5 |

Event feed lines (19 in code), for example: "Team huddle! Gamepad players press A / Start to join." · "Nighttime has fallen. Something is coming..." · "CLOSING TIME! Mop the floors, clean the bathrooms, face the products." · "A freight truck is pulling up to the back door." · "ID checked. Liquor sale approved." · "A customer was beamed up by the alien ship!" · "The tornado has left the area."

## Audio

**Origin: not a content pipeline.** 14 sound-effect slots (`Resources/Audio/Sfx`: swing, hit, pickup, error, complete, level up, alarm, cash, death ×2, shot, game over, countdown tick, countdown go), with a procedural fallback tone when a clip is missing. **Not in the build:** soundtrack, narrator voice-over, ambient audio.

## Not seen by players

Review scenes `CharacterReview`, `EnemyReview`, `ItemReview`, `MapReview`; the review captures in `Documentation/Pipelines/*/Captures`; evaluation and revision logs; editor builders and capture tools; 358 PlayMode tests.
