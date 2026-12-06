using System.Collections.Generic;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// Generates one Closing Crew map (Map Generator Pipeline) from a seed: a 3D textured voxel world with five biomes.
    ///   Grocery store (centre): large, destructible; 8-9 checkout lanes, sales-floor aisles, 3 bathrooms, a crew break
    ///     room (lockers, table and chairs, counter with sink and microwave), a wine / spirits / beer shop, 2 walk-in
    ///     freezers, a back room where the truck drops pallets, and a backup generator.
    ///   Parking lot: surrounds the store on every side; striped stalls, parked cars, cart corrals, street lights.
    ///   Roads: an avenue, two connector roads and a back road, with dashed centre lines, sidewalks and street lights.
    ///   Suburban neighbourhood (one side): streets of 3-4 bedroom homes with garages, driveways and mailboxes, lit streets.
    ///   Corporate campus (other side): 1-2 large office buildings, first storey only: lobby by the entrance, an
    ///     out-of-order elevator off the lobby, rows of cubicles (desk, desk shelf, computer, monitor, keyboard, mouse,
    ///     speakers), plus their own lit car park.
    /// Every building is a <see cref="DestructibleBuilding"/>. Street lights turn on at night (<see cref="MapDayNight"/>).
    /// World units are metres; x east, z north; the store's front faces south (-z).
    /// </summary>
    /// <summary>Layout choices for one map; 0 = let the seed decide.</summary>
    [System.Serializable]
    public struct MapOptions
    {
        [Tooltip("+1 neighbourhood east / corporate west, -1 mirrored.")] public int neighborhoodSide;
        [Tooltip("1 or 2 office buildings.")] public int officeBuildings;
        [Tooltip("8-9 checkout lanes (Studio Director: never more than 9; lane 10 would run into the service desk).")] public int checkoutLanes;
        [Tooltip("Neighbourhood streets: 2 or 3.")] public int streets;
        [Tooltip("Store aisles: 1 north-south, 2 east-west.")] public int aisles;
    }

    public class MapGenerator
    {
        // Ground volume covers x [GX0, GX0 + GW), z [GZ0, GZ0 + GD) at 1 m x 0.2 m voxels (layer 0 surface, layer 1 raised).
        public const float GX0 = -176f, GZ0 = -76f;
        public const int GW = 352, GD = 162;
        public const float LightSpacing = 16f;
        /// <summary>Most checkout lanes a store gets (Studio Director decision; lane 10 would collide with the service desk).</summary>
        public const int MaxCheckoutLanes = 9;
        const float V = 0.5f; // building voxel size
        /// <summary>Building floors sit this far above the ground surface so the two never z-fight (eval D1).</summary>
        public const float FloorLift = 0.04f;
        /// <summary>Base height of a street light's head: above the pole arm's bottom (6.6) and with its top (6.75) above
        /// the arm's top (6.7), so no face of the arm lies in a face of the head.</summary>
        public const float StreetLightHeadY = 6.55f;
        /// <summary>Height of cut-away walls: camera-side exterior walls and interior partitions (eval D4).</summary>
        public const float CutawayHeight = 1.2f;
        static readonly Vector3 CameraForward = new Vector3(1f, 0f, 1f).normalized; // the isometric game / review camera looks north-east

        readonly IMapAssets A;
        readonly System.Random rng;
        MapOptions options;
        Transform root, groundRoot, propsRoot;
        VoxelVolume ground;
        MapInfo info;
        MapDayNight dayNight;
        int side; // neighbourhood side (+1 east / -1 west); the corporate campus is on -side

        MapGenerator(IMapAssets assets, int seed)
        {
            A = assets;
            rng = new System.Random(seed);
        }

        float Range(float a, float b) { return a + (float)rng.NextDouble() * (b - a); }

        /// <summary>Builds MapX for a seed. The caller owns (and may save) the returned root.</summary>
        public static GameObject Generate(int mapIndex, int seed, IMapAssets assets)
        {
            return Generate(mapIndex, seed, assets, new MapOptions());
        }

        public static GameObject Generate(int mapIndex, int seed, IMapAssets assets, MapOptions options)
        {
            MapGenerator g = new MapGenerator(assets, seed);
            g.options = options;
            return g.Build(mapIndex, seed);
        }

        GameObject Build(int mapIndex, int seed)
        {
            GameObject go = new GameObject("Map" + mapIndex);
            root = go.transform;
            info = go.AddComponent<MapInfo>();
            info.mapIndex = mapIndex;
            info.seed = seed;
            side = options.neighborhoodSide != 0 ? (options.neighborhoodSide > 0 ? 1 : -1) : (rng.NextDouble() < 0.5 ? 1 : -1);
            info.neighborhoodSide = side;
            info.bounds = new Bounds(new Vector3(GX0 + GW * 0.5f, 0f, GZ0 + GD * 0.5f), new Vector3(GW, 20f, GD));

            dayNight = go.AddComponent<MapDayNight>();
            GameObject sun = new GameObject("Sun");
            sun.transform.SetParent(root, false);
            Light l = sun.AddComponent<Light>();
            l.type = LightType.Directional;
            l.shadows = LightShadows.Soft;
            dayNight.sun = l;

            groundRoot = Child("Ground", root).transform;
            propsRoot = Child("Outdoor Props", root).transform;
            BuildGround();
            BuildStore();
            BuildParkingLot();
            BuildRoads();
            BuildNeighborhood();
            BuildCorporateCampus();
            float zTop = GZ0 + GD;
            foreach (int s in new[] { -1, 1 })
                ConnectorLights(s < 0 ? "West Connector" : "East Connector", s * 72f, -50f, zTop - 4f, s < 0 ? Vector3.right : Vector3.left, connectorJunctions[s]);
            Declutter();
            VaryAsphalt();
            ground.Rebuild();
            dayNight.Apply();
            return go;
        }

        // ================================================================ helpers

        static GameObject Child(string name, Transform parent)
        {
            GameObject g = new GameObject(name);
            g.transform.SetParent(parent, false);
            return g;
        }

        /// <summary>Places a voxel prop. Its front (-z) is turned by yaw degrees.</summary>
        GameObject Prop(string name, Transform parent, Vector3 localPos, float yaw, string objName = null, Material material = null)
        {
            GameObject g = new GameObject(objName ?? name);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = localPos;
            g.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Mesh mesh = A.Prop(name);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            g.AddComponent<MeshRenderer>().sharedMaterial = material != null ? material : A.Atlas;
            if (MapProps.HasCollider(name))
            {
                BoxCollider bc = g.AddComponent<BoxCollider>();
                bc.center = mesh.bounds.center;
                bc.size = mesh.bounds.size;
            }
            return g;
        }

        MapRoom Room(Transform parent, MapRoomKind kind, string label, Vector3 localCentre, Vector3 size)
        {
            GameObject g = Child(kind + (string.IsNullOrEmpty(label) ? "" : " - " + label), parent);
            g.transform.localPosition = localCentre;
            MapRoom r = g.AddComponent<MapRoom>();
            r.kind = kind;
            r.label = label;
            r.size = size;
            return r;
        }

        TextMesh Text(Transform parent, string text, Vector3 localPos, float yaw, float size, Color c)
        {
            GameObject g = Child("Text - " + text.Replace("\n", " "), parent);
            g.transform.localPosition = localPos;
            g.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            TextMesh t = g.AddComponent<TextMesh>();
            t.text = text;
            Font f = UiSkin.BodyBoldFont != null ? UiSkin.BodyBoldFont : A.Font; // PT Serif (Style Guide item d)
            t.font = f;
            t.fontSize = 64;
            t.characterSize = size / 10f;
            t.anchor = TextAnchor.MiddleCenter;
            t.alignment = TextAlignment.Center;
            t.color = c;
            t.fontStyle = FontStyle.Bold;
            if (f != null) g.GetComponent<MeshRenderer>().sharedMaterial = f.material;
            return t;
        }

        // ================================================================ ground

        void BuildGround()
        {
            GameObject g = Child("Ground Voxels", groundRoot);
            ground = g.AddComponent<VoxelVolume>();
            ground.material = A.Atlas;
            ground.chunkSize = 32;
            ground.Allocate(new Vector3Int(GW, 2, GD), new Vector3(1f, 0.2f, 1f), new Vector3(GX0, -0.2f, GZ0));
            ground.Fill(Vector3Int.zero, new Vector3Int(GW, 1, GD), VoxelPalette.M(VoxelTile.Grass));
        }

        /// <summary>Paints ground cells whose centres lie in [x0, x1) x [z0, z1). raised = curb-high (sidewalks).</summary>
        void Paint(float x0, float z0, float x1, float z1, VoxelTile tile, bool raised = false)
        {
            if (x1 < x0) { float t = x0; x0 = x1; x1 = t; }
            if (z1 < z0) { float t = z0; z0 = z1; z1 = t; }
            int i0 = Mathf.Max(0, Mathf.CeilToInt(x0 - GX0 - 0.5f)), i1 = Mathf.Min(GW, Mathf.CeilToInt(x1 - GX0 - 0.5f));
            int k0 = Mathf.Max(0, Mathf.CeilToInt(z0 - GZ0 - 0.5f)), k1 = Mathf.Min(GD, Mathf.CeilToInt(z1 - GZ0 - 0.5f));
            byte m = VoxelPalette.M(tile);
            for (int k = k0; k < k1; k++)
                for (int i = i0; i < i1; i++)
                {
                    ground.voxels[(k * 2 + 0) * GW + i] = m;
                    ground.voxels[(k * 2 + 1) * GW + i] = raised ? m : VoxelPalette.Empty;
                }
        }

        void PaintCell(float x, float z, VoxelTile tile) { Paint(x, z, x + 1f, z + 1f, tile); }

        /// <summary>A well-mixed hash of a cell and the map seed: per-cell surface variants that don't use the shared rng,
        /// so every map's layout stays exactly as before.</summary>
        static uint CellHash(int x, int z, int seed)
        {
            uint h = (uint)(x * 73856093) ^ (uint)(z * 19349663) ^ (uint)(seed * 83492791);
            h ^= h >> 13;
            h *= 0x5bd1e995;
            h ^= h >> 15;
            return h;
        }

        /// <summary>Juice2 A8: plain asphalt cells become one of three variants by a hash of the cell - the stained one on
        /// 1 cell in 4, clean on 5 in 8, a faint old patch on 1 in 8 - so no stain or crack repeats on every 1 m cell.</summary>
        void VaryAsphalt()
        {
            byte plain = VoxelPalette.M(VoxelTile.Asphalt), clean = VoxelPalette.M(VoxelTile.AsphaltClean), patch = VoxelPalette.M(VoxelTile.AsphaltPatch);
            for (int k = 0; k < GD; k++)
                for (int i = 0; i < GW; i++)
                {
                    int idx = (k * 2) * GW + i;
                    if (ground.voxels[idx] != plain) continue;
                    uint v = CellHash(i, k, info.seed) % 8;
                    if (v >= 2) ground.voxels[idx] = v < 7 ? clean : patch;
                }
        }

        /// <summary>A sidewalk strip (raised concrete).</summary>
        void Sidewalk(float x0, float z0, float x1, float z1) { Paint(x0, z0, x1, z1, VoxelTile.Concrete, true); }

        // ================================================================ street lights

        StreetLight PlaceStreetLight(Transform parent, Vector3 world, float yaw)
        {
            GameObject g = Child("StreetLight", parent);
            g.transform.position = world;
            g.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            StreetLight sl = g.AddComponent<StreetLight>();
            Prop("StreetLightPole", g.transform, Vector3.zero, 0f, "Pole");
            // The head sits at 6.55..6.75, so the pole's arm (6.6..6.7) ends inside it: at 6.5 the two shared their
            // top face at 6.7 and z-fought.
            GameObject head = Prop("StreetLightHead", g.transform, new Vector3(0f, StreetLightHeadY, -0.75f), 0f, "Head", A.LampOff);
            sl.head = head.GetComponent<MeshRenderer>();
            sl.offMaterial = A.LampOff;
            sl.onMaterial = A.LampOn;
            GameObject lg = Child("Lamp", g.transform);
            lg.transform.localPosition = new Vector3(0f, 6.35f, -0.75f);
            lg.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            Light l = lg.AddComponent<Light>();
            l.type = LightType.Spot;
            // Warm sodium pools that read in the mist (Style Guide items m, n).
            l.range = 24f;
            l.spotAngle = 128f;
            l.innerSpotAngle = 40f;
            l.intensity = StreetLight.DefaultIntensity; // URP physical falloff: ~3 at the ground 6 m below
            sl.fullIntensity = StreetLight.DefaultIntensity; // saved separately: the Light is dimmed to 0 by day
            l.color = new Color(1f, 0.68f, 0.36f);
            l.shadows = LightShadows.None;
            l.enabled = false;
            sl.lamp = l;
            // A9: the head's glowing core, seen from above; it copies this lamp's fade and stutter. Round 2 (D7): a 0.15 m
            // core (it was a 0.55 m disc that blew out to a white sticker) in an ink ring, inside a 0.6 m amber halo.
            LampGlow(g.transform, new Vector3(0f, StreetLightHeadY + 0.05f, -0.75f), 0.6f, 0.15f, 0.6f, SodiumGlow).follow = sl;
            dayNight.streetLights.Add(sl);
            info.streetLights++;
            return sl;
        }

        /// <summary>Street lights at an even interval along a straight line; the arms point toward 'facing'.</summary>
        StreetLightRun LightRun(string label, Vector3 a, Vector3 b, Vector3 facing, float spacing = LightSpacing)
        {
            GameObject g = Child("Street Lights - " + label, propsRoot);
            StreetLightRun run = g.AddComponent<StreetLightRun>();
            run.label = label;
            run.spacing = spacing;
            float len = Vector3.Distance(a, b);
            int n = Mathf.FloorToInt(len / spacing + 1e-3f) + 1;
            Vector3 dir = (b - a).normalized;
            Vector3 start = a + dir * (len - (n - 1) * spacing) * 0.5f; // centred on the run
            float yaw = Quaternion.LookRotation(-facing.normalized, Vector3.up).eulerAngles.y;
            for (int i = 0; i < n; i++) run.lights.Add(PlaceStreetLight(g.transform, start + dir * (i * spacing), yaw));
            return run;
        }

        /// <summary>Lights along a connector road, in segments that stop short of every street or drive that meets it,
        /// so no pole stands in a junction (eval D2). Each segment is evenly spaced.</summary>
        void ConnectorLights(string label, float x, float z0, float z1, Vector3 facing, List<Vector2> blocked)
        {
            blocked.Sort((p, q) => p.x.CompareTo(q.x));
            float a = z0;
            int seg = 0;
            foreach (Vector2 bz in blocked)
            {
                if (bz.x - a >= LightSpacing) LightRun(label + " " + (++seg), new Vector3(x, 0, a), new Vector3(x, 0, bz.x), facing);
                a = Mathf.Max(a, bz.y);
            }
            if (z1 - a >= LightSpacing) LightRun(label + " " + (++seg), new Vector3(x, 0, a), new Vector3(x, 0, z1), facing);
        }

        /// <summary>z ranges where something meets the connector on side s (neighbourhood streets, the office drive).</summary>
        readonly Dictionary<int, List<Vector2>> connectorJunctions = new Dictionary<int, List<Vector2>> { { 1, new List<Vector2>() }, { -1, new List<Vector2>() } };

        // ================================================================ declutter (eval D9, S-G1)

        /// <summary>The ground tile at a world point (top surface).</summary>
        public VoxelTile GroundTileAt(Vector3 world)
        {
            int i = Mathf.FloorToInt(world.x - GX0), k = Mathf.FloorToInt(world.z - GZ0);
            if (i < 0 || k < 0 || i >= GW || k >= GD) return VoxelTile.Grass;
            return VoxelPalette.TileOf(ground.voxels[(k * 2) * GW + i]);
        }

        /// <summary>Final pass: removes parked cars a light pole stands in, and trees or bushes that ended up on a
        /// road, driveway, sidewalk or next to a pole.</summary>
        readonly List<Vector3> corralSpots = new List<Vector3>();

        void Declutter()
        {
            List<Vector3> poles = new List<Vector3>();
            foreach (StreetLight l in dayNight.streetLights) poles.Add(l.transform.position);
            List<GameObject> doomed = new List<GameObject>();
            foreach (Transform tr in root.GetComponentsInChildren<Transform>(true))
            {
                GameObject g = tr.gameObject;
                if (g.name == "Parked Car")
                {
                    MapRoom room = tr.parent != null ? tr.parent.GetComponent<MapRoom>() : null;
                    if (room != null && room.kind == MapRoomKind.Garage) continue;
                    bool removed = false;
                    foreach (Vector3 p in poles)
                    {
                        Vector3 lp = tr.InverseTransformPoint(p);
                        if (Mathf.Abs(lp.x) < 1.4f && Mathf.Abs(lp.z) < 2.7f) { doomed.Add(g); info.parkedCars--; removed = true; break; }
                    }
                    // A cart corral took this stall.
                    if (!removed)
                        foreach (Vector3 p in corralSpots)
                            if (Mathf.Abs(tr.position.x - p.x) < 1.5f && Mathf.Abs(tr.position.z - p.z) < 2.75f) { doomed.Add(g); info.parkedCars--; break; }
                }
                else if ((g.name == "Tree" || g.name == "Bush") && tr.parent == propsRoot)
                {
                    VoxelTile t = GroundTileAt(tr.position);
                    bool onPavement = t != VoxelTile.Grass && t != VoxelTile.Dirt && t != VoxelTile.Hedge;
                    bool byPole = false;
                    foreach (Vector3 p in poles) if (Vector2.Distance(new Vector2(p.x, p.z), new Vector2(tr.position.x, tr.position.z)) < 2.5f) byPole = true;
                    if (onPavement || byPole) doomed.Add(g);
                }
            }
            foreach (GameObject g in doomed) Object.DestroyImmediate(g);
        }

        // ================================================================ trees, cars

        void Tree(Vector3 p) { Prop(rng.NextDouble() < 0.75 ? "Tree" : "Bush", propsRoot, p, (float)rng.Next(4) * 90f); }

        static readonly Color[] CarPaint =
        {
            new Color(0.62f, 0.16f, 0.12f), new Color(0.22f, 0.32f, 0.52f), new Color(0.3f, 0.42f, 0.28f), new Color(0.82f, 0.8f, 0.74f),
            new Color(0.29f, 0.247f, 0.22f), new Color(0.6f, 0.48f, 0.26f), new Color(0.5f, 0.5f, 0.54f),   // darkest #4A3F38 (Juice2 A10)
        };

        /// <summary>A row of striped parking stalls (3 m wide, depth along the other axis); some get a parked car.</summary>
        void StallRow(float x0, float z0, float x1, float z1, bool alongX, float carChance, Transform parent)
        {
            if (alongX)
            {
                for (float x = x0; x <= x1 + 0.01f; x += 3f)
                    for (float z = z0; z < z1; z += 1f) PaintCell(x, z, VoxelTile.AsphaltStripeZ);
                for (float x = x0; x + 3f <= x1 + 0.01f; x += 3f)
                    if (rng.NextDouble() < carChance) Car(parent, new Vector3(x + 2f, 0f, (z0 + z1) * 0.5f + 0.5f), rng.NextDouble() < 0.5 ? 0f : 180f);
            }
            else
            {
                for (float z = z0; z <= z1 + 0.01f; z += 3f)
                    for (float x = x0; x < x1; x += 1f) PaintCell(x, z, VoxelTile.AsphaltStripeX);
                for (float z = z0; z + 3f <= z1 + 0.01f; z += 3f)
                    if (rng.NextDouble() < carChance) Car(parent, new Vector3((x0 + x1) * 0.5f + 0.5f, 0f, z + 2f), rng.NextDouble() < 0.5 ? 90f : 270f);
            }
        }

        int carIndex;

        /// <summary>One car with its model and paint job (Style Guide item o): Sedan 40 % (baked red or tinted),
        /// ClassicSUV 25 % (black with the tan stripe, or tinted), CustomVan 15 % (flames or stripes), Car 20 % (tinted).
        /// The choice comes from its own Random seeded from the map seed and the car's index, not from the shared rng,
        /// so the rest of every map (homes, roofs, layout) stays identical. The shared rng still makes exactly the one
        /// paint draw a car always made; that colour tints the CarBody paint jobs.</summary>
        GameObject ParkedCar(Transform parent, Vector3 localPos, float yaw)
        {
            Color paint = CarPaint[rng.Next(CarPaint.Length)];
            System.Random pick = new System.Random(info.seed * 7919 + carIndex++);
            double roll = pick.NextDouble();
            string model;
            if (roll < 0.40) model = pick.NextDouble() < 0.5 ? "Sedan" : "SedanPaint";
            else if (roll < 0.65) model = pick.NextDouble() < 0.6 ? "ClassicSUV" : "ClassicSUVPaint";
            else if (roll < 0.80) model = pick.NextDouble() < 0.5 ? "CustomVan" : "CustomVanStripes";
            else model = "Car";
            bool tinted = model == "Car" || model == "SedanPaint" || model == "ClassicSUVPaint";
            GameObject car = Prop(model, parent, localPos, yaw, "Parked Car", tinted ? A.Tinted(paint) : null);
            AddLampGlows(car, model);
            return car;
        }

        static readonly Dictionary<string, List<NightGlow.Spot>> lampSpots = new Dictionary<string, List<NightGlow.Spot>>();

        /// <summary>Head and tail lights that glow at night (Juice2 A10, A21); off on the Mobile tier.</summary>
        static void AddLampGlows(GameObject vehicle, string model)
        {
            List<NightGlow.Spot> spots;
            if (!lampSpots.TryGetValue(model, out spots)) lampSpots[model] = spots = MapProps.LampSpots(MapProps.Model(model));
            NightGlow glow = vehicle.AddComponent<NightGlow>();
            glow.vehicle = true;
            glow.spots = new List<NightGlow.Spot>(spots);
        }

        /// <summary>A camera-facing night glow (normal zero) at a local point, pulled toward the isometric camera so the
        /// lamp's own voxels don't hide it: an inked core of radius <paramref name="core"/> inside a flat halo out to
        /// <paramref name="halo"/> (round 2, D7).</summary>
        static NightGlow LampGlow(Transform t, Vector3 local, float pull, float core, float halo, Color color)
        {
            NightGlow glow = t.gameObject.AddComponent<NightGlow>();
            glow.spots.Add(new NightGlow.Spot
            {
                position = local + t.InverseTransformDirection(NightGlow.IsoCamera * Vector3.back) * pull,
                radius = halo,
                core = core,
                ink = true,
                color = color,
            });
            return glow;
        }

        /// <summary>Lit lamp colours (Juice2 A9): sodium #FFAD5C and store warm white #FFB86B, HDR. Round 2 (D7): x 1.6 and
        /// x 2 (were x 2.4 and x 3), so the cores stay amber under the tonemapper instead of clipping to white.</summary>
        static readonly Color SodiumGlow = new Color(1f, 0.68f, 0.36f) * 1.6f, StoreLampGlow = new Color(1f, 0.72f, 0.42f) * 2f;

        void Car(Transform parent, Vector3 world, float yaw)
        {
            GameObject c = ParkedCar(parent, Vector3.zero, yaw);
            c.transform.position = world;
            info.parkedCars++;
        }

        // ================================================================ buildings

        /// <summary>A voxel building: a pivot at its footprint centre (rotated by yaw) holding a destructible volume
        /// whose local metre coordinates run from (0, 0, 0) at the footprint's min corner; y = 0 is the floor top.</summary>
        class Bld
        {
            public Transform pivot;
            public VoxelVolume vol;
            public DestructibleBuilding dest;
            public float w, d;

            public Vector3 L(float x, float y, float z) { return new Vector3(x - w * 0.5f, y, z - d * 0.5f); }

            static int I(float m) { return Mathf.RoundToInt(m / V); }

            /// <summary>Fills a metre box; y = 0 is the floor top (voxel layer 1).</summary>
            public void Box(float x0, float y0, float z0, float x1, float y1, float z1, VoxelTile t)
            {
                vol.Fill(new Vector3Int(I(x0), I(y0) + 1, I(z0)), new Vector3Int(I(x1), I(y1) + 1, I(z1)), VoxelPalette.M(t));
            }

            public void Clear(float x0, float y0, float z0, float x1, float y1, float z1)
            {
                vol.Fill(new Vector3Int(I(x0), I(y0) + 1, I(z0)), new Vector3Int(I(x1), I(y1) + 1, I(z1)), VoxelPalette.Empty);
            }

            public void Floor(float x0, float z0, float x1, float z1, VoxelTile t)
            {
                vol.Fill(new Vector3Int(I(x0), 0, I(z0)), new Vector3Int(I(x1), 1, I(z1)), VoxelPalette.M(t));
            }

            /// <summary>Swaps 1 floor voxel in <paramref name="oneIn"/> of tile <paramref name="from"/> for the variant
            /// <paramref name="to"/>, picked by a hash of the voxel (Juice2 A8: the checker's scuffs and, since round 2's
            /// R3, the concrete's marks stop repeating). The hash doesn't touch the shared rng, so layouts stay the same.</summary>
            public void VaryFloor(VoxelTile from, VoxelTile to, int oneIn, int seed)
            {
                byte a = VoxelPalette.M(from), b = VoxelPalette.M(to);
                for (int z = 0; z < vol.size.z; z++)
                    for (int x = 0; x < vol.size.x; x++)
                        if (vol.Get(x, 0, z) == a && CellHash(x, z, seed + 7) % (uint)oneIn == 0) vol.Set(x, 0, z, b);
            }

            public void WallX(float z, float x0, float x1, float h, VoxelTile t) { Box(x0, 0, z, x1, h, z + V, t); }
            public void WallZ(float x, float z0, float z1, float h, VoxelTile t) { Box(x, 0, z0, x + V, h, z1, t); }
            public Vector3 World(float x, float y, float z) { return pivot.TransformPoint(L(x, y, z)); }

            /// <summary>True when a wall whose outward normal (local) is n faces the isometric camera.</summary>
            public bool FacesCamera(Vector3 n) { return Vector3.Dot(pivot.rotation * n, CameraForward) < -0.1f; }

            /// <summary>Exterior wall height: cut away to <see cref="CutawayHeight"/> on the camera side (eval D4).</summary>
            public float Exterior(Vector3 outward, float full) { return FacesCamera(outward) ? CutawayHeight : full; }
        }

        Bld NewBuilding(string name, Transform parent, Vector3 centre, float yaw, float w, float h, float d, string buildingName)
        {
            Bld b = new Bld { w = w, d = d };
            GameObject p = Child(name, parent);
            p.transform.position = centre + Vector3.up * FloorLift;
            p.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            b.pivot = p.transform;
            GameObject vg = Child(name + " Voxels", p.transform);
            vg.transform.localPosition = b.L(0f, 0f, 0f);
            b.vol = vg.AddComponent<VoxelVolume>();
            b.vol.material = A.Atlas;
            b.vol.Allocate(new Vector3Int(Mathf.RoundToInt(w / V), Mathf.RoundToInt(h / V) + 1, Mathf.RoundToInt(d / V)), Vector3.one * V, new Vector3(0f, -V, 0f));
            b.dest = vg.AddComponent<DestructibleBuilding>();
            b.dest.buildingName = buildingName;
            b.dest.floorLayers = 1;
            return b;
        }

        /// <summary>Always-on warm ceiling lights inside a building (stores and offices stay lit at night, as in the mockups).
        /// Fixtures nearer the front than <paramref name="shadowBelowZ"/> (building-local metres) cast soft shadows: the
        /// store's sales floor, so its shelves throw shadows into the aisles (Juice2 A2). Only the PC tier draws them; the
        /// Mobile pipeline asset has additional-light shadows off, so there the setting costs nothing.</summary>
        void CeilingLights(Bld b, float h, float spacing, float margin, float rangeFactor = 0.95f, float intensity = 18f, float shadowBelowZ = 0f)
        {
            Transform g = Child("Ceiling Lights", b.pivot).transform;
            for (float x = margin; x <= b.w - margin + 0.01f; x += spacing)
                for (float z = margin; z <= b.d - margin + 0.01f; z += spacing)
                {
                    GameObject lg = Child("Ceiling Light", g);
                    lg.transform.localPosition = b.L(x, h, z);
                    Light l = lg.AddComponent<Light>();
                    l.type = LightType.Point;
                    // Pools under the fixtures with dark falloff between them at night (Style Guide items m, n).
                    l.range = spacing * rangeFactor;
                    l.intensity = intensity;
                    l.color = new Color(1f, 0.72f, 0.42f); // about 2700 K: warm pools under each fixture (evaluation D6)
                    l.shadows = z < shadowBelowZ ? LightShadows.Soft : LightShadows.None;
                    l.shadowStrength = 0.85f;
                }
        }

        void Finish(Bld b)
        {
            b.dest.Snapshot();
            b.vol.Rebuild();
        }

        // ================================================================ grocery store

        const float StoreW = 64f, StoreD = 44f;
        Vector3 generatorPad;
        static readonly Vector3 StoreCentre = Vector3.zero;

        void BuildStore()
        {
            Transform storeRoot = Child("Grocery Store", root).transform;
            Bld b = NewBuilding("Grocery Store Building", storeRoot, StoreCentre, 0f, StoreW, 4.5f, StoreD, "Grocery Store");
            Transform t = b.pivot;
            const float H = 4.5f;
            const float P = CutawayHeight; // interior partitions are cut away too
            Room(t, MapRoomKind.GroceryStore, "Closing Crew Grocery", b.L(32, 2.25f, 22), new Vector3(StoreW, 4.5f, StoreD));

            // floors
            b.Floor(0, 0, 64, 44, VoxelTile.Checker);
            b.Floor(52, 0, 64, 16, VoxelTile.WoodFloor);
            b.Floor(0, 36, 12, 44, VoxelTile.BathTile);
            b.Floor(12, 34, 24, 44, VoxelTile.WoodFloor);
            b.Floor(24, 36, 40, 44, VoxelTile.Frost);
            b.Floor(40, 32, 64, 44, VoxelTile.Concrete);
            b.VaryFloor(VoxelTile.Checker, VoxelTile.CheckerWorn, 3, info.seed);
            b.VaryFloor(VoxelTile.Concrete, VoxelTile.ConcreteWorn, 3, info.seed + 1); // the back room (Juice2 round 2, R3: A8)

            // exterior brick walls, front windows, entrances, sign
            // Camera-side walls (south front, west side) are cut away like the mockups so the interior reads.
            float hS = b.Exterior(Vector3.back, H), hN = b.Exterior(Vector3.forward, H), hW = b.Exterior(Vector3.left, H), hE = b.Exterior(Vector3.right, H);
            b.WallX(0, 0, 64, hS, VoxelTile.Brick);
            b.WallX(43.5f, 0, 64, hN, VoxelTile.Brick);
            b.WallZ(0, 0, 44, hW, VoxelTile.Brick);
            b.WallZ(63.5f, 0, 44, hE, VoxelTile.Brick);
            if (hS > CutawayHeight) for (float x = 2; x < 42; x += 4) b.Box(x, 1, 0, x + 3, 3, 0.5f, VoxelTile.Glass);
            b.Clear(44, 0, 0, 50, 3, 0.5f);                       // main entrance
            b.Clear(57, 0, 0, 60, 2.5f, 0.5f);                    // liquor shop street door
            // the store sign stands on a pylon by the entrance (never floats over a destroyed wall, eval D6)
            Transform pylon = Prop("SignPylon", storeRoot, Vector3.zero, 0f, "Store Sign Pylon").transform;
            pylon.position = t.TransformPoint(b.L(36, 0, -1.4f)) - Vector3.up * FloorLift + Vector3.up * 0.2f;
            NeonSign.Add(pylon, "Shop N Drop", new Vector3(0, 4.25f, -0.42f), 1.25f, new Color(1f, 0.13f, 0.1f)); // Style Guide item g.i: red neon, title font
            Text(pylon, "WINE · SPIRITS · BEER", new Vector3(0, 3.0f, -0.4f), 0f, 0.4f, new Color(0.95f, 0.86f, 0.62f));

            // sales floor: aisles of shelves, checkout lanes
            Room(t, MapRoomKind.SalesFloor, "Aisles", b.L(24, 1, 21), new Vector3(46, 2, 18));
            bool eastWest = options.aisles == 2 || (options.aisles != 1 && rng.NextDouble() < 0.5); // eval D17: store layouts differ
            info.aislesEastWest = eastWest;
            if (eastWest)
            {
                for (float z = 14.5f; z <= 29.5f; z += 5)
                    for (float x = 3; x < 45; x += 2)
                        if (x < 19 || x >= 25) Prop("ShelfRun", t, b.L(x + 1, 0, z), 90f, "Shelf"); // cross aisle x 19-25
            }
            else
            {
                for (float x = 4; x <= 44; x += 5)
                    for (float z = 14; z < 30; z += 2) Prop("ShelfRun", t, b.L(x, 0, z + 1), 0f, "Shelf");
            }
            int lanes = options.checkoutLanes >= 8 && options.checkoutLanes <= MaxCheckoutLanes ? options.checkoutLanes : 8 + rng.Next(MaxCheckoutLanes - 7);
            info.checkoutLanes = lanes;
            for (int i = 0; i < lanes; i++)
            {
                float x = 4f + i * 4f;
                Transform lane = Room(t, MapRoomKind.Checkout, "Lane " + (i + 1), b.L(x, 0, 7), new Vector3(3, 2, 4)).transform;
                GameObject checkout = Prop("Checkout", lane, Vector3.zero, 0f, "Checkout Counter");
                LampGlow(checkout.transform, new Vector3(0f, 2.45f, 1.15f), 0.3f, 0.1f, 0.3f, StoreLampGlow); // the lane lamp (A9, D7)
            }

            // 3 bathrooms (x 0-12, z 36-44) off a corridor
            b.WallX(36, 0, 12, P, VoxelTile.Drywall);
            b.WallZ(4, 36, 44, P, VoxelTile.Drywall);
            b.WallZ(8, 36, 44, P, VoxelTile.Drywall);
            b.WallZ(12, 32, 44, P, VoxelTile.Drywall);
            string[] bathNames = { "Men's Restroom", "Women's Restroom", "Family Restroom" };
            for (int i = 0; i < 3; i++)
            {
                float x0 = i * 4f;
                b.Clear(x0 + 1.25f, 0, 36, x0 + 2.75f, 2.5f, 36.5f); // 1.5 m: wide enough for the NavMesh agent (0.5 m radius)
                Transform r = Room(t, MapRoomKind.Bathroom, bathNames[i], b.L(x0 + 2, 0f, 40.25f), new Vector3(3.5f, 3, 7.5f)).transform;
                Prop("Toilet", r, new Vector3(0.6f, 0, 2.95f), 0f);
                Prop("Sink", r, new Vector3(-1.2f, 0, 0.5f), -90f);
                Prop("Mirror", r, new Vector3(-1.4f, 1.2f, 0.5f), -90f);
            }

            // crew break room (x 12-24, z 34-44)
            b.WallX(34, 12, 24, P, VoxelTile.Drywall);
            b.WallZ(24, 34, 44, P, VoxelTile.Drywall);
            b.Clear(17, 0, 34, 19, 2.5f, 34.5f);
            Transform br = Room(t, MapRoomKind.BreakRoom, "Crew Break Room", b.L(18.25f, 0f, 39.25f), new Vector3(11.5f, 3, 9.5f)).transform;
            Prop("Lockers", br, new Vector3(1.5f, 0, 4.0f), 0f);
            Prop("Table", br, new Vector3(0.5f, 0, -0.5f), 0f);
            Prop("Chair", br, new Vector3(0f, 0, -1.4f), 180f);   // seats face the table (eval D7)
            Prop("Chair", br, new Vector3(1.0f, 0, -1.4f), 180f);
            Prop("Chair", br, new Vector3(0f, 0, 0.4f), 0f);
            Prop("Chair", br, new Vector3(1.0f, 0, 0.4f), 0f);
            GameObject counter = Prop("KitchenCounter", br, new Vector3(-5.1f, 0, -0.5f), -90f, "Counter with Sink");
            Prop("Microwave", br, new Vector3(-5.2f, 0.9f, 0.4f), -90f);

            // 2 walk-in freezers (x 24-40, z 36-44)
            b.WallX(36, 24, 40, P, VoxelTile.Frost);
            b.WallZ(32, 36, 44, P, VoxelTile.Frost);
            b.WallZ(40, 32, 44, P, VoxelTile.Drywall);
            b.Box(24.5f, 0, 43, 39.5f, H, 43.5f, VoxelTile.Frost);
            for (int f = 0; f < 2; f++)
            {
                float x0 = 24f + f * 8f;
                b.Clear(x0 + 3f, 0, 36, x0 + 5f, 2.5f, 36.5f);
                Transform fr = Room(t, MapRoomKind.Freezer, "Walk-in Freezer " + (f + 1), b.L(x0 + 4.25f, 0f, 39.75f), new Vector3(7.5f, 3, 6.5f)).transform;
                Prop("FreezerRack", fr, new Vector3(-2.5f, 0, 2.5f), 0f);
                Prop("FreezerRack", fr, new Vector3(0f, 0, 2.5f), 0f);
                Prop("FreezerRack", fr, new Vector3(2.5f, 0, 2.5f), 0f);
            }

            // back room with loading dock door (x 40-64, z 32-44)
            b.WallX(32, 40, 64, P, VoxelTile.Drywall);
            b.Clear(46, 0, 32, 50, 3, 32.5f);
            b.Clear(50, 0, 43.5f, 58, 4, 44);
            b.Box(50, 4, 43.5f, 58, 4.5f, 44, VoxelTile.GarageDoor);
            Transform back = Room(t, MapRoomKind.BackRoom, "Back Room", b.L(52, 0f, 38.25f), new Vector3(23, 3, 11)).transform;
            for (int i = 0; i < 8; i++)
            {
                float x = -9f + (i % 4) * 2.2f + Range(-0.2f, 0.2f);
                float z = (i < 4 ? -3f : 2.2f) + Range(-0.2f, 0.2f);
                Prop("PalletBoxes", back, new Vector3(x, 0, z), rng.Next(4) * 90f, "Pallet");
            }
            Transform dock = Room(storeRoot, MapRoomKind.LoadingDock, "Truck Dock", t.TransformPoint(b.L(54, 0f, 48)), new Vector3(10, 3, 8)).transform;
            AddLampGlows(Prop("BoxTruck", dock, new Vector3(0, 0, 3.5f), 180f, "Delivery Truck"), "BoxTruck"); // cab north, box backed to the dock door (A21)

            // liquor shop (x 52-64, z 0-16)
            b.WallZ(52, 0.5f, 16, P, VoxelTile.Drywall);
            b.WallX(16, 52, 64, P, VoxelTile.Drywall);
            b.Clear(52, 0, 10, 52.5f, 2.5f, 13);
            Transform liq = Room(t, MapRoomKind.LiquorShop, "Wine, Spirits & Beer", b.L(58.25f, 0f, 8.25f), new Vector3(11, 3, 15)).transform;
            Prop("BottleShelf", liq, new Vector3(-3.7f, 0, 7.4f), 0f, "Spirits Shelf");
            Prop("BottleShelf", liq, new Vector3(-1.5f, 0, 7.4f), 0f, "Spirits Shelf");
            Prop("BottleShelf", liq, new Vector3(1.4f, 0, 7.4f), 0f, "Beer Shelf");
            Prop("BottleShelf", liq, new Vector3(5.0f, 0, 4.0f), 90f, "Wine Shelf");
            Prop("BottleShelf", liq, new Vector3(5.0f, 0, 1.8f), 90f, "Wine Shelf");
            Prop("WineRack", liq, new Vector3(0f, 0, 2.5f), 0f);
            Prop("WineRack", liq, new Vector3(2f, 0, 2.5f), 0f);
            Prop("LiquorCounter", liq, new Vector3(-2.5f, 0, -3.5f), 0f);

            // Juice2 A2: separate pools with dark gaps. At range 0.7 x spacing (11.2 m) and intensity 22 the floor still
            // read as one even wash in 05_Night: the light fell to 0.6 only 4 m out and 0.3 at 6 m, so the 8 m gaps
            // between the fixtures were barely darker than the pool rims. Round 2 (R3) uses the evaluation's fallback,
            // range 0.6 x spacing (9.6 m) and intensity 26. URP's smooth range window then gives, on the floor 4 m
            // below a fixture: 1.53 at the pool centre, 0.63 at 4 m, 0.23 at 6 m and 0.04 midway between two fixtures
            // (both counted) - about 38 : 1 without ambient, over 4 : 1 with the night ambient. The two front rows
            // (z 8 and 24, the sales floor) cast shadows.
            CeilingLights(b, 4f, 16f, 8f, 0.6f, 26f, 32f);

            // customer service desk by the entrance, cardboard baler in the back room (the game's service desk and baler tasks)
            Transform desk = Room(t, MapRoomKind.ServiceDesk, "Customer Service", b.L(40.5f, 0, 9.5f), new Vector3(3.5f, 2, 2.5f)).transform;
            Prop("ServiceDesk", desk, Vector3.zero, 0f, "Service Desk");
            Transform baler = Room(t, MapRoomKind.Baler, "Cardboard Baler", b.L(62, 0, 37), new Vector3(2, 2.4f, 2.6f)).transform;
            Prop("Baler", baler, Vector3.zero, 90f, "Baler");

            // backup generator on a pad behind the store
            Vector3 genPos = t.TransformPoint(b.L(36, 0, 48.5f));
            Transform gen = Room(storeRoot, MapRoomKind.BackupGenerator, "Backup Generator", genPos + Vector3.up * 1.2f, new Vector3(4, 2.4f, 3)).transform;
            Prop("Generator", gen, new Vector3(0, -1.2f, 0), 0f, "Backup Generator");
            Prop("Bollard", gen, new Vector3(-2.2f, -1.2f, -1.6f), 0f);
            Prop("Bollard", gen, new Vector3(2.2f, -1.2f, -1.6f), 0f);
            generatorPad = genPos;

            Finish(b);
        }

        // ================================================================ parking lot (surrounds the store)

        public const float LotX = 58f, LotZ0 = -56f, LotZ1 = 40f;

        void BuildParkingLot()
        {
            Transform lot = Child("Parking Lot", root).transform;
            Room(lot, MapRoomKind.ParkingLot, "Store Parking Lot", new Vector3(0, 0.5f, (LotZ0 + LotZ1) * 0.5f), new Vector3(LotX * 2, 1, LotZ1 - LotZ0));
            Paint(-LotX, LotZ0, LotX, LotZ1, VoxelTile.Asphalt);
            // store sidewalk ring and pad
            Sidewalk(-34, -24, 34, 24);
            Paint(-32, -22, 32, 22, VoxelTile.Concrete);
            Paint(14, 22, 30, 32, VoxelTile.Concrete); // dock apron (flush)
            Paint(generatorPad.x - 3, generatorPad.z - 2.5f, generatorPad.x + 3, generatorPad.z + 2.5f, VoxelTile.Concrete); // eval D8
            // stalls: three rows in front, two on each side
            StallRow(-54, -35, 54, -29.5f, true, 0.4f, lot);
            StallRow(-54, -40.5f, 54, -35, true, 0.35f, lot);
            StallRow(-54, -52, 54, -46.5f, true, 0.25f, lot);
            foreach (float sx in new[] { -1f, 1f })
            {
                StallRow(sx < 0 ? -46f : 40.5f, -18, sx < 0 ? -40.5f : 46f, 18, false, 0.3f, lot);
                StallRow(sx < 0 ? -51.5f : 46f, -18, sx < 0 ? -46f : 51.5f, 18, false, 0.2f, lot);
            }
            // Cart corrals sit in a stall each, like a parked car: the row facing the middle drive aisle, one stall
            // centre each side of the entrance (stalls are 3 m wide from x = -54, cars stand at stall x + 2 and row
            // centre z + 0.5). Yaw 180 turns the open end to the aisle; Declutter removes any car parked there.
            foreach (float cx in new[] { -19f, 20f })
            {
                Vector3 spot = new Vector3(cx, 0f, (-40.5f + -35f) * 0.5f + 0.5f);
                Prop("CartCorral", lot, spot, 180f, "Cart Corral");
                corralSpots.Add(spot);
            }
            // islands with trees at the lot corners
            foreach (Vector3 c in new[] { new Vector3(-55, 0, -54), new Vector3(55, 0, -54), new Vector3(-55, 0, 37), new Vector3(55, 0, 37) })
            {
                Paint(c.x - 2, c.z - 2, c.x + 2, c.z + 2, VoxelTile.Grass);
                Tree(c);
            }
            // street lights: lot perimeter and the median between the front rows
            const float inset = 1.5f;
            LightRun("Lot South", new Vector3(-LotX + inset, 0, LotZ0 + inset), new Vector3(LotX - inset, 0, LotZ0 + inset), Vector3.forward);
            LightRun("Lot North", new Vector3(-LotX + inset, 0, LotZ1 - inset), new Vector3(LotX - inset, 0, LotZ1 - inset), Vector3.back);
            LightRun("Lot West", new Vector3(-LotX + inset, 0, LotZ0 + 17), new Vector3(-LotX + inset, 0, LotZ1 - 17), Vector3.right);
            LightRun("Lot East", new Vector3(LotX - inset, 0, LotZ0 + 17), new Vector3(LotX - inset, 0, LotZ1 - 17), Vector3.left);
            LightRun("Lot Median", new Vector3(-48, 0, -35), new Vector3(48, 0, -35), Vector3.forward);
        }

        // ================================================================ roads

        void Road(float x0, float z0, float x1, float z1, bool alongX)
        {
            Paint(x0, z0, x1, z1, VoxelTile.Asphalt);
            if (alongX)
            {
                float zc = Mathf.Floor((z0 + z1) * 0.5f);
                for (float x = Mathf.Floor(x0); x < x1; x += 1f) if (Mathf.FloorToInt(x) % 4 == 0 || Mathf.FloorToInt(x) % 4 == 1) PaintCell(x, zc, VoxelTile.RoadDashX);
            }
            else
            {
                float xc = Mathf.Floor((x0 + x1) * 0.5f);
                for (float z = Mathf.Floor(z0); z < z1; z += 1f) if (Mathf.FloorToInt(z) % 4 == 0 || Mathf.FloorToInt(z) % 4 == 1) PaintCell(xc, z, VoxelTile.RoadDashZ);
            }
        }

        void Crosswalk(float x0, float z0, float x1, float z1) { Paint(x0, z0, x1, z1, VoxelTile.Crosswalk); }

        void BuildRoads()
        {
            Transform roads = Child("Roads", root).transform;
            float xMin = GX0, xMax = GX0 + GW, zMax = GZ0 + GD;
            // avenue in front of the store
            Sidewalk(xMin, -70, xMax, -68);
            Sidewalk(xMin, -58, xMax, -56);
            // connectors either side of the lot, and the back road
            foreach (float s in new[] { -1f, 1f })
            {
                Sidewalk(s * 58, -56, s * 61, zMax);
                Sidewalk(s * 71, -56, s * 73, zMax);
            }
            Sidewalk(-61, 40, 61, 44);
            Sidewalk(-61, 52, 61, 54);
            Road(xMin, -68, xMax, -58, true);
            Road(-71, -58, -61, zMax, false);
            Road(61, -58, 71, zMax, false);
            Road(-61, 44, 61, 52, true);
            // lot entrances from the avenue and the connectors
            Paint(-6, -58, 6, -56, VoxelTile.Asphalt);
            Paint(-61, -12, -58, -4, VoxelTile.Asphalt);
            Paint(58, -12, 61, -4, VoxelTile.Asphalt);
            Crosswalk(-61, -70, -58, -68); Crosswalk(58, -70, 61, -68);
            Room(roads, MapRoomKind.Road, "Avenue", new Vector3(0, 0.5f, -63), new Vector3(GW, 1, 10));
            Room(roads, MapRoomKind.Road, "West Connector", new Vector3(-66, 0.5f, 8), new Vector3(10, 1, 142));
            Room(roads, MapRoomKind.Road, "East Connector", new Vector3(66, 0.5f, 8), new Vector3(10, 1, 142));
            Room(roads, MapRoomKind.Road, "Back Road", new Vector3(0, 0.5f, 48), new Vector3(122, 1, 8));
            LightRun("Avenue South", new Vector3(xMin + 4, 0, -69), new Vector3(xMax - 4, 0, -69), Vector3.forward);
            LightRun("Back Road", new Vector3(-56, 0, 53), new Vector3(56, 0, 53), Vector3.back);
            Paint(14, 40, 30, 44, VoxelTile.Asphalt); // the truck reaches the dock from the back road (eval D8)
        }

        // ================================================================ suburban neighbourhood

        static readonly VoxelTile[] Sidings = { VoxelTile.SidingBlue, VoxelTile.SidingTan, VoxelTile.SidingGray };
        static readonly Color[] MailboxPaint = { new Color(0.2f, 0.22f, 0.26f), new Color(0.5f, 0.12f, 0.1f), new Color(0.6f, 0.6f, 0.58f) };

        void BuildNeighborhood()
        {
            Transform hood = Child("Suburban Neighborhood", root).transform;
            float s = side;
            float x0 = 73f, x1 = GX0 + GW;
            Room(hood, MapRoomKind.Neighborhood, "Suburbs", new Vector3(s * (x0 + x1) * 0.5f, 0.5f, 5), new Vector3(x1 - x0, 1, 130));
            int house = 0;
            int streets = options.streets == 2 || options.streets == 3 ? options.streets : 2 + rng.Next(2);
            float[] streetZ = streets == 3 ? new[] { -38f, 12f, 62f } : new[] { -25f, 35f };
            int streetNo = 0;
            foreach (float zs in streetZ)
            {
                string streetName = "Street " + (++streetNo);
                connectorJunctions[side].Add(new Vector2(zs - 7f, zs + 7f));
                Sidewalk(s * x0, zs - 6, s * x1, zs - 4);
                Sidewalk(s * x0, zs + 4, s * x1, zs + 6);
                Road(Mathf.Min(s * 71, s * x1), zs - 4, Mathf.Max(s * 71, s * x1), zs + 4, true);
                Crosswalk(s * 71, zs - 6, s * 73, zs + 6);
                Room(hood, MapRoomKind.Road, streetName, new Vector3(s * (x0 + x1) * 0.5f, 0.5f, zs), new Vector3(x1 - x0, 1, 8));
                // poles stand in the gaps between lots, never on a driveway (eval D2)
                LightRun(streetName, new Vector3(s * 98f, 0, zs + 5), new Vector3(s * 170f, 0, zs + 5), Vector3.back, 24f);
                for (int lotI = 0; lotI < 4; lotI++)
                {
                    foreach (int north in new[] { 0, 1 })
                    {
                        float cx = s * (86f + lotI * 24f);
                        if (north == 0 && zs - 23f < -54f)
                        {
                            // this row would back onto the avenue: a line of trees screens the street instead
                            Tree(new Vector3(cx - 6, 0, zs - 9)); Tree(new Vector3(cx + 6, 0, zs - 9));
                            continue;
                        }
                        if (rng.NextDouble() < 0.12) { Tree(new Vector3(cx, 0, zs + (north == 1 ? 14 : -14))); Tree(new Vector3(cx + 5, 0, zs + (north == 1 ? 18 : -18))); continue; }
                        BuildHouse(hood, ++house, cx, zs, north == 1);
                    }
                }
            }
            info.houses = house;
        }

        /// <summary>A 3 or 4 bedroom single-storey home with an attached garage, driveway, front walk and mailbox, facing the street.</summary>
        void BuildHouse(Transform parent, int n, float cx, float streetZ, bool northSide)
        {
            const float W = 20f, D = 11f, H = 3f;
            float frontZ = northSide ? streetZ + 12f : streetZ - 12f;            // world z of the house front
            float centreZ = northSide ? frontZ + D * 0.5f : frontZ - D * 0.5f;
            float yaw = northSide ? 0f : 180f;                                   // local front (-z) faces the street
            int bedrooms = rng.NextDouble() < 0.5 ? 3 : 4;
            VoxelTile siding = Sidings[rng.Next(Sidings.Length)];
            Transform houseRoot = Child("House " + n, parent).transform;
            Bld b = NewBuilding("House " + n + " Building", houseRoot, new Vector3(cx, 0, centreZ), yaw, W, H, D, "House " + n);
            Transform t = b.pivot;
            Room(t, MapRoomKind.House, bedrooms + "-bedroom home", b.L(10, 1.5f, 5.5f), new Vector3(W, 3, D));

            b.Floor(0, 0, 14, 11, VoxelTile.WoodFloor);
            b.Floor(14, 0, 20, 7, VoxelTile.Concrete);
            b.VaryFloor(VoxelTile.Concrete, VoxelTile.ConcreteWorn, 3, info.seed + 100 + n); // the garage (A8)
            b.WallX(0, 0, 14, H, siding);
            b.WallX(10.5f, 0, 14, H, siding);
            b.WallZ(0, 0, 11, H, siding);
            b.WallZ(13.5f, 0, 11, H, siding);
            // garage
            b.WallZ(19.5f, 0, 7, H, siding);
            b.WallX(6.5f, 14, 20, H, siding);
            b.Box(14.5f, 0, 0, 19.5f, 2.5f, 0.5f, VoxelTile.GarageDoor);
            b.Box(14, 2.5f, 0, 20, H, 0.5f, siding);
            b.Clear(13.5f, 0, 2, 14, 2.2f, 3);                                  // garage -> house door
            Transform garage = Room(t, MapRoomKind.Garage, "Garage", b.L(17, 0f, 3.5f), new Vector3(5.5f, 2.5f, 6.5f)).transform;
            ParkedCar(garage, new Vector3(0, 0, 0.3f), 0f);
            // front door and windows
            b.Clear(6, 0, 0, 7, 2.2f, 0.5f);                                    // open front door (eval D10)
            b.Box(14, 0, 0, 14.5f, 2.5f, 0.5f, siding);                          // no gap beside the garage door
            b.Box(2, 1, 0, 4, 2, 0.5f, VoxelTile.Glass);
            b.Box(9, 1, 0, 12, 2, 0.5f, VoxelTile.Glass);
            // living room + kitchen (front), hallway, bedrooms (back)
            b.WallX(6, 0, 14, H, VoxelTile.Drywall);
            Prop("Sofa", t, b.L(3, 0, 2.2f), 180f);
            Prop("KitchenCounter", t, b.L(11, 0, 5.4f), 0f, "Kitchen Counter");
            Prop("Fridge", t, b.L(13, 0, 5.5f), 0f);
            float bw = 14f / bedrooms;
            for (int i = 0; i < bedrooms; i++)
            {
                float bx = i * bw;
                if (i > 0) b.WallZ(bx - 0.25f, 6, 11, H, VoxelTile.Drywall);
                b.Clear(bx + 0.5f, 0, 6, bx + 1.5f, 2.2f, 6.5f);                 // bedroom door
                b.Box(bx + bw * 0.5f - 0.75f, 1, 10.5f, bx + bw * 0.5f + 0.75f, 2, 11, VoxelTile.Glass);
                Transform bed = Room(t, MapRoomKind.Bedroom, "Bedroom " + (i + 1), b.L(bx + bw * 0.5f, 1.5f, 8.75f), new Vector3(bw - 0.5f, 3, 4.5f)).transform;
                Prop("Bed", bed, new Vector3(0.2f, -1.5f, 0.6f), 0f);
                Prop("Nightstand", bed, new Vector3(-0.9f, -1.5f, 1.4f), 0f);
            }
            Finish(b);

            // stepped gable roof (its own destructible volume, brought down with the walls)
            GameObject rg = Child("Roof", t);
            rg.transform.localPosition = b.L(-0.5f, H, -0.5f);
            VoxelVolume rv = rg.AddComponent<VoxelVolume>();
            rv.material = A.Atlas;
            rv.Allocate(new Vector3Int(Mathf.RoundToInt(21f / V), 6, Mathf.RoundToInt(12f / V)), Vector3.one * V, Vector3.zero);
            VoxelTile roofTile = rng.NextDouble() < 0.5 ? VoxelTile.RoofDark : VoxelTile.RoofRed;
            for (int k = 0; k < 6; k++)
            {
                rv.Fill(new Vector3Int(0, k, k * 2), new Vector3Int(30, k + 1, 24 - k * 2), VoxelPalette.M(roofTile)); // house: x 0-15 (+overhang)
                if (k < 4) rv.Fill(new Vector3Int(30, k, k * 2), new Vector3Int(42, k + 1, 16 - k * 2), VoxelPalette.M(roofTile)); // garage
            }
            DestructibleBuilding rd = rg.AddComponent<DestructibleBuilding>();
            rd.buildingName = "House " + n + " Roof";
            rd.floorLayers = 0;
            rd.collapseIntegrity = 0.6f;
            rd.Snapshot();
            rv.Rebuild();
            b.dest.dependents.Add(rd);

            // yard: driveway, front walk, mailbox, tree
            Vector3 g0 = b.World(14.5f, 0, 0), g1 = b.World(19.5f, 0, 0);
            float sidewalkFar = northSide ? streetZ + 4f : streetZ - 4f;
            Paint(Mathf.Min(g0.x, g1.x), Mathf.Min(frontZ, sidewalkFar), Mathf.Max(g0.x, g1.x), Mathf.Max(frontZ, sidewalkFar), VoxelTile.Driveway);
            Vector3 dw = (g0 + g1) * 0.5f;
            Room(houseRoot, MapRoomKind.Driveway, "Driveway", new Vector3(dw.x, 0.2f, (frontZ + sidewalkFar) * 0.5f), new Vector3(5, 0.4f, Mathf.Abs(frontZ - sidewalkFar)));
            Vector3 door = b.World(6.5f, 0, 0);
            Paint(door.x - 0.6f, Mathf.Min(frontZ, sidewalkFar), door.x + 0.6f, Mathf.Max(frontZ, sidewalkFar), VoxelTile.Concrete);
            float curbZ = northSide ? streetZ + 6.6f : streetZ - 6.6f;
            Vector3 mb = new Vector3(dw.x + (g1.x > g0.x ? 3.2f : -3.2f), 0, curbZ);
            Transform mailbox = Room(houseRoot, MapRoomKind.Mailbox, "Mailbox", mb + Vector3.up * 0.6f, new Vector3(0.6f, 1.3f, 0.6f)).transform;
            Prop("Mailbox", mailbox, new Vector3(0, -0.6f, 0), northSide ? 0f : 180f, "Mailbox", A.Tinted(MailboxPaint[rng.Next(MailboxPaint.Length)]));
            Tree(b.World(-2f, 0, -2.5f));
        }

        // ================================================================ corporate campus

        void BuildCorporateCampus()
        {
            Transform campus = Child("Corporate Campus", root).transform;
            float c = -side;
            int count = options.officeBuildings == 1 || options.officeBuildings == 2 ? options.officeBuildings : (rng.NextDouble() < 0.5 ? 1 : 2);
            info.corporateBuildings = count;
            Room(campus, MapRoomKind.CorporateCampus, "Office Park", new Vector3(c * 124, 0.5f, 5), new Vector3(102, 1, 130));
            Paint(c * 73, -56, c * 80, 66, VoxelTile.Concrete);                        // plaza
            float[] zs = count == 1 ? new[] { 0f } : new[] { -30f, 30f };
            for (int i = 0; i < zs.Length; i++) BuildOffice(campus, i + 1, new Vector3(c * 95f, 0, zs[i]), c > 0 ? 90f : -90f);
            // employee car park behind the offices
            float lx0 = c * 114f, lx1 = c * 172f;
            Paint(Mathf.Min(lx0, lx1), -56, Mathf.Max(lx0, lx1), 66, VoxelTile.Asphalt);
            Paint(c * 71, 58, c * 114, 64, VoxelTile.Asphalt);                         // access drive from the connector (eval D8)
            connectorJunctions[(int)c].Add(new Vector2(57f, 65f));
            for (float x = 118; x <= 160; x += 14)
                StallRow(Mathf.Min(c * x, c * (x + 5.5f)), -50, Mathf.Max(c * x, c * (x + 5.5f)), 58, false, 0.3f, campus);
            LightRun("Office Car Park", new Vector3(c * 168, 0, -50), new Vector3(c * 168, 0, 60), c > 0 ? Vector3.left : Vector3.right);
            LightRun("Office Plaza", new Vector3(c * 76, 0, -48), new Vector3(c * 76, 0, 60), c > 0 ? Vector3.right : Vector3.left);
            for (float z = -46; z <= 58; z += 13) Prop("Planter", campus, new Vector3(c * 78.5f, 0, z), 0f);
        }

        /// <summary>A large corporate building, first storey only (open to the camera): lobby by the entrance, an
        /// out-of-order elevator off the lobby, and rows of fully equipped cubicles.</summary>
        void BuildOffice(Transform parent, int n, Vector3 centre, float yaw)
        {
            const float W = 44f, D = 30f, H = 4.5f;
            Transform officeRoot = Child("Corporate Building " + n, parent).transform;
            Bld b = NewBuilding("Corporate Building " + n + " Shell", officeRoot, centre, yaw, W, H, D, "Corporate Building " + n);
            Transform t = b.pivot;
            Room(t, MapRoomKind.CorporateBuilding, "Corporate Building " + n + " (first floor)", b.L(22, 2.25f, 15), new Vector3(W, H, D));
            b.Floor(0, 0, 44, 30, VoxelTile.Carpet);
            b.Floor(14, 0, 33.5f, 10, VoxelTile.Concrete);
            b.VaryFloor(VoxelTile.Concrete, VoxelTile.ConcreteWorn, 3, info.seed + 200 + n); // the lobby (A8)
            // shell: glass curtain wall at the front, panels elsewhere
            float hF = b.Exterior(Vector3.back, H), hB = b.Exterior(Vector3.forward, H), hL = b.Exterior(Vector3.left, H), hR = b.Exterior(Vector3.right, H);
            b.WallX(0, 0, 44, hF, VoxelTile.CorpPanel);
            if (hF > CutawayHeight) for (float x = 1; x < 43; x += 4) b.Box(x, 0.5f, 0, x + 3, 4, 0.5f, VoxelTile.Glass);
            else for (float x = 1; x < 43; x += 4) b.Box(x, 0.5f, 0, x + 3, CutawayHeight, 0.5f, VoxelTile.Glass);
            b.Clear(19, 0, 0, 25, 3, 0.5f);                                           // entrance
            b.WallX(29.5f, 0, 44, hB, VoxelTile.CorpPanel);
            b.WallZ(0, 0, 30, hL, VoxelTile.CorpPanel);
            b.WallZ(43.5f, 0, 30, hR, VoxelTile.CorpPanel);
            for (float z = 3; z < 27; z += 5)
            {
                if (hL > CutawayHeight) b.Box(0, 1.2f, z, 0.5f, 3.2f, z + 3, VoxelTile.Glass);
                if (hR > CutawayHeight) b.Box(43.5f, 1.2f, z, 44, 3.2f, z + 3, VoxelTile.Glass);
            }
            // company name on a monument sign in the plaza, turned to read from the camera (eval D6)
            Vector3 front = b.World(22, 0, -3.5f);
            Transform mon = Prop("MonumentSign", officeRoot, Vector3.zero, 0f, "Monument Sign").transform;
            mon.position = new Vector3(front.x, 0f, front.z - 10f); // in the plaza, clear of the plaza lights
            Text(mon, "MERIDIAN HOLDINGS", new Vector3(0, 0.85f, -0.27f), 0f, 0.55f, new Color(0.85f, 0.88f, 0.92f));

            // lobby adjacent to the entrance
            b.WallX(10, 14, 33.5f, CutawayHeight, VoxelTile.Drywall);
            b.Clear(20, 0, 10, 24, 3, 10.5f);
            b.WallZ(14, 0.5f, 10, CutawayHeight, VoxelTile.Drywall);
            Transform lobby = Room(t, MapRoomKind.Lobby, "Main Lobby", b.L(22, 1.5f, 5.25f), new Vector3(15, 3, 9.5f)).transform;
            Prop("ReceptionDesk", lobby, new Vector3(0, -1.5f, 0.5f), 0f, "Reception Desk");
            Prop("Planter", lobby, new Vector3(-6, -1.5f, -3.5f), 0f);
            Prop("Planter", lobby, new Vector3(6, -1.5f, -3.5f), 0f);

            // out-of-order elevator off the lobby (shaft x 30-33.5, z 3-8.5)
            b.WallZ(29.5f, 0.5f, 10, CutawayHeight, VoxelTile.Drywall);
            // The elevator opens off whichever side of the lobby faces the camera, so its doors and
            // OUT OF ORDER sign are seen from the front on every map (eval D6).
            bool right = b.FacesCamera(Vector3.left);
            float sx = right ? 1f : -1f;                                          // +1: shaft x 30-33.5, -1: shaft x 10.5-14
            float wallX = right ? 29.5f : 14f, shaftX0 = right ? 29.5f : 10f, shaftX1 = right ? 34f : 14.5f, backX = right ? 33.5f : 10f;
            b.WallX(2.5f, shaftX0, shaftX1, H, VoxelTile.Metal);
            b.WallX(8.5f, shaftX0, shaftX1, H, VoxelTile.Metal);
            b.WallZ(backX, 2.5f, 9, H, VoxelTile.Metal);
            b.Clear(wallX, 0, 4.5f, wallX + 0.5f, 2.5f, 7);
            float yawDoor = right ? 90f : -90f;
            Transform elev = Room(t, MapRoomKind.Elevator, "Elevator - OUT OF ORDER", b.L(right ? 31.75f : 12.25f, 1.5f, 5.75f), new Vector3(3.5f, 3, 5.5f)).transform;
            Prop("ElevatorDoors", elev, new Vector3(-1.95f * sx, -1.5f, 0f), yawDoor, "Elevator Doors");
            Prop("CautionTape", elev, new Vector3(-2.15f * sx, -1.5f, 0f), yawDoor, "Caution Tape");
            Prop("OutOfOrderSign", elev, new Vector3(-2.2f * sx, 0.1f, 0f), yawDoor, "Out Of Order Sign");
            Text(elev, "OUT OF\nORDER", new Vector3(-2.25f * sx, 0.4f, 0f), yawDoor, 0.22f, new Color(0.12f, 0.1f, 0.08f));

            CeilingLights(b, 4f, 16f, 7f);

            // rows of cubicles: open toward the camera on every map (eval D3), with a cross aisle in line with the
            // lobby door and walkways at both walls (eval D15)
            bool openToPlusZ = b.FacesCamera(Vector3.forward) && !b.FacesCamera(Vector3.back);
            int rows = 4, perRow = 16;
            for (int r = 0; r < rows; r++)
            {
                float z0 = 11.5f + r * 4.4f;
                Transform row = Room(t, MapRoomKind.CubicleRow, "Row " + (r + 1), b.L(22, 0.75f, z0 + 1.2f), new Vector3(40.8f, 1.5f, 2.4f)).transform;
                int placed = 0;
                for (int i = 0; i < perRow + 1; i++)
                {
                    float cx = 2.6f + i * 2.4f;
                    if (cx > 19.6f && cx < 24.4f) continue; // cross aisle (x 19.6 - 24.4) in line with the lobby door
                    if (++placed > perRow) break;
                    Transform cu = Room(row, MapRoomKind.Cubicle, "Cubicle " + (r + 1) + "-" + placed, b.L(cx, 0.75f, z0 + 1.2f) - row.localPosition, new Vector3(2.4f, 1.5f, 2.4f)).transform;
                    if (openToPlusZ) cu.localRotation = Quaternion.Euler(0f, 180f, 0f);
                    Vector3 o = new Vector3(0, -0.75f, 0);
                    Prop("CubiclePanels", cu, o, 0f, "Panels");
                    Prop("Desk", cu, o + new Vector3(0, 0, 0.65f), 0f, "Desk");
                    Prop("DeskShelf", cu, o + new Vector3(0, 1.15f, 0.9f), 0f, "Desk Shelf");
                    Prop("Computer", cu, o + new Vector3(0.6f, 0.75f, 0.8f), 0f, "Computer");
                    Prop("Monitor", cu, o + new Vector3(-0.1f, 0.75f, 0.75f), 0f, "Monitor");
                    Prop("Keyboard", cu, o + new Vector3(-0.1f, 0.75f, 0.42f), 0f, "Keyboard");
                    Prop("Mouse", cu, o + new Vector3(0.25f, 0.75f, 0.42f), 0f, "Mouse");
                    Prop("Speaker", cu, o + new Vector3(-0.55f, 0.75f, 0.8f), 0f, "Speaker L");
                    Prop("Speaker", cu, o + new Vector3(0.3f, 0.75f, 0.8f), 0f, "Speaker R");
                    Prop("OfficeChair", cu, o + new Vector3(-0.1f, 0, -0.2f), 180f, "Chair");
                    info.cubicles++;
                }
            }
            Finish(b);
        }
    }
}
