using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ClosingCrew
{
    /// <summary>
    /// The art of the lot props the game spawns at runtime (shopping carts, product pallets, the alien ship, the rival
    /// store's van), built from the voxel map's own atlas tiles so they match the lot around them: every block shows its
    /// tile's inked outline (Style Guide item f). Replaces the old cube / sphere / cylinder placeholders (LEV-69).
    /// Meshes are generated once and shared; a part keeps the old placeholder's name and transform, so game code and
    /// tests that find parts by name, or read a part's local box, see the same thing as before.
    /// </summary>
    public static class LotPropArt
    {
        static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
        static readonly Dictionary<Color, Material> tints = new Dictionary<Color, Material>();
        static readonly Dictionary<string, Material> fxMaterials = new Dictionary<string, Material>();

        public static void ResetStatics()
        {
            tints.Clear();
            fxMaterials.Clear();
        }

        /// <summary>The voxel atlas material, or null when no map set is built (the flat fallback colour is used).</summary>
        public static Material Atlas
        {
            get
            {
                MapPrefabSet set = MapPrefabSet.Load();
                return set != null ? set.Atlas : null;
            }
        }

        /// <summary>The atlas, or a flat colour without it.</summary>
        public static Material AtlasOr(Color fallback)
        {
            Material a = Atlas;
            return a != null ? a : Art.Mat(fallback);
        }

        /// <summary>The atlas multiplied by a colour (the rival van's red sign panels, the ship's green dome).</summary>
        public static Material Tinted(Color c)
        {
            Material m;
            if (tints.TryGetValue(c, out m) && m != null) return m;
            Material a = Atlas;
            if (a == null) return Art.Mat(c);
            m = new Material(a) { name = "Lot Prop Tint " + ColorUtility.ToHtmlStringRGB(c), hideFlags = HideFlags.DontSave };
            Art.SetColor(m, c);
            tints[c] = m;
            return m;
        }

        /// <summary>A shared alpha-blended effect material (ClosingCrewParticleAlpha: texture x vertex colour), or null.</summary>
        public static Material Fx(string name, Texture texture)
        {
            Material m;
            if (fxMaterials.TryGetValue(name, out m) && m != null) return m;
            Shader sh = Resources.Load<Shader>("ClosingCrewParticleAlpha");
            if (sh == null) return null;
            m = new Material(sh) { name = "Lot Fx " + name, hideFlags = HideFlags.DontSave };
            m.SetTexture("_MainTex", texture != null ? texture : Texture2D.whiteTexture);
            m.SetFloat("_Boost", 1.3f);
            fxMaterials[name] = m;
            return m;
        }

        /// <summary>A mesh built once and shared by every copy of the prop.</summary>
        public static Mesh Cached(string key, Func<Mesh> build)
        {
            Mesh m;
            if (!meshes.TryGetValue(key, out m) || m == null) meshes[key] = m = build();
            return m;
        }

        /// <summary>A drawn part: a child with its own mesh and material and no collider.</summary>
        public static GameObject Part(string name, Transform parent, Vector3 localPos, Vector3 localScale, Mesh mesh, Material mat)
        {
            GameObject go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            return go;
        }

        public static GameObject Part(string name, Transform parent, Vector3 localPos, Mesh mesh, Material mat)
        {
            return Part(name, parent, localPos, Vector3.one, mesh, mat);
        }

        /// <summary>Swaps a part's mesh (damage states).</summary>
        public static void SetMesh(Transform part, Mesh mesh)
        {
            if (part == null) return;
            MeshFilter f = part.GetComponent<MeshFilter>();
            if (f != null) f.sharedMesh = mesh;
        }

        // ------------------------------------------------------------------ mesh building

        /// <summary>
        /// Collects voxel models and single blocks into one mesh, every face mapped to its atlas tile like the map's
        /// voxels (top / side / bottom tiles from <see cref="VoxelPalette.Faces"/>).
        /// </summary>
        public class Builder
        {
            readonly VoxelMesher.Buffers b = new VoxelMesher.Buffers();
            readonly List<Color> colors = new List<Color>();

            /// <summary>Adds a voxel model with its min corner at <paramref name="min"/>.</summary>
            public Builder Model(VoxelModel m, Vector3 min)
            {
                VoxelMesher.Append(b, m.Get, Vector3Int.zero, m.size, m.voxel, min);
                return this;
            }

            /// <summary>Adds a voxel model with its footprint centred on <paramref name="floorCentre"/> (the MapProps pivot).</summary>
            public Builder ModelCentred(VoxelModel m, Vector3 floorCentre)
            {
                Vector3 e = m.Extent;
                return Model(m, floorCentre - new Vector3(e.x * 0.5f, 0f, e.z * 0.5f));
            }

            /// <summary>One block from min to min + size, one whole tile on each face (the tile's ink frames the block).</summary>
            public Builder Block(Vector3 min, Vector3 size, VoxelTile tile)
            {
                return Block(min, size, tile, Quaternion.identity, Vector3.zero);
            }

            /// <summary>A block turned by <paramref name="rot"/> about <paramref name="pivot"/> (knocked-over boxes, splinters).</summary>
            public Builder Block(Vector3 min, Vector3 size, VoxelTile tile, Quaternion rot, Vector3 pivot)
            {
                VoxelTile top, side, bottom;
                VoxelPalette.Faces(VoxelPalette.M(tile), out top, out side, out bottom);
                Vector3 max = min + size;
                Vector3[] c =
                {
                    new Vector3(min.x, min.y, min.z), new Vector3(max.x, min.y, min.z), new Vector3(max.x, max.y, min.z), new Vector3(min.x, max.y, min.z),
                    new Vector3(min.x, min.y, max.z), new Vector3(max.x, min.y, max.z), new Vector3(max.x, max.y, max.z), new Vector3(min.x, max.y, max.z),
                };
                for (int i = 0; i < 8; i++) c[i] = pivot + rot * (c[i] - pivot);
                Face(c[1], c[5], c[6], c[2], rot * Vector3.right, side);    // +x
                Face(c[4], c[0], c[3], c[7], rot * Vector3.left, side);     // -x
                Face(c[3], c[2], c[6], c[7], rot * Vector3.up, top);        // +y
                Face(c[4], c[5], c[1], c[0], rot * Vector3.down, bottom);   // -y
                Face(c[5], c[4], c[7], c[6], rot * Vector3.forward, side);  // +z
                Face(c[0], c[1], c[2], c[3], rot * Vector3.back, side);     // -z
                return this;
            }

            /// <summary>A quad a, b, c, d (counter-clockwise seen from outside, uv (0,0) (1,0) (1,1) (0,1)) on one tile.</summary>
            public Builder Face(Vector3 a, Vector3 bb, Vector3 c, Vector3 d, Vector3 normal, VoxelTile tile)
            {
                Rect r = VoxelPalette.TileUV(tile);
                Quad(a, bb, c, d, normal, new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMax), Color.white, Color.white);
                return this;
            }

            /// <summary>A quad with explicit uv corners and a vertex colour from bottom (a, b) to top (c, d): effects.</summary>
            public Builder Quad(Vector3 a, Vector3 bb, Vector3 c, Vector3 d, Vector3 normal, Vector2 uvMin, Vector2 uvMax, Color bottom, Color top)
            {
                int i0 = b.v.Count;
                b.v.Add(a); b.v.Add(bb); b.v.Add(c); b.v.Add(d);
                for (int k = 0; k < 4; k++) b.n.Add(normal);
                b.uv.Add(new Vector2(uvMin.x, uvMin.y)); b.uv.Add(new Vector2(uvMax.x, uvMin.y));
                b.uv.Add(new Vector2(uvMax.x, uvMax.y)); b.uv.Add(new Vector2(uvMin.x, uvMax.y));
                PadColors(i0);
                colors.Add(bottom); colors.Add(bottom); colors.Add(top); colors.Add(top);
                b.tri.Add(i0); b.tri.Add(i0 + 2); b.tri.Add(i0 + 1);
                b.tri.Add(i0); b.tri.Add(i0 + 3); b.tri.Add(i0 + 2);
                return this;
            }

            void PadColors(int count)
            {
                while (colors.Count < count) colors.Add(Color.white);
            }

            public Mesh ToMesh(string name)
            {
                Mesh m = VoxelMesher.ToMesh(b, null, name);
                if (colors.Count > 0)
                {
                    PadColors(b.v.Count);
                    m.SetColors(colors);
                }
                return m;
            }

            /// <summary>The mesh mapped so <paramref name="box"/> fills the unit cube (-0.5..0.5): a part that keeps the
            /// old placeholder cube's local position and scale draws exactly inside the cube's old box.</summary>
            public Mesh ToUnitMesh(string name, Bounds box)
            {
                Vector3 c = box.center, s = box.size;
                for (int i = 0; i < b.v.Count; i++)
                {
                    Vector3 v = b.v[i] - c;
                    b.v[i] = new Vector3(v.x / s.x, v.y / s.y, v.z / s.z);
                }
                return ToMesh(name);
            }
        }

        /// <summary>The bounds of a voxel model laid with its min corner at the origin.</summary>
        public static Bounds ModelBox(VoxelModel m)
        {
            return new Bounds(m.Extent * 0.5f, m.Extent);
        }

        /// <summary>Sets voxel (i, j, k) of a model (in voxel units).</summary>
        public static void Voxel(VoxelModel m, int i, int j, int k, VoxelTile tile)
        {
            Vector3 v = m.voxel;
            m.Box(i * v.x, j * v.y, k * v.z, v.x, v.y, v.z, tile);
        }
    }

    /// <summary>What a broken-down <see cref="ProductPallet"/> leaves on the lot: split planks and wrap shreds that lie
    /// there a few seconds, then sink away. Look only: no collider, not networked (each machine spawns its own).</summary>
    public class PalletDebris : MonoBehaviour
    {
        public const float Lifetime = 5f, SinkTime = 1f;
        float age;
        Transform planks;

        public static PalletDebris Spawn(Transform parent, Vector3 position, Quaternion rotation)
        {
            GameObject go = Art.Empty("PalletDebris", parent, position);
            go.transform.rotation = rotation;
            PalletDebris d = go.AddComponent<PalletDebris>();
            d.planks = LotPropArt.Part("Planks", go.transform, Vector3.zero, LotPropModels.PalletDebris(), LotPropArt.AtlasOr(Art.Brown)).transform;
            return d;
        }

        void Update()
        {
            age += Time.deltaTime;
            float sink = Mathf.Clamp01((age - Lifetime) / SinkTime);
            if (sink > 0f && planks != null) planks.localPosition = Vector3.down * (0.12f * sink);
            if (age >= Lifetime + SinkTime) Destroy(gameObject);
        }
    }

    /// <summary>Scrolls a renderer's shared material texture (the tractor beam's rings travel down it).</summary>
    public class TextureScroll : MonoBehaviour
    {
        public Vector2 speed;
        Renderer r;

        void Awake() { r = GetComponent<Renderer>(); }

        void Update()
        {
            // Set from the clock, not accumulated, so several ships sharing the material agree.
            if (r != null && r.sharedMaterial != null) r.sharedMaterial.mainTextureOffset = speed * Time.time;
        }
    }
}
