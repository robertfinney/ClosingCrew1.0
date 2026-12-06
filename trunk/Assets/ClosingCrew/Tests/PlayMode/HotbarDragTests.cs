using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ClosingCrew.Tests
{
    /// <summary>
    /// The hotbar's click-and-drag between item slots 1-3, driven through a virtual Input System mouse against the
    /// HUD's real slot rects. Also: the back room's u-boat carts stand in its top-left corner on screen.
    /// The drag needs OnGUI, so run it in a visible editor (no -batchmode).
    /// </summary>
    public class HotbarDragTests
    {
        const string ScenePath = "Assets/ClosingCrew/Scenes/ClosingCrew.unity";
        const string SceneName = "ClosingCrew";

        Mouse mouse;
        InputSettings.BackgroundBehavior oldBackground;
        InputSettings.EditorInputBehaviorInPlayMode oldEditorInput;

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
            Gm.GoToHuddle();
            yield return null;
            Gm.StartWorkDay();
            Crew.health.invulnerable = true;
            if (Gm.Store != null) Gm.Store.health = 1e6f;
            yield return null;

            // Input from the virtual mouse must reach the game even when the editor window isn't focused.
            oldBackground = InputSystem.settings.backgroundBehavior;
            oldEditorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            mouse = InputSystem.AddDevice<Mouse>("HotbarDragTestMouse");
            mouse.MakeCurrent();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (mouse != null) InputSystem.RemoveDevice(mouse);
            mouse = null;
            InputSystem.settings.backgroundBehavior = oldBackground;
            InputSystem.settings.editorInputBehaviorInPlayMode = oldEditorInput;
            Time.timeScale = 1f;
            if (GameManager.Instance != null) Object.Destroy(GameManager.Instance.gameObject);
            yield return null;
            Scene empty = SceneManager.CreateScene("HotbarDragTests_Empty_" + Time.frameCount);
            SceneManager.SetActiveScene(empty);
            Scene store = SceneManager.GetSceneByName(SceneName);
            if (store.IsValid() && store.isLoaded) yield return SceneManager.UnloadSceneAsync(store);
        }

        static GameManager Gm { get { return GameManager.Instance; } }
        static CrewMember Crew { get { return Gm.Crew[0]; } }

        static void ClearItems(CrewMember c)
        {
            for (int i = 0; i < c.items.Length; i++) { c.items[i] = null; c.itemVariants[i] = 0; }
        }

        /// <summary>The centre of item slot <paramref name="i"/> in Input System screen pixels (origin bottom left).</summary>
        static Vector2 SlotScreen(int i)
        {
            GameHUD hud = Object.FindFirstObjectByType<GameHUD>();
            Assert.IsNotNull(hud, "the HUD is in the scene");
            Rect[] rects = (Rect[])typeof(GameHUD).GetField("slotRects", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(hud);
            float scale = (float)typeof(GameHUD).GetField("scale", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(hud);
            Assert.Greater(rects[i].width, 0f, "the HUD drew the hotbar (OnGUI ran)");
            Vector2 gui = rects[i].center;
            return new Vector2(gui.x * scale, Screen.height - gui.y * scale);
        }

        void Pointer(Vector2 screen, bool down)
        {
            MouseState s = new MouseState { position = screen };
            if (down) s = s.WithButton(MouseButton.Left, true);
            InputSystem.QueueStateEvent(mouse, s);
        }

        IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

        IEnumerator Drag(int from, int to)
        {
            Vector2 a = SlotScreen(from), b = SlotScreen(to);
            Pointer(a, false); yield return Frames(2);
            Pointer(a, true); yield return Frames(2);
            Pointer(Vector2.Lerp(a, b, 0.5f), true); yield return Frames(2);
            Pointer(b, true); yield return Frames(2);
            Pointer(b, false); yield return Frames(3);
        }

        [UnityTest]
        public IEnumerator DragSlotOntoSlot_SwapsTheProducts()
        {
            if (Application.isBatchMode) Assert.Ignore("Needs the HUD's OnGUI: run HotbarDragTests in a visible editor (no -batchmode).");
            CrewMember c = Crew;
            ClearItems(c);
            ProductDef first = GameConfig.AllProducts[0], second = GameConfig.AllProducts[1];
            c.ReceiveProduct(first, 1);
            c.ReceiveProduct(second, 2);
            Assert.AreSame(first, c.items[0]);
            Assert.AreSame(second, c.items[1]);
            yield return Frames(3); // the HUD lays out its slots

            // Slot 1 onto the empty slot 3: the product moves.
            yield return Drag(0, 2);
            Assert.IsNull(c.items[0], "slot 1 emptied");
            Assert.AreSame(first, c.items[2], "slot 1's product landed in slot 3");
            Assert.AreEqual(1, c.itemVariants[2], "its variant came along");

            // Slot 2 onto the full slot 3: they trade places.
            yield return Drag(1, 2);
            Assert.AreSame(first, c.items[1], "slot 3's product went to slot 2");
            Assert.AreSame(second, c.items[2], "slot 2's product went to slot 3");
            Assert.AreEqual(2, c.itemVariants[2]);
        }

        [UnityTest]
        public IEnumerator TouchDragSlotOntoSlot_SwapsTheProducts()
        {
            if (Application.isBatchMode) Assert.Ignore("Needs the HUD's OnGUI: run HotbarDragTests in a visible editor (no -batchmode).");
            CrewMember c = Crew;
            ClearItems(c);
            ProductDef first = GameConfig.AllProducts[0], second = GameConfig.AllProducts[1];
            c.ReceiveProduct(first, 1);
            c.ReceiveProduct(second, 2);
            yield return Frames(3);
            Touchscreen ts = InputSystem.AddDevice<Touchscreen>("HotbarDragTestTouch");
            try
            {
                ts.MakeCurrent();
                Vector2 a = SlotScreen(0), b = SlotScreen(1);
                InputSystem.QueueStateEvent(ts, new TouchState { touchId = 7, phase = UnityEngine.InputSystem.TouchPhase.Began, position = a });
                yield return Frames(2);
                InputSystem.QueueStateEvent(ts, new TouchState { touchId = 7, phase = UnityEngine.InputSystem.TouchPhase.Moved, position = Vector2.Lerp(a, b, 0.5f) });
                yield return Frames(2);
                InputSystem.QueueStateEvent(ts, new TouchState { touchId = 7, phase = UnityEngine.InputSystem.TouchPhase.Moved, position = b });
                yield return Frames(2);
                InputSystem.QueueStateEvent(ts, new TouchState { touchId = 7, phase = UnityEngine.InputSystem.TouchPhase.Ended, position = b });
                yield return Frames(3);
                Assert.AreSame(second, c.items[0], "a finger dragged slot 1 onto slot 2: slot 2's product moved to slot 1");
                Assert.AreSame(first, c.items[1], "and slot 1's to slot 2");
            }
            finally { InputSystem.RemoveDevice(ts); }
        }

        [UnityTest]
        public IEnumerator DragOffTheHotbar_KeepsTheSlots()
        {
            if (Application.isBatchMode) Assert.Ignore("Needs the HUD's OnGUI: run HotbarDragTests in a visible editor (no -batchmode).");
            CrewMember c = Crew;
            ClearItems(c);
            ProductDef first = GameConfig.AllProducts[0];
            c.ReceiveProduct(first, 1);
            yield return Frames(3);
            Vector2 a = SlotScreen(0);
            Pointer(a, false); yield return Frames(2);
            Pointer(a, true); yield return Frames(2);
            Vector2 away = new Vector2(Screen.width * 0.5f, Screen.height * 0.6f);
            Pointer(away, true); yield return Frames(2);
            Pointer(away, false); yield return Frames(3);
            Assert.AreSame(first, c.items[0], "a drop off the slots leaves the product where it was");
        }

        /// <summary>
        /// The u-boat carts stand deep in the back room against its north wall's west end: the top-left wall and corner
        /// on screen (the camera looks north-east), away from the sales-floor door on the south wall.
        /// </summary>
        [UnityTest]
        public IEnumerator UBoatCarts_StandInTheBackRoomsTopLeftCorner()
        {
            yield return null;
            MapRoom back = null;
            foreach (MapRoom r in Object.FindObjectsByType<MapRoom>(FindObjectsSortMode.None))
                if (r.kind == MapRoomKind.BackRoom) { back = r; break; }
            Assert.IsNotNull(back, "the store has a back room");
            Assert.AreEqual(MapStoreBuilder.MaxUBoatCarts, UBoatCart.All.Count, "the back room has its carts");
            float halfX = back.size.x * 0.5f, halfZ = back.size.z * 0.5f;
            foreach (UBoatCart cart in UBoatCart.All)
            {
                Vector3 l = back.transform.InverseTransformPoint(cart.transform.position);
                Assert.Less(l.x, -halfX * 0.5f, cart.name + " sits in the west (left) half of the room");
                Assert.Greater(l.z, halfZ * 0.6f, cart.name + " sits by the north (back) wall");
                Assert.Less(l.z + LotPropModels.UBoatLength * 0.5f, halfZ, cart.name + " clears the north wall");
                Assert.Greater(l.x - LotPropModels.UBoatWidth * 0.5f, -halfX, cart.name + " clears the west wall");
            }
        }
    }
}
