using System.Collections.Generic;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>Street lights placed at an even interval along one road, lot edge or street.</summary>
    public class StreetLightRun : MonoBehaviour
    {
        public string label;
        public float spacing;
        public List<StreetLight> lights = new List<StreetLight>();
    }
}
