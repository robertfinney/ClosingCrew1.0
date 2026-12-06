using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace ClosingCrew
{
    /// <summary>
    /// All screens drawn with IMGUI (no prefabs or EventSystem needed): main menu, how to play, options, LAN screens,
    /// team huddle lobby, gameplay HUD, pause menu, victory and "you lose" menus.
    /// Laid out on a 1920x1080 virtual canvas and scaled to the screen height.
    /// Styled by the Style Guide Agent (<see cref="UiSkin"/>) to match the HUD mockup: framed lacquer panels in the
    /// corners, the day/night dial and event ribbon top centre, the player card bottom left, the hotbar with the
    /// event's flavour line bottom centre and the rest of the crew bottom right.
    /// </summary>
    public class GameHUD : MonoBehaviour
    {
        const float RefHeight = 1080f;

        GUIStyle title, gameOver, h1, h2, body, small, center, centerSmall, bigCenter, field, caps, quote, right, rightSmall;
        GUIStyle capsCenter, footStyle, nameStyle, crewName, tiny, capsSmall, moneyStyle, timerStyle;
        GUIStyle leftSmall, keyCapStyle, hotkeyStyle, capsRight, tinyWrap;
        float scale = 1f;
        float vw, vh;

        // Multiplayer screen (online and LAN)
        enum MpScreen { Home, Host, Browse, JoinIp, JoinCode }
        MpScreen mpScreen;
        bool mpOnline;          // the Host / Browse screens are for ONLINE (Relay) rather than LAN
        string mpCode = "";
        GameState lastState = GameState.MainMenu;
        string mpLobbyName, mpPassword = "", mpIp = "", mpJoinPassword = "";
        bool mpPrivate;
        LanLobby mpSelected;
        readonly List<ChecklistItem> checklist = new List<ChecklistItem>();

        void EnsureStyles()
        {
            if (title != null) return;
            Font bodyFont = UiSkin.BodyFont, boldFont = UiSkin.BodyBoldFont;
            title = new GUIStyle(GUI.skin.label) { font = UiSkin.TitleFont, fontSize = 132, alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Overflow };
            title.normal.textColor = UiSkin.Bone;
            gameOver = new GUIStyle(GUI.skin.label) { font = UiSkin.GameOverFont, fontSize = 120, alignment = TextAnchor.MiddleCenter, wordWrap = false };
            gameOver.normal.textColor = new Color(0.784f, 0.133f, 0.102f); // #C8221A (A38)
            h1 = new GUIStyle(GUI.skin.label) { font = boldFont, fontSize = 44, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            h1.normal.textColor = UiSkin.Bone;
            h2 = new GUIStyle(GUI.skin.label) { font = boldFont, fontSize = 26, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            h2.normal.textColor = UiSkin.Bone;
            caps = new GUIStyle(h2) { fontSize = 24 };
            body = new GUIStyle(GUI.skin.label) { font = bodyFont, fontSize = 22, wordWrap = true };
            body.normal.textColor = UiSkin.Bone;
            small = new GUIStyle(GUI.skin.label) { font = bodyFont, fontSize = 18, wordWrap = false, alignment = TextAnchor.MiddleLeft };
            small.normal.textColor = UiSkin.Bone;
            right = new GUIStyle(h2) { alignment = TextAnchor.MiddleRight };
            rightSmall = new GUIStyle(small) { alignment = TextAnchor.MiddleRight };
            center = new GUIStyle(body) { alignment = TextAnchor.MiddleCenter };
            centerSmall = new GUIStyle(small) { alignment = TextAnchor.MiddleCenter };
            // Wraps to two lines at a fixed 28 px instead of shrinking, so the size doesn't jump as lines rotate (D12).
            quote = new GUIStyle(GUI.skin.label) { font = bodyFont, fontSize = 28, alignment = TextAnchor.MiddleCenter, wordWrap = true, fontStyle = FontStyle.Italic };
            quote.normal.textColor = UiSkin.Bone;
            bigCenter = new GUIStyle(GUI.skin.label) { font = boldFont, fontSize = 60, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            bigCenter.normal.textColor = UiSkin.Bone;
            capsCenter = new GUIStyle(caps) { alignment = TextAnchor.MiddleCenter };
            timerStyle = new GUIStyle(h2) { fontSize = 36, alignment = TextAnchor.MiddleCenter }; // big countdown in the dial (Studio Director)
            footStyle = new GUIStyle(caps) { alignment = TextAnchor.MiddleCenter, fontSize = 20 };
            nameStyle = new GUIStyle(h2) { fontSize = 34 };
            crewName = new GUIStyle(caps) { fontSize = 18 };
            tiny = new GUIStyle(small) { fontSize = 15 };
            leftSmall = new GUIStyle(small) { alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Overflow };
            keyCapStyle = new GUIStyle(small) { font = boldFont, fontSize = 16, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Overflow };
            hotkeyStyle = new GUIStyle(keyCapStyle) { fontSize = 18 };
            capsSmall = new GUIStyle(caps) { fontSize = 19 };
            capsRight = new GUIStyle(capsSmall) { alignment = TextAnchor.MiddleRight };
            // Two-line item names in the u-boat cart panel, never under 14 px (D11).
            tinyWrap = new GUIStyle(tiny) { wordWrap = true, alignment = TextAnchor.MiddleCenter };
            moneyStyle = new GUIStyle(right) { fontSize = 34, alignment = TextAnchor.MiddleCenter };
            field = new GUIStyle(GUI.skin.textField) { font = bodyFont, fontSize = 26, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(14, 14, 4, 4) };
            Texture2D fieldBg = new Texture2D(1, 1) { hideFlags = HideFlags.DontSave };
            fieldBg.SetPixel(0, 0, new Color(0.06f, 0.05f, 0.04f, 0.95f));
            fieldBg.Apply();
            field.normal.background = field.focused.background = field.hover.background = field.active.background = fieldBg;
            field.normal.textColor = field.focused.textColor = field.hover.textColor = UiSkin.Bone;
        }

        void OnGUI()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null) return;
            EnsureStyles();
            scale = Mathf.Max(0.1f, Screen.height / RefHeight);
            vw = Screen.width / scale;
            vh = RefHeight;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
            if (Event.current.type == EventType.Repaint)
            {
                // The layout pass's HUD rects become the blockers the world labels avoid (labels are drawn first).
                blockers.Clear();
                blockers.AddRange(blockersNext);
            }
            blockersNext.Clear();

            if (gm.State != lastState)
            {
                UiSkin.ResetFocus(); // a new screen starts with the mouse in charge
                if (gm.State == GameState.Multiplayer) SetMpScreen(MpScreen.Home);
                if (lastState == GameState.Multiplayer && NetSession.Instance != null) NetSession.Instance.StopBrowsing();
                lastState = gm.State;
            }

            // Menus take keyboard and gamepad focus (A16); gameplay and the huddle keep the d-pad and A for themselves.
            bool menu = gm.State == GameState.MainMenu || gm.State == GameState.Multiplayer || gm.State == GameState.HowToPlay
                || gm.State == GameState.Options || gm.State == GameState.Victory || gm.State == GameState.Defeat
                || (gm.State == GameState.Playing && gm.Paused);
            UiSkin.BeginButtons(menu);

            switch (gm.State)
            {
                case GameState.MainMenu: DrawMainMenu(gm); break;
                case GameState.Multiplayer: DrawMultiplayer(gm); break;
                case GameState.CharacterCreator: DrawCharacterEditorFallback(gm); break;
                case GameState.HowToPlay: DrawHowToPlay(gm); break;
                case GameState.Options: DrawOptions(gm); break;
                case GameState.Roster: DrawRosterFallback(gm); break;
                case GameState.Huddle: DrawWorldOverlays(gm); DrawHuddle(gm); break;
                case GameState.Playing:
                    DrawWorldOverlays(gm);
                    DrawHud(gm);
                    DrawCountdown(gm);
                    if (gm.Paused) DrawPause(gm);
                    break;
                case GameState.Victory:
                case GameState.Defeat:
                    // The end screen stands alone: no world labels, name tags, ribbon or log under the headline (D4, D8).
                    DrawEnd(gm);
                    break;
            }
            DrawDayCurtain(gm);
        }

        /// <summary>
        /// The work-day transition: the screen fades to black after PROCEED, a "WORK DAY N" card shows while the next day's
        /// huddle is built, then everything fades back in as the lighting blends to day (drawn over every screen).
        /// </summary>
        void DrawDayCurtain(GameManager gm)
        {
            float a = gm.DayCurtain;
            if (a <= 0.001f) return;
            Fill(new Rect(0, 0, vw, vh), new Color(0f, 0f, 0f, a));
            int day = gm.State == GameState.Victory ? Mathf.Min(GameConfig.WorkDayCount, gm.WorkDay + 1) : gm.WorkDay;
            float cx = vw * 0.5f, cy = vh * 0.42f;
            Color gold = UiSkin.GoldBright;
            gold.a = a;
            Color bone = UiSkin.Bone;
            bone.a = a * 0.9f;
            Shadowed(new Rect(cx - 700, cy - 70, 1400, 110), "WORK DAY " + day, bigCenter, gold);
            Label(new Rect(cx - 700, cy + 44, 1400, 40), day >= GameConfig.WorkDayCount ? "The final day of the work week" : "Day " + day + " of " + GameConfig.WorkDayCount, center, bone);
        }

        // ------------------------------------------------------------------ helpers

        static void Fill(Rect r, Color c) { UiSkin.Fill(r, c); }

        static string Clock(float seconds)
        {
            int s = Mathf.CeilToInt(Mathf.Max(0f, seconds));
            return (s / 60) + ":" + (s % 60).ToString("00");
        }

        /// <summary>A menu-set button in the default gold tone.</summary>
        static bool Btn(Rect r, string text, UiTone tone = UiTone.Gold)
        {
            return UiSkin.Button(r, text, UiButtonSet.Menu, tone);
        }

        /// <summary>Text field with the HUD frame around it.</summary>
        string Field(Rect r, string value, int max, bool password = false)
        {
            string v = password ? GUI.PasswordField(r, value ?? "", '*', max, field) : GUI.TextField(r, value ?? "", max, field);
            UiSkin.Frame(r, UiButtonSet.Hud, UiSkin.Gold);
            return v;
        }

        /// <summary>Full-screen menu backdrop: near-black with a warm floor glow and a vignette.</summary>
        void Backdrop()
        {
            Fill(new Rect(0, 0, vw, vh), new Color(0.035f, 0.03f, 0.035f, 1f));
            UiSkin.Glow(new Rect(vw * 0.5f - vw * 0.6f, vh * 0.35f, vw * 1.2f, vh * 1.1f), new Color(0.55f, 0.16f, 0.07f, 0.35f));
            UiSkin.Glow(new Rect(vw * 0.5f - 700, -260, 1400, 700), new Color(0.85f, 0.6f, 0.3f, 0.08f));
        }

        bool WorldToGui(Vector3 world, out Vector2 gui)
        {
            gui = Vector2.zero;
            CameraRig rig = CameraRig.Instance;
            if (rig == null || rig.Cam == null) return false;
            Vector3 sp = rig.Cam.WorldToScreenPoint(world);
            if (sp.z < 0f) return false;
            gui = new Vector2(sp.x / scale, (Screen.height - sp.y) / scale);
            return true;
        }

        /// <summary>True while a world point projects inside the screen (in front of the camera).</summary>
        bool OnScreen(Vector3 world)
        {
            CameraRig rig = CameraRig.Instance;
            if (rig == null || rig.Cam == null) return false;
            Vector3 sp = rig.Cam.WorldToScreenPoint(world);
            return sp.z > 0f && sp.x >= 0f && sp.x <= Screen.width && sp.y >= 0f && sp.y <= Screen.height;
        }

        /// <summary>How far an edge arrow's centre sits in from the screen edge (virtual pixels).</summary>
        const float EdgeArrowInset = 34f;

        /// <summary>Edge arrows closer than this (virtual pixels) merge into one with a count badge (A15).</summary>
        const float EdgeArrowMerge = 40f;

        /// <summary>An edge arrow waiting to be drawn: where it points from the screen centre, its size and colour, and how many it stands for.</summary>
        struct EdgeArrow { public Vector2 dir; public Vector2 pos; public float size; public Color color; public int count; }

        readonly List<EdgeArrow> edgeArrows = new List<EdgeArrow>();

        /// <summary>
        /// When a world point is off the screen (or behind the camera), queues an arrow along the screen edge pointing
        /// toward it and returns true; returns false while the point is on screen. Queued arrows are drawn together by
        /// <see cref="DrawEdgeArrows"/>: near ones of the same colour merge here, and again across colours once placed (A15, D2).
        /// </summary>
        bool EdgeArrowIfOffscreen(Vector3 world, float size, Color color)
        {
            CameraRig rig = CameraRig.Instance;
            if (rig == null || rig.Cam == null || OnScreen(world)) return false;
            Vector3 sp = rig.Cam.WorldToScreenPoint(world);
            Vector2 p = new Vector2(sp.x / scale, (Screen.height - sp.y) / scale);
            Vector2 c = new Vector2(vw * 0.5f, vh * 0.5f);
            Vector2 d = p - c;
            if (sp.z <= 0f) d = -d; // behind the camera the projection is mirrored
            if (d.sqrMagnitude < 1e-4f) d = Vector2.up;
            float hx = vw * 0.5f - EdgeArrowInset, hy = vh * 0.5f - EdgeArrowInset;
            float t = Mathf.Min(hx / Mathf.Max(Mathf.Abs(d.x), 1e-4f), hy / Mathf.Max(Mathf.Abs(d.y), 1e-4f));
            Vector2 pos = c + d * t;
            for (int i = 0; i < edgeArrows.Count; i++)
            {
                EdgeArrow a = edgeArrows[i];
                if (a.color != color || (a.pos - pos).sqrMagnitude > EdgeArrowMerge * EdgeArrowMerge) continue;
                // Merge: the arrow stands for one more target and points at their average direction.
                a.dir = (a.dir * a.count + d.normalized) / (a.count + 1);
                a.count++;
                edgeArrows[i] = a;
                return true;
            }
            edgeArrows.Add(new EdgeArrow { dir = d.normalized, pos = pos, size = size, color = color, count = 1 });
            return true;
        }

        /// <summary>Furthest an edge arrow steps in from its rail to find a free spot (D2): it stays on the screen edge.</summary>
        const float EdgeArrowMaxInset = 48f;
        /// <summary>Furthest an edge arrow walks along its rail, either way, to find a free spot (D2).</summary>
        const float EdgeArrowMaxSlide = 420f;

        readonly List<EdgeArrow> arrowsPlaced = new List<EdgeArrow>();

        /// <summary>
        /// A point on the rail: the screen's edge rectangle inset by <paramref name="inset"/>, walked clockwise from its
        /// top-left corner by the distance <paramref name="s"/> (wrapping round).
        /// </summary>
        Vector2 RailPoint(float s, float inset)
        {
            float w = vw - 2f * inset, h = vh - 2f * inset;
            s = Mathf.Repeat(s, 2f * (w + h));
            if (s < w) return new Vector2(inset + s, inset);
            s -= w;
            if (s < h) return new Vector2(vw - inset, inset + s);
            s -= h;
            if (s < w) return new Vector2(vw - inset - s, vh - inset);
            s -= w;
            return new Vector2(inset, vh - inset - s);
        }

        /// <summary>The rail distance (see <see cref="RailPoint"/>) of the rail point nearest <paramref name="p"/>.</summary>
        float RailDistance(Vector2 p, float inset)
        {
            float w = vw - 2f * inset, h = vh - 2f * inset;
            float top = Mathf.Abs(p.y - inset), right = Mathf.Abs(vw - inset - p.x), bottom = Mathf.Abs(vh - inset - p.y), left = Mathf.Abs(p.x - inset);
            float m = Mathf.Min(Mathf.Min(top, right), Mathf.Min(bottom, left));
            if (m == top) return Mathf.Clamp(p.x - inset, 0f, w);
            if (m == right) return w + Mathf.Clamp(p.y - inset, 0f, h);
            if (m == bottom) return w + h + Mathf.Clamp(vw - inset - p.x, 0f, w);
            return 2f * w + h + Mathf.Clamp(vh - inset - p.y, 0f, h);
        }

        static Rect ArrowRect(Vector2 pos, float size)
        {
            float half = size * 0.5f + 4f;
            return new Rect(pos.x - half, pos.y - half, half * 2f, half * 2f);
        }

        /// <summary>Where a merged arrow's count badge sits: just inside the arrow, toward the screen centre.</summary>
        static Rect BadgeRect(EdgeArrow a, Vector2 pos)
        {
            Vector2 d = a.dir.sqrMagnitude > 1e-6f ? a.dir.normalized : Vector2.up;
            Vector2 b = pos - d * (a.size * 0.55f);
            return new Rect(b.x - 13f, b.y - 13f, 26f, 26f);
        }

        /// <summary>Folds <paramref name="b"/> into <paramref name="a"/>: counts add up, red (an enemy) wins over a task colour (D2).</summary>
        static EdgeArrow MergeArrow(EdgeArrow a, EdgeArrow b)
        {
            a.dir = (a.dir.normalized * a.count + b.dir.normalized * b.count) / (a.count + b.count);
            a.count += b.count;
            if (b.color == EnemyArrowColor) a.color = EnemyArrowColor;
            a.size = Mathf.Max(a.size, b.size);
            return a;
        }

        /// <summary>Merges arrows closer than <see cref="EdgeArrowMerge"/>, whatever their colour (D2).</summary>
        static void MergeClose(List<EdgeArrow> list)
        {
            for (int i = 0; i < list.Count; i++)
                for (int j = list.Count - 1; j > i; j--)
                {
                    if ((list[i].pos - list[j].pos).sqrMagnitude > EdgeArrowMerge * EdgeArrowMerge) continue;
                    list[i] = MergeArrow(list[i], list[j]);
                    list.RemoveAt(j);
                }
        }

        /// <summary>True when an arrow (and its badge) at <paramref name="pos"/> is clear of every HUD panel and the safe zone.</summary>
        bool ArrowFits(EdgeArrow a, Vector2 pos)
        {
            Rect r = ArrowRect(pos, a.size);
            Rect safe = SafeZone;
            if (Blocked(r) || r.Overlaps(safe)) return false;
            if (a.count > 1)
            {
                Rect badge = BadgeRect(a, pos);
                if (Blocked(badge) || badge.Overlaps(safe)) return false;
            }
            return true;
        }

        /// <summary>
        /// Draws the queued edge arrows (D2). Every arrow stays on the screen-edge rail: when its spot is under a HUD
        /// panel it walks along the rail (up to <see cref="EdgeArrowMaxSlide"/> either way, nearest first) and steps in
        /// at most <see cref="EdgeArrowMaxInset"/>, so it never drifts into the play area or the player-safe zone. An
        /// arrow that finds no free spot joins the nearest placed arrow. Arrows that end up close merge again, across
        /// colours (red wins, the badge shows the total); a badge is tested against the panels as well.
        /// </summary>
        void DrawEdgeArrows()
        {
            if (Event.current.type != EventType.Repaint) { edgeArrows.Clear(); return; } // they only draw; place them once a frame
            for (int i = 0; i < edgeArrows.Count; i++)
            {
                EdgeArrow a = edgeArrows[i];
                a.dir = a.dir.sqrMagnitude > 1e-6f ? a.dir.normalized : Vector2.up;
                a.pos = RailPoint(RailDistance(a.pos, EdgeArrowInset), EdgeArrowInset);
                edgeArrows[i] = a;
            }
            MergeClose(edgeArrows);

            arrowsPlaced.Clear();
            for (int i = 0; i < edgeArrows.Count; i++)
            {
                EdgeArrow a = edgeArrows[i];
                bool placed = false;
                for (float inset = EdgeArrowInset; inset <= EdgeArrowInset + EdgeArrowMaxInset + 0.1f && !placed; inset += 24f)
                {
                    float s0 = RailDistance(a.pos, inset);
                    for (float slide = 0f; slide <= EdgeArrowMaxSlide && !placed; slide += 8f)
                        for (int sign = 1; sign >= -1 && !placed; sign -= 2)
                        {
                            if (slide == 0f && sign < 0) continue;
                            Vector2 p = RailPoint(s0 + sign * slide, inset);
                            if (!ArrowFits(a, p)) continue;
                            a.pos = p;
                            placed = true;
                        }
                }
                if (placed) { arrowsPlaced.Add(a); continue; }
                // Nowhere free nearby: it joins the nearest arrow already placed (or waits until the edge clears).
                int nearest = -1;
                float best = float.MaxValue;
                for (int j = 0; j < arrowsPlaced.Count; j++)
                {
                    float d = (arrowsPlaced[j].pos - a.pos).sqrMagnitude;
                    if (d < best) { best = d; nearest = j; }
                }
                if (nearest >= 0) arrowsPlaced[nearest] = MergeArrow(arrowsPlaced[nearest], a);
            }
            MergeClose(arrowsPlaced);

            for (int i = 0; i < arrowsPlaced.Count; i++)
            {
                EdgeArrow a = arrowsPlaced[i];
                Vector2 d = a.dir.sqrMagnitude > 1e-6f ? a.dir.normalized : Vector2.up;
                UiSkin.Arrow(a.pos, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, a.size, a.color);
                if (a.count < 2) continue;
                // The badge sits inside the arrow; if a panel is there, beside it along the rail instead.
                Rect badge = BadgeRect(a, a.pos);
                Vector2 side = new Vector2(-d.y, d.x) * (a.size * 0.5f + 14f);
                if (Blocked(badge)) badge.center = a.pos + side;
                if (Blocked(badge)) badge.center = a.pos - side;
                UiSkin.CountBadge(badge.center, a.count, 24f);
            }
            edgeArrows.Clear();
        }

        /// <summary>
        /// Space between the visible top of the hair and the health bar's bottom edge, in virtual pixels (1080p canvas:
        /// real pixels at 1920x1080). Studio Director: about 10 px above an afro's top and a mohawk's spike.
        /// </summary>
        const float TagGap = 10f;
        const float TagBarHeight = 7f;
        /// <summary>Space between a crew member's feet (on screen) and the top of their stamina bar.</summary>
        const float StaminaBarGap = 6f;
        readonly List<Vector3> headTop = new List<Vector3>();

        /// <summary>The topmost on-screen point of a crew member's visible head and hair (GUI y grows downward).</summary>
        bool HeadTopOnScreen(CrewMember c, out float top)
        {
            top = float.MaxValue;
            if (c.Body == null || !c.Body.GetHeadTopPoints(headTop)) return false;
            for (int k = 0; k < headTop.Count; k++)
            {
                Vector2 p;
                if (WorldToGui(headTop[k], out p)) top = Mathf.Min(top, p.y);
            }
            return top < float.MaxValue;
        }

        /// <summary>A label shrunk to fit its rect so it is never cut off.</summary>
        void Label(Rect r, string text, GUIStyle style, Color color)
        {
            UiSkin.Text(r, text, style, color, style.fontSize);
        }

        // ------------------------------------------------------------------ clutter control (evaluation D4)

        /// <summary>HUD rects drawn this pass; world labels drawn next pass keep clear of them.</summary>
        readonly List<Rect> blockersNext = new List<Rect>();
        readonly List<Rect> blockers = new List<Rect>();
        /// <summary>Smallest size a world label or toast shrinks to (rule u: readable, never about 11 px).</summary>
        const int MinWorldLabel = 14;

        Rect Block(Rect r) { blockersNext.Add(r); return r; }

        /// <summary>World labels already drawn this pass, so a nearer label never prints over another.</summary>
        readonly List<Rect> labelsPlaced = new List<Rect>();

        bool Blocked(Rect r)
        {
            for (int i = 0; i < blockers.Count; i++) if (blockers[i].Overlaps(r)) return true;
            return false;
        }

        bool OverlapsPlacedLabel(Rect r, float textWidth)
        {
            Rect t = new Rect(r.center.x - textWidth * 0.5f - 4f, r.y + 2f, textWidth + 8f, r.height - 4f); // the text, not its box
            for (int i = 0; i < labelsPlaced.Count; i++) if (labelsPlaced[i].Overlaps(t)) return true;
            labelsPlaced.Add(t);
            return false;
        }

        /// <summary>Height of a world prompt's plate, and the key cap inside it (A36, the mockup's "E | Stock Shelf").</summary>
        const float PromptPlate = 34f, KeyCap = 22f;

        readonly Dictionary<string, KeyValuePair<string, string>> promptKeys = new Dictionary<string, KeyValuePair<string, string>>();

        /// <summary>
        /// Splits "Stray cart [E]  2/4 boxes" into the key ("E") and the text without it ("Stray cart  2/4 boxes").
        /// Cached per distinct text, so OnGUI builds no strings once a prompt has been seen.
        /// </summary>
        KeyValuePair<string, string> SplitKey(string text)
        {
            KeyValuePair<string, string> kv;
            if (promptKeys.TryGetValue(text, out kv)) return kv;
            int open = text.IndexOf('['), close = open >= 0 ? text.IndexOf(']', open + 1) : -1;
            if (open >= 0 && close > open + 1 && close - open <= 6)
                kv = new KeyValuePair<string, string>(text.Substring(open + 1, close - open - 1), (text.Substring(0, open).TrimEnd() + " " + text.Substring(close + 1).TrimStart()).Trim());
            else kv = new KeyValuePair<string, string>(null, text);
            if (promptKeys.Count > 512) promptKeys.Clear();
            promptKeys[text] = kv;
            return kv;
        }

        /// <summary>Nearest a world prompt's plate comes to the screen edge (D10).</summary>
        const float PlateMargin = 12f;

        /// <summary>The plate the last <see cref="WorldLabel"/> drew, so its progress bar or icon sits on it.</summary>
        Rect lastPlate;

        /// <summary>
        /// A world-space prompt on a framed HUD plate, with the interact key as a gold key cap on its left when the
        /// text names one ("[E]"). The whole 34 px plate is kept inside a 12 px screen margin and tested against the HUD
        /// panels, the log and the ribbon (D10); a plate that would sit on one, or over a nearer prompt, is not drawn.
        /// </summary>
        bool WorldLabel(Rect r, string text, Color color)
        {
            KeyValuePair<string, string> kv = SplitKey(text);
            string key = kv.Key, prompt = kv.Value;
            float capW = key != null ? Mathf.Max(KeyCap, UiSkin.Width(key, keyCapStyle, 16) + 8f) : 0f;
            float textMax = Mathf.Min(r.width, vw - 2f * PlateMargin) - 24f - (key != null ? capW + 8f : 0f);
            int size = UiSkin.FitSize(prompt, centerSmall, new Rect(0, 0, textMax, r.height), centerSmall.fontSize, MinWorldLabel);
            string shown = UiSkin.Ellipsize(prompt, centerSmall, size, textMax);
            float tw = Mathf.Min(textMax, UiSkin.Width(shown, centerSmall, size));
            float plateW = tw + 24f + (key != null ? capW + 8f : 0f);
            Rect plate = new Rect(r.center.x - plateW * 0.5f, r.center.y - PromptPlate * 0.5f, plateW, PromptPlate);
            plate.x = Mathf.Clamp(plate.x, PlateMargin, Mathf.Max(PlateMargin, vw - plateW - PlateMargin));
            plate.y = Mathf.Clamp(plate.y, PlateMargin, vh - PromptPlate - PlateMargin);
            if (Blocked(plate)) return false;
            if (OverlapsPlacedLabel(plate, plate.width - 8f)) return false;
            lastPlate = plate;
            UiSkin.HudPanel(plate, UiSkin.GoldRule, 0.88f);
            float x = plate.x + 12f;
            if (key != null)
            {
                Rect cap = new Rect(x, plate.center.y - KeyCap * 0.5f, capW, KeyCap);
                Fill(cap, UiSkin.Gold); // #BD9452 key cap
                Fill(new Rect(cap.x, cap.yMax - 3f, cap.width, 3f), new Color(0.55f, 0.4f, 0.2f)); // its lower lip
                UiSkin.Text(new Rect(cap.x, cap.y - 1f, cap.width, cap.height), key, keyCapStyle, UiSkin.InkLine, 16);
                x = cap.xMax + 8f;
            }
            UiSkin.Text(new Rect(x, plate.y, tw + 4f, plate.height), shown, leftSmall, color, size, true);
            return true;
        }

        /// <summary>
        /// A line of text on a 60 % ink plate sized to the text, so it never floats unbacked over the world (D9). The
        /// plate is a blocker for the world prompts.
        /// </summary>
        void PlatedText(Rect r, string text, GUIStyle style, Color color)
        {
            int size = UiSkin.FitSize(text, style, r, style.fontSize, UiSkin.MinTextSize);
            float tw = Mathf.Min(r.width, UiSkin.Width(text, style, size));
            Rect plate = Block(new Rect(r.center.x - tw * 0.5f - 18f, r.y - 3f, tw + 36f, r.height + 6f));
            Fill(plate, new Color(UiSkin.InkLine.r, UiSkin.InkLine.g, UiSkin.InkLine.b, 0.6f));
            UiSkin.Text(r, text, style, color, style.fontSize, true);
        }

        void Shadowed(Rect r, string text, GUIStyle style, Color color)
        {
            r.x = Mathf.Clamp(r.x, 6f, Mathf.Max(6f, vw - r.width - 6f)); // never off the screen edge
            UiSkin.Text(r, text, style, color, style.fontSize, true);
        }

        // ------------------------------------------------------------------ menus

        /// <summary>The main menu's title logo (Resources/UiArt/TitleLogo), or null. Drawn at its source aspect: the import
        /// may round a non-power-of-two texture to a power of two.</summary>
        static Texture2D TitleLogo
        {
            get
            {
                if (!titleLogoLoaded) { titleLogo = Resources.Load<Texture2D>("UiArt/TitleLogo"); titleLogoLoaded = true; }
                return titleLogo;
            }
        }
        static Texture2D titleLogo;
        static bool titleLogoLoaded;
        /// <summary>Width over height of the logo as drawn (1800 x 800).</summary>
        public const float TitleLogoAspect = 1800f / 800f;

        void DrawMainMenu(GameManager gm)
        {
            Backdrop();
            MenuBackdrop.Draw(vw, vh); // a dim, misty store silhouette behind the buttons (improvement 9, Studio Director)
            float cx = vw * 0.5f;
            Texture2D logo = TitleLogo;
            float y, w = 520f, h, step;
            if (logo != null)
            {
                // The title logo: a melting old-school grocery sign (Tools/UiArt/generate_title_logo.py).
                float lh = 420f, lw = lh * TitleLogoAspect;
                // A weak bloom only, so the sign's edge stays crisp (A40, Technical Artist via T7).
                UiSkin.Glow(new Rect(cx - lw * 0.5f, 20, lw, lh - 60), new Color(0.9f, 0.2f, 0.1f, 0.10f));
                GUI.DrawTexture(new Rect(cx - lw * 0.5f, 0f, lw, lh), logo, ScaleMode.StretchToFill, true);
                Label(new Rect(cx - 600, 402, 1200, 40), "The crew of a grocery store must survive the end of the world.", center, UiSkin.Bone);
                Label(new Rect(cx - 600, 440, 1200, 30), "Co-op Survival Post-Apocalyptic Roguelite  ·  1-4 players, local, LAN or online  ·  Prototype build", centerSmall, UiSkin.BoneDim);
                Fill(new Rect(cx - 220, 478, 440, 2), UiSkin.Gold);
                y = 496f; h = 64f; step = 86f; // a 22 px gap: stacked studs never touch (A16)
            }
            else
            {
                // Without the logo texture: Kingsthings Serifique with a warm neon-red bloom.
                UiSkin.Glow(new Rect(cx - 640, 40, 1280, 260), new Color(0.9f, 0.2f, 0.1f, 0.28f));
                Shadowed(new Rect(cx - 760, 70, 1520, 170), "CLOSING CREW", title, UiSkin.Bone); // all capitals (Studio Director)
                Label(new Rect(cx - 600, 235, 1200, 40), "The crew of a grocery store must survive the end of the world.", center, UiSkin.Bone);
                Label(new Rect(cx - 600, 275, 1200, 30), "Co-op Survival Post-Apocalyptic Roguelite  ·  1-4 players, local, LAN or online  ·  Prototype build", centerSmall, UiSkin.BoneDim);
                Fill(new Rect(cx - 220, 318, 440, 2), UiSkin.Gold);
                y = 350f; h = 68f; step = 94f;
            }
            if (Btn(new Rect(cx - w * 0.5f, y, w, h), "SINGLEPLAYER", UiTone.Red)) gm.OpenRoster(false); // the character roster first
            y += step;
            if (Btn(new Rect(cx - w * 0.5f, y, w, h), "MULTIPLAYER")) gm.OpenRoster(true);
            y += step;
            if (Btn(new Rect(cx - w * 0.5f, y, w, h), "CHARACTER EDITOR")) gm.OpenCharacterCreator();
            y += step;
            if (Btn(new Rect(cx - w * 0.5f, y, w, h), "HOW TO PLAY")) gm.OpenHowToPlay();
            y += step;
            if (Btn(new Rect(cx - w * 0.5f, y, w, h), "OPTIONS")) gm.OpenOptions();
            // QUIT is secondary: grey, shorter and set apart, so red reads as the one primary action (A16).
            y += h + 24f;
            if (Btn(new Rect(cx - w * 0.5f, y, w, 48f), "QUIT", UiTone.Grey)) gm.Quit();

            string money = "Store funds: $" + gm.StoreFunds + "     ";
            for (int i = 0; i < GameConfig.MaxPlayers; i++) money += "P" + (i + 1) + ": $" + SaveData.LoadMoney(i) + "   ";
            Label(new Rect(cx - 700, vh - 90, 1400, 30), money, centerSmall, UiSkin.SalesGold);
            Label(new Rect(cx - 700, vh - 55, 1400, 30), "Gamepad players: press Start to begin, then A in the huddle to join.", centerSmall, UiSkin.BoneDim);
        }

        // ------------------------------------------------------------------ multiplayer (LAN)

        void SetMpScreen(MpScreen s) { SetMpScreen(s, mpOnline); }

        void SetMpScreen(MpScreen s, bool online)
        {
            NetSession ns = NetSession.Get();
            mpOnline = online || !NetSession.LanAvailable; // the browser build is online-only
            if (ns != null)
            {
                if (s != MpScreen.Browse) ns.StopBrowsing();
                else if (mpOnline) ns.StartBrowsingOnline();
                else ns.StartBrowsing();
            }
            if (s == MpScreen.Host && string.IsNullOrEmpty(mpLobbyName)) mpLobbyName = NetSession.DefaultLobbyName();
            mpSelected = null;
            if (mpScreen != s) UiSkin.ResetFocus();
            mpScreen = s;
        }

        /// <summary>
        /// GDD Procedures: create a multiplayer game, or join a public or private lobby (private needs the host's
        /// password). ONLINE goes through Unity Relay (anywhere, and the only kind in the browser build); LAN is direct
        /// on the local network, with this PC's IP address shown at the top.
        /// </summary>
        void DrawMultiplayer(GameManager gm)
        {
            NetSession ns = NetSession.Get();
            Backdrop();
            float cx = vw * 0.5f;
            bool lan = NetSession.LanAvailable;
            Shadowed(new Rect(cx - 600, 50, 1200, 70), "MULTIPLAYER", h1, UiSkin.Bone);
            string sub = mpScreen == MpScreen.Home ? (lan ? NetAddress.Describe(ns != null ? ns.LocalAddresses : null) : "Online play")
                : mpOnline ? "ONLINE  ·  anywhere, through Unity Relay" : "LAN  ·  " + NetAddress.Describe(ns != null ? ns.LocalAddresses : null);
            Label(new Rect(cx - 700, 125, 1400, 36), sub, center, UiSkin.GoldBright);
            if (ns != null && !string.IsNullOrEmpty(ns.LastError))
                Label(new Rect(cx - 700, 165, 1400, 34), ns.LastError, center, new Color(1f, 0.4f, 0.35f));
            if (ns == null) return;

            if (ns.State == NetSession.Status.Connecting || ns.State == NetSession.Status.Connected)
            {
                string waiting = !string.IsNullOrEmpty(ns.ProgressText) ? ns.ProgressText : "Joining " + ns.HostAddress + " ...";
                Label(new Rect(cx - 600, 330, 1200, 50), waiting, center, UiSkin.Bone);
                if (Btn(new Rect(cx - 200, 420, 400, 70), "CANCEL", UiTone.Blood)) ns.Stop();
                return;
            }

            float w = 560f;
            float y = 240f;
            switch (mpScreen)
            {
                case MpScreen.Home:
                {
                    float colW = 520f;
                    float onlineX = lan ? cx - colW - 30f : cx - colW * 0.5f;
                    float lanX = cx + 30f;
                    Label(new Rect(onlineX, y, colW, 40), "ONLINE", center, UiSkin.GoldBright);
                    if (lan) Label(new Rect(lanX, y, colW, 40), "LAN", center, UiSkin.GoldBright);
                    float by = y + 50f;
                    if (Btn(new Rect(onlineX, by, colW, 70), "HOST ONLINE GAME", UiTone.Red)) SetMpScreen(MpScreen.Host, true);
                    if (Btn(new Rect(onlineX, by + 85, colW, 70), "BROWSE ONLINE GAMES")) SetMpScreen(MpScreen.Browse, true);
                    if (Btn(new Rect(onlineX, by + 170, colW, 70), "JOIN BY CODE")) SetMpScreen(MpScreen.JoinCode, true);
                    if (lan)
                    {
                        if (Btn(new Rect(lanX, by, colW, 70), "HOST LAN GAME", UiTone.Red)) SetMpScreen(MpScreen.Host, false);
                        if (Btn(new Rect(lanX, by + 85, colW, 70), "BROWSE LAN GAMES")) SetMpScreen(MpScreen.Browse, false);
                        if (Btn(new Rect(lanX, by + 170, colW, 70), "JOIN BY IP ADDRESS")) SetMpScreen(MpScreen.JoinIp, false);
                    }
                    if (Btn(new Rect(cx - w * 0.5f, by + 275, w, 70), "BACK")) gm.OpenRoster(true); // back to the character roster
                    Label(new Rect(cx - 700, vh - 120, 1400, 30), "Up to " + GameConfig.MaxPlayers + " players. ONLINE works anywhere: share the join code from your huddle.", centerSmall, UiSkin.BoneDim);
                    Label(new Rect(cx - 700, vh - 88, 1400, 30), lan ? "LAN: everyone on the same network; allow Closing Crew through Windows Firewall when asked. The host runs the work day."
                        : "The host's game runs the work day: keep its browser tab in front while you play.", centerSmall, UiSkin.BoneDim);
                    break;
                }

                case MpScreen.Host:
                    UiSkin.Panel(new Rect(cx - 460, y - 24, 920, mpPrivate ? 300 : 225));
                    Label(new Rect(cx - 420, y, 300, 50), "Lobby name", h2, UiSkin.Bone);
                    mpLobbyName = Field(new Rect(cx - 100, y, 520, 50), mpLobbyName, GameConfig.NetMaxNameLength);
                    y += 75;
                    Label(new Rect(cx - 420, y, 300, 50), "Lobby type", h2, UiSkin.Bone);
                    if (ToggleButton(new Rect(cx - 100, y, 250, 50), "PUBLIC", !mpPrivate)) mpPrivate = false;
                    if (ToggleButton(new Rect(cx + 170, y, 250, 50), "PRIVATE", mpPrivate)) mpPrivate = true;
                    y += 75;
                    if (mpPrivate)
                    {
                        Label(new Rect(cx - 420, y, 300, 50), "Password", h2, UiSkin.Bone);
                        mpPassword = Field(new Rect(cx - 100, y, 520, 50), mpPassword, GameConfig.NetMaxPasswordLength, true);
                        y += 75;
                    }
                    string who = mpPrivate ? "Players need this password to join."
                        : mpOnline ? "Anyone online can find and join your game." : "Anyone on your network can join.";
                    Label(new Rect(cx - 600, y, 1200, 30), who, centerSmall, UiSkin.BoneDim);
                    y += 60;
                    if (Btn(new Rect(cx - w * 0.5f, y, w, 70), mpOnline ? "HOST ONLINE" : "HOST", UiTone.Red))
                    {
                        if (mpOnline) ns.HostOnline(mpLobbyName, mpPrivate, mpPassword);
                        else ns.Host(mpLobbyName, mpPrivate, mpPassword);
                    }
                    y += 85;
                    if (Btn(new Rect(cx - w * 0.5f, y, w, 70), "BACK")) SetMpScreen(MpScreen.Home);
                    break;

                case MpScreen.Browse:
                    DrawBrowse(ns, cx, y);
                    break;

                case MpScreen.JoinIp:
                    UiSkin.Panel(new Rect(cx - 460, y - 24, 920, 160));
                    Label(new Rect(cx - 420, y, 300, 50), "Host IP", h2, UiSkin.Bone);
                    mpIp = Field(new Rect(cx - 100, y, 520, 50), mpIp, 15);
                    y += 75;
                    Label(new Rect(cx - 420, y, 300, 50), "Password", h2, UiSkin.Bone);
                    mpJoinPassword = Field(new Rect(cx - 100, y, 520, 50), mpJoinPassword, GameConfig.NetMaxPasswordLength, true);
                    y += 60;
                    Label(new Rect(cx - 600, y + 10, 1200, 30), "Ask the host for the IP shown on their screen. Leave the password empty for a public lobby.", centerSmall, UiSkin.BoneDim);
                    y += 60;
                    if (Btn(new Rect(cx - w * 0.5f, y, w, 70), "JOIN", UiTone.Red)) ns.Join(mpIp, GameConfig.NetGamePort, mpJoinPassword);
                    y += 85;
                    if (Btn(new Rect(cx - w * 0.5f, y, w, 70), "BACK")) SetMpScreen(MpScreen.Home);
                    break;

                case MpScreen.JoinCode:
                    UiSkin.Panel(new Rect(cx - 460, y - 24, 920, 160));
                    Label(new Rect(cx - 420, y, 300, 50), "Join code", h2, UiSkin.Bone);
                    mpCode = Field(new Rect(cx - 100, y, 520, 50), mpCode, 12);
                    y += 75;
                    Label(new Rect(cx - 420, y, 300, 50), "Password", h2, UiSkin.Bone);
                    mpJoinPassword = Field(new Rect(cx - 100, y, 520, 50), mpJoinPassword, GameConfig.NetMaxPasswordLength, true);
                    y += 60;
                    Label(new Rect(cx - 600, y + 10, 1200, 30), "Ask the host for the join code shown in their huddle. Leave the password empty for a public lobby.", centerSmall, UiSkin.BoneDim);
                    y += 60;
                    if (Btn(new Rect(cx - w * 0.5f, y, w, 70), "JOIN", UiTone.Red)) ns.JoinOnline(mpCode, mpJoinPassword);
                    y += 85;
                    if (Btn(new Rect(cx - w * 0.5f, y, w, 70), "BACK")) SetMpScreen(MpScreen.Home);
                    break;
            }
        }

        void DrawBrowse(NetSession ns, float cx, float y)
        {
            List<LanLobby> lobbies;
            string error;
            bool searching;
            if (mpOnline)
            {
                OnlineBrowser ob = ns.OnlineBrowser;
                lobbies = ob != null ? ob.Lobbies : null;
                error = ob != null ? ob.Error : null;
                searching = ob == null || ob.Searching;
            }
            else
            {
                LanDiscovery browser = ns.Browser;
                lobbies = browser != null ? browser.Lobbies : null;
                error = browser != null ? browser.Error : null;
                searching = true;
            }
            if (!string.IsNullOrEmpty(error))
                Label(new Rect(cx - 700, y - 40, 1400, 30), error, centerSmall, new Color(1f, 0.4f, 0.35f));
            if (lobbies == null || lobbies.Count == 0)
            {
                string none = !mpOnline ? "Looking for games on your network..."
                    : searching ? "Looking for online games..." : "No online games right now. Host one, or JOIN BY CODE.";
                Label(new Rect(cx - 600, y + 40, 1200, 40), none, center, UiSkin.Bone);
            }
            else
            {
                for (int i = 0; i < lobbies.Count && i < 6; i++)
                {
                    LanLobby l = lobbies[i];
                    LobbyBeacon b = l.beacon;
                    Rect row = new Rect(cx - 640, y, 1280, 58);
                    UiSkin.HudPanel(row, mpSelected == l ? UiSkin.GoldBright : UiSkin.Gold);
                    Label(new Rect(row.x + 16, y + 9, 510, 40), b.name, body, UiSkin.Bone);
                    Label(new Rect(row.x + 540, y + 14, 210, 30), l.online ? "online" : l.address, small, UiSkin.BoneDim);
                    Label(new Rect(row.x + 760, y + 14, 90, 30), b.players + "/" + b.maxPlayers, small, UiSkin.Bone);
                    Label(new Rect(row.x + 860, y + 14, 140, 30), b.isPrivate ? "PRIVATE" : "PUBLIC", small, b.isPrivate ? new Color(1f, 0.7f, 0.3f) : UiSkin.MoneyGreen);
                    string why = b.version != GameConfig.NetProtocolVersion ? "Other version" : !b.open ? "In progress" : b.players >= b.maxPlayers ? "Full" : null;
                    if (why != null) Label(new Rect(row.x + 1010, y + 14, 260, 30), why, small, UiSkin.BoneDim);
                    else if (UiSkin.Button(new Rect(row.x + 1060, y + 7, 200, 44), "JOIN", UiButtonSet.Hud, UiTone.Red))
                    {
                        if (b.isPrivate) { mpSelected = l; mpJoinPassword = ""; }
                        else ns.JoinLobby(l, "");
                    }
                    y += 70;
                }
            }

            y = Mathf.Max(y + 20f, 700f);
            if (mpSelected != null)
            {
                Label(new Rect(cx - 640, y, 520, 50), "Password for " + mpSelected.beacon.name, h2, UiSkin.Bone);
                mpJoinPassword = Field(new Rect(cx - 100, y, 400, 50), mpJoinPassword, GameConfig.NetMaxPasswordLength, true);
                if (UiSkin.Button(new Rect(cx + 320, y, 200, 50), "JOIN", UiButtonSet.Hud, UiTone.Red)) ns.JoinLobby(mpSelected, mpJoinPassword);
                y += 70;
            }
            if (Btn(new Rect(cx - 280, Mathf.Max(y, vh - 140), 560, 70), "BACK")) SetMpScreen(MpScreen.Home);
        }

        bool ToggleButton(Rect r, string text, bool on)
        {
            return UiSkin.Button(r, text, UiButtonSet.Hud, on ? UiTone.Red : UiTone.Gold, on);
        }

        /// <summary>
        /// The Character Editor screen is the CharacterEditor prefab (a uGUI canvas the GameManager opens), so IMGUI
        /// draws nothing over it. Only if the prefab isn't registered does this say so.
        /// </summary>
        void DrawCharacterEditorFallback(GameManager gm)
        {
            if (gm.MenuEditor != null) return;
            Backdrop();
            float cx = vw * 0.5f;
            Label(new Rect(cx - 600, 300, 1200, 70), "CHARACTER EDITOR", h1, UiSkin.Bone);
            Label(new Rect(cx - 600, 390, 1200, 80), "The Character Editor prefab isn't registered. Run Closing Crew > Character Pipeline > Register Crew For Game.", center, UiSkin.Bone);
            if (Btn(new Rect(cx - 200, 520, 400, 70), "BACK")) gm.OpenMainMenu();
        }

        /// <summary>The roster is a uGUI canvas; only if it can't be built does IMGUI say so.</summary>
        void DrawRosterFallback(GameManager gm)
        {
            if (gm.Roster != null) return;
            Backdrop();
            float cx = vw * 0.5f;
            Label(new Rect(cx - 600, 300, 1200, 70), "CHARACTER ROSTER", h1, UiSkin.Bone);
            Label(new Rect(cx - 600, 390, 1200, 80), "The Character Editor prefab isn't registered. Run Closing Crew > Character Pipeline > Register Crew For Game.", center, UiSkin.Bone);
            if (Btn(new Rect(cx - 200, 520, 400, 70), "BACK")) gm.OpenMainMenu();
        }

        GUIStyle slider, sliderThumb;
        float nextTestSound;

        /// <summary>OPTIONS: master volume (everything the game plays), sound effects volume and music volume. Saved on
        /// BACK / Esc. Opened from the main menu, or from the PAUSED menu during a work day (BACK returns there).</summary>
        void DrawOptions(GameManager gm)
        {
            if (slider == null)
            {
                // The track is drawn by VolumeRow; the slider itself only places the handle, centred on the track.
                slider = new GUIStyle();
                Texture2D thumbTex = new Texture2D(1, 1) { hideFlags = HideFlags.DontSave };
                thumbTex.SetPixel(0, 0, UiSkin.GoldBright);
                thumbTex.Apply();
                sliderThumb = new GUIStyle { fixedWidth = 22, fixedHeight = 34 };
                sliderThumb.normal.background = thumbTex;
                sliderThumb.hover.background = thumbTex;
                sliderThumb.active.background = thumbTex;
            }
            if (ControlsOpen) { DrawControls(gm); return; }
            Backdrop();
            float cx = vw * 0.5f;
            Shadowed(new Rect(cx - 600, 90, 1200, 70), "OPTIONS", h1, UiSkin.Bone);
            UiSkin.Panel(new Rect(cx - 480, 240, 960, 590));
            float y = 280f;
            float master = VolumeRow(cx, y, "MASTER VOLUME", GameSettings.MasterVolume);
            if (master != GameSettings.MasterVolume) GameSettings.MasterVolume = master;
            Label(new Rect(cx - 420, y + 56, 840, 28), "Everything the game plays.", centerSmall, UiSkin.BoneDim);
            y += 130f;
            float before = GameSettings.SfxVolume;
            float effects = VolumeRow(cx, y, "SOUND EFFECTS", before);
            if (effects != before) GameSettings.SfxVolume = effects;
            Label(new Rect(cx - 420, y + 56, 840, 28), "Hits, pickups, registers, alarms and other sound effects only.", centerSmall, UiSkin.BoneDim);
            if (!Mathf.Approximately(before, GameSettings.SfxVolume) && Time.unscaledTime >= nextTestSound)
            {
                nextTestSound = Time.unscaledTime + 0.25f;
                Sfx.Play(SfxId.Pickup); // hear the new level
            }
            y += 130f;
            float music = VolumeRow(cx, y, "MUSIC", GameSettings.MusicVolume);
            if (music != GameSettings.MusicVolume) GameSettings.MusicVolume = music;
            Label(new Rect(cx - 420, y + 56, 840, 28), "The synthwave and dark ambient score only.", centerSmall, UiSkin.BoneDim);

            y += 130f;
            if (ToggleButton(new Rect(cx - 420, y, 400, 54), "POST-PROCESSING: " + (PostFx.Enabled ? "ON" : "OFF"), PostFx.Enabled)) PostFx.Enabled = !PostFx.Enabled;
            if (ToggleButton(new Rect(cx + 20, y, 400, 54), "SCREEN SHAKE: " + (ScreenShake.Enabled ? "ON" : "OFF"), ScreenShake.Enabled)) ScreenShake.Enabled = !ScreenShake.Enabled;

            if (Btn(new Rect(cx - 420, vh - 200, 400, 70), "CONTROLS")) ControlsOpen = true;
            if (Btn(new Rect(cx + 20, vh - 200, 400, 70), "BACK"))
            {
                if (PauseOptionsOpen) gm.ClosePauseOptions(); // back to PAUSED
                else gm.CloseOptions();
            }
        }

        // ------------------------------------------------------------------ CONTROLS (Options)

        /// <summary>True while Options shows its CONTROLS screen (Esc goes back to Options instead of the main menu).</summary>
        public static bool ControlsOpen;

        /// <summary>True while the PAUSED menu shows OPTIONS (the work day stays in its Playing state behind it).</summary>
        public static bool PauseOptionsOpen;
        ControlScheme controlsTab = ControlScheme.KeyboardMouse;
        int listenAction = -1, listenSlot;
        float listenStarted;
        const float ListenTimeout = 8f;

        void StopListening()
        {
            listenAction = -1;
            ControlBindings.Listening = false;
        }

        /// <summary>
        /// CONTROLS: rebind keyboard + mouse and controller actions (two bindings each; click one, then press the new key or
        /// button), and choose what each on-screen touch button does, which side the stick sits on and the button size.
        /// Changes save at once. RESET puts the tab back to the game's original controls.
        /// </summary>
        void DrawControls(GameManager gm)
        {
            Backdrop();
            float cx = vw * 0.5f;
            Shadowed(new Rect(cx - 600, 50, 1200, 70), "CONTROLS", h1, UiSkin.Bone);
            // The MOBILE tab only where the touch scheme exists (Android / iOS): not in Windows or WebGL builds.
            string[] tabs = TouchControls.Active ? new[] { "KEYBOARD + MOUSE", "CONTROLLER", "MOBILE" } : new[] { "KEYBOARD + MOUSE", "CONTROLLER" };
            if ((int)controlsTab >= tabs.Length) controlsTab = ControlScheme.KeyboardMouse;
            float tabX = cx - tabs.Length * 185f + 15f;
            for (int t = 0; t < tabs.Length; t++)
            {
                if (ToggleButton(new Rect(tabX + t * 370, 140, 340, 54), tabs[t], (int)controlsTab == t) && (int)controlsTab != t)
                {
                    StopListening();
                    controlsTab = (ControlScheme)t;
                }
            }
            Rect panel = new Rect(cx - 640, 214, 1280, 690);
            UiSkin.Panel(panel);
            Rect cancel = new Rect(cx - 200, vh - 160, 400, 64);

            if (controlsTab == ControlScheme.Touch) DrawTouchControls(cx, panel);
            else DrawBindingRows(cx, panel, cancel);

            if (listenAction >= 0)
            {
                ControlAction a = (ControlAction)listenAction;
                Label(new Rect(cx - 600, panel.yMax + 6, 1200, 36),
                    (controlsTab == ControlScheme.Gamepad ? "Press a controller button for " : "Press a key or mouse button for ") +
                    ControlBindings.ActionName(a, controlsTab).ToUpperInvariant() + " (" + Mathf.CeilToInt(ListenTimeout - (Time.unscaledTime - listenStarted)) + ")",
                    center, UiSkin.GoldBright);
                if (Btn(cancel, "CANCEL")) { StopListening(); return; }
                if (Time.unscaledTime - listenStarted > ListenTimeout) { StopListening(); return; }
                if (Time.unscaledTime - listenStarted > 0.2f) // the click that started listening doesn't count
                {
                    string path = ControlBindings.ListenFor(controlsTab);
                    // A mouse click on CANCEL is a cancel, not a binding.
                    if (path != null && path.StartsWith("<Mouse>") && cancel.Contains(Event.current.mousePosition)) path = null;
                    if (path != null)
                    {
                        ControlBindings.Bind(controlsTab, a, listenSlot, path);
                        StopListening();
                    }
                }
                return;
            }

            if (Btn(new Rect(cx - 420, vh - 160, 400, 64), "RESET TO DEFAULTS", UiTone.Red))
                ControlBindings.ResetToDefaults(controlsTab);
            if (Btn(new Rect(cx + 20, vh - 160, 400, 64), "BACK")) { StopListening(); ControlsOpen = false; }
        }

        void DrawBindingRows(float cx, Rect panel, Rect cancel)
        {
            ControlAction[] actions = controlsTab == ControlScheme.Gamepad ? ControlBindings.GamepadActions : ControlBindings.KeyboardActions;
            float rowH = Mathf.Min(50f, (panel.height - 70f) / actions.Length);
            float y = panel.y + 20f;
            Label(new Rect(panel.x + 40, y, 520, 34), "ACTION", caps, UiSkin.BoneDim);
            Label(new Rect(cx + 20, y, 290, 34), "PRIMARY", caps, UiSkin.BoneDim);
            Label(new Rect(cx + 330, y, 290, 34), "SECONDARY", caps, UiSkin.BoneDim);
            y += 42f;
            for (int i = 0; i < actions.Length; i++)
            {
                ControlAction a = actions[i];
                Label(new Rect(panel.x + 40, y, 620, rowH), ControlBindings.ActionName(a, controlsTab), body, UiSkin.Bone);
                for (int s = 0; s < ControlBindings.Slots; s++)
                {
                    bool waiting = listenAction == (int)a && listenSlot == s;
                    string shown = waiting ? "PRESS..." : ControlBindings.DisplayName(ControlBindings.Path(controlsTab, a, s)).ToUpperInvariant();
                    if (ToggleButton(new Rect(cx + 20 + s * 310, y + 2, 290, rowH - 6), shown, waiting) && listenAction < 0)
                    {
                        listenAction = (int)a;
                        listenSlot = s;
                        listenStarted = Time.unscaledTime;
                        ControlBindings.Listening = true;
                    }
                }
                y += rowH;
            }
            if (controlsTab == ControlScheme.Gamepad)
                Label(new Rect(panel.x + 40, panel.yMax - 40, panel.width - 80, 30), "The left stick moves and the right stick aims.", small, UiSkin.BoneDim);
        }

        void DrawTouchControls(float cx, Rect panel)
        {
            string[] places = { "Big button (thumb)", "Button 2", "Button 3", "Button 4", "Small button 1", "Small button 2", "Small button 3", "Small button 4" };
            float y = panel.y + 24f;
            Label(new Rect(panel.x + 40, y, 1200, 34), "ON-SCREEN BUTTON  >  ACTION   (the stick moves and aims; II pauses)", caps, UiSkin.BoneDim);
            y += 46f;
            for (int i = 0; i < ControlBindings.TouchButtons; i++)
            {
                ControlAction a = ControlBindings.TouchButton(i);
                Label(new Rect(panel.x + 40, y, 520, 52), places[i], body, UiSkin.Bone);
                int k = System.Array.IndexOf(ControlBindings.TouchActions, a);
                if (UiSkin.Button(new Rect(cx - 40, y + 4, 64, 46), "<", UiButtonSet.Hud, UiTone.Gold))
                    ControlBindings.SetTouchButton(i, ControlBindings.TouchActions[(k - 1 + ControlBindings.TouchActions.Length) % ControlBindings.TouchActions.Length]);
                Label(new Rect(cx + 34, y, 420, 52), ControlBindings.ActionName(a, ControlScheme.Touch).ToUpperInvariant(), center, UiSkin.GoldBright);
                if (UiSkin.Button(new Rect(cx + 464, y + 4, 64, 46), ">", UiButtonSet.Hud, UiTone.Gold))
                    ControlBindings.SetTouchButton(i, ControlBindings.TouchActions[(k + 1) % ControlBindings.TouchActions.Length]);
                y += 56f;
            }
            y += 14f;
            if (ToggleButton(new Rect(cx - 560, y, 520, 54), "STICK ON THE " + (ControlBindings.TouchStickOnRight ? "RIGHT" : "LEFT"), ControlBindings.TouchStickOnRight))
                ControlBindings.TouchStickOnRight = !ControlBindings.TouchStickOnRight;
            string[] sizes = { "SMALL", "MEDIUM", "LARGE" };
            if (ToggleButton(new Rect(cx + 40, y, 520, 54), "BUTTON SIZE: " + sizes[ControlBindings.TouchButtonSize], false))
                ControlBindings.TouchButtonSize = (ControlBindings.TouchButtonSize + 1) % 3;
        }

        float VolumeRow(float cx, float y, string name, float value)
        {
            Label(new Rect(cx - 440, y, 330, 50), name, caps, UiSkin.Bone);
            Rect track = new Rect(cx - 100, y + 18, 420, 14);
            UiSkin.SegmentBar(track, value, UiSkin.SalesGold, 20);
            float v = GUI.HorizontalSlider(new Rect(track.x - 11, track.y + track.height * 0.5f - 17, track.width + 22, 34), value, 0f, 1f, slider, sliderThumb);
            Label(new Rect(cx + 340, y, 100, 50), Mathf.RoundToInt(v * 100f) + "%", body, UiSkin.Bone);
            return v;
        }

        void DrawHowToPlay(GameManager gm)
        {
            Backdrop();
            float cx = vw * 0.5f;
            Shadowed(new Rect(cx - 600, 40, 1200, 70), "HOW TO PLAY", h1, UiSkin.Bone);
            string text =
                "GOAL: Survive the 6-minute work day and CLOSE THE STORE during the final two minutes. At least one crew member must be alive.\n\n" +
                "DAYTIME (2:00): The freight truck drops product pallets at the back door. Attack pallets to break them into boxes. " +
                "Walk into a box to carry it, walk up to a shelf to set it on the edge (or load up to 4 boxes on a cart and push it to a shelf), attack it to open it, stand by the shelf to unload it, " +
                "attack the empty box to flatten it (the cardboard lands on the nearest cart's lower shelf, or the floor). Cardboard you carry within 6 m of a cart goes on its shelf too. Carry the cardboard or push the cart to the baler, and stand there to bale it. Ring up customers at a register.\n\n" +
                "NIGHTTIME (4:00): Events hit the store - mobs, zombies, aliens, the mist, tornadoes, rival grocery crews. " +
                "Kill enemies for XP and loot (weapons, armor, products). Protect customers and the store (10,000 HP).\n\n" +
                "CLOSING (last two minutes): Mop spills, clean the bathrooms, face products, return carts, check out every customer.\n\n" +
                "KEYBOARD + MOUSE (P1): WASD move | Mouse aim | Left click attack (drops a carried box) | Space dodge | " +
                "E pick up / equip / grab cart | 1-3 use item (hold to throw Vodka: it bursts into flames) | Q switch weapon (at the service desk: Q browse / E buy) | Mouse wheel zoom, Z reset zoom | Esc pause\n" +
                "GAMEPAD (P2-P4): Left stick move | Right stick aim | X or RT attack | A dodge | Y interact | D-pad left/up/right items (hold to throw Vodka) | " +
                "D-pad down browse shop | LB/RB switch weapon | Start pause\n\n" +
                "MULTIPLAYER (up to 4 players): ONLINE works anywhere, the browser included. HOST ONLINE GAME opens a public or private " +
                "(password) lobby and shows its join code in your huddle; others BROWSE ONLINE GAMES or JOIN BY CODE. LAN (Windows, same network): " +
                "HOST LAN GAME, then others BROWSE LAN GAMES or JOIN BY IP ADDRESS. The host's game runs the work day and starts it.";
            Rect panel = new Rect(cx - 800, 125, 1600, 790);
            UiSkin.Panel(panel);
            UiSkin.Text(new Rect(panel.x + 36, panel.y + 26, panel.width - 72, panel.height - 52), text, body, UiSkin.Bone, 22);
            if (Btn(new Rect(cx - 200, vh - 130, 400, 70), "BACK")) gm.OpenMainMenu();
        }

        /// <summary>The crew member playing in a slot, or null.</summary>
        static CrewMember CrewInSlot(GameManager gm, int slot)
        {
            for (int i = 0; i < gm.Crew.Count; i++) if (gm.Crew[i] != null && gm.Crew[i].slot == slot) return gm.Crew[i];
            return null;
        }

        // The huddle's strings, rebuilt only when what they show changes (D17: no strings per OnGUI event).
        int huddleSig = int.MinValue;
        string huddleTitle, huddleGoal, huddleClient;
        readonly string[] huddleName = new string[GameConfig.MaxPlayers], huddleLine = new string[GameConfig.MaxPlayers], huddleOpen = new string[GameConfig.MaxPlayers];

        void HuddleStrings(GameManager gm, NetSession ns, bool client)
        {
            int sig = gm.WorkDay;
            sig = sig * 31 + gm.SalesGoal;
            sig = sig * 31 + (int)gm.Mutator;
            sig = sig * 31 + (client ? 1 : 0) + (ns != null && ns.IsOnline ? 2 : 0);
            if (client) sig = sig * 31 + (Net.LocalSlots.Count > 0 ? Net.LocalSlots[0] + 1 : 0) + (ns != null && ns.HostAddress != null ? ns.HostAddress.GetHashCode() : 0);
            for (int i = 0; i < GameConfig.MaxPlayers; i++)
            {
                CrewMember c = CrewInSlot(gm, i);
                sig = sig * 31 + (c != null ? c.GetInstanceID() + c.TagName.GetHashCode() : 0);
                if (client) sig = sig * 31 + (c != null ? c.money * 2 + (Net.IsLocalSlot(c.slot) ? 1 : 0) : 0);
                else if (i < gm.JoinedInputs.Count)
                {
                    PlayerInputSource input = gm.JoinedInputs[i];
                    sig = sig * 31 + input.GetHashCode() + (input.remote ? input.remoteMoney : SaveData.LoadMoney(i));
                }
            }
            if (sig == huddleSig && huddleTitle != null) return;
            huddleSig = sig;
            huddleTitle = "TEAM HUDDLE  ·  WORK DAY " + gm.WorkDay + " / " + GameConfig.WorkDayCount;
            huddleGoal = "Today's sales goal: $" + gm.SalesGoal + "   ·   Work day length: " + Clock(Difficulty.WorkDayLength(gm.WorkDay))
                + (gm.Mutator != Mutator.None ? "   ·   TODAY: " + Difficulty.MutatorName(gm.Mutator) + " - " + Difficulty.MutatorText(gm.Mutator) : "");
            huddleClient = client ? (ns != null && ns.IsOnline ? "Online game" : "LAN game at " + (ns != null ? ns.HostAddress : "?"))
                + "   ·   You are P" + (Net.LocalSlots.Count > 0 ? Net.LocalSlots[0] + 1 : 0) + "   ·   Waiting for the host to start the work day..." : null;
            for (int i = 0; i < GameConfig.MaxPlayers; i++)
            {
                CrewMember c = CrewInSlot(gm, i);
                huddleOpen[i] = client ? "P" + (i + 1) + "  ·  open" : "P" + (i + 1) + "  ·  Press A to join";
                huddleName[i] = "P" + (i + 1) + "  " + (c != null ? c.TagName.ToUpperInvariant() : "");
                if (client) huddleLine[i] = c != null ? (Net.IsLocalSlot(c.slot) ? "you  ·  $" : "$") + c.money : "";
                else if (i < gm.JoinedInputs.Count)
                {
                    PlayerInputSource input = gm.JoinedInputs[i];
                    huddleLine[i] = input.Description + "  ·  $" + (input.remote ? input.remoteMoney : SaveData.LoadMoney(i));
                }
                else huddleLine[i] = "";
            }
        }

        /// <summary>
        /// The team huddle (A17): a compact panel at the top (title, the day's goal, then the four player slots as
        /// cards side by side, empty slots dimmed "Press A to join"), so the crew standing in the middle of the
        /// screen stays in view. The key hints, the host's join details and START WORK DAY sit at the bottom.
        /// </summary>
        void DrawHuddle(GameManager gm)
        {
            float cx = vw * 0.5f;
            NetSession ns = NetSession.Instance;
            bool client = Net.IsClient;
            HuddleStrings(gm, ns, client);
            const float cardW = 244f, cardH = 64f, cardGap = 10f;
            float headerH = client ? 132f : 104f;
            Rect panel = Block(new Rect(cx - 520, 20, 1040, headerH + cardH + 18f));
            UiSkin.Panel(panel);
            Shadowed(new Rect(cx - 500, panel.y + 6, 1000, 54), huddleTitle, h1, UiSkin.Bone);
            Fill(new Rect(cx - 160, panel.y + 62, 320, 2), UiSkin.Gold);
            Label(new Rect(cx - 500, panel.y + 68, 1000, 30), huddleGoal, center, UiSkin.GoldBright);
            if (client) Label(new Rect(cx - 500, panel.y + 98, 1000, 30), huddleClient, centerSmall, UiSkin.Bone);

            // Four player cards, side by side.
            float x0 = cx - (GameConfig.MaxPlayers * cardW + (GameConfig.MaxPlayers - 1) * cardGap) * 0.5f;
            for (int i = 0; i < GameConfig.MaxPlayers; i++)
            {
                Rect card = new Rect(x0 + i * (cardW + cardGap), panel.y + headerH, cardW, cardH);
                CrewMember c = CrewInSlot(gm, i);
                bool filled = client ? c != null : i < gm.JoinedInputs.Count;
                if (!filled)
                {
                    UiSkin.HudPanel(card, UiSkin.Rule(UiTone.Grey), 0.5f);
                    Label(new Rect(card.x + 8, card.y + 6, card.width - 16, card.height - 12), huddleOpen[i], centerSmall, UiSkin.BoneDim);
                    continue;
                }
                UiSkin.HudPanel(card, UiSkin.GoldRule);
                Rect pic = new Rect(card.x + 6, card.y + 6, cardH - 12, cardH - 12);
                if (c != null) Portrait(pic, c, false);
                else
                {
                    Fill(pic, Color.Lerp(HudPortraits.Backdrop, Art.SlotColors[i % Art.SlotColors.Length], 0.35f));
                    UiSkin.Frame(pic, UiButtonSet.Hud, UiSkin.GoldRule);
                }
                Fill(new Rect(pic.x, pic.yMax - 5, pic.width, 5), Art.SlotColors[i % Art.SlotColors.Length]); // the slot colour
                float tx = pic.xMax + 10, tw = card.xMax - 8 - tx;
                Label(new Rect(tx, card.y + 6, tw, 26), huddleName[i], crewName, UiSkin.Bone);
                Label(new Rect(tx, card.y + 34, tw, 24), huddleLine[i], small, UiSkin.BoneDim);
            }

            // Bottom: the host's join details, the key hints, then the button.
            if (!client && Net.IsHost && ns != null)
            {
                Rect hp = Block(new Rect(cx - 520, vh - 262, 1040, 72));
                UiSkin.HudPanel(hp, UiSkin.GoldRule);
                Label(new Rect(cx - 500, hp.y + 4, 1000, 30), "Hosting \"" + ns.LobbyName + "\"  (" + (ns.IsPrivate ? "private, password needed" : "public") + ")", centerSmall, UiSkin.Bone);
                string reach = ns.IsOnline ? "Join code: " + ns.JoinCode + "   (others pick JOIN BY CODE, or find you in BROWSE ONLINE GAMES)"
                    : NetAddress.Describe(ns.LocalAddresses);
                Label(new Rect(cx - 500, hp.y + 34, 1000, 30), reach, centerSmall, UiSkin.GoldBright);
                if (ns.IsOnline && Application.platform == RuntimePlatform.WebGLPlayer)
                    PlatedText(new Rect(cx - 500, hp.y - 38, 1000, 30), "Keep this browser tab in front while hosting: a hidden tab pauses the game for everyone.", centerSmall, new Color(1f, 0.7f, 0.3f));
            }
            string hint = client ? "Gamepad: press A to play with it (Enter: keyboard + mouse).  Esc: leave the game."
                : "Gamepads: press A to join (up to 4).  Enter / Start: begin the work day.  Esc: back.";
            PlatedText(new Rect(cx - 500, vh - 174, 1000, 30), hint, centerSmall, UiSkin.Bone); // on an ink plate, not over the world (D9)
            if (client)
            {
                if (Btn(new Rect(cx - 220, vh - 130, 440, 80), "LEAVE", UiTone.Blood)) gm.OpenMainMenu();
            }
            else if (Btn(new Rect(cx - 240, vh - 130, 480, 80), "START WORK DAY", UiTone.Red)) gm.BeginWorkDay();
            DrawFeed(gm);
        }

        void DrawPause(GameManager gm)
        {
            if (PauseOptionsOpen) { DrawOptions(gm); return; }
            Fill(new Rect(0, 0, vw, vh), new Color(0f, 0f, 0f, 0.6f));
            float cx = vw * 0.5f;
            UiSkin.Panel(new Rect(cx - 300, 220, 600, 530));
            Shadowed(new Rect(cx - 280, 240, 560, 90), "PAUSED", bigCenter, UiSkin.Bone);
            if (Btn(new Rect(cx - 220, 360, 440, 70), "RESUME", UiTone.Red)) gm.SetPaused(false);
            if (Btn(new Rect(cx - 220, 450, 440, 70), "OPTIONS")) gm.OpenPauseOptions();
            if (Btn(new Rect(cx - 220, 540, 440, 70), "QUIT TO MAIN MENU")) gm.OpenMainMenu();
            if (Btn(new Rect(cx - 220, 630, 440, 70), "QUIT GAME", UiTone.Grey)) gm.Quit(); // red is the primary action only (A16)
        }

        static readonly GUIContent endContent = new GUIContent();

        /// <summary>Victory, or the Game Over screen whose headline is set in the Bloody font (item c).</summary>
        /// <summary>The start-of-day countdown, big in the middle of the screen: 3, 2, 1 (each pops in and settles), then "Go!".</summary>
        void DrawCountdown(GameManager gm)
        {
            float left = gm.CountdownLeft;
            if (left <= -GameConfig.GoDisplaySeconds) return;
            bool go = left <= 0f;
            string text = go ? "Go!" : Mathf.CeilToInt(left).ToString();
            float phase = go ? Mathf.Clamp01(-left / GameConfig.GoDisplaySeconds) : Mathf.Clamp01(Mathf.CeilToInt(left) - left); // 0 -> 1 through each beat
            float pop = 1f - Mathf.Pow(1f - Mathf.Clamp01(phase * 4f), 3f); // quick ease-out over the first quarter
            int size = Mathf.RoundToInt(Mathf.Lerp(go ? 230f : 260f, go ? 190f : 180f, pop));
            Color col = go ? new Color(0.62f, 0.95f, 0.45f) : UiSkin.GoldBright;
            col.a = go ? 1f - phase * phase : 1f;
            float cx = vw * 0.5f, cy = vh * 0.42f;
            UiSkin.Glow(new Rect(cx - 320, cy - 200, 640, 400), new Color(0f, 0f, 0f, 0.35f * col.a));
            UiSkin.Text(new Rect(cx - 600, cy - 180, 1200, 360), text, gameOver, col, size, true);
        }

        void DrawEnd(GameManager gm)
        {
            bool win = gm.State == GameState.Victory;
            // Defeat: a near-black #0E0606 veil, so the crew behind doesn't show through the headline (A38).
            Fill(new Rect(0, 0, vw, vh), win ? new Color(0.02f, 0.06f, 0.02f, 0.72f) : new Color(0.055f, 0.024f, 0.024f, 0.82f));
            float cx = vw * 0.5f;
            if (win)
            {
                UiSkin.Glow(new Rect(cx - 700, 160, 1400, 300), new Color(0.6f, 0.9f, 0.4f, 0.12f));
                Shadowed(new Rect(cx - 900, 250, 1800, 110), gm.EndReason, bigCenter, new Color(0.7f, 0.95f, 0.55f));
            }
            else
            {
                // A soft ink band behind the headline block, so the boss and crew don't show between the letters (D14).
                UiSkin.SoftBand(new Rect(0, 190, vw, 260), new Color(UiSkin.InkLine.r, UiSkin.InkLine.g, UiSkin.InkLine.b, 0.7f), 44f);
                UiSkin.Glow(new Rect(cx - 800, 120, 1600, 380), new Color(0.8f, 0.05f, 0.03f, 0.16f));
                // Blood red with a 3 px ink outline, so it holds its shape on the dark veil (A38).
                UiSkin.OutlinedText(new Rect(cx - 900, 210, 1800, 170), "Game Over", gameOver, gameOver.normal.textColor, gameOver.fontSize, 3f);
                // The reason line is in Bloody too, smaller than the headline (item c, D8).
                UiSkin.Text(new Rect(cx - 900, 372, 1800, 64), gm.EndReason, gameOver, new Color(1f, 0.32f, 0.26f), 52, true);
            }
            // The panel fits its text instead of a fixed 290 px box (D8).
            endContent.text = gm.EndDetails;
            int oldSize = center.fontSize;
            center.fontSize = 22;
            float textH = center.wordWrap ? center.CalcHeight(endContent, 1180f) : center.CalcSize(endContent).y;
            center.fontSize = oldSize;
            Rect details = new Rect(cx - 620, 456, 1240, Mathf.Clamp(textH + 48f, 110f, 290f));
            UiSkin.Panel(details);
            UiSkin.Text(new Rect(details.x + 30, details.y + 18, details.width - 60, details.height - 36), gm.EndDetails, center, UiSkin.Bone, 22);
            string next = !win ? "Restarting at work day 1 in " : !gm.IsFinalWorkDay ? "Work day " + (gm.WorkDay + 1) + " begins in "
                : Net.IsNetworked ? "Back to the team huddle in " : "Returning to the main menu in ";
            if (gm.DayCurtain <= 0f) Label(new Rect(cx - 600, details.yMax + 28, 1200, 40), next + Mathf.CeilToInt(gm.StateTimer) + "...", center, UiSkin.BoneDim);
            // PROCEED / RESTART moves on now (the host's PC decides in a LAN game, so a client gets no button).
            if (Net.Simulates && !gm.InDayTransition && Btn(new Rect(cx - 200, details.yMax + 84, 400, 80), win ? "PROCEED" : "RESTART", win ? UiTone.Green : UiTone.Red))
                gm.ProceedFromEndScreen();
        }

        // ------------------------------------------------------------------ gameplay HUD

        /// <summary>The crew member this PC's HUD card follows: the first local player.</summary>
        static CrewMember Primary(GameManager gm)
        {
            CrewMember first = null;
            for (int i = 0; i < gm.Crew.Count; i++)
            {
                CrewMember c = gm.Crew[i];
                if (c == null) continue;
                if (first == null) first = c;
                if (Net.IsLocalSlot(c.slot)) return c;
            }
            return first;
        }

        void DrawHud(GameManager gm)
        {
            DrawStorePanel(gm);
            DrawClockAndEvents(gm);
            DrawChecklist(gm);
            DrawFeed(gm);
            CrewMember me = Primary(gm);
            DrawPlayerCard(gm, me);
            DrawHotbar(gm, me);
            DrawCrewPanel(gm, me);
            DrawPopups(gm);
            DrawStaffMenu(gm, me);
            DrawCartPanel(gm, me);
        }

        // ------------------------------------------------------------------ u-boat cart panel (storage and crafting)

        int cartPressFrame = -1;
        Vector2 cartPress;
        bool cartPressed;

        /// <summary>A mouse click or a new touch this frame, in virtual pixels (read once per frame).</summary>
        bool PressedIn(Rect r)
        {
            if (cartPressFrame != Time.frameCount)
            {
                cartPressFrame = Time.frameCount;
                cartPressed = false;
                UnityEngine.InputSystem.Mouse m = UnityEngine.InputSystem.Mouse.current;
                if (m != null && m.leftButton.wasPressedThisFrame) { cartPressed = true; cartPress = ScreenToGui(m.position.ReadValue()); }
                UnityEngine.InputSystem.Touchscreen ts = UnityEngine.InputSystem.Touchscreen.current;
                if (!cartPressed && ts != null)
                    foreach (UnityEngine.InputSystem.Controls.TouchControl t in ts.touches)
                        if (t.press.wasPressedThisFrame) { cartPressed = true; cartPress = ScreenToGui(t.position.ReadValue()); break; }
            }
            // One action per click: OnGUI runs several passes a frame, so only the Repaint pass acts.
            return cartPressed && Event.current != null && Event.current.type == EventType.Repaint && r.Contains(cartPress);
        }

        /// <summary>Sends a cart action: applied here where this PC runs the game, through the host on a LAN client.</summary>
        static void CartDo(GameManager gm, CrewMember me, UBoatCart cart, CartAction action, int arg)
        {
            if (Net.Simulates) { me.DoCartAction(cart.index, action, arg); return; }
            if (gm.JoinedInputs.Count > 0) gm.JoinedInputs[0].RequestCartAction(cart.index, action, arg);
        }

        static void DrawStoredIcon(Rect r, StoredItem s)
        {
            Sprite icon = s.product != null ? ItemSprites.Icon(s.product, ItemSprites.Shown(s.variant)) : s.weapon != null ? ItemSprites.Icon(s.weapon) : ItemSprites.Icon(s.armor);
            if (icon != null && ItemSprites.DrawIcon(r, icon)) return;
            Fill(new Rect(r.x + r.width * 0.25f, r.y + r.height * 0.15f, r.width * 0.5f, r.height * 0.7f), s.Color);
        }

        /// <summary>
        /// Standing at a u-boat cart: its stock (click to take), your items, weapon and armor (click to store), and the
        /// recipes you can make from what you and the cart hold (click to craft; stay at the cart while it works).
        /// </summary>
        void DrawCartPanel(GameManager gm, CrewMember me)
        {
            if (me == null || !me.IsAlive || gm.Paused) return;
            UBoatCart cart = UBoatCart.Near(me.transform.position);
            if (cart == null) return;
            // 60 px taller than before for two-line names at 14 px or more (D11), and never into the player-safe zone.
            float pw = Mathf.Min(560f, SafeZone.x - 12f - 20f);
            Rect p = Block(new Rect(20, vh * 0.5f - 330, pw, 660));
            HotbarZone.Block(p, scale);
            UiSkin.Panel(p);
            Label(new Rect(p.x + 16, p.y + 8, p.width - 32, 30), "U-BOAT CART " + (cart.index + 1) + "  -  click to take, store or craft", capsCenter, UiSkin.GoldBright);

            // Stock: 12 cells, 6 x 2, each with its icon over a two-line name.
            Label(new Rect(p.x + 16, p.y + 42, 300, 22), "STOCK (" + cart.items.Count + "/" + GameConfig.UBoatCapacity + ")", small, UiSkin.BoneDim);
            float cell = Mathf.Floor((p.width - 32f - 5 * 4f) / 6f), cellH = 100f;
            for (int i = 0; i < GameConfig.UBoatCapacity; i++)
            {
                Rect r = new Rect(p.x + 16 + (i % 6) * (cell + 4), p.y + 66 + (i / 6) * (cellH + 4), cell, cellH);
                UiSkin.HudPanel(r, UiSkin.Gold);
                if (i >= cart.items.Count) continue;
                StoredItem s = cart.items[i];
                DrawStoredIcon(new Rect(r.x + 16, r.y + 6, r.width - 32, r.height - 50), s);
                UiSkin.Text(new Rect(r.x + 3, r.yMax - 42, r.width - 6, 38), s.Name, tinyWrap, UiSkin.Bone, 15);
                if (PressedIn(r)) CartDo(gm, me, cart, CartAction.Take, i);
            }

            // Store from yourself.
            float sy = p.y + 66 + 2 * (cellH + 4) + 6;
            Label(new Rect(p.x + 16, sy, 300, 22), "STORE FROM YOU", small, UiSkin.BoneDim);
            string[] names =
            {
                me.items[0] != null ? me.items[0].name : "(item 1)", me.items[1] != null ? me.items[1].name : "(item 2)", me.items[2] != null ? me.items[2].name : "(item 3)",
                me.CurrentWeapon != GameConfig.BoxCutter ? me.CurrentWeapon.name : "(weapon)", me.armor != null ? me.armor.name : "(armor)",
            };
            float bw = Mathf.Floor((p.width - 32f - 4 * 4f) / 5f);
            for (int i = 0; i < 5; i++)
            {
                Rect r = new Rect(p.x + 16 + i * (bw + 4), sy + 24, bw, 46);
                UiSkin.HudPanel(r, UiSkin.Gold);
                UiSkin.Text(new Rect(r.x + 4, r.y + 3, r.width - 8, r.height - 6), names[i], tinyWrap, names[i].StartsWith("(") ? UiSkin.BoneDim : UiSkin.Bone, 15);
                if (PressedIn(r)) CartDo(gm, me, cart, CartAction.Store, i);
            }

            // Recipes.
            float ry = sy + 80;
            Label(new Rect(p.x + 16, ry, 300, 22), me.CraftProgress > 0f ? "CRAFTING..." : "CRAFT", small, UiSkin.BoneDim);
            if (me.CraftProgress > 0f) Fill(new Rect(p.x + 120, ry + 8, 200 * me.CraftProgress, 8), UiSkin.GoldBright);
            for (int i = 0; i < Recipe.All.Length; i++)
            {
                Recipe rc = Recipe.All[i];
                Rect r = new Rect(p.x + 16, ry + 24 + i * 34, p.width - 32, 30);
                string missing = rc.Missing(me, cart);
                bool ok = missing.Length == 0;
                UiSkin.HudPanel(r, ok ? UiSkin.GoldBright : UiSkin.Gold);
                Label(new Rect(r.x + 8, r.y + 3, r.width - 178, 24), rc.label, tiny, ok ? UiSkin.Bone : UiSkin.BoneDim);
                Label(new Rect(r.xMax - 166, r.y + 3, 158, 24), ok ? "CRAFT (" + rc.seconds + " s)" : missing, tiny, ok ? UiSkin.GoldBright : new Color(1f, 0.55f, 0.45f));
                if (ok && PressedIn(r)) CartDo(gm, me, cart, CartAction.Craft, i);
            }
        }

        static readonly Color StaffTagColor = new Color(0.62f, 0.86f, 0.62f);

        /// <summary>A hired crew member's order menu (click / tap them): WORK, ATTACK, FOLLOW, HOLD; the current order lit.</summary>
        void DrawStaffMenu(GameManager gm, CrewMember me)
        {
            if (gm.Paused) { StaffMenu.Close(); return; } // clicks belong to the pause menu
            CrewMember who;
            StaffCommand? order = StaffMenu.Poll(scale, out who);
            if (order.HasValue && who != null) GiveStaffOrder(gm, who, order.Value, me);
            CrewMember s = StaffMenu.Open;
            if (s == null)
            {
                // Pointing at a staff member says they can be clicked.
                CrewMember h = StaffMenu.Hovered;
                Mouse mouse = Mouse.current;
                if (h != null && mouse != null)
                {
                    Vector2 mp = mouse.position.ReadValue();
                    Vector2 hp = new Vector2(mp.x / scale, (Screen.height - mp.y) / scale);
                    Shadowed(new Rect(hp.x + 18f, hp.y + 10f, 320f, 24f), h.CharacterName + ": click for orders", small, StaffTagColor);
                }
                return;
            }
            Rect m = Block(StaffMenu.MenuRect);
            UiSkin.Panel(m);
            Label(new Rect(m.x + 10, m.y + 6, m.width - 20, 28), s.CharacterName.ToUpperInvariant(), capsCenter, StaffTagColor);
            for (int i = 0; i < StaffMenu.Options.Length; i++)
            {
                Rect r = StaffMenu.OptionRect(i);
                bool current = s.StaffOrder == StaffMenu.Options[i];
                UiSkin.HudPanel(r, current ? UiSkin.GoldBright : UiSkin.Gold);
                Label(new Rect(r.x + 6, r.y + 6, r.width - 12, r.height - 12), StaffMenu.Label(StaffMenu.Options[i]), capsCenter, current ? UiSkin.GoldBright : UiSkin.Bone);
            }
        }

        /// <summary>Orders a staff member: directly where this PC runs the game, through the host on a LAN client.</summary>
        static void GiveStaffOrder(GameManager gm, CrewMember staff, StaffCommand order, CrewMember me)
        {
            Sfx.Play(SfxId.Pickup, 0.4f);
            if (Net.Simulates) { gm.CommandStaff(staff.slot, order, me); return; }
            if (gm.JoinedInputs.Count > 0) gm.JoinedInputs[0].RequestStaffCommand(staff.slot, order);
        }

        /// <summary>Top left: SALES GOAL and STORE HP as segmented bars, and the damage state.</summary>
        void DrawStorePanel(GameManager gm)
        {
            Rect p = Block(new Rect(24, 24, 440, 178));
            UiSkin.Panel(p);
            float x = p.x + 22, w = p.width - 44;
            UiSkin.Tracked(new Rect(x, p.y + 14, 200, 32), "SALES GOAL", caps, UiSkin.Bone, 22);
            // Bone until the goal is met, then green: the colour says something (A35).
            Label(new Rect(x + 200, p.y + 14, w - 200, 32), "$" + gm.CurrentSales.ToString("N0") + " / $" + gm.SalesGoal.ToString("N0"), right, gm.CurrentSales >= gm.SalesGoal ? UiSkin.MoneyGreen : UiSkin.Bone);
            UiSkin.SegmentBar(new Rect(x, p.y + 52, w, 18), (float)gm.CurrentSales / Mathf.Max(1, gm.SalesGoal), UiSkin.SalesGold);
            StoreStructure store = gm.Store;
            if (store != null)
            {
                UiSkin.Tracked(new Rect(x, p.y + 82, 140, 32), "STORE", caps, UiSkin.Bone, 22);
                // Green above 60 %, gold from 30 to 60 %, red below 30 % (A35).
                float health01 = store.health / GameConfig.StoreMaxHealth;
                Color hc = health01 > 0.6f ? UiSkin.HealthyGreen : health01 >= 0.3f ? UiSkin.Gold : UiSkin.HpRed;
                Label(new Rect(x + 140, p.y + 82, w - 140, 32), Mathf.CeilToInt(store.health).ToString("N0") + " HP", right, Color.Lerp(hc, Color.white, 0.2f));
                UiSkin.SegmentBar(new Rect(x, p.y + 118, w, 14), health01, hc);
                Label(new Rect(x, p.y + 140, 200, 28), "Damage state " + store.DamageState + " / 10", small, UiSkin.BoneDim);
            }
            Label(new Rect(x + 190, p.y + 140, w - 190, 28), "Surplus $" + gm.SurplusFunds + "  ·  Funds $" + gm.StoreFunds, rightSmall, UiSkin.BoneDim);
        }

        // ------------------------------------------------------------------ player-safe zone (evaluation round 1, D1)

        /// <summary>Half the width of the player-safe zone around the screen centre, where the camera holds the crew.</summary>
        public const float SafeHalfWidth = 220f;
        /// <summary>How far the safe zone reaches above the screen centre (head, name tag and health bar) and below it (feet, stamina bar).</summary>
        public const float SafeAbove = 300f, SafeBelow = 80f;

        /// <summary>
        /// The player-safe zone (D1): no HUD panel, ribbon, bar, popup or edge arrow is drawn here, so the player and
        /// whatever is fighting them stay in view. At 1080p: x 740-1180, y 240-620.
        /// </summary>
        public Rect SafeZone { get { return new Rect(vw * 0.5f - SafeHalfWidth, vh * 0.5f - SafeAbove, SafeHalfWidth * 2f, SafeAbove + SafeBelow); } }

        const float StorePanelWidth = 440f, ChecklistMaxWidth = 520f, ChecklistMinWidth = 400f;
        /// <summary>The dial's full size, and the smallest it gives way to while events or a boss need the room (D1).</summary>
        const float DialMax = 172f, DialMin = 112f;
        /// <summary>Height of the boss bar: name and state on one line over the health bar (D1: the state line is inside).</summary>
        const float BossBarHeight = 60f;
        /// <summary>The smallest row pitch inside the ribbon: 18 px type (A32).</summary>
        const float RibbonMinRow = 20f;

        /// <summary>
        /// Half the width the top-centre cluster (ribbon and boss bar) may use: clear of the store panel on the left and
        /// a checklist of at least its minimum width on the right, so nothing overlaps at 4:3 (D21).
        /// </summary>
        float TopHalfWidth
        {
            get
            {
                float cx = vw * 0.5f;
                return Mathf.Max(120f, Mathf.Min(320f, Mathf.Min(cx - (24f + StorePanelWidth + 16f), vw - 24f - ChecklistMinWidth - 16f - cx)));
            }
        }

        /// <summary>The checklist's width: 520, narrowed (to 400 at the least) where the top-centre cluster needs the room (D21).</summary>
        float ChecklistWidth { get { return Mathf.Clamp(vw - 24f - (vw * 0.5f + TopHalfWidth + 16f), ChecklistMinWidth, ChecklistMaxWidth); } }

        float dialSize = DialMax;

        static Enemy LiveBoss()
        {
            Enemy boss = Enemy.CurrentBoss;
            return boss != null && boss.IsAlive && boss.GetComponent<Health>() != null ? boss : null;
        }

        /// <summary>
        /// Top centre: the time-of-day dial (item j), the day plate and the mutator beside it, then the event ribbon
        /// (item h) and the boss bar under it. The whole cluster ends above the player-safe zone (D1): the dial gives
        /// way first (172 down to 112 px, eased), then the ribbon's rows tighten (never under 18 px type), and rows that
        /// still don't fit fold into a "+N" chip. While a boss is alive the ribbon is one row and the other events are
        /// the chip (user decision Q2, 2026-12-06), and the boss bar sits under it.
        /// </summary>
        void DrawClockAndEvents(GameManager gm)
        {
            float cx = vw * 0.5f;
            float half = TopHalfWidth;
            Enemy boss = LiveBoss();
            List<NightEvent> active = gm.Director != null ? gm.Director.active : null;
            List<string> lines = active != null && active.Count > 0 ? BannerLines(active) : null;
            int events = lines != null ? lines.Count : 0;

            // Vertical budget: from the top margin to just above the safe zone.
            const float top = 12f, gap = 4f;
            float bottom = SafeZone.y - 6f;
            float bossH = boss != null ? BossBarHeight : 0f;
            int rows = events == 0 ? 0 : boss != null ? 1 : events;
            float natural = rows == 0 ? 0f : 40f + 30f * rows; // the ribbon's own size (A32)
            float room = bottom - top - (rows > 0 ? gap : 0f) - (boss != null ? gap : 0f) - bossH;
            float dialTarget = Mathf.Clamp(room - natural, DialMin, DialMax);
            // It shrinks at once (the stack must never reach the player) and eases back up when the room returns.
            if (dialTarget < dialSize || Mathf.Abs(dialSize - dialTarget) < 0.5f) dialSize = dialTarget;
            else if (Event.current.type == EventType.Repaint) dialSize = Mathf.Lerp(dialSize, dialTarget, 1f - Mathf.Exp(-6f * Time.unscaledDeltaTime));

            // The dial and its labels scale together (the labels were laid out for the 172 px dial).
            float k = dialSize / DialMax;
            Rect dial = new Rect(cx - dialSize * 0.5f, top, dialSize, dialSize);
            float dayF = GameConfig.DaytimeLength / Difficulty.WorkDayLength(gm.WorkDay);
            float nightF = (Difficulty.ClosingStart(gm.WorkDay) - GameConfig.DaytimeLength) / Difficulty.WorkDayLength(gm.WorkDay);
            UiSkin.Dial(dial, dayF, nightF, gm.DayElapsed / Difficulty.WorkDayLength(gm.WorkDay));
            string phase = gm.Phase == DayPhase.Daytime ? "DAY" : gm.Phase == DayPhase.Nighttime ? "NIGHT" : "CLOSING";
            Shadowed(new Rect(cx - 40 * k - 6, dial.y + 50 * k, 80 * k + 12, Mathf.Max(20f, 24 * k)), phase, capsCenter, UiSkin.Bone);
            // The dial counts down the current phase under its name (D13); the checklist keeps "Survive to close".
            Shadowed(new Rect(cx - 46 * k - 4, dial.y + 72 * k, 92 * k + 8, 44 * k), Clock(PhaseTimeLeft(gm)), timerStyle, UiSkin.GoldBright);
            Block(dial);

            // The day count on its own plate left of the dial, clear of the face's gold ring and the moon (A14), and the
            // day's mutator right of it: beside the dial, so neither pushes the stack down toward the player (D1).
            Rect dayPlate = Block(new Rect(dial.x - 10 - 116, dial.center.y - 13, 116, 26));
            UiSkin.HudPanel(dayPlate, UiSkin.GoldRule, 0.92f);
            UiSkin.Tracked(new Rect(dayPlate.x + 6, dayPlate.y + 2, dayPlate.width - 12, dayPlate.height - 4), dayLabel.Get(gm.WorkDay), capsCenter, UiSkin.Bone, 15, 0.16f);
            if (gm.Mutator != Mutator.None)
            {
                float mw = Mathf.Clamp(vw - 24f - ChecklistWidth - 16f - (dial.xMax + 10f), 120f, 220f);
                Rect mp = Block(new Rect(dial.xMax + 10, dial.center.y - 13, mw, 26));
                UiSkin.HudPanel(mp, UiSkin.Rule(UiTone.Red), 0.92f);
                UiSkin.Text(new Rect(mp.x + 6, mp.y + 1, mp.width - 12, mp.height - 2), Difficulty.MutatorName(gm.Mutator), capsCenter, new Color(1f, 0.6f, 0.3f), 18);
            }

            float below = dial.yMax;
            if (rows > 0)
            {
                // One teal ribbon (Studio Director, A32), as tall as the room allows.
                float h = Mathf.Max(40f, Mathf.Min(natural, bottom - (below + gap) - (boss != null ? gap + bossH : 0f)));
                float w = Mathf.Min(480f, half * 2f);
                Rect banner = Block(new Rect(cx - w * 0.5f, below + gap, w, h));
                UiSkin.RibbonBanner(banner);
                // The cloth band is the middle 72 % of the ribbon's height; the tails take 9 % of each side.
                Rect text = new Rect(banner.x + banner.width * 0.12f, banner.y + banner.height * 0.17f, banner.width * 0.76f, banner.height * 0.66f);
                int shown = rows;
                while (shown > 1 && text.height / shown < RibbonMinRow) shown--;
                int hidden = events - shown;
                float rh = text.height / shown;
                int size = shown == 1 ? 30 : shown == 2 ? 26 : 22;
                // The newest events are shown; the older ones fold into the chip on the last row.
                for (int i = 0; i < shown; i++)
                {
                    Rect row = new Rect(text.x, text.y + i * rh, text.width, rh);
                    if (hidden > 0 && i == shown - 1) row.width -= EventChip(row, hidden) + 6f;
                    UiSkin.Tracked(row, lines[events - shown + i], capsCenter, UiSkin.Ink, size, 0.16f, false, 18);
                }
                below = banner.yMax;
            }
            if (boss != null) DrawBossBar(boss, below + gap, Mathf.Min(640f, half * 2f));
        }

        static readonly string[] chipText = new string[10];

        /// <summary>A "+N" chip at the right end of a ribbon row: ink with a gold rule and bone type. Returns its width.</summary>
        float EventChip(Rect row, int count)
        {
            int n = Mathf.Clamp(count, 1, 9);
            if (chipText[n] == null) chipText[n] = "+" + n;
            float h = Mathf.Clamp(row.height - 4f, 20f, 28f);
            float w = h + 14f;
            Rect chip = new Rect(row.xMax - w, row.center.y - h * 0.5f, w, h);
            UiSkin.HudPanel(chip, UiSkin.GoldBright, 0.95f);
            UiSkin.Text(new Rect(chip.x, chip.y, chip.width, chip.height - 1f), chipText[n], keyCapStyle, UiSkin.Bone, 18);
            return w;
        }

        static readonly Color BossBarRed = new Color(0.78f, 0.1f, 0.08f);
        static readonly Color BossStunGold = new Color(1f, 0.82f, 0.25f);

        readonly Dictionary<int, string> bossStates = new Dictionary<int, string>();

        /// <summary>
        /// Top centre, under the event ribbon (Q2): the boss's name and, on the same line, what it is doing; the health
        /// bar under them. Everything is inside the panel (D1: the state line no longer hangs below it over the player).
        /// A charging heavy attack says so in red (get out of the zone); a stun says HIT IT NOW in gold.
        /// </summary>
        void DrawBossBar(Enemy boss, float y, float width)
        {
            Health h = boss.GetComponent<Health>();
            float cx = vw * 0.5f;
            Rect p = Block(new Rect(cx - width * 0.5f, y, width, BossBarHeight));
            UiSkin.Panel(p);
            BossDef b = boss.def.boss;
            bool stunned = boss.Phase == Enemy.BossPhase.Stunned;
            bool charging = boss.Phase == Enemy.BossPhase.Charging;
            string state = charging || stunned ? BossState(b, stunned) : null;
            string title = BossTitle(b);
            Rect line = new Rect(p.x + 18, p.y + 5, p.width - 36, 28);
            if (state == null) UiSkin.Tracked(line, title, capsCenter, UiSkin.Bone, 20, 0.14f);
            else
            {
                // The name keeps up to 45 % of the line; the state takes the rest, right-aligned and pulsing.
                float tw = Mathf.Min(line.width * 0.45f, UiSkin.Width(title, capsSmall, 19) + 4f);
                UiSkin.Text(new Rect(line.x, line.y, tw, line.height), title, capsSmall, UiSkin.Bone, 19);
                Color c = stunned ? BossStunGold : new Color(1f, 0.3f, 0.2f);
                c.a = 0.65f + 0.35f * Mathf.Sin(Time.unscaledTime * 10f);
                UiSkin.Text(new Rect(line.x + tw + 10f, line.y, line.width - tw - 10f, line.height), state, capsRight, c, 19, true);
            }
            Rect bar = new Rect(p.x + 18, p.y + 36, p.width - 36, 14);
            UiSkin.SegmentBar(bar, Mathf.Clamp01(h.current / Mathf.Max(1f, h.max)), stunned ? BossStunGold : BossBarRed, 20);
        }

        string BossTitle(BossDef b)
        {
            int key = (int)b.kind * 4;
            string s;
            if (!bossStates.TryGetValue(key, out s)) bossStates[key] = s = b.title.ToUpperInvariant();
            return s;
        }

        /// <summary>The state text, built once per boss kind and state (no strings per frame, D17).</summary>
        string BossState(BossDef b, bool stunned)
        {
            int key = (int)b.kind * 4 + (stunned ? 2 : 1);
            string s;
            if (!bossStates.TryGetValue(key, out s))
                bossStates[key] = s = stunned ? "STUNNED x" + b.vulnerableMultiplier.ToString("0.#") + " - HIT IT NOW!" : "CHARGING " + b.heavyName.ToUpperInvariant() + "!";
            return s;
        }

        /// <summary>Seconds left in the current phase: day until nightfall, night until closing, closing until the end.</summary>
        public static float PhaseTimeLeft(GameManager gm)
        {
            if (gm.Phase == DayPhase.Daytime) return GameConfig.DaytimeLength - gm.DayElapsed;
            if (gm.Phase == DayPhase.Nighttime) return Difficulty.ClosingStart(gm.WorkDay) - gm.DayElapsed;
            return gm.TimeLeft;
        }

        /// <summary>"DAY N/10", built once per day (no string per frame).</summary>
        sealed class DayLabel
        {
            int day = -1;
            string text;
            public string Get(int d) { if (d != day) { day = d; text = "DAY " + d + "/" + GameConfig.WorkDayCount; } return text; }
        }
        readonly DayLabel dayLabel = new DayLabel();

        readonly List<string> bannerLines = new List<string>();
        int bannerHash = int.MinValue;

        /// <summary>
        /// The ribbon's lines: every running event on its own line (brief h; at most 3 can run at once). Cached by the
        /// active events, so OnGUI builds no strings (evaluation D5, D11). Reverses the earlier 2-line cap (Studio Director).
        /// </summary>
        public List<string> BannerLines(List<NightEvent> active)
        {
            int hash = active.Count;
            for (int i = 0; i < active.Count; i++) hash = hash * 31 + (int)active[i] + 1;
            EnemyDef boss = Enemy.CurrentBossDef; // "BOSS: BIGFOOT" once the boss is known (a LAN client learns it on spawn)
            hash = hash * 31 + (boss != null ? (int)boss.boss.kind + 1 : 0);
            if (hash == bannerHash) return bannerLines;
            bannerHash = hash;
            bannerLines.Clear();
            for (int i = 0; i < active.Count; i++) bannerLines.Add(GameConfig.EventTitle(active[i]));
            return bannerLines;
        }

        /// <summary>The checklist's rect as last drawn (the level-up card sits under it).</summary>
        Rect checklistRect;

        /// <summary>Top right: CLOSING CHECKLIST with ticks, struck-through finished tasks and the time to closing.</summary>
        void DrawChecklist(GameManager gm)
        {
            gm.GetChecklist(checklist);
            // 520 wide with a 170 px detail column, so "0 boxes, 0 cardboard" stays at 14 px or more (A33); narrower at
            // 4:3, where the top-centre cluster needs the room (D21).
            float w = ChecklistWidth, detailW = Mathf.Min(170f, w * 0.34f);
            Rect p = Block(new Rect(vw - w - 24, 24, w, 104 + checklist.Count * 40));
            checklistRect = p;
            UiSkin.Panel(p);
            UiSkin.Tracked(new Rect(p.x + 16, p.y + 12, w - 32, 36), "CLOSING CHECKLIST", capsCenter, UiSkin.Bone, 24, 0.18f, true);
            Fill(new Rect(p.x + 30, p.y + 50, w - 60, 2), UiSkin.Gold);
            for (int i = 0; i < checklist.Count; i++)
            {
                ChecklistItem c = checklist[i];
                float y = p.y + 62 + i * 40;
                UiSkin.Checkbox(new Rect(p.x + 24, y + 7, 22, 22), c.done);
                Rect lr = new Rect(p.x + 58, y, w - 58 - detailW - 26, 36);
                Color col = c.done ? UiSkin.BoneDim : UiSkin.Bone;
                Label(lr, c.label, body, col);
                if (c.done)
                {
                    float tw = Mathf.Min(lr.width, UiSkin.Width(c.label, body, UiSkin.FitSize(c.label, body, lr, body.fontSize, UiSkin.MinTextSize)));
                    Fill(new Rect(lr.x, y + 18, tw, 2), new Color(UiSkin.BoneDim.r, UiSkin.BoneDim.g, UiSkin.BoneDim.b, 0.9f));
                }
                Label(new Rect(p.xMax - 20 - detailW, y + 2, detailW, 32), c.detail, rightSmall, c.done ? UiSkin.MoneyGreen : UiSkin.BoneDim);
            }
            float fy = p.yMax - 40;
            string foot = gm.Phase == DayPhase.Closing ? "Close the store: " + Clock(gm.TimeLeft) : "Survive to close: " + Clock(Difficulty.ClosingStart(gm.WorkDay) - gm.DayElapsed);
            Label(new Rect(p.x + 16, fy, w - 32, 30), foot, footStyle, UiSkin.SalesGold);
        }

        /// <summary>Seconds an event-log toast stays before it fades (evaluation D4).</summary>
        public const float ToastLife = 6f;

        /// <summary>
        /// The event log as a stack of framed toasts above the player card, newest at the bottom. Each toast fades out
        /// after ToastLife seconds (evaluation D4; LEV-10 finding 8). White text on near-black reads on any floor.
        /// </summary>
        void DrawFeed(GameManager gm)
        {
            float bottom = vh - 262f;
            int shown = 0;
            for (int i = gm.Feed.Count - 1; i >= 0 && shown < 6; i--)
            {
                FeedMessage m = gm.Feed[i];
                float age = Time.unscaledTime - m.time;
                if (age > ToastLife + 0.5f) continue;
                float a = Mathf.Clamp01((ToastLife + 0.5f - age) * 2f);
                int size = UiSkin.FitSize(m.text, small, new Rect(0, 0, 780, 28), small.fontSize, MinWorldLabel);
                string text = UiSkin.Ellipsize(m.text, small, size, 780f);
                float tw = Mathf.Min(780f, UiSkin.Width(text, small, size)) + 30f;
                Rect r = Block(new Rect(24, bottom - 36, tw, 34));
                if (Event.current.type == EventType.Repaint)
                {
                    Color old = GUI.color;
                    GUI.color = new Color(1f, 1f, 1f, a);
                    UiSkin.HudPanel(r, UiSkin.Gold);
                    GUI.color = old;
                }
                UiSkin.Text(new Rect(r.x + 15, r.y + 3, tw - 30, 28), text, small, new Color(1f, 1f, 1f, a), size); // white (Studio Director)
                bottom -= 40f;
                shown++;
            }
        }

        /// <summary>A framed portrait, or the slot colour and initial when there is no saved look.</summary>
        void Portrait(Rect r, CrewMember c, bool bright)
        {
            Fill(r, HudPortraits.Backdrop);
            Texture t = HudPortraits.Get(c);
            if (t != null && Event.current.type == EventType.Repaint) GUI.DrawTexture(r, t, ScaleMode.ScaleAndCrop);
            else
            {
                Fill(new Rect(r.x, r.y, r.width, r.height), Color.Lerp(HudPortraits.Backdrop, Art.SlotColors[c.slot % Art.SlotColors.Length], 0.35f));
                Label(new Rect(r.x, r.y + r.height * 0.15f, r.width, r.height * 0.7f), c.TagName.Substring(0, 1).ToUpperInvariant(), bigCenter, UiSkin.Bone);
            }
            if (!c.IsAlive) Fill(r, new Color(0.25f, 0f, 0f, 0.6f));
            UiSkin.Frame(r, UiButtonSet.Hud, bright ? UiSkin.GoldBright : UiSkin.Gold);
        }

        /// <summary>Bottom left: portrait, name, "Closer · Level N", segmented health, XP and movement speed.</summary>
        void DrawPlayerCard(GameManager gm, CrewMember c)
        {
            if (c == null) return;
            Rect p = Block(PlayerCardRect);
            UiSkin.Panel(p);
            Rect pic = new Rect(p.x + 18, p.y + 16, 158, 158);
            Portrait(pic, c, true);
            float x = pic.xMax + 22, w = p.xMax - x - 20;
            bool mine = Net.IsLocalSlot(c.slot);
            Shadowed(new Rect(x, p.y + 12, w, 42), c.TagName.ToUpperInvariant(), nameStyle, UiSkin.Bone);
            Label(new Rect(x, p.y + 52, w, 26), "Closer · Level " + c.level + (Net.IsNetworked && mine ? "  (you)" : ""), small, UiSkin.Gold);
            if (!c.IsAlive)
            {
                Label(new Rect(x, p.y + 92, w, 40), "DEAD - all gear lost", h2, new Color(1f, 0.3f, 0.3f));
                return;
            }
            Health hp = c.health;
            UiSkin.Tracked(new Rect(x, p.y + 84, 140, 26), "HEALTH", capsSmall, UiSkin.Bone, 18);
            Label(new Rect(x + 140, p.y + 84, w - 140, 26), hp.current.ToString("0.#") + " / " + hp.max + (hp.temp > 0f ? "  +" + hp.temp.ToString("0.#") : ""), rightSmall, UiSkin.Bone);
            UiSkin.SegmentBar(new Rect(x, p.y + 114, w, 14), hp.current / hp.max, UiSkin.HpRed, 12);
            if (hp.temp > 0f) Fill(new Rect(x, p.y + 114, w * Mathf.Clamp01(hp.temp / hp.max), 4), UiSkin.GoldBright);
            Fill(new Rect(x, p.y + 134, w, 4), UiSkin.EmptySegment);
            Fill(new Rect(x, p.y + 134, w * Mathf.Clamp01((float)c.xp / c.XpToNext), 4), new Color(0.45f, 0.6f, 0.95f));
            Label(new Rect(x, p.y + 146, 200, 28), "Movement Speed", small, UiSkin.Bone);
            Label(new Rect(x + 180, p.y + 146, w - 180, 28), c.MoveSpeed.ToString("0.0"), rightSmall, UiSkin.Bone);

            string status = c.HasBox ? "Carrying a product box" : c.carriedCardboard > 0 ? "Carrying cardboard x" + c.carriedCardboard : c.IsPushingCart ? "Pushing a cart" : "";
            if (c.TaskLabel != null) status = "Working: " + c.TaskLabel;
            if (status.Length > 0) Shadowed(Block(new Rect(p.x + 6, p.y - 34, p.width, 28)), status, small, UiSkin.GoldBright);
        }

        readonly string[] quoteLines = new string[System.Enum.GetValues(typeof(NightEvent)).Length];

        /// <summary>
        /// The event's flavour line as drawn: one line when it fits the width at 28 px, else broken in two at the space
        /// nearest the middle so no word is left alone on the second line (N2). Built once per event, then cached.
        /// </summary>
        string QuoteLine(NightEvent e, float width)
        {
            int i = (int)e;
            if (i < 0 || i >= quoteLines.Length) return GameConfig.EventDescription(e);
            if (quoteLines[i] == null)
            {
                string line = GameConfig.EventDescription(e);
                quoteLines[i] = UiSkin.Width(line, quote, quote.fontSize) > width ? BalancedTwoLines(line) : line;
            }
            return quoteLines[i];
        }

        /// <summary>The text broken into two lines at the space nearest its middle (unchanged when it has no space).</summary>
        public static string BalancedTwoLines(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            int mid = text.Length / 2, best = -1;
            for (int i = 0; i < text.Length; i++)
                if (text[i] == ' ' && (best < 0 || Mathf.Abs(i - mid) < Mathf.Abs(best - mid))) best = i;
            return best < 0 ? text : text.Substring(0, best) + "\n" + text.Substring(best + 1);
        }

        /// <summary>
        /// Bottom centre: the event's flavour line in quotation marks (item i) over the hotbar: weapon (W) and armor (A)
        /// slots, item slots 1-3 with the throw charge, then money and the weapon's name.
        /// </summary>
        void DrawHotbar(GameManager gm, CrewMember c)
        {
            // Centred, or moved right of the player card where the screen is narrow (4:3), so the two never overlap.
            float cx = Mathf.Max(vw * 0.5f, PlayerCardRect.xMax + 12f + HotbarWidth * 0.5f);
            List<NightEvent> active = gm.Director != null ? gm.Director.active : null;
            if (active != null && active.Count > 0)
            {
                // Several events: the lines take turns every 7 s. The old line fades out over 0.4 s while rising 10 px,
                // then the new one fades in over 0.4 s, so two lines never share the rect (D12). The 60 % ink backing
                // stays and eases its width between the lines (A37).
                const float Period = 7f, Fade = 0.4f;
                int n = active.Count;
                int idx = Mathf.FloorToInt(Time.time / Period) % n;
                float shownFor = Time.time % Period;
                float alpha = 1f, rise = 0f;
                if (n > 1 && shownFor > Period - Fade) { float k = (shownFor - (Period - Fade)) / Fade; alpha = 1f - k; rise = 10f * k; }
                else if (n > 1 && shownFor < Fade) alpha = shownFor / Fade;
                float qw = Mathf.Min(800f, 2f * Mathf.Min(cx - PlayerCardRect.xMax - 12f, vw - 24f - cx));
                string line = QuoteLine(active[idx], qw);
                Rect qr = Block(new Rect(cx - qw * 0.5f, vh - 206, qw, 66));
                float tw = UiSkin.Width(line, quote, quote.fontSize);
                if (n > 1 && shownFor < Fade)
                    tw = Mathf.Lerp(UiSkin.Width(QuoteLine(active[(idx - 1 + n) % n], qw), quote, quote.fontSize), tw, shownFor / Fade);
                float bw = Mathf.Min(qr.width + 40f, tw + 56f);
                Fill(new Rect(cx - bw * 0.5f, qr.y + 2, bw, qr.height - 4), new Color(UiSkin.InkLine.r, UiSkin.InkLine.g, UiSkin.InkLine.b, 0.6f));
                Shadowed(new Rect(qr.x, qr.y - rise, qr.width, qr.height), line, quote, new Color(UiSkin.Bone.r, UiSkin.Bone.g, UiSkin.Bone.b, alpha));
            }
            if (c == null) { EndSlotDrag(); return; }
            Rect p = Block(new Rect(cx - HotbarWidth * 0.5f, vh - 138, HotbarWidth, 114));
            HotbarZone.Set(p, scale);
            hotbarRect = p;
            UiSkin.Panel(p);
            float sx = p.x + 16, sy = p.y + 13, s = 88f;
            for (int i = 0; i < 3; i++) slotRects[i] = new Rect(sx + (s + 8) * 2 + 18 + i * (s + 8), sy, s, s);
            UpdateSlotDrag(gm, c);
            // W: weapon
            Rect ws = new Rect(sx, sy, s, s);
            UiSkin.HudPanel(ws, UiSkin.GoldBright);
            if (!ItemSprites.DrawIcon(SlotArt(ws), ItemSprites.Def(c.CurrentWeapon)))
            {
                Fill(new Rect(ws.x + 22, ws.y + 30, 44, 8), new Color(0.75f, 0.2f, 0.15f));
                Fill(new Rect(ws.x + 40, ws.y + 30, 8, 40), new Color(0.45f, 0.3f, 0.18f));
            }
            int rounds = c.AmmoFor(c.CurrentWeapon);
            if (rounds >= 0)
            {
                // Ammo left, red when empty.
                // On an ink strip at 16-18 px, never under 14 (D11).
                Fill(new Rect(ws.x + 4, ws.y + s - 26, s - 8, 22), new Color(UiSkin.InkLine.r, UiSkin.InkLine.g, UiSkin.InkLine.b, 0.7f));
                UiSkin.Text(new Rect(ws.x + 4, ws.y + s - 27, s - 8, 24), ammoLabel.Get(rounds, GameConfig.AmmoMax[(int)c.CurrentWeapon.ammo]), keyCapStyle, rounds > 0 ? UiSkin.GoldBright : new Color(1f, 0.35f, 0.3f), 18);
            }
            HotKey(ws, "W", UiSkin.GoldBright);
            // A: armor
            Rect asl = new Rect(sx + s + 8, sy, s, s);
            UiSkin.HudPanel(asl, UiSkin.Gold);
            if (c.armor != null)
            {
                if (!ItemSprites.DrawIcon(SlotArt(asl), ItemSprites.Def(c.armor)))
                {
                    Fill(new Rect(asl.x + 26, asl.y + 24, 36, 34), new Color(0.35f, 0.42f, 0.55f));
                    Fill(new Rect(asl.x + 34, asl.y + 24, 20, 6), new Color(0.75f, 0.78f, 0.85f));
                }
                Label(new Rect(asl.x + 4, asl.y + s - 26, s - 8, 24), "-" + Mathf.RoundToInt(c.armor.reduction * 100) + "%", centerSmall, UiSkin.Bone);
            }
            HotKey(asl, "A", UiSkin.Gold);
            // 1-3: items
            int dropOn = dragSlot >= 0 ? SlotAt(dragPos) : -1;
            for (int i = 0; i < 3; i++)
            {
                Rect r = slotRects[i];
                ProductDef pd = c.items[i];
                UiSkin.HudPanel(r, i == dropOn && i != dragSlot ? UiSkin.GoldBright : UiSkin.Gold);
                float charge = c.ThrowCharge(i);
                if (pd != null && i == dragSlot) Fill(new Rect(r.x + 4, r.y + 4, s - 8, s - 8), new Color(0f, 0f, 0f, 0.45f)); // lifted out
                else if (pd != null)
                {
                    // The unit's variant icon; a charging Vodka throw shows the lit firebomb.
                    if (!ItemSprites.DrawIcon(SlotArt(r), SlotDef(pd, c.itemVariants[i], charge)))
                    {
                        Fill(new Rect(r.x + 30, r.y + 18, 28, 42), pd.color);
                        Fill(new Rect(r.x + 30, r.y + 26, 28, 8), new Color(1f, 1f, 1f, 0.35f));
                    }
                    Label(new Rect(r.x + 4, r.y + s - 26, s - 8, 24), pd.name, centerSmall, UiSkin.Bone); // shrinks to 14 px, then an ellipsis
                }
                if (charge > 0f) Fill(new Rect(r.x + 4, r.y + s - 6, (s - 8) * charge, 4), new Color(1f, 0.55f, 0.1f));
                HotKey(r, SlotKeys[i], UiSkin.Gold);
            }
            // The product being dragged follows the cursor or finger.
            if (dragSlot >= 0 && c.items[dragSlot] != null)
            {
                ProductDef dp = c.items[dragSlot];
                Rect g = new Rect(dragPos.x - 34, dragPos.y - 34, 68, 68);
                if (!ItemSprites.DrawIcon(g, SlotDef(dp, c.itemVariants[dragSlot], 0f)))
                    Fill(new Rect(g.x + 20, g.y + 10, 28, 42), dp.color);
            }
            // The money and the weapon's name in a 182 px column (D11: the 102 px column cut "9mm Pistol (3..."); how
            // many weapons are carried shows as pips under the name instead of "(3/3)", which read like ammo.
            float mx = sx + (s + 8) * 5 + 26, mw = p.xMax - mx - 14;
            Label(new Rect(mx, p.y + 12, mw, 44), "$" + c.money, moneyStyle, UiSkin.GoldBright);
            Label(new Rect(mx, p.y + 56, mw, 28), c.CurrentWeapon.name, centerSmall, UiSkin.Bone);
            int nw = c.weapons.Count;
            if (nw > 1)
            {
                const float pip = 12f, pipGap = 6f;
                float px = mx + (mw - (nw * pip + (nw - 1) * pipGap)) * 0.5f;
                for (int i = 0; i < nw; i++)
                {
                    Rect pr = new Rect(px + i * (pip + pipGap), p.y + 90, pip, 8);
                    Fill(pr, UiSkin.InkLine);
                    Fill(new Rect(pr.x + 1, pr.y + 1, pr.width - 2, pr.height - 2), i == c.weaponIndex ? UiSkin.GoldBright : UiSkin.EmptySegment);
                }
            }
        }

        /// <summary>The hotbar's width: 720, so the weapon column is 182 px (D11).</summary>
        const float HotbarWidth = 720f;

        /// <summary>The player card's rect (bottom left).</summary>
        Rect PlayerCardRect { get { return new Rect(24, vh - 214, 540, 190); } }

        /// <summary>The hotbar's rect as last drawn, so the crew panel can keep clear of it on a narrow screen.</summary>
        Rect hotbarRect;

        /// <summary>"12/120", built once per value pair (no string per frame).</summary>
        sealed class AmmoLabel
        {
            int have = -1, max = -1;
            string text;
            public string Get(int h, int m) { if (h != have || m != max) { have = h; max = m; text = h + "/" + m; } return text; }
        }
        readonly AmmoLabel ammoLabel = new AmmoLabel();

        static readonly string[] SlotKeys = { "1", "2", "3" };

        /// <summary>A hotbar slot's key: an 18 px letter in a 24 x 24 ink box on the slot's top-left corner (A39).</summary>
        void HotKey(Rect slot, string key, Color c)
        {
            Rect box = new Rect(slot.x - 4, slot.y - 4, 24, 24);
            Fill(box, UiSkin.InkLine);
            UiSkin.Frame(box, UiButtonSet.Hud, c);
            UiSkin.Text(new Rect(box.x, box.y - 1, box.width, box.height), key, hotkeyStyle, c, 18);
        }

        // ------------------------------------------------------------------ hotbar drag and drop (item slots 1-3)

        readonly Rect[] slotRects = new Rect[3];
        int dragSlot = -1;      // the item slot being dragged, -1 = none
        int dragTouch = -1;     // the finger dragging it (touch), -1 = the mouse
        int dragFrame = -1;
        Vector2 dragPos;        // the pointer, in virtual GUI pixels

        int SlotAt(Vector2 gui)
        {
            for (int i = 0; i < slotRects.Length; i++) if (slotRects[i].Contains(gui)) return i;
            return -1;
        }

        Vector2 ScreenToGui(Vector2 screen) { return new Vector2(screen.x / scale, (Screen.height - screen.y) / scale); }

        void EndSlotDrag() { dragSlot = -1; dragTouch = -1; }

        /// <summary>
        /// Click (or touch) and drag a product from one item slot onto another to swap them. Polled once a frame from
        /// the Input System, so it works the same with a mouse and a finger.
        /// </summary>
        void UpdateSlotDrag(GameManager gm, CrewMember c)
        {
            if (dragFrame == Time.frameCount) return;
            dragFrame = Time.frameCount;
            if (gm.Paused) { EndSlotDrag(); return; } // clicks belong to the pause menu

            bool down = false, released = false;
            Vector2 screen = Vector2.zero;
            if (dragSlot >= 0)
            {
                // Follow the pointer that started the drag until it lets go.
                if (dragTouch < 0)
                {
                    Mouse m = Mouse.current;
                    if (m != null && m.leftButton.isPressed) { down = true; screen = m.position.ReadValue(); }
                    else released = true;
                }
                else
                {
                    released = true;
                    Touchscreen ts = Touchscreen.current;
                    if (ts != null)
                        foreach (TouchControl t in ts.touches)
                            if (t.press.isPressed && t.touchId.ReadValue() == dragTouch) { down = true; released = false; screen = t.position.ReadValue(); }
                }
                if (down) dragPos = ScreenToGui(screen);
                if (released)
                {
                    int to = SlotAt(dragPos);
                    if (to >= 0 && to != dragSlot) SwapSlots(gm, c, dragSlot, to);
                    EndSlotDrag();
                }
                return;
            }

            // Start a drag on a slot that holds a product.
            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
                TryStartDrag(c, ScreenToGui(mouse.position.ReadValue()), -1);
            Touchscreen touches = Touchscreen.current;
            if (dragSlot < 0 && touches != null)
                foreach (TouchControl t in touches.touches)
                    if (t.press.wasPressedThisFrame && TryStartDrag(c, ScreenToGui(t.position.ReadValue()), t.touchId.ReadValue())) break;
        }

        bool TryStartDrag(CrewMember c, Vector2 gui, int touchId)
        {
            int i = SlotAt(gui);
            if (i < 0 || c.items[i] == null) return false;
            dragSlot = i;
            dragTouch = touchId;
            dragPos = gui;
            return true;
        }

        /// <summary>Swaps two item slots: directly where this PC runs the game, through the host on a LAN client.</summary>
        static void SwapSlots(GameManager gm, CrewMember c, int a, int b)
        {
            if (Net.Simulates) { if (c.SwapItems(a, b)) Sfx.Play(SfxId.Pickup, 0.4f); return; }
            PlayerInputSource src = gm.JoinedInputs.Count > 0 ? gm.JoinedInputs[0] : null;
            if (src == null) return;
            src.RequestSwap(a, b);
            c.SwapItems(a, b); // shown at once; the host's next snapshot confirms it
            Sfx.Play(SfxId.Pickup, 0.4f);
        }

        /// <summary>Over a charging or stunned boss's head: "!!" in red, or "STUNNED!" in gold.</summary>
        void DrawBossCallout(Enemy e)
        {
            if (e.Phase != Enemy.BossPhase.Charging && e.Phase != Enemy.BossPhase.Stunned) return;
            Vector2 g;
            float height = 2.6f * Mathf.Max(1f, e.transform.lossyScale.y);
            if (!WorldToGui(e.transform.position + Vector3.up * height, out g)) return;
            bool stunned = e.Phase == Enemy.BossPhase.Stunned;
            string text = stunned ? "STUNNED x" + e.def.boss.vulnerableMultiplier.ToString("0.#") + "!" : "!!";
            Color c = stunned ? BossStunGold : new Color(1f, 0.3f, 0.2f);
            c.a = 0.7f + 0.3f * Mathf.Sin(Time.unscaledTime * 12f);
            Shadowed(new Rect(g.x - 120, g.y - 34, 240, 34), text, capsCenter, c);
        }

        /// <summary>The art area of an 88 px hotbar slot: clear of the key hint (top left) and the label (bottom).</summary>
        static Rect SlotArt(Rect slot) { return new Rect(slot.x + 18, slot.y + 12, slot.width - 36, slot.height - 38); }

        /// <summary>
        /// An item slot's icon: the product variant's icon, or the Vodka Firebomb's while a throw charges. Null without
        /// the ItemLibrary (the slot draws today's colour block).
        /// </summary>
        public static Sprite SlotIcon(ProductDef pd, int variant, float throwCharge)
        {
            ItemDefinition d = SlotDef(pd, variant, throwCharge);
            return d != null ? d.icon : null;
        }

        /// <summary>The item an item slot shows (see <see cref="SlotIcon"/>), for its icon and back-light.</summary>
        public static ItemDefinition SlotDef(ProductDef pd, int variant, float throwCharge)
        {
            if (pd == null) return null;
            if (throwCharge > 0f && pd.throwable)
            {
                ItemDefinition bomb = ItemSprites.Firebomb;
                if (bomb != null && bomb.icon != null) return bomb;
            }
            return ItemSprites.Def(pd, variant);
        }

        /// <summary>A loot drop's icon (its product variant, weapon or armor), or null.</summary>
        public static Sprite LootIcon(LootDrop l)
        {
            if (l == null) return null;
            switch (l.kind)
            {
                case LootKind.Weapon: return ItemSprites.Icon(l.weapon);
                case LootKind.Armor: return ItemSprites.Icon(l.armor);
                case LootKind.Ammo: return null;
                default: return ItemSprites.Icon(l.product, l.variant);
            }
        }

        /// <summary>Bottom right: the rest of the crew, each with a portrait, name and a short health bar.</summary>
        void DrawCrewPanel(GameManager gm, CrewMember me)
        {
            int n = 0;
            for (int i = 0; i < gm.Crew.Count; i++) if (gm.Crew[i] != null && gm.Crew[i] != me) n++;
            if (n == 0) return;
            float entry = 158f;
            float w = 24 + n * entry;
            Rect p = new Rect(vw - w - 24, vh - 122, w, 98);
            if (me != null && p.Overlaps(hotbarRect)) p.y = hotbarRect.y - 8f - p.height; // a narrow screen: above the hotbar's row
            Block(p);
            UiSkin.Panel(p);
            float x = p.x + 14;
            for (int i = 0; i < gm.Crew.Count; i++)
            {
                CrewMember c = gm.Crew[i];
                if (c == null || c == me) continue;
                Rect pic = new Rect(x, p.y + 13, 72, 72);
                Portrait(pic, c, false);
                Label(new Rect(pic.xMax + 8, p.y + 16, entry - 84, 26), c.TagName.ToUpperInvariant(), crewName, UiSkin.Bone);
                if (c.IsAlive) UiSkin.SegmentBar(new Rect(pic.xMax + 8, p.y + 50, entry - 92, 8), c.health.current / c.health.max, UiSkin.HpRed, 5);
                else Label(new Rect(pic.xMax + 8, p.y + 44, entry - 84, 22), "DEAD", small, new Color(1f, 0.35f, 0.3f));
                Label(new Rect(pic.xMax + 8, p.y + 62, entry - 84, 22), "Lv " + c.level + "  $" + c.money, tiny, UiSkin.BoneDim);
                x += entry;
            }
        }

        /// <summary>Service desk shop, errors and level-ups for every crew member played on this PC.</summary>
        void DrawPopups(GameManager gm)
        {
            float cx = vw * 0.5f;
            float y = vh - 252f;
            int locals = 0;
            for (int i = 0; i < gm.Crew.Count; i++) if (gm.Crew[i] != null && Net.IsLocalSlot(gm.Crew[i].slot)) locals++;
            int lvl = 0;
            for (int i = 0; i < gm.Crew.Count; i++)
            {
                CrewMember c = gm.Crew[i];
                if (c == null || !c.IsAlive || !Net.IsLocalSlot(c.slot)) continue;
                string who = locals > 1 ? c.TagName + ": " : "";
                PurchaseCounter counter = PurchaseCounter.Instance;
                bool gearEntry = PurchaseCounter.IsAmmoEntry(c.shopIndex) || PurchaseCounter.IsWeaponEntry(c.shopIndex) || PurchaseCounter.IsArmorEntry(c.shopIndex);
                if (counter != null && counter.InRange(c.transform.position) && gearEntry)
                {
                    // Gear at the desk: an ammo box, today's weapon or today's armor.
                    Rect gr = new Rect(cx - 320, y - 62, 640, 60);
                    UiSkin.HudPanel(gr, UiSkin.Rule(UiTone.Teal));
                    string gearKeys = c.input != null && c.input.keyboardMouse ? "[Q] next  [E] buy" : "[D-pad down] next  [Y] buy";
                    string line;
                    int price;
                    if (PurchaseCounter.IsAmmoEntry(c.shopIndex)) { price = GameConfig.AmmoBoxPrice; line = "AMMO BOX  $" + price + "  - a box for every gun, bow or throwing weapon you carry"; }
                    else if (PurchaseCounter.IsWeaponEntry(c.shopIndex))
                    {
                        WeaponDef tw = PurchaseCounter.WeaponOfTheDay(gm.WorkDay);
                        price = tw.price;
                        line = "TODAY'S WEAPON: " + tw.name.ToUpperInvariant() + "  $" + price + "  - " + (tw.ranged ? "ranged, " : "melee, ") + tw.damage + " damage" + (tw.pellets > 1 ? " x" + tw.pellets : "");
                    }
                    else
                    {
                        ArmorDef ta = PurchaseCounter.ArmorOfTheDay(gm.WorkDay);
                        price = ta.price;
                        line = "TODAY'S ARMOR: " + ta.name.ToUpperInvariant() + "  $" + price + "  - blocks " + Mathf.RoundToInt(ta.reduction * 100f) + "% damage";
                    }
                    Label(new Rect(gr.x + 14, gr.y + 4, gr.width - 28, 26), who + "SERVICE DESK  " + gearKeys, small, new Color(0.7f, 0.88f, 0.9f));
                    Label(new Rect(gr.x + 14, gr.y + 30, gr.width - 28, 26), line, small, c.money >= price ? UiSkin.Bone : new Color(1f, 0.55f, 0.45f));
                    y -= 68f;
                }
                else if (counter != null && counter.InRange(c.transform.position) && PurchaseCounter.IsHireEntry(c.shopIndex))
                {
                    // The desk's last entry: hire an NPC crew member with this crew member's own money.
                    Rect hr = new Rect(cx - 320, y - 62, 640, 60);
                    UiSkin.HudPanel(hr, UiSkin.Rule(UiTone.Teal));
                    string hireKeys = c.input != null && c.input.keyboardMouse ? "[Q] next  [E] hire" : "[D-pad down] next  [Y] hire";
                    int cost = gm.HireCost;
                    Label(new Rect(hr.x + 14, hr.y + 4, hr.width - 28, 26), who + "SERVICE DESK  " + hireKeys, small, new Color(0.7f, 0.88f, 0.9f));
                    Label(new Rect(hr.x + 14, hr.y + 30, hr.width - 28, 26), "HIRE CREW MEMBER  $" + cost + "  - works the checklist and fights; click them for orders (" + gm.StaffCount + " on staff)",
                          small, c.money >= cost ? UiSkin.Bone : new Color(1f, 0.55f, 0.45f));
                    y -= 68f;
                }
                else if (counter != null && counter.InRange(c.transform.position))
                {
                    ProductDef pd = GameConfig.AllProducts[Mathf.Clamp(c.shopIndex, 0, GameConfig.AllProducts.Length - 1)];
                    Rect sr = new Rect(cx - 320, y - 62, 640, 60);
                    UiSkin.HudPanel(sr, UiSkin.Rule(UiTone.Teal));
                    // The product's three packagings (a purchase gets one of them at random; stats are the same).
                    float tx = sr.x + 14;
                    bool icons = false;
                    // Back-lights first, so a glow never washes over its neighbour's icon.
                    for (int v = 1; v <= ItemCatalog.VariantsPerProduct; v++)
                        ItemSprites.Backlight(new Rect(sr.x + 8 + (v - 1) * 34, sr.y + 13, 34, 34), ItemSprites.Def(pd, v));
                    for (int v = 1; v <= ItemCatalog.VariantsPerProduct; v++)
                        icons |= ItemSprites.DrawIcon(new Rect(sr.x + 8 + (v - 1) * 34, sr.y + 13, 34, 34), ItemSprites.Icon(pd, v));
                    if (icons) tx = sr.x + 8 + ItemCatalog.VariantsPerProduct * 34 + 8;
                    string keys = c.input != null && c.input.keyboardMouse ? "[Q] next  [E] buy" : "[D-pad down] next  [Y] buy";
                    Label(new Rect(tx, sr.y + 4, sr.xMax - 14 - tx, 26), who + "SERVICE DESK  " + keys, small, new Color(0.7f, 0.88f, 0.9f));
                    Label(new Rect(tx, sr.y + 30, sr.xMax - 14 - tx, 26), pd.name + "  $" + pd.price + "  - " + pd.ShopText, small, UiSkin.Bone);
                    y -= 68f;
                }
                MerchantCaravan mc = MerchantCaravan.Near(c.transform.position);
                if (mc != null && mc.offers.Count > 0)
                {
                    MerchantCaravan.Offer o = mc.offers[Mathf.Clamp(c.merchantIndex, 0, mc.offers.Count - 1)];
                    Rect mr = new Rect(cx - 320, y - 62, 640, 60);
                    UiSkin.HudPanel(mr, UiSkin.GoldBright);
                    string mKeys = c.input != null && c.input.keyboardMouse ? "[Q] next  [E] buy" : "[D-pad down] next  [Y] buy";
                    Label(new Rect(mr.x + 14, mr.y + 4, mr.width - 28, 26), who + "MERCHANT CARAVAN (" + mc.OffersLeft + " left, you have $" + c.money + ")  " + mKeys, small, UiSkin.GoldBright);
                    string what = o.item.weapon != null ? (o.item.weapon.ranged ? "ranged, " : "melee, ") + o.item.weapon.damage + " damage"
                                : o.item.armor != null ? "blocks " + Mathf.RoundToInt(o.item.armor.reduction * 100f) + "% damage" : o.item.product.ShopText;
                    Label(new Rect(mr.x + 14, mr.y + 30, mr.width - 28, 26), (o.sold ? "SOLD - " : "") + o.item.Name.ToUpperInvariant() + "  $" + o.price + "  - " + what,
                          small, o.sold ? UiSkin.BoneDim : c.money >= o.price ? UiSkin.Bone : new Color(1f, 0.55f, 0.45f));
                    y -= 68f;
                }
                if (Time.time < c.errorUntil)
                {
                    Rect er = new Rect(cx - 320, y - 36, 640, 34);
                    UiSkin.HudPanel(er, UiSkin.Rule(UiTone.Blood));
                    Fill(new Rect(er.x + 2, er.y + 2, er.width - 4, er.height - 4), new Color(0.35f, 0.02f, 0.02f, 0.85f));
                    Label(new Rect(er.x + 12, er.y + 4, er.width - 24, 26), who + c.errorText, centerSmall, UiSkin.Bone);
                    y -= 42f;
                }
                if (Time.time < c.levelUpUntil)
                {
                    // Right, under the checklist: the centre of the screen is the player-safe zone (D1).
                    Rect lr = new Rect(vw - 24 - 460, checklistRect.yMax + 16 + lvl * 150, 460, 136);
                    UiSkin.Panel(lr);
                    UiSkin.Glow(new Rect(lr.x - 40, lr.y - 30, lr.width + 80, lr.height + 60), new Color(1f, 0.8f, 0.35f, 0.12f));
                    UiSkin.Text(new Rect(lr.x + 20, lr.y + 10, lr.width - 40, lr.height - 20), "LEVEL UP!\n" + c.levelUpText, center, UiSkin.GoldBright, 24);
                    lvl++;
                }
            }
        }

        // ------------------------------------------------------------------ world-space overlays (tooltips)

        const float TaskArrowSize = 40f;
        const float EnemyArrowSize = 32f;
        static readonly Color EnemyArrowColor = new Color(0.95f, 0.16f, 0.12f);

        /// <summary>Task arrows: warm bone with an ink outline, not white, so they never read as a mouse cursor (A15).</summary>
        static readonly Color TaskArrowColor = new Color(0.96f, 0.92f, 0.82f);

        void DrawWorldOverlays(GameManager gm)
        {
            Vector2 g;
            labelsPlaced.Clear();
            edgeArrows.Clear();
            // Enemies off screen: red edge arrows pointing at each one (drawn first so task arrows sit on top).
            for (int i = 0; i < Enemy.All.Count; i++)
            {
                Enemy e = Enemy.All[i];
                if (e != null && e.IsAlive) EdgeArrowIfOffscreen(e.transform.position + Vector3.up, EnemyArrowSize, EnemyArrowColor);
            }

            // Tasks: label + progress bar
            for (int i = 0; i < TaskZone.All.Count; i++)
            {
                TaskZone t = TaskZone.All[i];
                if (t == null) continue;
                bool available = t.ShownAvailable;
                bool isStation = t is ProductContainer || t is Baler || t is CheckoutLane;
                if (!available && !isStation) continue;
                // Off screen: an available task shows a white edge arrow instead of its text until it comes into view
                // (an idle station just hides).
                if (available ? EdgeArrowIfOffscreen(t.Anchor, TaskArrowSize, TaskArrowColor) : !OnScreen(t.Anchor)) continue;
                if (!WorldToGui(t.Anchor + Vector3.up * 2.2f, out g)) continue;
                Color col = available ? new Color(1f, 0.88f, 0.5f) : new Color(0.75f, 0.72f, 0.66f, 0.85f);
                bool shown = WorldLabel(new Rect(g.x - 170, g.y - 28, 340, 26), t.ShownLabel, col);
                if (shown && available && t.progress > 0f) UiSkin.SegmentBar(new Rect(lastPlate.center.x - 50, lastPlate.yMax + 4, 100, 9), t.Progress01, new Color(0.45f, 0.85f, 0.4f), 5); // under the plate
            }

            // Pallets
            for (int i = 0; i < ProductPallet.Pallets.Count; i++)
            {
                ProductPallet p = ProductPallet.Pallets[i];
                if (p == null || EdgeArrowIfOffscreen(p.transform.position, TaskArrowSize, TaskArrowColor)) continue;
                if (WorldToGui(p.transform.position + Vector3.up * 1.6f, out g))
                    WorldLabel(new Rect(g.x - 130, g.y - 13, 260, 26), "Pallet - attack! (" + p.hitsRemaining + ")", new Color(1f, 0.8f, 0.5f));
            }

            // Staged boxes that need attacking
            for (int i = 0; i < ProductBox.Boxes.Count; i++)
            {
                ProductBox b = ProductBox.Boxes[i];
                if (b == null) continue;
                string s = b.state == BoxState.StagedSealed ? "Attack to open" : b.state == BoxState.StagedEmpty ? "Attack to flatten" : "";
                if (s.Length == 0 || EdgeArrowIfOffscreen(b.transform.position, TaskArrowSize, TaskArrowColor)) continue;
                if (WorldToGui(b.transform.position + Vector3.up * 1.0f, out g))
                    WorldLabel(new Rect(g.x - 110, g.y - 13, 220, 26), s, new Color(1f, 0.75f, 0.45f));
            }

            // Loot
            for (int i = 0; i < LootDrop.All.Count; i++)
            {
                LootDrop l = LootDrop.All[i];
                if (l != null && WorldToGui(l.transform.position + Vector3.up * 1.2f, out g)
                    && WorldLabel(new Rect(g.x - 130, g.y - 13, 260, 26), l.DisplayName + " [E]", UiSkin.GoldBright))
                    ItemSprites.DrawIcon(new Rect(lastPlate.center.x - 18, lastPlate.y - 47, 36, 36), LootIcon(l)); // the pickup prompt's icon, above its plate
            }

            // Carts
            for (int i = 0; i < ShoppingCart.All.Count; i++)
            {
                ShoppingCart c = ShoppingCart.All[i];
                if (c == null || c.parked || !WorldToGui(c.transform.position + Vector3.up * 1.4f, out g)) continue;
                string boxes = c.LoadCount > 0 ? "  " + c.LoadCount + "/" + ShoppingCart.Capacity + " boxes" : "";
                if (c.CardboardCount > 0) boxes += "  " + c.CardboardCount + " cardboard";
                if (c.pusher == null) WorldLabel(new Rect(g.x - 210, g.y - 13, 420, 26), "Stray cart [E]" + boxes, new Color(0.82f, 0.82f, 0.9f));
                else if (boxes.Length > 0) WorldLabel(new Rect(g.x - 240, g.y - 13, 480, 26), "Cart" + boxes + (c.LoadCount > 0 ? " - push to a shelf" : " - push to the baler"), new Color(1f, 0.75f, 0.45f));
            }
            // Cart corrals are the Collect Carts task's location: an off-screen corral gets a white edge arrow until enough
            // carts are parked; once that task is done an off-screen corral just hides.
            int parkedCarts = 0;
            for (int i = 0; i < ShoppingCart.All.Count; i++) if (ShoppingCart.All[i] != null && ShoppingCart.All[i].parked) parkedCarts++;
            bool cartsNeeded = parkedCarts < Mathf.Min(GameConfig.CartsToCollect, ShoppingCart.All.Count);
            for (int i = 0; i < ShoppingCart.Corrals.Count; i++)
            {
                Vector3 corral = ShoppingCart.Corrals[i];
                if (cartsNeeded ? EdgeArrowIfOffscreen(corral, TaskArrowSize, TaskArrowColor) : !OnScreen(corral)) continue;
                if (WorldToGui(corral + Vector3.up * 1.5f, out g))
                    WorldLabel(new Rect(g.x - 110, g.y - 13, 220, 26), "Cart Corral", new Color(1f, 0.62f, 0.35f));
            }
            if (PurchaseCounter.Instance != null && WorldToGui(PurchaseCounter.Instance.transform.position + Vector3.up * 2f, out g))
                WorldLabel(new Rect(g.x - 120, g.y - 13, 240, 26), "Service Desk (shop)", UiSkin.GoldBright);

            // Crew name tags
            for (int i = 0; i < gm.Crew.Count; i++)
            {
                CrewMember c = gm.Crew[i];
                if (c == null || !WorldToGui(c.transform.position + Vector3.up * 2.9f, out g)) continue;
                // Keep the tag and health bar clear of the head and hair as drawn (an afro or mohawk is tall).
                float top;
                if (HeadTopOnScreen(c, out top)) g.y = top - TagGap - TagBarHeight; // the bar's bottom edge sits TagGap above the hair
                Color sc = Art.SlotColors[c.slot % Art.SlotColors.Length];
                // The character's name (CharacterEditor), or P1-P4; shadowed so it reads over any floor.
                Rect tag = new Rect(g.x - 140, g.y - 24, 280, 24);
                Rect bar = new Rect(g.x - 30, g.y, 60, TagBarHeight);
                // A tag under a HUD panel is hidden, never pushed down into its own body (D1); the health bar then carries
                // the slot colour on its rim, so the crew member is still named by colour.
                float nameW = Mathf.Min(tag.width, UiSkin.Width(c.TagName, centerSmall, centerSmall.fontSize) + 8f);
                bool tagHidden = Blocked(new Rect(tag.center.x - nameW * 0.5f, tag.y, nameW, tag.height));
                if (!tagHidden) Shadowed(tag, c.TagName, centerSmall, c.IsAlive ? Color.white : Color.gray);
                if (c.IsAlive && !Blocked(bar))
                {
                    if (tagHidden) Fill(new Rect(bar.x - 3, bar.y - 3, bar.width + 6, bar.height + 6), sc); // a 2 px slot-colour rim
                    Fill(new Rect(bar.x - 1, bar.y - 1, bar.width + 2, bar.height + 2), new Color(0f, 0f, 0f, 0.8f));
                    Fill(bar, new Color(0.12f, 0.1f, 0.08f, 0.9f));
                    Fill(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(c.health.current / c.health.max), bar.height), sc);
                }
            }

            // Staff name tags: the first name and the current order, with a health bar.
            for (int i = 0; i < gm.Staff.Count; i++)
            {
                CrewMember c = gm.Staff[i];
                if (c == null || !WorldToGui(c.transform.position + Vector3.up * 2.9f, out g)) continue;
                float top;
                if (HeadTopOnScreen(c, out top)) g.y = top - TagGap - TagBarHeight;
                string tagText = c.IsAlive ? c.TagName + " \u00b7 " + StaffMenu.Label(c.StaffOrder) : c.TagName;
                Shadowed(new Rect(g.x - 140, g.y - 22, 280, 22), tagText, centerSmall, c.IsAlive ? StaffTagColor : Color.gray);
                if (c.IsAlive)
                {
                    Rect bar = new Rect(g.x - 26, g.y, 52, 6);
                    Fill(new Rect(bar.x - 1, bar.y - 1, bar.width + 2, bar.height + 2), new Color(0f, 0f, 0f, 0.8f));
                    Fill(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(c.health.current / c.health.max), bar.height), StaffTagColor);
                }
            }

            // Crew stamina bars at their feet, the health bar's size: shown while stamina is used or recovering,
            // fading out over a second once full.
            for (int i = 0; i < gm.Crew.Count; i++)
            {
                CrewMember c = gm.Crew[i];
                if (c == null || !c.IsAlive) continue;
                float alpha = c.stamina.Alpha(Time.time);
                if (alpha <= 0.001f || !WorldToGui(c.transform.position, out g)) continue;
                Rect bar = new Rect(g.x - 30, g.y + StaminaBarGap, 60, 7);
                Fill(bar, new Color(0f, 0f, 0f, 0.7f * alpha));
                Fill(new Rect(bar.x, bar.y, bar.width * c.stamina.Fraction, bar.height), new Color(1f, 0.82f, 0.2f, alpha));
            }

            // Enemy health bars when damaged
            for (int i = 0; i < Enemy.All.Count; i++)
            {
                Enemy e = Enemy.All[i];
                if (e == null || !e.IsAlive) continue;
                if (e.IsBoss) { DrawBossCallout(e); continue; } // its health is the bar at the top
                Health h = e.GetComponent<Health>();
                if (h == null || h.current >= h.max) continue;
                if (WorldToGui(e.transform.position + Vector3.up * 2.4f, out g))
                {
                    Rect bar = new Rect(g.x - 25, g.y, 50, 6);
                    Fill(new Rect(bar.x - 1, bar.y - 1, bar.width + 2, bar.height + 2), new Color(0f, 0f, 0f, 0.8f));
                    Fill(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(h.current / h.max), bar.height), new Color(0.9f, 0.2f, 0.2f));
                }
            }
            DrawEdgeArrows();
        }
    }
}
