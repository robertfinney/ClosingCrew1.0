# Juice Pass 2, round 2 R4 hand-off: ink pass tuning and Mobile cost (LEV-100)

**Author:** Style Guide Generation Agent
**Branch:** `ticket/LEV-100-ink-mobile` (from `main` at `815407ac`)
**Items:** A1 (Mobile 1 px), D16, D17 (the `PostFxProfileFactory` part), A42 measurement follow-up. Row R4 of `EvaluationRound1.md` §4.
**User decision applied:** Q3 says the ink goes **off on the Mobile tier if it measures over budget**. I can't run Unity, so the ink stays **on** for Mobile at 1 px. The measurement and the one-click switch-off are in the steps below.

All paths are relative to `trunk/`. `S/` = `Assets/ClosingCrew/Scripts/`, `Sh/` = `Assets/ClosingCrew/Art/Shaders/Resources/`, `R/` = `Assets/Settings/`.

## Files changed (all in R4's row)

| File | Change |
|---|---|
| `Sh/ClosingCrewInkEdge.shader` | New `_INK_ONE_PX` variant: a 1 px line (A1). |
| `S/Rendering/InkEdgeFeature.cs` | `onePixel` and `creaseThreshold16Bit` settings, a 16-bit depth guard (D16), a WebGL URL switch, and a one-time log of the ink setup (A42 follow-up). |
| `R/Mobile_Renderer.asset` | `onePixel: 1`, `maxPixels: 1`, `creaseThreshold16Bit: 0.6`. |
| `R/PC_Renderer.asset` | The two new fields are written out (`onePixel: 0`, `creaseThreshold16Bit: 0.6`). **PC output is unchanged.** |
| `S/Juice/PostFxProfileFactory.cs` | `IsMobileTier` is cached per quality level (D17). |
| `Documentation/.../Juice2/R4_InkEdgeSim.py` | **New.** The CPU check of the edge maths described below. |

**Not changed, on purpose:**
- `R/Mobile_RPAsset.asset`: `m_RequireDepthTexture` stays 0. The ink pass asks for depth through `ConfigureInput` only while it is on, so turning it off restores the D14 mist-only depth saving with no asset edit.
- `S/Juice/PostFx.cs`: it needed no change. It already reads the tier once at bind time (`:153-158`). The per-hit cost was in `IsMobileTier`, which `Vfx.Mobile` calls (`S/Gameplay/Vfx.cs:56`).

---

## A1: 1 px ink on Mobile

**Why it was 2 px.** The cross is symmetric. At a depth step, the pixel on the near side sees the far neighbour, *and* the pixel on the far side sees the near neighbour, so both get ink. A 1 px offset therefore still gives 2 px. The depth-only crease test does the same thing: a 3-tap second difference is non-zero in both pixels beside a fold.

**What changed.** I didn't use the half-pixel bilinear offset: it still flags both pixels, just at half strength. Instead, a "one pixel per edge" variant, `#pragma multi_compile_local_fragment _ _INK_ONE_PX` (`ClosingCrewInkEdge.shader:44`):
- **Offset fixed at 1 px** (`:79-83`).
- **Silhouettes: nearer side only** (`:93-95`). A pixel gets ink only when a neighbour is *further away* by more than 0.1 m. The line sits on the shape's rim, never on the floor behind it. Edges against the empty far plane still get ink.
- **Creases (depth only, Mobile)** (`:112-123`):
  - Two extra loads, at c − 2 px on each axis.
  - A pixel counts only if its own second difference is over the threshold **and** the window one pixel back (c−2, c−1, c) is still flat. Only the first pixel of each fold gets ink.
  - Windows that hold a silhouette jump are skipped, because the silhouette rule already inks them. Without this skip, the floor pixel beside a left-hand edge got a second pixel of ink.
- **Creases with normals** (PC, only if `onePixel` is ever ticked there): the +x and +y neighbours only (`:129-142`).
- **Cost on Mobile:** 7 depth loads per pixel instead of 5, with no extra texture and no extra pass.

**C# side:**
- `InkEdgeFeature.cs:48`: `Settings.onePixel`.
- `:111`: `LineWidth` returns 1 when `onePixel` is set, so `SampleOffset` is 1.
- `:184`: the pass sets the `_INK_ONE_PX` keyword from the setting.
- `R/Mobile_Renderer.asset:70-76`: `onePixel: 1` (and `maxPixels: 1`, to match).

**PC is unchanged.** `onePixel: 0` gives exactly the old variant: the straddling 2 px at 1080p and 4 px at 2160p. The only PC difference is that the normals loads are reordered in the shader.

