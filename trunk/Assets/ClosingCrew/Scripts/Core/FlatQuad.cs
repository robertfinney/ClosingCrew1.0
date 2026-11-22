using UnityEngine;

namespace ClosingCrew
{
    /// <summary>A shared unit quad (1 x 1, centred, facing -Z, UV 0..1) for runtime effects; no collider.</summary>
    public static class FlatQuad
    {
        static Mesh mesh;

        public static Mesh Mesh
        {
            get
            {
                if (mesh != null) return mesh;
                mesh = new Mesh { name = "Flat Quad", hideFlags = HideFlags.DontSave };
                mesh.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) };
                mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
                mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
                mesh.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
