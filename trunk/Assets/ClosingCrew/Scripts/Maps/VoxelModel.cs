using UnityEngine;

namespace ClosingCrew
{
    /// <summary>A small voxel prop (desk, toilet, street light...) authored as boxes and baked to one mesh.
    /// The mesh pivot is the centre of the model's footprint at floor level.</summary>
    public class VoxelModel
    {
        public readonly Vector3 voxel;
        public readonly Vector3Int size;
        readonly byte[] data;

        public VoxelModel(float voxelSize, float sizeX, float sizeY, float sizeZ)
        {
            voxel = Vector3.one * voxelSize;
            size = new Vector3Int(Mathf.Max(1, Mathf.RoundToInt(sizeX / voxelSize)), Mathf.Max(1, Mathf.RoundToInt(sizeY / voxelSize)), Mathf.Max(1, Mathf.RoundToInt(sizeZ / voxelSize)));
            data = new byte[size.x * size.y * size.z];
        }

        public byte Get(int x, int y, int z)
        {
            if (x < 0 || y < 0 || z < 0 || x >= size.x || y >= size.y || z >= size.z) return VoxelPalette.Empty;
            return data[(z * size.y + y) * size.x + x];
        }

        /// <summary>Fills a box given in metres from the model's min corner (x, y, z) to (x + w, y + h, z + d).</summary>
        public VoxelModel Box(float x, float y, float z, float w, float h, float d, VoxelTile tile)
        {
            return Fill(x, y, z, w, h, d, VoxelPalette.M(tile));
        }

        public VoxelModel Clear(float x, float y, float z, float w, float h, float d)
        {
            return Fill(x, y, z, w, h, d, VoxelPalette.Empty);
        }

        VoxelModel Fill(float x, float y, float z, float w, float h, float d, byte m)
        {
            int x0 = Mathf.RoundToInt(x / voxel.x), y0 = Mathf.RoundToInt(y / voxel.y), z0 = Mathf.RoundToInt(z / voxel.z);
            int x1 = Mathf.Max(x0 + 1, Mathf.RoundToInt((x + w) / voxel.x)), y1 = Mathf.Max(y0 + 1, Mathf.RoundToInt((y + h) / voxel.y)), z1 = Mathf.Max(z0 + 1, Mathf.RoundToInt((z + d) / voxel.z));
            for (int k = Mathf.Max(0, z0); k < Mathf.Min(size.z, z1); k++)
                for (int j = Mathf.Max(0, y0); j < Mathf.Min(size.y, y1); j++)
                    for (int i = Mathf.Max(0, x0); i < Mathf.Min(size.x, x1); i++)
                        data[(k * size.y + j) * size.x + i] = m;
            return this;
        }

        public Vector3 Extent { get { return Vector3.Scale(size, voxel); } }

        public Mesh ToMesh(string name)
        {
            VoxelMesher.Buffers b = new VoxelMesher.Buffers();
            Vector3 e = Extent;
            VoxelMesher.Append(b, Get, Vector3Int.zero, size, voxel, new Vector3(-e.x * 0.5f, 0f, -e.z * 0.5f));
            return VoxelMesher.ToMesh(b, null, name);
        }
    }
}
