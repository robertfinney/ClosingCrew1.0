using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace ClosingCrew.EditorTools
{
    /// <summary>
    /// Enemy Generator Pipeline (Documentation/Pipelines/Enemy/Enemy Generator Pipeline.docx).
    /// Turns the Enemy Generation Agent's sprite parts (Tools/EnemyArt/generate_enemy_parts.py -> Art/Enemies/Parts)
    /// plus the crew parts from the Character Generator Pipeline into: sprite imports, the EnemyPartLibrary, sprite
    /// animation clips (Idle, Walk, Attack, Dodge, Death) for every enemy rig with one Animator Controller and an
    /// override controller per type, the rigged prefabs Enemy1..Enemy21 (Prefabs/Enemy: 7 types x 3 variants), the five
    /// boss prefabs Boss_&lt;Kind&gt; (the boss size class, LEV-61: EnemyPipelineBuilder.Boss.cs) and the EnemyReview scene.
    /// Batch: Unity.exe -batchmode -projectPath trunk -executeMethod ClosingCrew.EditorTools.EnemyPipelineBuilder.BuildAllBatch -quit
    /// </summary>
    public static partial class EnemyPipelineBuilder
    {
        public const string ArtDir = "Assets/ClosingCrew/Art/Enemies";
        public const string PartsDir = ArtDir + "/Parts";
        public const string AnimDir = ArtDir + "/Animations";
        public const string PrefabDir = "Assets/Prefabs/Enemy";
        public const string LibraryPath = ArtDir + "/EnemyPartLibrary.asset";
        public const string ControllerPath = AnimDir + "/Enemy.controller";
        public const string ScenePath = "Assets/ClosingCrew/Scenes/EnemyReview.unity";
        public static readonly string[] States = { "Idle", "Walk", "Attack", "Dodge", "Death" };

        [Serializable] class Manifest { public float ppu; public float artUnit; public SpriteMeta[] sprites; public BodyMeta[] bodies; public Offset[] eyes; public Offset[] beastEyes; public Offset[] beastMouths; public Offset[] bossBeastEyes; public Offset[] bossBeastMouths; }
        [Serializable] class SpriteMeta { public string name; public string file; public int width; public int height; public float pivotX; public float pivotY; }
        [Serializable] class BodyMeta { public string name; public float limbScale; public float limbWidth; public float headScale; public string torso; public Offset[] bones; }
        [Serializable] class Offset { public string name; public float x; public float y; }

        [MenuItem("Closing Crew/Enemy Pipeline/Build All", false, 60)]
        public static void BuildAll()
        {
            Manifest m = LoadManifest();
            EnsureFolder(AnimDir); EnsureFolder(PrefabDir);
            ImportSprites(m);
            EnemyPartLibrary lib = BuildLibrary(m);
            Dictionary<EnemyType, RuntimeAnimatorController> controllers = BuildAnimations();
            List<GameObject> prefabs = new List<GameObject>();
            EnemyAppearance[] presets = EnemyAppearance.Presets;
            for (int i = 0; i < presets.Length; i++) prefabs.Add(BuildEnemyPrefab(i + 1, presets[i], lib, controllers[presets[i].type]));
            Dictionary<BossKind, RuntimeAnimatorController> bossControllers = BuildBossAnimations();
            List<GameObject> bosses = new List<GameObject>();
            EnemyAppearance[] bossLooks = EnemyAppearance.BossPresets;
            for (int k = 0; k < bossLooks.Length; k++) bosses.Add(BuildBossPrefab((BossKind)k, bossLooks[k], lib, bossControllers[(BossKind)k]));
            BuildPrefabSet(prefabs, bosses);
            BuildReviewScene(prefabs, bosses);
            AssetDatabase.SaveAssets();
            Debug.Log("[EnemyPipeline] Built " + prefabs.Count + " enemy prefabs and " + bosses.Count + " boss prefabs in " + PrefabDir + " and " + ScenePath);
        }

        public static void BuildAllBatch()
        {
            try { BuildAll(); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        static Manifest LoadManifest()
        {
            string path = PartsDir + "/parts.json";
            if (!File.Exists(path)) throw new FileNotFoundException("Run Tools/EnemyArt/generate_enemy_parts.py first", path);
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

        // ---------------------------------------------------------------- 1. sprite import (pivot = joint), same settings as crew
        static void ImportSprites(Manifest m)
        {
            AssetDatabase.Refresh();
            {
                foreach (SpriteMeta s in m.sprites)
                {
                    string path = PartsDir + "/" + s.file;
                    TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
                    if (ti == null) throw new Exception("Missing sprite part " + path);
                    ti.textureType = TextureImporterType.Sprite;
                    ti.spriteImportMode = SpriteImportMode.Single;
                    ti.spritePixelsPerUnit = m.ppu;
                    ti.mipmapEnabled = true;
                    ti.mipMapsPreserveCoverage = true;
                    ti.alphaIsTransparency = true;
                    ti.textureCompression = PartCompression(s.name); // boss parts compressed, boss effects not (LEV-71 D16)
                    if (IsBossPart(s.name)) ti.maxTextureSize = BossMaxTextureSize;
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
        }

        // ---------------------------------------------------------------- 2. part library
        static EnemyPartLibrary BuildLibrary(Manifest m)
        {
            EnemyPartLibrary lib = AssetDatabase.LoadAssetAtPath<EnemyPartLibrary>(LibraryPath);
            if (lib == null)
            {
                lib = ScriptableObject.CreateInstance<EnemyPartLibrary>();
                AssetDatabase.CreateAsset(lib, LibraryPath);
            }
            lib.crewParts = AssetDatabase.LoadAssetAtPath<CharacterPartLibrary>(CharacterPipelineBuilder.LibraryPath);
            if (lib.crewParts == null) throw new Exception("Run the Character Pipeline first: " + CharacterPipelineBuilder.LibraryPath + " is missing");
            EnemyPartLibrary defaults = ScriptableObject.CreateInstance<EnemyPartLibrary>();
            lib.eyeColors = defaults.eyeColors; lib.skinColors = defaults.skinColors;
            UnityEngine.Object.DestroyImmediate(defaults);

            lib.sprites.Clear();
            foreach (SpriteMeta s in m.sprites)
            {
                Sprite sp = AssetDatabase.LoadAssetAtPath<Sprite>(PartsDir + "/" + s.file);
                if (sp == null) throw new Exception("Sprite did not import: " + s.file);
                lib.sprites.Add(new CharacterPartLibrary.NamedSprite { name = s.name, sprite = sp });
            }
            lib.layouts.Clear();
            foreach (BodyMeta b in m.bodies)
            {
                EnemyPartLibrary.Layout l = new EnemyPartLibrary.Layout { name = b.name, limbScale = b.limbScale, limbWidth = b.limbWidth, headScale = b.headScale, torsoSprite = b.torso };
                foreach (Offset o in b.bones)
                {
                    string bone = o.name;
                    if (Array.IndexOf(EnemyLook.Tentacles, bone) >= 0) bone = EnemyLook.Segment(bone, 1); // tentacle roots
                    l.bones.Add(new CharacterPartLibrary.BoneOffset { name = bone, offset = new Vector2(o.x, o.y) });
                }
                lib.layouts.Add(l);
            }
            lib.eyes.Clear();
            foreach (Offset e in m.eyes) lib.eyes.Add(new EnemyPartLibrary.NamedPoint { name = e.name, point = new Vector2(e.x, e.y) });
            lib.beastEyes.Clear();
            foreach (Offset e in m.beastEyes) lib.beastEyes.Add(new Vector2(e.x, e.y));
            lib.beastMouths.Clear();
            foreach (Offset e in m.beastMouths) lib.beastMouths.Add(new Vector2(e.x, e.y));
            lib.bossBeastEyes.Clear();
            if (m.bossBeastEyes != null) foreach (Offset e in m.bossBeastEyes) lib.bossBeastEyes.Add(new Vector2(e.x, e.y));
            lib.bossBeastMouths.Clear();
            if (m.bossBeastMouths != null) foreach (Offset e in m.bossBeastMouths) lib.bossBeastMouths.Add(new Vector2(e.x, e.y));
            EditorUtility.SetDirty(lib);
            return lib;
        }

        // ---------------------------------------------------------------- 3. animation clips + controllers
        static Dictionary<string, string> bonePaths;

        static string PathOf(string bone)
        {
            if (bonePaths == null)
            {
                bonePaths = new Dictionary<string, string>();
                Dictionary<string, string> parent = new Dictionary<string, string>();
                foreach (EnemyType t in (EnemyType[])Enum.GetValues(typeof(EnemyType)))
                    if (EnemyAppearance.IsRegularType(t))
                        foreach (string[] b in EnemyLook.BonesFor(t)) parent[b[0]] = b[1]; // tentacles, worm chain: unique names
                foreach (string name in parent.Keys)
                {
                    string p = name, cur = name;
                    while (parent.ContainsKey(cur) && parent[cur] != "Visual") { cur = parent[cur]; p = cur + "/" + p; }
                    bonePaths[name] = p;
                }
            }
            return bonePaths[bone];
        }

        /// <summary>Bone paths (relative to the Visual) for one rig's bone list.</summary>
        public static Dictionary<string, string> PathsFor(List<string[]> bones)
        {
            Dictionary<string, string> parent = new Dictionary<string, string>(), paths = new Dictionary<string, string>();
            foreach (string[] b in bones) parent[b[0]] = b[1];
            foreach (string name in parent.Keys)
            {
                string p = name, cur = name;
                while (parent.ContainsKey(cur) && parent[cur] != "Visual") { cur = parent[cur]; p = cur + "/" + p; }
                paths[name] = p;
            }
            return paths;
        }

        public class ClipBuilder
        {
            public readonly AnimationClip clip;
            /// <summary>This rig's bone paths (null: the regular enemies' shared paths).</summary>
            readonly Dictionary<string, string> paths;
            public ClipBuilder(AnimationClip c, Dictionary<string, string> rigPaths = null) { clip = c; paths = rigPaths; }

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
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(paths != null ? paths[bone] : PathOf(bone), typeof(Transform), prop), curve);
            }

            public ClipBuilder Rot(string bone, params float[] tv) { Curve(bone, "localEulerAnglesRaw.z", tv); return this; }
            public ClipBuilder PosY(string bone, params float[] tv) { Curve(bone, "m_LocalPosition.y", tv); return this; }
            /// <summary>Only for bones the layout leaves at x = 0 (Bob): clips without the curve write the default back.</summary>
            public ClipBuilder PosX(string bone, params float[] tv) { Curve(bone, "m_LocalPosition.x", tv); return this; }
            public ClipBuilder ScaleY(string bone, params float[] tv) { Curve(bone, "m_LocalScale.y", tv); return this; }
            public ClipBuilder ScaleX(string bone, params float[] tv) { Curve(bone, "m_LocalScale.x", tv); return this; }
            /// <summary>Uniform x / y scale (effect bones: the boss impact ring, the lizard's breath and plate glow).</summary>
            public ClipBuilder Scale(string bone, params float[] tv) { Curve(bone, "m_LocalScale.x", tv); Curve(bone, "m_LocalScale.y", tv); return this; }

            /// <summary>A looping sine wave: rest + amp * sin(2 pi (t / length) * cycles + phase), sampled in n keys.</summary>
            public ClipBuilder Wave(string bone, float length, float rest, float amp, float phase, int cycles = 1, int n = 8)
            {
                float[] tv = new float[(n + 1) * 2];
                for (int i = 0; i <= n; i++)
                {
                    float t = length * i / n;
                    tv[i * 2] = t;
                    tv[i * 2 + 1] = rest + amp * Mathf.Sin(2f * Mathf.PI * cycles * i / n + phase);
                }
                return Rot(bone, tv);
            }
        }

        static AnimationClip Clip(string name, bool loop, Action<ClipBuilder> build) { return Clip(name, loop, null, build); }

        static AnimationClip Clip(string name, bool loop, Dictionary<string, string> paths, Action<ClipBuilder> build)
        {
            string path = AnimDir + "/" + name + ".anim";
            AssetDatabase.DeleteAsset(path);
            AnimationClip clip = new AnimationClip { frameRate = 30f, name = name };
            build(new ClipBuilder(clip, paths));
            AnimationClipSettings s = AnimationUtility.GetAnimationClipSettings(clip);
            s.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, s);
            AssetDatabase.CreateAsset(clip, path);
            return clip;
        }

        static float Rest(string tentacle, int seg) { return EnemyLook.TentacleRest[tentacle][seg - 1]; }

        static float WormRest(int k) { return EnemyLook.WormRest[k - 1]; }

        /// <summary>Keys every worm ring and the head through rest + offset[k] at each time (offsets: 6 rings then head).</summary>
        static void WormPose(ClipBuilder b, float[] times, params float[][] offsets)
        {
            int n = EnemyLook.WormSegments;
            for (int k = 1; k <= n + 1; k++)
            {
                float rest = k <= n ? WormRest(k) : EnemyLook.WormHeadRest;
                float[] tv = new float[times.Length * 2];
                for (int i = 0; i < times.Length; i++)
                {
                    tv[i * 2] = times[i];
                    tv[i * 2 + 1] = rest + offsets[i][k - 1];
                }
                b.Rot(k <= n ? EnemyLook.WormSeg(k) : "WormHead", tv);
            }
        }

        /// <summary>Keys both worm jaws: open[i] degrees past rest at times[i] (A opens with +z, B with -z).</summary>
        static void WormJaws(ClipBuilder b, float[] times, float[] open)
        {
            float[] a = new float[times.Length * 2], c = new float[times.Length * 2];
            for (int i = 0; i < times.Length; i++)
            {
                a[i * 2] = c[i * 2] = times[i];
                a[i * 2 + 1] = EnemyLook.WormJawRest + open[i];
                c[i * 2 + 1] = -(EnemyLook.WormJawRest + open[i]);
            }
            b.Rot("WormJawA", a).Rot("WormJawB", c);
        }

        /// <summary>The clip a type plays for a base state: "Idle" for humans, "&lt;Type&gt;_Idle" for the others
        /// ("Beast_" for the tentacle beast). Every family has its own Death (Juice2 A20).</summary>
        public static string ClipName(EnemyType t, string state)
        {
            return (t == EnemyType.Human ? "" : t == EnemyType.TentacleBeast ? "Beast_" : t + "_") + state;
        }

        /// <summary>Hip height (Hips bone above the feet, units) of the alien and demon layouts (generate_enemy_parts.py
        /// LAYOUTS: 238 and 204 art units x 0.005), for the collapse-into-the-ground deaths.</summary>
        public const float AlienHipHeight = 1.19f, DemonHipHeight = 1.02f;

        /// <summary>How far Bob drops so the feet stay on the ground line while the Hips are squashed to squashY (at the
        /// preset's bodyScale 1; the 0.92-1.1 variants land within ~0.1 of it, under the heap).</summary>
        static float Sink(float hipHeight, float squashY) { return -hipHeight * (1f - squashY); }

        /// <summary>Every enemy rig's clips. Lengths: Attack = EnemyStats.attackLockTime, Dodge = EnemyStats.dodgeDuration.</summary>
        static Dictionary<EnemyType, AnimationClip[]> BuildClips()
        {
            Dictionary<EnemyType, AnimationClip[]> c = new Dictionary<EnemyType, AnimationClip[]>();

            // ---- family deaths (Juice2 A20: humans, zombies, aliens and demons used to share one 0.7 s fall). Every death
            // starts with a 2-frame (0.067 s) beat: the humans' and zombies' knees buckle, the alien shudders, the demon
            // rears back, the robot's servos twitch.
            // Human: the knees buckle, then the waist folds, the body drops and settles on the ground line (eval D9).
            AnimationClip death = Clip("Death", false, b => b
                .Rot("Hips", 0f, 0f, 0.067f, 0f, 0.2f, -8f, 0.4f, -55f, 0.6f, -88f, 0.75f, -90f)
                .PosY("Bob", 0f, 0f, 0.067f, -0.12f, 0.2f, -0.24f, 0.4f, -0.5f, 0.6f, -0.8f, 0.67f, -0.76f, 0.75f, -0.79f)
                .Rot("Torso", 0f, 0f, 0.067f, -8f, 0.2f, -18f, 0.4f, -12f, 0.75f, 0f)
                .Rot("Head", 0f, 0f, 0.067f, -16f, 0.2f, -20f, 0.4f, -10f, 0.6f, -6f, 0.75f, -12f)
                .Rot("UpperArm_R", 0f, 0f, 0.067f, 12f, 0.2f, 30f, 0.4f, 110f, 0.6f, 160f, 0.75f, 165f)
                .Rot("UpperArm_L", 0f, 0f, 0.067f, 8f, 0.2f, 20f, 0.4f, 90f, 0.6f, 125f, 0.75f, 130f)
                .Rot("Forearm_R", 0f, 0f, 0.4f, 20f, 0.75f, 10f).Rot("Forearm_L", 0f, 0f, 0.4f, 30f, 0.75f, 20f)
                .Rot("Thigh_R", 0f, 0f, 0.067f, 34f, 0.2f, 45f, 0.4f, 35f, 0.6f, 12f, 0.75f, 8f)
                .Rot("Shin_R", 0f, 0f, 0.067f, -62f, 0.2f, -80f, 0.4f, -50f, 0.6f, -15f, 0.75f, -10f)
                .Rot("Thigh_L", 0f, 0f, 0.067f, 24f, 0.2f, 30f, 0.4f, 20f, 0.6f, -4f, 0.75f, -6f)
                .Rot("Shin_L", 0f, 0f, 0.067f, -48f, 0.2f, -60f, 0.4f, -30f, 0.6f, -6f, 0.75f, -4f));

            // Zombie: the same buckle and fall, but the arms stay up, still reaching, until it hits the ground, and the
            // head snaps back on the buckle and lolls.
            AnimationClip zombieDeath = Clip("Zombie_Death", false, b => b
                .Rot("Hips", 0f, 0f, 0.067f, 0f, 0.2f, -6f, 0.4f, -50f, 0.6f, -88f, 0.75f, -90f)
                .PosY("Bob", 0f, 0f, 0.067f, -0.14f, 0.2f, -0.26f, 0.4f, -0.52f, 0.6f, -0.8f, 0.67f, -0.75f, 0.75f, -0.79f)
                .Rot("Torso", 0f, -6f, 0.067f, -12f, 0.2f, -20f, 0.4f, -14f, 0.75f, -4f)
                .Rot("Head", 0f, 10f, 0.067f, 26f, 0.2f, 18f, 0.4f, -12f, 0.6f, -22f, 0.75f, -18f)
                .Rot("UpperArm_R", 0f, 62f, 0.067f, 74f, 0.2f, 84f, 0.4f, 110f, 0.6f, 160f, 0.75f, 168f)
                .Rot("UpperArm_L", 0f, 54f, 0.067f, 66f, 0.2f, 76f, 0.4f, 100f, 0.6f, 135f, 0.75f, 140f)
                .Rot("Forearm_R", 0f, 10f, 0.4f, 6f, 0.75f, 24f).Rot("Forearm_L", 0f, 18f, 0.4f, 12f, 0.75f, 30f)
                .Rot("Thigh_R", 0f, 0f, 0.067f, 36f, 0.2f, 46f, 0.4f, 34f, 0.6f, 10f, 0.75f, 6f)
                .Rot("Shin_R", 0f, 0f, 0.067f, -66f, 0.2f, -84f, 0.4f, -48f, 0.6f, -14f, 0.75f, -8f)
                .Rot("Thigh_L", 0f, 0f, 0.067f, 26f, 0.2f, 32f, 0.4f, 18f, 0.6f, -4f, 0.75f, -6f)
                .Rot("Shin_L", 0f, 0f, 0.067f, -52f, 0.2f, -62f, 0.4f, -28f, 0.6f, -6f, 0.75f, -4f));

            // Alien: a shudder, then it crumbles into ash (0.5 s). The whole body collapses into the ground from the hips
            // (Hips squashed toward 0 while Bob drops by the hip height, AlienHipHeight x (1 - squash), so the feet stay
            // on the ground line) as the ash heap (DeathFx, EnemyLook.DeathFxSprite) grows up over it.
            AnimationClip alienDeath = Clip("Alien_Death", false, b => b
                .Rot("Head", 0f, 0f, 0.067f, 14f, 0.15f, -10f, 0.3f, -4f)
                .Rot("Torso", 0f, 0f, 0.067f, 8f, 0.15f, -4f, 0.3f, 0f)
                .Rot("UpperArm_R", 0f, 10f, 0.067f, 40f, 0.15f, 24f, 0.3f, 10f)
                .Rot("UpperArm_L", 0f, 6f, 0.067f, 30f, 0.15f, 18f, 0.3f, 6f)
                .ScaleY("Hips", 0f, 1f, 0.067f, 1f, 0.15f, 0.9f, 0.3f, 0.4f, 0.45f, 0.08f, 0.5f, 0.06f)
                .ScaleX("Hips", 0f, 1f, 0.15f, 1f, 0.3f, 1.1f, 0.5f, 1.18f)
                .PosY("Bob", 0f, 0f, 0.067f, 0.02f, 0.15f, Sink(AlienHipHeight, 0.9f), 0.3f, Sink(AlienHipHeight, 0.4f),
                    0.45f, Sink(AlienHipHeight, 0.08f), 0.5f, Sink(AlienHipHeight, 0.06f))
                .Scale(EnemyLook.DeathFxBone, 0f, 0f, 0.1f, 0f, 0.3f, 0.7f, 0.42f, 1.08f, 0.5f, 1f));

            // Demon: it rears back, arms thrown up, then burns down to embers (0.5 s): the body sinks into the ground the
            // same way as the alien's while the ember heap flares up tall and settles to a low smoulder.
            AnimationClip demonDeath = Clip("Demon_Death", false, b => b
                .Rot("Torso", 0f, -8f, 0.067f, 14f, 0.2f, 6f, 0.35f, 0f)
                .Rot("Head", 0f, 6f, 0.067f, 22f, 0.2f, 12f, 0.35f, 0f)
                .Rot("UpperArm_R", 0f, 24f, 0.067f, 120f, 0.2f, 140f, 0.35f, 90f)
                .Rot("UpperArm_L", 0f, -14f, 0.067f, 100f, 0.2f, 120f, 0.35f, 70f)
                .ScaleY("Hips", 0f, 1f, 0.067f, 1f, 0.2f, 0.8f, 0.35f, 0.35f, 0.48f, 0.06f, 0.5f, 0.06f)
                .ScaleX("Hips", 0f, 1f, 0.2f, 1f, 0.35f, 1.08f, 0.5f, 1.12f)
                .PosY("Bob", 0f, -0.02f, 0.067f, 0.03f, 0.2f, Sink(DemonHipHeight, 0.8f), 0.35f, Sink(DemonHipHeight, 0.35f),
                    0.48f, Sink(DemonHipHeight, 0.06f), 0.5f, Sink(DemonHipHeight, 0.06f))
                .ScaleX(EnemyLook.DeathFxBone, 0f, 0f, 0.05f, 0f, 0.2f, 1f, 0.5f, 1f)
                .ScaleY(EnemyLook.DeathFxBone, 0f, 0f, 0.05f, 0f, 0.22f, 1.45f, 0.35f, 1.15f, 0.5f, 0.85f));

            // ---- human: the crew's motion language (they are built from the crew rig), swinging a weapon or fists
            c[EnemyType.Human] = new[]
            {
                Clip("Idle", true, b => b
                    .PosY("Bob", 0f, 0f, 1f, -0.008f, 2f, 0f)
                    .Rot("Torso", 0f, 0f, 1f, 1.2f, 2f, 0f).ScaleY("Torso", 0f, 1f, 1f, 1.015f, 2f, 1f)
                    .Rot("Head", 0f, 0f, 1f, -2f, 2f, 0f)
                    .Rot("UpperArm_R", 0f, 6f, 1f, 9f, 2f, 6f).Rot("UpperArm_L", 0f, -4f, 1f, -7f, 2f, -4f)
                    .Rot("Forearm_R", 0f, 14f, 2f, 14f).Rot("Forearm_L", 0f, 8f, 2f, 8f)),
                Clip("Walk", true, b => b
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
                    .Rot("Torso", 0f, -4f, 0.2f, -6f, 0.4f, -4f, 0.6f, -6f, 0.8f, -4f)),
                Clip("Attack", false, b => b
                    .Rot("UpperArm_R", 0f, 6f, 0.1f, 200f, 0.2f, 60f, 0.3f, 30f, 0.45f, 6f)
                    .Rot("Forearm_R", 0f, 14f, 0.1f, 40f, 0.2f, 0f, 0.3f, 10f, 0.45f, 14f)
                    .Rot("UpperArm_L", 0f, -4f, 0.1f, 40f, 0.2f, -30f, 0.3f, -10f, 0.45f, -4f)
                    .Rot("Torso", 0f, 0f, 0.1f, 8f, 0.2f, -14f, 0.3f, -8f, 0.45f, 0f)
                    .Rot("Head", 0f, 0f, 0.1f, 4f, 0.2f, -6f, 0.3f, -3f, 0.45f, 0f)
                    .PosY("Bob", 0f, 0f, 0.1f, 0.01f, 0.2f, -0.03f, 0.3f, -0.02f, 0.45f, 0f)
                    .Rot("Thigh_R", 0f, 0f, 0.1f, -8f, 0.2f, 18f, 0.3f, 12f, 0.45f, 0f)
                    .Rot("Thigh_L", 0f, 0f, 0.1f, 6f, 0.2f, -14f, 0.3f, -8f, 0.45f, 0f)),
                // A quick crouched side-step (not the crew's dive-roll: enemies dodge out of a swing, then re-engage).
                Clip("Dodge", false, b => b
                    .PosY("Bob", 0f, 0f, 0.1f, -0.16f, 0.25f, -0.12f, 0.35f, 0f)
                    .Rot("Hips", 0f, 0f, 0.1f, 14f, 0.25f, 10f, 0.35f, 0f)
                    .Rot("Torso", 0f, 0f, 0.1f, 10f, 0.25f, 8f, 0.35f, 0f)
                    .Rot("Thigh_R", 0f, 0f, 0.1f, 40f, 0.25f, 30f, 0.35f, 0f).Rot("Shin_R", 0f, 0f, 0.1f, -60f, 0.25f, -40f, 0.35f, 0f)
                    .Rot("Thigh_L", 0f, 0f, 0.1f, -30f, 0.25f, -20f, 0.35f, 0f).Rot("Shin_L", 0f, 0f, 0.1f, -40f, 0.25f, -30f, 0.35f, 0f)
                    .Rot("UpperArm_R", 0f, 6f, 0.1f, 60f, 0.25f, 50f, 0.35f, 6f).Rot("UpperArm_L", 0f, -4f, 0.1f, 50f, 0.25f, 40f, 0.35f, -4f)),
                death,
            };

            // ---- zombie: arms raised forward, dragging shamble, lunge-and-claw, stumbling lurch
            c[EnemyType.Zombie] = new[]
            {
                Clip("Zombie_Idle", true, b => b
                    .PosY("Bob", 0f, 0f, 1f, -0.02f, 2f, 0f)
                    .Rot("Torso", 0f, -6f, 1f, -10f, 2f, -6f)
                    .Rot("Head", 0f, 10f, 0.7f, -4f, 1.4f, 12f, 2f, 10f)
                    .Rot("UpperArm_R", 0f, 62f, 1f, 70f, 2f, 62f).Rot("UpperArm_L", 0f, 54f, 1f, 46f, 2f, 54f)
                    .Rot("Forearm_R", 0f, 10f, 2f, 10f).Rot("Forearm_L", 0f, 18f, 1f, 12f, 2f, 18f)),
                Clip("Zombie_Walk", true, b => b
                    .Rot("Thigh_R", 0f, 18f, 0.3f, 0f, 0.6f, -12f, 0.9f, 0f, 1.2f, 18f)
                    .Rot("Thigh_L", 0f, -8f, 0.3f, -4f, 0.6f, 12f, 0.9f, 4f, 1.2f, -8f)      // the dragging leg barely lifts
                    .Rot("Shin_R", 0f, -4f, 0.3f, -4f, 0.6f, -8f, 0.9f, -30f, 1.2f, -4f) // knee bends as the leg swings forward
                    .Rot("Shin_L", 0f, -6f, 0.3f, -10f, 0.6f, -4f, 1.2f, -6f)
                    .Rot("Foot_L", 0f, -14f, 1.2f, -14f)
                    .Rot("UpperArm_R", 0f, 76f, 0.3f, 84f, 0.6f, 74f, 0.9f, 82f, 1.2f, 76f)
                    .Rot("UpperArm_L", 0f, 70f, 0.3f, 62f, 0.6f, 74f, 0.9f, 64f, 1.2f, 70f)
                    .Rot("Forearm_R", 0f, 6f, 1.2f, 6f).Rot("Forearm_L", 0f, 14f, 1.2f, 14f)
                    .Rot("Torso", 0f, -10f, 0.3f, -4f, 0.6f, -12f, 0.9f, -6f, 1.2f, -10f)
                    .Rot("Head", 0f, 12f, 0.6f, -6f, 1.2f, 12f)
                    .PosY("Bob", 0f, -0.03f, 0.3f, 0.005f, 0.6f, -0.05f, 0.9f, 0f, 1.2f, -0.03f)),
                Clip("Zombie_Attack", false, b => b
                    .Rot("UpperArm_R", 0f, 70f, 0.2f, 150f, 0.35f, 40f, 0.6f, 70f)
                    .Rot("UpperArm_L", 0f, 60f, 0.22f, 140f, 0.38f, 30f, 0.6f, 60f)
                    .Rot("Forearm_R", 0f, 8f, 0.2f, -20f, 0.35f, 30f, 0.6f, 8f).Rot("Forearm_L", 0f, 14f, 0.22f, -20f, 0.38f, 30f, 0.6f, 14f)
                    .Rot("Torso", 0f, -8f, 0.2f, 8f, 0.35f, -22f, 0.6f, -8f)
                    .Rot("Head", 0f, 8f, 0.2f, 14f, 0.35f, -14f, 0.6f, 8f)
                    .PosY("Bob", 0f, 0f, 0.2f, 0.02f, 0.35f, -0.06f, 0.6f, 0f)
                    .Rot("Thigh_R", 0f, 0f, 0.2f, -6f, 0.35f, 28f, 0.6f, 0f).Rot("Shin_R", 0f, 0f, 0.35f, -20f, 0.6f, 0f)),
                Clip("Zombie_Dodge", false, b => b
                    .Rot("Torso", 0f, -8f, 0.12f, 18f, 0.28f, -14f, 0.4f, -8f)
                    .Rot("Hips", 0f, 0f, 0.12f, 10f, 0.28f, -6f, 0.4f, 0f)
                    .Rot("Head", 0f, 10f, 0.12f, -16f, 0.28f, 18f, 0.4f, 10f)
                    .PosY("Bob", 0f, 0f, 0.12f, -0.08f, 0.28f, -0.04f, 0.4f, 0f)
                    .Rot("UpperArm_R", 0f, 70f, 0.12f, 120f, 0.28f, 30f, 0.4f, 70f).Rot("UpperArm_L", 0f, 60f, 0.12f, 10f, 0.28f, 90f, 0.4f, 60f)
                    .Rot("Thigh_R", 0f, 0f, 0.12f, -20f, 0.28f, 16f, 0.4f, 0f).Rot("Thigh_L", 0f, 0f, 0.12f, 24f, 0.28f, -10f, 0.4f, 0f)),
                zombieDeath,
            };

            // ---- alien: lanky long strides, curious head tilts, a stabbing reach, a crouch-and-spring
            c[EnemyType.Alien] = new[]
            {
                Clip("Alien_Idle", true, b => b
                    .PosY("Bob", 0f, 0f, 1.25f, -0.012f, 2.5f, 0f)
                    .Rot("Head", 0f, 0f, 0.6f, 10f, 1.2f, 10f, 1.8f, -6f, 2.5f, 0f)
                    .Rot("Torso", 0f, -2f, 1.25f, 1f, 2.5f, -2f)
                    .Rot("UpperArm_R", 0f, 10f, 1.25f, 14f, 2.5f, 10f).Rot("Forearm_R", 0f, 30f, 1.25f, 38f, 2.5f, 30f)
                    .Rot("UpperArm_L", 0f, 6f, 1.25f, 2f, 2.5f, 6f).Rot("Forearm_L", 0f, 22f, 2.5f, 22f)),
                Clip("Alien_Walk", true, b => b
                    .Rot("Thigh_R", 0f, 32f, 0.25f, 0f, 0.5f, -28f, 0.75f, 0f, 1f, 32f)
                    .Rot("Thigh_L", 0f, -28f, 0.25f, 0f, 0.5f, 32f, 0.75f, 0f, 1f, -28f)
                    .Rot("Shin_R", 0f, -4f, 0.25f, -2f, 0.5f, -10f, 0.75f, -42f, 1f, -4f) // knee bends as the leg swings forward
                    .Rot("Shin_L", 0f, -10f, 0.25f, -42f, 0.5f, -4f, 0.75f, -2f, 1f, -10f)
                    .Rot("UpperArm_R", 0f, -6f, 0.5f, 14f, 1f, -6f).Rot("UpperArm_L", 0f, 14f, 0.5f, -6f, 1f, 14f)
                    .Rot("Forearm_R", 0f, 26f, 1f, 26f).Rot("Forearm_L", 0f, 26f, 1f, 26f)
                    .Rot("Head", 0f, 4f, 0.5f, -3f, 1f, 4f)
                    .PosY("Bob", 0f, -0.015f, 0.25f, 0.02f, 0.5f, -0.015f, 0.75f, 0.02f, 1f, -0.015f)),
                Clip("Alien_Attack", false, b => b
                    .Rot("UpperArm_R", 0f, 10f, 0.12f, 130f, 0.22f, 80f, 0.32f, 70f, 0.45f, 10f)
                    .Rot("Forearm_R", 0f, 30f, 0.12f, 80f, 0.22f, -6f, 0.32f, 0f, 0.45f, 30f)
                    .Rot("Torso", 0f, 0f, 0.12f, 6f, 0.22f, -16f, 0.32f, -12f, 0.45f, 0f)
                    .Rot("Head", 0f, 0f, 0.12f, -6f, 0.22f, 8f, 0.45f, 0f)
                    .Rot("Thigh_R", 0f, 0f, 0.22f, 20f, 0.45f, 0f).Rot("Thigh_L", 0f, 0f, 0.22f, -16f, 0.45f, 0f)),
                Clip("Alien_Dodge", false, b => b
                    .PosY("Bob", 0f, 0f, 0.08f, -0.2f, 0.18f, 0.14f, 0.3f, 0f)
                    .Rot("Thigh_R", 0f, 0f, 0.08f, 50f, 0.18f, -10f, 0.3f, 0f).Rot("Shin_R", 0f, 0f, 0.08f, -80f, 0.18f, -10f, 0.3f, 0f)
                    .Rot("Thigh_L", 0f, 0f, 0.08f, 40f, 0.18f, 10f, 0.3f, 0f).Rot("Shin_L", 0f, 0f, 0.08f, -70f, 0.18f, -20f, 0.3f, 0f)
                    .Rot("UpperArm_R", 0f, 10f, 0.08f, -30f, 0.18f, 60f, 0.3f, 10f).Rot("UpperArm_L", 0f, 6f, 0.08f, -30f, 0.18f, 50f, 0.3f, 6f)
                    .Rot("Torso", 0f, 0f, 0.08f, -14f, 0.18f, 6f, 0.3f, 0f)),
                alienDeath,
            };

            // ---- demon: hunched, flared talons, heavy stomp, double talon slash, a backward leap
            c[EnemyType.Demon] = new[]
            {
                Clip("Demon_Idle", true, b => b
                    .PosY("Bob", 0f, -0.02f, 0.8f, -0.04f, 1.6f, -0.02f)
                    .Rot("Torso", 0f, -8f, 0.8f, -11f, 1.6f, -8f).ScaleY("Torso", 0f, 1f, 0.8f, 1.03f, 1.6f, 1f)
                    .Rot("Head", 0f, 6f, 0.8f, 2f, 1.6f, 6f)
                    .Rot("UpperArm_R", 0f, 24f, 0.8f, 30f, 1.6f, 24f).Rot("UpperArm_L", 0f, -14f, 0.8f, -20f, 1.6f, -14f)
                    .Rot("Forearm_R", 0f, 30f, 1.6f, 30f).Rot("Forearm_L", 0f, 24f, 1.6f, 24f)
                    .Rot("Thigh_R", 0f, 10f, 1.6f, 10f).Rot("Shin_R", 0f, -16f, 1.6f, -16f).Rot("Thigh_L", 0f, -8f, 1.6f, -8f).Rot("Shin_L", 0f, -10f, 1.6f, -10f)),
                Clip("Demon_Walk", true, b => b
                    .Rot("Thigh_R", 0f, 24f, 0.225f, 4f, 0.45f, -20f, 0.675f, 2f, 0.9f, 24f)
                    .Rot("Thigh_L", 0f, -20f, 0.225f, 2f, 0.45f, 24f, 0.675f, 4f, 0.9f, -20f)
                    .Rot("Shin_R", 0f, -10f, 0.225f, -6f, 0.45f, -14f, 0.675f, -40f, 0.9f, -10f) // knee bends as the leg swings forward
                    .Rot("Shin_L", 0f, -14f, 0.225f, -40f, 0.45f, -10f, 0.675f, -6f, 0.9f, -14f)
                    .Rot("UpperArm_R", 0f, 6f, 0.45f, 40f, 0.9f, 6f).Rot("UpperArm_L", 0f, 30f, 0.45f, -8f, 0.9f, 30f)
                    .Rot("Forearm_R", 0f, 30f, 0.9f, 30f).Rot("Forearm_L", 0f, 30f, 0.9f, 30f)
                    .Rot("Torso", 0f, -10f, 0.225f, -14f, 0.45f, -10f, 0.675f, -14f, 0.9f, -10f)
                    .PosY("Bob", 0f, -0.04f, 0.1f, -0.06f, 0.225f, 0.01f, 0.45f, -0.04f, 0.55f, -0.06f, 0.675f, 0.01f, 0.9f, -0.04f)),
                Clip("Demon_Attack", false, b => b
                    .Rot("UpperArm_R", 0f, 24f, 0.2f, 175f, 0.35f, 20f, 0.6f, 24f)
                    .Rot("UpperArm_L", 0f, -14f, 0.22f, 160f, 0.38f, 10f, 0.6f, -14f)
                    .Rot("Forearm_R", 0f, 30f, 0.2f, 20f, 0.35f, 50f, 0.6f, 30f).Rot("Forearm_L", 0f, 24f, 0.22f, 20f, 0.38f, 50f, 0.6f, 24f)
                    .Rot("Torso", 0f, -8f, 0.2f, 12f, 0.35f, -24f, 0.6f, -8f)
                    .Rot("Head", 0f, 6f, 0.2f, 14f, 0.35f, -10f, 0.6f, 6f)
                    .PosY("Bob", 0f, -0.02f, 0.2f, 0.04f, 0.35f, -0.08f, 0.6f, -0.02f)
                    .Rot("Thigh_R", 0f, 10f, 0.35f, 30f, 0.6f, 10f).Rot("Thigh_L", 0f, -8f, 0.35f, -20f, 0.6f, -8f)),
                Clip("Demon_Dodge", false, b => b
                    .PosY("Bob", 0f, -0.02f, 0.08f, -0.12f, 0.18f, 0.2f, 0.3f, 0.02f, 0.35f, -0.02f)
                    .Rot("Torso", 0f, -8f, 0.08f, -16f, 0.18f, 14f, 0.35f, -8f)
                    .Rot("Thigh_R", 0f, 10f, 0.08f, 40f, 0.18f, 60f, 0.35f, 10f).Rot("Shin_R", 0f, -16f, 0.08f, -70f, 0.18f, -90f, 0.35f, -16f)
                    .Rot("Thigh_L", 0f, -8f, 0.08f, 30f, 0.18f, 50f, 0.35f, -8f).Rot("Shin_L", 0f, -10f, 0.08f, -60f, 0.18f, -80f, 0.35f, -10f)
                    .Rot("UpperArm_R", 0f, 24f, 0.18f, -40f, 0.35f, 24f).Rot("UpperArm_L", 0f, -14f, 0.18f, -50f, 0.35f, -14f)),
                demonDeath,
            };

            // ---- tentacle beast: rippling tentacles; the two leading arm tentacles whip; squash-and-skitter; collapse
            c[EnemyType.TentacleBeast] = new[]
            {
                Clip("Beast_Idle", true, b =>
                {
                    b.PosY("Bob", 0f, 0f, 1f, -0.02f, 2f, 0f).ScaleY("Torso", 0f, 1f, 1f, 1.04f, 2f, 1f).Rot("Torso", 0f, -2f, 1f, 2f, 2f, -2f);
                    for (int i = 0; i < EnemyLook.Tentacles.Length; i++)
                    {
                        string t = EnemyLook.Tentacles[i];
                        bool leg = EnemyLook.IsLegTentacle(t);
                        for (int k = 1; k <= 3; k++) b.Wave(EnemyLook.Segment(t, k), 2f, Rest(t, k), leg ? 3f : 7f + k * 3f, i * 0.9f + k * 0.8f);
                    }
                }),
                Clip("Beast_Walk", true, b =>
                {
                    b.PosY("Bob", 0f, 0f, 0.25f, 0.035f, 0.5f, 0f, 0.75f, 0.035f, 1f, 0f).Rot("Torso", 0f, -4f, 0.5f, 4f, 1f, -4f);
                    for (int i = 0; i < EnemyLook.Tentacles.Length; i++)
                    {
                        string t = EnemyLook.Tentacles[i];
                        bool leg = EnemyLook.IsLegTentacle(t);
                        float phase = leg ? (i % 2 == 0 ? 0f : Mathf.PI) + (i >= 2 ? Mathf.PI * 0.5f : 0f) : i * 1.1f;
                        for (int k = 1; k <= 3; k++) b.Wave(EnemyLook.Segment(t, k), 1f, Rest(t, k), leg ? 20f - k * 3f : 9f, phase + k * 0.9f);
                    }
                }),
                Clip("Beast_Attack", false, b =>
                {
                    b.Rot("Torso", 0f, 0f, 0.2f, 8f, 0.35f, -12f, 0.6f, 0f).PosY("Bob", 0f, 0f, 0.2f, 0.04f, 0.35f, -0.05f, 0.6f, 0f);
                    foreach (string t in new[] { "TArmA_R", "TArmB_R" })
                    {
                        float d = t == "TArmA_R" ? 0f : 0.04f;
                        b.Rot(EnemyLook.Segment(t, 1), 0f, Rest(t, 1), 0.2f + d, 160f, 0.35f + d, 70f, 0.6f, Rest(t, 1));
                        b.Rot(EnemyLook.Segment(t, 2), 0f, Rest(t, 2), 0.2f + d, 40f, 0.35f + d, -24f, 0.6f, Rest(t, 2));
                        b.Rot(EnemyLook.Segment(t, 3), 0f, Rest(t, 3), 0.2f + d, 36f, 0.35f + d, -36f, 0.6f, Rest(t, 3));
                    }
                    foreach (string t in new[] { "TArmA_L", "TArmB_L" })
                        b.Rot(EnemyLook.Segment(t, 1), 0f, Rest(t, 1), 0.2f, Rest(t, 1) - 20f, 0.6f, Rest(t, 1));
                }),
                Clip("Beast_Dodge", false, b =>
                {
                    b.ScaleY("Torso", 0f, 1f, 0.12f, 0.8f, 0.28f, 1.06f, 0.4f, 1f).PosY("Bob", 0f, 0f, 0.12f, -0.1f, 0.28f, 0.06f, 0.4f, 0f);
                    foreach (string t in EnemyLook.Tentacles)
                    {
                        if (!EnemyLook.IsLegTentacle(t)) continue;
                        float o = Rest(t, 1) < 0f ? -20f : 20f;
                        b.Rot(EnemyLook.Segment(t, 1), 0f, Rest(t, 1), 0.12f, Rest(t, 1) + o, 0.28f, Rest(t, 1) - o * 0.5f, 0.4f, Rest(t, 1));
                    }
                }),
                Clip("Beast_Death", false, b =>
                {
                    b.PosY("Bob", 0f, 0f, 0.3f, -0.3f, 0.8f, -0.55f).Rot("Hips", 0f, 0f, 0.4f, -12f, 0.8f, -18f).ScaleY("Torso", 0f, 1f, 0.8f, 0.82f);
                    foreach (string t in EnemyLook.Tentacles)
                    {
                        float s = Rest(t, 1) < 0f ? -1f : 1f;
                        float splay = EnemyLook.IsLegTentacle(t) ? 55f : 30f;
                        b.Rot(EnemyLook.Segment(t, 1), 0f, Rest(t, 1), 0.8f, Rest(t, 1) + s * splay);
                        b.Rot(EnemyLook.Segment(t, 2), 0f, Rest(t, 2), 0.8f, Rest(t, 2) + s * 15f);
                    }
                }),
            };

            // ---- giant worm: an undulating sway rising up the ring chain, rear back and lunge-bite, a duck back into its
            // hole (the earth heaves), and a collapse down into its hole. The mound and the breaching tail hump heave as it
            // moves so it reads as burrowing. Lengths: Attack 0.6 / Dodge 0.45 (EnemyStats).
            int ws = EnemyLook.WormSegments;
            c[EnemyType.GiantWorm] = new[]
            {
                Clip("GiantWorm_Idle", true, b =>
                {
                    b.PosY("Bob", 0f, 0f, 1f, -0.01f, 2f, 0f).ScaleY("WormMound", 0f, 1f, 1f, 1.03f, 2f, 1f).ScaleY("WormTail", 0f, 1f, 1f, 0.94f, 2f, 1f);
                    for (int k = 1; k <= ws; k++) b.Wave(EnemyLook.WormSeg(k), 2f, WormRest(k), 2.5f + k * 0.6f, -k * 0.7f);
                    b.Wave("WormHead", 2f, EnemyLook.WormHeadRest, 5f, -(ws + 1) * 0.7f);
                    b.Wave("WormJawA", 2f, EnemyLook.WormJawRest + 6f, 6f, 0f).Wave("WormJawB", 2f, -EnemyLook.WormJawRest - 6f, -6f, 0f);
                }),
                Clip("GiantWorm_Walk", true, b =>
                {
                    b.PosY("Bob", 0f, 0f, 0.25f, 0.02f, 0.5f, 0f, 0.75f, 0.02f, 1f, 0f)
                        .ScaleY("WormMound", 0f, 1f, 0.25f, 1.12f, 0.5f, 1f, 0.75f, 1.12f, 1f, 1f)
                        .ScaleY("WormTail", 0f, 1.12f, 0.5f, 0.82f, 1f, 1.12f);
                    for (int k = 1; k <= ws; k++) b.Wave(EnemyLook.WormSeg(k), 1f, WormRest(k), 7f + k * 1.2f, -k * 0.9f);
                    b.Wave("WormHead", 1f, EnemyLook.WormHeadRest - 4f, 8f, -(ws + 1) * 0.9f);
                    b.Wave("WormJawA", 1f, EnemyLook.WormJawRest + 4f, 4f, 0f, 2).Wave("WormJawB", 1f, -EnemyLook.WormJawRest - 4f, -4f, 0f, 2);
                }),
                Clip("GiantWorm_Attack", false, b =>
                {
                    // rear back with the maw gaping (0.24), lunge forward and down, jaws snapping shut on the hit (0.34)
                    float[] t = { 0f, 0.24f, 0.34f, 0.46f, 0.6f };
                    WormPose(b, t, new float[7], new[] { 10f, 10f, 8f, 6f, 4f, 4f, 10f }, new[] { -12f, -12f, -10f, -8f, -6f, -6f, -16f },
                        new[] { -7f, -7f, -6f, -5f, -4f, -4f, -10f }, new float[7]);
                    WormJaws(b, t, new[] { 0f, 36f, -10f, -4f, 0f });
                    b.PosY("Bob", 0f, 0f, 0.24f, -0.03f, 0.34f, 0.05f, 0.46f, 0.03f, 0.6f, 0f).ScaleY("WormMound", 0f, 1f, 0.34f, 1.06f, 0.6f, 1f);
                }),
                Clip("GiantWorm_Dodge", false, b =>
                {
                    // ducks back into its hole: the column sinks and folds down on itself with the maw held level at the
                    // threat, the earth lip heaves up around it. Uniform scale only (eval D11: squashing the rotated base
                    // ring sheared every ring above it); the heaved mound covers the sunk base ring.
                    float[] t = { 0f, 0.12f, 0.32f, 0.45f };
                    WormPose(b, t, new float[7], new[] { -6f, 27f, -64f, 85f, -67f, 61f, -80f }, new[] { -5f, 24f, -58f, 77f, -60f, 55f, -72f }, new float[7]);
                    WormJaws(b, t, new[] { 0f, -4f, -4f, 0f });
                    b.PosY("Bob", 0f, 0f, 0.12f, -0.16f, 0.32f, -0.14f, 0.45f, 0f)
                        .ScaleY("WormMound", 0f, 1f, 0.12f, 1.25f, 0.32f, 1.2f, 0.45f, 1f)
                        .ScaleY("WormTail", 0f, 1f, 0.12f, 0.6f, 0.32f, 0.65f, 0.45f, 1f);
                }),
                Clip("GiantWorm_Death", false, b =>
                {
                    // recoils, then collapses down into its own hole (eval D1): the rings fold back and forth on each other
                    // so the body piles up over the hole (within ~0.65 units of it in every view), and the head droops
                    // forward with the maw to the ground and the jaws slack. The base stays in the mound (Bob <= 0).
                    float[] t = { 0f, 0.2f, 0.5f, 0.7f, 0.9f };
                    float[] crumple = { -9f, 44f, -102f, 137f, -108f, 97f, -150f };
                    float[] bounce = { -7f, 36f, -84f, 112f, -88f, 80f, -141f };
                    float[] pile = { -8f, 39f, -91f, 122f, -96f, 87f, -153f };
                    WormPose(b, t, new float[7], new[] { 6f, 6f, 4f, 4f, 2f, 2f, 10f }, crumple, bounce, pile);
                    WormJaws(b, t, new[] { 0f, 20f, 10f, 16f, 14f });
                    b.PosY("Bob", 0f, 0f, 0.2f, 0.02f, 0.5f, -0.14f, 0.7f, -0.08f, 0.9f, -0.1f)
                        .ScaleY("WormMound", 0f, 1f, 0.5f, 1.1f, 0.9f, 1.04f).ScaleY("WormTail", 0f, 1f, 0.9f, 0.55f);
                }),
            };

            // ---- synthetic robot: servo-scanning idle, a stiff stepping march with clanking footfalls, a piston punch (or
            // the stalker's blade thrust), a snapped servo side-step, and a twitching, stiff-plank topple. Attack 0.55 /
            // Dodge 0.3 (EnemyStats).
            c[EnemyType.Robot] = new[]
            {
                Clip("Robot_Idle", true, b => b
                    .PosY("Bob", 0f, 0f, 1f, -0.006f, 2f, 0f)
                    .Rot("Head", 0f, 0f, 0.4f, 0f, 0.55f, 7f, 1.1f, 7f, 1.3f, -7f, 1.8f, -7f, 2f, 0f) // stepped scan: hold, snap, hold
                    .Rot("Torso", 0f, 0f, 2f, 0f)
                    .Rot("UpperArm_R", 0f, 4f, 2f, 4f).Rot("UpperArm_L", 0f, -4f, 2f, -4f)
                    .Rot("Forearm_R", 0f, 16f, 2f, 16f).Rot("Forearm_L", 0f, 16f, 2f, 16f)
                    .Rot("Thigh_R", 0f, 3f, 2f, 3f).Rot("Thigh_L", 0f, -3f, 2f, -3f)),
                Clip("Robot_Walk", true, b => b
                    // legs hold, then drive (plateaus = servo steps); the knee lifts only while a leg swings forward
                    .Rot("Thigh_R", 0f, 22f, 0.15f, 22f, 0.5f, -20f, 0.65f, -20f, 1f, 22f)
                    .Rot("Thigh_L", 0f, -20f, 0.15f, -20f, 0.5f, 22f, 0.65f, 22f, 1f, -20f)
                    .Rot("Shin_R", 0f, -4f, 0.65f, -4f, 0.82f, -36f, 1f, -4f)
                    .Rot("Shin_L", 0f, -4f, 0.15f, -4f, 0.32f, -36f, 0.5f, -4f, 1f, -4f)
                    .Rot("Foot_R", 0f, 0f, 0.65f, 0f, 0.82f, 10f, 1f, 0f).Rot("Foot_L", 0f, 0f, 0.15f, 0f, 0.32f, 10f, 0.5f, 0f, 1f, 0f)
                    .Rot("UpperArm_R", 0f, -14f, 0.15f, -14f, 0.5f, 14f, 0.65f, 14f, 1f, -14f)
                    .Rot("UpperArm_L", 0f, 14f, 0.15f, 14f, 0.5f, -14f, 0.65f, -14f, 1f, 14f)
                    .Rot("Forearm_R", 0f, 18f, 1f, 18f).Rot("Forearm_L", 0f, 18f, 1f, 18f)
                    .Rot("Torso", 0f, -2f, 1f, -2f).Rot("Head", 0f, 0f, 1f, 0f)
                    .PosY("Bob", 0f, 0f, 0.12f, 0f, 0.17f, -0.03f, 0.3f, 0.005f, 0.62f, 0f, 0.67f, -0.03f, 0.8f, 0.005f, 1f, 0f)), // clank on each footfall
                Clip("Robot_Attack", false, b => b
                    // wind the right arm back, then piston it straight out (0.27) and hold, bracing the legs. Authored on
                    // the right arm; where the blade arm is the left (EnemyLook.ThrustSide) EnemyRig.MirrorThrust swaps it
                    // onto the left arm in game (LEV-54), so the first / last keys must stay EnemyLook.RobotThrustRest.
                    .Rot("UpperArm_R", 0f, 4f, 0.15f, -40f, 0.27f, 92f, 0.38f, 90f, 0.55f, 4f)
                    .Rot("Forearm_R", 0f, 16f, 0.15f, 80f, 0.27f, 0f, 0.38f, 2f, 0.55f, 16f)
                    .Rot("UpperArm_L", 0f, -4f, 0.15f, 20f, 0.27f, -24f, 0.55f, -4f).Rot("Forearm_L", 0f, 16f, 0.27f, 30f, 0.55f, 16f)
                    .Rot("Torso", 0f, 0f, 0.15f, 6f, 0.27f, -10f, 0.38f, -8f, 0.55f, 0f)
                    .Rot("Head", 0f, 0f, 0.15f, -4f, 0.27f, 6f, 0.55f, 0f)
                    .Rot("Thigh_R", 0f, 3f, 0.27f, 16f, 0.55f, 3f).Rot("Thigh_L", 0f, -3f, 0.27f, -14f, 0.55f, -3f)
                    .PosY("Bob", 0f, 0f, 0.15f, 0.01f, 0.27f, -0.03f, 0.55f, 0f)),
                Clip("Robot_Dodge", false, b => b
                    // a servo-snap (eval D3: not a stride): both feet planted wide in a stiff A-frame, the whole body
                    // snapped back off its line and held (a skid), arms pulled in to a guard, a lean into the threat, then
                    // it snaps back. Hips lean -8, so the thighs (+8) and feet keep their absolute angles on the ground.
                    .PosY("Bob", 0f, 0f, 0.05f, -0.04f, 0.2f, -0.035f, 0.3f, 0f) // the A-frame's drop: feet stay on the ground line
                    .PosX("Bob", 0f, 0f, 0.05f, -0.14f, 0.2f, -0.16f, 0.3f, 0f)
                    .Rot("Hips", 0f, 0f, 0.05f, -8f, 0.2f, -6f, 0.3f, 0f).Rot("Torso", 0f, 0f, 0.3f, 0f)
                    .Rot("Head", 0f, 0f, 0.05f, 8f, 0.2f, 6f, 0.3f, 0f)
                    .Rot("Thigh_R", 0f, 3f, 0.05f, 24f, 0.2f, 22f, 0.3f, 3f).Rot("Thigh_L", 0f, -3f, 0.05f, -8f, 0.2f, -10f, 0.3f, -3f)
                    .Rot("Shin_R", 0f, 0f, 0.3f, 0f).Rot("Shin_L", 0f, 0f, 0.3f, 0f)
                    .Rot("Foot_R", 0f, 0f, 0.05f, -16f, 0.2f, -16f, 0.3f, 0f).Rot("Foot_L", 0f, 0f, 0.05f, 16f, 0.2f, 16f, 0.3f, 0f)
                    .Rot("UpperArm_R", 0f, 4f, 0.05f, 8f, 0.2f, 8f, 0.3f, 4f).Rot("UpperArm_L", 0f, -4f, 0.05f, 8f, 0.2f, 8f, 0.3f, -4f)
                    .Rot("Forearm_R", 0f, 16f, 0.05f, 64f, 0.2f, 58f, 0.3f, 16f).Rot("Forearm_L", 0f, 16f, 0.05f, 64f, 0.2f, 58f, 0.3f, 16f)),
                Clip("Robot_Death", false, b => b
                    // Juice2 A20: servos fail and it folds (0.6 s; was a 0.9 s stiff-plank topple): the head and arm
                    // twitch, then the knees drop it into a kneel, the torso folds forward over the hips and clanks, the
                    // head hangs. Bob drops a little past the kneel; EnemyRig.RestOnGround lifts it back so no plate ends
                    // below the ground line. The sparks are EnemyController.PlayDeathFx's Vfx.HitSpark: one burst from the
                    // chest as it fails, one as it lands in the kneel (EnemyController.RobotLandSparkTime, 0.45 s).
                    .Rot("Head", 0f, 0f, 0.067f, 18f, 0.13f, -14f, 0.2f, 10f, 0.4f, -20f, 0.5f, -34f, 0.6f, -28f)
                    .Rot("Torso", 0f, 0f, 0.067f, -8f, 0.13f, 6f, 0.2f, 0f, 0.4f, -40f, 0.5f, -58f, 0.6f, -54f)
                    .Rot("Hips", 0f, 0f, 0.6f, 0f)
                    .PosY("Bob", 0f, 0f, 0.067f, 0.02f, 0.2f, 0f, 0.4f, -0.52f, 0.5f, -0.48f, 0.6f, -0.5f)
                    .Rot("UpperArm_R", 0f, 4f, 0.067f, 30f, 0.13f, -6f, 0.2f, 4f, 0.4f, -14f, 0.5f, -22f, 0.6f, -18f)
                    .Rot("UpperArm_L", 0f, -4f, 0.2f, -4f, 0.4f, -16f, 0.5f, -24f, 0.6f, -20f)
                    .Rot("Forearm_R", 0f, 16f, 0.2f, 16f, 0.4f, 30f, 0.6f, 24f).Rot("Forearm_L", 0f, 16f, 0.2f, 16f, 0.4f, 30f, 0.6f, 24f)
                    .Rot("Thigh_R", 0f, 3f, 0.2f, 3f, 0.4f, 26f, 0.6f, 24f).Rot("Thigh_L", 0f, -3f, 0.2f, -3f, 0.4f, 14f, 0.6f, 12f)
                    .Rot("Shin_R", 0f, 0f, 0.2f, 0f, 0.4f, -104f, 0.6f, -100f).Rot("Shin_L", 0f, 0f, 0.2f, 0f, 0.4f, -96f, 0.6f, -92f)
                    .Rot("Foot_R", 0f, 0f, 0.2f, 0f, 0.4f, 30f, 0.6f, 28f).Rot("Foot_L", 0f, 0f, 0.2f, 0f, 0.4f, 30f, 0.6f, 28f)),
            };
            return c;
        }

        static Dictionary<EnemyType, RuntimeAnimatorController> BuildAnimations()
        {
            Dictionary<EnemyType, AnimationClip[]> clips = BuildClips();
            AnimationClip[] human = clips[EnemyType.Human];

            AssetDatabase.DeleteAsset(ControllerPath);
            AnimatorController ac = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            ac.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ac.AddParameter(new AnimatorControllerParameter { name = "MoveSpeed", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
            ac.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            ac.AddParameter("Dodge", AnimatorControllerParameterType.Trigger);
            ac.AddParameter("Dead", AnimatorControllerParameterType.Bool);
            AnimatorStateMachine sm = ac.layers[0].stateMachine;
            AnimatorState sIdle = State(sm, "Idle", human[0], new Vector3(300, 0));
            AnimatorState sWalk = State(sm, "Walk", human[1], new Vector3(550, 0));
            AnimatorState sAttack = State(sm, "Attack", human[2], new Vector3(150, 200));
            AnimatorState sDodge = State(sm, "Dodge", human[3], new Vector3(400, 200));
            AnimatorState sDeath = State(sm, "Death", human[4], new Vector3(650, 200));
            sm.defaultState = sIdle;
            sWalk.speedParameterActive = true;
            sWalk.speedParameter = "MoveSpeed";

            Link(sIdle, sWalk, 0.1f, t => t.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed"));
            Link(sWalk, sIdle, 0.1f, t => t.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed"));
            AnyState(sm, sDeath, "Dead", false, 0.1f);
            Link(sDeath, sIdle, 0.2f, t => t.AddCondition(AnimatorConditionMode.IfNot, 0f, "Dead"));
            AnyState(sm, sAttack, "Attack", true, 0.05f);
            AnyState(sm, sDodge, "Dodge", false, 0.03f);
            foreach (AnimatorState s in new[] { sAttack, sDodge })
            {
                AnimatorStateTransition t = s.AddTransition(sIdle);
                t.hasExitTime = true;
                t.exitTime = 1f;
                t.duration = 0.08f;
            }
            EditorUtility.SetDirty(ac);

            Dictionary<EnemyType, RuntimeAnimatorController> result = new Dictionary<EnemyType, RuntimeAnimatorController> { { EnemyType.Human, ac } };
            foreach (EnemyType type in (EnemyType[])Enum.GetValues(typeof(EnemyType)))
            {
                if (type == EnemyType.Human || !EnemyAppearance.IsRegularType(type)) continue;
                string path = AnimDir + "/" + type + ".overrideController";
                AssetDatabase.DeleteAsset(path);
                AnimatorOverrideController oc = new AnimatorOverrideController(ac) { name = type.ToString() };
                AnimationClip[] own = clips[type];
                for (int i = 0; i < human.Length; i++) oc[human[i]] = own[i];
                AssetDatabase.CreateAsset(oc, path);
                result[type] = oc;
            }
            return result;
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

        static void AnyState(AnimatorStateMachine sm, AnimatorState s, string param, bool toSelf, float duration)
        {
            AnimatorStateTransition t = sm.AddAnyStateTransition(s);
            t.AddCondition(AnimatorConditionMode.If, 0f, param);
            t.hasExitTime = false;
            t.duration = duration;
            t.canTransitionToSelf = toSelf;
        }

        // ---------------------------------------------------------------- 4. rigged enemy prefab
        static GameObject Child(string name, Transform parent)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go;
        }

        /// <summary>The Visual card under root: billboard, sorting group, Animator, and the EnemyRig with every bone and part
        /// slot of the look's type and size class, dressed.</summary>
        static EnemyRig BuildRig(GameObject root, EnemyAppearance look, EnemyPartLibrary lib, RuntimeAnimatorController controller, out Animator animator)
        {
            GameObject visual = Child("Visual", root.transform);
            visual.AddComponent<CharacterBillboard>();
            visual.AddComponent<SortingGroup>();
            animator = visual.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            EnemyRig rig = visual.AddComponent<EnemyRig>();
            rig.library = lib.crewParts;
            rig.enemyLibrary = lib;

            Dictionary<string, Transform> bones = new Dictionary<string, Transform> { { "Visual", visual.transform } };
            foreach (string[] b in EnemyLook.BonesFor(look))
            {
                Transform t = Child(b[0], bones[b[1]]).transform;
                bones[b[0]] = t;
                rig.bones.Add(new CharacterRig.NamedBone { name = b[0], bone = t });
            }
            List<KeyValuePair<string, string>> slots = new List<KeyValuePair<string, string>>();
            foreach (CharacterLook.SlotDef s in CharacterLook.Slots) slots.Add(new KeyValuePair<string, string>(s.slot, s.bone));
            foreach (EnemyLook.ExtraSlot s in EnemyLook.ExtraSlotsFor(look)) slots.Add(new KeyValuePair<string, string>(s.slot, s.bone));
            foreach (KeyValuePair<string, string> s in slots)
            {
                GameObject part = Child(s.Key == s.Value ? s.Key + "_Sprite" : s.Key, bones[s.Value]);
                if (s.Key == "Weapon" || s.Key == "Item") part.transform.localPosition = new Vector3(0.005f, -0.065f, 0f);
                SpriteRenderer r = part.AddComponent<SpriteRenderer>();
                rig.parts.Add(new CharacterRig.NamedPart { slot = s.Key, renderer = r });
            }
            rig.ApplyLook(look);
            return rig;
        }

        public static GameObject BuildEnemyPrefab(int index, EnemyAppearance look, EnemyPartLibrary lib, RuntimeAnimatorController controller)
        {
            EnemyStats stats = EnemyStats.For(look);
            GameObject root = new GameObject("Enemy" + index);
            CharacterController cc = root.AddComponent<CharacterController>();
            float height = look.type == EnemyType.Alien ? 2.5f : look.type == EnemyType.Demon ? 2.3f : look.type == EnemyType.TentacleBeast ? 1.8f
                : look.type == EnemyType.GiantWorm ? 1.9f : look.type == EnemyType.Robot ? 2.2f : 2f;
            float radius = look.type == EnemyType.TentacleBeast ? 0.5f : look.type == EnemyType.GiantWorm ? 0.45f : look.type == EnemyType.Demon ? 0.38f
                : look.type == EnemyType.Robot ? (look.robotFrame == RobotFrame.Heavy ? 0.4f : 0.34f) : 0.3f;
            cc.center = new Vector3(0f, height / 2f, 0f);
            cc.height = height;
            cc.radius = radius;
            cc.stepOffset = 0.3f;
            cc.minMoveDistance = 0f;
            Health health = root.AddComponent<Health>();
            health.team = Team.Enemy;
            health.Init(stats.maxHealth);

            GameObject shadow = Child("Shadow", root.transform);
            shadow.transform.localPosition = new Vector3(0f, 0.01f, 0f);
            shadow.transform.localRotation = Quaternion.Euler(90f, 45f, 0f);
            SpriteRenderer sr = shadow.AddComponent<SpriteRenderer>();
            bool wide = look.type == EnemyType.TentacleBeast || look.type == EnemyType.Demon || look.type == EnemyType.GiantWorm || (look.type == EnemyType.Robot && look.robotFrame == RobotFrame.Heavy);
            sr.sprite = lib.Get(wide ? "enemy_shadow" : "shadow");
            sr.sortingOrder = -10;

            Animator animator;
            EnemyRig rig = BuildRig(root, look, lib, controller, out animator);

            EnemyController ec = root.AddComponent<EnemyController>();
            ec.rig = rig;
            ec.animator = animator;
            ec.health = health;
            ec.enemyType = look.type;
            ec.stats = stats;
            ec.mode = EnemyController.ControlMode.AI;

            // Pipeline rule: an enemy never carries the crew's player script.
            foreach (CrewMemberInput crew in root.GetComponentsInChildren<CrewMemberInput>(true)) UnityEngine.Object.DestroyImmediate(crew);

            string path = PrefabDir + "/Enemy" + index + ".prefab";
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            UnityEngine.Object.DestroyImmediate(root);
            return prefab;
        }

        // ---------------------------------------------------------------- 5. game hookup (night events)
        public const string PrefabSetPath = "Assets/Resources/" + EnemyPrefabSet.ResourcePath + ".asset";

        /// <summary>Registers the prefabs for the runtime-built game: the prototype Enemy spawns them as its body. The bosses
        /// go in in BossKind order (EnemyPrefabSet.BossPrefab).</summary>
        static void BuildPrefabSet(List<GameObject> p, List<GameObject> bosses)
        {
            EnsureFolder("Assets/Resources");
            EnemyPrefabSet set = AssetDatabase.LoadAssetAtPath<EnemyPrefabSet>(PrefabSetPath);
            if (set == null)
            {
                set = ScriptableObject.CreateInstance<EnemyPrefabSet>();
                AssetDatabase.CreateAsset(set, PrefabSetPath);
            }
            set.mob = new[] { p[0] };            // Looter body; every mob member gets a random NPC look
            set.rivals = new[] { p[1], p[2] };   // Raider, Secret Agent
            set.zombies = new[] { p[3], p[4], p[5] };
            set.aliens = new[] { p[6], p[7], p[8] };
            set.demons = new[] { p[9], p[10], p[11] };
            set.beasts = new[] { p[12], p[13], p[14] };
            set.worms = new[] { p[15], p[16], p[17] };   // Sandmaw, Lamprey, Gnasher
            set.robots = new[] { p[18], p[19], p[20] };  // Trooper, Enforcer, Stalker
            set.bosses = bosses.ToArray();               // TentacleBeast, Worm, Werewolf, Bigfoot, Lizard
            EditorUtility.SetDirty(set);
        }

        // ---------------------------------------------------------------- 6. human-review scene
        /// <summary>Rows in the review grid: one per regular enemy type (the bosses have their own row behind the grid).</summary>
        public static int ReviewRows { get { return EnemyAppearance.RegularTypeCount; } }

        /// <summary>Grid position of enemy i (0-based): one row per type (top row = Human), variants side by side; the grid
        /// is centred on the origin.</summary>
        public static Vector3 GridPosition(int i)
        {
            Vector3 right = Quaternion.Euler(0f, 45f, 0f) * Vector3.right;
            Vector3 fwd = Quaternion.Euler(0f, 45f, 0f) * Vector3.forward;
            int row = i / 3, col = i % 3;
            return right * ((col - 1) * 2.3f) + fwd * (((ReviewRows - 1) / 2f - row) * 2.6f);
        }

        static Material Mat(string name, Color c)
        {
            string path = ArtDir + "/" + name + ".mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Lit");
                m = new Material(sh != null ? sh : Shader.Find("Standard"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.color = c;
            return m;
        }

        static void BuildReviewScene(List<GameObject> prefabs, List<GameObject> bosses)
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
            cam.orthographicSize = 11.5f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.04f, 0.035f);
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 120f;
            camGo.transform.rotation = Quaternion.Euler(40f, 45f, 0f);
            camGo.transform.position = Vector3.up * 0.9f - camGo.transform.forward * 30f;

            GameObject plane = GameObject.CreatePrimitive(PrimitiveType.Plane);
            plane.name = "Ground";
            plane.transform.localScale = new Vector3(6f, 1f, 6f);
            plane.GetComponent<MeshRenderer>().sharedMaterial = Mat("ReviewGround", new Color(0.2f, 0.17f, 0.14f));

            // Row plinths: a darker strip under each enemy type's row so types read as groups.
            Material strip = Mat("ReviewRow", new Color(0.13f, 0.11f, 0.09f));
            for (int r = 0; r < ReviewRows; r++)
            {
                GameObject row = GameObject.CreatePrimitive(PrimitiveType.Cube);
                row.name = "Row - " + (EnemyType)r;
                UnityEngine.Object.DestroyImmediate(row.GetComponent<Collider>());
                row.transform.position = GridPosition(r * 3 + 1) + Vector3.up * 0.005f;
                row.transform.rotation = Quaternion.Euler(0f, 45f, 0f);
                row.transform.localScale = new Vector3(7f, 0.01f, 1.9f);
                row.GetComponent<MeshRenderer>().sharedMaterial = strip;
            }

            EnemyReviewDirector director = new GameObject("Enemy Review Director").AddComponent<EnemyReviewDirector>();
            director.reviewCamera = cam;
            for (int i = 0; i < prefabs.Count; i++)
            {
                GameObject e = (GameObject)PrefabUtility.InstantiatePrefab(prefabs[i]);
                e.transform.position = GridPosition(i);
                EnemyController ec = e.GetComponent<EnemyController>();
                ec.mode = EnemyController.ControlMode.Hold;
                ec.despawnDelay = 0f; // review corpses stay down until R resets them
                director.enemies.Add(ec);
            }

            AddBossRow(director, bosses, strip);

            // Crew bait for H (hunt): a generated crew member that stands still and soaks hits.
            GameObject crewPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterPipelineBuilder.PrefabDir + "/Character1.prefab");
            if (crewPrefab != null)
            {
                Vector3 right = Quaternion.Euler(0f, 45f, 0f) * Vector3.right;
                GameObject bait = (GameObject)PrefabUtility.InstantiatePrefab(crewPrefab);
                bait.name = "Crew Bait (Character1)";
                bait.transform.position = right * 6f;
                CrewMemberInput ci = bait.GetComponent<CrewMemberInput>();
                ci.inputMode = CrewMemberInput.InputMode.None;
                director.bait = bait.GetComponent<Health>();
            }

            EditorSceneManager.SaveScene(scene, ScenePath);
        }
    }
}
