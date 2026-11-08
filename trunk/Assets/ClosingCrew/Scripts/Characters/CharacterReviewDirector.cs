using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ClosingCrew
{
    /// <summary>
    /// Human-review harness for the CharacterReview scene: Tab cycles which generated character the
    /// keyboard/mouse controls, C opens the CharacterEditor bound to that character, and the camera follows.
    /// </summary>
    public class CharacterReviewDirector : MonoBehaviour
    {
        public List<CrewMemberInput> characters = new List<CrewMemberInput>();
        public CharacterEditor editor;
        public Camera reviewCamera;
        public float cameraDistance = 30f;
        public float reviewOrthoSize = 5.5f;
        [Tooltip("The prototype's in-game camera zoom; Z toggles it so art is judged at play scale (eval D1).")]
        public float gameplayOrthoSize = 12f;
        bool gameplayZoom;

        int current;
        readonly List<string> log = new List<string>();
        GUIStyle style;

        public CrewMemberInput Current { get { return characters.Count > 0 ? characters[current] : null; } }

        void Start()
        {
            for (int i = 0; i < characters.Count; i++)
                if (characters[i] != null) characters[i].Message += OnMessage;
            Control(0);
            if (editor != null) editor.gameObject.SetActive(false);
        }

        void OnMessage(CrewMemberInput c, string msg)
        {
            log.Add(c.name + ": " + msg);
            if (log.Count > 5) log.RemoveAt(0);
        }

        void Control(int index)
        {
            if (characters.Count == 0) return;
            current = (index % characters.Count + characters.Count) % characters.Count;
            for (int i = 0; i < characters.Count; i++)
            {
                if (characters[i] == null) continue;
                if (i == current) characters[i].SetInput(new PlayerCharacterInput(PlayerInputSource.KeyboardMouse()), CrewMemberInput.InputMode.KeyboardMouse);
                else characters[i].SetInput(null, CrewMemberInput.InputMode.None);
            }
        }

        void Update()
        {
            Keyboard k = Keyboard.current;
            bool editing = editor != null && editor.gameObject.activeSelf;
            if (k != null)
            {
                if (k.tabKey.wasPressedThisFrame && !editing) Control(current + 1);
                if (k.cKey.wasPressedThisFrame || (editing && k.escapeKey.wasPressedThisFrame)) ToggleEditor();
                if (k.zKey.wasPressedThisFrame && !editing) gameplayZoom = !gameplayZoom;
            }
            // While the editor is open the character stands still.
            if (Current != null)
            {
                if (editing && Current.inputMode != CrewMemberInput.InputMode.None) Current.SetInput(null, CrewMemberInput.InputMode.None);
                else if (!editing && Current.inputMode == CrewMemberInput.InputMode.None) Control(current);
            }
        }

        void ToggleEditor()
        {
            if (editor == null || Current == null) return;
            if (editor.gameObject.activeSelf)
            {
                editor.Close(); // reverts unsaved edits (eval D6)
                return;
            }
            editor.gameObject.SetActive(true);
            editor.Bind(Current.rig, current);
        }

        void LateUpdate()
        {
            Camera cam = reviewCamera != null ? reviewCamera : Camera.main;
            if (cam == null || Current == null) return;
            Vector3 focus = Current.transform.position + Vector3.up * 0.8f;
            Vector3 want = focus - cam.transform.forward * cameraDistance;
            cam.transform.position = Vector3.Lerp(cam.transform.position, want, 1f - Mathf.Exp(-6f * Time.deltaTime));
            if (cam.orthographic) cam.orthographicSize = Mathf.Lerp(cam.orthographicSize, gameplayZoom ? gameplayOrthoSize : reviewOrthoSize, 1f - Mathf.Exp(-6f * Time.deltaTime));
        }

        void OnGUI()
        {
            if (editor != null && editor.gameObject.activeSelf) return;
            if (style == null)
            {
                style = new GUIStyle(GUI.skin.label) { fontSize = 16, richText = true };
                style.normal.textColor = new Color(0.91f, 0.85f, 0.69f);
            }
            CrewMemberInput c = Current;
            if (c == null) return;
            string items = "";
            for (int i = 0; i < c.items.Length; i++) items += "[" + (i + 1) + "] " + (c.items[i] != null ? c.items[i].displayName : "-") + "   ";
            string zone = c.CurrentZone != null ? "   Action: " + c.CurrentZone.label + " " + Mathf.RoundToInt(c.CurrentZone.Progress01 * 100f) + "%" : "";
            GUI.Label(new Rect(16, 12, 900, 200),
                "<b>CHARACTER REVIEW</b> — controlling <b>" + c.name + "</b> (" + c.rig.appearance.body + ")   State: <b>" + c.State + "</b>" + zone +
                "\nWASD move · Left click attack · Space dodge · E pick up / equip / cart · 1-3 use item · stand at the shelf to work it" +
                "\nTab next character · C character editor · Z gameplay zoom (" + (gameplayZoom ? "on" : "off") + ")" +
                "\nWeapon: " + (c.CurrentWeapon != null ? c.CurrentWeapon.displayName : "-") + "   Armor: " + (c.armor != null ? c.armor.displayName : "-") +
                "   Health: " + (c.health != null ? c.health.current.ToString("0") : "-") + "\n" + items, style);
            for (int i = 0; i < log.Count; i++) GUI.Label(new Rect(16, Screen.height - 30 - (log.Count - i) * 22, 900, 24), log[i], style);
        }
    }
}
