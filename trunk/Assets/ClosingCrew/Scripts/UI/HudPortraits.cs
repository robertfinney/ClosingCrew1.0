using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ClosingCrew
{
    /// <summary>
    /// Head-and-shoulders portraits for the HUD's player card and crew panel (mockup: DALE, ROSA, JUNE, MARCUS).
    /// Each look is rendered once into a small RenderTexture from a copy of the Character Editor's preview rig, so the
    /// IMGUI HUD can draw it like any texture. Cached per appearance; no per-frame cost.
    /// </summary>
    public static class HudPortraits
    {
        const int Size = 192;
        const int Layer = 31; // unused project layer, only seen by the portrait camera
        static readonly Dictionary<string, Texture2D> cache = new Dictionary<string, Texture2D>();
        static readonly string[] HeadSlots = { "Head", "HairBack", "HairFront" };
        public static readonly Color Backdrop = new Color(0.13f, 0.1f, 0.075f, 1f);

        /// <summary>The crew member's portrait, or null (no saved look, or no Character Editor prefab).</summary>
        public static Texture Get(CrewMember c)
        {
            if (c == null || c.Identity == null) return null;
            return Get(c.Identity.appearanceJson);
        }

        static readonly List<string> pending = new List<string>();
        static readonly Dictionary<string, float> failedUntil = new Dictionary<string, float>();
        static HudPortraitRunner runner;

        /// <summary>
        /// The cached portrait, or null while it is queued. Rendering waits for the runner's LateUpdate: a camera can't
        /// render from inside OnGUI, which runs during URP's own frame.
        /// </summary>
        public static Texture Get(string appearanceJson)
        {
            if (string.IsNullOrEmpty(appearanceJson)) return null;
            Texture2D tex;
            if (cache.TryGetValue(appearanceJson, out tex) && tex != null) return tex;
            float retryAt;
            if (failedUntil.TryGetValue(appearanceJson, out retryAt) && Time.unscaledTime < retryAt) return null; // failed recently
            if (!pending.Contains(appearanceJson)) pending.Add(appearanceJson);
            if (runner == null && Application.isPlaying)
            {
                GameObject go = new GameObject("HUD Portraits");
                Object.DontDestroyOnLoad(go);
                runner = go.AddComponent<HudPortraitRunner>();
            }
            return null;
        }

        /// <summary>Called by <see cref="HudPortraitRunner"/> once per frame, outside the render loop.</summary>
        internal static void RenderNext()
        {
            if (pending.Count == 0) return;
            string json = pending[0];
            pending.RemoveAt(0);
            Texture2D tex = null;
            try { tex = Render(json); }
            catch (System.Exception e) { Debug.LogWarning("[ClosingCrew] Portrait render failed: " + e.Message); }
            if (tex != null) { cache[json] = tex; failedUntil.Remove(json); }
            else failedUntil[json] = Time.unscaledTime + 5f; // e.g. the prefab set not loaded yet: try again later
        }

        static Texture2D Render(string json)
        {
            CharacterAppearance look = null;
            try { look = JsonUtility.FromJson<CharacterAppearance>(json); } catch { }
            CrewPrefabSet set = CrewPrefabSet.Load();
            if (look == null || set == null || set.characterEditor == null)
            {
                Debug.LogWarning("[ClosingCrew] Portrait: " + (look == null ? "unreadable look" : "no CrewPrefabSet / Character Editor prefab"));
                return null;
            }
            CharacterEditor editor = set.characterEditor.GetComponent<CharacterEditor>();
            Transform template = set.characterEditor.transform.Find("PreviewFrame/Preview");
            if (editor == null || editor.library == null || template == null)
            {
                Debug.LogWarning("[ClosingCrew] Portrait: the Character Editor prefab has no " + (template == null ? "PreviewFrame/Preview" : "part library"));
                return null;
            }

            RenderTexture rt = RenderTexture.GetTemporary(Size, Size, 16, RenderTextureFormat.ARGB32);
            Texture2D tex = null;

            GameObject root = new GameObject("PortraitRender");
            root.hideFlags = HideFlags.HideAndDontSave;
            root.transform.position = new Vector3(0f, -2000f, 0f);
            try
            {
                Camera cam = root.AddComponent<Camera>();
                cam.enabled = false;
                cam.orthographic = true;
                cam.orthographicSize = 1f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Backdrop;
                cam.cullingMask = 1 << Layer;
                cam.nearClipPlane = 0.01f;
                cam.farClipPlane = 10f;
                cam.targetTexture = rt;

                GameObject cgo = new GameObject("Canvas", typeof(RectTransform));
                cgo.transform.SetParent(root.transform, false);
                Canvas canvas = cgo.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = 1f;

                RectTransform holder = new GameObject("Holder", typeof(RectTransform)).GetComponent<RectTransform>();
                holder.SetParent(cgo.transform, false);
                holder.anchorMin = holder.anchorMax = holder.pivot = new Vector2(0.5f, 0.5f);
                holder.anchoredPosition = Vector2.zero;

                UICharacterPreview p = Object.Instantiate(template.gameObject, holder, false).GetComponent<UICharacterPreview>();
                RectTransform prt = (RectTransform)p.transform;
                prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 0.5f);
                prt.anchoredPosition = Vector2.zero;
                CharacterLook.Apply(p, look, editor.library);
                Canvas.ForceUpdateCanvases();

                // Frame the head and hair, with the shoulders below (mockup portraits are head and shoulders).
                bool any = false;
                Vector2 min = Vector2.zero, max = Vector2.zero;
                Vector3[] corners = new Vector3[4];
                foreach (string slot in HeadSlots)
                {
                    Image img = p.Part(slot);
                    if (img == null || !img.enabled || img.sprite == null) continue;
                    img.rectTransform.GetWorldCorners(corners);
                    for (int k = 0; k < 4; k++)
                    {
                        Vector2 c = prt.InverseTransformPoint(corners[k]);
                        if (!any) { min = max = c; any = true; }
                        else { min = Vector2.Min(min, c); max = Vector2.Max(max, c); }
                    }
                }
                if (any)
                {
                    float head = Mathf.Max(max.x - min.x, max.y - min.y);
                    Vector2 centre = (min + max) * 0.5f + new Vector2(0f, -head * 0.32f); // drop to include shoulders
                    float scale = Size * 0.62f / Mathf.Max(1f, head);
                    holder.localScale = Vector3.one * scale;
                    prt.localPosition = -(Vector3)centre;
                }

                foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;
                Canvas.ForceUpdateCanvases();
                cam.Render();
                tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { name = "Portrait", hideFlags = HideFlags.DontSave };
                // Copy out once: a plain texture persists, unlike a render target the pipeline may recycle.
                RenderTexture prev = RenderTexture.active;
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
                tex.Apply(false, true);
                RenderTexture.active = prev;
                cam.targetTexture = null;
            }
            catch
            {
                if (tex != null) Object.Destroy(tex); // no leak when rendering fails
                throw;
            }
            finally
            {
                RenderTexture.ReleaseTemporary(rt);
                if (Application.isPlaying) Object.Destroy(root); else Object.DestroyImmediate(root);
            }
            return tex;
        }

        public static void Clear()
        {
            foreach (Texture2D t in cache.Values) if (t != null) Object.Destroy(t);
            cache.Clear();
            pending.Clear();
            failedUntil.Clear();
        }
    }
}
