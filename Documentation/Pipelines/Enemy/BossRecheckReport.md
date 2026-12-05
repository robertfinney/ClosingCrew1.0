# Boss Size Class Re-check Report (LEV-76)

**Pipeline:** Enemy Generator Pipeline · **Evaluator:** Enemy Evaluator Agent (QA) · **Date:** 2026-12-05
**Build re-checked:** `main` at `2d2e9dd4`. This includes the LEV-71 merge `27754869`, the build `b595de78`, the Studio Director's game-side fixes `9f634b61` and the captures in `2d2e9dd4`.
**Against:** [`BossEvaluationReport.md`](BossEvaluationReport.md) (LEV-68: 6/10, 7 Major and 10 Minor defects) and [`BossRevisionLog.md`](BossRevisionLog.md), including its "Studio Director follow-ups".
**Method:** This is a read-only review. I did not re-render, rebuild or run Unity. I read these captures from `2d2e9dd4`, both whole and in 1:1 or enlarged crops: `BossLineup.png`, all five `Boss_<Kind>_States.png` and the new `Boss_GameplayZoom_Ortho12.png`. I also read the code in `9f634b61` and `2d2e9dd4`, and the test sources. The PlayMode suite (`EnemyPipelineTests`, `BossTests`, `EnemyEventTests`) is green at `2d2e9dd4`, as the Studio Director reports. I did not re-run it.

---

## SCORE: 8 / 10 (was 6 / 10)

**Approved** for human sign-off. All seven LEV-68 Majors are fixed, and no Critical or Major defects are open.

The fight reads now:
- **Every heavy attack has a ground cue.** The shockwave ring is drawn under the beast, worm, werewolf and Bigfoot at full radius.
- **The lizard's spit lands on a scorch wedge** that matches the cone in every facing.
- **Stunned is visible in every view.** Each boss gets a halo of gold stars, and the beast's eight eyes and the humanoids' eyes change to dazed spirals. In the game, a pulsing gold ring and a ×2 tag sit under the boss.
- **The Titan Lizard no longer copies Godzilla's signature.** The dorsal plates that glowed before a beam are gone. In their place are a glowing throat sac with a lit, flared frill, and a spray of burning blobs instead of a beam.
- **Game side:** bosses are hit at their body radius, they path on their own NavMesh, and LAN clients snap to the landing point.

Points held back: the stunned worm facing the camera carries its cue on the stars alone. The lizard still stands upright like a suit. A few capture-framing issues and one small aim mismatch remain (R1–R5, all Minor).

---

## LEV-68 defects: status

