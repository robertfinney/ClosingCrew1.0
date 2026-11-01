using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// Isometric orthographic camera that frames every living crew member.
    /// </summary>
    public class CameraRig : MonoBehaviour
    {
        public static CameraRig Instance;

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
            Cam.orthographic = true;
            Cam.orthographicSize = 12f;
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
            float size = 13f;
            if (gm != null && gm.Crew.Count > 0)
            {
                Bounds b = new Bounds();
                bool any = false;
                for (int i = 0; i < gm.Crew.Count; i++)
                {
                    CrewMember c = gm.Crew[i];
                    if (c == null || !c.IsAlive) continue;
                    if (!any) { b = new Bounds(c.transform.position, Vector3.zero); any = true; }
                    else b.Encapsulate(c.transform.position);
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
                if (any)
                {
                    target = b.center;
                    size = Mathf.Clamp(Mathf.Max(b.size.x, b.size.z) * 0.6f + 9f, 11f, 22f);
                }
            }
            target.y = 0f;
            float t = 1f - Mathf.Exp(-5f * Time.unscaledDeltaTime);
            focus = Vector3.Lerp(focus, target, t);
            transform.position = focus - transform.forward * Distance;
            Cam.orthographicSize = Mathf.Lerp(Cam.orthographicSize, size, t);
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
