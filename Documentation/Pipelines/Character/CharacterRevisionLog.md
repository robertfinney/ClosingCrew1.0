# Character Revision Log

**Pipeline:** Character Generator Pipeline · **Revisor:** Character Revisor Agent (Art) · **Date:** 2026-11-08
**Input:** [`CharacterEvaluationReport.md`](CharacterEvaluationReport.md), which evaluated the build at 12:24.
**Result:** 2/2 Major defects fixed or mitigated, 9/9 Minor defects resolved (one deferred), and 12 suggestions applied. **35/35 PlayMode tests pass** on two consecutive runs: 31 character-pipeline tests and the 4 existing work-day tests. There were 18 at evaluation time, 1 was added during evaluation, and 12 were added in this revision.

The outcomes are **Fixed**, **Partially fixed**, **Already fixed** (fixed before the report arrived, during evaluation), **Deferred** (with a reason and an owner) and **Rejected** (with a reason).

## Defects

| ID | Sev | Outcome | What changed | Regression test |
|---|---|---|---|---|
| D1 | Major | **Partially fixed** | Sprite parts now import with **mipmaps and trilinear filtering** (preserve coverage), so the 400 PPU art minifies without shimmer. Ink outlines are heavier (7 art units, was 5). Heads are drawn at **1.18×** and hands at **1.2×** (DD-style heroic proportions; `CharacterLook.HeadScale/HandScale`). Eyes are bigger, with bright sclera. A new **gameplay-zoom capture** at orthographic size 12 (`Captures/GameplayZoom_Ortho12.png`) shows the in-game scale. The review scene has a **Z key** that toggles the camera to gameplay zoom. **Still open:** at orthographic size 12 the whole character is about 100 px tall, so faces stay small. That is a world-scale versus camera decision (character size relative to the 3D store, or a closer gameplay camera), and it goes to the **Tech Director and Studio Director**. | `FivePrefabs_AreRiggedAndAnimated`; capture |
| D2 | Major | **Fixed** | Walk and Push play back at the actual ground speed (`MoveSpeed` parameter = speed / move speed, wired as the state speed multiplier). A new **PushIdle** clip and state plays while the cart is still; PushIdle ↔ Push is driven by Speed. | `D2_PushIdleWhenCartIsStill_PushWhenMoving`, `D2_WalkPlaybackFollowsGroundSpeed` |
| D3 | Minor | **Fixed** | `Health` gained a `Damaged` event (additive change to the prototype file). `CrewMemberInput` subscribes and flashes every part red for 0.18 s with `CharacterRig.Flash`, which remembers and restores each part's real tint. It no longer uses scale-punch, so mirroring stays intact. `Health.visual` stays unset on purpose. | `D3_Damage_FlashesRedThenRestoresColours` |
| D4 | Minor | **Fixed** | The lock windows now equal the clip lengths (`AttackLockTime` 0.45, `PickupLockTime` 0.5, `UseItemLockTime` 0.6). Every action trigger is reset before a new one is set, so latched presses cannot replay. | `D4_ClipLengths_MatchGameplayLocks` |
| D5 | Minor | **Fixed** | The weapon is hidden while an item is in the hand and comes back afterwards. | `D5_UsingAnItem_HidesTheWeaponUntilDone` |
| D6 | Minor | **Fixed** | The editor snapshots the look on Bind and open. **Close reverts unsaved edits** on the bound character, and Save & Apply marks the edits as kept. The review director closes the editor through `Close()`, so Esc and C revert as well. | `D6_EditorClose_RevertsUnsavedEdits_SaveKeepsThem` |
| D7a | Minor | **Already fixed** | The active tab label is dark ink on gold (12:33). | Contrast assert in `Editor_HasAllSubmenusAndPreviewButtons` |
| D7b | Minor | **Fixed** | Hair-style and hair-colour previews draw at 0.84 scale, so the afro fits its button. | `Captures/CharacterEditor_HairStyle.png` |
| D7c | Minor | **Fixed** | Hair-shaped previews switch to a contrasting colour when the current hair would blend into the skin (luminance difference < 0.22), so Bald, Shaved and Receding stay distinguishable. | `SC2_EveryEditorButtonPreviewsItsOwnElement` |
| D8 | Minor | **Fixed** | Zones drop destroyed or disabled crew (`Prune`, plus `RemoveEverywhere` from `CrewMemberInput.OnDisable`). The **co-op speed-up is now intended and documented**: every crew member working a zone adds progress, because the GDD says the crew works together to close the store. | `D8_ZoneForgetsDestroyedCrew` |
| D9 | Minor | **Fixed** | Only one live crew member owns the keyboard (`CrewMemberInput.KeyboardOwner`). Other prefabs set to Keyboard+Mouse fall back to None. Gamepad mode re-resolves its pad every frame until one is found, so a pad plugged in late binds. | `D9_OnlyOneCrewMemberTakesTheKeyboard` |
| D10 | Minor | **Deferred** (owner: Tech Director) | A Sprite Atlas needs the project's Sprite Packer mode turned on, which is a project-wide Editor setting that affects every sprite. This is the Tech Director's call. Mipmaps already address the visual half of the evaluator's note. The draw-call half is roughly 27 renderers × 5 crew. | — |
| D11 | Minor | **Fixed** | A dodge clears the pending swing and the attack lock. Visual facing now uses the same camera source as movement (`ToWorld(Vector2.right)`). | `D11_DodgeCancelsAPendingSwing` |

## Suggestions

