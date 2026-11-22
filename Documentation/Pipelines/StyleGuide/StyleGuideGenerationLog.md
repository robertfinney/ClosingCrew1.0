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

## Batch 2: Atmosphere (LEV-5), PDF items k-n, t

![Mist with the fog-of-war reveal](Captures/Batch2_07_MistReveal.png)

| Item | What changed | Where |
|---|---|---|
| k | The mist fades in smoothly from hidden to fully visible over **3 s** (smoothstep), and a light distance fog fades in with it. The old mist switched on at full density at once. [Fading in](Captures/Batch2_06_MistFadingIn.png). | `Events/MistVolume.cs`, `EventDirector.FogOn` |
| l | **Fog-of-war reveal.** On each PC, the mist clears in a circle of 10 ft (3.05 m) around every crew member played on that PC, so each player has their own reveal. The edge is soft: it fades over ±0.9 m around the radius. The mist is drawn as five stacked, drifting noise sheets (a custom URP shader). It blends softly into shelves, walls and cars using the depth texture, and it is thinner inside the store ("everything outside"). | `Art/Shaders/Resources/ClosingCrewMist.shader` |
| m | Night lights are real light sources. The street lights' spot lights switch on at nightfall and now cast warm sodium pools (1, 0.68, 0.36; 95 intensity, 24 m range). The store's ceiling point lights stay on all night. Night ambient light was raised to day level before, which washed every light out. It is now near black, so the lights are what you see by. [Store at night](Captures/Batch2_05_NightStore.png). | `GameManager.ApplyLighting`, `TuneWorldLights` |
| n | The lighting mood follows the mockup. Day is warm and slightly muted. Night has faint blue moonlight from a low angle, near-black ambient light, warm interior light and cold grey mist. Closing time has a blood-red cast. | `GameManager.ApplyLighting` |
| t | Crew, enemies and customers all cast soft contact shadows. Sprites can't cast real-time shadows, so each one gets a soft ellipse on the ground (a multiply-blend shader), sized from the actor. The shadow stays on the ground and shrinks as the actor leaves it (dodges, abductions), and it is removed with its owner. All shadows share one material and one mesh. | `Actors/BlobShadow.cs`, `ClosingCrewBlobShadow.shader` |

**Performance.** The mist costs five transparent quads and a 128 px noise texture, with no per-frame allocations. The reveal positions are one global vector array. Shadows are one instanced quad each. No new shadow-casting lights were added.

**Tests.** Four new tests in `StyleGuideTests`: the fade curve (0 at 0 s, 0.5 at 1.5 s, 1 at 3 s), mist fading in and clearing a soft 10 ft circle around the local player in a real work day, shadows on crew, enemies and customers (removed with their owner), and a dark night lit by real lights with street lights on. Full PlayMode suite: 201 of 201 pass.

### Violations found and fixed during the batch
- The mist was invisible in the player. The soft-edge depth maths assumed a perspective camera, but the game camera is orthographic. Fixed with an orthographic-aware eye depth.
- Shadows were hidden under the floor: the feet sit 8 cm above the floor collider. Shadows now follow the feet.
- At night the ambient light stayed at day level, so the existing lights didn't show. Fixed per phase.
- Noted for Batch 4: the player log shows URP's depth-of-field and Panini post-processing shaders are stripped from builds, so "PostProcessing render passes will not execute". This must be fixed before adding post-processing.

**Review captures** now walk the crew out to a street light in the parking lot for the mist shots, where the reveal and the light pool show.

## Batch 3: World (LEV-6), PDF items e, f, g, g.i and o, run with Paperclip agents

![Customers and the Shop N Drop sign](Captures/Batch3_04b_Customers.png)

**Who did what (Paperclip orchestration).**
- The **Style Guide Generation Agent** (Paperclip, ticket LEV-12) wrote the generator code that needs no Unity editor, in its own clone and branch inside the container: the detailed atlas, the 16 new tiles, the four car models with paint jobs, and the car picker. Its hand-off report is in [`Reviews/LEV-12_GenerationAgent_Handoff.md`](Reviews/LEV-12_GenerationAgent_Handoff.md).
- The Windows Claude Code session did the in-engine half (customers, the neon sign, prop materials). It also merged the branch, rendered the atlas with Edge, rebuilt the maps, and ran the tests and captures.
- Two review gates also ran as Paperclip agents on batches 1-2, and their findings were fixed in this batch (see below). The **Lead Artist** StyleVerdict is LEV-10 ([report](Reviews/LEV-10_LeadArtist_StyleVerdict_Batch1-2.md)) and the **Tech Director** audit is LEV-11 ([report](Reviews/LEV-11_TechDirector_Audit_Batch1-2.md)).

