using UnityEngine;
using UnityEngine.UI;

namespace ClosingCrew
{
    /// <summary>
    /// Keeps a 1920 x 1080 uGUI layout wholly on screen at any aspect ratio. A CanvasScaler matching width and height
    /// half-and-half cut the bottom row off on a 19.5:9 phone (the canvas came out 978 units tall, so the roster's BACK
    /// and PROCEED buttons at y 970-1040 fell off the screen). Wider than 16:9 this matches height (the layout keeps
    /// its full height, with room to spare at the sides); narrower, it matches width.
    /// </summary>
    [RequireComponent(typeof(CanvasScaler))]
    public class FitWholeLayout : MonoBehaviour
    {
        CanvasScaler scaler;
        int lastW, lastH;

        public static float MatchFor(int width, int height, Vector2 reference)
        {
            if (width <= 0 || height <= 0) return 0.5f;
            return width / (float)height >= reference.x / reference.y ? 1f : 0f;
        }

        void OnEnable() { scaler = GetComponent<CanvasScaler>(); lastW = lastH = 0; Update(); }

        void Update()
        {
            if (scaler == null || (Screen.width == lastW && Screen.height == lastH)) return;
            lastW = Screen.width; lastH = Screen.height;
            scaler.matchWidthOrHeight = MatchFor(lastW, lastH, scaler.referenceResolution);
        }

        /// <summary>Adds the fit to every CanvasScaler under <paramref name="root"/> (no-op if already there).</summary>
        public static void AddTo(GameObject root)
        {
            if (root == null) return;
            foreach (CanvasScaler s in root.GetComponentsInChildren<CanvasScaler>(true))
                if (s.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize && s.GetComponent<FitWholeLayout>() == null)
                    s.gameObject.AddComponent<FitWholeLayout>();
        }
    }
}
