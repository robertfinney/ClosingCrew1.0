using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// Isometric orthographic camera that follows the centre of every living crew member. The mouse wheel zooms it
    /// between <see cref="MinOrthoSize"/> and <see cref="MaxOrthoSize"/> and Z resets the zoom, exactly as in the
    /// CharacterReview scene (CharacterReviewDirector.ZoomStep).
    /// </summary>
    public class CameraRig : MonoBehaviour
    {
        public static CameraRig Instance;

        /// <summary>Most zoomed in (orthographic size), as in CharacterReview.</summary>
        public const float MinOrthoSize = 3f;
        /// <summary>Most zoomed out.</summary>
        public const float MaxOrthoSize = 7f;
        /// <summary>The zoom Z resets to.</summary>
        public const float DefaultOrthoSize = 5.5f;
        /// <summary>Fraction the view shrinks (wheel up) or grows (wheel down) per wheel notch.</summary>
        public const float ZoomPerNotch = 0.12f;

        float targetSize = DefaultOrthoSize;

        /// <summary>The orthographic size the camera is easing toward (always within min..max).</summary>
        public float TargetOrthoSize { get { return targetSize; } }

        /// <summary>Scales the zoom target (pinch to zoom), within <see cref="MinOrthoSize"/> .. <see cref="MaxOrthoSize"/>.</summary>
        public void ZoomBy(float factor) { targetSize = Mathf.Clamp(targetSize * factor, MinOrthoSize, MaxZoomOut); }

        /// <summary>The widest zoom right now: further out while this PC's player holds a scoped weapon.</summary>
        public static float MaxZoomOut
        {
            get
            {
                GameManager gm = GameManager.Instance;
                float bonus = 1f;
                if (gm != null)
                    for (int i = 0; i < gm.Crew.Count; i++)
                    {
                        CrewMember c = gm.Crew[i];
                        if (c != null && c.IsAlive && Net.IsLocalSlot(c.slot)) bonus = Mathf.Max(bonus, c.CurrentWeapon.zoomBonus);
                    }
                return MaxOrthoSize * bonus;
            }
        }

        /// <summary>Height above the ground the camera follows at full zoom: mid-body of a 1.8 m crew member.</summary>
        public const float ZoomedFollowHeight = 0.9f;

        /// <summary>
        /// How far above the crew's feet the camera centres for a zoom: 0 at the default zoom and wider (the view as it
        /// always was), rising to <see cref="ZoomedFollowHeight"/> fully zoomed in. Following the feet while zoomed in
        /// put a crew member's head up under the day clock.
        /// </summary>
        public static float FollowLift(float orthoSize)
        {
            return ZoomedFollowHeight * Mathf.InverseLerp(DefaultOrthoSize, MinOrthoSize, orthoSize);
        }

        /// <summary>One mouse-wheel event (positive = wheel up = zoom in).</summary>


        public void Zoom(float scrollY) { targetSize = CharacterReviewDirector.ZoomStep(targetSize, scrollY, ZoomPerNotch, MinOrthoSize, MaxZoomOut); }

        public void ResetZoom() { targetSize = DefaultOrthoSize; }

        public Camera Cam { get; private set; }

        Vector3 focus = new Vector3(0f, 0f, -4f);
        const float Distance = 45f;

        public static void ResetStatics() { Instance = null; }

        public static CameraRig Create()
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                GameObject go = new GameObject("Main Camera");
                go.tag = "MainCamera";
                cam = go.AddComponent<Camera>();
                go.AddComponent<AudioListener>();
            }
            else if (cam.GetComponent<AudioListener>() == null)
            {
                cam.gameObject.AddComponent<AudioListener>();
            }
            CameraRig rig = cam.GetComponent<CameraRig>();
            if (rig == null) rig = cam.gameObject.AddComponent<CameraRig>();
            return rig;
        }

        void Awake()
        {
            Instance = this;
            Cam = GetComponent<Camera>();
            PostFx.Ensure(Cam);      // Style Guide item v: graded post-processing (LEV-16)
            ScreenShake.Ensure(Cam); // trauma camera shake (LEV-16)
            Cam.orthographic = true;
            Cam.orthographicSize = DefaultOrthoSize;
            Cam.nearClipPlane = 0.3f;
            Cam.farClipPlane = 150f;
            Cam.clearFlags = CameraClearFlags.SolidColor;
            Cam.backgroundColor = Art.Black;
            transform.rotation = Quaternion.Euler(40f, 45f, 0f);
            transform.position = focus - transform.forward * Distance;
        }

        public void SetBackground(Color c) { if (Cam != null) Cam.backgroundColor = c; }

        public void Snap(Vector3 point)
        {
            focus = point;
            transform.position = focus - transform.forward * Distance;
        }

        void LateUpdate()
        {
            GameManager gm = GameManager.Instance;
            Vector3 target = new Vector3(0f, 0f, -4f);
            UnityEngine.InputSystem.Mouse m = UnityEngine.InputSystem.Mouse.current;
            if (m != null)
            {
                float scroll = m.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.001f) Zoom(scroll);
            }
            UnityEngine.InputSystem.Keyboard k = UnityEngine.InputSystem.Keyboard.current;
            if (k != null && k.zKey.wasPressedThisFrame) ResetZoom();
            // Phones and tablets: pinch to zoom (TouchControls; Android / iOS players only).
            if (TouchControls.Active && TouchControls.Instance != null && !Mathf.Approximately(TouchControls.Instance.PinchScale, 1f))
                ZoomBy(TouchControls.Instance.PinchScale);
            float zoomCap = MaxZoomOut;
            if (targetSize > zoomCap) targetSize = zoomCap; // put the scope away: the view comes back in
            float size = targetSize;
            if (gm != null && gm.Crew.Count > 0)
            {
                Bounds b = new Bounds();
                bool any = false;
                // In a LAN game each PC follows its own players while any of them is alive.
                for (int pass = Net.IsNetworked ? 0 : 1; pass < 2 && !any; pass++)
                {
                    for (int i = 0; i < gm.Crew.Count; i++)
                    {
                        CrewMember c = gm.Crew[i];
                        if (c == null || !c.IsAlive) continue;
                        if (pass == 0 && !Net.IsLocalSlot(c.slot)) continue;
                        if (!any) { b = new Bounds(c.transform.position, Vector3.zero); any = true; }
                        else b.Encapsulate(c.transform.position);
                    }
                }
                if (!any)
                {
                    for (int i = 0; i < gm.Crew.Count; i++)
                    {
                        if (gm.Crew[i] == null) continue;
                        if (!any) { b = new Bounds(gm.Crew[i].transform.position, Vector3.zero); any = true; }
                        else b.Encapsulate(gm.Crew[i].transform.position);
                    }
                }
                if (any) target = b.center;
            }
            target.y = FollowLift(Cam.orthographicSize); // zoomed in: centre on the body, not the feet
            float t = 1f - Mathf.Exp(-5f * Time.unscaledDeltaTime);
            focus = Vector3.Lerp(focus, target, t);
            transform.position = focus - transform.forward * Distance;
            Cam.orthographicSize = Mathf.Clamp(Mathf.Lerp(Cam.orthographicSize, size, 1f - Mathf.Exp(-10f * Time.unscaledDeltaTime)), MinOrthoSize, zoomCap); // as CharacterReviewDirector
        }

        public static Vector3 FlatForward
        {
            get
            {
                Transform t = Instance != null ? Instance.transform : null;
                if (t == null) return Vector3.forward;
                Vector3 f = t.forward;
                f.y = 0f;
                return f.sqrMagnitude < 0.0001f ? Vector3.forward : f.normalized;
            }
        }

        public static Vector3 FlatRight
        {
            get
            {
                Transform t = Instance != null ? Instance.transform : null;
                if (t == null) return Vector3.right;
                Vector3 r = t.right;
                r.y = 0f;
                return r.sqrMagnitude < 0.0001f ? Vector3.right : r.normalized;
            }
        }

        /// <summary>Converts a 2D stick/WASD vector into a camera-relative world direction.</summary>
        public static Vector3 ToWorld(Vector2 v)
        {
            return FlatRight * v.x + FlatForward * v.y;
        }
    }
}
