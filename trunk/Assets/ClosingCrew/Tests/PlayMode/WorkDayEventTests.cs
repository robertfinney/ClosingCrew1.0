using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ClosingCrew.Tests
{
    /// <summary>
    /// Every night event is hooked up and plays on the work days its NightEventStats.csv range allows; every work day
    /// starts with the same huddle lighting; shelf boxes and the facing chore sit where the camera and the crew can
    /// reach them.
    /// </summary>
    public class WorkDayEventTests
    {
        const string ScenePath = "Assets/ClosingCrew/Scenes/ClosingCrew.unity";
        static GameManager Gm { get { return GameManager.Instance; } }

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            Random.InitState(2468);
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
            if (GameManager.Instance != null) Object.Destroy(GameManager.Instance.gameObject);
            for (int s = 0; s < SceneManager.sceneCount; s++)
                foreach (GameObject root in SceneManager.GetSceneAt(s).GetRootGameObjects()) Object.Destroy(root);
            UnityEngine.AI.NavMesh.RemoveAllNavMeshData();
            yield return null;
            yield return null;
            CameraRig.ResetStatics();
            Enemy.All.Clear();
            HellPortal.All.Clear();
            WormHole.All.Clear();
        }

        static IEnumerator StartDay(int day, bool randomEvents)
        {
            Gm.GoToHuddle();
            yield return null;
            Gm.SetWorkDayForReview(day);
            Gm.Director.suppressRandomEvents = !randomEvents;
            Gm.StartWorkDay();
            for (int i = 0; i < Gm.Crew.Count; i++) Gm.Crew[i].health.invulnerable = true;
            if (Gm.Store != null) Gm.Store.health = 1e6f;
            yield return null;
        }

        // ------------------------------------------------------------------ events by work day

        [UnityTest]
        [Timeout(900000)]
        public IEnumerator NightFalls_OnEveryWorkDay_AndOnlyThatDaysEventsPlay()
        {
            for (int day = 1; day <= GameConfig.WorkDayCount; day++)
            {
                yield return StartDay(day, true);
                Gm.SetDayElapsedForReview(GameConfig.DaytimeLength + 0.2f); // night falls: the director picks 1-2 events
                for (int f = 0; f < 10 && Gm.Director.active.Count == 0; f++) yield return null;
                int openMin, openMax;
                Difficulty.OpeningEvents(day, out openMin, out openMax); // more events per night on later days
                Assert.That(Gm.Director.active.Count, Is.InRange(openMin, openMax), "work day " + day + ": events when night falls");
                foreach (NightEvent e in Gm.Director.active)
                    Assert.IsTrue(GameConfig.EventOnDay(e, day), e + " played on work day " + day + ", outside its Work Day range");
                Gm.SetDayElapsedForReview(GameConfig.DaytimeLength + EventDirector.EscalationDelay + 0.5f); // one more a minute in
                for (int f = 0; f < 10; f++) yield return null;
                Assert.That(Gm.Director.active.Count, Is.GreaterThan(1), "work day " + day + ": the escalation event");
                foreach (NightEvent e in Gm.Director.active)
                    Assert.IsTrue(GameConfig.EventOnDay(e, day), e + " escalated on work day " + day + ", outside its Work Day range");
            }
        }

        static IEnumerable<NightEvent> AllEvents() { return (NightEvent[])System.Enum.GetValues(typeof(NightEvent)); }

        static EnemyDef EnemyOf(NightEvent e)
        {
            switch (e)
            {
                case NightEvent.PanickedMob: return GameConfig.Protester;
                case NightEvent.AlienInvasion: return GameConfig.AlienTrooper;
                case NightEvent.Mist: return GameConfig.TentacleBeast;
                case NightEvent.ZombieOutbreak: return GameConfig.Zombie;
                case NightEvent.RivalStore: return GameConfig.RivalCrew;
                case NightEvent.HellOnEarth: return GameConfig.Demon;
                case NightEvent.GiantWorms: return GameConfig.GiantWorm;
                case NightEvent.RobotUprising: return GameConfig.SyntheticRobot;
            }
            return null; // the tornado brings no enemies
        }

        static bool Arrived(NightEvent e)
        {
            if (e == NightEvent.Tornado) return Tornado.All.Count > 0;
            if (e == NightEvent.BossFight) return Enemy.All.Exists(en => en != null && en.IsBoss);
            if (e == NightEvent.MerchantCaravan) return MerchantCaravan.All.Count > 0;
            if (e == NightEvent.Mist && !Gm.Director.MistOn) return false;
            EnemyDef def = EnemyOf(e);
            foreach (Enemy en in Enemy.All) if (en != null && en.def == def) return true;
            return false;
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator EveryEvent_Plays_OnTheFirstAndLastDayOfItsRange([ValueSource(nameof(AllEvents))] NightEvent e)
        {
            int first, last;
            GameConfig.EventWorkDays(e, out first, out last);
            foreach (int day in new[] { first, last })
            {
                yield return StartDay(day, false);
                // The merchant caravan is a daytime event (it leaves at nightfall); every other event is a night one.
                Gm.SetDayElapsedForReview(e == NightEvent.MerchantCaravan ? 5f : GameConfig.DaytimeLength + 0.2f);
                yield return null;
                if (GameConfig.IsScriptedEvent(e)) Assert.IsFalse(Gm.Director.RandomOptions().Contains(e), e + " is scheduled, never a random pick");
                else Assert.IsTrue(Gm.Director.RandomOptions().Contains(e), e + " is not a random option on work day " + day);
                Gm.Director.Trigger(e);
                Assert.IsNotEmpty(GameConfig.EventTitle(e), e + " has no banner");
                Time.timeScale = 3f;
                float until = Time.realtimeSinceStartup + 30f;
                while (!Arrived(e) && Time.realtimeSinceStartup < until) yield return null;
                Time.timeScale = 1f;
                Assert.IsTrue(Arrived(e), e + " triggered on work day " + day + " but nothing arrived");
            }
        }

        // ------------------------------------------------------------------ start-of-day lighting

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator EveryWorkDay_StartsWithTheSameHuddleLighting()
        {
            Gm.GoToHuddle();
            for (float t = 0f; t < 2f; t += Time.deltaTime) yield return null;
            Light sun = RenderSettings.sun;
            Color ambient1 = RenderSettings.ambientLight;
            float sun1 = SunIntensity();
            Gm.StartWorkDay();
            for (int i = 0; i < Gm.Crew.Count; i++) Gm.Crew[i].health.invulnerable = true;
            Gm.Director.suppressRandomEvents = true;
            Gm.SetDayElapsedForReview(GameConfig.ClosingStart + 5f);
            for (float t = 0f; t < 1f; t += Time.deltaTime) yield return null;
            typeof(GameManager).GetMethod("Victory", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(Gm, null);
            yield return null;
            Gm.ProceedFromEndScreen();
            float until = Time.realtimeSinceStartup + 30f;
            while (Gm.State != GameState.Huddle && Time.realtimeSinceStartup < until) yield return null;
            Assert.AreEqual(2, Gm.WorkDay);
            for (float t = 0f; t < GameConfig.DawnBlendSeconds + 1f; t += Time.deltaTime) yield return null;
            Assert.AreEqual(sun1, SunIntensity(), 0.01f, "work day 2's huddle sun differs from work day 1's");
            Assert.AreEqual(ambient1.r, RenderSettings.ambientLight.r, 0.01f, "work day 2's huddle ambient differs from work day 1's");
            Assert.AreEqual(ambient1.g, RenderSettings.ambientLight.g, 0.01f);
            Assert.AreEqual(ambient1.b, RenderSettings.ambientLight.b, 0.01f);
            foreach (StreetLight s in Object.FindObjectsByType<StreetLight>(FindObjectsSortMode.None))
                Assert.IsFalse(s.IsOn, "a street light is still on in work day 2's huddle");
        }

        static float SunIntensity()
        {
            float best = 0f;
            foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional && l.enabled) best = Mathf.Max(best, l.intensity);
            return best;
        }

        // ------------------------------------------------------------------ shelves

        [UnityTest]
        public IEnumerator ShelfBoxes_AreStagedInTheAisleTheCameraSees()
        {
            Gm.GoToHuddle();
            yield return null;
            Assert.IsNotEmpty(Gm.Layout.containers);
            foreach (ProductContainer c in Gm.Layout.containers)
                foreach (Vector3 slot in c.stageSlots)
                {
                    Vector3 side = slot - Vector3.Project(slot, c.aisleAxis);
                    Assert.LessOrEqual(Vector3.Dot(side, MapStoreBuilder.CameraGroundForward), 0.001f,
                        c.displayName + ": a box slot is on the shelf's far side, hidden from the isometric camera");
                }
        }

        /// <summary>Unloading happens on the side of the shelf where its boxes are staged (the camera's side), and that
        /// spot is on the walkable floor with no wall between it and the boxes.</summary>
        [UnityTest]
        public IEnumerator ShelfBoxes_AreUnloadedFromTheSideTheyArePlacedOn()
        {
            int saved = StoreBuilder.MapIndex;
            int maps = Mathf.Max(1, StoreBuilder.MapCount());
            try
            {
                for (int m = 0; m < maps; m++) // every generated map: shelf layouts differ (east-west or north-south aisles)
                {
                    StoreBuilder.MapIndex = m;
                    Gm.GoToHuddle();
                    yield return null;
                    Physics.SyncTransforms();
                    CheckUnloadSides("Map" + (m + 1));
                }
            }
            finally { StoreBuilder.MapIndex = saved; }
        }

        static void CheckUnloadSides(string map)
        {
            foreach (ProductContainer c in Gm.Layout.containers)
            {
                Vector3 anchorSide = c.anchorOffset - Vector3.Project(c.anchorOffset, c.aisleAxis);
                foreach (Vector3 slot in c.stageSlots)
                {
                    Vector3 slotSide = slot - Vector3.Project(slot, c.aisleAxis);
                    Assert.Greater(Vector3.Dot(anchorSide, slotSide), 0f, map + " " + c.displayName + ": the unload spot is on the other side of the shelf from its boxes");
                    Vector3 box = c.transform.position + slot;
                    Assert.LessOrEqual(Vector3.Distance(new Vector3(c.Anchor.x, 0f, c.Anchor.z), new Vector3(box.x, 0f, box.z)), GameConfig.ShelfTaskRadius,
                        map + " " + c.displayName + ": a staged box is out of reach of the unload spot");
                    RaycastHit hit;
                    bool blocked = Physics.Linecast(c.Anchor + Vector3.up, box + Vector3.up, out hit, ~0, QueryTriggerInteraction.Ignore);
                    Assert.IsFalse(blocked, map + " " + c.displayName + ": " + (blocked ? hit.collider.name : "") + " stands between the unload spot and a box");
                }
                UnityEngine.AI.NavMeshHit nav;
                Assert.IsTrue(UnityEngine.AI.NavMesh.SamplePosition(c.Anchor, out nav, 0.75f, UnityEngine.AI.NavMesh.AllAreas), map + " " + c.displayName + ": the unload spot is off the walkable floor");
            }
        }

        /// <summary>Both shelf layouts: aisles running east-west open south (camera side); north-south ones open east,
        /// away from the camera, so their boxes go to the west aisle.</summary>
        [Test]
        public void CameraSide_MirrorsTheFarAisle_KeepsTheNearOne()
        {
            Assert.AreEqual(Vector3.left, MapStoreBuilder.CameraSide(Vector3.right), "east-opening shelves stage boxes in the west aisle");
            Assert.AreEqual(Vector3.back, MapStoreBuilder.CameraSide(Vector3.back), "south-opening shelves keep their aisle");
            Assert.AreEqual(Vector3.back, MapStoreBuilder.CameraSide(Vector3.forward));
            Assert.AreEqual(Vector3.left, MapStoreBuilder.CameraSide(Vector3.left));
        }

        [UnityTest]
        public IEnumerator FaceProductsTasks_AreReachedFromTheShelfsOwnAisle()
        {
            Gm.GoToHuddle();
            yield return null;
            StoreBuilder.SpawnClosingTasks(Gm.Layout);
            yield return null;
            Physics.SyncTransforms();
            int faces = 0;
            foreach (TaskZone t in Object.FindObjectsByType<TaskZone>(FindObjectsSortMode.None))
            {
                if (t.kind != "face") continue;
                faces++;
                ProductContainer shelf = null;
                foreach (ProductContainer c in Gm.Layout.containers) if (t.label.EndsWith(c.displayName)) shelf = c;
                Assert.IsNotNull(shelf, t.label);
                Vector3 from = shelf.Anchor + Vector3.up, to = t.transform.position + Vector3.up;
                RaycastHit hit;
                bool blocked = Physics.Linecast(from, to, out hit, ~0, QueryTriggerInteraction.Ignore);
                Assert.IsFalse(blocked, t.label + ": a wall (" + (blocked ? hit.collider.name : "") + ") stands between the shelf's aisle and the task");
                UnityEngine.AI.NavMeshHit nav;
                Assert.IsTrue(UnityEngine.AI.NavMesh.SamplePosition(t.transform.position, out nav, 0.75f, UnityEngine.AI.NavMesh.AllAreas), t.label + " is off the walkable floor");
            }
            Assert.AreEqual(Gm.Layout.containers.Count, faces, "one facing chore per shelf");
        }
    }
}
