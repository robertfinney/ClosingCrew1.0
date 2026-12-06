# Juice Pass 2, R8 hand-off: menu backdrop leftovers (LEV-102)

**Owner:** Technical Artist
**Branch:** `ticket/LEV-102-menu-leftovers` (from `main` at `786c66e8`)
**Closes:** D15 (all five parts), D8 (moon position). Area 8 bars: "crisp at every resolution", "cold mist gone", "sign layout".
**Decision followed:** Q5. The neon-tube lettering stays; only the spacing against the frame changed. The title logo (`TitleLogo.png`, `generate_title_logo.py`) was not touched, so its single merged alpha mask and `MainMenuLogoTests` are unchanged.
**Files changed:** `trunk/Assets/ClosingCrew/Scripts/UI/MenuBackdrop.cs` (the only file in R8's row) and this hand-off. No other file was edited.

Line numbers below are in the new `MenuBackdrop.cs` (`S/UI/MenuBackdrop.cs`).

---

## What changed, per item

### D15a: "Shop N" cramped against the sign frame (Q5: keep the tubes, fix the spacing)

- **Cause:** the two lines were placed at fixed tops (236 and 306 px). "Shop N"'s cap top sat **0.4 px** from the border tube's inner edge, and "Drop"'s `p` descender sat **3.6 px** from the bottom tube. The crowding read worst at the top-right corner, where the `N` meets the rounded corner.
- **Fix:** `NeonSegments` (`:540-562`), with `LayoutLine` / `Bounds` / `Place` (`:565-589`).
  - Both lines are laid out at a cap height of 1. Each line is centred on its **visible strokes**, not on its advance widths.
  - The block is then scaled to fit inside the border tube with **6 % clear space** all round: 6 % of the sign's width at the sides and 6 % of its height at the top and bottom. A tube's half width is allowed for on both edges (constants `TubeInset`, `TubeHalf`, `SignPad`, `Leading`, `:529-533`).
  - The sign box grows **20 px upward** (`SignY0` 216 → 196, `:69`) so the letters keep their size: the cap height is 46.3 px (it was 46).
  - The posts, the bottom edge (y 389) and the tagline band (y 402-480) are unchanged.
- **Measured** (Python port of the layout and tube shader: `R8_Previews/sign_layout_check.py`; run it from the repo root, and add `render` to write the previews). Clear space from the stroke edge to the border tube's inner edge:

  | | Left | Right | Top | Bottom |
  |---|---|---|---|---|
  | Before | 22.6 px | 21.2 px | **0.4 px** | **3.6 px** |
  | After | 21.3 px | 21.3 px | 11.6 px | 11.6 px |

- The neon halo in `Air` now follows the sign's centre instead of a fixed v 0.28 (`:205-207`).
- The tube and core antialiasing were rewritten in terms of `TubeHalf` (`:400-401`). At 1080p this gives exactly the old values (3.8 px red, 1.6 px core).
- **Preview images:** `Juice2/R8_Previews/Sign_Before_2x.png` and `Sign_After_2x.png`. These are the sign box only (enamel, tubes, core, ink edge), without the scene's light, mist or grain.

### D15b: the menu mist was still cold

- `MistCol` (0.55, 0.60, 0.64) → **(0.55, 0.54, 0.50)** (`:50`). This is the evaluator's value, and it matches the in-game warm-grey mist (`ClosingCrewMist.shader`, T1/A4).
- It feeds both the painted ground mist (`Compose`, `:183`) and the two drifting mist layers (`PaintMist`, `:510-525`).
- The comments that called it "a cold mist" are updated (`:10`, `:36`).

### D15c: bilinear above 1080p

- **Fix: a second copy painted at the screen's resolution.** `Ready()` (`:131-150`) works out the cover scale: `max(Screen.width / 1920, Screen.height / 1080)`, clamped to 1-2.
  - More than 4 % above 1080p, it paints a copy at that scale (2560×1440 at 1440p, 3840×2160 at 4K). That copy is 1:1 with the screen.
  - Every shape is still laid out on the 1920×1080 canvas. Antialiasing is now one **texture** pixel wide at any scale.
    - `Fill` / `Inked` / `Line` take `s`, the texture pixels per canvas pixel (`:627-645`). `Base` passes it through (`:221`).
    - The star, the lamp-pole and the neon AA terms scale the same way (`:236`, `:364`, `:400-401`).
  - So ink lines are 2-4 px at 1080p and 4-8 px at 4K, with hard edges, rather than a stretched 1080p image. The hatching and brick courses are already binary, so they stay sharp.
  - At s = 1 every formula reduces to the old one, so **the 1080p picture is unchanged** apart from the mist colour, the moon and the sign.
- **Window resizes:** a new copy is painted when the needed scale moves by more than 4 %. The old one stays on screen until the new one is ready. Shrinking back to 1080p or below drops the large copy.
- **What stays as before:**
  - `Scene` stays at **1920×1080**. `StyleGuideTests.MainMenuBackdropIsAMistyStoreAtNight` asserts that size, and `RosterScreen` shows `Scene` under a 60 % veil.
  - So the **roster** backdrop is still bilinear above 1080p. That's left on purpose (see "Not done").

### D15d: the synchronous 340 ms paint

- **Fix: painting is a `PaintJob`** (`:411-508`):
  - **Desktop, mobile and consoles:** a worker task paints the air grid and then the rows with `Parallel.For` (`:432`). Only plain maths runs off the main thread; the texture is created in `Upload` on the main thread.
  - **WebGL** (no threads): `Step` paints rows on the main thread for **10 ms per frame** (`SliceMs`, `:440-449`).
  - If a worker faults, the error is logged and painting restarts time-sliced (`Fallback`, `:464-470`).
- **The menu never waits.** `Draw` (`:105-127`) shows only the mist layers and the veil over `GameHUD`'s dark menu fill until the picture is ready. It then **fades the picture in over 0.4 s** (`FadeIn`).
  - On screens above 1080p, the 1080p copy shows first and the crisp copy swaps in when it's done. Both are the same picture, so the swap has no fade.
- **`Scene` stays synchronous for callers that need it now** (the roster and tests). It finishes, or paints, the 1080p job on the spot (`:75-86`).
- This uses a time budget, not "3 frames": a fixed 3-frame split would be about 115 ms hitches at 1080p and about 450 ms at 4K.
- **Estimates (to be measured):**
  - Desktop, 8 threads: about 60 ms at 1080p and 250 ms at 4K, off the main thread.
  - WebGL: about 0.7-1.5 s of 10 ms slices before the fade-in at 1080p.
  - `Upload` (`SetPixels32` + `Apply`) is one main-thread hitch: about 5-10 ms at 1080p and 20-40 ms at 4K.

### D15e: 8.3 MB never released

- **New `MenuBackdrop.Release()`** (`:93-101`). It destroys the 1080p scene, the screen copy and the mist, and cancels any paint in progress. The next `Draw` or `Scene` paints them again.
- `Upload` also passes `makeNoLongerReadable` (as before), so no CPU copy is kept.
- **Not wired up yet.** The calls belong in `GameHUD.cs` (when a run starts, leaving the menu) and `RosterScreen.cs` (when it's destroyed). Both files are in R1's row, so this ticket can't edit them. See "Not done".

### D8 (second half): the moon under the roster subtitle

- **Moon moved:** (221, 162) → **(330, 215)** (`MoonX`, `MoonY`, `:72`). The moon halo in `Air` follows it (`:210`).
  - On the roster (EnvelopeParent at 16:9 maps the canvas 1:1), the moon now spans x 280-380, y 165-265. That is 27 px below R1's header plate (y 26-138), in the empty left column (the preview frame starts at x 680).
  - On the menu, it stays left of the title logo (x ≥ 487) and well above the tagline (y 402) and the lamp arm (y ≥ 359).
- **Why not a roster-only parameter, as the report suggested:** the menu and the roster share one painted texture. A parameter would mean a second 8 MB painting. One position that works for both screens is cheaper and keeps them identical.

---

## Needs Unity to verify

1. **It compiles.** No C# compiler was available in this run, so the file was checked by hand.
   - New API used: `System.Threading.Tasks.Task.Run` and `Parallel.For`, `System.Diagnostics.Stopwatch.Restart`, and the `_ =` discard (C# 7).
2. **The PlayMode suite**, especially:
   - `StyleGuideTests.MainMenuBackdropIsAMistyStoreAtNight`. Expected to pass:
     - `Scene` is 1920×1080.
     - The sky sample is unchanged.
     - The neon sample at (0.83, 0.285) is 12 px from the nearest tube, so it reads enamel plus glow plus halo, with r − g ≈ 0.4.
     - The lamp is unchanged.
   - `MainMenuLogoTests` (the logo is untouched).
3. **Look at 1080p, 1440p and 4K** (the Game view at those sizes, or a Windows player at those resolutions):
   - the ink stays hard-edged at 1440p and 4K
   - the fade-in on first show
   - no visible jump when the crisp copy replaces the 1080p one
4. **The roster:** the moon is clear of the header plate and the subtitle.
5. **WebGL:** first-show delay, and the per-frame cost while slicing. Set the Profiler marker on `MenuBackdrop.Draw`; frames should stay at about 10 ms of paint plus the menu.

## Render, build and capture steps

1. Merge `ticket/LEV-102-menu-leftovers`. It touches only `MenuBackdrop.cs` and this file, so it shouldn't conflict with R1-R7.
2. In Unity 6000.6.5f1, let it recompile, then run the **PlayMode suite**.
3. Re-capture with `StyleGuideReview`:
   - `01_MainMenu` at 1920×1080
   - `01_MainMenu` at **2560×1440** and **3840×2160**: new captures, for the "crisp at every resolution" bar
   - `02_Roster` at 1920×1080
   - Wait about 1 s after the menu opens so the fade-in has finished.
4. **Builds:**
   - **Windows player:** check 4K, and resize the window from 1080p to 1440p and back.
   - **WebGL build:** time from menu open to fully faded in (the D15 WebGL measurement, gap list §5).

## Not done, and why

- **Calling `Release()`** when leaving the menu and the roster. That's two one-line calls in `GameHUD.cs` and `RosterScreen.cs`, which are in R1's row (UI/UX Designer).
  - Suggested: `MenuBackdrop.Release()` when a run starts.
  - In `RosterScreen.OnDestroy`, only if the roster is destroyed when it closes. Its `RawImage` holds `Scene`, so releasing while the roster is alive would show a blank image.
  - Until then, the memory behaves as before.
- **The roster backdrop above 1080p** stays bilinear. It's under a 60 % black veil and mostly covered by panels. Making it crisp needs a one-line change in `RosterScreen.cs` (R1's file); `Scene` must stay 1920×1080 for `StyleGuideTests`.
- **First-paint times are estimates.** They need the Windows and WebGL measurements above.
