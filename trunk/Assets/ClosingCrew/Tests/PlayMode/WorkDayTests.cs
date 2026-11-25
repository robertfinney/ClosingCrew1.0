using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ClosingCrew.Tests
{
    /// <summary>
    /// PlayMode smoke tests for one Closing Crew work day. Any Debug.LogError or unhandled exception
    /// logged while a test runs fails it (Unity Test Framework default), so every test also checks
    /// "no errors". Run in batch mode:
    ///   Unity.exe -batchmode -projectPath trunk -runTests -testPlatform PlayMode -testResults results.xml
    /// </summary>
    public class WorkDayTests
    {
        const string ScenePath = "Assets/ClosingCrew/Scenes/ClosingCrew.unity";
        const string SceneName = "ClosingCrew";
        const float FastTimeScale = 20f;
        const float FrameTimeout = 240f; // real seconds a single wait may take

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            Random.InitState(1234);
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#else
            yield return SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Single);
#endif
            yield return null;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            if (GameManager.Instance != null) Object.Destroy(GameManager.Instance.gameObject);
            yield return null;
        }

        static GameManager Gm { get { return GameManager.Instance; } }

        static IEnumerator WaitUntil(System.Func<bool> condition, string what)
        {
            float start = Time.realtimeSinceStartup;
            while (!condition())
            {
                if (Time.realtimeSinceStartup - start > FrameTimeout) Assert.Fail("Timed out waiting for: " + what);
                yield return null;
            }
        }

        IEnumerator StartFastDay(bool invulnerableCrew)
        {
            Assert.IsNotNull(Gm, "Bootstrap did not create the GameManager");
            Gm.GoToHuddle();
            yield return null;
            Assert.AreEqual(GameState.Huddle, Gm.State);
            Gm.StartWorkDay();
            Assert.AreEqual(GameState.Playing, Gm.State);
            if (invulnerableCrew)
            {
                // Night events are random; keep crew and store alive so only the day timer can end the day.
                for (int i = 0; i < Gm.Crew.Count; i++) Gm.Crew[i].health.invulnerable = true;
                if (Gm.Store != null) Gm.Store.health = 1e6f;
            }
            Time.timeScale = FastTimeScale;
            yield return null;
        }

        [UnityTest]
        public IEnumerator SceneLoads_AndBootstrapsToMainMenu()
        {
            Assert.IsNotNull(Object.FindAnyObjectByType<ClosingCrewBootstrap>(), "Scene has no ClosingCrewBootstrap");
            Assert.IsNotNull(Gm, "Bootstrap did not create the GameManager");
            Assert.AreEqual(GameState.MainMenu, Gm.State);
            Assert.IsNotNull(CameraRig.Instance, "CameraRig was not created");
            Assert.IsNotNull(Gm.GetComponent<GameHUD>(), "GameHUD was not created");
            Assert.GreaterOrEqual(Gm.JoinedInputs.Count, 1, "Keyboard/mouse player 1 missing");

            // Menu -> creator -> how to play -> menu, then huddle builds the store.
            Gm.OpenCharacterCreator();
            yield return null;
            Gm.OpenHowToPlay();
            yield return null;
            Gm.OpenMainMenu();
            yield return null;
            Gm.GoToHuddle();
            yield return null;
            Assert.AreEqual(GameState.Huddle, Gm.State);
            Assert.IsNotNull(Gm.WorldRoot, "Store world was not built");
            Assert.IsNotNull(Gm.Store, "StoreStructure missing");
            Assert.AreEqual(Gm.JoinedInputs.Count, Gm.Crew.Count, "Every joined input should have a crew member");
            Assert.Greater(ProductContainer.Containers.Count, 0, "No product containers");
            Assert.AreEqual(GameConfig.CartCount + GameConfig.ExtraLotCarts, ShoppingCart.All.Count, "Carts not spawned");
            yield return new WaitForSeconds(1f);
        }

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator FullDay_RunsToTheEnd_WithoutExceptions()
        {
            yield return StartFastDay(true);
            bool sawNight = false, sawClosing = false;
            yield return WaitUntil(() =>
            {
                if (Gm.Phase == DayPhase.Nighttime) sawNight = true;
                if (Gm.Phase == DayPhase.Closing) sawClosing = true;
                return Gm.State != GameState.Playing;
            }, "the work day to end");

            Assert.IsTrue(sawNight, "Nighttime never started");
            Assert.IsTrue(sawClosing, "Closing never started");
            Assert.AreEqual(GameState.Defeat, Gm.State, "Untouched day should not be won");
            StringAssert.Contains("work day ended", Gm.EndDetails);
            Assert.GreaterOrEqual(Gm.DayElapsed, GameConfig.WorkDayLength - 0.01f);
        }

        [UnityTest]
        public IEnumerator EveryStoreRoom_HasACeilingLight()
        {
            Gm.GoToHuddle();
            yield return null;
            Assert.IsNotNull(Gm.Layout.map, "a generated map is loaded");
            Light[] lights = Gm.Layout.map.GetComponentsInChildren<Light>(true);
            Bounds store = Gm.Layout.mapInfo.Rooms(MapRoomKind.GroceryStore)[0].WorldBounds;
            int rooms = 0, baths = 0;
            foreach (MapRoomKind kind in MapStoreBuilder.LitStoreRooms)
                foreach (MapRoom room in Gm.Layout.mapInfo.Rooms(kind))
                {
                    Bounds rb = room.WorldBounds;
                    if (!store.Contains(new Vector3(rb.center.x, store.center.y, rb.center.z))) continue;
                    rooms++;
                    if (kind == MapRoomKind.Bathroom) baths++;
                    Assert.IsTrue(MapStoreBuilder.HasCeilingLight(lights, rb), room.name + " has no ceiling light");
                }
            Assert.AreEqual(3, baths, "three restrooms checked");
            Assert.Greater(rooms, 6);

            // The back room's extra fixtures: one over the baler, one centred over the stacked pallet boxes.
            Bounds baler = Gm.Layout.mapInfo.Rooms(MapRoomKind.Baler)[0].WorldBounds;
            Assert.IsTrue(LightAbove(lights, baler.center), "a light above the baler");
            Bounds boxes;
            Assert.IsTrue(MapStoreBuilder.PalletBoxBounds(Gm.Layout.mapInfo.Rooms(MapRoomKind.BackRoom)[0], out boxes), "back room pallet boxes");
            Assert.IsTrue(LightAbove(lights, boxes.center), "a light centred over the pallet boxes");
        }

        static bool LightAbove(Light[] lights, Vector3 p)
        {
            foreach (Light l in lights)
                if (l != null && l.type == LightType.Point && l.transform.position.y > p.y && new Vector2(l.transform.position.x - p.x, l.transform.position.z - p.z).magnitude < 0.5f) return true;
            return false;
        }

        [UnityTest]
        public IEnumerator Nightfall_FadesTheLightingInsteadOfSwitching()
        {
            Gm.GoToHuddle();
            yield return null;
            Gm.StartWorkDay();
            yield return null;
            float dayAmbient = RenderSettings.ambientLight.maxColorComponent;
            Gm.SetDayElapsedForReview(GameConfig.DaytimeLength - 0.2f);
            yield return WaitUntil(() => Gm.Phase == DayPhase.Nighttime, "nightfall");
            yield return null;
            float mid = RenderSettings.ambientLight.maxColorComponent;
            Assert.Less(Gm.LightingBlend, 1f, "the dusk fade is under way");
            Assert.Greater(mid, 0.2f, "not dark the instant night falls");
            yield return new WaitForSeconds(GameConfig.LightingBlendSeconds + 0.5f);
            Assert.AreEqual(1f, Gm.LightingBlend, "the fade settles");
            Assert.Less(RenderSettings.ambientLight.maxColorComponent, 0.15f, "fully dark after the fade");
            Assert.Less(RenderSettings.ambientLight.maxColorComponent, dayAmbient);
            if (Gm.Layout.mapDayNight != null) Assert.IsTrue(Gm.Layout.mapDayNight.streetLights[0].IsOn, "street lights on at night");
        }

        [UnityTest]
        public IEnumerator GameOver_Restart_BeginsTheDayAnewAtOnce()
        {
            Gm.GoToHuddle();
            yield return null;
            Gm.StartWorkDay();
            yield return null;
            Gm.ForceDefeatForReview("test");
            Assert.AreEqual(GameState.Defeat, Gm.State);
            Gm.ProceedFromEndScreen(); // RESTART
            yield return null;
            yield return null;
            Assert.AreEqual(GameState.Playing, Gm.State, "RESTART starts the work day again without waiting 10 s");
            Assert.IsTrue(Gm.CountingDown, "the restarted day opens with the countdown");
        }

        [UnityTest]
        public IEnumerator Success_Proceed_ReturnsToTheMainMenuAtOnce()
        {
            Gm.GoToHuddle();
            yield return null;
            Gm.StartWorkDay();
            yield return null;
            // Victory pays salary into the save slots; keep the player's real saves untouched.
            int[] money = new int[GameConfig.MaxPlayers];
            for (int i = 0; i < money.Length; i++) money[i] = SaveData.LoadMoney(i);
            int funds = SaveData.LoadStoreFunds();
            try
            {
                typeof(GameManager).GetMethod("Victory", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(Gm, null);
                Assert.AreEqual(GameState.Victory, Gm.State);
            }
            finally
            {
                for (int i = 0; i < money.Length; i++) SaveData.SaveMoney(i, money[i]);
                SaveData.SaveStoreFunds(funds);
            }
            Gm.ProceedFromEndScreen(); // PROCEED
            yield return null;
            yield return null;
            Assert.AreEqual(GameState.MainMenu, Gm.State, "PROCEED moves on without waiting 10 s");
        }

        [UnityTest]
        public IEnumerator StartWorkDay_CountsDown_ThenReleasesTheCrew()
        {
            Gm.GoToHuddle();
            yield return null;
            Gm.BeginWorkDay(); // what START WORK DAY does
            Assert.AreEqual(GameState.Playing, Gm.State);
            Assert.IsTrue(Gm.CountingDown, "the countdown starts at 3");
            Assert.AreEqual(3, Mathf.CeilToInt(Gm.CountdownLeft));
            yield return new WaitForSeconds(1.5f);
            Assert.IsTrue(Gm.CountingDown, "still counting down after 1.5 s");
            Assert.AreEqual(0f, Gm.DayElapsed, "the day clock waits for the countdown");
            for (int i = 0; i < Gm.Crew.Count; i++) Assert.IsTrue(Gm.Crew[i].frozen, "crew held during the countdown");
            yield return WaitUntil(() => !Gm.CountingDown, "the countdown to finish");
            Assert.LessOrEqual(Gm.CountdownLeft, 0f, "Go! is showing");
            for (int i = 0; i < Gm.Crew.Count; i++) Assert.IsFalse(Gm.Crew[i].frozen, "crew released at Go!");
            yield return null;
            yield return null;
            Assert.Greater(Gm.DayElapsed, 0f, "the day clock runs after Go!");
        }

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator LosePath_ReachesYouLose_ThenDayRestarts()
        {
            yield return StartFastDay(false);
            yield return WaitUntil(() => Gm.State != GameState.Playing, "defeat");

            Assert.AreEqual(GameState.Defeat, Gm.State);
            Assert.AreEqual("YOU LOSE", Gm.EndReason);

            // Defeat screen holds 10 unscaled seconds, then the work day begins anew (after the 3, 2, 1 countdown).
            yield return WaitUntil(() => Gm.State != GameState.Defeat, "the day to restart");
            Assert.AreEqual(GameState.Playing, Gm.State);
            Assert.Less(Gm.DayElapsed, 5f);
            Assert.AreEqual(Gm.JoinedInputs.Count, Gm.Crew.Count);
            yield return null;
            yield return null;
        }

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator WinPath_ClosingTheStore_ReachesVictory_ThenMainMenu()
        {
            yield return StartFastDay(true);
            yield return WaitUntil(() => Gm.TruckDelivered || ProductPallet.Pallets.Count > 0, "the truck to deliver pallets");
            yield return WaitUntil(() => Gm.Phase == DayPhase.Closing || Gm.State != GameState.Playing, "closing time");
            Assert.AreEqual(GameState.Playing, Gm.State, "Day ended before closing: " + Gm.EndDetails);
            yield return null; // closing tasks spawn this frame

            Time.timeScale = 1f;
            CompleteChecklist();

            yield return WaitUntil(() => Gm.State != GameState.Playing, "victory");
            Assert.AreEqual(GameState.Victory, Gm.State, Gm.EndDetails);
            StringAssert.Contains("STORE CLOSED", Gm.EndReason);

            yield return WaitUntil(() => Gm.State != GameState.Victory, "return to main menu");
            Assert.AreEqual(GameState.MainMenu, Gm.State);
            Assert.IsNull(Gm.WorldRoot);
        }

        /// <summary>
        /// Puts every closing-checklist item into its "done" state. This tests the checklist -> Victory
        /// wiring and end screen, not whether a human can do the tasks in time (that is a desk/hands-on check).
        /// </summary>
        static void CompleteChecklist()
        {
            Gm.TruckDelivered = true;
            foreach (ProductPallet p in new List<ProductPallet>(ProductPallet.Pallets)) p.gameObject.SetActive(false);
            foreach (ProductBox b in new List<ProductBox>(ProductBox.Boxes)) b.gameObject.SetActive(false);
            foreach (Cardboard c in new List<Cardboard>(Cardboard.All)) c.gameObject.SetActive(false);
            foreach (Customer c in new List<Customer>(Customer.All)) if (c.HasItems) c.gameObject.SetActive(false);
            if (Baler.Instance != null) Baler.Instance.pending = 0;
            for (int i = 0; i < Gm.Crew.Count; i++)
            {
                Gm.Crew[i].carriedCardboard = 0;
                Gm.Crew[i].carriedBox = null;
            }
            for (int i = 0; i < ProductContainer.Containers.Count; i++) ProductContainer.Containers[i].everFilled = true;
            for (int i = 0; i < ShoppingCart.All.Count; i++) ShoppingCart.All[i].parked = true;
            for (int i = 0; i < TaskZone.All.Count; i++)
            {
                TaskZone t = TaskZone.All[i];
                if (t.kind == "mop" || t.kind == "bathroom" || t.kind == "face") t.completed = true;
            }

            var list = new List<ChecklistItem>();
            Gm.GetChecklist(list);
            for (int i = 0; i < list.Count; i++)
                Assert.IsTrue(list[i].done, "Checklist item still open after forcing it: " + list[i].label + " (" + list[i].detail + ")");
        }
    }
}
