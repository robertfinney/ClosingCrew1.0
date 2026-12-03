using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// Short-lived fire shapes: a flamethrower burst (puffs that fly out along the cone, swell and burn out) and an
    /// explosion flash (a ball that swells to the blast radius and fades), for rockets and rotten avocados.
    /// Placeholders in the flat ink style until the Item Generator Pipeline draws effect sprites.
    /// </summary>
    public class FlamePuff : MonoBehaviour
    {
        Vector3 velocity;
        float age, life, startSize, endSize;

        static readonly Color[] FlameColors = { new Color(1f, 0.85f, 0.3f), new Color(1f, 0.55f, 0.1f), new Color(0.9f, 0.25f, 0.05f) };

        /// <summary>One flamethrower shot: three puffs along the facing, reaching about <paramref name="range"/>.</summary>
        public static void Burst(Transform parent, Vector3 origin, Vector3 facing, float range)
        {
            if (parent == null) return;
            Vector3 dir = facing.sqrMagnitude > 1e-4f ? facing.normalized : Vector3.forward;
            for (int i = 0; i < 3; i++)
            {
                Vector3 d = Quaternion.Euler(0f, Random.Range(-15f, 15f), 0f) * dir;
                Spawn(parent, origin + d * 0.2f, d * (range / 0.35f) * Random.Range(0.8f, 1.05f), 0.35f, 0.15f, 0.7f, FlameColors[i % FlameColors.Length]);
            }
        }

        /// <summary>An explosion flash that swells to the blast radius.</summary>
        public static void Blast(Transform parent, Vector3 at, float radius, Color color)
        {
            if (parent == null) return;
            Spawn(parent, at + Vector3.up * 0.4f, Vector3.zero, 0.35f, 0.3f, radius * 2f, color);
            Spawn(parent, at + Vector3.up * 0.5f, Vector3.zero, 0.25f, 0.2f, radius * 1.2f, Color.Lerp(color, Color.white, 0.5f));
        }

        static void Spawn(Transform parent, Vector3 at, Vector3 velocity, float life, float startSize, float endSize, Color c)
        {
            GameObject go = Art.Prim(PrimitiveType.Sphere, "FlamePuff", parent, Vector3.zero, Vector3.one * startSize, c, false);
            go.transform.position = at;
            Renderer r = go.GetComponent<Renderer>();
            if (r != null) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; }
            FlamePuff p = go.AddComponent<FlamePuff>();
            p.velocity = velocity;
            p.life = life;
            p.startSize = startSize;
            p.endSize = endSize;
        }

        void Update()
        {
            age += Time.deltaTime;
            float t = Mathf.Clamp01(age / life);
            transform.position += velocity * Time.deltaTime;
            // Swells quickly, then shrinks away as it burns out.
            float size = t < 0.6f ? Mathf.Lerp(startSize, endSize, t / 0.6f) : Mathf.Lerp(endSize, 0f, (t - 0.6f) / 0.4f);
            transform.localScale = Vector3.one * Mathf.Max(0.001f, size);
            if (age >= life) Destroy(gameObject);
        }
    }
}
