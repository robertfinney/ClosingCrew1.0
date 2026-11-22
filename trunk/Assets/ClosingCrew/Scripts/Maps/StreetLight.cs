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

        public bool IsOn { get { return lamp != null && lamp.enabled; } }

        public void SetOn(bool on)
        {
            if (lamp != null) lamp.enabled = on;
            if (head != null) head.sharedMaterial = on ? onMaterial : offMaterial;
            if (lamp != null && baseIntensity <= 0f) baseIntensity = lamp.intensity;
        }

        // About one lamp in twelve is a failing sodium lamp that stutters at night (Style Guide item v: juice).
        float baseIntensity, nextStutter, stutterUntil;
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
            if (lamp == null || !lamp.enabled || baseIntensity <= 0f || !Failing) return;
            float t = Time.time;
            if (t >= nextStutter)
            {
                stutterUntil = t + Random.Range(0.15f, 0.6f);
                nextStutter = t + Random.Range(2.5f, 9f);
            }
            lamp.intensity = t < stutterUntil ? baseIntensity * (Mathf.PerlinNoise(t * 35f, p0) > 0.5f ? 1f : 0.08f) : baseIntensity;
        }

        float p0 { get { return transform.position.x * 0.13f; } }
    }
}
