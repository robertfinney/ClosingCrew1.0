# Style Guide Evaluation Evidence (build r16, commit after 0426c340)

This is input for the **Style Guide Evaluator Agent** (LEV-8), which cannot run Unity. Everything here was produced on the Studio Director's Windows PC from the current `main`.

## Captures (1920x1080 player window, `-ccStyleCapture`)
`Captures/`, in order:
- `01_MainMenu`, `02_Roster`, `03_Huddle`
- `04_DayHud`, `04b_Customers`, `04c_CarLotDay`
- `05_Night`, `05b_StoreFrontNight`, `05c_FireAndShock`
- `06_MistFadingIn` (about 1.2 s into the 3 s fade)
- `07_NightMist` (the crew member next to a street light, reveal circle)
- `08_Closing`, `09_GameOver`

The mockup is `../Reference/Mockup_TheMist.png`, and the car references are `../Reference/Car_*.png`.

## Frame rate (`-ccStylePerf`, PDF item 9)
| Scenario | Avg fps | 1 % low fps | Avg frame ms | Worst frame ms | Frames |
|---|---|---|---|---|---|
| Day, store interior (post-processing on) | 277 | 204 | 3.61 | 108.0 | 2242 |
| Night, store interior | 186 | 141 | 5.37 | 11.3 | 1490 |
| Night + mist (5 lit sheets, reveal) | 190 | 148 | 5.25 | 10.1 | 1523 |
| Night + mist, post-processing OFF (baseline) | 191 | 142 | 5.25 | 10.2 | 1525 |
| Night + mist + 30 enemies + 6 fires (stress) | 202 | 131 | 4.95 | 465.2 | 1618 |

Resolution 1920x1080, vsync off, NVIDIA GeForce RTX 3050 6GB Laptop GPU, Intel(R) Core(TM) Ultra 9 185H.

Notes: the "post-processing OFF" row is the baseline for the post stack's cost. The stress row spawns 30 enemies and 6 fires in one frame just before it measures, so its worst frame includes that spawn hitch.

## Tests: full PlayMode suite, 212 of 212 pass
| Fixture | Passed / total |
|---|---|
| ArtMaterialTests | 1 / 1 |
| CardboardCartTests | 8 / 8 |
| CartCorralTests | 4 / 4 |
| CartLoadingTests | 3 / 3 |
| CharacterPipelineTests | 40 / 40 |
| CrewGameTests | 4 / 4 |
| CrewNameTests | 3 / 3 |
| EnemyEventTests | 1 / 1 |
| EnemyPipelineTests | 39 / 39 |
| LanMultiplayerTests | 24 / 24 |
| MainMenuEditorTests | 2 / 2 |
| MapGameTests | 2 / 2 |
| MapPipelineTests | 26 / 26 |
| OptionsTests | 2 / 2 |
| RosterTests | 8 / 8 |
| SfxClipTests | 4 / 4 |
| StaminaTests | 8 / 8 |
| StyleGuideTests | 23 / 23 |
| VodkaThrowTests | 6 / 6 |
| WorkDayTests | 4 / 4 |

StyleGuideTests:
- BurningVodkaIsAnimated2DFire: Passed
- ButtonSetsAreNineSlicedForAnySize: Passed
- CrewEnemiesAndCustomersCastShadows: Passed
- CustomersAreFriendlyRandomHumansThatLookTheSameOnEveryPc: Passed
- EventBannerTextShrinksToFitFourEvents: Passed
- EveryEventHasABannerTitleAndAQuotedFlavourLine: Passed
- FontsAlwaysResolve: Passed
- LanClientGetsTheMistFromTheHostAndLosesItWithTheWorld: Passed
- MapsParkTheNewCarModels: Passed
- MistFadeCurveTakesThreeSeconds: Passed
- MistFadesInAndClearsASoftCircleAroundTheLocalPlayer: Passed
- NightIsDarkAndLitByRealLights: Passed
- PortraitRendersForASavedLook: Passed
- PostFxProfileShipsInResourcesWithTheGrade: Passed
- PostProcessingIsOnAndFollowsThePhaseAndMist: Passed
- PropsUseDetailedAtlasTiles: Passed
- ReviewHooksReachNightAndGameOver: Passed
- RosterGetsStyleFrames: Passed
- ShockRifleBoltIsGreenElectricalParticles: Passed
- SomeStreetLightsStutterAtNight: Passed
- StoreHasARedNeonShopNDropSignInTheTitleFont: Passed
- StyleGuideFontFilesAreUsed: Passed
- StyleGuideShadersLoadAndAreSupported: Passed

