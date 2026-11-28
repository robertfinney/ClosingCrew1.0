#if UNITY_EDITOR
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ClosingCrew.Tests
{
    /// <summary>
    /// N4 (LEV-46): the Map Pipeline's Build All updates Map1..3.prefab and MapReview.unity in place (HierarchySync,
    /// SceneRoots) instead of recreating them, so their fileIDs survive a rebuild. In-place updates must never pile up or
    /// drift: these tests fail if a sync leaves a duplicate or stale child or component, a reference into the throw-away
    /// generated hierarchy, a prefab that differs from a fresh generation of its seed, a second asset per prop, or a
    /// second scene root. The full "two Build Alls give identical files" check is Closing Crew > Map Pipeline > Check
    /// Build All Is Deterministic (MapPipelineRebuildCheck.CheckBatch), which needs the editor outside Play Mode.
    /// </summary>
    public class MapRebuildTests
    {
        const string PrefabDir = "Assets/Prefabs/Maps/";
        const string ArtDir = "Assets/ClosingCrew/Art/Maps/";
        const string ScenePath = "Assets/ClosingCrew/Scenes/MapReview.unity";

        readonly List<Object> spawned = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in spawned) if (o != null) Object.DestroyImmediate(o);
            spawned.Clear();
        }

        GameObject Go(string name, Transform parent = null)
        {
            GameObject g = new GameObject(name);
            if (parent != null) g.transform.SetParent(parent, false);
            else spawned.Add(g);
            return g;
        }

        // ---------------------------------------------------------------- HierarchySync

        /// <summary>A small generated hierarchy: two children of the same name, a street light whose lamp and head
        /// point into the hierarchy, two colliders on one object.</summary>
        GameObject Source(float lampY)
        {
            GameObject root = Go("Map9");
            GameObject a0 = Go("A", root.transform), a1 = Go("A", root.transform);
            a0.AddComponent<Light>().range = 3f;
            a0.AddComponent<MapRoom>().label = "x";
            a1.transform.localPosition = new Vector3(0f, lampY, 0f);
            a1.AddComponent<BoxCollider>().size = Vector3.one * 2f;
            a1.AddComponent<BoxCollider>().size = Vector3.one * 3f;
            GameObject b = Go("B", root.transform);
            StreetLight sl = b.AddComponent<StreetLight>();
            sl.lamp = a0.GetComponent<Light>();
            sl.head = Go("Head", b.transform).AddComponent<MeshRenderer>();
            return root;
        }

        static List<Object> AllObjects(GameObject root)
        {
            List<Object> list = new List<Object>();
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                list.Add(t.gameObject);
                list.AddRange(t.GetComponents<Component>());
            }
            return list;
        }

        [Test]
        public void HierarchySync_MatchesSource_RemovesStale_AndRemapsReferences()
        {
            GameObject target = Go("Old");
            GameObject keptA = Go("A", target.transform);
            Go("Stale", target.transform);
            target.AddComponent<BoxCollider>();
            keptA.AddComponent<BoxCollider>();
            keptA.AddComponent<MapRoom>().label = "old";
            keptA.AddComponent<MapRoom>();

            GameObject source = Source(6.5f);
            HierarchySync.Sync(source, target);

            Assert.AreEqual("Map9", target.name);
            Assert.AreEqual(3, target.transform.childCount, "A, A, B and no Stale");
            Assert.AreSame(keptA.transform, target.transform.GetChild(0), "the existing A is reused, not recreated");
            Assert.AreEqual("A", target.transform.GetChild(1).name);
            Assert.AreEqual("B", target.transform.GetChild(2).name);
            Assert.IsNull(target.GetComponent<BoxCollider>(), "a component the source lacks is removed");
            Assert.IsNull(keptA.GetComponent<BoxCollider>(), "a stale component on a kept child is removed");
            Assert.AreEqual(1, keptA.GetComponents<MapRoom>().Length, "the duplicate MapRoom is removed");
            Assert.AreEqual("x", keptA.GetComponent<MapRoom>().label, "values are copied");
            Assert.AreEqual(3f, keptA.GetComponent<Light>().range, "a missing component is added with its values");
            BoxCollider[] boxes = target.transform.GetChild(1).GetComponents<BoxCollider>();
            Assert.AreEqual(2, boxes.Length);
            Assert.AreEqual(Vector3.one * 2f, boxes[0].size);
            Assert.AreEqual(Vector3.one * 3f, boxes[1].size);
            Assert.AreEqual(6.5f, target.transform.GetChild(1).localPosition.y, 1e-5f);

            StreetLight sl = target.transform.GetChild(2).GetComponent<StreetLight>();
            Assert.AreSame(keptA.GetComponent<Light>(), sl.lamp, "references point at the target's objects, not the source's");
            Assert.AreSame(target.transform.GetChild(2).Find("Head").GetComponent<MeshRenderer>(), sl.head);
        }

        [Test]
        public void HierarchySync_Twice_KeepsEveryObject_AndAddsNothing()
        {
            GameObject target = Go("Old");
            HierarchySync.Sync(Source(6.5f), target);
            List<Object> first = AllObjects(target);

            HierarchySync.Sync(Source(6.55f), target);
            List<Object> second = AllObjects(target);
            Assert.AreEqual(first.Count, second.Count, "a second sync adds or removes nothing");
            for (int i = 0; i < first.Count; i++) Assert.AreSame(first[i], second[i], "object " + i + " was recreated");
            Assert.AreEqual(6.55f, target.transform.GetChild(1).localPosition.y, 1e-5f, "the changed value is taken over");
        }

        // ---------------------------------------------------------------- map prefabs

        /// <summary>The baked editor assets, as Build All hands them to the generator.</summary>
        class BakedAssets : IMapAssets
        {
            static T Load<T>(string path) where T : Object
            {
                T a = AssetDatabase.LoadAssetAtPath<T>(path);
                Assert.IsNotNull(a, path + " missing: run Map Pipeline > Build All");
                return a;
            }

            public Material Atlas { get { return Load<Material>(ArtDir + "Materials/VoxelAtlas.mat"); } }
            public Material LampOff { get { return Load<Material>(ArtDir + "Materials/LampOff.mat"); } }
            public Material LampOn { get { return Load<Material>(ArtDir + "Materials/LampOn.mat"); } }
            public Font Font { get { return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } }
            public Mesh Prop(string name) { return Load<Mesh>(ArtDir + "Props/" + name + ".asset"); }
            public Material Tinted(Color c) { return Load<Material>(ArtDir + "Materials/Tints/Atlas_" + ColorUtility.ToHtmlStringRGB(c) + ".mat"); }
        }

        static bool Saved(Transform t) { return (t.hideFlags & HideFlags.DontSaveInEditor) == 0; }

        /// <summary>A value to 3 decimals, with -0 written as 0 (saving may round the last bit).</summary>
        static string N(float v)
        {
            float r = Mathf.Round(v * 1000f) / 1000f;
            return (r == 0f ? 0f : r).ToString("F3", System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>One line per object: path, active, local transform and its components' types (sorted).</summary>
        static void Describe(Transform t, string path, StringBuilder sb)
        {
            List<string> types = new List<string>();
            foreach (Component c in t.GetComponents<Component>()) types.Add(c == null ? "<missing>" : c.GetType().Name);
            types.Sort(System.StringComparer.Ordinal);
            Vector3 p = t.localPosition, s = t.localScale;
            Quaternion r = t.localRotation;
            sb.Append(path).Append(t.gameObject.activeSelf ? " on " : " off ")
              .Append("p(").Append(N(p.x)).Append(',').Append(N(p.y)).Append(',').Append(N(p.z))
              .Append(") r(").Append(N(r.x)).Append(',').Append(N(r.y)).Append(',').Append(N(r.z)).Append(',').Append(N(r.w))
              .Append(") s(").Append(N(s.x)).Append(',').Append(N(s.y)).Append(',').Append(N(s.z)).Append(") ")
              .Append(string.Join(",", types.ToArray())).Append('\n');
            int i = 0;
            foreach (Transform c in t)
                if (Saved(c)) Describe(c, path + "/" + c.name + "#" + i++, sb);
        }

        static string Describe(GameObject root)
        {
            StringBuilder sb = new StringBuilder();
            Describe(root.transform, root.name, sb);
            return sb.ToString();
        }

        /// <summary>
        /// Each map prefab, after in-place updates, has exactly the objects, components and transforms a fresh generation
        /// of its seed has: nothing duplicated, nothing stale, nothing out of order (the maps play as generated).
        /// </summary>
        [Test]
        public void MapPrefabs_MatchAFreshGenerationOfTheirSeed()
        {
            UnityEngine.Rendering.AmbientMode mode = RenderSettings.ambientMode;
            Color ambient = RenderSettings.ambientLight;
            try
            {
                for (int i = 0; i < MapBuildSpec.Seeds.Length; i++)
                {
                    GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "Map" + (i + 1) + ".prefab");
                    Assert.IsNotNull(prefab, "Map" + (i + 1) + ".prefab missing");
                    GameObject fresh = MapGenerator.Generate(i + 1, MapBuildSpec.Seeds[i], new BakedAssets(), MapBuildSpec.Options[i]);
                    spawned.Add(fresh);
                    string want = Describe(fresh), got = Describe(prefab);
                    Object.DestroyImmediate(fresh);
                    if (want == got) continue;
                    string[] w = want.Split('\n'), g = got.Split('\n');
                    int k = 0;
                    while (k < w.Length && k < g.Length && w[k] == g[k]) k++;
                    Assert.Fail("Map" + (i + 1) + ".prefab differs from a fresh generation (" + g.Length + " vs " + w.Length + " lines) at line " + k +
                                ":\n prefab: " + (k < g.Length ? g[k] : "<end>") + "\n fresh:  " + (k < w.Length ? w[k] : "<end>"));
                }
            }
            finally
            {
                RenderSettings.ambientMode = mode;
                RenderSettings.ambientLight = ambient;
            }
        }

        /// <summary>Every reference the generator sets between a map's own objects survives the sync pointing inside the
        /// prefab (never at the destroyed generated hierarchy, which would load as missing).</summary>
        [Test]
        public void MapPrefabs_InternalReferencesPointInsideThePrefab()
        {
            for (int i = 1; i <= MapBuildSpec.Seeds.Length; i++)
            {
                GameObject p = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "Map" + i + ".prefab");
                MapDayNight dn = p.GetComponent<MapDayNight>();
                Assert.IsNotNull(dn.sun, "Map" + i + " sun");
                Assert.IsTrue(dn.sun.transform.IsChildOf(p.transform), "Map" + i + " sun outside the prefab");
                Assert.AreEqual(p.GetComponent<MapInfo>().streetLights, dn.streetLights.Count, "Map" + i + " street lights listed once each");
                Assert.AreEqual(dn.streetLights.Count, new HashSet<StreetLight>(dn.streetLights).Count, "Map" + i + " a street light listed twice");
                foreach (StreetLight sl in dn.streetLights)
                {
                    Assert.IsNotNull(sl, "Map" + i + " missing street light");
                    Assert.IsTrue(sl.transform.IsChildOf(p.transform), "Map" + i + " street light outside the prefab");
                    Assert.IsTrue(sl.lamp != null && sl.lamp.transform.IsChildOf(sl.transform), "Map" + i + " " + sl.name + " lamp");
                    Assert.IsTrue(sl.head != null && sl.head.transform.IsChildOf(sl.transform), "Map" + i + " " + sl.name + " head");
                }
                foreach (StreetLightRun run in p.GetComponentsInChildren<StreetLightRun>(true))
                    foreach (StreetLight sl in run.lights)
                        Assert.IsTrue(sl != null && sl.transform.IsChildOf(run.transform), "Map" + i + " " + run.name);
                foreach (DestructibleBuilding b in p.GetComponentsInChildren<DestructibleBuilding>(true))
                    foreach (DestructibleBuilding d in b.dependents)
                        Assert.IsTrue(d != null && d.transform.IsChildOf(p.transform), "Map" + i + " " + b.name + " dependent");
            }
        }

        /// <summary>Prop meshes are rewritten in place: one asset per prop holding one mesh; the set lists each map once.</summary>
        [Test]
        public void MapAssets_OneMeshPerProp_AndOneSetEntryPerMap()
        {
            foreach (string name in MapProps.Names)
            {
                string path = ArtDir + "Props/" + name + ".asset";
                Object[] all = AssetDatabase.LoadAllAssetsAtPath(path);
                Assert.AreEqual(1, all.Length, path + " should hold exactly one asset");
                Assert.IsInstanceOf<Mesh>(all[0], path);
                Assert.AreEqual(name, all[0].name, path);
            }
            MapPrefabSet set = AssetDatabase.LoadAssetAtPath<MapPrefabSet>("Assets/Resources/" + MapPrefabSet.ResourcePath + ".asset");
            Assert.IsNotNull(set, "MapPrefabSet missing");
            Assert.AreEqual(MapBuildSpec.Seeds.Length, set.maps.Length);
            for (int i = 0; i < set.maps.Length; i++)
                Assert.AreEqual(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "Map" + (i + 1) + ".prefab"), set.maps[i], "MapPrefabSet entry " + i);
        }

        /// <summary>The review scene is updated in place: one camera, one director and one instance of each map.</summary>
        [Test]
        public void ReviewScene_HasEachRootOnce()
        {
            Assert.IsTrue(System.IO.File.Exists(ScenePath), "MapReview.unity missing");
            string yaml = System.IO.File.ReadAllText(ScenePath);
            Assert.AreEqual(MapBuildSpec.Seeds.Length, Regex.Matches(yaml, @"^--- !u!1001 &", RegexOptions.Multiline).Count, "one prefab instance per map");
            foreach (string root in new[] { "Main Camera", "Map Review Director" })
                Assert.AreEqual(1, Regex.Matches(yaml, @"^  m_Name: " + Regex.Escape(root) + @"\r?$", RegexOptions.Multiline).Count, root);
            for (int i = 1; i <= MapBuildSpec.Seeds.Length; i++)
                Assert.AreEqual(1, Regex.Matches(yaml, @"^      value: Map" + i + @"\r?$", RegexOptions.Multiline).Count, "Map" + i + " instance");
        }
    }
}
#endif
