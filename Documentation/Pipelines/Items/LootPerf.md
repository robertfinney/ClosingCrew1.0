# Loot drops: an Animator per drop (LEV-39)

> Tech Director. Deferred from D1 ([`ItemRevisionLog.md`](ItemRevisionLog.md)). Base: `main` at `774cff02`.

## The question

Since D1, every `LootDrop` instantiates its item's prefab (`ItemDefinition.prefab`). Each drop therefore carries:

- an **Animator** (`Item.controller` or a Use override) that loops the Idle clip (bob plus a slow wobble) and is set to `AlwaysAnimate`;
- an **`ItemVisual.Update`** that pulses the glow colour;
- a **prefab `Instantiate`** at spawn time (root, Shadow/Fx, Glow/Fx, Visual, Motion, Sprite: 3 SpriteRenderers), with no pool.

Do we need pooling, or a shared animation driver?

## How it is measured

The `-ccStylePerf` player run (`StyleGuidePerf`) has two new rows. They run between "post-processing OFF" and the stress row:

| Row | What runs |
|---|---|
| Night + mist + 60 loot drops (Animator + ItemVisual each) | 60 prefab drops as shipped |
| Night + mist + 60 loot drops, Animators and ItemVisual off (baseline) | the **same** 60 drops with both switched off |

The run also adds:

- the note **"Loot A/B: ... ms a frame (... us a drop)"**, which is the difference between the two rows' average frame times;
- the row **`LootDrop.Spawn`** in the per-spawn table (avg, max and first call), which is the cost a pool would remove;
- `FrameStallProbe` records with the loot count, as before.

The field uses the kind shares from `LootDrop.Roll`: 30 products, 18 weapons and 12 armor, cycling every item, in a 12 m spiral around the crew (`StyleGuidePerf.SpawnFieldLoot`). The run seeds it with `SeedScenario(6)`. 60 drops is about twice a hard night's peak, because drops despawn after 60 s and loot chances are 0.2-0.6. The drops are destroyed before the stress row, which keeps its seed (5) and its enemy and fire set. The stress row now runs about 19 s later on the night clock, so compare it with care against older runs.

Regression test: `ItemGameTests.PerfLootField_IsPrefabLoot_AndItsAnimationSwitchesOffAndOn`.

## Decision rule

Frame budget at 60 fps: 16.7 ms.

| Result | Action |
|---|---|
| A/B delta **< 0.5 ms** a frame (under 3 % of budget) and `LootDrop.Spawn` max **< 2 ms** | **Close: no pooling, no shared driver.** Record the numbers here. |
| A/B delta **>= 0.5 ms** | Shared driver: one `LootIdleDriver` writes every drop's Motion bob/wobble and glow pulse in one Update. Each drop's Animator stays disabled until `Collect` enables it for the Pickup clip. |
| `LootDrop.Spawn` max **>= 2 ms**, or hitches in `FrameStallProbe` records at kill time | Prewarm pool per item prefab, like `Enemy.PrewarmPerPrefab`. |

## Expected result (estimate, not a measurement)

These are estimates. No Unity editor or player runs in the agent container.

- Animator: 1 layer, 3 states, a few transform curves. About 2-5 us per drop, split between the main thread and animation workers. 60 drops: **about 0.1-0.3 ms**.
- `ItemVisual.Update`: one sine and one colour write. Under 1 us per drop, so **about 0.01-0.05 ms** for 60.
- `LootDrop.Spawn`: about 0.05-0.3 ms each. The first call may cost 1-3 ms while the prefab loads.

I expect the first row of the decision rule: close with numbers.

## Not changed, on purpose

`Animator.cullingMode` could be `CullCompletely` for loot. That would be gameplay-safe, because `ItemPickup.Collect` destroys on a timer, not on animator state. It would, however, stop off-camera Animators in PlayMode tests: `Loot_IsTheItemsPrefab_WithItsFlatTintedGlow` spawns loot 30 m off and checks `InState(Idle)`. Change it only if the A/B delta calls for it, and adjust those tests then.

## Results

_Pending: Studio Director's Windows `-ccStylePerf` run._
