using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace ClosingCrew.EditorTools
{
    /// <summary>
    /// Renders review captures of the Character Generator Pipeline output with Unity's own renderer:
    /// the five-character lineup, an animation contact sheet per body type (8 clips x 5 sampled frames)
    /// and the CharacterEditor UI. Output: Documentation/Pipelines/Captures (repo root).
    /// Batch: Unity.exe -batchmode -projectPath trunk -executeMethod ClosingCrew.EditorTools.CharacterPipelineCapture.CaptureAllBatch
    /// </summary>
    public static class CharacterPipelineCapture
    {
        static readonly string[] Clips = { "Idle", "Walk", "Attack", "Dodge", "Action", "Pickup", "UseItem", "Push", "PushIdle", "Downed" };
        static string OutDir { get { return Path.GetFullPath(Path.Combine(Application.dataPath, "../../Documentation/Pipelines/Captures")); } }

        [MenuItem("Closing Crew/Character Pipeline/Capture Review Images", false, 41)]
        public static void CaptureAll()
        {
            Directory.CreateDirectory(OutDir);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            WarmUp();
            Sheet(1);
            Sheet(2);
            Directions();
            Lineup();
            GameplayZoom();
            EditorShots();
            Debug.Log("[CharacterPipeline] Captures written to " + OutDir);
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
            RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            rt.antiAliasing = 4;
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

        static GameObject Place(GameObject prefab, Camera cam, float x, float y)
        {
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.transform.position = cam.transform.right * x + cam.transform.up * y;
            CharacterRig rig = go.GetComponentInChildren<CharacterRig>();
            rig.GetComponent<CharacterBillboard>().Apply(cam); // the in-game upright, depth-biased card
            rig.ApplyAppearance(rig.appearance);
            return go;
        }

        /// <summary>
        /// The first Camera.Render() after a fresh scene can run before sprite textures and shader state are
        /// ready, drawing every sprite black. Render each character a few times and throw the results away.
        /// </summary>
        static void WarmUp()
        {
            Camera cam = MakeCamera(3f, Color.black);
            List<GameObject> made = new List<GameObject>();
            for (int i = 1; i <= 5; i++) made.Add(Place(LoadPrefab(i), cam, (i - 3) * 1.45f, -1.5f));
            RenderTexture rt = new RenderTexture(256, 256, 24);
            cam.targetTexture = rt;
            for (int k = 0; k < 3; k++) cam.Render();
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            foreach (GameObject g in made) Object.DestroyImmediate(g);
            Object.DestroyImmediate(cam.gameObject);
        }

        static GameObject LoadPrefab(int i) { return AssetDatabase.LoadAssetAtPath<GameObject>(CharacterPipelineBuilder.PrefabDir + "/Character" + i + ".prefab"); }

        static void Lineup()
        {
            const float ppu = 300f;
            Camera cam = MakeCamera(1100f / 2f / ppu, new Color(0.11f, 0.09f, 0.07f));
            List<GameObject> made = new List<GameObject>();
            for (int i = 1; i <= 5; i++)
            {
                GameObject go = Place(LoadPrefab(i), cam, (i - 3) * 1.45f, -1.55f);
                go.GetComponentInChildren<Animator>().enabled = false;
                made.Add(go);
            }
            Save(cam, 2400, 1100, "CharacterLineup.png");
            foreach (GameObject g in made) Object.DestroyImmediate(g);
            Object.DestroyImmediate(cam.gameObject);
        }

        /// <summary>The five crew at the prototype's in-game camera zoom (orthographic size 12, 1080p) so art
        /// readability is judged at the scale players see (eval D1).</summary>
        static void GameplayZoom()
        {
            Camera cam = MakeCamera(12f, new Color(0.2f, 0.17f, 0.14f));
            List<GameObject> made = new List<GameObject>();
            for (int i = 1; i <= 5; i++)
            {
                GameObject go = Place(LoadPrefab(i), cam, (i - 3) * 1.6f, -1f);
                go.GetComponentInChildren<Animator>().enabled = false;
                made.Add(go);
            }
            Save(cam, 1920, 1080, "GameplayZoom_Ortho12.png");
            foreach (GameObject g in made) Object.DestroyImmediate(g);
            Object.DestroyImmediate(cam.gameObject);
        }

        static void Sheet(int index)
        {
            const float ppu = 200f, cellW = 380f, cellH = 480f;
            int cols = 5, rows = Clips.Length;
            int w = (int)(cols * cellW), h = (int)(rows * cellH);
            Camera cam = MakeCamera(h / 2f / ppu, new Color(0.11f, 0.09f, 0.07f));
            GameObject prefab = LoadPrefab(index);
            CharacterPartLibrary lib = prefab.GetComponentInChildren<CharacterRig>().library;
            List<GameObject> made = new List<GameObject>();
            for (int r = 0; r < rows; r++)
            {
                AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(CharacterPipelineBuilder.AnimDir + "/" + Clips[r] + ".anim");
                for (int c = 0; c < cols; c++)
                {
                    float x = (c - (cols - 1) / 2f) * cellW / ppu;
                    float y = h / 2f / ppu - (r + 1) * cellH / ppu + 0.25f;
                    GameObject go = Place(prefab, cam, x, y);
                    go.transform.Find("Shadow").gameObject.SetActive(false);
                    CharacterRig rig = go.GetComponentInChildren<CharacterRig>();
                    rig.GetComponent<Animator>().enabled = false;
                    if (Clips[r] == "Attack") rig.SetGear("Weapon", lib.Get("weapon_fireaxe"), -30f);
                    if (Clips[r] == "UseItem") rig.SetGear("Item", lib.Get("item_energydrink"));
                    clip.SampleAnimation(rig.gameObject, clip.length * c / (cols - 1f) * (clip.isLooping ? 0.999f : 1f));
                    made.Add(go);
                }
            }
            Save(cam, w, h, "AnimationSheet_Character" + index + ".png");
            foreach (GameObject g in made) Object.DestroyImmediate(g);
            Object.DestroyImmediate(cam.gameObject);
        }

        /// <summary>Every crew member in all 8 facing directions (walk pose, two frames per direction): face, side
        /// profile and back of head, with the near arm/leg in front of the body and the far ones behind it.</summary>
        static void Directions()
        {
            const float ppu = 160f, cellW = 260f, cellH = 400f;
            CharacterDirection[] dirs =
            {
                CharacterDirection.Down, CharacterDirection.DownRight, CharacterDirection.Right, CharacterDirection.UpRight,
                CharacterDirection.Up, CharacterDirection.UpLeft, CharacterDirection.Left, CharacterDirection.DownLeft,
            };
            int cols = dirs.Length * 2, rows = 5;
            int w = (int)(cols * cellW), h = (int)(rows * cellH);
            Camera cam = MakeCamera(h / 2f / ppu, new Color(0.11f, 0.09f, 0.07f));
            AnimationClip walk = AssetDatabase.LoadAssetAtPath<AnimationClip>(CharacterPipelineBuilder.AnimDir + "/Walk.anim");
            List<GameObject> made = new List<GameObject>();
            for (int r = 0; r < rows; r++)
            {
                GameObject prefab = LoadPrefab(r + 1);
                for (int c = 0; c < cols; c++)
                {
                    CharacterDirection d = dirs[c / 2];
                    float x = (c - (cols - 1) / 2f) * cellW / ppu;
                    float y = h / 2f / ppu - (r + 1) * cellH / ppu + 0.2f;
                    GameObject go = Place(prefab, cam, x, y);
                    go.transform.Find("Shadow").gameObject.SetActive(false);
                    CharacterRig rig = go.GetComponentInChildren<CharacterRig>();
                    rig.GetComponent<Animator>().enabled = false;
                    rig.Facing = d == CharacterDirection.Left || d == CharacterDirection.UpLeft || d == CharacterDirection.DownLeft ? -1 : 1;
                    rig.Direction = d;
                    walk.SampleAnimation(rig.gameObject, walk.length * (c % 2 == 0 ? 0f : 0.5f));
                    rig.DampLimbSwing(CharacterLook.WalkSwingFor(d)); // what CrewMemberInput applies while walking
                    made.Add(go);
                }
            }
            Save(cam, w, h, "Directions_AllCharacters.png");
            foreach (GameObject g in made) Object.DestroyImmediate(g);
            Object.DestroyImmediate(cam.gameObject);
        }

        static void EditorShots()
        {
            Camera cam = MakeCamera(5f, Color.black);
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(CharacterPipelineBuilder.EditorPrefabPath));
            Canvas canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 5f;
            CharacterEditor e = go.GetComponent<CharacterEditor>();
            e.appearance = CharacterAppearance.Presets[2];
            foreach (CharacterEditor.Category c in (CharacterEditor.Category[])System.Enum.GetValues(typeof(CharacterEditor.Category)))
            {
                e.ShowSubmenu((int)c);
                e.Refresh();
                Canvas.ForceUpdateCanvases();
                Save(cam, 1920, 1080, "CharacterEditor_" + c + ".png");
            }
            Object.DestroyImmediate(go);
            Object.DestroyImmediate(cam.gameObject);
        }
    }
}
