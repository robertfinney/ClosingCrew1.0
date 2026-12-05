using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

namespace ClosingCrew
{
    /// <summary>
    /// Builds the work-day world on a generated map (Map Generator Pipeline) instead of the prototype's primitive store.
    /// The map supplies the geometry, lights and destructible voxel buildings; this lays the prototype's gameplay onto it
    /// at the map's marked rooms, producing the same <see cref="StoreLayout"/> contract StoreBuilder does: product
    /// shelves customers shop from, every checkout lane, the service desk, the baler, restrooms, spill and pallet spots,
    /// the truck route along the back road, spawn and ambush points, the cart corral, the store's damage states (which
    /// now blast the voxel walls) and a NavMesh baked over the store and its parking lot.
    /// </summary>
    public static class MapStoreBuilder
    {
        /// <summary>The store's rooms that need their own ceiling light (the sales floor is lit by the store's grid of fixtures).</summary>
        public static readonly MapRoomKind[] LitStoreRooms =
            { MapRoomKind.SalesFloor, MapRoomKind.Bathroom, MapRoomKind.BreakRoom, MapRoomKind.Freezer, MapRoomKind.BackRoom, MapRoomKind.LiquorShop };

        /// <summary>
        /// Every room inside the grocery store gets a ceiling light: a room with no point light over its floor (the
        /// map's fixture grid misses the restrooms, the break room and the freezers) gets one at its centre, sized to
        /// the room. Restrooms get cool fluorescent white, freezers icy blue-white, the rest the store's warm white.
        /// </summary>
        public static void LightEveryStoreRoom(GameObject map, MapInfo info, Bounds store)
        {
            Light[] existing = map.GetComponentsInChildren<Light>(true);
            float ceiling = store.min.y + 3.5f;
            foreach (MapRoomKind kind in LitStoreRooms)
                foreach (MapRoom room in info.Rooms(kind))
                {
                    if (room == null) continue;
                    Bounds rb = room.WorldBounds;
                    if (!store.Contains(new Vector3(rb.center.x, store.center.y, rb.center.z))) continue; // the store's rooms only
                    if (HasCeilingLight(existing, rb)) continue;
                    Color c = kind == MapRoomKind.Bathroom ? new Color(0.92f, 0.95f, 1f)
                            : kind == MapRoomKind.Freezer ? new Color(0.78f, 0.9f, 1f)
                            : StoreWarmWhite;
                    AddCeilingLight(room.transform, "Ceiling Light", new Vector3(rb.center.x, ceiling, rb.center.z), RoomLightRange(rb.size), c);
                }

            // The back room gets two more fixtures: one over the cardboard baler and one centred over the stacked
            // (decorative) pallet boxes.
            foreach (MapRoom baler in info.Rooms(MapRoomKind.Baler))
            {
                if (baler == null) continue;
                Bounds bb = baler.WorldBounds;
                if (!store.Contains(new Vector3(bb.center.x, store.center.y, bb.center.z))) continue;
                AddCeilingLight(baler.transform, "Ceiling Light (Baler)", new Vector3(bb.center.x, ceiling, bb.center.z), 6f, StoreWarmWhite);
            }
            foreach (MapRoom back in info.Rooms(MapRoomKind.BackRoom))
            {
                Bounds boxes;
                if (back == null || !store.Contains(new Vector3(back.WorldBounds.center.x, store.center.y, back.WorldBounds.center.z)) || !PalletBoxBounds(back, out boxes)) continue;
                AddCeilingLight(back.transform, "Ceiling Light (Pallet Boxes)", new Vector3(boxes.center.x, ceiling, boxes.center.z), RoomLightRange(boxes.size), StoreWarmWhite);
            }
        }

        static readonly Color StoreWarmWhite = new Color(1f, 0.72f, 0.42f); // the map's own ceiling fixtures (about 2700 K)

        static float RoomLightRange(Vector3 size) { return Mathf.Clamp(Mathf.Max(size.x, size.z) * 0.8f + 2f, 5f, 14f); }

        static void AddCeilingLight(Transform parent, string name, Vector3 position, float range, Color color)
        {
            GameObject g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.position = position;
            Light l = g.AddComponent<Light>();
            l.type = LightType.Point;
            l.range = range;
            l.intensity = 10f;
            l.color = color;
            l.shadows = LightShadows.None;
        }

        /// <summary>At most this many u-boat carts per store.</summary>
        public const int MaxUBoatCarts = 3;

