# Goal Agent Build Report: G2, boxes on carts

**Built:** 15 Nov 2026 · **Approved by:** Studio Director · **Priority score:** 5.40 · **Status:** done, staged for review

## What was built
Shopping carts now haul product boxes, as the GDD's Procedures section asks: *"If the crew member moves near a cart while carrying a product box, they will put the box on the cart."*

- **Loading:** a crew member carrying a box who comes within 1.6 m of a cart puts the box in the basket. A cart holds 4 boxes, two side by side and two layers high. If a shelf with room is in reach, the box goes on the shelf instead. Your own cart is loaded before a stray one.
- **Hauling:** pushing a cart (E) over loose boxes picks each one up and loads it straight into the cart. The boxes ride with the cart.
- **Unloading:** push a loaded cart up to a shelf with room, and the boxes move onto the shelf's edge one at a time, ready to attack open. The rest of the store loop is unchanged.
- **Corral rule:** a loaded cart can't be returned to the corral. The pusher sees "Unload the cart's N boxes at a shelf first." Without this rule, a box could be stranded in the corral and the day could never close.
- **HUD:** the cart label shows its load ("Stray cart [E] 2/4 boxes", or "Cart 2/4 boxes - push to a shelf" while pushed). The How to Play screen and the Documentation README describe the cart.

| File | Change |
|---|---|
| `Scripts/Gameplay/ShoppingCart.cs` | `Capacity`, `LoadRadius`, `load`, `CanLoad`, `Load()`, `Unload()`, unloading at shelves, the corral rule |
| `Scripts/Gameplay/ProductBox.cs` | New `BoxState.OnCart`, `cart` field, `LoadOnCart()`. Scale resets when a box leaves the cart |
| `Scripts/Actors/CrewMember.cs` | `AutoInteractions` loads a carried box onto the nearest cart, after the shelf check |
| `Scripts/UI/GameHUD.cs` | Cart load labels, How to Play line |
| `Tests/PlayMode/CartLoadingTests.cs` | 3 new PlayMode tests |

## Why this gap
1. **Highest-scoring gap that wasn't blocked.** LAN multiplayer (G1) scored higher, at 6.05, but it depends on the Unity Coherence SDK and an account. Neither is in the project, so the agent couldn't start it. G2 was next, at 5.40.
2. **Real and explicit.** The GDD states the rule in one plain sentence. The code had no way to put anything on a cart, and the README's "Not in the prototype yet" list named it (confidence 9).
3. **It's in the core store loop.** Stocking shelves is what the crew does every daytime. Carts let one player move 4 boxes per trip instead of 1, which matters most in solo play (impact 6). Inventory and store-loop work is scheduled for week 4, 15–21 Nov (urgency 6).
4. **Low risk.** It stays inside four existing scripts and uses the shelf staging the game already has (risk 3).
5. **It unblocks G4.** Cardboard loading onto a cart's lower shelf needs carts that can hold things.

## How it was checked
- **Re-scan:** the GDD sentence was re-read against the new code. A carried box near a cart loads onto it. Boxes on carts can still reach the shelves, and a loaded cart can't block the closing checklist.
- **New tests** (`CartLoadingTests`, 3/3 passing): loading up to capacity, unloading onto a shelf, and the corral refusing a loaded cart.
- **Regression:** I ran the full PlayMode suite (118 tests) twice.
  - First run: `CharacterPipelineTests.Moves_InAllEightDirections` failed. The new test class runs before it and left the store scene loaded, so the review character walked into store walls. The cart tests now unload their scene on teardown, and that test passes.
  - Second run: 117 passed. `ReviewZoom_MouseWheelDrivesReviewCamera` hit its 180 s timeout. It passed in the first full run, and it passed again when I reran the cart and character pipeline tests together (42/42). It looks like an intermittent timing problem, not a regression from this change.

## What's next
Re-ranked after the build: **G3 throwable, flammable Vodka (5.05)** is the next unblocked gap. G4 (cardboard onto carts, 4.35) is now unblocked too. The agent is waiting for the Studio Director's approval.
