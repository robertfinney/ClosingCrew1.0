using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ClosingCrew.Tests
{
    /// <summary>
    /// The new weapons and armor: limited ammo, pellets, exploding rockets and avocados, the flame cone, the scoped
    /// rifle's zoom, heavy armor, tiered loot and ammo boxes, the service desk's ammo / weapon / armor of the day, and
    /// ammo kept into the next work day.
    /// </summary>
    public class GearTests
    {
        const string ScenePath = "Assets/ClosingCrew/Scenes/ClosingCrew.unity";
        static GameManager Gm { get { return GameManager.Instance; } }
        static CrewMember Crew { get { return Gm.Crew[0]; } }

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            Random.InitState(4242);
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#else
            yield return SceneManager.LoadSceneAsync("ClosingCrew", LoadSceneMode.Single);
#endif
            yield return null;
            yield return null;
            Gm.GoToHuddle();
            yield return null;
            Gm.Director.suppressRandomEvents = true;
            Gm.StartWorkDay();
            if (Gm.Store != null) Gm.Store.health = 1e6f;
            Crew.health.invulnerable = true;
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
        }

        static void Arm(CrewMember c, WeaponDef w, int rounds)
        {
            c.EquipForReview(w, c.armor);
            if (w.ammo != AmmoKind.None) c.ammo[(int)w.ammo] = rounds;
        }

        static void Fire(CrewMember c, Vector3 at)
        {
            Vector3 to = at - c.transform.position;
            to.y = 0f;
            typeof(CrewMember).GetField("facing", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(c, to.normalized);
            typeof(CrewMember).GetMethod("Attack", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(c, null);
        }

        static Enemy Zombie(Vector3 at)
        {
            Enemy z = Enemy.Spawn(Gm.Director.transform, at, GameConfig.Zombie, false);
            z.GetComponent<Health>().Init(100f);
            return z;
        }

        static readonly string[] NewWeapons = { "Pistol9mm", "SubmachineGun", "ScopedRifle", "Flamethrower", "DoubleBarrelShotgun", "CombatShotgun", "RocketLauncher",
            "Katana", "GreatAxe", "Morningstar", "Warhammer", "Axe", "Glaive", "Gladius", "ThrowingKnives", "RottenAvocados", "Crossbow", "CompositeBow" };
        static readonly string[] NewArmor = { "RoadWarrior", "TacticalBodyArmor", "Breastplate", "BulletproofVest", "MotorcycleHelmet", "MotorcycleLeatherSuit", "FootballGear", "FullPlate" };

        [Test]
        public void EveryRequestedWeaponAndArmor_IsDefined_WithAmmoWhereItShoots()
        {
            HashSet<string> ids = new HashSet<string>();
            foreach (WeaponDef w in GameConfig.AllWeapons) { Assert.IsTrue(ids.Add(w.id), "duplicate weapon id " + w.id); Assert.IsNotEmpty(w.name); }
            foreach (string id in NewWeapons) Assert.IsTrue(ids.Contains(id), id + " missing");
            foreach (WeaponDef w in GameConfig.AllWeapons)
            {
                if (w.ranged && w != GameConfig.ShockRifle) Assert.AreNotEqual(AmmoKind.None, w.ammo, w.name + " shoots without ammo");
                if (!w.ranged) Assert.AreEqual(AmmoKind.None, w.ammo, w.name + " is melee");
                bool crafted = w == GameConfig.SharpenedFireAxe || w == GameConfig.SharpenedCrowbar || w == GameConfig.RazorBat || w == GameConfig.BarbedWireBat;
                if (w != GameConfig.BoxCutter && w != GameConfig.ShockRifle && !crafted) Assert.Greater(w.price, 0, w.name + " has no price");
                if (crafted) Assert.AreEqual(0, w.price, w.name + " is made at a u-boat cart, never sold");
            }
            HashSet<string> armorIds = new HashSet<string>();
            foreach (ArmorDef a in GameConfig.AllArmors) Assert.IsTrue(armorIds.Add(a.id), "duplicate armor id " + a.id);
            foreach (string id in NewArmor) Assert.IsTrue(armorIds.Contains(id), id + " missing");
            Assert.IsTrue((GameConfig.RoadWarrior.covers & ArmorCover.Arms) != 0 && (GameConfig.RoadWarrior.covers & ArmorCover.Legs) != 0, "road warrior covers arms and legs");
            Assert.IsTrue((GameConfig.TacticalBodyArmor.covers & ArmorCover.Head) != 0, "tactical armor has the helmet and gas mask");
            Assert.AreEqual(ArmorCover.Head, GameConfig.MotorcycleHelmet.covers);
            Assert.Greater(GameConfig.ScopedRifle.zoomBonus, 1f);
            // The network tables keep the original ids first.
            Assert.AreSame(GameConfig.ShockRifle, NetDefs.Weapon(5));
            Assert.AreSame(GameConfig.AlienPlating, NetDefs.Armor(3));
            Assert.AreSame(GameConfig.FullPlate, NetDefs.Armor(NetDefs.Armor(GameConfig.FullPlate)));
        }

        [UnityTest]
        public IEnumerator Guns_UseAmmo_AndStopWhenEmpty()
        {
            CrewMember c = Crew;
            Arm(c, GameConfig.Pistol9mm, 2);
            Enemy z = Zombie(c.transform.position + new Vector3(5f, 0f, 0f));
            Health zh = z.GetComponent<Health>();
            Fire(c, z.transform.position);
            Assert.AreEqual(1, c.AmmoFor(GameConfig.Pistol9mm));
            for (float t = 0f; t < 1f && zh.current >= 100f; t += Time.deltaTime) yield return null;
            Assert.Less(zh.current, 100f, "the bullet hit");
            Fire(c, z.transform.position);
            Assert.AreEqual(0, c.AmmoFor(GameConfig.Pistol9mm));
            int shots = Projectile.All.Count;
            Fire(c, z.transform.position);
            Assert.AreEqual(shots, Projectile.All.Count, "no shot without ammo");
            Assert.IsTrue(c.errorText.Contains("Out of"), "says it's out of ammo");
        }

        [UnityTest]
        public IEnumerator Shotguns_FireAFanOfPellets()
        {
            CrewMember c = Crew;
            Arm(c, GameConfig.DoubleBarrelShotgun, 10);
            int before = Projectile.All.Count;
            Fire(c, c.transform.position + Vector3.right * 5f);
            Assert.AreEqual(before + GameConfig.DoubleBarrelShotgun.pellets, Projectile.All.Count);
            Assert.AreEqual(9, c.AmmoFor(GameConfig.DoubleBarrelShotgun), "one shell per shot");
            yield return null;
        }

        [UnityTest]
        public IEnumerator Rockets_ExplodeOnEverythingNearby()
        {
            CrewMember c = Crew;
            Arm(c, GameConfig.RocketLauncher, 2);
            Vector3 at = c.transform.position + new Vector3(8f, 0f, 0f);
            Enemy a = Zombie(at), b = Zombie(at + new Vector3(0f, 0f, 2f));
            Fire(c, at);
            for (float t = 0f; t < 2f && b.GetComponent<Health>().current >= 100f; t += Time.deltaTime) yield return null;
            Assert.Less(a.GetComponent<Health>().current, 100f, "the rocket's target");
            Assert.Less(b.GetComponent<Health>().current, 100f, "the blast reached the enemy beside it");
        }

        [UnityTest]
        public IEnumerator Flamethrower_BurnsTheConeInFront_NotBehind()
        {
            CrewMember c = Crew;
            Arm(c, GameConfig.Flamethrower, 50);
            Enemy front = Zombie(c.transform.position + new Vector3(2.5f, 0f, 0f));
            Enemy back = Zombie(c.transform.position + new Vector3(-2.5f, 0f, 0f));
            Fire(c, front.transform.position);
            Assert.Less(front.GetComponent<Health>().current, 100f);
            Assert.AreEqual(100f, back.GetComponent<Health>().current, 0.001f);
            Assert.AreEqual(49, c.AmmoFor(GameConfig.Flamethrower));
            yield return null;
        }

        [UnityTest]
        public IEnumerator ScopedRifle_ZoomsFurtherOut_AndFullPlateSlows()
        {
            CrewMember c = Crew;
            float normal = CameraRig.MaxZoomOut;
            Arm(c, GameConfig.ScopedRifle, 5);
            Assert.Greater(CameraRig.MaxZoomOut, normal + 0.5f, "the scope lets the camera zoom further out");
            Arm(c, GameConfig.BoxCutter, 0);
            Assert.AreEqual(normal, CameraRig.MaxZoomOut, 0.001f);

            float speed = c.MoveSpeed;
            c.armor = GameConfig.FullPlate;
            Assert.Less(c.MoveSpeed, speed, "full plate is heavy");
            yield return null;
        }

        [UnityTest]
        public IEnumerator ServiceDesk_SellsAmmo_TodaysWeapon_AndTodaysArmor()
        {
            CrewMember c = Crew;
            c.Teleport(PurchaseCounter.Instance.transform.position);
            c.money = 500;
            Arm(c, GameConfig.CompositeBow, 0);
            c.shopIndex = PurchaseCounter.AmmoEntry;
            Assert.IsTrue(PurchaseCounter.IsAmmoEntry(c.shopIndex));
            PurchaseCounter.Instance.TryBuy(c);
            Assert.AreEqual(GameConfig.AmmoPerBox[(int)AmmoKind.Arrows], c.AmmoFor(GameConfig.CompositeBow));
            Assert.AreEqual(500 - GameConfig.AmmoBoxPrice, c.money);

            WeaponDef today = PurchaseCounter.WeaponOfTheDay(Gm.WorkDay);
            Assert.LessOrEqual(today.tier, PurchaseCounter.TierCap(Gm.WorkDay), "day 1 sells common gear");
            c.shopIndex = PurchaseCounter.WeaponEntry;
            int money = c.money;
            PurchaseCounter.Instance.TryBuy(c);
            Assert.AreSame(today, c.CurrentWeapon);
            Assert.AreEqual(money - today.price, c.money);

            ArmorDef armorToday = PurchaseCounter.ArmorOfTheDay(Gm.WorkDay);
            c.armor = GameConfig.SafetyVest;
            if (armorToday == GameConfig.SafetyVest) c.armor = GameConfig.RiotArmor;
            int loot = LootDrop.All.Count;
            c.shopIndex = PurchaseCounter.ArmorEntry;
            PurchaseCounter.Instance.TryBuy(c);
            Assert.AreSame(armorToday, c.armor);
            Assert.AreEqual(loot + 1, LootDrop.All.Count, "the old armor is dropped");

            Assert.AreEqual(2, PurchaseCounter.TierCap(GameConfig.WorkDayCount), "rare gear by the last days");
            yield return null;
        }

        [UnityTest]
        public IEnumerator Loot_GunsComeLoaded_AmmoBoxesRefill_BossesDropRareGear()
        {
            CrewMember c = Crew;
            MethodInfo pick = typeof(CrewMember).GetMethod("PickUpLoot", BindingFlags.NonPublic | BindingFlags.Instance);
            LootDrop gun = LootDrop.Spawn(Gm.WorldRoot, c.transform.position, LootKind.Weapon, GameConfig.Crossbow, null, null);
            pick.Invoke(c, new object[] { gun });
            Assert.AreEqual(GameConfig.AmmoPerBox[(int)AmmoKind.Bolts], c.AmmoFor(GameConfig.Crossbow), "a picked-up gun comes with a box");
            int count = c.weapons.Count;
            LootDrop again = LootDrop.Spawn(Gm.WorldRoot, c.transform.position, LootKind.Weapon, GameConfig.Crossbow, null, null);
            pick.Invoke(c, new object[] { again });
            Assert.AreEqual(count, c.weapons.Count, "a second copy is only its ammo");
            Assert.AreEqual(GameConfig.AmmoPerBox[(int)AmmoKind.Bolts] * 2, c.AmmoFor(GameConfig.Crossbow));
            LootDrop box = LootDrop.SpawnAmmo(Gm.WorldRoot, c.transform.position, AmmoKind.Bolts);
            pick.Invoke(c, new object[] { box });
            Assert.AreEqual(GameConfig.AmmoMax[(int)AmmoKind.Bolts], c.AmmoFor(GameConfig.Crossbow), "capped at the carry limit");

            for (int i = 0; i < 30; i++)
            {
                Assert.AreEqual(2, LootDrop.RollWeapon(GameConfig.BossBigfoot).tier, "bosses drop rare weapons");
                Assert.AreEqual(2, LootDrop.RollArmor(GameConfig.BossBigfoot).tier, "bosses drop rare armor");
            }
            yield return null;
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator Ammo_IsKept_IntoTheNextWorkDay()
        {
            CrewMember c = Crew;
            Arm(c, GameConfig.SubmachineGun, 77);
            typeof(GameManager).GetMethod("Victory", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(Gm, null);
            yield return null;
            Gm.ProceedFromEndScreen();
            float until = Time.realtimeSinceStartup + 30f;
            while (Gm.State != GameState.Huddle && Time.realtimeSinceStartup < until) yield return null;
            Assert.AreEqual(2, Gm.WorkDay);
            Assert.AreEqual(77, Gm.Crew[0].AmmoFor(GameConfig.SubmachineGun));
        }
    }
}
