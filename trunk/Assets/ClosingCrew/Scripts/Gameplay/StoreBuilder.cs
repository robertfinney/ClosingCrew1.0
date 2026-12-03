using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

namespace ClosingCrew
{
    /// <summary>Key locations produced by <see cref="StoreBuilder"/>.</summary>
    public class StoreLayout
    {
        public Transform root;
        public Transform staticRoot;
        public Vector3 huddlePoint = new Vector3(0f, 0f, -4f);
        public Vector3 frontDoorInside = new Vector3(0f, 0f, -8.5f);
        public Vector3 truckStart, truckStop, truckExit;
        public Vector3[] palletPoints;
        public Vector3[] spillPoints;
        public Vector3[] bathroomPoints;
        public readonly List<Vector3> customerSpawns = new List<Vector3>();
        public readonly List<Vector3> edgeSpawnPoints = new List<Vector3>();
        public readonly List<Vector3> ambushPoints = new List<Vector3>();
        public readonly List<ProductContainer> containers = new List<ProductContainer>();
        public StoreStructure store;
        public Vector3 cartCorral;
        /// <summary>Every cart corral (a cart pushed into any of them counts for Collect Carts).</summary>
        public readonly List<Vector3> cartCorrals = new List<Vector3>();
        /// <summary>Open parts of the parking lot (x, z rectangles) where extra stray carts are dropped at random.</summary>
        public readonly List<Rect> strayCartAreas = new List<Rect>();
        /// <summary>The generated map the day is played on (null on the prototype store).</summary>
        public GameObject map;
        public MapInfo mapInfo;
        public MapDayNight mapDayNight;
    }

    /// <summary>
    /// Procedurally builds the suburban grocery store map from primitives: store interior with shelves,
    /// checkout lanes, restrooms, baler and back door; a parking lot with cart corral and stray carts;
    /// and a loading dock road for the freight truck. Bakes a NavMesh at runtime for NPCs.
    /// </summary>
    public static class StoreBuilder
    {
        // Store footprint: x [-15, 15], z [-10, 10]. Front door faces -z (parking lot).
        const float HalfW = 15f;
        const float HalfD = 10f;
        const float WallH = 3f;
        const float WallT = 0.4f;

        /// <summary>Play on the generated maps (Map Generator Pipeline) when Resources/MapPrefabSet exists.</summary>
        public static bool UseGeneratedMaps = true;
        /// <summary>Which generated map to play (-1 = a random one each work day).</summary>
        public static int MapIndex = -1;

        /// <summary>How many generated maps can be played (0 = the prototype store only).</summary>
        public static int MapCount()
        {
            MapPrefabSet set = UseGeneratedMaps ? MapPrefabSet.Load() : null;
            return set != null && set.maps != null ? set.maps.Length : 0;
        }

        public static StoreLayout Build(Transform root)
        {
            MapPrefabSet set = UseGeneratedMaps ? MapPrefabSet.Load() : null;
            if (set != null && set.maps != null && set.maps.Length > 0) return MapStoreBuilder.Build(root, set, MapIndex);
            return BuildPrototype(root);
        }

