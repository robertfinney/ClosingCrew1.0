using System.Collections.Generic;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>Marks an area (local box centred on this transform) with what it is.</summary>
    public class MapRoom : MonoBehaviour
    {
        public MapRoomKind kind;
        public string label;
        public Vector3 size = Vector3.one;

        public Bounds WorldBounds
        {
            get
            {
                Vector3 s = transform.rotation * size;
                return new Bounds(transform.position, new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z)));
            }
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.7f, 0.2f, 0.6f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(Vector3.zero, size);
        }
    }
}
