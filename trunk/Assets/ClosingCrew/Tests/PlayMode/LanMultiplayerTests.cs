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