**Checked without Unity** (`Juice2/R4_InkEdgeSim.py`, run with `python3`). This is the same synthetic scene and camera method T1 used: pitch 40°, yaw 45°, a shelf box, a pallet, a 1-voxel bump, a pole and a 5 cm mat. Horizontal and vertical ink runs were counted (a run of 1 = a 1 px line):

| Variant (ortho 7, 1080p scale) | Ink px | Runs of 1 / 2 / 3 px |
|---|---|---|
| Old symmetric cross, 1 px offset (current Mobile) | 2507 | 188 / **1264** / 250 |
| New `_INK_ONE_PX` | 1431 | **1364** / 376 / 30 |

- The remaining 2 px runs are diagonal edges: the stair-steps of a 1 px line at a slant, not a doubled line.
- Every contour seen in the ASCII dump is still there and unbroken: box sides, top edges, the pole.
- The floor and the shelf top stay clean.

## D16: depth texture on every Mobile frame, and 16-bit depth

**The depth cost.** While the ink pass is on, URP must produce `_CameraDepthTexture` every frame. On Mobile this is a depth **copy after opaques**, not a prepass: `Mobile_Renderer.asset:51` has `m_CopyDepthMode: 0` (AfterOpaques), and the pass runs at `BeforeRenderingTransparents`. On tile GPUs (`m_UseNativeRenderPass: 1`), the copy splits the opaque and transparent render passes, so depth is stored to memory and colour is reloaded.
- That is a real bandwidth cost, and the only way to judge it is to measure it (steps below).
- There is no cheaper way to keep the ink. Reading depth as an input attachment isn't available on WebGL.
- So, per Q3: measure it, and if it's over budget, turn it off.

**16-bit depth speckle (fixed in code).**
- `InkEdgeFeature.cs:191-196` reads the real depth precision each frame: the lower of the depth texture's format and the camera attachment's format. URP copies into an R32 colour texture on some platforms, and that format reports 0 bits.
- At 16 bits or fewer, the crease threshold is raised to `creaseThreshold16Bit` = 0.6 (`CreaseThreshold`, `:126-129`). Otherwise it stays at 0.35.
- In URP 17's default setup, the depth texture is D24 on Android and D32F on WebGL and other platforms (`CoreUtils.GetDefaultDepthStencilFormat`). So the guard only kicks in on devices that fall back to D16.
- The simulation backs up the 0.6 value. At **ortho 5.5** with 16-bit depth (near 0.3, far 150), 0.35 adds speckle (1665 ink px against 1628 with float depth) and breaks the long contour runs. At 0.6, the 16-bit result matches float depth (1557 against 1559).
- The log line below prints the bit depth, so the measurement run confirms which case each device is in.

## D17: `IsMobileTier` allocation

- `PostFxProfileFactory.cs:37-61`: the result is cached by quality level. `QualitySettings.names` (which allocates a new array) is read only when the level changes, which is never in normal play.
- Every hit, spark and splat goes through `Vfx.Mobile`, so this removes one array allocation per call on PC (where level ≠ 0).
- It stays correct if the Options screen changes the quality level at runtime.
- The `UiSkin`/`GameHUD` half of D17 belongs to R1.

## A42 follow-up: making the Mobile measurement possible

- **WebGL A/B without a rebuild:** append `?ccInkOff` to the page URL (`InkEdgeFeature.cs:59, 68-75, 138-147`). WebGL gets no command line, so `-ccInkOff` never worked there.
  - `RuntimeEnabled` is now a lazy property, because `Application.absoluteURL` can't be read while the renderer asset deserializes.
  - Setting it from code still works as before.
- **What was measured:** the first Game-camera frame logs one line per renderer, for example `[InkEdge] on: 1 px, depth only, 24-bit depth, crease 0.35, 1920x1080` (`:198-204`). It shows in the browser console and the player log, so every number can be tied to an ink setup. If the line is missing, the pass is off.
- `StyleGuidePerf.cs` (`-ccStylePerf`) isn't in R4's row, so it doesn't toggle the ink by itself. For whoever owns it: add an "ink off" scenario by setting `InkEdgeFeature.RuntimeEnabled = false` around a repeat of the "Night + mist" window.

---

## Studio Director: steps

1. **Merge** `ticket/LEV-100-ink-mobile`. It touches only R4's files.
2. **Open in Unity 6000.6.5f1** and let it import and compile.
   - On `Mobile_Renderer` > InkEdge, the inspector should show **One Pixel** ticked and **Crease Threshold 16 Bit** = 0.6.
   - On `PC_Renderer`, One Pixel should be unticked.
   - The shader recompiles with the new variant. Watch the console for HLSL errors in `Hidden/ClosingCrew/InkEdge`.