        /// <summary>The prototype's primitive store (fallback when no generated maps are available).</summary>
        public static StoreLayout BuildPrototype(Transform root)
        {
            StoreLayout L = new StoreLayout();
            L.root = root;
            L.staticRoot = Art.Empty("Static", root, Vector3.zero).transform;
            Transform s = L.staticRoot;

            // Ground + parking lot
            Art.Box("Ground", s, new Vector3(0f, -0.1f, -5f), new Vector3(110f, 0.2f, 110f), new Color(0.12f, 0.13f, 0.12f), true);
            Art.Box("ParkingLot", s, new Vector3(0f, 0.005f, -24f), new Vector3(50f, 0.01f, 26f), new Color(0.17f, 0.17f, 0.19f), false);
            for (int i = 0; i < 9; i++)
            {
                Art.Box("Stripe", s, new Vector3(-20f + i * 5f, 0.02f, -20f), new Vector3(0.15f, 0.01f, 4f), new Color(0.75f, 0.7f, 0.5f), false);
                Art.Box("Stripe", s, new Vector3(-20f + i * 5f, 0.02f, -30f), new Vector3(0.15f, 0.01f, 4f), new Color(0.75f, 0.7f, 0.5f), false);
            }
            Art.Box("DockRoad", s, new Vector3(0f, 0.005f, 15f), new Vector3(110f, 0.01f, 6f), new Color(0.15f, 0.15f, 0.16f), false);
            Art.Box("StoreFloor", s, new Vector3(0f, 0.015f, 0f), new Vector3(HalfW * 2f, 0.02f, HalfD * 2f), new Color(0.6f, 0.58f, 0.55f), false);

            // Store structure (health + damage states)
            GameObject storeGo = Art.Empty("GroceryStore", root, Vector3.zero);
            StoreStructure store = storeGo.AddComponent<StoreStructure>();
            store.bounds = new Bounds(new Vector3(0f, WallH * 0.5f, 0f), new Vector3(HalfW * 2f, WallH, HalfD * 2f));
            L.store = store;

            // Exterior walls (front door gap x[-3,3], back/dock door gap x[8,12])
            Wall(s, store, -HalfW, -3f, -HalfD, true);
            Wall(s, store, 3f, HalfW, -HalfD, true);
            Wall(s, store, -HalfW, 8f, HalfD, true);
            Wall(s, store, 12f, HalfW, HalfD, true);
            Wall(s, store, -HalfD, HalfD, -HalfW, false);
            Wall(s, store, -HalfD, HalfD, HalfW, false);
            // Restroom partition (room x[-15,-10], z[5.5,10], opening x[-12.5,-10])
            Wall(s, store, -HalfW, -12.5f, 5.5f, true);
            Wall(s, store, 5.5f, HalfD, -10f, false);
            // Store sign
            Art.Box("Sign", storeGo.transform, new Vector3(0f, WallH + 0.6f, -HalfD - 0.1f), new Vector3(10f, 1.2f, 0.2f), Art.DeepRed, false);
            Art.Box("SignText", storeGo.transform, new Vector3(0f, WallH + 0.6f, -HalfD - 0.22f), new Vector3(8f, 0.5f, 0.05f), new Color(0.95f, 0.85f, 0.6f), false);

            // Store attack points (outside the walls)
            float[] xs = { -12f, -7f, 7f, 12f };
            for (int i = 0; i < xs.Length; i++) store.attackPoints.Add(new Vector3(xs[i], 0f, -HalfD - 1.2f));
            float[] bx = { -12f, -6f, 0f, 5f };
            for (int i = 0; i < bx.Length; i++) store.attackPoints.Add(new Vector3(bx[i], 0f, HalfD + 1.2f));
            float[] zs = { -6f, 0f, 6f };
            for (int i = 0; i < zs.Length; i++)
            {
                store.attackPoints.Add(new Vector3(-HalfW - 1.2f, 0f, zs[i]));
                store.attackPoints.Add(new Vector3(HalfW + 1.2f, 0f, zs[i]));
            }

            // Product containers (shelves run along z, accessed from +x side)
            BuildContainer(L, GameConfig.SnacksShelf, new Vector3(-5f, 0f, 1.5f));
            BuildContainer(L, GameConfig.DeliShelf, new Vector3(1f, 0f, 1.5f));
            BuildContainer(L, GameConfig.LiquorShelf, new Vector3(7f, 0f, 1.5f));

            // "Share Expired Products" tasks (available any time)
            for (int i = 0; i < 2; i++)
            {
                Vector3 p = L.containers[i].transform.position + new Vector3(-1.5f, 0f, -1.5f);
                GameObject go = Art.Empty("ExpiredProducts", root, p);
                ExpiredProductTask t = go.AddComponent<ExpiredProductTask>();
                t.label = "Share expired products";
                t.kind = "expired";
                t.duration = GameConfig.ExpiredProductsTime;
                t.radius = GameConfig.ExpiredProductsRadius;
                t.dirtVisual = FloorDressing.ExpiredPile(go.transform); // a small group of expired products
            }

            // Checkout lanes (crew register on -x side, customer queue on +x side)
            float[] laneX = { -11f, -7f };
            for (int i = 0; i < laneX.Length; i++)
            {
                float x = laneX[i];
                Art.Box("CheckoutCounter", s, new Vector3(x, 0.5f, -6f), new Vector3(0.8f, 1f, 3f), Art.DarkGray, true);
                Art.Box("Belt", s, new Vector3(x, 1.01f, -5.6f), new Vector3(0.6f, 0.02f, 2f), Art.Black, false);
                Art.Box("Register", s, new Vector3(x - 0.1f, 1.25f, -7f), new Vector3(0.5f, 0.5f, 0.4f), Art.Gray, false);
                Art.Box("LaneLight", s, new Vector3(x, 2.4f, -7.3f), new Vector3(0.3f, 0.3f, 0.3f), Art.DeepOrange, false);
                GameObject laneGo = Art.Empty("CheckoutLane" + (i + 1), root, new Vector3(x - 1.2f, 0f, -6.5f));
                CheckoutLane lane = laneGo.AddComponent<CheckoutLane>();
                lane.label = "Register";
                lane.kind = "checkout";
                lane.duration = CheckoutLane.CheckoutTime;
                lane.radius = GameConfig.CheckoutRadius;
                lane.repeatable = true;
                lane.queueStart = new Vector3(x + 1.2f, 0f, -6.8f);
                lane.queueStep = new Vector3(0f, 0f, 1.3f);
            }

            // Crew purchase counter (customer service desk)
            Art.Box("ServiceDesk", s, new Vector3(-3.5f, 0.55f, -7.5f), new Vector3(1.8f, 1.1f, 0.8f), Art.DeepBlue, true);
            GameObject pc = Art.Empty("PurchaseCounter", root, new Vector3(-3.5f, 0f, -6.6f));
            pc.AddComponent<PurchaseCounter>();

            // Baler (back right) with bale stack
            Art.Box("Baler", s, new Vector3(14f, 1.1f, 3f), new Vector3(1.4f, 2.2f, 2f), new Color(0.2f, 0.3f, 0.2f), true);
            Art.Box("BalerHazard", s, new Vector3(13.28f, 1.5f, 3f), new Vector3(0.05f, 0.3f, 1.8f), Art.DeepOrange, false);
            GameObject balerGo = Art.Empty("BalerTask", root, new Vector3(12.4f, 0f, 3f));
            Baler baler = balerGo.AddComponent<Baler>();
            baler.label = "Cardboard Baler";
            baler.kind = "baler";
            baler.duration = GameConfig.BalerTime;
            baler.radius = GameConfig.BalerRadius;
            baler.repeatable = true;
            baler.baleStack = Art.Empty("BaleStack", root, new Vector3(14f, 0f, 5.5f)).transform;

            // Restrooms
            L.bathroomPoints = new[] { new Vector3(-14f, 0f, 9f), new Vector3(-11.5f, 0f, 9f) };
            for (int i = 0; i < L.bathroomPoints.Length; i++)
            {
                Vector3 p = L.bathroomPoints[i];
                Art.Box("Toilet", s, p + new Vector3(0f, 0.35f, 0.4f), new Vector3(0.6f, 0.7f, 0.7f), new Color(0.85f, 0.85f, 0.88f), false);
            }
            Art.Box("RestroomTile", s, new Vector3(-12.5f, 0.03f, 7.75f), new Vector3(5f, 0.01f, 4.5f), new Color(0.35f, 0.45f, 0.5f), false);

            // Spill locations used at closing time
            L.spillPoints = new[] { new Vector3(-2f, 0f, -3f), new Vector3(4f, 0f, 6.5f), new Vector3(11f, 0f, -5f) };

            // Back door / dock: pallets just inside the dock door
            L.palletPoints = new Vector3[GameConfig.PalletCount];
            for (int i = 0; i < L.palletPoints.Length; i++) L.palletPoints[i] = new Vector3(8.5f + i * 2f, 0f, 7.8f);
            L.truckStart = new Vector3(60f, 0f, 15f);
            L.truckStop = new Vector3(10f, 0f, 15f);
            L.truckExit = new Vector3(-60f, 0f, 15f);

            // Parking lot: parked cars, lamps, cart corral, stray carts
            Vector3[] cars = { new Vector3(-15f, 0f, -20f), new Vector3(-5f, 0f, -30f), new Vector3(15f, 0f, -30f), new Vector3(20f, 0f, -20f) };
            Color[] carColors = { Art.DeepBlue, Art.DeepRed, Art.Brown, Art.Gray };
            for (int i = 0; i < cars.Length; i++)
            {
                Art.Box("Car", s, cars[i] + new Vector3(0f, 0.6f, 0f), new Vector3(2f, 1.2f, 4f), carColors[i], true);
                Art.Box("CarTop", s, cars[i] + new Vector3(0f, 1.45f, -0.2f), new Vector3(1.7f, 0.6f, 2f), carColors[i] * 0.8f, false);
            }
            L.cartCorral = new Vector3(9f, 0f, -17f);
            L.cartCorrals.Add(L.cartCorral);
            ShoppingCart.SetCorrals(L.cartCorrals);
            L.strayCartAreas.Add(new Rect(-24f, -34f, 48f, 9f));
            Art.Box("CorralRailL", s, L.cartCorral + new Vector3(-2f, 0.5f, 0f), new Vector3(0.1f, 1f, 4f), Art.DeepOrange, false);
            Art.Box("CorralRailR", s, L.cartCorral + new Vector3(2f, 0.5f, 0f), new Vector3(0.1f, 1f, 4f), Art.DeepOrange, false);
            Art.Box("CorralPad", s, L.cartCorral + new Vector3(0f, 0.02f, 0f), new Vector3(4f, 0.01f, 4f), new Color(0.3f, 0.25f, 0.1f), false);

            // Lighting inside the store and in the lot
            AddLight(root, new Vector3(-8f, 2.8f, 0f), new Color(1f, 0.95f, 0.85f), 12f, 2.5f);
            AddLight(root, new Vector3(0f, 2.8f, 0f), new Color(1f, 0.95f, 0.85f), 12f, 2.5f);
            AddLight(root, new Vector3(8f, 2.8f, 0f), new Color(1f, 0.95f, 0.85f), 12f, 2.5f);
            AddLight(root, new Vector3(-10f, 6f, -22f), new Color(1f, 0.7f, 0.4f), 16f, 3f);
            AddLight(root, new Vector3(10f, 6f, -22f), new Color(1f, 0.7f, 0.4f), 16f, 3f);
            Art.Box("LampPole", s, new Vector3(-10f, 3f, -22f), new Vector3(0.2f, 6f, 0.2f), Art.DarkGray, false);
            Art.Box("LampPole", s, new Vector3(10f, 3f, -22f), new Vector3(0.2f, 6f, 0.2f), Art.DarkGray, false);

            // Spawn points
            L.customerSpawns.Add(new Vector3(-24f, 0f, -36f));
            L.customerSpawns.Add(new Vector3(24f, 0f, -36f));
            L.customerSpawns.Add(new Vector3(0f, 0f, -38f));
            L.edgeSpawnPoints.Add(new Vector3(-40f, 0f, -32f));
            L.edgeSpawnPoints.Add(new Vector3(40f, 0f, -32f));
            L.edgeSpawnPoints.Add(new Vector3(0f, 0f, -45f));
            L.edgeSpawnPoints.Add(new Vector3(-42f, 0f, 5f));
            L.edgeSpawnPoints.Add(new Vector3(42f, 0f, 5f));
            L.edgeSpawnPoints.Add(new Vector3(0f, 0f, 30f));
            L.ambushPoints.Add(new Vector3(-8f, 0f, -18f));
            L.ambushPoints.Add(new Vector3(6f, 0f, -22f));
            L.ambushPoints.Add(new Vector3(-18f, 0f, -28f));
            L.ambushPoints.Add(new Vector3(18f, 0f, -14f));

            store.Init();
            BakeNavMesh(L.staticRoot);
            return L;
        }

