using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ClosingCrew.Tests
{
    /// <summary>
    /// Hired NPC crew ("staff"): bought at the service desk with salary money (the first one affordable on work day 2),
    /// random looks with a first name, working the checklist, fighting nearby enemies, taking orders (work, attack,
    /// follow in a retinue, hold) and staying on from one work day to the next.
    /// </summary>
    public class StaffTests
    {
        const string ScenePath = "Assets/ClosingCrew/Scenes/ClosingCrew.unity";
        static GameManager Gm { get { return GameManager.Instance; } }

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            Random.InitState(97531);
            StaffBrain.ResetStatics();
            StaffMenu.ResetStatics();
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
            StaffBrain.ResetStatics();
            StaffMenu.ResetStatics();
        }

        static IEnumerator StartDay()
        {
            Gm.GoToHuddle();
            yield return null;
            Gm.Director.suppressRandomEvents = true;
            Gm.StartWorkDay();
            if (Gm.Store != null) Gm.Store.health = 1e6f;
            Gm.Crew[0].health.invulnerable = true;
            yield return null;
        }

        static CrewMember Hire()
        {
            CrewMember p = Gm.Crew[0];
            p.money = Mathf.Max(p.money, Gm.HireCost);
            Assert.IsTrue(Gm.TryHire(p), "hire");
            return Gm.Staff[Gm.Staff.Count - 1];
        }

        [UnityTest]
        public IEnumerator FirstHire_CostsADaysSalary_SoWorkDayTwoCanAffordIt()
        {
            yield return StartDay();
            Assert.AreEqual(GameConfig.SalaryPerDay, GameConfig.HireCost(0), "a fresh player's day-1 salary pays for the first hire");
            Assert.Greater(GameConfig.HireCost(1), GameConfig.HireCost(0), "each hire costs more than the last");
            Assert.Greater(GameConfig.HireCostFirst, GameConfig.Lasagna.price * 3, "fairly expensive next to the products");

            CrewMember p = Gm.Crew[0];
            p.money = GameConfig.SalaryPerDay - 1;
            Assert.IsFalse(Gm.TryHire(p), "can't hire short of the cost");
            Assert.AreEqual(0, Gm.Staff.Count);
            p.money = GameConfig.SalaryPerDay;

            // The service desk's last entry is the hire.
            p.Teleport(PurchaseCounter.Instance.transform.position);
            p.shopIndex = PurchaseCounter.HireEntry;
            Assert.IsTrue(PurchaseCounter.IsHireEntry(p.shopIndex));
            PurchaseCounter.Instance.TryBuy(p);
            Assert.AreEqual(1, Gm.Staff.Count, "hired at the desk");
            Assert.AreEqual(0, p.money, "paid from the player's own money");

            CrewMember s = Gm.Staff[0];
            Assert.IsTrue(s.IsStaff);
            Assert.GreaterOrEqual(s.slot, GameConfig.StaffSlotBase);
            Assert.IsNotNull(s.Brain);
            Assert.IsNotNull(s.input.bot, "driven by its brain");
            Assert.Contains(s.CharacterName, GameConfig.StaffFirstNames, "a first name from the list");
            Assert.IsFalse(s.CharacterName.Contains(" "), "first name only");
            Assert.AreEqual(s.CharacterName, s.DisplayName);
            Assert.AreEqual(StaffCommand.Work, s.StaffOrder, "a new hire goes to work");
            Assert.IsFalse(Gm.Crew.Contains(s), "staff are not players");
        }

        [Test]
        public void RetinueSpots_AreSpreadOut_ForAnyNumberOfFollowers()
        {
            List<Vector3> spots = new List<Vector3>();
            for (int k = 0; k < 20; k++) spots.Add(StaffBrain.FormationSpot(Vector3.zero, Vector3.forward, k, Vector2.zero, 0f));
            for (int i = 0; i < spots.Count; i++)
            {
                Assert.Less(spots[i].z, -1f, "behind the leader");
                for (int j = i + 1; j < spots.Count; j++)
                    Assert.Greater(Vector3.Distance(spots[i], spots[j]), GameConfig.StaffFollowSpacing * 0.45f, "followers " + i + " and " + j + " overlap");
            }
            Assert.Greater(Mathf.Abs(spots[0].x - spots[3].x), 0.01f, "rows are staggered");
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator Staff_WorkATaskZone_OnTheirOwn()
        {
            yield return StartDay();
            CrewMember s = Hire();
            Gm.Crew[0].Teleport(Gm.Layout.huddlePoint + new Vector3(25f, 0f, 25f)); // nobody else near
            s.Teleport(Gm.Layout.huddlePoint); // open store floor
            TaskZone t = TaskZone.Create("StaffTestTask", Gm.WorldRoot, Gm.Layout.huddlePoint + new Vector3(2.5f, 0f, 0f), "Test chore", "test", 1.5f, 1.2f);
            Time.timeScale = 3f;
            float until = Time.realtimeSinceStartup + 40f;
            while (!t.completed && Time.realtimeSinceStartup < until) yield return null;
            Time.timeScale = 1f;
            Assert.IsTrue(t.completed, "the staff member never worked the task (doing: " + s.Brain.Activity + ")");
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator Staff_FightEnemiesThatComeClose()
        {
            yield return StartDay();
            CrewMember s = Hire();
            s.health.Init(500f);
            Enemy z = Enemy.Spawn(Gm.Director.transform, s.transform.position + new Vector3(4f, 0f, 0f), GameConfig.Zombie, false);
            Health zh = z.GetComponent<Health>();
            float hp = zh.current;
            Time.timeScale = 2f;
            float until = Time.realtimeSinceStartup + 30f;
            bool fought = false;
            while (z != null && z.IsAlive && zh.current >= hp && Time.realtimeSinceStartup < until)
            {
                if (s.Brain.Activity.StartsWith("Fighting")) fought = true;
                yield return null;
            }
            Time.timeScale = 1f;
            Assert.IsTrue(fought, "never engaged the zombie");
            Assert.IsTrue(z == null || !z.IsAlive || zh.current < hp, "never hurt the zombie");
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator Orders_FollowKeepsUp_HoldStays_AttackHunts()
        {
            yield return StartDay();
            CrewMember p = Gm.Crew[0];
            CrewMember a = Hire(), b = Hire(), c = Hire();
            foreach (CrewMember s in new[] { a, b, c }) { s.health.Init(500f); Gm.CommandStaff(s.slot, StaffCommand.Follow, p); }
            Assert.AreEqual(StaffCommand.Follow, a.StaffOrder);
            Assert.AreSame(p, a.Brain.leader);

            // Follow: the retinue catches up with the leader, spread out behind them.
            Vector3 there = Gm.Layout.huddlePoint + new Vector3(8f, 0f, 0f);
            UnityEngine.AI.NavMeshHit hit;
            if (UnityEngine.AI.NavMesh.SamplePosition(there, out hit, 4f, UnityEngine.AI.NavMesh.AllAreas)) there = hit.position;
            p.Teleport(there);
            Time.timeScale = 2f;
            float until = Time.realtimeSinceStartup + 25f;
            while (Time.realtimeSinceStartup < until && (Far(a, p) || Far(b, p) || Far(c, p))) yield return null;
            Assert.IsFalse(Far(a, p) || Far(b, p) || Far(c, p), "the retinue didn't keep up with the leader");
            for (float t = 0f; t < 3f; t += Time.deltaTime) yield return null; // settle into the formation
            Assert.IsFalse(Far(a, p) || Far(b, p) || Far(c, p), "the retinue drifted off");
            Assert.Greater(Art.FlatDistance(b.transform.position, c.transform.position), 0.5f, "followers bunch up");
            Assert.Greater(Art.FlatDistance(a.transform.position, b.transform.position), 0.5f, "followers bunch up");

            // Hold: stays put when the leader walks off.
            Gm.CommandStaff(a.slot, StaffCommand.Hold, p);
            Vector3 held = a.transform.position;
            p.Teleport(Gm.Layout.huddlePoint);
            for (float t = 0f; t < 3f; t += Time.deltaTime) yield return null;
            Assert.Less(Art.FlatDistance(held, a.transform.position), 1.5f, "a holding staff member wandered off");

            // Attack: hunts an enemy across the lot.
            Enemy z = Enemy.Spawn(Gm.Director.transform, b.transform.position + new Vector3(16f, 0f, 0f), GameConfig.Zombie, false);
            Gm.CommandStaff(b.slot, StaffCommand.Attack, p);
            float d0 = Art.FlatDistance(b.transform.position, z.transform.position);
            until = Time.realtimeSinceStartup + 20f;
            while (z != null && z.IsAlive && Art.FlatDistance(b.transform.position, z.transform.position) > d0 - 6f && Time.realtimeSinceStartup < until) yield return null;
            Assert.IsTrue(z == null || !z.IsAlive || Art.FlatDistance(b.transform.position, z.transform.position) <= d0 - 6f, "an attacking staff member didn't go after the enemy");
            Time.timeScale = 1f;
        }

        static bool Far(CrewMember s, CrewMember leader) { return Art.FlatDistance(s.transform.position, leader.transform.position) > 5f; }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator Staff_StayOn_IntoTheNextWorkDay_WithTheirGearAndOrders()
        {
            yield return StartDay();
            CrewMember p = Gm.Crew[0];
            CrewMember s = Hire();
            string name = s.CharacterName;
            int slot = s.slot;
            s.weapons.Add(GameConfig.Crowbar);
            s.weaponIndex = 1;
            s.armor = GameConfig.SafetyVest;
            Gm.CommandStaff(slot, StaffCommand.Follow, p);

            typeof(GameManager).GetMethod("Victory", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(Gm, null);
            yield return null;
            Gm.ProceedFromEndScreen();
            float until = Time.realtimeSinceStartup + 30f;
            while (Gm.State != GameState.Huddle && Time.realtimeSinceStartup < until) yield return null;
            Assert.AreEqual(2, Gm.WorkDay);
            Assert.AreEqual(1, Gm.Staff.Count, "staff carried into work day 2");
            CrewMember s2 = Gm.Staff[0];
            Assert.AreEqual(slot, s2.slot);
            Assert.AreEqual(name, s2.CharacterName, "same person");
            Assert.AreSame(GameConfig.Crowbar, s2.CurrentWeapon, "kept their weapon");
            Assert.AreSame(GameConfig.SafetyVest, s2.armor, "kept their armor");
            Assert.AreEqual(StaffCommand.Follow, s2.StaffOrder, "kept following");
            Assert.AreSame(Gm.CrewInSlot(p.slot), s2.Brain.leader, "following the same player");
            Assert.AreEqual(GameConfig.HireCost(1, 2), Gm.HireCost, "the next hire costs more (one on staff, work day 2)");
            Assert.Greater(GameConfig.HireCost(1, 2), GameConfig.HireCost(1, 1), "and hires cost more on later days");
        }

        [UnityTest]
        public IEnumerator ClickingAStaffMember_OpensTheirOrderMenu()
        {
            yield return StartDay();
            CrewMember s = Hire();
            yield return null;
            Camera cam = CameraRig.Instance != null ? CameraRig.Instance.Cam : Camera.main;
            Assert.IsNotNull(cam);
            CameraRig.Instance.Snap(s.transform.position);
            Vector3 sp = cam.WorldToScreenPoint(s.transform.position + Vector3.up * 1f);
            Assert.AreSame(s, StaffMenu.StaffAt(new Vector2(sp.x, sp.y)), "the click hit test finds the staff member");
            Assert.IsTrue(StaffMenu.ContainsScreen(new Vector2(sp.x, sp.y)));
            StaffMenu.OpenFor(s, new Vector2(400f, 400f), 1f);
            Assert.AreSame(s, StaffMenu.Open);
            Assert.AreEqual(4, StaffMenu.Options.Length, "work, attack, follow, hold");
            CollectionAssert.AreEqual(new[] { StaffCommand.Work, StaffCommand.Attack, StaffCommand.Follow, StaffCommand.Hold }, StaffMenu.Options);
        }
    }
}