        /// <summary>
        /// Back-room-local cart spots: along the north wall (+z, half depth 5.5) from the west wall (-x, half width 11.5).
        /// Each cart turns its 1.6 m length to run along z, so it ends about 0.5 m short of the wall.
        /// </summary>
        public static readonly Vector3[] UBoatCornerSpots =
        {
            new Vector3(-10.4f, 0f, 4.2f),
            new Vector3(-8.9f, 0f, 4.2f),
            new Vector3(-7.4f, 0f, 4.2f),
        };

        /// <summary>
        /// The back room's decorative pallet boxes (the map's "Pallet" props) give way to u-boat carts of grocery stock:
        /// storage and crafting (<see cref="UBoatCart"/>). Up to <see cref="MaxUBoatCarts"/> of them become carts and the
        /// rest are cleared too, so the back room has no boxes or pallets you can't use. A back room without the props
        /// gets one cart in its middle.
        /// </summary>
        static void PlaceUBoatCarts(Transform root, MapInfo info, Bounds store)
        {
            int n = 0;
            foreach (MapRoom back in info.Rooms(MapRoomKind.BackRoom))
            {
                if (back == null || !store.Contains(new Vector3(back.WorldBounds.center.x, store.center.y, back.WorldBounds.center.z))) continue;
                List<Transform> props = new List<Transform>();
                foreach (Transform c in back.transform) if (c.name == "Pallet") props.Add(c);
                foreach (Transform p in props)
                {
                    // Hidden, not removed: the prop keeps its bounds (the back room's light is centred over the boxes),
                    // and with its colliders off the NavMesh bake (later) treats its floor as open.
                    foreach (Renderer r in p.GetComponentsInChildren<Renderer>()) r.enabled = false;
                    foreach (Collider c in p.GetComponentsInChildren<Collider>()) c.enabled = false;
                }
                // The carts stand in a row against the back wall's far-left end (the room's top-left corner on screen; the
                // camera looks north-east), deep in the room and clear of the sales-floor door and the loading dock door.
                if (props.Count > 0)
                    for (int i = 0; i < UBoatCornerSpots.Length && n < MaxUBoatCarts; i++)
                    {
                        Vector3 at = back.transform.TransformPoint(UBoatCornerSpots[i]);
                        at.y = 0f;
                        UBoatCart.Build(root, at, back.transform.eulerAngles.y + 90f, n++);
                    }
                if (n == 0)
                {
                    Vector3 mid = back.WorldBounds.center;
                    mid.y = 0f;
                    UBoatCart.Build(root, mid, 0f, n++);
                }
            }
        }

        /// <summary>The footprint of the back room's stacked pallet boxes (the map's "Pallet" props, not the game's pallets).</summary>
        public static bool PalletBoxBounds(MapRoom backRoom, out Bounds boxes)
        {
            boxes = new Bounds();
            bool any = false;
            foreach (Transform c in backRoom.transform)
            {
                if (c.name != "Pallet") continue;
                Renderer r = c.GetComponent<Renderer>();
                Bounds b = r != null ? r.bounds : new Bounds(c.position, Vector3.zero);
                if (!any) { boxes = b; any = true; }
                else boxes.Encapsulate(b);
            }
            return any;
        }

        /// <summary>A point light hangs over the room's floor (inside its footprint, not on a wall line).</summary>
        public static bool HasCeilingLight(Light[] lights, Bounds room)
        {
            for (int i = 0; i < lights.Length; i++)
            {
                Light l = lights[i];
                if (l == null || l.type != LightType.Point) continue;
                Vector3 p = l.transform.position;
                if (p.x > room.min.x + 0.25f && p.x < room.max.x - 0.25f && p.z > room.min.z + 0.25f && p.z < room.max.z - 0.25f) return true;
            }
            return false;
        }

