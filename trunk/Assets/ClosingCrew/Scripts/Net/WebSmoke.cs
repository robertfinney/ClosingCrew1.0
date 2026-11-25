using System;
using System.Collections.Generic;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// Online smoke test for the WebGL build, driven by the page URL (a browser has no command line). Does nothing
    /// without its parameters:
    ///   ?ccHost=1            host an online lobby (ccLobby=name sets its name); starts the work day once 2 players are in
    ///   ?ccJoin=CODE         join an online lobby by its join code
    /// Logs one "[WebSmoke]" line a second to the browser console (session state, join code, players, game state, the
    /// last error), so a headless browser's console log shows how hosting and joining went.
    /// </summary>
    public class WebSmoke : MonoBehaviour
    {
        bool host;
        string joinCode, lobby = "Web Smoke";
        bool started, dayStarted;
        float nextLog;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            Dictionary<string, string> q = Query(Application.absoluteURL);
            if (!q.ContainsKey("ccHost") && !q.ContainsKey("ccJoin")) return;
            Application.runInBackground = true;
            GameObject go = new GameObject("WebSmoke");
            DontDestroyOnLoad(go);
            WebSmoke s = go.AddComponent<WebSmoke>();
            s.host = q.ContainsKey("ccHost");
            q.TryGetValue("ccJoin", out s.joinCode);
            string name;
            if (q.TryGetValue("ccLobby", out name) && !string.IsNullOrEmpty(name)) s.lobby = name;
            Debug.Log("[WebSmoke] " + (s.host ? "hosting \"" + s.lobby + "\"" : "joining " + s.joinCode));
        }

        /// <summary>The query parameters of a URL ("?a=1&amp;b=two"), unescaped.</summary>
        public static Dictionary<string, string> Query(string url)
        {
            Dictionary<string, string> d = new Dictionary<string, string>();
            if (string.IsNullOrEmpty(url)) return d;
            int q = url.IndexOf('?');
            if (q < 0) return d;
            string rest = url.Substring(q + 1);
            int hash = rest.IndexOf('#');
            if (hash >= 0) rest = rest.Substring(0, hash);
            foreach (string part in rest.Split('&'))
            {
                if (part.Length == 0) continue;
                int eq = part.IndexOf('=');
                string k = Uri.UnescapeDataString(eq < 0 ? part : part.Substring(0, eq));
                string v = eq < 0 ? "" : Uri.UnescapeDataString(part.Substring(eq + 1).Replace('+', ' '));
                d[k] = v;
            }
            return d;
        }

        void Update()
        {
            GameManager gm = GameManager.Instance;
            NetSession ns = NetSession.Get();
            if (gm == null || ns == null) return;
            if (!started && Time.unscaledTime > 2f)
            {
                started = true;
                if (host) ns.HostOnline(lobby, false, "");
                else ns.JoinOnline(joinCode, "");
            }
            if (host && !dayStarted && gm.State == GameState.Huddle && gm.JoinedInputs.Count >= 2)
            {
                dayStarted = true;
                Debug.Log("[WebSmoke] 2 players in the huddle: starting the work day");
                gm.BeginWorkDay();
            }
            if (Time.unscaledTime < nextLog) return;
            nextLog = Time.unscaledTime + 1f;
            Debug.Log("[WebSmoke] t=" + Mathf.RoundToInt(Time.unscaledTime) + " session=" + ns.State + " online=" + ns.IsOnline +
                " code=" + (ns.JoinCode ?? "-") + " mode=" + Net.Mode + " game=" + gm.State + " players=" + gm.JoinedInputs.Count +
                " crew=" + gm.Crew.Count + " day=" + Mathf.RoundToInt(gm.DayElapsed) + (string.IsNullOrEmpty(ns.LastError) ? "" : " error=" + ns.LastError));
        }
    }
}
