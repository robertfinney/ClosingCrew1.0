using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// Alien invasion: a spaceship hovers overhead, teleports shock troopers down 1-3 at a time and
    /// tractor-beams customers up into the ship.
    /// </summary>
    public class AlienShip : MonoBehaviour
    {
        public static readonly System.Collections.Generic.List<AlienShip> All = new System.Collections.Generic.List<AlienShip>();
        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }

        public bool Leaving { get { return leaving; } }

        /// <summary>LAN client: the ship leaves (its tractor beam switches off).</summary>
        public void ApplyNet(bool isLeaving)
        {
            if (!isLeaving || leaving) return;
            leaving = true;
            if (beam != null) beam.gameObject.SetActive(false);
        }

        public const float Height = 9f;
        public const float BeamRadius = 3f;          // customers under the beam are abducted
        public const float FlySpeed = 6f;
        public const float FirstDropDelay = 3f;
        public const float DropInterval = 5f;
        public const int MaxTroopersPerDrop = 3;
        public const float LingerAfterDrops = 40f;   // then it flies away

        int troopersLeft;
        float dropTimer;
        float lingerTimer = LingerAfterDrops;
        Vector3 waypoint;
        Transform beam;
        Transform hull;
        StoreLayout layout;
        bool leaving;

        public static AlienShip Spawn(Transform parent, StoreLayout layout)
        {
            Vector3 start = new Vector3(-50f, Height, -20f);
            GameObject go = Art.Empty("AlienShip", parent, start);
            AlienShip s = go.AddComponent<AlienShip>();
            s.layout = layout;
            s.hull = Art.Empty("Hull", go.transform, start).transform;
            // Voxel saucer (its underside 0.6 m below the hull centre, like the old sphere) with a green glass dome.
            LotPropArt.Part("Saucer", s.hull, new Vector3(0f, -0.6f, 0f), LotPropModels.Saucer(), LotPropArt.AtlasOr(new Color(0.3f, 0.32f, 0.36f)));
            LotPropArt.Part("Dome", s.hull, new Vector3(0f, 0.65f, 0f), LotPropModels.Dome(), LotPropArt.Tinted(new Color(0.55f, 1f, 0.7f)));
            // The beam keeps the old cylinder's transform (the scale pulse in Update sizes it); its mesh is a translucent cone.
            Material beamMat = LotPropArt.Fx("TractorBeam", LotPropModels.BeamTexture);
            GameObject b = LotPropArt.Part("TractorBeam", go.transform, new Vector3(0f, -Height * 0.5f, 0f), new Vector3(BeamRadius * 2f, Height * 0.5f, BeamRadius * 2f),
                LotPropModels.TractorBeam(), beamMat != null ? beamMat : Art.Mat(new Color(0.6f, 1f, 0.7f)));
            MeshRenderer br = b.GetComponent<MeshRenderer>();
            br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            br.receiveShadows = false;
            b.AddComponent<TextureScroll>().speed = new Vector2(0.03f, 0.45f);
            s.beam = b.transform;
            s.troopersLeft = Difficulty.Horde(Random.Range(GameConfig.AlienTrooperMin, GameConfig.AlienTrooperMax + 1));
            s.dropTimer = FirstDropDelay;
            s.PickWaypoint();
            return s;
        }

        void PickWaypoint()
        {
            waypoint = new Vector3(Random.Range(-20f, 20f), Height, Random.Range(-30f, -12f));
        }

        void Update()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State != GameState.Playing) return;
            float dt = Time.deltaTime;
            if (hull != null) hull.Rotate(0f, 90f * dt, 0f);
            if (!Net.Simulates) return; // LAN client: the host flies the ship and drops troopers

            if (leaving)
            {
                transform.position += new Vector3(30f, 6f, 0f) * dt;
                if (transform.position.y > 60f) Destroy(gameObject);
                return;
            }

            transform.position = Vector3.MoveTowards(transform.position, waypoint, FlySpeed * dt);
            if ((transform.position - waypoint).sqrMagnitude < 1f) PickWaypoint();

            // Teleport troopers down
            dropTimer -= dt;
            if (troopersLeft > 0 && dropTimer <= 0f)
            {
                dropTimer = DropInterval;
                int n = Mathf.Min(troopersLeft, Random.Range(1, MaxTroopersPerDrop + 1));
                for (int i = 0; i < n; i++)
                {
                    if (Enemy.All.Count >= Difficulty.EnemyCap(Difficulty.Day)) break;
                    Vector3 p = new Vector3(transform.position.x, 0f, transform.position.z) + new Vector3(Random.Range(-2f, 2f), 0f, Random.Range(-2f, 2f));
                    Enemy.Spawn(transform.parent, p, GameConfig.AlienTrooper, false);
                    troopersLeft--;
                }
            }
            if (troopersLeft <= 0)
            {
                lingerTimer -= dt;
                if (lingerTimer <= 0f)
                {
                    leaving = true;
                    if (beam != null) beam.gameObject.SetActive(false);
                    GameManager.Post("The alien ship is leaving.");
                    return;
                }
            }

            // Tractor beam customers
            if (beam != null) beam.localScale = new Vector3(BeamRadius * 2f * (0.9f + Mathf.Sin(Time.time * 6f) * 0.1f), Height * 0.5f, BeamRadius * 2f * (0.9f + Mathf.Sin(Time.time * 6f) * 0.1f));
            for (int i = Customer.All.Count - 1; i >= 0; i--)
            {
                if (i >= Customer.All.Count) continue;
                Customer c = Customer.All[i];
                if (c == null || !c.IsAbductable) continue;
                if (Art.FlatDistance(c.transform.position, transform.position) <= BeamRadius) c.Abduct();
            }
        }
    }
}
