using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ClosingCrew
{
    /// <summary>Which of the two button art sets to use (Style Guide Agent item a.ii).</summary>
    public enum UiButtonSet
    {
        /// <summary>Menu buttons: double aged-gold rule with diamond studs at the corners.</summary>
        Menu,
        /// <summary>HUD buttons and slots: a single gold rule with small corner studs.</summary>
        Hud
    }

    /// <summary>Colour variants shared by both button sets (Style Guide Agent item a.i).</summary>
    public enum UiTone { Gold, Red, Green, Blood, Grey, Teal }

    /// <summary>
    /// The Closing Crew style guide, drawn in code (no image assets): near-black panels framed by an aged-gold double
    /// rule with diamond corner studs, two 9-sliced button sets in any width, height and colour, segmented bars, the
    /// teal cloth event ribbon and the circular day/night dial from the HUD mockup
    /// (Documentation/Pipelines/StyleGuide/Reference/Mockup_TheMist.png).
    /// Fonts: Kingsthings Serifique (game title), Bloody (Game Over) and PT Serif (all other text and tooltips), loaded
    /// from any Resources/UiFonts folder; serif system fonts stand in until the font files are added.
    /// Used by the IMGUI HUD (GameHUD) and by the uGUI screens (roster, Character Editor) through <see cref="Decorate"/>.
    /// </summary>
    public static class UiSkin
    {
        // ---------------------------------------------------------------- palette

        public static readonly Color PanelColor = new Color(0.082f, 0.067f, 0.051f, 0.92f);
        public static readonly Color PanelTop = new Color(0.13f, 0.105f, 0.075f, 0.92f);
        public static readonly Color Gold = new Color(0.74f, 0.58f, 0.32f);
        /// <summary>The aged gold rule #8A6A3A of panel and button frames; <see cref="Gold"/> (#BD9452) is for highlights (A34).</summary>
        public static readonly Color GoldRule = new Color(0.541f, 0.416f, 0.227f);
        public static readonly Color GoldBright = new Color(0.95f, 0.8f, 0.48f);
        /// <summary>The style guide's ink #15110C, for outlines drawn over the world (A15, A38).</summary>
        public static readonly Color InkLine = new Color(0.082f, 0.067f, 0.047f, 1f);
        /// <summary>Store health above 60 % (A35).</summary>
        public static readonly Color HealthyGreen = new Color(0.498f, 0.627f, 0.282f);
        public static readonly Color Bone = new Color(0.91f, 0.86f, 0.74f);
        public static readonly Color BoneDim = new Color(0.72f, 0.67f, 0.57f);
        public static readonly Color Ink = new Color(0.04f, 0.035f, 0.03f, 1f);
        public static readonly Color MoneyGreen = new Color(0.55f, 0.8f, 0.38f);
        public static readonly Color HpRed = new Color(0.75f, 0.17f, 0.14f);
        public static readonly Color SalesGold = new Color(0.87f, 0.66f, 0.24f);
        public static readonly Color EmptySegment = new Color(0.17f, 0.13f, 0.1f, 1f);
        public static readonly Color Ribbon = new Color(0.31f, 0.4f, 0.4f);

        /// <summary>Rule (frame) colour for a tone.</summary>
        public static Color Rule(UiTone t)
        {
            switch (t)
            {
                case UiTone.Red: return new Color(0.86f, 0.36f, 0.24f);
                case UiTone.Green: return new Color(0.58f, 0.78f, 0.36f);
                case UiTone.Blood: return new Color(0.78f, 0.14f, 0.12f);
                case UiTone.Grey: return new Color(0.46f, 0.44f, 0.41f);
                case UiTone.Teal: return new Color(0.6f, 0.75f, 0.72f);
                default: return GoldRule;
            }
        }

        /// <summary>Fill (body) colour for a tone.</summary>
        public static Color Body(UiTone t)
        {
            switch (t)
            {
                case UiTone.Red: return new Color(0.33f, 0.08f, 0.055f, 0.96f);
                case UiTone.Green: return new Color(0.09f, 0.17f, 0.075f, 0.96f);
                case UiTone.Blood: return new Color(0.24f, 0.03f, 0.03f, 0.96f);
                case UiTone.Grey: return new Color(0.12f, 0.12f, 0.12f, 0.9f);
                case UiTone.Teal: return new Color(0.16f, 0.23f, 0.23f, 0.96f);
                default: return new Color(0.11f, 0.085f, 0.06f, 0.96f);
            }
        }

        // ---------------------------------------------------------------- fonts

        static bool fontsLoaded;
        static Font titleFont, gameOverFont, bodyFont, bodyBoldFont;

        /// <summary>Kingsthings Serifique: the game title and the Shop N Drop sign.</summary>
        public static Font TitleFont { get { LoadFonts(); return titleFont; } }
        /// <summary>Bloody: the Game Over ("You Lose") text.</summary>
        public static Font GameOverFont { get { LoadFonts(); return gameOverFont; } }
        /// <summary>PT Serif: every other UI text and tooltip.</summary>
        public static Font BodyFont { get { LoadFonts(); return bodyFont; } }
        /// <summary>PT Serif Bold (falls back to PT Serif drawn bold).</summary>
        public static Font BodyBoldFont { get { LoadFonts(); return bodyBoldFont; } }
        /// <summary>True when the three style-guide font files were found (not stand-ins).</summary>
        public static bool HasStyleFonts { get; private set; }

        static void LoadFonts()
        {
            if (fontsLoaded) return;
            fontsLoaded = true;
            Font[] found = Resources.LoadAll<Font>("UiFonts");
            foreach (Font f in found)
            {
                string n = f.name.ToLowerInvariant().Replace(" ", "").Replace("_", "").Replace("-", "");
                if (n.Contains("serifique"))
                {
                    // Kingthings Serifique ships Light / Ultra Light / Wide cuts too: the plain cut wins.
                    bool plain = n == "kingthingsserifique" || n == "kingsthingsserifique";
                    if (plain || titleFont == null) titleFont = f;
                }
                else if (n.Contains("blood")) gameOverFont = f;
                else if (n.Contains("ptserif") || n.Contains("ptsrf"))
                {
                    if (n.Contains("bold") && !n.Contains("italic")) bodyBoldFont = f;
                    else if (!n.Contains("italic") && !n.Contains("bold")) bodyFont = f;
                }
            }
            HasStyleFonts = titleFont != null && gameOverFont != null && bodyFont != null;
            if (bodyFont == null) bodyFont = OsFont("PT Serif", "Georgia", "Cambria", "Noto Serif", "Liberation Serif", "Times New Roman");
            if (bodyBoldFont == null) bodyBoldFont = bodyFont;
            if (titleFont == null) titleFont = OsFont("Kingsthings Serifique", "Georgia", "Cambria", "Noto Serif", "Times New Roman");
            if (gameOverFont == null) gameOverFont = OsFont("Bloody", "Chiller", "Georgia", "Times New Roman");
        }

        static string[] installedFonts;

        /// <summary>
        /// The first of these fonts that is installed on this PC. (Unity binds a dynamic OS font to the first name of a
        /// list even when that font is missing, which draws nothing, so the names are checked one by one.)
        /// </summary>
        static Font OsFont(params string[] names)
        {
            try
            {
                if (installedFonts == null) installedFonts = Font.GetOSInstalledFontNames();
                foreach (string n in names)
                    foreach (string have in installedFonts)
                        if (string.Equals(have, n, System.StringComparison.OrdinalIgnoreCase))
                        {
                            Font f = Font.CreateDynamicFontFromOSFont(have, 32);
                            if (f != null) return f;
                        }
            }
            catch { }
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        // ---------------------------------------------------------------- textures

        static Texture2D frameMenu, frameHud, stud, panelFill, ribbon, soft, ring, check, arrowFill, arrowEdge;
        static GUIStyle frameMenuStyle, frameHudStyle;
        static readonly Dictionary<UiButtonSet, Sprite> frameSprites = new Dictionary<UiButtonSet, Sprite>();
        static Sprite studSprite, panelSprite;

        public const int MenuBorder = 11, HudBorder = 6;

        static Texture2D NewTex(int w, int h)
        {
            Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t.hideFlags = HideFlags.DontSave;
            t.wrapMode = TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Bilinear;
            return t;
        }

        /// <summary>
        /// White rules on transparent, tinted per tone, with ink lines that stay black under any tint so frames hold up
        /// on the bright day floor (A34). Menu: 1 px ink, 3 px rule, 1 px ink, 1 px inner rule at 6 px.
        /// HUD: 1 px ink, 2 px rule, 1 px ink, a faint inner rule.
        /// </summary>
        static Texture2D FrameTex(bool menu)
        {
            int s = menu ? 48 : 32;
            Texture2D t = NewTex(s, s);
            Color clear = new Color(1f, 1f, 1f, 0f);
            Color ink = new Color(0f, 0f, 0f, 1f);
            Color[] px = new Color[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    int d = Mathf.Min(Mathf.Min(x, y), Mathf.Min(s - 1 - x, s - 1 - y)); // distance to edge
                    Color c = clear;
                    if (d == 0) c = ink; // ink outside the rule
                    else if (d <= (menu ? 3 : 2)) c = new Color(1f, 1f, 1f, 1f);
                    else if (d == (menu ? 4 : 3)) c = new Color(0f, 0f, 0f, menu ? 0.9f : 0.7f); // ink line inside the rule
                    else if (menu && d == 6) c = new Color(1f, 1f, 1f, 0.75f);
                    else if (!menu && d == 5) c = new Color(1f, 1f, 1f, 0.25f);
                    px[y * s + x] = c;
                }
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        static Texture2D StudTex()
        {
            const int s = 17;
            Texture2D t = NewTex(s, s);
            float c = (s - 1) * 0.5f;
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float d = Mathf.Abs(x - c) + Mathf.Abs(y - c);
                    Color col = new Color(1f, 1f, 1f, 0f);
                    if (d <= c - 2.2f) col = Color.Lerp(Color.white, new Color(0.72f, 0.72f, 0.72f), (y / (float)s)); // lit top
                    else if (d <= c - 0.5f) col = new Color(0.05f, 0.04f, 0.03f, 1f); // ink outline
                    else if (d <= c + 0.3f) col = new Color(0.05f, 0.04f, 0.03f, 0.5f);
                    t.SetPixel(x, y, col);
                }
            t.Apply();
            return t;
        }

        /// <summary>A soft vertical gradient with faint grain so panels read as aged lacquer, not flat colour.</summary>
        static Texture2D PanelTex()
        {
            const int w = 64, h = 64;
            Texture2D t = NewTex(w, h);
            t.wrapMode = TextureWrapMode.Repeat;
            System.Random r = new System.Random(7);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float g = Mathf.Lerp(0.78f, 1f, y / (float)(h - 1)); // brighter at the top (texture y up)
                    g += ((float)r.NextDouble() - 0.5f) * 0.06f;
                    t.SetPixel(x, y, new Color(g, g, g, 1f));
                }
            t.Apply();
            return t;
        }

        /// <summary>The cloth ribbon behind the event banner: notched tails, folds and a dark ink outline.</summary>
        static Texture2D RibbonTex()
        {
            const int w = 512, h = 112;
            Texture2D t = NewTex(w, h);
            Color ink = new Color(0.05f, 0.05f, 0.05f, 1f);
            Color cloth = Color.white;
            Color fold = new Color(0.6f, 0.62f, 0.62f, 1f);
            Color[] px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)(w - 1);
                    float v = y / (float)(h - 1);
                    // Main band 8%..92% wide, tails beyond with a V notch.
                    float tail = 0.09f;
                    float edgeU = Mathf.Min(u, 1f - u);
                    bool inBand = v > 0.14f && v < 0.86f;
                    float notch = Mathf.Max(0f, 0.11f - Mathf.Abs(v - 0.6f) * 0.3f); // deep swallowtail V at the far ends (Lead Artist)
                    bool inTail = edgeU < tail && edgeU > notch * 0.5f && v > 0.24f && v < 0.96f;
                    // Tails sit lower than the band (fold behind).
                    bool inMain = edgeU >= tail && inBand;
                    Color c = new Color(0f, 0f, 0f, 0f);
                    if (inMain || inTail)
                    {
                        c = inTail ? fold : cloth;
                        // Wavy cloth shading
                        float wave = Mathf.Sin(u * 18f) * 0.04f + Mathf.Sin(u * 7f + 1.3f) * 0.03f;
                        float shade = 1f - Mathf.Abs(v - 0.5f) * 0.35f + wave;
                        c = new Color(c.r * shade, c.g * shade, c.b * shade, 1f);
                        // Ink outline (2 px)
                        float ev = inMain ? Mathf.Min(v - 0.14f, 0.86f - v) * h : Mathf.Min(v - 0.24f, 0.96f - v) * h;
                        float eu = inMain ? (edgeU - tail) * w : Mathf.Min(edgeU - notch * 0.5f, tail - edgeU) * w;
                        if (ev < 3f || (inTail && eu < 2.5f) || (inMain && eu < 2.5f && edgeU - tail < 0.004f)) c = ink;
                    }
                    px[y * w + x] = c;
                }
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        /// <summary>A white radial falloff, for glows and the mist reveal.</summary>
        public static Texture2D Soft
        {
            get
            {
                if (soft != null) return soft;
                const int s = 64;
                soft = NewTex(s, s);
                for (int y = 0; y < s; y++)
                    for (int x = 0; x < s; x++)
                    {
                        float d = Vector2.Distance(new Vector2(x, y), new Vector2(s * 0.5f - 0.5f, s * 0.5f - 0.5f)) / (s * 0.5f);
                        float a = Mathf.Clamp01(1f - d);
                        soft.SetPixel(x, y, new Color(1f, 1f, 1f, a * a * (3f - 2f * a)));
                    }
                soft.Apply();
                return soft;
            }
        }

        /// <summary>A white anti-aliased disc (for the dial's face and hub).</summary>
        static Texture2D Disc
        {
            get
            {
                if (ring != null) return ring;
                const int s = 128;
                ring = NewTex(s, s);
                for (int y = 0; y < s; y++)
                    for (int x = 0; x < s; x++)
                    {
                        float d = Vector2.Distance(new Vector2(x, y), new Vector2(s * 0.5f - 0.5f, s * 0.5f - 0.5f));
                        ring.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(s * 0.5f - d)));
                    }
                ring.Apply();
                return ring;
            }
        }

        /// <summary>A hand-drawn check mark (white, tinted).</summary>
        static Texture2D Check
        {
            get
            {
                if (check != null) return check;
                const int s = 48;
                check = NewTex(s, s);
                Color[] px = new Color[s * s];
                Vector2 a = new Vector2(8, 24), b = new Vector2(19, 10), c = new Vector2(42, 44);
                for (int y = 0; y < s; y++)
                    for (int x = 0; x < s; x++)
                    {
                        Vector2 p = new Vector2(x, y);
                        float d = Mathf.Min(SegDist(p, a, b), SegDist(p, b, c));
                        float w = 3.6f + (y / (float)s) * 1.4f;
                        px[y * s + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(w - d));
                    }
                check.SetPixels(px);
                check.Apply();
                return check;
            }
        }

        /// <summary>An anti-aliased arrowhead pointing right (+x): the fill, and the same shape grown 2 px for its ink outline.</summary>
        static void ArrowTextures()
        {
            if (arrowFill != null) return;
            const int s = 64;
            arrowFill = NewTex(s, s);
            arrowEdge = NewTex(s, s);
            Vector2[] v = { new Vector2(57, 32), new Vector2(11, 54), new Vector2(21, 32), new Vector2(11, 10) };
            Color[] fill = new Color[s * s], edge = new Color[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                    // Signed distance to the notched arrowhead: the union of its two convex halves (tip-top-notch, tip-notch-bottom).
                    float d = Mathf.Min(ConvexDist(p, v[0], v[1], v[2]), ConvexDist(p, v[0], v[2], v[3]));
                    fill[y * s + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f - d));
                    edge[y * s + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(2.5f - d));
                }
            arrowFill.SetPixels(fill);
            arrowFill.Apply();
            arrowEdge.SetPixels(edge);
            arrowEdge.Apply();
        }

        /// <summary>Signed distance (negative inside) from p to a triangle, approximated by its edge half-planes.</summary>
        static float ConvexDist(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float sign = Mathf.Sign((b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x));
            return Mathf.Max(EdgeDist(p, a, b, sign), Mathf.Max(EdgeDist(p, b, c, sign), EdgeDist(p, c, a, sign)));
        }

        static float EdgeDist(Vector2 p, Vector2 a, Vector2 b, float sign)
        {
            Vector2 e = (b - a).normalized;
            return -sign * (e.x * (p.y - a.y) - e.y * (p.x - a.x));
        }

        /// <summary>
        /// An off-screen indicator: an arrowhead of the given size centred on <paramref name="center"/> (GUI space),
        /// pointing along <paramref name="angleDeg"/> (0 = right, 90 = down), tinted, with a 2 px ink outline so a white
        /// arrow never reads as a cursor (A15).
        /// </summary>
        public static void Arrow(Vector2 center, float angleDeg, float size, Color c)
        {
            if (!Repaint) return;
            ArrowTextures();
            Matrix4x4 old = GUI.matrix;
            // Rotate in the virtual canvas, then apply the canvas scale (GUIUtility.RotateAroundPivot misplaces the pivot under a scaled matrix).
            GUI.matrix = old * Matrix4x4.TRS(new Vector3(center.x, center.y, 0f), Quaternion.Euler(0f, 0f, angleDeg), Vector3.one);
            Rect r = new Rect(-size * 0.5f, -size * 0.5f, size, size);
            Tex(r, arrowEdge, new Color(InkLine.r, InkLine.g, InkLine.b, c.a));
            Tex(r, arrowFill, c);
            GUI.matrix = old;
        }

        static GUIStyle badgeText;

        /// <summary>A round count badge (ink disc, gold rim, bone number of at least 14 px), e.g. on merged edge arrows.</summary>
        public static void CountBadge(Vector2 center, int count, float size = 24f)
        {
            if (!Repaint) return;
            if (badgeText == null) badgeText = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, clipping = TextClipping.Overflow, padding = new RectOffset(0, 0, 0, 0) };
            badgeText.font = BodyBoldFont;
            Rect r = new Rect(center.x - size * 0.5f, center.y - size * 0.5f, size, size);
            Tex(r, Disc, Gold);
            Tex(new Rect(r.x + 2f, r.y + 2f, r.width - 4f, r.height - 4f), Disc, InkLine);
            int n = Mathf.Clamp(count, 0, 99);
            if (badgeNumbers[n] == null) badgeNumbers[n] = n.ToString(); // built once per number, not per frame
            Text(r, badgeNumbers[n], badgeText, Bone, Mathf.Max(MinTextSize, Mathf.RoundToInt(size * 0.66f)));
        }

        static readonly string[] badgeNumbers = new string[100];

        static float SegDist(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector2.Distance(p, a + ab * t);
        }

        static void EnsureTextures()
        {
            if (frameMenu != null) return;
            frameMenu = FrameTex(true);
            frameHud = FrameTex(false);
            stud = StudTex();
            panelFill = PanelTex();
            ribbon = RibbonTex();
            frameMenuStyle = new GUIStyle { border = new RectOffset(MenuBorder, MenuBorder, MenuBorder, MenuBorder) };
            frameMenuStyle.normal.background = frameMenu;
            frameHudStyle = new GUIStyle { border = new RectOffset(HudBorder, HudBorder, HudBorder, HudBorder) };
            frameHudStyle.normal.background = frameHud;
        }

        // ---------------------------------------------------------------- IMGUI drawing

        static bool Repaint { get { return Event.current != null && Event.current.type == EventType.Repaint; } }

        public static void Fill(Rect r, Color c)
        {
            if (!Repaint) return;
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        static void Tex(Rect r, Texture t, Color c)
        {
            if (!Repaint || t == null) return;
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, t);
            GUI.color = old;
        }

        /// <summary>The 9-sliced rule of one button set, tinted.</summary>
        public static void Frame(Rect r, UiButtonSet set, Color rule)
        {
            if (!Repaint) return;
            EnsureTextures();
            Color old = GUI.color;
            GUI.color = rule;
            (set == UiButtonSet.Menu ? frameMenuStyle : frameHudStyle).Draw(r, false, false, false, false);
            GUI.color = old;
        }

        /// <summary>Diamond studs centred on the four corners.</summary>
        public static void Studs(Rect r, Color c, float size = 17f)
        {
            if (!Repaint) return;
            EnsureTextures();
            float h = size * 0.5f;
            Tex(new Rect(r.xMin - h, r.yMin - h, size, size), stud, c);
            Tex(new Rect(r.xMax - h, r.yMin - h, size, size), stud, c);
            Tex(new Rect(r.xMin - h, r.yMax - h, size, size), stud, c);
            Tex(new Rect(r.xMax - h, r.yMax - h, size, size), stud, c);
        }

        /// <summary>A mockup panel: near-black lacquer, aged-gold double rule inside ink lines and diamond corner studs.</summary>
        public static void Panel(Rect r, float alpha = 0.97f)
        {
            if (!Repaint) return;
            EnsureTextures();
            Tex(r, panelFill, new Color(PanelColor.r * 1.25f, PanelColor.g * 1.25f, PanelColor.b * 1.25f, alpha));
            Frame(r, UiButtonSet.Menu, GoldRule);
            Studs(r, Gold);
        }

        /// <summary>A compact HUD panel (single rule, small studs), e.g. an inventory slot.</summary>
        public static void HudPanel(Rect r, Color rule, float alpha = 0.9f)
        {
            if (!Repaint) return;
            EnsureTextures();
            Tex(r, panelFill, new Color(0.1f, 0.08f, 0.06f, alpha));
            Frame(r, UiButtonSet.Hud, rule);
        }

        /// <summary>A short gold underline with fading ends (section headers).</summary>
        public static void Rule(Rect r, Color c)
        {
            if (!Repaint) return;
            Fill(r, c);
        }

        /// <summary>A segmented bar as in the mockup (sales gold, health red).</summary>
        public static void SegmentBar(Rect r, float t, Color fg, int segments = 10)
        {
            if (!Repaint) return;
            Fill(new Rect(r.x - 2, r.y - 2, r.width + 4, r.height + 4), new Color(0.03f, 0.025f, 0.02f, 0.95f));
            t = Mathf.Clamp01(t);
            float gap = 2f;
            float sw = (r.width - gap * (segments - 1)) / segments;
            for (int i = 0; i < segments; i++)
            {
                Rect s = new Rect(r.x + i * (sw + gap), r.y, sw, r.height);
                float fill = Mathf.Clamp01(t * segments - i);
                Fill(s, EmptySegment);
                if (fill > 0f)
                {
                    Fill(new Rect(s.x, s.y, s.width * fill, s.height), fg);
                    Fill(new Rect(s.x, s.y, s.width * fill, Mathf.Max(1f, s.height * 0.3f)), new Color(1f, 1f, 1f, 0.18f)); // sheen
                }
            }
        }

        /// <summary>A soft glow (additive-looking) behind something, e.g. a hovered button or the clock.</summary>
        /// <summary>
        /// A full-width band of colour whose top and bottom edges fade out over <paramref name="feather"/> px in eight
        /// steps (the stepped, inked look rather than an airbrush), e.g. behind the Game Over headline (D14).
        /// </summary>
        public static void SoftBand(Rect r, Color c, float feather)
        {
            if (!Repaint) return;
            feather = Mathf.Clamp(feather, 0f, r.height * 0.5f);
            Fill(new Rect(r.x, r.y + feather, r.width, r.height - 2f * feather), c);
            const int steps = 8;
            float sh = feather / steps;
            for (int i = 0; i < steps; i++)
            {
                Color k = c;
                k.a = c.a * (i + 0.5f) / steps;
                Fill(new Rect(r.x, r.y + i * sh, r.width, sh), k);
                Fill(new Rect(r.x, r.yMax - (i + 1) * sh, r.width, sh), k);
            }
        }

        public static void Glow(Rect r, Color c)
        {
            Tex(r, Soft, c);
        }

        /// <summary>A checkbox; checked boxes get the green hand-drawn tick from the mockup.</summary>
        public static void Checkbox(Rect r, bool on)
        {
            if (!Repaint) return;
            Fill(r, new Color(0.05f, 0.04f, 0.03f, 0.9f));
            Frame(r, UiButtonSet.Hud, BoneDim);
            if (on) Tex(new Rect(r.x - r.width * 0.05f, r.y - r.height * 0.35f, r.width * 1.3f, r.height * 1.3f), Check, MoneyGreen);
        }

        /// <summary>The teal cloth ribbon (event banner background).</summary>
        public static void RibbonBanner(Rect r)
        {
            if (!Repaint) return;
            EnsureTextures();
            Tex(new Rect(r.x + 4, r.y + 6, r.width, r.height), ribbon, new Color(0f, 0f, 0f, 0.55f)); // drop shadow
            Tex(r, ribbon, Ribbon);
        }

        // ---------------------------------------------------------------- dial

        static Texture2D dialFace;
        static float dialDay, dialNight;

        /// <summary>
        /// The time-of-day dial: a gold rim around coloured sectors for daytime (gold), nighttime (purple) and closing
        /// (deep red), a sun and a moon, and a hand at the elapsed fraction of the work day (clockwise from 12 o'clock).
        /// </summary>
        public static void Dial(Rect r, float dayFraction, float nightFraction, float elapsed01)
        {
            if (!Repaint) return;
            if (dialFace == null || dialDay != dayFraction || dialNight != nightFraction)
            {
                dialDay = dayFraction; dialNight = nightFraction;
                if (dialFace != null) Object.Destroy(dialFace);
                dialFace = DialTex(dayFraction, nightFraction);
            }
            Glow(new Rect(r.x - r.width * 0.25f, r.y - r.height * 0.25f, r.width * 1.5f, r.height * 1.5f), new Color(0.9f, 0.6f, 0.25f, 0.12f));
            Tex(r, dialFace, Color.white);
            // The face takes the current phase's colour (mockup: a purple face at night).
            float e = Mathf.Clamp01(elapsed01);
            Color phase = e < dayFraction ? new Color(0.5f, 0.38f, 0.16f) : e < dayFraction + nightFraction ? new Color(0.24f, 0.17f, 0.38f) : new Color(0.38f, 0.08f, 0.1f);
            float inner = r.width * 0.6f;
            Tex(new Rect(r.center.x - inner * 0.5f, r.center.y - inner * 0.5f, inner, inner), Disc, new Color(phase.r, phase.g, phase.b, 0.85f));

            // Hand
            Vector2 c = r.center;
            float ang = Mathf.Clamp01(elapsed01) * 360f;
            Matrix4x4 m = GUI.matrix; // rotate in the HUD's virtual 1080p space, then restore
            Matrix4x4 rot = Matrix4x4.TRS(c, Quaternion.Euler(0, 0, ang), Vector3.one) * Matrix4x4.TRS(-c, Quaternion.identity, Vector3.one);
            GUI.matrix = m * rot;
            float len = r.height * 0.46f;
            Fill(new Rect(c.x - 3f, c.y - len, 6f, len * 0.44f), new Color(0.05f, 0.04f, 0.03f, 0.95f)); // ink
            Fill(new Rect(c.x - 1.5f, c.y - len + 1.5f, 3f, len * 0.44f - 3f), GoldBright); // gold hand
            GUI.matrix = m;
        }

        static Texture2D DialTex(float dayF, float nightF)
        {
            const int s = 256;
            Texture2D t = NewTex(s, s);
            Color[] px = new Color[s * s];
            Color rim = Gold, rimDark = new Color(0.32f, 0.23f, 0.12f);
            Color day = new Color(0.76f, 0.58f, 0.25f), night = new Color(0.27f, 0.2f, 0.42f), closing = new Color(0.47f, 0.12f, 0.15f);
            Color face = new Color(0.07f, 0.055f, 0.06f);
            float c = s * 0.5f - 0.5f;
            float rOuter = s * 0.5f - 1f;
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float dx = x - c, dy = y - c;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    Color col = new Color(0, 0, 0, 0);
                    if (d <= rOuter)
                    {
                        // angle clockwise from 12 o'clock (texture y up)
                        float a = Mathf.Atan2(dx, dy) * Mathf.Rad2Deg;
                        if (a < 0f) a += 360f;
                        float f = a / 360f;
                        Color sector = f < dayF ? day : f < dayF + nightF ? night : closing;
                        if (d > rOuter - 9f) col = Color.Lerp(rim, rimDark, Mathf.Clamp01((d - (rOuter - 9f)) / 9f) * 0.6f); // gold rim
                        else if (d > rOuter - 11f) col = Ink;
                        else if (d > rOuter * 0.62f) col = sector;
                        else if (d > rOuter * 0.62f - 3f) col = rim; // inner gold ring
                        else col = face;
                        float aa = Mathf.Clamp01(rOuter - d + 0.5f);
                        col.a = aa;
                        // ticks between sectors
                        if (d > rOuter * 0.62f && d < rOuter - 11f)
                        {
                            float[] edges = { 0f, dayF, dayF + nightF };
                            foreach (float e in edges)
                            {
                                float da = Mathf.Abs(Mathf.DeltaAngle(a, e * 360f)) * Mathf.Deg2Rad * d;
                                if (da < 1.6f) col = Ink;
                            }
                        }
                    }
                    px[y * s + x] = col;
                }
            // Sun in the day sector, moon in the night sector.
            float ringR = rOuter * 0.81f;
            Vector2 sun = Polar(c, ringR, dayF * 0.5f);
            Vector2 moon = Polar(c, ringR, dayF + nightF * 0.62f);
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    Vector2 p = new Vector2(x, y);
                    float ds = Vector2.Distance(p, sun);
                    if (ds < 11f) px[y * s + x] = ds > 9f ? Ink : new Color(0.98f, 0.85f, 0.45f, 1f);
                    float dm = Vector2.Distance(p, moon), dm2 = Vector2.Distance(p, moon + new Vector2(4.5f, 3f));
                    if (dm < 10f && dm2 > 8f) px[y * s + x] = dm > 8.5f ? Ink : new Color(0.9f, 0.88f, 0.8f, 1f);
                }
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        static Vector2 Polar(float c, float r, float f)
        {
            float a = f * Mathf.PI * 2f;
            return new Vector2(c + Mathf.Sin(a) * r, c + Mathf.Cos(a) * r);
        }

        // ---------------------------------------------------------------- text

        struct FitKey : System.IEquatable<FitKey>
        {
            public string text; public int w, h, max; public Font font; public FontStyle fontStyle; public bool wrap;
            public bool Equals(FitKey o) { return w == o.w && h == o.h && max == o.max && wrap == o.wrap && fontStyle == o.fontStyle && font == o.font && text == o.text; }
            public override bool Equals(object o) { return o is FitKey && Equals((FitKey)o); }
            public override int GetHashCode() { unchecked { return ((((text.GetHashCode() * 31 + w) * 31 + h) * 31 + max) * 31 + (int)fontStyle) * 2 + (wrap ? 1 : 0); } }
        }

        static readonly Dictionary<FitKey, int> fitCache = new Dictionary<FitKey, int>();
        static readonly GUIContent tmp = new GUIContent();

        /// <summary>
        /// The largest font size (<= maxSize, >= minSize) at which the text fits the rect, so no text field ever cuts
        /// off its text (item u). Word-wrapped styles fit by height, others by width and height. Cached per text/size.
        /// </summary>
        public static int FitSize(string text, GUIStyle style, Rect r, int maxSize, int minSize = 9)
        {
            if (string.IsNullOrEmpty(text)) return maxSize;
            FitKey key = new FitKey { text = text, w = Mathf.RoundToInt(r.width), h = Mathf.RoundToInt(r.height), max = maxSize, font = style.font, fontStyle = style.fontStyle, wrap = style.wordWrap };
            int cached;
            if (fitCache.TryGetValue(key, out cached)) return cached;
            int old = style.fontSize;
            tmp.text = text;
            int lo = minSize, hi = maxSize, best = minSize;
            while (lo <= hi)
            {
                int mid = (lo + hi) / 2;
                style.fontSize = mid;
                bool fits;
                if (style.wordWrap) fits = style.CalcHeight(tmp, r.width) <= r.height + 0.5f;
                else
                {
                    Vector2 sz = style.CalcSize(tmp);
                    fits = sz.x <= r.width + 0.5f && sz.y <= r.height + 2f;
                }
                if (fits) { best = mid; lo = mid + 1; }
                else hi = mid - 1;
            }
            style.fontSize = old;
            if (fitCache.Count > 4000) fitCache.Clear();
            fitCache[key] = best;
            return best;
        }

        /// <summary>Smallest size UI text shrinks to (rule u, A33): below it a single line is cut with an ellipsis instead.</summary>
        public const int MinTextSize = 14;

        /// <summary>
        /// Draws text shrunk to fit its rect (never below <see cref="MinTextSize"/>, unless asked for less than that),
        /// optionally with an ink drop shadow. A single line that still doesn't fit at the minimum ends in an ellipsis.
        /// </summary>
        public static void Text(Rect r, string text, GUIStyle style, Color color, int maxSize, bool shadow = false)
        {
            if (string.IsNullOrEmpty(text) || !Repaint) return; // labels only draw; fitting runs once per frame
            int old = style.fontSize;
            Color oldC = style.normal.textColor;
            int min = Mathf.Min(MinTextSize, maxSize);
            style.fontSize = FitSize(text, style, r, maxSize, min);
            if (style.fontSize <= min && !style.wordWrap && text.IndexOf('\n') < 0) text = Ellipsize(text, style, style.fontSize, r.width);
            if (shadow)
            {
                style.normal.textColor = new Color(0f, 0f, 0f, 0.85f * color.a);
                GUI.Label(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), text, style);
            }
            style.normal.textColor = color;
            GUI.Label(r, text, style);
            style.fontSize = old;
            style.normal.textColor = oldC;
        }

        static readonly Vector2[] outlineDirs =
        {
            new Vector2(1f, 0f), new Vector2(0.71f, 0.71f), new Vector2(0f, 1f), new Vector2(-0.71f, 0.71f),
            new Vector2(-1f, 0f), new Vector2(-0.71f, -0.71f), new Vector2(0f, -1f), new Vector2(0.71f, -0.71f)
        };

        /// <summary>Text shrunk to fit, with a solid ink outline of the given width (the Game Over headline, A38).</summary>
        public static void OutlinedText(Rect r, string text, GUIStyle style, Color color, int maxSize, float outline = 3f)
        {
            if (string.IsNullOrEmpty(text) || !Repaint) return;
            int old = style.fontSize;
            Color oldC = style.normal.textColor;
            style.fontSize = FitSize(text, style, r, maxSize, Mathf.Min(MinTextSize, maxSize));
            style.normal.textColor = new Color(InkLine.r, InkLine.g, InkLine.b, color.a);
            for (float w = outline; w > 0.5f; w -= 1.5f)
                for (int i = 0; i < outlineDirs.Length; i++)
                    GUI.Label(new Rect(r.x + outlineDirs[i].x * w, r.y + outlineDirs[i].y * w, r.width, r.height), text, style);
            style.normal.textColor = color;
            GUI.Label(r, text, style);
            style.fontSize = old;
            style.normal.textColor = oldC;
        }

        static readonly Dictionary<long, float> glyphWidth = new Dictionary<long, float>();

        /// <summary>
        /// Small-caps style headings with wide letter spacing, as in the mockup (SALES GOAL, CLOSING CHECKLIST, THE MIST).
        /// The tracking is a fraction of the font size. The size shrinks until the tracked text fits, so it never clips;
        /// at the smallest size (<see cref="MinTextSize"/> by default, rule u) the tracking tightens instead.
        /// Glyph widths are cached.
        /// </summary>
        public static void Tracked(Rect r, string text, GUIStyle style, Color color, int maxSize, float tracking = 0.18f, bool shadow = false, int minSize = MinTextSize)
        {
            if (string.IsNullOrEmpty(text) || !Repaint) return;
            int old = style.fontSize;
            TextAnchor oldA = style.alignment;
            Color oldC = style.normal.textColor;
            minSize = Mathf.Min(minSize, maxSize);
            int size = maxSize;
            float total = 0f;
            for (; size > minSize; size--)
            {
                total = TrackedWidth(text, style, size, tracking);
                if (total <= r.width && size * 1.25f <= r.height + 4f) break;
            }
            if (size == minSize)
            {
                total = TrackedWidth(text, style, size, tracking);
                if (total > r.width) { tracking *= 0.35f; total = TrackedWidth(text, style, size, tracking); }
            }
            style.fontSize = size;
            style.alignment = TextAnchor.MiddleLeft;
            bool centre = oldA == TextAnchor.MiddleCenter || oldA == TextAnchor.UpperCenter || oldA == TextAnchor.LowerCenter;
            bool right = oldA == TextAnchor.MiddleRight || oldA == TextAnchor.UpperRight || oldA == TextAnchor.LowerRight;
            float x = centre ? r.x + (r.width - total) * 0.5f : right ? r.xMax - total : r.x;
            float gap = size * tracking;
            for (int i = 0; i < text.Length; i++)
            {
                string ch = CharString(text[i]);
                float cw = Glyph(text[i], style, size);
                Rect cr = new Rect(x, r.y, cw + 4f, r.height);
                if (shadow)
                {
                    style.normal.textColor = new Color(0f, 0f, 0f, 0.85f * color.a);
                    GUI.Label(new Rect(cr.x + 2f, cr.y + 2f, cr.width, cr.height), ch, style);
                }
                style.normal.textColor = color;
                GUI.Label(cr, ch, style);
                x += cw + (text[i] == ' ' ? gap * 1.5f : gap);
            }
            style.fontSize = old;
            style.alignment = oldA;
            style.normal.textColor = oldC;
        }

        static readonly string[] asciiStrings = new string[128];
        static readonly Dictionary<char, string> otherStrings = new Dictionary<char, string>();

        /// <summary>A one-character string, built once per character (D17: Tracked drew a new string per glyph per frame).</summary>
        static string CharString(char c)
        {
            string s;
            if (c < 128)
            {
                s = asciiStrings[c];
                if (s == null) asciiStrings[c] = s = c.ToString();
                return s;
            }
            if (!otherStrings.TryGetValue(c, out s)) otherStrings[c] = s = c.ToString();
            return s;
        }

        static float TrackedWidth(string text, GUIStyle style, int size, float tracking)
        {
            float w = 0f;
            for (int i = 0; i < text.Length; i++)
                w += Glyph(text[i], style, size) + (i < text.Length - 1 ? size * tracking * (text[i] == ' ' ? 1.5f : 1f) : 0f);
            return w;
        }

        static float Glyph(char c, GUIStyle style, int size)
        {
            long key = ((long)c << 40) ^ ((long)size << 24) ^ ((long)style.fontStyle << 20) ^ (style.font != null ? (long)(uint)style.font.GetHashCode() : 0L);
            float w;
            if (glyphWidth.TryGetValue(key, out w)) return w;
            int old = style.fontSize;
            style.fontSize = size;
            tmp.text = c.ToString();
            w = style.CalcSize(tmp).x - style.padding.horizontal;
            style.fontSize = old;
            glyphWidth[key] = w;
            return w;
        }

        /// <summary>
        /// The text, or as much of it as fits the width at this size followed by an ellipsis (rule u: a 14 px minimum
        /// with a visible cut instead of unreadable type). Allocates only when it has to cut.
        /// </summary>
        public static string Ellipsize(string text, GUIStyle style, int size, float width)
        {
            if (string.IsNullOrEmpty(text)) return text;
            // Cached per text, size, width and font (D17): the binary search measured a new substring every frame.
            FitKey key = new FitKey { text = text, w = Mathf.RoundToInt(width), h = 0, max = size, font = style.font, fontStyle = style.fontStyle, wrap = false };
            string cut;
            if (ellipsisCache.TryGetValue(key, out cut)) return cut;
            if (Width(text, style, size) <= width + 0.5f) cut = text;
            else
            {
                int lo = 0, hi = text.Length - 1;
                while (lo < hi)
                {
                    int mid = (lo + hi + 1) / 2;
                    if (Width(text.Substring(0, mid) + "…", style, size) <= width) lo = mid; else hi = mid - 1;
                }
                cut = text.Substring(0, lo).TrimEnd() + "…";
            }
            if (ellipsisCache.Count > 2000) ellipsisCache.Clear();
            ellipsisCache[key] = cut;
            return cut;
        }

        static readonly Dictionary<FitKey, string> ellipsisCache = new Dictionary<FitKey, string>();

        /// <summary>Width of a label at its current font size.</summary>
        public static float Width(string text, GUIStyle style, int size)
        {
            int old = style.fontSize;
            style.fontSize = size;
            tmp.text = text;
            float w = style.CalcSize(tmp).x;
            style.fontSize = old;
            return w;
        }

        // ---------------------------------------------------------------- IMGUI buttons

        static GUIStyle buttonText;

        // ---- button feel (A16): eased hover, pressed and keyboard / gamepad focus

        /// <summary>Seconds hover takes to ease in or out.</summary>
        public const float HoverEase = 0.12f;
        static readonly Dictionary<int, float> hoverAmount = new Dictionary<int, float>();
        static readonly Dictionary<int, int> hoverSeen = new Dictionary<int, int>();
        static int buttonIndex, buttonCount, buttonFrame = -1, focusIndex = -1, activateIndex = -1, navFrame = -1;
        static bool navAllowed;
        static readonly Color FocusRing = new Color(0.949f, 0.8f, 0.478f); // #F2CC7A

        /// <summary>The button that has keyboard / gamepad focus this frame (-1 = none; the mouse clears it).</summary>
        public static int FocusIndex { get { return focusIndex; } }

        /// <summary>
        /// Call at the start of every OnGUI pass of a screen built from <see cref="Button"/>s. Buttons are numbered in
        /// draw order; on menu screens (<paramref name="allowNavigation"/>) up / down on the keyboard arrows, the d-pad
        /// or the left stick (Tab / Shift+Tab too) move the focus ring, and Space or the gamepad's south button press
        /// the focused button. Gameplay passes false so the d-pad keeps its item bindings and A keeps joining the huddle.
        /// </summary>
        public static void BeginButtons(bool allowNavigation)
        {
            buttonIndex = 0;
            if (!Repaint || navFrame == Time.frameCount) return;
            navFrame = Time.frameCount;
            buttonCount = buttonFrame == Time.frameCount - 1 || buttonFrame == Time.frameCount ? lastCount : 0;
            lastCount = 0;
            navAllowed = allowNavigation;
            if (!allowNavigation || buttonCount == 0 || GUIUtility.keyboardControl != 0 || ControlBindings.Listening) { focusIndex = -1; return; }
            UnityEngine.InputSystem.Mouse m = UnityEngine.InputSystem.Mouse.current;
            if (m != null && (m.delta.ReadValue().sqrMagnitude > 4f || m.leftButton.wasPressedThisFrame)) focusIndex = -1; // the mouse takes over
            int step = 0;
            bool press = false;
            UnityEngine.InputSystem.Keyboard k = UnityEngine.InputSystem.Keyboard.current;
            if (k != null)
            {
                if (k.downArrowKey.wasPressedThisFrame || (k.tabKey.wasPressedThisFrame && !k.shiftKey.isPressed)) step = 1;
                if (k.upArrowKey.wasPressedThisFrame || (k.tabKey.wasPressedThisFrame && k.shiftKey.isPressed)) step = -1;
                press |= k.spaceKey.wasPressedThisFrame; // Enter stays GameManager's (SINGLEPLAYER on the main menu, skip on the end screen)
            }
            foreach (UnityEngine.InputSystem.Gamepad g in UnityEngine.InputSystem.Gamepad.all)
            {
                if (g.dpad.down.wasPressedThisFrame || g.leftStick.down.wasPressedThisFrame) step = 1;
                if (g.dpad.up.wasPressedThisFrame || g.leftStick.up.wasPressedThisFrame) step = -1;
                press |= g.buttonSouth.wasPressedThisFrame;
            }
            if (step != 0) focusIndex = focusIndex < 0 ? (step > 0 ? 0 : buttonCount - 1) : (focusIndex + step + buttonCount) % buttonCount;
            if (focusIndex >= buttonCount) focusIndex = -1;
            if (press && focusIndex >= 0) activateIndex = focusIndex;
        }

        static int lastCount;

        /// <summary>Drops the focus ring (a new screen starts with the mouse in charge).</summary>
        public static void ResetFocus() { focusIndex = -1; activateIndex = -1; }

        /// <summary>
        /// A style-guide button of either set, at any size and in any tone. Hover eases in over 120 ms, brightening the
        /// rule and adding a warm glow; pressed darkens the body, drops the label 2 px and lights the rule; keyboard or
        /// gamepad focus adds a 2 px bright gold ring outside the frame; selected buttons get the bright gold rule.
        /// Returns true when clicked (or pressed with Space / the south button while focused).
        /// </summary>
        public static bool Button(Rect r, string text, UiButtonSet set = UiButtonSet.Menu, UiTone tone = UiTone.Gold, bool selected = false, bool enabled = true, int fontSize = 0)
        {
            if (buttonText == null)
            {
                buttonText = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, wordWrap = false, clipping = TextClipping.Overflow };
            }
            buttonText.font = BodyBoldFont;
            Event e = Event.current;
            int index = buttonIndex++;
            if (Repaint) { buttonFrame = Time.frameCount; lastCount = Mathf.Max(lastCount, buttonIndex); }
            bool focused = navAllowed && enabled && index == focusIndex;
            bool hover = enabled && (r.Contains(e.mousePosition) || focused);
            bool clicked = GUI.Button(r, GUIContent.none, GUIStyle.none) && enabled;
            if (activateIndex == index && navAllowed)
            {
                activateIndex = -1;
                if (enabled) clicked = true;
            }
            if (Repaint)
            {
                // Eased hover, keyed by the button's place and label (no per-frame allocation once seen).
                int key = (Mathf.RoundToInt(r.x) * 73856093) ^ (Mathf.RoundToInt(r.y) * 19349663) ^ (text != null ? text.GetHashCode() : 0);
                float h;
                hoverAmount.TryGetValue(key, out h);
                int seen;
                if (!hoverSeen.TryGetValue(key, out seen) || seen < Time.frameCount - 2) h = 0f; // a newly shown button starts at rest
                h = Mathf.MoveTowards(h, hover ? 1f : 0f, Time.unscaledDeltaTime / HoverEase);
                if (hoverAmount.Count > 512) { hoverAmount.Clear(); hoverSeen.Clear(); }
                hoverAmount[key] = h;
                hoverSeen[key] = Time.frameCount;
                bool pressed = enabled && r.Contains(e.mousePosition) && PointerHeld();
                if (focused && PressHeld()) pressed = true;

                UiTone t = enabled ? tone : UiTone.Grey;
                Color body = Body(t);
                body = Color.Lerp(body, Rule(t), 0.18f * h);
                if (selected) body = Color.Lerp(body, Rule(t), 0.3f);
                if (pressed) body = new Color(body.r * 0.8f, body.g * 0.8f, body.b * 0.8f, body.a);
                if (h > 0.01f) Glow(new Rect(r.x - 20, r.y - 16, r.width + 40, r.height + 32), new Color(1f, 0.7f, 0.3f, 0.18f * h));
                EnsureTextures();
                Tex(r, panelFill, body);
                Color rule = selected || pressed ? GoldBright : Color.Lerp(Rule(t), Color.Lerp(Rule(t), Color.white, 0.3f), h);
                Frame(r, set, rule);
                if (set == UiButtonSet.Menu) Studs(r, rule, 15f);
                else Studs(r, rule, 9f);
                if (focused)
                {
                    const float g = 4f, w = 2f; // 2 px ring, 2 px clear of the frame
                    Fill(new Rect(r.x - g - w, r.y - g - w, r.width + 2 * (g + w), w), FocusRing);
                    Fill(new Rect(r.x - g - w, r.yMax + g, r.width + 2 * (g + w), w), FocusRing);
                    Fill(new Rect(r.x - g - w, r.y - g, w, r.height + 2 * g), FocusRing);
                    Fill(new Rect(r.xMax + g, r.y - g, w, r.height + 2 * g), FocusRing);
                }
                int size = fontSize > 0 ? fontSize : Mathf.Clamp(Mathf.RoundToInt(r.height * 0.4f), MinTextSize, 30);
                Rect tr = new Rect(r.x + 12, r.y + 4 + (pressed ? 2f : 0f), r.width - 24, r.height - 8);
                // Rule a: wide-tracked capitals like the HUD headings. Tracked shrinks the size until the label fits.
                Tracked(tr, ButtonLabel(text), buttonText, enabled ? (selected || pressed ? GoldBright : Bone) : BoneDim, size, ButtonTracking, true);
            }
            return clicked;
        }

        /// <summary>True while the mouse button or a finger is down.</summary>
        static bool PointerHeld()
        {
            UnityEngine.InputSystem.Mouse m = UnityEngine.InputSystem.Mouse.current;
            if (m != null && m.leftButton.isPressed) return true;
            UnityEngine.InputSystem.Touchscreen ts = UnityEngine.InputSystem.Touchscreen.current;
            return ts != null && ts.primaryTouch.press.isPressed;
        }

        /// <summary>True while Space or a gamepad's south button is held (the focused button shows pressed).</summary>
        static bool PressHeld()
        {
            UnityEngine.InputSystem.Keyboard k = UnityEngine.InputSystem.Keyboard.current;
            if (k != null && k.spaceKey.isPressed) return true;
            foreach (UnityEngine.InputSystem.Gamepad g in UnityEngine.InputSystem.Gamepad.all) if (g.buttonSouth.isPressed) return true;
            return false;
        }

        /// <summary>Letter spacing of button labels, as a fraction of the font size (rule a).</summary>
        public const float ButtonTracking = 0.13f;

        static readonly Dictionary<string, string> buttonLabels = new Dictionary<string, string>();

        /// <summary>A button's label as drawn: upper-cased once per distinct text, then cached (no per-frame strings).</summary>
        public static string ButtonLabel(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            string label;
            if (buttonLabels.TryGetValue(text, out label)) return label;
            label = text.ToUpperInvariant();
            if (buttonLabels.Count > 256) buttonLabels.Clear();
            buttonLabels[text] = label;
            return label;
        }

        // ---------------------------------------------------------------- uGUI

        /// <summary>The 9-sliced rule of a button set as a uGUI sprite.</summary>
        public static Sprite FrameSprite(UiButtonSet set)
        {
            Sprite s;
            if (frameSprites.TryGetValue(set, out s) && s != null) return s;
            EnsureTextures();
            Texture2D t = set == UiButtonSet.Menu ? frameMenu : frameHud;
            float b = set == UiButtonSet.Menu ? MenuBorder : HudBorder;
            s = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
            s.hideFlags = HideFlags.DontSave;
            frameSprites[set] = s;
            return s;
        }

        public static Sprite StudSprite
        {
            get
            {
                if (studSprite != null) return studSprite;
                EnsureTextures();
                studSprite = Sprite.Create(stud, new Rect(0, 0, stud.width, stud.height), new Vector2(0.5f, 0.5f), 100f);
                studSprite.hideFlags = HideFlags.DontSave;
                return studSprite;
            }
        }

        public static Sprite PanelSprite
        {
            get
            {
                if (panelSprite != null) return panelSprite;
                EnsureTextures();
                panelSprite = Sprite.Create(panelFill, new Rect(0, 0, panelFill.width, panelFill.height), new Vector2(0.5f, 0.5f), 100f);
                panelSprite.hideFlags = HideFlags.DontSave;
                return panelSprite;
            }
        }

        public const string FrameName = "StyleFrame";

        /// <summary>
        /// Adds the style-guide frame (and corner studs) over a uGUI element without touching its own colours, so a
        /// screen's selected/unselected tinting keeps working. Replaces the old drop-shadow Outline.
        /// </summary>
        public static Image Decorate(RectTransform rt, UiButtonSet set, Color rule)
        {
            if (rt == null) return null;
            Transform existing = rt.Find(FrameName);
            Image frame;
            if (existing != null) frame = existing.GetComponent<Image>();
            else
            {
                foreach (Outline o in rt.GetComponents<Outline>()) Object.Destroy(o);
                RectTransform f = new GameObject(FrameName, typeof(RectTransform)).GetComponent<RectTransform>();
                f.SetParent(rt, false);
                f.anchorMin = Vector2.zero; f.anchorMax = Vector2.one; f.offsetMin = Vector2.zero; f.offsetMax = Vector2.zero;
                frame = f.gameObject.AddComponent<Image>();
                frame.raycastTarget = false;
                frame.sprite = FrameSprite(set);
                frame.type = Image.Type.Sliced;
                float size = set == UiButtonSet.Menu ? 15f : 9f;
                Vector2[] corners = { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
                for (int i = 0; i < 4; i++)
                {
                    RectTransform st = new GameObject("Stud", typeof(RectTransform)).GetComponent<RectTransform>();
                    st.SetParent(f, false);
                    st.anchorMin = st.anchorMax = corners[i];
                    st.pivot = new Vector2(0.5f, 0.5f);
                    st.anchoredPosition = Vector2.zero;
                    st.sizeDelta = new Vector2(size, size);
                    Image si = st.gameObject.AddComponent<Image>();
                    si.sprite = StudSprite;
                    si.raycastTarget = false;
                }
                // Keep the frame on top of the element's children (labels stay above via sibling order of text later).
                f.SetAsLastSibling();
            }
            frame.color = rule;
            foreach (Transform st in frame.transform) { Image si = st.GetComponent<Image>(); if (si != null) si.color = rule; }
            return frame;
        }

        /// <summary>
        /// Restyles a whole uGUI screen so it matches the IMGUI screens (A22): PT Serif on every Text (best-fit, never
        /// below 14 px), 0.13 letter tracking on upper-case labels, the style frame on every Button (menu set for big
        /// buttons, HUD set for small ones) with eased hover, pressed and focus states, and the framed lacquer look on panels.
        /// </summary>
        public static void ApplyTo(GameObject root)
        {
            if (root == null) return;
            foreach (Text t in root.GetComponentsInChildren<Text>(true))
            {
                bool bold = t.fontStyle == FontStyle.Bold || t.fontStyle == FontStyle.BoldAndItalic;
                t.font = bold ? BodyBoldFont : BodyFont;
                if (!t.resizeTextForBestFit)
                {
                    t.resizeTextMaxSize = Mathf.Max(t.fontSize, MinTextSize);
                    t.resizeTextMinSize = Mathf.Min(MinTextSize, t.fontSize);
                    t.resizeTextForBestFit = true;
                }
                if (t.horizontalOverflow == HorizontalWrapMode.Overflow && t.GetComponentInParent<Button>() != null) t.horizontalOverflow = HorizontalWrapMode.Wrap;
                if (t.verticalOverflow == VerticalWrapMode.Overflow) t.verticalOverflow = VerticalWrapMode.Truncate;
                if ((bold || t.GetComponentInParent<Button>() != null) && IsCaps(t.text) && t.GetComponent<UiTracking>() == null)
                    t.gameObject.AddComponent<UiTracking>(); // rule a: tracked capitals, as ButtonLabel in IMGUI
            }
            foreach (InputField f in root.GetComponentsInChildren<InputField>(true))
            {
                Decorate((RectTransform)f.transform, UiButtonSet.Hud, Gold);
                if (f.textComponent != null) f.textComponent.resizeTextForBestFit = false; // input text must not jump in size
                if (f.placeholder is Text) ((Text)f.placeholder).resizeTextForBestFit = false;
            }
            foreach (Button b in root.GetComponentsInChildren<Button>(true))
            {
                RectTransform rt = (RectTransform)b.transform;
                bool big = rt.rect.height >= 56f || rt.sizeDelta.y >= 56f;
                Decorate(rt, big ? UiButtonSet.Menu : UiButtonSet.Hud, GoldRule);
                // Text above the frame.
                foreach (Text t in b.GetComponentsInChildren<Text>(true)) t.transform.SetAsLastSibling();
                b.colors = WithFeel(b.colors);
                if (b.GetComponent<UiButtonFx>() == null) b.gameObject.AddComponent<UiButtonFx>();
            }
            foreach (Outline o in root.GetComponentsInChildren<Outline>(true))
            {
                RectTransform rt = o.transform as RectTransform;
                if (rt == null || rt.GetComponent<Button>() != null || rt.GetComponent<Text>() != null) continue;
                Decorate(rt, UiButtonSet.Menu, GoldRule);
            }
        }

        /// <summary>True for a label with letters and no lower case (e.g. "PROCEED", "CREATE NEW").</summary>
        static bool IsCaps(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            bool letter = false;
            foreach (char c in text)
            {
                if (char.IsLower(c)) return false;
                if (char.IsLetter(c)) letter = true;
            }
            return letter;
        }

        /// <summary>A button's colour block with the IMGUI button's 120 ms ease (A16).</summary>
        static ColorBlock WithFeel(ColorBlock cb)
        {
            cb.fadeDuration = HoverEase;
            return cb;
        }

        /// <summary>
        /// Colours a uGUI button like <see cref="Button"/> (A22): the lacquer body in the tone's fill, hover blends it
        /// toward the rule (a tint on a white image, so hover can brighten a dark body), pressed is the body at 80 %,
        /// keyboard / gamepad focus shows as hover; the frame takes the tone's rule.
        /// </summary>
        public static void StyleButton(UnityEngine.UI.Button b, Color body, Color rule, UiButtonSet? set = null)
        {
            if (b == null) return;
            Image img = b.targetGraphic as Image;
            if (img != null)
            {
                img.sprite = PanelSprite;
                img.type = Image.Type.Simple;
                img.color = Color.white; // the colour block below is the colour
            }
            Color hover = Color.Lerp(body, rule, 0.22f);
            hover.a = body.a;
            ColorBlock cb = b.colors;
            cb.normalColor = body;
            cb.highlightedColor = hover;
            cb.selectedColor = hover;
            cb.pressedColor = new Color(body.r * 0.8f, body.g * 0.8f, body.b * 0.8f, body.a);
            cb.disabledColor = new Color(Body(UiTone.Grey).r, Body(UiTone.Grey).g, Body(UiTone.Grey).b, 0.6f);
            cb.colorMultiplier = 1f;
            b.colors = WithFeel(cb);
            RectTransform rt = (RectTransform)b.transform;
            bool big = rt.rect.height >= 56f || rt.sizeDelta.y >= 56f;
            Decorate(rt, set ?? (big ? UiButtonSet.Menu : UiButtonSet.Hud), rule);
            UiButtonFx fx = b.GetComponent<UiButtonFx>();
            if (fx == null) fx = b.gameObject.AddComponent<UiButtonFx>();
            fx.Rest = rule;
        }

        /// <summary>The bright gold of a pressed rule and the focus ring (#F2CC7A).</summary>
        public static Color FocusGold { get { return FocusRing; } }
    }

    /// <summary>
    /// Letter spacing for a uGUI Text (uGUI has none): moves each glyph quad apart by a fraction of the drawn font
    /// size, line by line, keeping the line's alignment (A22, rule a). Glyphs are found as the Text's 4-vertex quads.
    /// </summary>
    [DisallowMultipleComponent]
    public class UiTracking : UnityEngine.UI.BaseMeshEffect
    {
        public float tracking = UiSkin.ButtonTracking;
        static readonly List<UIVertex> verts = new List<UIVertex>();

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || vh.currentVertCount < 8) return;
            Text t = graphic as Text;
            if (t == null) return;
            int used = t.cachedTextGenerator != null ? t.cachedTextGenerator.fontSizeUsedForBestFit : 0;
            float size = used > 0 && t.pixelsPerUnit > 0f ? used / t.pixelsPerUnit : t.fontSize;
            float gap = size * tracking;
            verts.Clear();
            vh.GetUIVertexStream(verts); // 6 vertices per glyph (two triangles)
            int quads = verts.Count / 6;
            TextAnchor a = t.alignment;
            bool centre = a == TextAnchor.UpperCenter || a == TextAnchor.MiddleCenter || a == TextAnchor.LowerCenter;
            bool right = a == TextAnchor.UpperRight || a == TextAnchor.MiddleRight || a == TextAnchor.LowerRight;
            int lineStart = 0;
            for (int q = 1; q <= quads; q++)
            {
                // A new line starts where a glyph sits left of the one before it.
                if (q < quads && verts[q * 6].position.x >= verts[(q - 1) * 6].position.x - 0.5f) continue;
                int n = q - lineStart;
                for (int k = 0; k < n; k++)
                {
                    float dx = centre ? (k - (n - 1) * 0.5f) * gap : right ? -(n - 1 - k) * gap : k * gap;
                    for (int v = 0; v < 6; v++)
                    {
                        int i = (lineStart + k) * 6 + v;
                        UIVertex u = verts[i];
                        u.position.x += dx;
                        verts[i] = u;
                    }
                }
                lineStart = q;
            }
            vh.Clear();
            vh.AddUIVertexTriangleStream(verts);
        }
    }

    /// <summary>
    /// The uGUI half of the button feel (A16, A22): pressed drops the label 2 px and lights the frame bright gold;
    /// keyboard or gamepad focus (not a click) adds a 2 px bright gold ring outside the frame.
    /// </summary>
    [DisallowMultipleComponent]
    public class UiButtonFx : MonoBehaviour, UnityEngine.EventSystems.IPointerDownHandler, UnityEngine.EventSystems.IPointerUpHandler,
        UnityEngine.EventSystems.ISelectHandler, UnityEngine.EventSystems.IDeselectHandler
    {
        /// <summary>The frame's colour at rest (null: whatever it was when the press began).</summary>
        public Color? Rest;
        Color pressRest;
        bool down;
        Image ring;
        Text label;
        Vector2 labelPos;

        Image FrameImage()
        {
            Transform f = transform.Find(UiSkin.FrameName);
            return f != null ? f.GetComponent<Image>() : null;
        }

        void SetFrame(Color c)
        {
            Image f = FrameImage();
            if (f == null) return;
            f.color = c;
            foreach (Transform st in f.transform) { Image si = st.GetComponent<Image>(); if (si != null) si.color = c; }
        }

        public void OnPointerDown(UnityEngine.EventSystems.PointerEventData e)
        {
            Selectable s = GetComponent<Selectable>();
            if (s != null && !s.IsInteractable()) return;
            Image f = FrameImage();
            pressRest = Rest ?? (f != null ? f.color : UiSkin.GoldRule);
            down = true;
            SetFrame(UiSkin.FocusGold);
            label = GetComponentInChildren<Text>();
            if (label != null) { labelPos = label.rectTransform.anchoredPosition; label.rectTransform.anchoredPosition = labelPos + new Vector2(0f, -2f); }
        }

        public void OnPointerUp(UnityEngine.EventSystems.PointerEventData e)
        {
            if (!down) return;
            down = false;
            SetFrame(Rest ?? pressRest);
            if (label != null) label.rectTransform.anchoredPosition = labelPos;
        }

        public void OnSelect(UnityEngine.EventSystems.BaseEventData e)
        {
            if (e is UnityEngine.EventSystems.PointerEventData) return; // a click selects too: the ring is for keys and pads
            Ring(true);
        }

        public void OnDeselect(UnityEngine.EventSystems.BaseEventData e) { Ring(false); }

        void OnDisable()
        {
            Ring(false);
            if (down) { down = false; if (label != null) label.rectTransform.anchoredPosition = labelPos; }
        }

        void Ring(bool on)
        {
            if (ring == null)
            {
                if (!on) return;
                RectTransform rt = new GameObject("FocusRing", typeof(RectTransform)).GetComponent<RectTransform>();
                rt.SetParent(transform, false);
                rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
                rt.offsetMin = new Vector2(-7f, -7f); rt.offsetMax = new Vector2(7f, 7f);
                ring = rt.gameObject.AddComponent<Image>();
                ring.sprite = UiSkin.FrameSprite(UiButtonSet.Hud);
                ring.type = Image.Type.Sliced;
                ring.fillCenter = false;
                ring.raycastTarget = false;
                ring.color = UiSkin.FocusGold;
            }
            ring.enabled = on;
        }
    }
}
