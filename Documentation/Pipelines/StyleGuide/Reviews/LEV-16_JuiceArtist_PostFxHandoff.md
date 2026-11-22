## LEV-16 hand-off (Juice Artist): post FX profile, PostFx moods and pulses, ScreenShake

**Branch:** `ticket/LEV-14b-post-fx` · **Clone:** `/paperclip/work/LEV-14b` (not pushed) · **Commit:** `f7d4a7dd`

**New files only** (each with a .meta):
- `trunk/Assets/ClosingCrew/Scripts/Editor/PostFxProfileBuilder.cs`: the menu item **Closing Crew/Style Guide/Build Post FX Profile** plus `ClosingCrew.EditorTools.PostFxProfileBuilder.BuildBatch()` for `-executeMethod`. It creates or updates `Assets/ClosingCrew/Art/PostFx/Resources/ClosingCrewPostFx.asset` in place, so the GUID stays the same, and saves it with AssetDatabase. If the asset is missing when a player build starts, an `IPreprocessBuildWithReport` builds it first, so URP can never strip the post shaders.
- `Scripts/Juice/PostFxProfileFactory.cs`: holds the profile values, shared with the runtime fallback, and `PostFxMoodValues.For(phase, mist)`.
- `Scripts/Juice/PostFx.cs`: the runtime singleton.
- `Scripts/Juice/ScreenShake.cs`: trauma-based camera shake.

**Editor asmdef:** no URP reference is needed. The builder only handles `ScriptableObject`, and all URP types stay inside the runtime assembly.

### Profile
- **Tonemapping: Neutral, not ACES.** ACES shifts the hand-picked palettes of the voxel atlas and the sprites (reds go orange, blues go purple) and darkens everything by about a stop. Neutral only rolls off the HDR highlights. The crushed blacks come from the grade instead, so they can be tuned per mood.
- **Grade:** ColorAdjustments (exposure, contrast +18, saturation -12, warm colorFilter), SplitToning (cold blue shadows, warm sodium highlights, balance -10) and LiftGammaGain (lift -0.05 crushes the blacks).
- **Bloom:** threshold 1.0, intensity 0.55 to 0.85 depending on mood, scatter 0.6, clamp 32, warm tint. It runs at **half resolution with the Dual filter and 4 iterations**, with HQ filtering off.
- **Vignette** 0.38 to 0.52, smoothness 0.45. **FilmGrain** Thin2, 0.18 to 0.28, response 0.75. **ChromaticAberration** 0.04 at rest.
- **Cost:** tonemapping and the whole grade bake into one LUT, and vignette, grain and chromatic aberration fold into the uber pass. Bloom is the only real cost, so the stack should be well under 1 ms at 1080p. SMAA Low adds about 0.1 ms. There is no DoF, motion blur or SSAO.

### PostFx API
- `PostFx.Ensure(Camera cam)` creates one global Volume (priority 10) on a **runtime copy** of the Resources profile. Its components are copied too, so the asset is never written. It also sets `renderPostProcessing`, SMAA Low and dithering on the camera's `UniversalAdditionalCameraData`. If the asset is missing it logs a warning and builds an in-memory profile.
- `SetMood(DayPhase, bool mist)` does a 1.5 s smoothstep blend. Calling it again with the same mood does nothing. `SnapMood(...)` switches instantly, for loads and LAN joins.
- `Pulse(Color tint, float strength01, float seconds)` gives a vignette tint, a vignette, grain and chromatic kick, and a quadratic falloff. A weaker pulse never cuts off a stronger one. `PostFx.Hit(...)` is a static shortcut that is safe to call when the instance is null.
- `PostFx.Enabled` is a saved settings toggle (PlayerPrefs): off sets the volume weight to 0 and turns camera post off.
- Read-only properties for tests: `CurrentMood`, `Volume`, `Profile`, `Cam`, `MoodBlend`, `PulseAmount`, `Applied`. There is also `ResetStatics()`.
- It uses unscaled time and does nothing per frame when idle. It makes no per-frame allocations.

### Wiring for the Windows session
1. **CameraRig.Awake** (or right after the camera is created at CameraRig.cs:45-47): call `PostFx.Ensure(Cam); ScreenShake.Ensure(Cam);`
2. **GameManager**, where `lastPhase = Phase` changes (around GameManager.cs:791), and wherever mist turns on or off (`Director.MistOn`): call `PostFx.Instance?.SetMood(Phase, Director != null && Director.MistOn);`
3. **GameManager**, at a day reset (lines 380 and 478) and when applying net state (line 656): call `PostFx.Instance?.SnapMood(phase, mist);`
4. **Health.TakeDamage** (Health.cs:41), for local crew: `PostFx.Hit(new Color(0.8f,0.05f,0.05f), 0.4f, 0.35f); ScreenShake.Add(0.3f);`
5. **StoreStructure.Damage** (StoreStructure.cs:58) when a wall or car breaks: `ScreenShake.Add(0.5f)`. For explosions: `PostFx.Hit(new Color(1f,0.6f,0.2f), 1f, 0.5f); ScreenShake.Add(1f);`
6. **ScreenShake** does not touch CameraRig. It is `[DefaultExecutionOrder(1000)]` on the camera, so it runs after CameraRig.LateUpdate. CameraRig rewrites the position every frame, so the offset never builds up. The roll is around the local Z axis, so `transform.forward` (which CameraRig uses) is unchanged, and the roll is undone each frame. Shake = trauma², with a decay of 1.5/s. It has a saved toggle, `ScreenShake.Enabled`, for accessibility.
7. **Settings menu:** add toggles for `PostFx.Enabled` and `ScreenShake.Enabled`.

### What to check on Windows
- The code compiles under 6000.6 / URP 17.6. I checked the API names against the 17.6 PackageCache sources: BloomFilterMode.Dual, BloomDownscaleMode, maxIterations, FilmGrainLookup.Thin2, dithering, antialiasingQuality and volumeLayerMask. **No C# compiler is available here, so it has not been compiled.**
- Run the menu item. The asset should appear with 9 overrides, all with overrideState on.
- Play: the grade and vignette should be visible, and the "post-processing passes will not execute" line should be gone from the player log after a build.
- Day → Night → Closing should blend smoothly. Toggle mist. Check a hit pulse.
- Frame Debugger / profiler: the post stack should take under 1 ms.
- Tune against Mockup_TheMist.png. The values I'd most expect to need adjusting are the night exposure (-0.35) and the closing colorFilter.

### Juice plan for the Revisor (cheap wins)
- **Hit-stop:** 40 to 70 ms of `Time.timeScale = 0.05` on heavy hits and kills, in a `Juice/HitStop.cs` called from Health.TakeDamage. PostFx and ScreenShake already use unscaled time.
- **Light flicker:** a Perlin intensity flicker on sodium lamps and fire point lights, with a rare "dying tube" stutter on neon, in a `Juice/LightFlicker.cs` component added by the map builder.
- **Muzzle flash:** a one-frame emissive quad plus a 60 ms point light on gun and shock-rifle fire, in the weapon fire code.
- **Pulses beyond hits:** a green pulse when the shock rifle connects, and a gold pulse on loot pickup and the end-of-day cash total (weak, 0.15).
- **Closing alarm:** a slow red vignette breath (0.05 at 0.5 Hz) during Closing, driven from GameManager.
- **Damage flash:** a white sprite flash on hit (with MaterialPropertyBlock, so no allocations) in CrewMember, plus the existing squash.
- **Low health:** a persistent red vignette at 0.1 when the local crew member is below 25% HP.