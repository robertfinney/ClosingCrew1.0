using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// Short-lived fire shapes: a flamethrower burst (puffs that fly out along the cone, swell and burn out), an
    /// explosion flash (swelling to the blast radius, then fading) for rockets and rotten avocados, and a rocket's smoke
    /// puffs. LEV-65: drawn as the Item Generator Pipeline's flipbooks (fx_flame_*, fx_blast_*, fx_smoke) on camera-facing
    /// cards; the flat ink-style spheres stay as the fallback when the ItemLibrary has no frames.
    /// Juice pass 2 (LEV-85, A31): four puffs a shot that swell to 0.9 over 0.4 s, and pooled flame cards. An enemy
    /// death's smoke (A19) uses the pooled smoke cards.
    /// </summary>
    public class FlamePuff : MonoBehaviour
    {
        Vector3 velocity;
        float age, life, startSize, endSize;
        // Flipbook mode: the frames, the card that shows them and the world width of the widest frame.
        Sprite[] frames;
        SpriteRenderer card;
        ItemCard cardPlace;
        float frameWidth = 1f;
        Color tint = Color.white;

        static readonly Color[] FlameColors = { new Color(1f, 0.85f, 0.3f), new Color(1f, 0.55f, 0.1f), new Color(0.9f, 0.25f, 0.05f) };

        // Gear Revision D19: a rocket leaves a smoke puff every 0.05 s. Finished smoke cards are parked here (inactive)
        // and reused, instead of building a GameObject, SpriteRenderer, ItemCard and frames array per puff. Parked cards
        // stay under the world root they last flew in, so they go with it at the end of a round (a destroyed card is
        // skipped when popped).
        const int SmokePoolMax = 64;
        static readonly System.Collections.Generic.Stack<FlamePuff> smokePool = new System.Collections.Generic.Stack<FlamePuff>();
        static Sprite[] smokeFrames;
        bool pooledSmoke;
        // A31: the flamethrower's flame cards are parked and reused the same way (a held trigger fires 4 puffs a shot).
        const int FlamePoolMax = 48;
        static readonly System.Collections.Generic.Stack<FlamePuff> flamePool = new System.Collections.Generic.Stack<FlamePuff>();
        bool pooledFlame;

        /// <summary>Smoke cards parked for reuse (tests).</summary>
        public static int PooledSmoke { get { return smokePool.Count; } }
        /// <summary>Flamethrower flame cards parked for reuse (tests).</summary>
        public static int PooledFlames { get { return flamePool.Count; } }

        /// <summary>Drops every parked smoke and flame card from the pools (tests; the cards themselves stay where they are).</summary>
        public static void ClearSmokePool() { smokePool.Clear(); flamePool.Clear(); }

        /// <summary>A31: puffs per flamethrower shot, their life and end size (were 3, 0.35 s and 0.7: a thin stream).</summary>
        public const int BurstPuffs = 4;
        public const float BurstLife = 0.4f, BurstEndSize = 0.9f;

        /// <summary>One flamethrower shot: four puffs along the facing, reaching about <paramref name="range"/>.</summary>
        public static void Burst(Transform parent, Vector3 origin, Vector3 facing, float range)
        {
            if (parent == null) return;
            Vector3 dir = facing.sqrMagnitude > 1e-4f ? facing.normalized : Vector3.forward;
            Sprite[] flame = ItemSprites.FlameFrames;
            for (int i = 0; i < BurstPuffs; i++)
            {
                // fanned evenly across the cone (with jitter), so the four puffs fill it instead of bunching
                float spread = Mathf.Lerp(-15f, 15f, (i + Random.Range(0.15f, 0.85f)) / BurstPuffs);
                Vector3 d = Quaternion.Euler(0f, spread, 0f) * dir;
                Vector3 v = d * (range / BurstLife) * Random.Range(0.8f, 1.05f);
                Color c = FlameColors[i % FlameColors.Length];
                if (flame == null || flame.Length == 0) { Spawn(parent, origin + d * 0.2f, v, BurstLife, 0.15f, BurstEndSize, c, null); continue; }
                FlamePuff p = null;
                while (p == null && flamePool.Count > 0) p = flamePool.Pop();
                if (p == null)
                {
                    p = Spawn(parent, origin + d * 0.2f, v, BurstLife, 0.15f, BurstEndSize, c, flame);
                    p.pooledFlame = true;
                    continue;
                }
                p.Reuse(parent, origin + d * 0.2f, v, BurstLife, 0.15f, BurstEndSize, c, flame);
            }
        }

        /// <summary>Puts a parked card back in play with new motion, size, tint and frames.</summary>
        void Reuse(Transform parent, Vector3 at, Vector3 v, float lifeTime, float size0, float size1, Color c, Sprite[] f)
        {
            Transform t = transform;
            if (t.parent != parent) t.SetParent(parent, false);
            t.position = at;
            velocity = v;
            age = 0f;
            life = lifeTime;
            startSize = size0;
            endSize = size1;
            tint = c;
            if (frames != f)
            {
                frames = f;
                float w = 0f;
                foreach (Sprite s in f) if (s != null) w = Mathf.Max(w, s.bounds.size.x);
                frameWidth = w > 0f ? w : 1f;
            }
            card.sprite = f[0];
            card.color = c;
            cardPlace.size = size0 / frameWidth;
            gameObject.SetActive(true);
        }

        /// <summary>An explosion flash that swells to the blast radius.</summary>
        public static void Blast(Transform parent, Vector3 at, float radius, Color color)
        {
            if (parent == null) return;
            Sprite[] blast = ItemSprites.BlastFrames;
            if (blast.Length > 0)
            {
                // One flipbook carries the flash, fireball and smoke ring; the colour only warms or greens it a little
                // (a rocket's orange, a rotten avocado's splat green).
                Spawn(parent, at + Vector3.up * 0.4f, Vector3.zero, 0.5f, radius * 2f, radius * 2f, Color.Lerp(Color.white, color, 0.35f), blast);
                return;
            }
            Spawn(parent, at + Vector3.up * 0.4f, Vector3.zero, 0.35f, 0.3f, radius * 2f, color, null);
            Spawn(parent, at + Vector3.up * 0.5f, Vector3.zero, 0.25f, 0.2f, radius * 1.2f, Color.Lerp(color, Color.white, 0.5f), null);
        }

        /// <summary>A puff of smoke that drifts up and fades (a rocket's trail). Nothing without the fx_smoke sprite.</summary>
        public static void Smoke(Transform parent, Vector3 at)
        {
            Sprite s = ItemSprites.Smoke;
            if (parent == null || s == null) return;
            if (smokeFrames == null || smokeFrames[0] != s) smokeFrames = new[] { s };
            Vector3 v = Vector3.up * 0.6f + Random.insideUnitSphere * 0.2f;
            FlamePuff p = null;
            while (p == null && smokePool.Count > 0) p = smokePool.Pop();
            if (p == null)
            {
                p = Spawn(parent, at, v, 0.6f, 0.15f, 0.45f, Color.white, smokeFrames);
                p.pooledSmoke = true;
                return;
            }
            Transform t = p.transform;
            if (t.parent != parent) t.SetParent(parent, false);
            t.position = at;
            p.velocity = v;
            p.age = 0f;
            p.frames = smokeFrames;
            p.frameWidth = Mathf.Max(1e-4f, s.bounds.size.x);
            p.card.sprite = s;
            p.card.color = p.tint;
            p.cardPlace.size = p.startSize / p.frameWidth;
            p.gameObject.SetActive(true);
        }

        static FlamePuff Spawn(Transform parent, Vector3 at, Vector3 velocity, float life, float startSize, float endSize, Color c, Sprite[] frames)
        {
            FlamePuff p;
            if (frames != null && frames.Length > 0)
            {
                GameObject go = Art.Empty("FlamePuff", parent, at);
                p = go.AddComponent<FlamePuff>();
                GameObject cardGo = new GameObject("Card");
                cardGo.transform.SetParent(go.transform, false);
                p.card = cardGo.AddComponent<SpriteRenderer>();
                p.card.sprite = frames[0];
                p.card.color = c;
                p.cardPlace = cardGo.AddComponent<ItemCard>();
                p.cardPlace.depthBias = 0.3f;
                p.frames = frames;
                p.tint = c;
                float w = 0f;
                foreach (Sprite f in frames) if (f != null) w = Mathf.Max(w, f.bounds.size.x);
                p.frameWidth = w > 0f ? w : 1f;
            }
            else
            {
                GameObject go = Art.Prim(PrimitiveType.Sphere, "FlamePuff", parent, Vector3.zero, Vector3.one * startSize, c, false);
                go.transform.position = at;
                Renderer r = go.GetComponent<Renderer>();
                if (r != null) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; }
                p = go.AddComponent<FlamePuff>();
            }
            p.velocity = velocity;
            p.life = life;
            p.startSize = startSize;
            p.endSize = endSize;
            return p;
        }

        /// <summary>The flipbook frame shown at t (0..1 of the puff's life).</summary>
        public static int FrameAt(int frameCount, float t) { return Mathf.Clamp(Mathf.FloorToInt(t * frameCount), 0, Mathf.Max(0, frameCount - 1)); }

        void Update()
        {
            age += Time.deltaTime;
            float t = Mathf.Clamp01(age / life);
            transform.position += velocity * Time.deltaTime;
            if (card != null)
            {
                // The frames draw the swell and the burn-out; the card grows from start to end size and fades at the end.
                card.sprite = frames[FrameAt(frames.Length, t)];
                cardPlace.size = Mathf.Lerp(startSize, endSize, Mathf.Sqrt(t)) / frameWidth;
                Color c = tint;
                c.a = tint.a * (1f - Mathf.SmoothStep(0.75f, 1f, t));
                card.color = c;
            }
            else
            {
                // Swells quickly, then shrinks away as it burns out.
                float size = t < 0.6f ? Mathf.Lerp(startSize, endSize, t / 0.6f) : Mathf.Lerp(endSize, 0f, (t - 0.6f) / 0.4f);
                transform.localScale = Vector3.one * Mathf.Max(0.001f, size);
            }
            if (age < life) return;
            if (pooledSmoke && smokePool.Count < SmokePoolMax)
            {
                gameObject.SetActive(false);
                smokePool.Push(this);
            }
            else if (pooledFlame && flamePool.Count < FlamePoolMax)
            {
                gameObject.SetActive(false);
                flamePool.Push(this);
            }
            else Destroy(gameObject);
        }
    }
}
