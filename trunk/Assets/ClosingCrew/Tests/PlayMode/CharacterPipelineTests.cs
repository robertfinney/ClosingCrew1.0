#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ClosingCrew.Tests
{
    /// <summary>
    /// Character Generator Pipeline acceptance tests: the five rigged sprite prefabs (Prefabs/Characters),
    /// every agency action from the GDD (idle, 8-axis movement, attack, dodge, proximity action,
    /// pickup/equip incl. cart, use item 1-3) and the CharacterEditor UI prefab (Prefabs/UI).
    /// </summary>
    public class CharacterPipelineTests
    {
        const string PrefabDir = "Assets/Prefabs/Characters/";
        const string EditorPrefab = "Assets/Prefabs/UI/CharacterEditor.prefab";
        const string DataDir = "Assets/ClosingCrew/Data/Characters/";
        static readonly string[] States = { "Idle", "Walk", "Attack", "Dodge", "Action", "Pickup", "UseItem", "Push", "PushIdle", "Downed" };

        readonly List<Object> spawned = new List<Object>();

        static GameObject Prefab(int i) { return AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "Character" + i + ".prefab"); }
        static T Data<T>(string name) where T : Object { return AssetDatabase.LoadAssetAtPath<T>(DataDir + name + ".asset"); }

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
            ground.transform.localScale = new Vector3(6f, 1f, 6f);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in spawned) if (o != null) Object.Destroy(o);
            spawned.Clear();
            PlayerPrefs.DeleteKey("ClosingCrew.P99.appearance");
        }

        CrewMemberInput Spawn(int index, Vector3 at, out ScriptedCharacterInput input)
        {
            GameObject go = Track(Object.Instantiate(Prefab(index), at, Quaternion.identity));
            CrewMemberInput c = go.GetComponent<CrewMemberInput>();
            input = c.UseScriptedInput();
            return c;
        }

        static IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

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
                if (Time.time > end) Assert.Fail("Animator never entered " + state + " (current: " + a.GetCurrentAnimatorClipInfo(0).Length + " clips)");
                yield return null;
            }
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        // ---------------------------------------------------------------- prefabs + rig

        [Test]
        public void FivePrefabs_AreRiggedAndAnimated()
        {
            CharacterAppearance[] presets = CharacterAppearance.Presets;
            for (int i = 1; i <= 5; i++)
            {
                GameObject p = Prefab(i);
                Assert.IsNotNull(p, "Missing Character" + i + ".prefab");
                Assert.AreEqual("Character" + i, p.name);
                Assert.IsNotNull(p.GetComponent<CharacterController>());
                Assert.IsNotNull(p.GetComponent<Health>());
                CrewMemberInput input = p.GetComponent<CrewMemberInput>();
                Assert.IsNotNull(input, "CrewMemberInput missing on Character" + i);
                CharacterRig rig = p.GetComponentInChildren<CharacterRig>();
                Assert.IsNotNull(rig);
                Assert.AreSame(rig, input.rig);
                Animator anim = rig.GetComponent<Animator>();
                Assert.IsNotNull(anim.runtimeAnimatorController, "Animator has no controller");
                Assert.IsNotNull(rig.GetComponent<UnityEngine.Rendering.SortingGroup>());
                Assert.IsNotNull(rig.GetComponent<CharacterBillboard>());
                foreach (string[] b in CharacterLook.Bones) Assert.IsNotNull(rig.Bone(b[0]), "Bone " + b[0] + " missing");
                foreach (CharacterLook.SlotDef s in CharacterLook.Slots) Assert.IsNotNull(rig.Part(s.slot), "Part " + s.slot + " missing");
                Assert.IsTrue(rig.appearance.SameAs(presets[i - 1]), "Character" + i + " appearance differs from its preset");
                foreach (string part in new[] { "Head", "Torso", "Hips", "Thigh_R", "Shin_R", "Foot_R", "UpperArm_R", "Sleeve_R", "Forearm_R", "Hand_R", "Eye_L", "Eye_R" })
                    Assert.IsNotNull(rig.Part(part).sprite, "Character" + i + " part " + part + " has no sprite");
                Assert.IsNotNull(rig.Part("Weapon").sprite, "Default box cutter not shown in hand");
            }
        }

        [UnityTest]
        public IEnumerator Animator_HasEveryAgencyState()
        {
            CrewMemberInput c;
            ScriptedCharacterInput input;
            c = Spawn(1, Vector3.zero, out input);
            yield return null;
            foreach (string s in States)
                Assert.IsTrue(c.animator.HasState(0, Animator.StringToHash(s)), "Animator is missing state " + s);
        }

        [Test]
        public void Uniform_IsFixed_RedShirtAndKhakis()
        {
            for (int i = 1; i <= 5; i++)
            {
                CharacterRig rig = Prefab(i).GetComponentInChildren<CharacterRig>();
                string torso = rig.appearance.body == BodyType.Female ? "torso_f" : "torso_m";
                Assert.AreEqual(torso, rig.Part("Torso").sprite.name);
                Assert.AreEqual("sleeve", rig.Part("Sleeve_R").sprite.name);
                Assert.AreEqual("thigh", rig.Part("Thigh_R").sprite.name);
                Assert.AreEqual(Color.white, rig.Part("Torso").color, "Shirt must keep its fixed red colour (no tint)");
                Assert.AreEqual(Color.white, rig.Part("Thigh_R").color, "Khakis must keep their fixed colour (no tint)");
            }
        }

        [UnityTest]
        public IEnumerator Female_IsShorterThanMale()
        {
            ScriptedCharacterInput a, b;
            CrewMemberInput male = Spawn(1, new Vector3(-3, 0, 0), out a);
            CrewMemberInput female = Spawn(2, new Vector3(3, 0, 0), out b);
            yield return Frames(3);
            float hm = male.rig.Bone("Head").position.y - male.transform.position.y;
            float hf = female.rig.Bone("Head").position.y - female.transform.position.y;
            Assert.Greater(hm, hf + 0.05f, "Male body should be taller than female body");
        }

        [UnityTest]
        public IEnumerator Feet_StandOnTheGround_ForBothBodyTypes()
        {
            List<float> soles = new List<float>();
            for (int i = 1; i <= 5; i++)
            {
                ScriptedCharacterInput input;
                CrewMemberInput c = Spawn(i, new Vector3((i - 3) * 3f, 0f, 0f), out input);
                yield return null;
                foreach (string b in new[] { "Thigh_R", "Shin_R", "Thigh_L", "Shin_L" })
                    Assert.AreEqual(Vector3.one, c.rig.Bone(b).localScale, "Character" + i + " bone " + b + " must not be scaled");
                SpriteRenderer shoe = c.rig.Part("Foot_R");
                soles.Add(shoe.bounds.min.y - c.transform.position.y);
            }
            for (int i = 1; i < soles.Count; i++)
                Assert.AreEqual(soles[0], soles[i], 0.01f, "Character" + (i + 1) + " feet are not on the same ground line as Character1");
        }

        [Test]
        public void Appearance_EveryElementResolvesToASprite()
        {
            CharacterPartLibrary lib = Prefab(1).GetComponentInChildren<CharacterRig>().library;
            foreach (HairStyle h in Enum.GetValues(typeof(HairStyle)))
                Assert.IsNotNull(lib.Get(CharacterPartLibrary.HairFrontSprite(h)), "No sprite for hair style " + h);
            foreach (FacialHairStyle f in Enum.GetValues(typeof(FacialHairStyle)))
                Assert.IsNotNull(lib.Get(CharacterPartLibrary.FacialSprite(f)), "No sprite for facial hair " + f);
            Assert.AreEqual(Enum.GetValues(typeof(EyeColor)).Length, lib.eyeColors.Length);
            Assert.AreEqual(Enum.GetValues(typeof(SkinColor)).Length, lib.skinColors.Length);
            Assert.AreEqual(Enum.GetValues(typeof(HairColor)).Length, lib.hairColors.Length);
        }

        // ---------------------------------------------------------------- agency

        [UnityTest]
        public IEnumerator Idle_WithNoInput()
        {
            ScriptedCharacterInput input;
            CrewMemberInput c = Spawn(3, Vector3.zero, out input);
            yield return Seconds(0.3f);
            Vector3 start = c.transform.position;
            yield return Seconds(0.3f);
            Assert.AreEqual(CrewMemberInput.ActionState.Idle, c.State);
            Assert.Less(Flat(c.transform.position - start).magnitude, 0.01f);
            Assert.IsTrue(InState(c.animator, "Idle"));
        }

        [UnityTest]
        public IEnumerator Moves_InAllEightDirections()
        {
            ScriptedCharacterInput input;
            CrewMemberInput c = Spawn(1, Vector3.zero, out input);
            yield return Frames(3);
            Vector2[] dirs =
            {
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0), new Vector2(1, -1),
                new Vector2(0, -1), new Vector2(-1, -1), new Vector2(-1, 0), new Vector2(-1, 1),
            };
            foreach (Vector2 d in dirs)
            {
                input.move = Vector2.ClampMagnitude(d, 1f);
                Vector3 start = c.transform.position;
                yield return Seconds(0.3f);
                Vector3 delta = Flat(c.transform.position - start);
                Vector3 expected = CrewMemberInput.ToWorld(input.move).normalized;
                Assert.Greater(delta.magnitude, 0.5f, "Did not move for input " + d);
                Assert.Less(Vector3.Angle(delta, expected), 8f, "Wrong direction for input " + d);
                Assert.AreEqual(CrewMemberInput.ActionState.Walk, c.State);
                Assert.IsTrue(InState(c.animator, "Walk"), "Walk animation not playing for " + d);
            }
            input.move = Vector2.zero;
            yield return WaitForState(c.animator, "Idle");
        }

        [UnityTest]
        public IEnumerator Facing_MirrorsSpriteWithScreenDirection()
        {
            ScriptedCharacterInput input;
            CrewMemberInput c = Spawn(1, Vector3.zero, out input);
            input.move = new Vector2(-1, 0);
            yield return Seconds(0.15f);
            Assert.AreEqual(-1, c.rig.Facing);
            Assert.Less(c.rig.transform.localScale.x, 0f);
            input.move = new Vector2(1, 0);
            yield return Seconds(0.15f);
            Assert.AreEqual(1, c.rig.Facing);
        }

        static string SpriteOf(CharacterRig rig, string slot)
        {
            SpriteRenderer r = rig.Part(slot);
            return r != null && r.enabled && r.sprite != null ? r.sprite.name : null;
        }

        static int Order(CharacterRig rig, string slot) { return rig.Part(slot).sortingOrder; }

        [UnityTest]
        public IEnumerator Direction_ShowsFaceProfileOrBackOfHead()
        {
            ScriptedCharacterInput input;
            CrewMemberInput c = Spawn(2, Vector3.zero, out input); // long hair: has front, hanging-back and back-view hair
            yield return Frames(2);
            Assert.AreEqual(CharacterDirection.Down, c.rig.Direction, "Spawns facing the camera");
            Assert.AreEqual("head", SpriteOf(c.rig, "Head"));

            input.move = new Vector2(0, 1);
            yield return Seconds(0.15f);
            Assert.AreEqual(CharacterDirection.Up, c.rig.Direction);
            Assert.AreEqual(HeadView.Back, c.rig.View);
            Assert.AreEqual("head_back", SpriteOf(c.rig, "Head"));
            Assert.AreEqual("hair_long_back", SpriteOf(c.rig, "HairFront"));
            Assert.IsNull(SpriteOf(c.rig, "Eye_L"), "No eyes on the back of the head");
            Assert.IsNull(SpriteOf(c.rig, "Eye_R"), "No eyes on the back of the head");
            Assert.AreEqual("torso_f_back", SpriteOf(c.rig, "Torso"));

            input.move = new Vector2(-1, 0);
            yield return Seconds(0.15f);
            Assert.AreEqual(CharacterDirection.Left, c.rig.Direction);
            Assert.AreEqual(-1, c.rig.Facing, "Left profile is the right profile mirrored");
            Assert.AreEqual("head_side", SpriteOf(c.rig, "Head"));
            Assert.AreEqual("hair_long_side", SpriteOf(c.rig, "HairFront"));
            Assert.AreEqual("hairback_long_side", SpriteOf(c.rig, "HairBack"));
            Assert.IsNull(SpriteOf(c.rig, "Eye_L"), "Profile shows one eye");
            Assert.AreEqual("iris", SpriteOf(c.rig, "Eye_R"));

            input.move = new Vector2(1, 0);
            yield return Seconds(0.15f);
            Assert.AreEqual(CharacterDirection.Right, c.rig.Direction);
            Assert.AreEqual(1, c.rig.Facing);
            Assert.AreEqual("head_side", SpriteOf(c.rig, "Head"));

            input.move = new Vector2(0, -1);
            yield return Seconds(0.15f);
            Assert.AreEqual(CharacterDirection.Down, c.rig.Direction);
            Assert.AreEqual("head", SpriteOf(c.rig, "Head"));
            Assert.AreEqual("hair_long", SpriteOf(c.rig, "HairFront"));
            Assert.AreEqual("iris", SpriteOf(c.rig, "Eye_L"));
            Assert.AreEqual("torso_f", SpriteOf(c.rig, "Torso"));
        }

        [UnityTest]
        public IEnumerator Direction_LayersNearLimbsInFrontOfBody()
        {
            ScriptedCharacterInput input;
            CrewMemberInput c = Spawn(1, Vector3.zero, out input);
            yield return Frames(2);
            CharacterRig rig = c.rig;

            // Straight up / down: the far arm and shoulder go behind the torso, picked by which way the feet face
            // (moving up, feet right -> screen-left arm behind; feet left -> screen-right arm behind; moving down it is
            // the arm on the feet's side). Both legs stay in front of the hips.
            foreach (int feet in new[] { 1, -1 })
            {
                foreach (Vector2 move in new[] { new Vector2(0, 1), new Vector2(0, -1) })
                {
                    input.move = new Vector2(feet, 0); // set the way the feet point
                    yield return Seconds(0.1f);
                    input.move = move;
                    yield return Seconds(0.15f);
                    string ctx = (move.y > 0 ? "Up" : "Down") + ", feet " + (feet > 0 ? "right" : "left") + ": ";
                    Assert.AreEqual(feet, rig.Facing, ctx + "facing is kept when moving straight up/down");
                    // Screen side of a rig bone: rig _R is screen-right unless mirrored.
                    string screenLeft = feet > 0 ? "_L" : "_R", screenRight = feet > 0 ? "_R" : "_L";
                    string behindSide = move.y > 0 ? (feet > 0 ? screenLeft : screenRight) : (feet > 0 ? screenRight : screenLeft);
                    string frontSide = behindSide == "_L" ? "_R" : "_L";
                    foreach (string p in new[] { "UpperArm", "Forearm", "Sleeve", "Hand" })
                    {
                        Assert.Less(Order(rig, p + behindSide), Order(rig, "Torso"), ctx + p + behindSide + " behind torso");
                        Assert.Greater(Order(rig, p + frontSide), Order(rig, "Torso"), ctx + p + frontSide + " in front of torso");
                    }
                    foreach (string s in new[] { "_L", "_R" })
                        Assert.Greater(Order(rig, "Thigh" + s), Order(rig, "Hips"), ctx + "leg" + s + " in front of hips");
                }
            }

            // Down-right / down-left: the near (trailing, rig _L) arm and leg in front, the far (leading, rig _R) behind.
            foreach (Vector2 move in new[] { new Vector2(1, -1), new Vector2(-1, -1) })
            {
                input.move = move;
                yield return Seconds(0.15f);
                Assert.AreEqual(move.x > 0 ? CharacterDirection.DownRight : CharacterDirection.DownLeft, rig.Direction);
                Assert.AreEqual(move.x > 0 ? 1 : -1, rig.Facing);
                Assert.AreEqual(HeadView.Front, rig.View);
                foreach (string p in new[] { "UpperArm_L", "Forearm_L", "Sleeve_L", "Hand_L" })
                    Assert.Greater(Order(rig, p), Order(rig, "Torso"), move + ": near " + p + " in front of torso");
                foreach (string p in new[] { "UpperArm_R", "Forearm_R", "Sleeve_R", "Hand_R", "Weapon" })
                    Assert.Less(Order(rig, p), Order(rig, "Torso"), move + ": far " + p + " behind torso");
                foreach (string p in new[] { "Thigh_L", "Shin_L", "Foot_L" })
                    Assert.Greater(Order(rig, p), Order(rig, "Hips"), move + ": near " + p + " in front of hips");
                foreach (string p in new[] { "Thigh_R", "Shin_R", "Foot_R" })
                    Assert.Less(Order(rig, p), Order(rig, "Hips"), move + ": far " + p + " behind hips");
                Assert.Less(rig.Part("UpperArm_R").color.r, rig.Part("UpperArm_L").color.r, "Far arm is shaded");
                foreach (string eye in new[] { "Eye_L", "Eye_R" })
                {
                    Assert.Greater(Order(rig, eye), Order(rig, "Head"), move + ": " + eye + " drawn over the face");
                    Assert.AreEqual(rig.Part("Eye_L").color, rig.Part(eye).color, move + ": " + eye + " not shaded");
                }
            }

            // Up-right: seen from behind, so the leading-side (rig _R) arm and leg are the near ones.
            input.move = new Vector2(1, 1);
            yield return Seconds(0.15f);
            Assert.AreEqual(CharacterDirection.UpRight, rig.Direction);
            Assert.AreEqual(HeadView.Back, rig.View);
            Assert.Greater(Order(rig, "UpperArm_R"), Order(rig, "Torso"));
            Assert.Less(Order(rig, "UpperArm_L"), Order(rig, "Torso"));
            Assert.Greater(Order(rig, "Thigh_R"), Order(rig, "Hips"));
            Assert.Less(Order(rig, "Thigh_L"), Order(rig, "Hips"));
        }

        // ---------------------------------------------------------------- sprites vs environment geometry

        BoxCollider Block(string name, Vector3 center, Vector3 size)
        {
            GameObject go = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
            go.name = name;
            go.transform.position = center;
            go.transform.localScale = size;
            Physics.SyncTransforms(); // raycasts see the block before the next physics step
            return go.GetComponent<BoxCollider>();
        }

        /// <summary>Sample points of every visible sprite part: its joint and the centre of its art.</summary>
        static List<KeyValuePair<string, Vector3>> SpritePoints(CharacterRig rig)
        {
            List<KeyValuePair<string, Vector3>> pts = new List<KeyValuePair<string, Vector3>>();
            foreach (SpriteRenderer r in rig.GetComponentsInChildren<SpriteRenderer>())
            {
                if (!r.enabled || r.sprite == null) continue;
                pts.Add(new KeyValuePair<string, Vector3>(r.name + " joint", r.transform.position));
                pts.Add(new KeyValuePair<string, Vector3>(r.name + " art", r.transform.TransformPoint(r.sprite.bounds.center)));
            }
            return pts;
        }

        /// <summary>What the camera sees: a point is hidden by a box when it is inside it or the box is between it and the camera.</summary>
        static bool HiddenBy(Vector3 p, BoxCollider box)
        {
            if (box.bounds.Contains(p)) return true;
            RaycastHit hit;
            return box.Raycast(new Ray(p, -Camera.main.transform.forward), out hit, 200f);
        }

        static void AssertNothingHiddenBy(CharacterRig rig, BoxCollider box, string ctx)
        {
            foreach (KeyValuePair<string, Vector3> p in SpritePoints(rig))
                Assert.IsFalse(HiddenBy(p.Value, box), ctx + ": " + p.Key + " is drawn behind / inside the " + box.name);
        }

        [UnityTest]
        public IEnumerator Sprites_DoNotSinkIntoShelfTheyStandAgainst()
        {
            // Shelves the character presses against on its far side (north, east) and on a far diagonal corner.
            foreach (int index in new[] { 1, 3 }) // Character3 has the widest silhouette (afro)
            {
                ScriptedCharacterInput input;
                CrewMemberInput c = Spawn(index, Vector3.zero, out input);
                BoxCollider north = Block("ShelfNorth", new Vector3(0f, 0.8f, 0.3f + 0.6f + 0.05f), new Vector3(6f, 1.6f, 1.2f));
                yield return Frames(3);
                AssertNothingHiddenBy(c.rig, north, "Character" + index + " idle in front of shelf");

                // Walk up into it (back of head to the camera) and keep pushing so the collider is in contact.
                input.move = new Vector2(0f, 1f);
                yield return Seconds(0.6f);
                Assert.Less(c.transform.position.z, north.bounds.min.z, "Collider kept the character out of the shelf");
                AssertNothingHiddenBy(c.rig, north, "Character" + index + " walking into shelf");

                // Swing a weapon while pressed against it.
                input.move = new Vector2(1f, 1f);
                yield return Seconds(0.3f);
                input.attackHeld = true;
                yield return Seconds(0.12f);
                AssertNothingHiddenBy(c.rig, north, "Character" + index + " attacking against shelf");
                input.attackHeld = false;
                input.move = Vector2.zero;
                Object.Destroy(north.gameObject);
                Object.Destroy(c.gameObject);
                yield return Frames(2);

                c = Spawn(index, Vector3.zero, out input);
                BoxCollider east = Block("ShelfEast", new Vector3(0.3f + 0.6f + 0.05f, 0.8f, 0f), new Vector3(1.2f, 1.6f, 6f));
                input.move = new Vector2(1f, 0f);
                yield return Seconds(0.6f);
                AssertNothingHiddenBy(c.rig, east, "Character" + index + " walking right into shelf");
                input.move = Vector2.zero;
                Object.Destroy(east.gameObject);
                Object.Destroy(c.gameObject);
                yield return Frames(2);
            }
        }

        [UnityTest]
        public IEnumerator Sprites_StillHiddenByGeometryInFrontOfThem()
        {
            ScriptedCharacterInput input;
            CrewMemberInput c = Spawn(1, Vector3.zero, out input);
            // A store wall (3 high, 0.4 thick) right in front of the character (south, toward the camera).
            BoxCollider wall = Block("WallSouth", new Vector3(0f, 1.5f, -(0.3f + 0.2f + 0.05f)), new Vector3(6f, 3f, 0.4f));
            yield return Frames(3);
            foreach (string part in new[] { "Torso_Sprite", "Hips_Sprite", "Hand_L", "Hand_R", "UpperArm_L", "UpperArm_R" })
            {
                Transform t = FindDeep(c.rig.transform, part);
                Assert.IsNotNull(t, part);
                Assert.IsTrue(HiddenBy(t.position, wall), part + " should be hidden by the wall in front of the character");
            }
            input.move = new Vector2(0f, -1f); // walk into the wall
            yield return Seconds(0.5f);
            foreach (string part in new[] { "Torso_Sprite", "Hips_Sprite", "Hand_L", "Hand_R" })
                Assert.IsTrue(HiddenBy(FindDeep(c.rig.transform, part).position, wall), part + " should stay hidden while pressing into the wall");
            Assert.Less(c.rig.GetComponent<CharacterBillboard>().CurrentBias, 0.1f, "Depth bias backs off when geometry is in front");
        }

        static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name) return root;
            foreach (Transform child in root)
            {
                Transform t = FindDeep(child, name);
                if (t != null) return t;
            }
            return null;
        }

        [Test]
        public void Direction_FromScreenVectorCoversAllEight()
        {
            Assert.AreEqual(CharacterDirection.Down, CharacterLook.DirectionFromScreen(new Vector2(0, -1)));
            Assert.AreEqual(CharacterDirection.DownRight, CharacterLook.DirectionFromScreen(new Vector2(1, -1)));
            Assert.AreEqual(CharacterDirection.Right, CharacterLook.DirectionFromScreen(new Vector2(1, 0)));
            Assert.AreEqual(CharacterDirection.UpRight, CharacterLook.DirectionFromScreen(new Vector2(1, 1)));
            Assert.AreEqual(CharacterDirection.Up, CharacterLook.DirectionFromScreen(new Vector2(0, 1)));
            Assert.AreEqual(CharacterDirection.UpLeft, CharacterLook.DirectionFromScreen(new Vector2(-1, 1)));
            Assert.AreEqual(CharacterDirection.Left, CharacterLook.DirectionFromScreen(new Vector2(-1, 0)));
            Assert.AreEqual(CharacterDirection.DownLeft, CharacterLook.DirectionFromScreen(new Vector2(-1, -1)));
        }

        [UnityTest]
        public IEnumerator Attack_SwingsAndDamagesEnemyInFront()
        {
            ScriptedCharacterInput input;
            CrewMemberInput c = Spawn(1, Vector3.zero, out input);
            input.move = new Vector2(1, 0);
            yield return Frames(2);
            input.move = Vector2.zero;
            yield return Frames(2);
            GameObject dummy = Track(new GameObject("Enemy Dummy"));
            dummy.transform.position = c.transform.position + c.WorldFacing * 1f;
            Health h = dummy.AddComponent<Health>();
            h.team = Team.Enemy;
            h.Init(10f);
            input.attackHeld = true;
            yield return WaitForState(c.animator, "Attack");
            input.attackHeld = false;
            yield return Seconds(0.3f);
            Assert.Less(h.current, 10f, "Attack did not damage the enemy in front");
            Assert.Greater(c.HitsLanded, 0);
        }

        [UnityTest]
        public IEnumerator Dodge_DashesFastAndIsInvulnerable()
        {
            ScriptedCharacterInput input;
            CrewMemberInput c = Spawn(1, Vector3.zero, out input);
            yield return Frames(2);
            Vector3 start = c.transform.position;
            input.move = new Vector2(1, 0);
            input.dodge = true;
            yield return Frames(2);
            Assert.IsTrue(c.IsDodging);
            Assert.IsTrue(c.health.invulnerable, "Dodge must make the crew member invulnerable");
            yield return WaitForState(c.animator, "Dodge");
            yield return Seconds(0.35f);
            Assert.IsFalse(c.health.invulnerable);
            float dodged = Flat(c.transform.position - start).magnitude;
            Assert.Greater(dodged, c.moveSpeed * c.dodgeDuration * 1.8f, "Dodge should cover much more ground than walking");
        }

        [UnityTest]
        public IEnumerator Action_IsProximityTriggered()
        {
            ScriptedCharacterInput input;
            CrewMemberInput c = Spawn(1, Vector3.zero, out input);
            GameObject zoneGo = Track(new GameObject("Zone"));
            zoneGo.transform.position = new Vector3(0f, 1f, 0f);
            BoxCollider bc = zoneGo.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.size = new Vector3(2f, 2f, 2f);
            CharacterActionZone zone = zoneGo.AddComponent<CharacterActionZone>();
            zone.duration = 0.5f;
            zone.repeatable = false;
            int completed = 0;
            zone.onCompleted.AddListener(w => completed++);
            yield return WaitForState(c.animator, "Action", 2f);
            Assert.AreEqual(CrewMemberInput.ActionState.Action, c.State);
            Assert.AreSame(zone, c.CurrentZone);
            yield return Seconds(0.7f);
            Assert.AreEqual(1, completed, "Standing in the zone should complete the action");
            Assert.IsTrue(zone.completed);
            yield return WaitForState(c.animator, "Idle");
        }

        [UnityTest]
        public IEnumerator Action_StopsWhenWalkingAway()
        {
            ScriptedCharacterInput input;
            CrewMemberInput c = Spawn(1, Vector3.zero, out input);
            GameObject zoneGo = Track(new GameObject("Zone"));
            zoneGo.transform.position = new Vector3(0f, 1f, 0f);
            BoxCollider bc = zoneGo.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.size = new Vector3(1.5f, 2f, 1.5f);
            CharacterActionZone zone = zoneGo.AddComponent<CharacterActionZone>();
            zone.duration = 99f;
            yield return WaitForState(c.animator, "Action", 2f);
            input.move = new Vector2(0, -1);
            yield return Seconds(0.8f);
            input.move = Vector2.zero;
            yield return Seconds(0.3f);
            Assert.IsNull(c.CurrentZone);
            Assert.AreEqual(0, zone.Occupants);
            Assert.AreNotEqual(CrewMemberInput.ActionState.Action, c.State);
        }

        CharacterPickup MakePickup(PickupKind kind, Vector3 at)
        {
            GameObject go = Track(new GameObject("Pickup " + kind));
            go.transform.position = at;
            CharacterPickup p = go.AddComponent<CharacterPickup>();
            p.kind = kind;
            p.weapon = Data<CharacterWeaponData>("Weapon_FireAxe");
            p.armor = Data<CharacterArmorData>("Armor_RiotArmor");
            p.item = Data<CharacterItemData>("Item_CandyBar");
            return p;
        }

        [UnityTest]
        public IEnumerator Pickup_EquipsWeaponArmorAndItem()
        {
            ScriptedCharacterInput input;
            CrewMemberInput c = Spawn(1, Vector3.zero, out input);
            yield return Frames(2);
            Sprite boxCutter = c.rig.Part("Weapon").sprite;

            MakePickup(PickupKind.Weapon, new Vector3(0.5f, 0f, 0f));
            input.interact = true;
            yield return WaitForState(c.animator, "Pickup");
            Assert.AreEqual("Fire Axe", c.CurrentWeapon.displayName);
            Assert.AreNotSame(boxCutter, c.rig.Part("Weapon").sprite, "Weapon sprite in hand did not change");
            yield return Seconds(0.6f);

            MakePickup(PickupKind.Armor, new Vector3(0.5f, 0f, 0f));
            input.interact = true;
            yield return Seconds(0.6f);
            Assert.AreEqual("Riot Armor", c.armor.displayName);
            Assert.IsTrue(c.rig.Part("Armor").enabled, "Armor overlay not shown");
            Assert.Greater(c.health.damageReduction, 0f);

            MakePickup(PickupKind.Item, new Vector3(0.5f, 0f, 0f));
            input.interact = true;
            yield return Seconds(0.6f);
            Assert.IsNotNull(c.items[0]);
            Assert.AreEqual("Candy Bar", c.items[0].displayName);
        }

        [UnityTest]
        public IEnumerator Pickup_GrabsPushesAndReleasesCart()
        {
            ScriptedCharacterInput input;
            CrewMemberInput c = Spawn(1, Vector3.zero, out input);
            yield return Frames(2);
            CharacterPickup cart = MakePickup(PickupKind.Cart, new Vector3(0.8f, 0f, 0f));
            input.interact = true;
            yield return Seconds(0.5f);
            Assert.AreSame(cart, c.PushedCart);
            input.move = new Vector2(1, 0);
            yield return Seconds(0.5f);
            Assert.AreEqual(CrewMemberInput.ActionState.Push, c.State);
            Assert.IsTrue(InState(c.animator, "Push"));
            float ahead = Vector3.Dot(Flat(cart.transform.position - c.transform.position), c.WorldFacing);
            Assert.Greater(ahead, 0.5f, "Cart should be pushed in front of the crew member");
            input.move = Vector2.zero;
            input.interact = true;
            yield return Frames(3);
            Assert.IsNull(c.PushedCart);
            Assert.IsNull(cart.holder);
        }

        [UnityTest]
        public IEnumerator UseItem_ConsumesSlotAndPlaysAnimation()
        {
            ScriptedCharacterInput input;
            CrewMemberInput c = Spawn(1, Vector3.zero, out input);
            yield return Frames(2);
            c.items[1] = Data<CharacterItemData>("Item_BeefJerky");
            c.health.current = 5f;
            input.item = 1;
            yield return WaitForState(c.animator, "UseItem");
            Assert.IsNull(c.items[1], "Used item must leave its slot");
            Assert.AreEqual(9f, c.health.current, 0.01f, "Beef jerky heals 4");
            Assert.AreEqual(CrewMemberInput.ActionState.UseItem, c.State);
            Assert.IsTrue(c.rig.Part("Item").enabled, "Item should show in hand while used");
            yield return Seconds(0.8f);
            Assert.IsFalse(c.rig.Part("Item").enabled);
            input.item = 2; // empty slot: nothing happens
            yield return Frames(2);
            Assert.AreNotEqual(CrewMemberInput.ActionState.UseItem, c.State);
        }

        // ---------------------------------------------------------------- appearance + CharacterEditor

        [UnityTest]
        public IEnumerator Appearance_ChangesOnlyChosenElements()
        {
            ScriptedCharacterInput input;
            CrewMemberInput c = Spawn(1, Vector3.zero, out input);
            yield return null;
            Sprite shirt = c.rig.Part("Torso").sprite;
            CharacterAppearance a = new CharacterAppearance
            {
                body = BodyType.Male, eyes = EyeColor.Blue, skin = SkinColor.Black, hairStyle = HairStyle.Mohawk,
                hairColor = HairColor.Green, facialHair = FacialHairStyle.Imperial,
            };
            c.rig.ApplyAppearance(a);
            CharacterPartLibrary lib = c.rig.library;
            Assert.AreEqual("hair_mohawk", c.rig.Part("HairFront").sprite.name);
            Assert.AreEqual("facial_imperial", c.rig.Part("FacialHair").sprite.name);
            Assert.AreEqual(lib.Hair(HairColor.Green), c.rig.Part("HairFront").color);
            Assert.AreEqual(lib.Eye(EyeColor.Blue), c.rig.Part("Eye_L").color);
            Assert.AreEqual(lib.Skin(SkinColor.Black), c.rig.Part("Head").color);
            Assert.AreSame(shirt, c.rig.Part("Torso").sprite, "Uniform must not change");
        }

        CharacterEditor SpawnEditor()
        {
            GameObject go = Track(Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(EditorPrefab)));
            return go.GetComponent<CharacterEditor>();
        }

        [UnityTest]
        public IEnumerator Editor_HasAllSubmenusAndPreviewButtons()
        {
            CharacterEditor e = SpawnEditor();
            yield return null;
            Assert.IsNotNull(e.GetComponent<Canvas>());
            Dictionary<CharacterEditor.Category, Type> enums = new Dictionary<CharacterEditor.Category, Type>
            {
                { CharacterEditor.Category.EyeColor, typeof(EyeColor) }, { CharacterEditor.Category.SkinColor, typeof(SkinColor) },
                { CharacterEditor.Category.HairStyle, typeof(HairStyle) }, { CharacterEditor.Category.HairColor, typeof(HairColor) },
                { CharacterEditor.Category.FacialHair, typeof(FacialHairStyle) }, { CharacterEditor.Category.Body, typeof(BodyType) },
            };
            foreach (KeyValuePair<CharacterEditor.Category, Type> kv in enums)
            {
                Assert.IsTrue(e.submenus.Exists(s => s.category == kv.Key && s.panel != null && s.tab != null), "Missing submenu " + kv.Key);
                List<CharacterEditor.OptionButton> opts = e.options.FindAll(o => o.category == kv.Key);
                Assert.AreEqual(Enum.GetValues(kv.Value).Length, opts.Count, "Wrong option count in " + kv.Key);
                foreach (CharacterEditor.OptionButton o in opts)
                {
                    Assert.IsNotNull(o.button);
                    Assert.IsNotNull(o.baseImage.sprite, kv.Key + " option " + o.value + " has no preview image");
                    Assert.IsTrue(o.baseImage.enabled);
                    float shown = o.baseImage.rectTransform.rect.height * o.baseImage.rectTransform.lossyScale.y / e.transform.lossyScale.y;
                    Assert.GreaterOrEqual(shown, kv.Key == CharacterEditor.Category.EyeColor ? 50f : 95f, kv.Key + " option " + o.value + " preview is too small (" + shown + " px)");
                }
            }
            CharacterEditor.OptionButton blueEyes = e.options.Find(o => o.category == CharacterEditor.Category.EyeColor && o.value == (int)EyeColor.Blue);
            Assert.AreEqual("iris_preview", blueEyes.front.sprite.name, "Blue eye button should preview a blue eye");
            Assert.AreEqual(e.library.Eye(EyeColor.Blue), blueEyes.front.color);
            Assert.IsFalse(e.submenus.Exists(s => s.panel.name.ToLower().Contains("uniform")), "The uniform must not be editable");
        }

        [UnityTest]
        public IEnumerator Editor_ButtonsEditPreviewAndBoundCharacter()
        {
            ScriptedCharacterInput input;
            CrewMemberInput c = Spawn(1, Vector3.zero, out input);
            CharacterEditor e = SpawnEditor();
            yield return null;
            e.Bind(c.rig, 99);
            Sprite shirt = c.rig.Part("Torso").sprite;

            e.options.Find(o => o.category == CharacterEditor.Category.HairStyle && o.value == (int)HairStyle.Afro).button.onClick.Invoke();
            e.options.Find(o => o.category == CharacterEditor.Category.HairColor && o.value == (int)HairColor.Pink).button.onClick.Invoke();
            e.options.Find(o => o.category == CharacterEditor.Category.EyeColor && o.value == (int)EyeColor.Green).button.onClick.Invoke();
            e.options.Find(o => o.category == CharacterEditor.Category.SkinColor && o.value == (int)SkinColor.LightYellow).button.onClick.Invoke();
            e.options.Find(o => o.category == CharacterEditor.Category.FacialHair && o.value == (int)FacialHairStyle.LongBeard).button.onClick.Invoke();
            e.submenus.Find(s => s.category == CharacterEditor.Category.HairColor).tab.onClick.Invoke();
            yield return null;

            Assert.AreEqual(CharacterEditor.Category.HairColor, e.ActiveCategory);
            Assert.IsTrue(e.submenus.Find(s => s.category == CharacterEditor.Category.HairColor).panel.activeSelf);
            Assert.IsFalse(e.submenus.Find(s => s.category == CharacterEditor.Category.EyeColor).panel.activeSelf);
            foreach (CharacterEditor.Submenu s in e.submenus)
            {
                Text tabLabel = s.tab.GetComponentInChildren<Text>(true);
                Color bg = ((Image)s.tab.targetGraphic).color;
                float contrast = Mathf.Abs(tabLabel.color.grayscale - bg.grayscale);
                Assert.Greater(contrast, 0.4f, "Tab " + s.category + " label is unreadable on its background (contrast " + contrast + ")");
            }
            Assert.AreEqual(HairStyle.Afro, c.rig.appearance.hairStyle);
            Assert.AreEqual("hair_afro", c.rig.Part("HairFront").sprite.name);
            Assert.AreEqual(e.library.Hair(HairColor.Pink), c.rig.Part("HairFront").color);
            Assert.AreEqual(e.library.Eye(EyeColor.Green), c.rig.Part("Eye_R").color);
            Assert.AreEqual("facial_longbeard", c.rig.Part("FacialHair").sprite.name);
            Assert.AreEqual("hair_afro", e.preview.Part("HairFront").sprite.name, "Editor preview did not update");
            Assert.AreSame(shirt, c.rig.Part("Torso").sprite);

            e.SaveAndApply();
            CharacterAppearance saved;
            Assert.IsTrue(CharacterAppearance.TryLoad(99, out saved));
            Assert.IsTrue(saved.SameAs(c.rig.appearance));
        }

        [UnityTest]
        public IEnumerator Editor_NameField_IsSavedBySaveAndApply()
        {
            ScriptedCharacterInput input;
            CrewMemberInput c = Spawn(1, Vector3.zero, out input);
            CharacterEditor e = SpawnEditor();
            yield return null;
            e.Bind(c.rig, 99);

            Assert.IsNotNull(e.nameField, "the prefab has a NAME field wired to the editor");
            Assert.AreSame(e.nameField, e.transform.Find("NameField").GetComponent<InputField>());
            Assert.AreEqual(CharacterAppearance.MaxNameLength, e.nameField.characterLimit);
            Assert.AreEqual(InputField.LineType.SingleLine, e.nameField.lineType);

            e.nameField.text = "  Dana Ruiz  "; // typing fires On Value Changed
            yield return null;
            Assert.AreEqual("Dana Ruiz", e.appearance.characterName, "the typed name, trimmed");
            Assert.IsFalse(e.Saved);

            e.Randomize();
            Assert.AreEqual("Dana Ruiz", e.appearance.characterName, "RANDOMIZE changes the look, not the name");

            // Clicking the prefab's SAVE & APPLY button saves the name with the look.
            e.transform.Find("SaveAndApply").GetComponent<Button>().onClick.Invoke();
            yield return null;
            Assert.IsTrue(e.Saved);
            CharacterAppearance saved;
            Assert.IsTrue(CharacterAppearance.TryLoad(99, out saved));
            Assert.AreEqual("Dana Ruiz", saved.characterName, "the name is saved");
            Assert.AreEqual("Dana Ruiz", c.rig.appearance.characterName, "and applied to the character");
            Assert.IsTrue(saved.SameAs(c.rig.appearance));

            // An unsaved rename is reverted by CLOSE, like any other unsaved edit.
            e.nameField.text = "Somebody Else";
            e.Close();
            Assert.AreEqual("Dana Ruiz", e.appearance.characterName);
            Assert.IsTrue(CharacterAppearance.TryLoad(99, out saved));
            Assert.AreEqual("Dana Ruiz", saved.characterName);

            // Opening the editor again shows the saved name.
            CharacterEditor again = SpawnEditor();
            yield return null;
            again.Bind(c.rig, 99);
            Assert.AreEqual("Dana Ruiz", again.nameField.text);

            // Long names are cut to the limit.
            again.SetCharacterName("Bartholomew Montgomery-Fitzgerald III");
            Assert.AreEqual(CharacterAppearance.MaxNameLength, again.appearance.characterName.Length);
        }

        // ---------------------------------------------------------------- revision regression tests (CharacterRevisionLog.md)

        static AnimationClip ClipAsset(string name) { return AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/ClosingCrew/Art/Characters/Animations/" + name + ".anim"); }

        [Test]
        public void D4_ClipLengths_MatchGameplayLocks()
        {
            Assert.AreEqual(ClipAsset("Attack").length, CrewMemberInput.AttackLockTime, 0.02f);
            Assert.AreEqual(ClipAsset("Pickup").length, CrewMemberInput.PickupLockTime, 0.02f);
            Assert.AreEqual(ClipAsset("UseItem").length, CrewMemberInput.UseItemLockTime, 0.02f);
        }

        [UnityTest]
        public IEnumerator D2_PushIdleWhenCartIsStill_PushWhenMoving()
        {
            ScriptedCharacterInput input;
            CrewMemberInput c = Spawn(1, Vector3.zero, out input);
            yield return Frames(2);
            MakePickup(PickupKind.Cart, new Vector3(0.8f, 0f, 0f));
            input.interact = true;
            yield return Seconds(0.8f);
            Assert.IsTrue(InState(c.animator, "PushIdle"), "A still cart must not play the walking push cycle");
            input.move = new Vector2(1, 0);
            yield return WaitForState(c.animator, "Push");
            input.move = Vector2.zero;
            yield return WaitForState(c.animator, "PushIdle");
        }

        [UnityTest]
        public IEnumerator D2_WalkPlaybackFollowsGroundSpeed()
        {
            ScriptedCharacterInput input;
            CrewMemberInput c = Spawn(1, Vector3.zero, out input);
            input.move = new Vector2(0.5f, 0f);
            yield return WaitForState(c.animator, "Walk");
            yield return Seconds(0.2f);
            Assert.AreEqual(0.5f, c.animator.GetFloat(CrewMemberInput.MoveSpeedParam), 0.05f);
            Assert.AreEqual(0.5f, c.animator.GetCurrentAnimatorStateInfo(0).speedMultiplier, 0.05f, "Walk cycle should slow down with the stick");
        }

        [UnityTest]
        public IEnumerator D3_Damage_FlashesRedThenRestoresColours()
        {
            ScriptedCharacterInput input;
            CrewMemberInput c = Spawn(1, Vector3.zero, out input);
            yield return Frames(2);
            Color skin = c.rig.Part("Head").color;
            c.health.TakeDamage(1f, null);
            yield return null;
            Assert.IsTrue(c.rig.IsFlashing);
            Assert.AreNotEqual(Color.white, c.rig.Part("Torso").color, "Hit should tint the sprite parts");
            yield return Seconds(0.4f);
            Assert.AreEqual(Color.white, c.rig.Part("Torso").color);
            Assert.AreEqual(skin, c.rig.Part("Head").color, "Skin tint must come back after the flash");
            Assert.Greater(c.rig.transform.localScale.x * c.rig.Facing, 0f, "Flash must not break mirroring");
        }

        [UnityTest]
        public IEnumerator SN4_Death_PlaysDownedAndStopsControl()
        {
            ScriptedCharacterInput input;
            CrewMemberInput c = Spawn(1, Vector3.zero, out input);
            yield return Frames(2);
            c.health.TakeDamage(999f, null);
            yield return WaitForState(c.animator, "Downed");
            Assert.AreEqual(CrewMemberInput.ActionState.Downed, c.State);
            Vector3 p = c.transform.position;
            input.move = new Vector2(1, 0);
            yield return Seconds(0.3f);
            Assert.Less(Flat(c.transform.position - p).magnitude, 0.01f, "A downed crew member must not move");
        }

        [UnityTest]
        public IEnumerator D5_UsingAnItem_HidesTheWeaponUntilDone()
        {
            ScriptedCharacterInput input;
            CrewMemberInput c = Spawn(1, Vector3.zero, out input);
            yield return Frames(2);
            c.items[0] = Data<CharacterItemData>("Item_EnergyDrink");
            input.item = 0;
            yield return Frames(2);
            Assert.IsFalse(c.rig.Part("Weapon").enabled, "Weapon should leave the hand while the item is used");
            Assert.IsTrue(c.rig.Part("Item").enabled);
            yield return Seconds(0.8f);
            Assert.IsTrue(c.rig.Part("Weapon").enabled, "Weapon should return after the item");
            Assert.IsFalse(c.rig.Part("Item").enabled);
        }

        [UnityTest]
        public IEnumerator D11_DodgeCancelsAPendingSwing()
        {
            ScriptedCharacterInput input;
            CrewMemberInput c = Spawn(1, Vector3.zero, out input);
            input.move = new Vector2(1, 0);
            yield return Frames(2);
            input.move = Vector2.zero;
            yield return Frames(2);
            GameObject dummy = Track(new GameObject("Enemy Dummy"));
            dummy.transform.position = c.transform.position + c.WorldFacing * 1f;
            Health h = dummy.AddComponent<Health>();
            h.team = Team.Enemy;
            h.Init(10f);
            input.attackHeld = true;
            yield return null;
            input.attackHeld = false;
            input.move = new Vector2(-1, 0);
            input.dodge = true;
            yield return Seconds(0.4f);
            Assert.AreEqual(10f, h.current, 0.001f, "The swing was cancelled by the dodge and must not land");
        }

        [UnityTest]
        public IEnumerator D8_ZoneForgetsDestroyedCrew()
        {
            ScriptedCharacterInput input;
            CrewMemberInput c = Spawn(1, Vector3.zero, out input);
            GameObject zoneGo = Track(new GameObject("Zone"));
            zoneGo.transform.position = new Vector3(0f, 1f, 0f);
            BoxCollider bc = zoneGo.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.size = new Vector3(2f, 2f, 2f);
            CharacterActionZone zone = zoneGo.AddComponent<CharacterActionZone>();
            zone.duration = 99f;
            yield return WaitForState(c.animator, "Action", 2f);
            Assert.AreEqual(1, zone.Occupants);
            Object.Destroy(c.gameObject);
            yield return Frames(2);
            Assert.AreEqual(0, zone.Occupants, "Destroyed crew must leave the zone");
        }

        [UnityTest]
        public IEnumerator D9_OnlyOneCrewMemberTakesTheKeyboard()
        {
            GameObject a = Track(Object.Instantiate(Prefab(1), new Vector3(-2, 0, 0), Quaternion.identity));
            GameObject b = Track(Object.Instantiate(Prefab(2), new Vector3(2, 0, 0), Quaternion.identity));
            yield return null;
            Assert.AreEqual(CrewMemberInput.InputMode.KeyboardMouse, a.GetComponent<CrewMemberInput>().inputMode);
            Assert.AreEqual(CrewMemberInput.InputMode.None, b.GetComponent<CrewMemberInput>().inputMode, "A second prefab must not also follow WASD");
            Assert.AreSame(a.GetComponent<CrewMemberInput>(), CrewMemberInput.KeyboardOwner);
        }

        [UnityTest]
        public IEnumerator D6_EditorClose_RevertsUnsavedEdits_SaveKeepsThem()
        {
            ScriptedCharacterInput input;
            CrewMemberInput c = Spawn(1, Vector3.zero, out input);
            CharacterEditor e = SpawnEditor();
            yield return null;
            e.Bind(c.rig, 99);
            HairStyle original = c.rig.appearance.hairStyle;
            e.SelectHairStyle((int)HairStyle.Mohawk);
            Assert.AreEqual(HairStyle.Mohawk, c.rig.appearance.hairStyle, "Edits preview live on the character");
            e.Close();
            Assert.AreEqual(original, c.rig.appearance.hairStyle, "Close without saving must revert");
            e.gameObject.SetActive(true);
            e.Bind(c.rig, 99);
            e.SelectHairStyle((int)HairStyle.Afro);
            e.SaveAndApply();
            e.Close();
            Assert.AreEqual(HairStyle.Afro, c.rig.appearance.hairStyle, "Saved edits survive Close");
        }

        [UnityTest]
        public IEnumerator SC2_EveryEditorButtonPreviewsItsOwnElement()
        {
            CharacterEditor e = SpawnEditor();
            yield return null;
            CharacterPartLibrary lib = e.library;
            foreach (CharacterEditor.OptionButton o in e.options)
            {
                string what = o.category + " " + CharacterEditor.LabelOf(o.category, o.value);
                switch (o.category)
                {
                    case CharacterEditor.Category.Body:
                        Assert.AreEqual(o.value == (int)BodyType.Female ? "torso_f" : "torso_m", o.baseImage.sprite.name, what); break;
                    case CharacterEditor.Category.EyeColor:
                        Assert.AreEqual(lib.Eye((EyeColor)o.value), o.front.color, what); break;
                    case CharacterEditor.Category.SkinColor:
                        Assert.AreEqual(lib.Skin((SkinColor)o.value), o.baseImage.color, what); break;
                    case CharacterEditor.Category.HairStyle:
                        Assert.AreEqual(CharacterPartLibrary.HairFrontSprite((HairStyle)o.value), o.front.sprite.name, what); break;
                    case CharacterEditor.Category.HairColor:
                        Assert.AreEqual(lib.Hair((HairColor)o.value), o.front.color, what); break;
                    default:
                        Assert.AreEqual(CharacterPartLibrary.FacialSprite((FacialHairStyle)o.value), o.front.sprite.name, what); break;
                }
            }
        }

        [UnityTest]
        public IEnumerator SC1_RealKeyboardAndMouse_DriveEveryAction()
        {
            // Batch-mode test runs never give the Game view focus; without this the Input System resets
            // keyboard state as "background" input (InputTestFixture does the same).
            InputSettings.BackgroundBehavior oldBackground = InputSystem.settings.backgroundBehavior;
            InputSettings.EditorInputBehaviorInPlayMode oldEditor = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            Keyboard kb = InputSystem.AddDevice<Keyboard>();
            Mouse mouse = InputSystem.AddDevice<Mouse>();
            kb.MakeCurrent();
            mouse.MakeCurrent();
            try
            {
                ScriptedCharacterInput unused;
                CrewMemberInput c = Spawn(1, Vector3.zero, out unused);
                c.SetInput(new PlayerCharacterInput(PlayerInputSource.KeyboardMouse()), CrewMemberInput.InputMode.KeyboardMouse);
                yield return Frames(2);

                // W -> moves screen-up
                Vector3 start = c.transform.position;
                InputSystem.QueueStateEvent(kb, new KeyboardState(Key.W));
                yield return Seconds(0.3f);
                InputSystem.QueueStateEvent(kb, new KeyboardState());
                yield return Frames(2);
                Vector3 moved = Flat(c.transform.position - start);
                Assert.Greater(moved.magnitude, 0.5f, "W did not move the crew member");
                Assert.Less(Vector3.Angle(moved, CrewMemberInput.ToWorld(Vector2.up)), 8f);

                // Space -> dodge
                InputSystem.QueueStateEvent(kb, new KeyboardState(Key.Space));
                yield return Frames(2);
                Assert.IsTrue(c.IsDodging, "Space did not dodge");
                InputSystem.QueueStateEvent(kb, new KeyboardState());
                yield return Seconds(1f);

                // E -> pick up a weapon
                MakePickup(PickupKind.Weapon, c.transform.position + Vector3.right * 0.5f);
                InputSystem.QueueStateEvent(kb, new KeyboardState(Key.E));
                yield return Frames(2);
                InputSystem.QueueStateEvent(kb, new KeyboardState());
                yield return Seconds(0.6f);
                Assert.AreEqual("Fire Axe", c.CurrentWeapon.displayName, "E did not equip the weapon");

                // 1 -> use item
                c.items[0] = Data<CharacterItemData>("Item_CandyBar");
                InputSystem.QueueStateEvent(kb, new KeyboardState(Key.Digit1));
                yield return Frames(2);
                InputSystem.QueueStateEvent(kb, new KeyboardState());
                Assert.IsNull(c.items[0], "1 did not use the item in slot 1");
                yield return Seconds(0.8f);

                // Left click -> attack toward the mouse
                GameObject dummy = Track(new GameObject("Enemy Dummy"));
                dummy.transform.position = c.transform.position + CrewMemberInput.ToWorld(Vector2.right) * 1.2f;
                Health h = dummy.AddComponent<Health>();
                h.team = Team.Enemy;
                h.Init(10f);
                Vector3 aimAt = Camera.main.WorldToScreenPoint(dummy.transform.position + Vector3.up * 1f);
                InputSystem.QueueStateEvent(mouse, new MouseState { position = aimAt, buttons = 1 });
                yield return Seconds(0.3f);
                InputSystem.QueueStateEvent(mouse, new MouseState { position = aimAt });
                yield return Seconds(0.2f);
                Assert.Less(h.current, 10f, "Left click did not attack");
            }
            finally
            {
                InputSystem.RemoveDevice(kb);
                InputSystem.RemoveDevice(mouse);
                InputSystem.settings.backgroundBehavior = oldBackground;
                InputSystem.settings.editorInputBehaviorInPlayMode = oldEditor;
            }
        }

        // ---------------------------------------------------------------- CharacterReview camera zoom

        [Test]
        public void ReviewZoom_WheelUpZoomsInWheelDownZoomsOutClamped()
        {
            float inStep = CharacterReviewDirector.ZoomStep(5f, 120f, 0.12f, 3f, 7f);
            float outStep = CharacterReviewDirector.ZoomStep(5f, -120f, 0.12f, 3f, 7f);
            Assert.Less(inStep, 5f, "Wheel up must zoom in (smaller orthographic size)");
            Assert.Greater(outStep, 5f, "Wheel down must zoom out");
            Assert.AreEqual(inStep, CharacterReviewDirector.ZoomStep(5f, 1f, 0.12f, 3f, 7f), 1e-4f, "Normalised (1 per notch) deltas zoom the same as raw 120 deltas");
            Assert.AreEqual(3f, CharacterReviewDirector.ZoomStep(3.1f, 1200f, 0.12f, 3f, 7f), 1e-5f, "Clamped at the minimum zoom");
            Assert.AreEqual(7f, CharacterReviewDirector.ZoomStep(6.9f, -1200f, 0.12f, 3f, 7f), 1e-5f, "Clamped at the maximum zoom");
        }

        [UnityTest]
        public IEnumerator ReviewZoom_MouseWheelDrivesReviewCamera()
        {
            InputSettings.BackgroundBehavior oldBackground = InputSystem.settings.backgroundBehavior;
            InputSettings.EditorInputBehaviorInPlayMode oldEditor = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            Mouse mouse = InputSystem.AddDevice<Mouse>();
            mouse.MakeCurrent();
            try
            {
                ScriptedCharacterInput unused;
                CrewMemberInput c = Spawn(1, Vector3.zero, out unused);
                Camera cam = Camera.main;
                CharacterReviewDirector d = Track(new GameObject("Director")).AddComponent<CharacterReviewDirector>();
                d.reviewCamera = cam;
                d.characters.Add(c);
                yield return Seconds(1f);
                Assert.AreEqual(d.reviewOrthoSize, cam.orthographicSize, 0.05f, "Starts at the review zoom");

                float before = cam.orthographicSize;
                yield return Wheel(mouse, 120f, 3);
                yield return Seconds(0.6f);
                Assert.Less(cam.orthographicSize, before - 0.5f, "Mouse wheel up did not zoom in");

                before = cam.orthographicSize;
                yield return Wheel(mouse, -120f, 3);
                yield return Seconds(0.6f);
                Assert.Greater(cam.orthographicSize, before + 0.5f, "Mouse wheel down did not zoom out");

                yield return Wheel(mouse, 120f, 40);
                yield return Seconds(1f);
                Assert.AreEqual(3f, d.TargetOrthoSize, 1e-4f, "Zoom-in limit");
                Assert.AreEqual(3f, cam.orthographicSize, 0.02f, "Camera stops at the zoom-in limit");

                yield return Wheel(mouse, -120f, 60);
                yield return Seconds(1f);
                Assert.AreEqual(7f, d.TargetOrthoSize, 1e-4f, "Zoom-out limit");
                Assert.AreEqual(7f, cam.orthographicSize, 0.02f, "Camera stops at the zoom-out limit");
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);
                InputSystem.settings.backgroundBehavior = oldBackground;
                InputSystem.settings.editorInputBehaviorInPlayMode = oldEditor;
            }
        }

        [UnityTest]
        public IEnumerator ReviewZoom_CharacterReviewSceneStopsAtSeven()
        {
            // The real scene, as built by the pipeline: its saved zoom limits and its own camera.
            const string scenePath = "Assets/ClosingCrew/Scenes/CharacterReview.unity";
            AsyncOperation load = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(scenePath,
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Additive));
            while (!load.isDone) yield return null;
            UnityEngine.SceneManagement.Scene scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(scenePath);

            InputSettings.BackgroundBehavior oldBackground = InputSystem.settings.backgroundBehavior;
            InputSettings.EditorInputBehaviorInPlayMode oldEditor = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            Mouse mouse = InputSystem.AddDevice<Mouse>();
            Keyboard kb = InputSystem.AddDevice<Keyboard>();
            mouse.MakeCurrent();
            kb.MakeCurrent();
            try
            {
                CharacterReviewDirector d = null;
                foreach (GameObject root in scene.GetRootGameObjects())
                    if (d == null) d = root.GetComponentInChildren<CharacterReviewDirector>();
                Assert.IsNotNull(d, "CharacterReview scene has no CharacterReviewDirector");
                Assert.AreEqual(3f, d.minOrthoSize, "Scene zoom-in limit");
                Assert.AreEqual(7f, d.maxOrthoSize, "Scene zoom-out limit");
                Camera cam = d.reviewCamera;
                Assert.IsNotNull(cam);
                yield return Seconds(1f);
                Assert.LessOrEqual(cam.orthographicSize, 7f + 1e-3f, "Starting zoom is past the limit");

                // Scroll far out: stops exactly at 7 and stays there.
                yield return Wheel(mouse, -120f, 30);
                yield return Seconds(1f);
                Assert.AreEqual(7f, d.TargetOrthoSize, 1e-4f);
                Assert.AreEqual(7f, cam.orthographicSize, 0.02f, "Camera did not stop at the zoom-out limit");
                yield return Wheel(mouse, -120f, 10);
                yield return Seconds(0.3f);
                Assert.AreEqual(7f, cam.orthographicSize, 0.02f, "More wheel-down went past the zoom-out limit");

                // One notch back in moves off the limit immediately (no dead zone from scrolling past it).
                yield return Wheel(mouse, 120f, 1);
                yield return Seconds(1f);
                Assert.Less(cam.orthographicSize, 6.5f, "Wheel up did not zoom back in from the limit");

                // Z resets the zoom to its preset (5.5, the review zoom) from wherever the wheel left it.
                InputSystem.QueueStateEvent(kb, new KeyboardState(Key.Z));
                yield return null;
                InputSystem.QueueStateEvent(kb, new KeyboardState());
                for (float t = 0f; t < 1f; t += Time.deltaTime)
                {
                    Assert.LessOrEqual(cam.orthographicSize, 7f + 1e-3f, "Z reset zoom went past the zoom-out limit");
                    yield return null;
                }
                Assert.AreEqual(5.5f, d.gameplayOrthoSize, "Scene Z reset zoom");
                Assert.AreEqual(5.5f, cam.orthographicSize, 0.02f, "Z should reset the zoom to its preset");
                InputSystem.QueueStateEvent(kb, new KeyboardState(Key.Z));
                yield return null;
                InputSystem.QueueStateEvent(kb, new KeyboardState());
                yield return Seconds(1f);
                Assert.AreEqual(d.reviewOrthoSize, cam.orthographicSize, 0.02f, "Z again keeps the reset zoom");
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);
                InputSystem.RemoveDevice(kb);
                InputSystem.settings.backgroundBehavior = oldBackground;
                InputSystem.settings.editorInputBehaviorInPlayMode = oldEditor;
                UnityEngine.SceneManagement.SceneManager.UnloadSceneAsync(scene);
            }
            yield return Frames(2);
        }

        /// <summary>One wheel event per frame (the Input System resets the scroll delta every frame).</summary>
        static IEnumerator Wheel(Mouse mouse, float delta, int notches)
        {
            for (int i = 0; i < notches; i++)
            {
                InputSystem.QueueStateEvent(mouse, new MouseState { scroll = new Vector2(0f, delta) });
                yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState());
                yield return null;
            }
        }
    }
}
#endif
