# LEV-22 hand-off: white hit flash, local hit-stop, green and gold pulses

Juice Artist, branch `ticket/LEV-22-hit-juice` (from `main` 3addd3f2). Covers evaluation improvements 4, 10 and 11.
**Not compiled.** No Unity or C# compiler on this machine, so the first compile happens in the Windows session.

## What changed

### 1. White hit flash (improvement 4)
- **New shader** `Art/Shaders/Resources/ClosingCrewSpriteFlash.shader` (`ClosingCrew/SpriteFlash`, new `.meta`). It is a copy of URP 17's own `Sprite-Unlit-Default`, which the rig parts use (material guid `9dfc825a…`). It keeps the same includes, flip, instancing, skinning, blend and `unity_SpriteColor`, so a part looks the same on it. The only addition is `c.rgb = saturate(c.rgb + _Flash * _FlashColor.rgb)`, with alpha left alone. `_Flash` and `_FlashColor` sit in `UnityPerMaterial`, so the shader stays SRP-batcher compatible.
- **`ClosingCrewSpriteRecolor.shader`** (the customer shirts) gets the same `_Flash` / `_FlashColor` term. It does nothing until something sets `_Flash`.
- **`CharacterRig.Flash(amount)`** (`Scripts/Characters/CharacterRig.cs`):
  - The first 40 % of the flash (`WhiteShare`) is pure white through `_Flash = 1`. The rest fades through the existing red tint, which now runs over that remaining 60 %.
  - The material is swapped **only while a flash runs.** On a hit, each part on `Sprite-Unlit-Default` borrows one shared static material (`Character Hit Flash`). When the flash ends the part gets its own material back and its property block is cleared with `SetPropertyBlock(null)`. Out of a hit, the rig renders exactly as it does today and stays in the SRP batcher.
  - Parts whose shader already has `_Flash` (customer shirts) only get the property block. Parts on any other shader just get the red tint, as before.
  - `_Flash` is set through one static `MaterialPropertyBlock`, and only when the white value changes (twice per hit), so nothing is written per frame and there are no per-frame allocations. Sorting is untouched because sorting layer and order live on the renderers. The outline is baked into the sprites and is unaffected.
  - New public members: `FlashId`, `WhiteShare`, `WhiteFlash`.
  - New `OnDisable` on the rig ends the flash and the hit-stop, so a disabled or pooled rig never keeps the borrowed material.
- `CrewBody.OnDamaged` and `EnemyController.OnDamaged` now also call `rig.Flash(1f)` right away. Before, the flash only started in the next `LateUpdate`.

### 2. Hit-stop (improvement 11)
- `CharacterRig.HitStop(seconds = 0.05f)` sets this rig's own `Animator.speed` to 0 and restores the previous speed in the rig's `LateUpdate` once the time is up (`Time.time`). A second hit while frozen extends the stop.
- Called from `CrewBody.OnDamaged` and `EnemyController.OnDamaged` (hit handling only, no spawning code touched). Both run from `Health.Damaged`, so LAN clients get the flash and the hit-stop through `Health.SetReplicated` too.
- `Time.timeScale` is never touched. Movement and simulation carry on; only that actor's pose freezes.

### 3. Green and gold pulses (improvement 10)
All pulses use strength 0.15 and fire only for crew played on this PC (`Net.IsLocalSlot`). Because a weaker pulse never cuts a stronger one short, the red damage pulse always wins over them.

| Pulse | Host / offline | LAN client |
|---|---|---|
| **Green**, shock bolt hit (`Gameplay/Projectile.cs`) | In the hit branch of `Update` when `owner` is local. | The replica has no owner, so on its first frame the bolt checks whether it appeared within 2.5 m of a local crew member. When the host removes it, `OnDestroy` pulses green if the bolt was within hit radius + 1.2 m of a target. That is a hit, not a fizzle. |
| **Gold**, loot pickup | `CrewMember.PickUpLoot` calls `LootDrop.FeelGold(this, 0.4f)`. One line, and it skips a pickup refused because the item slots are full. | New `LootDrop.OnDestroy`: pulses gold if the nearest living crew member within pickup reach (1.8 m) is local. It skips loot that timed out and world teardown. |
| **Gold**, end-of-day cash | `GameManager.Victory`: gold for each local crew member who earns the salary. | `GameManager.OnSnapshotApplied`, in the same place the client saves its salary, if our crew member is alive. |

`LootDrop.GoldPulse`, `LootDrop.FeelGold` and `Projectile.HitPulse` hold the colours (gold 1, 0.78, 0.25; green 0.3, 1, 0.4).

### 4. Tests (`Tests/PlayMode/StyleGuideTests.cs`, LEV-22 section)
- `HitCrewMemberFlashesWhiteThenGetsItsOwnLookBack`: checks that `_Flash` is above 0 on more than 5 of the hit crew member's renderers, then back to 0 with the original material after the flash.
- `HitStopFreezesOnlyTheHitActorsAnimationBriefly`: on a hit the crew member's animator speed is 0 while an enemy keeps animating and `Time.timeScale` stays 1. The speed is restored after 0.15 s. Same check for the enemy.
- `LocalLootPickupPulsesGold`: a local `PickUpLoot` raises `PulseAmount` to about 0.15. `FeelGold` does nothing for a crew member played on another PC.
- `LocalShockBoltHitPulsesGreen`: a bolt fired by `Crew[0]` at a zombie raises `PulseAmount`.

## Files outside the listed set (small call-site edits)
- `Scripts/Actors/CrewMember.cs`: 1 line in `PickUpLoot`.
- `Scripts/Core/GameManager.cs`: 1 line in `Victory`, 1 line in `OnSnapshotApplied`.
- `Scripts/Gameplay/LootDrop.cs`: `GoldPulse`, `FeelGold`, and a client-only `OnDestroy`.
- `Scripts/Gameplay/Projectile.cs`: the green pulse, plus the client-side "my bolt / on a target" checks.

## What to check in the build
1. **Compile first.** If the new shader shows pink, its includes (`Shaders/2D/Include/Core2D.hlsl`, `2DCommon.hlsl`) don't match the installed URP. They are the same includes `Sprite-Unlit-Default` uses in the `com.unity.render-pipelines.universal@2309ae255609` package cache.
2. **The flash reads.** Hit a crew member and an alien on the dark parking lot at night. You should see a crisp white silhouette for about 70 ms, then the red fade. Translucent parts such as an enemy's aura should stay translucent. Nothing should keep a white or red cast afterwards, and sorting should be unchanged.
3. **Hit-stop.** A hit should cause a short pose freeze on that actor only. Other actors and the camera keep moving, and there is no global slow-down.
4. **Pulses.** A shock-rifle hit gives a faint green edge. A loot pickup and the Victory screen give a faint gold edge. A second PC on LAN gets them only for its own player.
5. **Frame time.** Each hit costs a material swap and a property-block write on about 27 renderers, twice per flash. Nothing runs per frame outside a flash. It should be well under the 1 ms budget, but please confirm in the profiler during a big fight.

## Known limits
- On a LAN client the green and gold pulses rely on position checks, because the host doesn't send who fired a bolt or who picked up loot. If two players stand within reach of the same loot, the nearer one gets the pulse. A bolt that fizzles right next to an enemy may count as a hit.
- `CrewMemberInput` (the prefab's own driver, used in the character review scenes) gets the white phase through `CharacterRig.Flash`, but not the hit-stop. It is not one of my files.
