using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ClosingCrew.Tests
{
    /// <summary>
    /// Goal Agent gap G1, LAN multiplayer on Unity NGO. GDD Procedures: create a multiplayer game, or join a public or
    /// private lobby; a private lobby needs the host's password. Technical Strategy: listen server, up to 4 players.
    /// Step 2 covers the lobby: protocol, approval, discovery, this PC's IP on the multiplayer screen, and hosting.
    /// </summary>
    public class LanMultiplayerTests
    {
        const string ScenePath = "Assets/ClosingCrew/Scenes/ClosingCrew.unity";
        const string SceneName = "ClosingCrew";

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            Random.InitState(1234);
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#else
            yield return SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Single);
#endif
            yield return null;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            if (GameManager.Instance != null) Object.Destroy(GameManager.Instance.gameObject);
            yield return null;
            yield return null; // the NetworkManager object is destroyed with the session
            Net.ResetStatics();
            Scene empty = SceneManager.CreateScene("LanMultiplayerTests_Empty_" + Time.frameCount);
            SceneManager.SetActiveScene(empty);
            Scene store = SceneManager.GetSceneByName(SceneName);
            if (store.IsValid() && store.isLoaded) yield return SceneManager.UnloadSceneAsync(store);
        }

        static GameManager Gm { get { return GameManager.Instance; } }

        static IEnumerator WaitUntil(System.Func<bool> condition, float seconds, string what)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail("Timed out waiting for: " + what);
                yield return null;
            }
        }

        // ------------------------------------------------------------------ protocol

        [Test]
        public void JoinRequest_RoundTrips()
        {
            JoinRequest q = new JoinRequest
            {
                passwordHash = NetProtocol.HashPassword("hunter2"),
                playerName = "Front Desk PC",
                eye = 1, skin = 2, hairStyle = 3, hairColor = 4, facialHair = 2,
                appearanceJson = "{\"skin\":3}",
                money = 1234,
            };
            JoinRequest r = JoinRequest.Decode(q.Encode());
            Assert.IsNotNull(r);
            Assert.AreEqual(GameConfig.NetProtocolVersion, r.version);
            Assert.AreEqual(q.passwordHash, r.passwordHash);
            Assert.AreEqual("Front Desk PC", r.playerName);
            Assert.AreEqual(new[] { 1, 2, 3, 4, 2 }, new[] { r.eye, r.skin, r.hairStyle, r.hairColor, r.facialHair });
            Assert.AreEqual("{\"skin\":3}", r.appearanceJson);
            Assert.AreEqual(1234, r.money);
            Assert.IsNull(JoinRequest.Decode(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9 }), "garbage is not a join request");
            Assert.IsNull(JoinRequest.Decode(null));
        }

        [Test]
        public void Password_IsHashed_NotSentInPlainText()
        {
            string h = NetProtocol.HashPassword("hunter2");
            Assert.AreEqual(64, h.Length, "SHA-256 hex");
            Assert.AreNotEqual("hunter2", h);
            Assert.AreEqual(h, NetProtocol.HashPassword("hunter2"), "same password, same hash");
            Assert.AreNotEqual(h, NetProtocol.HashPassword("hunter3"));
            Assert.AreEqual("", NetProtocol.HashPassword(""));
            byte[] payload = new JoinRequest { passwordHash = h }.Encode();
            Assert.IsFalse(System.Text.Encoding.UTF8.GetString(payload).Contains("hunter2"));
        }

        [Test]
        public void Approval_PrivateLobbyNeedsTheHostsPassword()
        {
            string hash = NetProtocol.HashPassword("closing");
            JoinRequest right = new JoinRequest { passwordHash = NetProtocol.HashPassword("closing") };
            JoinRequest wrong = new JoinRequest { passwordHash = NetProtocol.HashPassword("opening") };
            JoinRequest none = new JoinRequest();

            Assert.IsNull(NetProtocol.Approve(right, true, hash, true, 1), "right password joins");
            StringAssert.Contains("Wrong password", NetProtocol.Approve(wrong, true, hash, true, 1));
            StringAssert.Contains("Wrong password", NetProtocol.Approve(none, true, hash, true, 1));
            Assert.IsNull(NetProtocol.Approve(none, false, "", true, 1), "a public lobby needs no password");
            Assert.IsNull(NetProtocol.Approve(wrong, false, "", true, 1), "a public lobby ignores any password");
        }

        [Test]
        public void Approval_RejectsFullClosedAndOtherVersions()
        {
            JoinRequest q = new JoinRequest();
            StringAssert.Contains("full", NetProtocol.Approve(q, false, "", true, GameConfig.MaxPlayers));
            Assert.IsNull(NetProtocol.Approve(q, false, "", true, GameConfig.MaxPlayers - 1), "the 4th player still fits");
            StringAssert.Contains("already started", NetProtocol.Approve(q, false, "", false, 1));
            StringAssert.Contains("Version mismatch", NetProtocol.Approve(new JoinRequest { version = GameConfig.NetProtocolVersion + 1 }, false, "", true, 1));
            StringAssert.Contains("Not a Closing Crew game", NetProtocol.Approve(null, false, "", true, 1));
        }

        [Test]
        public void Beacon_RoundTrips_AndIgnoresOtherTraffic()
        {
            LobbyBeacon b = new LobbyBeacon { name = "Night Shift", isPrivate = true, players = 3, open = true, port = 7777 };
            LobbyBeacon r = LobbyBeacon.Decode(b.Encode());
            Assert.IsNotNull(r);
            Assert.AreEqual("Night Shift", r.name);
            Assert.IsTrue(r.isPrivate);
            Assert.AreEqual(3, r.players);
            Assert.AreEqual(GameConfig.MaxPlayers, r.maxPlayers);
            Assert.AreEqual(7777, r.port);
            Assert.IsTrue(r.open);
            Assert.IsNull(LobbyBeacon.Decode(System.Text.Encoding.ASCII.GetBytes("M-SEARCH * HTTP/1.1")));
            Assert.IsNull(LobbyBeacon.Decode(new JoinRequest().Encode()), "a join request is not a beacon");
        }

        [Test]
        public void Discovery_ListsEachLobbyOnce_AndForgetsSilentOnes()
        {
            using (LanDiscovery d = LanDiscovery.Host())
            {
                d.Heard("192.168.1.20", new LobbyBeacon { name = "A", players = 1 }, 10f);
                d.Heard("192.168.1.20", new LobbyBeacon { name = "A", players = 2 }, 11f);
                d.Heard("192.168.1.30", new LobbyBeacon { name = "B" }, 11f);
                Assert.AreEqual(2, d.Lobbies.Count, "one row per host");
                Assert.AreEqual(2, d.Lobbies[0].beacon.players, "the newest beacon wins");
                d.Expire(11f + GameConfig.NetBeaconTimeout - 0.1f);
                Assert.AreEqual(2, d.Lobbies.Count);
                d.Expire(10f + GameConfig.NetBeaconTimeout + 0.5f + 1f);
                Assert.AreEqual(0, d.Lobbies.Count, "lobbies that stop announcing drop off the list");
            }
        }

        // ------------------------------------------------------------------ this PC's IP address

        [Test]
        public void LocalIPv4_ReturnsUsableAddresses_AndTheScreenLineShowsThem()
        {
            List<string> ips = NetAddress.LocalIPv4();
            foreach (string ip in ips)
            {
                Assert.IsTrue(NetAddress.IsValidIPv4(ip), ip + " is IPv4");
                Assert.AreNotEqual("127.0.0.1", ip, "loopback is never shown");
                StringAssert.DoesNotStartWith("169.254.", ip, "link-local is never shown");
            }
            string line = NetAddress.Describe(ips);
            if (ips.Count == 0) Assert.AreEqual("No network connection", line);
            else
            {
                StringAssert.StartsWith("Your IP: ", line);
                foreach (string ip in ips) StringAssert.Contains(ip, line);
                StringAssert.Contains("port " + GameConfig.NetGamePort, line);
            }
            Assert.AreEqual("Your IP: 192.168.1.42  /  10.0.0.7  (port " + GameConfig.NetGamePort + ")",
                NetAddress.Describe(new List<string> { "192.168.1.42", "10.0.0.7" }), "several adapters are all listed");
            Assert.AreEqual("No network connection", NetAddress.Describe(new List<string>()));
        }

        [Test]
        public void IPv4Validation()
        {
            Assert.IsTrue(NetAddress.IsValidIPv4("192.168.1.42"));
            Assert.IsTrue(NetAddress.IsValidIPv4(" 10.0.0.7 "));
            Assert.IsFalse(NetAddress.IsValidIPv4("192.168.1"));
            Assert.IsFalse(NetAddress.IsValidIPv4("my-pc"));
            Assert.IsFalse(NetAddress.IsValidIPv4(""));
            Assert.IsTrue(NetAddress.IsPrivate(new byte[] { 172, 20, 0, 1 }));
            Assert.IsFalse(NetAddress.IsPrivate(new byte[] { 172, 32, 0, 1 }));
        }

        // ------------------------------------------------------------------ the multiplayer screen and hosting

        [UnityTest]
        public IEnumerator MultiplayerButton_OpensTheScreen_WithThisPcsAddresses()
        {
            Gm.OpenMultiplayer();
            yield return null;
            Assert.AreEqual(GameState.Multiplayer, Gm.State);
            NetSession ns = NetSession.Instance;
            Assert.IsNotNull(ns, "the session exists once the screen opens");
            CollectionAssert.AreEqual(NetAddress.LocalIPv4(), ns.LocalAddresses, "the screen reads the IP addresses when it opens");
            Assert.AreEqual(NetMode.Offline, Net.Mode, "opening the screen doesn't start a session");
            Gm.OpenMainMenu();
            Assert.AreEqual(GameState.MainMenu, Gm.State);
        }

        [UnityTest]
        public IEnumerator Hosting_OpensTheHuddle_AndBroadcastsTheLobby()
        {
            Gm.OpenMultiplayer();
            yield return null;
            NetSession ns = NetSession.Instance;
            Assert.IsTrue(ns.Host("Test Store", true, "closing"), "host started: " + ns.LastError);
            Assert.AreEqual(NetMode.Host, Net.Mode);
            Assert.IsTrue(Net.Simulates, "the host runs the game");
            Assert.AreEqual(GameState.Huddle, Gm.State, "hosting opens the team huddle as the lobby");
            Assert.AreEqual(NetSession.Status.Hosting, ns.State);
            Assert.IsNotNull(NetworkManager.Singleton);
            Assert.IsTrue(NetworkManager.Singleton.IsListening);
            Assert.AreNotEqual(0, Gm.WorldSeed, "the host picks a seed to send to clients");
            CollectionAssert.AreEqual(new[] { 0 }, Net.LocalSlots, "P1 plays on the host's PC");

            // Our own browser hears the host's beacon (broadcast is delivered on this PC too).
            ns.StartBrowsing();
            if (NetAddress.LocalIPv4().Count == 0 || !string.IsNullOrEmpty(ns.Browser.Error))
                Assert.Inconclusive("No network to broadcast on: " + ns.Browser.Error);
            yield return WaitUntil(() => ns.Browser.Lobbies.Exists(l => l.beacon.name == "Test Store"), 5f, "the lobby beacon");
            LanLobby lobby = ns.Browser.Lobbies.Find(l => l.beacon.name == "Test Store");
            Assert.IsTrue(lobby.beacon.isPrivate);
            Assert.IsTrue(lobby.beacon.open);
            Assert.AreEqual(1, lobby.beacon.players);
            Assert.AreEqual(GameConfig.NetGamePort, lobby.beacon.port);
        }

        [UnityTest]
        public IEnumerator PrivateLobby_WithoutAPassword_IsRefused()
        {
            Gm.OpenMultiplayer();
            yield return null;
            NetSession ns = NetSession.Instance;
            Assert.IsFalse(ns.Host("Test Store", true, ""));
            StringAssert.Contains("password", ns.LastError);
            Assert.AreEqual(NetMode.Offline, Net.Mode);
            Assert.AreEqual(GameState.Multiplayer, Gm.State);
        }

        [UnityTest]
        public IEnumerator LeavingTheHuddle_ClosesTheSession()
        {
            Gm.OpenMultiplayer();
            yield return null;
            NetSession ns = NetSession.Instance;
            Assert.IsTrue(ns.Host("Test Store", false, ""), ns.LastError);
            yield return null;
            Gm.OpenMainMenu();
            yield return null;
            Assert.AreEqual(NetMode.Offline, Net.Mode);
            Assert.AreEqual(NetSession.Status.Idle, ns.State);
            Assert.IsTrue(NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening, "the port is released");

            // And the port can be hosted again straight away.
            Gm.OpenMultiplayer();
            yield return null;
            Assert.IsTrue(ns.Host("Test Store", false, ""), "hosted again: " + ns.LastError);
        }

        [UnityTest]
        public IEnumerator JoinByIp_RejectsSomethingThatIsntAnAddress()
        {
            Gm.OpenMultiplayer();
            yield return null;
            NetSession ns = NetSession.Instance;
            Assert.IsFalse(ns.Join("front-desk", GameConfig.NetGamePort, ""));
            StringAssert.Contains("IP address", ns.LastError);
            Assert.AreEqual(NetSession.Status.Idle, ns.State);
        }

        [UnityTest]
        public IEnumerator JoiningAnAddressWithNoHost_ReportsWhy()
        {
            // Nothing listens on this port: the join attempt gives up after about 5 s and explains why.
            Gm.OpenMultiplayer();
            yield return null;
            NetSession ns = NetSession.Instance;
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("Failed to connect to server"));
            Assert.IsTrue(ns.Join("127.0.0.1", (ushort)(GameConfig.NetGamePort + 11), ""), ns.LastError);
            Assert.AreEqual(NetSession.Status.Connecting, ns.State);
            yield return WaitUntil(() => ns.State == NetSession.Status.Idle, 15f, "the join to time out");
            Assert.AreEqual(GameState.Multiplayer, Gm.State, "back on the multiplayer screen");
            Assert.IsFalse(string.IsNullOrEmpty(ns.LastError), "the screen says why");
            Assert.AreEqual(NetMode.Offline, Net.Mode);
        }

        [UnityTest]
        public IEnumerator ClientBuildsTheSameStore_FromTheHostsMapAndSeed()
        {
            Gm.OpenMultiplayer();
            yield return null;
            NetSession ns = NetSession.Instance;
            Assert.IsTrue(ns.Host("Test Store", false, ""), ns.LastError);
            yield return null;
            int map = Gm.WorldMapIndex, seed = Gm.WorldSeed;
            List<Vector3> hostShelves = new List<Vector3>();
            foreach (ProductContainer c in ProductContainer.Containers) hostShelves.Add(c.transform.position);
            int hostLanes = CheckoutLane.Lanes.Count;
            Assert.Greater(hostShelves.Count, 0);
            ns.Stop();

            // What a client does with the host's WorldStart message.
            Net.SetMode(NetMode.Client);
            Gm.EnterClientWorld(new WorldStart { slot = 1, mapIndex = map, seed = seed });
            yield return null;
            Assert.AreEqual(GameState.Huddle, Gm.State);
            Assert.AreEqual(seed, Gm.WorldSeed);
            Assert.AreEqual(map, Gm.WorldMapIndex);
            CollectionAssert.AreEqual(new[] { 1 }, Net.LocalSlots, "the client plays the slot the host gave it");
            Assert.AreEqual(hostLanes, CheckoutLane.Lanes.Count);
            Assert.AreEqual(hostShelves.Count, ProductContainer.Containers.Count, "same shelves");
            for (int i = 0; i < hostShelves.Count; i++)
                Assert.Less(Vector3.Distance(hostShelves[i], ProductContainer.Containers[i].transform.position), 0.001f, "shelf " + i + " in the same place");
            Assert.AreEqual(0, Gm.Crew.Count, "a client spawns no crew of its own; the host's crew is replicated (step 3)");
        }

        // ------------------------------------------------------------------ step 3: input and crew

        static InputFrame Frame(Vector2 move, byte[] counters, bool attack = false)
        {
            return new InputFrame { move = move, attackHeld = attack, counters = (byte[])counters.Clone() };
        }

        [Test]
        public void InputFrame_RoundTrips()
        {
            byte[] counters = { 1, 2, 3, 4, 5, 6, 7, 255 };
            InputFrame f = new InputFrame
            {
                move = new Vector2(0.6f, -0.8f), attackHeld = true, keyboardMouse = true, item1Held = true,
                hasAim = true, aimDir = new Vector3(1f, 0f, 0f), hasAimPoint = true, aimPoint = new Vector3(3f, 0f, 4f), counters = counters,
            };
            byte[] data = f.Encode();
            Assert.Less(data.Length, 64, "an input frame is small");
            using (var r = new System.IO.BinaryReader(new System.IO.MemoryStream(data)))
            {
                Assert.AreEqual((byte)NetMsg.Input, r.ReadByte());
                InputFrame g = InputFrame.Decode(r);
                Assert.AreEqual(f.move, g.move);
                Assert.IsTrue(g.attackHeld && g.keyboardMouse && g.item1Held && !g.item0Held && !g.item2Held);
                Assert.IsTrue(g.hasAim && g.hasAimPoint);
                Assert.AreEqual(f.aimPoint, g.aimPoint);
                CollectionAssert.AreEqual(counters, g.counters);
            }
        }

        [UnityTest]
        public IEnumerator RemoteInput_ReplaysEachPressOnce_AndIgnoresPressesFromBeforeJoining()
        {
            PlayerInputSource remote = PlayerInputSource.Remote("Bot", 0);
            byte[] c = new byte[InputFrame.Presses];
            c[InputFrame.Dodge] = 9; // presses made before joining
            remote.ApplyRemote(Frame(Vector2.zero, c));
            yield return null;
            Assert.IsFalse(remote.DodgePressed, "old presses are not replayed");

            c[InputFrame.Dodge] = 11; // two presses arrived in one frame
            c[InputFrame.Interact] = 1;
            remote.ApplyRemote(Frame(new Vector2(1f, 0f), c, true));
            yield return null;
            Assert.IsTrue(remote.DodgePressed);
            Assert.IsTrue(remote.DodgePressed, "reading twice in a frame is still the same press");
            Assert.IsTrue(remote.InteractPressed);
            Assert.IsTrue(remote.AttackHeld);
            Assert.AreEqual(new Vector2(1f, 0f), remote.Move);
            yield return null;
            Assert.IsTrue(remote.DodgePressed, "the second press plays on the next frame");
            Assert.IsFalse(remote.InteractPressed);
            yield return null;
            Assert.IsFalse(remote.DodgePressed);

            c[InputFrame.Dodge] = 255;
            remote.ApplyRemote(Frame(Vector2.zero, c));
            for (int i = 0; i < 300 && remote.DodgePressed; i++) yield return null;
            c[InputFrame.Dodge] = 0; // the counter wraps around
            remote.ApplyRemote(Frame(Vector2.zero, c));
            yield return null;
            Assert.IsTrue(remote.DodgePressed, "a press after the counter wraps still counts");
            Assert.IsFalse(remote.PausePressed, "a LAN player never pauses the host");
        }

        /// <summary>A host with one LAN player (no second process: the player's input is fed in directly).</summary>
        IEnumerator HostWithRemotePlayer(PlayerInputSource remote)
        {
            Gm.OpenMultiplayer();
            yield return null;
            Assert.IsTrue(NetSession.Instance.Host("Test Store", false, ""), NetSession.Instance.LastError);
            yield return null;
            remote.remoteRequest = new JoinRequest { money = 77, skin = 2 };
            Assert.AreEqual(1, Gm.AddRemotePlayer(remote));
            CollectionAssert.AreEqual(new[] { 0 }, Net.LocalSlots, "a LAN player is not played on the host's PC");
            Gm.StartWorkDay();
            foreach (CrewMember c in Gm.Crew) c.health.invulnerable = true;
            if (Gm.Store != null) Gm.Store.health = 1e6f;
            yield return null;
        }

        [UnityTest]
        public IEnumerator Host_MovesALanPlayersCrewMember_FromTheirInput()
        {
            PlayerInputSource remote = PlayerInputSource.Remote("Bot", 77);
            yield return HostWithRemotePlayer(remote);
            CrewMember theirs = Gm.CrewInSlot(1);
            Assert.IsNotNull(theirs);
            Assert.AreEqual(77, theirs.money, "a LAN player brings their own money");
            Assert.AreSame(remote, theirs.input);

            byte[] c = new byte[InputFrame.Presses];
            remote.ApplyRemote(Frame(Vector2.zero, c));
            Vector3 start = theirs.transform.position;
            for (int i = 0; i < 20; i++) yield return null;
            Assert.Less(Art.FlatDistance(start, theirs.transform.position), 0.05f, "no input, no movement");

            // Walk each way for 0.6 s (the huddle has shelves around it, so at least one way is clear).
            Vector2[] ways = { new Vector2(1f, 0f), new Vector2(-1f, 0f), new Vector2(0f, 1f), new Vector2(0f, -1f) };
            float best = 0f;
            foreach (Vector2 way in ways)
            {
                start = theirs.transform.position;
                float end = Time.time + 0.6f;
                while (Time.time < end)
                {
                    remote.ApplyRemote(Frame(way, c));
                    yield return null;
                }
                float moved = Art.FlatDistance(start, theirs.transform.position);
                if (moved > best) best = moved;
                if (moved > 1.5f)
                    Assert.Greater(Vector3.Dot(theirs.Facing, CameraRig.ToWorld(way).normalized), 0.9f, "facing where they move");
            }
            Assert.Greater(best, 1.5f, "their crew member walked on the host (best " + best.ToString("0.0") + " m in 0.6 s)");

            // Attack: held attack swings.
            remote.ApplyRemote(Frame(Vector2.zero, c, true));
            yield return WaitUntil(() => theirs.IsSwinging, 2f, "a swing");

            // The host's own menu doesn't stop the LAN player.
            Gm.SetPaused(true);
            Assert.AreEqual(1f, Time.timeScale, "a LAN game never freezes");
            float pausedBest = 0f;
            foreach (Vector2 way in ways)
            {
                start = theirs.transform.position;
                float until = Time.time + 0.4f;
                while (Time.time < until) { remote.ApplyRemote(Frame(way, c)); yield return null; }
                pausedBest = Mathf.Max(pausedBest, Art.FlatDistance(start, theirs.transform.position));
            }
            Assert.Greater(pausedBest, 1f, "LAN players keep playing while the host's menu is open");
            Gm.SetPaused(false);
        }

        [UnityTest]
        public IEnumerator Snapshot_ShowsTheHostsCrew_OnAClient()
        {
            PlayerInputSource remote = PlayerInputSource.Remote("Bot", 77);
            yield return HostWithRemotePlayer(remote);
            CrewMember host = Gm.CrewInSlot(0);
            host.weapons.Add(GameConfig.Crowbar);
            host.weaponIndex = 1;
            host.armor = GameConfig.RiotArmor;
            host.items[2] = GameConfig.Vodka;
            host.itemVariants[2] = 3;
            host.money = 321;
            host.carriedCardboard = 2;
            host.health.invulnerable = false;
            host.health.TakeDamage(3f, null);
            host.FlashError("Item slots full (use 1-3)");
            host.Teleport(host.transform.position + new Vector3(4f, 0f, 2f));
            yield return null;

            int map = Gm.WorldMapIndex, seed = Gm.WorldSeed;
            var roster = new List<CrewIdentity>();
            foreach (CrewMember c in Gm.Crew) { c.Identity.slot = c.slot; roster.Add(c.Identity); }
            Vector3 hostPos = host.transform.position;
            byte[] snap = NetReplication.BuildSnapshot(Gm);
            Assert.Less(snap.Length, 1200, "two crew members fit in one packet");
            NetSession.Instance.Stop();

            // Now be the client: build the host's store, spawn its crew from the roster, apply the snapshot.
            Net.SetMode(NetMode.Client);
            Gm.EnterClientWorld(new WorldStart { slot = 1, mapIndex = map, seed = seed });
            Gm.ApplyCrewRoster(roster);
            Assert.AreEqual(2, Gm.Crew.Count);
            Assert.IsTrue(Gm.Crew.TrueForAll(c => c.IsReplica), "a client only shows crew members");
            Assert.AreEqual(GameState.Huddle, Gm.State);
            using (var r = new System.IO.BinaryReader(new System.IO.MemoryStream(snap)))
            {
                r.ReadByte();
                NetReplication.ApplySnapshot(Gm, r);
            }
            for (int i = 0; i < 10; i++) yield return null;

            Assert.AreEqual(GameState.Playing, Gm.State, "the host's work day is running");
            CrewMember shown = Gm.CrewInSlot(0);
            Assert.Less(Art.FlatDistance(hostPos, shown.transform.position), 0.05f, "same place");
            Assert.AreEqual(GameConfig.Crowbar, shown.CurrentWeapon);
            Assert.AreEqual(2, shown.weapons.Count);
            Assert.AreEqual(GameConfig.RiotArmor, shown.armor);
            Assert.AreEqual(GameConfig.Vodka, shown.items[2]);
            Assert.AreEqual(3, shown.itemVariants[2], "the item's variant (protocol 5)");
            Assert.IsNull(shown.items[0]);
            Assert.AreEqual(321, shown.money);
            Assert.AreEqual(2, shown.carriedCardboard);
            Assert.AreEqual(host.health.current, shown.health.current, 0.001f);
            Assert.AreEqual(77, Gm.CrewInSlot(1).money);
            Assert.AreEqual("Item slots full (use 1-3)", shown.errorText);
            Assert.IsTrue(Net.IsLocalSlot(1) && !Net.IsLocalSlot(0), "the client plays P2");

            // Clients never move crew members themselves.
            Vector3 before = shown.transform.position;
            for (int i = 0; i < 10; i++) yield return null;
            Assert.AreEqual(before, shown.transform.position);

            // A player who left the roster is removed.
            Gm.ApplyCrewRoster(roster.GetRange(0, 1));
            Assert.AreEqual(1, Gm.Crew.Count);
        }

        // ------------------------------------------------------------------ step 4: everything else

        [UnityTest]
        public IEnumerator Snapshot_ShowsTheWholeStore_OnAClient()
        {
            PlayerInputSource remote = PlayerInputSource.Remote("Bot", 77);
            yield return HostWithRemotePlayer(remote);
            Transform root = Gm.WorldRoot;
            CrewMember host = Gm.CrewInSlot(0);
            Vector3 c0 = host.transform.position;

            // One of everything a player can see.
            Enemy zombie = Enemy.Spawn(root, c0 + new Vector3(6f, 0f, 0f), GameConfig.Zombie, false);
            Enemy protester = Enemy.Spawn(root, c0 + new Vector3(-6f, 0f, 0f), GameConfig.Protester, true);
            zombie.GetComponent<Health>().TakeDamage(1f, null);
            Customer shopper = Customer.Spawn(root, c0 + new Vector3(0f, 0f, 6f), c0, c0);
            shopper.basket.Add(GameConfig.Beer);
            shopper.basketVariants.Add(2);
            ProductPallet pallet = ProductPallet.Spawn(root, c0 + new Vector3(3f, 0f, 3f));
            pallet.ReceiveHit(1f, Team.Crew, host);
            ProductBox box = ProductBox.Spawn(root, c0 + new Vector3(-3f, 0f, 3f));
            Cardboard.Spawn(root, c0 + new Vector3(-3f, 0f, -3f));
            LootDrop.Spawn(root, c0 + new Vector3(2f, 0f, -2f), LootKind.Weapon, GameConfig.FireAxe, null, null);
            LootDrop.Spawn(root, c0 + new Vector3(-2f, 0f, -2f), LootKind.Product, null, null, GameConfig.Wine, 3);
            FirePatch.Ignite(root, c0 + new Vector3(8f, 0f, 8f), host);
            Gm.Director.Trigger(NightEvent.Mist);
            Gm.Store.health = 7500f;
            ProductContainer shelf = ProductContainer.Containers[0];
            shelf.ApplyNet(5, false, 6);
            var hostUnits = new List<string>();
            for (int i = 0; i < 5; i++) { ProductDef up; byte uv; Assert.IsTrue(shelf.UnitAt(i, out up, out uv)); hostUnits.Add(up.name + uv); }
            yield return null;
            yield return null;

            int enemies = Enemy.All.Count, customers = Customer.All.Count, boxes = ProductBox.Boxes.Count;
            int pallets = ProductPallet.Pallets.Count, cardboard = Cardboard.All.Count, carts = ShoppingCart.All.Count, loot = LootDrop.All.Count;
            Assert.Greater(enemies, 2, "the mist brought beasts too");
            var hostList = new List<ChecklistItem>();
            Gm.GetChecklist(hostList);
            int map = Gm.WorldMapIndex, seed = Gm.WorldSeed;
            var roster = new List<CrewIdentity>();
            foreach (CrewMember c in Gm.Crew) { c.Identity.slot = c.slot; roster.Add(c.Identity); }
            Vector3 zombiePos = zombie.transform.position;
            // No real client is connected here, so the host drops queued lines each frame: post in the snapshot's frame.
            GameManager.Post("Smoke line for the client.");
            byte[] snap1 = NetReplication.BuildSnapshot(Gm);

            // Something leaves: the host's next snapshot says so.
            zombie.gameObject.SetActive(false);
            Object.Destroy(zombie.gameObject);
            yield return null;
            byte[] snap2 = NetReplication.BuildSnapshot(Gm);
            NetSession.Instance.Stop();

            // Be the client.
            Net.SetMode(NetMode.Client);
            Gm.EnterClientWorld(new WorldStart { slot = 1, mapIndex = map, seed = seed });
            Gm.ApplyCrewRoster(roster);
            Assert.AreEqual(0, ShoppingCart.All.Count, "a client spawns no carts of its own");
            using (var r = new System.IO.BinaryReader(new System.IO.MemoryStream(snap1))) { r.ReadByte(); NetReplication.ApplySnapshot(Gm, r); }
            yield return null;

            Assert.AreEqual(enemies, Enemy.All.Count, "enemies");
            Assert.AreEqual(customers, Customer.All.Count, "customers");
            Assert.AreEqual(boxes, ProductBox.Boxes.Count, "boxes");
            Assert.AreEqual(pallets, ProductPallet.Pallets.Count, "pallets");
            Assert.AreEqual(cardboard, Cardboard.All.Count, "cardboard");
            Assert.AreEqual(carts, ShoppingCart.All.Count, "the host's carts");
            Assert.AreEqual(loot, LootDrop.All.Count, "loot");
            Assert.AreEqual(1, FirePatch.All.Count, "fire");

            Enemy shownZombie = Enemy.All.Find(e => e.def == GameConfig.Zombie && Art.FlatDistance(e.transform.position, zombiePos) < 0.1f);
            Assert.IsNotNull(shownZombie, "the zombie, where the host has it");
            Assert.AreEqual(GameConfig.Zombie.health - 1f, shownZombie.GetComponent<Health>().current, 0.001f, "its health");
            Assert.IsTrue(Enemy.All.Exists(e => e.def == GameConfig.Protester && e.Ambusher), "an ambusher stays an ambusher");
            Customer shownShopper = Customer.All[0];
            Assert.AreEqual(shopper.shirt, shownShopper.shirt, "same shirt");
            Assert.AreEqual(shopper.skin, shownShopper.skin, "same skin");
            Assert.IsTrue(shownShopper.HasItems && shownShopper.HasLiquor, "the basket (beer) came across");
            Assert.AreEqual(2, shownShopper.BasketVariant(0), "the basket item's variant");
            Assert.AreEqual(2, ProductPallet.Pallets[0].hitsRemaining, "the pallet was hit once");
            LootDrop shownAxe = LootDrop.All.Find(l => l.kind == LootKind.Weapon);
            Assert.IsNotNull(shownAxe);
            Assert.AreEqual("Fire Axe", shownAxe.DisplayName);
            LootDrop shownWine = LootDrop.All.Find(l => l.kind == LootKind.Product);
            Assert.IsNotNull(shownWine, "the product loot");
            Assert.AreEqual(GameConfig.Wine, shownWine.product);
            Assert.AreEqual(3, shownWine.variant, "the loot's variant");
            Assert.IsTrue(Gm.Director.active.Contains(NightEvent.Mist), "the event shows on the HUD");
            Assert.IsTrue(RenderSettings.fog, "the mist rolls in for the client too");
            Assert.AreEqual(7500f, Gm.Store.health, 0.01f, "store health");
            Assert.AreEqual(5, ProductContainer.Containers[0].stock, "shelf stock");
            for (int i = 0; i < 5; i++)
            {
                ProductDef up; byte uv;
                Assert.IsTrue(ProductContainer.Containers[0].UnitAt(i, out up, out uv));
                Assert.AreEqual(hostUnits[i], up.name + uv, "shelf unit " + i + ": same product and variant");
            }
            Assert.IsTrue(Gm.Feed.Exists(f => f.text == "Smoke line for the client."), "the host's feed line");
            var clientList = new List<ChecklistItem>();
            Gm.GetChecklist(clientList);
            Assert.AreEqual(hostList.Count, clientList.Count);
            for (int i = 0; i < hostList.Count; i++)
            {
                Assert.AreEqual(hostList[i].label, clientList[i].label);
                Assert.AreEqual(hostList[i].done, clientList[i].done);
                Assert.AreEqual(hostList[i].detail, clientList[i].detail);
            }

            // Replicas don't simulate: nothing moves on its own.
            Vector3 before = shownZombie.transform.position;
            for (int i = 0; i < 20; i++) yield return null;
            Assert.Less(Art.FlatDistance(before, shownZombie.transform.position), 0.01f);

            using (var r = new System.IO.BinaryReader(new System.IO.MemoryStream(snap2))) { r.ReadByte(); NetReplication.ApplySnapshot(Gm, r); }
            yield return null;
            Assert.AreEqual(enemies - 1, Enemy.All.Count, "the zombie the host removed is gone");
            Assert.IsFalse(Enemy.All.Exists(e => e.def == GameConfig.Zombie && Art.FlatDistance(e.transform.position, zombiePos) < 0.1f));
            RenderSettings.fog = false;
        }

        [UnityTest]
        public IEnumerator Host_RelaysSoundsAndFeed_OnlyWhileSomeoneIsConnected()
        {
            Gm.OpenMultiplayer();
            yield return null;
            Assert.IsTrue(NetSession.Instance.Host("Test Store", false, ""), NetSession.Instance.LastError);
            yield return null;
            GameManager.Post("Nobody hears this.");
            Sfx.Play(SfxId.Cash);
            yield return null; // no LAN players: the host drops the queue
            byte[] snap = NetReplication.BuildSnapshot(Gm);
            NetSession.Instance.Stop();
            Net.SetMode(NetMode.Client);
            int before = Gm.Feed.Count;
            using (var r = new System.IO.BinaryReader(new System.IO.MemoryStream(snap))) { r.ReadByte(); NetReplication.ApplySnapshot(Gm, r); }
            Assert.AreEqual(before, Gm.Feed.Count, "old lines are not replayed to a player who joins later");
        }

        // ------------------------------------------------------------------ D8 / I11: shelf units only when a shelf changes

        static void SetShelf(ProductContainer shelf, int stock, byte variant)
        {
            shelf.ApplyNet(stock, true, stock);
            byte[] units = new byte[stock];
            for (int i = 0; i < stock; i++) units[i] = (byte)((NetDefs.Product(shelf.products[i % shelf.products.Length]) << 2) | variant);
            shelf.ApplyNetUnits(units, stock);
        }

        static List<string> ShelfUnits(ProductContainer shelf)
        {
            var list = new List<string> { "stock " + shelf.stock };
            for (int i = 0; i < shelf.stock; i++) { ProductDef p; byte v; list.Add(shelf.UnitAt(i, out p, out v) && p != null ? p.name + v : "-"); }
            return list;
        }

        static void ApplyOnClient(byte[] snap)
        {
            using (var r = new System.IO.BinaryReader(new System.IO.MemoryStream(snap))) { r.ReadByte(); NetReplication.ApplySnapshot(Gm, r); }
        }

        /// <summary>Host -> client: stops the host and enters its world as the LAN player in slot 1.</summary>
        static void BecomeClient()
        {
            int map = Gm.WorldMapIndex, seed = Gm.WorldSeed;
            var roster = new List<CrewIdentity>();
            foreach (CrewMember c in Gm.Crew) { c.Identity.slot = c.slot; roster.Add(c.Identity); }
            NetSession.Instance.Stop();
            Net.SetMode(NetMode.Client);
            Gm.EnterClientWorld(new WorldStart { slot = 1, mapIndex = map, seed = seed });
            Gm.ApplyCrewRoster(roster);
        }

        [UnityTest]
        public IEnumerator ShelfUnits_GoOutWhenAShelfChanges_ElseOncePerRefresh()
        {
            yield return HostWithRemotePlayer(PlayerInputSource.Remote("Bot", 77));
            List<ProductContainer> shelves = ProductContainer.Containers;
            Assert.Greater(shelves.Count, 1);
            NetReplication.BuildSnapshot(Gm);
            foreach (ProductContainer c in shelves) Assert.IsTrue(NetEntities.UnitsSentLast(c), "the first snapshot carries every shelf");

            // Nothing changes between these snapshots (no frame passes), so each shelf goes out once: its refresh.
            var sends = new Dictionary<ProductContainer, int>();
            for (int s = 0; s < GameConfig.NetShelfRefreshSnapshots; s++)
            {
                NetReplication.BuildSnapshot(Gm);
                foreach (ProductContainer c in shelves) if (NetEntities.UnitsSentLast(c)) sends[c] = (sends.ContainsKey(c) ? sends[c] : 0) + 1;
            }
            foreach (ProductContainer c in shelves)
                Assert.AreEqual(1, sends.ContainsKey(c) ? sends[c] : 0, c.displayName + ": once per refresh cycle, not in every snapshot");

            ProductContainer shelf = shelves[0];
            SetShelf(shelf, shelf.stock == 4 ? 5 : 4, 1);
            NetReplication.BuildSnapshot(Gm);
            Assert.IsTrue(NetEntities.UnitsSentLast(shelf), "a changed shelf goes out in the next snapshot");
        }

        [UnityTest]
        public IEnumerator ShelfUnits_ADroppedSnapshot_IsHealedByTheRefresh()
        {
            yield return HostWithRemotePlayer(PlayerInputSource.Remote("Bot", 77));
            ProductContainer shelf = ProductContainer.Containers[0];
            NetReplication.BuildSnapshot(Gm);
            SetShelf(shelf, 5, 2);
            yield return null;
            NetReplication.BuildSnapshot(Gm); // carries the change; the client never applies it
            Assert.IsTrue(NetEntities.UnitsSentLast(shelf));
            var later = new List<byte[]>();
            for (int s = 0; s < GameConfig.NetShelfRefreshSnapshots; s++)
            {
                yield return null; // a client ignores a snapshot that isn't newer than the last
                later.Add(NetReplication.BuildSnapshot(Gm));
            }
            List<string> hostUnits = ShelfUnits(shelf);

            BecomeClient();
            SetShelf(ProductContainer.Containers[0], 5, 0); // what the client showed before the dropped snapshot
            foreach (byte[] snap in later) ApplyOnClient(snap);
            CollectionAssert.AreEqual(hostUnits, ShelfUnits(ProductContainer.Containers[0]), "the refresh resends the units the client missed");
        }

        [UnityTest]
        public IEnumerator ShelfUnits_ALateJoiner_GetsEveryShelfInItsFirstSnapshot()
        {
            yield return HostWithRemotePlayer(PlayerInputSource.Remote("Bot", 77));
            ProductContainer shelf = ProductContainer.Containers[0];
            NetReplication.BuildSnapshot(Gm);
            SetShelf(shelf, 5, 3);
            NetReplication.BuildSnapshot(Gm); // the players already here see the change
            NetReplication.BuildSnapshot(Gm);
            yield return null;
            NetEntities.ResendAll(); // what NetSession does when someone joins
            byte[] first = NetReplication.BuildSnapshot(Gm);
            var hostUnits = new List<List<string>>();
            foreach (ProductContainer c in ProductContainer.Containers)
            {
                Assert.IsTrue(NetEntities.UnitsSentLast(c), c.displayName + ": a joiner needs every shelf");
                hostUnits.Add(ShelfUnits(c));
            }

            BecomeClient();
            SetShelf(ProductContainer.Containers[0], 5, 0);
            ApplyOnClient(first);
            Assert.AreEqual(hostUnits.Count, ProductContainer.Containers.Count);
            for (int i = 0; i < hostUnits.Count; i++)
                CollectionAssert.AreEqual(hostUnits[i], ShelfUnits(ProductContainer.Containers[i]), "shelf " + i);
        }

        // ------------------------------------------------------------------ step 5: leaving and winning

        [UnityTest]
        public IEnumerator LanPlayerLeavingMidDay_GoesDown_AndFreesTheSlotAtTheNextHuddle()
        {
            PlayerInputSource remote = PlayerInputSource.Remote("Bot", 77);
            yield return HostWithRemotePlayer(remote);
            CrewMember theirs = Gm.CrewInSlot(1);
            Assert.IsTrue(theirs.IsAlive);

            Gm.RemoveRemotePlayer(remote);
            yield return null;
            Assert.IsFalse(theirs.IsAlive, "their crew member goes down where it stands");
            Assert.AreEqual(2, Gm.JoinedInputs.Count, "slots don't shift during the day");
            Assert.IsTrue(Gm.CrewInSlot(0).IsAlive, "the host plays on");
            Assert.AreEqual(GameState.Playing, Gm.State);

            Gm.GoToHuddle();
            yield return null;
            Assert.AreEqual(1, Gm.JoinedInputs.Count, "the next huddle frees their slot");
            Assert.AreEqual(1, Gm.Crew.Count);
        }

        [UnityTest]
        public IEnumerator Win_SavesEachPlayersSalary_OnTheirOwnPc()
        {
            int savedP1 = SaveData.LoadMoney(0), savedP2 = SaveData.LoadMoney(1), savedFunds = SaveData.LoadStoreFunds();
            try
            {
                PlayerInputSource remote = PlayerInputSource.Remote("Bot", 77);
                yield return HostWithRemotePlayer(remote);
                CrewMember theirs = Gm.CrewInSlot(1);
                Assert.AreEqual(77, theirs.money);
                SaveData.SaveMoney(1, 5); // this PC's own P2 save
                Gm.SetWorkDayForReview(3);

                typeof(GameManager).GetMethod("Victory", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(Gm, null);
                Assert.AreEqual(GameState.Victory, Gm.State);
                Assert.AreEqual(77 + Difficulty.Salary(3), theirs.money, "the LAN player earned their (work day 3) salary");
                Assert.AreEqual(5, SaveData.LoadMoney(1), "the host never writes a LAN player's money into its own save slots");

                int map = Gm.WorldMapIndex, seed = Gm.WorldSeed;
                var roster = new List<CrewIdentity>();
                foreach (CrewMember c in Gm.Crew) { c.Identity.slot = c.slot; roster.Add(c.Identity); }
                byte[] snap = NetReplication.BuildSnapshot(Gm);
                NetSession.Instance.Stop();

                // On the LAN player's PC: their money is saved in their own P1 slot.
                SaveData.SaveMoney(0, 0);
                Net.SetMode(NetMode.Client);
                Gm.EnterClientWorld(new WorldStart { slot = 1, mapIndex = map, seed = seed });
                Gm.ApplyCrewRoster(roster);
                using (var r = new System.IO.BinaryReader(new System.IO.MemoryStream(snap))) { r.ReadByte(); NetReplication.ApplySnapshot(Gm, r); }
                Assert.AreEqual(GameState.Victory, Gm.State);
                Assert.AreEqual(77 + Difficulty.Salary(3), SaveData.LoadMoney(0), "saved on their own PC");
                StringAssert.Contains("SURVIVED", Gm.EndReason);
                Assert.AreEqual(3, Gm.WorkDay, "the client shows the host's work day");
            }
            finally
            {
                SaveData.SaveMoney(0, savedP1);
                SaveData.SaveMoney(1, savedP2);
                SaveData.SaveStoreFunds(savedFunds);
            }
        }

        [UnityTest]
        public IEnumerator OfflinePlay_IsUnchanged()
        {
            Gm.GoToHuddle();
            yield return null;
            Assert.AreEqual(NetMode.Offline, Net.Mode);
            Assert.AreEqual(0, Gm.WorldSeed, "offline builds without a LAN seed, exactly as before");
            Assert.AreEqual(1, Gm.Crew.Count);
            Gm.StartWorkDay();
            Gm.SetPaused(true);
            Assert.AreEqual(0f, Time.timeScale, "offline pause still freezes the game");
            Gm.SetPaused(false);
            Assert.AreEqual(1f, Time.timeScale);
        }
    }
}
