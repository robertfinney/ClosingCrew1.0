using System.Collections.Generic;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>Day / night for a generated map: sun colour and strength, ambient light, and every street light.</summary>
    public class MapDayNight : MonoBehaviour
    {
        public Light sun;
        public bool night;
        public List<StreetLight> streetLights = new List<StreetLight>();
        public Color dayAmbient = new Color(0.42f, 0.4f, 0.36f);
        [Tooltip("Off in the game: the GameManager owns the sun and the sky; the map only switches its street lights.")]
        public bool controlEnvironment = true;
        public Color nightAmbient = new Color(0.1f, 0.11f, 0.16f);

        void OnEnable() { Apply(); }

        /// <summary>Night on or off; with <paramref name="fadeSeconds"/> the street lights fade up (or down) over that long.</summary>
        public void SetNight(bool on, float fadeSeconds = 0f)
        {
            night = on;
            Apply(fadeSeconds);
        }

        public void Apply() { Apply(0f); }

        public void Apply(float fadeSeconds)
        {
            if (controlEnvironment && sun != null)
            {
                sun.color = night ? new Color(0.45f, 0.55f, 0.85f) : new Color(1f, 0.86f, 0.66f);
                sun.intensity = night ? 0.12f : 1.1f;
                sun.transform.rotation = night ? Quaternion.Euler(35f, -60f, 0f) : Quaternion.Euler(50f, -30f, 0f);
            }
            if (controlEnvironment)
            {
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight = night ? nightAmbient : dayAmbient;
            }
            foreach (StreetLight l in streetLights) if (l != null) l.SetOn(night, fadeSeconds);
        }
    }
}
