using System.Collections.Generic;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// Placeholder art: colored primitives using a copy of the render pipeline's default material,
    /// so no shader lookup by name is needed (works in URP Editor and player builds).
    /// Palette follows the GDD "dark future" direction: blacks, deep reds, deep blues, deep oranges, browns, grays.
    /// </summary>
    public static class Art
    {
        public static readonly Color Black = new Color(0.06f, 0.06f, 0.07f);
        public static readonly Color DeepRed = new Color(0.45f, 0.06f, 0.06f);
        public static readonly Color DeepBlue = new Color(0.08f, 0.12f, 0.3f);
        public static readonly Color DeepOrange = new Color(0.7f, 0.3f, 0.05f);
        public static readonly Color Brown = new Color(0.35f, 0.22f, 0.12f);
        public static readonly Color Gray = new Color(0.35f, 0.35f, 0.37f);
        public static readonly Color DarkGray = new Color(0.16f, 0.16f, 0.18f);
        public static readonly Color Cardboard = new Color(0.62f, 0.45f, 0.26f);

        public static readonly Color[] SlotColors =
        {
            new Color(0.75f, 0.12f, 0.1f),
            new Color(0.15f, 0.35f, 0.8f),
            new Color(0.2f, 0.6f, 0.25f),
            new Color(0.85f, 0.6f, 0.1f)
        };

        static Material baseMaterial;
        static readonly Dictionary<Color, Material> cache = new Dictionary<Color, Material>();

        public static void ResetStatics()
        {
            baseMaterial = null;
            cache.Clear();
            tileCache.Clear();
        }

        /// <summary>Resources/ArtBaseMaterial: a URP Lit material asset, so the shader ships in player builds.</summary>
        public const string BaseMaterialResource = "ArtBaseMaterial";

        static Material BaseMaterial
        {
            get
            {
                // The asset first: in a player build the primitive's default material is Unity's built-in
                // Standard material, which URP draws magenta, and Shader.Find can't find a shader nothing references.
                if (baseMaterial == null) baseMaterial = Resources.Load<Material>(BaseMaterialResource);
                if (baseMaterial == null)
                {
                    GameObject probe = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Renderer r = probe.GetComponent<Renderer>();
                    if (r != null && r.sharedMaterial != null) baseMaterial = r.sharedMaterial;
                    Object.Destroy(probe);
                    if (baseMaterial == null)
                    {
                        Shader s = Shader.Find("Universal Render Pipeline/Lit");
                        if (s == null) s = Shader.Find("Standard");
                        baseMaterial = new Material(s);
                    }
                }
                return baseMaterial;
            }
        }

        public static Material NewMaterial(Color c)
        {
            Material m = new Material(BaseMaterial);
            SetColor(m, c);
            return m;
        }

        public static void SetColor(Material m, Color c)
        {
            if (m == null) return;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        }

        static readonly Dictionary<long, Material> tileCache = new Dictionary<long, Material>();

        /// <summary>
        /// A material that shows one voxel-atlas tile on each face of a primitive, tinted (Style Guide item f: detailed
        /// textures on boxes, carts, pallets and cardboard, matching the map). Without the atlas: the flat colour.
        /// </summary>
        public static Material TileMat(VoxelTile tile, Color tint)
        {
            long key = ((long)tile << 32) ^ tint.GetHashCode();
            Material m;
            if (tileCache.TryGetValue(key, out m) && m != null) return m;
            MapPrefabSet set = MapPrefabSet.Load();
            Material atlas = set != null ? set.Atlas : null;
            if (atlas == null) return Mat(tint);
            m = new Material(atlas) { name = "Tile " + tile, hideFlags = HideFlags.DontSave };
            Rect uv = VoxelPalette.TileUV(tile);
            m.mainTextureScale = new Vector2(uv.width, uv.height);
            m.mainTextureOffset = new Vector2(uv.xMin, uv.yMin);
            SetColor(m, tint);
            tileCache[key] = m;
            return m;
        }

        /// <summary>A box primitive wearing one atlas tile.</summary>
        public static GameObject TileBox(string name, Transform parent, Vector3 localPos, Vector3 scale, VoxelTile tile, Color tint)
        {
            GameObject g = Box(name, parent, localPos, scale, tint, false);
            Renderer r = g.GetComponent<Renderer>();
            if (r != null) r.sharedMaterial = TileMat(tile, tint);
            return g;
        }

        public static Material Mat(Color c)
        {
            Material m;
            if (!cache.TryGetValue(c, out m) || m == null)
            {
                m = NewMaterial(c);
                cache[c] = m;
            }
            return m;
        }

        public static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 scale, Color color, bool keepCollider)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            Renderer r = go.GetComponent<Renderer>();
            if (r != null) r.sharedMaterial = Mat(color);
            if (!keepCollider)
            {
                Collider c = go.GetComponent<Collider>();
                if (c != null)
                {
                    c.enabled = false; // ignored by physics and the NavMesh bake right away
                    Object.Destroy(c);
                }
            }
            return go;
        }

        public static GameObject Box(string name, Transform parent, Vector3 localPos, Vector3 scale, Color color, bool keepCollider)
        {
            return Prim(PrimitiveType.Cube, name, parent, localPos, scale, color, keepCollider);
        }

        public static GameObject Empty(string name, Transform parent, Vector3 position)
        {
            GameObject go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.position = position;
            return go;
        }

        public static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v;
        }

        public static float FlatDistance(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }
    }
}