| ID | Outcome | Notes |
|---|---|---|
| S-A1 | **Applied** | Heavier ink, bigger head and hands, and a gameplay-zoom capture (see D1). |
| S-A2 | **Deferred** (owner: Lead Artist) | Build and expression variety needs new art direction (silhouettes per body type, 2–3 expression sets). It is not a defect fix. |
| S-A3 | **Applied / partial** | **Cornrows** are redrawn as five raised braids with dark scalp partings, and they read as braids in the lineup. **Receding** is redrawn as temple hair plus a horseshoe crown band with a bare forehead, so it no longer reads as Bald. At the new ink weight the band is mostly outline and loses its grey tint, so it reads darker than the chosen colour. A thinner-ink variant for this part is a follow-up for the Lead Artist. |
| S-A4 | **Applied** | Eye band lightened (opacity 0.62 → 0.42), bright sclera, bigger iris (r 3.4 → 4.2). Hazel no longer reads as yellow in captures. |
| S-A5 | **Kept** | The orange stripe on the shirt's light side is the intended warm rim light from the DD torch direction. |
| S-N1 | **Applied** | See D2. |
| S-N2 | **Applied** | The Dodge is now a low forward dive-roll (Hips −60° max, Bob −0.42), not a 360° cartwheel. It stays over the collider. |
| S-N3 | **Applied** | The Action clip is now a 1.2 s reach-up / place / reach-low stocking loop. The review HUD already shows zone progress (%). A world-space progress bar is left to the HUD owner (UI/UX Designer). |
| S-N4 | **Applied** | New **Downed** clip and state, driven by the `Downed` animator bool when `Health.Died` fires. Control stops, the cart is released and the state becomes `Downed`. | 
| S-G1 | **Deferred** (owner: Lead Artist + Character Generation Agent) | Back-facing head and torso variants need new art parts (about 8 hair backs and 1 torso back) and a facing swap. That is the largest remaining visual gap for 8-axis movement. |
| S-G2 | **Rejected** | Holding LMB already re-swings as soon as the cooldown ends, which works as an attack buffer. Hit-stop and weapon trails belong to the Juice Artist. |
| S-G3 | **Deferred** (owner: Gameplay Engineer) | Cart collision needs the real store geometry and the prototype's NavMesh rules. In the review scene the cart cannot pass through anything. |
| S-G4 | **Applied** | E skips items when the slots are full and takes the nearest weapon, armor or cart instead. It still says "Item slots full" when only items are nearby. |
| S-U1 | **Applied** | See D6 and D7. |
| S-U2 | **Partially applied** | High-contrast hair previews (D7c). Opening a submenu selects its current option for keyboard and gamepad navigation (uGUI automatic navigation). Hover and pressed states use the Button colour tint. |
| S-U3 | **Deferred** (owner: UI/UX Designer) | An animated or rotatable editor preview needs a RenderTexture preview, which is a UX change beyond this revision. |
| S-U4 | **Applied** | Captures now include all six submenus (Body and Skin Color added). |
| S-C1 | **Applied** | `SC1_RealKeyboardAndMouse_DriveEveryAction` presses W, Space, E, 1 and the left mouse button on virtual Input System devices through `PlayerCharacterInput`. It sets background behavior to IgnoreFocus for batch runs. |
| S-C2 | **Partially applied** | `SC2_EveryEditorButtonPreviewsItsOwnElement` checks the preview sprite or tint of **every** option button. A pixel-level shirt/khaki check is deferred, because the part textures are not CPU-readable and making them readable doubles their memory. The colours are fixed in the generator and are never tinted (asserted). |
| S-C3 | **Applied** | Clip-length-versus-lock test (D4) and the gameplay-zoom capture. |
| S-C4 | **Applied** | `FlashHit` is wired (D3) and the duplicate camera helper is removed (D11). |

## Found by the Revisor while verifying
| Issue | Fix |
|---|---|
| Palette edits (Hazel `#7a7034`) never reached the existing `CharacterPartLibrary.asset`, because the builder only set palettes when it first created the asset. | The builder now refreshes all three palettes from code defaults on every build. Verified in the asset and in `CharacterEditor_EyeColor.png`. |
| The 1.18× head (D1) pushed an afro above the editor's full-body preview frame. | Preview scale reduced from 290 to 250 px/unit. Verified in `CharacterEditor_HairStyle.png`. |

## Files changed in this revision
- `trunk/Tools/CharacterArt/generate_parts.py`: ink weight, eye band, sclera and iris, cornrows, receding hairline. All 47 parts were regenerated.
- `Assets/ClosingCrew/Scripts/Characters/`: `CrewMemberInput.cs`, `CharacterRig.cs`, `CharacterLook.cs`, `CharacterEditor.cs`, `CharacterActionZone.cs`, `CharacterPickup.cs`, `CharacterReviewDirector.cs`, `CharacterPartLibrary.cs` (Hazel `#7a7034`).
- `Assets/ClosingCrew/Scripts/Gameplay/Health.cs`: added the `Damaged` event (additive).
- `Assets/ClosingCrew/Scripts/Editor/CharacterPipelineBuilder.cs`: mipmaps, PushIdle, Downed, MoveSpeed, the new Dodge and Action clips, preview fit. `CharacterPipelineCapture.cs`: warm-up, gameplay zoom, all submenus, PushIdle and Downed rows.
- Rebuilt: 10 clips plus `CrewMember.controller`, `Character1..5.prefab`, `CharacterEditor.prefab`, `CharacterReview.unity`. 18 captures were refreshed.
- `Assets/ClosingCrew/Tests/PlayMode/CharacterPipelineTests.cs`: 12 new regression tests.

## Next step
Hand back to the **Character Evaluator Agent** for re-evaluation. Then the build goes to human review (Studio Director) through the ticket lifecycle. Open items for the Studio Director: **D1** (gameplay character scale versus camera), **D10** (Sprite Atlas setting), and the deferred art work (S-A2, S-G1, Receding ink weight).