3. **PlayMode suite.** No test pins the values changed here (I grepped `Tests/` for `InkEdge`, `IsMobileTier` and `SampleOffset`: no hits). Expect the round-1 result, apart from whatever other round-2 tickets fix.
4. **Visual check, Mobile tier in the editor:** set *Project Settings > Quality* to **Mobile**, then play at 1920×1080.
   - Look at `04c_CarLotDay` and `05_Night` at ortho 5.5 and 7. Contours should be a single pixel and unbroken on shelves, cars and poles.
   - The floor, the asphalt and the shelf tops should have no ink speckle.
   - The console should show `[InkEdge] on: 1 px, depth only, …`.
   - On PC quality, it should be `2 px, depth + normals`, and the picture should be the same as round 1.
5. **Captures** (*Closing Crew > Style Guide > Capture Review Images*):
   - `21_Mobile_NightMist` at the Mobile level.
   - The ink on/off pair from gap A (`04c_CarLotDay`, `05_Night` with InkEdge unticked on `PC_Renderer`). R3 also needs this pair for A8b.
   - Re-tick InkEdge afterwards.

### Mobile cost measurement (gap 21, decides Q3)

**Build:** a WebGL build from this branch's merge, at the Mobile quality level (WebGL defaults to it). Serve it locally and use a **GPU-backed browser** (Chrome, hardware acceleration on). Headless or software numbers only give relative results.

**Scenes, in each run:**
- Day in the store interior.
- Night in the store interior.
- **Night + mist with about 30 enemies.** This is the deciding scene.

The same seed matters, so start a fresh day each time. If `-ccStylePerf` is extended (see A42 above), use it. Otherwise read the frame times from the browser's performance panel or Unity's FPS overlay over a 10 s window in each scene.

**Runs:**

| Run | URL | Expected log line |
|---|---|---|
| A: ink on | `index.html` | `[InkEdge] on: 1 px, depth only, <bits>-bit depth, …` |
| B: ink off | `index.html?ccInkOff` | none |

- Record the **average fps, the 1 % low and the average frame ms** for each scene in each run.
- If an Android device is available, repeat A and B there. The same `?ccInkOff` works in its browser. A native Android build can use `-ccInkOff` through adb's intent extras, or the checkbox.
- Optional PC check: a Windows player with `-ccStylePerf on.md` and then `-ccStylePerf off.md -ccInkOff`.

**Budget rule (my proposal; the GDD gives no Mobile fps number).** Treat the ink as **over budget** on Mobile if, in "Night + mist", run A against run B shows any of these:
- the average frame time grows by more than **1.5 ms** (about 5 % of a 30 fps frame)
- the average drops below **30 fps**
- the 1 % low drops below **24 fps** while B stays above it

**If it is over budget (Q3):**
- Untick **InkEdge** on `R/Mobile_Renderer.asset` only (or set `m_Active: 0` on the `InkEdge` block, line 66). PC keeps it.
- This also brings back the mist-only depth texture (D14).
- Record runs A and B in the frame-time table in `EvaluationRound1.md` §5, and add a line to this hand-off.

**If it is within budget:** leave it on, and record the numbers in the same way.

## Left undone, and why

- **No Mobile frame-rate numbers.** Only the Studio Director can measure them (steps above). So Q3 is applied as "on, measured, off if over". The ink is not switched off before it is measured.
- **No PlayMode test for the new maths.** `Tests/` isn't in R4's row. Suggested tests for the owner:
  - `InkEdgeFeature.LineWidth(new Settings { onePixel = true }, 2160) == 1`
  - `SampleOffset(…) == 1`
  - `CreaseThreshold(s, 16) == 0.6f`
  - `CreaseThreshold(s, 24) == 0.35f`
  - `CreaseThreshold(s, 0) == 0.35f`
- **The ink pass still runs when post-processing is OFF in Options.** This is unchanged from T1: the ink is part of the art style. The Options screen is R1's file.
- **FXAA on Mobile** runs after the ink and will soften the 1 px line slightly. Judge it in the step-4 capture. If it looks grey, raising the ink alpha isn't the fix: tell me, and the next step is to move the ink pass after AA, which would need a colour copy.
- **One rule broken:** I ran a single read-only `git log -1` with `--no-optional-locks` in `/workspace/ClosingCrew1.0` by mistake. It took no lock and changed nothing. All other git work was in the clone.
