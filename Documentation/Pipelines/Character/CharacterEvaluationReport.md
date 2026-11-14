# Character Evaluation Report

**Pipeline:** Character Generator Pipeline · **Evaluator:** Character Evaluator Agent (QA) · **Date:** 2026-11-08
**Build evaluated:** the state of `trunk/` at 12:24 CST. The Character Generation Agent was still changing files while this evaluation ran. It fixed female foot placement, enlarged the editor button previews and added a feet test between 12:19 and 12:24. Every finding below was checked against that later state. Earlier observations that the later changes fixed are listed in section 6.

---

## 1. Summary verdict

**Not approved for human review yet: 2 open Major defects. No Critical defects.**

The build works. The 5 prefabs are named and placed correctly, rigged and animated. All 7 agency inputs map to the documented keys and drive the right Animator states, and the CharacterEditor covers every element with preview buttons and a locked uniform. **19/19 PlayMode tests pass.** Every element option in the pipeline document is present in the enums, palettes and sprites.

The two Major defects are about **how the characters will look in the real game**, not about what the tests check:
1. **D1:** The art is authored at 400 PPU with mipmaps off, but the game camera is about 9× farther out than the source resolution. Eye colour, stubble and most facial-hair styles shrink to 1–2 px in play, and the thin ink lines will alias and shimmer. The review scene uses orthographic size 5.5, while the game camera uses 12, so the human review would not catch this.
2. **D2:** The Push state loops the walk cycle even when the cart is not moving, and the Walk cycle does not follow speed. Feet slide during attack, push and analog movement, and pushing a stationary cart looks like moonwalking.

Most remaining issues are Minor polish: hit feedback that is never wired, animation clips that outlast their gameplay lock windows, tab-label contrast and preview clipping in the editor, and a few edge cases in the zone and editor code.

---

## 2. Requirements table

