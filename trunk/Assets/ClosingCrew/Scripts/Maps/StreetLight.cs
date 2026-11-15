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
        }
    }
}
