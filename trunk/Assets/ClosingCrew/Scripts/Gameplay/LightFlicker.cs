using UnityEngine;

namespace ClosingCrew
{
    /// <summary>Perlin flicker for small effect lights (shock bolts, fire). No allocations.</summary>
    public class LightFlicker : MonoBehaviour
    {
        public float baseIntensity = 3f;
        public float amount = 0.35f;
        public float speed = 18f;
        Light l;
        float seed;

        void Awake() { l = GetComponent<Light>(); seed = Random.value * 100f; }

        void Update()
        {
            if (l != null) l.intensity = baseIntensity * (1f - amount + amount * 2f * Mathf.PerlinNoise(Time.time * speed, seed));
        }
    }
}
