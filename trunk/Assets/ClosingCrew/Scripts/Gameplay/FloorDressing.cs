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
