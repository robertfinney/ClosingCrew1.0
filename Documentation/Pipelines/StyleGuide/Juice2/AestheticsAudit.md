# Juice Pass 2: Aesthetics Audit (LEV-79)

**Author:** Style Guide Evaluator Agent (role file `Documentation/Agents/29-StyleGuideEvaluatorAgent.md`)
**Build judged:** `StyleGuideReview r25` (main at `396b308a`), captures in `Documentation/Pipelines/StyleGuide/Captures/Juice2_Before/`
**Style target:** `StyleGuideFinalPackage.md`, Darkest Dungeon ink style: heavy ink outlines, a limited warm palette, strong light and shadow.
**Scope:** report only. No art or code was changed in this ticket.

## How to read this

- **Palette source.** `StyleGuideFinalPackage.md` is a sign-off summary with no hex values. The working palette below comes from the generators and from `Documentation/Agents/28-StyleGuideGenerationAgent.md:15-27`:
  - ink `#15110C` (panels `#15110D` at 92 %)
  - aged gold rule `#8A6A3A`, HUD gold `#BD9452`, bright gold `#F2CC7A`
  - bone `#E8DBBD`, dim bone `#B8AB91`
  - crew red `#8A1A14`, warm rim `#E07A4A`
  - sodium lamp light ≈ `#FFAD5C`, store warm white ≈ `#FFB86B`
  - fire `#C8361A / #F07C1C / #FFA83A / #FFE27A / #FFF8E0`
  - shock greens `#E8FFF0 / #3CFF7A / #12B84A / #0A3A1C`
- **Paths.** File paths are relative to `trunk/`. `S/` means `trunk/Assets/ClosingCrew/Scripts/`, and `Sh/` means `trunk/Assets/ClosingCrew/Art/Shaders/Resources/`. The art generators live in `trunk/Tools/`.
- **Zoom.** Normal play is ortho 5.5 and the camera zooms out to at most 7 (`S/Core/CameraRig.cs:15-19`). The `*_Ortho12` pipeline captures are further out than a player ever gets, so they are a worst case for readability.
- **Every score and finding has a SCORE (0-10) and a REASON**, as the role file requires. A finding's SCORE is its expected impact on the look if fixed (10 = the biggest lift).
- **Needs Unity?** "Yes" means only the Studio Director can verify it (render, build and capture on Windows). "Gen" means a Python generator re-render on the agent side is enough to judge the art, but a Unity import and capture are still needed to see it in play.

---

## 1. Scorecard

| # | Area | Score | Reason (one line) | 10/10 bar (short and checkable) |
|---|---|---|---|---|
| 1 | **Map**: lot, store, back room, lights | **6.5** | The day store is warm and well shadowed, but the ink is a per-voxel grid rather than outlines on shapes, the asphalt stain repeats on every 1 m cell, the night store looks almost like the day store, and lamp heads don't glow. | Every shelf, wall, pole and car has an unbroken `#15110C` contour ≈2 px at 1080p. At night the sales floor shows ≥3 separate light pools with dark gaps between them (≥4:1 brightness), and shelves cast shadows. Every light source has a glowing core. No floor motif visibly repeats at ≤2 m. |
| 2 | **Vehicles**: lot cars, delivery box truck | **5** | Dark paints turn into black slabs (04c, 07), the moving freight truck is built from untextured Unity primitives, and no capture shows a vehicle up close or its lights. | Every car shows ≥3 brightness steps (roof, side, shadow) plus an ink contour by day and by night. Head and tail lights glow at night. The freight truck and the parked box truck use the same voxel/texture style as the props. |
| 3 | **Crew members and customers** | **6** | Close up, the ink style is convincing. In play, side-facing crew shrink to a sliver, hatching washes out to grey, and customers read as human mob enemies. | At ortho 7: outer contour ≥3 px and hatch lines ≥2 px apart. Side view ≥75 % as wide as front view. Crew, customer and mob can be told apart in one frame with no labels. Idle bob ≥2 px. |
| 4 | **Enemies and bosses** | **7** | Lineups show strong, varied, well-inked silhouettes (bosses ≈8.5). But every enemy sits in an airbrushed radial halo, deaths are shared and corpses pop out, and regular enemies were never seen in a real scene. | No soft gradient glows: every accent is hard-edged and inked. Each family has its own death and corpses fade out. ≥10 enemies of 3 types are each picked out within 1 s on the lit lot at ortho 5.5-7. Boss danger zones have an ink edge. |
| 5 | **Items, weapons, armor** | **7** | Gear close-ups hit the target (FullPlate, Hazmat, Flamethrower). At play zoom the loot shrinks to 15-30 px, the coloured ground rings carry the read, and weapon ink is thinner than body ink. | Every weapon type can be named from its outline with the rings off at ortho 7. Gear contour equals body contour (SW 7). Held weapons sit in the fist. No cold hue except the alien shock gear. |
| 6 | **Visual effects** | **5.5** | The fire flipbook is the best-styled art in the game. Shock effects are white-green additive blobs with no ink. Every gun fires the shock rifle's green muzzle flash (a bug). Melee, bullet, arrow and knife hits have no impact effect. | Every effect has an ink or dark-tone edge, and white blow-out is ≤15 % of its area. Each weapon class has its own muzzle flash. Every landed hit gives spark + flash + shake + hit-stop. Every death plays a puff. Mobile: ≤150 live particles and ≤2 extra lights with 30 enemies. |
| 7 | **Shaders and post-processing** | **6.5** | The phase grades differ well (the 05b neon glow and the 08 closing red are good), and the mist reveal works. But there is no ink-edge pass, the mist is a cold blue-grey wash, the grain can't be seen, and Mobile has no tuning of its own. | A screen-space ink-edge pass is on (1 px on Mobile, or proven over budget and off). The mist is warm grey with amber lamp halos. Film grain is visible at 100 % zoom. The Mobile tier has its own cheaper post-processing setup with a measured frame rate. |
| 8 | **Main-menu art** | **6.5** | The logo is strong (≈8.5). The backdrop (≈4.5) is a 768×432 bilinear-stretched gradient painting with no ink. Its roof step frames the tagline like a plate, and the neon sign reads as a "minus" button. | The backdrop is crisp at 1080p, with a 2-3 px ink edge and hatched shadow on the store. The neon sign reads "Shop N Drop". No backdrop edge lines up with text. Logo drips have an irregular rhythm. Stacked button studs never touch. |
| 9 | **UI buttons, HUD, panels** | **7** | The panel language (lacquer, gold rules, studs, dial, ribbon) matches the mockups. It loses points on missing pressed and focus states, the dial label overlapping its ring, off-screen arrow clutter, text below 14 px, the huddle panel covering the player, and a roster screen in its own style. | No text below 14 px and no HUD text over art. Buttons have hover, pressed and focus states with a 100-150 ms ease. Frames hold up on the bright day floor. The IMGUI and uGUI screens share one palette and tracked labels. Off-screen arrows merge and never cross panels. |