        static void Wall(Transform s, StoreStructure store, float from, float to, float fixedCoord, bool alongX)
        {
            float len = Mathf.Abs(to - from);
            float mid = (from + to) * 0.5f;
            Vector3 pos = alongX ? new Vector3(mid, WallH * 0.5f, fixedCoord) : new Vector3(fixedCoord, WallH * 0.5f, mid);
            Vector3 size = alongX ? new Vector3(len + WallT, WallH, WallT) : new Vector3(WallT, WallH, len + WallT);
            // Invisible static collider (used for the NavMesh bake and player collision)...
            GameObject col = Art.Box("WallCollider", s, pos, size, Color.gray, true);
            Renderer r = col.GetComponent<Renderer>();
            if (r != null) r.enabled = false;
            // ...and a separate visual that shows the store's damage states.
            GameObject vis = Art.Box("Wall", store.transform, pos, size, Color.gray, false);
            Renderer vr = vis.GetComponent<Renderer>();
            if (vr != null) vr.sharedMaterial = store.WallMaterial;
            Transform pivot = vis.transform;
            store.wallVisuals.Add(pivot);
        }

        static void BuildContainer(StoreLayout L, ShelfDef shelf, Vector3 center)
        {
            string name = shelf.name;
            ProductDef[] products = shelf.products;
            Vector3 size = new Vector3(1.2f, 1.6f, 6f);
            Art.Box("ShelfCollider", L.staticRoot, center + new Vector3(0f, size.y * 0.5f, 0f), size, Art.DarkGray, true);
            GameObject go = Art.Empty(name, L.root, center);
            Art.Box("ShelfTop", go.transform, new Vector3(0f, size.y + 0.01f, 0f), new Vector3(size.x, 0.02f, size.z), Art.Gray, false);
            ProductContainer c = go.AddComponent<ProductContainer>();
            c.displayName = name;
            c.label = name;
            c.kind = "container";
            c.products = products;
            c.duration = GameConfig.ShelfUnloadTime;
            c.radius = GameConfig.ShelfTaskRadius;
            c.repeatable = true;
            c.anchorOffset = new Vector3(1.6f, 0f, 0f);
            c.stageSlots = new[] { new Vector3(1.1f, 0f, -1.2f), new Vector3(1.1f, 0f, 1.2f) };
            c.BuildStockVisuals(size);
            L.containers.Add(c);
        }

