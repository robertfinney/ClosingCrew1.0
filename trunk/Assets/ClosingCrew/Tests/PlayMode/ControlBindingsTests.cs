using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ClosingCrew.Tests
{
    /// <summary>
    /// Options > CONTROLS: the default bindings are the game's original controls, rebinding a key or button changes what
    /// the player's input reads, and the touch scheme drives the same PlayerInputSource API on mobile. Uses virtual
    /// devices, so no real keyboard, gamepad or touchscreen is needed.
    /// </summary>
    public class ControlBindingsTests
    {
        Keyboard kb;
        Mouse mouse;
        Gamepad pad;
        Touchscreen touch;
        InputSettings.BackgroundBehavior savedBackground;
        InputSettings.EditorInputBehaviorInPlayMode savedEditor;

        [SetUp]
        public void SetUp()
        {
            // Batch-mode test runs are never focused; by default the Input System then resets and ignores devices.
            savedBackground = InputSystem.settings.backgroundBehavior;
            savedEditor = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            ControlBindings.SaveDisabled = true;
            ControlBindings.ResetForTests();
            kb = InputSystem.AddDevice<Keyboard>();
            mouse = InputSystem.AddDevice<Mouse>();
            pad = InputSystem.AddDevice<Gamepad>();
            kb.MakeCurrent(); mouse.MakeCurrent(); pad.MakeCurrent();
        }

        [TearDown]
        public void TearDown()
        {
            if (kb != null) InputSystem.RemoveDevice(kb);
            if (mouse != null) InputSystem.RemoveDevice(mouse);
            if (pad != null) InputSystem.RemoveDevice(pad);
            if (touch != null) InputSystem.RemoveDevice(touch);
            touch = null;
            TouchControls.Forced = false;
            ControlBindings.ResetForTests();
            ControlBindings.SaveDisabled = false;
            InputSystem.settings.backgroundBehavior = savedBackground;
            InputSystem.settings.editorInputBehaviorInPlayMode = savedEditor;
        }

        static void Press(Keyboard k, params Key[] keys) { InputSystem.QueueStateEvent(k, new KeyboardState(keys)); InputSystem.Update(); }

        [Test]
        public void Defaults_AreTheOriginalControls_AndAllResolve()
        {
            Assert.AreEqual("<Keyboard>/w", ControlBindings.Path(ControlScheme.KeyboardMouse, ControlAction.MoveUp, 0));
            Assert.AreEqual("<Keyboard>/upArrow", ControlBindings.Path(ControlScheme.KeyboardMouse, ControlAction.MoveUp, 1));
            Assert.AreEqual("<Mouse>/leftButton", ControlBindings.Path(ControlScheme.KeyboardMouse, ControlAction.Attack, 0));
            Assert.AreEqual("<Keyboard>/space", ControlBindings.Path(ControlScheme.KeyboardMouse, ControlAction.Dodge, 0));
            Assert.AreEqual("<Gamepad>/buttonSouth", ControlBindings.Path(ControlScheme.Gamepad, ControlAction.Dodge, 0));
            Assert.AreEqual("<Gamepad>/rightTrigger", ControlBindings.Path(ControlScheme.Gamepad, ControlAction.Attack, 1));
            foreach (ControlScheme scheme in new[] { ControlScheme.KeyboardMouse, ControlScheme.Gamepad })
                foreach (ControlAction a in scheme == ControlScheme.Gamepad ? ControlBindings.GamepadActions : ControlBindings.KeyboardActions)
                    for (int s = 0; s < ControlBindings.Slots; s++)
                    {
                        string path = ControlBindings.Path(scheme, a, s);
                        if (path.Length == 0) continue;
                        Assert.IsNotNull(ControlBindings.Resolve(path, pad), scheme + " " + a + ": " + path + " doesn't resolve to a button");
                        Assert.AreNotEqual("—", ControlBindings.DisplayName(path));
                    }
            Assert.AreEqual(ControlAction.Attack, ControlBindings.TouchButton(0), "the big touch button attacks");
        }

        [UnityTest]
        public IEnumerator Keyboard_DefaultsDriveThePlayer_AndARebindTakesOver()
        {
            PlayerInputSource p = PlayerInputSource.KeyboardMouse();
            Press(kb, Key.W);
            yield return null;
            Assert.AreEqual(1f, p.Move.y, 0.001f, "W moves up by default");
            Press(kb);
            ControlBindings.Bind(ControlScheme.KeyboardMouse, ControlAction.MoveUp, 0, "<Keyboard>/i");
            Press(kb, Key.W);
            yield return null;
            Assert.AreEqual(0f, p.Move.y, 0.001f, "W no longer moves up after rebinding to I");
            Press(kb, Key.I);
            yield return null;
            Assert.AreEqual(1f, p.Move.y, 0.001f, "I moves up");
            Press(kb, Key.UpArrow);
            yield return null;
            Assert.AreEqual(1f, p.Move.y, 0.001f, "the secondary binding still works");
            Press(kb);
        }

        /// <summary>The start-up full-screen resize is for desktop windows only: on Android it forced the portrait
        /// display size into the landscape window, so uGUI screens drew in the left 1080 px.</summary>
        [Test]
        public void StartupResize_IsDesktopOnly()
        {
            Assert.IsTrue(ClosingCrewBootstrap.IsDesktopPlayer(RuntimePlatform.WindowsPlayer));
            Assert.IsFalse(ClosingCrewBootstrap.IsDesktopPlayer(RuntimePlatform.Android));
            Assert.IsFalse(ClosingCrewBootstrap.IsDesktopPlayer(RuntimePlatform.IPhonePlayer));
            Assert.IsFalse(ClosingCrewBootstrap.IsDesktopPlayer(RuntimePlatform.WebGLPlayer));
        }

        /// <summary>uGUI screens keep their whole 1920 x 1080 layout on screen: height on wide phones, width on narrow screens.</summary>
        [Test]
        public void WideScreens_MatchHeight_NarrowScreens_MatchWidth()
        {
            Vector2 reference = new Vector2(1920, 1080);
            Assert.AreEqual(1f, FitWholeLayout.MatchFor(2340, 1080, reference), "19.5:9 phone");
            Assert.AreEqual(1f, FitWholeLayout.MatchFor(1920, 1080, reference), "16:9");
            Assert.AreEqual(0f, FitWholeLayout.MatchFor(1024, 768, reference), "4:3 tablet");
        }

        static void Finger(Touchscreen ts, int id, UnityEngine.InputSystem.TouchPhase phase, Vector2 pos)
        {
            InputSystem.QueueStateEvent(ts, new TouchState { touchId = id, phase = phase, position = pos });
            InputSystem.Update();
        }

        /// <summary>Pinch to zoom on mobile: two fingers off the controls spread apart to zoom in, close to zoom out.</summary>
        [UnityTest]
        [Timeout(120000)]
        public IEnumerator Touch_PinchZoomsTheCamera()
        {
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/ClosingCrew/Scenes/ClosingCrew.unity", new LoadSceneParameters(LoadSceneMode.Single));
#endif
            yield return null;
            TouchControls.Forced = true;
            TouchControls.Ensure();
            touch = InputSystem.AddDevice<Touchscreen>();
            touch.MakeCurrent();
            GameManager.Instance.GoToHuddle();
            yield return null;
            GameManager.Instance.Director.suppressRandomEvents = true;
            GameManager.Instance.StartWorkDay();
            yield return null;
            CameraRig rig = CameraRig.Instance;
            float before = rig.TargetOrthoSize;

            // Two fingers in the open upper middle of the screen (no stick, no buttons there), spreading apart.
            Vector2 c = new Vector2(Screen.width * 0.5f, Screen.height * 0.6f);
            Finger(touch, 11, UnityEngine.InputSystem.TouchPhase.Began, c + new Vector2(-40f, 0f));
            Finger(touch, 12, UnityEngine.InputSystem.TouchPhase.Began, c + new Vector2(40f, 0f));
            yield return null;
            for (int i = 1; i <= 8; i++)
            {
                Finger(touch, 11, UnityEngine.InputSystem.TouchPhase.Moved, c + new Vector2(-40f - i * 20f, 0f));
                Finger(touch, 12, UnityEngine.InputSystem.TouchPhase.Moved, c + new Vector2(40f + i * 20f, 0f));
                yield return null;
            }
            float zoomedIn = rig.TargetOrthoSize;
            Assert.Less(zoomedIn, before - 0.2f, "spreading two fingers zooms in");
            Assert.AreEqual(Vector2.zero, PlayerInputSource.Touch().Move, "a pinch doesn't move the crew member");

            for (int i = 7; i >= 0; i--)
            {
                Finger(touch, 11, UnityEngine.InputSystem.TouchPhase.Moved, c + new Vector2(-40f - i * 20f, 0f));
                Finger(touch, 12, UnityEngine.InputSystem.TouchPhase.Moved, c + new Vector2(40f + i * 20f, 0f));
                yield return null;
            }
            Assert.Greater(rig.TargetOrthoSize, zoomedIn + 0.2f, "closing them zooms back out");
            Assert.That(rig.TargetOrthoSize, Is.InRange(CameraRig.MinOrthoSize, CameraRig.MaxOrthoSize));
            Finger(touch, 11, UnityEngine.InputSystem.TouchPhase.Ended, c);
            Finger(touch, 12, UnityEngine.InputSystem.TouchPhase.Ended, c);
            yield return null;
            Assert.AreEqual(1f, TouchControls.Instance.PinchScale, "no fingers, no pinch");
            Object.Destroy(GameManager.Instance.gameObject);
            yield return null;
        }

        /// <summary>Zoomed in, the camera centres on the crew member's body instead of the feet, so the head stays clear
        /// of the top of the screen; at the default zoom the view is unchanged.</summary>
        [UnityTest]
        [Timeout(120000)]
        public IEnumerator ZoomedIn_TheCameraFollowsTheBody_NotTheFeet()
        {
            Assert.AreEqual(0f, CameraRig.FollowLift(CameraRig.DefaultOrthoSize), 0.0001f, "default zoom: unchanged");
            Assert.AreEqual(0f, CameraRig.FollowLift(CameraRig.MaxOrthoSize), 0.0001f, "zoomed out: unchanged");
            Assert.AreEqual(CameraRig.ZoomedFollowHeight, CameraRig.FollowLift(CameraRig.MinOrthoSize), 0.0001f, "fully zoomed in: mid-body");
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/ClosingCrew/Scenes/ClosingCrew.unity", new LoadSceneParameters(LoadSceneMode.Single));
#endif
            yield return null;
            GameManager.Instance.GoToHuddle();
            yield return null;
            GameManager.Instance.Director.suppressRandomEvents = true;
            GameManager.Instance.StartWorkDay(0f);
            CameraRig.Instance.ZoomBy(0.01f); // all the way in
            for (float t = 0f; t < 3f; t += Time.unscaledDeltaTime) yield return null;
            Camera cam = CameraRig.Instance.Cam;
            Assert.AreEqual(CameraRig.MinOrthoSize, cam.orthographicSize, 0.05f);
            Vector3 feet = GameManager.Instance.Crew[0].transform.position;
            float head = cam.WorldToViewportPoint(feet + Vector3.up * 1.8f).y, foot = cam.WorldToViewportPoint(feet).y;
            Assert.Less(head, 0.8f, "the head clears the top of the screen (the day clock sits there)");
            Assert.Greater(foot, 0.2f, "the feet stay well above the bottom");
            Assert.That((head + foot) * 0.5f, Is.InRange(0.4f, 0.6f), "the body is centred");
            Object.Destroy(GameManager.Instance.gameObject);
            yield return null;
        }

        /// <summary>The touch scheme ships in the Android and iOS players only: never in Windows or WebGL builds.</summary>
        [Test]
        public void TouchScheme_IsOnlyInMobilePlayers()
        {
            Assert.IsTrue(TouchControls.IsTouchPlatform(RuntimePlatform.Android));
            Assert.IsTrue(TouchControls.IsTouchPlatform(RuntimePlatform.IPhonePlayer));
            Assert.IsFalse(TouchControls.IsTouchPlatform(RuntimePlatform.WindowsPlayer));
            Assert.IsFalse(TouchControls.IsTouchPlatform(RuntimePlatform.WebGLPlayer));
            Assert.IsFalse(TouchControls.IsTouchPlatform(RuntimePlatform.WindowsEditor));
            TouchControls.Forced = false;
            Assert.IsFalse(TouchControls.Active, "the editor and desktop players don't use touch");
            Assert.IsFalse(PlayerInputSource.LocalPrimary().touch, "player 1 on Windows plays with keyboard + mouse");
        }

        [Test]
        public void Bind_TakesAKeyOffAnyOtherAction()
        {
            ControlBindings.Bind(ControlScheme.KeyboardMouse, ControlAction.Dodge, 0, "<Keyboard>/e");
            Assert.AreEqual("<Keyboard>/e", ControlBindings.Path(ControlScheme.KeyboardMouse, ControlAction.Dodge, 0));
            Assert.AreEqual("", ControlBindings.Path(ControlScheme.KeyboardMouse, ControlAction.Interact, 0), "E was Interact's: it moves, it isn't doubled");
            ControlBindings.ResetToDefaults(ControlScheme.KeyboardMouse);
            Assert.AreEqual("<Keyboard>/e", ControlBindings.Path(ControlScheme.KeyboardMouse, ControlAction.Interact, 0));
            Assert.AreEqual("<Keyboard>/space", ControlBindings.Path(ControlScheme.KeyboardMouse, ControlAction.Dodge, 0));
        }

        [UnityTest]
        public IEnumerator Gamepad_RebindChangesTheButton()
        {
            PlayerInputSource p = PlayerInputSource.ForGamepad(pad);
            ControlBindings.Bind(ControlScheme.Gamepad, ControlAction.Dodge, 0, "<Gamepad>/buttonEast");
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.East));
            InputSystem.Update();
            Assert.IsTrue(p.DodgePressed, "B (east) dodges after the rebind");
            yield return null;
            InputSystem.QueueStateEvent(pad, new GamepadState());
            InputSystem.Update();
            yield return null;
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.South));
            InputSystem.Update();
            Assert.IsFalse(p.DodgePressed, "A (south) no longer dodges");
            yield return null;
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator Touch_StickAndButtons_DriveThePlayerInput()
        {
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/ClosingCrew/Scenes/ClosingCrew.unity", new LoadSceneParameters(LoadSceneMode.Single));
#endif
            yield return null;
            TouchControls.Forced = true;
            TouchControls tc = TouchControls.Ensure();
            touch = InputSystem.AddDevice<Touchscreen>();
            touch.MakeCurrent();
            GameManager.Instance.GoToHuddle();
            yield return null;
            GameManager.Instance.Director.suppressRandomEvents = true;
            GameManager.Instance.StartWorkDay();
            yield return null;
            Assert.IsTrue(PlayerInputSource.LocalPrimary().touch, "on a touch device player 1 plays with touch");
            PlayerInputSource p = PlayerInputSource.Touch();

            // Thumb on the attack button.
            Vector2 c; float r;
            tc.ButtonCircle(0, out c, out r);
            Vector2 screen = new Vector2(c.x, Screen.height - c.y);
            InputSystem.QueueStateEvent(touch, new TouchState { touchId = 1, phase = UnityEngine.InputSystem.TouchPhase.Began, position = screen });
            InputSystem.Update();
            yield return null;
            Assert.IsTrue(p.AttackHeld, "the big button attacks");
            InputSystem.QueueStateEvent(touch, new TouchState { touchId = 1, phase = UnityEngine.InputSystem.TouchPhase.Ended, position = screen });
            InputSystem.Update();
            yield return null;
            Assert.IsFalse(p.AttackHeld);

            // Reassign the big button to Dodge.
            ControlBindings.SetTouchButton(0, ControlAction.Dodge);
            InputSystem.QueueStateEvent(touch, new TouchState { touchId = 2, phase = UnityEngine.InputSystem.TouchPhase.Began, position = screen });
            InputSystem.Update();
            yield return null; // touches are sampled once per frame, before gameplay reads them
            Assert.IsTrue(p.DodgePressed, "after reassigning, the big button dodges");
            InputSystem.QueueStateEvent(touch, new TouchState { touchId = 2, phase = UnityEngine.InputSystem.TouchPhase.Ended, position = screen });
            InputSystem.Update();
            yield return null;

            // The stick: a thumb lands on the left half and drags right.
            Vector2 home = tc.StickHome;
            Vector2 start = new Vector2(home.x, Screen.height - home.y);
            InputSystem.QueueStateEvent(touch, new TouchState { touchId = 3, phase = UnityEngine.InputSystem.TouchPhase.Began, position = start });
            InputSystem.Update();
            yield return null;
            float drag = TouchControls.StickRadius * Screen.height / 1080f;
            InputSystem.QueueStateEvent(touch, new TouchState { touchId = 3, phase = UnityEngine.InputSystem.TouchPhase.Moved, position = start + new Vector2(drag, 0f) });
            InputSystem.Update();
            yield return null;
            Assert.Greater(p.Move.x, 0.9f, "dragging the stick right moves right");
            Vector3 aim;
            Assert.IsTrue(p.TryGetAim(Vector3.zero, out aim), "touch aims where the stick points");
            InputSystem.QueueStateEvent(touch, new TouchState { touchId = 3, phase = UnityEngine.InputSystem.TouchPhase.Ended, position = start });
            InputSystem.Update();
            yield return null;
            Assert.AreEqual(Vector2.zero, p.Move);
            Object.Destroy(GameManager.Instance.gameObject);
            yield return null;
        }
    }
}
