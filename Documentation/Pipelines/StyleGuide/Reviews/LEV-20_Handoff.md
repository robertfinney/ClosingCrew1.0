## LEV-20 ready for the Windows session

**Branch:** `ticket/LEV-20-asphalt-neon-reflection` (not pushed)
**Clone:** `/paperclip/work/LEV-20` (based on `3addd3f2`)

Only the ticket's files changed: `Tools/MapArt/generate_textures.py`, `Scripts/Maps/NeonSign.cs`, one test in `Tests/PlayMode/StyleGuideTests.cs`, and this note. `atlas.json` was regenerated with `--json-only`, but it comes out byte-identical because the tile layout didn't change, so it isn't in the diff.

### What changed
- **Asphalt tiles (D6 day lot).** In `generate_textures.py`, the asphalt base went from near-black `#2b2b2e` (sRGB ~0.17) to a mid-dark warm grey `#5c5853` (~0.35). It's now a constant, `ASPHALT`.
  - The speckle, aggregate, sealed-crack and sheen colours were lifted to match. The oil stain went from 0.22 to 0.30 opacity so it still reads on the lighter base. Hairline cracks stay full ink and now stand out more.
  - After grime, the tile should average about **0.32 sRGB**. This is an estimate from coverage: I couldn't render here because there's no Edge on Linux. Please measure it on the rendered PNG. The target is 0.30-0.36.
  - `asphalt_stripe_z` and `asphalt_stripe_x`: the chipped paint shows the new base through. The stripe edge lines are a little firmer (`#3a3428` at 0.5, was `#5a5440` at 0.35), so the pale paint keeps its edge against the lighter grey.
  - **Side effect (same file):** `road_dash_x/z` and the crosswalk tile build on the asphalt tile, so streets lift by the same amount. Their paint chips use `ASPHALT` too. Concrete (`#77736b`) and curbs are still lighter than the asphalt, so the lot edge still reads.
- **Neon reflection (improvement 13).** `NeonSign.BuildReflection` adds a "Neon Reflection" child: one flat additive `FlatQuad`.
  - Material: one per sign, built once, using `ClosingCrewGlow` with `_MainTex = UiSkin.Soft`, `_Color` = the neon colour, and `_Intensity = 0.3` (`NeonSign.ReflectionIntensity`).
  - Placement: it lies 0.03 m above the ground, centred 1.6 m in front of the sign, 3.2 m long along the facing (−Z) and about as wide as the lettering. Ground height comes from a raycast down in front of the pylon. A hit more than 1 m from the pylon foot (for example a parked car's roof) is ignored, and the fallback is the pylon foot.
  - It flickers with the halo's `k` factor in `Update` (one `SetFloat` per frame, no allocations) and its material is destroyed in `OnDestroy`. It's built locally from the map, so LAN clients see the same thing.
- **Test:** `StyleGuideTests.NeonSignHasAFaintRedReflectionOnTheGround` checks that the reflection exists, uses the glow shader, the soft sprite and a red colour, has an intensity between 0 and 1, and lies flat below the sign.

### What to check in the build
1. Render the atlas PNG with Edge: `python Tools/MapArt/generate_textures.py Assets/ClosingCrew/Art/Maps/Textures`. Check that `atlas.json` is unchanged.
2. `04c_CarLotDay`: the lot should read as daylit grey asphalt, with the stripes, cracks and oil stain all visible. Measure the asphalt average (target 0.30-0.36 sRGB).
3. Car lot at night: still dark outside the sodium pools, and no grey wash. If it is too bright, lower `ASPHALT` toward `#524f4a`.
4. The red streak on the asphalt in front of the Shop N Drop pylon: faint, flickering with the sign, not floating, and not z-fighting.
5. Run the PlayMode suite.
