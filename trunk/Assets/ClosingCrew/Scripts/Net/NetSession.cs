using System;
using System.Collections.Generic;
using System.IO;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// One LAN session on Unity Netcode for GameObjects (GDD Technical Strategy: client-hosted listen server).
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
        public readonly List<RemotePlayer> Remotes = new List<RemotePlayer>();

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

        public static void ResetStatics() { Instance = null; }

        void Awake() { LocalAddresses = new List<string>(); }

        void OnDestroy()
        {
            Stop();
            if (Instance == this) Instance = null;
        }

        public static string DefaultLobbyName()
        {
            string m = "";
            try { m = Environment.MachineName; } catch (Exception) { }
            return NetProtocol.Clip(string.IsNullOrEmpty(m) ? "Closing Crew" : m + "'s store", GameConfig.NetMaxNameLength);
        }

        /// <summary>Called when the multiplayer screen opens: re-reads this PC's IP addresses.</summary>
        public void RefreshAddresses() { LocalAddresses = NetAddress.LocalIPv4(); }

        // ------------------------------------------------------------------ browse

        public void StartBrowsing()
        {
            StopBrowsing();
            Browser = LanDiscovery.Listen();
        }

        public void StopBrowsing()
        {
            if (Browser != null) Browser.Dispose();
            Browser = null;
        }

        // ------------------------------------------------------------------ host

        /// <summary>Hosts a lobby on this PC and opens the team huddle. False (and LastError) on failure.</summary>
        public bool Host(string lobbyName, bool isPrivate, string password)
        {
            Stop();
            LastError = null;
            if (isPrivate && string.IsNullOrEmpty(password)) { LastError = "A private lobby needs a password."; return false; }
            LobbyName = NetProtocol.Clip(string.IsNullOrEmpty(lobbyName) ? DefaultLobbyName() : lobbyName, GameConfig.NetMaxNameLength);
            IsPrivate = isPrivate;
            passwordHash = isPrivate ? NetProtocol.HashPassword(password) : "";

            CreateManager();
            transport.SetConnectionData("127.0.0.1", GameConfig.NetGamePort, "0.0.0.0");
            nm.ConnectionApprovalCallback = OnApproval;
            nm.OnClientConnectedCallback += OnClientConnected;
            nm.OnClientDisconnectCallback += OnClientDisconnected;
            nm.OnTransportFailure += OnTransportFailure;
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
            Net.SetMode(NetMode.Host);
            State = Status.Hosting;
            announcer = LanDiscovery.Host();
            RefreshAddresses();
            GameManager gm = GameManager.Instance;
            if (gm != null) gm.GoToHuddle();
            GameManager.Post("Hosting \"" + LobbyName + "\"" + (IsPrivate ? " (private)" : "") + ". Players can join over LAN.");
            return true;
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
                if (clientId == nm.LocalClientId) State = Status.Connected; // waiting for WorldStart
                return;
            }
            if (clientId == NetworkManager.ServerClientId) return;
            JoinRequest q;
            if (!approved.TryGetValue(clientId, out q)) return;
            approved.Remove(clientId);
            GameManager gm = GameManager.Instance;
            if (gm == null) return;
            string name = string.IsNullOrEmpty(q.playerName) ? "LAN player" : q.playerName;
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
            GameManager.Post("P" + (rp.Slot + 1) + " (" + name + ") joined over LAN.");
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
                    : wasConnecting ? "Couldn't reach a host at " + HostAddress + "." : "The host ended the session.";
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

            JoinRequest q = new JoinRequest { passwordHash = NetProtocol.HashPassword(password), money = SaveData.LoadMoney(0) };
            try { q.playerName = NetProtocol.Clip(Environment.MachineName, GameConfig.NetMaxNameLength); } catch (Exception) { }
            CrewDetails d = SaveData.LoadDetails(0);
            q.eye = d.eye; q.skin = d.skin; q.hairStyle = d.hairStyle; q.hairColor = d.hairColor; q.facialHair = d.facialHair;
            CharacterAppearance look;
            if (CharacterAppearance.TryLoad(0, out look)) q.appearanceJson = JsonUtility.ToJson(look);

            CreateManager();
            transport.SetConnectionData(address, port);
            nm.NetworkConfig.ConnectionData = q.Encode();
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
            for (int i = 0; i < gm.Crew.Count; i++)
            {
                CrewMember c = gm.Crew[i];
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
            if (announcer != null && State == Status.Hosting)
            {
                GameManager gm = GameManager.Instance;
                announcer.Announce(new LobbyBeacon
                {
                    name = LobbyName,
                    isPrivate = IsPrivate,
                    players = gm != null ? gm.JoinedInputs.Count : 1,
                    open = gm != null && gm.State == GameState.Huddle,
                });
            }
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