| # | Requirement (pipeline doc) | Result | Evidence |
|---|---|---|---|
| R1 | 5 crew member sprites in the Closing Crew art style (DD direction: heavy jagged ink, flat colour, hatched slabs, dark palette) | **Partial** | `CharacterLineup.png`: ink outlines, flat blocks and 35° hatch slabs are present (`Tools/CharacterArt/generate_parts.py:22-41`, `:362`). The style holds at review zoom but breaks down at gameplay zoom (D1). The bodies are thin and stiff, and every face has the same expression (S-A2). |
| R2 | Gender: male taller / female shorter | **Pass** | `CharacterPartLibrary.asset` body layouts (male Hips 0.98, female 0.90, limbScale 0.915). Test `Female_IsShorterThanMale`; feet are now grounded (`Feet_StandOnTheGround_ForBothBodyTypes`, `CharacterLineup.png` 12:23). |
| R3 | Eye colour ×5 (blue, brown, hazel, green, grey) | **Pass** (readability: see D1) | `CharacterAppearance.cs:7`, `CharacterPartLibrary.cs:43-46`; `CharacterEditor_EyeColor.png`. Hazel `#8a6a2a` reads as yellow/amber in captures (S-A4). |
| R4 | Skin colour ×7 | **Pass** | `CharacterAppearance.cs:8`, `CharacterPartLibrary.cs:47-50` (7 entries, test asserts count). |
| R5 | Hair style ×8 | **Pass** | `CharacterAppearance.cs:9`, `CharacterPartLibrary.cs:91-111`, `CharacterEditor_HairStyle.png`. Cornrows read as a dotted cap and receding reads as bald at small sizes (S-A3). |
| R6 | Hair colour ×13 | **Pass** | `CharacterPartLibrary.cs:51-55` (13 entries), `CharacterEditor_HairColor.png`. |
| R7 | Facial hair ×10 | **Pass** | `CharacterAppearance.cs:11`, `CharacterPartLibrary.cs:113-128`, `CharacterEditor_FacialHair.png` (all 10 now distinguishable at button size). |
| R8 | Uniform always red short-sleeved shirt + khaki pants | **Pass** | Fixed colours in `generate_parts.py:25`. Torso, sleeve and leg slots use `Tint.None` (`CharacterLook.cs` Slots), so the editor and appearance code cannot change them. The test `Uniform_IsFixed_RedShirtAndKhakis` only checks sprite names and that the tint is white, not the pixel colour (see T-gaps). The captures confirm red and khaki. |
| R9 | Components to animate and rig the sprite | **Pass** | Prefab: CharacterController, Health, CrewMemberInput. The `Visual` child has CharacterRig (17 bones, 26 part renderers), Animator + `CrewMember.controller`, SortingGroup and CharacterBillboard (`FivePrefabs_AreRiggedAndAnimated`). |
| R10 | Prefab naming "Character"+X | **Pass** | `Assets/Prefabs/Characters/Character1..5.prefab`. |
| R11 | Sprite animations + CrewMemberInput.cs from crew agency | **Pass** | 8 clips in `Art/Characters/Animations/` (Idle, Walk, Attack, Dodge, Action, Pickup, UseItem, Push); `CrewMemberInput.cs`. |
| R11a | Idle (no input) | **Pass** | `Idle_WithNoInput`; `AnimationSheet_*` row 1. |
| R11b | 8-axis movement (WASD) | **Pass** (feel: D2, S-G1) | WASD/arrows in `PlayerInputSource.cs:37-42`, camera-relative `CrewMemberInput.cs:212-219`; `Moves_InAllEightDirections` (angle < 8°). The sprite only mirrors left/right, so walking "up" still shows the face (S-G1). |
| R11c | Attack (left click) | **Pass** | `PlayerInputSource.cs:59` (LMB, also J); hit at 0.15 s in a cone (`CrewMemberInput.cs:269-290`); `Attack_SwingsAndDamagesEnemyInFront`. |
| R11d | Dodge (spacebar) | **Pass** | `PlayerInputSource.cs:70`; 0.3 s dash ×3 speed with i-frames (`CrewMemberInput.cs:246-255`); `Dodge_DashesFastAndIsInvulnerable`. |
| R11e | Action (proximity trigger) | **Pass** | `CharacterActionZone.cs` trigger + `CrewMemberInput.cs:180-191`; `Action_IsProximityTriggered`, `Action_StopsWhenWalkingAway`. |
| R11f | Pickup/equip armor, weapon, cart (E) | **Pass** | `PlayerInputSource.cs:80`; `CrewMemberInput.cs:306-378`; `Pickup_EquipsWeaponArmorAndItem`, `Pickup_GrabsPushesAndReleasesCart`. |
| R11g | Use item (1-3) | **Pass** | `PlayerInputSource.cs:102-104`; `CrewMemberInput.cs:382-400`; `UseItem_ConsumesSlotAndPlaysAnimation`. |
| R12 | Prefabs in Prefabs/Characters, ready for human review | **Partial** | Location correct. A review scene and harness exist (`CharacterReview.unity`, `CharacterReviewDirector.cs`). Two things undercut "ready": the review camera is 2.2× closer than gameplay (D1), and all 5 prefabs default to `inputMode: KeyboardMouse`, so dropping several into a scene drives them all from one keyboard (D9). |
| R13 | Canvas UI CharacterEditor, submenus: eye, skin, hair style, hair colour, facial hair (+ body) | **Pass** | `CharacterEditor.cs`, `Assets/Prefabs/UI/CharacterEditor.prefab`; `Editor_HasAllSubmenusAndPreviewButtons` (option counts match the enums). |
| R14 | Each submenu button previews its element (blue eye → blue eyes) | **Pass** (minor issues) | `CharacterEditor.cs` DrawOption; captures show eye, hair-style, hair-colour and facial-hair previews. The afro preview is clipped by its frame and some previews are low-contrast (D7, S-U2). |
| R15 | Store uniform cannot be changed | **Pass** | No uniform submenu; "STORE UNIFORM — LOCKED" panel in all editor captures; test asserts no uniform panel. |
| R16 | CharacterEditor prefab in new Prefabs/UI folder | **Pass** | `Assets/Prefabs/UI/CharacterEditor.prefab`. |

---

## 3. Defects

