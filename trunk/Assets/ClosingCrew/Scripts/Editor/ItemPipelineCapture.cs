using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ClosingCrew.EditorTools
{
    /// <summary>
    /// Renders review captures of the Item Generator Pipeline output with Unity's own renderer, from the ItemReview scene:
    /// the full lineup, each row close up (world sprite, UI icon in its HUD slot, label plate), the crew dummy wearing
    /// each weapon and armor (one capture each; armor also from the side and from behind, LEV-65), an animation sheet
    /// (Idle, Pickup and every Use style), loot on the lot at game zoom (ortho 12) and a sheet of the ammo boxes,
    /// projectiles, effect flipbooks and props (LEV-65). Output: Documentation/Pipelines/Items/Captures.
    /// Batch: Unity.exe -batchmode -projectPath trunk -executeMethod ClosingCrew.EditorTools.ItemPipelineCapture.CaptureAllBatch
    /// </summary>
    public static class ItemPipelineCapture
    {
        static string OutDir { get { return Path.GetFullPath(Path.Combine(Application.dataPath, "../../Documentation/Pipelines/Items/Captures")); } }
        static readonly Color Lot = new Color(0.12f, 0.13f, 0.12f);
        static readonly Color ReviewBg = new Color(0.05f, 0.04f, 0.035f);

        [MenuItem("Closing Crew/Item Pipeline/Capture Review Images", false, 71)]
        public static void CaptureAll()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(OutDir);
            foreach (string old in Directory.GetFiles(OutDir, "Row*.png")) File.Delete(old); // the row layout can change
            ItemReviewDirector director = OpenReview();
            Camera cam = MakeCamera(8.6f, ReviewBg);
            Pose(director, cam);
            Vector3 focus; float ortho;
            FitAll(cam, 1f, 0.6f, out focus, out ortho); // frame every review renderer, so nothing is clipped at the edge
            Render(cam, focus, ortho, 2600, 2600, "ItemLineup.png");
            Rows(director, cam);
            Gear(director, cam);
            Object.DestroyImmediate(cam.gameObject);
            AnimationSheet();
            GameZoom();
            AmmoProjectilesFxProps();
            EditorSceneManager.OpenScene(ItemPipelineBuilder.ScenePath, OpenSceneMode.Single); // drop the capture-only changes
            Debug.Log("[ItemPipeline] Captures written to " + OutDir);
        }

        public static void CaptureAllBatch()
        {
            try { CaptureAll(); EditorApplication.Exit(0); }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        static ItemReviewDirector OpenReview()
        {
            EditorSceneManager.OpenScene(ItemPipelineBuilder.ScenePath, OpenSceneMode.Single);
            ItemReviewDirector d = Object.FindAnyObjectByType<ItemReviewDirector>();
            if (d == null) throw new System.Exception("No ItemReviewDirector in " + ItemPipelineBuilder.ScenePath + ": run Build All first");
            return d;
        }

        static Camera MakeCamera(float orthoSize, Color bg)
        {
            Camera cam = new GameObject("Capture Camera").AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = orthoSize;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = bg;
            cam.transform.rotation = ItemReviewDirector.ViewRotation;
            cam.transform.position = -cam.transform.forward * 40f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 200f;
            return cam;
        }

        /// <summary>Frames a point and writes the camera's image to OutDir/file.</summary>
        static void Render(Camera cam, Vector3 focus, float orthoSize, int w, int h, string file)
        {
            cam.orthographicSize = orthoSize;
            cam.transform.position = focus - cam.transform.forward * 40f;
            foreach (CharacterBillboard b in InScene<CharacterBillboard>()) b.Apply(cam);
            ItemCard.ViewFrom(cam); // item prefabs face the camera through ItemCard (edit mode: no LateUpdate)
            foreach (ItemCard c in InScene<ItemCard>()) c.Place();
            RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.Render();
            cam.Render(); // dynamic fonts fill their atlas on the first render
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

        /// <summary>Every T on a GameObject in an open scene (not prefab assets). Avoids the obsolete
        /// FindObjectsSortMode overload (D11).</summary>
        static List<T> InScene<T>() where T : Component
        {
            List<T> found = new List<T>();
            foreach (T t in Resources.FindObjectsOfTypeAll<T>())
                if (t != null && t.gameObject.scene.IsValid() && t.gameObject.activeInHierarchy) found.Add(t);
            return found;
        }

        static AnimationClip Clip(string name) { return AssetDatabase.LoadAssetAtPath<AnimationClip>(ItemPipelineBuilder.AnimDir + "/" + name + ".anim"); }

        /// <summary>Builds the scene's runtime decor and freezes every item at the same Idle frame.</summary>
        static void Pose(ItemReviewDirector d, Camera cam)
        {
            d.reviewCamera = cam;
            d.BuildDecor();
            AnimationClip idle = Clip("Idle");
            foreach (ItemVisual v in d.items)
            {
                if (v == null) continue;
                v.animator.enabled = false;
                if (idle != null) idle.SampleAnimation(v.gameObject, idle.length * 0.25f);
                v.Apply(v.definition); // edit mode runs no OnEnable: set the item's glow tint and strength here
                v.SetGlow(true);
            }
        }

        /// <summary>Centre and ortho size that fit every visible scene renderer (items, plates, labels, dummy, cart,
        /// customer) in a view of the given aspect, plus a margin in world units. Ignores huge renderers (backdrops).</summary>
        static void FitAll(Camera cam, float aspect, float margin, out Vector3 focus, out float ortho)
        {
            foreach (CharacterBillboard b in InScene<CharacterBillboard>()) b.Apply(cam);
            ItemCard.ViewFrom(cam);
            foreach (ItemCard c in InScene<ItemCard>()) c.Place();
            Transform t = cam.transform;
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
            int n = 0;
            foreach (Renderer r in InScene<Renderer>())
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy || r.bounds.extents.magnitude > 15f) continue;
                Bounds b = r.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 local = t.InverseTransformPoint(corner);
                    min = Vector2.Min(min, local); max = Vector2.Max(max, local);
                }
                n++;
            }
            Vector3 centreLocal = new Vector3((min.x + max.x) * 0.5f, (min.y + max.y) * 0.5f, 0f);
            focus = t.TransformPoint(centreLocal) + t.forward * 40f; // Render moves the camera back 40 along forward
            float halfW = (max.x - min.x) * 0.5f + margin, halfH = (max.y - min.y) * 0.5f + margin;
            ortho = Mathf.Max(halfH, halfW / aspect);
            Debug.Log("[ItemPipeline] Lineup frame: " + n + " renderers, " + (max.x - min.x).ToString("F2") + " x " + (max.y - min.y).ToString("F2") + ", ortho " + ortho.ToString("F2"));
        }

        /// <summary>One close-up per review row (a product's three variants, each half of the weapons, the armor).</summary>
        static void Rows(ItemReviewDirector d, Camera cam)
        {
            List<ItemReviewDirector.Row> rows = ItemReviewDirector.Layout(d.items.ConvertAll(v => v != null ? v.definition : null));
            for (int r = 0; r < rows.Count; r++)
            {
                List<int> row = rows[r].items;
                Vector3 c = (d.items[row[0]].transform.position + d.items[row[row.Count - 1]].transform.position) * 0.5f;
                float widthScreen = (row.Count - 1) * ItemReviewDirector.ColumnPitch + 3.4f;
                int w = 600 * row.Count + 400, h = 760;
                float ortho = Mathf.Max(1.05f, widthScreen * h / w * 0.5f);
                Render(cam, c + cam.transform.up * 0.05f - cam.transform.right * 0.5f, ortho, w, h, "Row" + (r + 1).ToString("00") + "_" + rows[r].name + ".png");
            }
        }

        /// <summary>The crew dummy wearing each weapon and each armor on its own (front view, idle pose).</summary>
        static void Gear(ItemReviewDirector d, Camera cam)
        {
            CharacterRig rig = d.DummyRig;
            if (rig == null) { Debug.LogWarning("[ItemPipeline] No crew dummy rig: gear captures skipped"); return; }
            for (int i = 0; i < d.items.Count; i++)
            {
                GearMount g = d.items[i].GetComponent<GearMount>();
                if (g == null) continue;
                GearMount.Clear(rig, GearSlot.Weapon);
                GearMount.Clear(rig, GearSlot.Armor);
                d.Select(i);
                d.EquipCurrent();
                string id = d.items[i].definition.id;
                Render(cam, d.dummy.transform.position + Vector3.up * 0.95f, 1.45f, 900, 1000, "Gear_" + id + ".png");
                if (g.slot != GearSlot.Armor) continue;
                // LEV-65: armor covers the head, arms and legs too, so it is also shown from the side and from behind.
                rig.Direction = CharacterDirection.Right;
                Render(cam, d.dummy.transform.position + Vector3.up * 0.95f, 1.45f, 900, 1000, "Gear_" + id + "_side.png");
                rig.Direction = CharacterDirection.Up;
                Render(cam, d.dummy.transform.position + Vector3.up * 0.95f, 1.45f, 900, 1000, "Gear_" + id + "_back.png");
                rig.Direction = CharacterDirection.Down;
            }
            GearMount.Clear(rig, GearSlot.Weapon);
            GearMount.Clear(rig, GearSlot.Armor);
        }

        /// <summary>LEV-65: one sheet of the library's extra sprites, laid out in the camera plane: the ammo boxes, the
        /// projectiles and the rocket smoke, the flame and blast flipbooks frame by frame, and the u-boat cart (long side,
        /// end-on) and the merchant caravan.</summary>
        static void AmmoProjectilesFxProps()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            ItemLibrary.Reload();
            ItemLibrary lib = ItemLibrary.Load();
            if (lib == null) { Debug.LogWarning("[ItemPipeline] No ItemLibrary: extras sheet skipped"); return; }
            Camera cam = MakeCamera(5f, ReviewBg);
            Vector3 right = cam.transform.right, up = cam.transform.up;
            List<Sprite[]> rows = new List<Sprite[]>
            {
                lib.ammoWorld,
                new List<Sprite>(lib.projectiles) { lib.smoke }.ToArray(),
                lib.flameFrames,
                lib.blastFrames,
                new[] { lib.uboatCart, lib.uboatCartEnd, lib.caravan },
            };
            float y = 0f, width = 0f;
            for (int r = 0; r < rows.Count; r++)
            {
                float x = 0f, rowH = 0f;
                foreach (Sprite s in rows[r])
                {
                    if (s == null) continue;
                    GameObject go = new GameObject(s.name);
                    go.transform.rotation = cam.transform.rotation;
                    SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
                    sr.sprite = s;
                    Bounds b = s.bounds; // local: the pivot is the origin
                    go.transform.position = right * (x - b.min.x) + up * (y - b.max.y);
                    x += b.size.x + 0.25f;
                    rowH = Mathf.Max(rowH, b.size.y);
                }
                width = Mathf.Max(width, x);
                y -= rowH + 0.35f;
            }
            float ortho = Mathf.Max(-y, width * 1600f / 2400f) * 0.5f + 0.3f;
            Render(cam, right * width * 0.5f + up * y * 0.5f, ortho, 2400, 1600, "AmmoProjectilesFxProps.png");
            Object.DestroyImmediate(cam.gameObject);
        }

        /// <summary>Rows: Idle, Pickup, Use (Candy Bar), Use (Vodka), Throw (Firebomb), Swing (Fire Axe), Fire (Shock Rifle);
        /// six frames each across the clip.</summary>
        static void AnimationSheet()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            string[][] rows =
            {
                new[] { "CandyBar1", "Idle" }, new[] { "Lasagna2", "Pickup" }, new[] { "CandyBar2", "Use" }, new[] { "Vodka1", "Use" },
                new[] { ItemCatalog.VodkaFirebombId, "Use_Throw" }, new[] { "FireAxe", "Use_Swing" }, new[] { "ShockRifle", "Use_Fire" },
            };
            const int cols = 6;
            const float cellW = 2.0f, cellH = 1.7f, ppu = 150f;
            int w = (int)(cols * cellW * ppu), h = (int)(rows.Length * cellH * ppu);
            Camera cam = MakeCamera(h / 2f / ppu, new Color(0.11f, 0.09f, 0.07f));
            List<GameObject> made = new List<GameObject>();
            for (int r = 0; r < rows.Length; r++)
            {
                ItemDefinition def = AssetDatabase.LoadAssetAtPath<ItemDefinition>(ItemPipelineBuilder.DefinitionDir + "/" + rows[r][0] + ".asset");
                GameObject prefab = def != null ? AssetDatabase.LoadAssetAtPath<GameObject>(ItemPipelineBuilder.PrefabPath(def)) : null;
                AnimationClip clip = Clip(rows[r][1]);
                if (prefab == null || clip == null) continue;
                for (int c = 0; c < cols; c++)
                {
                    GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                    // Items stand on the ground: a cell's screen offset maps to a ground point (ItemReviewDirector.Ground).
                    go.transform.position = ItemReviewDirector.Ground((c - (cols - 1) / 2f) * cellW, h / 2f / ppu - (r + 1) * cellH + 0.45f);
                    go.GetComponent<Animator>().enabled = false;
                    clip.SampleAnimation(go, clip.length * c / (cols - 1f) * (clip.isLooping ? 0.999f : 1f));
                    made.Add(go);
                }
            }
            cam.transform.position = -cam.transform.forward * 40f;
            Render(cam, Vector3.zero, h / 2f / ppu, w, h, "AnimationSheet.png");
            foreach (GameObject g in made) Object.DestroyImmediate(g);
            Object.DestroyImmediate(cam.gameObject);
        }

        /// <summary>Loot scattered on the lot round a crew member at the prototype's in-game zoom (ortho 12).</summary>
        static void GameZoom()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Camera cam = MakeCamera(12f, Lot);
            GameObject light = new GameObject("Light");
            Light l = light.AddComponent<Light>();
            l.type = LightType.Directional;
            l.color = new Color(1f, 0.82f, 0.62f);
            light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.localScale = new Vector3(8f, 1f, 8f);
            ground.GetComponent<MeshRenderer>().sharedMaterial = Art.Mat(Lot);

            GameObject crew = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterPipelineBuilder.PrefabDir + "/Character1.prefab");
            if (crew != null) ((GameObject)PrefabUtility.InstantiatePrefab(crew)).transform.position = ItemReviewDirector.Ground(-1.5f, 0f);

            List<string> ids = ItemPipelineBuilder.AllIds();
            System.Random rng = new System.Random(7);
            AnimationClip idle = Clip("Idle");
            for (int i = 0; i < ids.Count; i++)
            {
                ItemDefinition def = AssetDatabase.LoadAssetAtPath<ItemDefinition>(ItemPipelineBuilder.DefinitionDir + "/" + ids[i] + ".asset");
                GameObject prefab = def != null ? AssetDatabase.LoadAssetAtPath<GameObject>(ItemPipelineBuilder.PrefabPath(def)) : null;
                if (prefab == null) continue;
                GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                float a = i * 2.39996f, rad = 2.2f + 0.55f * Mathf.Sqrt(i) * 2.2f; // sunflower scatter round the crew member
                go.transform.position = ItemReviewDirector.Ground(Mathf.Cos(a) * rad * 1.2f + (float)rng.NextDouble() * 0.4f, Mathf.Sin(a) * rad * 0.62f);
                go.GetComponent<Animator>().enabled = false;
                if (idle != null) idle.SampleAnimation(go, idle.length * (float)rng.NextDouble());
            }
            Render(cam, Vector3.zero, 12f, 1920, 1080, "GameZoom_LootOnLot_Ortho12.png");
        }
    }
}
