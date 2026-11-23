# Style Guide Final Package (LEV-3, for the Studio Director)

The Style Guide pipeline is finished, and the Evaluator approved it in the re-check: **APPROVE, SCORE 8.0 / 10** (the first evaluation scored 6.5). There are **no open Critical or Major defects**. The full PlayMode suite passes (222 of 222). The night mist scene runs at 180 fps at 1080p.

Viewable page with the screenshots and before/after comparisons: https://claude.ai/artifact/NYKpxTTTye5PS1JjNWD7xS (private until shared).

## Final screenshots (build `StyleGuideReview r19`, 1920 x 1080)

r19 is the approved r18 build plus two capture-script fixes the Evaluator asked for.

| | |
|---|---|
| ![The mist and its reveal](Captures/Final_1_MistReveal.png) | ![Fire and shock bolts](Captures/Final_2_FireAndShock.png) |
| **The mist and its 10 ft reveal** | **Fire and shock bolts** |
| ![The warm store at night](Captures/Final_3_WarmStoreNight.png) | ![Shop N Drop neon](Captures/Final_4_NeonSign.png) |
| **The warm store at night** | **The Shop N Drop sign** |

## How it got here

| Step | Ticket | Result |
|---|---|---|
| Generation in 4 batches: UI, atmosphere, world, effects | LEV-4 to LEV-7 (+ agent tickets LEV-12, LEV-15, LEV-16) | [Generation log](StyleGuideGenerationLog.md) |
| Evaluation of build r16 | LEV-8 | SCORE 6.5, REVISE FIRST, 6 Majors ([report](StyleGuideEvaluationReport.md)) |
| Revision of build r18, and the art in LEV-17 | LEV-9, LEV-17 | All 6 Majors fixed, 8 of 9 Minors fixed ([revision log](StyleGuideRevisionLog.md)) |
| Re-check of r18 | LEV-18 | **APPROVE**, SCORE 8.0 ([re-check](StyleGuideEvaluationReport_Recheck.md)) |
| Capture fixes from the re-check (N1, D7) | LEV-9 | r19 captures and the Final screenshots |

## Frame rate (RTX 3050 Laptop, 1080p, vsync off)

| Scenario | r16 before | r18 after |
|---|---|---|
| Day, store interior | 277 fps | 289 fps |
| Night, store interior | 186 fps | 262 fps |
| Night + mist | 190 fps | 180 fps (+0.31 ms) |
| Night + mist, post OFF | 191 fps | 202 fps |

The stress row (30 enemies and 6 fires spawned at once) varies too much between runs to compare. Low-end hardware hasn't been measured.

## Your calls

1. **Sign off on the style pass.** If you approve, LEV-3, LEV-8, LEV-9, LEV-17 and LEV-18 can be marked done in Paperclip.
2. **Main menu backdrop** (improvement 9). The suggestion is a dim, misty store silhouette behind the buttons. It's a design call.
3. **Remaining Minor items.** Proposed owners:
   - Day-lot asphalt tile and its neon reflection: Map Generation Agent.
   - VFX pooling and per-spawn profiling: Tech Director.
   - True white hit flash, hit-stop and coloured pulses: Juice Artist.
   - Tracked capitals on button labels, the one-word flavour-line wrap (N2), repeatable perf runs (N3) and the LAN bolt edge case at day end (N4): Revisor.

The build to play is `Builds/StyleGuideReview r21/Closing Crew.exe` (r19 was the build you signed off).

## Update after sign-off (build r21)

Signed off by the Studio Director. Since then:
- the main menu backdrop is done;
- every remaining Minor item is fixed by its owner (LEV-20 to LEV-23 under LEV-19). Details are in section 9 of the [revision log](StyleGuideRevisionLog.md).

PlayMode: 234 of 234. The Final screenshots are refreshed from r21, plus two new ones:

| | |
|---|---|
| ![Main menu](Captures/Final_5_MainMenu.png) | ![Day car lot](Captures/Final_6_CarLotDay.png) |
| **Main menu backdrop** | **Day car lot, lighter asphalt** |