| ID | Severity | Description | Evidence | Suggested fix |
|---|---|---|---|---|
| D1 | **Major** | **The art is unreadable at gameplay scale and will alias.** Parts are authored at 400 PPU (figure about 800 px) with `enableMipMap: 0` and bilinear filtering. The game camera uses orthographic size 12 (`CameraRig.cs:43`), which gives about 45 px/unit at 1080p, so a character is about 90 px tall, a head about 11 px and an eye 1–2 px. Without mipmaps the roughly 9× minification will shimmer and drop the thin ink lines. The eye-colour requirement is effectively invisible in play. The review scene camera uses orthographic size 5.5 (`CharacterReview.unity:1389`), so a human reviewer will not see this. | `Parts/torso_m.png.meta` (`enableMipMap: 0`, `spritePixelsToUnits: 400`); `CameraRig.cs:43,95`; `CharacterReview.unity:1389` | Enable mipmaps on part textures, or author or down-sample to about 100–150 PPU. Add a capture (and a review-scene camera toggle) at gameplay orthographic size 12–13. Scale up the head and eyes and thicken the outlines for the in-game read (DD-style big heads and heavy ink). Consider a Sprite Atlas (see D10). |
| D2 | **Major** | **Locomotion animation is not tied to movement.** The Push state has no Speed condition, so it loops the walking-legs clip while the cart is stationary (moonwalk). The Walk state has `m_SpeedParameterActive: 0`, so the cycle plays at a fixed rate while actual speed varies: ×0.5 during attack lock, ×0.85 while pushing, analog stick, and the energy-drink bonus. The result is visible foot sliding. | `CrewMember.controller` Push state (lines ~107-133: single transition, `m_SpeedParameterActive: 0`); Walk state (~617-650); `CrewMemberInput.cs:165-167` | Add a "PushIdle" pose (or a Speed-driven blend tree of Push idle and Push walk). Drive the Walk and Push state speed from a `MoveSpeedNorm` parameter (speedNow / moveSpeed), or use a 1D blend tree. |
| D3 | Minor | **Hit feedback is never wired.** `FlashHit()` claims to be "wired to Health by the prefab", but nothing calls it and `Health.visual` is null. Damage gives no visual feedback. Do not simply assign `Health.visual = Visual`: `Health.Update` resets `localScale` to `Vector3.one`, which would undo the `CharacterRig.Facing` mirror. | `CrewMemberInput.cs:292-302`; grep shows no caller; `Character1.prefab:2391` (`visual: {fileID: 0}`); `Health.cs:75-86` | Add a `Damaged` event to Health (or poll `current` in CrewMemberInput) and call `FlashHit`. Better still, tint the parts white or red for a few frames instead of scaling. |
| D4 | Minor | **Animation clips outlast gameplay locks, and triggers latch.** Pickup clip 0.5 s vs `busyTimer` 0.35 s. UseItem clip 0.6 s vs 0.45 s. Attack clip 0.45 s vs `attackLock` 0.3 s. The character can walk while the "feet planted" clip still plays (sliding). The Pickup, UseItem and Dodge AnyState transitions have `CanTransitionToSelf: 0`, so a second E or 1-3 press inside the window leaves the trigger set and replays the animation later. | `Pickup.anim`/`UseItem.anim`/`Attack.anim` `m_StopTime`; `CrewMemberInput.cs:263,354,395`; `CrewMember.controller` AnyState transitions | Match the lock timers to the clip lengths (or read them from the clip). Call `ResetTrigger` before `SetTrigger`, or reset all action triggers on state entry. |
| D5 | Minor | **The item is drawn on top of the held weapon.** UseItem shows the item sprite on `Hand_R` without hiding the weapon (order 22 vs 23). In the UseItem row the box cutter is what reaches the mouth. | `CrewMemberInput.cs:393`; `CharacterLook.cs` Slots `Weapon`/`Item`; `AnimationSheet_Character1.png` row 7 | Hide the Weapon slot while `itemShowTimer > 0`, then call RefreshGear afterwards. |
| D6 | Minor | **Editor edits are applied live to the bound character and are not reverted on Close or Esc.** "Save & Apply" then means only "persist". Closing without saving leaves the crew member changed but unsaved, and the change is lost on reload. | `CharacterEditor.cs` `Changed()` applies to target; `Close()` only hides; `CharacterReviewDirector.cs:57,67-73` | Snapshot the appearance in `Bind`/`OnEnable` and restore it on Close unless saved, or rename the buttons ("Done" / "Cancel"). |
| D7 | Minor | **Editor UX:** (a) the active tab's label is pale text on a gold fill and is nearly unreadable; (b) the Afro preview is clipped by its button frame and Mohawk touches it; (c) previews are tinted with the current hair colour on the current skin, so with Charcoal on Dark Brown, Bald, Receding and Shaved are hard to tell apart. | `CharacterEditor_*.png` (12:24): tab "HAIR STYLE"/"FACIAL HAIR"; Afro tile in `CharacterEditor_HairStyle.png`; `CharacterEditor.cs:51-52,224-226` | Use dark text on the selected tab. Add a RectMask2D plus per-style fit or offset. Draw hair-style and facial-hair previews in a fixed high-contrast colour (for example Brown on Light Brown), or outline the hair layer. |
| D8 | Minor | **ActionZone occupants go stale.** `OnTriggerExit` is not sent when a crew member inside is destroyed or disabled, so `inside` keeps dead references (`Occupants` is wrong, and a disabled crew member stays "inside"). Each occupant also calls `Work` every frame, so two crew complete a task twice as fast. That may be intended, but it is undocumented. | `CharacterActionZone.cs:54-84`; `CrewMemberInput.cs:189` | Prune null or inactive entries in `ZoneFor`/`Occupants`. Remove the crew member from zones in `CrewMemberInput.OnDisable`. Document or decide the co-op speed-up. |
| D9 | Minor | **All 5 prefabs default to `InputMode.KeyboardMouse`**, so several prefabs placed in a scene all follow the same WASD. Gamepad mode resolves the pad only in `Awake`, so a pad connected later never binds. | `Character1..5.prefab` `inputMode: 0`; `CrewMemberInput.cs:100-112` | Default the prefabs to `None` (or Scripted) and let a spawner or GameManager assign input. Re-resolve the gamepad lazily when `input == null`. |
| D10 | Minor | **Performance:** 27 SpriteRenderers per character, about 50 separate textures and no Sprite Atlas. Five crew is roughly 135 non-batched draw calls before enemies and the store. | `Character1.prefab` (27 `SpriteRenderer:`); no `*.spriteatlas` in Assets | Pack `Art/Characters/Parts` into a SpriteAtlas (this also helps D1 with mip generation). |
| D11 | Minor | **Dodge can cancel an attack, but the pending hit still lands mid-dodge.** `attackLock` is not cleared, so the swing and the dash overlap. Movement facing (`ToWorld`) uses `CameraRig.Instance`, but the visual facing (`CameraRight`) uses `Camera.main`. These are inconsistent if they ever differ. | `CrewMemberInput.cs:171-174,212-234,269-290` | Clear `pendingHitTimer`/`attackLock` on dodge, or disallow dodge during the swing window. Use one camera source for both. |