**Overall: 6.3 / 10.** The two most visible gaps cut across every area: the lack of an object-level ink contour (A1) and the night lighting (A2, A4, A10). Fix those first.

---

## 2. Findings A1-A47, ranked by impact × visibility

Format: **severity** · **SCORE** (expected impact, 0-10) · **owner** · **needs Unity?**

### A1. No ink contour on objects: the outline is a per-voxel tile grid
- **Major** · SCORE 10 · Style Guide Generation Agent · Unity: yes
- **REASON:** This is the single biggest gap against Darkest Dungeon, and it is visible in every gameplay frame.
- **Evidence:**
  - `04_DayHud`, `04b_Customers`: shelf tops read as a mosaic of outlined squares.
  - `04c_CarLotDay`, `07_NightMist`: cars and walls have no dark contour against the floor.
  - The only ink is `border(w=2.6)` drawn around every voxel face (`Tools/MapArt/generate_textures.py:106-108`).
  - No renderer feature draws outlines: `Assets/Settings/PC_Renderer.asset` has only SSAO, and `Mobile_Renderer.asset` has no features at all.
- **Change:**
  - Add a URP renderer feature that finds edges from depth and normals. Colour `#15110C`; 2 px at 1080p, scaled by screen height / 540. Depth threshold ≈0.1 m, normal threshold ≈0.4.
  - Exclude sprite characters (they have their own ink) and UI.
  - Mobile: 1 px. If the frame budget fails, turn it off on Mobile and record the measurement.
- **Follow-up:** see A8b (lower the tile-border opacity once this pass lands).

### A2. The night store is flat and looks almost like day
- **Major** · SCORE 9 · Environment Artist · Unity: yes
- **REASON:** Night is half of every run and the style guide's core mood. In `05_Night` the interior is about as bright as in `04_DayHud`.
- **Evidence:**
  - Sales-floor lights: 16 m spacing, `range = spacing*0.95` (15.2 m), `intensity = 18`, `shadows = None` (`S/Maps/MapGenerator.cs:453-456`). The pools overlap into an even wash.
  - Extra room lights: intensity 10, no shadows (`S/Gameplay/MapStoreBuilder.cs:73-75`).
- **Change:**
  - `range = spacing*0.7` (11.2 m), intensity 22, so dark gaps open between aisles. Target ≥4:1 brightness between pool centre and gap.
  - Soft shadows on the sales-floor lights on the PC tier only (`PC_RPAsset` already supports extra-light shadows at 2048).
  - The SSAO change in the same renderer asset belongs to T1 (see A2b).
- **A2b (in T1):** SSAO Intensity 0.4 → 0.9, Radius 0.3 → 0.5 (`PC_Renderer.asset`).

### A3. Shock effects blow out to white and lose their ink
- **Major** · SCORE 8.5 · Juice Artist · Unity: yes
- **REASON:** They are the brightest thing on screen and they look like a different game.
- **Evidence:**
  - `05c_FireAndShock`, `Final_2_FireAndShock`: the orbs are featureless white-green discs ≈120 px across.
  - The orb sprite has a radial halo plus a white core (`Tools/VfxArt/generate_vfx.py:291-317`).
  - Additive `_Intensity` 1.6 (`S/Gameplay/Vfx.cs:57`); 40 orbs/s with 0.1 s life, so ≈4 overlap at once (`Vfx.cs:200-206`). Bloom runs on top.
- **Change:**
  - Additive intensity 1.6 → 1.0.
  - Orb rate 40 → 20/s, size 0.75-0.95 → 0.55-0.70, orb halo opacity 0.5.
  - `ZAP_INK` stroke 4.6 → 6 (`generate_vfx.py:256`).
  - Add a non-additive `#0A3A1C` edge ring (2-frame flipbook, size 1.4 → 2.5) so the ink survives bloom.
  - Target: white core ≤15 % of the orb area.

### A4. The mist is cold and drowns the warm palette
- **Major** · SCORE 8.5 · Style Guide Generation Agent · Unity: yes
- **REASON:** `07_NightMist` reads as a blue haze, with only a hint of amber at the lamp. The style guide asks for warm sodium light in dark fog.
- **Evidence:**
  - `_Color (0.62, 0.68, 0.70)` = `#9EADB3`, `_LightGain 0.55` (`Sh/ClosingCrewMist.shader:15-16`).
  - The mist grade pulls the colour filter toward (0.86, 0.90, 0.92) (`S/Juice/PostFxProfileFactory.cs:162`).
- **Change:**
  - Mist colour `#8C8A80` (0.55, 0.54, 0.50).
  - `_LightGain` 0.55 → 0.9, so the lamps make amber halos.
  - Mist filter target (0.92, 0.90, 0.86).
  - Keep the 3 s fade-in and the 3.05 m soft reveal untouched.

### A5. Bug: every pistol, SMG, rifle, shotgun and rocket uses the shock rifle's green muzzle flash
- **Major** · SCORE 8 · Juice Artist · Unity: yes
- **REASON:** Wrong feedback on every non-shock shot fired.
- **Evidence:**
  - `S/Gameplay/Projectile.cs:106` calls `Vfx.MuzzleFlash(parent, origin)` for every style except Knife, Avocado, Arrow and Bolt.
  - `Vfx.MuzzleFlash` / `BuildMuzzleFlash` (`Vfx.cs:281-316`) always use `electric_orb` and a ShockGreen light.
- **Change:**
  - Pass the `ProjectileStyle` to `MuzzleFlash`.
  - New 2×2 `muzzle_warm` sheet in `generate_vfx.py`: an inked 4-point star with a `#FFF8E0` core, a `#FFA83A` ring and a `#15110C` edge. Size 0.6 (pellet 0.8, rocket 1.0), life 50 ms.
  - Light `#FFB050`, intensity 3, range 3, for 40 ms.
  - Keep green for Shock only.

