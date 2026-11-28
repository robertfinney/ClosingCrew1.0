using System.Collections.Generic;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>A street light: an emissive head and a spot light that switch on at night (MapDayNight).</summary>
    public class StreetLight : MonoBehaviour
    {
        public Light lamp;
        public MeshRenderer head;
        public Material offMaterial, onMaterial;
        /// <summary>The lamp's full night brightness, saved with the map. The Light's own intensity is dimmed to 0 by day,
        /// and the map builder saves the map by day, so the full value can't be read back from the Light.</summary>
        public float fullIntensity = DefaultIntensity;
        /// <summary>Sodium street lamp brightness (URP physical falloff: about 3 at the ground 6 m below).</summary>
        public const float DefaultIntensity = 130f;

        /// <summary>Switched on (it may still be fading up).</summary>
        public bool IsOn { get { return lamp != null && lit; } }

        bool lit;
        float level = -1f; // 0 dark .. 1 full; below 0 until the first SetOn
        float fadeSeconds;

        /// <summary>On or off; with <paramref name="fade"/> the lamp fades over that many seconds (the head glows from halfway).</summary>
        public void SetOn(bool on, float fade = 0f)
        {
            if (fullIntensity <= 0f) fullIntensity = lamp != null && lamp.intensity > 0f ? lamp.intensity : DefaultIntensity;
            lit = on;
            fadeSeconds = fade;
            if (fade <= 0f || level < 0f) level = on ? 1f : 0f;
            ApplyLevel(1f);
        }

        void ApplyLevel(float stutter)
        {
            if (lamp != null)
            {
                lamp.enabled = level > 0f;
                lamp.intensity = fullIntensity * Mathf.Max(0f, level) * stutter;
            }
            if (head != null) head.sharedMaterial = level >= 0.5f || (lit && fadeSeconds <= 0f) ? onMaterial : offMaterial;
        }

        // About one lamp in twelve is a failing sodium lamp that stutters at night (Style Guide item v: juice).
        float nextStutter, stutterUntil;
        public bool IsFailing => Failing;
        bool Failing
        {
            get
            {
                Vector3 p = transform.position;
                return (Mathf.Abs(Mathf.RoundToInt(p.x * 7.3f + p.z * 3.1f)) % 12) == 5;
            }
        }

        void Update()
        {
            if (lamp == null || fullIntensity <= 0f || level < 0f) return;
            float target = lit ? 1f : 0f;
            bool fading = level != target;
            if (fading) level = fadeSeconds > 0f ? Mathf.MoveTowards(level, target, Time.deltaTime / fadeSeconds) : target;
            float stutter = 1f;
            if (lit && Failing)
            {
                float t = Time.time;
                if (t >= nextStutter)
                {
                    stutterUntil = t + Random.Range(0.15f, 0.6f);
                    nextStutter = t + Random.Range(2.5f, 9f);
                }
                if (t < stutterUntil) stutter = Mathf.PerlinNoise(t * 35f, p0) > 0.5f ? 1f : 0.08f;
            }
            else if (!fading) return;
            ApplyLevel(stutter);
        }

        float p0 { get { return transform.position.x * 0.13f; } }
    }
}