        static void AddLight(Transform root, Vector3 pos, Color color, float range, float intensity)
        {
            GameObject go = Art.Empty("Light", root, pos);
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.range = range;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
        }

        static void BakeNavMesh(Transform staticRoot)
        {
            try
            {
                NavMeshSurface surface = staticRoot.gameObject.AddComponent<NavMeshSurface>();
                surface.collectObjects = CollectObjects.Children;
                surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
                surface.BuildNavMesh();
                NavMover.BakeBossMesh(staticRoot); // bosses: a 1.4-radius footprint
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[ClosingCrew] Runtime NavMesh bake failed; NPCs will use straight-line movement. " + e.Message);
            }
        }

        /// <summary>
        /// Where a shelf's "Face products" task stands: in the shelf's own aisle (where crew unload it), 1.5 m along the
        /// shelf so it doesn't share the unload spot. A fixed world offset used to put the liquor room's task on the far
        /// side of the room's back wall, so it was done through the wall from outside the room.
        /// </summary>
        public static Vector3 FaceProductsSpot(ProductContainer c)
        {
            Vector3 axis = c.aisleAxis.sqrMagnitude > 0.0001f ? c.aisleAxis.normalized : Vector3.forward;
            Vector3 p = c.Anchor + axis * 1.5f;
            p.y = 0f;
            return p;
        }

