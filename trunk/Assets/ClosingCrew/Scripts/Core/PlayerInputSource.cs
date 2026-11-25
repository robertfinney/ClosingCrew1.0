using UnityEngine;
using UnityEngine.InputSystem;

namespace ClosingCrew
{
    /// <summary>
    /// Reads one local player's controls straight from Input System devices.
    /// Player 1 = keyboard + mouse. Players 2-4 = gamepads (press A/South or Start in the huddle to join).
    /// GDD controls: 8-axis movement (WASD), attack (left click), dodge (space), pickup/equip (E), use item (1-3).
    /// </summary>
    public class PlayerInputSource
    {
        public readonly bool keyboardMouse;
        public readonly Gamepad gamepad;
        /// <summary>A LAN player on another PC (host only). It has no local device, so it reads as idle here.</summary>
        public readonly bool remote;
        public readonly string remoteName;
        /// <summary>A LAN player's money, as their own PC sent it (shown in the huddle).</summary>
        public int remoteMoney;
        /// <summary>A LAN player who left during the work day (their slot is freed at the next huddle).</summary>
        public bool left;
        /// <summary>The LAN player's join request (look and money), host only.</summary>
        public JoinRequest remoteRequest;

        // A LAN player's latest controls (host only). Presses arrive as counters and are replayed one per frame.
        InputFrame remoteFrame;
        readonly byte[] consumed = new byte[InputFrame.Presses];
        readonly bool[] pressedNow = new bool[InputFrame.Presses];
        bool hasRemoteFrame;
        int evalFrame = -1;

        PlayerInputSource(bool km, Gamepad pad, bool isRemote = false, string name = null)
        {
            keyboardMouse = km;
            gamepad = pad;
            remote = isRemote;
            remoteName = name;
        }

        public static PlayerInputSource KeyboardMouse() { return new PlayerInputSource(true, null); }
        public static PlayerInputSource ForGamepad(Gamepad pad) { return new PlayerInputSource(false, pad); }
        public static PlayerInputSource Remote(string name, int money) { return new PlayerInputSource(false, null, true, name) { remoteMoney = money }; }

        /// <summary>Host: the newest controls a LAN player sent.</summary>
        public void ApplyRemote(InputFrame f)
        {
            if (f.counters == null || f.counters.Length < InputFrame.Presses) return;
            if (!hasRemoteFrame) System.Array.Copy(f.counters, consumed, InputFrame.Presses); // presses made before joining don't count
            hasRemoteFrame = true;
            remoteFrame = f;
        }

        /// <summary>Host: forget a LAN player's held controls (they left or their menu is open).</summary>
        public void ClearRemote()
        {
            remoteFrame.move = Vector2.zero;
            remoteFrame.attackHeld = remoteFrame.item0Held = remoteFrame.item1Held = remoteFrame.item2Held = remoteFrame.sprintHeld = false;
            remoteFrame.hasAim = remoteFrame.hasAimPoint = false;
        }

        bool RemotePressed(int button)
        {
            if (evalFrame != Time.frameCount)
            {
                evalFrame = Time.frameCount;
                for (int i = 0; i < InputFrame.Presses; i++)
                {
                    pressedNow[i] = hasRemoteFrame && remoteFrame.counters[i] != consumed[i];
                    if (pressedNow[i]) consumed[i]++;
                }
            }
            return pressedNow[button];
        }

        /// <summary>
        /// Client: this frame's controls as an <see cref="InputFrame"/> for the host. Presses bump the counters.
        /// Aim is worked out here, against this PC's camera and the player's crew member at <paramref name="origin"/>.
        /// </summary>
        public InputFrame Sample(Vector3 origin, byte[] counters, bool idle)
        {
            InputFrame f = new InputFrame { counters = counters, keyboardMouse = keyboardMouse };
            if (idle) return f;
            f.move = Move;
            f.attackHeld = AttackHeld;
            f.sprintHeld = SprintHeld;
            f.item0Held = ItemHeld(0); f.item1Held = ItemHeld(1); f.item2Held = ItemHeld(2);
            f.hasAim = TryGetAim(origin, out f.aimDir);
            f.hasAimPoint = TryGetAimPoint(origin, out f.aimPoint);
            if (DodgePressed) counters[InputFrame.Dodge]++;
            if (InteractPressed) counters[InputFrame.Interact]++;
            if (ShopCyclePressed) counters[InputFrame.ShopCycle]++;
            for (int i = 0; i < 3; i++) if (ItemPressed(i)) counters[InputFrame.Item0 + i]++;
            int scroll = WeaponScroll;
            if (scroll > 0) counters[InputFrame.ScrollUp]++;
            if (scroll < 0) counters[InputFrame.ScrollDown]++;
            return f;
        }