        /// <summary>Instantiates a map and lays the gameplay out on it. mapIndex &lt; 0 picks a random map.</summary>
        public static StoreLayout Build(Transform root, MapPrefabSet set, int mapIndex = -1)
        {
            int i = mapIndex >= 0 ? Mathf.Clamp(mapIndex, 0, set.maps.Length - 1) : Random.Range(0, set.maps.Length);
            GameObject map = Object.Instantiate(set.maps[i], root);
            map.name = set.maps[i].name;
            MapInfo info = map.GetComponent<MapInfo>();

            StoreLayout L = new StoreLayout();
            L.root = root;
            L.staticRoot = Art.Empty("Static", root, Vector3.zero).transform;
            L.map = map;
            L.mapInfo = info;

            // The game owns the sun and the sky; the map only switches its street lights with the night.
            MapDayNight dn = map.GetComponent<MapDayNight>();
            if (dn != null)
            {
                if (dn.sun != null) Object.DestroyImmediate(dn.sun.gameObject);
                dn.sun = null;
                dn.controlEnvironment = false;
                dn.SetNight(false);
            }
            L.mapDayNight = dn;
            // The review map's parked delivery truck would block the game's own freight truck.
            foreach (Transform t in map.GetComponentsInChildren<Transform>(true))
                if (t != null && t.name == "Delivery Truck") Object.DestroyImmediate(t.gameObject);

            MapRoom storeRoom = info.Rooms(MapRoomKind.GroceryStore)[0];
            Transform storePivot = storeRoom.transform.parent; // "Grocery Store Building": local (0,0,0) = store centre
            Bounds sb = storeRoom.WorldBounds;
            LightEveryStoreRoom(map, info, sb);
            PlaceUBoatCarts(root, info, sb);
            System.Func<float, float, Vector3> SL = (x, z) =>
            {
                Vector3 p = storePivot.TransformPoint(new Vector3(x - sb.size.x * 0.5f, 0f, z - sb.size.z * 0.5f)); // store-local metres from its south-west corner
                p.y = 0f;
                return p;
            };

            // ---- the store building: health, damage states, attack points
            GameObject storeGo = Art.Empty("GroceryStore", root, Vector3.zero);
            StoreStructure store = storeGo.AddComponent<StoreStructure>();
            store.bounds = new Bounds(new Vector3(sb.center.x, 2.25f, sb.center.z), new Vector3(sb.size.x, 4.5f, sb.size.z));
            foreach (DestructibleBuilding d in map.GetComponentsInChildren<DestructibleBuilding>())
                if (d.buildingName == "Grocery Store") store.voxelBuilding = d;
            if (store.voxelBuilding != null) store.voxelBuilding.collapseIntegrity = 0f; // only the game's health brings it down
            L.store = store;
            for (float x = -24f; x <= 24f; x += 12f)
            {
                store.attackPoints.Add(new Vector3(sb.center.x + x, 0f, sb.min.z - 1.5f));
                store.attackPoints.Add(new Vector3(sb.center.x + x, 0f, sb.max.z + 1.5f));
            }
            for (float z = -15f; z <= 15f; z += 15f)
            {
                store.attackPoints.Add(new Vector3(sb.min.x - 1.5f, 0f, sb.center.z + z));
                store.attackPoints.Add(new Vector3(sb.max.x + 1.5f, 0f, sb.center.z + z));
            }

            // ---- product shelves (on the map's own shelves) and expired-product tasks
            bool eastWest = info.aislesEastWest;
            if (eastWest)
            {
                AddContainer(L, GameConfig.SnacksShelf, SL(11, 19.5f), 90f, Vector3.back);
                AddContainer(L, GameConfig.DeliShelf, SL(34, 24.5f), 90f, Vector3.back);
            }
            else
            {
                AddContainer(L, GameConfig.SnacksShelf, SL(9, 22), 0f, Vector3.right);
                AddContainer(L, GameConfig.DeliShelf, SL(24, 22), 0f, Vector3.right);
            }
            // the liquor shop's back-wall bottle shelves
            AddContainer(L, GameConfig.LiquorShelf, SL(56.5f, 15.65f), 90f, Vector3.back);
            for (int k = 0; k < 2; k++)
            {
                ProductContainer c = L.containers[k];
                GameObject go = Art.Empty("ExpiredProducts", root, ExpiredSpot(c));
                ExpiredProductTask t = go.AddComponent<ExpiredProductTask>();
                t.label = "Share expired products";
                t.kind = "expired";
                t.duration = GameConfig.ExpiredProductsTime;
                t.radius = GameConfig.ExpiredProductsRadius;
                t.dirtVisual = FloorDressing.ExpiredPile(go.transform); // a small group of expired products
            }

            // ---- every checkout lane on the map (crew register on -x, customer queue on +x along the belt)
            int laneNo = 0;
            foreach (MapRoom lane in info.Rooms(MapRoomKind.Checkout))
            {
                Vector3 c = lane.transform.position; c.y = 0f;
                GameObject laneGo = Art.Empty("CheckoutLane" + (++laneNo), root, c + new Vector3(-1.1f, 0f, -0.9f));
                CheckoutLane cl = laneGo.AddComponent<CheckoutLane>();
                cl.label = "Register " + laneNo;
                cl.kind = "checkout";
                cl.duration = CheckoutLane.CheckoutTime;
                cl.radius = GameConfig.CheckoutRadius;
                cl.repeatable = true;
                cl.queueStart = c + new Vector3(1.1f, 0f, -0.8f);
                cl.queueStep = new Vector3(0f, 0f, 1.2f);
            }

            // ---- customer service desk (crew purchases) and cardboard baler
            List<MapRoom> desk = info.Rooms(MapRoomKind.ServiceDesk);
            Vector3 deskPos = desk.Count > 0 ? desk[0].transform.position : SL(40.5f, 9.5f);
            deskPos.y = 0f;
            Art.Empty("PurchaseCounter", root, deskPos + new Vector3(0f, 0f, -1.0f)).AddComponent<PurchaseCounter>();
            List<MapRoom> balerRoom = info.Rooms(MapRoomKind.Baler);
            Vector3 balerPos = balerRoom.Count > 0 ? balerRoom[0].transform.position : SL(62, 37);
            balerPos.y = 0f;
            GameObject balerGo = Art.Empty("BalerTask", root, balerPos + new Vector3(-1.9f, 0f, 0f));
            Baler baler = balerGo.AddComponent<Baler>();
            baler.label = "Cardboard Baler";
            baler.kind = "baler";
            baler.duration = GameConfig.BalerTime;
            baler.radius = GameConfig.BalerRadius;
            baler.repeatable = true;
            baler.baleStack = Art.Empty("BaleStack", root, balerPos + new Vector3(-0.5f, 0f, 2.6f)).transform;

            // ---- restrooms, spills, pallets, truck
            List<Vector3> baths = new List<Vector3>();
            foreach (MapRoom r in info.Rooms(MapRoomKind.Bathroom)) { Vector3 p = r.transform.position; p.y = 0f; baths.Add(p); }
            L.bathroomPoints = baths.ToArray();
            L.spillPoints = eastWest
                ? new[] { SL(10, 17), SL(30, 27), SL(36, 11) }
                : new[] { SL(6.5f, 20), SL(26.5f, 26), SL(36, 11) };
            L.palletPoints = new Vector3[GameConfig.PalletCount];
            for (int k = 0; k < L.palletPoints.Length; k++) L.palletPoints[k] = SL(52f + k * 2.2f, 41.2f);
            Vector3 dockOut = SL(54, 48); // the back road behind the dock door
            L.truckStart = new Vector3(75f, 0f, dockOut.z);
            L.truckStop = new Vector3(dockOut.x, 0f, dockOut.z);
            L.truckExit = new Vector3(-75f, 0f, dockOut.z);

            // ---- people: huddle, entrance, spawns, ambushes, carts
            L.huddlePoint = SL(32, 12);
            L.frontDoorInside = SL(47, 2.5f);
            L.customerSpawns.Add(new Vector3(-24f, 0f, -52f));
            L.customerSpawns.Add(new Vector3(24f, 0f, -52f));
            L.customerSpawns.Add(new Vector3(0f, 0f, -54f));
            // event enemies arrive along the roads, from the edges of the NavMesh area (far off-screen at gameplay zoom)
            foreach (Vector3 p in new[] { new Vector3(-90f, 0f, -63f), new Vector3(90f, 0f, -63f), new Vector3(-66f, 0f, 60f), new Vector3(66f, 0f, 60f),
                                         new Vector3(-66f, 0f, -40f), new Vector3(66f, 0f, -40f), new Vector3(0f, 0f, 48f) })
                L.edgeSpawnPoints.Add(p);
            foreach (Vector3 p in new[] { new Vector3(-30f, 0f, -44f), new Vector3(30f, 0f, -44f), new Vector3(-46f, 0f, 0f), new Vector3(46f, 0f, 0f), new Vector3(0f, 0f, 32f), new Vector3(-20f, 0f, 30f) })
                L.ambushPoints.Add(p);
            // Both corrals in the lot take carts (the map has one each side of the entrance).
            List<KeyValuePair<Vector3, float>> corrals = new List<KeyValuePair<Vector3, float>>();
            foreach (Transform t in map.GetComponentsInChildren<Transform>(true))
                if (t.name == "Cart Corral") corrals.Add(new KeyValuePair<Vector3, float>(new Vector3(t.position.x, 0f, t.position.z), t.eulerAngles.y));
            if (corrals.Count == 0)
            {
                corrals.Add(new KeyValuePair<Vector3, float>(new Vector3(20f, 0f, -37.25f), 180f));
                corrals.Add(new KeyValuePair<Vector3, float>(new Vector3(-19f, 0f, -37.25f), 180f));
            }
            corrals.Sort((a, b) => b.Key.x.CompareTo(a.Key.x)); // right-hand corral first, as before
            List<float> corralYaws = new List<float>();
            foreach (KeyValuePair<Vector3, float> c in corrals) { L.cartCorrals.Add(c.Key); corralYaws.Add(c.Value); }
            L.cartCorral = L.cartCorrals[0];
            ShoppingCart.SetCorrals(L.cartCorrals, corralYaws);
            // Drive aisles of the lot (MapGenerator.BuildParkingLot): in front of the store, between the front stall
            // rows, and down each side. Parked cars are skipped when a spot is picked (they have colliders).
            L.strayCartAreas.Add(new Rect(-50f, -29f, 100f, 3.5f));
            L.strayCartAreas.Add(new Rect(-50f, -46f, 100f, 5f));
            L.strayCartAreas.Add(new Rect(-40f, -18f, 5f, 36f));
            L.strayCartAreas.Add(new Rect(35f, -18f, 5f, 36f));

            store.Init();
            BakeNavMesh(map);
            return L;
        }

