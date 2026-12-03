using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace ClosingCrew
{
    /// <summary>
    /// Click (or tap) a hired NPC crew member to open their order menu: WORK, ATTACK, FOLLOW, HOLD. The HUD draws it
    /// (<see cref="GameHUD"/>); this class does the hit tests from the Input System so the same click never also swings
    /// the weapon (<see cref="MouseCaptured"/>) or steers the touch stick (<see cref="ContainsScreen"/>).
    /// </summary>
    public static class StaffMenu
    {
        public static readonly StaffCommand[] Options = { StaffCommand.Work, StaffCommand.Attack, StaffCommand.Follow, StaffCommand.Hold };
        public const float Width = 230f, TitleHeight = 40f, RowHeight = 44f;

        /// <summary>The staff member whose menu is open (null: closed).</summary>
        public static CrewMember Open { get; private set; }
        /// <summary>The menu's top-left corner in the HUD's virtual 1080p pixels.</summary>
        public static Vector2 Position { get; private set; }

        static float hudScale = 1f;
        static bool captured;
        static int pollFrame = -1;

        public static Rect MenuRect { get { return new Rect(Position.x, Position.y, Width, TitleHeight + RowHeight * Options.Length + 8f); } }
        public static Rect OptionRect(int i) { return new Rect(Position.x + 8f, Position.y + TitleHeight + i * RowHeight, Width - 16f, RowHeight - 6f); }

        public static void Close() { Open = null; }

        /// <summary>Tests and the HUD: opens the menu for a staff member at a HUD position.</summary>
        public static void OpenFor(CrewMember staff, Vector2 hudPos, float scale)
        {
            hudScale = scale;
            Open = staff;
            Rect r = new Rect(hudPos.x + 12f, hudPos.y - 20f, Width, TitleHeight + RowHeight * Options.Length + 8f);
            float vw = Screen.width / Mathf.Max(0.01f, scale), vh = Screen.height / Mathf.Max(0.01f, scale);
            r.x = Mathf.Clamp(r.x, 8f, vw - r.width - 8f);
            r.y = Mathf.Clamp(r.y, 8f, vh - r.height - 8f);
            Position = r.position;
        }

        static Vector2 ToHud(Vector2 screen) { return new Vector2(screen.x / hudScale, (Screen.height - screen.y) / hudScale); }

        /// <summary>The staff member drawn under a screen point (Input System coordinates, origin bottom left), or null.</summary>
        public static CrewMember StaffAt(Vector2 screen)
        {
            GameManager gm = GameManager.Instance;
            CameraRig rig = CameraRig.Instance;
            Camera cam = rig != null ? rig.Cam : Camera.main;
            if (gm == null || cam == null || gm.State != GameState.Playing) return null;
            CrewMember best = null;
            float pick = 46f * Screen.height / 1080f, bestD = float.MaxValue;
            for (int i = 0; i < gm.Staff.Count; i++)
            {
                CrewMember s = gm.Staff[i];
                if (s == null || !s.IsAlive) continue;
                // The body's middle and head: a click anywhere on the standing figure picks it.
                for (int k = 0; k < 2; k++)
                {
                    Vector3 sp = cam.WorldToScreenPoint(s.transform.position + Vector3.up * (k == 0 ? 0.9f : 1.9f));
                    if (sp.z <= 0f) continue;
                    float d = Vector2.Distance(screen, new Vector2(sp.x, sp.y));
                    if (d < pick && d < bestD) { bestD = d; best = s; }
                }
            }
            return best;
        }

        static bool OnMenu(Vector2 screen) { return Open != null && MenuRect.Contains(ToHud(screen)); }

        /// <summary>True when a screen point is on a staff member or on the open menu (touch: don't steer with it).</summary>
        public static bool ContainsScreen(Vector2 screen) { return OnMenu(screen) || StaffAt(screen) != null; }

        /// <summary>True while the left mouse button is held after being pressed on a staff member or the menu.</summary>
        public static bool MouseCaptured
        {
            get
            {
                Mouse m = Mouse.current;
                if (m == null) return false;
                if (m.leftButton.wasPressedThisFrame) captured = ContainsScreen(m.position.ReadValue());
                else if (!m.leftButton.isPressed) captured = false;
                return captured;
            }
        }

        /// <summary>
        /// Once a frame from the HUD: a press on a staff member opens their menu, a press on an option gives the order,
        /// a press anywhere else closes it. Returns the order chosen this frame (or null).
        /// </summary>
        public static StaffCommand? Poll(float scale, out CrewMember who)
        {
            who = null;
            hudScale = scale;
            if (pollFrame == Time.frameCount) return null;
            pollFrame = Time.frameCount;
            if (Open != null && (!Open.IsAlive || GameManager.Instance == null || GameManager.Instance.State != GameState.Playing)) Open = null;

            Vector2 screen;
            if (!PressedThisFrame(out screen)) return null;
            if (OnMenu(screen))
            {
                Vector2 h = ToHud(screen);
                for (int i = 0; i < Options.Length; i++)
                    if (OptionRect(i).Contains(h))
                    {
                        who = Open;
                        Open = null;
                        return Options[i];
                    }
                return null; // the title: keep it open
            }
            CrewMember s = StaffAt(screen);
            if (s != null) OpenFor(s, ToHud(screen), scale);
            else Open = null;
            return null;
        }

        static bool PressedThisFrame(out Vector2 screen)
        {
            screen = Vector2.zero;
            Mouse m = Mouse.current;
            if (m != null && m.leftButton.wasPressedThisFrame) { screen = m.position.ReadValue(); return true; }
            Touchscreen ts = Touchscreen.current;
            if (ts != null)
                foreach (TouchControl t in ts.touches)
                    if (t.press.wasPressedThisFrame) { screen = t.position.ReadValue(); if (ContainsScreen(screen) || Open != null) return true; }
            return false;
        }

        public static string Label(StaffCommand c)
        {
            switch (c)
            {
                case StaffCommand.Attack: return "ATTACK";
                case StaffCommand.Follow: return "FOLLOW";
                case StaffCommand.Hold: return "HOLD";
                default: return "WORK";
            }
        }

        public static void ResetStatics() { Open = null; captured = false; pollFrame = -1; }
    }
}
