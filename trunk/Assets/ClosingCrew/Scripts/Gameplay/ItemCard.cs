using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// A flat item sprite (loot, shelf stock, a customer's basket) facing the isometric camera. Like
    /// <see cref="CharacterBillboard"/> it stands upright over its pivot (camera yaw only) and is stretched by
    /// 1 / cos(pitch) so the orthographic camera shows the sprite undistorted, but it never raycasts: it can slide a
    /// fixed <see cref="depthBias"/> toward the camera (no on-screen movement) so it draws over something it is held
    /// in front of, and it can be held at a screen-space offset from its parent (a customer's hand).
    /// The camera's view is worked out once per frame for every card.
    /// </summary>
    public class ItemCard : MonoBehaviour
    {
        [Tooltip("Slide toward the camera along the view axis (world units).")]
        public float depthBias;
        [Tooltip("Hold the card at screenOffset from the parent's origin (x: screen right, y: up) instead of its own local position.")]
        public bool followScreen;
        public Vector2 screenOffset;
        [Tooltip("Uniform size of the sprite (1 = the generator's crew scale).")]
        public float size = 1f;

        Vector3 restLocal;
        bool hasRest;

        static int viewFrame = -1;
        static Quaternion viewRotation = Quaternion.Euler(0f, 45f, 0f);
        static Vector3 viewForward = Quaternion.Euler(40f, 45f, 0f) * Vector3.forward;
        static Vector3 viewRight = Quaternion.Euler(0f, 45f, 0f) * Vector3.right;
        static float viewStretch = 1f / Mathf.Cos(40f * Mathf.Deg2Rad);

        // Captured once: after Place() the transform holds the slid, camera-facing pose, not the rest point.
        void OnEnable() { if (!hasRest) CaptureRest(); }

        void CaptureRest()
        {
            restLocal = transform.localPosition;
            hasRest = true;
        }

        void LateUpdate() { Place(); }

        /// <summary>Faces the camera and moves to the rest (or held) point now.</summary>
        public void Place()
        {
            if (!hasRest) CaptureRest();
            UpdateView();
            Transform parent = transform.parent;
            Vector3 p;
            if (followScreen)
                p = (parent != null ? parent.position : Vector3.zero) + viewRight * screenOffset.x + Vector3.up * screenOffset.y;
            else
                p = parent != null ? parent.TransformPoint(restLocal) : restLocal;
            transform.SetPositionAndRotation(p - viewForward * depthBias, viewRotation);
            Vector3 ls = parent != null ? parent.lossyScale : Vector3.one;
            transform.localScale = new Vector3(size / Safe(ls.x), size * viewStretch / Safe(ls.y), size / Safe(ls.z));
        }

        static float Safe(float v) { return Mathf.Abs(v) < 1e-4f ? 1f : v; }

        static void UpdateView()
        {
            if (viewFrame == Time.frameCount) return;
            viewFrame = Time.frameCount;
            Camera cam = Camera.main;
            if (cam == null) return; // keep the last view (or the prototype's 40 / 45 degree camera)
            SetView(cam);
        }

        /// <summary>Places every card for this camera from now until the next frame (edit-mode captures, which have no
        /// main camera and no frame tick), then call <see cref="Place"/>.</summary>
        public static void ViewFrom(Camera cam)
        {
            if (cam == null) return;
            viewFrame = Time.frameCount;
            SetView(cam);
        }

        static void SetView(Camera cam)
        {
            Vector3 fwd = cam.transform.forward;
            Vector3 flat = new Vector3(fwd.x, 0f, fwd.z);
            if (flat.sqrMagnitude < 1e-4f) return;
            flat.Normalize();
            viewForward = fwd;
            viewRotation = Quaternion.LookRotation(flat, Vector3.up);
            viewRight = Vector3.Cross(Vector3.up, flat);
            viewStretch = 1f / Mathf.Clamp(Vector3.Dot(fwd, flat), 0.2f, 1f);
        }
    }
}
