#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace ClosingCrew.Tests
{
    /// <summary>
    /// Regression tests for the boss revision (LEV-71, from the LEV-68 boss evaluation): the heavy-attack shockwave is
    /// drawn at the attack's radius (D1), Stunned carries a cue that survives every facing (D2), the Titan Lizard's
    /// original design (D3, D8), its spray and scorch land on the cone the game draws (D4), the werewolf's charge and
    /// landing differ (D9), the worm hides its head in the dive (D14), the boss import settings (D16) and the script
    /// .meta guard (D17e). Poses are sampled straight from the clips with the Animator off, as the review captures do.
    /// </summary>
    public partial class EnemyPipelineTests
    {
        const string PartDir = "Assets/ClosingCrew/Art/Enemies/Parts/";
        /// <summary>EnemyPipelineBuilder.BossMaxTextureSize / BossTextureCompression (the editor assembly is not referenced here).</summary>
        const int BossMaxTextureSize = 2048;
        const TextureImporterCompression BossCompression = TextureImporterCompression.CompressedHQ;

        /// <summary>A held boss facing a screen direction, its Animator off so a test can sample clip frames.</summary>
        EnemyController PosedBoss(BossKind k, Vector3 at, Vector3 facing)
        {
            EnemyController e = HeldBoss(k, at, facing);
            e.animator.enabled = false;
            return e;
        }

        static void Sample(EnemyController e, BossKind k, string state, float t)
        {
            BossClip(k, state).SampleAnimation(e.rig.gameObject, t);
        }

        /// <summary>A point of a slot's sprite (its local units) in the rig's card space (feet at y = 0).</summary>
        static Vector3 CardPoint(EnemyRig rig, string slot, Vector3 local)
        {
            return rig.transform.InverseTransformPoint(rig.PartTransform(slot).TransformPoint(local));
        }

        static float Angle(Transform t) { return Mathf.DeltaAngle(0f, t.localEulerAngles.z); }

        [UnityTest]
        public IEnumerator Bosses_HeavyAttack_DrawsItsShockwave_AtTheHeavyRadius()
        {
            for (int k = 0; k < BossKinds.Length; k++)
            {
                BossKind kind = BossKinds[k];
                if (kind == BossKind.Lizard) continue; // the lizard's heavy attack is its spray and scorch (below)
                EnemyController e = PosedBoss(kind, new Vector3((k - 2) * 14f, 0f, -20f), ScreenDown);
                yield return null;
                SpriteRenderer ring = e.rig.Part("Impact");
                Assert.IsNotNull(ring, kind + " has no Impact slot");
                Assert.IsNotNull(ring.sprite, kind + ": the shockwave has no sprite (LEV-68 D1)");
                Assert.AreEqual("boss_impact", ring.sprite.name);
                Assert.IsTrue(ring.enabled, kind + ": the shockwave renderer is off");
                Sample(e, kind, "HeavyAttack", 0.25f); // the burst peak (ImpactBurst: start + 0.2 s)
                float radius = GameConfig.Boss(kind).boss.heavyRadius;
                float half = CardRect(e.rig, ring).width / 2f;
                Assert.That(half, Is.InRange(radius * 0.85f, radius * 1.15f), kind + " shockwave reaches " + half.ToString("0.00") + " (heavy radius " + radius + ")");
                Assert.Less(ring.sortingOrder, e.rig.Part("Torso") != null && e.rig.Part("Torso").sprite != null ? e.rig.Part("Torso").sortingOrder : 0, kind + " shockwave lies under the body");
            }
        }

        [UnityTest]
        public IEnumerator Bosses_Stunned_ShowsTheStunCue_InEveryFacing()
        {
            for (int k = 0; k < BossKinds.Length; k++)
            {
                BossKind kind = BossKinds[k];
                EnemyController e = PosedBoss(kind, new Vector3((k - 2) * 14f, 0f, 20f), ScreenDown);
                yield return null;
                EnemyRig rig = e.rig;
                Transform star = rig.PartTransform(EnemyLook.StunStar(1));
                Assert.IsNotNull(star, kind + " has no stun stars");
                Assert.AreEqual("boss_stun_star", SpriteName(rig, EnemyLook.StunStar(1)));
                Sample(e, kind, "Idle", 0f);
                Assert.Less(Mathf.Abs(star.lossyScale.x), 0.01f, kind + ": no stars outside the stun");
                Transform eyes = rig.Bone("StunEyes");
                Vector3 eyesRest = eyes != null ? eyes.localScale : Vector3.one;
                if (eyes != null) Assert.Less(Mathf.Abs(eyes.lossyScale.x), 0.01f, kind + ": dazed eyes hidden at rest");
                foreach (Vector3 facing in new[] { ScreenDown, ScreenRight })
                {
                    e.Face(facing);
                    yield return null;
                    Sample(e, kind, "Stunned", 0.4f);
                    Assert.Greater(Mathf.Abs(star.lossyScale.x), 0.5f, kind + " stunned facing " + rig.Direction + " shows its stars");
                    Rect body = BodyCardRect(rig);
                    Vector3 at = rig.transform.InverseTransformPoint(rig.Bone("StunFx").position);
                    if (kind != BossKind.Worm) // the worm's ring circles over its head flopped on the crater lip, not its top
                        Assert.Greater(at.y, body.yMax - 1.5f, kind + " stars circle near the top of the stunned body facing " + rig.Direction);
                    if (EnemyLook.StunEyeCount(EnemyAppearance.TypeOf(kind)) > 0)
                    {
                        Assert.IsNotNull(SpriteName(rig, EnemyLook.StunEye(rig.Direction == CharacterDirection.Down ? 1 : 2)), kind + " dazed eyes facing " + rig.Direction);
                        Assert.Greater(Mathf.Abs(rig.Bone("StunEyes").lossyScale.x), 0.5f, kind + " dazed eyes shown while stunned");
                    }
                }
                e.Face(ScreenDown);
                yield return null;
                // The Animator writes defaults (writeDefaultValues), so leaving Stunned puts every unkeyed bone back at its
                // rest; SampleAnimation only writes the clip's own curves, so restore the rest here as the Animator would.
                if (eyes != null) eyes.localScale = eyesRest;
                Sample(e, kind, "Idle", 0f);
                if (eyes != null) Assert.Less(Mathf.Abs(eyes.lossyScale.x), 0.01f, kind + ": eyes clear outside the stun");
            }
        }

        [UnityTest]
        public IEnumerator Lizard_OriginalDesign_TellInFront_TailHeldUp_OchreBelly()
        {
            EnemyController e = PosedBoss(BossKind.Lizard, new Vector3(0f, 0f, 40f), ScreenRight);
            yield return null;
            EnemyRig rig = e.rig;
            Assert.IsNull(rig.Part("Plates"), "no glowing dorsal plates (LEV-68 D3)");
            Assert.AreEqual("boss_lizard_belly_side", SpriteName(rig, "Belly"));
            Assert.AreEqual("boss_lizard_throat_side", SpriteName(rig, "ThroatGlow"));
            Assert.AreEqual("boss_lizard_frill_side", SpriteName(rig, "FrillGlow"));
            Sample(e, BossKind.Lizard, "Idle", 0f);
            Assert.Less(rig.Bone("ThroatGlow").lossyScale.x, 0.01f, "the throat is dark at rest");
            Assert.Less(rig.Bone("FrillGlow").lossyScale.x, 0.01f, "the frill is folded at rest");
            Assert.Greater(CardRect(rig, rig.Part("Tail_4")).yMin, 1.5f, "the tail is held up off the ground in profile");
            Vector3 head = rig.transform.InverseTransformPoint(rig.Bone("Head").position), hips = rig.transform.InverseTransformPoint(rig.Bone("Hips").position);
            Assert.Greater(head.x - hips.x, 1f, "in profile the head reaches out ahead of the hips (horizontal posture)");
            Sample(e, BossKind.Lizard, "HeavyCharge", 0.15f);
            Assert.Greater(rig.Bone("ThroatGlow").lossyScale.x, 0.8f, "the throat swells and glows while it charges");
            Assert.Greater(rig.Bone("FrillGlow").lossyScale.x, 0.8f, "the frill flares while it charges");

            e.Face(ScreenDown);
            yield return null;
            Sample(e, BossKind.Lizard, "Idle", 0f);
            Assert.AreEqual("boss_lizard_belly", SpriteName(rig, "Belly"));
            Rect tail = CardRect(rig, rig.Part("Tail_4")), torso = CardRect(rig, rig.Part("Torso"));
            Assert.Less(tail.xMin, torso.xMin, "facing the camera the tail swings out to the side behind the legs (LEV-68 D8)");
            Assert.Greater(tail.yMin, -0.35f, "the swung tail stays above the ground");
            Assert.Less(rig.Part("Tail_1").sortingOrder, rig.Part("Torso").sortingOrder, "and behind the body");
        }

        [UnityTest]
        public IEnumerator Lizard_SprayAndScorch_EndOnTheConesFarEdge_InEveryFacing()
        {
            EnemyController e = PosedBoss(BossKind.Lizard, new Vector3(20f, 0f, 40f), ScreenDown);
            yield return null;
            EnemyRig rig = e.rig;
            foreach (Vector3 facing in new[] { ScreenDown, -ScreenDown, ScreenRight })
            {
                e.Face(facing);
                yield return null;
                Sample(e, BossKind.Lizard, "HeavyAttack", 0.75f); // the Breath bone is at full scale (1) here
                rig.AimBreath();
                Vector3 want = EnemyLook.ConeTip(rig.Direction);
                Vector3 tip = CardPoint(rig, "Breath", new Vector3(EnemyLook.BreathSpriteLength, 0f, 0f));
                Assert.AreEqual(want.x, tip.x, 0.5f, "spray tip x facing " + rig.Direction + " (LEV-68 D4)");
                Assert.AreEqual(want.y, tip.y, 0.5f, "spray tip y facing " + rig.Direction + " (LEV-68 D4)");
                Assert.Greater(Mathf.Abs(rig.Bone("Scorch").lossyScale.x), 0.9f, "the ground scorches under the spray");
                Vector3 scorch = CardPoint(rig, "Scorch", new Vector3(EnemyLook.ScorchSpriteLength, 0f, 0f));
                Assert.AreEqual(want.x, scorch.x, 0.3f, "scorch tip x facing " + rig.Direction);
                Assert.AreEqual(want.y, scorch.y, 0.3f, "scorch tip y facing " + rig.Direction);
            }
            e.Face(ScreenDown);
            yield return null;
            float tipY = EnemyLook.ConeTip(CharacterDirection.Down).y;
            Assert.AreEqual(-GameConfig.BossLizard.boss.heavyRadius * 0.643f, tipY, 0.05f, "facing the camera the cone's far edge is heavyRadius x sin 40 below the feet");
        }

        [UnityTest]
        public IEnumerator Werewolf_ChargeCoil_DiffersFromItsLanding()
        {
            EnemyController e = PosedBoss(BossKind.Werewolf, new Vector3(-20f, 0f, 40f), ScreenDown);
            yield return null;
            Sample(e, BossKind.Werewolf, "HeavyCharge", 0f);
            float chargeBob = e.rig.Bone("Bob").localPosition.y, chargeArm = Angle(e.rig.Bone("UpperArm_R"));
            Sample(e, BossKind.Werewolf, "HeavyAttack", 0.7f);
            float landBob = e.rig.Bone("Bob").localPosition.y, landArm = Angle(e.rig.Bone("UpperArm_R"));
            Assert.Less(chargeBob, landBob - 0.3f, "the charge coils lower than the landing settles (LEV-68 D9)");
            Assert.Less(chargeArm, 0f, "charging, the arms are pulled back");
            Assert.Greater(landArm, 15f, "landing, the arms are thrown forward, claws to the ground");
        }

        [UnityTest]
        public IEnumerator Worm_HeavyCharge_HidesItsHeadUnderTheCrater()
        {
            EnemyController e = PosedBoss(BossKind.Worm, new Vector3(-40f, 0f, 40f), ScreenDown);
            yield return null;
            Transform head = e.rig.Bone("WormHead");
            Sample(e, BossKind.Worm, "HeavyCharge", 0.4f);
            Assert.Less(Mathf.Abs(head.lossyScale.x), 0.01f, "no squashed maw poking through the crater lip during the dive (LEV-68 D14)");
            Sample(e, BossKind.Worm, "HeavyAttack", 0.3f);
            Assert.Greater(Mathf.Abs(head.lossyScale.x), 0.5f, "the maw bursts out with the eruption");
        }

        [Test]
        public void BossParts_EffectsUncompressed_BodiesCompressed_MaxSize2048()
        {
            foreach (string fx in new[] { "boss_impact", "boss_lizard_breath", "boss_lizard_scorch", "boss_stun_star", "boss_stun_eye" })
            {
                TextureImporter ti = AssetImporter.GetAtPath(PartDir + fx + ".png") as TextureImporter;
                Assert.IsNotNull(ti, fx + ".png missing: render the boss parts");
                Assert.AreEqual(TextureImporterCompression.Uncompressed, ti.textureCompression, fx + " (a soft effect) bands under compression (LEV-68 D16)");
                Assert.AreEqual(BossMaxTextureSize, ti.maxTextureSize, fx + " max size");
            }
            foreach (string part in new[] { "boss_lizard_torso", "boss_bigfoot_torso", "boss_beast_body" })
            {
                TextureImporter ti = AssetImporter.GetAtPath(PartDir + part + ".png") as TextureImporter;
                Assert.IsNotNull(ti, part + ".png missing");
                Assert.AreEqual(BossCompression, ti.textureCompression, part + " stays compressed");
                Assert.AreEqual(BossMaxTextureSize, ti.maxTextureSize, part + " max size");
            }
            Assert.IsFalse(File.Exists(PartDir + "boss_lizard_plates.png"), "stale dorsal plate art left behind (LEV-68 D3)");
        }

        [Test]
        public void Scripts_EveryCsFile_HasAMetaWithAGuid()
        {
            Regex guid = new Regex(@"^guid: [0-9a-f]{32}\s*$", RegexOptions.Multiline);
            int checkedFiles = 0;
            foreach (string root in new[] { "Scripts", "Tests" })
            {
                string dir = Path.Combine(Application.dataPath, "ClosingCrew", root);
                foreach (string cs in Directory.GetFiles(dir, "*.cs", SearchOption.AllDirectories))
                {
                    string meta = cs + ".meta";
                    Assert.IsTrue(File.Exists(meta), cs + " has no .meta (LEV-68 D17e)");
                    Assert.IsTrue(guid.IsMatch(File.ReadAllText(meta)), meta + " has no guid (an empty .meta loses every reference to the script)");
                    checkedFiles++;
                }
            }
            Assert.Greater(checkedFiles, 100, "the guard found the scripts");
        }
    }
}
#endif
