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
    /// Enemy Generator Pipeline acceptance tests: the 21 rigged enemy prefabs (Prefabs/Enemy/Enemy1..21: 7 types x 3
    /// variants, giant worms Enemy16-18 and synthetic robots Enemy19-21 since LEV-50), every element rule in the pipeline document, the 8-way views inherited from the crew rig, enemy agency
    /// (idle, 8-axis movement, attack, dodge) through EnemyController, the EnemyReview scene layout, and the boss size
    /// class (LEV-61: Prefabs/Enemy/Boss_&lt;Kind&gt;, EnemyPrefabSet.bosses).
    /// </summary>
    public partial class EnemyPipelineTests
    {
        const string PrefabDir = "Assets/Prefabs/Enemy/";
        const string ScenePath = "Assets/ClosingCrew/Scenes/EnemyReview.unity";
        static readonly string[] States = { "Idle", "Walk", "Attack", "Dodge", "Death" };
        const int Types = 7;
        const int Count = Types * 3;

        readonly List<Object> spawned = new List<Object>();

        static GameObject Prefab(int i) { return AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "Enemy" + i + ".prefab"); }

        /// <summary>R6 / D23: the on-screen eye colours as literal hex, so a wrong WarmEye target fails (comparing WarmEye
        /// with itself could not). Juice2 A46 takes 30 % of the saturation off purple (#8A3AC0) and cyan (#46C8FF);
        /// every other eye keeps the library colour.</summary>
        static readonly Dictionary<EnemyEyeColor, string> ExpectedEyeHex = new Dictionary<EnemyEyeColor, string>
        {
            { EnemyEyeColor.Purple, "#9A62C0" }, { EnemyEyeColor.Cyan, "#7ED8FF" },
            { EnemyEyeColor.Red, "#D8221A" }, { EnemyEyeColor.Orange, "#E8801C" }, { EnemyEyeColor.Yellow, "#ECD02A" }, { EnemyEyeColor.Blue, "#3A6AA8" },
        };

        /// <summary>R6 / D23: the worm flesh as literal hex. Juice2 A46 moves bruise purple (#80508A) to the warm #6E4A6A.</summary>
        static readonly Dictionary<EnemySkinColor, string> ExpectedWormHex = new Dictionary<EnemySkinColor, string>
        {
            { EnemySkinColor.WormSand, "#C8A46A" }, { EnemySkinColor.WormBlood, "#A8342A" }, { EnemySkinColor.WormBruise, "#6E4A6A" },
        };

        /// <summary>RGB within 1.5/255 of a literal hex (HSV round trips are not bit-exact).</summary>
        static void AssertHex(string hex, Color actual, string message)
        {
            Color want;
            Assert.IsTrue(ColorUtility.TryParseHtmlString(hex, out want), hex);
            const float tol = 1.5f / 255f;
            Assert.AreEqual(want.r, actual.r, tol, message + ": red, want " + hex + ", got #" + ColorUtility.ToHtmlStringRGB(actual));
            Assert.AreEqual(want.g, actual.g, tol, message + ": green, want " + hex + ", got #" + ColorUtility.ToHtmlStringRGB(actual));
            Assert.AreEqual(want.b, actual.b, tol, message + ": blue, want " + hex + ", got #" + ColorUtility.ToHtmlStringRGB(actual));
        }

        [Test]
        public void WarmColours_HitTheirLiteralHex()
        {
            // D23: the helpers themselves, independent of the prefabs and of the library asset's serialised colours.
            EnemyPartLibrary lib = ScriptableObject.CreateInstance<EnemyPartLibrary>();
            try
            {
                EnemyAppearance beast = Array.Find(EnemyAppearance.Presets, x => x.type == EnemyType.TentacleBeast);
                EnemyAppearance robot = Array.Find(EnemyAppearance.Presets, x => x.type == EnemyType.Robot && x.eyes == EnemyEyeColor.Cyan); // the Stalker
                Assert.IsNotNull(beast); Assert.IsNotNull(robot);
                AssertHex("#9A62C0", EnemyLook.WarmEye(lib.EyeColorOf(EnemyEyeColor.Purple), beast), "purple beast eye");
                AssertHex("#7ED8FF", EnemyLook.WarmEye(lib.EyeColorOf(EnemyEyeColor.Cyan), robot), "cyan robot eye");
                EnemyAppearance orangeEyed = new EnemyAppearance { type = EnemyType.TentacleBeast, eyes = EnemyEyeColor.Orange };
                AssertHex("#E8801C", EnemyLook.WarmEye(lib.EyeColorOf(EnemyEyeColor.Orange), orangeEyed), "orange is left alone");
                AssertHex("#6E4A6A", EnemyLook.WarmSkin(lib.SkinColorOf(EnemySkinColor.WormBruise), EnemySkinColor.WormBruise), "bruise worm");
                AssertHex("#C8A46A", EnemyLook.WarmSkin(lib.SkinColorOf(EnemySkinColor.WormSand), EnemySkinColor.WormSand), "sand worm is left alone");
            }
            finally { Object.DestroyImmediate(lib); }
        }

        [UnityTest]
        public IEnumerator BossTelegraph_FreesItsMeshesWhenDestroyed()
        {
            // D23: the zone, fill, hatch, rim and stun-ring meshes are built per boss spawn; they leaked before.
            foreach (BossKind k in BossKinds)
            {
                GameObject holder = Track(new GameObject("TelegraphHolder"));
                BossTelegraph t = BossTelegraph.Create(holder.transform, GameConfig.Boss(k).boss);
                List<Mesh> built = new List<Mesh>(t.OwnedMeshes);
                Assert.GreaterOrEqual(built.Count, 5, k + ": zone/fill, hatch, rim, stun ring and its two ink edges");
                foreach (MeshFilter f in holder.GetComponentsInChildren<MeshFilter>(true))
                    Assert.Contains(f.sharedMesh, built, k + ": " + f.name + " uses a mesh the telegraph doesn't own");
                Object.Destroy(t.gameObject);
                yield return null;
                yield return null;
                foreach (Mesh m in built) Assert.IsTrue(m == null, k + ": " + (m != null ? m.name : "a mesh") + " leaked");
                Object.Destroy(holder);
                yield return null;
            }
        }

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
        public void TwentyOnePrefabs_NamedRiggedAndAnimated_WithoutCrewMemberInput()
        {
            EnemyAppearance[] presets = EnemyAppearance.Presets;
            Assert.AreEqual(Count, presets.Length);
            Assert.AreEqual(Types, EnemyAppearance.RegularTypeCount);
            for (int i = 1; i <= Count; i++)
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
        public void SevenTypes_ThreeVariantsEach_InPrefabOrder()
        {
            EnemyAppearance[] presets = EnemyAppearance.Presets;
            for (int t = 0; t < Types; t++)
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

        [Test]
        public void Validate_RejectsOffSpecWormsAndRobots()
        {
            EnemyAppearance worm = EnemyAppearance.Presets[15].Clone();
            worm.eyeCount = 2;
            Assert.IsNotEmpty(worm.Validate(), "giant worms are eyeless");
            worm = EnemyAppearance.Presets[15].Clone();
            worm.skin = EnemySkinColor.Tan;
            Assert.IsNotEmpty(worm.Validate(), "worm flesh is sand, blood red or bruise purple");
            worm = EnemyAppearance.Presets[15].Clone();
            worm.weapon = EnemyWeapon.ArmBlade;
            Assert.IsNotEmpty(worm.Validate(), "worms carry no weapons");
            worm = EnemyAppearance.Presets[15].Clone();
            worm.plateBand = true;
            Assert.IsNotEmpty(worm.Validate(), "only robots have a plating band");
            EnemyAppearance robot = EnemyAppearance.Presets[18].Clone();
            robot.eyes = EnemyEyeColor.Brown;
            Assert.IsNotEmpty(robot.Validate(), "robot eyes glow");
            robot = EnemyAppearance.Presets[18].Clone();
            robot.skin = EnemySkinColor.CorpseGray;
            Assert.IsNotEmpty(robot.Validate(), "robots are plated steel, gunmetal or chrome");
            robot = EnemyAppearance.Presets[18].Clone();
            robot.top = EnemyTop.TShirt;
            Assert.IsNotEmpty(robot.Validate(), "robots wear no clothing");
            robot = EnemyAppearance.Presets[18].Clone();
            robot.weapon = EnemyWeapon.SpikedPipe;
            Assert.IsNotEmpty(robot.Validate(), "a robot's only weapon is its arm blade");
            robot = EnemyAppearance.Presets[18].Clone();
            robot.eyes = EnemyEyeColor.Blue;
            Assert.IsNotEmpty(robot.Validate(), "the crew's iris blue is too dark to glow: robots use cyan (WR D5)");
            robot.eyes = EnemyEyeColor.Cyan;
            Assert.IsEmpty(robot.Validate(), "cyan is a robot glow");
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

        /// <summary>Ground decals (earth, the breaching hump, a boss's shockwave, the lizard's scorch), the ground mark, the
        /// alien / demon death heap (Juice2 A20) and a boss's
        /// effects (the lizard's spray, throat and frill glow; the stun stars and dazed eyes, LEV-71): not part of the body's
        /// silhouette.</summary>
        static readonly string[] GroundSlots = { "Backlight", "DeathFx", "WormMound", "WormMoundBack", "WormTail", "WormTailDirt", "Impact", "Breath", "Scorch", "ThroatGlow", "FrillGlow" };

        static bool IsGroundOrEffect(string slot)
        {
            return Array.IndexOf(GroundSlots, slot) >= 0 || slot.StartsWith("StunStar") || slot.StartsWith("StunEye");
        }

        static bool Drawn(SpriteRenderer r) { return r != null && r.enabled && r.sprite != null && r.gameObject.activeInHierarchy; }

        /// <summary>Rect of one part's sprite in the rig's card space (the Visual's local x right / y up, feet at y = 0):
        /// independent of the billboard's stretch, depth slide and mirroring. Empty rect when the slot is not drawn.</summary>
        static Rect CardRect(EnemyRig rig, SpriteRenderer r)
        {
            if (!Drawn(r)) return Rect.zero;
            Bounds b = r.sprite.bounds;
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
            for (int i = 0; i < 4; i++)
            {
                Vector3 c = new Vector3(i % 2 == 0 ? b.min.x : b.max.x, i < 2 ? b.min.y : b.max.y, 0f);
                Vector3 p = rig.transform.InverseTransformPoint(r.transform.TransformPoint(c));
                min = Vector2.Min(min, p);
                max = Vector2.Max(max, p);
            }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        static Vector2 CardCenter(EnemyRig rig, string slot) { return CardRect(rig, rig.Part(slot)).center; }
        static float CardTop(EnemyRig rig, string slot) { return CardRect(rig, rig.Part(slot)).yMax; }

        /// <summary>Card-space bounds of every drawn body part (ground decals and the aura excluded).</summary>
        static Rect BodyCardRect(EnemyRig rig)
        {
            bool any = false;
            Rect all = Rect.zero;
            foreach (CharacterRig.NamedPart p in rig.parts)
            {
                if (!Drawn(p.renderer) || IsGroundOrEffect(p.slot)) continue;
                Rect r = CardRect(rig, p.renderer);
                all = any ? Rect.MinMaxRect(Mathf.Min(all.xMin, r.xMin), Mathf.Min(all.yMin, r.yMin), Mathf.Max(all.xMax, r.xMax), Mathf.Max(all.yMax, r.yMax)) : r;
                any = true;
            }
            return all;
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
                Assert.AreEqual(EnemyLook.WarmEye(rig.enemyLibrary.EyeColorOf(rig.look.eyes), rig.look), rig.Part("BeastEye_1").color); // Juice2 A46
                AssertHex(ExpectedEyeHex[rig.look.eyes], rig.Part("BeastEye_1").color, "Enemy" + i + " beast eye (D23: the literal target)");
            }
        }

        [UnityTest]
        public IEnumerator GiantWorms_SixRings_EyelessToothedMaw_BurrowingOutOfTheGround()
        {
            string[] jaws = { "worm_jaw_petal", null, "worm_jaw_mandible" };
            for (int i = 16; i <= 18; i++)
            {
                EnemyRig rig = LiveRig(Prefab(i), spawned);
                yield return null;
                EnemyAppearance a = rig.look;
                Assert.AreEqual(EnemyType.GiantWorm, a.type);
                Color flesh = EnemyLook.WarmSkin(rig.enemyLibrary.SkinColorOf(a.skin), a.skin); // Juice2 A46
                AssertHex(ExpectedWormHex[a.skin], flesh, "Enemy" + i + " worm flesh (D23: the literal target)");
                int rings = 0, spines = 0;
                for (int k = 1; k <= EnemyLook.WormSegments; k++)
                {
                    if (SpriteName(rig, EnemyLook.WormSeg(k)) != null) rings++;
                    if (SpriteName(rig, EnemyLook.WormSegOver(k)) != null) spines++;
                    Assert.AreEqual(flesh, rig.Part(EnemyLook.WormSeg(k)).color, "Enemy" + i + " ring " + k + " is tinted flesh");
                    Transform b = rig.Bone(EnemyLook.WormSeg(k));
                    Assert.AreSame(k == 1 ? rig.Bone("Hips") : rig.Bone(EnemyLook.WormSeg(k - 1)), b.parent, "rings chain on their own bones");
                }
                Assert.AreEqual(6, rings, "Enemy" + i + ": about 6 ring segments");
                Assert.AreEqual(a.spines ? 6 : 0, spines, "Enemy" + i + " chitin spines");
                Assert.AreSame(rig.Bone(EnemyLook.WormSeg(EnemyLook.WormSegments)), rig.Bone("WormHead").parent);
                StringAssert.StartsWith("worm_head_" + EnemyLook.WormMawKey(a.wormMaw), SpriteName(rig, "WormHead"));
                Assert.AreEqual(flesh, rig.Part("WormHead").color);
                Assert.AreEqual("worm_maw_" + EnemyLook.WormMawKey(a.wormMaw), SpriteName(rig, "WormMaw"), "big toothed maw");
                Assert.AreEqual(Color.white, rig.Part("WormMaw").color, "teeth and throat keep their own colours");
                Assert.AreEqual(jaws[i - 16], SpriteName(rig, "WormJawA"));
                Assert.AreEqual(jaws[i - 16], SpriteName(rig, "WormJawB"));
                Assert.IsNull(SpriteName(rig, "Eye_L"), "eyeless");
                Assert.IsNull(SpriteName(rig, "Eye_R"), "eyeless");
                foreach (string crew in new[] { "Head", "Torso", "Hips", "UpperArm_R", "Thigh_R", "HairFront" }) Assert.IsNull(SpriteName(rig, crew), "worm shows no crew part " + crew);
                Assert.AreEqual("worm_mound", SpriteName(rig, "WormMound"), "broken-earth lip at the base");
                Assert.AreEqual("worm_tail", SpriteName(rig, "WormTail"), "trailing body breaching the ground");
                Assert.Greater(rig.Part("WormMound").sortingOrder, rig.Part(EnemyLook.WormSeg(1)).sortingOrder, "the earth lip covers the base ring");
                Assert.Greater(rig.Part("WormMaw").sortingOrder, rig.Part("WormHead").sortingOrder);
                Assert.Contains(a.skin, EnemyAppearance.WormSkins);
            }
            Assert.AreEqual(Color.white, LiveRig(Prefab(18), spawned).Part("WormJawA").color, "chitin pincers keep their colour");
        }

        [UnityTest]
        public IEnumerator GiantWorms_FaceProfileAndBack_TailTrailsBehind()
        {
            ScriptedCharacterInput input;
            EnemyController e = Spawn(16, Vector3.zero, out input);
            input.move = Vector2.up;
            yield return Seconds(0.25f);
            StringAssert.EndsWith("_back", SpriteName(e.rig, "WormHead"), "moving up shows the back of the head");
            Assert.IsNull(SpriteName(e.rig, "WormMaw"));
            Assert.Greater(e.rig.Part("WormTail").sortingOrder, e.rig.Part("WormMound").sortingOrder, "moving away, the trailing hump is nearest the camera");
            input.move = Vector2.right;
            yield return Seconds(0.25f);
            StringAssert.EndsWith("_side", SpriteName(e.rig, "WormHead"), "moving right shows the profile");
            StringAssert.EndsWith("_side", SpriteName(e.rig, "WormMaw"));
            Assert.Less(e.rig.Part("WormTail").sortingOrder, e.rig.Part(EnemyLook.WormSeg(1)).sortingOrder, "the hump trails behind");
            // As drawn, not the DressWorm constant (WR D14b): the hump lies behind the head in the rig's facing.
            Assert.Less(CardCenter(e.rig, "WormTail").x, CardCenter(e.rig, "WormHead").x - 0.2f, "the hump trails behind the head");
            input.move = Vector2.down;
            yield return Seconds(0.25f);
            Assert.AreEqual("worm_head_petal", SpriteName(e.rig, "WormHead"));
            Assert.AreEqual("worm_maw_petal", SpriteName(e.rig, "WormMaw"), "facing the camera the maw gapes at it");
        }

        [Test]
        public void GiantWorms_BodyCurve_IsForeshortenedFacingTheCamera()
        {
            Assert.Less(EnemyController.ChainSwingFor(EnemyType.GiantWorm, EnemyController.EnemyState.Idle, CharacterDirection.Down), 0.5f);
            Assert.Less(EnemyController.ChainSwingFor(EnemyType.GiantWorm, EnemyController.EnemyState.Attack, CharacterDirection.Up), 0.5f);
            Assert.AreEqual(1f, EnemyController.ChainSwingFor(EnemyType.GiantWorm, EnemyController.EnemyState.Walk, CharacterDirection.Right));
            Assert.AreEqual(1f, EnemyController.ChainSwingFor(EnemyType.GiantWorm, EnemyController.EnemyState.Dead, CharacterDirection.Down), "the collapse is never damped");
            Assert.AreEqual(1f, EnemyController.ChainSwingFor(EnemyType.GiantWorm, EnemyController.EnemyState.Dodge, CharacterDirection.Up), "the duck into the hole is never damped");
            Assert.AreEqual(1f, EnemyController.ChainSwingFor(EnemyType.Robot, EnemyController.EnemyState.Idle, CharacterDirection.Down));
            Assert.AreEqual(1f, EnemyController.LimbSwingFor(EnemyType.GiantWorm, EnemyController.EnemyState.Walk, CharacterDirection.Down), "a worm has no crew limbs to damp");
            Assert.Less(EnemyController.LimbSwingFor(EnemyType.Robot, EnemyController.EnemyState.Walk, CharacterDirection.Down), 0.5f, "robot strides foreshorten like crew");
        }

        [UnityTest]
        public IEnumerator Robots_PlatedFrames_GlowingEyesAndCore_ClawHands()
        {
            for (int i = 19; i <= 21; i++)
            {
                EnemyRig rig = LiveRig(Prefab(i), spawned);
                yield return null;
                EnemyAppearance a = rig.look;
                EnemyPartLibrary lib = rig.enemyLibrary;
                Assert.AreEqual(EnemyType.Robot, a.type);
                Color plate = lib.SkinColorOf(a.skin), glow = EnemyLook.WarmEye(lib.EyeColorOf(a.eyes), a); // Juice2 A46
                StringAssert.StartsWith("robot_torso", SpriteName(rig, "Torso"));
                Assert.AreEqual(plate, rig.Part("Torso").color, "plating is tinted steel / gunmetal / chrome");
                Assert.AreEqual("robot_head_" + EnemyLook.RobotKey(a.robotHead), SpriteName(rig, "Head"));
                Assert.AreEqual(plate, rig.Part("Head").color);
                Assert.AreEqual("robot_eye_" + EnemyLook.RobotKey(a.robotHead), SpriteName(rig, "Eye_L"));
                Assert.AreEqual(glow, rig.Part("Eye_L").color, "eyes glow in the eye colour");
                AssertHex(ExpectedEyeHex[a.eyes], glow, "Enemy" + i + " robot eye glow (D23: the literal target)");
                Assert.AreEqual(a.robotHead == RobotHead.SkullFaceplate, SpriteName(rig, "Eye_R") != null, "only the skull faceplate has two eyes");
                Assert.AreEqual("robot_core", SpriteName(rig, "Core"), "glowing chest core");
                Assert.AreEqual(glow, rig.Part("Core").color);
                Assert.Greater(rig.Part("Core").sortingOrder, rig.Part("Torso").sortingOrder);
                Assert.AreEqual("robot_hand", SpriteName(rig, "Hand_R"), "claw hands");
                Assert.AreEqual("robot_upperarm", SpriteName(rig, "UpperArm_L"));
                Assert.AreEqual("robot_thigh", SpriteName(rig, "Thigh_R"));
                Assert.AreEqual("robot_foot", SpriteName(rig, "Foot_R"));
                Assert.IsNull(SpriteName(rig, "HairFront"), "no hair");
                Assert.IsNull(SpriteName(rig, "Face"));
                Assert.Contains(a.eyes, EnemyAppearance.RobotEyes);
                Assert.Contains(a.skin, EnemyAppearance.RobotPlating);
            }
            EnemyRig trooper = LiveRig(Prefab(19), spawned), enforcer = LiveRig(Prefab(20), spawned), stalker = LiveRig(Prefab(21), spawned);
            yield return null;
            Assert.IsNull(SpriteName(trooper, "Sleeve_R"));
            Assert.AreEqual("robot_pauldron", SpriteName(enforcer, "Sleeve_R"), "the enforcer wears pauldrons");
            Assert.Greater(enforcer.PartTransform("UpperArm_R").localScale.x, trooper.PartTransform("UpperArm_R").localScale.x, "the enforcer has thicker limbs");
            // As drawn, not the preset's bodyScale (WR D14b): the top of the enforcer's head is higher.
            Assert.Greater(CardTop(enforcer, "Head"), CardTop(trooper, "Head") + 0.05f, "the enforcer is taller");
            Assert.AreEqual("robot_armblade", SpriteName(stalker, "ForearmOver_R"), "the stalker has an arm blade");
            Assert.IsNull(SpriteName(trooper, "ForearmOver_R"));
            Assert.Less(stalker.PartTransform("UpperArm_R").localScale.x, trooper.PartTransform("UpperArm_R").localScale.x, "the stalker is lean");
        }

        [UnityTest]
        public IEnumerator Robots_ShowBackOfHeadMovingUp_ProfileMovingSideways()
        {
            ScriptedCharacterInput input;
            EnemyController e = Spawn(19, Vector3.zero, out input);
            input.move = Vector2.up;
            yield return Seconds(0.25f);
            Assert.AreEqual("robot_head_visor_back", SpriteName(e.rig, "Head"));
            Assert.IsNull(SpriteName(e.rig, "Eye_L"));
            Assert.IsNull(SpriteName(e.rig, "Eye_R"));
            Assert.IsNull(SpriteName(e.rig, "Core"), "no core on the back plate");
            StringAssert.EndsWith("_back", SpriteName(e.rig, "Torso"));
            input.move = Vector2.right;
            yield return Seconds(0.25f);
            Assert.AreEqual("robot_head_visor_side", SpriteName(e.rig, "Head"));
            Assert.AreEqual("robot_eye_visor_side", SpriteName(e.rig, "Eye_R"), "the visor glows in profile");
            input.move = new Vector2(1f, -1f).normalized; // down-right: near side is rig _L
            yield return Seconds(0.25f);
            Assert.Less(e.rig.Part("UpperArm_R").sortingOrder, e.rig.Part("Torso").sortingOrder, "far arm behind the torso");
            Assert.Greater(e.rig.Part("Hand_L").sortingOrder, e.rig.Part("Torso").sortingOrder, "near hand in front");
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
                foreach (WormMaw m in (WormMaw[])Enum.GetValues(typeof(WormMaw))) Assert.IsTrue(lib.Has("worm_head_" + EnemyLook.WormMawKey(m) + view), "worm head " + m + view);
                foreach (RobotHead h in (RobotHead[])Enum.GetValues(typeof(RobotHead))) Assert.IsTrue(lib.Has("robot_head_" + EnemyLook.RobotKey(h) + view), "robot head " + h + view);
            }
            foreach (WormMaw m in (WormMaw[])Enum.GetValues(typeof(WormMaw)))
            {
                string k = EnemyLook.WormMawKey(m);
                Assert.IsTrue(lib.Has("worm_maw_" + k) && lib.Has("worm_maw_" + k + "_side"), "worm maw " + m);
                if (m != WormMaw.LampreyRings) Assert.IsTrue(lib.Has("worm_jaw_" + k) && lib.Has("worm_jaw_" + k + "_side"), "worm jaws " + m);
            }
            foreach (string size in new[] { "a", "b", "c" }) Assert.IsTrue(lib.Has("worm_seg_" + size) && lib.Has("worm_spines_" + size), "worm ring " + size);
            Assert.IsTrue(lib.Has("worm_spines_a2"), "ring 2 spines (LEV-58)");
            foreach (string n in new[] { "worm_tail", "worm_tail_dirt", "worm_mound", "worm_mound_back", "robot_core", "robot_hips", "robot_neck", "robot_upperarm",
                "robot_forearm", "robot_hand", "robot_thigh", "robot_shin", "robot_foot", "robot_pauldron", "robot_armblade", "robot_band_lean", "robot_band_lean_back", "robot_eye_visor", "robot_eye_visor_side",
                "robot_eye_mono", "robot_eye_mono_side", "robot_eye_skull" })
                Assert.IsTrue(lib.Has(n), n);
            foreach (string layout in new[] { "worm", "robot", "robot_heavy", "robot_lean" })
            {
                Assert.IsNotNull(lib.GetLayout(layout), "layout " + layout);
                if (layout != "worm") Assert.IsTrue(lib.Has(lib.GetLayout(layout).torsoSprite) && lib.Has(lib.GetLayout(layout).torsoSprite + "_back"), "torso " + layout);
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
            foreach (int i in new[] { 1, 4, 7, 10, 13, 16, 19 })
            {
                ScriptedCharacterInput input;
                EnemyController e = Spawn(i, new Vector3(i * 2f, 0f, 0f), out input); // on the 80 x 80 test ground
                yield return null;
                foreach (string s in States)
                    Assert.IsTrue(e.animator.HasState(0, Animator.StringToHash(s)), "Enemy" + i + " animator is missing " + s);
            }
        }

        [UnityTest]
        public IEnumerator EachTypePlaysItsOwnClips()
        {
            string[] expectWalk = { "Walk", "Zombie_Walk", "Alien_Walk", "Demon_Walk", "Beast_Walk", "GiantWorm_Walk", "Robot_Walk" };
            for (int t = 0; t < Types; t++)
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
            for (int i = 0; i < Types; i++)
            {
                EnemyType t = (EnemyType)i;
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
            foreach (int i in new[] { 1, 13, 16, 19 })
            {
                ScriptedCharacterInput input;
                EnemyController e = Spawn(i, new Vector3(i * 1.5f, 0f, 0f), out input); // far enough apart not to bump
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
        public IEnumerator AI_WormsAndRobots_ChaseAndAttackCrew()
        {
            foreach (int i in new[] { 17, 20 })
            {
                float z = (i - 18) * 4f; // separate lanes on the test ground
                GameObject go = Track(Object.Instantiate(Prefab(i), new Vector3(0f, 0f, z), Quaternion.identity));
                EnemyController e = go.GetComponent<EnemyController>();
                Health crew = CrewTarget(new Vector3(4f, 0f, z));
                e.SetMode(EnemyController.ControlMode.AI);
                float end = Time.time + 6f;
                while (crew.current >= crew.max && Time.time < end) yield return null;
                Assert.Less(crew.current, crew.max, "Enemy" + i + " never reached and hit the crew target");
                Assert.AreEqual(e.stats.damage, crew.max - crew.current, 0.01f, "one hit for the type's damage");
                e.SetMode(EnemyController.ControlMode.Hold);
            }
        }

        [UnityTest]
        public IEnumerator Worm_DodgeDucksIntoItsHole()
        {
            ScriptedCharacterInput input;
            EnemyController e = Spawn(16, Vector3.zero, out input);
            yield return null;
            input.move = Vector2.right;
            input.dodge = true;
            yield return null;
            Assert.IsTrue(e.IsDodging);
            Assert.IsTrue(e.health.invulnerable);
            yield return WaitForState(e.animator, "Dodge");
            yield return Seconds(0.1f);
            // WR D11: the column sinks and folds (uniform scale); squashing the rotated base ring sheared every ring.
            Assert.Less(e.rig.Bone("Bob").localPosition.y, -0.08f, "the ring column sinks into its hole");
            foreach (string bone in EnemyLook.WormChainNames)
                Assert.AreEqual(1f, e.rig.Bone(bone).localScale.y, 0.001f, bone + " keeps a uniform scale (no shear)");
            Assert.Greater(e.rig.Bone("WormMound").localScale.y, 1.05f, "the earth heaves");
            yield return Seconds(e.stats.dodgeDuration);
            Assert.IsFalse(e.health.invulnerable);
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
        public void D1_EveryEnemyBody_ContrastsWithTheGameGround_AndHasNoGroundRing()
        {
            Color ground = new Color(0.12f, 0.13f, 0.12f); // StoreBuilder outdoor ground
            for (int i = 1; i <= Count; i++)
            {
                EnemyRig rig = Prefab(i).GetComponentInChildren<EnemyRig>();
                EnemyAppearance a = rig.look;
                Color body = rig.enemyLibrary.SkinColorOf(a.skin);
                if (a.top == EnemyTop.AgentSuit || a.top == EnemyTop.ObsidianArmor) continue; // clothes, not skin, fill the body
                Assert.GreaterOrEqual(Contrast(body, ground), 1.5f, "Enemy" + i + " " + a.skin + " body sinks into the ground");
                // The user removed the ground rings (2026-12-06): no ground mark is drawn under any enemy.
                SpriteRenderer aura = rig.Part("Backlight");
                Assert.IsTrue(aura == null || aura.sprite == null || !aura.enabled || !aura.gameObject.activeSelf, "Enemy" + i + " still draws a ground ring");
            }
            foreach (EnemySkinColor s in EnemyAppearance.DemonSkins)
                Assert.GreaterOrEqual(Contrast(Prefab(1).GetComponentInChildren<EnemyRig>().enemyLibrary.SkinColorOf(s), ground), 1.5f, "demon " + s);
            foreach (EnemySkinColor s in EnemyAppearance.BeastSkins)
                Assert.GreaterOrEqual(Contrast(Prefab(1).GetComponentInChildren<EnemyRig>().enemyLibrary.SkinColorOf(s), ground), 1.5f, "beast " + s);
            foreach (EnemySkinColor s in EnemyAppearance.WormSkins)
                Assert.GreaterOrEqual(Contrast(Prefab(1).GetComponentInChildren<EnemyRig>().enemyLibrary.SkinColorOf(s), ground), 1.5f, "worm " + s);
            foreach (EnemySkinColor s in EnemyAppearance.RobotPlating)
                Assert.GreaterOrEqual(Contrast(Prefab(1).GetComponentInChildren<EnemyRig>().enemyLibrary.SkinColorOf(s), ground), 1.5f, "robot " + s);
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

        // ---------------------------------------------------------------- revision regression tests (WormRobotEvaluationReport, LEV-53)

        static Vector3 ScreenRight { get { return Flat(CrewMemberInput.ToWorld(Vector2.right)).normalized; } }
        static Vector3 ScreenDown { get { return Flat(CrewMemberInput.ToWorld(Vector2.down)).normalized; } }

        /// <summary>A held (no input) live enemy facing a world direction, despawn off.</summary>
        EnemyController Held(int index, Vector3 at, Vector3 facing)
        {
            GameObject go = Track(Object.Instantiate(Prefab(index), at, Quaternion.identity));
            EnemyController e = go.GetComponent<EnemyController>();
            e.SetMode(EnemyController.ControlMode.Hold);
            e.despawnDelay = 0f;
            e.Face(facing);
            return e;
        }

        [UnityTest]
        public IEnumerator WR_D1_WormDeath_CollapsesIntoItsHole_WithinItsFootprint()
        {
            // Every worm variant, in profile and facing the camera.
            List<EnemyController> worms = new List<EnemyController>();
            List<string> labels = new List<string>();
            for (int i = 16; i <= 18; i++)
            {
                worms.Add(Held(i, new Vector3((i - 17) * 3f, 0f, 3f), ScreenRight));
                labels.Add("Enemy" + i + " profile");
                worms.Add(Held(i, new Vector3((i - 17) * 3f, 0f, -3f), ScreenDown));
                labels.Add("Enemy" + i + " facing the camera");
            }
            yield return Seconds(0.3f);
            float[] standingTop = new float[worms.Count];
            for (int w = 0; w < worms.Count; w++) standingTop[w] = BodyCardRect(worms[w].rig).yMax;
            foreach (EnemyController e in worms) e.health.TakeDamage(999f, null);
            yield return WaitForState(worms[0].animator, "Death");
            yield return Seconds(1.2f); // Death is 0.9 s, then it holds the last pose
            for (int w = 0; w < worms.Count; w++)
            {
                EnemyController e = worms[w];
                string n = labels[w];
                float radius = e.GetComponent<CharacterController>().radius;
                Rect body = BodyCardRect(e.rig);
                Assert.LessOrEqual(Mathf.Max(-body.xMin, body.xMax), 2f * radius, n + ": the corpse leaves its footprint " + body);
                Assert.Less(body.yMax, standingTop[w] * 0.75f, n + ": the body did not collapse " + body);
                Assert.LessOrEqual(e.rig.Bone("Bob").localPosition.y, 0.001f, n + ": the fallen body hovers above its hole");
                Assert.GreaterOrEqual(body.yMin, CardRect(e.rig, e.rig.Part("WormMound")).yMin, n + ": the body pokes out below the earth lip " + body);
            }
            for (int w = 0; w < worms.Count; w += 2)
            {
                Vector3 up = worms[w].rig.transform.InverseTransformDirection(worms[w].rig.Bone("WormHead").up);
                Assert.Less(up.y, 0f, labels[w] + ": the dead worm's head droops, maw to the ground");
            }
        }

        [UnityTest]
        public IEnumerator WR_D2_RobotDeath_RestsOnTheGroundLine_NoArmBelowIt()
        {
            // LEV-56: every robot variant in all 8 directions, checked on every frame of the fall and in the held end
            // pose (facing the camera the topple lays it on its side, which sank the shoulder and pauldron 0.16 into
            // the ground before EnemyRig.RestOnGround).
            CharacterDirection[] dirs = (CharacterDirection[])Enum.GetValues(typeof(CharacterDirection));
            List<EnemyController> robots = new List<EnemyController>();
            List<string> labels = new List<string>();
            for (int i = 19; i <= 21; i++)
            {
                for (int k = 0; k < dirs.Length; k++)
                {
                    float a = k * 45f * Mathf.Deg2Rad; // CharacterLook.DirectionFromScreen: 0 = down, 90 = right
                    Vector3 facing = Flat(CrewMemberInput.ToWorld(new Vector2(Mathf.Sin(a), -Mathf.Cos(a)))).normalized;
                    EnemyController e = Held(i, new Vector3((i - 20) * 3.5f, 0f, (k - 3.5f) * 3f), facing);
                    Assert.AreEqual(dirs[k], e.rig.Direction, "Enemy" + i + " faces " + dirs[k]);
                    robots.Add(e);
                    labels.Add("Enemy" + i + " " + dirs[k]);
                }
            }
            yield return Seconds(0.3f);
            float[] footLine = new float[robots.Count], standingTop = new float[robots.Count];
            for (int r = 0; r < robots.Count; r++)
            {
                Rect standing = BodyCardRect(robots[r].rig);
                footLine[r] = standing.yMin;
                standingTop[r] = standing.yMax;
            }
            foreach (EnemyController e in robots) e.health.TakeDamage(999f, null);
            yield return WaitForState(robots[0].animator, "Death");
            float end = Time.time + 1.2f; // Death is 0.6 s (Juice2 A20 fold), then it holds the last pose
            while (Time.time < end)
            {
                for (int r = 0; r < robots.Count; r++)
                {
                    EnemyRig rig = robots[r].rig;
                    foreach (CharacterRig.NamedPart p in rig.parts)
                    {
                        if (!Drawn(p.renderer) || IsGroundOrEffect(p.slot)) continue;
                        Assert.GreaterOrEqual(CardRect(rig, p.renderer).yMin, footLine[r] - 0.03f, labels[r] + ": " + p.slot + " sinks below the ground line");
                    }
                }
                yield return null;
            }
            for (int r = 0; r < robots.Count; r++)
            {
                Rect body = BodyCardRect(robots[r].rig);
                Assert.Less(body.yMax, standingTop[r] * 0.75f, labels[r] + ": the robot did not fall " + body);
                Assert.Less(body.yMin, footLine[r] + 0.12f, labels[r] + ": the corpse hovers above the ground line " + body);
            }
        }

        [UnityTest]
        public IEnumerator WR_D3_RobotDodge_IsAServoSnap_FeetPlanted_BodyOffItsLine()
        {
            ScriptedCharacterInput input;
            EnemyController e = Spawn(19, Vector3.zero, out input);
            e.Face(ScreenRight);
            yield return Seconds(0.3f);
            Rect footL = CardRect(e.rig, e.rig.Part("Foot_L")), footR = CardRect(e.rig, e.rig.Part("Foot_R"));
            float ground = Mathf.Min(footL.yMin, footR.yMin);
            input.move = Vector2.right;
            input.dodge = true;
            yield return null;
            input.move = Vector2.zero;
            yield return WaitForState(e.animator, "Dodge");
            yield return Seconds(0.08f);
            Assert.IsTrue(e.IsDodging);
            footL = CardRect(e.rig, e.rig.Part("Foot_L"));
            footR = CardRect(e.rig, e.rig.Part("Foot_R"));
            Assert.AreEqual(ground, footL.yMin, 0.04f, "near foot planted (a stride lifts one foot)");
            Assert.AreEqual(ground, footR.yMin, 0.04f, "far foot planted (a stride lifts one foot)");
            Assert.Less(e.rig.Bone("Bob").localPosition.x, -0.08f, "the body snaps off its line");
            Assert.Greater(e.rig.Bone("Forearm_L").localEulerAngles.z, 40f, "arms pulled in to a guard, not swinging");
            Assert.Greater(e.rig.Bone("Forearm_R").localEulerAngles.z, 40f, "arms pulled in to a guard, not swinging");
            yield return Seconds(0.4f);
            Assert.AreEqual(0f, e.rig.Bone("Bob").localPosition.x, 0.001f, "back on its line after the dodge");
        }

        [UnityTest]
        public IEnumerator WR_D4_EnforcerEye_IsASlitAboveTheCore_NotASecondDisc()
        {
            EnemyRig enforcer = LiveRig(Prefab(20), spawned);
            yield return null;
            Assert.AreEqual(RobotHead.MonoEye, enforcer.look.robotHead);
            Rect eye = CardRect(enforcer, enforcer.Part("Eye_L")), core = CardRect(enforcer, enforcer.Part("Core"));
            Assert.Greater(eye.width / eye.height, 1.8f, "the mono-eye is a horizontal slit " + eye);
            Assert.AreEqual(1f, core.width / core.height, 0.15f, "the core is round " + core);
            Assert.Greater(eye.center.y - core.center.y, 0.5f, "the eye sits in the head, well above the core");
            Rect head = CardRect(enforcer, enforcer.Part("Head"));
            Assert.Greater(eye.center.y, head.center.y, "the slit is set high in the dome");
        }

        static float Brightness(Color c) { float h, s, v; Color.RGBToHSV(c, out h, out s, out v); return v; }
        static float Saturation(Color c) { float h, s, v; Color.RGBToHSV(c, out h, out s, out v); return s; }

        [Test]
        public void WR_D5_RobotGlows_AreBrightAndSaturated_StalkerIsCyan()
        {
            EnemyPartLibrary lib = Prefab(19).GetComponentInChildren<EnemyRig>().enemyLibrary;
            Assert.AreEqual(Enum.GetValues(typeof(EnemyEyeColor)).Length, lib.eyeColors.Length, "one palette colour per eye colour");
            Assert.AreEqual((int)EnemyEyeColor.Purple + 1, (int)EnemyEyeColor.Cyan, "Cyan is appended: prefabs serialise the int");
            foreach (EnemyEyeColor e in EnemyAppearance.RobotEyes)
            {
                Color c = lib.EyeColorOf(e);
                Assert.GreaterOrEqual(Brightness(c), 0.8f, "robot glow " + e + " is too dark to glow");
                Assert.GreaterOrEqual(Saturation(c), 0.6f, "robot glow " + e + " is washed out");
            }
            Assert.Less(Brightness(lib.EyeColorOf(EnemyEyeColor.Blue)), 0.8f, "the crew iris blue (the old Stalker glow) fails the glow rule");
            Assert.AreEqual(EnemyEyeColor.Cyan, EnemyAppearance.Presets[20].eyes, "the Stalker glows cyan");
            EnemyRig stalker = Prefab(21).GetComponentInChildren<EnemyRig>();
            Assert.AreEqual(EnemyEyeColor.Cyan, stalker.look.eyes, "Enemy21 prefab rebuilt with the cyan glow");
            EnemyAppearance human = EnemyAppearance.Presets[0].Clone();
            human.eyes = EnemyEyeColor.Cyan;
            Assert.IsNotEmpty(human.Validate(), "cyan is not a crew eye colour");
        }

        [UnityTest]
        public IEnumerator WR_D6_StalkerBlade_IsOnTheNearForearm_InProfileAndOnDiagonals()
        {
            Assert.AreEqual("ForearmOver_R", EnemyLook.BladeSlot(CharacterDirection.Down));
            Assert.AreEqual("ForearmOver_R", EnemyLook.BladeSlot(CharacterDirection.Up));
            foreach (CharacterDirection d in new[] { CharacterDirection.Right, CharacterDirection.Left, CharacterDirection.DownRight, CharacterDirection.UpLeft })
                Assert.AreEqual("ForearmOver" + CharacterLook.NearSide(d), EnemyLook.BladeSlot(d), d.ToString());
            ScriptedCharacterInput input;
            EnemyController e = Spawn(21, Vector3.zero, out input);
            foreach (Vector2 move in new[] { Vector2.right, Vector2.left })
            {
                input.move = move;
                yield return Seconds(0.25f);
                string near = "ForearmOver" + CharacterLook.NearSide(e.rig.Direction), far = near.EndsWith("_L") ? "ForearmOver_R" : "ForearmOver_L";
                Assert.AreEqual("robot_armblade", SpriteName(e.rig, near), "profile " + move + ": the blade is on the near forearm");
                Assert.IsNull(SpriteName(e.rig, far), "profile " + move + ": one blade only");
                Assert.Greater(e.rig.Part(near).sortingOrder, e.rig.Part("Torso").sortingOrder, "profile " + move + ": the blade draws over the body");
            }
            input.move = Vector2.down;
            yield return Seconds(0.25f);
            Assert.AreEqual("robot_armblade", SpriteName(e.rig, "ForearmOver_R"), "facing the camera the blade stays on the right arm");
        }

        // ---------------------------------------------------------------- LEV-54: robots thrust with the arm that carries the blade

        static AnimationClip RobotClip(string state) { return AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/ClosingCrew/Art/Enemies/Animations/Robot_" + state + ".anim"); }

        /// <summary>Card-space offset of an arm's hand from its shoulder (side "_L" / "_R"): a level thrust has the hand out
        /// at shoulder height, a resting arm hangs it below.</summary>
        static Vector2 HandFromShoulder(EnemyRig rig, string side)
        {
            Vector3 shoulder = rig.transform.InverseTransformPoint(rig.Bone("UpperArm" + side).position);
            Vector3 hand = rig.transform.InverseTransformPoint(rig.Bone("Hand" + side).position);
            return hand - shoulder;
        }

        static void FaceRig(EnemyRig rig, CharacterDirection d)
        {
            rig.Facing = d == CharacterDirection.Left || d == CharacterDirection.UpLeft || d == CharacterDirection.DownLeft ? -1 : 1;
            rig.Direction = d;
        }

        [UnityTest]
        public IEnumerator LEV54_RobotThrust_IsMadeByTheBladeArm_InEveryDirection()
        {
            AnimationClip attack = RobotClip("Attack");
            Assert.IsNotNull(attack, "Robot_Attack clip");
            float hit = EnemyStats.For(EnemyType.Robot).hitDelay;
            Assert.Less(hit, attack.length, "the thrust connects inside the clip");
            Assert.AreEqual("ForearmOver" + EnemyLook.ThrustSide(CharacterDirection.Right), EnemyLook.BladeSlot(CharacterDirection.Right));
            for (int i = 19; i <= 21; i++)
            {
                EnemyRig rig = LiveRig(Prefab(i), spawned);
                rig.GetComponentInParent<EnemyController>().animator.enabled = false; // posed by hand below, as in game
                yield return null;
                bool blade = rig.look.weapon == EnemyWeapon.ArmBlade;
                Assert.AreEqual(i == 21, blade, "Enemy" + i + ": only the Stalker carries the arm blade");
                foreach (CharacterDirection d in (CharacterDirection[])Enum.GetValues(typeof(CharacterDirection)))
                {
                    FaceRig(rig, d);
                    attack.SampleAnimation(rig.gameObject, hit);
                    Assert.AreEqual(EnemyLook.ThrustSide(d) == "_L", rig.MirrorThrust(), "Enemy" + i + " " + d + ": mirrored only for a left-arm thrust");
                    string n = "Enemy" + i + " " + d;
                    string side = EnemyLook.ThrustSide(d), other = side == "_L" ? "_R" : "_L";
                    if (blade)
                    {
                        Assert.AreEqual("robot_armblade", SpriteName(rig, "ForearmOver" + side), n + ": the blade is on the thrusting arm");
                        Assert.IsNull(SpriteName(rig, "ForearmOver" + other), n + ": one blade only");
                    }
                    if (CharacterLook.HasFarLeg(d)) Assert.AreEqual(CharacterLook.NearSide(d), side, n + ": diagonals and profiles thrust with the near arm");
                    Vector2 thrust = HandFromShoulder(rig, side), still = HandFromShoulder(rig, other);
                    float arm = thrust.magnitude;
                    Assert.Greater(thrust.y, still.y + 0.5f * arm, n + ": the thrusting arm is the most extended " + thrust + " vs " + still);
                    Assert.Greater(Mathf.Abs(thrust.x), 0.8f * arm, n + ": the thrust is straight out " + thrust);
                }
            }
        }

        [Test]
        public void LEV54_RobotThrustRest_IsTheAttackClipsEnds_AndTheIdlePose()
        {
            Assert.AreEqual(EnemyLook.RobotThrustPairs.Length, EnemyLook.RobotThrustRest.Length);
            EnemyRig rig = LiveRig(Prefab(21), spawned);
            rig.GetComponentInParent<EnemyController>().animator.enabled = false;
            AnimationClip attack = RobotClip("Attack"), idle = RobotClip("Idle");
            foreach (KeyValuePair<AnimationClip, float> s in new[] { new KeyValuePair<AnimationClip, float>(attack, 0f), new KeyValuePair<AnimationClip, float>(attack, attack.length), new KeyValuePair<AnimationClip, float>(idle, 0f) })
            {
                s.Key.SampleAnimation(rig.gameObject, s.Value);
                for (int k = 0; k < EnemyLook.RobotThrustPairs.Length; k++)
                    Assert.AreEqual(EnemyLook.RobotThrustRest[k], Mathf.DeltaAngle(0f, rig.Bone(EnemyLook.RobotThrustPairs[k]).localEulerAngles.z), 0.05f,
                        s.Key.name + " @" + s.Value + " " + EnemyLook.RobotThrustPairs[k] + ": the mirror's rest pose (no pop at the thrust's start or end)");
            }
            // Mirroring the rest pose leaves it unchanged; mirroring twice restores the pose.
            FaceRig(rig, CharacterDirection.Right);
            attack.SampleAnimation(rig.gameObject, 0f);
            Assert.IsTrue(rig.MirrorThrust());
            for (int k = 0; k < EnemyLook.RobotThrustPairs.Length; k++)
                Assert.AreEqual(EnemyLook.RobotThrustRest[k], Mathf.DeltaAngle(0f, rig.Bone(EnemyLook.RobotThrustPairs[k]).localEulerAngles.z), 0.05f, "mirrored rest " + EnemyLook.RobotThrustPairs[k]);
            float hit = EnemyStats.For(EnemyType.Robot).hitDelay;
            attack.SampleAnimation(rig.gameObject, hit);
            float before = rig.Bone("UpperArm_R").localEulerAngles.z;
            rig.MirrorThrust();
            rig.MirrorThrust();
            Assert.AreEqual(0f, Mathf.DeltaAngle(before, rig.Bone("UpperArm_R").localEulerAngles.z), 0.05f, "the mirror is its own inverse");
            Assert.That(() => { for (int f = 0; f < 60; f++) rig.MirrorThrust(); },
                UnityEngine.TestTools.Constraints.ConstraintExtensions.AllocatingGCMemory(Is.Not), "60 frames of thrust mirroring allocated memory");
        }

        [UnityTest]
        public IEnumerator LEV54_LiveStalker_StabsWithTheBladeArm_InProfile()
        {
            ScriptedCharacterInput input;
            EnemyController e = Spawn(21, Vector3.zero, out input);
            foreach (Vector2 move in new[] { Vector2.right, Vector2.left })
            {
                input.move = move;
                yield return null;
                input.move = Vector2.zero;
                yield return Seconds(0.3f);
                input.attackHeld = true;
                yield return WaitForState(e.animator, "Attack");
                input.attackHeld = false;
                yield return Seconds(e.stats.hitDelay); // the thrust holds out from the hit (0.27) to 0.38
                Assert.AreEqual(EnemyController.EnemyState.Attack, e.State);
                string side = EnemyLook.ThrustSide(e.rig.Direction), other = side == "_L" ? "_R" : "_L";
                Assert.AreEqual(CharacterLook.NearSide(e.rig.Direction), side, "profile " + move + ": the near arm thrusts");
                Assert.AreEqual("robot_armblade", SpriteName(e.rig, "ForearmOver" + side), "profile " + move + ": the blade is on the thrusting arm");
                Vector2 thrust = HandFromShoulder(e.rig, side), still = HandFromShoulder(e.rig, other);
                Assert.Greater(thrust.y, still.y + 0.5f * thrust.magnitude, "profile " + move + ": the blade arm is the extended one " + thrust + " vs " + still);
                yield return Seconds(e.stats.attackCooldown + 0.2f);
            }
        }

        /// <summary>LEV-55 (eval D5 extras): the Stalker's blade is bigger than the old 0.22 x 0.72 sprite, so it reads at
        /// gameplay zoom.</summary>
        public const float StalkerBladeMinWidth = 0.27f, StalkerBladeMinLength = 0.95f;

        /// <summary>LEV-55: the Stalker's plating band is at least this much darker (HSV value) than the rest of its plating.</summary>
        public const float StalkerBandMinDarkening = 0.35f;

        [UnityTest]
        public IEnumerator WR_D5b_StalkerBlade_IsLarger_AndItsPlatingHasADarkBand()
        {
            EnemyRig stalker = LiveRig(Prefab(21), spawned), trooper = LiveRig(Prefab(19), spawned);
            yield return null;
            Sprite blade = stalker.Part("ForearmOver_R").sprite;
            Assert.AreEqual("robot_armblade", blade.name);
            Assert.GreaterOrEqual(blade.bounds.size.x, StalkerBladeMinWidth, "the blade is broader " + blade.bounds.size);
            Assert.GreaterOrEqual(blade.bounds.size.y, StalkerBladeMinLength, "the blade is longer " + blade.bounds.size);

            Assert.IsTrue(EnemyAppearance.Presets[20].plateBand, "the Stalker preset wears the band");
            Assert.IsEmpty(EnemyAppearance.Presets[20].Validate(), "the banded Stalker is valid");
            Assert.IsTrue(stalker.look.plateBand, "Enemy21 prefab rebuilt with the band");
            Assert.AreEqual(EnemyLook.BandSprite, SpriteName(stalker, "Armor"), "the band is drawn over the torso");
            Assert.Greater(stalker.Part("Armor").sortingOrder, stalker.Part("Torso").sortingOrder, "the band draws over the plating");
            Color plate = stalker.Part("Torso").color, band = stalker.Part("Armor").color;
            Assert.GreaterOrEqual(Brightness(plate) - Brightness(band), StalkerBandMinDarkening, "the band is darker than the plating: " + plate + " vs " + band);
            foreach (EnemySkinColor s in EnemyAppearance.RobotPlating)
            {
                Color c = stalker.enemyLibrary.SkinColorOf(s);
                Assert.GreaterOrEqual(Brightness(c) - Brightness(EnemyLook.RobotBand(c)), StalkerBandMinDarkening * 0.6f, "band on " + s);
            }
            Assert.IsNull(SpriteName(trooper, "Armor"), "only the Stalker wears the band");
        }

        [UnityTest]
        public IEnumerator WR_D8_WormChainDamping_DoesNotAllocate()
        {
            EnemyRig rig = LiveRig(Prefab(16), spawned);
            yield return null;
            Transform[] chain = rig.WormChainBones();
            Assert.AreSame(chain, rig.WormChainBones(), "the chain is looked up once and cached");
            Assert.AreEqual(EnemyLook.WormSegments + 1, chain.Length);
            for (int i = 0; i < chain.Length; i++) Assert.IsNotNull(chain[i], EnemyLook.WormChainNames[i]);
            Assert.AreEqual("WormSeg_3", EnemyLook.WormSeg(3));
            Assert.AreEqual("WormSegOver_6", EnemyLook.WormSegOver(6));
            rig.DampChain(0.45f); // warm up
            Assert.That(() =>
            {
                for (int f = 0; f < 60; f++)
                    rig.DampChain(EnemyController.ChainSwingFor(EnemyType.GiantWorm, EnemyController.EnemyState.Idle, CharacterDirection.Down));
            }, UnityEngine.TestTools.Constraints.ConstraintExtensions.AllocatingGCMemory(Is.Not), "60 frames of front-facing body-curve damping allocated memory");
        }

        static float ChainBend(EnemyRig rig)
        {
            float sum = 0f;
            foreach (Transform b in rig.WormChainBones()) sum += Mathf.Abs(Mathf.DeltaAngle(0f, b.localEulerAngles.z));
            return sum;
        }

        [UnityTest]
        public IEnumerator WR_D10_D14a_LiveWormBones_AreDamped_AndEaseWhenItDies()
        {
            // Same frame, same Idle clip time: one in profile, one facing the camera.
            EnemyController side = Held(16, new Vector3(-2f, 0f, 0f), ScreenRight), front = Held(16, new Vector3(2f, 0f, 0f), ScreenDown);
            yield return Seconds(0.4f);
            Assert.AreEqual(1f, side.ChainSwing, 0.001f);
            Assert.AreEqual(0.45f, front.ChainSwing, 0.001f);
            float sideBend = ChainBend(side.rig), frontBend = ChainBend(front.rig);
            Assert.Greater(sideBend, 30f, "the profile worm rears in its S-curve");
            Assert.Less(frontBend, sideBend * 0.6f, "the live bones of a worm facing the camera are straightened after LateUpdate");
            front.health.TakeDamage(999f, null);
            float dt = Time.deltaTime;
            yield return null;
            Assert.LessOrEqual(front.ChainSwing, 0.45f + dt / EnemyController.ChainBlendTime + 0.01f, "the body curve snapped to full on the frame it died");
            if (dt < 0.05f) Assert.Less(front.ChainSwing, 1f, "the body curve snapped to full on the frame it died");
            yield return Seconds(EnemyController.ChainBlendTime + 0.1f);
            Assert.AreEqual(1f, front.ChainSwing, 0.001f, "the collapse plays undamped once eased in");
        }

        [Test]
        public void WR_D13_WormAndRobotStats_ComeFromGameConfig_AndThePrefabsMatch()
        {
            EnemyType[] types = { EnemyType.GiantWorm, EnemyType.Robot };
            EnemyDef[] defs = { GameConfig.GiantWorm, GameConfig.SyntheticRobot };
            for (int t = 0; t < types.Length; t++)
            {
                EnemyStats s = EnemyStats.For(types[t]);
                EnemyDef d = defs[t];
                Assert.AreEqual(d.health, s.maxHealth, types[t] + " health");
                Assert.AreEqual(d.speed, s.moveSpeed, types[t] + " speed");
                Assert.AreEqual(d.damage, s.damage, types[t] + " damage");
                Assert.AreEqual(d.attackInterval, s.attackCooldown, types[t] + " attack interval");
                Assert.AreEqual(d.aggroRange, s.aggroRange, types[t] + " aggro range");
            }
            for (int i = 16; i <= 21; i++)
            {
                EnemyController ec = Prefab(i).GetComponent<EnemyController>();
                EnemyStats want = EnemyStats.For(ec.enemyType);
                string n = "Enemy" + i + " prefab stats are stale: run Build All";
                Assert.AreEqual(want.maxHealth, ec.stats.maxHealth, n);
                Assert.AreEqual(want.moveSpeed, ec.stats.moveSpeed, n);
                Assert.AreEqual(want.damage, ec.stats.damage, n);
                Assert.AreEqual(want.attackCooldown, ec.stats.attackCooldown, n);
                Assert.AreEqual(want.aggroRange, ec.stats.aggroRange, n);
            }
        }

        [UnityTest]
        public IEnumerator WR_D14c_PuppetBodies_EveryWormAndRobotVariant_Attacks()
        {
            for (int i = 16; i <= 21; i++)
            {
                GameObject go = Track(Object.Instantiate(Prefab(i), new Vector3((i - 18) * 3f, 0f, 0f), Quaternion.identity));
                EnemyController e = go.GetComponent<EnemyController>();
                e.SetMode(EnemyController.ControlMode.Puppet);
                yield return null;
                e.PuppetAttack(go.transform.position + ScreenRight);
                yield return null;
                Assert.AreEqual(EnemyController.EnemyState.Attack, e.State, "Enemy" + i + " puppet attack");
                Assert.AreEqual(CharacterDirection.Right, e.rig.Direction, "Enemy" + i + " faces what it attacks");
                yield return WaitForState(e.animator, "Attack");
                yield return Seconds(e.stats.attackLockTime + 0.1f);
                Assert.AreNotEqual(EnemyController.EnemyState.Attack, e.State, "Enemy" + i + " recovers from its attack");
            }
        }

        [UnityTest]
        public IEnumerator WR_D14d_WormsAndRobots_DieAndRevive()
        {
            for (int i = 16; i <= 21; i++)
            {
                EnemyController e = Held(i, new Vector3((i - 18) * 3f, 0f, 0f), ScreenDown);
                yield return null;
                e.health.TakeDamage(999f, null);
                yield return WaitForState(e.animator, "Death");
                Assert.AreEqual(EnemyController.EnemyState.Dead, e.State, "Enemy" + i);
                Assert.IsFalse(e.GetComponent<CharacterController>().enabled, "Enemy" + i + " corpse is not solid");
                Assert.IsFalse(e.rig.Part("Backlight").gameObject.activeSelf, "Enemy" + i + " corpse keeps its aura");
                yield return Seconds(0.5f);
                e.Revive();
                yield return Seconds(0.3f);
                Assert.AreNotEqual(EnemyController.EnemyState.Dead, e.State, "Enemy" + i + " revived");
                Assert.IsTrue(InState(e.animator, "Idle"), "Enemy" + i + " stands up in Idle");
                Assert.AreEqual(e.stats.maxHealth, e.health.current, "Enemy" + i);
                Assert.IsTrue(e.GetComponent<CharacterController>().enabled, "Enemy" + i);
                Assert.IsTrue(e.rig.Part("Backlight").gameObject.activeSelf, "Enemy" + i + " aura back on");
                if (e.enemyType == EnemyType.GiantWorm) Assert.AreEqual(0.45f, e.ChainSwing, 0.001f, "Enemy" + i + " body curve damped again");
            }
        }

        // LEV-57: the worm_tail canvas was too tight and clipped the hump's ink outline at its base. A part whose full
        // outline renders leaves a transparent margin on every edge of its PNG.
        [Test]
        public void LEV57_WormTail_InkNeverTouchesTheCanvasBorder()
        {
            foreach (string n in new[] { "worm_tail", "worm_tail_dirt" }) AssertInkClearOfCanvasBorder(n);
        }

        // LEV-59: the same check over every worm part (worm_mound_back's hole outline was cut off at its base).
        [Test]
        public void LEV59_AllWormParts_InkNeverTouchesTheCanvasBorder()
        {
            string[] files = System.IO.Directory.GetFiles("Assets/ClosingCrew/Art/Enemies/Parts", "worm_*.png");
            Assert.GreaterOrEqual(files.Length, 29, "worm part PNGs missing");
            foreach (string f in files) AssertInkClearOfCanvasBorder(System.IO.Path.GetFileNameWithoutExtension(f));
        }

        static void AssertInkClearOfCanvasBorder(string n)
        {
            string path = "Assets/ClosingCrew/Art/Enemies/Parts/" + n + ".png";
            Texture2D tex = new Texture2D(2, 2);
            try
            {
                Assert.IsTrue(tex.LoadImage(System.IO.File.ReadAllBytes(path)), n + ": cannot read " + path);
                int w = tex.width, h = tex.height, touching = 0;
                for (int x = 0; x < w; x++)
                {
                    if (tex.GetPixel(x, 0).a > 0.02f) touching++;
                    if (tex.GetPixel(x, h - 1).a > 0.02f) touching++;
                }
                for (int y = 1; y < h - 1; y++)
                {
                    if (tex.GetPixel(0, y).a > 0.02f) touching++;
                    if (tex.GetPixel(w - 1, y).a > 0.02f) touching++;
                }
                Assert.AreEqual(0, touching, n + ": ink touches the canvas border (outline clipped); widen its @part box and re-render");
                Sprite sp = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                Assert.IsNotNull(sp, n + " sprite");
                Assert.AreEqual(new Vector2(w, h), sp.rect.size, n + " sprite is stale: run Build All after re-rendering");
            }
            finally { Object.DestroyImmediate(tex); }
        }

        // LEV-58: the Lamprey's two size-a base rings drew the same spine sprite, so the repeat showed on the column. Ring 2
        // now uses its own seed (worm_spines_a2): same width, box and spine count, different spines.
        [UnityTest]
        public IEnumerator LEV58_LampreyRings1And2_UseDifferentSpineArt()
        {
            EnemyRig rig = LiveRig(Prefab(17), spawned);
            yield return null;
            Assert.IsTrue(rig.look.spines, "Enemy17 is the spined Lamprey");
            string r1 = SpriteName(rig, EnemyLook.WormSegOver(1)), r2 = SpriteName(rig, EnemyLook.WormSegOver(2));
            Assert.AreEqual("worm_spines_a", r1, "ring 1 spines");
            Assert.AreEqual("worm_spines_a2", r2, "ring 2 spines (re-render worm_spines_a2, then Build All)");
            Assert.AreNotSame(rig.Part(EnemyLook.WormSegOver(1)).sprite, rig.Part(EnemyLook.WormSegOver(2)).sprite, "rings 1 and 2 resolve to different spine sprites");
            Assert.AreEqual(rig.Part(EnemyLook.WormSegOver(1)).sprite.rect.size, rig.Part(EnemyLook.WormSegOver(2)).sprite.rect.size, "both are size-a spines (same silhouette box)");
            for (int k = 3; k <= EnemyLook.WormSegments; k++)
                Assert.AreEqual("worm_spines_" + EnemyLook.WormSegSize(k), SpriteName(rig, EnemyLook.WormSegOver(k)), "ring " + k + " spines unchanged");
        }

        // ---------------------------------------------------------------- the boss size class (LEV-61)

        static readonly BossKind[] BossKinds = (BossKind[])Enum.GetValues(typeof(BossKind));
        static readonly string[] BossStates = { "Idle", "Walk", "Attack", "HeavyCharge", "HeavyAttack", "Stunned", "Death" };
        static GameObject BossPrefab(BossKind k) { return AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "Boss_" + k + ".prefab"); }
        static AnimationClip BossClip(BossKind k, string state) { return AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/ClosingCrew/Art/Enemies/Animations/Boss_" + k + "_" + state + ".anim"); }

        EnemyController HeldBoss(BossKind k, Vector3 at, Vector3 facing)
        {
            GameObject go = Track(Object.Instantiate(BossPrefab(k), at, Quaternion.identity));
            EnemyController e = go.GetComponent<EnemyController>();
            e.SetMode(EnemyController.ControlMode.Hold);
            e.despawnDelay = 0f;
            e.Face(facing);
            return e;
        }

        [Test]
        public void Bosses_FivePrefabs_InThePrefabSet_InBossKindOrder()
        {
            EnemyPrefabSet set = EnemyPrefabSet.Load();
            Assert.IsNotNull(set, "Resources/EnemyPrefabSet missing");
            Assert.AreEqual(BossKinds.Length, set.bosses.Length, "one boss prefab per BossKind");
            for (int k = 0; k < BossKinds.Length; k++)
            {
                GameObject p = BossPrefab(BossKinds[k]);
                Assert.IsNotNull(p, "Missing Boss_" + BossKinds[k] + ".prefab in Prefabs/Enemy");
                Assert.AreSame(p, set.bosses[k], "EnemyPrefabSet.bosses[" + k + "] is not Boss_" + BossKinds[k]);
                Assert.AreSame(p, set.BossPrefab(BossKinds[k]));
                Assert.IsFalse(EnemyPrefabSet.IsStandIn(GameConfig.Boss(BossKinds[k])), BossKinds[k] + " still spawns a stand-in");
                EnemyController ec = p.GetComponent<EnemyController>();
                Assert.AreEqual(EnemyAppearance.TypeOf(BossKinds[k]), ec.enemyType);
                Assert.AreEqual(EnemySize.Boss, ec.size);
                Assert.AreEqual(EnemySize.Boss, ec.rig.look.size);
                Assert.AreEqual(EnemyAppearance.BossPreset(BossKinds[k]).variant, ec.rig.look.variant);
                Assert.AreEqual(Vector3.one, p.transform.localScale, "a boss prefab is built at full size, never scaled");
            }
        }

        [Test]
        public void Bosses_SevenClips_BossParameters_NoCrewMemberInput_NeverDodge()
        {
            foreach (BossKind k in BossKinds)
            {
                GameObject p = BossPrefab(k);
                string n = "Boss_" + k;
                Assert.IsEmpty(p.GetComponentsInChildren<CrewMemberInput>(true), n + " carries CrewMemberInput");
                EnemyController ec = p.GetComponent<EnemyController>();
                Assert.IsNotNull(ec, n + " has no EnemyController");
                Assert.IsTrue(ec.neverDodges, n + " must never dodge");
                Assert.AreEqual(0f, ec.stats.dodgeChance, n + " dodge chance");
                Assert.IsNotNull(p.GetComponent<CharacterController>());
                Health h = p.GetComponent<Health>();
                Assert.AreEqual(Team.Enemy, h.team);
                Animator anim = ec.rig.GetComponent<Animator>();
                Assert.AreSame(anim, ec.animator);
                RuntimeAnimatorController rc = anim.runtimeAnimatorController;
                Assert.IsNotNull(rc, n + " Animator has no controller");
                HashSet<string> clips = new HashSet<string>();
                foreach (AnimationClip c in rc.animationClips) clips.Add(c.name);
                foreach (string s in BossStates)
                {
                    Assert.IsNotNull(BossClip(k, s), n + " clip " + s + " missing");
                    Assert.IsTrue(clips.Contains("Boss_" + k + "_" + s), n + " does not play its own " + s + " clip");
                }
                AnimatorOverrideController oc = rc as AnimatorOverrideController;
                UnityEditor.Animations.AnimatorController ac = (oc != null ? oc.runtimeAnimatorController : rc) as UnityEditor.Animations.AnimatorController;
                Assert.IsNotNull(ac, n + " controller");
                Dictionary<string, AnimatorControllerParameterType> ps = new Dictionary<string, AnimatorControllerParameterType>();
                foreach (AnimatorControllerParameter q in ac.parameters) ps[q.name] = q.type;
                Assert.AreEqual(AnimatorControllerParameterType.Bool, ps[Enemy.HeavyChargeParam], n + " HeavyCharge (bool)");
                Assert.AreEqual(AnimatorControllerParameterType.Trigger, ps[Enemy.HeavyAttackParam], n + " HeavyAttack (trigger)");
                Assert.AreEqual(AnimatorControllerParameterType.Bool, ps[Enemy.StunnedParam], n + " Stunned (bool)");
                foreach (string q in new[] { "Speed", "MoveSpeed", "Attack", "Dodge", "Dead" }) Assert.IsTrue(ps.ContainsKey(q), n + " parameter " + q);
                HashSet<string> states = new HashSet<string>();
                foreach (UnityEditor.Animations.ChildAnimatorState cs in ac.layers[0].stateMachine.states) states.Add(cs.state.name);
                foreach (string s in BossStates) Assert.IsTrue(states.Contains(s), n + " Animator state " + s);
            }
        }

        [Test]
        public void Bosses_StatsComeFromTheGameConfigBossDefs()
        {
            foreach (BossKind k in BossKinds)
            {
                EnemyDef d = GameConfig.Boss(k);
                EnemyStats s = EnemyStats.ForBoss(k);
                Assert.AreEqual(d.health, s.maxHealth, k + " health");
                Assert.AreEqual(d.speed, s.moveSpeed, k + " speed");
                Assert.AreEqual(d.damage, s.damage, k + " damage");
                Assert.AreEqual(d.attackInterval, s.attackCooldown, k + " attack interval");
                Assert.AreEqual(d.aggroRange, s.aggroRange, k + " aggro");
                Assert.AreEqual(d.boss.reach, s.attackRange, k + " reach");
                Assert.AreEqual(0f, s.dodgeChance, k + " dodge chance");
                Assert.That(s.hitDelay, Is.InRange(0.1f, s.attackLockTime), k + " hit frame inside the attack");
                EnemyStats prefab = BossPrefab(k).GetComponent<EnemyController>().stats;
                Assert.AreEqual(s.maxHealth, prefab.maxHealth, "Boss_" + k + " prefab stats are stale: run Build All");
                Assert.AreEqual(s.attackLockTime, prefab.attackLockTime, "Boss_" + k + " prefab stats are stale: run Build All");
                Assert.AreEqual(s.hitDelay, prefab.hitDelay, "Boss_" + k + " prefab stats are stale: run Build All");
            }
            Assert.AreEqual(EnemyStats.ForBoss(BossKind.Werewolf).maxHealth, EnemyStats.For(EnemyType.Werewolf).maxHealth, "a boss-only type's stats are its boss's");
        }

        [Test]
        public void BossClipLengths_MatchTheBossLocks()
        {
            foreach (BossKind k in BossKinds)
            {
                EnemyStats s = EnemyStats.ForBoss(k);
                BossDef b = GameConfig.Boss(k).boss;
                AnimationClip attack = BossClip(k, "Attack"), heavy = BossClip(k, "HeavyAttack");
                Assert.AreEqual(s.attackLockTime, attack.length, 0.02f, k + " attack lock vs clip");
                Assert.IsFalse(attack.isLooping, k + " Attack loops");
                Assert.Less(heavy.length, b.stunTime, k + " HeavyAttack outlasts the stun");
                Assert.IsFalse(heavy.isLooping, k + " HeavyAttack loops");
                Assert.IsFalse(BossClip(k, "Death").isLooping, k + " Death loops");
                foreach (string loop in new[] { "Idle", "Walk", "HeavyCharge", "Stunned" }) Assert.IsTrue(BossClip(k, loop).isLooping, k + " " + loop + " must loop");
                Assert.LessOrEqual(BossClip(k, "HeavyCharge").length, b.heavyChargeTime, k + " HeavyCharge loop is longer than the charge");
            }
        }

        [Test]
        public void Validate_BossSizeClassRules()
        {
            foreach (EnemyAppearance a in EnemyAppearance.BossPresets)
            {
                Assert.AreEqual(EnemySize.Boss, a.size, a.variant);
                Assert.IsEmpty(a.Validate(), a.variant + ": " + string.Join("; ", a.Validate().ToArray()));
            }
            foreach (EnemyAppearance a in EnemyAppearance.Presets) Assert.AreEqual(EnemySize.Regular, a.size, a.variant + " is a regular enemy");
            for (int k = 0; k < BossKinds.Length; k++) Assert.AreEqual(EnemyAppearance.TypeOf(BossKinds[k]), EnemyAppearance.BossPresets[k].type, "boss presets in BossKind order");

            EnemyAppearance human = EnemyAppearance.Presets[0].Clone();
            human.size = EnemySize.Boss;
            Assert.IsNotEmpty(human.Validate(), "humans have no boss size class");
            EnemyAppearance wolf = EnemyAppearance.BossPreset(BossKind.Werewolf).Clone();
            wolf.size = EnemySize.Regular;
            Assert.IsNotEmpty(wolf.Validate(), "the werewolf only comes as a boss");
            EnemyAppearance scaled = EnemyAppearance.BossPreset(BossKind.Bigfoot).Clone();
            scaled.bodyScale = 1.1f;
            Assert.IsNotEmpty(scaled.Validate(), "a boss is drawn at size, not scaled");
            EnemyAppearance beast = EnemyAppearance.BossPreset(BossKind.TentacleBeast).Clone();
            beast.eyeCount = 6;
            Assert.IsNotEmpty(beast.Validate(), "the colossal tentacle beast has 8 eyes");
            beast.eyeCount = 8;
            beast.mouthCount = 2;
            Assert.IsNotEmpty(beast.Validate(), "the colossal tentacle beast has 3-4 mouths");
            EnemyAppearance worm = EnemyAppearance.BossPreset(BossKind.Worm).Clone();
            worm.wormMaw = WormMaw.PetalJaws;
            Assert.IsNotEmpty(worm.Validate(), "the colossal worm's maw has rings of teeth");
            EnemyAppearance hairy = EnemyAppearance.BossPreset(BossKind.Werewolf).Clone();
            hairy.hairStyle = EnemyHairStyle.Mohawk;
            Assert.IsNotEmpty(hairy.Validate(), "no crew hair on the werewolf");
            EnemyAppearance dressed = EnemyAppearance.BossPreset(BossKind.Lizard).Clone();
            dressed.top = EnemyTop.TShirt;
            Assert.IsNotEmpty(dressed.Validate(), "the lizard wears no clothing");
            EnemyAppearance pale = EnemyAppearance.BossPreset(BossKind.Bigfoot).Clone();
            pale.skin = EnemySkinColor.LizardHide;
            Assert.IsNotEmpty(pale.Validate(), "Bigfoot has Bigfoot fur");
            EnemyAppearance clean = EnemyAppearance.BossPreset(BossKind.Werewolf).Clone();
            clean.torn = false;
            Assert.IsNotEmpty(clean.Validate(), "the werewolf wears torn scraps");
        }

        /// <summary>Feet-to-top height of a rig's drawn body (ground decals, aura and effects excluded).</summary>
        static float BodyHeight(EnemyRig rig) { return BodyCardRect(rig).yMax; }

        [UnityTest]
        public IEnumerator Bosses_HeightWithin10Percent_FootprintSizedWithTheBody()
        {
            for (int k = 0; k < BossKinds.Length; k++)
            {
                BossKind kind = BossKinds[k];
                float want = EnemyAppearance.BossHeight(kind);
                EnemyController e = HeldBoss(kind, new Vector3((k - 2) * 9f, 0f, 0f), ScreenDown);
                yield return null;
                foreach (Vector3 facing in new[] { ScreenDown, ScreenRight })
                {
                    e.Face(facing);
                    yield return null;
                    float h = BodyHeight(e.rig);
                    Assert.That(h, Is.InRange(want * 0.9f, want * 1.1f), "Boss_" + kind + " is " + h.ToString("0.00") + " units tall facing " + e.rig.Direction + " (target " + want + ")");
                    Assert.That(BodyCardRect(e.rig).yMin, Is.InRange(-0.35f, 0.35f), "Boss_" + kind + " stands on the ground facing " + e.rig.Direction);
                }
                CharacterController cc = e.GetComponent<CharacterController>();
                Assert.That(cc.height, Is.InRange(want * 0.9f, want * 1.1f), "Boss_" + kind + " collider height");
                Assert.That(cc.radius, Is.InRange(1f, 1.4f), "Boss_" + kind + " collider radius");
                Assert.That(e.navRadius, Is.InRange(1f, 1.4f), "Boss_" + kind + " NavMeshAgent radius");
                Assert.AreEqual(cc.height, e.navHeight, 0.001f, "Boss_" + kind + " NavMeshAgent height");
                Transform shadow = e.transform.Find("Shadow");
                Assert.Greater(shadow.GetComponent<SpriteRenderer>().bounds.size.x, 2f, "Boss_" + kind + " shadow is sized with the body");
                SpriteRenderer ring = e.rig.Part("Backlight");
                Assert.IsTrue(ring == null || ring.sprite == null || !ring.enabled || !ring.gameObject.activeSelf, "Boss_" + kind + " still draws a ground ring");
            }
        }

        [UnityTest]
        public IEnumerator Bosses_PuppetBody_TakesItsFootprintOnTheBrainsAgent()
        {
            GameObject go = Track(Object.Instantiate(BossPrefab(BossKind.Lizard), new Vector3(0f, 0f, 30f), Quaternion.identity));
            UnityEngine.AI.NavMeshAgent agent = go.AddComponent<UnityEngine.AI.NavMeshAgent>(); // as NavMover.Init adds it
            agent.enabled = false;
            EnemyController e = go.GetComponent<EnemyController>();
            e.SetMode(EnemyController.ControlMode.Puppet);
            yield return null;
            Assert.AreEqual(e.navRadius, agent.radius, 0.001f, "the brain's agent takes the boss's radius");
            Assert.AreEqual(e.navHeight, agent.height, 0.001f, "the brain's agent takes the boss's height");
        }

        [UnityTest]
        public IEnumerator Bosses_Animator_ChargeLandStun_FollowTheBrainsParameters()
        {
            for (int k = 0; k < BossKinds.Length; k++)
            {
                EnemyController e = HeldBoss(BossKinds[k], new Vector3((k - 2) * 9f, 0f, 8f), ScreenRight);
                Animator a = e.animator;
                yield return null;
                a.SetBool(Enemy.HeavyChargeParam, true);
                yield return WaitForState(a, "HeavyCharge");
                yield return Seconds(0.4f);
                Assert.IsTrue(InState(a, "HeavyCharge"), BossKinds[k] + " holds its wind-up while charging");
                // the brain lands the heavy attack: charge off, stunned on, the trigger, all in one frame
                a.SetBool(Enemy.HeavyChargeParam, false);
                a.SetBool(Enemy.StunnedParam, true);
                a.SetTrigger(Enemy.HeavyAttackParam);
                yield return WaitForState(a, "HeavyAttack");
                yield return WaitForState(a, "Stunned", 2f);
                yield return Seconds(0.5f);
                Assert.IsTrue(InState(a, "Stunned"), BossKinds[k] + " stays stunned while Stunned holds");
                a.SetBool(Enemy.StunnedParam, false);
                yield return WaitForState(a, "Idle");
            }
        }

        [UnityTest]
        public IEnumerator Bosses_HeavyAttack_ShowsItsShockwave_OrBreath()
        {
            for (int k = 0; k < BossKinds.Length; k++)
            {
                BossKind kind = BossKinds[k];
                EnemyController e = HeldBoss(kind, new Vector3((k - 2) * 9f, 0f, -8f), ScreenRight);
                Animator a = e.animator;
                yield return null;
                Transform fx = e.rig.Bone(kind == BossKind.Lizard ? "Breath" : "Impact");
                Assert.Less(fx.localScale.x, 0.01f, kind + " effect hidden at rest");
                string sprite = kind == BossKind.Lizard ? "boss_lizard_breath" : "boss_impact";
                Assert.AreEqual(sprite, SpriteName(e.rig, kind == BossKind.Lizard ? "Breath" : "Impact"), kind + " effect has its sprite and a live renderer (LEV-68 D1)");
                a.SetBool(Enemy.StunnedParam, true);
                a.SetTrigger(Enemy.HeavyAttackParam);
                yield return WaitForState(a, "HeavyAttack");
                yield return Seconds(0.2f);
                if (kind == BossKind.Lizard) Assert.Greater(fx.localScale.x, 0.8f, "the lizard breathes its cone");
                else Assert.Greater(fx.localScale.x, EnemyLook.ImpactScale(GameConfig.Boss(kind).boss.heavyRadius) * 0.55f, kind + " shockwave spreads toward its radius");
                a.SetBool(Enemy.StunnedParam, false);
            }
        }

        [UnityTest]
        public IEnumerator Lizard_ThroatAndFrillGlowWhileCharging_NotItsBack()
        {
            EnemyController e = HeldBoss(BossKind.Lizard, Vector3.zero, ScreenRight);
            yield return null;
            Transform throat = e.rig.Bone("ThroatGlow"), frill = e.rig.Bone("FrillGlow");
            Assert.Less(throat.localScale.x, 0.01f, "the throat is dark at rest");
            Assert.Less(frill.localScale.x, 0.01f, "the frill is folded at rest");
            e.animator.SetBool(Enemy.HeavyChargeParam, true);
            yield return WaitForState(e.animator, "HeavyCharge");
            yield return Seconds(0.5f);
            Assert.Greater(throat.localScale.x, 0.8f, "the throat swells and glows while the spray charges (LEV-71 D3)");
            Assert.Greater(frill.localScale.x, 0.8f, "the frill flares while the spray charges");
            Assert.IsNull(e.rig.Part("Plates"), "nothing glows on its back");
            // where the spray lands in each view: Lizard_SprayAndScorch_EndOnTheConesFarEdge_InEveryFacing
        }

        [UnityTest]
        public IEnumerator Bosses_ShowFaceProfileAndBack()
        {
            foreach (BossKind kind in new[] { BossKind.Werewolf, BossKind.Bigfoot, BossKind.Lizard })
            {
                ScriptedCharacterInput input;
                GameObject go = Track(Object.Instantiate(BossPrefab(kind), new Vector3((int)kind * 6f - 12f, 0f, 16f), Quaternion.identity));
                EnemyController e = go.GetComponent<EnemyController>();
                input = e.UseScriptedInput();
                string p = EnemyLook.BossPrefix(e.enemyType);
                input.move = Vector2.up;
                yield return Seconds(0.3f);
                Assert.AreEqual(p + "_head_back", SpriteName(e.rig, "Head"), kind + " moving up shows the back of its head");
                Assert.IsNull(SpriteName(e.rig, "Eye_L"));
                input.move = Vector2.right;
                yield return Seconds(0.3f);
                Assert.AreEqual(p + "_head_side", SpriteName(e.rig, "Head"), kind + " moving right shows a profile");
                Assert.AreEqual(p + "_torso_side", SpriteName(e.rig, "Torso"), kind + " profile torso");
                Assert.AreEqual(p + "_foot_side", SpriteName(e.rig, "Foot_L"), kind + " profile feet");
                if (kind == BossKind.Werewolf) Assert.AreEqual("boss_werewolf_shin_side", SpriteName(e.rig, "Shin_L"), "digitigrade legs in profile");
                Assert.AreEqual(1, e.rig.Facing);
                input.move = Vector2.left;
                yield return Seconds(0.3f);
                Assert.AreEqual(-1, e.rig.Facing, kind + " moving left mirrors the profile");
                input.move = Vector2.down;
                yield return Seconds(0.3f);
                Assert.AreEqual(p + "_head", SpriteName(e.rig, "Head"), kind + " moving down shows its face");
                Assert.IsNotNull(SpriteName(e.rig, "Eye_L"), kind + " eyes");
                if (kind == BossKind.Lizard)
                {
                    Assert.Less(e.rig.Part("Tail_1").sortingOrder, e.rig.Part("Torso").sortingOrder, "facing the camera the tail is behind the lizard");
                    input.move = Vector2.up;
                    yield return Seconds(0.3f);
                    Assert.Greater(e.rig.Part("Tail_1").sortingOrder, e.rig.Part("Torso").sortingOrder, "seen from behind the tail is toward the camera");
                }
                input.move = Vector2.zero;
            }
        }

        [UnityTest]
        public IEnumerator Events_BossSpawn_UsesTheGeneratedBody_Unscaled()
        {
            foreach (BossKind kind in BossKinds)
            {
                Enemy e = Enemy.Spawn(null, new Vector3(((int)kind - 2) * 10f, 0f, 40f), GameConfig.Boss(kind), false);
                Track(e.gameObject);
                yield return null;
                Assert.IsNotNull(e.Body, kind + " spawned the primitive fallback");
                Assert.IsFalse(e.BossStandIn, kind + " spawned a stand-in body");
                StringAssert.StartsWith("Boss_" + kind, e.Body.name.Replace(GameConfig.Boss(kind).name + " (", ""), kind + " body");
                Assert.AreEqual(Vector3.one, e.transform.localScale, kind + " body is not scaled");
                Assert.AreEqual(EnemyController.ControlMode.Puppet, e.Body.mode);
                Assert.IsTrue(e.Body.neverDodges);
                Assert.IsTrue(e.Body.IsBoss);
                Assert.IsEmpty(e.GetComponentsInChildren<CrewMemberInput>(true));
                Assert.IsEmpty(e.Body.rig.look.Validate(), kind + " look");
                Object.Destroy(e.gameObject);
                yield return null;
            }
        }

        // ---------------------------------------------------------------- night events use the generated prefabs

        static readonly EnemyDef[] EventDefs = { GameConfig.Protester, GameConfig.RivalCrew, GameConfig.Zombie, GameConfig.AlienTrooper, GameConfig.TentacleBeast, GameConfig.GiantWorm, GameConfig.SyntheticRobot };

        [Test]
        public void Events_PrefabSetInResources_MapsEveryEventEnemy()
        {
            EnemyPrefabSet set = EnemyPrefabSet.Load();
            Assert.IsNotNull(set, "Resources/EnemyPrefabSet missing: the game cannot load the generated enemies");
            EnemyType[] expect = { EnemyType.Human, EnemyType.Human, EnemyType.Zombie, EnemyType.Alien, EnemyType.TentacleBeast, EnemyType.GiantWorm, EnemyType.Robot };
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
            Assert.AreEqual(3, set.worms.Length, "Giant Worms: the three worm variants");
            Assert.AreEqual(3, set.robots.Length, "Robot Uprising: the three robot variants");
            for (int v = 0; v < 3; v++)
            {
                Assert.AreEqual("Enemy" + (16 + v), set.worms[v].name);
                Assert.AreEqual("Enemy" + (19 + v), set.robots[v].name);
            }
            Assert.IsFalse(EnemyPrefabSet.RandomizesLook(GameConfig.GiantWorm), "worms keep their generated looks");
            Assert.IsFalse(EnemyPrefabSet.RandomizesLook(GameConfig.SyntheticRobot), "robots keep their generated looks");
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
                Assert.AreEqual(Count + BossKinds.Length, director.enemies.Count, "the 21 enemies, then the 5 bosses");
                Vector3 right = Quaternion.Euler(0f, 45f, 0f) * Vector3.right, fwd = Quaternion.Euler(0f, 45f, 0f) * Vector3.forward;
                for (int t = 0; t < Types; t++)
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
                // The boss row: behind the grid (a 6.5-unit body never hides the small enemies), each boss with a crew
                // member beside it for scale, framed whole when selected.
                float bossDepth = Vector3.Dot(director.enemies[Count].transform.position, fwd);
                Assert.Greater(bossDepth, Vector3.Dot(director.enemies[0].transform.position, fwd) + 4f, "the boss row stands behind the grid");
                Assert.AreEqual(BossKinds.Length, director.scaleCrew.Count, "a crew member beside every boss");
                for (int k = 0; k < BossKinds.Length; k++)
                {
                    EnemyController b = director.enemies[Count + k];
                    Assert.AreEqual("Boss_" + BossKinds[k], b.name);
                    Assert.IsTrue(b.IsBoss);
                    Assert.AreEqual(bossDepth, Vector3.Dot(b.transform.position, fwd), 0.05f, "the bosses share a row");
                    Assert.Less(Vector3.Distance(director.scaleCrew[k].transform.position, b.transform.position), 5f, "Boss_" + BossKinds[k] + " scale crew member");
                    float focus, size;
                    EnemyReviewDirector.Framing(b, director.reviewOrthoSize, out focus, out size);
                    float top = focus + size, bottom = focus - size;
                    Assert.Greater(top, EnemyAppearance.BossHeight(BossKinds[k]) + 0.2f, "Boss_" + BossKinds[k] + " head out of frame");
                    Assert.Less(bottom, 0f, "Boss_" + BossKinds[k] + " feet out of frame");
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
