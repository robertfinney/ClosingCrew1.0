using System.Collections.Generic;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// Task markers that sit on the store floor: the "Share expired products" pile (a small group of real product
    /// sprites) and the "Mop floor" puddle (a flat, wavy-edged water mesh). Both are lifted clear of every floor surface
    /// (<see cref="MapGenerator.FloorLift"/> on map stores, 0.025 on the fallback store) so they never z-fight.
    /// </summary>
    public static class FloorDressing
    {
        /// <summary>Height of the puddle's water surface: 12 mm above the highest store floor.</summary>
        public const float PuddleY = MapGenerator.FloorLift + 0.012f;
        /// <summary>Height of the puddle's darker wet rim, between the floor and the water.</summary>
        public const float WetRimY = MapGenerator.FloorLift + 0.006f;
        /// <summary>Products in an expired-stock pile.</summary>
        public const int ExpiredPileSize = 4;

        static readonly Vector3[] PileSpots =
        {
            new Vector3(-0.17f, 0f, 0.13f), new Vector3(0.15f, 0f, 0.16f),
            new Vector3(-0.05f, 0f, -0.12f), new Vector3(0.21f, 0f, -0.09f),
        };

        /// <summary>
        /// A small group of expired products (random products from the expired pool, each in a random variant) standing
        /// on the floor at the parent's origin. Falls back to the old olive box when the item library is missing.
        /// </summary>
        public static GameObject ExpiredPile(Transform parent)
        {
            GameObject root = new GameObject("ExpiredStock");
            root.transform.SetParent(parent, false);
            int shown = 0;
            for (int i = 0; i < ExpiredPileSize; i++)
            {
                ProductDef p = GameConfig.AllProducts[Random.Range(0, GameConfig.ExpiredProductPool)];
                Sprite s = ItemSprites.World(p, ItemSprites.RollVariant());
                if (s == null) continue;
                // Back products first, each a hair further toward the camera, so the front ones draw over the back ones.
                ItemSprites.Card("Expired" + i, root.transform, PileSpots[i], s, 0.02f * i);
                shown++;
            }
            if (shown == 0)
                Art.Box("ExpiredBox", root.transform, new Vector3(0f, 0.2f, 0f), new Vector3(0.5f, 0.4f, 0.5f), new Color(0.4f, 0.5f, 0.2f), false);
            return root;
        }

        /// <summary>
        /// A flat puddle with a wavy edge (radii <paramref name="rx"/> x <paramref name="rz"/>), plus a slightly larger,
        /// darker wet rim under it. Its shape is random per call, so no two spills look alike.
        /// </summary>
        public static GameObject Puddle(Transform parent, float rx, float rz, Color water)
        {
            GameObject root = new GameObject("Puddle");
            root.transform.SetParent(parent, false);
            float[] phase = { Random.value * 6.283f, Random.value * 6.283f, Random.value * 6.283f };
            Color rim = Color.Lerp(water, Color.black, 0.35f);
            Disc("WetRim", root.transform, WetRimY, rx * 1.12f, rz * 1.12f, phase, rim);
            Disc("Water", root.transform, PuddleY, rx, rz, phase, water);
            return root;
        }

        /// <summary>Products in a "Face products" row on a shelf top.</summary>
        public const int FacingRowSize = 5;
        /// <summary>How see-through the facing row is: a hint of what the shelf front should look like.</summary>
        public const float FacingRowAlpha = 0.5f;
        /// <summary>Top of a map store's shelf run (MapProps "ShelfRun" is 1.75 m tall).</summary>
        public const float ShelfTopY = 1.75f;

        /// <summary>
        /// The "Face products" marker: a partially transparent row of the shelf's own products standing on its top, spread
        /// along the shelf (<see cref="ProductContainer.aisleAxis"/>). Parented to <paramref name="parent"/> (the task) so
        /// it goes when the task is done; placed in world space over the shelf.
        /// </summary>
        public static GameObject FacingRow(Transform parent, ProductContainer shelf, float topY = ShelfTopY)
        {
            GameObject root = new GameObject("FacingRow");
            root.transform.SetParent(parent, false);
            Vector3 centre = shelf.transform.position;
            centre.y = topY;
            root.transform.position = centre;
            Vector3 axis = shelf.aisleAxis.sqrMagnitude > 0.0001f ? shelf.aisleAxis.normalized : Vector3.forward;
            ProductDef[] pool = shelf.products != null && shelf.products.Length > 0 ? shelf.products : GameConfig.AllProducts;
            for (int i = 0; i < FacingRowSize; i++)
            {
                Sprite s = ItemSprites.World(pool[i % pool.Length], 1 + i % ItemCatalog.VariantsPerProduct);
                if (s == null) continue;
                float t = FacingRowSize > 1 ? i / (float)(FacingRowSize - 1) - 0.5f : 0f;
                // The root is unrotated and unscaled, so a world offset is also the local one (ItemCard keeps its first spot).
                SpriteRenderer r = ItemSprites.Card("Facing" + i, root.transform, axis * (t * 2.4f), s);
                r.color = new Color(1f, 1f, 1f, FacingRowAlpha);
            }
            return root;
        }

        /// <summary>The wavy outline's radius factor at angle <paramref name="a"/> (about 0.78 .. 1.22).</summary>
        public static float Wave(float a, float[] phase)
        {
            return 1f + 0.11f * Mathf.Sin(5f * a + phase[0]) + 0.07f * Mathf.Sin(9f * a + phase[1]) + 0.04f * Mathf.Sin(3f * a + phase[2]);
        }

        const int RimPoints = 56;

        static void Disc(string name, Transform parent, float y, float rx, float rz, float[] phase, Color color)
        {
            var verts = new List<Vector3>(RimPoints + 1) { new Vector3(0f, y, 0f) };
            for (int i = 0; i < RimPoints; i++)
            {
                float a = i * Mathf.PI * 2f / RimPoints;
                float k = Wave(a, phase);
                verts.Add(new Vector3(Mathf.Cos(a) * rx * k, y, Mathf.Sin(a) * rz * k));
            }
            var tris = new int[RimPoints * 3];
            for (int i = 0; i < RimPoints; i++)
            {
                // Clockwise seen from above, so the face points up.
                tris[i * 3] = 0;
                tris[i * 3 + 1] = 1 + (i + 1) % RimPoints;
                tris[i * 3 + 2] = 1 + i;
            }
            var normals = new Vector3[verts.Count];
            for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.up;
            Mesh m = new Mesh { name = name };
            m.SetVertices(verts);
            m.SetTriangles(tris, 0);
            m.normals = normals;
            m.RecalculateBounds();
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            MeshRenderer r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = Art.Mat(color);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