        /// <summary>Closing period: mopping and restroom tasks appear, plus facing products on every shelf.</summary>
        public static void SpawnClosingTasks(StoreLayout L)
        {
            for (int i = 0; i < L.spillPoints.Length; i++)
            {
                TaskZone t = TaskZone.Create("Spill", L.root, L.spillPoints[i], "Mop floor", "mop", GameConfig.MopTime, GameConfig.MopRadius);
                t.dirtVisual = FloorDressing.Puddle(t.transform, 0.8f, 0.6f, new Color(0.35f, 0.4f, 0.2f)); // wavy-edged, clear of the floor
            }
            for (int i = 0; i < L.bathroomPoints.Length; i++)
            {
                TaskZone t = TaskZone.Create("Restroom", L.root, L.bathroomPoints[i], "Clean bathroom", "bathroom", GameConfig.BathroomTime, GameConfig.BathroomRadius);
                t.dirtVisual = FloorDressing.Puddle(t.transform, 0.7f, 0.55f, new Color(0.42f, 0.5f, 0.52f)); // a wavy puddle of grey water
            }
            for (int i = 0; i < L.containers.Count; i++)
            {
                ProductContainer c = L.containers[i];
                TaskZone t = TaskZone.Create("FaceProducts", L.root, FaceProductsSpot(c), "Face products: " + c.displayName, "face", GameConfig.FaceProductsTime, GameConfig.FaceProductsRadius);
                t.dirtVisual = FloorDressing.FacingRow(t.transform, c, c.transform.Find("ShelfTop") != null ? c.transform.Find("ShelfTop").position.y + 0.01f : FloorDressing.ShelfTopY); // see-through row of the shelf's products
            }
        }
    }
}
