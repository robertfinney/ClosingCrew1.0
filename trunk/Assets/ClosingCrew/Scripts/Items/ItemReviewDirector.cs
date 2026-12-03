using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ClosingCrew
{
    /// <summary>
    /// Human-review harness for the ItemReview scene (Item Generator Pipeline). Rows top to bottom: one per product (its
    /// three variants side by side), then the weapons (two rows of three), then the armor; no row is wider than
    /// <see cref="MaxPerRow"/>, so the whole lineup fits the overview. Each item stands on the lot with its UI icon in a
    /// HUD slot frame to its left and a label plate (ID, name, key stats) under it. On the right: a crew dummy
    /// (Character1) that wears the equipped weapon and armor, a cart loaded with two boxes and a customer holding the
    /// basket. Tab / Shift+Tab or the arrow keys select, E equips the selected weapon or armor on the dummy, U plays Use,
    /// P plays Pickup, O toggles the overview, G the game zoom (ortho 12); mouse wheel zooms, Z resets the zoom.
    /// Slot frames, plates, the cart and the basket use runtime sprites and materials (UiSkin, Art), so they are built
    /// in <see cref="BuildDecor"/> rather than saved in the scene.
    /// </summary>
    public class ItemReviewDirector : MonoBehaviour
    {
        /// <summary>Review camera rotation (the game's isometric view).</summary>
        public static readonly Quaternion ViewRotation = Quaternion.Euler(40f, 45f, 0f);
        public const float ColumnPitch = 2.3f;   // screen units between items in a row
        public const float RowPitch = 1.45f;     // screen units between rows
        /// <summary>Most items in one review row: a product's three variants. Longer groups (the weapons) wrap.</summary>
        public const int MaxPerRow = 3;

        /// <summary>Review rows for the whole catalog: one per shelf product, then the weapons, the armor and the
        /// single-variant items, each wrapped at <see cref="MaxPerRow"/> (LEV-65: no longer a fixed 11).</summary>
        public static int Rows
        {
            get
            {
                return ItemCatalog.Products.Length + Wrapped(ItemCatalog.Weapons.Length) + Wrapped(ItemCatalog.Armor.Length) + Wrapped(ItemCatalog.Items.Length);
            }
        }

        static int Wrapped(int n) { return (n + MaxPerRow - 1) / MaxPerRow; }

        /// <summary>Overview camera size that fits every row (the 11-row lineup used 8.6).</summary>
        public static float OverviewSizeFor(int rows) { return Mathf.Max(8.6f, rows * RowPitch * 0.5f + 1.6f); }

        public List<ItemVisual> items = new List<ItemVisual>();
        public Camera reviewCamera;
        [Tooltip("Crew dummy (Character1) that E dresses in the selected weapon or armor.")]
        public GameObject dummy;
        [Tooltip("Customer body (Enemy1, the customers' body) that holds the basket.")]
        public GameObject customer;
        public Sprite basketSprite;
        [Tooltip("Where the review cart (with two boxes) is spawned.")]
        public Transform cartSpot;

        public float cameraDistance = 30f;
        public float reviewOrthoSize = 2.4f;
        public float minOrthoSize = 1.2f;
        public float maxOrthoSize = 10f;
        public float overviewOrthoSize = 8.6f;
        [Range(0.01f, 0.5f)] public float zoomPerNotch = 0.12f;
        [Tooltip("The prototype's in-game camera size (G): loot must read at the scale players see.")]
        public float gameplayOrthoSize = 12f;

        readonly List<List<int>> rows = new List<List<int>>();
        readonly List<string> rowNames = new List<string>();
        readonly List<string> log = new List<string>();
        readonly List<SpriteRenderer> slotFrames = new List<SpriteRenderer>();
        readonly List<SpriteRenderer> plateFrames = new List<SpriteRenderer>();
        int current;
        bool overview, gameplayZoom, focusDummy;
        float targetOrthoSize = -1f;
        GameObject decor;
        ShoppingCart cart;
        GearMount equippedWeapon, equippedArmor;
        GUIStyle style;

        public ItemVisual Current { get { return items.Count > 0 ? items[current] : null; } }
        public int CurrentIndex { get { return current; } }
        public GearMount EquippedWeapon { get { return equippedWeapon; } }
        public GearMount EquippedArmor { get { return equippedArmor; } }
        public ShoppingCart Cart { get { return cart; } }
        public CharacterRig DummyRig { get { return dummy != null ? dummy.GetComponentInChildren<CharacterRig>() : null; } }
        public CharacterRig CustomerRig { get { return customer != null ? customer.GetComponentInChildren<CharacterRig>() : null; } }

        // ---------------------------------------------------------------- layout (shared with the builder and captures)

        static Vector3 Right { get { return Quaternion.Euler(0f, 45f, 0f) * Vector3.right; } }
        static Vector3 Forward { get { return Quaternion.Euler(0f, 45f, 0f) * Vector3.forward; } }

        /// <summary>Ground point that the review camera shows at screen offset (x, y) from the grid centre.</summary>
        public static Vector3 Ground(float screenX, float screenY)
        {
            return Right * screenX + Forward * (screenY / Mathf.Sin(40f * Mathf.Deg2Rad));
        }

        /// <summary>Ground position of an item: row 0 (top) .. Rows - 1, column 0 .. MaxPerRow - 1 (rows are left-aligned).</summary>
        public static Vector3 GridPosition(int row, int col)
        {
            return Ground((col - 2.5f) * ColumnPitch + 0.45f, ((Rows - 1) * 0.5f - row) * RowPitch);
        }

        public static Vector3 DummyPosition { get { return Ground(4.2f, 2.6f); } }
        public static Vector3 CartPosition { get { return Ground(3.4f, -2.2f); } }
        public static Vector3 CustomerPosition { get { return Ground(5.8f, -2.0f); } }

        /// <summary>Row of an item: one per shelf product (its base ID), then "Weapons", "Armor" and "Items" (the
        /// single-variant crafting and merchant items).</summary>
        public static string RowKey(ItemDefinition d)
        {
            if (d == null) return "";
            if (d.kind == ItemKind.Product)
            {
                ItemCatalog.ProductEntry e = ItemCatalog.Product(d.baseId);
                return e != null && e.single ? "Items" : d.baseId;
            }
            return d.kind == ItemKind.Weapon ? "Weapons" : "Armor";
        }

        static string RowLabel(ItemDefinition d)
        {
            if (d == null) return "";
            if (d.kind != ItemKind.Product || RowKey(d) == "Items") return RowKey(d).ToUpperInvariant();
            ProductDef p = d.Product;
            return (p != null ? p.name : d.baseId).ToUpperInvariant();
        }

        /// <summary>One review row: its items (indices into the review order), a file-safe name and a label.</summary>
        public class Row
        {
            public string name;
            public string label;
            public readonly List<int> items = new List<int>();
        }

        /// <summary>
        /// The review rows of items in review order (shared with the builder and the captures): a new row for every
        /// product and every <see cref="MaxPerRow"/> items, so the 6 weapons wrap to "WEAPONS" and "WEAPONS (2)".
        /// </summary>
        public static List<Row> Layout(IList<ItemDefinition> defs)
        {
            List<Row> result = new List<Row>();
            string last = null;
            int part = 0;
            for (int i = 0; i < defs.Count; i++)
            {
                string key = RowKey(defs[i]);
                Row cur = result.Count > 0 ? result[result.Count - 1] : null;
                if (cur == null || key != last || cur.items.Count >= MaxPerRow)
                {
                    part = key == last ? part + 1 : 1;
                    last = key;
                    cur = new Row
                    {
                        name = part == 1 ? key : key + part,
                        label = part == 1 ? RowLabel(defs[i]) : RowLabel(defs[i]) + " (" + part + ")",
                    };
                    result.Add(cur);
                }
                cur.items.Add(i);
            }
            return result;
        }

        void Awake() { BuildRows(); }

        void BuildRows()
        {
            rows.Clear();
            rowNames.Clear();
            List<ItemDefinition> defs = new List<ItemDefinition>();
            for (int i = 0; i < items.Count; i++) defs.Add(items[i] != null ? items[i].definition : null);
            foreach (Row r in Layout(defs))
            {
                rows.Add(r.items);
                rowNames.Add(r.label);
            }
        }

        void Start()
        {
            BuildDecor();
            targetOrthoSize = Mathf.Clamp(reviewOrthoSize, minOrthoSize, maxOrthoSize);
            overviewOrthoSize = Mathf.Max(overviewOrthoSize, OverviewSizeFor(rows.Count));
            maxOrthoSize = Mathf.Max(maxOrthoSize, overviewOrthoSize);
            if (dummy != null)
            {
                CrewMemberInput ci = dummy.GetComponent<CrewMemberInput>();
                if (ci != null) ci.inputMode = CrewMemberInput.InputMode.None;
            }
            Select(0);
        }

        // ---------------------------------------------------------------- decor: slot frames, label plates, cart, basket

        /// <summary>
        /// Builds the runtime parts of the scene: each item's HUD slot frame with its icon and its label plate, the row
        /// labels, the cart with two boxes and the customer's basket. Safe to call again (the old decor is replaced);
        /// the capture tool calls it in edit mode.
        /// </summary>
        public void BuildDecor()
        {
            if (rows.Count == 0) BuildRows();
            if (decor != null) DestroyObj(decor);
            if (cart != null) DestroyObj(cart.gameObject);
            slotFrames.Clear();
            plateFrames.Clear();
            decor = new GameObject("Review Decor (runtime)");
            if (!Application.isPlaying) decor.hideFlags = HideFlags.DontSave; // capture tool: never saved into the scene
            decor.transform.SetParent(transform, false);

            for (int i = 0; i < items.Count; i++)
            {
                ItemVisual v = items[i];
                if (v == null) { slotFrames.Add(null); plateFrames.Add(null); continue; }
                ItemDefinition d = v.definition;
                Vector3 at = v.transform.position;

                // UI icon on a HUD slot frame (UiSkin), left of the world sprite.
                const float slot = 0.62f;
                Transform slotRoot = Card("Slot " + (d != null ? d.id : v.name), at, -0.95f, 0.36f);
                Quad(slotRoot, "Fill", UiSkin.PanelSprite, new Vector2(slot, slot), new Color(0.1f, 0.08f, 0.06f, 0.92f), 0, 0f);
                SpriteRenderer icon = Quad(slotRoot, "Icon", d != null ? d.icon : null, new Vector2(slot * 0.84f, slot * 0.84f), Color.white, 1, 0f);
                icon.transform.localScale = IconScale(icon.sprite, slot * 0.84f);
                SpriteRenderer frame = Quad(slotRoot, "Frame", UiSkin.FrameSprite(UiButtonSet.Hud), new Vector2(slot, slot), UiSkin.Gold, 2, 0f);
                frame.drawMode = SpriteDrawMode.Sliced;
                frame.size = new Vector2(slot, slot);
                slotFrames.Add(frame);

                // Label plate: ID, name, key stats.
                Transform plate = Card("Plate " + (d != null ? d.id : v.name), at, -0.45f, -0.36f);
                Quad(plate, "Fill", UiSkin.PanelSprite, new Vector2(2.15f, 0.56f), new Color(0.08f, 0.065f, 0.05f, 0.94f), 0, 0f);
                SpriteRenderer pf = Quad(plate, "Frame", UiSkin.FrameSprite(UiButtonSet.Hud), new Vector2(2.15f, 0.56f), UiSkin.Gold, 2, 0f);
                pf.drawMode = SpriteDrawMode.Sliced;
                pf.size = new Vector2(2.15f, 0.56f);
                plateFrames.Add(pf);
                Text(plate, Label(d), new Vector3(-1.0f, 0.22f, 0f), 0.105f, UiSkin.Bone, TextAnchor.UpperLeft, UiSkin.BodyFont);
            }

            for (int r = 0; r < rows.Count; r++)
            {
                if (rows[r].Count == 0 || items[rows[r][0]] == null) continue;
                Transform label = Card("Row " + rowNames[r], items[rows[r][0]].transform.position, -1.45f, 0.12f);
                Text(label, "<b>" + rowNames[r] + "</b>", Vector3.zero, 0.16f, UiSkin.GoldBright, TextAnchor.MiddleRight, UiSkin.TitleFont);
            }
            if (dummy != null) Text(Card("Dummy Label", dummy.transform.position, 0f, -0.3f), "CREW DUMMY  (E equips)", Vector3.zero, 0.13f, UiSkin.GoldBright, TextAnchor.UpperCenter, UiSkin.TitleFont);

            // A cart loaded with two boxes (the game's cart, so the review shows its open top and first two boxes).
            if (cartSpot != null)
            {
                cart = ShoppingCart.Spawn(null, cartSpot.position);
                cart.transform.SetParent(decor.transform, true);
                cart.transform.rotation = cartSpot.rotation;
                for (int b = 0; b < 2; b++) cart.Load(ProductBox.Spawn(decor.transform, cartSpot.position));
                Text(Card("Cart Label", cartSpot.position, 0f, -0.3f), "CART  (2 boxes)", Vector3.zero, 0.13f, UiSkin.GoldBright, TextAnchor.UpperCenter, UiSkin.TitleFont);
            }

            ApplyBasket();
            if (customer != null) Text(Card("Customer Label", customer.transform.position, 0f, -0.3f), "CUSTOMER  (basket)", Vector3.zero, 0.13f, UiSkin.GoldBright, TextAnchor.UpperCenter, UiSkin.TitleFont);
            Highlight();
        }

        static void DestroyObj(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
        }

        /// <summary>A camera-facing card at a screen offset from a ground point, lifted toward the camera so the ground
        /// never cuts it (an orthographic view does not move it on screen).</summary>
        Transform Card(string name, Vector3 ground, float screenX, float screenY)
        {
            Transform t = new GameObject(name).transform;
            t.SetParent(decor.transform, false);
            t.rotation = ViewRotation;
            t.position = ground + ViewRotation * new Vector3(screenX, screenY, -1.2f);
            return t;
        }

        static SpriteRenderer Quad(Transform parent, string name, Sprite s, Vector2 size, Color c, int order, float z)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0f, z - order * 0.002f);
            SpriteRenderer r = go.AddComponent<SpriteRenderer>();
            r.sprite = s;
            r.color = c;
            r.sortingOrder = 20 + order;
            if (s != null && order == 0) go.transform.localScale = new Vector3(size.x / s.bounds.size.x, size.y / s.bounds.size.y, 1f);
            return r;
        }

        /// <summary>Scale that fits a sprite inside a square of side size, keeping its aspect.</summary>
        static Vector3 IconScale(Sprite s, float size)
        {
            if (s == null) return Vector3.one;
            float k = size / Mathf.Max(s.bounds.size.x, s.bounds.size.y);
            return new Vector3(k, k, 1f);
        }

        static void Text(Transform parent, string text, Vector3 local, float lineHeight, Color c, TextAnchor anchor, Font font)
        {
            GameObject go = new GameObject("Text");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local + new Vector3(0f, 0f, -0.01f);
            TextMesh tm = go.AddComponent<TextMesh>();
            tm.font = font;
            tm.fontSize = 64;
            tm.characterSize = lineHeight * 10f / 64f;
            tm.anchor = anchor;
            tm.alignment = anchor == TextAnchor.MiddleRight ? TextAlignment.Right : anchor == TextAnchor.UpperCenter ? TextAlignment.Center : TextAlignment.Left;
            tm.richText = true;
            tm.color = c;
            tm.text = text;
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (font != null) mr.sharedMaterial = font.material;
            mr.sortingOrder = 30;
        }

        /// <summary>Plate text: ID, name, then the key stats from the definition.</summary>
        public static string Label(ItemDefinition d)
        {
            if (d == null) return "(missing definition)";
            return "<b>" + d.id + "</b>\n" + d.displayName + "\n" + KeyStats(d);
        }

        public static string KeyStats(ItemDefinition d)
        {
            if (d == null) return "";
            List<string> s = new List<string>();
            switch (d.kind)
            {
                case ItemKind.Product:
                    s.Add("$" + d.price);
                    if (d.heal > 0f) s.Add("Heal " + ItemCatalog.N(d.heal));
                    if (d.tempHp > 0f) s.Add("+" + ItemCatalog.N(d.tempHp) + " temp HP " + ItemCatalog.N(d.tempHpDuration) + "s");
                    if (d.speedBonus > 0f) s.Add("+" + Mathf.RoundToInt(d.speedBonus * 100f) + "% speed " + ItemCatalog.N(d.speedBonusDuration) + "s");
                    if (d.liquor) s.Add("ID");
                    if (d.throwable) s.Add("throw");
                    break;
                case ItemKind.Weapon:
                    s.Add(d.weaponType);
                    s.Add((d.IsFirebomb ? ItemCatalog.N(d.damage) + " dmg/s" : ItemCatalog.N(d.damage) + " dmg"));
                    s.Add("range " + ItemCatalog.N(d.range));
                    if (d.arc > 0f) s.Add(ItemCatalog.N(d.arc) + "°");
                    if (d.cooldown > 0f) s.Add(ItemCatalog.N(d.cooldown) + "s");
                    break;
                case ItemKind.Armor:
                    s.Add("-" + Mathf.RoundToInt(d.damageReduction * 100f) + "% damage taken");
                    s.Add(d.covers.ToString().Replace(", ", "+"));
                    break;
            }
            return string.Join(" · ", s.ToArray());
        }

        void Highlight()
        {
            for (int i = 0; i < slotFrames.Count; i++)
            {
                Color c = i == current ? UiSkin.GoldBright : UiSkin.Gold;
                if (slotFrames[i] != null) slotFrames[i].color = c;
                if (i < plateFrames.Count && plateFrames[i] != null) plateFrames[i].color = c;
            }
        }

        /// <summary>Hangs the basket sprite from the customer's hand (the rig's Item slot).</summary>
        void ApplyBasket()
        {
            CharacterRig rig = CustomerRig;
            if (rig == null || basketSprite == null) return;
            SpriteRenderer r = rig.Part("Item");
            if (r != null && r.sprite == basketSprite) return;
            rig.SetGear("Item", basketSprite);
            Transform t = rig.PartTransform("Item");
            // The basket's pivot is its base: drop it by the handle height so the handle's peak sits in the fist
            // (the fist centre is 0.065 below the Hand_R joint; the peak sits 0.03 above that so the fingers close over it).
            if (t != null) t.localPosition = new Vector3(0.005f, -0.065f + 0.03f - ItemCatalog.BasketHandleHeight, 0f);
        }

        // ---------------------------------------------------------------- selection and actions

        public void Select(int index)
        {
            if (items.Count == 0) return;
            current = (index % items.Count + items.Count) % items.Count;
            overview = false;
            focusDummy = false;
            Highlight();
        }

        int RowOf(int index)
        {
            for (int r = 0; r < rows.Count; r++) if (rows[r].Contains(index)) return r;
            return 0;
        }

        /// <summary>Arrow up / down: the same column in the next row (clamped to that row's length).</summary>
        public void SelectRow(int delta)
        {
            if (rows.Count == 0) return;
            int r = RowOf(current), col = rows[r].IndexOf(current);
            int nr = (r + delta % rows.Count + rows.Count) % rows.Count;
            Select(rows[nr][Mathf.Min(col, rows[nr].Count - 1)]);
        }

        /// <summary>E: shows the selected weapon or armor on the crew dummy. Products are used (U), not equipped.</summary>
        public bool EquipCurrent()
        {
            ItemVisual v = Current;
            GearMount g = v != null ? v.GetComponent<GearMount>() : null;
            if (g == null) { Log((v != null ? v.name : "-") + ": products are used (U), not equipped"); return false; }
            if (g.slot == GearSlot.Weapon) equippedWeapon = g; else equippedArmor = g;
            g.ApplyTo(DummyRig);
            focusDummy = true;
            Log("Dummy equipped " + v.name);
            return true;
        }

        public void PlayUse() { if (Current != null) Current.PlayUse(); }
        public void PlayPickup() { if (Current != null) Current.PlayPickup(); }
        public void ToggleOverview() { overview = !overview; gameplayZoom = false; }
        public void ToggleGameplayZoom() { gameplayZoom = !gameplayZoom; overview = false; }
        public bool Overview { get { return overview; } }
        public bool GameplayZoom { get { return gameplayZoom; } }

        void Log(string m)
        {
            log.Add(m);
            if (log.Count > 4) log.RemoveAt(0);
        }

        void Update()
        {
            Keyboard k = Keyboard.current;
            if (k != null)
            {
                if (k.tabKey.wasPressedThisFrame) Select(current + (k.shiftKey.isPressed ? -1 : 1));
                if (k.rightArrowKey.wasPressedThisFrame) Select(current + 1);
                if (k.leftArrowKey.wasPressedThisFrame) Select(current - 1);
                if (k.downArrowKey.wasPressedThisFrame) SelectRow(1);
                if (k.upArrowKey.wasPressedThisFrame) SelectRow(-1);
                if (k.eKey.wasPressedThisFrame) EquipCurrent();
                if (k.uKey.wasPressedThisFrame) PlayUse();
                if (k.pKey.wasPressedThisFrame) PlayPickup();
                if (k.oKey.wasPressedThisFrame) ToggleOverview();
                if (k.gKey.wasPressedThisFrame) ToggleGameplayZoom();
                if (k.zKey.wasPressedThisFrame) { overview = false; gameplayZoom = false; targetOrthoSize = Mathf.Clamp(reviewOrthoSize, minOrthoSize, maxOrthoSize); }
            }
            Mouse m = Mouse.current;
            if (m != null)
            {
                float scroll = m.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.001f)
                {
                    overview = false;
                    gameplayZoom = false;
                    targetOrthoSize = CharacterReviewDirector.ZoomStep(targetOrthoSize > 0f ? targetOrthoSize : reviewOrthoSize, scroll, zoomPerNotch, minOrthoSize, maxOrthoSize);
                }
            }
        }

        Vector3 GridCentre()
        {
            if (items.Count == 0) return Vector3.zero;
            Bounds b = new Bounds(items[0] != null ? items[0].transform.position : Vector3.zero, Vector3.zero);
            foreach (ItemVisual v in items) if (v != null) b.Encapsulate(v.transform.position);
            if (dummy != null) b.Encapsulate(dummy.transform.position);
            if (customer != null) b.Encapsulate(customer.transform.position);
            return b.center;
        }

        void LateUpdate()
        {
            // The crew dummy's and customer's own scripts may reset their gear (RefreshGear, look changes): keep ours on.
            CharacterRig rig = DummyRig;
            if (rig != null)
            {
                foreach (GearMount g in new[] { equippedWeapon, equippedArmor })
                {
                    if (g == null) continue;
                    SpriteRenderer r = rig.Part(g.RigSlot);
                    if (r != null && r.sprite != g.gearSprite) g.ApplyTo(rig);
                }
            }
            ApplyBasket();

            Camera cam = reviewCamera != null ? reviewCamera : Camera.main;
            if (cam == null) return;
            Vector3 focus = overview ? GridCentre() : focusDummy && dummy != null ? dummy.transform.position + Vector3.up * 0.6f
                : Current != null ? Current.transform.position + Vector3.up * 0.15f : GridCentre();
            Vector3 want = focus - cam.transform.forward * cameraDistance;
            cam.transform.position = Vector3.Lerp(cam.transform.position, want, 1f - Mathf.Exp(-6f * Time.deltaTime));
            float size = gameplayZoom ? gameplayOrthoSize : overview ? overviewOrthoSize : Mathf.Clamp(targetOrthoSize > 0f ? targetOrthoSize : reviewOrthoSize, minOrthoSize, maxOrthoSize);
            if (cam.orthographic) cam.orthographicSize = Mathf.Lerp(cam.orthographicSize, size, 1f - Mathf.Exp(-10f * Time.deltaTime));
        }

        void OnGUI()
        {
            if (style == null)
            {
                style = new GUIStyle(GUI.skin.label) { fontSize = 16, richText = true };
                style.normal.textColor = UiSkin.Bone;
            }
            ItemVisual v = Current;
            ItemDefinition d = v != null ? v.definition : null;
            string head = d == null ? "-" : "<b>" + d.id + "</b>  " + d.displayName + "   " + d.kind + (d.category != null && d.kind == ItemKind.Product ? " / " + d.category : "") +
                "   " + KeyStats(d) + "   <color=" + d.color + ">■</color> " + d.color;
            string anim = v == null ? "" : v.InState(ItemVisual.UseState) ? "Use" : v.InState(ItemVisual.PickupState) ? "Pickup" : "Idle";
            string gear = "Dummy: " + (equippedWeapon != null ? equippedWeapon.name : "-") + " / " + (equippedArmor != null ? equippedArmor.name : "-");
            GUI.Label(new Rect(16, 12, 1400, 130),
                "<b>ITEM REVIEW</b> (" + (current + 1) + "/" + items.Count + ") — " + head + "\nState: <b>" + anim + "</b>   " + gear + (d != null && !string.IsNullOrEmpty(d.notes) ? "   Notes: " + d.notes : "") +
                "\nTab / Shift+Tab or arrows select · E equip on dummy · U use · P pickup" +
                "\nO overview · G game zoom (12) · Mouse wheel zoom · Z reset zoom", style);
            for (int i = 0; i < log.Count; i++) GUI.Label(new Rect(16, Screen.height - 30 - (log.Count - i) * 22, 900, 24), log[i], style);
        }
    }
}
