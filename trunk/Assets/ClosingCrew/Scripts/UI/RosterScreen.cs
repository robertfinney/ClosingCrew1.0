using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ClosingCrew
{
    /// <summary>
    /// The character roster (SINGLEPLAYER / MULTIPLAYER (LAN) from the main menu): the saved crew members as a vertical
    /// scroll list on the right (a headshot and the name on each button), the selected one previewed full-body in the
    /// middle, CREATE NEW and DELETE under the list, PROCEED at the bottom centre and BACK at the bottom left.
    /// A uGUI canvas in the CharacterEditor's art style; previews are copies of the editor prefab's own preview.
    /// </summary>
    public class RosterScreen : MonoBehaviour
    {
        public event Action Back, Proceed, CreateNew;
        public bool Multiplayer { get; private set; }

        // The UiSkin palette, shared with the IMGUI menus (A22).
        static readonly Color Bone = UiSkin.Bone;
        static readonly Color Gold = UiSkin.Gold;
        /// <summary>The preview panel's fill: opaque, so the backdrop's car and store never show behind the crew member (D8).</summary>
        static readonly Color Frame = new Color(0.06f, 0.05f, 0.04f, 1f);
        /// <summary>The lacquer of the list panel (UiSkin.Panel's fill), opaque so the "Drop" sign doesn't show under the rows (D8).</summary>
        static readonly Color Lacquer = new Color(UiSkin.PanelColor.r * 1.25f, UiSkin.PanelColor.g * 1.25f, UiSkin.PanelColor.b * 1.25f, 1f);
        /// <summary>The ink plate behind the title and subtitle, so they never sit on the backdrop's art (D8: the moon).</summary>
        static readonly Color HeaderInk = new Color(UiSkin.InkLine.r, UiSkin.InkLine.g, UiSkin.InkLine.b, 0.75f);
        /// <summary>The selected roster row: a warm dark fill under a bright gold frame (style guide palette).</summary>
        static readonly Color SelectedFill = new Color(0.24f, 0.17f, 0.08f, 0.98f);

        CharacterPartLibrary library;
        GameObject previewTemplate;
        Font font;

        RectTransform previewFrame, listContent;
        UICharacterPreview bigPreview;
        Text subtitle, nameLabel, summaryLabel, emptyLabel, countLabel, deleteText;
        Button proceedButton, deleteButton, createButton, backButton;
        ScrollRect scroll;
        readonly List<Button> entries = new List<Button>();
        float deleteArmedUntil = -1f;

        // ---------------------------------------------------------------- building

        /// <summary>Builds the screen. The CharacterEditor prefab supplies the part library and the preview rig.</summary>
        public static RosterScreen Create(Transform parent, GameObject editorPrefab)
        {
            CharacterEditor editor = editorPrefab != null ? editorPrefab.GetComponent<CharacterEditor>() : null;
            Transform template = editorPrefab != null ? editorPrefab.transform.Find("PreviewFrame/Preview") : null;
            if (editor == null || editor.library == null || template == null) return null;

            GameObject root = new GameObject("Character Roster", typeof(RectTransform));
            root.transform.SetParent(parent, false);
            Canvas canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 45;
            CanvasScaler scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            root.AddComponent<FitWholeLayout>(); // wide phones: match height so BACK / PROCEED stay on screen
            root.AddComponent<GraphicRaycaster>();
            RosterScreen s = root.AddComponent<RosterScreen>();
            s.library = editor.library;
            s.previewTemplate = template.gameObject;
            s.font = UiSkin.BodyBoldFont; // PT Serif (Style Guide Agent)
            s.Build();
            return s;
        }

        void Build()
        {
            // The main menu's store backdrop under a 60 % veil, so the roster sits in the same world as the menu (A22).
            RectTransform bg = Stretch("Background", transform);
            RawImage scene = bg.gameObject.AddComponent<RawImage>();
            scene.texture = MenuBackdrop.Scene;
            scene.raycastTarget = true; // still blocks clicks to the world behind
            AspectRatioFitter fitBg = bg.gameObject.AddComponent<AspectRatioFitter>();
            fitBg.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent; // cover the screen, like ScaleAndCrop
            fitBg.aspectRatio = MenuBackdrop.Scene != null ? MenuBackdrop.Scene.width / (float)MenuBackdrop.Scene.height : 16f / 9f;
            Image veil = Fill(Stretch("Veil", transform), new Color(0f, 0f, 0f, 0.6f));
            veil.raycastTarget = false;
            Image header = Fill(Box("Header", transform, 40, 26, 1200, 112), HeaderInk);
            header.raycastTarget = false;
            Label(Box("Title", transform, 60, 30, 1100, 70), "CHARACTER ROSTER", 48, Bone, TextAnchor.MiddleLeft);
            subtitle = Label(Box("Subtitle", transform, 62, 96, 1200, 34), "", 22, UiSkin.BoneDim, TextAnchor.MiddleLeft, FontStyle.Italic);

            // ---- preview (middle)
            previewFrame = Box("PreviewFrame", transform, 680, 150, 560, 700);
            ApplyLacquer(Fill(previewFrame, Frame));
            Outline(previewFrame);
            bigPreview = Instantiate(previewTemplate, previewFrame, false).GetComponent<UICharacterPreview>();
            bigPreview.name = "Preview";
            emptyLabel = Label(Box("Empty", previewFrame, 40, 280, 480, 140), "No crew members yet.\nClick CREATE NEW to make one.", 26, Bone, TextAnchor.MiddleCenter, FontStyle.Normal);
            nameLabel = Label(Box("Name", transform, 680, 862, 560, 44), "", 32, Bone, TextAnchor.MiddleCenter);
            summaryLabel = Label(Box("Summary", transform, 680, 906, 560, 50), "", 19, UiSkin.BoneDim, TextAnchor.UpperCenter, FontStyle.Normal);

            // ---- roster (right)
            RectTransform panel = Box("Roster", transform, 1300, 150, 560, 700);
            ApplyLacquer(Fill(panel, Lacquer));
            Outline(panel);
            Label(Box("Header", panel, 24, 12, 300, 44), "ROSTER", 28, Bone, TextAnchor.MiddleLeft);
            countLabel = Label(Box("Count", panel, 300, 12, 236, 44), "", 20, Gold, TextAnchor.MiddleRight, FontStyle.Normal);

            RectTransform viewport = Box("Viewport", panel, 16, 64, 528, 620);
            Fill(viewport, new Color(0.035f, 0.03f, 0.025f, 1f)); // opaque: nothing of the backdrop under the rows (D8)
            viewport.gameObject.AddComponent<RectMask2D>();
            listContent = Stretch("Content", viewport);
            listContent.anchorMin = new Vector2(0f, 1f);
            listContent.anchorMax = new Vector2(1f, 1f);
            listContent.pivot = new Vector2(0.5f, 1f);
            listContent.sizeDelta = new Vector2(0f, 0f);
            VerticalLayoutGroup v = listContent.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = 10f;
            v.padding = new RectOffset(6, 6, 6, 6);
            v.childControlHeight = true; v.childControlWidth = true;
            v.childForceExpandHeight = false; v.childForceExpandWidth = true;
            ContentSizeFitter fit = listContent.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll = panel.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = listContent;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40f;

            createButton = MakeButton("CreateNew", 1300, 870, 270, 64, "CREATE NEW", 24, UiSkin.Body(UiTone.Gold));
            createButton.onClick.AddListener(() => { if (CreateNew != null) CreateNew(); });
            deleteButton = MakeButton("Delete", 1590, 870, 270, 64, "DELETE", 24, UiSkin.Body(UiTone.Blood));
            deleteText = deleteButton.GetComponentInChildren<Text>();
            deleteButton.onClick.AddListener(OnDelete);

            // ---- bottom
            proceedButton = MakeButton("Proceed", 760, 966, 400, 80, "PROCEED", 30, UiSkin.Body(UiTone.Red)); // #54140E under a #DB5C3D rule (A22)
            proceedButton.onClick.AddListener(() => { if (CharacterRoster.Count > 0 && Proceed != null) Proceed(); });
            backButton = MakeButton("Back", 60, 970, 260, 70, "BACK", 24, UiSkin.Body(UiTone.Gold));
            backButton.onClick.AddListener(() => { if (Back != null) Back(); });
        }

        // ---------------------------------------------------------------- state

        /// <summary>Opens the roster for SINGLEPLAYER or MULTIPLAYER (LAN); the selected crew member is previewed.</summary>
        public void Show(bool multiplayer)
        {
            Multiplayer = multiplayer;
            CharacterEditor.EnsureEventSystem();
            gameObject.SetActive(true);
            subtitle.text = multiplayer ? "Multiplayer: choose who you bring to the store." : "Singleplayer: choose who works today's shift.";
            Refresh();
            // A gamepad starts on PROCEED (or CREATE NEW with an empty roster), so A works at once (D13).
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(CharacterRoster.Count > 0 ? proceedButton.gameObject : createButton.gameObject);
        }

        /// <summary>Rebuilds the list and preview from the saved roster.</summary>
        public void Refresh()
        {
            for (int i = 0; i < entries.Count; i++) if (entries[i] != null) Destroy(entries[i].gameObject);
            entries.Clear();
            for (int i = 0; i < CharacterRoster.Count; i++) entries.Add(MakeEntry(i, CharacterRoster.Get(i)));
            countLabel.text = CharacterRoster.Count == 1 ? "1 crew member" : CharacterRoster.Count + " crew members";
            DisarmDelete();
            UiSkin.ApplyTo(gameObject); // style-guide frames, fonts and button feel, also on new entries
            ShowSelected(); // after ApplyTo, so the selected row and the red / blood buttons keep their own rules
            WireNavigation();
            // A deleted row may have held the selection: move it to a button that still exists.
            EventSystem es = EventSystem.current;
            if (es != null && gameObject.activeInHierarchy && (es.currentSelectedGameObject == null || !es.currentSelectedGameObject.activeInHierarchy))
                es.SetSelectedGameObject(CharacterRoster.Count > 0 ? proceedButton.gameObject : createButton.gameObject);
        }

        /// <summary>
        /// Explicit gamepad / keyboard navigation (D13): up and down walk the roster rows, then CREATE NEW and DELETE
        /// under them; left from the list goes to PROCEED; PROCEED sits between BACK and CREATE NEW along the bottom.
        /// </summary>
        void WireNavigation()
        {
            Button firstRow = entries.Count > 0 ? entries[0] : null;
            Button lastRow = entries.Count > 0 ? entries[entries.Count - 1] : null;
            int sel = CharacterRoster.SelectedIndex;
            Button selectedRow = sel >= 0 && sel < entries.Count ? entries[sel] : firstRow;
            for (int i = 0; i < entries.Count; i++)
                SetNav(entries[i], i > 0 ? entries[i - 1] : null, i < entries.Count - 1 ? entries[i + 1] : createButton, proceedButton, null);
            SetNav(createButton, lastRow, proceedButton, proceedButton, deleteButton);
            SetNav(deleteButton, lastRow, proceedButton, createButton, null);
            SetNav(proceedButton, selectedRow != null ? selectedRow : createButton, null, backButton, createButton);
            SetNav(backButton, proceedButton, null, null, proceedButton);
        }

        static void SetNav(Selectable s, Selectable up, Selectable down, Selectable left, Selectable right)
        {
            if (s == null) return;
            Navigation n = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = up, selectOnDown = down, selectOnLeft = left, selectOnRight = right };
            s.navigation = n;
        }

        /// <summary>Scrolls the list so a row reached with the gamepad is in view (a ScrollRect doesn't follow the selection).</summary>
        void KeepSelectedRowVisible()
        {
            EventSystem es = EventSystem.current;
            GameObject go = es != null ? es.currentSelectedGameObject : null;
            if (go == null || scroll == null || go.transform.parent != listContent) return;
            RectTransform row = (RectTransform)go.transform;
            RectTransform view = scroll.viewport;
            float top = -(row.localPosition.y + row.rect.height * (1f - row.pivot.y)); // the row's top, measured down from the content's top
            float bottom = top + row.rect.height;
            float scrollY = listContent.anchoredPosition.y;
            float viewH = view.rect.height;
            if (top < scrollY) scrollY = top - 6f;
            else if (bottom > scrollY + viewH) scrollY = bottom - viewH + 6f;
            else return;
            float maxY = Mathf.Max(0f, listContent.rect.height - viewH);
            listContent.anchoredPosition = new Vector2(listContent.anchoredPosition.x, Mathf.Clamp(scrollY, 0f, maxY));
        }

        public void Select(int i)
        {
            CharacterRoster.Select(i);
            DisarmDelete();
            ShowSelected();
        }

        void ShowSelected()
        {
            int sel = CharacterRoster.SelectedIndex;
            CharacterAppearance look = CharacterRoster.Get(sel);
            bool any = look != null;
            bigPreview.gameObject.SetActive(any);
            emptyLabel.gameObject.SetActive(!any);
            if (any) CharacterLook.Apply(bigPreview, look, library);
            nameLabel.text = any ? CharacterRoster.DisplayName(look) : "";
            summaryLabel.text = any ? Summary(look) : "";
            proceedButton.interactable = any;
            deleteButton.interactable = any;
            UiSkin.StyleButton(proceedButton, UiSkin.Body(UiTone.Red), UiSkin.Rule(UiTone.Red));
            UiSkin.StyleButton(deleteButton, UiSkin.Body(UiTone.Blood), UiSkin.Rule(UiTone.Blood));
            for (int i = 0; i < entries.Count; i++)
            {
                bool on = i == sel;
                UiSkin.StyleButton(entries[i], on ? SelectedFill : UiSkin.Body(UiTone.Gold), on ? UiSkin.GoldBright : UiSkin.GoldRule, UiButtonSet.Menu);
                Text t = entries[i].transform.Find("Name").GetComponent<Text>();
                t.color = on ? UiSkin.GoldBright : Bone;
            }
        }

        static string Summary(CharacterAppearance a)
        {
            return string.Format("{0} · {1} eyes · {2} skin\n{3} {4} · {5}",
                CharacterAppearance.Label(a.body), CharacterAppearance.Label(a.eyes), CharacterAppearance.Label(a.skin),
                CharacterAppearance.Label(a.hairColor), CharacterAppearance.Label(a.hairStyle), CharacterAppearance.Label(a.facialHair));
        }

        /// <summary>DELETE asks once more ("CONFIRM DELETE" for 3 s) so a crew member isn't lost to one stray click.</summary>
        void OnDelete()
        {
            if (CharacterRoster.Count == 0) return;
            if (Time.unscaledTime > deleteArmedUntil)
            {
                deleteArmedUntil = Time.unscaledTime + 3f;
                deleteText.text = "CONFIRM DELETE";
                return;
            }
            CharacterRoster.Delete(CharacterRoster.SelectedIndex);
            Refresh();
        }

        void DisarmDelete()
        {
            deleteArmedUntil = -1f;
            if (deleteText != null) deleteText.text = "DELETE";
        }

        /// <summary>DELETE pressed once and then left: it goes back to DELETE after 3 s.</summary>
        public bool DeleteArmed { get { return Time.unscaledTime <= deleteArmedUntil; } }

        void Update()
        {
            if (deleteArmedUntil > 0f && Time.unscaledTime > deleteArmedUntil) DisarmDelete();
            KeepSelectedRowVisible();
        }

        // ---------------------------------------------------------------- roster entries

        Button MakeEntry(int index, CharacterAppearance look)
        {
            RectTransform rt = new GameObject("Crew_" + index, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(listContent, false);
            rt.gameObject.AddComponent<LayoutElement>().preferredHeight = 110f;
            Image bg = Fill(rt, Color.white);
            Button b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = bg;
            b.onClick.AddListener(() => Select(index));
            Outline(rt);

            RectTransform shot = Box("Headshot", rt, 10, 8, 94, 94);
            Fill(shot, Frame);
            shot.gameObject.AddComponent<RectMask2D>();
            Headshot(shot, look);

            Text name = Label(Box("Name", rt, 122, 0, 380, 110), CharacterRoster.DisplayName(look), 28, Bone, TextAnchor.MiddleLeft);
            name.name = "Name";
            // Hover blends toward the rule (a white image under the tint, so hover can brighten the dark body).
            UiSkin.StyleButton(b, UiSkin.Body(UiTone.Gold), UiSkin.GoldRule, UiButtonSet.Menu);
            return b;
        }

        static readonly string[] HeadSlots = { "Head", "HairBack", "HairFront" };

        /// <summary>
        /// A headshot: a copy of the editor's preview dressed in the look, zoomed and centred on the head and hair,
        /// then flattened into one layer (its parts' own sorting canvases would draw past the list's clipping).
        /// </summary>
        void Headshot(RectTransform box, CharacterAppearance look)
        {
            RectTransform holder = new GameObject("Holder", typeof(RectTransform)).GetComponent<RectTransform>();
            holder.SetParent(box, false);
            holder.anchorMin = holder.anchorMax = holder.pivot = new Vector2(0.5f, 0.5f);
            holder.anchoredPosition = Vector2.zero;

            UICharacterPreview p = Instantiate(previewTemplate, holder, false).GetComponent<UICharacterPreview>();
            RectTransform prt = (RectTransform)p.transform;
            prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 0.5f);
            prt.anchoredPosition = Vector2.zero;
            CharacterLook.Apply(p, look, library);

            // Head + hair extent in the preview's own space.
            bool any = false;
            Vector2 min = Vector2.zero, max = Vector2.zero;
            Vector3[] corners = new Vector3[4];
            for (int i = 0; i < HeadSlots.Length; i++)
            {
                Image img = p.Part(HeadSlots[i]);
                if (img == null || !img.enabled || img.sprite == null) continue;
                img.rectTransform.GetWorldCorners(corners);
                for (int k = 0; k < 4; k++)
                {
                    Vector2 c = prt.InverseTransformPoint(corners[k]);
                    if (!any) { min = max = c; any = true; }
                    else { min = Vector2.Min(min, c); max = Vector2.Max(max, c); }
                }
            }
            if (any)
            {
                Vector2 size = max - min;
                float scale = 86f / Mathf.Max(1f, Mathf.Max(size.x, size.y));
                holder.localScale = Vector3.one * scale;
                prt.localPosition = -(Vector3)((min + max) * 0.5f);
            }

            // Flatten: every visible part straight under the preview root, in draw order, no sorting canvases.
            List<KeyValuePair<int, Image>> drawn = new List<KeyValuePair<int, Image>>();
            foreach (UICharacterPreview.NamedImage part in p.parts)
            {
                if (part.image == null) continue;
                Canvas c = part.image.GetComponent<Canvas>();
                int order = c != null ? c.sortingOrder : CharacterLook.OrderOf(part.slot);
                if (c != null) DestroyImmediate(c);
                if (part.image.enabled) drawn.Add(new KeyValuePair<int, Image>(order, part.image));
            }
            drawn.Sort((a, b) => a.Key.CompareTo(b.Key));
            for (int i = 0; i < drawn.Count; i++)
            {
                drawn[i].Value.transform.SetParent(prt, true);
                drawn[i].Value.transform.SetAsLastSibling();
            }
        }

        // ---------------------------------------------------------------- UI helpers (as CharacterPipelineBuilder)

        static RectTransform Stretch(string name, Transform parent)
        {
            RectTransform rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            return rt;
        }

        /// <summary>Rect in 1920x1080 top-left coordinates.</summary>
        static RectTransform Box(string name, Transform parent, float x, float y, float w, float h)
        {
            RectTransform rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        static Image Fill(RectTransform rt, Color c)
        {
            Image img = rt.gameObject.AddComponent<Image>();
            img.color = c;
            return img;
        }

        /// <summary>The aged-lacquer grain of UiSkin panels on a uGUI panel.</summary>
        static void ApplyLacquer(Image img)
        {
            img.sprite = UiSkin.PanelSprite;
            img.type = Image.Type.Simple;
        }

        static void Outline(RectTransform rt)
        {
            Outline o = rt.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0.36f, 0.27f, 0.15f);
            o.effectDistance = new Vector2(3, -3);
        }

        Text Label(RectTransform rt, string text, int size, Color color, TextAnchor anchor, FontStyle style = FontStyle.Bold)
        {
            Text t = rt.gameObject.AddComponent<Text>();
            t.font = font; t.text = text; t.fontSize = size; t.color = color; t.alignment = anchor; t.fontStyle = style;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        Button MakeButton(string name, float x, float y, float w, float h, string text, int size, Color bg)
        {
            RectTransform rt = Box(name, transform, x, y, w, h);
            Image img = Fill(rt, Color.white);
            Button b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            Outline(rt);
            RectTransform lt = Stretch("Label", rt);
            Label(lt, text, size, Bone, TextAnchor.MiddleCenter);
            UiSkin.StyleButton(b, bg, UiSkin.GoldRule); // the IMGUI button's tint, ease, press and focus (A16, A22)
            return b;
        }
    }
}
