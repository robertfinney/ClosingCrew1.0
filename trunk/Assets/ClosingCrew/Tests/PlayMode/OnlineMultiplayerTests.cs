using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Multiplayer;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ClosingCrew.Tests
{
    /// <summary>
    /// Online multiplayer (Unity Relay + Sessions), the kind that also works in the WebGL build: how a lobby is
    /// described in its session properties, the browser build's menu (online only), and a live host through Relay.
    /// The live test needs an internet connection and Relay + Lobby enabled on the project's Unity Cloud project;
    /// without them it is inconclusive (with the reason), not failed.
    /// </summary>
    public class OnlineMultiplayerTests
    {
        const string ScenePath = "Assets/ClosingCrew/Scenes/ClosingCrew.unity";
        const string SceneName = "ClosingCrew";

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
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
            NetSession.ForceNoLan = false;
            if (NetSession.Instance != null) NetSession.Instance.Stop();
            if (GameManager.Instance != null) Object.Destroy(GameManager.Instance.gameObject);
            yield return null;
            yield return null;
            Net.ResetStatics();
        }

        static IEnumerator WaitUntil(System.Func<bool> condition, float seconds, string what)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail("Timed out waiting for: " + what);
                yield return null;
            }
        }

        [Test]
        public void OnlineLobby_PropertiesCarryTheBrowseColumns()
        {
            LobbyBeacon b = new LobbyBeacon { name = "Night Shift", isPrivate = true, players = 3, open = false };
            Dictionary<string, SessionProperty> props = OnlineLobby.Properties(b);
            LanLobby row = OnlineLobby.FromSession("session-123", "Night Shift", 4, 1, props);
            Assert.IsTrue(row.online);
            Assert.AreEqual("session-123", row.address, "an online row joins by session id");
            Assert.AreEqual("Night Shift", row.beacon.name);
            Assert.AreEqual(GameConfig.NetProtocolVersion, row.beacon.version);
            Assert.IsTrue(row.beacon.isPrivate);
            Assert.IsFalse(row.beacon.open);
            Assert.AreEqual(3, row.beacon.players);
            Assert.AreEqual(4, row.beacon.maxPlayers);
        }

        [Test]
        public void OnlineLobby_WithoutPropertiesFallsBackSafely()
        {
            LanLobby row = OnlineLobby.FromSession("id", null, 4, 3, null);
            Assert.AreEqual("", row.beacon.name);
            Assert.AreEqual(1, row.beacon.players, "players from the session's free slots");
            Assert.AreNotEqual(GameConfig.NetProtocolVersion, row.beacon.version, "unknown version: shown as 'Other version', not joinable");
            Assert.IsTrue(row.beacon.open);
            Assert.IsFalse(row.beacon.isPrivate);
        }

        [Test]
        public void BrowserBuild_HasNoLan()
        {
            Assert.IsTrue(NetSession.LanAvailable, "the editor / Windows build keeps LAN");
            NetSession.ForceNoLan = true;
            Assert.IsFalse(NetSession.LanAvailable);
        }

        [Test]
        public void JoinByCode_NeedsACode()
        {
            NetSession ns = NetSession.Get();
            ns.JoinOnline("   ", "");
            Assert.AreEqual(NetSession.Status.Idle, ns.State);
            StringAssert.Contains("join code", ns.LastError);
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator HostOnline_OpensTheHuddleWithAJoinCode_OverRelayWebSockets()
        {
            NetSession ns = NetSession.Get();
            ns.HostOnline("Online Test Store", false, "");
            Assert.AreEqual(NetSession.Status.Connecting, ns.State);
            Assert.IsTrue(ns.IsOnline);
            yield return WaitUntil(() => ns.State != NetSession.Status.Connecting, 60f, "the online host to start or fail");
            if (ns.State != NetSession.Status.Hosting)
                Assert.Inconclusive("Online hosting unavailable here (internet, or Relay/Lobby not enabled on the Unity Cloud project): " + ns.LastError);

            Assert.IsTrue(Net.IsHost);
            Assert.AreEqual(GameState.Huddle, GameManager.Instance.State, "hosting opens the team huddle");
            Assert.IsFalse(string.IsNullOrEmpty(ns.JoinCode), "a join code to share");
            NetworkManager nm = Object.FindAnyObjectByType<NetworkManager>();
            Assert.IsNotNull(nm);
            Assert.IsTrue(nm.IsListening && nm.IsHost);
            Assert.IsTrue(nm.GetComponent<UnityTransport>().UseWebSockets, "Relay over WebSockets, the protocol a browser can use");

            // The session is listed for BROWSE ONLINE GAMES.
            ns.StartBrowsingOnline();
            string code = ns.JoinCode;
            yield return WaitUntil(() => ns.OnlineBrowser != null && !ns.OnlineBrowser.Searching, 30f, "the online lobby list");
            Assert.IsNull(ns.OnlineBrowser.Error, ns.OnlineBrowser.Error);
            LanLobby mine = ns.OnlineBrowser.Lobbies.Find(l => l.beacon.name == "Online Test Store");
            Assert.IsNotNull(mine, "the hosted game is in the online list");
            Assert.AreEqual(GameConfig.NetProtocolVersion, mine.beacon.version);
            Assert.IsTrue(mine.beacon.open, "joinable from the huddle");

            ns.Stop();
            Assert.AreEqual(NetSession.Status.Idle, ns.State);
            Assert.IsFalse(ns.IsOnline);
            yield return new WaitForSecondsRealtime(2f); // let the session delete finish
            Debug.Log("[Online] hosted and listed session " + code);
        }
    }
}
