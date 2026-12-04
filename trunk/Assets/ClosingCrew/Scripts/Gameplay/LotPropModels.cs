using System.Collections.Generic;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// Mesh recipes for the lot props (LEV-69): the wire shopping cart, the wrapped product pallet and its damage states,
    /// the alien saucer and its tractor beam, and the "Value Barn" rival van. Built from the voxel atlas tiles
    /// (<see cref="LotPropArt"/>) at the map's voxel scales: 0.03 m wire, 0.05 m pallet wood, 0.1 m vehicles (as the
    /// MapProps cars), 0.25 m for the 7 m saucer. Every mesh is generated once and shared.
    /// </summary>
    public static class LotPropModels
    {
        // ================================================================== shopping cart

        /// <summary>Cart wire voxel: the basket walls' thickness (<see cref="ShoppingCart.Wire"/>).</summary>
        const float WireVoxel = 0.03f;
        /// <summary>Wire spacing in voxels: a bar, then three voxels of gap (0.09 m), so loaded boxes show through.</summary>
        const int WirePitch = 4;

        /// <summary>
        /// A flat wire grid filling a box of the given size: a solid frame round the edge and bars every
        /// <see cref="WirePitch"/> voxels both ways, chrome, with an optional top rail (the basket rims). Drawn in the
        /// unit cube, for a part that keeps the old placeholder cube's position and scale.
        /// </summary>
        public static Mesh WireGrid(Vector3 size, bool topRail)
        {
            string key = "CartWire " + size.ToString("F3") + (topRail ? " rail" : "");
            return LotPropArt.Cached(key, () =>
            {
                VoxelModel m = new VoxelModel(WireVoxel, size.x, size.y, size.z);
                Vector3Int n = m.size;
                // The thinnest axis is the grid's normal; the other two are the grid's axes p, q.
                int thin = n.x <= n.y && n.x <= n.z ? 0 : n.y <= n.z ? 1 : 2;
                int pa = thin == 0 ? 2 : 0, qa = thin == 1 ? 2 : 1;
                for (int k = 0; k < n.z; k++)
                    for (int j = 0; j < n.y; j++)
                        for (int i = 0; i < n.x; i++)
                        {
                            Vector3Int c = new Vector3Int(i, j, k);
                            int p = c[pa], q = c[qa], np = n[pa], nq = n[qa];
                            bool frame = p == 0 || p == np - 1 || q == 0 || q == nq - 1;
                            bool bar = p % WirePitch == 0 || q % WirePitch == 0;
                            if (!frame && !bar) continue;
                            bool rail = topRail && qa == 1 && q == nq - 1;
                            LotPropArt.Voxel(m, i, j, k, rail ? VoxelTile.CartPlastic : VoxelTile.Chrome);
                        }
                return new LotPropArt.Builder().Model(m, Vector3.zero).ToUnitMesh("Cart " + key, LotPropArt.ModelBox(m));
            });
        }

        /// <summary>The handle bar: a plastic grip between chrome end caps. Unit cube, like <see cref="WireGrid"/>.</summary>
        public static Mesh CartHandle(Vector3 size)
        {
            return LotPropArt.Cached("CartHandle " + size.ToString("F3"), () =>
            {
                float cap = WireVoxel * 2f;
                LotPropArt.Builder b = new LotPropArt.Builder()
                    .Block(new Vector3(0f, 0f, 0f), new Vector3(cap, size.y, size.z), VoxelTile.Chrome)
                    .Block(new Vector3(cap, 0f, 0f), new Vector3(size.x - cap * 2f, size.y, size.z), VoxelTile.CartPlastic)
                    .Block(new Vector3(size.x - cap, 0f, 0f), new Vector3(cap, size.y, size.z), VoxelTile.Chrome);
                return b.ToUnitMesh("Cart Handle", new Bounds(size * 0.5f, size));
            });
        }

        /// <summary>
        /// The chassis under the basket, in the cart's own space (pivot on the ground, front +z): four legs from the
        /// casters up to the basket floor, the side rails the lower shelf rests on, caster forks and four small wheels.
        /// It stays inside the basket's footprint, so nested carts in a corral don't clash any more than the baskets do.
        /// </summary>
        public static Mesh CartFrame()
        {
            return LotPropArt.Cached("CartFrame", () =>
            {
                float v = WireVoxel;
                float hw = ShoppingCart.BasketHalfWidth - 0.06f, top = ShoppingCart.FloorTop - 0.04f;
                float back = -ShoppingCart.BasketHalfLength + 0.03f, front = ShoppingCart.BasketHalfLength - 0.09f;
                LotPropArt.Builder b = new LotPropArt.Builder();
                foreach (float x in new[] { -hw - v, hw })
                {
                    // Legs: the back pair slants in as it drops (one voxel every 0.12 m), like a nesting cart's frame.
                    for (int s = 0; s < 4; s++)
                    {
                        float y0 = 0.12f + s * 0.105f;
                        b.Block(new Vector3(x, y0, back + (3 - s) * v), new Vector3(v, 0.105f, v), VoxelTile.Chrome);
                    }
                    b.Block(new Vector3(x, 0.12f, front), new Vector3(v, top - 0.12f, v), VoxelTile.Chrome);
                    // Side rail (lower shelf support) and the foot rail between the casters.
                    b.Block(new Vector3(x, 0.21f, back + 3f * v), new Vector3(v, v, front - back - 3f * v), VoxelTile.Chrome);
                    b.Block(new Vector3(x, 0.09f, back + 3f * v), new Vector3(v, v, front - back - 2f * v), VoxelTile.Chrome);
                    foreach (float z in new[] { back + 3f * v, front })
                    {
                        b.Block(new Vector3(x - v * 0.5f, 0.06f, z - v * 0.5f), new Vector3(v * 2f, v, v * 2f), VoxelTile.PlasticBlack); // fork
                        b.Block(new Vector3(x - v * 0.5f, 0f, z - 0.045f), new Vector3(v * 2f, 0.06f, 0.12f), VoxelTile.Tire);          // wheel
                        b.Block(new Vector3(x - v * 0.5f, 0.015f, z - 0.06f), new Vector3(v * 2f, 0.03f, 0.15f), VoxelTile.Tire);
                    }
                }
                // Cross bars at the back and front holding the legs together.
                b.Block(new Vector3(-hw, 0.09f, back + 3f * v), new Vector3(hw * 2f, v, v), VoxelTile.Chrome);
                b.Block(new Vector3(-hw, 0.09f, front), new Vector3(hw * 2f, v, v), VoxelTile.Chrome);
                return b.ToMesh("Cart Frame");
            });
        }

        // ================================================================== u-boat cart

        /// <summary>The u-boat cart's deck: its top, and its size (x along the cart, z across).</summary>
        public const float UBoatDeckTop = 0.39f, UBoatLength = 1.6f, UBoatWidth = 0.7f, UBoatFrameTop = 1.5f;

        /// <summary>
        /// A back-room u-boat cart in 3D (local x along the cart, pivot on the floor at its centre): a tread-plate deck on
        /// four casters, a tall chrome handle frame at each end, and three squared boxes of stock on the deck.
        /// </summary>
        public static Mesh UBoatCart()
        {
            return LotPropArt.Cached("UBoatCart", () =>
            {
                LotPropArt.Builder b = new LotPropArt.Builder();
                float hl = UBoatLength * 0.5f, hw = UBoatWidth * 0.5f, deckH = 0.08f, deckMin = UBoatDeckTop - deckH;
                b.Block(new Vector3(-hl, deckMin, -hw), new Vector3(UBoatLength, deckH, UBoatWidth), VoxelTile.TreadPlate);
                // Casters: a fork from the deck down to a rubber wheel.
                for (int i = 0; i < 4; i++)
                {
                    float x = i < 2 ? -0.65f : 0.65f, z = i % 2 == 0 ? -0.25f : 0.25f;
                    b.Block(new Vector3(x - 0.04f, 0.14f, z - 0.04f), new Vector3(0.08f, deckMin - 0.14f, 0.08f), VoxelTile.Chrome);
                    b.Block(new Vector3(x - 0.08f, 0f, z - 0.035f), new Vector3(0.16f, 0.16f, 0.07f), VoxelTile.Tire);
                }
                // The two end frames: uprights at the deck's corners, a top rail and a middle rail across.
                const float t = 0.05f;
                foreach (float x in new[] { -hl + 0.02f, hl - 0.02f - t })
                {
                    b.Block(new Vector3(x, UBoatDeckTop, -hw + 0.03f), new Vector3(t, UBoatFrameTop - UBoatDeckTop, t), VoxelTile.Chrome);
                    b.Block(new Vector3(x, UBoatDeckTop, hw - 0.03f - t), new Vector3(t, UBoatFrameTop - UBoatDeckTop, t), VoxelTile.Chrome);
                    b.Block(new Vector3(x, UBoatFrameTop - t, -hw + 0.03f), new Vector3(t, t, UBoatWidth - 0.06f), VoxelTile.Chrome);
                    b.Block(new Vector3(x, 0.95f, -hw + 0.03f), new Vector3(t, t, UBoatWidth - 0.06f), VoxelTile.Chrome);
                }
                // Stock: two boxes on the deck and a smaller one on top, square to the cart.
                b.Block(new Vector3(-0.66f, UBoatDeckTop, -0.27f), new Vector3(0.6f, 0.45f, 0.54f), VoxelTile.CardboardPrint);
                b.Block(new Vector3(0.02f, UBoatDeckTop, -0.24f), new Vector3(0.54f, 0.38f, 0.48f), VoxelTile.CardboardPrint);
                b.Block(new Vector3(-0.54f, UBoatDeckTop + 0.45f, -0.18f), new Vector3(0.38f, 0.26f, 0.36f), VoxelTile.Cardboard);
                return b.ToMesh("U-Boat Cart");
            });
        }

        // ================================================================== product pallet

        public const float PalletDeck = 0.15f;
        public const float PalletBoxW = 0.66f, PalletBoxH = 0.44f;

        /// <summary>Where box slot i (0-3 bottom layer, 4-7 top layer) stands: the centre of the box.</summary>
        public static Vector3 PalletBoxSlot(int i)
        {
            float x = (i % 2 == 0) ? -0.35f : 0.35f;
            float z = ((i / 2) % 2 == 0) ? -0.35f : 0.35f;
            return new Vector3(x, PalletDeck + PalletBoxH * (0.5f + i / 4), z);
        }

        public const int PalletBoxCount = 8;

        /// <summary>
        /// A wooden pallet at 0.05 m voxels: three bottom boards, nine blocks, seven top deck planks with gaps.
        /// Cracked: a deck plank is gone, one snapped in half and a splinter sticks up (the last hit's state).
        /// </summary>
        public static Mesh Pallet(bool cracked)
        {
            return LotPropArt.Cached(cracked ? "PalletCracked" : "Pallet", () =>
            {
                VoxelModel m = new VoxelModel(0.05f, 1.4f, PalletDeck, 1.4f);
                float[] rows = { 0f, 0.6f, 1.2f };
                foreach (float z in rows)
                {
                    m.Box(0f, 0f, z, 1.4f, 0.05f, 0.2f, VoxelTile.PalletWood);                                   // bottom board
                    foreach (float x in rows) m.Box(x, 0.05f, z, 0.2f, 0.05f, 0.2f, VoxelTile.PalletWood);      // blocks
                }
                for (int k = 0; k < 7; k++)
                {
                    if (cracked && k == 2) continue;
                    float w = k == 6 ? 0.2f : 0.15f;
                    float len = cracked && k == 5 ? 0.75f : 1.4f;
                    m.Box(0f, 0.1f, k * 0.2f, len, 0.05f, w, VoxelTile.PalletWood);
                }
                LotPropArt.Builder b = new LotPropArt.Builder().ModelCentred(m, Vector3.zero);
                if (cracked)
                {
                    // The snapped plank's other half, kicked up at an angle, and a splinter.
                    b.Block(new Vector3(0.1f, 0.12f, 0.3f), new Vector3(0.6f, 0.05f, 0.15f), VoxelTile.PalletWood,
                        Quaternion.Euler(0f, -12f, 18f), new Vector3(0.1f, 0.12f, 0.35f));
                    b.Block(new Vector3(-0.5f, 0.1f, -0.25f), new Vector3(0.05f, 0.3f, 0.05f), VoxelTile.PalletWood,
                        Quaternion.Euler(25f, 0f, -20f), new Vector3(-0.5f, 0.1f, -0.25f));
                }
                return b.ToMesh(cracked ? "Pallet Cracked" : "Pallet");
            });
        }

        /// <summary>One product box, centred on its pivot: printed cardboard sides, taped top (the ProductBox look).</summary>
        public static Mesh PalletBox()
        {
            return LotPropArt.Cached("PalletBox", () => new LotPropArt.Builder()
                .Block(new Vector3(-PalletBoxW * 0.5f, -PalletBoxH * 0.5f, -PalletBoxW * 0.5f), new Vector3(PalletBoxW, PalletBoxH, PalletBoxW), VoxelTile.CardboardPrint)
                .ToMesh("Pallet Box"));
        }

        const float WrapR = 0.7f, WrapT = 0.02f;

        /// <summary>
        /// The stretch wrap's bands (frosted plastic, the shrink wrap's thick turns). Stage 0 intact: three bands round
        /// the stack and a cap ring on top. Stage 1 torn: the top band and cap are gone, a flap hangs off one side.
        /// Stage 2 shredded: one sagging band low down and a couple of dangling strips.
        /// </summary>
        public static Mesh WrapBands(int stage)
        {
            return LotPropArt.Cached("PalletWrap" + stage, () =>
            {
                LotPropArt.Builder b = new LotPropArt.Builder();
                float top = PalletDeck + PalletBoxH * 2f;
                if (stage == 0)
                {
                    Band(b, PalletDeck + 0.04f, 0.1f, 4);
                    Band(b, PalletDeck + PalletBoxH - 0.05f, 0.1f, 4);
                    Band(b, top - 0.12f, 0.1f, 4);
                    // Cap ring over the top edge.
                    Ring(b, top, 0.1f);
                }
                else if (stage == 1)
                {
                    Band(b, PalletDeck + 0.04f, 0.1f, 4);
                    Band(b, PalletDeck + PalletBoxH - 0.05f, 0.1f, 3);
                    // Torn flap hanging off the open side.
                    b.Block(new Vector3(WrapR, PalletDeck + PalletBoxH - 0.25f, -0.2f), new Vector3(WrapT, 0.35f, 0.35f), VoxelTile.Frost,
                        Quaternion.Euler(0f, 0f, -14f), new Vector3(WrapR, PalletDeck + PalletBoxH + 0.1f, 0f));
                }
                else
                {
                    Band(b, PalletDeck + 0.02f, 0.08f, 2);
                    b.Block(new Vector3(-WrapR - WrapT, PalletDeck, 0.1f), new Vector3(WrapT, 0.35f, 0.1f), VoxelTile.Frost,
                        Quaternion.Euler(10f, 0f, 8f), new Vector3(-WrapR, PalletDeck + 0.35f, 0.1f));
                    b.Block(new Vector3(0.2f, PalletDeck, -WrapR - WrapT), new Vector3(0.12f, 0.3f, WrapT), VoxelTile.Frost,
                        Quaternion.Euler(-12f, 0f, 20f), new Vector3(0.2f, PalletDeck + 0.3f, -WrapR));
                }
                return b.ToMesh("Pallet Wrap " + stage);
            });
        }

        /// <summary>A band round the stack's sides: the first <paramref name="sides"/> of front, right, back, left.</summary>
        static void Band(LotPropArt.Builder b, float y, float h, int sides)
        {
            float r = WrapR, t = WrapT;
            if (sides > 0) b.Block(new Vector3(-r - t, y, -r - t), new Vector3(2f * (r + t), h, t), VoxelTile.Frost);
            if (sides > 1) b.Block(new Vector3(r, y, -r), new Vector3(t, h, 2f * r), VoxelTile.Frost);
            if (sides > 2) b.Block(new Vector3(-r - t, y, r), new Vector3(2f * (r + t), h, t), VoxelTile.Frost);
            if (sides > 3) b.Block(new Vector3(-r - t, y, -r), new Vector3(t, h, 2f * r), VoxelTile.Frost);
        }

        static void Ring(LotPropArt.Builder b, float y, float w)
        {
            float r = WrapR, t = WrapT;
            b.Block(new Vector3(-r - t, y, -r - t), new Vector3(2f * (r + t), t, w), VoxelTile.Frost);
            b.Block(new Vector3(-r - t, y, r + t - w), new Vector3(2f * (r + t), t, w), VoxelTile.Frost);
            b.Block(new Vector3(-r - t, y, -r - t + w), new Vector3(w, t, 2f * (r + t - w)), VoxelTile.Frost);
            b.Block(new Vector3(r + t - w, y, -r - t + w), new Vector3(w, t, 2f * (r + t - w)), VoxelTile.Frost);
        }

        /// <summary>
        /// The clear film between the bands (alpha-blended, pale blue sheen with a brighter top): intact it boxes the
        /// whole stack; torn (stage 1) the top is open and the film stops below the top layer on the torn side.
        /// </summary>
        public static Mesh WrapFilm(int stage)
        {
            return LotPropArt.Cached("PalletFilm" + stage, () =>
            {
                LotPropArt.Builder b = new LotPropArt.Builder();
                float r = WrapR + 0.005f, y0 = PalletDeck + 0.02f, y1 = PalletDeck + PalletBoxH * 2f + 0.005f;
                Color low = new Color(0.8f, 0.9f, 1f, 0.22f), high = new Color(0.95f, 0.98f, 1f, 0.38f);
                Vector2 uv0 = Vector2.zero, uv1 = Vector2.one;
                float torn = stage == 0 ? y1 : PalletDeck + PalletBoxH + 0.05f;
                b.Quad(new Vector3(-r, y0, -r), new Vector3(r, y0, -r), new Vector3(r, y1, -r), new Vector3(-r, y1, -r), Vector3.back, uv0, uv1, low, high);
                b.Quad(new Vector3(r, y0, -r), new Vector3(r, y0, r), new Vector3(r, torn, r), new Vector3(r, torn, -r), Vector3.right, uv0, uv1, low, high);
                b.Quad(new Vector3(r, y0, r), new Vector3(-r, y0, r), new Vector3(-r, y1, r), new Vector3(r, y1, r), Vector3.forward, uv0, uv1, low, high);
                b.Quad(new Vector3(-r, y0, r), new Vector3(-r, y0, -r), new Vector3(-r, y1, -r), new Vector3(-r, y1, r), Vector3.left, uv0, uv1, low, high);
                if (stage == 0)
                    b.Quad(new Vector3(-r, y1, -r), new Vector3(r, y1, -r), new Vector3(r, y1, r), new Vector3(-r, y1, r), Vector3.up, uv0, uv1, high, high);
                return b.ToMesh("Pallet Film " + stage);
            });
        }

        /// <summary>What a broken-down pallet leaves for a few seconds: split planks, blocks and shreds of wrap.</summary>
        public static Mesh PalletDebris()
        {
            return LotPropArt.Cached("PalletDebris", () =>
            {
                LotPropArt.Builder b = new LotPropArt.Builder();
                // Planks: (x, z, yaw, length, tilt)
                float[,] planks =
                {
                    { -0.5f, -0.3f, 20f, 1.1f, 0f }, { 0.3f, -0.5f, -35f, 0.8f, 0f }, { 0.1f, 0.4f, 75f, 1.3f, 0f },
                    { -0.6f, 0.5f, -60f, 0.6f, 8f }, { 0.7f, 0.1f, 10f, 0.5f, -10f }, { -0.1f, -0.05f, 110f, 0.9f, 12f },
                };
                for (int i = 0; i < planks.GetLength(0); i++)
                {
                    Vector3 c = new Vector3(planks[i, 0], 0f, planks[i, 1]);
                    float len = planks[i, 3];
                    b.Block(c + new Vector3(-len * 0.5f, 0f, -0.075f), new Vector3(len, 0.05f, 0.15f), VoxelTile.PalletWood,
                        Quaternion.Euler(0f, planks[i, 2], planks[i, 4]), c);
                }
                foreach (Vector3 c in new[] { new Vector3(-0.2f, 0f, 0.7f), new Vector3(0.6f, 0f, -0.6f), new Vector3(-0.8f, 0f, -0.1f) })
                    b.Block(c - new Vector3(0.1f, 0f, 0.1f), new Vector3(0.2f, 0.05f, 0.2f), VoxelTile.PalletWood, Quaternion.Euler(0f, c.x * 90f, 0f), c);
                b.Block(new Vector3(0.2f, 0.01f, 0.1f), new Vector3(0.5f, 0.02f, 0.12f), VoxelTile.Frost, Quaternion.Euler(0f, 40f, 0f), new Vector3(0.45f, 0f, 0.15f));
                b.Block(new Vector3(-0.7f, 0.01f, -0.6f), new Vector3(0.4f, 0.02f, 0.1f), VoxelTile.Frost, Quaternion.Euler(0f, -25f, 0f), new Vector3(-0.5f, 0f, -0.55f));
                return b.ToMesh("Pallet Debris");
            });
        }

        // ================================================================== alien ship

        const float ShipVoxel = 0.25f;

        /// <summary>
        /// The flying saucer at 0.25 m voxels, 7 m across and 1.25 m deep (pivot at its underside centre): a glowing
        /// emitter under the middle, a stepped hull out to a rim ringed with running lights, stepping back in on top.
        /// </summary>
        public static Mesh Saucer()
        {
            return LotPropArt.Cached("Saucer", () =>
            {
                VoxelModel m = new VoxelModel(ShipVoxel, 7f, 1.25f, 7f);
                float[] radius = { 1.6f, 2.8f, 3.5f, 3.0f, 2.1f };
                for (int j = 0; j < radius.Length; j++)
                    Disc(m, j, radius[j], (x, z, d) =>
                    {
                        if (j == 0 && d <= 0.8f) return VoxelTile.Lamp;                           // beam emitter
                        if (j == 2 && d > 3.0f && Lit(x, z)) return VoxelTile.Lamp;                 // rim lights
                        if (j == 1 && d > 2.4f) return VoxelTile.Caution;                           // hazard band under the rim
                        if (j == 4 && d > 1.7f) return VoxelTile.Chrome;
                        return VoxelTile.Metal;
                    });
                return new LotPropArt.Builder().ModelCentred(m, Vector3.zero).ToMesh("Saucer");
            });
        }

        /// <summary>Every 30 degrees round the rim, a light.</summary>
        static bool Lit(float x, float z)
        {
            float a = Mathf.Atan2(z, x) * Mathf.Rad2Deg + 360f;
            return (a % 30f) < 12f;
        }

        /// <summary>The cockpit dome (glass, tinted alien green by its material), 2.5 m across.</summary>
        public static Mesh Dome()
        {
            return LotPropArt.Cached("Dome", () =>
            {
                VoxelModel m = new VoxelModel(ShipVoxel, 2.5f, 1f, 2.5f);
                float[] radius = { 1.3f, 1.2f, 0.95f, 0.6f };
                for (int j = 0; j < radius.Length; j++) Disc(m, j, radius[j], (x, z, d) => VoxelTile.Glass);
                return new LotPropArt.Builder().ModelCentred(m, Vector3.zero).ToMesh("Dome");
            });
        }

        delegate VoxelTile DiscTile(float x, float z, float d);

        static void Disc(VoxelModel m, int j, float r, DiscTile tile)
        {
            Vector3 e = m.Extent;
            for (int k = 0; k < m.size.z; k++)
                for (int i = 0; i < m.size.x; i++)
                {
                    float x = (i + 0.5f) * m.voxel.x - e.x * 0.5f, z = (k + 0.5f) * m.voxel.z - e.z * 0.5f;
                    float d = Mathf.Sqrt(x * x + z * z);
                    if (d <= r) LotPropArt.Voxel(m, i, j, k, tile(x, z, d));
                }
        }

        const int BeamSegments = 28;
        public const float BeamTopRadius = 0.16f;

        /// <summary>
        /// The tractor beam in the old cylinder's unit space (y -1..1, radius 0.5 at the ground, narrowing to the
        /// emitter), so the ship's scale pulse still sizes it: a translucent cone wearing <see cref="BeamTexture"/>, bright
        /// at the ship and fading toward the ground, with a pool of light and an inked rim where it lands.
        /// </summary>
        public static Mesh TractorBeam()
        {
            return LotPropArt.Cached("TractorBeam", () =>
            {
                LotPropArt.Builder b = new LotPropArt.Builder();
                Color top = new Color(0.75f, 1f, 0.8f, 0.85f), bottom = new Color(0.55f, 1f, 0.7f, 0.45f);
                for (int s = 0; s < BeamSegments; s++)
                {
                    float a0 = s * Mathf.PI * 2f / BeamSegments, a1 = (s + 1) * Mathf.PI * 2f / BeamSegments;
                    Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                    float u0 = s * 3f / BeamSegments, u1 = (s + 1) * 3f / BeamSegments;
                    // Outward-facing quad; the shader draws both sides.
                    b.Quad(d1 * 0.5f + Vector3.down, d0 * 0.5f + Vector3.down, d0 * BeamTopRadius + Vector3.up, d1 * BeamTopRadius + Vector3.up,
                        (d0 + d1).normalized, new Vector2(u1, 0f), new Vector2(u0, 2f), bottom, top);
                    // Landing pool (just above the lot) and its inked rim.
                    float y = -1f + 0.004f;
                    Color pool = new Color(0.6f, 1f, 0.75f, 0.3f), ink = new Color(0.04f, 0.1f, 0.06f, 0.75f);
                    Vector2 flat = new Vector2(0.5f, 0.05f);
                    b.Quad(new Vector3(0f, y, 0f), new Vector3(0f, y, 0f), d1 * 0.47f + Vector3.up * y, d0 * 0.47f + Vector3.up * y, Vector3.up, flat, flat,
                        new Color(0.6f, 1f, 0.75f, 0.12f), pool);
                    b.Quad(d0 * 0.47f + Vector3.up * y, d1 * 0.47f + Vector3.up * y, d1 * 0.5f + Vector3.up * y, d0 * 0.5f + Vector3.up * y, Vector3.up, flat, flat, ink, ink);
                }
                return b.ToMesh("Tractor Beam");
            });
        }

        static Texture2D beamTexture;

        /// <summary>
        /// The beam's texture (generated, tiling): a pale green haze with vertical light streaks, and rings travelling
        /// down it - each a bright band with a thin ink line under it, the effects' inked look.
        /// </summary>
        public static Texture2D BeamTexture
        {
            get
            {
                if (beamTexture != null) return beamTexture;
                const int w = 32, h = 128;
                beamTexture = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "TractorBeam", wrapMode = TextureWrapMode.Repeat, hideFlags = HideFlags.DontSave };
                Color[] px = new Color[w * h];
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        float streak = Mathf.Pow(Mathf.Abs(Mathf.Sin((x + 0.5f) / w * Mathf.PI * 3f)), 6f);
                        Color c = new Color(0.62f, 1f, 0.74f, 0.2f + 0.25f * streak);
                        int band = y % 32;
                        if (band >= 26 && band <= 29) c = new Color(0.85f, 1f, 0.88f, 0.8f);
                        else if (band == 25) c = new Color(0.04f, 0.12f, 0.07f, 0.7f);
                        px[y * w + x] = c;
                    }
                beamTexture.SetPixels(px);
                beamTexture.Apply(false, true);
                return beamTexture;
            }
        }

        // ================================================================== rival van

        /// <summary>Value Barn's red (the sign panels; atlas plastic tinted).</summary>
        public static readonly Color BarnRed = new Color(0.62f, 0.12f, 0.08f);

        /// <summary>
        /// The rival store's delivery van at the MapProps cars' 0.1 m voxels, front toward +z (it drives in facing its
        /// heading), pivot at the centre of its footprint: a white step van, 2.2 m wide, 2.5 m tall and 4.8 m long, with a
        /// cab-over nose, glass, grille, lamps, chrome bumpers, a roll-up rear door and black wheels.
        /// </summary>
        public static Mesh VanBody()
        {
            return LotPropArt.Cached("RivalVan", () =>
            {
                // Laid out from the rear (z = 0) to the nose (z = 4.8).
                VoxelModel m = new VoxelModel(0.1f, 2.2f, 2.5f, 4.8f)
                    .Box(0.1f, 0.3f, 0.2f, 2.0f, 0.3f, 4.4f, VoxelTile.PlasticBlack)                 // chassis
                    .Box(0f, 0.5f, 0f, 2.2f, 1.9f, 3.4f, VoxelTile.PlasticWhite)                     // cargo box
                    .Box(0f, 2.4f, 0f, 2.2f, 0.1f, 3.4f, VoxelTile.Metal)                            // roof
                    .Box(0.1f, 0.5f, 3.4f, 2.0f, 1.6f, 1.3f, VoxelTile.PlasticWhite)                 // cab
                    .Box(0.1f, 2.1f, 3.4f, 2.0f, 0.2f, 0.7f, VoxelTile.PlasticWhite)                 // cab-over
                    .Box(0.1f, 1.3f, 3.6f, 2.0f, 0.6f, 0.9f, VoxelTile.CarWindow)                    // side glass
                    .Box(0.2f, 1.3f, 4.6f, 1.8f, 0.6f, 0.1f, VoxelTile.CarWindow)                    // windscreen
                    .Box(0.6f, 0.6f, 4.6f, 1.0f, 0.5f, 0.1f, VoxelTile.Grille)
                    .Box(0.2f, 0.8f, 4.6f, 0.3f, 0.2f, 0.1f, VoxelTile.Headlight).Box(1.7f, 0.8f, 4.6f, 0.3f, 0.2f, 0.1f, VoxelTile.Headlight)
                    .Box(0f, 0.3f, 4.7f, 2.2f, 0.2f, 0.1f, VoxelTile.Chrome)                          // front bumper
                    .Box(0.3f, 0.6f, 0f, 1.6f, 1.4f, 0.1f, VoxelTile.GarageDoor)                    // roll-up rear door
                    .Box(0.1f, 1.2f, 0f, 0.2f, 0.5f, 0.1f, VoxelTile.Taillight).Box(1.9f, 1.2f, 0f, 0.2f, 0.5f, 0.1f, VoxelTile.Taillight)
                    .Box(0f, 0.3f, 0f, 2.2f, 0.2f, 0.1f, VoxelTile.Chrome);                          // rear bumper
                foreach (float z in new[] { 0.6f, 3.6f })
                    m.Box(0f, 0f, z, 0.3f, 0.7f, 0.7f, VoxelTile.Tire).Box(1.9f, 0f, z, 0.3f, 0.7f, 0.7f, VoxelTile.Tire);
                return new LotPropArt.Builder().ModelCentred(m, Vector3.zero).ToMesh("Rival Van");
            });
        }

        // Sign layout on each cargo side, van space: the panel's centre (z, y) and size; pixel size of the lettering.
        const float SignZ = -0.75f, SignY = 1.5f, SignLength = 2.8f, SignHeight = 1.2f, SignPx = 0.08f;
        const float VanHalfWidth = 1.1f, PanelT = 0.03f, LetterT = 0.03f;

        /// <summary>The red sign panels on both cargo sides and the rear door's header (tinted with <see cref="BarnRed"/>).</summary>
        public static Mesh VanSignPanels()
        {
            return LotPropArt.Cached("RivalVanPanels", () =>
            {
                LotPropArt.Builder b = new LotPropArt.Builder();
                foreach (float side in new[] { 1f, -1f })
                {
                    float x = side > 0f ? VanHalfWidth : -VanHalfWidth - PanelT;
                    b.Block(new Vector3(x, SignY - SignHeight * 0.5f, SignZ - SignLength * 0.5f), new Vector3(PanelT, SignHeight, SignLength), VoxelTile.PlasticWhite);
                }
                b.Block(new Vector3(-0.8f, 2.05f, -2.4f - PanelT), new Vector3(1.6f, 0.3f, PanelT), VoxelTile.PlasticWhite);
                return b.ToMesh("Rival Van Sign Panels");
            });
        }

        // 3 x 5 pixel letters (N is 4 wide), drawn top row first.
        static readonly Dictionary<char, string[]> Glyphs = new Dictionary<char, string[]>
        {
            { 'V', new[] { "#.#", "#.#", "#.#", "#.#", ".#." } },
            { 'A', new[] { ".#.", "#.#", "###", "#.#", "#.#" } },
            { 'L', new[] { "#..", "#..", "#..", "#..", "###" } },
            { 'U', new[] { "#.#", "#.#", "#.#", "#.#", "###" } },
            { 'E', new[] { "###", "#..", "##.", "#..", "###" } },
            { 'B', new[] { "##.", "#.#", "##.", "#.#", "##." } },
            { 'R', new[] { "##.", "#.#", "##.", "#.#", "#.#" } },
            { 'N', new[] { "#..#", "##.#", "#.##", "#..#", "#..#" } },
        };

        /// <summary>The Value Barn mark: a barn front with its roof peak and the cross-braced door.</summary>
        static readonly string[] BarnIcon =
        {
            "...###...",
            "..##.##..",
            ".##...##.",
            "#########",
            "#.#...#.#",
            "#..#.#..#",
            "#...#...#",
            "#..#.#..#",
            "#.#...#.#",
            "#########",
        };

        /// <summary>
        /// "VALUE / BARN" in white pixel letters beside the barn mark, on both sides (each reads left to right from its
        /// own side) and "VALUE BARN" small on the rear header. Each pixel is a block with the tile's ink outline.
        /// </summary>
        public static Mesh VanLettering()
        {
            return LotPropArt.Cached("RivalVanLettering", () =>
            {
                LotPropArt.Builder b = new LotPropArt.Builder();
                float iconW = BarnIcon[0].Length * SignPx, textW = TextWidth("VALUE") * SignPx, gap = 2f * SignPx;
                float total = iconW + gap + textW;
                foreach (float side in new[] { 1f, -1f })
                {
                    // Reading direction along the side, seen from outside: +z on the right-hand side, -z on the left.
                    Vector3 right = side > 0f ? Vector3.forward : Vector3.back;
                    Vector3 normal = Vector3.right * side;
                    Vector3 surface = new Vector3(side * (VanHalfWidth + PanelT), 0f, SignZ);
                    Vector3 start = surface - right * (total * 0.5f);
                    Pixels(b, BarnIcon, start, SignY + BarnIcon.Length * SignPx * 0.5f, right, normal, SignPx);
                    Vector3 textStart = start + right * (iconW + gap);
                    Text(b, "VALUE", textStart, SignY + 6f * SignPx, right, normal, SignPx);
                    Text(b, "BARN", textStart + right * ((TextWidth("VALUE") - TextWidth("BARN")) * 0.5f * SignPx), SignY - SignPx, right, normal, SignPx);
                }
                // Rear header: seen from behind (looking +z), the reading direction is +x.
                float px = 0.04f;
                float w = TextWidth("VALUE BARN") * px;
                Text(b, "VALUE BARN", new Vector3(-w * 0.5f, 0f, -2.4f - PanelT), 2.2f + 2.5f * px, Vector3.right, Vector3.back, px);
                return b.ToMesh("Rival Van Lettering");
            });
        }

        static int TextWidth(string s)
        {
            int w = 0;
            foreach (char ch in s) w += (Glyphs.ContainsKey(ch) ? Glyphs[ch][0].Length : 2) + 1;
            return Mathf.Max(0, w - 1);
        }

        static void Text(LotPropArt.Builder b, string s, Vector3 start, float topY, Vector3 right, Vector3 normal, float px)
        {
            Vector3 at = start;
            foreach (char ch in s)
            {
                string[] g;
                if (!Glyphs.TryGetValue(ch, out g)) { at += right * (3f * px); continue; }
                Pixels(b, g, at, topY, right, normal, px);
                at += right * ((g[0].Length + 1) * px);
            }
        }

        /// <summary>Raised pixel blocks for a picture: row 0 at <paramref name="topY"/>, columns running along <paramref name="right"/>.</summary>
        static void Pixels(LotPropArt.Builder b, string[] rows, Vector3 start, float topY, Vector3 right, Vector3 normal, float px)
        {
            for (int r = 0; r < rows.Length; r++)
                for (int c = 0; c < rows[r].Length; c++)
                {
                    if (rows[r][c] != '#') continue;
                    Vector3 p0 = start + right * (c * px) + Vector3.up * (topY - (r + 1) * px);
                    Vector3 p1 = p0 + right * px + Vector3.up * px + normal * LetterT;
                    b.Block(Vector3.Min(p0, p1), Vector3.Max(p0, p1) - Vector3.Min(p0, p1), VoxelTile.PlasticWhite);
                }
        }
    }
}