---

## 4. Ranked improvement suggestions

**Art**
1. **S-A1 (top):** Make the characters read at gameplay zoom (see D1). Use bigger heads and hands, thicker jagged outlines (about 2–3 px on screen), stronger value contrast between skin, hair and shirt, and a black shadow slab on the shirt's far side. Judge from a capture at orthographic size 12.
2. **S-A2:** Give the bodies more silhouette variety. Today all five share the same thin, stiff build and the same grim expression. Add a stance or shoulder-width variation per gender, slight torso taper, and two or three expression variants. Darkest Dungeon relies on strong, distinct silhouettes.
3. **S-A3:** Redraw Cornrows (it currently reads as a purple dotted cap, `CharacterLineup.png` 4th figure) as visible parallel braids. Make Receding clearly different from Bald with a visible hairline mass on top.
4. **S-A4:** The eye band (dark slab over the eyes) hides the iris on darker skins. Lighten it or add a white sclera highlight. The Hazel swatch reads as yellow; shift it toward green-brown.
5. **S-A5:** The orange vertical stripe on the shirt's left edge looks like a strap. Confirm that it is intended, or turn it into a proper rim light.

**Animation**
1. **S-N1:** Fix D2 (push idle, speed-scaled walk).
2. **S-N2:** The Dodge is a full 360° cartwheel around the hips. With a flat cutout it reads as a ragdoll flip, and the frames swing a body length outside the collider (`AnimationSheet_*` row 4). A low forward dive or roll with squash and stretch, plus a dust puff, would read better and stay over the CharacterController.
3. **S-N3:** The Action clip is almost static (an arm held out; the 5 sampled frames are nearly identical, row 5). Add a stocking or scanning motion and a progress bar over the zone.
4. **S-N4:** Add a Hurt flinch and a Downed/Death state. `Health.Died` is not handled, so a dead crew member just stands idle.

