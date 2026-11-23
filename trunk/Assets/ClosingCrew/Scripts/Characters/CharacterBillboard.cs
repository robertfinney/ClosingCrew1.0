using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// Keeps a flat 2D sprite rig facing the isometric camera while the character moves on the 3D ground, without
    /// letting the sprites sink into the environment geometry the character stands against.
    ///
    /// Copying the camera's full rotation would tilt the sprite card back by the camera pitch (40°), so a character's
    /// head would sit ~1.3 world units behind its feet - inside any shelf it walks up to - and the depth test would
    /// hide it behind the shelf. Instead the card:
    ///   1. stands upright over the feet (camera yaw only) and is stretched by 1 / cos(pitch) vertically, which the
    ///      orthographic camera foreshortens back to exactly the same on-screen image; and
    ///   2. slides toward the camera along the view axis by up to <see cref="depthBias"/> (no on-screen movement in an
    ///      orthographic view), so arms, hair and weapons clear geometry behind or beside the character. The slide is
    ///      cut back when something stands between the character and the camera, so a crew member behind a shelf or a
    ///      wall is still hidden by it rather than drawn over it.
    /// Mirroring for screen-left facing is handled by CharacterRig.Facing (scale.x), not by rotation.
    /// In edit mode (not playing) only the old camera-facing rotation is applied so scenes and prefabs are not dirtied.
    /// </summary>
    [ExecuteAlways]
    public class CharacterBillboard : MonoBehaviour
    {
        public Camera targetCamera;
        [Tooltip("Rotation used when no camera is available (matches the prototype's isometric CameraRig).")]
        public Vector3 fallbackEuler = new Vector3(40f, 45f, 0f);
        [Tooltip("Stand the sprite card upright over the feet instead of tilting it back with the camera pitch.")]
        public bool upright = true;
        [Tooltip("Furthest the card slides toward the camera along the view axis (world units).")]
        public float depthBias = 0.5f;
        [Tooltip("Horizontal gap kept between the card and geometry standing between the character and the camera.")]
        public float frontClearance = 0.2f;
        [Tooltip("Half width of the sprite probed for geometry in front (arms, hair, held gear).")]
        public float probeHalfWidth = 0.45f;

        static readonly float[] ProbeHeights = { 0.5f, 1.2f };
        static readonly RaycastHit[] Hits = new RaycastHit[8];

        Vector3 restLocal;
        bool hasRest;

        /// <summary>Current slide toward the camera (world units along the view axis).</summary>
        public float CurrentBias { get; private set; }

        /// <summary>The camera's view direction used for the last placement.</summary>
        public Vector3 ViewForward { get; private set; }

        /// <summary>Raised after each placement, so things drawn with the card (a carried box) can keep clear of it.</summary>
        public event System.Action<CharacterBillboard> Applied;

        void OnEnable()
        {
            if (Application.isPlaying) CaptureRest();
        }

        void CaptureRest()
        {
            restLocal = transform.localPosition;
            hasRest = true;
        }

        Camera Cam { get { return targetCamera != null ? targetCamera : Camera.main; } }

        void LateUpdate()
        {
            Camera cam = Cam;
            if (!Application.isPlaying)
            {
                transform.rotation = cam != null ? cam.transform.rotation : Quaternion.Euler(fallbackEuler);
                return;
            }
            Apply(cam);
        }

        /// <summary>Orients, stretches and depth-biases the card for a camera (null = fallback rotation).</summary>
        public void Apply(Camera cam)
        {
            if (!hasRest) CaptureRest();
            Quaternion camRot = cam != null ? cam.transform.rotation : Quaternion.Euler(fallbackEuler);
            Vector3 fwd = camRot * Vector3.forward;
            ViewForward = fwd;
            Vector3 flat = new Vector3(fwd.x, 0f, fwd.z);
            Transform parent = transform.parent;
            Vector3 rest = parent != null ? parent.TransformPoint(restLocal) : restLocal;
            Vector3 s = transform.localScale;

            if (!upright || flat.sqrMagnitude < 1e-4f)
            {
                transform.rotation = camRot;
                s.y = 1f;
                transform.localScale = s;
                transform.position = rest;
                CurrentBias = 0f;
                if (Applied != null) Applied(this);
                return;
            }

            flat.Normalize();
            float cosPitch = Mathf.Clamp(Vector3.Dot(fwd, flat), 0.2f, 1f);
            transform.rotation = Quaternion.LookRotation(flat, Vector3.up);
            s.y = 1f / cosPitch;
            transform.localScale = s;

            float bias = depthBias;
            if (bias > 0f)
            {
                // Horizontal part of the slide must stop short of anything between the character and the camera.
                float front = FrontGap(rest, flat, Vector3.Cross(Vector3.up, flat), depthBias * cosPitch + frontClearance + 0.5f, parent != null ? parent : transform);
                bias = Mathf.Clamp((front - frontClearance) / cosPitch, 0f, depthBias);
            }
            CurrentBias = bias;
            transform.position = rest - fwd * bias;
            if (Applied != null) Applied(this);
        }

        /// <summary>Nearest horizontal distance, toward the camera, to solid geometry across the sprite's width.</summary>
        float FrontGap(Vector3 rest, Vector3 flatForward, Vector3 right, float maxDistance, Transform owner)
        {
            float best = maxDistance;
            Vector3 dir = -flatForward;
            for (int h = 0; h < ProbeHeights.Length; h++)
            {
                for (int k = -1; k <= 1; k++)
                {
                    Vector3 origin = rest + Vector3.up * ProbeHeights[h] + right * (probeHalfWidth * k);
                    int n = Physics.RaycastNonAlloc(origin, dir, Hits, maxDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                    for (int i = 0; i < n; i++)
                    {
                        Collider c = Hits[i].collider;
                        if (c == null || c.transform.IsChildOf(owner) || c is CharacterController) continue; // self, other actors
                        if (Hits[i].distance < best) best = Hits[i].distance;
                    }
                }
            }
            return best;
        }
    }
}
