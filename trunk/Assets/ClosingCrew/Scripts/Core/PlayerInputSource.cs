using UnityEngine;
using UnityEngine.InputSystem;

namespace ClosingCrew
{
    /// <summary>
    /// Reads one local player's controls straight from Input System devices.
    /// Player 1 = keyboard + mouse. Players 2-4 = gamepads (press A/South or Start in the huddle to join).
    /// GDD controls: 8-axis movement (WASD), attack (left click), dodge (space), pickup/equip (E), use item (1-3).
    /// Every key and button goes through <see cref="ControlBindings"/> (Options > CONTROLS), so players can rebind them.
    /// On phones and tablets player 1 plays with the on-screen <see cref="TouchControls"/> instead (<see cref="Touch"/>).
    /// </summary>
    public class PlayerInputSource
    {
        public readonly bool keyboardMouse;
        public readonly Gamepad gamepad;
        /// <summary>Played with the on-screen touch controls (phones and tablets).</summary>
        public readonly bool touch;
        readonly BindingCache kmBindings = new BindingCache(ControlScheme.KeyboardMouse);
        readonly BindingCache padBindings = new BindingCache(ControlScheme.Gamepad);
        /// <summary>A hired NPC crew member: its controls come from its <see cref="StaffBrain"/>.</summary>
        public readonly StaffBrain bot;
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
        byte consumedCart;            // host: the last u-boat cart action applied for this LAN player
        byte sentCartSeq, sentCartIndex, sentCartAction, sentCartArg; // client: the latest cart action
        byte consumedStaff;           // host: the last staff order applied for this LAN player
        byte sentStaffSeq, sentStaffSlot, sentStaffCommand; // client: the latest staff order
        byte consumedSwap;            // host: the last hotbar swap applied for this LAN player
        byte sentSwapSeq, sentSwapPair; // client: the latest hotbar swap, repeated in every frame until the next one

        PlayerInputSource(bool km, Gamepad pad, bool isRemote = false, string name = null, bool isTouch = false, StaffBrain brain = null)
        {
            bot = brain;
            keyboardMouse = km;
            touch = isTouch;
            gamepad = pad;
            remote = isRemote;
            remoteName = name;
        }

        public static PlayerInputSource KeyboardMouse() { return new PlayerInputSource(true, null); }
        public static PlayerInputSource ForGamepad(Gamepad pad) { return new PlayerInputSource(false, pad); }
        public static PlayerInputSource Touch() { return new PlayerInputSource(false, null, false, null, true); }
        /// <summary>This PC's or phone's first player: touch on mobile, keyboard + mouse elsewhere.</summary>
        public static PlayerInputSource LocalPrimary() { return TouchControls.Active ? Touch() : KeyboardMouse(); }

        static TouchControls Tc { get { return TouchControls.Instance != null ? TouchControls.Instance : TouchControls.Ensure(); } }
        /// <summary>The controls of a hired NPC crew member, driven by its brain.</summary>
        public static PlayerInputSource Bot(StaffBrain brain) { return new PlayerInputSource(false, null, false, null, false, brain); }
        public static PlayerInputSource Remote(string name, int money) { return new PlayerInputSource(false, null, true, name) { remoteMoney = money }; }

