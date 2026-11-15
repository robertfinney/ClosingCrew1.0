#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace ClosingCrew.Tests
{
    /// <summary>
    /// Enemy Generator Pipeline acceptance tests: the 15 rigged enemy prefabs (Prefabs/Enemy/Enemy1..15: 5 types x 3
    /// variants), every element rule in the pipeline document, the 8-way views inherited from the crew rig, enemy agency
    /// (idle, 8-axis movement, attack, dodge) through EnemyController, and the EnemyReview scene layout.
    /// </summary>
    public class EnemyPipelineTests
    {
        const string PrefabDir = "Assets/Prefabs/Enemy/";
        const string ScenePath = "Assets/ClosingCrew/Scenes/EnemyReview.unity";
        static readonly string[] States = { "Idle", "Walk", "Attack", "Dodge", "Death" };

        readonly List<Object> spawned = new List<Object>();

        static GameObject Prefab(int i) { return AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "Enemy" + i + ".prefab"); }

        T Track<T>(T o) where T : Object { spawned.Add(o); return o; }

        [SetUp]
        public void SetUp()
        {
            GameObject cam = Track(new GameObject("Test Camera"));
            cam.tag = "MainCamera";
            Camera c = cam.AddComponent<Camera>();
            c.orthographic = true;
            cam.transform.rotation = Quaternion.Euler(40f, 45f, 0f);
            cam.transform.position = -cam.transform.forward * 30f;
            GameObject ground = Track(GameObject.CreatePrimitive(PrimitiveType.Plane));
            ground.transform.localScale = new Vector3(8f, 1f, 8f);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in spawned) if (o != null) Object.Destroy(o);
            spawned.Clear();
        }

        EnemyController Spawn(int index, Vector3 at, out ScriptedCharacterInput input)
        {
            GameObject go = Track(Object.Instantiate(Prefab(index), at, Quaternion.identity));
            EnemyController e = go.GetComponent<EnemyController>();
            input = e.UseScriptedInput();
            return e;
        }

        /// <summary>A stationary crew target (plain Health, team Crew) for enemy attacks.</summary>
        Health CrewTarget(Vector3 at, float hp = 50f)
        {
            GameObject go = Track(new GameObject("Crew Target"));
            go.transform.position = at;
            Health h = go.AddComponent<Health>();
            h.team = Team.Crew;
            h.Init(hp);
            return h;
        }

        static IEnumerator Seconds(float s)
        {
            float end = Time.time + s;
            while (Time.time < end) yield return null;
        }

        static bool InState(Animator a, string state)
        {
            return a.GetCurrentAnimatorStateInfo(0).IsName(state) || a.GetNextAnimatorStateInfo(0).IsName(state);
        }

        static IEnumerator WaitForState(Animator a, string state, float timeout = 1f)
        {
            float end = Time.time + timeout;
            while (!InState(a, state))
            {
                if (Time.time > end) Assert.Fail("Animator never entered " + state);
                yield return null;
            }
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        // ---------------------------------------------------------------- prefabs, naming, components

        [Test]
        public void FifteenPrefabs_NamedRiggedAndAnimated_WithoutCrewMemberInput()
        {
            EnemyAppearance[] presets = EnemyAppearance.Presets;
            Assert.AreEqual(15, presets.Length);
            for (int i = 1; i <= 15; i++)
            {
                GameObject p = Prefab(i);
                Assert.IsNotNull(p, "Missing Enemy" + i + ".prefab in Prefabs/Enemy");
                Assert.AreEqual("Enemy" + i, p.name);
                Assert.IsNotNull(p.GetComponent<CharacterController>());
                Health h = p.GetComponent<Health>();
                Assert.IsNotNull(h);
                Assert.AreEqual(Team.Enemy, h.team);
                Assert.IsEmpty(p.GetComponentsInChildren<CrewMemberInput>(true), "Enemy" + i + " still carries CrewMemberInput");
                EnemyController ec = p.GetComponent<EnemyController>();
                Assert.IsNotNull(ec, "EnemyController missing on Enemy" + i);
                EnemyRig rig = p.GetComponentInChildren<EnemyRig>();
                Assert.IsNotNull(rig);
                Assert.AreSame(rig, ec.rig);
                Assert.AreEqual(presets[i - 1].type, ec.enemyType);
                Assert.AreEqual(presets[i - 1].variant, rig.look.variant);
                Animator anim = rig.GetComponent<Animator>();
                Assert.IsNotNull(anim.runtimeAnimatorController, "Enemy" + i + " Animator has no controller");
                Assert.IsNotNull(rig.GetComponent<UnityEngine.Rendering.SortingGroup>());
                Assert.IsNotNull(rig.GetComponent<CharacterBillboard>());
                foreach (string[] b in EnemyLook.BonesFor(ec.enemyType)) Assert.IsNotNull(rig.Bone(b[0]), "Enemy" + i + " bone " + b[0] + " missing");
            }
        }

        [Test]
        public void FiveTypes_ThreeVariantsEach_InPrefabOrder()
        {
            EnemyAppearance[] presets = EnemyAppearance.Presets;
            for (int t = 0; t < 5; t++)
            {
                HashSet<string> variants = new HashSet<string>();
                for (int v = 0; v < 3; v++)
                {
                    EnemyAppearance a = presets[t * 3 + v];
                    Assert.AreEqual((EnemyType)t, a.type, "Enemy" + (t * 3 + v + 1) + " type");
                    Assert.IsTrue(variants.Add(a.variant), "Duplicate variant name " + a.variant);
                }
            }
        }

        [Test]
        public void EveryPreset_FollowsThePipelineRules()
        {
            foreach (EnemyAppearance a in EnemyAppearance.Presets)
            {
                List<string> errors = a.Validate();
                Assert.IsEmpty(errors, a.DisplayName + ": " + string.Join("; ", errors.ToArray()));
            }
        }

        [Test]
        public void Validate_RejectsOffSpecElements()
        {
            EnemyAppearance alien = EnemyAppearance.Presets[6].Clone();
            alien.eyes = EnemyEyeColor.Red;
            Assert.IsNotEmpty(alien.Validate());
            EnemyAppearance zombie = EnemyAppearance.Presets[3].Clone();
            zombie.skin = EnemySkinColor.Tan;
            Assert.IsNotEmpty(zombie.Validate());
            EnemyAppearance beast = EnemyAppearance.Presets[12].Clone();
            beast.eyeCount = 3;
            Assert.IsNotEmpty(beast.Validate());
            EnemyAppearance demon = EnemyAppearance.Presets[9].Clone();
            demon.horns = DemonHorns.None;
            Assert.IsNotEmpty(demon.Validate());
        }

        // ---------------------------------------------------------------- the pipeline document's elements, as drawn

        static EnemyRig LiveRig(GameObject prefab, List<Object> track)
        {
            GameObject go = Object.Instantiate(prefab);
            track.Add(go);
            go.GetComponent<EnemyController>().SetMode(EnemyController.ControlMode.Hold);
            return go.GetComponentInChildren<EnemyRig>();
        }

        static string SpriteName(EnemyRig rig, string slot)
        {
            SpriteRenderer r = rig.Part(slot);
            return r != null && r.enabled && r.sprite != null ? r.sprite.name : null;
        }

        [UnityTest]
        public IEnumerator HumansAndZombies_NeverWearTheCrewUniform()
        {
            for (int i = 1; i <= 6; i++)
            {
                EnemyRig rig = LiveRig(Prefab(i), spawned);
                yield return null;
                foreach (string slot in new[] { "Torso", "Sleeve_R", "Hips", "Thigh_R", "Shin_R" })
                {
                    string s = SpriteName(rig, slot);
                    if (s == null) continue;
                    Assert.IsFalse(s == "torso_m" || s == "torso_f" || s == "sleeve" || s == "hips" || s == "thigh" || s == "shin",
                        "Enemy" + i + " " + slot + " uses the crew uniform sprite " + s);
                }
                Assert.IsNotNull(SpriteName(rig, "Head"), "Enemy" + i + " head");
                Assert.IsNotNull(SpriteName(rig, "Torso"), "Enemy" + i + " torso");
            }
        }

        [UnityTest]
        public IEnumerator HumanUniforms_NpcRaiderAndSecretAgent()
        {
            EnemyRig npc = LiveRig(Prefab(1), spawned), raider = LiveRig(Prefab(2), spawned), agent = LiveRig(Prefab(3), spawned);
            yield return null;
            StringAssert.StartsWith("torso_hoodie", SpriteName(npc, "Torso"));
            StringAssert.StartsWith("torso_raider", SpriteName(raider, "Torso"));
            Assert.AreEqual("sleeve_raider", SpriteName(raider, "Sleeve_R"));
            StringAssert.StartsWith("torso_suit", SpriteName(agent, "Torso"));
            Assert.AreEqual("glasses_agent", SpriteName(agent, "HeadGear"), "Secret agent wears black sunglasses");
            Assert.AreEqual("shoe_dress", SpriteName(agent, "Foot_R"));
        }

        [UnityTest]
        public IEnumerator Zombies_GrayCorpseSkin_FeralFace_TornBloodyClothes()
        {
            for (int i = 4; i <= 6; i++)
            {
                EnemyRig rig = LiveRig(Prefab(i), spawned);
                yield return null;
                Color skin = rig.enemyLibrary.SkinColorOf(EnemySkinColor.CorpseGray);
                Assert.AreEqual(skin, rig.Part("Head").color, "Enemy" + i + " head is not corpse gray");
                Color.RGBToHSV(skin, out float hue, out float sat, out float val);
                Assert.Less(sat, 0.2f, "Corpse gray must be desaturated");
                Assert.AreEqual("head_zombie", SpriteName(rig, "Head"));
                Assert.AreEqual("teeth_zombie", SpriteName(rig, "Face"), "Zombie has a snarling open mouth");
                StringAssert.Contains("_torn", SpriteName(rig, "Torso"));
                StringAssert.Contains("_torn", SpriteName(rig, "Thigh_R"));
            }
        }

        [UnityTest]
        public IEnumerator Aliens_BlackEyes_GraySkin_NoHair_NoUniform_TallAndLanky()
        {
            EnemyRig human = LiveRig(Prefab(1), spawned);
            for (int i = 7; i <= 9; i++)
            {
                EnemyRig rig = LiveRig(Prefab(i), spawned);
                yield return null;
                EnemyPartLibrary lib = rig.enemyLibrary;
                Assert.AreEqual(lib.EyeColorOf(EnemyEyeColor.Black), rig.Part("Eye_L").color);
                Assert.AreEqual(lib.SkinColorOf(EnemySkinColor.AlienGray), rig.Part("Head").color);
                Assert.IsNull(SpriteName(rig, "HairFront"));
                Assert.IsNull(SpriteName(rig, "HairBack"));
                Assert.AreEqual(lib.SkinColorOf(EnemySkinColor.AlienGray), rig.Part("Torso").color, "Alien torso is bare skin");
                Assert.AreEqual("foot_alien", SpriteName(rig, "Foot_R"));
                Assert.Greater(rig.Bone("Hips").localPosition.y, human.Bone("Hips").localPosition.y * 1.15f, "Aliens are tall (long legs)");
                Assert.Less(rig.PartTransform("UpperArm_R").localScale.x, 0.8f, "Aliens are lean (thin limbs)");
            }
        }

        [UnityTest]
        public IEnumerator Demons_HornsSpikesTalonsTeeth_AndSpecColours()
        {
            for (int i = 10; i <= 12; i++)
            {
                EnemyRig rig = LiveRig(Prefab(i), spawned);
                yield return null;
                EnemyAppearance a = rig.look;
                StringAssert.StartsWith("horns_", SpriteName(rig, "HeadGear"));
                Assert.AreEqual("spikes_torso", SpriteName(rig, "Spikes"));
                Assert.AreEqual("spikes_arm", SpriteName(rig, "ForearmOver_L"));
                Assert.IsNull(SpriteName(rig, "ForearmOver_R"), "Spikes are asymmetric");
                Assert.AreEqual("hand_talon", SpriteName(rig, "Hand_R"));
                Assert.AreEqual("foot_talon", SpriteName(rig, "Foot_R"));
                Assert.AreEqual("teeth_demon", SpriteName(rig, "Face"));
                Assert.Contains(a.eyes, EnemyAppearance.DemonEyes);
                Assert.Contains(a.skin, EnemyAppearance.DemonSkins);
            }
            Assert.AreEqual("armor_obsidian", SpriteName(LiveRig(Prefab(10), spawned), "Armor"));
            Assert.AreEqual("armor_bandolier", SpriteName(LiveRig(Prefab(11), spawned), "Armor"));
            Assert.IsNull(SpriteName(LiveRig(Prefab(12), spawned), "Armor"), "Third demon wears no uniform");
        }

        [UnityTest]
        public IEnumerator TentacleBeasts_EightTentacles_FourToEightEyes_OneToFourMouths()
        {
            for (int i = 13; i <= 15; i++)
            {
                EnemyRig rig = LiveRig(Prefab(i), spawned);
                yield return null;
                int tentacleSegs = 0, eyes = 0, mouths = 0;
                foreach (string t in EnemyLook.Tentacles)
                    for (int k = 1; k <= 3; k++) if (SpriteName(rig, EnemyLook.Segment(t, k)) != null) tentacleSegs++;
                for (int k = 1; k <= EnemyLook.MaxBeastEyes; k++) if (SpriteName(rig, "BeastEye_" + k) != null) eyes++;
                for (int k = 1; k <= EnemyLook.MaxBeastMouths; k++) if (SpriteName(rig, "BeastMouth_" + k) != null) mouths++;
                Assert.AreEqual(24, tentacleSegs, "Enemy" + i + ": 8 tentacles x 3 segments");
                Assert.AreEqual(rig.look.eyeCount, eyes);
                Assert.AreEqual(rig.look.mouthCount, mouths);
                Assert.That(eyes, Is.InRange(4, 8));
                Assert.That(mouths, Is.InRange(1, 4));
                Assert.AreEqual(rig.enemyLibrary.EyeColorOf(rig.look.eyes), rig.Part("BeastEye_1").color);
            }
        }

        [Test]
        public void EveryOptionCombination_HasArt()
        {
            EnemyPartLibrary lib = Prefab(1).GetComponentInChildren<EnemyRig>().enemyLibrary;
            foreach (string view in new[] { "", "_side", "_back" })
            {
                foreach (DemonHorns h in EnemyAppearance.DemonHornKinds) Assert.IsTrue(lib.Has(EnemyLook.HornSprite(h) + view), "horns " + h + view);
                foreach (EnemyHairStyle h in EnemyAppearance.DemonHair) if (EnemyLook.HairSprite(h) != null) Assert.IsTrue(lib.Has(EnemyLook.HairSprite(h) + view), "hair " + h + view);
                foreach (AlienHead a in (AlienHead[])Enum.GetValues(typeof(AlienHead))) Assert.IsTrue(lib.Has("head_alien_" + a.ToString().ToLowerInvariant() + view), "alien " + a + view);
                Assert.IsTrue(lib.Has("hair_caterpillar" + view));
                Assert.IsTrue(lib.Has("beast_body" + view));
            }
            foreach (EnemyTop t in new[] { EnemyTop.TShirt, EnemyTop.LongSleeve, EnemyTop.Hoodie, EnemyTop.RaiderArmor, EnemyTop.AgentSuit })
                foreach (string g in new[] { "m", "f" })
                {
                    Assert.IsTrue(lib.Has("torso_" + EnemyLook.TopKey(t) + "_" + g), t + " " + g);
                    Assert.IsTrue(lib.Has("torso_" + EnemyLook.TopKey(t) + "_" + g + "_back"), t + " " + g + " back");
                }
            foreach (EnemyTop t in EnemyAppearance.NpcTops)
                foreach (string g in new[] { "m", "f" }) Assert.IsTrue(lib.Has("torso_" + EnemyLook.TopKey(t) + "_" + g + "_torn"), "torn " + t + " " + g);
            foreach (EnemyShoes s in new[] { EnemyShoes.Sneakers, EnemyShoes.Boots, EnemyShoes.Loafers, EnemyShoes.RaiderBoots, EnemyShoes.DressShoes })
                Assert.IsTrue(lib.Has(EnemyLook.ShoeSprite(s)), "shoe " + s);
            foreach (EnemyEyeColor e in (EnemyEyeColor[])Enum.GetValues(typeof(EnemyEyeColor))) Assert.AreNotEqual(Color.magenta, lib.EyeColorOf(e), "eye " + e);
            foreach (EnemySkinColor s in (EnemySkinColor[])Enum.GetValues(typeof(EnemySkinColor))) Assert.AreNotEqual(Color.magenta, lib.SkinColorOf(s), "skin " + s);
        }

        // ---------------------------------------------------------------- 8-way views (crew features carried over)

        [UnityTest]
        public IEnumerator HumansAndZombies_ShowBackOfHeadMovingUp_ProfileMovingSideways()
        {
            foreach (int i in new[] { 1, 4 })
            {
                ScriptedCharacterInput input;
                EnemyController e = Spawn(i, Vector3.zero, out input);
                input.move = Vector2.up;
                yield return Seconds(0.25f);
                Assert.AreEqual(CharacterDirection.Up, e.rig.Direction);
                Assert.AreEqual("head_back", SpriteName(e.rig, "Head"), "Enemy" + i + " moving up shows the back of the head");
                Assert.IsNull(SpriteName(e.rig, "Eye_L"));
                Assert.IsNull(SpriteName(e.rig, "Face"));
                input.move = Vector2.right;
                yield return Seconds(0.25f);
                Assert.AreEqual(CharacterDirection.Right, e.rig.Direction);
                StringAssert.EndsWith("_side", SpriteName(e.rig, "Head"), "Enemy" + i + " moving right shows a profile");
                Assert.AreEqual(1, e.rig.Facing);
                input.move = Vector2.left;
                yield return Seconds(0.25f);
                Assert.AreEqual(-1, e.rig.Facing, "Moving left mirrors the profile");
                input.move = Vector2.down;
                yield return Seconds(0.25f);
                Assert.AreEqual(i == 4 ? "head_zombie" : "head", SpriteName(e.rig, "Head"));
            }
        }

        [UnityTest]
        public IEnumerator FarLimbs_TuckBehindTheBody_LikeCrew()
        {
            ScriptedCharacterInput input;
            EnemyController e = Spawn(1, Vector3.zero, out input);
            input.move = new Vector2(1f, -1f).normalized; // down-right: near side is rig _L
            yield return Seconds(0.25f);
            int torso = e.rig.Part("Torso").sortingOrder;
            Assert.Less(e.rig.Part("UpperArm_R").sortingOrder, torso, "far arm behind torso");
            Assert.Greater(e.rig.Part("Hand_L").sortingOrder, torso, "near hand in front of torso");
            Assert.Greater(e.rig.Part("HeadGear").sortingOrder, e.rig.Part("HairFront").sortingOrder);
        }

        // ---------------------------------------------------------------- agency

        [UnityTest]
        public IEnumerator Animator_HasEveryAgencyState_ForEveryType()
        {
            foreach (int i in new[] { 1, 4, 7, 10, 13 })
            {
                ScriptedCharacterInput input;
                EnemyController e = Spawn(i, new Vector3(i * 3f, 0f, 0f), out input);
                yield return null;
                foreach (string s in States)
                    Assert.IsTrue(e.animator.HasState(0, Animator.StringToHash(s)), "Enemy" + i + " animator is missing " + s);
            }
        }

        [UnityTest]
        public IEnumerator EachTypePlaysItsOwnClips()
        {
            string[] expectWalk = { "Walk", "Zombie_Walk", "Alien_Walk", "Demon_Walk", "Beast_Walk" };
            for (int t = 0; t < 5; t++)
            {
                ScriptedCharacterInput input;
                EnemyController e = Spawn(t * 3 + 1, new Vector3(t * 4f, 0f, 6f), out input);
                input.move = Vector2.right;
                yield return WaitForState(e.animator, "Walk");
                yield return Seconds(0.2f);
                AnimatorClipInfo[] info = e.animator.GetCurrentAnimatorClipInfo(0);
                Assert.IsNotEmpty(info);
                Assert.AreEqual(expectWalk[t], info[0].clip.name, (EnemyType)t + " walk clip");
                input.move = Vector2.zero;
            }
        }

        [Test]
        public void ClipLengths_MatchGameplayLocks()
        {
            foreach (EnemyType t in (EnemyType[])Enum.GetValues(typeof(EnemyType)))
            {
                EnemyStats s = EnemyStats.For(t);
                string prefix = t == EnemyType.Human ? "" : t == EnemyType.TentacleBeast ? "Beast_" : t + "_";
                AnimationClip attack = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/ClosingCrew/Art/Enemies/Animations/" + prefix + "Attack.anim");
                AnimationClip dodge = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/ClosingCrew/Art/Enemies/Animations/" + prefix + "Dodge.anim");
                Assert.IsNotNull(attack, t + " attack clip");
                Assert.IsNotNull(dodge, t + " dodge clip");
                Assert.AreEqual(s.attackLockTime, attack.length, 0.02f, t + " attack lock vs clip");
                Assert.AreEqual(s.dodgeDuration, dodge.length, 0.02f, t + " dodge duration vs clip");
            }
        }

        [UnityTest]
        public IEnumerator Idle_WithNoInput()
        {
            ScriptedCharacterInput input;
            EnemyController e = Spawn(2, Vector3.zero, out input);
            Vector3 start = e.transform.position;
            yield return Seconds(0.4f);
            Assert.AreEqual(EnemyController.EnemyState.Idle, e.State);
            Assert.IsTrue(InState(e.animator, "Idle"));
            Assert.Less(Flat(e.transform.position - start).magnitude, 0.05f);
        }

        [UnityTest]
        public IEnumerator Moves_InAllEightDirections_ForEveryType()
        {
            Vector2[] dirs =
            {
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0), new Vector2(1, -1),
                new Vector2(0, -1), new Vector2(-1, -1), new Vector2(-1, 0), new Vector2(-1, 1),
            };
            foreach (int i in new[] { 1, 13 })
            {
                ScriptedCharacterInput input;
                EnemyController e = Spawn(i, new Vector3(i, 0f, 0f), out input);
                yield return null;
                foreach (Vector2 d in dirs)
                {
                    Vector2 n = d.normalized;
                    input.move = n;
                    Vector3 start = e.transform.position;
                    yield return Seconds(0.25f);
                    Vector3 moved = Flat(e.transform.position - start);
                    Vector3 want = Flat(CrewMemberInput.ToWorld(n)).normalized;
                    Assert.Greater(moved.magnitude, 0.3f, "Enemy" + i + " did not move " + d);
                    Assert.Less(Vector3.Angle(moved, want), 8f, "Enemy" + i + " moved off-axis for " + d);
                    Assert.AreEqual(EnemyController.EnemyState.Walk, e.State);
                }
                input.move = Vector2.zero;
            }
        }

        [UnityTest]
        public IEnumerator Attack_DamagesCrewInFront_NotBehind()
        {
            ScriptedCharacterInput input;
            EnemyController e = Spawn(10, Vector3.zero, out input);
            Vector3 right = Flat(CrewMemberInput.ToWorld(Vector2.right)).normalized;
            Health front = CrewTarget(right * 1.2f), behind = CrewTarget(-right * 1.2f);
            input.move = Vector2.right;
            yield return null;
            input.move = Vector2.zero;
            input.attackHeld = true;
            yield return WaitForState(e.animator, "Attack");
            input.attackHeld = false;
            yield return Seconds(e.stats.attackLockTime + 0.1f);
            Assert.Less(front.current, front.max, "Target in front not hit");
            Assert.AreEqual(behind.max, behind.current, "Target behind was hit");
            Assert.Greater(e.HitsLanded, 0);
        }

        [UnityTest]
        public IEnumerator Dodge_DashesFastAndIsInvulnerable()
        {
            ScriptedCharacterInput input;
            EnemyController e = Spawn(7, Vector3.zero, out input);
            yield return null;
            Vector3 start = e.transform.position;
            input.move = Vector2.right;
            input.dodge = true;
            yield return null;
            Assert.IsTrue(e.IsDodging);
            Assert.IsTrue(e.health.invulnerable);
            yield return WaitForState(e.animator, "Dodge");
            float hp = e.health.current;
            e.health.TakeDamage(3f, null);
            Assert.AreEqual(hp, e.health.current, "Took damage while dodging");
            yield return Seconds(e.stats.dodgeDuration + 0.05f);
            float dist = Flat(e.transform.position - start).magnitude;
            Assert.Greater(dist, e.stats.moveSpeed * e.stats.dodgeDuration * 1.5f, "Dodge is not faster than walking");
            Assert.IsFalse(e.health.invulnerable);
        }

        [UnityTest]
        public IEnumerator AI_ChasesAndAttacksCrew()
        {
            GameObject go = Track(Object.Instantiate(Prefab(4), Vector3.zero, Quaternion.identity));
            EnemyController e = go.GetComponent<EnemyController>();
            Health crew = CrewTarget(new Vector3(4f, 0f, 0f));
            e.SetMode(EnemyController.ControlMode.AI);
            float end = Time.time + 6f;
            while (crew.current >= crew.max && Time.time < end) yield return null;
            Assert.Less(crew.current, crew.max, "Zombie never reached and hit the crew target");
            Assert.AreSame(crew, e.Target);
        }

        [UnityTest]
        public IEnumerator AI_DodgesACrewSwing()
        {
            GameObject crewGo = Track(Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Characters/Character1.prefab"), Vector3.zero, Quaternion.identity));
            CrewMemberInput crew = crewGo.GetComponent<CrewMemberInput>();
            ScriptedCharacterInput crewInput = crew.UseScriptedInput();
            Vector3 right = Flat(CrewMemberInput.ToWorld(Vector2.right)).normalized;
            GameObject go = Track(Object.Instantiate(Prefab(8), right * 1.3f, Quaternion.identity));
            EnemyController e = go.GetComponent<EnemyController>();
            e.stats.dodgeChance = 1f;
            e.stats.attackRange = 0.1f; // not committed to its own swing (a mid-swing enemy cannot dodge)
            e.SetMode(EnemyController.ControlMode.AI);
            crewInput.move = Vector2.right;
            yield return null;
            crewInput.move = Vector2.zero;
            yield return Seconds(0.3f);
            crewInput.attackHeld = true;
            yield return Seconds(0.2f);
            crewInput.attackHeld = false;
            Assert.Greater(e.DodgesStarted, 0, "Alien with 100% dodge chance did not dodge the swing");
        }

        [UnityTest]
        public IEnumerator Death_PlaysDeathAndStops_HitFlashOnDamage()
        {
            ScriptedCharacterInput input;
            EnemyController e = Spawn(13, Vector3.zero, out input);
            yield return null;
            e.health.TakeDamage(1f, null);
            yield return null;
            Assert.IsTrue(e.rig.IsFlashing, "No hit flash");
            e.health.TakeDamage(999f, null);
            yield return WaitForState(e.animator, "Death");
            Assert.AreEqual(EnemyController.EnemyState.Dead, e.State);
            Vector3 p = e.transform.position;
            input.move = Vector2.right;
            yield return Seconds(0.3f);
            Assert.Less(Flat(e.transform.position - p).magnitude, 0.01f, "Dead enemy moved");
            e.Revive();
            yield return Seconds(0.3f);
            Assert.AreEqual(EnemyController.EnemyState.Walk, e.State);
        }

        // ---------------------------------------------------------------- revision regression tests (EnemyEvaluationReport)

        static float Luminance(Color c)
        {
            Color l = c.linear;
            return 0.2126f * l.r + 0.7152f * l.g + 0.0722f * l.b;
        }

        static float Contrast(Color a, Color b)
        {
            float la = Luminance(a), lb = Luminance(b);
            return (Mathf.Max(la, lb) + 0.05f) / (Mathf.Min(la, lb) + 0.05f);
        }

        [Test]
        public void D1_EveryEnemyBody_ContrastsWithTheGameGround_AndHasAnAura()
        {
            Color ground = new Color(0.12f, 0.13f, 0.12f); // StoreBuilder outdoor ground
            for (int i = 1; i <= 15; i++)
            {
                EnemyRig rig = Prefab(i).GetComponentInChildren<EnemyRig>();
                EnemyAppearance a = rig.look;
                Color body = rig.enemyLibrary.SkinColorOf(a.skin);
                if (a.top == EnemyTop.AgentSuit || a.top == EnemyTop.ObsidianArmor) continue; // clothes, not skin, fill the body
                Assert.GreaterOrEqual(Contrast(body, ground), 1.5f, "Enemy" + i + " " + a.skin + " body sinks into the ground");
                SpriteRenderer aura = rig.Part("Backlight");
                Assert.IsNotNull(aura.sprite, "Enemy" + i + " has no aura");
                Assert.That(aura.color.a, Is.InRange(0.05f, 0.4f), "aura must stay faint");
                Assert.Less(aura.sortingOrder, rig.Part("HairBack").sortingOrder, "aura draws behind the whole enemy");
            }
            foreach (EnemySkinColor s in EnemyAppearance.DemonSkins)
                Assert.GreaterOrEqual(Contrast(Prefab(1).GetComponentInChildren<EnemyRig>().enemyLibrary.SkinColorOf(s), ground), 1.5f, "demon " + s);
            foreach (EnemySkinColor s in EnemyAppearance.BeastSkins)
                Assert.GreaterOrEqual(Contrast(Prefab(1).GetComponentInChildren<EnemyRig>().enemyLibrary.SkinColorOf(s), ground), 1.5f, "beast " + s);
        }

        [Test]
        public void D1_Validate_RejectsBlackEyesOnBlackSkin()
        {
            EnemyAppearance demon = EnemyAppearance.Presets[10].Clone();
            demon.skin = EnemySkinColor.DemonBlack;
            demon.eyes = EnemyEyeColor.Black;
            Assert.IsNotEmpty(demon.Validate());
            demon.eyes = EnemyEyeColor.Yellow;
            Assert.IsEmpty(demon.Validate());
        }

        [UnityTest]
        public IEnumerator D2_BeastFacingTheCamera_IsLayeredSymmetrically()
        {
            EnemyRig rig = LiveRig(Prefab(14), spawned);
            yield return null;
            foreach (CharacterDirection d in new[] { CharacterDirection.Down, CharacterDirection.Up })
            {
                rig.Direction = d;
                foreach (string pair in new[] { "TArmA", "TArmB", "TLegA", "TLegB" })
                {
                    SpriteRenderer l = rig.Part(pair + "_L_1"), r = rig.Part(pair + "_R_1");
                    Assert.AreEqual(l.sortingOrder, r.sortingOrder, d + " " + pair + " layered unevenly");
                    Assert.AreEqual(l.color, r.color, d + " " + pair + " shaded unevenly");
                }
                Assert.Less(rig.Part("TArmA_L_1").sortingOrder, rig.Part("Torso").sortingOrder, "arms grow from behind the body");
                Assert.Less(rig.Part("TArmA_R_1").sortingOrder, rig.Part("BeastEye_1").sortingOrder, "no arm covers an eye");
            }
            rig.Direction = CharacterDirection.Right;
            Assert.AreNotEqual(rig.Part("TArmA_L_1").sortingOrder, rig.Part("TArmA_R_1").sortingOrder, "profiles still layer near over far");
        }

        [Test]
        public void D3_ZombieReach_IsForeshortenedFacingTheCamera()
        {
            foreach (EnemyController.EnemyState st in new[] { EnemyController.EnemyState.Idle, EnemyController.EnemyState.Attack, EnemyController.EnemyState.Walk })
            {
                Assert.Less(EnemyController.LimbSwingFor(EnemyType.Zombie, st, CharacterDirection.Down), 0.5f, "zombie " + st + " facing the camera");
                Assert.AreEqual(1f, EnemyController.LimbSwingFor(EnemyType.Zombie, st, CharacterDirection.Right), "zombie " + st + " in profile");
            }
            Assert.AreEqual(1f, EnemyController.LimbSwingFor(EnemyType.Human, EnemyController.EnemyState.Attack, CharacterDirection.Down), "a human swing is not damped");
        }

        [UnityTest]
        public IEnumerator D4_Corpse_IsNotSolid_AndDespawns()
        {
            Assert.Greater(Prefab(1).GetComponent<EnemyController>().despawnDelay, 0f, "game prefabs despawn their corpses");
            ScriptedCharacterInput input;
            EnemyController e = Spawn(4, Vector3.zero, out input);
            e.despawnDelay = 0.4f;
            yield return null;
            e.health.TakeDamage(999f, null);
            yield return null;
            Assert.IsFalse(e.GetComponent<CharacterController>().enabled, "a corpse still blocks movement");
            Assert.IsFalse(e.rig.Part("Backlight").gameObject.activeSelf, "a corpse keeps its living-threat aura");
            yield return Seconds(0.6f);
            Assert.IsTrue(e == null, "corpse was not despawned");
        }

        [UnityTest]
        public IEnumerator D4_Revive_ResetsEverything()
        {
            GameObject go = Track(Object.Instantiate(Prefab(1), Vector3.zero, Quaternion.identity));
            EnemyController e = go.GetComponent<EnemyController>();
            e.despawnDelay = 0f;
            Health crew = CrewTarget(Flat(CrewMemberInput.ToWorld(Vector2.right)).normalized * 1.2f);
            e.SetMode(EnemyController.ControlMode.AI);
            yield return Seconds(0.5f);
            Assert.AreSame(crew, e.Target);
            e.health.TakeDamage(999f, null);
            yield return null;
            e.Revive();
            Assert.IsNull(e.Target);
            Assert.IsTrue(e.GetComponent<CharacterController>().enabled);
            Assert.AreEqual(e.stats.maxHealth, e.health.current);
            Assert.IsFalse(e.rig.IsFlashing);
            yield return null;
            Assert.AreNotEqual(EnemyController.EnemyState.Dead, e.State);
        }

        [UnityTest]
        public IEnumerator D5_AISwing_IsTelegraphed_FacingLockedAndFeetPlanted()
        {
            GameObject go = Track(Object.Instantiate(Prefab(4), Vector3.zero, Quaternion.identity));
            EnemyController e = go.GetComponent<EnemyController>();
            Vector3 right = Flat(CrewMemberInput.ToWorld(Vector2.right)).normalized;
            Health crew = CrewTarget(right * 1.0f);
            e.SetMode(EnemyController.ControlMode.AI);
            float end = Time.time + 3f;
            while (e.State != EnemyController.EnemyState.Attack && Time.time < end) yield return null;
            Assert.AreEqual(EnemyController.EnemyState.Attack, e.State, "zombie never swung");
            Vector3 facing = e.WorldFacing, pos = e.transform.position;
            crew.transform.position = -right * 1.0f; // sidestep behind it during the wind-up
            yield return Seconds(e.stats.hitDelay + 0.05f);
            Assert.Less(Vector3.Angle(facing, e.WorldFacing), e.windUpTurnRate * (e.stats.hitDelay + 0.1f) + 1f, "swing snapped to the target");
            Assert.AreEqual(crew.max, crew.current, "a sidestep behind the zombie should dodge its telegraphed swing");
            Assert.Less(Flat(e.transform.position - pos).magnitude, 0.05f, "feet slid during the swing");
        }

        [UnityTest]
        public IEnumerator SC3_AIDodge_ActuallyAvoidsTheCrewHit()
        {
            GameObject crewGo = Track(Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Characters/Character1.prefab"), Vector3.zero, Quaternion.identity));
            CrewMemberInput crew = crewGo.GetComponent<CrewMemberInput>();
            ScriptedCharacterInput crewInput = crew.UseScriptedInput();
            Vector3 right = Flat(CrewMemberInput.ToWorld(Vector2.right)).normalized;
            GameObject go = Track(Object.Instantiate(Prefab(7), right * 1.2f, Quaternion.identity));
            EnemyController e = go.GetComponent<EnemyController>();
            e.stats.dodgeChance = 1f;
            e.stats.attackRange = 0.1f; // never swings itself, so only its dodge is measured
            e.SetMode(EnemyController.ControlMode.AI);
            crewInput.move = Vector2.right;
            yield return null;
            crewInput.move = Vector2.zero;
            yield return Seconds(0.1f);
            float hp = e.health.current;
            crewInput.attackHeld = true;
            yield return null;
            crewInput.attackHeld = false;
            yield return Seconds(0.5f);
            Assert.Greater(e.DodgesStarted, 0);
            Assert.AreEqual(hp, e.health.current, "the dodge did not avoid the crew swing");
        }

        [UnityTest]
        public IEnumerator D10_CrewAppearance_NeverOverwritesAnEnemy()
        {
            EnemyRig rig = LiveRig(Prefab(10), spawned);
            yield return null;
            rig.ApplyAppearance(CharacterAppearance.Presets[0]); // e.g. a CharacterEditor bound to the wrong rig
            Assert.AreEqual("head_demon", SpriteName(rig, "Head"));
            StringAssert.StartsWith("horns_", SpriteName(rig, "HeadGear"));
        }

        [Test]
        public void SA3_AlienVariants_DifferInHeight()
        {
            float a = EnemyAppearance.Presets[6].bodyScale, b = EnemyAppearance.Presets[7].bodyScale, c = EnemyAppearance.Presets[8].bodyScale;
            Assert.Less(a, b);
            Assert.Less(b, c);
            Assert.AreEqual(c, Prefab(9).GetComponentInChildren<EnemyRig>().Bone("Bob").localScale.y, 0.001f);
        }

        // ---------------------------------------------------------------- night events use the generated prefabs

        static readonly EnemyDef[] EventDefs = { GameConfig.Protester, GameConfig.RivalCrew, GameConfig.Zombie, GameConfig.AlienTrooper, GameConfig.TentacleBeast };

        [Test]
        public void Events_PrefabSetInResources_MapsEveryEventEnemy()
        {
            EnemyPrefabSet set = EnemyPrefabSet.Load();
            Assert.IsNotNull(set, "Resources/EnemyPrefabSet missing: the game cannot load the generated enemies");
            EnemyType[] expect = { EnemyType.Human, EnemyType.Human, EnemyType.Zombie, EnemyType.Alien, EnemyType.TentacleBeast };
            for (int i = 0; i < EventDefs.Length; i++)
            {
                GameObject[] options = set.For(EventDefs[i]);
                Assert.IsNotEmpty(options, EventDefs[i].name + " has no prefab");
                foreach (GameObject o in options)
                {
                    Assert.IsNotNull(o, EventDefs[i].name + " null prefab");
                    Assert.AreEqual(expect[i], o.GetComponent<EnemyController>().enemyType, EventDefs[i].name);
                }
            }
            Assert.AreEqual(3, set.demons.Length);
        }

        [Test]
        public void Events_RandomNpcLooks_AreAlwaysValid()
        {
            System.Random rng = new System.Random(7);
            for (int i = 0; i < 200; i++)
            {
                foreach (EnemyType t in new[] { EnemyType.Human, EnemyType.Zombie })
                {
                    EnemyAppearance a = EnemyAppearance.RandomNpc(t, rng);
                    Assert.IsEmpty(a.Validate(), t + ": " + string.Join("; ", a.Validate().ToArray()));
                }
            }
        }

        [UnityTest]
        public IEnumerator Events_EnemySpawn_UsesTheGeneratedBody()
        {
            foreach (EnemyDef def in EventDefs)
            {
                Enemy e = Enemy.Spawn(null, new Vector3(UnityEngine.Random.Range(-5f, 5f), 0f, 8f), def, def == GameConfig.TentacleBeast);
                Track(e.gameObject);
                yield return null;
                Assert.IsNotNull(e.Body, def.name + " spawned the primitive fallback");
                Assert.AreEqual(EnemyController.ControlMode.Puppet, e.Body.mode);
                Assert.Contains(e, Enemy.All);
                Health h = e.GetComponent<Health>();
                Assert.AreEqual(def.health, h.max, def.name + " keeps the prototype's balance");
                Assert.AreEqual(Team.Enemy, h.team);
                Assert.AreEqual(1, e.GetComponents<Health>().Length, "one Health per enemy");
                Assert.IsFalse(e.GetComponent<CharacterController>().enabled, "the brain moves the enemy, not the CharacterController");
                Assert.IsEmpty(e.GetComponentsInChildren<CrewMemberInput>(true));
                Assert.IsEmpty(e.Body.rig.look.Validate(), def.name + " look");
            }
        }

        [UnityTest]
        public IEnumerator Events_PuppetBody_WalksAttacksFlashesAndDies()
        {
            Enemy e = Enemy.Spawn(null, Vector3.zero, GameConfig.Zombie, false);
            Track(e.gameObject);
            EnemyController body = e.Body;
            yield return null;
            Vector3 right = Flat(CrewMemberInput.ToWorld(Vector2.right)).normalized;
            float end = Time.time + 0.5f;
            while (Time.time < end) { e.transform.position += right * 2.5f * Time.deltaTime; yield return null; }
            Assert.AreEqual(EnemyController.EnemyState.Walk, body.State, "moving body does not walk");
            Assert.AreEqual(CharacterDirection.Right, body.rig.Direction);
            yield return WaitForState(body.animator, "Walk");
            body.PuppetAttack(e.transform.position - right);
            yield return null;
            Assert.AreEqual(EnemyController.EnemyState.Attack, body.State);
            Assert.AreEqual(CharacterDirection.Left, body.rig.Direction, "faces what it attacks");
            yield return WaitForState(body.animator, "Attack");
            e.GetComponent<Health>().ReceiveHit(0.5f, Team.Crew, null);
            yield return null;
            Assert.IsTrue(body.rig.IsFlashing);
            e.GetComponent<Health>().ReceiveHit(99f, Team.Crew, null);
            yield return WaitForState(body.animator, "Death");
            Assert.IsFalse(e.IsAlive);
            yield return Seconds(1.7f);
            Assert.IsTrue(e == null, "prototype brain did not clear the corpse");
        }

        [UnityTest]
        public IEnumerator Events_PuppetBody_EvadesACrewSwing()
        {
            GameObject crewGo = Track(Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Characters/Character1.prefab"), Vector3.zero, Quaternion.identity));
            ScriptedCharacterInput crewInput = crewGo.GetComponent<CrewMemberInput>().UseScriptedInput();
            Vector3 right = Flat(CrewMemberInput.ToWorld(Vector2.right)).normalized;
            Enemy e = Enemy.Spawn(null, right * 1.2f, GameConfig.AlienTrooper, false);
            Track(e.gameObject);
            e.Body.stats.dodgeChance = 1f;
            crewInput.move = Vector2.right;
            yield return null;
            crewInput.move = Vector2.zero;
            yield return Seconds(0.1f);
            crewInput.attackHeld = true;
            yield return null;
            crewInput.attackHeld = false;
            yield return Seconds(0.5f);
            Assert.Greater(e.Body.DodgesStarted, 0, "puppet body never evaded");
            Assert.Greater(Flat(e.transform.position).magnitude, 1.5f, "the evade did not move the enemy away");
        }

        // ---------------------------------------------------------------- review scene

        [UnityTest]
        public IEnumerator ReviewScene_ArrangesTypesInRows_VariantsSideBySide()
        {
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath), "EnemyReview.unity missing");
            AsyncOperation op = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath,
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Additive));
            while (!op.isDone) yield return null;
            UnityEngine.SceneManagement.Scene scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(ScenePath);
            try
            {
                EnemyReviewDirector director = null;
                foreach (GameObject root in scene.GetRootGameObjects())
                    if (director == null) director = root.GetComponentInChildren<EnemyReviewDirector>();
                Assert.IsNotNull(director, "No EnemyReviewDirector in the review scene");
                Assert.AreEqual(15, director.enemies.Count);
                Vector3 right = Quaternion.Euler(0f, 45f, 0f) * Vector3.right, fwd = Quaternion.Euler(0f, 45f, 0f) * Vector3.forward;
                for (int t = 0; t < 5; t++)
                {
                    float rowDepth = Vector3.Dot(director.enemies[t * 3].transform.position, fwd);
                    for (int v = 0; v < 3; v++)
                    {
                        EnemyController e = director.enemies[t * 3 + v];
                        Assert.AreEqual("Enemy" + (t * 3 + v + 1), e.name);
                        Assert.AreEqual((EnemyType)t, e.enemyType);
                        Assert.AreEqual(rowDepth, Vector3.Dot(e.transform.position, fwd), 0.05f, "variants of a type share a row");
                        if (v > 0)
                        {
                            float gap = Vector3.Dot(e.transform.position - director.enemies[t * 3 + v - 1].transform.position, right);
                            Assert.That(gap, Is.InRange(1.5f, 3f), "variants stand side by side");
                        }
                    }
                    if (t > 0) Assert.Greater(Vector3.Dot(director.enemies[(t - 1) * 3].transform.position, fwd), rowDepth + 1.5f, "one row per type");
                }
                director.SetHunting(true);
                yield return Seconds(0.2f);
                foreach (EnemyController e in director.enemies) Assert.AreEqual(EnemyController.ControlMode.AI, e.mode);
                director.Select(4);
                director.SetPlayerControl(true);
                Assert.AreEqual(EnemyController.ControlMode.Player, director.enemies[4].mode);
            }
            finally
            {
                UnityEngine.SceneManagement.SceneManager.UnloadSceneAsync(scene);
            }
        }
    }
}
#endif
