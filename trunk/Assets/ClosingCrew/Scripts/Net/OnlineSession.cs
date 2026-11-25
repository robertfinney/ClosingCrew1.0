using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// Online play on Unity Gaming Services: anonymous sign-in before hosting, joining or browsing.
    /// Each run of the game signs in under its own profile, so two copies on one PC (or two browser tabs) are two
    /// different players and can join each other.
    /// </summary>
    public static class OnlineServices
    {
        static Task<string> signIn;

        /// <summary>The Authentication profile this run signed in under.</summary>
        public static string Profile { get; private set; }

        /// <summary>Signs in once; the task's result is null when signed in, else why it failed (shown to the player).</summary>
        public static Task<string> EnsureSignedIn()
        {
            if (signIn == null || (signIn.IsCompleted && signIn.Result != null)) signIn = SignIn(); // retry after a failure
            return signIn;
        }

        static async Task<string> SignIn()
        {
            try
            {
                if (UnityServices.State != ServicesInitializationState.Initialized)
                {
                    Profile = "cc" + Guid.NewGuid().ToString("N").Substring(0, 12);
                    await UnityServices.InitializeAsync(new InitializationOptions().SetProfile(Profile));
                }
                if (!AuthenticationService.Instance.IsSignedIn) await AuthenticationService.Instance.SignInAnonymouslyAsync();
                return null;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Online] sign-in failed: " + e);
                return "Couldn't sign in to online play: " + Short(e);
            }
        }

        /// <summary>The first line of an exception's message, short enough for the multiplayer screen.</summary>
        public static string Short(Exception e)
        {
            string m = e == null ? "" : e.Message ?? "";
            int nl = m.IndexOf('\n');
            if (nl >= 0) m = m.Substring(0, nl);
            m = m.Trim();
            if (m.Length > 140) m = m.Substring(0, 137) + "...";
            return m.Length > 0 ? m : "unknown error";
        }

        public static void ResetStatics() { signIn = null; }
    }

    /// <summary>
    /// How an online lobby is described in its session's public properties, so the browse list can show the same
    /// columns a LAN beacon does (name, players, private, open, version).
    /// </summary>
    public static class OnlineLobby
    {
        public const string KeyVersion = "ver", KeyPassword = "pw", KeyOpen = "open", KeyPlayers = "players";

        /// <summary>The host's public session properties for a lobby.</summary>
        public static Dictionary<string, SessionProperty> Properties(LobbyBeacon b)
        {
            return new Dictionary<string, SessionProperty>
            {
                { KeyVersion, new SessionProperty(b.version.ToString()) },
                { KeyPassword, new SessionProperty(b.isPrivate ? "1" : "0") },
                { KeyOpen, new SessionProperty(b.open ? "1" : "0") },
                { KeyPlayers, new SessionProperty(b.players.ToString()) },
            };
        }

        /// <summary>A browse-list row for an online session (its address is the session id).</summary>
        public static LanLobby FromSession(string id, string name, int maxPlayers, int availableSlots, IReadOnlyDictionary<string, SessionProperty> props)
        {
            LobbyBeacon b = new LobbyBeacon
            {
                name = name ?? "",
                maxPlayers = maxPlayers,
                port = 0,
                version = Int(props, KeyVersion, -1),
                isPrivate = Str(props, KeyPassword) == "1",
                open = Str(props, KeyOpen) != "0",
                players = Int(props, KeyPlayers, maxPlayers - availableSlots),
            };
            return new LanLobby { address = id, beacon = b, lastSeen = Time.unscaledTime, online = true };
        }

        static string Str(IReadOnlyDictionary<string, SessionProperty> props, string key)
        {
            SessionProperty p;
            return props != null && props.TryGetValue(key, out p) && p != null ? p.Value : null;
        }

        static int Int(IReadOnlyDictionary<string, SessionProperty> props, string key, int fallback)
        {
            int v;
            return int.TryParse(Str(props, key), out v) ? v : fallback;
        }
    }

    /// <summary>The BROWSE ONLINE GAMES list: asks the Lobby service for open sessions every few seconds.</summary>
    public class OnlineBrowser : IDisposable
    {
        public readonly List<LanLobby> Lobbies = new List<LanLobby>();
        public string Error { get; private set; }
        /// <summary>True until the first answer comes back.</summary>
        public bool Searching { get; private set; }

        float nextQuery;
        bool busy, disposed;

        public OnlineBrowser() { Searching = true; }

        public void Poll()
        {
            if (disposed || busy || Time.unscaledTime < nextQuery) return;
            nextQuery = Time.unscaledTime + GameConfig.NetOnlineBrowseInterval;
            Query();
        }

        async void Query()
        {
            busy = true;
            try
            {
                string err = await OnlineServices.EnsureSignedIn();
                if (disposed) return;
                if (err != null) { Error = err; return; }
                QuerySessionsResults r = await MultiplayerService.Instance.QuerySessionsAsync(new QuerySessionsOptions { Count = 20 });
                if (disposed) return;
                Lobbies.Clear();
                if (r != null && r.Sessions != null)
                    foreach (ISessionInfo s in r.Sessions)
                        if (s != null) Lobbies.Add(OnlineLobby.FromSession(s.Id, s.Name, s.MaxPlayers, s.AvailableSlots, s.Properties));
                Error = null;
            }
            catch (Exception e)
            {
                if (!disposed) Error = "Couldn't list online games: " + OnlineServices.Short(e);
            }
            finally
            {
                busy = false;
                Searching = false;
            }
        }

        public void Dispose() { disposed = true; }
    }

    /// <summary>
    /// Hands the Relay connection the Sessions SDK sets up to the game's own NetworkManager (<see cref="NetSession"/>),
    /// which then starts as host or client exactly as on LAN: the same approval, callbacks and messages.
    /// </summary>
    sealed class SessionNetworkHandler : INetworkHandler
    {
        readonly NetSession owner;
        readonly int ticket;

        public SessionNetworkHandler(NetSession owner, int ticket)
        {
            this.owner = owner;
            this.ticket = ticket;
        }

        public Task StartAsync(NetworkConfiguration configuration) { return StartAsync(configuration, CancellationToken.None); }

        public Task StartAsync(NetworkConfiguration configuration, CancellationToken cancellationToken)
        {
            owner.StartSessionTransport(configuration, ticket);
            return Task.CompletedTask;
        }

        public Task StopAsync()
        {
            if (owner != null) owner.OnSessionNetworkStopped(ticket);
            return Task.CompletedTask;
        }
    }
}
