using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// The freight truck shows up a few seconds into daytime, drops product pallets at the back door
    /// and leaves. Product tasks depend on it.
    /// </summary>
    public class Truck : MonoBehaviour
    {
        public static readonly System.Collections.Generic.List<Truck> All = new System.Collections.Generic.List<Truck>();
        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }

        enum Phase { Arriving, Unloading, Leaving }

        Vector3 stop, exit;
        Vector3[] palletPoints;
        Phase phase;
        float timer;
        public const float Speed = 9f;

        public static Truck Spawn(Transform parent, Vector3 start, Vector3 stop, Vector3 exit, Vector3[] palletPoints)
        {
            GameObject go = Art.Empty("FreightTruck", parent, start);
            // Juice2 A21: the map's voxel "BoxTruck" (MapProps) in the lot props' atlas, not untextured primitives. The
            // model's front faces -z, so it turns round to drive cab-first along +z; its lamps glow (HDR head and tail
            // lights, on by day too - it drives with its lights on).
            GameObject body = LotPropArt.Part("Body", go.transform, Vector3.zero, Model, LotPropArt.AtlasOr(new Color(0.85f, 0.82f, 0.76f)));
            body.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            NightGlow lamps = body.AddComponent<NightGlow>();
            lamps.mode = NightGlow.Mode.Always;
            lamps.spots = MapProps.LampSpots(MapProps.Model("BoxTruck"));
            lamps.Rebuild();
            Truck t = go.AddComponent<Truck>();
            t.stop = stop;
            t.exit = exit;
            t.palletPoints = palletPoints;
            t.phase = Phase.Arriving;
            Vector3 dir = stop - start;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.01f) go.transform.rotation = Quaternion.LookRotation(dir.normalized);
            return t;
        }

        /// <summary>The voxel truck mesh, built once.</summary>
        static Mesh Model { get { return LotPropArt.Cached("FreightTruck", () => MapProps.Model("BoxTruck").ToMesh("Freight Truck")); } }

        void Update()
        {
            if (!Net.Simulates) return; // LAN client: the host drives the truck and spawns its pallets
            switch (phase)
            {
                case Phase.Arriving:
                    transform.position = Vector3.MoveTowards(transform.position, stop, Speed * Time.deltaTime);
                    if ((transform.position - stop).sqrMagnitude < 0.01f)
                    {
                        phase = Phase.Unloading;
                        timer = 1.5f;
                    }
                    break;
                case Phase.Unloading:
                    timer -= Time.deltaTime;
                    if (timer <= 0f)
                    {
                        for (int i = 0; i < palletPoints.Length; i++) ProductPallet.Spawn(transform.parent, palletPoints[i]);
                        GameManager gm = GameManager.Instance;
                        if (gm != null) gm.TruckDelivered = true;
                        GameManager.Post("The truck delivered " + palletPoints.Length + " product pallets at the back door!");
                        Sfx.Play(SfxId.Complete);
                        phase = Phase.Leaving;
                        Vector3 dir = exit - transform.position;
                        dir.y = 0f;
                        if (dir.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(dir.normalized);
                    }
                    break;
                case Phase.Leaving:
                    transform.position = Vector3.MoveTowards(transform.position, exit, Speed * Time.deltaTime);
                    if ((transform.position - exit).sqrMagnitude < 0.01f) Destroy(gameObject);
                    break;
            }
        }
    }
}