        /// <summary>
        /// Where a shelf's expired-products pile goes: in the aisle beside the shelf, 2.6 m along it, on the side that faces
        /// the isometric camera (it looks north-east). When the shelf's access side faces away, the pile is mirrored to the
        /// other aisle, because there the shelf hid it from the camera.
        /// </summary>
        public static Vector3 ExpiredSpot(ProductContainer c)
        {
            Vector3 camForward = new Vector3(1f, 0f, 1f).normalized;
            Vector3 centre = c.transform.position, side = c.anchorOffset;
            side.y = 0f;
            side -= Vector3.Project(side, c.aisleAxis);
            if (Vector3.Dot(side, camForward) > 0f) side = -side;
            Vector3 p = centre + side + c.aisleAxis.normalized * 2.6f;
            p.y = 0f;
            return p;
        }

        /// <summary>The isometric camera's view direction on the ground (it looks north-east).</summary>
        public static readonly Vector3 CameraGroundForward = new Vector3(1f, 0f, 1f).normalized;

        /// <summary>
        /// The side of a shelf the camera sees: <paramref name="side"/> itself when it faces the camera, else the opposite
        /// aisle. Boxes staged on the far side sat behind the 1.75 m shelf, out of sight.
        /// </summary>
        public static Vector3 CameraSide(Vector3 side)
        {
            side.y = 0f;
            return Vector3.Dot(side, CameraGroundForward) > 0f ? -side : side;
        }

