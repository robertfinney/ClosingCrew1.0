#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace ClosingCrew.Tests
{
    /// <summary>
    /// Map Generator Pipeline acceptance tests: the generated maps (Prefabs/Maps/Map1..3), every biome and building
    /// requirement in the pipeline document, the textured voxel construction, street lights at night, destructibility
    /// of every building, and the MapReview scene's isometric camera.
    /// </summary>
    public class MapPipelineTests
    {
        const string PrefabDir = "Assets/Prefabs/Maps/";
        const string ScenePath = "Assets/ClosingCrew/Scenes/MapReview.unity";
        const int MapCount = 3;

        readonly List<Object> spawned = new List<Object>();

        static GameObject Prefab(int i) { return AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "Map" + i + ".prefab"); }

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in spawned) if (o != null) Object.Destroy(o);
            spawned.Clear();
        }

        GameObject Spawn(int i)
        {
            GameObject g = Object.Instantiate(Prefab(i));
            spawned.Add(g);
            return g;
        }

        static List<MapRoom> Rooms(GameObject map, MapRoomKind k) { return map.GetComponent<MapInfo>().Rooms(k); }

        static bool ContainsXZ(Bounds b, Vector3 p, float slack = 0.05f)
        {
            return p.x >= b.min.x - slack && p.x <= b.max.x + slack && p.z >= b.min.z - slack && p.z <= b.max.z + slack;
        }

        static List<Transform> Named(Transform root, string name)
        {
            List<Transform> r = new List<Transform>();
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) r.Add(t);
            return r;
        }

        // ---------------------------------------------------------------- prefabs

        [Test]
        public void MapPrefabs_AreNamedMapX_InPrefabsMaps_AndDiffer()
        {
            HashSet<string> layouts = new HashSet<string>();
            for (int i = 1; i <= MapCount; i++)
            {
                GameObject p = Prefab(i);
                Assert.IsNotNull(p, "Missing Map" + i + ".prefab in Prefabs/Maps");
                Assert.AreEqual("Map" + i, p.name);
                MapInfo info = p.GetComponent<MapInfo>();
                Assert.IsNotNull(info);
                Assert.AreEqual(i, info.mapIndex);
                Assert.IsNotNull(p.GetComponent<MapDayNight>());
                layouts.Add(info.neighborhoodSide + "/" + info.corporateBuildings + "/" + info.checkoutLanes + "/" + info.houses);
            }
            Assert.AreEqual(MapCount, layouts.Count, "the generated maps should differ");
        }

        [Test]
        public void EveryMap_HasEveryBiome()
        {
            for (int i = 1; i <= MapCount; i++)
            {
                GameObject p = Prefab(i);
                Assert.AreEqual(1, Rooms(p, MapRoomKind.GroceryStore).Count, "Map" + i + " grocery store");
                Assert.AreEqual(1, Rooms(p, MapRoomKind.ParkingLot).Count, "Map" + i + " parking lot");
                Assert.AreEqual(1, Rooms(p, MapRoomKind.Neighborhood).Count, "Map" + i + " neighbourhood");
                Assert.GreaterOrEqual(Rooms(p, MapRoomKind.Road).Count, 4, "Map" + i + " roads");
                Assert.AreEqual(1, Rooms(p, MapRoomKind.CorporateCampus).Count, "Map" + i + " corporate campus");
                Assert.That(Rooms(p, MapRoomKind.CorporateBuilding).Count, Is.InRange(1, 2), "Map" + i + " large corporate buildings");
            }
        }

        // ---------------------------------------------------------------- grocery store

        [Test]
        public void Store_IsLarge_WithEveryRequiredRoom()
        {
            for (int i = 1; i <= MapCount; i++)
            {
                GameObject p = Prefab(i);
                Bounds store = Rooms(p, MapRoomKind.GroceryStore)[0].WorldBounds;
                Assert.GreaterOrEqual(store.size.x * store.size.z, 2500f, "the grocery store should be large");
                int lanes = Rooms(p, MapRoomKind.Checkout).Count;
                Assert.That(lanes, Is.InRange(8, MapGenerator.MaxCheckoutLanes), "Map" + i + " checkout lines (8-9, at most 9)");
                Assert.AreEqual(1, Rooms(p, MapRoomKind.ServiceDesk).Count, "customer service desk");
                Assert.AreEqual(1, Rooms(p, MapRoomKind.Baler).Count, "cardboard baler");
                foreach (MapRoom lane in Rooms(p, MapRoomKind.Checkout)) Assert.IsNotNull(lane.transform.Find("Checkout Counter"));
                Assert.AreEqual(3, Rooms(p, MapRoomKind.Bathroom).Count, "3 bathrooms");
                foreach (MapRoom b in Rooms(p, MapRoomKind.Bathroom))
                {
                    Assert.IsNotNull(b.transform.Find("Toilet"), b.label);
                    Assert.IsNotNull(b.transform.Find("Sink"), b.label);
                }

                List<MapRoom> brk = Rooms(p, MapRoomKind.BreakRoom);
                Assert.AreEqual(1, brk.Count, "1 crew break room");
                Transform br = brk[0].transform;
                Assert.IsNotNull(br.Find("Lockers"), "break room lockers");
                Assert.IsNotNull(br.Find("Table"), "break room table");
                Assert.GreaterOrEqual(Named(br, "Chair").Count, 2, "break room chairs");
                Transform counter = br.Find("Counter with Sink");
                Transform micro = br.Find("Microwave");
                Assert.IsNotNull(counter, "countertop with a sink");
                Assert.IsNotNull(micro, "microwave");
                Assert.AreEqual(0.9f, micro.localPosition.y, 0.05f, "the microwave sits on the countertop");
                Assert.Less(Vector2.Distance(new Vector2(micro.position.x, micro.position.z), new Vector2(counter.position.x, counter.position.z)), 1.3f, "microwave is on the counter");

                List<MapRoom> liquor = Rooms(p, MapRoomKind.LiquorShop);
                Assert.AreEqual(1, liquor.Count, "1 wine, spirits and beer shop");
                StringAssert.Contains("Wine", liquor[0].label);
                Assert.GreaterOrEqual(Named(liquor[0].transform, "Spirits Shelf").Count + Named(liquor[0].transform, "Beer Shelf").Count + Named(liquor[0].transform, "Wine Shelf").Count, 4);
                Assert.AreEqual(2, Rooms(p, MapRoomKind.Freezer).Count, "2 freezers");
                List<MapRoom> back = Rooms(p, MapRoomKind.BackRoom);
                Assert.AreEqual(1, back.Count, "1 back room");
                Assert.GreaterOrEqual(Named(back[0].transform, "Pallet").Count, 4, "product pallets in the back room");
                List<MapRoom> dock = Rooms(p, MapRoomKind.LoadingDock);
                Assert.AreEqual(1, dock.Count);
                Assert.Less(Vector3.Distance(dock[0].WorldBounds.center, back[0].WorldBounds.center), 15f, "the truck drops off at the back room");
                Assert.AreEqual(1, Rooms(p, MapRoomKind.BackupGenerator).Count, "1 backup generator");

                foreach (MapRoomKind k in new[] { MapRoomKind.Bathroom, MapRoomKind.BreakRoom, MapRoomKind.LiquorShop, MapRoomKind.Freezer, MapRoomKind.BackRoom, MapRoomKind.Checkout })
                    foreach (MapRoom r in Rooms(p, k)) Assert.IsTrue(ContainsXZ(store, r.WorldBounds.center), r.name + " lies outside the store");
            }
        }

        [Test]
        public void ParkingLot_SurroundsTheStore()
        {
            for (int i = 1; i <= MapCount; i++)
            {
                GameObject p = Prefab(i);
                Bounds store = Rooms(p, MapRoomKind.GroceryStore)[0].WorldBounds;
                Bounds lot = Rooms(p, MapRoomKind.ParkingLot)[0].WorldBounds;
                Assert.Greater(store.min.x - lot.min.x, 10f, "lot west of the store");
                Assert.Greater(lot.max.x - store.max.x, 10f, "lot east of the store");
                Assert.Greater(store.min.z - lot.min.z, 10f, "lot south of the store");
                Assert.Greater(lot.max.z - store.max.z, 10f, "lot north of the store");
                VoxelVolume ground = p.transform.Find("Ground/Ground Voxels").GetComponent<VoxelVolume>();
                foreach (Vector3 probe in new[] { new Vector3(0, 0, store.min.z - 8), new Vector3(0, 0, store.max.z + 12), new Vector3(store.min.x - 6, 0, 0), new Vector3(store.max.x + 6, 0, 0) })
                {
                    Vector3Int c = ground.LocalToVoxel(probe);
                    VoxelTile t = VoxelPalette.TileOf(ground.Get(c.x, 0, c.z));
                    Assert.IsTrue(t == VoxelTile.Asphalt || t == VoxelTile.AsphaltStripeX || t == VoxelTile.AsphaltStripeZ || t == VoxelTile.Concrete,
                        "Map" + i + ": no lot at " + probe + " (" + t + ")");
                }
                Assert.Greater(p.GetComponent<MapInfo>().parkedCars, 20);
            }
        }

        // ---------------------------------------------------------------- street lights

        [Test]
        public void StreetLights_AreEvenlySpaced_OnLotRoadsAndNeighborhoodStreets()
        {
            for (int i = 1; i <= MapCount; i++)
            {
                GameObject p = Prefab(i);
                StreetLightRun[] runs = p.GetComponentsInChildren<StreetLightRun>(true);
                bool lot = false, road = false, street = false;
                foreach (StreetLightRun r in runs)
                {
                    Assert.GreaterOrEqual(r.lights.Count, 2, r.label);
                    for (int k = 1; k < r.lights.Count; k++)
                        Assert.AreEqual(r.spacing, Vector3.Distance(r.lights[k].transform.position, r.lights[k - 1].transform.position), 0.01f, r.label + " spacing");
                    if (r.label.StartsWith("Lot")) lot = true;
                    if (r.label.Contains("Avenue") || r.label.Contains("Connector") || r.label.Contains("Back Road")) road = true;
                    if (r.label.StartsWith("Street")) street = true;
                }
                Assert.IsTrue(lot, "parking lot lights");
                Assert.IsTrue(road, "road lights");
                Assert.IsTrue(street, "neighbourhood street lights");
                // every neighbourhood street has its own run
                foreach (MapRoom s in Rooms(p, MapRoomKind.Road))
                    if (s.label.StartsWith("Street"))
                    {
                        bool found = false;
                        foreach (StreetLightRun r in runs) if (r.label == s.label) found = true;
                        Assert.IsTrue(found, s.label + " has no street lights");
                    }
            }
        }

        [UnityTest]
        public IEnumerator StreetLights_TurnOnAtNight_AndOffByDay()
        {
            GameObject map = Spawn(1);
            MapDayNight dn = map.GetComponent<MapDayNight>();
            yield return null;
            Assert.Greater(dn.streetLights.Count, 50);
            dn.SetNight(false);
            foreach (StreetLight l in dn.streetLights) { Assert.IsFalse(l.IsOn); Assert.AreSame(l.offMaterial, l.head.sharedMaterial); }
            float daySun = dn.sun.intensity;
            dn.SetNight(true);
            foreach (StreetLight l in dn.streetLights) { Assert.IsTrue(l.IsOn); Assert.AreSame(l.onMaterial, l.head.sharedMaterial); Assert.AreEqual(LightType.Spot, l.lamp.type); }
            Assert.Less(dn.sun.intensity, daySun * 0.3f, "night is dark");
            StringAssert.Contains("Unlit", dn.streetLights[0].onMaterial.shader.name, "lit lamp heads glow at full brightness");
            dn.SetNight(false);
        }

        // ---------------------------------------------------------------- neighbourhood

        [Test]
        public void Homes_Have3or4Bedrooms_Garage_Driveway_Mailbox()
        {
            for (int i = 1; i <= MapCount; i++)
            {
                GameObject p = Prefab(i);
                List<MapRoom> houses = Rooms(p, MapRoomKind.House);
                Assert.GreaterOrEqual(houses.Count, 8, "Map" + i + " homes");
                Assert.AreEqual(p.GetComponent<MapInfo>().houses, houses.Count);
                foreach (MapRoom h in houses)
                {
                    Transform home = h.transform.parent.parent; // House N / House N Building / House
                    int bedrooms = 0;
                    foreach (MapRoom r in home.GetComponentsInChildren<MapRoom>(true))
                        if (r.kind == MapRoomKind.Bedroom) { bedrooms++; Assert.IsNotNull(r.transform.Find("Bed"), r.name + " has no bed"); }
                    Assert.That(bedrooms, Is.InRange(3, 4), home.name + " bedrooms");
                    StringAssert.StartsWith(bedrooms + "-bedroom", h.label);
                    int garage = 0, driveway = 0, mailbox = 0;
                    foreach (MapRoom r in home.GetComponentsInChildren<MapRoom>(true))
                    {
                        if (r.kind == MapRoomKind.Garage) garage++;
                        if (r.kind == MapRoomKind.Driveway) driveway++;
                        if (r.kind == MapRoomKind.Mailbox) { mailbox++; Assert.IsNotNull(r.transform.Find("Mailbox")); }
                    }
                    Assert.AreEqual(1, garage, home.name + " garage");
                    Assert.AreEqual(1, driveway, home.name + " driveway");
                    Assert.AreEqual(1, mailbox, home.name + " mailbox");
                }
            }
        }

        // ---------------------------------------------------------------- corporate

        [Test]
        public void Corporate_FirstStoryOnly_LobbyAtEntrance_OutOfOrderElevator()
        {
            for (int i = 1; i <= MapCount; i++)
            {
                GameObject p = Prefab(i);
                foreach (MapRoom bld in Rooms(p, MapRoomKind.CorporateBuilding))
                {
                    Transform shell = bld.transform.parent;
                    VoxelVolume v = shell.GetComponentInChildren<VoxelVolume>(true);
                    Assert.LessOrEqual((v.size.y - 1) * v.voxelSize.y, 5f, "only the first storey is built");
                    Assert.IsTrue(bld.label.Contains("first floor"));
                    MapRoom lobby = null, elevator = null;
                    foreach (MapRoom r in shell.GetComponentsInChildren<MapRoom>(true))
                    {
                        if (r.kind == MapRoomKind.Lobby) lobby = r;
                        if (r.kind == MapRoomKind.Elevator) elevator = r;
                    }
                    Assert.IsNotNull(lobby, shell.name + " lobby");
                    Assert.IsNotNull(elevator, shell.name + " elevator");
                    // the lobby touches the front (entrance) wall: front = local z 0 of the shell
                    Vector3 lobbyLocal = shell.InverseTransformPoint(lobby.transform.position);
                    float frontZ = -bld.size.z * 0.5f;
                    Assert.Less(lobbyLocal.z - lobby.size.z * 0.5f - frontZ, 1.0f, "lobby must be adjacent to the entrance");
                    Bounds lb = lobby.WorldBounds; lb.Expand(2f); // shares a wall with the lobby
                    Assert.IsTrue(lb.Intersects(elevator.WorldBounds), "elevator must open off the main lobby");
                    StringAssert.Contains("OUT OF ORDER", elevator.label);
                    Assert.IsNotNull(elevator.transform.Find("Out Of Order Sign"));
                    Assert.IsNotNull(elevator.transform.Find("Caution Tape"));
                    bool text = false;
                    foreach (TextMesh t in elevator.GetComponentsInChildren<TextMesh>(true)) if (t.text.Replace("\n", " ") == "OUT OF ORDER") text = true;
                    Assert.IsTrue(text, "out-of-order sign text");
                }
            }
        }

        [Test]
        public void Corporate_RowsOfCubicles_WithEveryItem()
        {
            string[] items = { "Desk", "Desk Shelf", "Computer", "Monitor", "Keyboard", "Mouse", "Speaker L", "Speaker R" };
            for (int i = 1; i <= MapCount; i++)
            {
                GameObject p = Prefab(i);
                foreach (MapRoom bld in Rooms(p, MapRoomKind.CorporateBuilding))
                {
                    int rows = 0;
                    foreach (MapRoom r in bld.transform.parent.GetComponentsInChildren<MapRoom>(true))
                    {
                        if (r.kind != MapRoomKind.CubicleRow) continue;
                        rows++;
                        int cubes = 0;
                        foreach (MapRoom c in r.GetComponentsInChildren<MapRoom>(true))
                        {
                            if (c.kind != MapRoomKind.Cubicle) continue;
                            cubes++;
                            foreach (string item in items) Assert.IsNotNull(c.transform.Find(item), c.name + " is missing " + item);
                        }
                        Assert.GreaterOrEqual(cubes, 8, r.name);
                    }
                    Assert.GreaterOrEqual(rows, 3, bld.name + " cubicle rows");
                }
                Assert.AreEqual(p.GetComponent<MapInfo>().cubicles, Rooms(p, MapRoomKind.Cubicle).Count);
            }
        }

        // ---------------------------------------------------------------- voxels + textures

        [Test]
        public void Map_IsTexturedVoxels_InTheSharedArtStyle()
        {
            string json = File.ReadAllText("Assets/ClosingCrew/Art/Maps/Textures/atlas.json");
            AtlasJson atlas = JsonUtility.FromJson<AtlasJson>(json);
            Assert.AreEqual(VoxelPalette.TileCount, atlas.tiles.Length);
            for (int i = 0; i < atlas.tiles.Length; i++)
            {
                Assert.AreEqual(((VoxelTile)i).ToString().ToLowerInvariant(), atlas.tiles[i].name.Replace("_", ""), "atlas tile " + i);
                Rect r = VoxelPalette.TileUV((VoxelTile)i);
                Assert.AreEqual(atlas.tiles[i].u0, r.xMin, 1e-4f);
                Assert.AreEqual(atlas.tiles[i].v0, r.yMin, 1e-4f);
            }
            GameObject p = Prefab(1);
            VoxelVolume[] vols = p.GetComponentsInChildren<VoxelVolume>(true);
            Assert.Greater(vols.Length, 10);
            foreach (VoxelVolume v in vols)
            {
                Assert.IsNotNull(v.material, v.name);
                Assert.AreEqual("voxel_atlas", v.material.GetTexture("_BaseMap").name, v.name + " is not textured with the style atlas");
                Assert.AreEqual(v.size.x * v.size.y * v.size.z, v.voxels.Length);
            }
            foreach (MeshRenderer r in p.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.GetComponent<TextMesh>() != null) continue;
                Texture t = r.sharedMaterial != null && r.sharedMaterial.HasProperty("_BaseMap") ? r.sharedMaterial.GetTexture("_BaseMap") : null;
                Assert.IsNotNull(t, r.name + " has no texture");
                Assert.AreEqual("voxel_atlas", t.name, r.name);
            }
        }

        [Serializable] class AtlasTile { public string name; public float u0, v0, u1, v1; }
        [Serializable] class AtlasJson { public AtlasTile[] tiles; }

        [Test]
        public void VoxelMesher_CullsHiddenFaces()
        {
            VoxelMesher.Buffers b = new VoxelMesher.Buffers();
            byte m = VoxelPalette.M(VoxelTile.Brick);
            VoxelMesher.Append(b, (x, y, z) => x == 0 && y == 0 && z == 0 ? m : VoxelPalette.Empty, Vector3Int.zero, Vector3Int.one, Vector3.one, Vector3.zero);
            Assert.AreEqual(24, b.v.Count, "one voxel = 6 faces");
            b.Clear();
            VoxelMesher.Append(b, (x, y, z) => (x == 0 || x == 1) && y == 0 && z == 0 ? m : VoxelPalette.Empty, Vector3Int.zero, new Vector3Int(2, 1, 1), Vector3.one, Vector3.zero);
            Assert.AreEqual(40, b.v.Count, "two touching voxels share a hidden face pair");
            Rect uv = VoxelPalette.TileUV(VoxelTile.Brick);
            foreach (Vector2 u in b.uv) Assert.IsTrue(u.x >= uv.xMin - 1e-5f && u.x <= uv.xMax + 1e-5f && u.y >= uv.yMin - 1e-5f && u.y <= uv.yMax + 1e-5f);
        }

        [UnityTest]
        public IEnumerator Map_LoadsAsMeshedVoxelChunks_WithColliders()
        {
            GameObject map = Spawn(2);
            yield return null;
            foreach (VoxelVolume v in map.GetComponentsInChildren<VoxelVolume>())
                Assert.Greater(v.ChunkCount, 0, v.name + " was not meshed");
            Assert.IsTrue(Physics.Raycast(new Vector3(0, 50, -45), Vector3.down, 100f), "the lot has no collider");
        }

        // ---------------------------------------------------------------- destructibility

        [Test]
        public void EveryBuilding_IsDestructible()
        {
            for (int i = 1; i <= MapCount; i++)
            {
                GameObject p = Prefab(i);
                int store = 0, homes = 0, offices = 0;
                foreach (DestructibleBuilding d in p.GetComponentsInChildren<DestructibleBuilding>(true))
                {
                    Assert.Greater(d.InitialSolid, 100, d.buildingName);
                    if (d.buildingName == "Grocery Store") store++;
                    else if (d.buildingName.StartsWith("House") && !d.buildingName.EndsWith("Roof")) { homes++; Assert.AreEqual(1, d.dependents.Count, "roof comes down with the walls"); }
                    else if (d.buildingName.StartsWith("Corporate")) offices++;
                }
                Assert.AreEqual(1, store);
                Assert.AreEqual(p.GetComponent<MapInfo>().houses, homes);
                Assert.AreEqual(p.GetComponent<MapInfo>().corporateBuildings, offices);
            }
        }

        [UnityTest]
        public IEnumerator Blast_RemovesVoxels_DropsUnsupported_AndCollapses()
        {
            GameObject map = Spawn(1);
            yield return null;
            DestructibleBuilding store = null, home = null;
            foreach (DestructibleBuilding d in map.GetComponentsInChildren<DestructibleBuilding>())
            {
                if (d.buildingName == "Grocery Store") store = d;
                if (home == null && d.buildingName.StartsWith("House") && !d.buildingName.EndsWith("Roof")) home = d;
            }
            int before = store.Volume.SolidCount(1);
            Bounds sb = Rooms(map, MapRoomKind.GroceryStore)[0].WorldBounds;
            // knock a hole through the full-height back wall
            Vector3 wall = new Vector3(sb.center.x - 5f, 0f, sb.max.z - 0.25f);
            int removed = 0;
            for (float y = 0.5f; y < 4.5f; y += 1.2f) removed += store.DamageAt(wall + Vector3.up * y, 1.4f);
            Assert.Greater(removed, 20);
            Assert.Less(store.Volume.SolidCount(1), before);
            Assert.Less(store.Integrity, 1f);
            Assert.IsFalse(store.Collapsed);
            yield return null; // chunks re-mesh
            Assert.Greater(GameObject.Find("Grocery Store Debris") != null ? 1 : 0, 0, "blasts throw debris");

            // collapse a home: walls and its roof come down, the floor stays
            int floor = home.Volume.SolidCount(0) - home.Volume.SolidCount(1);
            // knock the bottom out of every wall until the house gives way
            for (float x = 0.5f; x < 20f && !home.Collapsed; x += 1.5f)
                for (float z = 0.25f; z < 11f && !home.Collapsed; z += 1.5f)
                    home.DamageAt(home.transform.TransformPoint(new Vector3(x, 0.75f, z)), 1.6f);
            Assert.IsTrue(home.Collapsed, "home never collapsed");
            Assert.AreEqual(0, home.Volume.SolidCount(1), "walls still standing");
            Assert.AreEqual(floor, home.Volume.SolidCount(0), "the floor slab must survive");
            Assert.IsTrue(home.dependents[0].Collapsed, "the roof did not come down");
        }

        // ---------------------------------------------------------------- revision regression tests (MapEvaluationReport)

        static readonly Vector3 CamFwd = new Vector3(1f, 0f, 1f).normalized;

        [Test]
        public void D1_BuildingFloors_SitAboveTheGround_NoZFighting()
        {
            GameObject p = Prefab(1);
            foreach (DestructibleBuilding d in p.GetComponentsInChildren<DestructibleBuilding>(true))
            {
                if (d.name == "Roof") continue;
                float floorTop = d.transform.TransformPoint(d.Volume.origin + Vector3.up * d.Volume.voxelSize.y).y;
                Assert.AreEqual(MapGenerator.FloorLift, floorTop, 0.005f, d.buildingName + " floor coincides with the ground");
            }
        }

        [Test]
        public void D2_NoStreetLight_OnADrivewayRoadOrJunction()
        {
            for (int i = 1; i <= MapCount; i++)
            {
                GameObject p = Prefab(i);
                VoxelVolume ground = p.transform.Find("Ground/Ground Voxels").GetComponent<VoxelVolume>();
                List<Bounds> roads = new List<Bounds>();
                foreach (MapRoom r in Rooms(p, MapRoomKind.Road)) roads.Add(r.WorldBounds);
                foreach (MapRoom r in Rooms(p, MapRoomKind.Driveway)) roads.Add(r.WorldBounds);
                foreach (StreetLight l in p.GetComponent<MapDayNight>().streetLights)
                {
                    Vector3 pos = l.transform.position;
                    Vector3Int c = ground.LocalToVoxel(pos);
                    VoxelTile t = VoxelPalette.TileOf(ground.Get(c.x, 0, c.z));
                    bool lot = t == VoxelTile.Asphalt || t == VoxelTile.AsphaltStripeX || t == VoxelTile.AsphaltStripeZ; // parking-lot surface
                    Assert.IsTrue(t == VoxelTile.Concrete || t == VoxelTile.Grass || lot, "Map" + i + " pole on " + t + " at " + pos);
                    foreach (Bounds b in roads) Assert.IsFalse(ContainsXZ(b, pos, -0.3f), "Map" + i + " pole in a road / driveway at " + pos);
                }
            }
        }

        [Test]
        public void D3_Cubicles_OpenTowardTheCamera_OnEveryMap()
        {
            for (int i = 1; i <= MapCount; i++)
                foreach (MapRoom c in Rooms(Prefab(i), MapRoomKind.Cubicle))
                {
                    Vector3 open = c.transform.rotation * Vector3.back; // a cubicle is open on its local -z side
                    Assert.Less(Vector3.Dot(open, CamFwd), 0f, "Map" + i + " " + c.name + " turns its back to the camera");
                }
        }

        [Test]
        public void D4_CameraSideWalls_AreCutAway()
        {
            for (int i = 1; i <= MapCount; i++)
            {
                GameObject p = Prefab(i);
                foreach (DestructibleBuilding d in p.GetComponentsInChildren<DestructibleBuilding>(true))
                {
                    if (!(d.buildingName == "Grocery Store" || d.buildingName.StartsWith("Corporate"))) continue;
                    VoxelVolume v = d.Volume;
                    int maxCamSide = 0, maxFar = 0;
                    for (int edge = 0; edge < 4; edge++)
                    {
                        Vector3 outward = edge == 0 ? Vector3.back : edge == 1 ? Vector3.forward : edge == 2 ? Vector3.left : Vector3.right;
                        bool cam = Vector3.Dot(d.transform.rotation * outward, CamFwd) < -0.1f;
                        int top = 0;
                        for (int k = 1; k < (edge < 2 ? v.size.x : v.size.z) - 1; k++) // corners belong to both edges
                        {
                            int x = edge < 2 ? k : (edge == 2 ? 0 : v.size.x - 1), z = edge < 2 ? (edge == 0 ? 0 : v.size.z - 1) : k;
                            for (int y = v.size.y - 1; y > 0; y--) if (v.Get(x, y, z) != VoxelPalette.Empty) { top = Mathf.Max(top, y); break; }
                        }
                        if (cam) maxCamSide = Mathf.Max(maxCamSide, top); else maxFar = Mathf.Max(maxFar, top);
                    }
                    Assert.LessOrEqual(maxCamSide * v.voxelSize.y, MapGenerator.CutawayHeight + 0.01f, "Map" + i + " " + d.buildingName + " camera-side wall hides the interior");
                    Assert.Greater(maxFar * v.voxelSize.y, 3.5f, d.buildingName + " far walls should stay full height");
                }
            }
        }

        [Test]
        public void D5_ShelfTextures_SpanTheirFaces()
        {
            Mesh shelf = MapProps.Model("ShelfRun").ToMesh("t");
            Rect tile = VoxelPalette.TileUV(VoxelTile.ProductsA);
            int partial = 0;
            Vector2[] uv = shelf.uv;
            for (int q = 0; q < uv.Length; q += 4)
            {
                float w = Mathf.Abs(uv[q + 1].x - uv[q].x);
                if (uv[q].x >= tile.xMin - 1e-4f && uv[q].x <= tile.xMax + 1e-4f && w < tile.width * 0.5f) partial++;
            }
            Assert.Greater(partial, 8, "products should stretch across the shelf, not repeat per 25 cm voxel");
            Object.DestroyImmediate(shelf);
        }

        [Test]
        public void D6_SignsStandOnTheirOwn_AndReadFromTheCamera()
        {
            for (int i = 1; i <= MapCount; i++)
            {
                GameObject p = Prefab(i);
                foreach (TextMesh t in p.GetComponentsInChildren<TextMesh>(true))
                {
                    Assert.IsNull(t.GetComponentInParent<DestructibleBuilding>(), t.text + " hangs on a destructible wall");
                    Vector3 readFrom = t.transform.rotation * Vector3.back; // text reads from its local -z side
                    Assert.Less(Vector3.Dot(readFrom, CamFwd), 0.01f, "Map" + i + " text reads mirrored from the camera: " + t.text);
                }
                Assert.IsNotNull(p.transform.Find("Grocery Store/Store Sign Pylon"));
            }
        }

        [Test]
        public void D7_BreakRoomChairs_FaceTheTable()
        {
            Transform br = Rooms(Prefab(1), MapRoomKind.BreakRoom)[0].transform;
            Transform table = br.Find("Table");
            foreach (Transform c in Named(br, "Chair"))
            {
                Vector3 facing = c.rotation * Vector3.back; // a chair seat faces its local -z
                Vector3 toTable = table.position - c.position; toTable.y = 0f;
                Assert.Greater(Vector3.Dot(facing, toTable.normalized), 0.5f, c.name + " faces away from the table");
            }
        }

        [Test]
        public void D9_NoParkedCar_OnALightPole()
        {
            for (int i = 1; i <= MapCount; i++)
            {
                GameObject p = Prefab(i);
                List<StreetLight> poles = p.GetComponent<MapDayNight>().streetLights;
                foreach (Transform car in Named(p.transform, "Parked Car"))
                    foreach (StreetLight l in poles)
                    {
                        Vector3 lp = car.InverseTransformPoint(l.transform.position);
                        Assert.IsFalse(Mathf.Abs(lp.x) < 1.2f && Mathf.Abs(lp.z) < 2.4f, "Map" + i + " pole through a car at " + car.position);
                    }
            }
        }

        [Test]
        public void D10_Homes_HaveAnOpenFrontDoor_AndNoHoleBesideTheGarage()
        {
            foreach (DestructibleBuilding d in Prefab(1).GetComponentsInChildren<DestructibleBuilding>(true))
            {
                if (!d.buildingName.StartsWith("House") || d.buildingName.EndsWith("Roof")) continue;
                VoxelVolume v = d.Volume;
                Assert.AreEqual(VoxelPalette.Empty, v.Get(12, 2, 0), d.buildingName + " front door is closed");
                Assert.AreNotEqual(VoxelPalette.Empty, v.Get(28, 2, 0), d.buildingName + " gap beside the garage door");
            }
        }

        [Test]
        public void D16_StreetNames_AreUnique()
        {
            for (int i = 1; i <= MapCount; i++)
            {
                HashSet<string> names = new HashSet<string>();
                foreach (MapRoom r in Rooms(Prefab(i), MapRoomKind.Road)) Assert.IsTrue(names.Add(r.label), "Map" + i + " duplicate road " + r.label);
            }
        }

        [Test]
        public void D17_StoreLayouts_DifferBetweenMaps()
        {
            HashSet<string> layouts = new HashSet<string>();
            for (int i = 1; i <= MapCount; i++)
            {
                MapInfo info = Prefab(i).GetComponent<MapInfo>();
                layouts.Add(info.checkoutLanes + "/" + info.aislesEastWest);
            }
            Assert.AreEqual(MapCount, layouts.Count);
        }

        // ---------------------------------------------------------------- review scene

        [UnityTest]
        public IEnumerator ReviewScene_IsometricCamera_LooksAtTheMap()
        {
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath), "MapReview.unity missing");
            AsyncOperation op = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath,
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Additive));
            while (!op.isDone) yield return null;
            UnityEngine.SceneManagement.Scene scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(ScenePath);
            try
            {
                MapReviewDirector director = null;
                foreach (GameObject root in scene.GetRootGameObjects()) if (director == null) director = root.GetComponentInChildren<MapReviewDirector>();
                Assert.IsNotNull(director);
                Assert.AreEqual(MapCount, director.maps.Count);
                Assert.AreEqual(MapCount, director.prefabs.Count);
                yield return null;
                yield return null;
                Camera cam = director.reviewCamera;
                Assert.IsTrue(cam.orthographic, "isometric = orthographic");
                Vector3 e = cam.transform.eulerAngles;
                Assert.AreEqual(40f, e.x, 0.5f);
                Assert.AreEqual(45f, e.y, 0.5f);
                Assert.IsTrue(director.CurrentMap.activeInHierarchy);
                Ray centre = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
                RaycastHit hit;
                Assert.IsTrue(Physics.Raycast(centre, out hit, 2000f), "the camera does not look at the map");
                Assert.IsTrue(hit.collider.transform.IsChildOf(director.CurrentMap.transform));
                director.SelectMap(1);
                Assert.IsTrue(director.maps[1].activeSelf);
                Assert.IsFalse(director.maps[0].activeSelf);
                director.SetNight(true);
                Assert.IsTrue(director.IsNight);
                director.SetRoofsHidden(true);
                foreach (DestructibleBuilding d in director.CurrentMap.GetComponentsInChildren<DestructibleBuilding>(true))
                    if (d.name == "Roof") Assert.IsFalse(d.gameObject.activeSelf);
            }
            finally
            {
                UnityEngine.SceneManagement.SceneManager.UnloadSceneAsync(scene);
            }
        }
    }
}
#endif