**Gameplay feel**
1. **S-G1:** The sprite only mirrors left/right. Walking up-screen still shows the front of the face. Add a back-facing head and torso variant (swap on `WorldFacing·camForward > 0`) so 8-axis movement looks directional.
2. **S-G2:** Add a short attack buffer (queue LMB during the cooldown) and dodge-buffering for responsiveness. Add hit-stop and a weapon trail on the hit frame.
3. **S-G3:** The cart is teleported to `transform.position + facing*0.95` with its colliders disabled, so it passes through shelves and walls. Sweep it (or use a Rigidbody with a joint) and block movement when the cart is obstructed.
4. **S-G4:** When the nearest pickup is an item and the slots are full, E fails even if a weapon is nearby. Pick the nearest *equippable* pickup instead.

**Editor UX**
1. **S-U1:** Fix D6 (cancel/revert) and D7 (tab contrast, clipping).
2. **S-U2:** Show each preview with a neutral, high-contrast colour, or with the current colour when it contrasts enough. Add hover and selected states and keyboard/gamepad navigation (explicit `Navigation` on the buttons). Only mouse is guaranteed today.
3. **S-U3:** Let the large preview play the Idle animation, offer a rotate or flip toggle, and show the box cutter so the preview matches the in-game look.
4. **S-U4:** Add Body and Skin Color to the captured screenshots so every submenu has review evidence.

**Code quality and tests**
1. **S-C1:** Add an `InputTestFixture` test that presses the real keys (W/A/S/D, LMB, Space, E, 1-3) through `PlayerCharacterInput`. Today every agency test uses `ScriptedCharacterInput`, so the actual key bindings are untested.
2. **S-C2:** Make `Uniform_IsFixed` assert the pixel colour of the shirt and khaki sprites, not only `color == white`. Make the editor test check the preview sprite and tint for every category, not only Blue eyes.
3. **S-C3:** Add a test that the gameplay-zoom readability capture exists, and a test for D4 (clip length <= lock time).
4. **S-C4:** Remove the dead `FlashHit` path or wire it (D3). Remove the duplicated camera helpers (D11).

---

## 5. Test results summary

| Run | Time (CST) | Result |
|---|---|---|
| 1 | 12:16 | 18 / 18 passed (9.8 s) |
| 2 (after the generator's 12:19–12:22 changes) | 12:25 | **19 / 19 passed** (9.8 s). New test: `Feet_StandOnTheGround_ForBothBodyTypes` |

Command: `Unity.exe -batchmode -projectPath trunk -runTests -testPlatform PlayMode -testFilter CharacterPipelineTests`. No compile errors or exceptions were found in the logs.

**What the tests do NOT prove:**
- Real input bindings (all tests use scripted input).
- Gameplay-scale readability.
- Animation and movement sync (D2, D4).
- Hit feedback (D3).
- Editor Close/revert (D6).
- Shirt and khaki colour at the pixel level.
- Preview correctness for any button except Blue eyes.
- Multiple crew in one zone (D8).

A recapture by this agent was blocked because another Unity instance (the Generation Agent) had the project open. The evaluation used that agent's 12:23–12:24 captures, which postdate its last code changes.

---

## 6. Resolved during evaluation (for the record)
- **Female feet floated about 0.1 units above the ground** (both Character2 and Character4, `CharacterLineup.png` 12:14). The cause was limb scale applied to bones and compounding through Thigh→Shin→Foot. The generator fixed it at 12:19 by moving the scale to the part sprites (`CharacterLook.ApplyBody`), and a test now covers it.
- **Hair-style and facial-hair button previews were too small to tell apart** (150 px/unit). The generator raised them to 260 px/unit at 12:22, and the captures now distinguish all 10 facial-hair styles.
