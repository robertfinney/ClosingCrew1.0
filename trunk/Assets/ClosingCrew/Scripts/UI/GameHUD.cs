using System.Collections.Generic;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// All screens drawn with IMGUI (no prefabs, fonts or EventSystem needed): main menu, character
    /// creator, how to play, team huddle lobby, gameplay HUD, pause menu, victory and "you lose" menus.
    /// Laid out on a 1920x1080 virtual canvas and scaled to the screen height.
    /// </summary>
    public class GameHUD : MonoBehaviour
    {
        const float RefHeight = 1080f;

        GUIStyle title, h1, h2, body, small, center, centerSmall, button, bigCenter, field;
        float scale = 1f;
        float vw, vh;

        // Multiplayer (LAN) screen
        enum MpScreen { Home, Host, Browse, JoinIp }
        MpScreen mpScreen;
        GameState lastState = GameState.MainMenu;
        string mpLobbyName, mpPassword = "", mpIp = "", mpJoinPassword = "";
        bool mpPrivate;
        LanLobby mpSelected;
        readonly List<ChecklistItem> checklist = new List<ChecklistItem>();

        void EnsureStyles()
        {
            if (title != null) return;
            title = new GUIStyle(GUI.skin.label) { fontSize = 96, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            title.normal.textColor = new Color(0.9f, 0.25f, 0.15f);
            h1 = new GUIStyle(GUI.skin.label) { fontSize = 40, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            h1.normal.textColor = Color.white;
            h2 = new GUIStyle(GUI.skin.label) { fontSize = 26, fontStyle = FontStyle.Bold };
            h2.normal.textColor = new Color(1f, 0.85f, 0.6f);
            body = new GUIStyle(GUI.skin.label) { fontSize = 22, wordWrap = true };
            body.normal.textColor = new Color(0.92f, 0.9f, 0.88f);
            small = new GUIStyle(GUI.skin.label) { fontSize = 17, wordWrap = false };
            small.normal.textColor = new Color(0.92f, 0.9f, 0.88f);
            center = new GUIStyle(body) { alignment = TextAnchor.MiddleCenter };
            centerSmall = new GUIStyle(small) { alignment = TextAnchor.MiddleCenter };
            bigCenter = new GUIStyle(GUI.skin.label) { fontSize = 56, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            bigCenter.normal.textColor = Color.white;
            button = new GUIStyle(GUI.skin.button) { fontSize = 26, fontStyle = FontStyle.Bold };
            field = new GUIStyle(GUI.skin.textField) { fontSize = 26, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(12, 12, 4, 4) };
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

            if (gm.State != lastState)
            {
                if (gm.State == GameState.Multiplayer) SetMpScreen(MpScreen.Home);
                if (lastState == GameState.Multiplayer && NetSession.Instance != null) NetSession.Instance.StopBrowsing();
                lastState = gm.State;
            }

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
                    if (gm.Paused) DrawPause(gm);
                    break;
                case GameState.Victory:
                case GameState.Defeat:
                    DrawWorldOverlays(gm);
                    DrawHud(gm);
                    DrawEnd(gm);
                    break;
            }
        }

        // ------------------------------------------------------------------ helpers

        static void Fill(Rect r, Color c)
        {
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        static void Bar(Rect r, float t, Color fg, Color bg)
        {
            Fill(r, bg);
            Fill(new Rect(r.x, r.y, r.width * Mathf.Clamp01(t), r.height), fg);
        }

        static string Clock(float seconds)
        {
            int s = Mathf.CeilToInt(Mathf.Max(0f, seconds));
            return (s / 60) + ":" + (s % 60).ToString("00");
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

        void Label(Rect r, string text, GUIStyle style, Color color)
        {
            Color old = style.normal.textColor;
            style.normal.textColor = color;
            GUI.Label(r, text, style);
            style.normal.textColor = old;
        }

        void Shadowed(Rect r, string text, GUIStyle style)
        {
            Label(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), text, style, new Color(0f, 0f, 0f, 0.85f));
            GUI.Label(r, text, style);
        }

        // ------------------------------------------------------------------ menus

        void DrawMainMenu(GameManager gm)
        {
            Fill(new Rect(0, 0, vw, vh), new Color(0.04f, 0.03f, 0.05f, 1f));
            Fill(new Rect(0, vh * 0.62f, vw, vh * 0.38f), new Color(0.12f, 0.03f, 0.03f, 1f));
            float cx = vw * 0.5f;
            GUI.Label(new Rect(cx - 600, 90, 1200, 130), "CLOSING CREW", title);
            GUI.Label(new Rect(cx - 600, 215, 1200, 40), "The crew of a grocery store must survive the end of the world.", center);
            Label(new Rect(cx - 600, 255, 1200, 30), "Co-op Survival Post-Apocalyptic Roguelite  |  1-4 players, local or LAN  |  Prototype build", centerSmall, new Color(0.7f, 0.65f, 0.6f));

            float y = 340f;
            float w = 520f;
            if (GUI.Button(new Rect(cx - w * 0.5f, y, w, 70), "SINGLEPLAYER", button)) gm.OpenRoster(false); // the character roster first
            y += 85;
            if (GUI.Button(new Rect(cx - w * 0.5f, y, w, 70), "MULTIPLAYER (LAN)", button)) gm.OpenRoster(true);
            y += 85;
            if (GUI.Button(new Rect(cx - w * 0.5f, y, w, 70), "CHARACTER EDITOR", button)) gm.OpenCharacterCreator();
            y += 85;
            if (GUI.Button(new Rect(cx - w * 0.5f, y, w, 70), "HOW TO PLAY", button)) gm.OpenHowToPlay();
            y += 85;
            if (GUI.Button(new Rect(cx - w * 0.5f, y, w, 70), "OPTIONS", button)) gm.OpenOptions();
            y += 85;
            if (GUI.Button(new Rect(cx - w * 0.5f, y, w, 70), "QUIT", button)) gm.Quit();

            string money = "Store funds: $" + gm.StoreFunds + "     ";
            for (int i = 0; i < GameConfig.MaxPlayers; i++) money += "P" + (i + 1) + ": $" + SaveData.LoadMoney(i) + "   ";
            Label(new Rect(cx - 700, vh - 90, 1400, 30), money, centerSmall, new Color(0.9f, 0.75f, 0.4f));
            Label(new Rect(cx - 700, vh - 55, 1400, 30), "Gamepad players: press Start to begin, then A in the huddle to join.", centerSmall, new Color(0.6f, 0.6f, 0.6f));
        }

        // ------------------------------------------------------------------ multiplayer (LAN)

        void SetMpScreen(MpScreen s)
        {
            NetSession ns = NetSession.Get();
            if (ns != null && s != MpScreen.Browse) ns.StopBrowsing();
            if (ns != null && s == MpScreen.Browse) ns.StartBrowsing();
            if (s == MpScreen.Host && string.IsNullOrEmpty(mpLobbyName)) mpLobbyName = NetSession.DefaultLobbyName();
            mpSelected = null;
            mpScreen = s;
        }

        /// <summary>
        /// GDD Procedures: create a multiplayer game, or join a public or private lobby (private needs the host's
        /// password). This PC's IP address shows at the top as soon as the screen opens.
        /// </summary>
        void DrawMultiplayer(GameManager gm)
        {
            NetSession ns = NetSession.Get();
            Fill(new Rect(0, 0, vw, vh), new Color(0.04f, 0.03f, 0.05f, 1f));
            float cx = vw * 0.5f;
            GUI.Label(new Rect(cx - 600, 50, 1200, 70), "MULTIPLAYER (LAN)", h1);
            Label(new Rect(cx - 700, 125, 1400, 36), NetAddress.Describe(ns != null ? ns.LocalAddresses : null), center, new Color(1f, 0.85f, 0.45f));
            if (ns != null && !string.IsNullOrEmpty(ns.LastError))
                Label(new Rect(cx - 700, 165, 1400, 34), ns.LastError, center, new Color(1f, 0.4f, 0.35f));
            if (ns == null) return;

            if (ns.State == NetSession.Status.Connecting || ns.State == NetSession.Status.Connected)
            {
                GUI.Label(new Rect(cx - 600, 330, 1200, 50), "Joining " + ns.HostAddress + " ...", center);
                if (GUI.Button(new Rect(cx - 200, 420, 400, 70), "CANCEL", button)) ns.Stop();
                return;
            }

            float w = 560f;
            float y = 240f;
            switch (mpScreen)
            {
                case MpScreen.Home:
                    if (GUI.Button(new Rect(cx - w * 0.5f, y, w, 70), "HOST GAME", button)) SetMpScreen(MpScreen.Host);
                    y += 85;
                    if (GUI.Button(new Rect(cx - w * 0.5f, y, w, 70), "BROWSE LAN GAMES", button)) SetMpScreen(MpScreen.Browse);
                    y += 85;
                    if (GUI.Button(new Rect(cx - w * 0.5f, y, w, 70), "JOIN BY IP ADDRESS", button)) SetMpScreen(MpScreen.JoinIp);
                    y += 85;
                    if (GUI.Button(new Rect(cx - w * 0.5f, y, w, 70), "BACK", button)) gm.OpenRoster(true); // back to the character roster
                    Label(new Rect(cx - 700, vh - 120, 1400, 30), "Up to " + GameConfig.MaxPlayers + " players. Everyone must be on the same local network.", centerSmall, new Color(0.7f, 0.7f, 0.7f));
                    Label(new Rect(cx - 700, vh - 88, 1400, 30), "The host's PC runs the work day. Allow Closing Crew through Windows Firewall when asked.", centerSmall, new Color(0.7f, 0.7f, 0.7f));
                    break;

                case MpScreen.Host:
                    GUI.Label(new Rect(cx - 420, y, 300, 50), "Lobby name", h2);
                    mpLobbyName = GUI.TextField(new Rect(cx - 100, y, 520, 50), mpLobbyName ?? "", GameConfig.NetMaxNameLength, field);
                    y += 75;
                    GUI.Label(new Rect(cx - 420, y, 300, 50), "Lobby type", h2);
                    if (ToggleButton(new Rect(cx - 100, y, 250, 50), "PUBLIC", !mpPrivate)) mpPrivate = false;
                    if (ToggleButton(new Rect(cx + 170, y, 250, 50), "PRIVATE", mpPrivate)) mpPrivate = true;
                    y += 75;
                    if (mpPrivate)
                    {
                        GUI.Label(new Rect(cx - 420, y, 300, 50), "Password", h2);
                        mpPassword = GUI.PasswordField(new Rect(cx - 100, y, 520, 50), mpPassword ?? "", '*', GameConfig.NetMaxPasswordLength, field);
                        y += 75;
                    }
                    Label(new Rect(cx - 600, y, 1200, 30), mpPrivate ? "Players need this password to join." : "Anyone on your network can join.", centerSmall, new Color(0.7f, 0.7f, 0.7f));
                    y += 60;
                    if (GUI.Button(new Rect(cx - w * 0.5f, y, w, 70), "HOST", button)) ns.Host(mpLobbyName, mpPrivate, mpPassword);
                    y += 85;
                    if (GUI.Button(new Rect(cx - w * 0.5f, y, w, 70), "BACK", button)) SetMpScreen(MpScreen.Home);
                    break;

                case MpScreen.Browse:
                    DrawBrowse(ns, cx, y);
                    break;

                case MpScreen.JoinIp:
                    GUI.Label(new Rect(cx - 420, y, 300, 50), "Host IP", h2);
                    mpIp = GUI.TextField(new Rect(cx - 100, y, 520, 50), mpIp ?? "", 15, field);
                    y += 75;
                    GUI.Label(new Rect(cx - 420, y, 300, 50), "Password", h2);
                    mpJoinPassword = GUI.PasswordField(new Rect(cx - 100, y, 520, 50), mpJoinPassword ?? "", '*', GameConfig.NetMaxPasswordLength, field);
                    y += 60;
                    Label(new Rect(cx - 600, y, 1200, 30), "Ask the host for the IP shown on their screen. Leave the password empty for a public lobby.", centerSmall, new Color(0.7f, 0.7f, 0.7f));
                    y += 60;
                    if (GUI.Button(new Rect(cx - w * 0.5f, y, w, 70), "JOIN", button)) ns.Join(mpIp, GameConfig.NetGamePort, mpJoinPassword);
                    y += 85;
                    if (GUI.Button(new Rect(cx - w * 0.5f, y, w, 70), "BACK", button)) SetMpScreen(MpScreen.Home);
                    break;
            }
        }

        void DrawBrowse(NetSession ns, float cx, float y)
        {
            LanDiscovery browser = ns.Browser;
            if (browser != null && !string.IsNullOrEmpty(browser.Error))
                Label(new Rect(cx - 700, y - 40, 1400, 30), browser.Error, centerSmall, new Color(1f, 0.4f, 0.35f));
            List<LanLobby> lobbies = browser != null ? browser.Lobbies : null;
            if (lobbies == null || lobbies.Count == 0)
            {
                GUI.Label(new Rect(cx - 600, y + 40, 1200, 40), "Looking for games on your network...", center);
            }
            else
            {
                for (int i = 0; i < lobbies.Count && i < 6; i++)
                {
                    LanLobby l = lobbies[i];
                    LobbyBeacon b = l.beacon;
                    Rect row = new Rect(cx - 640, y, 1280, 58);
                    Fill(row, mpSelected == l ? new Color(0.25f, 0.12f, 0.08f, 0.9f) : new Color(1f, 1f, 1f, 0.06f));
                    GUI.Label(new Rect(row.x + 16, y + 10, 520, 40), b.name, body);
                    Label(new Rect(row.x + 540, y + 14, 220, 30), l.address, small, new Color(0.75f, 0.75f, 0.75f));
                    Label(new Rect(row.x + 760, y + 14, 140, 30), b.players + "/" + b.maxPlayers, small, new Color(0.9f, 0.9f, 0.9f));
                    Label(new Rect(row.x + 860, y + 14, 140, 30), b.isPrivate ? "PRIVATE" : "PUBLIC", small, b.isPrivate ? new Color(1f, 0.7f, 0.3f) : new Color(0.6f, 1f, 0.6f));
                    string why = b.version != GameConfig.NetProtocolVersion ? "Other version" : !b.open ? "In progress" : b.players >= b.maxPlayers ? "Full" : null;
                    if (why != null) Label(new Rect(row.x + 1010, y + 14, 260, 30), why, small, new Color(0.7f, 0.7f, 0.7f));
                    else if (GUI.Button(new Rect(row.x + 1060, y + 6, 200, 46), "JOIN", button))
                    {
                        if (b.isPrivate) { mpSelected = l; mpJoinPassword = ""; }
                        else ns.Join(l.address, b.port, "");
                    }
                    y += 66;
                }
            }

            y = Mathf.Max(y + 20f, 700f);
            if (mpSelected != null)
            {
                GUI.Label(new Rect(cx - 640, y, 420, 50), "Password for " + mpSelected.beacon.name, h2);
                mpJoinPassword = GUI.PasswordField(new Rect(cx - 100, y, 400, 50), mpJoinPassword ?? "", '*', GameConfig.NetMaxPasswordLength, field);
                if (GUI.Button(new Rect(cx + 320, y, 200, 50), "JOIN", button)) ns.Join(mpSelected.address, mpSelected.beacon.port, mpJoinPassword);
                y += 70;
            }
            if (GUI.Button(new Rect(cx - 280, Mathf.Max(y, vh - 140), 560, 70), "BACK", button)) SetMpScreen(MpScreen.Home);
        }

        bool ToggleButton(Rect r, string text, bool on)
        {
            Color old = GUI.backgroundColor;
            if (on) GUI.backgroundColor = new Color(0.9f, 0.35f, 0.2f);
            bool clicked = GUI.Button(r, text, button);
            GUI.backgroundColor = old;
            return clicked;
        }

        /// <summary>
        /// The Character Editor screen is the CharacterEditor prefab (a uGUI canvas the GameManager opens), so IMGUI
        /// draws nothing over it. Only if the prefab isn't registered does this say so.
        /// </summary>
        void DrawCharacterEditorFallback(GameManager gm)
        {
            if (gm.MenuEditor != null) return;
            Fill(new Rect(0, 0, vw, vh), new Color(0.05f, 0.04f, 0.06f, 1f));
            float cx = vw * 0.5f;
            GUI.Label(new Rect(cx - 600, 300, 1200, 70), "CHARACTER EDITOR", h1);
            GUI.Label(new Rect(cx - 600, 390, 1200, 80), "The Character Editor prefab isn't registered. Run Closing Crew > Character Pipeline > Register Crew For Game.", center);
            if (GUI.Button(new Rect(cx - 200, 520, 400, 70), "BACK", button)) gm.OpenMainMenu();
        }

        /// <summary>The roster is a uGUI canvas; only if it can't be built does IMGUI say so.</summary>
        void DrawRosterFallback(GameManager gm)
        {
            if (gm.Roster != null) return;
            Fill(new Rect(0, 0, vw, vh), new Color(0.05f, 0.04f, 0.06f, 1f));
            float cx = vw * 0.5f;
            GUI.Label(new Rect(cx - 600, 300, 1200, 70), "CHARACTER ROSTER", h1);
            GUI.Label(new Rect(cx - 600, 390, 1200, 80), "The Character Editor prefab isn't registered. Run Closing Crew > Character Pipeline > Register Crew For Game.", center);
            if (GUI.Button(new Rect(cx - 200, 520, 400, 70), "BACK", button)) gm.OpenMainMenu();
        }

        GUIStyle slider, sliderThumb;
        float nextTestSound;

        /// <summary>OPTIONS: master volume (everything the game plays) and sound effects volume. Saved on BACK / Esc.</summary>
        void DrawOptions(GameManager gm)
        {
            if (slider == null)
            {
                // The track is drawn by VolumeRow; the slider itself only places the handle, centred on the track.
                slider = new GUIStyle();
                Texture2D thumbTex = new Texture2D(1, 1);
                thumbTex.SetPixel(0, 0, new Color(0.93f, 0.88f, 0.76f));
                thumbTex.Apply();
                sliderThumb = new GUIStyle { fixedWidth = 22, fixedHeight = 34 };
                sliderThumb.normal.background = thumbTex;
                sliderThumb.hover.background = thumbTex;
                sliderThumb.active.background = thumbTex;
            }
            Fill(new Rect(0, 0, vw, vh), new Color(0.05f, 0.04f, 0.06f, 1f));
            float cx = vw * 0.5f;
            GUI.Label(new Rect(cx - 600, 90, 1200, 70), "OPTIONS", h1);

            float y = 280f;
            float master = VolumeRow(cx, y, "MASTER VOLUME", GameSettings.MasterVolume);
            if (master != GameSettings.MasterVolume) GameSettings.MasterVolume = master;
            Label(new Rect(cx - 420, y + 56, 840, 28), "Everything the game plays.", centerSmall, new Color(0.7f, 0.7f, 0.7f));
            y += 160f;
            float before = GameSettings.SfxVolume;
            float effects = VolumeRow(cx, y, "SOUND EFFECTS", before);
            if (effects != before) GameSettings.SfxVolume = effects;
            Label(new Rect(cx - 420, y + 56, 840, 28), "Hits, pickups, registers, alarms and other sound effects only.", centerSmall, new Color(0.7f, 0.7f, 0.7f));
            if (!Mathf.Approximately(before, GameSettings.SfxVolume) && Time.unscaledTime >= nextTestSound)
            {
                nextTestSound = Time.unscaledTime + 0.25f;
                Sfx.Play(SfxId.Pickup); // hear the new level
            }

            if (GUI.Button(new Rect(cx - 200, vh - 200, 400, 70), "BACK", button)) gm.CloseOptions();
        }

        float VolumeRow(float cx, float y, string name, float value)
        {
            GUI.Label(new Rect(cx - 420, y, 300, 50), name, h2);
            Rect track = new Rect(cx - 100, y + 18, 420, 14);
            Fill(new Rect(track.x - 2, track.y - 2, track.width + 4, track.height + 4), new Color(0.36f, 0.27f, 0.15f)); // frame
            Fill(track, new Color(0.16f, 0.13f, 0.11f));
            Fill(new Rect(track.x, track.y, track.width * Mathf.Clamp01(value), track.height), new Color(0.89f, 0.64f, 0.27f)); // level
            float v = GUI.HorizontalSlider(new Rect(track.x - 11, track.y + track.height * 0.5f - 17, track.width + 22, 34), value, 0f, 1f, slider, sliderThumb);
            GUI.Label(new Rect(cx + 340, y, 100, 50), Mathf.RoundToInt(v * 100f) + "%", body);
            return v;
        }

        void DrawHowToPlay(GameManager gm)
        {
            Fill(new Rect(0, 0, vw, vh), new Color(0.05f, 0.04f, 0.06f, 1f));
            float cx = vw * 0.5f;
            GUI.Label(new Rect(cx - 600, 50, 1200, 70), "HOW TO PLAY", h1);
            string text =
                "GOAL: Survive the 4-minute work day and CLOSE THE STORE during the final minute. At least one crew member must be alive.\n\n" +
                "DAYTIME (1:00): The freight truck drops product pallets at the back door. Attack pallets to break them into boxes. " +
                "Walk into a box to carry it, walk up to a shelf to set it on the edge (or load up to 4 boxes on a cart and push it to a shelf), attack it to open it, stand by the shelf to unload it, " +
                "attack the empty box to flatten it (the cardboard lands on the nearest cart's lower shelf, or the floor). Cardboard you carry within 6 m of a cart goes on its shelf too. Carry the cardboard or push the cart to the baler, and stand there to bale it. Ring up customers at a register.\n\n" +
                "NIGHTTIME (3:00): Events hit the store - mobs, zombies, aliens, the mist, tornadoes, rival grocery crews. " +
                "Kill enemies for XP and loot (weapons, armor, products). Protect customers and the store (10,000 HP).\n\n" +
                "CLOSING (last minute): Mop spills, clean the bathrooms, face products, return carts, check out every customer.\n\n" +
                "KEYBOARD + MOUSE (P1): WASD move | Mouse aim | Left click attack (drops a carried box) | Space dodge | " +
                "E pick up / equip / grab cart | 1-3 use item (hold to throw Vodka: it bursts into flames) | Q switch weapon (at the service desk: Q browse / E buy) | Mouse wheel zoom, Z reset zoom | Esc pause\n" +
                "GAMEPAD (P2-P4): Left stick move | Right stick aim | X or RT attack | A dodge | Y interact | D-pad left/up/right items (hold to throw Vodka) | " +
                "D-pad down browse shop | LB/RB switch weapon | Start pause\n\n" +
                "LAN (up to 4 players on the same network): MULTIPLAYER (LAN) shows your IP address. HOST GAME opens a public or private " +
                "(password) lobby in your huddle; others BROWSE LAN GAMES or JOIN BY IP ADDRESS. The host's PC runs the work day and starts it.";
            GUI.Label(new Rect(cx - 760, 140, 1520, 760), text, body);
            if (GUI.Button(new Rect(cx - 200, vh - 120, 400, 70), "BACK", button)) gm.OpenMainMenu();
        }

        void DrawHuddle(GameManager gm)
        {
            float cx = vw * 0.5f;
            Fill(new Rect(cx - 520, 30, 1040, 330), new Color(0f, 0f, 0f, 0.75f));
            GUI.Label(new Rect(cx - 500, 40, 1000, 60), "TEAM HUDDLE", h1);
            GUI.Label(new Rect(cx - 500, 100, 1000, 34), "Today's sales goal: $" + gm.SalesGoal + "   |   Work day: 4:00", center);
            float y = 145f;
            NetSession ns = NetSession.Instance;
            if (Net.IsClient)
            {
                GUI.Label(new Rect(cx - 500, y, 1000, 34), "LAN game at " + (ns != null ? ns.HostAddress : "?") + "   |   You are P" + (Net.LocalSlots.Count > 0 ? Net.LocalSlots[0] + 1 : 0), center);
                y += 40f;
                GUI.Label(new Rect(cx - 500, y, 1000, 34), "Waiting for the host to start the work day...", center);
                y += 44f;
                for (int i = 0; i < gm.Crew.Count; i++)
                {
                    CrewMember c = gm.Crew[i];
                    if (c == null) continue;
                    Fill(new Rect(cx - 300, y + 6, 22, 22), Art.SlotColors[c.slot % Art.SlotColors.Length]);
                    GUI.Label(new Rect(cx - 270, y, 600, 34), c.DisplayName + (Net.IsLocalSlot(c.slot) ? "  -  you" : "") + "   ($" + c.money + ")", body);
                    y += 30f;
                }
                Label(new Rect(cx - 500, 300, 1000, 30), "Gamepad: press A to play with it (Enter: keyboard + mouse).  Esc: leave the game.", centerSmall, new Color(0.8f, 0.8f, 0.8f));
                if (GUI.Button(new Rect(cx - 220, vh - 130, 440, 80), "LEAVE", button)) gm.OpenMainMenu();
                DrawFeed(gm);
                return;
            }
            for (int i = 0; i < gm.JoinedInputs.Count; i++)
            {
                PlayerInputSource input = gm.JoinedInputs[i];
                Fill(new Rect(cx - 300, y + 6, 22, 22), Art.SlotColors[i % Art.SlotColors.Length]);
                int money = input.remote ? input.remoteMoney : SaveData.LoadMoney(i);
                GUI.Label(new Rect(cx - 270, y, 600, 34), "P" + (i + 1) + "  -  " + input.Description + "   ($" + money + ")", body);
                y += 36f;
            }
            if (Net.IsHost && ns != null)
            {
                Fill(new Rect(cx - 520, 365, 1040, 70), new Color(0f, 0f, 0f, 0.75f));
                Label(new Rect(cx - 500, 368, 1000, 30), "Hosting \"" + ns.LobbyName + "\"  (" + (ns.IsPrivate ? "private, password needed" : "public") + ")", centerSmall, new Color(0.9f, 0.9f, 0.9f));
                Label(new Rect(cx - 500, 398, 1000, 30), NetAddress.Describe(ns.LocalAddresses), centerSmall, new Color(1f, 0.85f, 0.45f));
            }
            Label(new Rect(cx - 500, 300, 1000, 30), "Gamepads: press A to join (up to 4).  Enter / Start: begin the work day.  Esc: back.", centerSmall, new Color(0.8f, 0.8f, 0.8f));
            if (GUI.Button(new Rect(cx - 220, vh - 130, 440, 80), "START WORK DAY", button)) gm.StartWorkDay();
            DrawFeed(gm);
        }

        void DrawPause(GameManager gm)
        {
            Fill(new Rect(0, 0, vw, vh), new Color(0f, 0f, 0f, 0.6f));
            float cx = vw * 0.5f;
            GUI.Label(new Rect(cx - 400, 250, 800, 80), "PAUSED", bigCenter);
            if (GUI.Button(new Rect(cx - 220, 380, 440, 70), "RESUME", button)) gm.SetPaused(false);
            if (GUI.Button(new Rect(cx - 220, 470, 440, 70), "QUIT TO MAIN MENU", button)) gm.OpenMainMenu();
            if (GUI.Button(new Rect(cx - 220, 560, 440, 70), "QUIT GAME", button)) gm.Quit();
        }

        void DrawEnd(GameManager gm)
        {
            bool win = gm.State == GameState.Victory;
            Fill(new Rect(0, 0, vw, vh), win ? new Color(0.02f, 0.08f, 0.02f, 0.75f) : new Color(0.15f, 0f, 0f, 0.75f));
            float cx = vw * 0.5f;
            Label(new Rect(cx - 900, 260, 1800, 90), gm.EndReason, bigCenter, win ? new Color(0.6f, 1f, 0.6f) : new Color(1f, 0.35f, 0.3f));
            GUI.Label(new Rect(cx - 600, 370, 1200, 360), gm.EndDetails, center);
            string next = !win ? "Restarting in " : Net.IsNetworked ? "Back to the team huddle in " : "Returning to the main menu in ";
            GUI.Label(new Rect(cx - 600, 760, 1200, 40), next + Mathf.CeilToInt(gm.StateTimer) + "...", center);
        }

        // ------------------------------------------------------------------ gameplay HUD

        void DrawHud(GameManager gm)
        {
            float cx = vw * 0.5f;

            // Timer (top center)
            Fill(new Rect(cx - 170, 10, 340, 100), new Color(0f, 0f, 0f, 0.65f));
            string phase = gm.Phase == DayPhase.Daytime ? "DAYTIME" : gm.Phase == DayPhase.Nighttime ? "NIGHTTIME" : "CLOSING TIME";
            Color pc = gm.Phase == DayPhase.Daytime ? new Color(1f, 0.85f, 0.5f) : gm.Phase == DayPhase.Nighttime ? new Color(0.5f, 0.6f, 1f) : new Color(1f, 0.35f, 0.3f);
            Label(new Rect(cx - 170, 12, 340, 60), Clock(gm.TimeLeft), bigCenter, Color.white);
            Label(new Rect(cx - 170, 70, 340, 30), phase + (gm.Phase != DayPhase.Closing ? "  (closing in " + Clock(GameConfig.ClosingStart - gm.DayElapsed) + ")" : ""), centerSmall, pc);

            // Sales + store (top left)
            Fill(new Rect(10, 10, 430, 175), new Color(0f, 0f, 0f, 0.65f));
            GUI.Label(new Rect(22, 14, 400, 30), "Sales  $" + gm.CurrentSales + " / $" + gm.SalesGoal, h2);
            Bar(new Rect(22, 50, 405, 14), (float)gm.CurrentSales / gm.SalesGoal, new Color(0.3f, 0.8f, 0.35f), new Color(0.2f, 0.2f, 0.2f));
            GUI.Label(new Rect(22, 68, 400, 26), "Surplus $" + gm.SurplusFunds + "    Store funds $" + gm.StoreFunds, small);
            StoreStructure store = gm.Store;
            if (store != null)
            {
                GUI.Label(new Rect(22, 98, 400, 30), "Grocery Store  " + Mathf.CeilToInt(store.health) + " HP  (damage " + store.DamageState + "/10)", small);
                Bar(new Rect(22, 126, 405, 16), store.health / GameConfig.StoreMaxHealth, Color.Lerp(new Color(0.8f, 0.15f, 0.1f), new Color(0.35f, 0.6f, 0.9f), store.health / GameConfig.StoreMaxHealth), new Color(0.2f, 0.2f, 0.2f));
            }
            if (gm.Director != null && gm.Director.active.Count > 0)
            {
                string ev = "";
                for (int i = 0; i < gm.Director.active.Count; i++) ev += "! " + GameConfig.EventName(gm.Director.active[i]) + "\n";
                Fill(new Rect(10, 190, 430, 24 + 24 * gm.Director.active.Count), new Color(0.25f, 0f, 0f, 0.7f));
                Label(new Rect(22, 194, 420, 24 * gm.Director.active.Count + 10), ev, small, new Color(1f, 0.6f, 0.5f));
            }

            // Closing checklist (top right)
            gm.GetChecklist(checklist);
            float lx = vw - 450;
            Fill(new Rect(lx, 10, 440, 50 + checklist.Count * 30), new Color(0f, 0f, 0f, 0.65f));
            GUI.Label(new Rect(lx + 12, 14, 420, 32), "CLOSE THE STORE", h2);
            for (int i = 0; i < checklist.Count; i++)
            {
                ChecklistItem c = checklist[i];
                Label(new Rect(lx + 14, 50 + i * 30, 420, 28), (c.done ? "[X] " : "[  ] ") + c.label + "  (" + c.detail + ")", small, c.done ? new Color(0.5f, 1f, 0.5f) : new Color(0.95f, 0.9f, 0.85f));
            }

            DrawFeed(gm);
            DrawPlayerCards(gm);
        }

        void DrawFeed(GameManager gm)
        {
            float y = vh - 420f;
            for (int i = 0; i < gm.Feed.Count; i++)
            {
                FeedMessage m = gm.Feed[i];
                float age = Time.unscaledTime - m.time;
                if (age > 8f) continue;
                float a = Mathf.Clamp01(8f - age);
                Label(new Rect(22, y, 900, 28), m.text, small, new Color(1f, 0.92f, 0.75f, a));
                y += 28f;
            }
        }

        void DrawPlayerCards(GameManager gm)
        {
            int n = gm.Crew.Count;
            if (n == 0) return;
            float w = 440f, h = 200f, gap = 12f;
            float total = n * w + (n - 1) * gap;
            float x0 = vw * 0.5f - total * 0.5f;
            float y = vh - h - 10f;
            for (int i = 0; i < n; i++)
            {
                CrewMember c = gm.Crew[i];
                if (c == null) continue;
                Rect r = new Rect(x0 + i * (w + gap), y, w, h);
                Fill(r, new Color(0f, 0f, 0f, 0.7f));
                Fill(new Rect(r.x, r.y, 8, r.height), Art.SlotColors[c.slot % Art.SlotColors.Length]);
                float x = r.x + 18;
                // In a LAN game the shop, error and level-up pop-ups belong to the player at this PC.
                bool mine = Net.IsLocalSlot(c.slot);
                Label(new Rect(x, r.y + 6, 300, 30), c.DisplayName + "   LVL " + c.level + (Net.IsNetworked && mine ? "  (you)" : ""), h2, Color.white);
                Label(new Rect(r.x + w - 140, r.y + 8, 130, 30), "$" + c.money, h2, new Color(1f, 0.85f, 0.35f));
                if (!c.IsAlive)
                {
                    Label(new Rect(x, r.y + 60, w - 30, 40), "DEAD - all gear lost", h2, new Color(1f, 0.3f, 0.3f));
                    continue;
                }
                Health hp = c.health;
                Bar(new Rect(x, r.y + 42, w - 36, 16), hp.current / hp.max, new Color(0.8f, 0.15f, 0.15f), new Color(0.2f, 0.2f, 0.2f));
                if (hp.temp > 0f) Fill(new Rect(x, r.y + 42, (w - 36) * Mathf.Clamp01(hp.temp / hp.max), 6), new Color(0.95f, 0.8f, 0.3f));
                Label(new Rect(x, r.y + 58, 420, 24), "HP " + hp.current.ToString("0.#") + "/" + hp.max + (hp.temp > 0f ? "  +" + hp.temp.ToString("0.#") + " temp" : "") + "   Speed " + c.MoveSpeed.ToString("0.0"), small, Color.white);
                Bar(new Rect(x, r.y + 82, w - 36, 6), (float)c.xp / c.XpToNext, new Color(0.4f, 0.6f, 1f), new Color(0.15f, 0.15f, 0.2f));
                string weapon = c.CurrentWeapon.name + (c.weapons.Count > 1 ? "  (" + (c.weaponIndex + 1) + "/" + c.weapons.Count + ")" : "");
                Label(new Rect(x, r.y + 92, 420, 24), "Weapon: " + weapon, small, new Color(0.95f, 0.8f, 0.5f));
                Label(new Rect(x, r.y + 114, 420, 24), "Armor: " + (c.armor != null ? c.armor.name + " (-" + Mathf.RoundToInt(c.armor.reduction * 100) + "%)" : "none"), small, new Color(0.7f, 0.85f, 1f));
                for (int s = 0; s < 3; s++)
                {
                    Rect slot = new Rect(x + s * 138, r.y + 140, 130, 26);
                    Fill(slot, new Color(0.15f, 0.15f, 0.17f));
                    ProductDef p = c.items[s];
                    if (p != null) Fill(new Rect(slot.x, slot.y, 6, slot.height), p.color);
                    float charge = c.ThrowCharge(s);
                    if (charge > 0f) Fill(new Rect(slot.x + 6, slot.y + slot.height - 4, (slot.width - 6) * charge, 4), new Color(1f, 0.55f, 0.1f));
                    Label(new Rect(slot.x + 8, slot.y + 2, 122, 24), (s + 1) + ": " + (p != null ? p.name : "-"), small, Color.white);
                }
                string status = c.HasBox ? "Carrying a product box" : c.carriedCardboard > 0 ? "Carrying cardboard x" + c.carriedCardboard : c.IsPushingCart ? "Pushing a cart" : "";
                if (c.TaskLabel != null) status = "Working: " + c.TaskLabel;
                Label(new Rect(x, r.y + 170, 420, 24), status, small, new Color(0.6f, 1f, 0.6f));

                PurchaseCounter counter = PurchaseCounter.Instance;
                if (mine && counter != null && counter.InRange(c.transform.position))
                {
                    ProductDef p = GameConfig.AllProducts[Mathf.Clamp(c.shopIndex, 0, GameConfig.AllProducts.Length - 1)];
                    Rect sr = new Rect(r.x, r.y - 62, w, 56);
                    Fill(sr, new Color(0.05f, 0.1f, 0.25f, 0.9f));
                    string keys = c.input != null && c.input.keyboardMouse ? "[Q] next  [E] buy" : "[D-pad down] next  [Y] buy";
                    Label(new Rect(sr.x + 10, sr.y + 2, w - 20, 26), "SERVICE DESK  " + keys, small, new Color(0.7f, 0.85f, 1f));
                    Label(new Rect(sr.x + 10, sr.y + 26, w - 20, 26), p.name + "  $" + p.price + "  - " + p.ShopText, small, Color.white);
                }
                if (mine && Time.time < c.errorUntil)
                {
                    Rect er = new Rect(r.x, r.y - 96, w, 30);
                    Fill(er, new Color(0.5f, 0f, 0f, 0.9f));
                    Label(new Rect(er.x + 10, er.y + 3, w - 20, 26), c.errorText, small, Color.white);
                }
                if (mine && Time.time < c.levelUpUntil)
                {
                    Rect lr = new Rect(vw * 0.5f - 260, 180 + i * 140, 520, 130);
                    Fill(lr, new Color(0.1f, 0.15f, 0.35f, 0.92f));
                    Label(new Rect(lr.x, lr.y + 5, lr.width, lr.height - 10), "LEVEL UP!\n" + c.levelUpText, center, new Color(1f, 0.95f, 0.6f));
                }
            }
        }

        // ------------------------------------------------------------------ world-space overlays

        void DrawWorldOverlays(GameManager gm)
        {
            Vector2 g;
            // Tasks: label + progress bar
            for (int i = 0; i < TaskZone.All.Count; i++)
            {
                TaskZone t = TaskZone.All[i];
                if (t == null) continue;
                bool available = t.ShownAvailable;
                bool isStation = t is ProductContainer || t is Baler || t is CheckoutLane;
                if (!available && !isStation) continue;
                if (!WorldToGui(t.Anchor + Vector3.up * 2.2f, out g)) continue;
                Color col = available ? new Color(1f, 0.9f, 0.4f) : new Color(0.7f, 0.7f, 0.7f, 0.8f);
                Label(new Rect(g.x - 160, g.y - 26, 320, 24), t.ShownLabel, centerSmall, col);
                if (available && t.progress > 0f) Bar(new Rect(g.x - 50, g.y, 100, 10), t.Progress01, new Color(0.3f, 0.9f, 0.4f), new Color(0f, 0f, 0f, 0.7f));
            }

            // Pallets
            for (int i = 0; i < ProductPallet.Pallets.Count; i++)
            {
                ProductPallet p = ProductPallet.Pallets[i];
                if (p != null && WorldToGui(p.transform.position + Vector3.up * 1.6f, out g))
                    Label(new Rect(g.x - 120, g.y - 12, 240, 24), "Pallet - attack! (" + p.hitsRemaining + ")", centerSmall, new Color(1f, 0.8f, 0.5f));
            }

            // Staged boxes that need attacking
            for (int i = 0; i < ProductBox.Boxes.Count; i++)
            {
                ProductBox b = ProductBox.Boxes[i];
                if (b == null) continue;
                string s = b.state == BoxState.StagedSealed ? "Attack to open" : b.state == BoxState.StagedEmpty ? "Attack to flatten" : "";
                if (s.Length > 0 && WorldToGui(b.transform.position + Vector3.up * 1.0f, out g))
                    Label(new Rect(g.x - 100, g.y - 12, 200, 24), s, centerSmall, new Color(1f, 0.75f, 0.4f));
            }

            // Loot
            for (int i = 0; i < LootDrop.All.Count; i++)
            {
                LootDrop l = LootDrop.All[i];
                if (l != null && WorldToGui(l.transform.position + Vector3.up * 1.2f, out g))
                    Label(new Rect(g.x - 120, g.y - 12, 240, 24), l.DisplayName + " [E]", centerSmall, new Color(0.9f, 0.85f, 0.3f));
            }

            // Carts
            for (int i = 0; i < ShoppingCart.All.Count; i++)
            {
                ShoppingCart c = ShoppingCart.All[i];
                if (c == null || c.parked || !WorldToGui(c.transform.position + Vector3.up * 1.4f, out g)) continue;
                string boxes = c.LoadCount > 0 ? "  " + c.LoadCount + "/" + ShoppingCart.Capacity + " boxes" : "";
                if (c.CardboardCount > 0) boxes += "  " + c.CardboardCount + " cardboard";
                if (c.pusher == null) Label(new Rect(g.x - 140, g.y - 12, 280, 24), "Stray cart [E]" + boxes, centerSmall, new Color(0.8f, 0.8f, 0.9f));
                else if (boxes.Length > 0) Label(new Rect(g.x - 160, g.y - 12, 320, 24), "Cart" + boxes + (c.LoadCount > 0 ? " - push to a shelf" : " - push to the baler"), centerSmall, new Color(1f, 0.75f, 0.4f));
            }
            for (int i = 0; i < ShoppingCart.Corrals.Count; i++)
                if (WorldToGui(ShoppingCart.Corrals[i] + Vector3.up * 1.5f, out g))
                    Label(new Rect(g.x - 100, g.y - 12, 200, 24), "Cart Corral", centerSmall, new Color(1f, 0.6f, 0.3f));
            if (PurchaseCounter.Instance != null && WorldToGui(PurchaseCounter.Instance.transform.position + Vector3.up * 2f, out g))
                Label(new Rect(g.x - 100, g.y - 12, 200, 24), "Service Desk (shop)", centerSmall, new Color(0.6f, 0.8f, 1f));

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
                Rect tag = new Rect(g.x - 140, g.y - 22, 280, 22);
                Label(new Rect(tag.x + 1.5f, tag.y + 1.5f, tag.width, tag.height), c.TagName, centerSmall, new Color(0f, 0f, 0f, 0.85f));
                Label(tag, c.TagName, centerSmall, c.IsAlive ? Color.white : Color.gray);
                if (c.IsAlive) Bar(new Rect(g.x - 30, g.y, 60, 7), c.health.current / c.health.max, sc, new Color(0f, 0f, 0f, 0.7f));
            }

            // Crew stamina bars at their feet, the health bar's size: shown while stamina is used or recovering,
            // fading out over a second once full.
            for (int i = 0; i < gm.Crew.Count; i++)
            {
                CrewMember c = gm.Crew[i];
                if (c == null || !c.IsAlive) continue;
                float alpha = c.stamina.Alpha(Time.time);
                if (alpha <= 0.001f || !WorldToGui(c.transform.position, out g)) continue;
                Bar(new Rect(g.x - 30, g.y + StaminaBarGap, 60, 7), c.stamina.Fraction,
                    new Color(1f, 0.82f, 0.2f, alpha), new Color(0f, 0f, 0f, 0.7f * alpha));
            }

            // Enemy health bars when damaged
            for (int i = 0; i < Enemy.All.Count; i++)
            {
                Enemy e = Enemy.All[i];
                if (e == null || !e.IsAlive) continue;
                Health h = e.GetComponent<Health>();
                if (h == null || h.current >= h.max) continue;
                if (WorldToGui(e.transform.position + Vector3.up * 2.4f, out g))
                    Bar(new Rect(g.x - 25, g.y, 50, 6), h.current / h.max, new Color(0.9f, 0.2f, 0.2f), new Color(0f, 0f, 0f, 0.7f));
            }
        }
    }
}
