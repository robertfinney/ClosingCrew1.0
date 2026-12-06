using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// Trauma-based camera shake (Juice Artist, LEV-14b). <see cref="Shake"/> adds trauma (0..1); the visible shake is
    /// trauma squared, so small hits barely move the view and big ones kick hard, and trauma decays linearly at
    /// <see cref="DecayPerSecond"/>. Offsets come from Perlin noise (smooth, no per-frame allocations).
    /// It sits on the camera next to <see cref="CameraRig"/> and runs after it (execution order 1000): CameraRig sets
    /// the position from scratch every LateUpdate, so the screen-plane offset added here never accumulates. The small
    /// roll is undone and reapplied each frame because CameraRig only sets the rotation in Awake.
    /// Unscaled time, so it keeps shaking through hit-stop.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public class ScreenShake : MonoBehaviour
    {
        public static ScreenShake Instance { get; private set; }

        /// <summary>Largest offset at full trauma, in world units at the default zoom (scales with the ortho size).</summary>
        public const float MaxOffset = 0.35f;
        /// <summary>Largest roll at full trauma, in degrees.</summary>
        public const float MaxRoll = 1.5f;
        public const float DecayPerSecond = 1.5f;
        public const float Frequency = 22f;

        const string EnabledKey = "ClosingCrew.Options.ScreenShake";

        /// <summary>Settings-menu / accessibility toggle (saved).</summary>
        public static bool Enabled
        {
            get { return PlayerPrefs.GetInt(EnabledKey, 1) != 0; }
            set { PlayerPrefs.SetInt(EnabledKey, value ? 1 : 0); }
        }

        /// <summary>Current trauma 0..1.</summary>
        public float Trauma { get; private set; }
        /// <summary>The screen-plane offset applied this frame (for tests).</summary>
        public Vector3 Offset { get; private set; }

        Camera cam;
        float seed;
        float appliedRoll;

        public static void ResetStatics() { Instance = null; }

        /// <summary>Adds the shake to <paramref name="cam"/> (once).</summary>
        public static ScreenShake Ensure(Camera cam)
        {
            if (cam == null) return Instance;
            ScreenShake s = cam.GetComponent<ScreenShake>();
            if (s == null) s = cam.gameObject.AddComponent<ScreenShake>();
            return s;
        }

        /// <summary>Juice pass 2 (LEV-85) trauma presets. The visible shake is trauma squared times
        /// <see cref="MaxOffset"/>: 0.12 gives 0.005 units, 0.25 gives 0.02, 0.8 gives 0.22 (MaxOffset stays 0.35).</summary>
        public const float MeleeHit = 0.12f, ShotHit = 0.05f, Avocado = 0.25f, Rocket = 0.8f;

        /// <summary>Static shortcut: <see cref="MeleeHit"/> a landed melee hit (on the attacker's PC), 0.2-0.5 taking
        /// damage, 0.6 a car or wall breaking, <see cref="Rocket"/> a rocket blast, 1 the biggest explosions.</summary>
        public static void Add(float trauma)
        {
            if (Instance != null) Instance.Shake(trauma);
        }

        public void Shake(float trauma)
        {
            if (!Enabled) return;
            Trauma = Mathf.Clamp01(Trauma + Mathf.Max(0f, trauma));
        }

        void Awake()
        {
            Instance = this;
            cam = GetComponent<Camera>();
            seed = Random.value * 100f;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void LateUpdate()
        {
            // Undo last frame's roll first; the position needs no undo (CameraRig rewrote it this frame).
            if (appliedRoll != 0f)
            {
                transform.rotation = transform.rotation * Quaternion.Euler(0f, 0f, -appliedRoll);
                appliedRoll = 0f;
            }
            if (Trauma <= 0f) { Offset = Vector3.zero; return; }

            float dt = Time.unscaledDeltaTime;
            float shake = Trauma * Trauma;
            float t = Time.unscaledTime * Frequency;
            float zoom = cam != null && cam.orthographic ? cam.orthographicSize / CameraRig.DefaultOrthoSize : 1f;
            float x = (Mathf.PerlinNoise(seed, t) * 2f - 1f) * MaxOffset * zoom * shake;
            float y = (Mathf.PerlinNoise(seed + 17.3f, t) * 2f - 1f) * MaxOffset * zoom * shake;
            appliedRoll = (Mathf.PerlinNoise(seed + 41.7f, t) * 2f - 1f) * MaxRoll * shake;

            Offset = transform.right * x + transform.up * y;
            transform.position += Offset;
            transform.rotation = transform.rotation * Quaternion.Euler(0f, 0f, appliedRoll);

            Trauma = Mathf.Max(0f, Trauma - DecayPerSecond * dt);
        }
    }
}
