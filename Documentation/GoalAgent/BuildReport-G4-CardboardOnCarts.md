# Goal Agent Build Report: G4, cardboard onto carts

**Built:** 18 Nov 2026 · **Approved by:** Studio Director · **Priority score:** 4.35 · **Status:** done, staged for review

## What was built
Flattened cardboard now goes where the GDD's Procedures section says: *"The empty cardboard product box will immediately be loaded on the lower shelf of the closest product cart, or the nearby ground."*

- **Flattening:** attacking an empty box puts its cardboard on the lower shelf of the closest cart within 6 m. The cart must not be parked and must have room. The shelf holds 6 sheets, stacked under the basket, and they ride with the cart. Cardboard doesn't use any of the cart's 4 box spots.
- **Fallback:** if no cart in range has room, the cardboard lands on the floor next to the box, as before.
- **Baling:** push the cart up to the baler, and the whole shelf of cardboard goes into the baler in one step. Then stand there to bale it, as before.
- **Carried cardboard (Studio Director request, 19 Nov):** cardboard a crew member is carrying lands on a cart's lower shelf as soon as they're within 6 m of a cart with room. Their own pushed cart goes first, then the closest cart. If they're also at the baler, the baler takes the cardboard. If the shelf fills up, they keep the rest.
- **Cardboard on a cart stays put:** walking past a cart no longer picks up its cardboard. Otherwise a crew member would pick a sheet up and drop it straight back on the cart. Cardboard leaves a cart only when the cart is pushed to the baler. This changes the GDD's "picked up by moving within their trigger" rule, which now covers floor cardboard only.
- **Corral rule:** a cart with cardboard can't be returned to the corral. The pusher sees "Take the cart's cardboard (N) to the baler first". Without this rule, cardboard could get stuck in the corral, and "Flatten & bale cardboard" on the closing checklist could never be finished. Cardboard on carts counts toward that checklist item.
- **HUD:** cart labels show the cardboard count ("Stray cart [E] 3 cardboard"). While pushed, a cart with only cardboard on it says "push to the baler". The How to Play screen and the Documentation README describe it.

| File | Change |
|---|---|
| `Scripts/Gameplay/Cardboard.cs` | `cart` field, `Flatten()` (closest cart or the ground), `LoadOnCart()`. A sheet leaves its cart's list when it's picked up |
| `Scripts/Gameplay/ProductBox.cs` | Flattening calls `Cardboard.Flatten` |
| `Scripts/Gameplay/ShoppingCart.cs` | `cardboard` list, `CardboardCapacity` (6), `CardboardReach` (6 m), `LoadCardboard()`, unloading at the baler, the corral rule |
| `Scripts/Actors/CrewMember.cs` | `LoadCardboardOnCart()`: carried cardboard goes onto a cart within 6 m. Cardboard on a cart is never picked up |
| `Scripts/UI/GameHUD.cs` | Cart cardboard labels, How to Play line |
| `Tests/PlayMode/CardboardCartTests.cs` (new) | 8 PlayMode tests |

## Why this gap
1. **It was the highest-scoring gap that wasn't blocked.** G1 is still blocked on the Coherence SDK. G2 and G3 are done. G4 and G5 tie at 4.35, and G4 went first because it has the lower risk (2 against 5) and needs no outside assets. G5 needs audio files.
2. **The GDD is explicit.** The rule is one plain sentence. Before this build, `ProductBox` always dropped the cardboard on the floor (confidence 8).
3. **It completes the store loop's cart work from G2.** It stays inside the existing cart and cardboard scripts (risk 2).

**Design calls the GDD leaves open.** All of them are constants in `ShoppingCart` and easy to change:
- The cart has to be within 6 m, so cardboard doesn't jump across the store to a far-away cart.
- The shelf holds 6 sheets.
- The whole shelf goes into the baler in one step.
- Parked carts in the corral don't take cardboard.

## How it was checked
- **Re-scan:** I re-read the GDD sentence against the new code. A flattened box loads its cardboard onto the closest cart's lower shelf, or onto the nearby ground. Cardboard on a cart can still reach the baler, either carried or pushed, and it can't block the closing checklist.
- **New tests** (`CardboardCartTests`, 8/8 passing):
  - Cardboard lands on the closest cart's lower shelf.
  - When every cart is full, the cardboard lands on the ground.
  - Pushing the cart to the baler deposits its cardboard.
  - The corral refuses a cart with cardboard.
  - Carried cardboard lands on a cart 5.5 m away, and stays carried at 7.5 m.
  - A cart with room for only one sheet takes one, and the crew member keeps the rest.
  - Walking past a cart leaves its cardboard on it.
- **Regression:** the full PlayMode suite passed, 132 of 132. That includes `CartLoadingTests` (G2) and `VodkaThrowTests` (G3). I ran it again after the carried-cardboard change, and it still passed.

## What's next
After the re-rank, **G5, soundtrack, narrator VO and ambient audio (4.35)** is the next gap that isn't blocked. It needs audio files that the project doesn't have yet: a dark synthwave score, gruff narrator VO and eerie ambient cues. The Studio Director needs to supply them or approve generated placeholders. **G6, choosing between saved crew members (3.45)** can be built without any new files. The agent is waiting for the Studio Director's approval.
