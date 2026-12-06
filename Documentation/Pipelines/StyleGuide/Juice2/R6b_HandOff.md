# Juice pass 2, round 2, R6b: the Enforcer's eye is a slit again (LEV-106)

Follow-up to R6 (LEV-103). After the R6 re-render, `EnemyPipelineTests.WR_D4_EnforcerEye_IsASlitAboveTheCore_NotASecondDisc`
measured the Enforcer's (Enemy20) mono-eye at 0.53 x 0.30 = **1.75** (needs > 1.8).

## Cause

The test measures the sprite's rect (`CardRect` = `sprite.bounds`), which is the whole canvas: the bbox plus
`gp.PAD` on every side. R5 raised `PAD` from 4 to 10 for the 12-unit A18 contour. That moved `robot_eye_mono`
from (64 + 8) x (28 + 8) = 2.0 to (64 + 20) x (28 + 20) = 84 x 48 = **1.75** (168 x 96 px in the current `parts.json`).
On screen, the 12-unit outer contour around a 10-unit slit also made the eye look like a lamp again.

## Change (`trunk/Tools/EnemyArt/generate_enemy_parts.py` only)

| | before | after |
|---|---|---|
| `robot_eye_mono` bbox | (-32, -14, 32, 14) | (-32, -10, 32, 10) |
| canvas (bbox + PAD) | 84 x 48 = 1.75 | 84 x 40 = **2.10** |
| glow (halo rx x ry) | 30 x 12 | 30 x 8 (fits the head's 16-unit eye slot instead of spilling above and below it) |
| slit polygon | ±19 wide, 6-10 tall | ±21 wide, 5-8 tall |
| lens ring ry | 2.6 | 2.2 |
| A18 outer contour | yes | **no**: `robot_eye_mono` and `robot_eye_mono_side` were added to `gp.NO_OUTER` (they keep their own 1.8 ink, like the crew's iris) |

Everything else in R6 is unchanged: the halo/core two-step glow, the head, the core, the cyan Stalker, no ground
rings or marks, and the hardened Titan Lizard glows. The eye's position (`EYES["robot_mono"]`) and pivot (0.5, 0.5)
are unchanged, so the slit stays high in the dome, well above the round core. The other D4 asserts still hold.

Checked offline: the generator imports cleanly; `PARTS["robot_eye_mono"]` canvas = 84 x 40 (2.1);
`outer_contour()` is False for both mono eyes and still True for `robot_eye_visor`.

## For the Studio Director (I can't run Edge or Unity)

1. `python trunk/Tools/EnemyArt/generate_enemy_parts.py trunk/Assets/ClosingCrew/Art/Enemies/Parts robot_eye_mono`
   (the prefix re-renders only `robot_eye_mono` and `robot_eye_mono_side`, then rewrites `parts.json`).
2. **Closing Crew > Enemy Pipeline > Build All**.
3. Run `EnemyPipelineTests`. Expect `WR_D4_EnforcerEye...` at about 0.53 x 0.25 (2.1).
