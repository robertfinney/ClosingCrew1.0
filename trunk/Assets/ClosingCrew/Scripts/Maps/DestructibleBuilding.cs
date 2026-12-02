using System.Collections.Generic;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// Makes a voxel building destructible (Map Generator Pipeline). <see cref="DamageAt"/> blasts the voxels inside a
    /// sphere out of the walls as falling debris; any blocks left without support (nothing under them connecting to the
    /// floor) fall too. When the building's integrity drops below <see cref="collapseIntegrity"/> it collapses: every
    /// remaining wall voxel comes down. The floor layers never break. Dependent volumes (a house's roof) collapse with it.
    /// </summary>
    [RequireComponent(typeof(VoxelVolume))]
    public class DestructibleBuilding : MonoBehaviour
    {
        public string buildingName = "Building";
        [Tooltip("Voxel layers at the bottom that never break (the floor slab).")]
        public int floorLayers = 1;
        [Range(0f, 1f)] public float collapseIntegrity = 0.45f;
        [Tooltip("Volumes that come down when this one collapses (e.g. the roof on a house's walls).")]
        public List<DestructibleBuilding> dependents = new List<DestructibleBuilding>();
        [Tooltip("Most debris blocks one blast can throw (the rest just vanish).")]
        public int maxDebrisPerBlast = 40;
        public float debrisLifetime = 4f;
        [SerializeField] int initialSolid;

        public VoxelVolume Volume { get { return volume != null ? volume : (volume = GetComponent<VoxelVolume>()); } }
        public bool Collapsed { get; private set; }
        public int InitialSolid { get { return initialSolid; } }

        /// <summary>Remaining fraction of the destructible (non-floor) voxels.</summary>
        public float Integrity
        {
            get { return initialSolid > 0 ? Volume.SolidCount(floorLayers) / (float)initialSolid : 1f; }
        }

        public event System.Action<DestructibleBuilding, int> Damaged;
        public event System.Action<DestructibleBuilding> CollapsedEvent;

        VoxelVolume volume;
        static readonly Dictionary<byte, Mesh> debrisMeshes = new Dictionary<byte, Mesh>();

        /// <summary>Counts the destructible voxels (call once the building is generated).</summary>
        public void Snapshot() { initialSolid = Volume.SolidCount(floorLayers); }

        /// <summary>Blasts a sphere (world space) out of the building. Returns how many voxels came down.</summary>
        public int DamageAt(Vector3 worldPoint, float radius)
        {
            if (Collapsed || Volume.voxels == null) return 0;
            VoxelVolume v = Volume;
            Vector3 local = transform.InverseTransformPoint(worldPoint);
            Vector3Int c = v.LocalToVoxel(local);
            int rx = Mathf.CeilToInt(radius / v.voxelSize.x), ry = Mathf.CeilToInt(radius / v.voxelSize.y), rz = Mathf.CeilToInt(radius / v.voxelSize.z);
            List<Vector3Int> removed = new List<Vector3Int>();
            List<byte> mats = new List<byte>();
            for (int z = c.z - rz; z <= c.z + rz; z++)
                for (int y = Mathf.Max(floorLayers, c.y - ry); y <= c.y + ry; y++)
                    for (int x = c.x - rx; x <= c.x + rx; x++)
                    {
                        byte m = v.Get(x, y, z);
                        if (m == VoxelPalette.Empty) continue;
                        if ((v.VoxelCenterLocal(x, y, z) - local).magnitude > radius) continue;
                        removed.Add(new Vector3Int(x, y, z));
                        mats.Add(m);
                    }
            foreach (Vector3Int p in removed) v.Set(p.x, p.y, p.z, VoxelPalette.Empty);
            int n = removed.Count;
            if (n > 0) n += DropUnsupported(removed, mats);
            if (n == 0) return 0;
            SpawnDebris(removed, mats, worldPoint);
            if (Damaged != null) Damaged(this, n);
            if (Integrity < collapseIntegrity) Collapse();
            return n;
        }

        /// <summary>Removes every voxel no longer connected to the floor (through face neighbours). Returns the count.</summary>
        int DropUnsupported(List<Vector3Int> removed, List<byte> mats)
        {
            VoxelVolume v = Volume;
            Vector3Int s = v.size;
            bool[] supported = new bool[s.x * s.y * s.z];
            Queue<Vector3Int> q = new Queue<Vector3Int>();
            for (int z = 0; z < s.z; z++)
                for (int x = 0; x < s.x; x++)
                    for (int y = 0; y < Mathf.Min(floorLayers + 1, s.y); y++)
                        if (v.Get(x, y, z) != VoxelPalette.Empty) { supported[(z * s.y + y) * s.x + x] = true; q.Enqueue(new Vector3Int(x, y, z)); }
            Vector3Int[] nb = { Vector3Int.right, Vector3Int.left, Vector3Int.up, Vector3Int.down, new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1) };
            while (q.Count > 0)
            {
                Vector3Int p = q.Dequeue();
                for (int i = 0; i < 6; i++)
                {
                    Vector3Int o = p + nb[i];
                    if (!v.InBounds(o.x, o.y, o.z)) continue;
                    int idx = (o.z * s.y + o.y) * s.x + o.x;
                    if (supported[idx] || v.Get(o.x, o.y, o.z) == VoxelPalette.Empty) continue;
                    supported[idx] = true;
                    q.Enqueue(o);
                }
            }
            int n = 0;
            for (int z = 0; z < s.z; z++)
                for (int y = floorLayers; y < s.y; y++)
                    for (int x = 0; x < s.x; x++)
                    {
                        byte m = v.Get(x, y, z);
                        if (m == VoxelPalette.Empty || supported[(z * s.y + y) * s.x + x]) continue;
                        v.Set(x, y, z, VoxelPalette.Empty);
                        removed.Add(new Vector3Int(x, y, z));
                        mats.Add(m);
                        n++;
                    }
            return n;
        }

        /// <summary>A copy of the voxels as they are now (for <see cref="RestoreVoxels"/>).</summary>
        public byte[] CopyVoxels() { return Volume.voxels != null ? (byte[])Volume.voxels.Clone() : null; }

        /// <summary>Puts back voxels saved by <see cref="CopyVoxels"/> (a repair): the walls are rebuilt as they were.</summary>
        public void RestoreVoxels(byte[] saved)
        {
            VoxelVolume v = Volume;
            if (saved == null || v.voxels == null || saved.Length != v.voxels.Length) return;
            System.Array.Copy(saved, v.voxels, saved.Length);
            Collapsed = false;
            v.Rebuild();
        }

        /// <summary>Brings the whole building down (every non-floor voxel), and its dependents.</summary>
        public void Collapse()
        {
            if (Collapsed) return;
            Collapsed = true;
            VoxelVolume v = Volume;
            List<Vector3Int> removed = new List<Vector3Int>();
            List<byte> mats = new List<byte>();
            for (int z = 0; z < v.size.z; z++)
                for (int y = floorLayers; y < v.size.y; y++)
                    for (int x = 0; x < v.size.x; x++)
                    {
                        byte m = v.Get(x, y, z);
                        if (m == VoxelPalette.Empty) continue;
                        v.Set(x, y, z, VoxelPalette.Empty);
                        removed.Add(new Vector3Int(x, y, z));
                        mats.Add(m);
                    }
            SpawnDebris(removed, mats, transform.TransformPoint(v.LocalBounds.center), maxDebrisPerBlast * 3);
            foreach (DestructibleBuilding d in dependents) if (d != null) d.Collapse();
            if (CollapsedEvent != null) CollapsedEvent(this);
        }

        void SpawnDebris(List<Vector3Int> cells, List<byte> mats, Vector3 blastWorld, int max = -1)
        {
            if (!Application.isPlaying || cells.Count == 0) return;
            if (max < 0) max = maxDebrisPerBlast;
            int step = Mathf.Max(1, cells.Count / Mathf.Max(1, max));
            VoxelVolume v = Volume;
            Transform parent = DebrisRoot();
            for (int i = 0; i < cells.Count; i += step)
            {
                Vector3Int p = cells[i];
                GameObject g = new GameObject("Debris");
                g.transform.SetParent(parent, false);
                g.transform.position = transform.TransformPoint(v.VoxelCenterLocal(p.x, p.y, p.z));
                g.transform.rotation = transform.rotation;
                g.transform.localScale = Vector3.Scale(v.voxelSize, transform.lossyScale) * 0.9f;
                g.AddComponent<MeshFilter>().sharedMesh = DebrisMesh(mats[i]);
                g.AddComponent<MeshRenderer>().sharedMaterial = v.material;
                g.AddComponent<BoxCollider>();
                Rigidbody rb = g.AddComponent<Rigidbody>();
                rb.mass = 0.5f;
                Vector3 push = g.transform.position - blastWorld;
                rb.AddForce(push.normalized * Random.Range(1.5f, 4f) + Vector3.up * Random.Range(1f, 3f), ForceMode.VelocityChange);
                rb.AddTorque(Random.insideUnitSphere * 4f, ForceMode.VelocityChange);
                Destroy(g, debrisLifetime + Random.Range(0f, 1f));
            }
        }

        Transform debrisRoot;

        Transform DebrisRoot()
        {
            if (debrisRoot == null)
            {
                debrisRoot = new GameObject(buildingName + " Debris").transform;
                debrisRoot.SetParent(transform.parent, false);
            }
            return debrisRoot;
        }

        /// <summary>A unit voxel (centred) textured with a material, shared by all debris of that material.</summary>
        static Mesh DebrisMesh(byte material)
        {
            Mesh m;
            if (debrisMeshes.TryGetValue(material, out m) && m != null) return m;
            VoxelMesher.Buffers b = new VoxelMesher.Buffers();
            VoxelMesher.Append(b, (x, y, z) => x == 0 && y == 0 && z == 0 ? material : VoxelPalette.Empty, Vector3Int.zero, Vector3Int.one, Vector3.one, -Vector3.one * 0.5f);
            m = VoxelMesher.ToMesh(b, null, "Debris " + material);
            debrisMeshes[material] = m;
            return m;
        }
    }
}
