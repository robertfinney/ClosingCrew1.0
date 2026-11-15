# Character Generator Pipeline: Results

The [Character Generator Pipeline](Character%20Generator%20Pipeline.docx) ran end to end. The Generation Agent built the content, the Evaluator Agent reviewed it, and the Revisor Agent fixed what the Evaluator found. Agent roles: [`18`](../Agents/18-CharacterGenerationAgent.md), [`19`](../Agents/19-CharacterEvaluatorAgent.md), [`20`](../Agents/20-CharacterRevisorAgent.md). Full detail is in the [Evaluation Report](CharacterEvaluationReport.md) and the [Revision Log](CharacterRevisionLog.md).

![Lineup](Captures/CharacterLineup.png)

## What was generated

| Content | Where |
|---|---|
| **5 rigged, animated crew prefabs**, `Character1`–`Character5` (3 male, 2 female) | `trunk/Assets/Prefabs/Characters/` |
| **47 sprite parts** drawn by a re-runnable generator. Skin, eyes and hair are tinted in Unity, so every option combination works. | `trunk/Tools/CharacterArt/generate_parts.py` → `Assets/ClosingCrew/Art/Characters/Parts/` |
| Every pipeline element: male/female body, 5 eye colours, 7 skin colours, 8 hair styles, 13 hair colours, 10 facial hair styles, and the fixed red short-sleeved shirt and khakis | `CharacterAppearance.cs`, `CharacterPartLibrary.asset` |
| **Cutout bone rig** (17 bones, 26 parts) and **10 animation clips** with an Animator Controller: Idle, Walk, Attack, Dodge, Action, Pickup, UseItem, Push, PushIdle, Downed | `Art/Characters/Animations/` |
| **`CrewMemberInput.cs`** with every GDD action: idle, 8-way WASD movement, left-click attack, space dodge, proximity-triggered action, E to pick up or equip weapons, armor and carts, and 1–3 to use items | `Scripts/Characters/` |
| Gear: 4 weapons, 2 armors, 3 items, a shopping cart | `Data/Characters/` |
| **CharacterEditor** Canvas UI with Body, Eye, Skin, Hair Style, Hair Colour and Facial Hair submenus. Every button previews its element, and the uniform is locked. | `trunk/Assets/Prefabs/UI/CharacterEditor.prefab` |
| **Review scene**: Tab switches character, C opens the editor, the mouse wheel zooms (3-7) and Z resets the zoom. It also has a shelf action zone, every pickup and a training dummy. | `Assets/ClosingCrew/Scenes/CharacterReview.unity` |
| **35 PlayMode tests** (all passing), a one-click builder, and review captures | `Tests/PlayMode/CharacterPipelineTests.cs`, **Closing Crew › Character Pipeline**, `Captures/` |

## Does it sound like your game?

**Mostly yes.** The characters are recognisably Closing Crew: a grocery crew in red shirts with name tags and khakis, armed with box cutters, fire axes and crowbars. They are drawn in the Darkest Dungeon direction from GDD v1.4: heavy jagged ink, flat colour blocks, hatched shadow slabs, a dark palette and grounded proportions. The controls and actions follow the GDD exactly (WASD, left click, space, E, 1–3, actions by standing near a task), and the editor offers precisely the GDD's player details with the uniform locked.

**Where it falls short of the GDD vision:**
- **Gameplay scale.** At the prototype's camera zoom a crew member is about 100 px tall, so faces and eye colour are hard to read in play. Heads are now enlarged, mipmapped and inked more heavily, but the real fix is a scale-versus-camera decision for you and the Tech Director. See the [gameplay-zoom capture](Captures/GameplayZoom_Ortho12.png).
- **One silhouette.** All five share one build and one grim expression. Darkest Dungeon relies on distinct silhouettes.
- **No back view.** Walking up-screen still shows the face. Back-facing parts are deferred.
- These are procedurally drawn placeholders in the target style, not final hand-painted art.

## In the game

The generated crew are now the playable crew. Every player's crew member in `ClosingCrew.unity` wears a generated crew prefab (`CrewPrefabSet` in Resources, written by **Build All** or **Closing Crew › Character Pipeline › Register Crew For Game**).

- **How it works.** `CrewBody` re-parents the prefab's rigged sprite and shadow onto the game's `CrewMember`, which still does the gameplay: input, tasks, carrying, carts, the shop, combat and progression. The prefab's own `CrewMemberInput`, `CharacterController` and `Health` never run. The body plays every crew animation, shows the face, side profile or back of head across the 8 directions, flashes red when hit, and shows the equipped weapon and armour sprites.
- **Your look.** A look saved in the CharacterEditor wins. Otherwise each slot's choices from the game's own character creator map onto the generated options. Body type follows the slot's preset (Character1–5).
- **Camera.** The game camera zooms like the CharacterReview scene: the mouse wheel zooms between orthographic size 3 and 7, and **Z** resets to 5.5. Because the wheel now zooms, **Q** cycles weapons. At the service desk, Q still browses the shop. Gamepads still switch weapons with LB/RB.
- **Tests.** `CrewGameTests` plays a real work day and drives it with a virtual keyboard and mouse. It checks the crew bodies, animation and views, the hit flash, gear sprites, the Downed state, the 3–7 zoom with Z reset, and Q cycling.

![The generated crew in the game](Captures/Game_Crew.png)

## What did the review catch?

The **Evaluator** found the problems, and the **Revisor** fixed them. The Evaluator reported 2 Major and 9 Minor defects plus ranked suggestions. The most important:
- **Unreadable at gameplay zoom** (Major), now mitigated.
- **Feet sliding and a "moonwalking" cart push** (Major), fixed with speed-matched Walk and Push and a new PushIdle.
- Hit feedback never wired, clips outlasting their gameplay locks, the weapon drawn through a used item, the editor not reverting on Close, every prefab obeying the same keyboard, a dodge that still landed the attack, and a cartwheel dodge.

The Revisor fixed 10 of the 11 defects and applied 12 suggestions: real-keyboard tests, a dive-roll dodge, a stocking-motion Action, a Downed state, redrawn cornrows, lighter eyes and Hazel, and per-button preview tests. It added 12 regression tests. While verifying, it also caught two problems of its own making: palette changes were not reaching the saved library asset, and the bigger heads overflowed the editor preview. Deferred items (sprite atlas, back views, body variety, cart collision) have named owners in the [Revision Log](CharacterRevisionLog.md).

Earlier, the Generation Agent's own tests caught two real bugs before review: a dodge that barely moved (delta time applied twice), and movement dropped at very high frame rates (`minMoveDistance`).
