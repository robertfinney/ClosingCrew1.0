using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ClosingCrew.Tests
{
    /// <summary>
    /// The generated maps in the real game: loads ClosingCrew.unity and plays a work day on each map, checking that the
    /// prototype's gameplay sits on the map (shelves, every checkout lane, service desk, baler, restrooms, truck route,
    /// spawns), that NPCs can path from the lot into the store, that store damage blasts the voxel walls, and that the
    /// street lights come on at night. Saves captures of the game on Map1.
    /// </summary>
    public class MapGameTests
    {
        const string ScenePath = "Assets/ClosingCrew/Scenes/ClosingCrew.unity";
        const float Timeout = 240f;

        static GameManager Gm { get { return GameManager.Instance; } }

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            Random.InitState(777);
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#else
            yield return SceneManager.LoadSceneAsync("ClosingCrew", LoadSceneMode.Single);
#endif
            yield return null;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            StoreBuilder.MapIndex = -1;
            if (GameManager.Instance != null) Object.Destroy(GameManager.Instance.gameObject);
            for (int s = 0; s < SceneManager.sceneCount; s++)
                foreach (GameObject root in SceneManager.GetSceneAt(s).GetRootGameObjects()) Object.Destroy(root);
            NavMesh.RemoveAllNavMeshData();
            yield return null;
            yield return null;
            CameraRig.ResetStatics();
            Enemy.All.Clear();
        }

        IEnumerator StartDay(int mapIndex)
        {
            Assert.IsNotNull(Gm, "Bootstrap did not create the GameManager");
            StoreBuilder.MapIndex = mapIndex;
            Gm.GoToHuddle();
            yield return null;
            Gm.StartWorkDay();
            Assert.AreEqual(GameState.Playing, Gm.State);
            yield return null;
        }

        static bool PathExists(Vector3 from, Vector3 to)
        {
            NavMeshHit a, b;
            NavMeshQueryFilter regular = NavMover.Regular; // the boss NavMesh is baked too: name the agent type
            if (!NavMesh.SamplePosition(from, out a, 3f, regular) || !NavMesh.SamplePosition(to, out b, 3f, regular)) return false;
            NavMeshPath path = new NavMeshPath();
            return NavMesh.CalculatePath(a.position, b.position, regular, path) && path.status == NavMeshPathStatus.PathComplete;
        }

        [UnityTest]
        public IEnumerator EveryMap_HostsTheWorkDay()
        {
            for (int m = 0; m < 3; m++)
            {
                yield return StartDay(m);
                StoreLayout L = Gm.Layout;
                Assert.IsNotNull(L.map, "Map" + (m + 1) + ": the day was built on the prototype store, not the generated map");
                Assert.AreEqual("Map" + (m + 1), L.map.name);
                Assert.IsNotNull(L.store.voxelBuilding, "store damage is not wired to the voxel building");
                Assert.AreEqual(3, L.containers.Count);
                Assert.AreEqual(L.mapInfo.checkoutLanes, CheckoutLane.Lanes.Count, "every checkout lane on the map is a working register");
                Assert.LessOrEqual(CheckoutLane.Lanes.Count, 9);
                Assert.IsNotNull(PurchaseCounter.Instance, "service desk");
                Assert.IsNotNull(Baler.Instance, "baler");
                Assert.AreEqual(3, L.bathroomPoints.Length);
                Assert.IsNull(GameObject.Find("Delivery Truck"), "the review truck must not block the game's truck");
                foreach (ProductContainer c in L.containers)
                    Assert.IsTrue(L.store.bounds.Contains(new Vector3(c.transform.position.x, 2f, c.transform.position.z)), c.displayName + " is outside the store");

                // NPCs can walk from the lot to the entrance, every shelf, every register, the restrooms; and enemies to the walls
                Vector3 spawn = L.customerSpawns[0];
                Assert.IsTrue(PathExists(spawn, L.frontDoorInside), "Map" + (m + 1) + ": no path from the lot into the store");
                foreach (ProductContainer c in L.containers) Assert.IsTrue(PathExists(L.frontDoorInside, c.Anchor), "no path to " + c.displayName);
                foreach (CheckoutLane lane in CheckoutLane.Lanes) Assert.IsTrue(PathExists(L.frontDoorInside, lane.QueuePosition(null)), "no path to " + lane.label);
                foreach (Vector3 b in L.bathroomPoints) Assert.IsTrue(PathExists(L.frontDoorInside, b), "no path to a restroom");
                Assert.IsTrue(PathExists(L.edgeSpawnPoints[0], L.store.NearestAttackPoint(L.edgeSpawnPoints[0])), "enemies cannot reach the store");

                // the crew stands on the store floor
                yield return new WaitForSeconds(0.5f);
                foreach (CrewMember c in Gm.Crew)
                {
                    Assert.IsTrue(L.store.bounds.Contains(new Vector3(c.transform.position.x, 2f, c.transform.position.z)), "crew spawned outside the store");
                    Assert.That(c.transform.position.y, Is.InRange(-0.1f, 0.6f), "crew fell through or floats");
                }

                // damage states blast the voxel walls; the street lights follow the night
                int before = L.store.voxelBuilding.Volume.SolidCount(1);
                L.store.Damage(2500f);
                Assert.Less(L.store.voxelBuilding.Volume.SolidCount(1), before, "store damage did not blast the walls");
                Assert.IsFalse(L.mapDayNight.streetLights[0].IsOn, "street lights on by day");
                if (m == 0) Capture("Game_Map1_Day.png");
                for (int i = 0; i < Gm.Crew.Count; i++) Gm.Crew[i].health.invulnerable = true;
                Gm.Store.health = 1e6f;
                Time.timeScale = 20f; // fast-forward to nightfall
                float end = Time.realtimeSinceStartup + 60f;
                while (Gm.Phase == DayPhase.Daytime && Time.realtimeSinceStartup < end) yield return null;
                Time.timeScale = 1f;
                yield return null;
                Assert.IsTrue(L.mapDayNight.streetLights[0].IsOn, "street lights off at night");
                // ...and actually light the lot: a steady (non-failing) lamp reaches its full brightness after its fade.
                StreetLight steady = L.mapDayNight.streetLights.Find(l => l != null && !l.IsFailing);
                Assert.IsNotNull(steady);
                Assert.Greater(steady.fullIntensity, 0f, "the street light's saved full brightness is 0");
                float lit = Time.realtimeSinceStartup + 15f;
                while (steady.lamp.intensity < steady.fullIntensity * 0.95f && Time.realtimeSinceStartup < lit) yield return null;
                Assert.IsTrue(steady.lamp.enabled, "the street lamp's Light is off at night");
                Assert.Greater(steady.lamp.intensity, steady.fullIntensity * 0.95f, "the street lamp is on but gives no light at night");
                if (m == 0) Capture("Game_Map1_Night.png");

                Object.Destroy(Gm.gameObject);
                yield return null;
                yield return SetUp();
            }
        }

        [UnityTest]
        public IEnumerator Customers_ShopAndCheckOut_OnAMap()
        {
            yield return StartDay(1);
            for (int i = 0; i < Gm.Crew.Count; i++) Gm.Crew[i].health.invulnerable = true;
            Time.timeScale = 6f;
            float end = Time.realtimeSinceStartup + Timeout;
            bool shopping = false;
            while (Time.realtimeSinceStartup < end && !shopping)
            {
                foreach (Customer c in Customer.All)
                    if (c != null && Gm.Layout.store.bounds.Contains(new Vector3(c.transform.position.x, 2f, c.transform.position.z))) shopping = true;
                yield return null;
            }
            Time.timeScale = 1f;
            Assert.IsTrue(shopping, "no customer walked from the lot into the store");
        }

        static void Capture(string file)
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            const int w = 1920, h = 1080;
            RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            RenderTexture prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            cam.targetTexture = prev;
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Documentation/Pipelines/Map/Captures"));
            if (Directory.Exists(dir)) File.WriteAllBytes(Path.Combine(dir, file), tex.EncodeToPNG());
            Object.Destroy(rt);
            Object.Destroy(tex);
        }
    }
}