        /// <summary>Host: the newest controls a LAN player sent.</summary>
        public void ApplyRemote(InputFrame f)
        {
            if (f.counters == null || f.counters.Length < InputFrame.Presses) return;
            if (!hasRemoteFrame)
            {
                System.Array.Copy(f.counters, consumed, InputFrame.Presses); // presses made before joining don't count
                consumedSwap = f.swapSeq;
                consumedStaff = f.staffSeq;
                consumedCart = f.cartSeq;
            }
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

        /// <summary>Client: a hotbar drag swapped item slots a and b; the host applies it from the next frame sent.</summary>
        public void RequestSwap(int a, int b)
        {
            if (a < 0 || a > 2 || b < 0 || b > 2 || a == b) return;
            sentSwapSeq++;
            sentSwapPair = (byte)(a * 3 + b);
        }

        /// <summary>Host: true once for each hotbar swap a LAN player made (local players swap directly).</summary>
        public bool TakeSwap(out int a, out int b)
        {
            a = b = -1;
            if (!remote || !hasRemoteFrame || remoteFrame.swapSeq == consumedSwap) return false;
            consumedSwap = remoteFrame.swapSeq;
            a = remoteFrame.swapPair / 3;
            b = remoteFrame.swapPair % 3;
            return true;
        }

        /// <summary>Client: a u-boat cart action from the HUD panel; the host applies it from the next frame sent.</summary>
        public void RequestCartAction(int cartIndex, CartAction action, int arg)
        {
            sentCartSeq++;
            sentCartIndex = (byte)Mathf.Clamp(cartIndex, 0, 255);
            sentCartAction = (byte)action;
            sentCartArg = (byte)Mathf.Clamp(arg, 0, 255);
        }

        /// <summary>Host: true once for each cart action a LAN player made.</summary>
        public bool TakeCartAction(out int cartIndex, out CartAction action, out int arg)
        {
            cartIndex = arg = -1;
            action = CartAction.None;
            if (!remote || !hasRemoteFrame || remoteFrame.cartSeq == consumedCart) return false;
            consumedCart = remoteFrame.cartSeq;
            cartIndex = remoteFrame.cartIndex;
            action = (CartAction)remoteFrame.cartAction;
            arg = remoteFrame.cartArg;
            return true;
        }

        /// <summary>Client: an order for a staff member from the HUD menu; the host applies it from the next frame sent.</summary>
        public void RequestStaffCommand(int staffSlot, StaffCommand cmd)
        {
            sentStaffSeq++;
            sentStaffSlot = (byte)Mathf.Clamp(staffSlot, 0, 255);
            sentStaffCommand = (byte)cmd;
        }

        /// <summary>Host: true once for each staff order a LAN player gave.</summary>
        public bool TakeStaffCommand(out int staffSlot, out StaffCommand cmd)
        {
            staffSlot = -1;
            cmd = StaffCommand.Work;
            if (!remote || !hasRemoteFrame || remoteFrame.staffSeq == consumedStaff) return false;
            consumedStaff = remoteFrame.staffSeq;
            staffSlot = remoteFrame.staffSlot;
            cmd = (StaffCommand)Mathf.Clamp(remoteFrame.staffCommand, 0, 3);
            return true;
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
            InputFrame f = new InputFrame { counters = counters, keyboardMouse = keyboardMouse || touch, swapSeq = sentSwapSeq, swapPair = sentSwapPair,
                                            staffSeq = sentStaffSeq, staffSlot = sentStaffSlot, staffCommand = sentStaffCommand,
                                            cartSeq = sentCartSeq, cartIndex = sentCartIndex, cartAction = sentCartAction, cartArg = sentCartArg };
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

        public string Description { get { return bot != null ? "Staff" : remote ? RemoteKind + " - " + remoteName : touch ? "Touch" : keyboardMouse ? "Keyboard + Mouse" : "Gamepad"; } }

        /// <summary>How a remote player is connected, for the huddle list.</summary>
        static string RemoteKind { get { NetSession ns = NetSession.Instance; return ns != null && ns.IsOnline ? "Online" : "LAN"; } }

        Gamepad Pad { get { return gamepad != null && gamepad.added ? gamepad : null; } }

        public Vector2 Move
        {
            get
            {
                if (remote) return remoteFrame.move;
                if (bot != null) return bot.Move;
                if (touch) return Tc.Move;
                if (keyboardMouse)
                {
                    float x = 0f, y = 0f;
                    if (kmBindings.Held(ControlAction.MoveRight)) x += 1f;
                    if (kmBindings.Held(ControlAction.MoveLeft)) x -= 1f;
                    if (kmBindings.Held(ControlAction.MoveUp)) y += 1f;
                    if (kmBindings.Held(ControlAction.MoveDown)) y -= 1f;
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
                if (bot != null) return bot.AttackHeld;
                if (keyboardMouse && (HotbarZone.MouseCaptured || StaffMenu.MouseCaptured)) return false; // a click on the hotbar drags, on staff opens their menu
                return Held(ControlAction.Attack);
            }
        }

        /// <summary>Fast walk: held Left Shift, or the left stick clicked in on a gamepad.</summary>
        public bool SprintHeld
        {
            get
            {
                if (remote) return remoteFrame.sprintHeld;
                if (bot != null) return bot.SprintHeld;
                return Held(ControlAction.Sprint);
            }
        }

        public bool DodgePressed
        {
            get
            {
                if (remote) return RemotePressed(InputFrame.Dodge);
                return Pressed(ControlAction.Dodge);
            }
        }

        public bool InteractPressed
        {
            get
            {
                if (remote) return RemotePressed(InputFrame.Interact);
                if (bot != null) return bot.InteractPressed;
                return Pressed(ControlAction.Interact);
            }
        }

        public bool ShopCyclePressed
        {
            get
            {
                if (remote) return RemotePressed(InputFrame.ShopCycle);
                return Pressed(ControlAction.SwitchWeapon);
            }
        }

        public bool ItemPressed(int index)
        {
            if (remote) return index >= 0 && index < 3 && RemotePressed(InputFrame.Item0 + index);
            if (bot != null) return bot.ItemPressed(index);
            return index >= 0 && index < 3 && Pressed(ControlAction.Item1 + index);
        }

        /// <summary>True while item key 1-3 (or its d-pad direction) is held down.</summary>
        public bool ItemHeld(int index)
        {
            if (remote) return remoteFrame.ItemHeld(index);
            return index >= 0 && index < 3 && Held(ControlAction.Item1 + index);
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

        public bool IsKeyboardMouse { get { return remote ? remoteFrame.keyboardMouse : keyboardMouse; } }

        /// <summary>One button both switches weapons and browses the shop (keyboard Q, the touch SWAP button); a
        /// gamepad uses its shoulder buttons for weapons instead.</summary>
        public bool CyclesWithOneButton { get { return remote ? remoteFrame.keyboardMouse : keyboardMouse || touch; } }

        /// <summary>-1, 0 or +1: scroll through the weapon list.</summary>

        public int WeaponScroll
        {
            get
            {
                if (remote) return RemotePressed(InputFrame.ScrollUp) ? 1 : RemotePressed(InputFrame.ScrollDown) ? -1 : 0;
                if (bot != null) return bot.WeaponScroll;
                // Keyboard + mouse and touch: one button (Q / SWAP) cycles weapons (CrewMember); the wheel zooms the camera.
                if (keyboardMouse || touch) return 0;
                Gamepad p = Pad;
                if (p == null) return 0;
                if (padBindings.Pressed(ControlAction.WeaponNext, p)) return 1;
                if (padBindings.Pressed(ControlAction.WeaponPrev, p)) return -1;
                return 0;
            }
        }

        public bool PausePressed
        {
            get
            {
                if (remote) return false; // a LAN player's menu is on their own PC
                if (touch) return Tc.PausePressed;
                return Pressed(ControlAction.Pause);
            }
        }

        /// <summary>World-space aim direction on the ground plane. Returns false if no aim input.</summary>
        public bool TryGetAim(Vector3 origin, out Vector3 dir)
        {
            dir = Vector3.zero;
            if (remote) { dir = remoteFrame.aimDir; return remoteFrame.hasAim && dir.sqrMagnitude > 0.0001f; }
            if (bot != null) return bot.TryGetAim(out dir);
            if (touch)
            {
                // Touch aims where the stick points; with the stick at rest the crew member keeps facing as it was.
                Vector2 mv = Tc.Move;
                if (mv.sqrMagnitude < 0.01f) return false;
                dir = CameraRig.ToWorld(mv).normalized;
                return true;
            }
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

        public bool IsConnected { get { return touch || (keyboardMouse ? Keyboard.current != null : Pad != null); } }

        /// <summary>A bound action held on this player's scheme (keyboard + mouse, its gamepad, or touch).</summary>
        bool Held(ControlAction a)
        {
            if (touch) return Tc.Held(a);
            if (keyboardMouse) return kmBindings.Held(a);
            Gamepad p = Pad;
            return p != null && padBindings.Held(a, p);
        }

        /// <summary>A bound action pressed this frame on this player's scheme.</summary>
        bool Pressed(ControlAction a)
        {
            if (touch) return Tc.Pressed(a);
            if (keyboardMouse) return kmBindings.Pressed(a);
            Gamepad p = Pad;
            return p != null && padBindings.Pressed(a, p);
        }
    }
}