        static void AddContainer(StoreLayout L, ShelfDef shelf, Vector3 centre, float yaw, Vector3 access)
        {
            string name = shelf.name;
            ProductDef[] products = shelf.products;
            GameObject go = Art.Empty(name, L.root, centre);
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            ProductContainer c = go.AddComponent<ProductContainer>();
            c.displayName = name;
            c.label = name;
            c.kind = "container";
            c.products = products;
            c.duration = GameConfig.ShelfUnloadTime;
            c.radius = GameConfig.ShelfTaskRadius;
            c.repeatable = true;
            c.aisleAxis = go.transform.forward;                  // the shelf runs along its local z
            // Everything at a shelf happens in the aisle the isometric camera sees: boxes are staged there, and the crew
            // unloads them (and customers browse) from that same side rather than from behind the shelf.
            Vector3 side = CameraSide(access);
            c.anchorOffset = side * 1.6f;                        // where crew unload and customers browse
            c.stageSlots = new[] { side * 1.1f - c.aisleAxis * 1.2f, side * 1.1f + c.aisleAxis * 1.2f };
            c.BuildStockVisuals(new Vector3(1f, 1.75f, 6f));    // stock sits on top of the map's 1.75 m shelves
            L.containers.Add(c);
        }

        /// <summary>Bakes a NavMesh over the store, the lot and the roads around them (the map's voxel and prop colliders).</summary>
        static void BakeNavMesh(GameObject map)
        {
            try
            {
                NavMeshSurface surface = map.AddComponent<NavMeshSurface>();
                surface.collectObjects = CollectObjects.Volume;
                surface.center = new Vector3(0f, 2f, -10f);
                surface.size = new Vector3(190f, 12f, 150f);
                surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
                surface.BuildNavMesh();
                NavMover.BakeBossMesh(map.transform, new Bounds(surface.center, surface.size)); // bosses: a 1.4-radius footprint
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[ClosingCrew] Runtime NavMesh bake on the map failed; NPCs will use straight-line movement. " + e.Message);
            }
        }
    }
}
