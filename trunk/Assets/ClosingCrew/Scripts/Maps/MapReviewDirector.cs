using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ClosingCrew
{
    /// <summary>
    /// Human-review harness for the MapReview scene: an isometric camera on the generated map prefab.
    /// 1-9 / Tab: switch map · F: focus the next biome (store, parking lot, roads, neighbourhood, corporate) · WASD /
    /// arrows / right-drag: pan · mouse wheel: zoom · O: whole-map overview · Z: gameplay zoom (12) · N: day / night
    /// (street lights) · R: show / hide house roofs · left click: blast the building under the cursor · X: rebuild map.
    /// </summary>
    public class MapReviewDirector : MonoBehaviour
    {
        public Camera reviewCamera;
        public List<GameObject> maps = new List<GameObject>();
        public List<GameObject> prefabs = new List<GameObject>();
        public float minOrthoSize = 5f, maxOrthoSize = 110f;
        public float gameplayOrthoSize = 12f;
        public float blastRadius = 1.6f;

        static readonly MapRoomKind[] FocusKinds = { MapRoomKind.GroceryStore, MapRoomKind.ParkingLot, MapRoomKind.Road, MapRoomKind.Neighborhood, MapRoomKind.CorporateCampus };
        static readonly float[] FocusSizes = { 26f, 40f, 45f, 45f, 40f };

        int current, focus = -1;
        bool roofsHidden;
        Vector3 target;
        float size = 60f;
        readonly List<string> log = new List<string>();
        GUIStyle style;

        public GameObject CurrentMap { get { return maps.Count > 0 ? maps[current] : null; } }
        public MapInfo CurrentInfo { get { return CurrentMap != null ? CurrentMap.GetComponent<MapInfo>() : null; } }
        public Vector3 Target { get { return target; } }
        public float OrthoSize { get { return size; } }

        void Start()
        {
            for (int i = 0; i < maps.Count; i++) if (maps[i] != null) maps[i].SetActive(i == current);
            Overview();
            SnapCamera();
        }

        public void SelectMap(int i)
        {
            if (maps.Count == 0) return;
            bool night = IsNight;
            current = (i % maps.Count + maps.Count) % maps.Count;
            for (int k = 0; k < maps.Count; k++) if (maps[k] != null) maps[k].SetActive(k == current);
            focus = -1;
            // the newly shown map keeps the reviewer's day / night and roof choices (eval D13)
            MapDayNight dn = CurrentMap != null ? CurrentMap.GetComponent<MapDayNight>() : null;
            if (dn != null) dn.SetNight(night);
            SetRoofsHidden(roofsHidden);
            Overview();
        }

        public void Overview()
        {
            MapInfo info = CurrentInfo;
            target = info != null ? info.bounds.center : Vector3.zero;
            size = 92f;
        }

        public void FocusNext()
        {
            focus = (focus + 1) % FocusKinds.Length;
            MapInfo info = CurrentInfo;
            if (info == null) return;
            List<MapRoom> rooms = info.Rooms(FocusKinds[focus]);
            if (rooms.Count == 0) return;
            target = rooms[0].WorldBounds.center;
            target.y = 0f;
            size = FocusSizes[focus];
            Say("Focus: " + FocusKinds[focus]);
        }

        public void SetNight(bool night)
        {
            MapDayNight dn = CurrentMap != null ? CurrentMap.GetComponent<MapDayNight>() : null;
            if (dn != null) dn.SetNight(night);
            Say(night ? "Night: street lights on" : "Day: street lights off");
        }

        public bool IsNight { get { MapDayNight dn = CurrentMap != null ? CurrentMap.GetComponent<MapDayNight>() : null; return dn != null && dn.night; } }

        public void SetRoofsHidden(bool hidden)
        {
            roofsHidden = hidden;
            if (CurrentMap == null) return;
            foreach (DestructibleBuilding d in CurrentMap.GetComponentsInChildren<DestructibleBuilding>(true))
                if (d.gameObject.name == "Roof") d.gameObject.SetActive(!hidden);
        }

        public void RebuildCurrent()
        {
            if (current >= prefabs.Count || prefabs[current] == null) return;
            bool night = IsNight;
            GameObject old = maps[current];
            GameObject fresh = Instantiate(prefabs[current]);
            fresh.name = prefabs[current].name;
            maps[current] = fresh;
            if (old != null) Destroy(old);
            SetNight(night);
            Say("Rebuilt " + fresh.name);
        }

        /// <summary>Blasts the building at a world point (left click). Returns the voxels destroyed.</summary>
        public int Blast(Ray ray)
        {
            RaycastHit hit;
            if (!Physics.Raycast(ray, out hit, 2000f)) return 0;
            DestructibleBuilding b = hit.collider.GetComponentInParent<DestructibleBuilding>();
            if (b == null && CurrentMap != null)
            {
                // clicked furniture or a prop: blast the building it stands in (eval D13)
                foreach (DestructibleBuilding d in CurrentMap.GetComponentsInChildren<DestructibleBuilding>())
                {
                    Bounds wb = new Bounds(d.transform.TransformPoint(d.Volume.LocalBounds.center), Vector3.zero);
                    foreach (Vector3 c in new[] { d.Volume.LocalBounds.min, d.Volume.LocalBounds.max }) wb.Encapsulate(d.transform.TransformPoint(c));
                    if (wb.Contains(hit.point)) { b = d; break; }
                }
            }
            if (b == null) return 0;
            int n = b.DamageAt(hit.point + ray.direction * 0.3f, blastRadius);
            if (n > 0) Say(b.buildingName + ": -" + n + " voxels, integrity " + Mathf.RoundToInt(b.Integrity * 100f) + "%" + (b.Collapsed ? " - COLLAPSED" : ""));
            return n;
        }

        void Say(string s)
        {
            log.Add(s);
            if (log.Count > 5) log.RemoveAt(0);
        }

        void Update()
        {
            Keyboard k = Keyboard.current;
            Camera cam = reviewCamera != null ? reviewCamera : Camera.main;
            if (k != null)
            {
                for (int i = 0; i < Mathf.Min(9, maps.Count); i++)
                    if (k[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame) SelectMap(i);
                if (k.tabKey.wasPressedThisFrame) SelectMap(current + 1);
                if (k.fKey.wasPressedThisFrame) FocusNext();
                if (k.oKey.wasPressedThisFrame) Overview();
                if (k.zKey.wasPressedThisFrame) size = gameplayOrthoSize;
                if (k.nKey.wasPressedThisFrame) SetNight(!IsNight);
                if (k.rKey.wasPressedThisFrame) SetRoofsHidden(!roofsHidden);
                if (k.xKey.wasPressedThisFrame) RebuildCurrent();
                Vector2 pan = Vector2.zero;
                if (k.wKey.isPressed || k.upArrowKey.isPressed) pan.y += 1;
                if (k.sKey.isPressed || k.downArrowKey.isPressed) pan.y -= 1;
                if (k.dKey.isPressed || k.rightArrowKey.isPressed) pan.x += 1;
                if (k.aKey.isPressed || k.leftArrowKey.isPressed) pan.x -= 1;
                if (pan != Vector2.zero && cam != null) target += Pan(cam, pan * size * 1.2f * Time.unscaledDeltaTime);
            }
            Mouse m = Mouse.current;
            if (m != null && cam != null)
            {
                float scroll = m.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.001f) size = CharacterReviewDirector.ZoomStep(size, scroll, 0.12f, minOrthoSize, maxOrthoSize);
                if (m.rightButton.isPressed)
                {
                    Vector2 d = m.delta.ReadValue();
                    target -= Pan(cam, d * (2f * size / Mathf.Max(1, Screen.height)));
                }
                if (m.leftButton.wasPressedThisFrame) Blast(cam.ScreenPointToRay(m.position.ReadValue()));
            }
        }

        static Vector3 Pan(Camera cam, Vector2 screen)
        {
            Vector3 right = cam.transform.right; right.y = 0f; right.Normalize();
            Vector3 up = cam.transform.forward; up.y = 0f; up.Normalize();
            return right * screen.x + up * screen.y / Mathf.Sin(40f * Mathf.Deg2Rad);
        }

        void SnapCamera()
        {
            Camera cam = reviewCamera != null ? reviewCamera : Camera.main;
            if (cam == null) return;
            cam.transform.rotation = Quaternion.Euler(40f, 45f, 0f);
            cam.transform.position = target - cam.transform.forward * 300f;
            cam.orthographicSize = size;
        }

        void LateUpdate()
        {
            Camera cam = reviewCamera != null ? reviewCamera : Camera.main;
            if (cam == null) return;
            cam.transform.rotation = Quaternion.Euler(40f, 45f, 0f); // isometric, like the game camera
            Vector3 want = target - cam.transform.forward * 300f;
            float t = 1f - Mathf.Exp(-8f * Time.unscaledDeltaTime);
            cam.transform.position = Vector3.Lerp(cam.transform.position, want, t);
            cam.orthographicSize = Mathf.Lerp(cam.orthographicSize, size, t);
        }

        void OnGUI()
        {
            if (style == null)
            {
                style = new GUIStyle(GUI.skin.label) { fontSize = 16, richText = true };
                style.normal.textColor = new Color(0.91f, 0.85f, 0.69f);
            }
            MapInfo info = CurrentInfo;
            GUI.Label(new Rect(16, 12, 1400, 110),
                "<b>MAP REVIEW</b> — " + (info != null ? info.Summary : "-") + (IsNight ? "   <b>NIGHT</b>" : "   DAY") +
                "\n1-" + maps.Count + " / Tab map · F focus biome · WASD / right-drag pan · wheel zoom · O overview · Z gameplay zoom" +
                "\nN day / night · R roofs " + (roofsHidden ? "(hidden)" : "(shown)") + " · left click blast a building · X rebuild map", style);
            for (int i = 0; i < log.Count; i++) GUI.Label(new Rect(16, Screen.height - 30 - (log.Count - i) * 22, 1000, 24), log[i], style);
        }
    }
}