        public string Description { get { return remote ? RemoteKind + " - " + remoteName : keyboardMouse ? "Keyboard + Mouse" : "Gamepad"; } }

        /// <summary>How a remote player is connected, for the huddle list.</summary>
        static string RemoteKind { get { NetSession ns = NetSession.Instance; return ns != null && ns.IsOnline ? "Online" : "LAN"; } }

        Gamepad Pad { get { return gamepad != null && gamepad.added ? gamepad : null; } }

        public Vector2 Move
        {
            get
            {
                if (remote) return remoteFrame.move;
                if (keyboardMouse)
                {
                    Keyboard k = Keyboard.current;
                    if (k == null) return Vector2.zero;
                    float x = 0f, y = 0f;
                    if (k.dKey.isPressed || k.rightArrowKey.isPressed) x += 1f;
                    if (k.aKey.isPressed || k.leftArrowKey.isPressed) x -= 1f;
                    if (k.wKey.isPressed || k.upArrowKey.isPressed) y += 1f;
                    if (k.sKey.isPressed || k.downArrowKey.isPressed) y -= 1f;
                    return Vector2.ClampMagnitude(new Vector2(x, y), 1f);
                }
                Gamepad p = Pad;
                if (p == null) return Vector2.zero;
                Vector2 v = p.leftStick.ReadValue();
                return v.sqrMagnitude < 0.04f ? Vector2.zero : Vector2.ClampMagnitude(v, 1f);
            }
        }

        public bool AttackHeld
        {
            get
            {
                if (remote) return remoteFrame.attackHeld;
                if (keyboardMouse)
                {
                    Mouse m = Mouse.current;
                    Keyboard k = Keyboard.current;
                    return (m != null && m.leftButton.isPressed) || (k != null && k.jKey.isPressed);
                }
                Gamepad p = Pad;
                return p != null && (p.buttonWest.isPressed || p.rightTrigger.ReadValue() > 0.5f);
            }
        }

        /// <summary>Fast walk: held Left Shift, or the left stick clicked in on a gamepad.</summary>
        public bool SprintHeld
        {
            get
            {
                if (remote) return remoteFrame.sprintHeld;
                if (keyboardMouse) { Keyboard k = Keyboard.current; return k != null && k.leftShiftKey.isPressed; }
                Gamepad p = Pad;
                return p != null && p.leftStickButton.isPressed;
            }
        }

        public bool DodgePressed
        {
            get
            {
                if (remote) return RemotePressed(InputFrame.Dodge);
                if (keyboardMouse) { Keyboard k = Keyboard.current; return k != null && k.spaceKey.wasPressedThisFrame; }
                Gamepad p = Pad;
                return p != null && p.buttonSouth.wasPressedThisFrame;
            }
        }

        public bool InteractPressed
        {
            get
            {
                if (remote) return RemotePressed(InputFrame.Interact);
                if (keyboardMouse) { Keyboard k = Keyboard.current; return k != null && k.eKey.wasPressedThisFrame; }
                Gamepad p = Pad;
                return p != null && p.buttonNorth.wasPressedThisFrame;
            }
        }

        public bool ShopCyclePressed
        {
            get
            {
                if (remote) return RemotePressed(InputFrame.ShopCycle);
                if (keyboardMouse) { Keyboard k = Keyboard.current; return k != null && k.qKey.wasPressedThisFrame; }
                Gamepad p = Pad;
                return p != null && p.dpad.down.wasPressedThisFrame;
            }
        }

        public bool ItemPressed(int index)
        {
            if (remote) return index >= 0 && index < 3 && RemotePressed(InputFrame.Item0 + index);
            if (keyboardMouse)
            {
                Keyboard k = Keyboard.current;
                if (k == null) return false;
                if (index == 0) return k.digit1Key.wasPressedThisFrame;
                if (index == 1) return k.digit2Key.wasPressedThisFrame;
                if (index == 2) return k.digit3Key.wasPressedThisFrame;
                return false;
            }
            Gamepad p = Pad;
            if (p == null) return false;
            if (index == 0) return p.dpad.left.wasPressedThisFrame;
            if (index == 1) return p.dpad.up.wasPressedThisFrame;
            if (index == 2) return p.dpad.right.wasPressedThisFrame;
            return false;
        }

