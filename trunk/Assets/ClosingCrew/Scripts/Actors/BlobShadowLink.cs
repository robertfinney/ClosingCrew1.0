using UnityEngine;

namespace ClosingCrew
{
    /// <summary>Finds an actor's shadow (the shadow lives beside the actor, not under it).</summary>
    public class BlobShadowLink : MonoBehaviour
    {
        public BlobShadow shadow;
        void OnDestroy() { if (shadow != null) Destroy(shadow.gameObject); }
    }
}
