using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ClosingCrew
{
    /// <summary>
    /// Turns a voxel grid into a textured mesh: one quad per exposed voxel face (faces between two solid voxels are
    /// culled), each quad mapped to its material's atlas tile, so every block shows its own inked outline. Used for
    /// destructible building chunks at runtime and for the props baked by the map builder.
    /// </summary>
    public static class VoxelMesher
    {
        public delegate byte Sampler(int x, int y, int z);

        static readonly Vector3Int[] Dirs =
        {
            new Vector3Int(1, 0, 0), new Vector3Int(-1, 0, 0), new Vector3Int(0, 1, 0),
            new Vector3Int(0, -1, 0), new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1),
        };

        // Face corners in unit-voxel space, counter-clockwise seen from outside; uv order (0,0) (1,0) (1,1) (0,1).
        static readonly Vector3[][] Corners =
        {
            new[] { new Vector3(1, 0, 0), new Vector3(1, 0, 1), new Vector3(1, 1, 1), new Vector3(1, 1, 0) }, // +x
            new[] { new Vector3(0, 0, 1), new Vector3(0, 0, 0), new Vector3(0, 1, 0), new Vector3(0, 1, 1) }, // -x
            new[] { new Vector3(0, 1, 0), new Vector3(1, 1, 0), new Vector3(1, 1, 1), new Vector3(0, 1, 1) }, // +y
            new[] { new Vector3(0, 0, 1), new Vector3(1, 0, 1), new Vector3(1, 0, 0), new Vector3(0, 0, 0) }, // -y
            new[] { new Vector3(1, 0, 1), new Vector3(0, 0, 1), new Vector3(0, 1, 1), new Vector3(1, 1, 1) }, // +z
            new[] { new Vector3(0, 0, 0), new Vector3(1, 0, 0), new Vector3(1, 1, 0), new Vector3(0, 1, 0) }, // -z
        };

        /// <summary>The direction u runs along each side face (+x, -x, +y, -y, +z, -z), matching Corners.</summary>
        static readonly Vector3Int[] Right =
        {
            new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1), Vector3Int.zero, Vector3Int.zero, new Vector3Int(-1, 0, 0), new Vector3Int(1, 0, 0),
        };

        public class Buffers
        {
            public readonly List<Vector3> v = new List<Vector3>();
            public readonly List<Vector3> n = new List<Vector3>();
            public readonly List<Vector2> uv = new List<Vector2>();
            public readonly List<int> tri = new List<int>();
            public void Clear() { v.Clear(); n.Clear(); uv.Clear(); tri.Clear(); }
        }

        /// <summary>Appends the exposed faces of voxels [min, max) to b. sample may be called outside that range (neighbours).</summary>
        public static void Append(Buffers b, Sampler sample, Vector3Int min, Vector3Int max, Vector3 voxelSize, Vector3 origin)
        {
            for (int z = min.z; z < max.z; z++)
                for (int y = min.y; y < max.y; y++)
                    for (int x = min.x; x < max.x; x++)
                    {
                        byte m = sample(x, y, z);
                        if (m == VoxelPalette.Empty) continue;
                        VoxelTile top, side, bottom;
                        VoxelPalette.Faces(m, out top, out side, out bottom);
                        for (int f = 0; f < 6; f++)
                        {
                            Vector3Int d = Dirs[f];
                            if (sample(x + d.x, y + d.y, z + d.z) != VoxelPalette.Empty) continue;
                            VoxelTile tile = f == 2 ? top : f == 3 ? bottom : side;
                            Rect r = VoxelPalette.TileUV(tile);
                            int i0 = b.v.Count;
                            Vector3[] c = Corners[f];
                            for (int k = 0; k < 4; k++)
                            {
                                Vector3 lp = new Vector3((x + c[k].x) * voxelSize.x, (y + c[k].y) * voxelSize.y, (z + c[k].z) * voxelSize.z);
                                b.v.Add(lp + origin);
                                b.n.Add(d);
                            }
                            Vector2 span = f == 2 || f == 3 ? Vector2.zero : VoxelPalette.SideTileMetres(tile);
                            if (span.x <= 0f)
                            {
                                b.uv.Add(new Vector2(r.xMin, r.yMin)); b.uv.Add(new Vector2(r.xMax, r.yMin));
                                b.uv.Add(new Vector2(r.xMax, r.yMax)); b.uv.Add(new Vector2(r.xMin, r.yMax));
                            }
                            else
                            {
                                // Anchor the picture at the start of this run of same-material exposed faces (to the
                                // face's left and below), so a door, shelf or locker shows one whole picture (eval D5).
                                Vector3Int rgt = Right[f];
                                int kx = 0, ky = 0;
                                while (kx < 64 && sample(x - rgt.x * (kx + 1), y - rgt.y * (kx + 1), z - rgt.z * (kx + 1)) == m
                                       && sample(x - rgt.x * (kx + 1) + d.x, y + d.y, z - rgt.z * (kx + 1) + d.z) == VoxelPalette.Empty) kx++;
                                while (ky < 64 && sample(x, y - ky - 1, z) == m && sample(x + d.x, y - ky - 1 + d.y, z + d.z) == VoxelPalette.Empty) ky++;
                                float w = Mathf.Abs(Vector3.Dot(rgt, voxelSize)), h = voxelSize.y;
                                float s0 = (kx * w) % span.x, t0 = (ky * h) % span.y;
                                float u0 = s0 / span.x, u1 = Mathf.Min(1f, (s0 + w) / span.x);
                                float v0 = t0 / span.y, v1 = Mathf.Min(1f, (t0 + h) / span.y);
                                float ua = r.xMin + u0 * r.width, ub = r.xMin + u1 * r.width, va = r.yMin + v0 * r.height, vb = r.yMin + v1 * r.height;
                                b.uv.Add(new Vector2(ua, va)); b.uv.Add(new Vector2(ub, va));
                                b.uv.Add(new Vector2(ub, vb)); b.uv.Add(new Vector2(ua, vb));
                            }
                            b.tri.Add(i0); b.tri.Add(i0 + 2); b.tri.Add(i0 + 1);
                            b.tri.Add(i0); b.tri.Add(i0 + 3); b.tri.Add(i0 + 2);
                        }
                    }
        }

        public static Mesh ToMesh(Buffers b, Mesh into = null, string name = "Voxels")
        {
            Mesh m = into != null ? into : new Mesh { name = name };
            m.Clear();
            m.indexFormat = b.v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            m.SetVertices(b.v);
            m.SetNormals(b.n);
            m.SetUVs(0, b.uv);
            m.SetTriangles(b.tri, 0);
            m.RecalculateBounds();
            return m;
        }
    }
}
