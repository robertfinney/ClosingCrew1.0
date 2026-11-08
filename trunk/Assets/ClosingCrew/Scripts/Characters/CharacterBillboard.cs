using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// Keeps a flat 2D sprite rig facing the isometric camera while the character moves on the 3D ground.
    /// Mirroring for screen-left facing is handled by CharacterRig.Facing (scale.x), not by rotation.
    /// </summary>
    [ExecuteAlways]
    public class CharacterBillboard : MonoBehaviour
    {
        public Camera targetCamera;
        [Tooltip("Rotation used when no camera is available (matches the prototype's isometric CameraRig).")]
        public Vector3 fallbackEuler = new Vector3(40f, 45f, 0f);

        void LateUpdate()
        {
            Camera cam = targetCamera != null ? targetCamera : Camera.main;
            transform.rotation = cam != null ? cam.transform.rotation : Quaternion.Euler(fallbackEuler);
        }
    }
}
