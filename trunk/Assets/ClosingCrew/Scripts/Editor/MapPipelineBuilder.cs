using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ClosingCrew.EditorTools
{
    /// <summary>
    /// Map Generator Pipeline (Documentation/Pipelines/Map/Map Generator Pipeline.docx).
    /// Turns the Map Generation Agent's voxel texture atlas (Tools/MapArt/generate_textures.py -> Art/Maps/Textures) and
    /// voxel models into: the atlas and lamp materials, baked prop meshes, the generated maps Map1..MapN
    /// (Prefabs/Maps, one seed each) and the MapReview scene with an isometric camera.
    /// Batch: Unity.exe -batchmode -projectPath trunk -executeMethod ClosingCrew.EditorTools.MapPipelineBuilder.BuildAllBatch -quit
    /// </summary>
    public static class MapPipelineBuilder
    {
        public const string ArtDir = "Assets/ClosingCrew/Art/Maps";
        public const string TextureDir = ArtDir + "/Textures";
        public const string AtlasPath = TextureDir + "/voxel_atlas.png";
        public const string MaterialDir = ArtDir + "/Materials";
        public const string PropDir = ArtDir + "/Props";
        public const string PrefabDir = "Assets/Prefabs/Maps";
        public const string ScenePath = "Assets/ClosingCrew/Scenes/MapReview.unity";

        /// <summary>One seed per generated map (Map1, Map2, ...); see <see cref="MapBuildSpec"/>.</summary>
        public static readonly int[] Seeds = MapBuildSpec.Seeds;

        /// <summary>The layout of each map (the seed then varies homes, bedrooms, sidings, roofs, cars and trees).</summary>
        public static readonly MapOptions[] Options = MapBuildSpec.Options;

        public const string PrefabSetPath = "Assets/Resources/" + MapPrefabSet.ResourcePath + ".asset";

        [MenuItem("Closing Crew/Map Pipeline/Build All", false, 80)]
        public static void BuildAll()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return; // eval D14
            EnsureFolder(MaterialDir); EnsureFolder(PropDir); EnsureFolder(PrefabDir); EnsureFolder(MaterialDir + "/Tints");
            Texture2D atlas = ImportAtlas();
            EditorMapAssets assets = new EditorMapAssets(atlas);
            BakeProps(assets);
            List<GameObject> prefabs = new List<GameObject>();
            for (int i = 0; i < Seeds.Length; i++)
            {
                GameObject map = MapGenerator.Generate(i + 1, Seeds[i], assets, Options[i]);
                MapInfo info = map.GetComponent<MapInfo>();
                Debug.Log("[MapPipeline] " + info.Summary + ", neighbourhood " + (info.neighborhoodSide > 0 ? "east" : "west"));
                prefabs.Add(SavePrefab(map, PrefabDir + "/Map" + (i + 1) + ".prefab"));
            }
            BuildPrefabSet(prefabs);
            BuildReviewScene(prefabs);
            AssetDatabase.SaveAssets();
            Debug.Log("[MapPipeline] Built " + prefabs.Count + " maps in " + PrefabDir + " and " + ScenePath);
        }

        public static void BuildAllBatch()
        {
            try { BuildAll(); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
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

        // ---------------------------------------------------------------- 1. atlas + materials
        static Texture2D ImportAtlas()
        {
            AssetDatabase.Refresh();
            TextureImporter ti = AssetImporter.GetAtPath(AtlasPath) as TextureImporter;
            if (ti == null) throw new FileNotFoundException("Run Tools/MapArt/generate_textures.py first", AtlasPath);
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = true;
            ti.alphaSource = TextureImporterAlphaSource.None;
            ti.mipmapEnabled = true;
            ti.filterMode = FilterMode.Trilinear;
            ti.anisoLevel = 4;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.maxTextureSize = 4096; // the atlas is 2304 px since the Style Guide pipeline (LEV-12)
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(AtlasPath);
        }

        static Shader LitShader
        {
            get
            {
                Shader s = Shader.Find("Universal Render Pipeline/Lit");
                return s != null ? s : Shader.Find("Standard");
            }
        }

        static Material MaterialAsset(string path, Texture2D atlas, Color tint, Color emission)
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(LitShader);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = LitShader;
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", atlas);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", atlas);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint);
            if (m.HasProperty("_Color")) m.SetColor("_Color", tint);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.05f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            if (emission.maxColorComponent > 0f)
            {
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                if (m.HasProperty("_EmissionMap")) m.SetTexture("_EmissionMap", atlas);
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", emission);
            }
            else m.DisableKeyword("_EMISSION");
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>An unlit atlas material (lit lamp heads glow at full brightness in every renderer), multiplied by an
        /// HDR colour so it can rise above the bloom threshold.</summary>
        static Material UnlitAsset(string path, Texture2D atlas, Color color)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (sh == null) sh = Shader.Find("Unlit/Texture");
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            m.shader = sh;
            m.shaderKeywords = new string[0];
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", atlas);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", atlas);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Lit lamp heads (Juice2 A9): sodium #FFAD5C x 2.4. White topped out at 1.0, under the bloom threshold,
        /// so the heads read as grey slabs; at 2.4 the lens and the lit cap glow.</summary>
        public static readonly Color LampOnColor = new Color(2.4f, 1.7f, 0.9f);

        /// <summary>Editor-side map assets: materials and baked prop meshes saved under Art/Maps.</summary>
        public class EditorMapAssets : IMapAssets
        {
            readonly Texture2D atlas;
            readonly Dictionary<string, Mesh> props = new Dictionary<string, Mesh>();
            readonly Dictionary<Color, Material> tints = new Dictionary<Color, Material>();

            public EditorMapAssets(Texture2D atlasTexture)
            {
                atlas = atlasTexture;
                Atlas = MaterialAsset(MaterialDir + "/VoxelAtlas.mat", atlas, Color.white, Color.black);
                LampOff = MaterialAsset(MaterialDir + "/LampOff.mat", atlas, new Color(0.55f, 0.5f, 0.42f), Color.black);
                LampOn = UnlitAsset(MaterialDir + "/LampOn.mat", atlas, LampOnColor); // unlit: no emission shader variant to go missing (map eval D12)
                Font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }

            public Material Atlas { get; private set; }
            public Material LampOff { get; private set; }
            public Material LampOn { get; private set; }
            public Font Font { get; private set; }

            public Mesh Prop(string name)
            {
                Mesh m;
                if (props.TryGetValue(name, out m) && m != null) return m;
                m = AssetDatabase.LoadAssetAtPath<Mesh>(PropDir + "/" + name + ".asset");
                if (m == null) m = Bake(name);
                props[name] = m;
                return m;
            }

            public Mesh Bake(string name)
            {
                string path = PropDir + "/" + name + ".asset";
                Mesh fresh = MapProps.Model(name).ToMesh(name);
                Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (existing != null)
                {
                    EditorUtility.CopySerialized(fresh, existing);
                    existing.name = name;
                    UnityEngine.Object.DestroyImmediate(fresh);
                    props[name] = existing;
                    return existing;
                }
                AssetDatabase.CreateAsset(fresh, path);
                props[name] = fresh;
                return fresh;
            }

            public Material Tinted(Color c)
            {
                Material m;
                if (tints.TryGetValue(c, out m) && m != null) return m;
                m = MaterialAsset(MaterialDir + "/Tints/Atlas_" + ColorUtility.ToHtmlStringRGB(c) + ".mat", atlas, c, Color.black);
                tints[c] = m;
                return m;
            }
        }

        static void BakeProps(EditorMapAssets assets)
        {
            foreach (string name in MapProps.Names) assets.Bake(name);
        }

        // ---------------------------------------------------------------- 2. prefab
        /// <summary>
        /// Saves the generated map. An existing prefab is loaded and made to match the generated hierarchy in place
        /// (<see cref="HierarchySync"/>: objects matched by name and sibling order, components by type), so a rebuild keeps
        /// every fileID and a rebuild with no changes leaves the file as it was (N4, LEV-46). The generator owns the whole
        /// prefab: objects and components it no longer makes are removed.
        /// </summary>
        static GameObject SavePrefab(GameObject map, string path)
        {
            try
            {
                // Chunk meshes are generated from voxel data on load; never save them.
                ClearChunks(map);
                if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) return PrefabUtility.SaveAsPrefabAsset(map, path);
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    ClearChunks(root);
                    HierarchySync.Sync(map, root);
                    ClearChunks(root);
                    return PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            finally { UnityEngine.Object.DestroyImmediate(map); }
        }

        static void ClearChunks(GameObject root)
        {
            foreach (VoxelVolume v in root.GetComponentsInChildren<VoxelVolume>(true)) v.ClearChunks();
        }

        /// <summary>Registers the maps for the runtime-built game (Resources/MapPrefabSet): every work day is played on one.</summary>
        static void BuildPrefabSet(List<GameObject> prefabs)
        {
            EnsureFolder("Assets/Resources");
            string path = PrefabSetPath;
            MapPrefabSet set = AssetDatabase.LoadAssetAtPath<MapPrefabSet>(path);
            if (set == null)
            {
                set = ScriptableObject.CreateInstance<MapPrefabSet>();
                AssetDatabase.CreateAsset(set, path);
            }
            set.maps = prefabs.ToArray();
            set.atlas = AssetDatabase.LoadAssetAtPath<Material>(MaterialDir + "/VoxelAtlas.mat");
            EditorUtility.SetDirty(set);
        }

        // ---------------------------------------------------------------- 3. review scene
        /// <summary>
        /// The scene's root objects, matched by name so a rebuild reuses them (and their fileIDs) instead of starting from
        /// an empty scene (N4, as in ItemPipelineBuilder). Take() hands out an existing root or a new one; Finish() deletes
        /// the roots nobody took and puts the rest in build order.
        /// </summary>
        class SceneRoots
        {
            readonly Dictionary<string, GameObject> existing = new Dictionary<string, GameObject>();
            readonly List<GameObject> order = new List<GameObject>();

            public SceneRoots(Scene scene)
            {
                foreach (GameObject go in scene.GetRootGameObjects())
                {
                    if ((go.hideFlags & HideFlags.DontSaveInEditor) != 0) continue;
                    if (existing.ContainsKey(go.name)) UnityEngine.Object.DestroyImmediate(go);
                    else existing[go.name] = go;
                }
            }

            /// <summary>The root of that name with its world transform reset, or make() renamed to it.</summary>
            public GameObject Take(string name, Func<GameObject> make)
            {
                GameObject go;
                if (existing.TryGetValue(name, out go)) existing.Remove(name);
                else go = make();
                go.name = name;
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                go.transform.localScale = Vector3.one;
                order.Add(go);
                return go;
            }

            public GameObject Take(string name) { return Take(name, () => new GameObject(name)); }

            /// <summary>An instance of prefab (an old root of that name from another source is replaced).</summary>
            public GameObject Instance(string name, GameObject prefab)
            {
                GameObject old;
                if (existing.TryGetValue(name, out old) && PrefabUtility.GetCorrespondingObjectFromSource(old) != prefab)
                {
                    existing.Remove(name);
                    UnityEngine.Object.DestroyImmediate(old);
                }
                return Take(name, () => (GameObject)PrefabUtility.InstantiatePrefab(prefab));
            }

            public void Finish()
            {
                foreach (GameObject go in existing.Values) UnityEngine.Object.DestroyImmediate(go);
                existing.Clear();
                for (int i = 0; i < order.Count; i++) order[i].transform.SetSiblingIndex(i);
            }
        }

        static T Comp<T>(GameObject go) where T : Component
        {
            T c = go.GetComponent<T>();
            return c != null ? c : go.AddComponent<T>();
        }

        /// <summary>Opens the existing MapReview scene and updates it in place (N4, LEV-46); NewScene only when missing.</summary>
        static void BuildReviewScene(List<GameObject> prefabs)
        {
            Scene scene = File.Exists(ScenePath)
                ? EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single)
                : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SceneRoots roots = new SceneRoots(scene);
            RenderSettings.fog = false;
            RenderSettings.skybox = null;

            GameObject camGo = roots.Take("Main Camera");
            camGo.tag = "MainCamera";
            Camera cam = Comp<Camera>(camGo);
            Comp<AudioListener>(camGo);
            cam.orthographic = true;
            cam.orthographicSize = 60f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.045f, 0.04f);
            cam.nearClipPlane = 1f;
            cam.farClipPlane = 900f;
            camGo.transform.rotation = Quaternion.Euler(40f, 45f, 0f);
            camGo.transform.position = -camGo.transform.forward * 300f;

            MapReviewDirector director = Comp<MapReviewDirector>(roots.Take("Map Review Director"));
            director.reviewCamera = cam;
            director.maps.Clear();
            director.prefabs.Clear();
            for (int i = 0; i < prefabs.Count; i++)
            {
                GameObject m = roots.Instance(prefabs[i].name, prefabs[i]);
                m.SetActive(i == 0);
                director.maps.Add(m);
                director.prefabs.Add(prefabs[i]);
            }
            roots.Finish();
            EditorUtility.SetDirty(director);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
        }
    }
}