### A6. The main-menu backdrop is blurry and ink-free, frames the tagline like a plate, and its neon sign reads as a minus button
- **Major** · SCORE 8 · Technical Artist · Unity: yes
- **REASON:** It is the first screen anyone sees and the weakest-styled art in the game.
- **Evidence:**
  - `01_MainMenu`: painted at 768×432 and stretched 2.5× with bilinear filtering (`S/UI/MenuBackdrop.cs:13, 40, 145`).
  - `Sample()` uses only flat fills, gaussian glows and fog (`MenuBackdrop.cs:63-141`).
  - The raised roof spans u 0.30-0.70 at v 0.41 (`:69`). That is x 576-1344, y 443: exactly behind the tagline at y 440 (`S/UI/GameHUD.cs:326`).
  - The neon sign is an empty red box with one bar (`MenuBackdrop.cs:88-95`).
  - Lamp heads are 0.012×0.005 bars (`:111`).
- **Change:**
  - Paint at 1920×1080, or 1280×720 with point filtering plus grain. It is a one-time paint at menu load.
  - 2-3 px `#15110C` ink edge on the roofline, lamp poles, sign box and car tops.
  - Diagonal hatch (6 px pitch, 25 % opacity) in the building shadow.
  - Move the roof step to v 0.47 (or widen it to u 0.22-0.78).
  - Write "Shop N Drop" into the sign with `UiSkin.TitleFont` in `#FF3A2A`, with a 2 px white-hot core.
  - Angled, ink-outlined lamp heads on 2 px `#0A0908` poles with a rim light.

### A7. Side-facing crew shrink to a sliver
- **Major** · SCORE 8 · Lead Artist · Unity: yes
- **REASON:** The player's own avatar looks thin and cheap in every night capture.
- **Evidence:**
  - Bob is a narrow strip in `05_Night`, `05c_FireAndShock` and `07_NightMist`.
  - The front torso is reused and squashed: `bodyX 0.62`, `shoulderX 0.2`, `hipX 0.35` (`S/Characters/CharacterLook.cs:262-264`). This also thins the side ink to ≈4.3 units and squeezes the hatching.
- **Change:**
  - Draw real `torso_m_side` / `torso_f_side` parts ≈70 units wide in `Tools/CharacterArt/generate_parts.py`, next to `torso()` (lines 98-133).
  - Then set `bodyX 1.0`, `shoulderX 0.45`, `hipX 0.5`.
  - Target: side view ≥75 % of front-view width.

### A8. The asphalt stain repeats on every 1 m cell
- **Major** · SCORE 7.5 · Environment Artist · Unity: yes (Gen to preview the tile)
- **REASON:** In `04c_CarLotDay` and `07_NightMist` the same lip-shaped stain and crack sit on every lot cell. It reads as wallpaper, not asphalt.
- **Evidence:** a single `asphalt` tile with a fixed `stain(103, 46, 50, …, 0.3)` and fixed cracks (`Tools/MapArt/generate_textures.py:217-226`).
- **Change:**
  - Add 2 clean variants (no stain, a different crack) and pick one per cell from a hash of the cell position, so the stain shows on ≤1 cell in 4.
  - Stain opacity 0.3 → 0.15.
  - Append the new tiles in `S/Maps/VoxelPalette.cs` and paint them in `S/Maps/MapGenerator.cs`.
  - Do the same check on the checker floor (`04b`).
- **A8b (waits on T1/A1):** once the ink-edge pass is verified, lower the tile-border opacity on large flat tiles (shelf tops, walls, floor) from 1.0/0.8 to ≈0.35 in `generate_textures.py`, so the object contours carry the weight.

### A9. Lamp heads never glow
- **Major** · SCORE 7.5 · Environment Artist · Unity: yes
- **REASON:** Light sources are the focal points of a Darkest Dungeon night, but here they are grey slabs (`06`, `07`) and pale cubes (`04`, `05`).
- **Evidence:**
  - The lit lamp material `LampOn` is unlit with `_BaseColor` white (`S/Editor/MapPipelineBuilder.cs:143, 160`), so it never goes above 1.0.
  - The bloom threshold is 1.0 (`PostFxProfileFactory.cs:75`).
  - Checkout lamps are lit-material voxel cubes (`S/Maps/MapProps.cs:30`).
- **Change:**
  - `LampOn` `_BaseColor` HDR (2.4, 1.7, 0.9), i.e. `#FFAD5C` × 2.4.
  - Add a `ClosingCrewGlow` quad on each checkout lamp at night: `_Color #FFB86B`, `_Intensity` 3, fading in over the existing 6 s lighting blend (`MapStoreBuilder.cs`).

### A10. Dark cars become black slabs
- **Major** · SCORE 7 · Environment Artist · Unity: yes
- **REASON:** In `04c` the vehicle behind Bob is a black mass with no form, and in `07` the dark box at the bottom has no read at all.
- **Evidence:**
  - `CarPaint` includes `#2E2E33` (`MapGenerator.cs:330-331`).
  - The baked ClassicSUV paint is black (`MapProps.cs:87`).
  - The warm grade and black crush (`lift -0.015`) merge them into the shadows.
- **Change:**
  - Raise the darkest paint to `#4A3F38`.
  - Lighten roof/top faces by +15 % in the car paint tiles.
  - Keep a chrome trim line as a highlight.
  - Target: ≥3 brightness steps per car.
  - Add HDR head and tail lights at night: head (2.5, 2.2, 1.6), tail (2.0, 0.3, 0.2).

### A11. Customers look like the human mob
- **Major** · SCORE 7 · Lead Artist · Unity: yes
- **REASON:** Telling customer from enemy is a gameplay read, and the shoppers wear muddy grey, navy, teal and maroon.
- **Evidence:**
  - `04b_Customers`: the grey-tee shopper reads as the Looter in `Enemy/Captures/EnemyLineup.png`.
  - The recolour computes `_Tint * saturate(lum*3.2)` (`Sh/ClosingCrewSpriteRecolor.shader:12, 56-57`). On ≈0.15-luminance base cloth that gives ≈48 % of the tint.
  - Two `CleanShirts` (salmon, pink) darken toward crew red (`S/Actors/Customer.cs:219-224`).
