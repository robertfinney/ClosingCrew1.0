using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// LEV-65: a projectile's sprite (Item Generator Pipeline proj_&lt;Style&gt;, drawn pointing along +x). Visual only:
    /// it faces the camera and turns in the picture plane so the sprite points along the flight as seen on screen;
    /// thrown knives and rotten avocados tumble, and a rocket leaves puffs of smoke. Its parent Projectile moves it.
    /// </summary>
    public class ProjectileCard : MonoBehaviour
    {
        /// <summary>World direction of flight.</summary>
        public Vector3 travel = Vector3.forward;
        /// <summary>Tumble in the picture plane, degrees per second (0: flies straight).</summary>
        public float spin;
        /// <summary>Seconds between smoke puffs left behind (0: no trail).</summary>
        public float smokeEvery;

        public SpriteRenderer Renderer { get; private set; }
        float tumble, smokeAt;

        /// <summary>Builds the card under a projectile; null when the sprite is missing (the caller draws its primitive).</summary>
        public static ProjectileCard Build(Transform parent, Sprite sprite, Vector3 travel, float spin, float smokeEvery)
        {
            if (sprite == null || parent == null) return null;
            GameObject go = new GameObject("Look");
            go.transform.SetParent(parent, false);
            ProjectileCard c = go.AddComponent<ProjectileCard>();
            c.Renderer = go.AddComponent<SpriteRenderer>();
            c.Renderer.sprite = sprite;
            c.travel = travel;
            c.spin = spin;
            c.smokeEvery = smokeEvery;
            c.Face();
            return c;
        }

        /// <summary>The camera-facing rotation that points the sprite's +x along the flight on screen.</summary>
        public static Quaternion Facing(Camera cam, Vector3 travel, float extraRoll)
        {
            Quaternion view = cam != null ? cam.transform.rotation : Quaternion.Euler(40f, 45f, 0f);
            Vector3 right = view * Vector3.right, up = view * Vector3.up;
            float a = Mathf.Atan2(Vector3.Dot(travel, up), Vector3.Dot(travel, right)) * Mathf.Rad2Deg;
            return view * Quaternion.Euler(0f, 0f, a + extraRoll);
        }

        void Face() { transform.rotation = Facing(Camera.main, travel, tumble); }

        void LateUpdate()
        {
            tumble += spin * Time.deltaTime;
            Face();
            if (smokeEvery > 0f && Time.time >= smokeAt)
            {
                smokeAt = Time.time + smokeEvery;
                Transform world = transform.parent != null ? transform.parent.parent : null;
                if (world != null) FlamePuff.Smoke(world, transform.position - travel.normalized * 0.35f);
            }
        }
    }
}
