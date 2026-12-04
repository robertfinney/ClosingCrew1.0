using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ClosingCrew.EditorTools
{
    /// <summary>
    /// Renders review captures of the Enemy Generator Pipeline output with Unity's own renderer: the 21-enemy lineup
    /// (types in rows, variants side by side), an animation contact sheet per enemy type (5 clips x 5 frames), every
    /// enemy in all 8 directions, the lineup at gameplay zoom, and the boss size class (LEV-61): the five bosses beside a
    /// crew member (BossLineup.png), each boss's attack, heavy charge, heavy attack and stun (Boss_&lt;Kind&gt;_States.png) and
    /// each boss charging at two crew members over its ground telegraph at gameplay zoom (Boss_GameplayZoom_Ortho12.png).
    /// Output: Documentation/Pipelines/Enemy/Captures.
    /// Batch: Unity.exe -batchmode -projectPath trunk -executeMethod ClosingCrew.EditorTools.EnemyPipelineCapture.CaptureAllBatch
    /// </summary>
    public static partial class EnemyPipelineCapture
    {
        static string OutDir { get { return Path.GetFullPath(Path.Combine(Application.dataPath, "../../Documentation/Pipelines/Enemy/Captures")); } }

        [MenuItem("Closing Crew/Enemy Pipeline/Capture Review Images", false, 61)]
        public static void CaptureAll()
        {
            Directory.CreateDirectory(OutDir);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            WarmUp();
            Lineup("EnemyLineup.png", 200f, 1800, 700 * Rows, new Color(0.11f, 0.09f, 0.07f));
            for (int t = 0; t < Rows; t++) Sheet((EnemyType)t);
            Directions();
            RobotThrustDirections();
            GameplayZoom();
            BossLineup();
            foreach (BossKind k in (BossKind[])System.Enum.GetValues(typeof(BossKind))) BossStates(k);
            BossGameplayZoom(); // LEV-71 D11
            Debug.Log("[EnemyPipeline] Captures written to " + OutDir);
        }

        public static void CaptureAllBatch()
        {
            try { CaptureAll(); EditorApplication.Exit(0); }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        static Camera MakeCamera(float orthoSize, Color bg)
        {
            Camera cam = new GameObject("Capture Camera").AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = orthoSize;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = bg;
            cam.transform.rotation = Quaternion.Euler(40f, 45f, 0f);
            cam.transform.position = -cam.transform.forward * 40f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 200f;
            return cam;
        }

        static void Save(Camera cam, int w, int h, string file)
        {
            RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(OutDir, file), tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
        }

        /// <summary>Regular enemy types (lineup rows) and generated prefabs (3 variants per type).</summary>
        static int Rows { get { return EnemyAppearance.RegularTypeCount; } }
        static int Count { get { return Rows * 3; } }

        public static GameObject LoadPrefab(int i) { return AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPipelineBuilder.PrefabDir + "/Enemy" + i + ".prefab"); }

        static GameObject Place(GameObject prefab, Camera cam, float x, float y)
        {
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.transform.position = cam.transform.right * x + cam.transform.up * y;
            EnemyRig rig = go.GetComponentInChildren<EnemyRig>();
            rig.GetComponent<CharacterBillboard>().Apply(cam);
            rig.GetComponent<Animator>().enabled = false;
            rig.ApplyLook(rig.look);
            return go;
        }

        static void SetDirection(EnemyRig rig, CharacterDirection d)
        {
            rig.Facing = d == CharacterDirection.Left || d == CharacterDirection.UpLeft || d == CharacterDirection.DownLeft ? -1 : 1;
            rig.Direction = d;
        }

        static void WarmUp()
        {
            Camera cam = MakeCamera(4f, Color.black);
            List<GameObject> made = new List<GameObject>();
            for (int i = 1; i <= Count; i++) made.Add(Place(LoadPrefab(i), cam, ((i - 1) % 7 - 3) * 1.5f, -2f));
            foreach (BossKind k in (BossKind[])System.Enum.GetValues(typeof(BossKind))) made.Add(Place(LoadBoss(k), cam, ((int)k - 2) * 3f, -3f));
            RenderTexture rt = new RenderTexture(256, 256, 24);
            cam.targetTexture = rt;
            for (int k = 0; k < 3; k++) cam.Render();
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            foreach (GameObject g in made) Object.DestroyImmediate(g);
            Object.DestroyImmediate(cam.gameObject);
        }

        /// <summary>7 rows (Human, Zombie, Alien, Demon, Tentacle Beast, Giant Worm, Synthetic Robot) x 3 variants, in the idle pose.</summary>
        static void Lineup(string file, float ppu, int w, int h, Color bg)
        {
            Camera cam = MakeCamera(h / 2f / ppu, bg);
            List<GameObject> made = new List<GameObject>();
            float rowH = h / ppu / Rows;
            AnimationClip[] idle = IdleClips();
            for (int i = 0; i < Count; i++)
            {
                int row = i / 3, col = i % 3;
                GameObject go = Place(LoadPrefab(i + 1), cam, (col - 1) * 2.4f, h / 2f / ppu - (row + 1) * rowH + 0.2f);
                EnemyRig rig = go.GetComponentInChildren<EnemyRig>();
                idle[row].SampleAnimation(rig.gameObject, 0f);
                rig.DampLimbSwing(EnemyController.LimbSwingFor((EnemyType)row, EnemyController.EnemyState.Idle, rig.Direction)); // as in game
                rig.DampChain(EnemyController.ChainSwingFor((EnemyType)row, EnemyController.EnemyState.Idle, rig.Direction));
                made.Add(go);
            }
            Save(cam, w, h, file);
            foreach (GameObject g in made) Object.DestroyImmediate(g);
            Object.DestroyImmediate(cam.gameObject);
        }

        static AnimationClip[] IdleClips()
        {
            AnimationClip[] idle = new AnimationClip[Rows];
            for (int t = 0; t < Rows; t++) idle[t] = ClipFor((EnemyType)t, "Idle");
            return idle;
        }

        /// <summary>The clip a type plays for a base state (its override controller's clip).</summary>
        public static AnimationClip ClipFor(EnemyType t, string state)
        {
            return AssetDatabase.LoadAssetAtPath<AnimationClip>(EnemyPipelineBuilder.AnimDir + "/" + EnemyPipelineBuilder.ClipName(t, state) + ".anim");
        }

        /// <summary>One sheet per type: rows = Idle, Walk, Attack, Dodge, Death; 5 sampled frames each (first variant of
        /// the type; walk shown facing right so the stride reads).</summary>
        static void Sheet(EnemyType type)
        {
            const float ppu = 160f, cellW = 520f, cellH = 500f; // wide enough for the death pose (eval D9)
            string[] states = EnemyPipelineBuilder.States;
            int cols = 5, rows = states.Length;
            int w = (int)(cols * cellW), h = (int)(rows * cellH);
            Camera cam = MakeCamera(h / 2f / ppu, new Color(0.11f, 0.09f, 0.07f));
            GameObject prefab = LoadPrefab((int)type * 3 + 1);
            List<GameObject> made = new List<GameObject>();
            for (int r = 0; r < rows; r++)
            {
                AnimationClip clip = ClipFor(type, states[r]);
                for (int c = 0; c < cols; c++)
                {
                    float x = (c - (cols - 1) / 2f) * cellW / ppu;
                    float y = h / 2f / ppu - (r + 1) * cellH / ppu + 0.35f;
                    GameObject go = Place(prefab, cam, x, y);
                    go.transform.Find("Shadow").gameObject.SetActive(false);
                    EnemyRig rig = go.GetComponentInChildren<EnemyRig>();
                    SetDirection(rig, states[r] == "Idle" || states[r] == "Death" ? CharacterDirection.Down : CharacterDirection.Right);
                    if (states[r] == "Death" && type == EnemyType.Robot)
                    {
                        ClipFor(type, "Idle").SampleAnimation(rig.gameObject, 0f); // the standing foot line, as measured in game
                        rig.MeasureFootLine();
                    }
                    clip.SampleAnimation(rig.gameObject, clip.length * c / (cols - 1f) * (clip.isLooping ? 0.999f : 1f));
                    EnemyController.EnemyState st = (EnemyController.EnemyState)System.Enum.Parse(typeof(EnemyController.EnemyState), states[r] == "Death" ? "Dead" : states[r]);
                    rig.DampLimbSwing(EnemyController.LimbSwingFor(type, st, rig.Direction)); // as EnemyController does in game
                    rig.DampChain(EnemyController.ChainSwingFor(type, st, rig.Direction));
                    if (st == EnemyController.EnemyState.Attack) rig.MirrorThrust(); // robots thrust with the blade arm (LEV-54)
                    if (states[r] == "Death") rig.Part("Backlight").gameObject.SetActive(false); // as EnemyController does on death
                    if (st == EnemyController.EnemyState.Dead) rig.RestOnGround(0f); // a dead robot rests on the ground line (LEV-56)
                    made.Add(go);
                }
            }
            Save(cam, w, h, "AnimationSheet_" + type + ".png");
            foreach (GameObject g in made) Object.DestroyImmediate(g);
            Object.DestroyImmediate(cam.gameObject);
        }

        /// <summary>All 21 enemies in all 8 directions (mid-stride): face, side profile and back of head.</summary>
        static void Directions()
        {
            const float ppu = 110f, cellW = 230f, cellH = 330f;
            CharacterDirection[] dirs =
            {
                CharacterDirection.Down, CharacterDirection.DownRight, CharacterDirection.Right, CharacterDirection.UpRight,
                CharacterDirection.Up, CharacterDirection.UpLeft, CharacterDirection.Left, CharacterDirection.DownLeft,
            };
            int cols = dirs.Length, rows = Count;
            int w = (int)(cols * cellW), h = (int)(rows * cellH);
            Camera cam = MakeCamera(h / 2f / ppu, new Color(0.11f, 0.09f, 0.07f));
            List<GameObject> made = new List<GameObject>();
            for (int r = 0; r < rows; r++)
            {
                GameObject prefab = LoadPrefab(r + 1);
                EnemyType type = prefab.GetComponent<EnemyController>().enemyType;
                AnimationClip walk = ClipFor(type, "Walk");
                for (int c = 0; c < cols; c++)
                {
                    float x = (c - (cols - 1) / 2f) * cellW / ppu;
                    float y = h / 2f / ppu - (r + 1) * cellH / ppu + 0.2f;
                    GameObject go = Place(prefab, cam, x, y);
                    go.transform.Find("Shadow").gameObject.SetActive(false);
                    EnemyRig rig = go.GetComponentInChildren<EnemyRig>();
                    SetDirection(rig, dirs[c]);
                    walk.SampleAnimation(rig.gameObject, walk.length * 0.25f);
                    if (type != EnemyType.TentacleBeast && type != EnemyType.GiantWorm) rig.DampLimbSwing(CharacterLook.WalkSwingFor(dirs[c]));
                    rig.DampChain(EnemyController.ChainSwingFor(type, EnemyController.EnemyState.Walk, dirs[c]));
                    made.Add(go);
                }
            }
            Save(cam, w, h, "Directions_AllEnemies.png");
            foreach (GameObject g in made) Object.DestroyImmediate(g);
            Object.DestroyImmediate(cam.gameObject);
        }

        /// <summary>The three robots (rows: Trooper, Enforcer, Stalker) in all 8 directions at the Attack clip's hit frame
        /// (EnemyStats.hitDelay): the thrust is made by the arm that carries the Stalker's blade (LEV-54).</summary>
        static void RobotThrustDirections()
        {
            const float ppu = 110f, cellW = 260f, cellH = 330f;
            CharacterDirection[] dirs = (CharacterDirection[])System.Enum.GetValues(typeof(CharacterDirection));
            AnimationClip attack = ClipFor(EnemyType.Robot, "Attack");
            float hit = EnemyStats.For(EnemyType.Robot).hitDelay;
            int cols = dirs.Length, rows = 3, first = (int)EnemyType.Robot * 3 + 1;
            int w = (int)(cols * cellW), h = (int)(rows * cellH);
            Camera cam = MakeCamera(h / 2f / ppu, new Color(0.11f, 0.09f, 0.07f));
            List<GameObject> made = new List<GameObject>();
            for (int r = 0; r < rows; r++)
            {
                GameObject prefab = LoadPrefab(first + r);
                for (int c = 0; c < cols; c++)
                {
                    float x = (c - (cols - 1) / 2f) * cellW / ppu;
                    float y = h / 2f / ppu - (r + 1) * cellH / ppu + 0.2f;
                    GameObject go = Place(prefab, cam, x, y);
                    go.transform.Find("Shadow").gameObject.SetActive(false);
                    EnemyRig rig = go.GetComponentInChildren<EnemyRig>();
                    SetDirection(rig, dirs[c]);
                    attack.SampleAnimation(rig.gameObject, hit);
                    rig.MirrorThrust(); // as EnemyController does in game
                    made.Add(go);
                }
            }
            Save(cam, w, h, "AttackDirections_Robots.png");
            foreach (GameObject g in made) Object.DestroyImmediate(g);
            Object.DestroyImmediate(cam.gameObject);
        }

        /// <summary>All 21 enemies and a crew member at the prototype's in-game zoom (orthographic size 12) on the game's
        /// real outdoor ground colour (StoreBuilder), where event enemies arrive (eval D1).</summary>
        static void GameplayZoom()
        {
            Camera cam = MakeCamera(12f, new Color(0.12f, 0.13f, 0.12f));
            List<GameObject> made = new List<GameObject>();
            GameObject crew = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterPipelineBuilder.PrefabDir + "/Character1.prefab");
            if (crew != null)
            {
                GameObject c = (GameObject)PrefabUtility.InstantiatePrefab(crew);
                c.transform.position = cam.transform.right * -20.5f + cam.transform.up * -1f;
                c.GetComponentInChildren<CharacterBillboard>().Apply(cam);
                made.Add(c);
            }
            for (int i = 0; i < Count; i++) made.Add(Place(LoadPrefab(i + 1), cam, -18.5f + i * 1.85f, -1f));
            Save(cam, 1920, 1080, "GameplayZoom_Ortho12.png");
            foreach (GameObject g in made) Object.DestroyImmediate(g);
            Object.DestroyImmediate(cam.gameObject);
        }
    }
}
