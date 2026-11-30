using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace ClosingCrew
{
    /// <summary>A player action that can be bound to keys, gamepad buttons or on-screen touch buttons.</summary>
    public enum ControlAction
    {
        MoveUp, MoveDown, MoveLeft, MoveRight,
        Attack, Dodge, Interact, Sprint,
        Item1, Item2, Item3,
        SwitchWeapon,   // keyboard: Q cycles weapons (and browses the service-desk shop); gamepad: D-pad down browses the shop
        WeaponNext, WeaponPrev, // gamepad shoulder buttons
        Pause,
    }

    /// <summary>The three control schemes the CONTROLS screen edits.</summary>
    public enum ControlScheme { KeyboardMouse, Gamepad, Touch }

    /// <summary>
    /// Player-editable control bindings (Options > CONTROLS), saved in PlayerPrefs. Keyboard + mouse and gamepad actions
    /// hold two Input System control paths each (for example "&lt;Keyboard&gt;/w" and "&lt;Keyboard&gt;/upArrow");
    /// the touch scheme assigns an action to each on-screen button. The defaults are the game's original controls.
    /// <see cref="PlayerInputSource"/> reads every action through here.
    /// </summary>
    public static class ControlBindings
    {
        public const int Slots = 2;
        const string PrefsKey = "cc.controls.v1";

        public static readonly int ActionCount = System.Enum.GetValues(typeof(ControlAction)).Length;

        /// <summary>The actions each scheme's CONTROLS tab lists, in order. Gamepad movement and aim stay on the sticks.</summary>
        public static readonly ControlAction[] KeyboardActions =
        {
            ControlAction.MoveUp, ControlAction.MoveDown, ControlAction.MoveLeft, ControlAction.MoveRight,
            ControlAction.Attack, ControlAction.Dodge, ControlAction.Interact, ControlAction.Sprint,
            ControlAction.Item1, ControlAction.Item2, ControlAction.Item3, ControlAction.SwitchWeapon, ControlAction.Pause,
        };
        public static readonly ControlAction[] GamepadActions =
        {
            ControlAction.Attack, ControlAction.Dodge, ControlAction.Interact, ControlAction.Sprint,
            ControlAction.Item1, ControlAction.Item2, ControlAction.Item3, ControlAction.SwitchWeapon,
            ControlAction.WeaponNext, ControlAction.WeaponPrev, ControlAction.Pause,
        };
        /// <summary>Actions an on-screen touch button can perform (movement is the stick, pause the corner button).</summary>
        public static readonly ControlAction[] TouchActions =
        {
            ControlAction.Attack, ControlAction.Dodge, ControlAction.Interact, ControlAction.Sprint,
            ControlAction.Item1, ControlAction.Item2, ControlAction.Item3, ControlAction.SwitchWeapon,
        };

        /// <summary>On-screen touch buttons (fixed places in the layout; what each does is the player's choice).</summary>
        public const int TouchButtons = 8;

        static string[,] keyboard, gamepad;
        static ControlAction[] touch;
        static bool touchStickOnRight;
        static int touchButtonSize = 1; // 0 small, 1 medium, 2 large
        static bool loaded;

        /// <summary>Bumped on every change, so cached control lookups know to refresh.</summary>
        public static int Version { get; private set; }

        /// <summary>True while the CONTROLS screen waits for a key or button to bind (menus ignore Esc meanwhile).</summary>
        public static bool Listening { get; set; }

        public static string DefaultPath(ControlScheme scheme, ControlAction a, int slot)
        {
            if (scheme == ControlScheme.KeyboardMouse)
            {
                switch (a)
                {
                    case ControlAction.MoveUp: return slot == 0 ? "<Keyboard>/w" : "<Keyboard>/upArrow";
                    case ControlAction.MoveDown: return slot == 0 ? "<Keyboard>/s" : "<Keyboard>/downArrow";
                    case ControlAction.MoveLeft: return slot == 0 ? "<Keyboard>/a" : "<Keyboard>/leftArrow";
                    case ControlAction.MoveRight: return slot == 0 ? "<Keyboard>/d" : "<Keyboard>/rightArrow";
                    case ControlAction.Attack: return slot == 0 ? "<Mouse>/leftButton" : "<Keyboard>/j";
                    case ControlAction.Dodge: return slot == 0 ? "<Keyboard>/space" : "";
                    case ControlAction.Interact: return slot == 0 ? "<Keyboard>/e" : "";
                    case ControlAction.Sprint: return slot == 0 ? "<Keyboard>/leftShift" : "";
                    case ControlAction.Item1: return slot == 0 ? "<Keyboard>/1" : "";
                    case ControlAction.Item2: return slot == 0 ? "<Keyboard>/2" : "";
                    case ControlAction.Item3: return slot == 0 ? "<Keyboard>/3" : "";
                    case ControlAction.SwitchWeapon: return slot == 0 ? "<Keyboard>/q" : "";
                    case ControlAction.Pause: return slot == 0 ? "<Keyboard>/escape" : "";
                }
                return "";
            }
            if (scheme == ControlScheme.Gamepad)
            {
                switch (a)
                {
                    case ControlAction.Attack: return slot == 0 ? "<Gamepad>/buttonWest" : "<Gamepad>/rightTrigger";
                    case ControlAction.Dodge: return slot == 0 ? "<Gamepad>/buttonSouth" : "";
                    case ControlAction.Interact: return slot == 0 ? "<Gamepad>/buttonNorth" : "";
                    case ControlAction.Sprint: return slot == 0 ? "<Gamepad>/leftStickPress" : "";
                    case ControlAction.Item1: return slot == 0 ? "<Gamepad>/dpad/left" : "";
                    case ControlAction.Item2: return slot == 0 ? "<Gamepad>/dpad/up" : "";
                    case ControlAction.Item3: return slot == 0 ? "<Gamepad>/dpad/right" : "";
                    case ControlAction.SwitchWeapon: return slot == 0 ? "<Gamepad>/dpad/down" : "";
                    case ControlAction.WeaponNext: return slot == 0 ? "<Gamepad>/rightShoulder" : "";
                    case ControlAction.WeaponPrev: return slot == 0 ? "<Gamepad>/leftShoulder" : "";
                    case ControlAction.Pause: return slot == 0 ? "<Gamepad>/start" : "";
                }
            }
            return "";
        }

        /// <summary>The default touch layout: the stick on the left, Attack as the big button by the right thumb.</summary>
        public static ControlAction DefaultTouch(int button)
        {
            ControlAction[] d = { ControlAction.Attack, ControlAction.Dodge, ControlAction.Interact, ControlAction.Sprint,
                                  ControlAction.Item1, ControlAction.Item2, ControlAction.Item3, ControlAction.SwitchWeapon };
            return d[Mathf.Clamp(button, 0, d.Length - 1)];
        }

        static void EnsureLoaded()
        {
            if (loaded) return;
            loaded = true;
            keyboard = new string[ActionCount, Slots];
            gamepad = new string[ActionCount, Slots];
            touch = new ControlAction[TouchButtons];
            ResetAllInMemory();
            string json = null;
            try { json = PlayerPrefs.GetString(PrefsKey, null); } catch { }
            if (string.IsNullOrEmpty(json)) return;
            Saved s = null;
            try { s = JsonUtility.FromJson<Saved>(json); } catch { }
            if (s == null) return;
            Apply(s.keyboard, keyboard);
            Apply(s.gamepad, gamepad);
            if (s.touch != null)
                for (int i = 0; i < TouchButtons && i < s.touch.Length; i++)
                    if (s.touch[i] >= 0 && s.touch[i] < ActionCount) touch[i] = (ControlAction)s.touch[i];
            touchStickOnRight = s.stickOnRight;
            touchButtonSize = Mathf.Clamp(s.buttonSize, 0, 2);
        }

        static void Apply(string[] saved, string[,] into)
        {
            if (saved == null) return;
            for (int i = 0; i < saved.Length / 2; i++)
            {
                int a = ActionIndex(saved[i * 2]);
                if (a < 0) continue;
                string[] paths = (saved[i * 2 + 1] ?? "").Split('|');
                for (int s = 0; s < Slots; s++) into[a, s] = s < paths.Length ? paths[s] : "";
            }
        }

        static int ActionIndex(string name)
        {
            for (int a = 0; a < ActionCount; a++) if (((ControlAction)a).ToString() == name) return a;
            return -1;
        }

        static void ResetAllInMemory()
        {
            for (int a = 0; a < ActionCount; a++)
                for (int s = 0; s < Slots; s++)
                {
                    keyboard[a, s] = DefaultPath(ControlScheme.KeyboardMouse, (ControlAction)a, s);
                    gamepad[a, s] = DefaultPath(ControlScheme.Gamepad, (ControlAction)a, s);
                }
            for (int i = 0; i < TouchButtons; i++) touch[i] = DefaultTouch(i);
            touchStickOnRight = false;
            touchButtonSize = 1;
        }

        [System.Serializable]
        class Saved
        {
            public string[] keyboard, gamepad; // pairs: action name, "path0|path1"
            public int[] touch;
            public bool stickOnRight;
            public int buttonSize = 1;
        }

        /// <summary>Tests: keep rebinds in memory only, so a test run never overwrites the player's saved controls.</summary>
        public static bool SaveDisabled;

        public static void Save()
        {
            EnsureLoaded();
            if (SaveDisabled) return;
            Saved s = new Saved { keyboard = Flatten(keyboard), gamepad = Flatten(gamepad), touch = new int[TouchButtons], stickOnRight = touchStickOnRight, buttonSize = touchButtonSize };
            for (int i = 0; i < TouchButtons; i++) s.touch[i] = (int)touch[i];
            try { PlayerPrefs.SetString(PrefsKey, JsonUtility.ToJson(s)); PlayerPrefs.Save(); } catch { }
        }

        static string[] Flatten(string[,] b)
        {
            string[] o = new string[ActionCount * 2];
            for (int a = 0; a < ActionCount; a++) { o[a * 2] = ((ControlAction)a).ToString(); o[a * 2 + 1] = b[a, 0] + "|" + b[a, 1]; }
            return o;
        }

        // ------------------------------------------------------------------ queries and edits

        public static string Path(ControlScheme scheme, ControlAction a, int slot)
        {
            EnsureLoaded();
            if (slot < 0 || slot >= Slots) return "";
            return scheme == ControlScheme.Gamepad ? gamepad[(int)a, slot] ?? "" : scheme == ControlScheme.KeyboardMouse ? keyboard[(int)a, slot] ?? "" : "";
        }

        /// <summary>Binds a control path to an action's slot. A path already used by another action of the same scheme is
        /// taken off that action, so one key never does two things.</summary>
        public static void Bind(ControlScheme scheme, ControlAction a, int slot, string path)
        {
            EnsureLoaded();
            if (scheme == ControlScheme.Touch || slot < 0 || slot >= Slots) return;
            string[,] b = scheme == ControlScheme.Gamepad ? gamepad : keyboard;
            path = path ?? "";
            if (path.Length > 0)
                for (int o = 0; o < ActionCount; o++)
                    for (int s = 0; s < Slots; s++)
                        if ((o != (int)a || s != slot) && b[o, s] == path) b[o, s] = "";
            b[(int)a, slot] = path;
            Version++;
            Save();
        }

        public static ControlAction TouchButton(int button) { EnsureLoaded(); return touch[Mathf.Clamp(button, 0, TouchButtons - 1)]; }

        public static void SetTouchButton(int button, ControlAction a)
        {
            EnsureLoaded();
            if (button < 0 || button >= TouchButtons) return;
            touch[button] = a;
            Version++;
            Save();
        }

        public static bool TouchStickOnRight { get { EnsureLoaded(); return touchStickOnRight; } set { EnsureLoaded(); touchStickOnRight = value; Version++; Save(); } }
        /// <summary>On-screen button size: 0 small, 1 medium, 2 large.</summary>
        public static int TouchButtonSize { get { EnsureLoaded(); return touchButtonSize; } set { EnsureLoaded(); touchButtonSize = Mathf.Clamp(value, 0, 2); Version++; Save(); } }

        /// <summary>Puts one scheme back to the game's original controls.</summary>
        public static void ResetToDefaults(ControlScheme scheme)
        {
            EnsureLoaded();
            for (int a = 0; a < ActionCount; a++)
                for (int s = 0; s < Slots; s++)
                {
                    if (scheme == ControlScheme.KeyboardMouse) keyboard[a, s] = DefaultPath(scheme, (ControlAction)a, s);
                    if (scheme == ControlScheme.Gamepad) gamepad[a, s] = DefaultPath(scheme, (ControlAction)a, s);
                }
            if (scheme == ControlScheme.Touch)
            {
                for (int i = 0; i < TouchButtons; i++) touch[i] = DefaultTouch(i);
                touchStickOnRight = false;
                touchButtonSize = 1;
            }
            Version++;
            Save();
        }

        /// <summary>Tests only: forget saved bindings and go back to the defaults without touching PlayerPrefs.</summary>
        public static void ResetForTests()
        {
            loaded = true;
            keyboard = new string[ActionCount, Slots];
            gamepad = new string[ActionCount, Slots];
            touch = new ControlAction[TouchButtons];
            ResetAllInMemory();
            Version++;
        }

        // ------------------------------------------------------------------ display

        public static string ActionName(ControlAction a, ControlScheme scheme)
        {
            switch (a)
            {
                case ControlAction.MoveUp: return "Move up";
                case ControlAction.MoveDown: return "Move down";
                case ControlAction.MoveLeft: return "Move left";
                case ControlAction.MoveRight: return "Move right";
                case ControlAction.Attack: return "Attack";
                case ControlAction.Dodge: return "Dodge";
                case ControlAction.Interact: return "Pick up / equip / grab cart";
                case ControlAction.Sprint: return "Fast walk";
                case ControlAction.Item1: return "Use item 1";
                case ControlAction.Item2: return "Use item 2";
                case ControlAction.Item3: return "Use item 3";
                case ControlAction.SwitchWeapon: return scheme == ControlScheme.Gamepad ? "Browse shop" : "Switch weapon / browse shop";
                case ControlAction.WeaponNext: return "Next weapon";
                case ControlAction.WeaponPrev: return "Previous weapon";
                case ControlAction.Pause: return "Pause";
            }
            return a.ToString();
        }

        /// <summary>A short label for a touch button.</summary>
        public static string TouchLabel(ControlAction a)
        {
            switch (a)
            {
                case ControlAction.Attack: return "ATTACK";
                case ControlAction.Dodge: return "DODGE";
                case ControlAction.Interact: return "USE";
                case ControlAction.Sprint: return "RUN";
                case ControlAction.Item1: return "1";
                case ControlAction.Item2: return "2";
                case ControlAction.Item3: return "3";
                case ControlAction.SwitchWeapon: return "SWAP";
            }
            return a.ToString().ToUpperInvariant();
        }

        /// <summary>"W", "Left Button", "D-Pad Left"... for a binding, or "—" when unbound.</summary>
        public static string DisplayName(string path)
        {
            if (string.IsNullOrEmpty(path)) return "—";
            try
            {
                string s = InputControlPath.ToHumanReadableString(path, InputControlPath.HumanReadableStringOptions.OmitDevice);
                return string.IsNullOrEmpty(s) ? path : s;
            }
            catch { return path; }
        }

        // ------------------------------------------------------------------ resolving to live controls

        /// <summary>The live button for a path on <paramref name="device"/>'s scheme (keyboard / mouse paths find the current
        /// keyboard or mouse; gamepad paths the given pad). Null when unbound or the device is missing.</summary>
        public static ButtonControl Resolve(string path, InputDevice pad)
        {
            if (string.IsNullOrEmpty(path)) return null;
            InputDevice device;
            if (path.StartsWith("<Mouse>")) device = Mouse.current;
            else if (path.StartsWith("<Keyboard>")) device = Keyboard.current;
            else device = pad;
            if (device == null) return null;
            InputControl c = InputControlPath.TryFindControl(device, path);
            return c as ButtonControl;
        }

        /// <summary>A pressed key or button to bind while the CONTROLS screen listens, or null.</summary>
        public static string ListenFor(ControlScheme scheme, Gamepad pad = null)
        {
            if (scheme == ControlScheme.KeyboardMouse)
            {
                Keyboard k = Keyboard.current;
                if (k != null)
                    foreach (KeyControl key in k.allKeys)
                        if (key != null && key.wasPressedThisFrame) return "<Keyboard>/" + key.name;
                Mouse m = Mouse.current;
                if (m != null)
                {
                    if (m.leftButton.wasPressedThisFrame) return "<Mouse>/leftButton";
                    if (m.rightButton.wasPressedThisFrame) return "<Mouse>/rightButton";
                    if (m.middleButton.wasPressedThisFrame) return "<Mouse>/middleButton";
                    if (m.forwardButton.wasPressedThisFrame) return "<Mouse>/forwardButton";
                    if (m.backButton.wasPressedThisFrame) return "<Mouse>/backButton";
                }
                return null;
            }
            if (scheme == ControlScheme.Gamepad)
            {
                for (int i = 0; i < Gamepad.all.Count; i++)
                {
                    Gamepad g = Gamepad.all[i];
                    if (pad != null && g != pad) continue;
                    foreach (InputControl c in g.allControls)
                    {
                        ButtonControl b = c as ButtonControl;
                        if (b == null || !b.wasPressedThisFrame || b.synthetic) continue;
                        // Stick directions are the sticks' job (movement and aim): skip them.
                        if (b.parent is StickControl) continue;
                        return "<Gamepad>/" + RelativePath(b, g);
                    }
                }
            }
            return null;
        }

        static string RelativePath(InputControl c, InputDevice device)
        {
            // control.path is "/<DeviceName>/dpad/left"; strip the device part.
            string p = c.path;
            string prefix = device.path + "/";
            return p.StartsWith(prefix) ? p.Substring(prefix.Length) : c.name;
        }
    }

    /// <summary>
    /// Resolves one scheme's bindings to live buttons for one device, refreshing when bindings change or a device is
    /// swapped. Allocation-free on the hot path (a PlayerInputSource asks every frame).
    /// </summary>
    public class BindingCache
    {
        readonly ControlScheme scheme;
        readonly ButtonControl[,] controls = new ButtonControl[ControlBindings.ActionCount, ControlBindings.Slots];
        int version = -1;
        InputDevice padSeen, keyboardSeen, mouseSeen;

        public BindingCache(ControlScheme scheme) { this.scheme = scheme; }

        void Refresh(InputDevice pad)
        {
            if (version == ControlBindings.Version && pad == padSeen && Keyboard.current == keyboardSeen && Mouse.current == mouseSeen) return;
            version = ControlBindings.Version;
            padSeen = pad; keyboardSeen = Keyboard.current; mouseSeen = Mouse.current;
            for (int a = 0; a < ControlBindings.ActionCount; a++)
                for (int s = 0; s < ControlBindings.Slots; s++)
                    controls[a, s] = ControlBindings.Resolve(ControlBindings.Path(scheme, (ControlAction)a, s), pad);
        }

        public bool Held(ControlAction a, InputDevice pad = null)
        {
            Refresh(pad);
            for (int s = 0; s < ControlBindings.Slots; s++) { ButtonControl c = controls[(int)a, s]; if (c != null && c.isPressed) return true; }
            return false;
        }

        public bool Pressed(ControlAction a, InputDevice pad = null)
        {
            Refresh(pad);
            for (int s = 0; s < ControlBindings.Slots; s++) { ButtonControl c = controls[(int)a, s]; if (c != null && c.wasPressedThisFrame) return true; }
            return false;
        }
    }
}
