# Goal Agent Build Report: G3, throwable, flammable Vodka

**Built:** 18 Nov 2026 · **Approved by:** Studio Director · **Priority score:** 5.05 · **Status:** done, staged for review

## What was built
Vodka now matches its row in the GDD's Products table: *"Gain 10 temporary health for 2 minutes. Flammable."* Target: *"Self or throwable."*

- **Drink or throw:** a tap on Vodka's item key (1-3, or the d-pad) drinks it, as before. Holding the key for 0.35 s throws the bottle instead. While the key is held, an orange bar fills under the item slot. Every other product is still used the moment its key goes down.
- **Aim:** on keyboard and mouse, the bottle lands at the cursor, 2-9 m away. A gamepad throws it 6.75 m straight ahead, the way the crew member is facing.
- **Flight:** the bottle flies in an arc. It shatters at the target, on the first enemy in its path, or on a wall.
- **Fire:** the shattered bottle leaves a burning patch 2.2 m across that lasts 6 s. It deals 1.2 damage per second to every enemy standing in it. Kills count for the thrower, so they get the XP. Fire follows the crew's attack rules, so crew members and customers don't burn. The fire has flickering flames, an orange spill and a point light, and the feed reads "P1's Vodka bursts into flames!"
- **HUD:** the service desk line reads "...Flammable - hold its item key to throw it". The How to Play screen and the Documentation README cover the throw.

| File | Change |
|---|---|
| `Scripts/Gameplay/Firebomb.cs` (new) | `ThrownBottle` (the arc, and shattering on a wall, an enemy or the target) and `FirePatch` (burn ticks, visuals, burning out) |
| `Scripts/Core/GameConfig.cs` | `ProductDef.throwable`, `flammable` and `ShopText`. Vodka is set to throwable and flammable. New tuning numbers `Throw*` and `Fire*` |
| `Scripts/Core/PlayerInputSource.cs` | `ItemHeld(i)` and `TryGetAimPoint()`, which finds the cursor's point on the ground |
| `Scripts/Actors/CrewMember.cs` | `UpdateItemKey` (tap or hold), `ThrowCharge`, `ThrowItem`. `UseItem` is now public |
| `Scripts/UI/GameHUD.cs` | Throw charge bar in the item slot, shop text, How to Play lines |
| `Tests/PlayMode/VodkaThrowTests.cs` (new) | 6 PlayMode tests |

## Why this gap
1. **It was the highest-scoring gap that wasn't blocked.** G1 (LAN multiplayer, 6.05) still needs the Coherence SDK and an account. G2 (5.40) was finished last time.
2. **The GDD is explicit, and the code clearly lacked it.** The GDD text says "Flammable" and "Self or throwable". `CrewMember.UseItem` always drank the item, and nothing in the code threw an item or started a fire (confidence 9).
3. **It's moderate gameplay value at low risk.** Vodka becomes a $15 crowd-control tool for the night events (impact 5). The change uses the existing `Hittable` and `GameConfig.CanHit` combat rules and adds one new script (risk 3).

**Design calls the GDD leaves open.** Change any of these if you want it different:
- **Controls:** tap to drink, hold to throw. This keeps the "use item (1-3)" control from the GDD and doesn't need a new button.
- **Fire numbers:** 2.2 m wide, 6 s long, 1.2 damage per second. One full burn (7.2 damage) kills any one enemy type that stays in it. The toughest has 6 HP. All of these live in `GameConfig`.
- **Who burns:** crew members and customers don't. The game has no friendly fire anywhere else. The store's walls don't burn either.
- **Other liquor:** Wine and Beer stay drink-only. The table marks only Vodka as flammable.

## How it was checked
- **Re-scan:** I re-read the Products table row against the new code. Vodka can still be drunk and can now be thrown, and the thrown bottle starts a fire. No other product can be thrown.
- **New tests** (`VodkaThrowTests`, 6/6 passing): Vodka is the only throwable product. A tap drinks Vodka (+10 temp HP), and Beer is still drunk on key down. A hold throws Vodka without drinking it, and the bottle shatters into fire within range. A bottle thrown at a zombie sets it on fire, the zombie burns to death, and the thrower gets the XP. Fire spares the crew and burns out.
  - **One test fix along the way:** my first version of the hold-and-throw test expected the bottle to land on a chosen point. In batch mode there's no mouse, so it lands straight ahead instead. I split the test into "a hold throws the bottle" and "a bottle thrown at an enemy burns it".
- **Regression:** I ran the full PlayMode suite, and all 124 tests passed. After that I made one last change (the shop text), recompiled, and reran `VodkaThrowTests` and `CrewGameTests` together: 10/10 passed, with no compile errors.

## What's next
After the re-rank, **G4, flattened cardboard onto the closest cart's lower shelf (4.35)** is the next gap that isn't blocked. G2's carts unblocked it. G5 (audio, 4.35) ties with it but needs audio files. The agent is waiting for the Studio Director's approval.
