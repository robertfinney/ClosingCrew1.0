using System.Collections.Generic;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// A flattened cardboard box. Picked up by walking into it; delivered to the baler.
    /// </summary>
    public class Cardboard : MonoBehaviour
    {
        public static readonly List<Cardboard> All = new List<Cardboard>();

        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }

        public static Cardboard Spawn(Transform parent, Vector3 position)
        {
            position.y = 0f;
            GameObject go = Art.Empty("Cardboard", parent, position);
            go.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            Art.Box("Flat", go.transform, new Vector3(0f, 0.04f, 0f), new Vector3(1.0f, 0.06f, 0.8f), Art.Cardboard, false);
            return go.AddComponent<Cardboard>();
        }
    }
}