- **Change:**
  - Shader: `clean = _Tint * lerp(0.7, 1.0, saturate(lum*_Gain))`.
  - Replace the 8 shirts with `#C9B98A #D9C27A #A8B07A #7FA3A8 #9C8FB0 #E6DCC6 #8FB0C8 #B8A07A`, all ≥40° of hue from `#8A1A14`.
  - A shopping basket or cart always visible stays the secondary cue.

### A12. Melee, bullet, arrow and knife hits have no impact effect, and only the victim gets hit-stop
- **Major** · SCORE 7 · Juice Artist · Unity: yes
- **REASON:** Combat feels soft, and the ScreenShake comment promises "0.15 a melee hit" (`S/Juice/ScreenShake.cs:55`) that nothing calls.
- **Evidence:**
  - The melee path (`S/Actors/CrewMember.cs:399-422`) only plays a swing sound and calls `ReceiveHit`.
  - Only Shock calls `ShockImpact` (`Projectile.cs:176`).
  - Hit-stop is 50 ms, on the victim's Animator only (`S/Characters/CharacterRig.cs:38, 257`).
- **Change:**
  - Add a pooled `Vfx.HitSpark(parent, at, warm)`: 8 inked sparks (`#FFE27A → #C8361A`), speed 3-5, life 120-200 ms, plus one 60 ms star flash at size 0.5.
  - Call it on melee hits (with `ScreenShake.Add(0.12f)` and attacker hit-stop 40 ms; 70 ms on kills) and on bullet, arrow and knife hits.
  - Keep hit-stop per-Animator (never `Time.timeScale`): that is LAN- and WebGL-safe.

### A13. Airbrushed radial halos behind every enemy and boss
- **Major** · SCORE 7 · Enemy Generation Agent · Unity: Gen + yes
- **REASON:** These are soft gradients, which is the opposite of hard-edged ink. In `BossLineup` and `EnemyLineup` every figure sits in a coloured fog.
- **Evidence:**
  - The "Backlight" (`S/Enemies/EnemyLook.cs:628-640`), with alphas from `Aura()` (`:828-843`): zombie 0.16, alien 0.18, demon 0.26.
  - Boss version: `EnemyLook.Boss.cs:511-520`.
  - Aura sprite: `Tools/EnemyArt/generate_enemy_parts.py:944`.
- **Change:**
  - Replace the halo with a hard ink-edged ground shadow (ellipse 1.1 × 0.35 units, `#15110C` at 0.6) plus a 2 px per-type hue rim inside the ink contour.
  - If separation on the dark lot suffers, keep the halo at ≤0.08 alpha with a hard 2-step falloff instead of a gaussian.
  - Keep the original Titan Lizard design untouched apart from the halo.

### A14. The dial's "DAY 1/10" overlaps the inner gold ring and the moon
- **Major** · SCORE 6.5 · UI/UX Designer · Unity: yes
- **REASON:** It sits at the top-centre of every gameplay frame (`04`, `05*`, `07`, `08`).
- **Evidence:** drawn at `dial.y+116`, 120×22 (`S/UI/GameHUD.cs:1139`), while the face disc ends at ≈y 152.
- **Change:** draw it under the dial at y 190 (15 px caps), or inside the face above the time as in the mockup ("DAY 1" over "1:49"). Move the mutator line (`:1140`) down by the same amount.

### A15. Off-screen arrows clutter the top edge and cross the panels
- **Major** · SCORE 6.5 · UI/UX Designer · Unity: yes
- **REASON:** `07_NightMist` has 15+ overlapping white and red arrows along the top, and some cross the checklist frame.
- **Evidence:** `EdgeArrowIfOffscreen` (`GameHUD.cs:205-219`), inset 34.
- **Change:**
  - Merge arrows within 40 px into one arrow with a count badge (14 px+).
  - Clamp arrows out of the HUD panel rects (`blockers`).
  - Ink-outline them (2 px `#15110C`) so the white ones stop reading as cursors.

### A16. Buttons have no pressed or focus state and no easing; menu studs collide; QUIT looks like the primary button
- **Major** · SCORE 6.5 · UI/UX Designer · Unity: yes
- **REASON:** UI feel, and gamepad players can't see which button is focused.
- **Evidence:**
  - `UiSkin.Button` (`S/UI/UiSkin.cs:785-814`) has hover and selected only, switching in one frame (`:799-801`).
  - The main menu never passes `selected`.
  - Buttons are 520×64 on a 76 px step, a 12 px gap (`GameHUD.cs:318, 328`), against 15 px studs (`UiSkin.cs:806`). `01_MainMenu` shows double diamonds between every pair.
  - SINGLEPLAYER is Red `#54140E`/`#DB5C3D` and QUIT is Blood `#3D0808`/`#C7241F` (`UiSkin.cs:50-52, 64-66`).
- **Change:**
  - Ease hover over 120 ms (`Mathf.MoveTowards(h, target, dt/0.12f)`).
  - Pressed: body ×0.8, contents +2 px down, rule `#F2CC7A`.
  - Focus: hover plus a 2 px `#F2CC7A` outer ring, driven by gamepad and keyboard.
  - Step 76 → 86 (or 10 px studs on stacked buttons).
  - QUIT in Grey, 48 px tall, with a 24 px gap above it. Red stays the primary action only.

### A17. The team-huddle panel covers the player's head and is mostly empty
- **Major** · SCORE 6 · UI/UX Designer · Unity: yes
- **REASON:** It shows at the start of every day, and the crew member stands under the panel (`03_Huddle`: only the torso is visible).
- **Evidence:** a 1040×320 panel at the top, with ≈60 % empty space for 1 player (`GameHUD.cs`, huddle draw).
- **Change:**
  - Size the panel to its rows (`header 130 + 44 × players`).
  - Or keep a 4-slot roster laid out horizontally as player cards (portrait plus input icon, empty slots dimmed "Press A to join").
  - Keep the panel bottom ≥80 px above the camera's player anchor.

### A18. Character and enemy hatching and contour are too fine to show at play zoom
- **Major** · SCORE 6 · Lead Artist (shared renderer; enemies, VFX inherit) · Unity: Gen + yes
- **REASON:** At ortho 5.5-7, hatching reads as grey shading and the contour as a hairline (`GameplayZoom_Ortho12`, `04b_Customers`).
- **Evidence:**
  - Hatch spacing 4.5, width 1.1, opacity 0.55 (`Tools/CharacterArt/generate_parts.py:567-568`).
  - Slab opacity 0.38-0.45 (`slab()`, `:34`).
  - Stroke `SW=7` (`:22`).
  - `generate_enemy_parts.py:28-31` and `generate_vfx.py:38` import these from `generate_parts`.