| ID | LEV-68 sev | Status | Evidence |
|---|---|---|---|
| D1 | Major | **Fixed** | Column 3 of `Boss_TentacleBeast/Worm/Werewolf/Bigfoot_States.png`: a flat ochre shockwave ring with a cracked fill and a sawtooth rim lies under each body in both rows. It is at full radius: the beast's spans about 5.5 units across. The ring draws behind the body. `Bosses_HeavyAttack_DrawsItsShockwave_AtTheHeavyRadius` asserts the sprite, a live renderer and ±15 % of `heavyRadius`. `…_ShowsItsShockwave_OrBreath` now checks the sprite as well as the bone's scale. |
| D2 | Major | **Fixed.** The aura dim is deferred, which I accept. | Column 4 of every state sheet, facing the camera and in profile: four gold stars circle above the head (worm: around the head). The beast's 8 eyes show pale dazed spirals, which is its strongest stun read. The werewolf and Bigfoot eyes are dazed too, and the werewolf, Bigfoot and lizard torsos squash. Game side (`9f634b61`): `BossTelegraph.ShowStun` draws a pulsing gold ring just outside the body while the boss is Stunned (`Enemy.Boss.cs`), and the boss bar and callout show the multiplier. `BossTests…AndIsVulnerableWhenStunned` asserts `StunVisible`, and `Bosses_Stunned_ShowsTheStunCue_InEveryFacing` checks the stars and dazed eyes. The worm facing the camera is the weakest case (see R1). |
| D3 | Major | **Fixed** (residual R2) | `Boss_Lizard_States.png` column 2: the throat sac glows through orange cracks, and the frill flares with hot ribs, in both front and profile. No back plates glow; the back has dark, unlit knobs. Column 3: a fan of molten blobs with streaks and smoke puffs, not a beam. `GameConfig.BossLizard` is now `heavyName = "burning spit"` with the colour (0.384, 0.384, 0.22). The front shows a tapered ochre scute belly (`BossLineup.png`), and the hide is mossy green-brown. The tell, the attack and the silhouette details now read as a frilled lizard, not the film monster. `Lizard_OriginalDesign_TellInFront_TailHeldUp_OchreBelly` passes. The posture is still upright (R2). |
| D4 | Major | **Fixed** (residual R5) | `Boss_Lizard_States.png` row 1 column 3: facing the camera, the blobs pour from the mouth down onto a dark scorch wedge that starts at the feet and ends about 6.4 units below them. The far blobs land on its far arc. Row 2: in profile, the spray angles down from the mouth and spreads over the 10-unit wedge, and the profile cell is no longer clipped. `PlaceBreath` aims at `ConeTip(d)` = feet + facing × `heavyRadius` × foreshortening, and `EnemyRig.AimBreath` re-aims it after every pose (`EnemyLook.Boss.cs:360-383`). `Lizard_SprayAndScorch_EndOnTheConesFarEdge_InEveryFacing` asserts the tips within 0.5 / 0.3 units. |
| D5 | Major | **Fixed** | `BossLineup.png` 1:1 crop: the beast's leg-tentacle claws end on the shadow slab, with none below it. The state sheets show the tips splayed on the ground in Stunned. The previously failing `Bosses_HeightWithin10Percent_FootprintSizedWithTheBody` is green. |
| D6 | Major | **Fixed** (Studio Director) | `Health.hitRadius` overrides `Hittable.HitRadius`. `Enemy.Boss` sets it to `EnemyAppearance.BossRadius(kind)`, so every crew attack that uses `range + h.HitRadius` now reaches the drawn body edge. `BossTests.Bosses_AreHitAtTheirBodyRadius` runs for all five bosses. |
| D7 | Major | **Fixed** (Studio Director) | `NavMover` bakes a second NavMesh for a runtime boss agent type (radius 1.4, height 6.5), and bosses path on it. The store stop distance now allows `BossRadius + 0.3`, and a target the body can't reach becomes a 4 s siege of the walls. `BossTests.Bosses_PathOnTheBossNavMesh_ClearOfTheStoreWalls` covers it. I didn't verify this in a play session. |
| D8 | Minor | **Fixed** | `BossLineup.png` and `Boss_GameplayZoom_Ortho12.png`: facing the camera, the tail now swings out at 0.8 length behind the left hip as a clear tapering tail with knobs, not a detached stub. |
| D9 | Minor | **Fixed** | `Boss_Werewolf_States.png` row 1: the charge is a compact low coil with the head tucked and the arms pulled in. The landing is a wide, upright claw-spread over the ring. The two can't be confused. `Werewolf_ChargeCoil_DiffersFromItsLanding` covers it. |
| D10 | Minor | **Fixed** (Studio Director) | `Enemy.Boss.cs:343-348`: on Charging→Stunned for `AtTarget` bosses, the client calls `NetReplica.Snap(HeavyPoint)`, which clears the samples and places the body. |
| D11 | Minor | **Fixed** | `Boss_GameplayZoom_Ortho12.png`: 5 labelled panels at ortho 12, each with two crew members and the live telegraph at 60 %. At game zoom, the grey beast (purple aura) and the grey werewolf (blue aura) both separate clearly from the dark ground. The ring and the cone are unmistakable. This ground is still a flat stand-in, without the lot or the night grade (as the log notes). |
| D12 | Minor | **Fixed** | 1:1 crops of the lineup: diagonal hatching is visible on the beast's shadow side, on Bigfoot's limbs and on the lizard's flanks and legs, at an on-screen pitch close to the crew's. |
| D13 | Minor | **Fixed** | The tentacles are bowed and tapered, with suckers on the inner curve only, and read as organic. Bigfoot's chest is fur with hatched pectoral shadows, and the leather plate is gone. Its feet are fanned toes, no longer a tread. A paler rectangular belly patch remains on Bigfoot, which is a nit. |
| D14 | Minor | **Fixed** | `Boss_Worm_States.png` column 2, enlarged: no maw or tusks. Only a short red ribbed band shows down inside the crater hole, which reads as the body below ground. `Worm_HeavyCharge_HidesItsHeadUnderTheCrater` covers it. |
| D15 | Minor | **Fixed** (residual R3) | Every state sheet has column labels, the lizard's profile spray is inside its cell, and `PoseBoss` uses `BossGameState`. New framing issues are in R3. |
| D16 | Minor | **Fixed** | Effects import uncompressed, and body parts are CompressedHQ with a 2048 max size (`BossParts_EffectsUncompressed_BodiesCompressed_MaxSize2048`). Low-quality check closed by the Studio Director: there is no mip limit on any level, and the largest part is 1800 px. No banding is visible on the ring, spray, scorch or glows in the captures. |
| D17 | Minor | **Fixed** | (a), (b) and (c): see D1, D4 and D2. (d) `BossTests` hit-radius and NavMesh cases. (e) `Scripts_EveryCsFile_HasAMetaWithAGuid`. |

