using System.Collections.Generic;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// A block of voxels (ground, a building, a roof) stored as data and meshed into chunks at load time. Chunk meshes
    /// and colliders are generated (never saved), so a prefab stays small and every voxel can be removed at runtime
    /// (<see cref="DestructibleBuilding"/>). Voxel (x, y, z) occupies origin + (x, y, z) * voxelSize in local space.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public class VoxelVolume : MonoBehaviour
    {
        public Vector3Int size = new Vector3Int(16, 8, 16);
        public Vector3 voxelSize = Vector3.one * 0.5f;
        public Vector3 origin;
        public Material material;
        public bool colliders = true;
        public int chunkSize = 16;
        [HideInInspector] public byte[] voxels;

        readonly Dictionary<Vector3Int, GameObject> chunks = new Dictionary<Vector3Int, GameObject>();
        readonly HashSet<Vector3Int> dirty = new HashSet<Vector3Int>();
        static readonly VoxelMesher.Buffers buffers = new VoxelMesher.Buffers();

        public int Count { get { return voxels != null ? voxels.Length : 0; } }

        public void Allocate(Vector3Int s, Vector3 voxel, Vector3 localOrigin)
        {
            size = s;
            voxelSize = voxel;
            origin = localOrigin;
            voxels = new byte[s.x * s.y * s.z];
        }

        public bool InBounds(int x, int y, int z) { return x >= 0 && y >= 0 && z >= 0 && x < size.x && y < size.y && z < size.z; }

        public byte Get(int x, int y, int z)
        {
            if (voxels == null || !InBounds(x, y, z)) return VoxelPalette.Empty;
            return voxels[(z * size.y + y) * size.x + x];
        }

        public void Set(int x, int y, int z, byte m)
        {
            if (voxels == null || !InBounds(x, y, z)) return;
            voxels[(z * size.y + y) * size.x + x] = m;
            MarkDirty(x, y, z);
        }

        /// <summary>Fills voxels [min, max) (clamped) with a material.</summary>
        public void Fill(Vector3Int min, Vector3Int max, byte m)
        {
            for (int z = Mathf.Max(0, min.z); z < Mathf.Min(size.z, max.z); z++)
                for (int y = Mathf.Max(0, min.y); y < Mathf.Min(size.y, max.y); y++)
                    for (int x = Mathf.Max(0, min.x); x < Mathf.Min(size.x, max.x); x++)
                        voxels[(z * size.y + y) * size.x + x] = m;
        }

        public int SolidCount(int minY = 0)
        {
            int n = 0;
            if (voxels == null) return 0;
            for (int z = 0; z < size.z; z++)
                for (int y = minY; y < size.y; y++)
                    for (int x = 0; x < size.x; x++)
                        if (voxels[(z * size.y + y) * size.x + x] != VoxelPalette.Empty) n++;
            return n;
        }

        public Vector3 VoxelCenterLocal(int x, int y, int z)
        {
            return origin + Vector3.Scale(new Vector3(x + 0.5f, y + 0.5f, z + 0.5f), voxelSize);
        }

        public Vector3Int LocalToVoxel(Vector3 local)
        {
            Vector3 v = local - origin;
            return new Vector3Int(Mathf.FloorToInt(v.x / voxelSize.x), Mathf.FloorToInt(v.y / voxelSize.y), Mathf.FloorToInt(v.z / voxelSize.z));
        }

        public Bounds LocalBounds { get { Vector3 s = Vector3.Scale(size, voxelSize); return new Bounds(origin + s * 0.5f, s); } }

        void MarkDirty(int x, int y, int z)
        {
            Vector3Int c = new Vector3Int(x / chunkSize, y / chunkSize, z / chunkSize);
            dirty.Add(c);
            // Neighbouring chunks re-cull the faces they share with this voxel.
            if (x % chunkSize == 0) dirty.Add(c + Vector3Int.left);
            if (x % chunkSize == chunkSize - 1) dirty.Add(c + Vector3Int.right);
            if (y % chunkSize == 0) dirty.Add(c + Vector3Int.down);
            if (y % chunkSize == chunkSize - 1) dirty.Add(c + Vector3Int.up);
            if (z % chunkSize == 0) dirty.Add(c + new Vector3Int(0, 0, -1));
            if (z % chunkSize == chunkSize - 1) dirty.Add(c + new Vector3Int(0, 0, 1));
        }

        void OnEnable() { Rebuild(); }

        void OnDisable() { ClearChunks(); }

        void LateUpdate()
        {
            if (dirty.Count > 0) FlushDirty();
        }

        /// <summary>Re-meshes every chunk that changed since the last flush (called automatically each frame).</summary>
        public void FlushDirty()
        {
            List<Vector3Int> todo = new List<Vector3Int>(dirty);
            dirty.Clear();
            foreach (Vector3Int c in todo) BuildChunk(c);
        }

        public void Rebuild()
        {
            ClearChunks();
            dirty.Clear();
            if (voxels == null || voxels.Length != size.x * size.y * size.z) return;
            for (int cz = 0; cz * chunkSize < size.z; cz++)
                for (int cy = 0; cy * chunkSize < size.y; cy++)
                    for (int cx = 0; cx * chunkSize < size.x; cx++)
                        BuildChunk(new Vector3Int(cx, cy, cz));
        }

        public void ClearChunks()
        {
            foreach (GameObject g in chunks.Values)
            {
                if (g == null) continue;
                MeshFilter mf = g.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null) DestroyObj(mf.sharedMesh);
                DestroyObj(g);
            }
            chunks.Clear();
            // Chunks left over from a domain reload / prefab edit.
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                Transform t = transform.GetChild(i);
                if (t.name.StartsWith("Chunk ")) DestroyObj(t.gameObject);
            }
        }

        static void DestroyObj(Object o)
        {
            if (Application.isPlaying) Destroy(o);
            else DestroyImmediate(o);
        }

        public int ChunkCount { get { return chunks.Count; } }

        void BuildChunk(Vector3Int c)
        {
            if (c.x < 0 || c.y < 0 || c.z < 0 || c.x * chunkSize >= size.x || c.y * chunkSize >= size.y || c.z * chunkSize >= size.z) return;
            Vector3Int min = c * chunkSize;
            Vector3Int max = Vector3Int.Min(min + Vector3Int.one * chunkSize, size);
            buffers.Clear();
            VoxelMesher.Append(buffers, Get, min, max, voxelSize, origin);
            GameObject go;
            chunks.TryGetValue(c, out go);
            if (buffers.v.Count == 0)
            {
                if (go != null)
                {
                    MeshFilter mf0 = go.GetComponent<MeshFilter>();
                    if (mf0 != null && mf0.sharedMesh != null) DestroyObj(mf0.sharedMesh);
                    DestroyObj(go);
                }
                chunks.Remove(c);
                return;
            }
            if (go == null)
            {
                go = new GameObject("Chunk " + c.x + "," + c.y + "," + c.z);
                go.hideFlags = HideFlags.DontSave | HideFlags.NotEditable;
                go.layer = gameObject.layer;
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>();
                MeshRenderer r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = material;
                chunks[c] = go;
            }
            MeshFilter mf = go.GetComponent<MeshFilter>();
            Mesh mesh = mf.sharedMesh;
            if (mesh == null) { mesh = new Mesh { name = name + " " + go.name, hideFlags = HideFlags.DontSave }; }
            VoxelMesher.ToMesh(buffers, mesh);
            mf.sharedMesh = mesh;
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr.sharedMaterial != material) mr.sharedMaterial = material;
            if (colliders)
            {
                MeshCollider mc = go.GetComponent<MeshCollider>();
                if (mc == null) mc = go.AddComponent<MeshCollider>();
                mc.sharedMesh = null;
                mc.sharedMesh = mesh;
            }
        }

        /// <summary>The renderers of the generated chunks (review toggles, captures).</summary>
        public IEnumerable<MeshRenderer> ChunkRenderers()
        {
            foreach (GameObject g in chunks.Values) if (g != null) yield return g.GetComponent<MeshRenderer>();
        }
    }
}