| Item | What changed | Where |
|---|---|---|
| e | **Customers** are random humans on the crew rig. Body, skin, eyes, hair and facial hair are random, with clean NPC clothes (t-shirt, long sleeve or hoodie; khakis or jeans). Shirts are recoloured to bright, clean colours by a sprite shader that keeps the ink lines, so customers read as friendly next to the dark, ragged mob. They are never torn, armed or masked. They face and animate by the direction they move, exactly like the crew and enemies (the same generated rig in Puppet mode). The look comes from two replicated bytes, so LAN clients see the same customer. | `Actors/Customer.cs`, `ClosingCrewSpriteRecolor.shader` |
| f | **3D props** use detailed atlas tiles instead of flat colours. Boxes have a printed side with arrows, THIS SIDE UP, SND and a barcode, plus a taped top. Carts have a wire grid, a tread-plate base and a red plastic handle. Pallets use wood, printed boxes and stretch wrap, and flattened cardboard uses the cardboard tile. | `Art.TileMat/TileBox`, ProductBox, ShoppingCart, ProductPallet, Cardboard |
| g | **Map textures** are at 2x resolution (256 px tiles, a 2304 px atlas) with real detail in every tile: cracks, oil stains, chipped paint, mortar wear, scuffs, wood grain, rust, rivets, labels and moss (LEV-12). The atlas grew to 8x8 with 16 new tiles appended. Maps and prop meshes were rebuilt with the same seeds, so layouts are unchanged. [Atlas](Captures/Batch3_Atlas.png). | `Tools/MapArt/generate_textures.py`, `VoxelPalette.cs` |
| g.i | The store sign reads **Shop N Drop** in red glowing neon, in the title font (Kingthings Serifique). It has a hot core over a red tube, an additive halo and a red light washing the pylon, wall and ground, with a hum flicker and a rare stutter. [At night](Captures/Batch3_05b_StoreFrontNight.png). | `Maps/NeonSign.cs`, `ClosingCrewGlow.shader` |
| o | **Cars**: four voxel models based on the reference photos. **CustomVan**: 70s custom van with pinstriped flames or stripe bands, porthole and chrome side pipes. **Sedan**: modern red sedan with a sunset reflection and honeycomb grille, or a tinted colour. **ClassicSUV**: two-door 70s SUV, black with a tan pinstripe and light cap, or a tinted colour. The old **Car** is upgraded with tyres, chrome bumpers, lights and a grille. The mix is Sedan 40 %, SUV 25 %, van 15 %, car 20 %, drawn from a separate seeded random so the rest of each map stays identical (LEV-12). [Car lot](Captures/Batch3_04c_CarLotDay.png). | `MapProps.cs`, `MapGenerator.ParkedCar` |

### Review findings fixed (LEV-10 StyleVerdict FAIL -> addressed; LEV-11 Audit APPROVE with minors)
- **The mist is lit.** The shader adds the ambient light and every additional light in URP Forward+, so lamps glow through the fog in warm sodium pools and an unlit night stays dark and cold. [Lit mist](Captures/Batch3_07_LitMist.png).
- **Night lighting.** Street lights went up to 130 intensity with a 40° inner cone. Store ceiling lights went down to 9 intensity with a shorter range, so the night store has pools under the fixtures instead of daylight. The values now live in `MapGenerator` (one source of truth), and the runtime override is removed.
- **No clipping.** The banner shows at most two lines ("+N MORE" for the rest), and world labels are clamped to the screen edge.
- **Letter-spaced headings.** SALES GOAL, STORE, CLOSING CHECKLIST, HEALTH and the banner use `UiSkin.Tracked`, with cached glyph widths.
- **Banner.** It now has a deep swallowtail notch, and the stitch line is gone.
- **Dial.** The face is tinted for the current phase (purple at night) and the hand is gold with an ink outline. The closing sector keeps its real share of the work day (60 s of 240 s).
- **Off-palette labels.** The service desk and status labels are now gold instead of blue and green. The roster rows and buttons are near-black, and the selected row has a bright gold frame instead of a flat yellow fill. Panels are 97 % opaque, so world labels don't show through.
- **Shadows** are stronger (multiply 0.62 -> 0.82).
- **Faster text.** Text fitting runs only on repaint, with a struct cache key (no collisions; font style is part of the key).
- **Mist plumbing.** The mist requests the camera depth texture, and the store interior comes from the map's store walls. The shader and the C# reveal maths are marked as needing to stay in step.
- **Leaks.** Portrait textures no longer leak on failure, transient failures are retried, and the cache is cleared at the main menu. The dial texture is destroyed when it is rebuilt.
- **LAN safety.** Review hooks and captures do nothing on LAN clients, and the capture debug logs are removed.
- **New tests.** The Style Guide shaders load and are supported, and a LAN client builds the mist from the host's state, fades it in and loses it with the world.
- **Not changed.** The 5-sheet mist overdraw (the auditor said it is fine on desktop; the Revisor can cut sheets on the Mobile tier). The view-model refactor of the HUD is deferred to the planned MVVM move, as the auditor suggested.

