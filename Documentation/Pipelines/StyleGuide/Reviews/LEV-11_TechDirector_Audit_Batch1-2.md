Audit: APPROVE

Scope: 571f1857, bc9e33bd, 6feea97d, read from the commits. I found no Critical or Major issues. Mist and shadows also work on LAN clients: `ApplyNet` → `FogOn` builds the mist on clients, and the reveal uses `Net.IsLocalSlot`. Clients spawn enemies and customers through `Spawn`, so they get shadows too. The HUD reads replicated state only. URP PC uses Forward+, so there is no per-object light limit. Follow-ups, all Minor:

1. **Minor - StyleGuideCapture.cs:18-33,62; GameManager.cs:387,393.** The `-ccStyleCapture` flag and the `*ForReview` hooks are in shipping builds. Failure: if the capture runs on a LAN client, `Director.Trigger(Mist)` spawns tentacle beasts only on that client, and `ForceDefeatForReview` ends the game only on that client. Fix: wrap them in `#if UNITY_EDITOR || DEVELOPMENT_BUILD` and ignore the flag when `Net.IsClient`.

2. **Minor - ClosingCrewMist.shader:20-26 / MistVolume.cs:58-77 (overdraw).** There are 5 stacked 420 m transparent quads, so each covers the whole screen. That is about 10M fragments per frame at 1080p, each with 2 noise samples, a depth sample and 4 reveal tests. It's fine on desktop GPUs but expensive on low-end machines. Fix: draw one sheet that loops over the 5 densities inside the shader (one pass), or cut it to 3 sheets on the Mobile quality level.

3. **Minor - ClosingCrewMist.shader:107-110; Settings/Mobile_RPAsset.asset:22.** On the Mobile quality level `m_RequireDepthTexture: 0`, so `SampleSceneDepth` reads an undefined texture. Failure: on that tier the soft edge is lost or hard lines show where sheets meet walls. Fix: set `requiresDepthTexture` on the game camera while the mist is on, or use a `_SOFT` keyword that turns the soft blend off when there is no depth texture.

4. **Minor - HudPortraits.cs:56-58,79-80,161.**
   - If `Render` throws, the `Texture2D` it created leaks.
   - A temporary failure (e.g. `CrewPrefabSet` not loaded yet) caches `null` for good.
   - Nothing calls `Clear()`, so each look edited in the Character Editor adds a 147 KB texture.
   
   Fix: create the texture inside the try, cache null only for permanent errors, and evict old entries or call `Clear()` when leaving the roster or game. Same issue at UiSkin.cs:474-478: `Dial` rebuilds `dialFace` without destroying the old one. The fractions are constants today, so add a `Destroy` for safety.

5. **Minor - UiSkin.cs:573,594 (FitSize cache).** The key XORs shifted values that overlap: the hash covers bits 20-51, and the height at bit 28 and font at bit 44 fall inside it. The key also leaves out `fontStyle` and `alignment`. Failure: two labels can collide and one gets the wrong size, which can clip text (item u). Strings that change every frame (clock, HP "0.#", sales) miss the cache and run up to 5 `CalcSize` calls each. Fix: use a struct key (string, w, h, max, font, fontStyle, wordWrap), and compute the fit only during `EventType.Repaint`.

6. **Minor - GameManager.cs:1022-1043 vs MapGenerator.cs:218-224.** Street light and ceiling light values are set at runtime over the map generator's own values (70→95, inner angle 70→40, ceiling 14→16), so there are two sources of truth. Lights spawned after the first `ApplyLighting` are never tuned. Fix: put the values in MapGenerator (or a `GameConfig` lighting block) and remove `TuneWorldLights`.

7. **Minor - EventDirector.cs:139-143.** The store interior is hard-coded (64×44 / 36×22 around the origin). Failure: on any other store size or position, the "thinner inside" area won't match the walls. Fix: take the bounds from `StoreLayout`.

8. **Minor - MistVolume.cs:116-128.** `ClearFactorAt` repeats the shader's maths by hand, so the tests check the C# copy and not the shader, and the two can drift apart. Fix: keep the constants in one place (pass softness and radius in as globals; this is already half done), and add a comment in both files saying they must match.

9. **Minor - StyleGuideCapture.cs:61,66,100-113.** Debugging logs are left in (`LogGround`, the detailed street light dump). Remove them or put them behind a verbose flag.

10. **Minor - Tests (StyleGuideTests.cs).** Nothing tests the LAN client path. Add tests for:
    - `Director.ApplyNet(events, true)` building the `MistVolume` with `Fade` starting at 0
    - the reveal skipping a non-local crew member's slot
    - the mist being destroyed with the world

    Also add a test that `ClosingCrewMist` and `ClosingCrewBlobShadow` load from Resources, and check `isSupported` on both shaders.

Notes:
- **MVVM:** UiSkin and GameHUD are still immediate-mode views that read `GameManager` directly. This is acceptable for the prototype, which plans MVVM afterwards. Please put new HUD data behind view-model getters when that move starts.
- **BlobShadow:** cost is fine at the 70-enemy cap. There is one shared material, `GetComponentsInChildren` runs once, and it allocates nothing per frame.