        /// <summary>True while item key 1-3 (or its d-pad direction) is held down.</summary>
        public bool ItemHeld(int index)
        {
            if (remote) return remoteFrame.ItemHeld(index);
            if (keyboardMouse)
            {
                Keyboard k = Keyboard.current;
                if (k == null) return false;
                if (index == 0) return k.digit1Key.isPressed;
                if (index == 1) return k.digit2Key.isPressed;
                if (index == 2) return k.digit3Key.isPressed;
                return false;
            }
            Gamepad p = Pad;
            if (p == null) return false;
            if (index == 0) return p.dpad.left.isPressed;
            if (index == 1) return p.dpad.up.isPressed;
            if (index == 2) return p.dpad.right.isPressed;
            return false;
        }

        /// <summary>The mouse cursor's point on the ground. Gamepads have no aim point (false).</summary>
        public bool TryGetAimPoint(Vector3 origin, out Vector3 point)
        {
            point = Vector3.zero;
            if (remote) { point = remoteFrame.aimPoint; return remoteFrame.hasAimPoint; }
            if (!keyboardMouse) return false;
            Mouse m = Mouse.current;
            Camera cam = CameraRig.Instance != null ? CameraRig.Instance.Cam : Camera.main;
            if (m == null || cam == null) return false;
            Ray ray = cam.ScreenPointToRay(m.position.ReadValue());
            Plane ground = new Plane(Vector3.up, new Vector3(0f, origin.y, 0f));
            float enter;
            if (!ground.Raycast(ray, out enter)) return false;
            point = ray.GetPoint(enter);
            return true;
        }

        /// <summary>-1, 0 or +1: scroll through the weapon list.</summary>
        public bool IsKeyboardMouse { get { return remote ? remoteFrame.keyboardMouse : keyboardMouse; } }

        public int WeaponScroll
        {
            get
            {
                if (remote) return RemotePressed(InputFrame.ScrollUp) ? 1 : RemotePressed(InputFrame.ScrollDown) ? -1 : 0;
                // Keyboard + mouse: the wheel zooms the camera (CameraRig) and Q cycles weapons (CrewMember).
                if (keyboardMouse) return 0;
                Gamepad p = Pad;
                if (p == null) return 0;
                if (p.rightShoulder.wasPressedThisFrame) return 1;
                if (p.leftShoulder.wasPressedThisFrame) return -1;
                return 0;
            }
        }

        public bool PausePressed
        {
            get
            {
                if (remote) return false; // a LAN player's menu is on their own PC
                if (keyboardMouse) { Keyboard k = Keyboard.current; return k != null && k.escapeKey.wasPressedThisFrame; }
                Gamepad p = Pad;
                return p != null && p.startButton.wasPressedThisFrame;
            }
        }

        /// <summary>World-space aim direction on the ground plane. Returns false if no aim input.</summary>
        public bool TryGetAim(Vector3 origin, out Vector3 dir)
        {
            dir = Vector3.zero;
            if (remote) { dir = remoteFrame.aimDir; return remoteFrame.hasAim && dir.sqrMagnitude > 0.0001f; }
            if (keyboardMouse)
            {
                Mouse m = Mouse.current;
                Camera cam = CameraRig.Instance != null ? CameraRig.Instance.Cam : Camera.main;
                if (m == null || cam == null) return false;
                Ray ray = cam.ScreenPointToRay(m.position.ReadValue());
                Plane ground = new Plane(Vector3.up, new Vector3(0f, origin.y + 1f, 0f));
                float enter;
                if (!ground.Raycast(ray, out enter)) return false;
                Vector3 d = ray.GetPoint(enter) - origin;
                d.y = 0f;
                if (d.sqrMagnitude < 0.01f) return false;
                dir = d.normalized;
                return true;
            }
            Gamepad p = Pad;
            if (p == null) return false;
            Vector2 s = p.rightStick.ReadValue();
            if (s.sqrMagnitude < 0.1f) return false;
            dir = CameraRig.ToWorld(s).normalized;
            return true;
        }

        public bool IsConnected { get { return keyboardMouse ? Keyboard.current != null : Pad != null; } }
    }
}
