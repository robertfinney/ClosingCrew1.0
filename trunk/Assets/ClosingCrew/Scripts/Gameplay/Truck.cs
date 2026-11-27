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
            Art.Box("Trailer", go.transform, new Vector3(0f, 1.7f, -1.2f), new Vector3(2.6f, 2.8f, 6f), new Color(0.75f, 0.75f, 0.78f), false);
            Art.Box("Stripe", go.transform, new Vector3(0f, 1.5f, -1.2f), new Vector3(2.62f, 0.4f, 6.02f), Art.DeepRed, false);
            Art.Box("Cab", go.transform, new Vector3(0f, 1.3f, 2.8f), new Vector3(2.4f, 2.2f, 2f), Art.DeepBlue, false);
            for (int i = 0; i < 4; i++)
            {
                float x = i % 2 == 0 ? -1.2f : 1.2f;
                float z = i < 2 ? -3f : 2.6f;
                GameObject w = Art.Prim(PrimitiveType.Cylinder, "Wheel", go.transform, new Vector3(x, 0.45f, z), new Vector3(0.9f, 0.15f, 0.9f), Art.Black, false);
                w.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            }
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
