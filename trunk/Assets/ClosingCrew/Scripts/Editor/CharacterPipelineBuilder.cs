using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ClosingCrew.EditorTools
{
    /// <summary>
    /// Character Generator Pipeline (Documentation/Pipelines/Character Generator Pipeline.docx).
    /// Turns the Character Generation Agent's sprite parts (Tools/CharacterArt/generate_parts.py ->
    /// Art/Characters/Parts) into: sprite imports, the CharacterPartLibrary, gear data, sprite animation
    /// clips + Animator Controller, rigged prefabs Character1..Character5 (Prefabs/Characters), the
    /// CharacterEditor UI prefab (Prefabs/UI) and the CharacterReview scene.
    /// Batch: Unity.exe -batchmode -projectPath trunk -executeMethod ClosingCrew.EditorTools.CharacterPipelineBuilder.BuildAllBatch -quit
    /// </summary>
    public static class CharacterPipelineBuilder
    {
        public const string ArtDir = "Assets/ClosingCrew/Art/Characters";
        public const string PartsDir = ArtDir + "/Parts";
        public const string AnimDir = ArtDir + "/Animations";
        public const string DataDir = "Assets/ClosingCrew/Data/Characters";
        public const string PrefabDir = "Assets/Prefabs/Characters";
        public const string UIDir = "Assets/Prefabs/UI";
        public const string LibraryPath = ArtDir + "/CharacterPartLibrary.asset";
        public const string ControllerPath = AnimDir + "/CrewMember.controller";
        public const string EditorPrefabPath = UIDir + "/CharacterEditor.prefab";
        public const string ScenePath = "Assets/ClosingCrew/Scenes/CharacterReview.unity";

        // ---------------------------------------------------------------- manifest (parts.json)
        [Serializable] class Manifest { public float ppu; public float artUnit; public SpriteMeta[] sprites; public BodyMeta[] bodies; public Offset[] eyes; }
        [Serializable] class SpriteMeta { public string name; public string file; public int width; public int height; public float pivotX; public float pivotY; }
        [Serializable] class BodyMeta { public string name; public float limbScale; public string torso; public Offset[] bones; }
        [Serializable] class Offset { public string name; public float x; public float y; }

        [MenuItem("Closing Crew/Character Pipeline/Build All", false, 40)]
        public static void BuildAll()
        {
            Manifest m = LoadManifest();
            EnsureFolder(AnimDir); EnsureFolder(DataDir); EnsureFolder(PrefabDir); EnsureFolder(UIDir);
            ImportSprites(m);
            CharacterPartLibrary lib = BuildLibrary(m);
            MeasureSpriteTops(lib);
            Gear gear = BuildGear(lib);
            AnimatorController controller = BuildAnimations();
            List<GameObject> prefabs = new List<GameObject>();
            CharacterAppearance[] presets = CharacterAppearance.Presets;
            for (int i = 0; i < presets.Length; i++) prefabs.Add(BuildCharacterPrefab(i + 1, presets[i], lib, controller, gear));
            GameObject editorPrefab = BuildEditorPrefab(lib);
            BuildReviewScene(prefabs, editorPrefab, gear, lib);
            CrewPrefabSetBuilder.Register(prefabs); // the game's player crew use these prefabs (CrewBody)
            AssetDatabase.SaveAssets();
            Debug.Log("[CharacterPipeline] Built " + prefabs.Count + " character prefabs, " + EditorPrefabPath + " and " + ScenePath);
        }

        public static void BuildAllBatch()
        {
            try
            {
                BuildAll();
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        static Manifest LoadManifest()
        {
            string path = PartsDir + "/parts.json";
            if (!File.Exists(path)) throw new FileNotFoundException("Run Tools/CharacterArt/generate_parts.py first", path);
            return JsonUtility.FromJson<Manifest>(File.ReadAllText(path));
        }

        static void EnsureFolder(string path)
        {
            string[] parts = path.Split('/');
            string cur = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = cur + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(cur, parts[i]);
                cur = next;
            }
        }

        // ---------------------------------------------------------------- 1. sprite import (pivot = joint)
        static void ImportSprites(Manifest m)
        {
            AssetDatabase.Refresh();
            foreach (SpriteMeta s in m.sprites)
            {
                string path = PartsDir + "/" + s.file;
                TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti == null) throw new Exception("Missing sprite part " + path);
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.spritePixelsPerUnit = m.ppu;
                ti.mipmapEnabled = true; // gameplay zoom shows the art ~9x smaller (eval D1)
                ti.mipMapsPreserveCoverage = true;
                ti.alphaIsTransparency = true;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.filterMode = FilterMode.Trilinear;
                ti.wrapMode = TextureWrapMode.Clamp;
                TextureImporterSettings st = new TextureImporterSettings();
                ti.ReadTextureSettings(st);
                st.spriteAlignment = (int)SpriteAlignment.Custom;
                st.spritePivot = new Vector2(s.pivotX, s.pivotY);
                st.spriteMeshType = SpriteMeshType.FullRect;
                ti.SetTextureSettings(st);
                ti.SaveAndReimport();
            }
        }

        // ---------------------------------------------------------------- 2. part library
        static CharacterPartLibrary BuildLibrary(Manifest m)
        {
            CharacterPartLibrary lib = AssetDatabase.LoadAssetAtPath<CharacterPartLibrary>(LibraryPath);
            if (lib == null)
            {
                lib = ScriptableObject.CreateInstance<CharacterPartLibrary>();
                AssetDatabase.CreateAsset(lib, LibraryPath);
            }
            // Palettes always come from the code defaults so palette revisions reach the existing asset.
            CharacterPartLibrary defaults = ScriptableObject.CreateInstance<CharacterPartLibrary>();
            lib.eyeColors = defaults.eyeColors; lib.skinColors = defaults.skinColors; lib.hairColors = defaults.hairColors;
            UnityEngine.Object.DestroyImmediate(defaults);
            lib.sprites.Clear();
            foreach (SpriteMeta s in m.sprites)
            {
                Sprite sp = AssetDatabase.LoadAssetAtPath<Sprite>(PartsDir + "/" + s.file);
                if (sp == null) throw new Exception("Sprite did not import: " + s.file);
                lib.sprites.Add(new CharacterPartLibrary.NamedSprite { name = s.name, sprite = sp });
            }
            lib.bodies.Clear();
            foreach (BodyMeta b in m.bodies)
            {
                CharacterPartLibrary.BodyLayout layout = new CharacterPartLibrary.BodyLayout
                {
                    body = b.name == "female" ? BodyType.Female : BodyType.Male, limbScale = b.limbScale, torsoSprite = b.torso,
                };
                foreach (Offset o in b.bones) layout.bones.Add(new CharacterPartLibrary.BoneOffset { name = o.name, offset = new Vector2(o.x, o.y) });
                lib.bodies.Add(layout);
            }
            foreach (Offset e in m.eyes)
            {
                if (e.name == "Eye_L") lib.eyeLeft = new Vector2(e.x, e.y);
                if (e.name == "Eye_R") lib.eyeRight = new Vector2(e.x, e.y);
                if (e.name == "Eye_Side") lib.eyeSide = new Vector2(e.x, e.y);
            }
            EditorUtility.SetDirty(lib);
            return lib;
        }

        // ---------------------------------------------------------------- 3. gear data
        public class Gear
        {
            public CharacterWeaponData boxCutter, bat, crowbar, fireAxe;
            public CharacterArmorData vest, riot;
            public CharacterItemData energyDrink, candyBar, jerky;
        }

        static T Asset<T>(string name) where T : ScriptableObject
        {
            string path = DataDir + "/" + name + ".asset";
            T a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a == null)
            {
                a = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(a, path);
            }
            EditorUtility.SetDirty(a);
            return a;
        }

        static CharacterWeaponData Weapon(string name, string label, Sprite s, float dmg, float range, float cd, float hold)
        {
            CharacterWeaponData w = Asset<CharacterWeaponData>(name);
            w.displayName = label; w.sprite = s; w.damage = dmg; w.range = range; w.cooldown = cd; w.holdAngle = hold; w.arc = 120f;
            return w;
        }

        static Gear BuildGear(CharacterPartLibrary lib)
        {
            Gear g = new Gear();
            g.boxCutter = Weapon("Weapon_BoxCutter", "Box Cutter", lib.Get("weapon_boxcutter"), 1f, 1.3f, 0.4f, -30f);
            g.bat = Weapon("Weapon_Bat", "Baseball Bat", lib.Get("weapon_bat"), 2f, 1.6f, 0.55f, -35f);
            g.crowbar = Weapon("Weapon_Crowbar", "Crowbar", lib.Get("weapon_crowbar"), 2.5f, 1.6f, 0.6f, -35f);
            g.fireAxe = Weapon("Weapon_FireAxe", "Fire Axe", lib.Get("weapon_fireaxe"), 4f, 1.8f, 0.8f, -30f);
            g.vest = Asset<CharacterArmorData>("Armor_SafetyVest");
            g.vest.displayName = "Safety Vest"; g.vest.sprite = lib.Get("armor_vest"); g.vest.damageReduction = 0.2f;
            g.riot = Asset<CharacterArmorData>("Armor_RiotArmor");
            g.riot.displayName = "Riot Armor"; g.riot.sprite = lib.Get("armor_riot"); g.riot.damageReduction = 0.45f;
            g.energyDrink = Asset<CharacterItemData>("Item_EnergyDrink");
            g.energyDrink.displayName = "Energy Drink"; g.energyDrink.sprite = lib.Get("item_energydrink"); g.energyDrink.speedBonus = 0.3f; g.energyDrink.speedDuration = 8f; g.energyDrink.heal = 0f;
            g.candyBar = Asset<CharacterItemData>("Item_CandyBar");
            g.candyBar.displayName = "Candy Bar"; g.candyBar.sprite = lib.Get("item_candybar"); g.candyBar.heal = 2f;
            g.jerky = Asset<CharacterItemData>("Item_BeefJerky");
            g.jerky.displayName = "Beef Jerky"; g.jerky.sprite = lib.Get("item_jerky"); g.jerky.heal = 4f;
            return g;
        }

        // ---------------------------------------------------------------- 4. animation clips + controller
        static readonly Dictionary<string, string> BonePaths = new Dictionary<string, string>();

        static string PathOf(string bone)
        {
            if (BonePaths.Count == 0)
            {
                Dictionary<string, string> parent = new Dictionary<string, string>();
                foreach (string[] b in CharacterLook.Bones) parent[b[0]] = b[1];
                foreach (string[] b in CharacterLook.Bones)
                {
                    string p = b[0], cur = b[0];
                    while (parent.ContainsKey(cur) && parent[cur] != "Visual") { cur = parent[cur]; p = cur + "/" + p; }
                    BonePaths[b[0]] = p;
                }
            }
            return BonePaths[bone];
        }

        class ClipBuilder
        {
            public readonly AnimationClip clip;
            public ClipBuilder(AnimationClip c) { clip = c; }

            void Curve(string bone, string prop, float[] tv)
            {
                Keyframe[] keys = new Keyframe[tv.Length / 2];
                for (int i = 0; i < keys.Length; i++) keys[i] = new Keyframe(tv[i * 2], tv[i * 2 + 1]);
                AnimationCurve curve = new AnimationCurve(keys);
                for (int i = 0; i < keys.Length; i++)
                {
                    AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.ClampedAuto);
                    AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.ClampedAuto);
                }
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(PathOf(bone), typeof(Transform), prop), curve);
            }

            /// <summary>Z rotation keys: time, degrees, time, degrees...</summary>
            public ClipBuilder Rot(string bone, params float[] tv) { Curve(bone, "localEulerAnglesRaw.z", tv); return this; }
            public ClipBuilder PosY(string bone, params float[] tv) { Curve(bone, "m_LocalPosition.y", tv); return this; }
            public ClipBuilder ScaleY(string bone, params float[] tv) { Curve(bone, "m_LocalScale.y", tv); return this; }
        }

        static AnimationClip Clip(string name, bool loop, Action<ClipBuilder> build)
        {
            string path = AnimDir + "/" + name + ".anim";
            AssetDatabase.DeleteAsset(path);
            AnimationClip clip = new AnimationClip { frameRate = 30f, name = name };
            build(new ClipBuilder(clip));
            AnimationClipSettings s = AnimationUtility.GetAnimationClipSettings(clip);
            s.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, s);
            AssetDatabase.CreateAsset(clip, path);
            return clip;
        }

        static AnimatorController BuildAnimations()
        {
            // Juice2 A43: a visible breath. 1.6 s loop, the body sinks 0.028 (>= 2 px at the widest zoom, ortho 7), the
            // torso sways 3 degrees and swells 3 % on the in-breath; head and arms follow so the pose stays loose.
            AnimationClip idle = Clip("Idle", true, c => c
                .PosY("Bob", 0f, 0f, 0.8f, -0.028f, 1.6f, 0f)
                .Rot("Torso", 0f, 0f, 0.8f, 3f, 1.6f, 0f).ScaleY("Torso", 0f, 1f, 0.8f, 1.03f, 1.6f, 1f)
                .Rot("Head", 0f, 0f, 0.8f, -3.5f, 1.6f, 0f)
                .Rot("UpperArm_R", 0f, 4f, 0.8f, 9f, 1.6f, 4f).Rot("UpperArm_L", 0f, -3f, 0.8f, -8f, 1.6f, -3f)
                .Rot("Forearm_R", 0f, 8f, 0.8f, 11f, 1.6f, 8f).Rot("Forearm_L", 0f, 6f, 0.8f, 9f, 1.6f, 6f));

            AnimationClip walk = Clip("Walk", true, c => c
                .Rot("Thigh_R", 0f, 26f, 0.2f, 0f, 0.4f, -24f, 0.6f, 0f, 0.8f, 26f)
                .Rot("Thigh_L", 0f, -24f, 0.2f, 0f, 0.4f, 26f, 0.6f, 0f, 0.8f, -24f)
                .Rot("Shin_R", 0f, -6f, 0.2f, -4f, 0.4f, -12f, 0.6f, -38f, 0.8f, -6f) // knee bends as the leg swings forward
                .Rot("Shin_L", 0f, -12f, 0.2f, -38f, 0.4f, -6f, 0.6f, -4f, 0.8f, -12f)
                .Rot("Foot_R", 0f, 6f, 0.2f, 0f, 0.4f, -10f, 0.6f, 0f, 0.8f, 6f)
                .Rot("Foot_L", 0f, -10f, 0.2f, 0f, 0.4f, 6f, 0.6f, 0f, 0.8f, -10f)
                .Rot("UpperArm_R", 0f, -22f, 0.2f, 0f, 0.4f, 24f, 0.6f, 0f, 0.8f, -22f)
                .Rot("UpperArm_L", 0f, 24f, 0.2f, 0f, 0.4f, -22f, 0.6f, 0f, 0.8f, 24f)
                .Rot("Forearm_R", 0f, 12f, 0.2f, 18f, 0.4f, 24f, 0.6f, 18f, 0.8f, 12f)
                .Rot("Forearm_L", 0f, 24f, 0.2f, 18f, 0.4f, 12f, 0.6f, 18f, 0.8f, 24f)
                .PosY("Bob", 0f, -0.02f, 0.2f, 0.012f, 0.4f, -0.02f, 0.6f, 0.012f, 0.8f, -0.02f)
                .Rot("Torso", 0f, -3f, 0.2f, -5f, 0.4f, -3f, 0.6f, -5f, 0.8f, -3f)
                .Rot("Head", 0f, 2f, 0.8f, 2f));

            AnimationClip attack = Clip("Attack", false, c => c
                .Rot("UpperArm_R", 0f, 4f, 0.1f, 200f, 0.2f, 60f, 0.3f, 30f, 0.45f, 4f)
                .Rot("Forearm_R", 0f, 8f, 0.1f, 40f, 0.2f, 0f, 0.3f, 10f, 0.45f, 8f)
                .Rot("UpperArm_L", 0f, -3f, 0.1f, 40f, 0.2f, -30f, 0.3f, -10f, 0.45f, -3f)
                .Rot("Torso", 0f, 0f, 0.1f, 8f, 0.2f, -14f, 0.3f, -8f, 0.45f, 0f)
                .Rot("Head", 0f, 0f, 0.1f, 4f, 0.2f, -6f, 0.3f, -3f, 0.45f, 0f)
                .PosY("Bob", 0f, 0f, 0.1f, 0.01f, 0.2f, -0.03f, 0.3f, -0.02f, 0.45f, 0f)
                .Rot("Thigh_R", 0f, 0f, 0.1f, -8f, 0.2f, 18f, 0.3f, 12f, 0.45f, 0f)
                .Rot("Thigh_L", 0f, 0f, 0.1f, 6f, 0.2f, -14f, 0.3f, -8f, 0.45f, 0f));

            // Low forward dive-roll: the body tucks and lunges but stays over the collider (eval S-N2).
            AnimationClip dodge = Clip("Dodge", false, c => c
                .Rot("Hips", 0f, 0f, 0.08f, -35f, 0.18f, -60f, 0.28f, -30f, 0.35f, 0f)
                .PosY("Bob", 0f, 0f, 0.08f, -0.3f, 0.18f, -0.42f, 0.28f, -0.25f, 0.35f, 0f)
                .Rot("Torso", 0f, 0f, 0.08f, -25f, 0.18f, -30f, 0.28f, -15f, 0.35f, 0f)
                .Rot("Head", 0f, 0f, 0.08f, -10f, 0.18f, -15f, 0.28f, -5f, 0.35f, 0f)
                .Rot("Thigh_R", 0f, 0f, 0.08f, 60f, 0.18f, 85f, 0.28f, 50f, 0.35f, 0f)
                .Rot("Shin_R", 0f, 0f, 0.08f, -100f, 0.18f, -130f, 0.28f, -80f, 0.35f, 0f)
                .Rot("Thigh_L", 0f, 0f, 0.08f, -20f, 0.18f, 40f, 0.28f, 60f, 0.35f, 0f)
                .Rot("Shin_L", 0f, 0f, 0.08f, -30f, 0.18f, -110f, 0.28f, -90f, 0.35f, 0f)
                .Rot("UpperArm_R", 0f, 0f, 0.08f, 110f, 0.18f, 140f, 0.28f, 90f, 0.35f, 4f)
                .Rot("UpperArm_L", 0f, 0f, 0.08f, 100f, 0.18f, 130f, 0.28f, 80f, 0.35f, -3f)
                .Rot("Forearm_R", 0f, 0f, 0.08f, 20f, 0.18f, 40f, 0.28f, 30f, 0.35f, 8f)
                .Rot("Forearm_L", 0f, 0f, 0.08f, 20f, 0.18f, 40f, 0.28f, 30f, 0.35f, 6f));

            // Working a task: reach up to the shelf, place, reach low, repeat (eval S-N3).
            AnimationClip action = Clip("Action", true, c => c
                .Rot("UpperArm_R", 0f, 60f, 0.3f, 120f, 0.6f, 75f, 0.9f, 110f, 1.2f, 60f)
                .Rot("Forearm_R", 0f, 40f, 0.3f, 10f, 0.6f, 50f, 0.9f, 15f, 1.2f, 40f)
                .Rot("UpperArm_L", 0f, 50f, 0.3f, 95f, 0.6f, 110f, 0.9f, 70f, 1.2f, 50f)
                .Rot("Forearm_L", 0f, 30f, 0.3f, 20f, 0.6f, 5f, 0.9f, 35f, 1.2f, 30f)
                .Rot("Torso", 0f, -8f, 0.3f, 2f, 0.6f, -12f, 0.9f, 0f, 1.2f, -8f)
                .Rot("Head", 0f, -4f, 0.3f, 6f, 0.6f, -8f, 0.9f, 4f, 1.2f, -4f)
                .Rot("Thigh_R", 0f, 4f, 0.3f, -2f, 0.6f, 6f, 0.9f, -2f, 1.2f, 4f)
                .PosY("Bob", 0f, -0.02f, 0.3f, 0.01f, 0.6f, -0.03f, 0.9f, 0.01f, 1.2f, -0.02f));

            AnimationClip pickup = Clip("Pickup", false, c => c
                .PosY("Bob", 0f, 0f, 0.15f, -0.25f, 0.3f, -0.25f, 0.5f, 0f)
                .Rot("Thigh_R", 0f, 0f, 0.15f, 55f, 0.3f, 55f, 0.5f, 0f).Rot("Shin_R", 0f, 0f, 0.15f, -95f, 0.3f, -95f, 0.5f, 0f)
                .Rot("Thigh_L", 0f, 0f, 0.15f, 35f, 0.3f, 35f, 0.5f, 0f).Rot("Shin_L", 0f, 0f, 0.15f, -80f, 0.3f, -80f, 0.5f, 0f)
                .Rot("Torso", 0f, 0f, 0.15f, -30f, 0.3f, -25f, 0.5f, 0f).Rot("Head", 0f, 0f, 0.15f, -8f, 0.3f, -5f, 0.5f, 0f)
                .Rot("UpperArm_R", 0f, 4f, 0.15f, 40f, 0.3f, 30f, 0.5f, 4f).Rot("Forearm_R", 0f, 8f, 0.15f, 20f, 0.3f, 10f, 0.5f, 8f)
                .Rot("UpperArm_L", 0f, -3f, 0.15f, 30f, 0.3f, 20f, 0.5f, -3f));

            AnimationClip useItem = Clip("UseItem", false, c => c
                .Rot("UpperArm_R", 0f, 4f, 0.15f, 70f, 0.35f, 75f, 0.5f, 60f, 0.6f, 4f)
                .Rot("Forearm_R", 0f, 8f, 0.15f, 130f, 0.35f, 140f, 0.5f, 120f, 0.6f, 8f)
                .Rot("Head", 0f, 0f, 0.15f, 10f, 0.35f, 14f, 0.5f, 8f, 0.6f, 0f)
                .Rot("Torso", 0f, 0f, 0.15f, 3f, 0.35f, 4f, 0.5f, 2f, 0.6f, 0f));

            AnimationClip push = Clip("Push", true, c => c
                .Rot("Thigh_R", 0f, 22f, 0.2f, 0f, 0.4f, -20f, 0.6f, 0f, 0.8f, 22f)
                .Rot("Thigh_L", 0f, -20f, 0.2f, 0f, 0.4f, 22f, 0.6f, 0f, 0.8f, -20f)
                .Rot("Shin_R", 0f, -6f, 0.2f, -4f, 0.4f, -10f, 0.6f, -34f, 0.8f, -6f) // knee bends as the leg swings forward
                .Rot("Shin_L", 0f, -10f, 0.2f, -34f, 0.4f, -6f, 0.6f, -4f, 0.8f, -10f)
                .Rot("UpperArm_R", 0f, 80f, 0.8f, 80f).Rot("Forearm_R", 0f, -10f, 0.8f, -10f)
                .Rot("UpperArm_L", 0f, 75f, 0.8f, 75f).Rot("Forearm_L", 0f, -5f, 0.8f, -5f)
                .Rot("Torso", 0f, -12f, 0.8f, -12f)
                .PosY("Bob", 0f, -0.02f, 0.2f, 0.01f, 0.4f, -0.02f, 0.6f, 0.01f, 0.8f, -0.02f));

            AnimationClip pushIdle = Clip("PushIdle", true, c => c
                .Rot("UpperArm_R", 0f, 80f, 1f, 80f).Rot("Forearm_R", 0f, -10f, 1f, -10f)
                .Rot("UpperArm_L", 0f, 75f, 1f, 75f).Rot("Forearm_L", 0f, -5f, 1f, -5f)
                .Rot("Torso", 0f, -10f, 0.5f, -9f, 1f, -10f)
                .PosY("Bob", 0f, 0f, 0.5f, -0.008f, 1f, 0f));

            AnimationClip downed = Clip("Downed", false, c => c
                .Rot("Hips", 0f, 0f, 0.2f, -40f, 0.4f, -85f, 0.6f, -90f)
                .PosY("Bob", 0f, 0f, 0.2f, -0.4f, 0.4f, -0.85f, 0.6f, -0.88f)
                .Rot("Torso", 0f, 0f, 0.2f, -10f, 0.4f, -5f, 0.6f, 0f)
                .Rot("Head", 0f, 0f, 0.2f, -15f, 0.4f, -20f, 0.6f, -20f)
                .Rot("UpperArm_R", 0f, 0f, 0.2f, 60f, 0.4f, 150f, 0.6f, 160f)
                .Rot("UpperArm_L", 0f, 0f, 0.2f, 40f, 0.4f, 120f, 0.6f, 130f)
                .Rot("Thigh_R", 0f, 0f, 0.2f, 20f, 0.4f, 10f, 0.6f, 5f)
                .Rot("Shin_R", 0f, 0f, 0.2f, -40f, 0.4f, -20f, 0.6f, -10f));

            AssetDatabase.DeleteAsset(ControllerPath);
            AnimatorController ac = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            ac.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ac.AddParameter("Action", AnimatorControllerParameterType.Bool);
            ac.AddParameter("Pushing", AnimatorControllerParameterType.Bool);
            ac.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            ac.AddParameter("Dodge", AnimatorControllerParameterType.Trigger);
            ac.AddParameter("Pickup", AnimatorControllerParameterType.Trigger);
            ac.AddParameter("UseItem", AnimatorControllerParameterType.Trigger);
            ac.AddParameter(new AnimatorControllerParameter { name = "MoveSpeed", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
            ac.AddParameter("Downed", AnimatorControllerParameterType.Bool);

            AnimatorStateMachine sm = ac.layers[0].stateMachine;
            AnimatorState sIdle = State(sm, "Idle", idle, new Vector3(300, 0));
            AnimatorState sWalk = State(sm, "Walk", walk, new Vector3(550, 0));
            AnimatorState sPush = State(sm, "Push", push, new Vector3(550, 120));
            AnimatorState sAction = State(sm, "Action", action, new Vector3(300, 120));
            AnimatorState sAttack = State(sm, "Attack", attack, new Vector3(50, 220));
            AnimatorState sDodge = State(sm, "Dodge", dodge, new Vector3(250, 220));
            AnimatorState sPickup = State(sm, "Pickup", pickup, new Vector3(450, 220));
            AnimatorState sUse = State(sm, "UseItem", useItem, new Vector3(650, 220));
            AnimatorState sPushIdle = State(sm, "PushIdle", pushIdle, new Vector3(800, 120));
            AnimatorState sDowned = State(sm, "Downed", downed, new Vector3(850, 220));
            sm.defaultState = sIdle;
            // Locomotion playback follows actual ground speed (eval D2).
            foreach (AnimatorState s in new[] { sWalk, sPush })
            {
                s.speedParameterActive = true;
                s.speedParameter = "MoveSpeed";
            }

            Link(sIdle, sWalk, 0.1f, t => t.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed"));
            Link(sWalk, sIdle, 0.1f, t => t.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed"));
            Link(sIdle, sAction, 0.15f, t => t.AddCondition(AnimatorConditionMode.If, 0f, "Action"));
            Link(sWalk, sAction, 0.15f, t => t.AddCondition(AnimatorConditionMode.If, 0f, "Action"));
            Link(sAction, sIdle, 0.15f, t => t.AddCondition(AnimatorConditionMode.IfNot, 0f, "Action"));
            Link(sIdle, sPushIdle, 0.15f, t => t.AddCondition(AnimatorConditionMode.If, 0f, "Pushing"));
            Link(sWalk, sPush, 0.15f, t => t.AddCondition(AnimatorConditionMode.If, 0f, "Pushing"));
            Link(sPushIdle, sPush, 0.1f, t => t.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed"));
            Link(sPush, sPushIdle, 0.1f, t => t.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed"));
            Link(sPush, sIdle, 0.15f, t => t.AddCondition(AnimatorConditionMode.IfNot, 0f, "Pushing"));
            Link(sPushIdle, sIdle, 0.15f, t => t.AddCondition(AnimatorConditionMode.IfNot, 0f, "Pushing"));
            AnyState(sm, sDowned, "Downed", false, 0.1f, AnimatorConditionMode.If);
            Link(sDowned, sIdle, 0.2f, t => t.AddCondition(AnimatorConditionMode.IfNot, 0f, "Downed"));

            AnyState(sm, sAttack, "Attack", true, 0.05f);
            AnyState(sm, sDodge, "Dodge", false, 0.02f);
            AnyState(sm, sPickup, "Pickup", false, 0.05f);
            AnyState(sm, sUse, "UseItem", false, 0.05f);
            ExitToIdle(sAttack, sIdle, 0.1f);
            ExitToIdle(sDodge, sIdle, 0.05f);
            ExitToIdle(sPickup, sIdle, 0.1f);
            ExitToIdle(sUse, sIdle, 0.1f);
            EditorUtility.SetDirty(ac);
            return ac;
        }

        static AnimatorState State(AnimatorStateMachine sm, string name, Motion m, Vector3 pos)
        {
            AnimatorState s = sm.AddState(name, pos);
            s.motion = m;
            s.writeDefaultValues = true;
            return s;
        }

        static void Link(AnimatorState a, AnimatorState b, float duration, Action<AnimatorStateTransition> cond)
        {
            AnimatorStateTransition t = a.AddTransition(b);
            t.hasExitTime = false;
            t.duration = duration;
            cond(t);
        }

        static void AnyState(AnimatorStateMachine sm, AnimatorState s, string trigger, bool toSelf, float duration, AnimatorConditionMode mode = AnimatorConditionMode.If)
        {
            AnimatorStateTransition t = sm.AddAnyStateTransition(s);
            t.AddCondition(mode, 0f, trigger);
            t.hasExitTime = false;
            t.duration = duration;
            t.canTransitionToSelf = toSelf;
        }

        static void ExitToIdle(AnimatorState s, AnimatorState idle, float duration)
        {
            AnimatorStateTransition t = s.AddTransition(idle);
            t.hasExitTime = true;
            t.exitTime = 1f;
            t.duration = duration;
        }

        // ---------------------------------------------------------------- 5. rigged character prefab
        static GameObject Child(string name, Transform parent)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go;
        }

        public static GameObject BuildCharacterPrefab(int index, CharacterAppearance look, CharacterPartLibrary lib, AnimatorController controller, Gear gear)
        {
            GameObject root = new GameObject("Character" + index);
            CharacterController cc = root.AddComponent<CharacterController>();
            cc.center = new Vector3(0f, 1f, 0f);
            cc.height = 2f;
            cc.radius = 0.3f;
            cc.stepOffset = 0.3f;
            cc.minMoveDistance = 0f;
            Health health = root.AddComponent<Health>();
            health.team = Team.Crew;
            health.Init(GameConfig.CrewBaseHealth);

            GameObject shadow = Child("Shadow", root.transform);
            shadow.transform.localPosition = new Vector3(0f, 0.01f, 0f);
            shadow.transform.localRotation = Quaternion.Euler(90f, 45f, 0f);
            SpriteRenderer sr = shadow.AddComponent<SpriteRenderer>();
            sr.sprite = lib.Get("shadow");
            sr.sortingOrder = -10;

            GameObject visual = Child("Visual", root.transform);
            visual.AddComponent<CharacterBillboard>();
            visual.AddComponent<SortingGroup>();
            Animator animator = visual.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            CharacterRig rig = visual.AddComponent<CharacterRig>();
            rig.library = lib;

            Dictionary<string, Transform> bones = new Dictionary<string, Transform> { { "Visual", visual.transform } };
            foreach (string[] b in CharacterLook.Bones)
            {
                Transform t = Child(b[0], bones[b[1]]).transform;
                bones[b[0]] = t;
                rig.bones.Add(new CharacterRig.NamedBone { name = b[0], bone = t });
            }
            foreach (CharacterLook.SlotDef s in CharacterLook.Slots)
            {
                GameObject part = Child(s.slot == s.bone ? s.slot + "_Sprite" : s.slot, bones[s.bone]);
                if (s.slot == "Eye_L") part.transform.localPosition = lib.eyeLeft;
                if (s.slot == "Eye_R") part.transform.localPosition = lib.eyeRight;
                if (s.slot == "Weapon" || s.slot == "Item") part.transform.localPosition = new Vector3(0.005f, -0.065f, 0f);
                SpriteRenderer r = part.AddComponent<SpriteRenderer>();
                r.sortingOrder = s.order;
                rig.parts.Add(new CharacterRig.NamedPart { slot = s.slot, renderer = r });
            }
            rig.ApplyAppearance(look);

            CrewMemberInput input = root.AddComponent<CrewMemberInput>();
            input.rig = rig;
            input.animator = animator;
            input.health = health;
            input.defaultWeapon = gear.boxCutter;
            input.inputMode = CrewMemberInput.InputMode.KeyboardMouse; // only the first live crew member takes the keyboard (eval D9)
            input.RefreshGear();

            string path = PrefabDir + "/Character" + index + ".prefab";
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            UnityEngine.Object.DestroyImmediate(root);
            return prefab;
        }

        // ---------------------------------------------------------------- 6. CharacterEditor UI prefab
        static Font uiFont;
        static Font UIFont { get { return uiFont != null ? uiFont : (uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")); } }

        static readonly Color Ink = new Color(0.05f, 0.04f, 0.03f, 1f);
        static readonly Color PanelBg = new Color(0.07f, 0.055f, 0.04f, 0.96f);
        static readonly Color Bone = new Color(0.91f, 0.85f, 0.69f);
        static readonly Color Gold = new Color(0.79f, 0.64f, 0.35f);

        static RectTransform Rect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 offMin, Vector2 offMax)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin; rt.anchorMax = anchorMax; rt.offsetMin = offMin; rt.offsetMax = offMax;
            return rt;
        }

        /// <summary>Rect in 1920x1080 top-left coordinates.</summary>
        static RectTransform Box(string name, Transform parent, float x, float y, float w, float h)
        {
            RectTransform rt = Rect(name, parent, new Vector2(0, 1), new Vector2(0, 1), Vector2.zero, Vector2.zero);
            rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        static Image Fill(RectTransform rt, Color c)
        {
            Image img = rt.gameObject.AddComponent<Image>();
            img.color = c;
            return img;
        }

        static Text Label(Transform parent, string text, int size, Color color, TextAnchor anchor, FontStyle style = FontStyle.Bold)
        {
            RectTransform rt = Rect("Label", parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Text t = rt.gameObject.AddComponent<Text>();
            t.font = UIFont; t.text = text; t.fontSize = size; t.color = color; t.alignment = anchor; t.fontStyle = style;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        static void Frame(RectTransform rt)
        {
            Outline o = rt.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0.36f, 0.27f, 0.15f);
            o.effectDistance = new Vector2(3, -3);
        }

        static Button MakeButton(Transform parent, string name, float x, float y, float w, float h, string text, int size, Color bg)
        {
            RectTransform rt = Box(name, parent, x, y, w, h);
            Image img = Fill(rt, bg);
            Button b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            ColorBlock cb = b.colors;
            cb.highlightedColor = new Color(1.15f, 1.1f, 1f);
            cb.pressedColor = new Color(0.8f, 0.75f, 0.7f);
            b.colors = cb;
            Frame(rt);
            Text t = Label(rt, text, size, Ink, TextAnchor.MiddleCenter);
            t.color = bg.grayscale > 0.4f ? Ink : Bone;
            return b;
        }

        static GameObject BuildEditorPrefab(CharacterPartLibrary lib)
        {
            GameObject root = new GameObject("CharacterEditor", typeof(RectTransform));
            Canvas canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            CanvasScaler scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            root.AddComponent<GraphicRaycaster>();
            CharacterEditor editor = root.AddComponent<CharacterEditor>();
            editor.library = lib;

            RectTransform bg = Rect("Background", root.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Fill(bg, PanelBg);

            RectTransform title = Box("Title", root.transform, 60, 30, 900, 70);
            Label(title, "CHARACTER EDITOR", 48, Bone, TextAnchor.MiddleLeft);
            RectTransform sub = Box("Subtitle", root.transform, 62, 96, 1200, 34);
            Label(sub, "Choose every crew member element. The store uniform is fixed.", 22, Gold, TextAnchor.MiddleLeft, FontStyle.Italic);

            // ---- preview column
            RectTransform pv = Box("PreviewFrame", root.transform, 60, 150, 560, 700);
            Fill(pv, new Color(0.12f, 0.09f, 0.07f, 1f));
            Frame(pv);
            RectTransform previewRoot = Box("Preview", pv, 280, 650, 0, 0);
            previewRoot.pivot = new Vector2(0.5f, 0.5f);
            UICharacterPreview preview = previewRoot.gameObject.AddComponent<UICharacterPreview>();
            preview.pixelsPerUnit = 250f; // fits the 1.18x head and an afro inside the frame
            BuildPreviewRig(preview, lib);
            editor.preview = preview;

            RectTransform shadow = Box("Shadow", pv, 160, 630, 240, 44);
            Image sh = Fill(shadow, Color.white);
            sh.sprite = lib.Get("shadow");
            shadow.SetAsFirstSibling();

            RectTransform summary = Box("Summary", root.transform, 60, 860, 560, 60);
            editor.summaryLabel = Label(summary, "", 20, Bone, TextAnchor.UpperCenter, FontStyle.Normal);

            RectTransform uni = Box("UniformLocked", root.transform, 60, 930, 560, 90);
            Fill(uni, new Color(0.16f, 0.06f, 0.05f, 1f));
            Frame(uni);
            RectTransform lockIcon = Box("Lock", uni, 18, 16, 48, 58);
            Image li = Fill(lockIcon, Color.white);
            li.sprite = lib.Get("ui_lock");
            li.preserveAspect = true;
            RectTransform uniText = Box("Text", uni, 84, 8, 460, 74);
            Label(uniText, "STORE UNIFORM — LOCKED\n<size=18>Red short-sleeved shirt · Khaki pants</size>", 22, Bone, TextAnchor.MiddleLeft).supportRichText = true;

            // ---- tabs + submenus
            CharacterEditor.Category[] cats =
            {
                CharacterEditor.Category.Body, CharacterEditor.Category.EyeColor, CharacterEditor.Category.SkinColor,
                CharacterEditor.Category.HairStyle, CharacterEditor.Category.HairColor, CharacterEditor.Category.FacialHair,
            };
            string[] tabNames = { "BODY", "EYE COLOR", "SKIN COLOR", "HAIR STYLE", "HAIR COLOR", "FACIAL HAIR" };
            Type[] enums = { typeof(BodyType), typeof(EyeColor), typeof(SkinColor), typeof(HairStyle), typeof(HairColor), typeof(FacialHairStyle) };
            const float gx = 680f, gw = 1180f;
            for (int c = 0; c < cats.Length; c++)
            {
                Button tab = MakeButton(root.transform, "Tab_" + cats[c], gx + c * (gw / 6f), 150, gw / 6f - 8, 56, tabNames[c], 20, CharacterEditor.Unselected);
                UnityEventTools.AddIntPersistentListener(tab.onClick, new UnityAction<int>(editor.ShowSubmenu), (int)cats[c]);

                RectTransform panel = Box("Submenu_" + cats[c], root.transform, gx, 220, gw, 690);
                Fill(panel, new Color(0.1f, 0.08f, 0.06f, 1f));
                Frame(panel);
                RectTransform head = Box("Header", panel, 24, 12, gw - 48, 44);
                Text selLabel = Label(head, "", 26, Bone, TextAnchor.MiddleLeft);
                RectTransform headTitle = Box("HeaderTitle", panel, 24, 12, gw - 48, 44);
                Label(headTitle, tabNames[c], 18, Gold, TextAnchor.MiddleRight);
                editor.submenus.Add(new CharacterEditor.Submenu { category = cats[c], tab = tab, panel = panel.gameObject, selectionLabel = selLabel });

                Array values = Enum.GetValues(enums[c]);
                const int cols = 7;
                const float bw = 154f, bh = 196f, pad = 12f;
                for (int v = 0; v < values.Length; v++)
                {
                    int value = (int)values.GetValue(v);
                    float x = 24 + (v % cols) * (bw + pad), y = 70 + (v / cols) * (bh + pad);
                    RectTransform btnRt = Box("Option_" + values.GetValue(v), panel, x, y, bw, bh);
                    Image frame = Fill(btnRt, CharacterEditor.Unselected);
                    Button btn = btnRt.gameObject.AddComponent<Button>();
                    btn.targetGraphic = frame;
                    RectTransform inner = Box("Inner", btnRt, 5, 5, bw - 10, bh - 10);
                    Fill(inner, new Color(0.16f, 0.12f, 0.09f, 1f)).raycastTarget = false;
                    RectTransform view = Box("PreviewArea", inner, 0, 0, bw - 10, bh - 46);
                    view.gameObject.AddComponent<RectMask2D>();
                    RectTransform anchor = Box("Anchor", view, (bw - 10) / 2f, 0, 0, 0);
                    anchor.pivot = new Vector2(0.5f, 0.5f);
                    // Head-based previews sit with the neck near the bottom; the eye close-up is centred.
                    // Previews draw at 260 px/unit: a head is ~120 px tall, filling most of the 144x150 preview area.
                    if (cats[c] == CharacterEditor.Category.EyeColor) { anchor.anchoredPosition = new Vector2((bw - 10) / 2f, -(bh - 46) / 2f); anchor.localScale = Vector3.one * 0.88f; }
                    else if (cats[c] == CharacterEditor.Category.Body) { anchor.anchoredPosition = new Vector2((bw - 10) / 2f, -(bh - 50)); anchor.localScale = Vector3.one * 0.78f; }
                    else if (cats[c] == CharacterEditor.Category.HairStyle || cats[c] == CharacterEditor.Category.HairColor)
                    { anchor.anchoredPosition = new Vector2((bw - 10) / 2f, -126f); anchor.localScale = Vector3.one * 0.84f; } // afro fits (eval D7b)
                    else anchor.anchoredPosition = new Vector2((bw - 10) / 2f, -130f);
                    CharacterEditor.OptionButton ob = new CharacterEditor.OptionButton { category = cats[c], value = value, button = btn, frame = frame };
                    ob.back = PreviewLayer(anchor, "Back");
                    ob.baseImage = PreviewLayer(anchor, "Base");
                    ob.front = PreviewLayer(anchor, "Front");
                    ob.overlay = PreviewLayer(anchor, "Overlay");
                    RectTransform name = Box("Name", inner, 0, bh - 46, bw - 10, 36);
                    Label(name, CharacterEditor.LabelOf(cats[c], value), 17, Bone, TextAnchor.MiddleCenter);
                    editor.options.Add(ob);
                    UnityAction<int> call = SelectAction(editor, cats[c]);
                    UnityEventTools.AddIntPersistentListener(btn.onClick, call, value);
                }
            }

            Button rnd = MakeButton(root.transform, "Randomize", gx, 950, 280, 70, "RANDOMIZE", 24, CharacterEditor.Unselected);
            UnityEventTools.AddPersistentListener(rnd.onClick, editor.Randomize);
            Button save = MakeButton(root.transform, "SaveAndApply", gx + 300, 950, 340, 70, "EXPORT", 26, new Color(0.54f, 0.1f, 0.08f));
            UnityEventTools.AddPersistentListener(save.onClick, editor.SaveAndApply);
            Button close = MakeButton(root.transform, "Close", gx + gw - 260, 950, 260, 70, "CLOSE", 24, CharacterEditor.Unselected);
            UnityEventTools.AddPersistentListener(close.onClick, editor.Close);

            BuildNameField(root.transform, editor);

            editor.appearance = CharacterAppearance.Presets[0];
            editor.ShowSubmenu((int)CharacterEditor.Category.EyeColor);
            editor.Refresh();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, EditorPrefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            return prefab;
        }

        /// <summary>
        /// The crew member's NAME field, top right beside the title: a single-line input (24 characters) whose value
        /// goes to <see cref="CharacterEditor.SetCharacterName"/> and is saved by EXPORT.
        /// </summary>
        public static InputField BuildNameField(Transform root, CharacterEditor editor)
        {
            RectTransform label = Box("NameLabel", root, 1240, 40, 110, 64);
            Label(label, "NAME", 26, Gold, TextAnchor.MiddleLeft);

            RectTransform box = Box("NameField", root, 1350, 40, 510, 64);
            Image bg = Fill(box, new Color(0.12f, 0.09f, 0.07f, 1f));
            Frame(box);
            InputField field = box.gameObject.AddComponent<InputField>();
            field.targetGraphic = bg;

            RectTransform textArea = Rect("Text", box, Vector2.zero, Vector2.one, new Vector2(18, 6), new Vector2(-18, -6));
            Text text = textArea.gameObject.AddComponent<Text>();
            text.font = UIFont; text.fontSize = 28; text.color = Bone; text.alignment = TextAnchor.MiddleLeft;
            text.supportRichText = false; text.horizontalOverflow = HorizontalWrapMode.Overflow;

            RectTransform placeholderArea = Rect("Placeholder", box, Vector2.zero, Vector2.one, new Vector2(18, 6), new Vector2(-18, -6));
            Text placeholder = placeholderArea.gameObject.AddComponent<Text>();
            placeholder.font = UIFont; placeholder.fontSize = 26; placeholder.fontStyle = FontStyle.Italic;
            placeholder.color = new Color(Bone.r, Bone.g, Bone.b, 0.4f); placeholder.alignment = TextAnchor.MiddleLeft;
            placeholder.text = "Enter a name...";
            placeholder.raycastTarget = false;

            field.textComponent = text;
            field.placeholder = placeholder;
            field.characterLimit = CharacterAppearance.MaxNameLength;
            field.lineType = InputField.LineType.SingleLine;
            field.contentType = InputField.ContentType.Standard;
            field.caretColor = Bone;
            field.selectionColor = new Color(Gold.r, Gold.g, Gold.b, 0.45f);
            UnityEventTools.AddPersistentListener(field.onValueChanged, new UnityAction<string>(editor.SetCharacterName));
            editor.nameField = field;
            return field;
        }

        /// <summary>
        /// Records, for every sprite in the library, how much of its height is transparent above the art (from the PNG's
        /// alpha). The game keeps the name tag a fixed distance above the visible top of the hair with it.
        /// </summary>
        [MenuItem("Closing Crew/Character Pipeline/Measure Sprite Tops", false, 43)]
        public static void MeasureSpriteTopsMenu()
        {
            CharacterPartLibrary lib = AssetDatabase.LoadAssetAtPath<CharacterPartLibrary>(LibraryPath);
            if (lib == null) throw new InvalidOperationException("No " + LibraryPath);
            MeasureSpriteTops(lib);
            AssetDatabase.SaveAssets();
            Debug.Log("[CharacterPipeline] Measured " + lib.spriteTops.Count + " sprite tops in " + LibraryPath);
        }

        public static void MeasureSpriteTopsBatch()
        {
            try { MeasureSpriteTopsMenu(); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        static void MeasureSpriteTops(CharacterPartLibrary lib)
        {
            lib.spriteTops.Clear();
            foreach (CharacterPartLibrary.NamedSprite ns in lib.sprites)
            {
                Sprite s = ns.sprite;
                if (s == null || s.texture == null) continue;
                string path = AssetDatabase.GetAssetPath(s.texture);
                if (string.IsNullOrEmpty(path) || !path.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || !File.Exists(path)) continue;
                Texture2D png = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                try
                {
                    if (!png.LoadImage(File.ReadAllBytes(path))) continue;
                    // The sprite's rect as a share of the imported texture, mapped onto the PNG's own pixels.
                    float sx = (float)png.width / s.texture.width, sy = (float)png.height / s.texture.height;
                    Rect r = s.rect;
                    int x0 = Mathf.Clamp(Mathf.FloorToInt(r.xMin * sx), 0, png.width), x1 = Mathf.Clamp(Mathf.CeilToInt(r.xMax * sx), 0, png.width);
                    int y0 = Mathf.Clamp(Mathf.FloorToInt(r.yMin * sy), 0, png.height), y1 = Mathf.Clamp(Mathf.CeilToInt(r.yMax * sy), 0, png.height);
                    Color32[] px = png.GetPixels32();
                    int top = y0 - 1; // highest row (y grows upward) with visible art
                    for (int y = y1 - 1; y >= y0 && top < y0; y--)
                        for (int x = x0; x < x1; x++)
                            if (px[y * png.width + x].a > 25) { top = y; break; }
                    float h = Mathf.Max(1, y1 - y0);
                    float inset = top < y0 ? 1f : Mathf.Clamp01((y1 - 1 - top) / h);
                    lib.spriteTops.Add(new CharacterPartLibrary.SpriteTop { name = s.name, topInset = inset });
                }
                finally { UnityEngine.Object.DestroyImmediate(png); }
            }
            EditorUtility.SetDirty(lib);
        }

        /// <summary>
        /// Brings the existing CharacterEditor prefab up to date without rebuilding every character: adds the NAME field
        /// if it's missing and labels the save button EXPORT.
        /// </summary>
        [MenuItem("Closing Crew/Character Pipeline/Update Editor Prefab (Name, Export)", false, 41)]
        public static void AddNameFieldToEditorPrefab()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(EditorPrefabPath);
            try
            {
                CharacterEditor editor = root.GetComponent<CharacterEditor>();
                if (editor == null) throw new InvalidOperationException(EditorPrefabPath + " has no CharacterEditor");
                if (root.transform.Find("NameField") == null) BuildNameField(root.transform, editor);
                Transform save = root.transform.Find("SaveAndApply");
                Text label = save != null ? save.GetComponentInChildren<Text>(true) : null;
                if (label != null) label.text = "EXPORT";
                PrefabUtility.SaveAsPrefabAsset(root, EditorPrefabPath);
                Debug.Log("[CharacterPipeline] Updated " + EditorPrefabPath + " (name field, EXPORT button)");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        static UnityAction<int> SelectAction(CharacterEditor e, CharacterEditor.Category c)
        {
            switch (c)
            {
                case CharacterEditor.Category.Body: return e.SelectBody;
                case CharacterEditor.Category.EyeColor: return e.SelectEyeColor;
                case CharacterEditor.Category.SkinColor: return e.SelectSkinColor;
                case CharacterEditor.Category.HairStyle: return e.SelectHairStyle;
                case CharacterEditor.Category.HairColor: return e.SelectHairColor;
                default: return e.SelectFacialHair;
            }
        }

        static Image PreviewLayer(Transform parent, string name)
        {
            RectTransform rt = Rect(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Image img = rt.gameObject.AddComponent<Image>();
            img.raycastTarget = false;
            img.enabled = false;
            return img;
        }

        /// <summary>UI copy of the rig: bone RectTransforms + one Image per slot. Each Image gets a nested
        /// Canvas with override sorting so draw order matches the sprite rig regardless of hierarchy.</summary>
        static void BuildPreviewRig(UICharacterPreview preview, CharacterPartLibrary lib)
        {
            Dictionary<string, RectTransform> bones = new Dictionary<string, RectTransform> { { "Visual", (RectTransform)preview.transform } };
            foreach (string[] b in CharacterLook.Bones)
            {
                RectTransform t = Rect(b[0], bones[b[1]], new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                bones[b[0]] = t;
                preview.bones.Add(new UICharacterPreview.NamedBone { name = b[0], bone = t });
            }
            foreach (CharacterLook.SlotDef s in CharacterLook.Slots)
            {
                if (s.slot == "Weapon" || s.slot == "Item" || s.slot == "Armor") continue;
                Transform parent = bones[s.bone];
                if (s.slot == "Eye_L" || s.slot == "Eye_R")
                {
                    RectTransform holder = Rect(s.slot + "_Holder", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                    holder.anchoredPosition = (s.slot == "Eye_L" ? lib.eyeLeft : lib.eyeRight) * preview.pixelsPerUnit;
                    parent = holder;
                }
                RectTransform rt = Rect(s.slot, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                Canvas c = rt.gameObject.AddComponent<Canvas>();
                c.overrideSorting = true;
                c.sortingOrder = 100 + s.order;
                Image img = rt.gameObject.AddComponent<Image>();
                img.raycastTarget = false;
                preview.parts.Add(new UICharacterPreview.NamedImage { slot = s.slot, image = img });
            }
        }

        // ---------------------------------------------------------------- 7. human-review scene
        static GameObject PickupObject(string name, Vector3 pos, PickupKind kind, Sprite sprite, Gear g, CharacterWeaponData w = null, CharacterArmorData a = null, CharacterItemData it = null)
        {
            GameObject go = new GameObject(name);
            go.transform.position = pos;
            CharacterPickup p = go.AddComponent<CharacterPickup>();
            p.kind = kind; p.weapon = w; p.armor = a; p.item = it;
            GameObject vis = Child("Sprite", go.transform);
            vis.transform.localPosition = new Vector3(0f, kind == PickupKind.Cart ? 0f : 0.3f, 0f);
            SpriteRenderer sr = vis.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            vis.AddComponent<CharacterBillboard>();
            if (kind == PickupKind.Cart)
            {
                BoxCollider bc = go.AddComponent<BoxCollider>();
                bc.center = new Vector3(0f, 0.3f, 0f);
                bc.size = new Vector3(0.7f, 0.6f, 0.7f);
                p.radius = 1.6f;
            }
            return go;
        }

        static void BuildReviewScene(List<GameObject> prefabs, GameObject editorPrefab, Gear g, CharacterPartLibrary lib)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject light = new GameObject("Directional Light");
            Light l = light.AddComponent<Light>();
            l.type = LightType.Directional;
            l.color = new Color(1f, 0.82f, 0.62f);
            l.intensity = 1.1f;
            light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            Camera cam = camGo.AddComponent<Camera>();
            camGo.AddComponent<AudioListener>();
            cam.orthographic = true;
            cam.orthographicSize = 5.5f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.04f, 0.035f);
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 120f;
            camGo.transform.rotation = Quaternion.Euler(40f, 45f, 0f);
            camGo.transform.position = Vector3.up * 0.8f - camGo.transform.forward * 30f;

            Material ground = AssetDatabase.LoadAssetAtPath<Material>(ArtDir + "/ReviewGround.mat");
            if (ground == null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Lit");
                ground = new Material(sh != null ? sh : Shader.Find("Standard"));
                AssetDatabase.CreateAsset(ground, ArtDir + "/ReviewGround.mat");
            }
            ground.color = new Color(0.2f, 0.17f, 0.14f);
            GameObject plane = GameObject.CreatePrimitive(PrimitiveType.Plane);
            plane.name = "Ground";
            plane.transform.localScale = new Vector3(4f, 1f, 4f);
            plane.GetComponent<MeshRenderer>().sharedMaterial = ground;

            Material shelfMat = AssetDatabase.LoadAssetAtPath<Material>(ArtDir + "/ReviewShelf.mat");
            if (shelfMat == null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Lit");
                shelfMat = new Material(sh != null ? sh : Shader.Find("Standard"));
                AssetDatabase.CreateAsset(shelfMat, ArtDir + "/ReviewShelf.mat");
            }
            shelfMat.color = new Color(0.36f, 0.27f, 0.19f);
            GameObject shelf = GameObject.CreatePrimitive(PrimitiveType.Cube);
            shelf.name = "Shelf";
            shelf.transform.position = new Vector3(-4f, 0.8f, 4f);
            shelf.transform.localScale = new Vector3(3f, 1.6f, 0.7f);
            shelf.GetComponent<MeshRenderer>().sharedMaterial = shelfMat;
            GameObject zoneGo = new GameObject("Action Zone - Stock Shelf");
            zoneGo.transform.position = new Vector3(-4f, 1f, 3f);
            BoxCollider zc = zoneGo.AddComponent<BoxCollider>();
            zc.isTrigger = true;
            zc.size = new Vector3(3f, 2f, 1.6f);
            CharacterActionZone zone = zoneGo.AddComponent<CharacterActionZone>();
            zone.label = "Stock Shelf";
            zone.duration = 2f;

            CharacterReviewDirector director = new GameObject("Character Review Director").AddComponent<CharacterReviewDirector>();
            director.reviewCamera = cam;
            Vector3 right = Quaternion.Euler(0f, 45f, 0f) * Vector3.right;
            for (int i = 0; i < prefabs.Count; i++)
            {
                GameObject c = (GameObject)PrefabUtility.InstantiatePrefab(prefabs[i]);
                c.transform.position = right * ((i - 2) * 1.6f);
                CrewMemberInput ci = c.GetComponent<CrewMemberInput>();
                ci.inputMode = i == 0 ? CrewMemberInput.InputMode.KeyboardMouse : CrewMemberInput.InputMode.None;
                director.characters.Add(ci);
            }

            Vector3 fwd = Quaternion.Euler(0f, 45f, 0f) * Vector3.forward;
            PickupObject("Pickup - Fire Axe", right * -3f - fwd * 2.5f, PickupKind.Weapon, g.fireAxe.sprite, g, g.fireAxe);
            PickupObject("Pickup - Baseball Bat", right * -1.5f - fwd * 2.5f, PickupKind.Weapon, g.bat.sprite, g, g.bat);
            PickupObject("Pickup - Crowbar", right * 0f - fwd * 2.5f, PickupKind.Weapon, g.crowbar.sprite, g, g.crowbar);
            PickupObject("Pickup - Safety Vest", right * 1.5f - fwd * 2.5f, PickupKind.Armor, g.vest.sprite, g, null, g.vest);
            PickupObject("Pickup - Riot Armor", right * 3f - fwd * 2.5f, PickupKind.Armor, g.riot.sprite, g, null, g.riot);
            PickupObject("Pickup - Energy Drink", right * -1.5f - fwd * 4.2f, PickupKind.Item, g.energyDrink.sprite, g, null, null, g.energyDrink);
            PickupObject("Pickup - Candy Bar", right * 0f - fwd * 4.2f, PickupKind.Item, g.candyBar.sprite, g, null, null, g.candyBar);
            PickupObject("Pickup - Beef Jerky", right * 1.5f - fwd * 4.2f, PickupKind.Item, g.jerky.sprite, g, null, null, g.jerky);
            PickupObject("Shopping Cart", right * 4.5f + fwd * 1.5f, PickupKind.Cart, lib.Get("cart"), g);

            GameObject dummy = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            dummy.name = "Training Dummy (Enemy)";
            dummy.transform.position = right * 4.5f - fwd * 1.5f + Vector3.up * 0.9f;
            dummy.transform.localScale = new Vector3(0.5f, 0.9f, 0.5f);
            dummy.GetComponent<MeshRenderer>().sharedMaterial = shelfMat;
            Health dh = dummy.AddComponent<Health>();
            dh.team = Team.Enemy;
            dh.Init(999f);

            GameObject editorGo = (GameObject)PrefabUtility.InstantiatePrefab(editorPrefab);
            director.editor = editorGo.GetComponent<CharacterEditor>();

            GameObject es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();

            EditorSceneManager.SaveScene(scene, ScenePath);
        }
    }
}
