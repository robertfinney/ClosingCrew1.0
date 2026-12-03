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
        // Other clickable HUD panels this frame (the u-boat cart panel): same rules as the hotbar.
        static Rect blockRect;
        static int blockFrame = -10;

        /// <summary>Another clickable HUD panel drawn this frame (virtual 1080p pixels).</summary>
        public static void Block(Rect gui, float scale)
        {
            blockRect = new Rect(gui.x * scale, gui.y * scale, gui.width * scale, gui.height * scale);
            blockFrame = Time.frameCount;
        }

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
            Vector2 gui = new Vector2(screen.x, Screen.height - screen.y);
            if (Time.frameCount - blockFrame <= 1 && blockRect.Contains(gui)) return true;
            return Shown && screenRect.Contains(gui);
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
