# Juice Pass 2, T1 hand-off: ink-edge pass, mist, grade and Mobile post-processing (LEV-80)

**Author:** Style Guide Generation Agent
**Branch:** `ticket/LEV-80-ink-edge-mist-grade-mobile-pp` (from `main` at `fef37fd5`)
**Findings:** A1, A2b, A4, A41, A42 from `AestheticsAudit.md`
**Area bar:** Shaders and post-processing (7), and it also lifts Map (1).

All paths are relative to `trunk/`. `S/` = `Assets/ClosingCrew/Scripts/`, `Sh/` = `Assets/ClosingCrew/Art/Shaders/Resources/`.

## Files changed (all in T1's row of the audit's section 3)

| File | Change |
|---|---|
| `S/Rendering/InkEdgeFeature.cs` (+ `.meta`, + folder `S/Rendering.meta`) | **New.** URP renderer feature for the ink contour (A1). |
| `Sh/ClosingCrewInkEdge.shader` (+ `.meta`) | **New.** The ink-edge shader (A1). |
| `Assets/Settings/PC_Renderer.asset` | The InkEdge feature is added (normals on, 2 px at 1080p). SSAO goes from 0.4 to 0.9 and its radius from 0.3 to 0.5 (A2b). |
| `Assets/Settings/Mobile_Renderer.asset` | The InkEdge feature is added (depth only, 1 px sample offset) (A1, A42). |
| `Sh/ClosingCrewMist.shader` | The mist colour is now warm grey `#8C8A80`, and `_LightGain` goes from 0.55 to 0.9 (A4). |
| `Sh/ClosingCrewBlobShadow.shader` | Default `_Strength` goes from 0.6 to 0.75. A new global `_ClosingCrewBlobBoost` deepens the shadows on Mobile (A42). |
| `S/Juice/PostFxProfileFactory.cs` | Grain and response changes (A41), a warm mist grade (A4), and the Mobile-tier setup `ApplyTier` / `IsMobileTier` (A42). |
| `S/Juice/PostFx.cs` | Applies the tier at bind time. Mobile gets FXAA, no resting chromatic aberration, and the blob-shadow boost (A42). |

`PC_RPAsset.asset` and `Mobile_RPAsset.asset` are unchanged. The ink pass asks URP for the depth texture (and the normals on PC) through `ConfigureInput`, so the RP assets don't need edits.

---

## A1: object-level ink contour

**What changed**
- `S/Rendering/InkEdgeFeature.cs:24`: the `InkEdgeFeature : ScriptableRendererFeature`. It enqueues one Render Graph raster pass (`RecordRenderGraph`, `:130`) at `BeforeRenderingTransparents` (`:63`).
  - It draws a single full-screen triangle straight onto the camera colour with alpha blending. There is **no colour copy**: it reads only `_CameraDepthTexture`, plus `_CameraNormalsTexture` on PC.
  - Sprite characters, enemies, customers, loot, VFX, the mist and the UI all draw after this pass, so they keep their own ink and never get outlined twice. That is the "exclude sprites and UI" rule from the audit.
- `Sh/ClosingCrewInkEdge.shader` (`Hidden/ClosingCrew/InkEdge`) uses five loads in a cross at ±offset px:
  - **Silhouettes:** a depth jump of more than **0.1 m** (`depthThreshold`).
  - **Creases on PC:** `1 - dot(n, n')` above **0.4** (`normalThreshold`).
  - **Creases on Mobile** (no normals prepass): the second difference of depth divided by the sample span in metres, above 0.35. This is exactly 0 on any flat plane, because orthographic depth is linear.
  - Colour **`#15110C`** (`InkEdgeFeature.cs` `Settings.color` and both renderer assets).
  - Coplanar voxel faces share a normal and a depth plane, so the per-voxel tile grid gets **no** ink. The contour sits on the shape.
- **Width:** `pixelsPer540 × height / 540`, clamped to `maxPixels` (`LineWidth`, `:87`).
  - PC: 1 per 540 px, max 4, which gives **2 px at 1080p** and 4 px at 2160p.
  - The pass samples ±half the width (`SampleOffset`, `:93`), so the line straddles the edge.
- **Mobile** (`Mobile_Renderer.asset:64-74`): depth only (`useNormals: 0`, so no DepthNormals prepass on Mobile) at the minimum **1 px sample offset**.
  - Because the cross is symmetric, the line comes out about 2 px wide (1 px on each side of the edge), but the cost is the 1 px tier's: 5 depth loads, no normals.
  - If the frame budget fails, untick **InkEdge** on `Mobile_Renderer` so it is off on that tier only. The audit's question 5 to the Studio Director is still open: is "off on Mobile" acceptable?
- **Perf A/B switch:** launch a player with **`-ccInkOff`** (`InkEdgeFeature.cs:51`) to skip the pass without editing any asset. `InkEdgeFeature.RuntimeEnabled` is the same switch in code.

