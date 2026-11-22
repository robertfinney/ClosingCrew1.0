using UnityEngine;

namespace ClosingCrew
{
    /// <summary>Renders queued HUD portraits in LateUpdate (a camera can't render from inside OnGUI).</summary>
    public class HudPortraitRunner : MonoBehaviour
    {
        void LateUpdate() { HudPortraits.RenderNext(); }
    }
}
