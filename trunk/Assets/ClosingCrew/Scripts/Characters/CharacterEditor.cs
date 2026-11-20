using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace ClosingCrew
{
    /// <summary>
    /// Canvas UI character editor (Character Generator Pipeline). Submenus: Body, Eye Color, Skin Color,
    /// Hair Style, Hair Color, Facial Hair. Every option button shows a preview of its element; the
    /// store uniform (red short-sleeved shirt, khaki pants) is shown locked and cannot be changed.
    /// Edits apply live to the full-body preview and to a bound in-world CharacterRig, and Save persists them.
    /// </summary>
    public class CharacterEditor : MonoBehaviour
    {
        public enum Category { Body, EyeColor, SkinColor, HairStyle, HairColor, FacialHair }

        [Serializable]
        public class OptionButton
        {
            public Category category;
            public int value;
            public Button button;
            public Image frame;
            [Tooltip("Preview layers inside the button: back, base, front, overlay.")]
            public Image back, baseImage, front, overlay;
        }

        [Serializable]
        public class Submenu
        {
            public Category category;
            public Button tab;
            public GameObject panel;
            public Text selectionLabel;
        }

        public CharacterPartLibrary library;
        public UICharacterPreview preview;
        [Tooltip("Optional in-world character that follows every edit.")]
        public CharacterRig target;
        public int playerSlot;
        public CharacterAppearance appearance = new CharacterAppearance();
        public List<Submenu> submenus = new List<Submenu>();
        public List<OptionButton> options = new List<OptionButton>();
        public Text summaryLabel;
        [Tooltip("The crew member's name (saved with the look by EXPORT).")]
        public InputField nameField;
        public float buttonPreviewPixelsPerUnit = 260f;

        public static readonly Color Selected = new Color(0.89f, 0.75f, 0.42f);
        public static readonly Color Unselected = new Color(0.36f, 0.27f, 0.15f);
        public static readonly Color TabTextActive = new Color(0.08f, 0.06f, 0.04f);
        public static readonly Color TabTextIdle = new Color(0.91f, 0.85f, 0.69f);

        public Category ActiveCategory { get; private set; }
        /// <summary>True once the current edits have been saved (Close then keeps them).</summary>
        public bool Saved { get; private set; }

        CharacterAppearance snapshot;
        public event Action<CharacterAppearance> AppearanceChanged;
        /// <summary>Raised by CLOSE (the main menu returns to itself).</summary>
        public event Action Closed;
        /// <summary>
        /// When set (the main menu's Character Editor), EXPORT hands the character here (the roster) instead of
        /// saving it to <see cref="playerSlot"/>.
        /// </summary>
        public Action<CharacterAppearance> exportTo;

        /// <summary>
        /// Starts one new character for a player slot (the main menu's Character Editor): the default look, no name,
        /// nothing bound in the world. EXPORT saves it as that slot's crew member.
        /// </summary>
        public void BeginNew(int slot)
        {
            playerSlot = slot;
            target = null;
            appearance = CharacterAppearance.Presets[0].Clone();
            appearance.characterName = "";
            snapshot = appearance.Clone();
            Saved = false;
            ShowSubmenu((int)Category.EyeColor);
            Refresh();
        }

        void Awake()
        {
            EnsureEventSystem();
            CharacterAppearance saved;
            if (target != null) appearance = target.appearance.Clone();
            else if (CharacterAppearance.TryLoad(playerSlot, out saved)) appearance = saved;
            snapshot = appearance.Clone();
            ShowSubmenu((int)Category.EyeColor);
            Refresh();
        }

        /// <summary>Points the editor at an in-world crew member (its current look becomes the starting point).</summary>
        public void Bind(CharacterRig rig, int slot)
        {
            target = rig;
            playerSlot = slot;
            if (rig != null) appearance = rig.appearance.Clone();
            snapshot = appearance.Clone();
            Saved = false;
            Refresh();
        }

        public static void EnsureEventSystem()
        {
            if (EventSystem.current != null) return;
            GameObject es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();
        }

        // ---------------------------------------------------------------- button callbacks (wired in the prefab)

        public void ShowSubmenu(int category)
        {
            ActiveCategory = (Category)category;
            for (int i = 0; i < submenus.Count; i++)
            {
                bool on = (int)submenus[i].category == category;
                if (submenus[i].panel != null) submenus[i].panel.SetActive(on);
                if (on) SelectFirstOption(submenus[i].category);
                if (submenus[i].tab != null)
                {
                    Image img = submenus[i].tab.targetGraphic as Image;
                    if (img != null) img.color = on ? Selected : Unselected;
                    Text label = submenus[i].tab.GetComponentInChildren<Text>(true);
                    if (label != null) label.color = on ? TabTextActive : TabTextIdle; // dark ink on the gold active tab
                }
            }
        }

        /// <summary>Keyboard / gamepad navigation starts on the selected option of the open submenu (eval S-U2).</summary>
        void SelectFirstOption(Category c)
        {
            if (EventSystem.current == null || !Application.isPlaying) return;
            OptionButton o = options.Find(x => x.category == c && x.value == ValueOf(c)) ?? options.Find(x => x.category == c);
            if (o != null && o.button != null) EventSystem.current.SetSelectedGameObject(o.button.gameObject);
        }

        public void SelectBody(int v) { appearance.body = (BodyType)v; Changed(); }
        public void SelectEyeColor(int v) { appearance.eyes = (EyeColor)v; Changed(); }
        public void SelectSkinColor(int v) { appearance.skin = (SkinColor)v; Changed(); }
        public void SelectHairStyle(int v) { appearance.hairStyle = (HairStyle)v; Changed(); }
        public void SelectHairColor(int v) { appearance.hairColor = (HairColor)v; Changed(); }
        public void SelectFacialHair(int v) { appearance.facialHair = (FacialHairStyle)v; Changed(); }

        public void Randomize()
        {
            string keepName = appearance.characterName; // a random look, the same crew member
            appearance = CharacterAppearance.Random(new System.Random(Environment.TickCount));
            appearance.characterName = keepName;
            Changed();
        }

        /// <summary>The name field's value (wired to its On Value Changed in the prefab).</summary>
        public void SetCharacterName(string value)
        {
            string clean = CharacterAppearance.CleanName(value);
            if (clean == (appearance.characterName ?? "")) return;
            appearance.characterName = clean;
            Changed();
        }

        /// <summary>EXPORT: saves the look and name for this player slot (GDD: player details persist) and applies it.</summary>
        public void SaveAndApply()
        {
            if (nameField != null) appearance.characterName = CharacterAppearance.CleanName(nameField.text); // what's typed is what's saved
            if (exportTo != null) exportTo(appearance.Clone());
            else appearance.Save(playerSlot);
            if (target != null) target.ApplyAppearance(appearance);
            snapshot = appearance.Clone();
            Saved = true;
        }

        /// <summary>Closes the editor. Unsaved edits are reverted on the bound character (eval D6).</summary>
        public void Close()
        {
            if (!Saved && snapshot != null && !snapshot.SameAs(appearance))
            {
                appearance = snapshot.Clone();
                if (target != null) target.ApplyAppearance(appearance);
                Refresh();
            }
            gameObject.SetActive(false);
            if (Closed != null) Closed();
        }

        public void Select(Category c, int v)
        {
            switch (c)
            {
                case Category.Body: SelectBody(v); break;
                case Category.EyeColor: SelectEyeColor(v); break;
                case Category.SkinColor: SelectSkinColor(v); break;
                case Category.HairStyle: SelectHairStyle(v); break;
                case Category.HairColor: SelectHairColor(v); break;
                default: SelectFacialHair(v); break;
            }
        }

        void Changed()
        {
            Saved = false;
            if (target != null) target.ApplyAppearance(appearance);
            Refresh();
            if (AppearanceChanged != null) AppearanceChanged(appearance);
        }

        // ---------------------------------------------------------------- drawing

        public int ValueOf(Category c)
        {
            switch (c)
            {
                case Category.Body: return (int)appearance.body;
                case Category.EyeColor: return (int)appearance.eyes;
                case Category.SkinColor: return (int)appearance.skin;
                case Category.HairStyle: return (int)appearance.hairStyle;
                case Category.HairColor: return (int)appearance.hairColor;
                default: return (int)appearance.facialHair;
            }
        }

        public static string LabelOf(Category c, int v)
        {
            switch (c)
            {
                case Category.Body: return CharacterAppearance.Label((BodyType)v);
                case Category.EyeColor: return CharacterAppearance.Label((EyeColor)v);
                case Category.SkinColor: return CharacterAppearance.Label((SkinColor)v);
                case Category.HairStyle: return CharacterAppearance.Label((HairStyle)v);
                case Category.HairColor: return CharacterAppearance.Label((HairColor)v);
                default: return CharacterAppearance.Label((FacialHairStyle)v);
            }
        }

        public void Refresh()
        {
            if (nameField != null && nameField.text != (appearance.characterName ?? ""))
                nameField.SetTextWithoutNotify(appearance.characterName ?? "");
            if (library == null) return;
            if (preview != null) CharacterLook.Apply(preview, appearance, library);
            for (int i = 0; i < options.Count; i++) DrawOption(options[i]);
            for (int i = 0; i < submenus.Count; i++)
                if (submenus[i].selectionLabel != null)
                    submenus[i].selectionLabel.text = LabelOf(submenus[i].category, ValueOf(submenus[i].category));
            if (summaryLabel != null)
                summaryLabel.text = string.Format("{0} · {1} eyes · {2} skin\n{3} {4} · {5}",
                    LabelOf(Category.Body, ValueOf(Category.Body)), LabelOf(Category.EyeColor, ValueOf(Category.EyeColor)),
                    LabelOf(Category.SkinColor, ValueOf(Category.SkinColor)), LabelOf(Category.HairColor, ValueOf(Category.HairColor)),
                    LabelOf(Category.HairStyle, ValueOf(Category.HairStyle)), LabelOf(Category.FacialHair, ValueOf(Category.FacialHair)));
        }

        void Layer(Image img, Sprite s, Color c)
        {
            if (img == null) return;
            UICharacterPreview.FitImage(img, s, buttonPreviewPixelsPerUnit);
            img.color = c;
        }

        /// <summary>Hair-shaped previews use the current hair colour unless it nearly matches the skin, in which
        /// case a contrasting colour is used so Bald, Shaved and Receding stay distinguishable (eval D7c).</summary>
        static Color ReadableHair(Color hair, Color skin)
        {
            if (Mathf.Abs(hair.grayscale - skin.grayscale) >= 0.22f) return hair;
            return skin.grayscale > 0.45f ? new Color(0.12f, 0.1f, 0.09f) : new Color(0.85f, 0.8f, 0.7f);
        }

        void DrawOption(OptionButton o)
        {
            if (o.frame != null) o.frame.color = ValueOf(o.category) == o.value ? Selected : Unselected;
            Color skin = library.Skin(appearance.skin);
            Color hair = ReadableHair(library.Hair(appearance.hairColor), skin);
            Sprite head = library.Get("head");
            switch (o.category)
            {
                case Category.Body:
                    Layer(o.back, null, Color.white);
                    Layer(o.baseImage, library.Get(o.value == (int)BodyType.Female ? "torso_f" : "torso_m"), Color.white);
                    Layer(o.front, null, Color.white);
                    Layer(o.overlay, null, Color.white);
                    break;
                case Category.EyeColor:
                    Layer(o.back, null, Color.white);
                    Layer(o.baseImage, library.Get("eye_preview"), Color.white);
                    Layer(o.front, library.Get("iris_preview"), library.Eye((EyeColor)o.value));
                    Layer(o.overlay, null, Color.white);
                    break;
                case Category.SkinColor:
                    Layer(o.back, null, Color.white);
                    Layer(o.baseImage, head, library.Skin((SkinColor)o.value));
                    Layer(o.front, null, Color.white);
                    Layer(o.overlay, null, Color.white);
                    break;
                case Category.HairStyle:
                    Layer(o.back, library.Get(CharacterPartLibrary.HairBackSprite((HairStyle)o.value)), hair);
                    Layer(o.baseImage, head, skin);
                    Layer(o.front, library.Get(CharacterPartLibrary.HairFrontSprite((HairStyle)o.value)), hair);
                    Layer(o.overlay, null, Color.white);
                    break;
                case Category.HairColor:
                    HairStyle style = appearance.hairStyle == HairStyle.Bald || appearance.hairStyle == HairStyle.Shaved ? HairStyle.CrewCut : appearance.hairStyle;
                    Color c = library.Hair((HairColor)o.value);
                    Layer(o.back, library.Get(CharacterPartLibrary.HairBackSprite(style)), c);
                    Layer(o.baseImage, head, skin);
                    Layer(o.front, library.Get(CharacterPartLibrary.HairFrontSprite(style)), c);
                    Layer(o.overlay, null, Color.white);
                    break;
                default:
                    Layer(o.back, null, Color.white);
                    Layer(o.baseImage, head, skin);
                    Layer(o.front, library.Get(CharacterPartLibrary.FacialSprite((FacialHairStyle)o.value)), hair);
                    Layer(o.overlay, null, Color.white);
                    break;
            }
        }
    }
}
