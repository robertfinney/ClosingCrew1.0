using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace ClosingCrew
{
    /// <summary>
    /// On-screen touch controls for phones and tablets: a floating movement stick (it centres wherever the thumb lands
    /// on its half of the screen), eight action buttons and a pause button. What each button does comes from
    /// <see cref="ControlBindings"/> (Options > CONTROLS > MOBILE). The touch player's <see cref="PlayerInputSource"/>
    /// reads its state here, so the crew is driven exactly as by a keyboard or a gamepad.
    ///
    /// On in the Android and iOS players only: never in a Windows or WebGL build, even when the WebGL build is opened
    /// in a phone's browser. <see cref="Forced"/> turns it on elsewhere (tests, editor preview).
    /// Updates before gameplay scripts each frame, and draws only while a work day is being played.
    /// </summary>
    [DefaultExecutionOrder(-500)]
    public class TouchControls : MonoBehaviour
    {
        public static TouchControls Instance { get; private set; }

        /// <summary>Tests and editor preview: use touch controls even on a desktop.</summary>
        public static bool Forced;

        /// <summary>True when the local player plays with touch: in the Android / iOS player, or when forced.</summary>
        public static bool Active { get { return Forced || IsTouchPlatform(Application.platform); } }

        /// <summary>The players that ship the touch scheme. Not WebGL: Application.isMobilePlatform is also true for a
        /// WebGL build in a phone's browser, and the browser build keeps keyboard, mouse and gamepad only.</summary>
        public static bool IsTouchPlatform(RuntimePlatform p)
        {
            return p == RuntimePlatform.Android || p == RuntimePlatform.IPhonePlayer;
        }

        public const float StickRadius = 150f;      // at 1080 px screen height, medium size
        public const float StickDeadZone = 0.15f;

        public Vector2 Move { get; private set; }
        public bool PausePressed { get; private set; }
        /// <summary>
        /// Pinch to zoom: this frame's camera zoom factor from two fingers that are on neither the stick nor a button
        /// (1 = no pinch; below 1 the fingers spread apart, zoom in; above 1 they close, zoom out). The camera rig
        /// multiplies its orthographic size by it. Works in the team huddle and while playing.
        /// </summary>
        public float PinchScale { get; private set; } = 1f;
        /// <summary>True while a finger is on the stick.</summary>
        public bool StickHeld { get { return stickTouch >= 0; } }

        readonly bool[] held = new bool[ControlBindings.TouchButtons];
        readonly bool[] prevHeld = new bool[ControlBindings.TouchButtons];
        int stickTouch = -1;
        int pinchA = -1, pinchB = -1;
        float stickClaimedAt;
        /// <summary>A second free finger this soon after the stick took the first makes it a pinch instead.</summary>
        public const float PinchGrace = 0.3f;
        float pinchPrevDist;
        readonly int[] freeIds = new int[2];
        readonly Vector2[] freePos = new Vector2[2];
        int freeCount;
        Vector2 stickOrigin, stickNow; // screen pixels, origin bottom-left (Input System)
        bool pauseHeldPrev;
        int updatedFrame = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (Instance != null) return;
            GameObject go = new GameObject("Touch Controls");
            go.hideFlags = HideFlags.HideInHierarchy;
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<TouchControls>();
        }

        /// <summary>Tests: make sure the instance exists (scenes loaded by tests skip AfterSceneLoad installs).</summary>
        public static TouchControls Ensure()
        {
            if (Instance == null) Install();
            return Instance;
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        public bool Held(ControlAction a)
        {
            Tick();
            for (int i = 0; i < held.Length; i++) if (held[i] && ControlBindings.TouchButton(i) == a) return true;
            return false;
        }

        public bool Pressed(ControlAction a)
        {
            Tick();
            for (int i = 0; i < held.Length; i++) if (held[i] && !prevHeld[i] && ControlBindings.TouchButton(i) == a) return true;
            return false;
        }

        void Update() { Tick(); }

        // ------------------------------------------------------------------ layout (shared by input and drawing)

        float Scale
        {
            get
            {
                float size = ControlBindings.TouchButtonSize == 0 ? 0.8f : ControlBindings.TouchButtonSize == 2 ? 1.25f : 1f;
                return Screen.height / 1080f * size;
            }
        }

        /// <summary>A button's centre (GUI pixels, origin top-left) and radius. Button 0 is the big one by the thumb.</summary>
        public void ButtonCircle(int i, out Vector2 centre, out float radius)
        {
            float s = Scale, w = Screen.width, h = Screen.height;
            // Offsets from the bottom-right corner at 1080 p: (left, up, radius).
            Vector3[] layout =
            {
                new Vector3(200, 200, 110), // 0 Attack
                new Vector3(400, 120, 72),  // 1 Dodge
                new Vector3(200, 420, 72),  // 2 Interact
                new Vector3(400, 320, 62),  // 3 Fast walk
                new Vector3(560, 100, 50),  // 4 Item 1
                new Vector3(680, 100, 50),  // 5 Item 2
                new Vector3(800, 100, 50),  // 6 Item 3
                new Vector3(560, 230, 50),  // 7 Switch weapon
            };
            Vector3 l = layout[Mathf.Clamp(i, 0, layout.Length - 1)];
            float x = w - l.x * s, y = h - l.y * s;
            if (ControlBindings.TouchStickOnRight) x = w - x; // mirror for left-handed play
            centre = new Vector2(x, y);
            radius = l.z * s;
        }

        public void PauseCircle(out Vector2 centre, out float radius)
        {
            float s = Screen.height / 1080f;
            centre = new Vector2(Screen.width * 0.5f + 170f * s, 64f * s);
            radius = 40f * s;
        }

        /// <summary>Where the idle stick is drawn (GUI pixels).</summary>
        public Vector2 StickHome
        {
            get
            {
                float s = Scale;
                float x = 260f * s;
                if (ControlBindings.TouchStickOnRight) x = Screen.width - x;
                return new Vector2(x, Screen.height - 260f * s);
            }
        }

        bool InStickZone(Vector2 gui)
        {
            bool leftHalf = gui.x < Screen.width * 0.45f;
            bool rightHalf = gui.x > Screen.width * 0.55f;
            bool side = ControlBindings.TouchStickOnRight ? rightHalf : leftHalf;
            return side && gui.y > Screen.height * 0.3f;
        }

        static Vector2 ToGui(Vector2 screen) { return new Vector2(screen.x, Screen.height - screen.y); }

        // ------------------------------------------------------------------ input

        void Tick()
        {
            if (updatedFrame == Time.frameCount) return;
            updatedFrame = Time.frameCount;
            for (int i = 0; i < held.Length; i++) { prevHeld[i] = held[i]; held[i] = false; }
            Move = Vector2.zero;
            PausePressed = false;
            PinchScale = 1f;
            freeCount = 0;
            Touchscreen ts = Touchscreen.current;
            if (!Active || ts == null || !(Playing || InHuddle)) { stickTouch = -1; pauseHeldPrev = false; EndPinch(); return; }
            if (!Playing)
            {
                // The team huddle has no on-screen buttons: any two fingers pinch the camera.
                stickTouch = -1;
                foreach (TouchControl t in ts.touches)
                    if (t.press.isPressed) AddFree(t.touchId.ReadValue(), t.position.ReadValue());
                UpdatePinch();
                return;
            }

            bool stickStillDown = false, pauseHeld = false;
            float scale = Scale;
            foreach (TouchControl t in ts.touches)
            {
                if (!t.press.isPressed) continue;
                int id = t.touchId.ReadValue();
                Vector2 pos = t.position.ReadValue();
                Vector2 gui = ToGui(pos);
                if (id == stickTouch) { stickStillDown = true; stickNow = pos; continue; }

                Vector2 pc; float pr;
                PauseCircle(out pc, out pr);
                if ((gui - pc).sqrMagnitude <= pr * pr * 1.4f) { pauseHeld = true; continue; }

                bool onButton = false;
                for (int b = 0; b < held.Length; b++)
                {
                    Vector2 c; float r;
                    ButtonCircle(b, out c, out r);
                    if ((gui - c).sqrMagnitude <= r * r * 1.3f) { held[b] = true; onButton = true; }
                }
                // The stick takes a finger whose touch started in its zone (not only on the exact frame it began, so a
                // thumb already down when play resumes still steers), centred where that touch started.
                Vector2 start = t.startPosition.ReadValue();
                if (!onButton && (HotbarZone.ContainsScreen(start) || StaffMenu.ContainsScreen(start))) continue; // a finger on the hotbar, a staff member or their menu
                if (!onButton && stickTouch < 0 && pinchA != id && pinchB != id && InStickZone(ToGui(start)))
                {
                    stickTouch = id;
                    stickOrigin = start;
                    stickNow = pos;
                    stickStillDown = true;
                    stickClaimedAt = Time.unscaledTime;
                }
                else if (!onButton) AddFree(id, pos); // on no control: a pinch finger
            }
            // Two fingers that land together are a pinch even if the first one landed in the stick's zone: within
            // PinchGrace of the stick taking it, it lets go and both fingers zoom the camera.
            if (stickTouch >= 0 && stickStillDown && freeCount == 1 && Time.unscaledTime - stickClaimedAt < PinchGrace)
            {
                AddFree(stickTouch, stickNow);
                pinchA = stickTouch; // never reclaimed by the stick while this pinch lasts
                stickTouch = -1;
                stickStillDown = false;
            }
            UpdatePinch();
            if (!stickStillDown) stickTouch = -1;
            if (stickTouch >= 0)
            {
                Vector2 d = (stickNow - stickOrigin) / (StickRadius * scale);
                Move = d.magnitude < StickDeadZone ? Vector2.zero : Vector2.ClampMagnitude(d, 1f);
            }
            PausePressed = pauseHeld && !pauseHeldPrev;
            pauseHeldPrev = pauseHeld;
        }

        void AddFree(int id, Vector2 pos)
        {
            if (freeCount < freeIds.Length) { freeIds[freeCount] = id; freePos[freeCount] = pos; }
            freeCount++;
        }

        /// <summary>Two free fingers pinch; their distance change since last frame becomes <see cref="PinchScale"/>.</summary>
        void UpdatePinch()
        {
            if (freeCount != 2) { EndPinch(); return; }
            float d = Vector2.Distance(freePos[0], freePos[1]);
            bool same = (freeIds[0] == pinchA && freeIds[1] == pinchB) || (freeIds[0] == pinchB && freeIds[1] == pinchA);
            if (same && pinchPrevDist > 1f && d > 1f) PinchScale = Mathf.Clamp(pinchPrevDist / d, 0.8f, 1.25f);
            pinchA = freeIds[0];
            pinchB = freeIds[1];
            pinchPrevDist = d;
        }

        void EndPinch() { pinchA = pinchB = -1; pinchPrevDist = 0f; }

        static bool InHuddle
        {
            get
            {
                GameManager gm = GameManager.Instance;
                return gm != null && gm.State == GameState.Huddle;
            }
        }

        static bool Playing
        {
            get
            {
                GameManager gm = GameManager.Instance;
                return gm != null && gm.State == GameState.Playing;
            }
        }

        // ------------------------------------------------------------------ drawing

        static Texture2D disc;
        GUIStyle label;

        static Texture2D Disc()
        {
            if (disc != null) return disc;
            const int n = 128;
            disc = new Texture2D(n, n, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp };
            Color32[] px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float fill = Mathf.Clamp01((1f - r) * n * 0.5f);      // anti-aliased disc
                    float rim = r > 0.86f ? 1f : 0f;                        // brighter rim
                    byte a = (byte)(fill * (rim > 0f ? 230 : 120));
                    byte c = (byte)(rim > 0f ? 235 : 40);
                    px[y * n + x] = new Color32(c, c, c, a);
                }
            disc.SetPixels32(px);
            disc.Apply();
            return disc;
        }

        void OnGUI()
        {
            if (!Active || !Playing) return;
            GameManager gm = GameManager.Instance;
            if (gm.Paused) return;
            GUI.depth = -100; // over the HUD
            if (label == null)
            {
                label = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
                label.normal.textColor = new Color(1f, 0.95f, 0.85f);
            }
            Matrix4x4 saved = GUI.matrix;
            GUI.matrix = Matrix4x4.identity;
            Texture2D tex = Disc();
            Color before = GUI.color;

            // Stick: the base where the thumb landed (or its home), the knob where it is now.
            Vector2 home = stickTouch >= 0 ? ToGui(stickOrigin) : StickHome;
            float sr = StickRadius * Scale;
            GUI.color = new Color(1f, 1f, 1f, 0.45f);
            GUI.DrawTexture(new Rect(home.x - sr, home.y - sr, sr * 2f, sr * 2f), tex);
            Vector2 knob = home + new Vector2(Move.x, -Move.y) * sr;
            GUI.color = new Color(1f, 1f, 1f, 0.8f);
            GUI.DrawTexture(new Rect(knob.x - sr * 0.4f, knob.y - sr * 0.4f, sr * 0.8f, sr * 0.8f), tex);

            for (int i = 0; i < held.Length; i++)
            {
                Vector2 c; float r;
                ButtonCircle(i, out c, out r);
                GUI.color = held[i] ? new Color(1f, 0.85f, 0.5f, 0.95f) : new Color(1f, 1f, 1f, 0.7f);
                GUI.DrawTexture(new Rect(c.x - r, c.y - r, r * 2f, r * 2f), tex);
                label.fontSize = Mathf.Max(12, Mathf.RoundToInt(r * (i == 0 ? 0.34f : 0.42f)));
                GUI.color = Color.white;
                GUI.Label(new Rect(c.x - r, c.y - r, r * 2f, r * 2f), ControlBindings.TouchLabel(ControlBindings.TouchButton(i)), label);
            }
            Vector2 pcen; float prad;
            PauseCircle(out pcen, out prad);
            GUI.color = new Color(1f, 1f, 1f, 0.7f);
            GUI.DrawTexture(new Rect(pcen.x - prad, pcen.y - prad, prad * 2f, prad * 2f), tex);
            label.fontSize = Mathf.Max(12, Mathf.RoundToInt(prad * 0.7f));
            GUI.color = Color.white;
            GUI.Label(new Rect(pcen.x - prad, pcen.y - prad, prad * 2f, prad * 2f), "II", label);

            GUI.color = before;
            GUI.matrix = saved;
        }
    }
}
