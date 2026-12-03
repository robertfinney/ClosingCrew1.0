using System;
using System.Collections.Generic;
using System.IO;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Multiplayer;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// One multiplayer session on Unity Netcode for GameObjects (GDD Technical Strategy: client-hosted listen server),
    /// either on the LAN (direct UDP, discovery by broadcast) or ONLINE (Unity Relay over secure WebSockets, lobbies
    /// from the Sessions service; works in the WebGL build too). Both start the same NetworkManager the same way, so
    /// approval, callbacks and messages are shared.
    /// NGO carries the connection, the approval (password, room, version) and our messages; the game itself is
    /// replicated by Closing Crew's own messages because the whole world is built at runtime.
    /// Lives on the GameManager object; the NetworkManager gets its own object, created here and destroyed on Stop.
    /// </summary>
    public class NetSession : MonoBehaviour
    {
        public enum Status { Idle, Hosting, Connecting, Connected }

        public class RemotePlayer
        {
            public ulong clientId;
            public PlayerInputSource input;
            public JoinRequest request;
            public int Slot { get { GameManager gm = GameManager.Instance; return gm != null ? gm.JoinedInputs.IndexOf(input) : -1; } }
        }

        public static NetSession Instance { get; private set; }

        public Status State { get; private set; }
        /// <summary>Why the last host / join attempt or session ended; shown on the multiplayer screen.</summary>
        public string LastError { get; set; }
        public string LobbyName { get; private set; }
        public bool IsPrivate { get; private set; }
        public string HostAddress { get; private set; }
        public List<string> LocalAddresses { get; private set; }
        public LanDiscovery Browser { get; private set; }
        public OnlineBrowser OnlineBrowser { get; private set; }
        public readonly List<RemotePlayer> Remotes = new List<RemotePlayer>();

        /// <summary>This session runs over Unity Relay (ONLINE), not the LAN.</summary>
        public bool IsOnline { get; private set; }
        /// <summary>An online host's join code (players type it into JOIN BY CODE).</summary>
        public string JoinCode { get; private set; }
        /// <summary>What an online host / join is waiting on ("Starting an online game..."), or null.</summary>
        public string ProgressText { get; private set; }

        /// <summary>Tests: pretend this is the browser build (no LAN).</summary>
        public static bool ForceNoLan;

        /// <summary>LAN play needs UDP sockets, which a browser doesn't have: the WebGL build is online-only.</summary>
        public static bool LanAvailable
        {
            get
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                return false;
#else
                return !ForceNoLan;
#endif
            }
        }

        ISession onlineSession;
        int attempt;          // bumped by Stop: an online host / join that finishes after it is dropped
        float nextPropertySave;
        string savedProperties;

        string passwordHash = "";
        LanDiscovery announcer;
        GameObject managerObject;
        NetworkManager nm;
        UnityTransport transport;
        readonly Dictionary<ulong, JoinRequest> approved = new Dictionary<ulong, JoinRequest>();

        public static NetSession Get()
        {
            if (Instance == null && GameManager.Instance != null)
                Instance = GameManager.Instance.gameObject.AddComponent<NetSession>();
            return Instance;
        }

        public static void ResetStatics() { Instance = null; ForceNoLan = false; OnlineServices.ResetStatics(); }

        void Awake() { LocalAddresses = new List<string>(); }

        void OnDestroy()
        {
            Stop();
            if (Instance == this) Instance = null;
        }

        public static string DefaultLobbyName()
        {
            string m = PlayerName();
            return NetProtocol.Clip(string.IsNullOrEmpty(m) ? "Closing Crew" : m + "'s store", GameConfig.NetMaxNameLength);
        }

        /// <summary>
        /// How this player is named to others: the PC's name on Windows (as LAN always did); in the browser, which only
        /// reports "emscripten", the selected roster character's name.
        /// </summary>
        static string PlayerName()
        {
            if (Application.platform == RuntimePlatform.WebGLPlayer)
            {
                CharacterAppearance c = CharacterRoster.Selected;
                return c != null ? (c.characterName ?? "").Trim() : "";
            }
            try { return Environment.MachineName; } catch (Exception) { return ""; }
        }

        /// <summary>Called when the multiplayer screen opens: re-reads this PC's IP addresses.</summary>
        public void RefreshAddresses() { LocalAddresses = NetAddress.LocalIPv4(); }

        // ------------------------------------------------------------------ browse

        public void StartBrowsing()
        {
            StopBrowsing();
            Browser = LanDiscovery.Listen();
        }

        public void StartBrowsingOnline()
        {
            StopBrowsing();
            OnlineBrowser = new OnlineBrowser();
        }

        public void StopBrowsing()
        {
            if (Browser != null) Browser.Dispose();
            Browser = null;
            if (OnlineBrowser != null) OnlineBrowser.Dispose();
            OnlineBrowser = null;
        }

        /// <summary>JOIN on a browse-list row: a LAN lobby by its IP, an online one by its session id.</summary>
        public void JoinLobby(LanLobby lobby, string password)
        {
            if (lobby == null) return;
            if (lobby.online) JoinOnlineSession(lobby.address, password);
            else Join(lobby.address, lobby.beacon.port, password);
        }

        // ------------------------------------------------------------------ host

        /// <summary>Hosts a lobby on this PC and opens the team huddle. False (and LastError) on failure.</summary>
        public bool Host(string lobbyName, bool isPrivate, string password)
        {
            Stop();
            LastError = null;
            if (isPrivate && string.IsNullOrEmpty(password)) { LastError = "A private lobby needs a password."; return false; }
            SetLobby(lobbyName, isPrivate, password);

            CreateManager();
            transport.SetConnectionData("127.0.0.1", GameConfig.NetGamePort, "0.0.0.0");
            HookHostCallbacks();
            bool ok;
            try { ok = nm.StartHost(); }
            catch (Exception e) { ok = false; LastError = e.Message; }
            if (!ok)
            {
                string why = LastError;
                Stop();
                LastError = "Couldn't host on port " + GameConfig.NetGamePort + (string.IsNullOrEmpty(why) ? " (is another game hosting on this PC?)" : ": " + why);
                return false;
            }
            nm.CustomMessagingManager.RegisterNamedMessageHandler(NetProtocol.MessageName, OnMessage);
            StartedHosting();
            return true;
        }

        void SetLobby(string lobbyName, bool isPrivate, string password)
        {
            LobbyName = NetProtocol.Clip(string.IsNullOrEmpty(lobbyName) ? DefaultLobbyName() : lobbyName, GameConfig.NetMaxNameLength);
            IsPrivate = isPrivate;
            passwordHash = isPrivate ? NetProtocol.HashPassword(password) : "";
        }

        void HookHostCallbacks()
        {
            nm.ConnectionApprovalCallback = OnApproval;
            nm.OnClientConnectedCallback += OnClientConnected;
            nm.OnClientDisconnectCallback += OnClientDisconnected;
            nm.OnTransportFailure += OnTransportFailure;
        }

        /// <summary>Host (LAN or online): the NetworkManager is listening; open the team huddle.</summary>
        void StartedHosting()
        {
            Net.SetMode(NetMode.Host);
            State = Status.Hosting;
            ProgressText = null;
            if (!IsOnline) announcer = LanDiscovery.Host();
            if (!IsOnline) RefreshAddresses(); // an online host shows its join code, not its IP
            GameManager gm = GameManager.Instance;
            if (gm != null) gm.GoToHuddle();
            GameManager.Post("Hosting \"" + LobbyName + "\"" + (IsPrivate ? " (private)" : "") +
                (IsOnline ? " online. Join code: " + JoinCode : ". Players can join over LAN."));
        }

        /// <summary>The lobby as the browse lists show it (LAN beacon / online session properties).</summary>
        LobbyBeacon CurrentBeacon()
        {
            GameManager gm = GameManager.Instance;
            return new LobbyBeacon
            {
                name = LobbyName,
                isPrivate = IsPrivate,
                players = gm != null ? gm.JoinedInputs.Count : 1,
                open = gm != null && gm.State == GameState.Huddle,
            };
        }

        // ------------------------------------------------------------------ online (Unity Relay + Sessions)

        /// <summary>
        /// Hosts an online lobby through Unity Relay. Runs in the background: <see cref="State"/> is Connecting (with
        /// <see cref="ProgressText"/>) until the huddle opens, or it fails with <see cref="LastError"/>.
        /// </summary>
        public async void HostOnline(string lobbyName, bool isPrivate, string password)
        {
            Stop();
            LastError = null;
            if (isPrivate && string.IsNullOrEmpty(password)) { LastError = "A private lobby needs a password."; return; }
            int ticket = attempt;
            SetLobby(lobbyName, isPrivate, password);
            IsOnline = true;
            HostAddress = "your online game";
            State = Status.Connecting;
            ProgressText = "Starting an online game...";

            string err = await OnlineServices.EnsureSignedIn();
            if (ticket != attempt) return;
            if (err != null) { FailOnline(err); return; }

            CreateManager();
            transport.UseWebSockets = true;
            HookHostCallbacks();
            LobbyBeacon listed = CurrentBeacon();
            listed.open = true; // the huddle opens as soon as the session is up
            try
            {
                SessionOptions options = new SessionOptions
                {
                    Name = LobbyName,
                    MaxPlayers = GameConfig.MaxPlayers,
                    SessionProperties = OnlineLobby.Properties(listed),
                }
                .WithRelayNetwork()
                .WithNetworkOptions(new NetworkOptions { RelayProtocol = RelayProtocol.WSS }) // browsers only speak (secure) WebSockets
                .WithNetworkHandler(new SessionNetworkHandler(this, ticket));
                IHostSession session = await MultiplayerService.Instance.CreateSessionAsync(options);
                if (ticket != attempt) { DropSession(session); return; }
                onlineSession = session;
                JoinCode = session.Code;
            }
            catch (Exception e)
            {
                if (ticket == attempt) FailOnline("Couldn't start an online game: " + OnlineServices.Short(e));
                return;
            }
            if (nm == null || !nm.IsListening) { FailOnline("Couldn't start an online game."); return; }
            savedProperties = listed.players + "/" + listed.open; // what the session was created with
            nextPropertySave = 0f; // correct it at once if the huddle differs
            StartedHosting();
        }

        /// <summary>JOIN BY CODE: joins an online lobby by the code on the host's screen.</summary>
        public void JoinOnline(string code, string password) { JoinOnlineCore(code, false, password); }

        /// <summary>JOIN on a BROWSE ONLINE GAMES row (by session id).</summary>
        public void JoinOnlineSession(string sessionId, string password) { JoinOnlineCore(sessionId, true, password); }

        async void JoinOnlineCore(string codeOrId, bool byId, string password)
        {
            Stop();
            LastError = null;
            codeOrId = codeOrId == null ? "" : codeOrId.Trim();
            if (!byId) codeOrId = codeOrId.ToUpperInvariant();
            if (codeOrId.Length == 0) { LastError = "Enter the join code shown on the host's screen."; return; }
            int ticket = attempt;
            IsOnline = true;
            HostAddress = byId ? "the online game" : "online game " + codeOrId;
            State = Status.Connecting;
            ProgressText = "Joining " + HostAddress + "...";

            string err = await OnlineServices.EnsureSignedIn();
            if (ticket != attempt) return;
            if (err != null) { FailOnline(err); return; }

            CreateManager();
            transport.UseWebSockets = true;
            nm.NetworkConfig.ConnectionData = BuildJoinRequest(password).Encode();
            nm.OnClientConnectedCallback += OnClientConnected;
            nm.OnClientDisconnectCallback += OnClientDisconnected;
            nm.OnTransportFailure += OnTransportFailure;
            try
            {
                JoinSessionOptions options = new JoinSessionOptions().WithNetworkHandler(new SessionNetworkHandler(this, ticket));
                ISession session = byId
                    ? await MultiplayerService.Instance.JoinSessionByIdAsync(codeOrId, options)
                    : await MultiplayerService.Instance.JoinSessionByCodeAsync(codeOrId, options);
                if (ticket != attempt) { DropSession(session); return; }
                onlineSession = session;
                session.RemovedFromSession += () => { if (onlineSession == session) EndSession("You were removed from the online game."); };
                session.Deleted += () => { if (onlineSession == session) EndSession("The host ended the session."); };
            }
            catch (Exception e)
            {
                if (ticket == attempt) FailOnline("Couldn't join " + HostAddress + ": " + OnlineServices.Short(e));
            }
            // From here it's the LAN flow: approval, then WorldStart from the host (State becomes Connected).
        }

        /// <summary>
        /// Called by the Sessions SDK (through <see cref="SessionNetworkHandler"/>) once Relay is allocated: points the
        /// transport at Relay and starts the NetworkManager as host or client.
        /// </summary>
        internal void StartSessionTransport(NetworkConfiguration configuration, int ticket)
        {
            if (ticket != attempt || nm == null || transport == null)
                throw new SessionException("The game's network isn't ready.", SessionError.Unknown, null);
            if (configuration.Type != NetworkType.Relay)
                throw new SessionException("Closing Crew plays online through Relay only.", SessionError.Unknown, null);
            transport.UseWebSockets = true;
            transport.SetRelayServerData(configuration.RelayServerData);
            bool host = configuration.Role != NetworkRole.Client;
            bool ok;
            try { ok = host ? nm.StartHost() : nm.StartClient(); }
            catch (Exception e) { throw new SessionException(e.Message, SessionError.Unknown, e); }
            if (!ok) throw new SessionException(host ? "Couldn't start hosting." : "Couldn't start joining.", SessionError.Unknown, null);
            // Registered at once: the host's first messages can arrive before the join call returns.
            nm.CustomMessagingManager.RegisterNamedMessageHandler(NetProtocol.MessageName, OnMessage);
        }

        /// <summary>The Sessions SDK stopped the network (the session closed under us).</summary>
        internal void OnSessionNetworkStopped(int ticket)
        {
            if (ticket == attempt && onlineSession != null) EndSession("The online session ended.");
        }

        void FailOnline(string reason)
        {
            Stop();
            LastError = reason;
        }

        /// <summary>Leaves an online session (the host deletes it) without waiting.</summary>
        static async void DropSession(ISession session)
        {
            if (session == null) return;
            try
            {
                if (session.IsHost) await session.AsHost().DeleteAsync();
                else await session.LeaveAsync();
            }
            catch (Exception e) { Debug.Log("[Online] leaving the session: " + OnlineServices.Short(e)); }
        }

        /// <summary>Online host: keeps the lobby's player count and open flag current for BROWSE ONLINE GAMES.</summary>
        void PublishOnlineLobby()
        {
            if (!IsOnline || !Net.IsHost || onlineSession == null || Time.unscaledTime < nextPropertySave) return;
            nextPropertySave = Time.unscaledTime + GameConfig.NetOnlinePropertyInterval;
            LobbyBeacon b = CurrentBeacon();
            string key = b.players + "/" + b.open;
            if (key == savedProperties) return;
            savedProperties = key;
            SaveOnlineProperties(onlineSession, b);
        }

        async void SaveOnlineProperties(ISession session, LobbyBeacon b)
        {
            try
            {
                IHostSession host = session.AsHost();
                host.SetProperties(OnlineLobby.Properties(b));
                await host.SavePropertiesAsync();
            }
            catch (Exception e)
            {
                if (session == onlineSession) savedProperties = null; // try again next time
                Debug.Log("[Online] updating the lobby: " + OnlineServices.Short(e));
            }
        }

        void OnApproval(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            response.CreatePlayerObject = false;
            response.Pending = false;
            if (request.ClientNetworkId == NetworkManager.ServerClientId) { response.Approved = true; return; } // the host itself
            GameManager gm = GameManager.Instance;
            JoinRequest q = JoinRequest.Decode(request.Payload);
            bool open = gm != null && gm.State == GameState.Huddle;
            int players = (gm != null ? gm.JoinedInputs.Count : 0) + approved.Count;
            string reason = NetProtocol.Approve(q, IsPrivate, passwordHash, open, players);
            response.Approved = reason == null;
            response.Reason = reason;
            if (reason == null) approved[request.ClientNetworkId] = q;
        }

        void OnClientConnected(ulong clientId)
        {
            if (Net.IsClient)
            {
                if (clientId == nm.LocalClientId) { State = Status.Connected; ProgressText = null; } // waiting for WorldStart
                return;
            }
            if (clientId == NetworkManager.ServerClientId) return;
            JoinRequest q;
            if (!approved.TryGetValue(clientId, out q)) return;
            approved.Remove(clientId);
            GameManager gm = GameManager.Instance;
            if (gm == null) return;
            string name = string.IsNullOrEmpty(q.playerName) ? (IsOnline ? "Online player" : "LAN player") : q.playerName;
            RemotePlayer rp = new RemotePlayer { clientId = clientId, request = q, input = PlayerInputSource.Remote(name, q.money) };
            rp.input.remoteRequest = q; // their look and money, used when their crew member spawns
            if (gm.AddRemotePlayer(rp.input) < 0)
            {
                nm.DisconnectClient(clientId, "The lobby is full.");
                return;
            }
            Remotes.Add(rp);
            NetEntities.ResendAll(); // the new player needs every object already in the store
            Send(clientId, new WorldStart { slot = rp.Slot, mapIndex = gm.WorldMapIndex, seed = gm.WorldSeed }.Encode());
            Send(clientId, RosterMessage(gm));
            GameManager.Post("P" + (rp.Slot + 1) + " (" + name + ") joined " + (IsOnline ? "online." : "over LAN."));
            Sfx.Play(SfxId.Pickup);
        }

        void OnClientDisconnected(ulong clientId)
        {
            if (Net.IsClient || State == Status.Connecting)
            {
                if (nm != null && clientId != nm.LocalClientId && clientId != NetworkManager.ServerClientId) return;
                string reason = nm != null ? nm.DisconnectReason : null;
                // Keep the game's own refusals ("Wrong password."); NGO's transport text ("[Disconnect Event]...") is for logs.
                if (!string.IsNullOrEmpty(reason) && reason.StartsWith("[")) { Debug.Log("[LAN] " + reason); reason = null; }
                bool wasConnecting = State == Status.Connecting;
                string msg = !string.IsNullOrEmpty(reason) ? reason
                    : wasConnecting ? (IsOnline ? "Couldn't connect to " + HostAddress + "." : "Couldn't reach a host at " + HostAddress + ".")
                    : "The host ended the session.";
                EndSession(msg);
                return;
            }
            approved.Remove(clientId);
            RemotePlayer rp = Remotes.Find(r => r.clientId == clientId);
            if (rp == null) return;
            Remotes.Remove(rp);
            int slot = rp.Slot;
            GameManager gm = GameManager.Instance;
            if (gm != null) gm.RemoveRemotePlayer(rp.input);
            GameManager.Post("P" + (slot + 1) + " (" + rp.input.remoteName + ") left the game.");
            SendWorldToAll();
        }

        void OnTransportFailure() { EndSession("The network connection failed."); }

        /// <summary>
        /// Host: sends every client the current world (map + seed) and its slot. Clients rebuild only when the world
        /// changed (a new work day); otherwise it just updates their slot after someone left the huddle.
        /// </summary>
        public void SendWorldToAll()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || !Net.IsHost) return;
            for (int i = 0; i < Remotes.Count; i++)
                Send(Remotes[i].clientId, new WorldStart { slot = Remotes[i].Slot, mapIndex = gm.WorldMapIndex, seed = gm.WorldSeed }.Encode());
        }

        // ------------------------------------------------------------------ join

        /// <summary>Joins the lobby at an IPv4 address. Progress shows as <see cref="State"/>; failures as LastError.</summary>
        public bool Join(string address, ushort port, string password)
        {
            Stop();
            LastError = null;
            address = address == null ? "" : address.Trim();
            if (!NetAddress.IsValidIPv4(address)) { LastError = "Enter an IP address like 192.168.1.42."; return false; }
            HostAddress = address;

            CreateManager();
            transport.SetConnectionData(address, port);
            nm.NetworkConfig.ConnectionData = BuildJoinRequest(password).Encode();
            nm.OnClientConnectedCallback += OnClientConnected;
            nm.OnClientDisconnectCallback += OnClientDisconnected;
            nm.OnTransportFailure += OnTransportFailure;
            bool ok;
            try { ok = nm.StartClient(); }
            catch (Exception e) { ok = false; LastError = e.Message; }
            if (!ok)
            {
                string why = LastError;
                Stop();
                LastError = "Couldn't start joining" + (string.IsNullOrEmpty(why) ? "." : ": " + why);
                return false;
            }
            nm.CustomMessagingManager.RegisterNamedMessageHandler(NetProtocol.MessageName, OnMessage);
            State = Status.Connecting;
            return true;
        }

        /// <summary>What a joining player sends the host: password, money, name and look (LAN and online).</summary>
        static JoinRequest BuildJoinRequest(string password)
        {
            JoinRequest q = new JoinRequest { passwordHash = NetProtocol.HashPassword(password), money = SaveData.LoadMoney(0) };
            q.playerName = NetProtocol.Clip(PlayerName(), GameConfig.NetMaxNameLength);
            CrewDetails d = SaveData.LoadDetails(0);
            q.eye = d.eye; q.skin = d.skin; q.hairStyle = d.hairStyle; q.hairColor = d.hairColor; q.facialHair = d.facialHair;
            CharacterAppearance look;
            if (CharacterAppearance.TryLoad(0, out look)) q.appearanceJson = JsonUtility.ToJson(look);
            return q;
        }

        // ------------------------------------------------------------------ messages

        void OnMessage(ulong sender, FastBufferReader reader)
        {
            int length;
            reader.ReadValueSafe(out length);
            if (length <= 0) return;
            byte[] data = new byte[length];
            reader.ReadBytesSafe(ref data, length);
            using (BinaryReader r = new BinaryReader(new MemoryStream(data)))
            {
                NetMsg type = (NetMsg)r.ReadByte();
                GameManager gm = GameManager.Instance;
                if (gm == null) return;
                bool fromHost = sender == NetworkManager.ServerClientId;
                bool asClient = Net.IsClient || State == Status.Connecting || State == Status.Connected;
                switch (type)
                {
                    case NetMsg.WorldStart:
                        if (fromHost && asClient) OnWorldStart(WorldStart.Decode(r));
                        break;
                    case NetMsg.CrewRoster:
                        if (fromHost && Net.IsClient) gm.ApplyCrewRoster(CrewIdentity.DecodeRoster(r));
                        break;
                    case NetMsg.Snapshot:
                        if (fromHost && Net.IsClient) NetReplication.ApplySnapshot(gm, r);
                        break;
                    case NetMsg.Input:
                        if (Net.IsHost)
                        {
                            RemotePlayer rp = Remotes.Find(p => p.clientId == sender);
                            if (rp != null) rp.input.ApplyRemote(InputFrame.Decode(r));
                        }
                        break;
                }
            }
        }

        void OnWorldStart(WorldStart ws)
        {
            GameManager gm = GameManager.Instance;
            if (gm == null) return;
            bool first = !Net.IsClient;
            Net.SetMode(NetMode.Client);
            State = Status.Connected;
            if (first || gm.WorldSeed != ws.seed || gm.WorldMapIndex != ws.mapIndex) gm.EnterClientWorld(ws, first);
            else gm.SetClientSlot(ws.slot);
        }

        byte[] RosterMessage(GameManager gm)
        {
            List<CrewIdentity> roster = new List<CrewIdentity>();
            for (int i = 0; i < gm.Crew.Count + gm.Staff.Count; i++)
            {
                CrewMember c = i < gm.Crew.Count ? gm.Crew[i] : gm.Staff[i - gm.Crew.Count]; // players, then hired staff
                if (c == null || c.Identity == null) continue;
                c.Identity.slot = c.slot;
                roster.Add(c.Identity);
            }
            return CrewIdentity.EncodeRoster(roster);
        }

        /// <summary>Host: every client spawns the same crew members (called whenever the crew changes).</summary>
        public void BroadcastRoster()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || !Net.IsHost || Remotes.Count == 0) return;
            byte[] msg = RosterMessage(gm);
            for (int i = 0; i < Remotes.Count; i++) Send(Remotes[i].clientId, msg);
        }

        /// <summary>Reliable messages all share one ordered channel, so a new world never overtakes a snapshot.</summary>
        public void Send(ulong clientId, byte[] data, NetworkDelivery delivery = NetworkDelivery.ReliableFragmentedSequenced)
        {
            if (nm == null || !nm.IsListening || nm.CustomMessagingManager == null) return;
            FastBufferWriter w = new FastBufferWriter(data.Length + 8, Allocator.Temp);
            try
            {
                w.WriteValueSafe(data.Length);
                w.WriteBytesSafe(data);
                nm.CustomMessagingManager.SendNamedMessage(NetProtocol.MessageName, clientId, w, delivery);
            }
            finally { w.Dispose(); }
        }

        // ------------------------------------------------------------------ lifecycle

        float snapshotTimer;
        readonly byte[] inputCounters = new byte[InputFrame.Presses];

        void Update()
        {
            GameManager game = GameManager.Instance;
            if (game != null && nm != null && nm.IsListening)
            {
                if (Net.IsHost && Remotes.Count == 0) NetFx.Clear(); // nobody to tell
                if (Net.IsHost && Remotes.Count > 0 && game.WorldRoot != null)
                {
                    snapshotTimer -= Time.unscaledDeltaTime;
                    if (snapshotTimer <= 0f)
                    {
                        snapshotTimer += 1f / GameConfig.NetSnapshotRate;
                        if (snapshotTimer < 0f) snapshotTimer = 0f;
                        byte[] snap = NetReplication.BuildSnapshot(game);
                        for (int i = 0; i < Remotes.Count; i++) Send(Remotes[i].clientId, snap);
                    }
                }
                else if (Net.IsClient && game.WorldRoot != null && game.JoinedInputs.Count > 0)
                {
                    // Our controls go to the host every frame. While our menu is open we send "no input".
                    CrewMember mine = Net.LocalSlots.Count > 0 ? game.CrewInSlot(Net.LocalSlots[0]) : null;
                    bool idle = game.Paused || game.State != GameState.Playing || mine == null;
                    InputFrame f = game.JoinedInputs[0].Sample(mine != null ? mine.transform.position : Vector3.zero, inputCounters, idle);
                    Send(NetworkManager.ServerClientId, f.Encode(), NetworkDelivery.UnreliableSequenced);
                }
            }

            if (Browser != null) Browser.Poll();
            if (OnlineBrowser != null) OnlineBrowser.Poll();
            if (announcer != null && State == Status.Hosting) announcer.Announce(CurrentBeacon());
            PublishOnlineLobby();
        }

        void CreateManager()
        {
            managerObject = new GameObject("NetworkManager");
            DontDestroyOnLoad(managerObject); // a scene change must never destroy it mid-shutdown (see Stop)
            transport = managerObject.AddComponent<UnityTransport>();
            transport.ConnectTimeoutMS = GameConfig.NetConnectTimeoutMs;
            transport.MaxConnectAttempts = GameConfig.NetConnectAttempts;
            nm = managerObject.AddComponent<NetworkManager>();
            nm.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = transport,
                ConnectionApproval = true,
                EnableSceneManagement = false,
                PlayerPrefab = null,
            };
            nm.RunInBackground = true;
        }

        /// <summary>Ends a session that failed or was closed from the other side, and shows why.</summary>
        void EndSession(string reason)
        {
            Stop();
            LastError = reason;
            GameManager gm = GameManager.Instance;
            if (gm != null) gm.ReturnToMultiplayerMenu();
        }

        /// <summary>Leaves or closes the session (safe to call any time).</summary>
        public void Stop()
        {
            attempt++; // an online host / join still in flight is dropped when it returns
            if (onlineSession != null)
            {
                ISession s = onlineSession;
                onlineSession = null;
                DropSession(s);
            }
            IsOnline = false;
            JoinCode = null;
            ProgressText = null;
            StopBrowsing();
            if (announcer != null) announcer.Dispose();
            announcer = null;
            if (nm != null)
            {
                nm.OnClientConnectedCallback -= OnClientConnected;
                nm.OnClientDisconnectCallback -= OnClientDisconnected;
                nm.OnTransportFailure -= OnTransportFailure;
                nm.ConnectionApprovalCallback = null;
                try
                {
                    if (nm.CustomMessagingManager != null) nm.CustomMessagingManager.UnregisterNamedMessageHandler(NetProtocol.MessageName);
                    if (nm.IsListening && !nm.ShutdownInProgress) nm.Shutdown(true);
                }
                catch (Exception) { }
            }
            // NGO finishes a shutdown in its own update. Destroying the NetworkManager before that disposed the
            // transport's native driver first, and then NetworkManager.OnDestroy disconnected the client through it:
            // a native crash in player builds when a client left to the main menu. So it's destroyed only when done.
            if (managerObject != null)
            {
                if (nm != null && (nm.IsListening || nm.ShutdownInProgress)) managerObject.AddComponent<NetManagerReaper>().nm = nm;
                else Destroy(managerObject);
            }
            managerObject = null;
            nm = null;
            transport = null;
            approved.Clear();
            Remotes.Clear();
            State = Status.Idle;
            Net.ResetStatics();
            NetClock.ResetStatics();
            NetReplication.ResetStatics();
            NetEntities.ResetStatics();
            NetFx.Clear();
            snapshotTimer = 0f;
        }
    }

    /// <summary>
    /// Destroys a NetworkManager's object once NGO has finished shutting it down (see <see cref="NetSession.Stop"/>).
    /// </summary>
    public class NetManagerReaper : MonoBehaviour
    {
        public NetworkManager nm;

        void LateUpdate()
        {
            if (nm == null || (!nm.ShutdownInProgress && !nm.IsListening)) Destroy(gameObject);
        }
    }
}
