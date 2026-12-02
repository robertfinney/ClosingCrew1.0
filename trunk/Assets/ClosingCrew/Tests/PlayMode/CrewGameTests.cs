using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ClosingCrew.Tests
{
    /// <summary>
    /// The generated crew in the real game: loads ClosingCrew.unity, starts a work day and checks that every player crew
    /// member wears a generated crew prefab body (sprite rig, animator, no CrewMemberInput) that animates with the game
    /// crew's actions, and that the camera zooms like the CharacterReview scene (mouse wheel 3-7, Z resets) while Q cycles
    /// weapons. Saves a capture of the crew in the game.
    /// </summary>
    public class CrewGameTests
    {
        const string ScenePath = "Assets/ClosingCrew/Scenes/ClosingCrew.unity";

        static GameManager Gm { get { return GameManager.Instance; } }

        InputSettings.BackgroundBehavior oldBackground;
        InputSettings.EditorInputBehaviorInPlayMode oldEditor;
        Keyboard kb;
        Mouse mouse;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            Random.InitState(99);
            // Batch runs never focus the Game view; route virtual device input to the game anyway.
            oldBackground = InputSystem.settings.backgroundBehavior;
            oldEditor = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            kb = InputSystem.AddDevice<Keyboard>();
            mouse = InputSystem.AddDevice<Mouse>();
            kb.MakeCurrent();
            mouse.MakeCurrent();
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#else
            yield return SceneManager.LoadSceneAsync("ClosingCrew", LoadSceneMode.Single);
#endif
            yield return null;
            yield return null;
            Gm.GoToHuddle();
            yield return null;
            Gm.StartWorkDay();
            yield return null;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            if (kb != null) InputSystem.RemoveDevice(kb);
            if (mouse != null) InputSystem.RemoveDevice(mouse);
            InputSystem.settings.backgroundBehavior = oldBackground;
            InputSystem.settings.editorInputBehaviorInPlayMode = oldEditor;
            if (GameManager.Instance != null) Object.Destroy(GameManager.Instance.gameObject);
            for (int s = 0; s < SceneManager.sceneCount; s++)
                foreach (GameObject root in SceneManager.GetSceneAt(s).GetRootGameObjects()) Object.Destroy(root);
            NavMesh.RemoveAllNavMeshData();
            yield return null;
            yield return null;
            CameraRig.ResetStatics();
            Enemy.All.Clear();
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

        [UnityTest]
        public IEnumerator Crew_WearTheGeneratedCrewPrefabs()
        {
            yield return null;
            Assert.Greater(Gm.Crew.Count, 0);
            foreach (CrewMember c in Gm.Crew)
            {
                Assert.IsNotNull(c.Body, c.DisplayName + " still uses the primitive crew look");
                Assert.IsNotNull(c.Body.rig, "no sprite rig");
                Assert.IsNotNull(c.Body.animator.runtimeAnimatorController, "no crew animator");
                Assert.IsNotNull(c.GetComponentInChildren<CharacterBillboard>());
                Assert.IsEmpty(c.GetComponentsInChildren<CrewMemberInput>(true), "the prefab's own player script must not run");
                Assert.AreEqual(1, c.GetComponents<CharacterController>().Length);
                Assert.AreEqual(1, c.GetComponents<Health>().Length);
                Assert.IsNull(c.transform.Find("Visual/Body"), "primitive body parts left over");
                Assert.IsNotNull(c.Body.rig.Part("Head").sprite);
                Assert.IsNotNull(c.Body.rig.Part("Weapon").sprite, "the box cutter is not in hand");
                Assert.AreEqual(GearName("BoxCutter", "weapon_boxcutter"), c.Body.rig.Part("Weapon").sprite.name);
            }
        }

        [UnityTest]
        public IEnumerator LevelUp_RestoresFullHealth()
        {
            yield return null;
            CrewMember c = Gm.Crew[0];
            c.health.current = 1f; // badly hurt
            float maxBefore = c.health.max;
            int levelBefore = c.level;
            c.GainXp(c.XpToNext);
            Assert.AreEqual(levelBefore + 1, c.level);
            Assert.AreEqual(maxBefore + GameConfig.LevelUpHealth, c.health.max);
            Assert.AreEqual(c.health.max, c.health.current, "a new level restores full health");
        }

        [Test]
        public void CreatorDetails_MapOntoTheGeneratedLook()
        {
            PlayerPrefs.DeleteKey("ClosingCrew.P7.appearance");
            CrewDetails d = new CrewDetails { eye = 1, skin = 5, hairStyle = 2, hairColor = 3, facialHair = 3 };
            CharacterAppearance a = CrewBody.AppearanceFor(7, d);
            Assert.AreEqual(EyeColor.Blue, a.eyes);
            Assert.AreEqual(SkinColor.Black, a.skin);
            Assert.AreEqual(HairStyle.Mohawk, a.hairStyle);
            Assert.AreEqual(HairColor.Red, a.hairColor);
            CharacterAppearance saved = CharacterAppearance.Presets[3];
            saved.Save(7);
            Assert.IsTrue(CrewBody.AppearanceFor(7, d).SameAs(saved), "a look saved in the CharacterEditor wins");
            PlayerPrefs.DeleteKey("ClosingCrew.P7.appearance");
        }

        [UnityTest]
        public IEnumerator CrewBody_Animates_WithTheGameCrew()
        {
            CrewMember c = Gm.Crew[0];
            Animator anim = c.Body.animator;
            yield return Seconds(0.3f);
            AnimatorClipInfo[] clip = anim.GetCurrentAnimatorClipInfo(0);
            Assert.IsTrue(InState(anim, "Idle"), "standing still is not Idle but " + (clip.Length > 0 ? clip[0].clip.name : "?") +
                " (task " + (c.currentTask != null ? c.currentTask.label : "none") + ", cart " + (c.pushedCart != null) + ", speed " + anim.GetFloat("Speed") + ")");
            // keyboard players face the mouse cursor (twin-stick aim): aim up-screen and walk with W
            Camera cam = CameraRig.Instance.Cam;
            System.Func<Vector3, Vector2> aimAt = dir => cam.WorldToScreenPoint(c.transform.position + dir * 4f + Vector3.up);
            InputSystem.QueueStateEvent(mouse, new MouseState { position = aimAt(CameraRig.FlatForward) });
            InputSystem.QueueStateEvent(kb, new KeyboardState(Key.W));
            yield return Seconds(0.4f);
            Assert.IsTrue(InState(anim, "Walk"), "walking does not play Walk");
            Assert.AreEqual(CharacterDirection.Up, c.Body.rig.Direction);
            Assert.AreEqual(HeadView.Back, c.Body.rig.View, "facing up-screen should show the back of the head");
            InputSystem.QueueStateEvent(mouse, new MouseState { position = aimAt(CameraRig.FlatRight) });
            InputSystem.QueueStateEvent(kb, new KeyboardState(Key.D));
            yield return Seconds(0.3f);
            Assert.AreEqual(HeadView.Side, c.Body.rig.View, "facing right should show the side profile");
            // the body always shows the crew member's facing
            Vector3 f = c.Facing;
            Assert.AreEqual(CharacterLook.DirectionFromScreen(new Vector2(Vector3.Dot(f, CameraRig.FlatRight), Vector3.Dot(f, CameraRig.FlatForward))), c.Body.rig.Direction);
            InputSystem.QueueStateEvent(kb, new KeyboardState());
            yield return Seconds(0.3f);
            // attack (J) and dodge (Space)
            InputSystem.QueueStateEvent(kb, new KeyboardState(Key.J));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(kb, new KeyboardState());
            float end = Time.time + 0.5f;
            bool attacked = false;
            while (Time.time < end && !attacked) { attacked = InState(anim, "Attack"); yield return null; }
            Assert.IsTrue(attacked, "the attack did not play Attack");
            yield return Seconds(0.6f);
            InputSystem.QueueStateEvent(kb, new KeyboardState(Key.Space));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(kb, new KeyboardState());
            end = Time.time + 0.4f;
            bool dodged = false;
            while (Time.time < end && !dodged) { dodged = InState(anim, "Dodge"); yield return null; }
            Assert.IsTrue(dodged, "the dodge did not play Dodge");
            // hit flash (after the dodge's invulnerability ends) and armour sprite
            yield return Seconds(0.5f);
            Assert.IsFalse(c.IsDodging);
            c.health.TakeDamage(1f, null);
            yield return null;
            Assert.IsTrue(c.Body.rig.IsFlashing, "no hit flash");
            c.armor = GameConfig.RiotArmor;
            c.SendMessage("RefreshEquipmentVisuals");
            Assert.AreEqual(GearName("RiotArmor", "armor_riot"), c.Body.rig.Part("Armor").sprite.name);
            Capture("Game_Crew.png");
            // downed
            c.health.invulnerable = false;
            c.health.TakeDamage(999f, null);
            end = Time.time + 1f;
            while (Time.time < end && !InState(anim, "Downed")) yield return null;
            Assert.IsTrue(InState(anim, "Downed"), "death does not play Downed");
        }

        /// <summary>
        /// Every melee swing plays the Attack animation from its start: holding the attack button standing and walking,
        /// tapping it, and at a low frame rate, with each melee weapon (their cooldowns are shorter than, equal to and
        /// longer than the 0.45 s Attack clip). A swing is counted when the crew member's attack cooldown restarts; an
        /// Attack start when the Attack state is entered or restarts from the top.
        /// </summary>
        [UnityTest]
        public IEnumerator EveryMeleeSwing_PlaysTheAttackAnimation()
        {
            CrewMember c = Gm.Crew[0];
            Animator anim = c.Body.animator;
            for (int i = 0; i < Gm.Crew.Count; i++) Gm.Crew[i].health.invulnerable = true;
            System.Reflection.FieldInfo cooldown = typeof(CrewMember).GetField("attackCooldown", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            Assert.IsNotNull(cooldown);
            Camera cam = CameraRig.Instance.Cam;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = cam.WorldToScreenPoint(c.transform.position + CameraRig.FlatRight * 4f + Vector3.up) });
            yield return Seconds(0.3f);

            var report = new System.Text.StringBuilder();
            bool ok = true;
            foreach (WeaponDef w in new[] { GameConfig.BoxCutter, GameConfig.BaseballBat, GameConfig.Crowbar, GameConfig.FireAxe })
            {
                c.weapons.Clear();
                c.weapons.Add(w);
                c.weaponIndex = 0;
                c.SendMessage("RefreshEquipmentVisuals");
                foreach (string mode in new[] { "hold", "hold+walk", "tap", "low fps" })
                {
                    int swings = 0, starts = 0, played = c.Body.AttacksPlayed;
                    float prevCooldown = (float)cooldown.GetValue(c), prevPhase = -1f;
                    float end = Time.time + 2.5f, settle = end + 0.7f;
                    int frame = 0;
                    if (mode == "low fps") Time.captureDeltaTime = 1f / 6f;
                    while (Time.time < settle)
                    {
                        bool pressing = Time.time < end && (mode != "tap" || (frame / 3) % 4 == 0);
                        Key[] keys = !pressing ? new Key[0] : mode == "hold+walk" ? new[] { Key.J, (frame / 40) % 2 == 0 ? Key.D : Key.A } : new[] { Key.J };
                        InputSystem.QueueStateEvent(kb, new KeyboardState(keys));
                        yield return null;
                        frame++;
                        float cd = (float)cooldown.GetValue(c);
                        if (cd > prevCooldown + 0.01f) swings++;
                        prevCooldown = cd;
                        AnimatorStateInfo cur = anim.GetCurrentAnimatorStateInfo(0), next = anim.GetNextAnimatorStateInfo(0);
                        float phase = next.IsName("Attack") ? next.normalizedTime : cur.IsName("Attack") ? cur.normalizedTime : -1f;
                        if (phase >= 0f && (prevPhase < 0f || phase < prevPhase - 0.02f)) starts++;
                        prevPhase = phase;
                    }
                    Time.captureDeltaTime = 0f;
                    played = c.Body.AttacksPlayed - played;
                    report.AppendLine(w.name + " " + mode + ": " + swings + " swings, " + starts + " Attack starts, " + played + " played by the body");
                    if (swings == 0 || starts != swings || played != swings) ok = false;
                }
            }
            InputSystem.QueueStateEvent(kb, new KeyboardState());
            Debug.Log("Melee attack animation check:\n" + report);
            Assert.IsFalse(c.IsSwinging, "the swing window ends after the last swing");
            Assert.IsTrue(ok, "a melee swing did not play the Attack animation:\n" + report);
        }

        [UnityTest]
        public IEnumerator Camera_ZoomsLikeCharacterReview_AndQCyclesWeapons()
        {
            CameraRig rig = CameraRig.Instance;
            Assert.IsNotNull(rig);
            yield return Seconds(0.6f);
            Assert.AreEqual(CameraRig.DefaultOrthoSize, rig.Cam.orthographicSize, 0.15f, "the game starts at the review zoom");
            // wheel up zooms in, clamped at 3
            for (int i = 0; i < 12; i++)
            {
                InputSystem.QueueStateEvent(mouse, new MouseState { scroll = new Vector2(0f, 120f) });
                yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState());
                yield return null;
            }
            Assert.AreEqual(CameraRig.MinOrthoSize, rig.TargetOrthoSize, 0.01f, "wheel up zooms in to 3");
            yield return Seconds(0.8f);
            Assert.AreEqual(CameraRig.MinOrthoSize, rig.Cam.orthographicSize, 0.1f);
            // wheel down zooms out, clamped at 7
            for (int i = 0; i < 20; i++)
            {
                InputSystem.QueueStateEvent(mouse, new MouseState { scroll = new Vector2(0f, -120f) });
                yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState());
                yield return null;
            }
            Assert.AreEqual(CameraRig.MaxOrthoSize, rig.TargetOrthoSize, 0.01f, "wheel down zooms out to 7");
            // Z resets
            InputSystem.QueueStateEvent(kb, new KeyboardState(Key.Z));
            yield return null;
            InputSystem.QueueStateEvent(kb, new KeyboardState());
            yield return null;
            Assert.AreEqual(CameraRig.DefaultOrthoSize, rig.TargetOrthoSize, 0.01f, "Z resets the zoom");

            // the wheel no longer changes weapons; Q does
            CrewMember c = Gm.Crew[0];
            c.weapons.Add(GameConfig.FireAxe);
            int before = c.weaponIndex;
            InputSystem.QueueStateEvent(mouse, new MouseState { scroll = new Vector2(0f, 120f) });
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return null;
            Assert.AreEqual(before, c.weaponIndex, "the mouse wheel still cycles weapons");
            InputSystem.QueueStateEvent(kb, new KeyboardState(Key.Q));
            yield return null;
            InputSystem.QueueStateEvent(kb, new KeyboardState());
            yield return null;
            Assert.AreNotEqual(before, c.weaponIndex, "Q does not cycle weapons");
            Assert.AreEqual(GearName("FireAxe", "weapon_fireaxe"), c.Body.rig.Part("Weapon").sprite.name, "the new weapon is not in hand");
        }

        /// <summary>The item's gear sprite from the ItemLibrary (Item Generator Pipeline), or the character library's
        /// sprite the crew wore before the library was built.</summary>
        static string GearName(string itemId, string fallback)
        {
            ItemDefinition d = ItemLibrary.Get(itemId);
            return d != null && d.gearSprite != null ? d.gearSprite.name : fallback;
        }

        static void Capture(string file)
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            const int w = 1920, h = 1080;
            RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            RenderTexture prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            cam.targetTexture = prev;
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Documentation/Pipelines/Character/Captures"));
            if (Directory.Exists(dir)) File.WriteAllBytes(Path.Combine(dir, file), tex.EncodeToPNG());
            Object.Destroy(rt);
            Object.Destroy(tex);
        }
    }
}