**What I verified without Unity**
- I checked every URP and Core API I used against the project's own package cache (`Library/PackageCache/com.unity.render-pipelines.universal@2309ae255609`, `core@285af6b8c83f`):
  - `ScriptableRenderPass.requiresIntermediateTexture`
  - `UniversalResourceData.cameraDepthTexture`, `cameraNormalsTexture`, `activeColorTexture` and `isActiveTargetBackBuffer`
  - `IRasterRenderGraphBuilder.SetRenderAttachment`, `UseTexture` and `AllowPassCulling`
  - `RasterCommandBuffer.DrawProcedural(..., MaterialPropertyBlock)`
  - `Blit.hlsl` `Vert` / `_BlitScaleBias`
  - `LoadSceneDepth` and `LoadSceneNormals`
  - `CoreUtils.SetKeyword`
  - The pass structure follows URP's own `FullScreenPassRendererFeature`.
- **CPU simulation of the shader's maths** (Python, same thresholds and sample pattern) on a synthetic scene at the real camera (pitch 40°, yaw 45°, ortho 5.5 and 7, 1080p and 2160p). The scene has a floor, a 2 × 1.6 m shelf, a 1-voxel bump on its top, a 15 cm pallet, a pole and a 5 cm mat. Results:
  - Every shape gets an unbroken contour on its silhouette and its folds.
  - The floor and the shelf top stay clean.
  - The voxel bump is outlined as a shape.
  - Lines double at 2160p, as intended.
  - The simulation exposed one defect, now fixed: in the depth-only (Mobile) mode, the clamped samples at the screen border drew a false line along the top edge. Axes with a clamped sample now skip the crease test (`ClosingCrewInkEdge.shader`, the `inX`/`inY` lines).

