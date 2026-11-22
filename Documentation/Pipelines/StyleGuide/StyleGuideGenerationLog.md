# Style Guide Generation Log

This log covers the [Style Guide Agent](../../Agents/Style%20Guide%20Agent.pdf) pipeline, run by the [Style Guide Generation Agent](../../Agents/28-StyleGuideGenerationAgent.md). The work is tracked in Paperclip under ticket **LEV-3**, with one child ticket per batch (LEV-4 to LEV-7), plus evaluation (LEV-8) and revision (LEV-9).

## Batch 1: UI (LEV-4), PDF items a-d, h-j, r, s, u

![Night HUD](Captures/Batch1_06_NightMist.png)

| Item | What changed | Where |
|---|---|---|
| a, a.i, a.ii | Two button sets, drawn in code and 9-sliced, so they work at any width and height. The **menu** set has a double aged-gold rule with diamond corner studs. The **HUD** set has a single rule with small studs. Six colour tones: gold, red (primary), green, blood (danger), grey (disabled) and teal. Hovered buttons get a brighter rule and a warm glow, and selected buttons a bright gold rule. | `Scripts/UI/UiSkin.cs` |
| b | The game title is drawn in **Kingsthings Serifique**. | main menu |
| c | The Game Over headline is drawn in **Bloody**, over a blood-red glow. | `GameHUD.DrawEnd` |
| d | All other UI text and tooltips use **PT Serif**: IMGUI screens, the roster, the Character Editor and the world tooltips. | `UiSkin.BodyFont`, `UiSkin.ApplyTo` |
| h | Event banner: a teal cloth ribbon with notched tails, top centre under the clock. Each running event is one centred line. The text shrinks to fit, and the ribbon stays the same size. | `GameHUD.DrawClockAndEvents` |
| i | Each event has its own flavour line in quotation marks above the hotbar. With several events, the lines take turns every 7 s. The mist line is the Studio Director's: "The fog has teeth tonight. Keep the doors closed..." | `GameConfig.EventDescription` |
| j | A circular day/night dial. Gold, purple and red sectors mark day, night and closing, with a sun, a moon and a moving hand. The phase name and time left sit in the centre. | `UiSkin.Dial` |
| r, s | Every screen is restyled: main menu, LAN, options, how to play, huddle, pause, victory/defeat, roster and Character Editor. The work-day HUD follows the mockup's composition: SALES GOAL / STORE panel top left, dial and ribbon top centre, CLOSING CHECKLIST top right, player card with portrait bottom left, flavour line and hotbar bottom centre, rest of the crew bottom right. | `GameHUD.cs` |
| u | Text is never cut off. IMGUI labels shrink to fit their rect (with a cache, so there's no per-frame search). uGUI text uses best-fit. | `UiSkin.FitSize`, `UiSkin.ApplyTo` |

**Fonts.** The Studio Director's font files are in `trunk/Assets/ClosingCrew/Art/Fonts/Resources/UiFonts/`: Kingthings Serifique (the plain cut is used, not Light, Ultra Light or Wide), BLOODY, and PT Serif Regular and Bold. They're matched by file name. If any file is missing, an installed serif font stands in (Georgia; Chiller for Bloody). `StyleGuideTests.StyleGuideFontFilesAreUsed` checks that the real files are used.

**Portraits.** Each crew member's head and shoulders are rendered once from the Character Editor's preview rig into a cached texture. The rendering happens in `LateUpdate`, because a camera can't render from inside `OnGUI`.

**Review captures.** A player build started with `-ccStyleCapture <folder>` steps through the screens and saves screenshots (`StyleGuideCapture.cs`). IMGUI only draws to the screen, so captures come from a real player window, not from batch mode.

**Tests.** `StyleGuideTests` (8 tests): fonts, event titles and quoted flavour lines, 9-sliced sets and tones, banner text fit with four events, portraits, the roster's frames and fonts, and the review hooks. The full PlayMode suite passes: 196 of 196.

### Violations found and fixed during the batch
- No text at all in the player. Unity binds a dynamic OS font to the *first* name in a list even when that font isn't installed. Fixed by choosing the first installed font.
- The hotbar and the Game Over screen stopped drawing. A cached style was null, and the exception aborted `OnGUI`. Fixed.
- Blank portraits. The camera rendered inside `OnGUI`, and later the pipeline recycled the render target. Fixed by queueing renders to `LateUpdate` and copying each result into a `Texture2D`.
- Event text was left-aligned in the ribbon. Now centred (Studio Director request).
- The phase name overflowed the dial face, checklist details were squeezed, and the flavour line ran into the player card. All re-laid out.
