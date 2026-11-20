using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// LAN smoke test driven from the command line, for checking two real game processes (GDD API plan: "Verify two
    /// clients first. One hosts lobby, other joins the match lobby as client."). Does nothing without its arguments.
    ///   -ccHost                       host a lobby (-ccLobby name, -ccPassword pw makes it private)
    ///   -ccJoin 127.0.0.1             join a lobby (-ccPassword pw for a private one)
    ///   -ccSmoke 30                   seconds to run before quitting
    ///   -ccLog path.jsonl             one JSON line per half second, then a summary line
    ///   -ccStartAfter 2               host: start the work day once this many players are in the huddle
    /// Once the work day starts a client plays a scripted input: walk right for 3 s, then hold attack. Both sides
    /// log where every crew member is, so the two logs show the client's input moving P2 on the host and the client.
    /// </summary>
    public class NetSmoke : MonoBehaviour
    {
        bool host;
        string joinAddress, password = "", lobby = "Smoke Test", logPath;
        float seconds = 30f;
        int startAfter;
        string eventName;   // host: -ccEvent ZombieOutbreak triggers that night event 2 s into the day
        bool eventFired;
        string shotPath;    // -ccShot file.png: a screenshot just before quitting (needs a window, not -nographics)
        float leaveAt;      // -ccLeaveAt 3: this many seconds into the day, do what the pause menu's QUIT TO MAIN MENU does
        string crewName;    // -ccName "Dana Ruiz": name this PC's first player for this run only (nothing is saved)
        string editorShot;  // -ccEditorShot / -ccMenuShot / -ccOptionsShot file.png: open that screen, screenshot it, quit
        GameState shotScreen = GameState.CharacterCreator;
        HairStyle hair;     // -ccHair Afro: this PC's first player wears that hairstyle for this run (nothing is saved)
        bool hairSet, hairApplied;
        bool left;
        StringBuilder log = new StringBuilder();
        int maxPlayersSeen;
        bool sawClientHuddle, sawPlaying;
        PlayerInputSource scripted;
        float playingSince = -1f;
        bool p2Seen;
        Vector3 p2Start;
        float p2Moved;
        readonly byte[] counters = new byte[InputFrame.Presses];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            string[] args = Environment.GetCommandLineArgs();
            bool any = false;
            for (int i = 0; i < args.Length; i++) if (args[i] == "-ccHost" || args[i] == "-ccJoin" || args[i] == "-ccEditorShot" || args[i] == "-ccMenuShot" || args[i] == "-ccOptionsShot" || args[i] == "-ccRosterShot") any = true;
            if (!any) return;
            Application.targetFrameRate = 60; // a headless player otherwise runs thousands of frames a second
            Application.runInBackground = true; // two windowed copies on one PC: the unfocused one must keep running
            GameObject go = new GameObject("NetSmoke");
            DontDestroyOnLoad(go);
            go.AddComponent<NetSmoke>().Parse(args);
        }

        void Parse(string[] a)
        {
            for (int i = 0; i < a.Length; i++)
            {
                string next = i + 1 < a.Length ? a[i + 1] : "";
                switch (a[i])
                {
                    case "-ccHost": host = true; break;
                    case "-ccJoin": joinAddress = next; break;
                    case "-ccPassword": password = next; break;
                    case "-ccLobby": lobby = next; break;
                    case "-ccLog": logPath = next; break;
                    case "-ccSmoke": float.TryParse(next, NumberStyles.Float, CultureInfo.InvariantCulture, out seconds); break;
                    case "-ccStartAfter": int.TryParse(next, out startAfter); break;
                    case "-ccEvent": eventName = next; break;
                    case "-ccShot": shotPath = next; break;
                    case "-ccName": crewName = next; break;
                    case "-ccEditorShot": editorShot = next; shotScreen = GameState.CharacterCreator; break;
                    case "-ccMenuShot": editorShot = next; shotScreen = GameState.MainMenu; break;
                    case "-ccOptionsShot": editorShot = next; shotScreen = GameState.Options; break;
                    case "-ccRosterShot": editorShot = next; shotScreen = GameState.Roster; break;
                    case "-ccHair": System.Enum.TryParse(next, true, out hair); hairSet = true; break;
                    case "-ccLeaveAt": float.TryParse(next, NumberStyles.Float, CultureInfo.InvariantCulture, out leaveAt); break;
                }
            }
        }

        IEnumerator Start()
        {
            while (GameManager.Instance == null) yield return null;
            yield return null;
            yield return null;
            GameManager gm = GameManager.Instance;
            if (!string.IsNullOrEmpty(editorShot))
            {
                if (shotScreen == GameState.CharacterCreator) gm.OpenCharacterCreator();
                else if (shotScreen == GameState.Options) gm.OpenOptions();
                else if (shotScreen == GameState.Roster) gm.OpenRoster(false);
                yield return new WaitForSecondsRealtime(1.5f);
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(editorShot);
                yield return new WaitForSecondsRealtime(1f);
                bool shown = shotScreen != GameState.CharacterCreator || (gm.MenuEditor != null && gm.MenuEditor.gameObject.activeInHierarchy);
                Application.Quit(shown && gm.State == shotScreen ? 0 : 1);
                yield break;
            }
            gm.OpenMultiplayer();
            NetSession ns = NetSession.Instance;
            if (host) ns.Host(lobby, !string.IsNullOrEmpty(password), password);
            else
            {
                yield return new WaitForSecondsRealtime(3f); // give the host time to open its port
                ns.Join(joinAddress, GameConfig.NetGamePort, password);
            }

            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end)
            {
                Sample(gm, ns);
                if (host && startAfter > 0 && gm.State == GameState.Huddle && gm.JoinedInputs.Count >= startAfter) gm.StartWorkDay();
                float next = Time.realtimeSinceStartup + 0.5f;
                while (Time.realtimeSinceStartup < next) { Drive(gm); yield return null; }
            }
            Sample(gm, ns);
            bool ok = host ? maxPlayersSeen >= 2 : sawClientHuddle;
            if (sawPlaying) ok &= p2Moved > 3f; // once the day runs, P2 (the client's player) must have walked
            log.Append("{\"summary\":true,\"role\":\"").Append(host ? "host" : "client").Append("\",\"ok\":").Append(ok ? "true" : "false")
               .Append(",\"maxPlayers\":").Append(maxPlayersSeen)
               .Append(",\"playing\":").Append(sawPlaying ? "true" : "false")
               .Append(",\"p2Moved\":").Append(p2Moved.ToString("0.0", CultureInfo.InvariantCulture)).Append(",\"lastError\":\"").Append(Esc(ns.LastError)).Append("\"}\n");
            Flush();
            if (!string.IsNullOrEmpty(shotPath))
            {
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(shotPath);
                yield return new WaitForSecondsRealtime(1f);
            }
            Application.Quit(ok ? 0 : 1);
        }

        void Sample(GameManager gm, NetSession ns)
        {
            if (!string.IsNullOrEmpty(crewName) && Net.LocalSlots.Count > 0)
            {
                CrewMember mine = gm.CrewInSlot(Net.LocalSlots[0]);
                if (mine != null) mine.CharacterName = crewName;
            }
            if (hairSet && !hairApplied && Net.LocalSlots.Count > 0)
            {
                CrewMember mine = gm.CrewInSlot(Net.LocalSlots[0]);
                if (mine != null && mine.Body != null && mine.Body.rig != null)
                {
                    CharacterAppearance look = mine.Body.rig.appearance.Clone();
                    look.hairStyle = hair;
                    mine.Body.rig.ApplyAppearance(look);
                    hairApplied = true;
                }
            }
            maxPlayersSeen = Mathf.Max(maxPlayersSeen, gm.JoinedInputs.Count);
            if (Net.IsClient && gm.State == GameState.Huddle && gm.WorldSeed != 0) sawClientHuddle = true;
            Vector3 shelf = ProductContainer.Containers.Count > 0 ? ProductContainer.Containers[0].transform.position : Vector3.zero;
            log.Append("{\"t\":").Append(Time.realtimeSinceStartup.ToString("0.0", CultureInfo.InvariantCulture))
               .Append(",\"role\":\"").Append(host ? "host" : "client")
               .Append("\",\"mode\":\"").Append(Net.Mode)
               .Append("\",\"state\":\"").Append(gm.State)
               .Append("\",\"session\":\"").Append(ns.State)
               .Append("\",\"players\":").Append(gm.JoinedInputs.Count)
               .Append(",\"crew\":").Append(gm.Crew.Count)
               .Append(",\"localSlots\":\"").Append(string.Join(",", Net.LocalSlots))
               .Append("\",\"map\":").Append(gm.WorldMapIndex)
               .Append(",\"seed\":").Append(gm.WorldSeed)
               .Append(",\"shelves\":").Append(ProductContainer.Containers.Count)
               .Append(",\"shelf0\":\"").Append(shelf.ToString("F2"))
               .Append("\",\"positions\":\"").Append(CrewPositions(gm))
               .Append("\",\"objects\":\"enemies ").Append(Enemy.All.Count).Append(" customers ").Append(Customer.All.Count)
               .Append(" pallets ").Append(ProductPallet.Pallets.Count).Append(" boxes ").Append(ProductBox.Boxes.Count)
               .Append(" carts ").Append(ShoppingCart.All.Count).Append(" truck ").Append(Truck.All.Count)
               .Append(" events ").Append(gm.Director != null ? gm.Director.active.Count : 0)
               .Append(" storeHP ").Append(gm.Store != null ? Mathf.RoundToInt(gm.Store.health) : 0)
               .Append("\",\"feed\":\"").Append(Esc(gm.Feed.Count > 0 ? gm.Feed[gm.Feed.Count - 1].text : ""))
               .Append("\",\"screen\":\"").Append(Screen.fullScreenMode).Append(' ').Append(Screen.width).Append('x').Append(Screen.height)
               .Append(" display ").Append(Display.main.systemWidth).Append('x').Append(Display.main.systemHeight)
               .Append("\",\"artShader\":\"").Append(Art.Mat(Color.gray).shader.name).Append(Art.Mat(Color.gray).shader.isSupported ? "" : " (unsupported)")
               .Append("\",\"lastError\":\"").Append(Esc(ns.LastError)).Append("\"}\n");
            Flush();
        }

        /// <summary>Client: the scripted player. Host and client: how far P2 has walked since the day started.</summary>
        void Drive(GameManager gm)
        {
            if (gm.State != GameState.Playing) return;
            if (leaveAt > 0f && !left && playingSince >= 0f && Time.realtimeSinceStartup - playingSince > leaveAt)
            {
                left = true;
                gm.SetPaused(true);  // the pause menu is open...
                gm.OpenMainMenu();   // ...and QUIT TO MAIN MENU is clicked
                return;
            }
            if (playingSince < 0f) playingSince = Time.realtimeSinceStartup;
            sawPlaying = true;
            CrewMember p2 = gm.CrewInSlot(1);
            if (p2 != null)
            {
                // Path length walked (shelves may block some directions, so not the straight-line distance).
                if (p2Seen) p2Moved += Art.FlatDistance(p2Start, p2.transform.position);
                p2Seen = true;
                p2Start = p2.transform.position;
            }
            if (host && !eventFired && !string.IsNullOrEmpty(eventName) && Time.realtimeSinceStartup - playingSince > 2f && gm.Director != null)
            {
                eventFired = true;
                NightEvent e;
                if (System.Enum.TryParse(eventName, out e)) gm.Director.Trigger(e);
            }
            if (host || !Net.IsClient || gm.JoinedInputs.Count == 0) return;
            if (scripted == null)
            {
                scripted = PlayerInputSource.Remote("smoke", 0);
                gm.JoinedInputs[0] = scripted;
            }
            // Walk right, up, left, down for 0.75 s each, then hold attack for a second.
            float t = Time.realtimeSinceStartup - playingSince;
            Vector2[] ways = { new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(-1f, 0f), new Vector2(0f, -1f) };
            bool walking = t < 3f;
            Vector2 move = walking ? ways[Mathf.Clamp((int)(t / 0.75f), 0, 3)] : Vector2.zero;
            scripted.ApplyRemote(new InputFrame { move = move, attackHeld = !walking && t < 4f, counters = counters });
        }

        static string CrewPositions(GameManager gm)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < gm.Crew.Count; i++)
            {
                CrewMember c = gm.Crew[i];
                if (c == null) continue;
                Vector3 p = c.transform.position;
                sb.Append('P').Append(c.slot + 1).Append(' ').Append(p.x.ToString("0.0", CultureInfo.InvariantCulture)).Append(',')
                  .Append(p.z.ToString("0.0", CultureInfo.InvariantCulture)).Append(c.IsSwinging ? " swing" : "").Append(c.IsAlive ? "" : " down").Append("; ");
            }
            return sb.ToString();
        }

        void Flush()
        {
            if (string.IsNullOrEmpty(logPath)) { Debug.Log("[NetSmoke] " + log); log.Length = 0; return; }
            try { File.AppendAllText(logPath, log.ToString()); } catch (Exception e) { Debug.LogWarning("[NetSmoke] " + e.Message); }
            log.Length = 0;
        }

        static string Esc(string s) { return string.IsNullOrEmpty(s) ? "" : s.Replace("\\", "\\\\").Replace("\"", "\\\""); }
    }
}
