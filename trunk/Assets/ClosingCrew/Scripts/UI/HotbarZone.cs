using UnityEngine;
using UnityEngine.InputSystem;

namespace ClosingCrew
{
    /// <summary>
    /// Where the HUD's hotbar is on the screen this frame, so a click or touch that lands on it drags item slots
    /// instead of swinging the weapon or steering the touch stick.
    /// </summary>
    public static class HotbarZone
    {
        static Rect screenRect; // screen pixels, y down (GUI space before scaling)
        static int setFrame = -10;
        static bool captured;

        /// <summary>The HUD drew the hotbar panel at <paramref name="gui"/> (virtual 1080p pixels, scaled by <paramref name="scale"/>).</summary>
        public static void Set(Rect gui, float scale)
        {
            screenRect = new Rect(gui.x * scale, gui.y * scale, gui.width * scale, gui.height * scale);
            setFrame = Time.frameCount;
        }

        static bool Shown { get { return Time.frameCount - setFrame <= 1; } }

        /// <summary>True when an Input System screen position (origin bottom left) is on the hotbar.</summary>
        public static bool ContainsScreen(Vector2 screen)
        {
            return Shown && screenRect.Contains(new Vector2(screen.x, Screen.height - screen.y));
        }

        /// <summary>True while the left mouse button is held after being pressed on the hotbar.</summary>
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
    }
}