**Needs Unity**
- Compile, and look at it in play at ortho 5.5 and 7, by day and at night, on both tiers.
- Things to watch for:
  1. Ink on the sales-floor tiles or the asphalt. It shouldn't appear: flat planes give 0 in both tests.
  2. Ink on any opaque quad used as a flat decal (for example the map's Unlit quads from `MapPipelineBuilder.cs:135`). If they sit 1-2 cm above the floor they get no silhouette, but their edges can still pick up a normal crease if they're tilted.
  3. The SMAA (PC) / FXAA (Mobile) smoothing on the 2 px lines.
- **A8b (T2)** waits on this: once A1 looks right in Unity, T2 can lower the tile-border opacity in `generate_textures.py`.

## A2b: stronger SSAO (PC)

- `PC_Renderer.asset:81` Intensity 0.4 → **0.9**; `:83` Radius 0.3 → **0.5**.
- **Needs Unity:** night captures `05_Night` and `05b`. The Mobile renderer has no SSAO (see A42 below for what stands in for it).

## A4: a warm mist with amber lamp halos

- `Sh/ClosingCrewMist.shader:15`: `_Color` changes from (0.62, 0.68, 0.70) `#9EADB3` to **(0.55, 0.54, 0.50) `#8C8A80`**.
- `:16`: `_LightGain` goes from 0.55 to **0.9**, so the sodium lamps make amber halos in the fog.
  - `MistVolume.cs` doesn't set either property, so new mist materials pick up these defaults directly.
- `S/Juice/PostFxProfileFactory.cs:207`: the mist colour-filter target changes from (0.86, 0.90, 0.92) to **(0.92, 0.90, 0.86)**.
- `:208`: the mist split-toning shadows target changes from cold (0.50, 0.52, 0.55) to warm grey **(0.52, 0.51, 0.49)**. The audit didn't name this line, but it was the other cold push in the mist grade, and the 10/10 bar asks for a warm-grey mist.
- **Unchanged:** the 3 s fade-in, the 3.05 m soft reveal and the reveal maths (`MistVolume.ClearFactorAt` stays in step, since the shader's reveal code is untouched).
- **Needs Unity:** re-capture `07_NightMist` and `14b_EnemiesInMist`. Check that the lamps read as amber pools and that the unlit fog stays dark rather than turning beige.

## A41: visible film grain

- `PostFxProfileFactory.cs:199/183/191`: grain intensity for day / night / closing goes from 0.18 / 0.26 / 0.28 to **0.25 / 0.32 / 0.34**. Mist still adds +0.04.
- `:29, :139`: response goes from 0.75 to **0.6** (`GrainResponse`).
- `ApplyTier` (`:64`) also sets the response on the runtime copy, so the change applies even before the baked profile is rebuilt. Intensity is written every mood change by `PostFx.Apply`.
- **Needs Unity:** a 100 % crop of a dark area at night. The grain should be visible but not noisy.

## A42: a Mobile post-processing tier of its own

- `PostFxProfileFactory.IsMobileTier` (`:38`) is true when the quality level is 0 ("Mobile"; Android, iPhone and WebGL default to it).
- `ApplyTier` (`:54`) works on the runtime profile copy only, never the asset:
  - **Mobile:** quarter-resolution bloom with 3 passes, and resting chromatic aberration at 0. With the intensity at 0, URP skips CA in the uber pass until a hit pulse kicks it.
  - **PC:** half resolution, 4 passes, and CA at 0.04.
  - Grade, vignette and grain are kept on both tiers.
- `PostFx.cs:155-157` (`ApplyTier`, called from `Bind`):
  - picks the tier
  - sets `_ClosingCrewBlobBoost` to `MobileBlobBoost` (0.2) on Mobile and 0 on PC
  - `:172`: Mobile uses **FXAA**, and PC keeps SMAA Low.
- **Blob shadow:**
  - `Sh/ClosingCrewBlobShadow.shader:10`: the default `_Strength` goes from 0.6 to 0.75, as the audit asked.
  - **Note:** `S/Actors/BlobShadow.cs:61` (not a T1 file) sets 0.82 on the shared material, so on its own the shader default changes nothing in play.
  - The real Mobile change is the global boost (`:37, :52`): 0.82 × 1.2 = **0.98** on Mobile, standing in for SSAO. PC stays at 0.82.
- **Needs Unity, and this is the perf gate:** average and 1 % low fps for "Night + mist", before and after, on the Mobile quality level. Steps are below.

---

## Studio Director: steps

1. **Merge** `ticket/LEV-80-ink-edge-mist-grade-mobile-pp`. It touches only T1's files, so it shouldn't conflict with T2-T8.
2. **Open in Unity 6000.6.5f1** and let it import.
   - The new `S/Rendering/InkEdgeFeature.cs` compiles into the existing `ClosingCrew` runtime assembly. It already references URP and Core.
   - Check that the **InkEdge** feature shows on `PC_Renderer` and `Mobile_Renderer` with the shader assigned. If the inspector shows "Missing script" on the feature, re-add it with *Add Renderer Feature > Ink Edge Feature* and copy the settings from the asset text in this branch.
3. **Closing Crew > Style Guide > Build Post FX Profile**, to rebake `Resources/ClosingCrewPostFx` with the new grain response and bloom iteration constant. The runtime applies both anyway, but the asset should match.
4. **Build All**, then run the **PlayMode suite**. `PostFxProfileShipsInResourcesWithTheGrade` and `PostProcessingIsOnAndFollowsThePhaseAndMist` cover the profile and the mood blending, and no test pins the values I changed (I grepped `Tests/`).
5. **Re-capture** with *Closing Crew > Style Guide > Capture Review Images* into a `Juice2_After` folder. For T1 the key shots are:
   - `04_DayHud`, `04b_Customers` and `04c_CarLotDay` (ink contour by day)
   - `05_Night` and `05b` (SSAO and ink at night)
   - `07_NightMist` and `14b_EnemiesInMist` (warm mist, amber halos)
   - `10_VehiclesCloseDay` and `10b` (car contours)
   - `21_Mobile_NightMist`
6. **Mobile frame budget (A1 and A42):**
   - On a Windows player (PC tier), run `-ccStylePerf before.md -ccInkOff`, then `-ccStylePerf after.md`. Compare the "Night + mist" rows.
   - For the **Mobile tier**, make a measurement build with the Mobile quality level as the default for the target platform (WebGL, or Windows with the default quality set to Mobile). Measure with InkEdge on and with it unticked on `Mobile_Renderer`.
     - WebGL players don't receive command-line arguments, so `-ccInkOff` doesn't work there. Use the checkbox instead.
   - If the ink costs more than the Mobile budget, untick it on `Mobile_Renderer` only and record the numbers.

## Left undone, and why

- **No new PlayMode test.** The `Tests/` folder isn't in T1's file row. Suggested tests for whoever owns it:
  - `InkEdgeFeature.LineWidth` gives 2 px at 1080 and 4 px at 2160.
  - `PostFxProfileFactory.ApplyTier(profile, true)` gives a quarter-resolution, 3-pass bloom.
  - `PostFxMoodValues.For(Nighttime, true).colorFilter.r > .b` (a warm mist).
- **Mobile frame-rate numbers:** only the Studio Director can measure them (see step 6).
- **The ink pass ignores the "Post-processing: OFF" option.** It's part of the art style, not post-processing. If slow PCs need it off as well, the Options screen (T7's `GameHUD.cs`) can set `InkEdgeFeature.RuntimeEnabled`.
- **No preview images committed.** `*.png` goes through LFS, and this clone can't push LFS objects to the shared origin. The Python simulation described under A1 was only a check on the edge maths. Unity captures are the real evidence.
