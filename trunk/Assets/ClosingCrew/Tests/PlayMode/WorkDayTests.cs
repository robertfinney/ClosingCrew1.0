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
        [Timeout(600000)]
        public IEnumerator LosePath_ReachesYouLose_ThenDayRestarts()
        {
            yield return StartFastDay(false);
            yield return WaitUntil(() => Gm.State != GameState.Playing, "defeat");

            Assert.AreEqual(GameState.Defeat, Gm.State);
            Assert.AreEqual("YOU LOSE", Gm.EndReason);

            // Defeat screen holds 3 unscaled seconds, then the work day begins anew.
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
