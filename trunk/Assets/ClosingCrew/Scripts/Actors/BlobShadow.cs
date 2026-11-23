using UnityEngine;
using UnityEngine.Rendering;

namespace ClosingCrew
{
    /// <summary>
    /// A soft contact shadow under a character, enemy or customer (Style Guide Agent item t). Sprite characters can't
    /// cast real-time shadows, so a soft dark ellipse sits on the ground under each one, as in the mockup. It stays on the
    /// ground when its owner leaves it (an abduction, a dodge) and fades with height. All shadows share one material
    /// and one mesh, so the batcher can draw them together.
    /// </summary>
    public class BlobShadow : MonoBehaviour
    {
        static Material shared;
        Transform owner;
        Transform quad;
        float groundY;
        float baseSize;
        float autoSizeAt = -1f;

        /// <summary>Adds a shadow to an actor. size: diameter in metres; 0 sizes it from the actor's renderers.</summary>
        public static BlobShadow Attach(Transform actor, float size = 0f)
        {
            if (actor == null) return null;
            BlobShadowLink link = actor.GetComponent<BlobShadowLink>();
            if (link != null && link.shadow != null) return link.shadow;
            Material m = SharedMaterial;
            if (m == null) return null;
            GameObject go = new GameObject("Blob Shadow");
            go.transform.SetParent(actor.parent, false); // not under the actor: its scale and tilt must not skew the shadow
            BlobShadow s = go.AddComponent<BlobShadow>();
            if (link == null) link = actor.gameObject.AddComponent<BlobShadowLink>();
            link.shadow = s;
            s.owner = actor;
            s.groundY = actor.position.y;
            s.baseSize = size > 0f ? size : 1.1f;
            if (size <= 0f) s.autoSizeAt = Time.time + 0.05f; // after the look is built
            GameObject q = new GameObject("Quad");
            q.transform.SetParent(go.transform, false);
            q.AddComponent<MeshFilter>().sharedMesh = FlatQuad.Mesh;
            MeshRenderer r = q.AddComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            s.quad = q.transform;
            s.LateUpdate();
            return s;
        }

        static Material SharedMaterial
        {
            get
            {
                if (shared != null) return shared;
                Shader sh = Resources.Load<Shader>("ClosingCrewBlobShadow");
                if (sh == null) return null;
                shared = new Material(sh) { name = "Blob Shadow", hideFlags = HideFlags.DontSave, enableInstancing = true };
                Texture2D hatch = Resources.Load<Texture2D>("shadow_hatch"); // ink-hatched oval (evaluation I5)
                shared.SetTexture("_MainTex", hatch != null ? hatch : (Texture)UiSkin.Soft);
                shared.SetFloat("_Strength", 0.82f);
                return shared;
            }
        }

        public float Size { get { return baseSize; } }

        void LateUpdate()
        {
            if (owner == null) { Destroy(gameObject); return; }
            if (autoSizeAt > 0f && Time.time >= autoSizeAt)
            {
                autoSizeAt = -1f;
                Bounds b = new Bounds();
                bool any = false;
                foreach (Renderer r in owner.GetComponentsInChildren<Renderer>())
                {
                    if (!r.enabled || r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                    if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
                }
                if (any) baseSize = Mathf.Clamp(Mathf.Max(b.size.x, b.size.z) * 0.85f, 0.8f, 4.5f);
            }
            Vector3 p = owner.position;
            float height = Mathf.Max(0f, p.y - groundY);
            if (height < 0.35f) groundY = p.y; // grounded (feet sit a little above the floor collider): follow the feet, stairs and ramps
            float k = Mathf.Clamp01(1f - height / 4f);
            // Nudged away from the sun, like a short cast shadow (the art direction's angular shadow slabs).
            Vector3 away = Vector3.zero;
            Light sun = RenderSettings.sun;
            if (sun != null && sun.intensity > 0.3f) { away = -sun.transform.forward; away.y = 0f; away = away.sqrMagnitude > 0.001f ? -away.normalized * baseSize * 0.12f : Vector3.zero; }
            transform.position = new Vector3(p.x + away.x, groundY + 0.035f, p.z + away.z);
            transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            float s = baseSize * Mathf.Lerp(0.5f, 1f, k);
            transform.localScale = Vector3.one;
            quad.localScale = new Vector3(s, s * 0.62f, 1f);
            quad.gameObject.SetActive(k > 0.02f);
        }
    }
}
