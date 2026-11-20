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
    /// </summary>
    public class NetSmoke : MonoBehaviour
    {
        bool host;
        string joinAddress, password = "", lobby = "Smoke Test", logPath;
        float seconds = 30f;
        int startAfter;
        StringBuilder log = new StringBuilder();
        int maxPlayersSeen;
        bool sawClientHuddle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            string[] args = Environment.GetCommandLineArgs();
            bool any = false;
            for (int i = 0; i < args.Length; i++) if (args[i] == "-ccHost" || args[i] == "-ccJoin") any = true;
            if (!any) return;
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
                }
            }
        }

        IEnumerator Start()
        {
            while (GameManager.Instance == null) yield return null;
            yield return null;
            yield return null;
            GameManager gm = GameManager.Instance;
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
                yield return new WaitForSecondsRealtime(0.5f);
            }
            Sample(gm, ns);
            bool ok = host ? maxPlayersSeen >= 2 : sawClientHuddle;
            log.Append("{\"summary\":true,\"role\":\"").Append(host ? "host" : "client").Append("\",\"ok\":").Append(ok ? "true" : "false")
               .Append(",\"maxPlayers\":").Append(maxPlayersSeen).Append(",\"lastError\":\"").Append(Esc(ns.LastError)).Append("\"}\n");
            Flush();
            Application.Quit(ok ? 0 : 1);
        }

        void Sample(GameManager gm, NetSession ns)
        {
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
               .Append("\",\"lastError\":\"").Append(Esc(ns.LastError)).Append("\"}\n");
            Flush();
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