**Studio Director requests in this batch.** The event log is white for contrast on the yellow store tiles. The main menu title reads **CLOSING CREW** in capitals.

**Tests.** 18 `StyleGuideTests`, including friendly, deterministic customers that walk the way they face, the neon sign, atlas-textured props and several car models in every map. Full PlayMode suite: 207 of 207 pass.

## Batch 4: Effects (LEV-7), PDF items p, q and v, run with Paperclip agents

![Burning Vodka and Shock Rifle bolts](Captures/Batch4_05c_FireAndShock.png)

**Who did what (Paperclip orchestration).**
- The **Style Guide Generation Agent** (LEV-15) wrote `Tools/VfxArt/generate_vfx.py`, which draws five ink-style VFX sheets: a 16-frame fire flipbook that loops without a seam, embers, 8 green electric arcs, a crackling energy orb and sparks. [Sheets](Captures/Batch4_VfxSheets.png); [hand-off](Reviews/LEV-15_GenerationAgent_VfxHandoff.md).
- The **Juice Artist** (LEV-16) wrote the post-processing profile builder, the runtime `PostFx` (moods per phase and mist, hit pulses, a saved on/off toggle) and `ScreenShake` (trauma-based, unscaled time, a saved toggle), plus a juice plan for the Revisor. [Hand-off](Reviews/LEV-16_JuiceArtist_PostFxHandoff.md).
- The Windows session merged both branches, rendered the sheets with Edge, built the profile, wired everything in, tuned the grade, and ran the tests and captures.
- The first agent runs (LEV-13, LEV-14) stopped on the Claude usage limit. Paperclip then held both issues for "execution reconciliation" even after the limit reset, so replacement issues (LEV-15, LEV-16) carried the work on, pointing at the partial work that survived.

| Item | What changed | Where |
|---|---|---|
| p | The **Alien Shock Rifle bolt** is green electrical energy: a crackling orb (flipbook), jagged arcs flickering around it, green sparks shed into a trail, a flickering green light that lights its surroundings, and a burst of sparks with a flash where it hits or fizzles out. The bolt blooms through the post stack. | `Gameplay/Vfx.cs` (BuildShockBolt, ShockImpact), `Projectile.cs` |
| q | **Thrown Vodka** burns as animated 2D fire sprites instead of 3D boxes: upright billboard flipbook flames (the full 16-frame cycle over each flame's life) rising across a scorched spill, with drifting embers. The fire thins out as it burns down, and its bright core pushes into HDR so it blooms. | `Vfx.BuildFire`, `Firebomb.cs`, `ClosingCrewParticleAlpha.shader` |
| v | **Post-processing**, now actually running in builds. The profile ships in Resources, so URP no longer strips the bloom, vignette, grain and grade shaders, and the runtime camera has post-processing switched on. It uses Neutral tonemapping, a colour grade with cold shadows and warm highlights, half-resolution Dual bloom (threshold 1: only neon, lamps, fire and shock bolts glow), a vignette, thin film grain and subtle chromatic aberration. Moods blend over 1.5 s: day warm and muted, night cold and desaturated, closing with a red cast, mist greyer. Hits on a local crew member give a red pulse and a camera shake. OPTIONS has POST-PROCESSING and SCREEN SHAKE toggles. Also about 1 street lamp in 12 is a failing sodium lamp that stutters at night. [Day](Captures/Batch4_04_DayHud.png), [mist](Captures/Batch4_07_NightMist.png). | `Scripts/Juice/*` (LEV-16), `Editor/PostFxProfileBuilder.cs`, `CameraRig`, `GameManager.ApplyLighting`, `Health`, `StreetLight` |

**Tuning on Windows.** The first build with post-processing on was far too dark. Lift -0.05, contrast up to +26 and night exposure -0.35 crushed the inked sprites and dark voxels into black. The grade was re-tuned against the captures: a gentle lift (-0.015), neutral gamma, contrast +8 to +12, positive night exposure (the night lighting is already dark) and split-tone colours closer to neutral.

**Note.** The player log still reports that the depth-of-field and Panini passes "will not execute". Those effects are unused, so their shaders are correctly stripped; the passes the game uses run. The earlier Batch 2 note, which said all post-processing was disabled, read this warning too broadly.

**Performance.** One LUT pass for the whole grade, vignette, grain and chromatic aberration folded into the uber pass, and cheap half-resolution bloom. Shared materials for all VFX, small particle counts and no per-frame allocations in PostFx or ScreenShake.

**Tests.** Five new `StyleGuideTests`: the shock bolt's particles, light and impact; the flipbook fire (16 frames, no flame boxes); failing street lamps; the post profile in Resources with its overrides; and post-processing on the camera, following phase and mist, with a hit pulse. Full PlayMode suite: 212 of 212 pass.