**Fixed: 17 / 17.** The D2 aura dim is deferred with a reason. The gold ring, stars and dazed eyes already carry the cue, so I don't need it.

---

## Answers to the "look closely at" questions

1. **The stunned worm facing the camera.** It is **still readable, but only just** on the pipeline art alone. The pose is almost the same as its Attack hit frame (head raised up to the right, tusks out). The four gold stars are the only difference, and two of them sit over the white-and-red maw, where they blend with the teeth. In the game, the gold ground ring adds a strong second cue, so the stun window reads. I'm logging it as **R1 (Minor)**, not a blocker.
2. **The lizard as an original design.** **Yes.** The throat-and-frill tell is a frilled-lizard/ceratopsian cue, with nothing on the back. The spit fan of molten blobs is clearly a spray, and the ochre tapered belly and mossy hide separate it from the film monster. The remaining weakness is the posture: front-on it is still an upright block "suit" with cylinder legs and a three-toe bar foot. In profile the back is not the near-level line the log describes; the torso stands nearly upright with the head forward (R2). This is a polish issue, not an IP issue.
3. **D2, the stun cue in every facing.** **Yes**, for all five bosses facing the camera and in profile (column 4 of every sheet). The stars stay level, and the dazed eyes show on every boss that has eyes. The game's gold ring is facing-independent.

---

## Remaining defects

| ID | Severity | Defect | Evidence | Suggested fix |
|---|---|---|---|---|
| R1 | Minor | **The stunned worm facing the camera reads as its attack pose plus stars.** The flop onto the crater lip shows only in profile. Two of the four stars sit over the maw and get lost against the teeth. | `Boss_Worm_States.png` row 1, columns 1 vs 4 (1:1 crop) | In the front view, drop the head down onto the crater lip (lower `Bob`/neck rings on screen, maw tipped toward the ground), or tilt the head well off to one side and down. Push the star ring above and in front of the maw, not over it. |
| R2 | Minor | **The lizard's posture is still upright.** Front-on, it is a rectangular torso on blocky cylinder legs with three-toe bar feet. In profile, the torso stands near vertical rather than "low and long". | `BossLineup.png` (right), `Boss_Lizard_States.png` row 2 | Tilt the profile torso 20–30° forward, with the hips back and the knees bent. Taper the thighs and give the feet splayed, clawed toes. Narrow the front shoulders. |
| R3 | Minor | **Capture framing.** The shockwave ring is clipped by the bottom edge of the profile row in `Boss_TentacleBeast_States.png` and `Boss_Bigfoot_States.png`, and the werewolf's ring nearly touches the label. In `BossLineup.png`, the lizard's front tail crosses into Bigfoot's slot. The state sheets show only the pipeline art, without the game's gold stun ring. | The captures named | Raise the state-sheet `cellH` for the ring bosses (or lower the ring row), and widen the lizard's lineup slot. Optionally overlay the `BossTelegraph` stun ring on column 4. |
| R4 | Minor | **The gameplay-zoom capture is still a stand-in ground.** There is no lot, cars, store or night grade, so the grey bosses' contrast on real asphalt under the grade is still unverified. | `Boss_GameplayZoom_Ortho12.png` | One play-session screenshot per grey boss (beast, werewolf) on the lot at night. |
| R5 | Minor | **The lizard's spray and scorch snap to 8 directions, but the game cone does not.** `HeavyDir` is the exact direction to the target (`Enemy.Boss.cs:191`), while `PlaceBreath` and `PlaceScorch` use the 8-way `CharacterDirection`. The drawn wedge can sit up to 22.5° off the real zone. The cone is ±25°, so the centre line stays inside the zone, but one edge of the scorch and spray can overlap safe ground. In the gameplay-zoom capture, the lizard is drawn front-on while its cone runs down-right. | `EnemyLook.Boss.cs:360-396`; `Enemy.Boss.cs:191`; `Boss_GameplayZoom_Ortho12.png` lizard panel | Either snap `HeavyDir` to the boss's 8-way facing when the charge starts, or pass the exact screen angle of `HeavyDir` into `BreathAim` instead of the quantized direction. |

**Nits:** Bigfoot's paler rectangular belly patch reads slightly like a garment. The deferred D2 aura dim isn't needed.

---

## Approval

**Approved for human sign-off** (Studio Director). There are no open Critical or Major defects. R1–R5 are Minor and can go into a later polish pass. I'd rank R5 and R1 first, because they affect how the fight reads.