- **Change:**
  - Hatch spacing 9, width 2.4, opacity 0.7. Slab opacity 0.5.
  - Add a silhouette-only outer stroke of 12 units in `render()` (`:578`); inner lines stay 7.
  - This is a shared-renderer change: Enemy and VFX sheets must be re-rendered after it (see T4, T6).

### A19. Corpses pop out after 5 s with no fade, and enemy deaths leave no puff
- **Major** · SCORE 6 · Juice Artist · Unity: yes
- **REASON:** Every kill ends with a visual hiccup.
- **Evidence:**
  - `despawnDelay = 5f` → `Destroy` (`S/Enemies/EnemyController.cs:136, 292`).
  - `OnDied` (`:617-628`) only sets state and plays a bark.
- **Change:**
  - After 4 s, fade alpha to 0 over 600 ms. Leave an ink splat decal: `#3E0806`, or `#2A3A1C` for zombies.
  - On death, play 3× pooled `FlamePuff.Smoke` (size 0.15 → 0.45, life 0.6 s) plus a 0.3 s ink ring. The pool cap stays 64.
  - Despawn is driven per client on LAN, so check the fade is client-side only.

### A20. All human, zombie, alien and demon deaths share one 0.7 s fall
- **Major** · SCORE 5.5 · Enemy Generation Agent · Unity: yes
- **REASON:** Families don't feel different when they die.
- **Evidence:** `S/Editor/EnemyPipelineBuilder.cs:295-296, 307-318` (Zombie sheet, last row).
- **Change:**
  - Aliens collapse into ash (≈500 ms).
  - Robots spark and fold (≈600 ms; the sparks come from Juice's `HitSpark`, called by name).
  - Demons burn to embers (≈500 ms).
  - Humans and zombies keep the fall but add a 2-frame knee buckle.

### A21. The freight truck is built from untextured primitives, and the parked box truck is coarse
- **Major** · SCORE 5.5 · Environment Artist · Unity: yes
- **REASON:** Off-style geometry on a recurring event (the delivery), with an off-palette cab.
- **Evidence:**
  - `S/Gameplay/Truck.cs:25-34`: cubes and cylinders, trailer (0.75, 0.75, 0.78), cab `Art.DeepBlue #141F4D`.
  - The `BoxTruck` prop uses 0.25 m voxels and black-slab wheels (`MapProps.cs:79-82`).
  - No capture shows either one (see Capture gaps).
- **Change:**
  - Rebuild `BoxTruck` at 0.1 m voxels with `Wheels()` (`MapProps.cs:152`), a `SignRed` cab and a `PlasticWhite` box.
  - Make `Truck.Spawn` reuse that model.
  - HDR headlights (2.5, 2.2, 1.6).

### A22. The roster screen doesn't match the menu style
- **Minor** · SCORE 5 · UI/UX Designer · Unity: yes
- **REASON:** `02_Roster` has untracked bold labels, its own palette, and an empty flat left third.
- **Evidence:** `S/UI/RosterScreen.cs:20-23, 120` (Gold `#C9A359`, PROCEED `#8A1A14`); hover tint `(1.15,1.1,1)` (`:226, 354`) can't brighten past white.
- **Change:**
  - Use the `UiSkin` colours. Upper-case labels with 0.13 tracking via `UiSkin.ApplyTo` (`UiSkin.cs:921-957`).
  - PROCEED body `#54140E` with rule `#DB5C3D`.
  - Draw `MenuBackdrop` behind it at a 60 % veil.
  - Hover via a sprite swap or a `(1, 0.85, 0.6)` tint on a grey-based sprite.

### A23. Weapon ink is thinner than body ink
- **Minor** · SCORE 5 · Item Generation Agent · Unity: Gen
- **REASON:** In `Gear_Katana`, the blade outline is ≈⅓ the weight of the arm's.
- **Evidence:**
  - Blade sw 5.5, tsuba 5, tsuka 4.5 (`Tools/ItemArt/item_parts_weapons.py:310-315`).
  - Guns 2.5-4.5 (pistol `:107-113`, scoped rifle `:146-156`).
  - Body SW 7 (`generate_item_parts.py:36`).
- **Change:** outer silhouette stroke 7 on every `gear_*` part; 2.5-4 only for interior lines.

### A24. Loot is hard to read at play zoom; the rings dominate
- **Minor** · SCORE 5 · Item Generation Agent · Unity: yes
- **REASON:** In `GameZoom_LootOnLot_Ortho12`, bottles, cans and short melee weapons turn into blobs.
- **Evidence:** `world_scale` in `item()` (`generate_item_parts.py:119`); ring alpha 0.6 and pulse (`S/Items/ItemVisual.cs:54-55`).
- **Change:**
  - World scale ≥1.4× for items under 0.3 units.
  - Ring alpha 0.6 → 0.4.
  - 2 px `#E8D8B0` rim on the world sprite only.
  - Rule: no item's long side under 28 px at ortho 12.

### A25. Held weapons float beside the fist
- **Minor** · SCORE 4.5 · Item Generation Agent · Unity: yes
- **REASON:** The grip sits next to the hand in `Gear_ShockRifle`, `Gear_Flamethrower`, `Gear_Morningstar` and `Gear_Katana`.
- **Evidence:** `GEAR_OFFSET` (`generate_item_parts.py:187`).
- **Change:** align each grip origin to the hand joint per item, and draw a 4-6 px finger overlap on a front layer. If `S/Characters/CrewBody.cs` needs a sorting change, hand it to the Studio Director as a one-line follow-up rather than editing it.

### A26. The alien gear teal doesn't match its own bolt
- **Minor** · SCORE 4 · Item Generation Agent · Unity: Gen
- **REASON:** Cold accents beyond the single alien green.
- **Evidence:** Shock Rifle `#33E699` / `#D8FFF0` (`generate_item_parts.py:530-549`); Alien Plating `#4CCCB2` (`:591`); scope lens `#7AC8E8` (`item_parts_weapons.py:155`); pilot light `#6AB8FF` (`:180`).
- **Change:** TEAL → `#3CFF7A` / `#12B84A`; lens → `#C8A86A` (a brass glint); pilot light → `#FFD23A`.

### A27. Steel weapons and armor read cold blue-grey
- **Minor** · SCORE 4 · Item Generation Agent · Unity: Gen
- **Evidence:** Katana `#CCD1E0`; `Gear_FullPlate`; rim 3 units (`item_parts_weapons.py:58`).
- **Change:** steel `#B8B4A8`, shadow slabs `#5A5048`, warm rim 4 units in `#E07A4A`.

### A28. Boss danger zones are flat colour blocks with no ink
- **Minor** · SCORE 4.5 · Enemy Generation Agent · Unity: yes
- **REASON:** In `Boss_GameplayZoom_Ortho12`, red-shirted crew standing inside a zone lose contrast.
- **Evidence:** zone `#730A08` and fill `#FF3814`, unlit (`S/Actors/Enemy.Boss.cs:380-400`).
- **Change:**
  - A 0.12-unit `#15110C` rim ring.
  - A diagonal hatch on the fill at alpha 0.55.
  - Draw it below the character sorting layer.

### A29. The red hit flash is invisible on red enemies
- **Minor** · SCORE 4.5 · Juice Artist · Unity: yes
- **Evidence:** 180 ms total: white for 40 %, then `HitTint (1, 0.25, 0.18)` (`CharacterRig.cs:35-40, 169-188`; `EnemyController.cs:116, 601-615`).
- **Change:** white for 66 ms (2 frames), then cream `#FFE6C0`. Hit-stop 50 ms for light hits, 80 ms for heavy hits.

### A30. Explosion shake is too weak
- **Minor** · SCORE 4 · Juice Artist · Unity: yes
- **Evidence:** rocket trauma 0.5 (`Projectile.cs:154`) gives ≈0.09 units of movement, below the "1 for an explosion" guidance (`ScreenShake.cs:55`).
- **Change:** rocket 0.8 (≈0.22 units), avocado 0.25. Keep MaxOffset 0.35.

### A31. The flamethrower stream is thin and its flame cards aren't pooled
- **Minor** · SCORE 4 · Juice Artist · Unity: yes
- **Evidence:** 3 puffs per shot, end size 0.7, life 0.35 s, a new GameObject per puff (`S/Gameplay/FlamePuff.cs:40-50`).
- **Change:** 4 puffs, end size 0.9, life 0.4 s; pool the flame cards like the smoke cards.

### A32. The event ribbon becomes a cramped 3-line stack
- **Minor** · SCORE 4.5 · UI/UX Designer · Unity: yes
- **Evidence:** fixed at 460×100; rows shrink to `rh*0.78` with a 12 px minimum (`GameHUD.cs:1146-1152`). The three lines nearly touch the edges in `07`.
- **Change:** height `40 + 30*rows`, minimum font 18 px.
- **Studio Director decision:** mockup 02 shows one ribbon per event side by side, while rule 28 says one teal ribbon (see the Questions section).

### A33. Checklist detail text renders at about 12 px
- **Minor** · SCORE 4 · UI/UX Designer · Unity: yes
- **Evidence:** "0 boxes, 0 cardboard" in `04_DayHud`; the detail column is 124 px (`GameHUD.cs:1241`); the `Text` minimum is 9 px (`UiSkin.cs:636`).
- **Change:** `minSize: 14` plus ellipsis; panel 470 → 520 px, detail column 170 px.

### A34. Frames are too thin on the bright day floor
- **Minor** · SCORE 4 · UI/UX Designer · Unity: yes
- **Evidence:** a 2 px gold rule with no outer ink line (`UiSkin.cs:159-179`). In `04_DayHud` the panel edges read as thin brass wire.
- **Change:** 1 px ink outside, then a 3 px rule `#8A6A3A`, a 1 px ink line, and a 1 px inner rule at 6 px. MenuBorder 9 → 11. Keep `#BD9452` for highlights only.

### A35. HUD value colours carry no meaning
- **Minor** · SCORE 3.5 · UI/UX Designer · Unity: yes
- **Evidence:** sales are always MoneyGreen `#8CCC61` (`GameHUD.cs:1111`); the store bar is always HpRed (`:1118`).
- **Change:**
  - Sales in bone until the goal is met, then green.
  - Store bar `#7FA048` above 60 %, gold from 30-60 %, red below 30 %.

### A36. Interaction prompts are bare floating text
- **Minor** · SCORE 3.5 · UI/UX Designer · Unity: yes
- **Evidence:** "Stray cart [E]", "Register" at 18 px with a shadow (`GameHUD.cs:278-287`).
- **Change:** a 34 px HudPanel plate with a 22×22 `#BD9452` key cap and an ink letter, as in the mockup's "E | Stock Shelf".

### A37. The flavour line fades to nothing every 7 s
- **Minor** · SCORE 3 · UI/UX Designer · Unity: yes
- **Evidence:** `GameHUD.cs:1374-1378`; barely readable in `08`.
- **Change:** crossfade between two lines, holding ≥0.35 alpha, over a 60 % ink backing.

### A38. The Game Over headline has low contrast, and the crew sprite shows through it
- **Minor** · SCORE 3.5 · UI/UX Designer · Unity: yes
- **Evidence:** `09_GameOver`: dark-red "GAME OVER" on a red veil `(0.1, 0, 0, 0.78)` (`GameHUD.cs:900, 910`), with Bob visible between the words.
- **Change:** headline `#C8221A` with a 3 px ink outline; veil `#0E0606` at 0.82.

### A39. Hotbar key letters are about 12 px, and toasts are pure white
- **Minor** · SCORE 3 · UI/UX Designer · Unity: yes
- **Evidence:** `GameHUD.cs:1276, 1402, 1415`.
- **Change:** 18 px letters in a 24×24 box. Bone `#E8DBBD` toasts (white was a Studio Director decision; see the Questions section).

### A40. Logo drips read as a picket fence, and the red glow flattens the sign edge
- **Minor** · SCORE 3.5 · Technical Artist · Unity: Gen (needs Edge on Windows to render)
- **REASON:** Under "Closing", the short drips are equal. Cream bulbs land on red drip roots.
- **Evidence:**
  - Name drips are 18-34 px wide every 64-154 px, and 85 % of them are drawn (`Tools/UiArt/generate_title_logo.py:152-160`).
  - Name and sign drips are spaced independently (`:111`).
  - The glow alpha is 0.18 (`GameHUD.cs:323`).
- **Change** (parameters only; **keep the single merged alpha mask**):
  - Spacing `90 + rnd()*120`; lengths 50 % short (40-90 px) and 25 % long (180-280 px).
  - Sign drips ≥30 px from any name-drip x.
  - Ask UI/UX (T7) to drop the glow alpha to 0.10 in `GameHUD.cs`.
  - The Edge path is hard-coded for Windows (`generate_title_logo.py:27`).

### A41. The film grain is invisible
- **Minor** · SCORE 3 · Style Guide Generation Agent · Unity: yes
- **Evidence:** intensity 0.18 / 0.26 / 0.28, response 0.75 (`PostFxProfileFactory.cs:93-95, 138, 146, 154`).
- **Change:** 0.25 / 0.32 / 0.34, response 0.6.

### A42. The Mobile tier has no post-processing tuning of its own
- **Minor** (perf gate) · SCORE 3 · Style Guide Generation Agent · Unity: yes
- **Evidence:** Android, iPhone and WebGL default to `Mobile` (`ProjectSettings/QualitySettings.asset`). `PostFx.ApplyEnabled` (`S/Juice/PostFx.cs:143-156`) always uses SMAA plus dual-filter half-resolution bloom with 4 passes.
- **Change:**
  - When `QualitySettings.GetQualityLevel() == 0`: quarter-resolution bloom with 3 passes, FXAA, grade and vignette kept.
  - Blob-shadow `_Strength` 0.6 → 0.75 (`Sh/ClosingCrewBlobShadow.shader:8`) to stand in for SSAO.

### A43. Crew idle is nearly static
- **Minor** · SCORE 3 · Lead Artist · Unity: yes
- **Evidence:** idle bob −0.008 units, 1.2° sway over 2 s (`EnemyPipelineBuilder.cs:323-328`; the crew equivalent is in `S/Editor/CharacterPipelineBuilder.cs`).
- **Change** (crew clip only): bob 0.025, torso 3°, loop 1.6 s, breathing scale 1.03.

### A44. Every customer has the same build
- **Minor** · SCORE 3 · Lead Artist · Unity: yes
- **Evidence:** `FriendlyLook` varies male/female only (`Customer.cs:300-326`).
- **Change:** per customer, height ×0.92-1.08 and width ×0.90-1.15, seeded so LAN clients match.

### A45. Crew are only told apart by their heads, and the red shirt merges with the red neon
- **Minor** · SCORE 3 · Lead Artist · Unity: yes
- **Evidence:** `CharacterLineup`; `05b_StoreFrontNight`.
- **Change:**
  - A per-player ring under the feet: 0.6 units across, 60 % alpha, matching the HUD swatch. New component, attached from `CharacterLook.cs`; it must replicate the player index on LAN.
  - Warm rim `#E07A4A` fully opaque and 5 units wide (`generate_parts.py:112`).

### A46. Saturated purple and cyan enemy glows stray from the warm palette
- **Minor** · SCORE 2.5 · Enemy Generation Agent · Unity: Gen
- **Evidence:** worm and tentacle-beast glow (0.75, 0.45, 0.95); alien cyan.
- **Change:** −30 % saturation (worm purple → `#6E4A6A`). Small cold accents are OK on aliens.

### A47. VFX lights and particle counts don't scale down on Mobile
- **Minor** (perf gate) · SCORE 2.5 · Juice Artist · Unity: yes
- **Evidence:** every shock bolt adds a range-4.5 point light (`Vfx.cs:220-228`), while Mobile has `pixelLightCount: 2` (`QualitySettings.asset:11`). Nothing scales by quality level.
- **Change:** on Mobile, skip the bolt light (keep the 70 ms muzzle light), trail rate 70 → 35, fire `maxParticles` 40 → 20.

**Count:** 21 Major, 26 Minor. All of them are needed to reach the 10/10 bars above.

---

## 3. Proposed tickets (8, one owner each, no shared files)

All file paths are relative to `trunk/`. Each ticket may touch only the files it lists. Generated outputs (PNG atlases, `.meta`, prefabs) count as belonging to the ticket that owns the generator. Every ticket ends with the Studio Director re-capturing its shots for the evaluation.

| Ticket | Owner | Findings | Files it may touch | Waits for |
|---|---|---|---|---|
| **T1: Ink-edge pass, mist, grade and Mobile post-processing** | Style Guide Generation Agent | A1, A2b, A4, A41, A42 | new `S/Rendering/InkEdgeFeature.cs`, new `Sh/ClosingCrewInkEdge.shader`, `Assets/Settings/PC_Renderer.asset`, `Assets/Settings/Mobile_Renderer.asset`, `Assets/Settings/PC_RPAsset.asset`, `Assets/Settings/Mobile_RPAsset.asset`, `Sh/ClosingCrewMist.shader`, `Sh/ClosingCrewBlobShadow.shader`, `S/Juice/PostFx.cs`, `S/Juice/PostFxProfileFactory.cs` | none |
| **T2: Map lighting, floor variety, lamps, vehicles and truck** | Environment Artist | A2, A8 (A8b after T1), A9, A10, A21 | `S/Maps/MapGenerator.cs`, `S/Maps/MapProps.cs`, `S/Maps/VoxelPalette.cs`, `S/Gameplay/MapStoreBuilder.cs`, `S/Gameplay/LotPropModels.cs`, `S/Gameplay/Truck.cs`, `S/Editor/MapPipelineBuilder.cs`, `Tools/MapArt/*` | A8b only: wait for T1 (A1 verified in Unity) |
| **T3: Crew and customer art** | Lead Artist | A7, A11, A18, A43, A44, A45 | `Tools/CharacterArt/*`, `S/Characters/CharacterLook.cs`, new `S/Characters/CrewFootRing.cs`, `S/Actors/Customer.cs`, `Sh/ClosingCrewSpriteRecolor.shader`, `S/Editor/CharacterPipelineBuilder.cs` | none (land A18 first; T4 and T6 re-render after it) |
| **T4: Enemy and boss art and deaths** | Enemy Generation Agent | A13, A20, A28, A46 | `Tools/EnemyArt/*`, `S/Enemies/EnemyLook.cs`, `S/Enemies/EnemyLook.Boss.cs`, `S/Editor/EnemyPipelineBuilder.cs`, `S/Actors/Enemy.Boss.cs` | Final re-render after T3's A18 renderer change (edits can start at once) |
| **T5: Items, weapons and armor** | Item Generation Agent | A23, A24, A25, A26, A27 | `Tools/ItemArt/*`, `S/Items/ItemVisual.cs` | none |
| **T6: Hit feedback, muzzle flashes, shock, deaths and Mobile VFX** | Juice Artist | A3, A5, A12, A19, A29, A30, A31, A47 | `Tools/VfxArt/*`, `S/Gameplay/Vfx.cs`, `S/Gameplay/Projectile.cs`, `S/Gameplay/FlamePuff.cs`, `S/Gameplay/Health.cs`, `S/Actors/CrewMember.cs`, `S/Characters/CharacterRig.cs`, `S/Enemies/EnemyController.cs`, `S/Juice/ScreenShake.cs` | Final VFX sheet re-render after T3's A18 (`generate_vfx.py` imports `generate_parts`) |
| **T7: HUD, buttons, panels, huddle, roster and Game Over** | UI/UX Designer | A14, A15, A16, A17, A22, A32 to A39, plus the logo-glow alpha from A40 | `S/UI/UiSkin.cs`, `S/UI/GameHUD.cs`, `S/UI/RosterScreen.cs` | none |
| **T8: Main-menu backdrop and title logo** | Technical Artist | A6, A40 (generator part) | `S/UI/MenuBackdrop.cs`, `Tools/UiArt/generate_title_logo.py`, `Assets/ClosingCrew/Art/UI/Resources/UiArt/TitleLogo.png` | none |

**Notes on the split**
- **No file is listed twice.** Hand-offs between tickets that would otherwise share a file:
  - `EnemyController.cs` (corpse fade, hit flash, death puff) goes to the Juice Artist, so T4 changes only the clips and looks.
  - A20's robot sparks call T6's `Vfx.HitSpark` by name. If T6 hasn't landed yet, T4 ships without the sparks.
  - The logo glow line lives in `GameHUD.cs`, so it belongs to T7.
  - `CrewBody.cs` is held back: if A25 needs it, raise a one-line Studio Director follow-up.
- **Mobile budget.** T1 and T6 must each report average and 1 % low frame rates for a night with mist, before and after, on the Mobile quality level. The Studio Director measures (WebGL build plus one Android device if available). An effect that breaks Mobile is turned off on that tier, not shipped.
- **Kept decisions:** the 3D voxel u-boat carts (`LotPropModels.cs` cart code is not touched by T2), the melting Americana title logo with its single merged alpha mask, the original Titan Lizard design, and the WebGL/mobile budget.
- **LAN.** A19 (corpse fade), A44 (customer size seed) and A45 (player ring index) must look the same on every client. Each owner should say in their hand-off how this is replicated or seeded.

---

## 4. Capture gaps: shots requested from the Studio Director

I could not judge the following because no current capture shows them. **Studio Director, please add these to the next capture run** (names suggested so the evaluation can compare them pair by pair):

1. `10_VehiclesCloseDay.png` / `10b_VehiclesCloseNight.png`: lot cars at ortho 5.5, by day and at night, with head and tail lights.
2. `11_DeliveryTruck.png`: the freight truck arriving (`Truck.cs`) and the parked `BoxTruck`.
3. `12_BackRoom.png`, `12b_BreakRoom.png`, `12c_Bathrooms.png`: the back rooms by day and at night. `Map/Captures/Store_BackRooms.png` predates the style pass.
4. `13_UBoatCarts.png`: the 3D voxel u-boat carts on the lot and in the corral, by day and at night.
5. `14_EnemiesInPlay.png` / `14b_EnemiesInMist.png`: ≥10 regular enemies of ≥3 types on the lit lot at ortho 5.5, and inside the mist. Every current night capture shows enemies only as edge arrows.
6. `15_BossInPlay.png`: one boss and its danger zone in real night lighting with a crew member inside.
7. `16_MeleeHit.png`, `16b_GunfireMuzzle.png`, `16c_EnemyDeath.png`: mid-action frames, plus a short clip or contact sheet for timing (hit flash, hit-stop, shake, death).
8. `17_LootAndHeldWeapons.png`: loot on the floor and a crew member holding a melee weapon and a gun at ortho 5.5.
9. `18_ButtonStates.png`: one main-menu button each in normal, hover, pressed and gamepad-focused state. Same for the roster.
10. `19_CharacterEditor.png`, `19b_Pause.png`, `19c_Options.png`, `19d_HowToPlay.png`, `19e_Lobby.png`, `19f_Victory.png`.
11. `20_FourPlayerHuddle.png` / `20b_FourPlayerNight.png`: 4 crew, with LAN on a second PC if possible, to check that replicated visuals (corpse fade, player rings, customer looks) match.
12. `21_Mobile_NightMist.png`: the Mobile quality level (WebGL), with the `-ccStylePerf` table.
13. A **recapture of `Character/Captures/Game_Crew.png`.** It shows the crew as a solid white silhouette and still has chromatic aberration, so it is out of date. If the white silhouette still appears in a fresh capture, the hit flash is stuck on (`CharacterRig.cs:169-188`) and that becomes a Major defect for T6.
14. **Native-size title logo** (1800×800): `01_MainMenu` shows it at half size, so fine drip joins can't be checked.

---

## 5. Questions for the Studio Director (design calls, not blockers)

- **Event ribbon (A32):** keep one teal ribbon that grows with the number of events (rule 28), or one coloured ribbon per event side by side (mockup 02)? T7 implements the growing teal ribbon until you decide.
- **Toast colour (A39):** white toasts were your earlier call. Switch to bone `#E8DBBD` to match the palette?
- **Ink-edge on Mobile (A1):** if 1 px edges cost more than the Mobile budget allows, is "off on Mobile" acceptable?

---

## 6. Evaluation plan for this pass

After each generation ticket lands and the Studio Director re-captures, this agent re-scores every area against the 10/10 bars in section 1. Each re-score reports:
- pass/fail per finding A1-A47, with a SCORE and a REASON
- new defects, each with a severity, evidence, a SCORE and a REASON
- Mobile frame-time numbers, before and after

The loop (generate → evaluate → revise) continues until every area scores 10/10, or until the remaining gap is a decision for the Studio Director.
