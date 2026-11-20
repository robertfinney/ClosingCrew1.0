using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ClosingCrew.Tests
{
    /// <summary>
    /// The name typed in the CharacterEditor (saved with the look) is shown above the crew member's head in the game;
    /// without a name the tag stays P1-P4. A LAN player's name comes with the look from their own PC.
    /// </summary>
    public class CrewNameTests
    {
        const string ScenePath = "Assets/ClosingCrew/Scenes/ClosingCrew.unity";
        const string SceneName = "ClosingCrew";
        const string Key = "ClosingCrew.P0.appearance";
        string savedLook;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            savedLook = PlayerPrefs.GetString(Key, null);
            Time.timeScale = 1f;
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#else
            yield return SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Single);
#endif
            yield return null;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (savedLook == null) PlayerPrefs.DeleteKey(Key);
            else PlayerPrefs.SetString(Key, savedLook);
            PlayerPrefs.Save();
            if (GameManager.Instance != null) Object.Destroy(GameManager.Instance.gameObject);
            yield return null;
            Scene empty = SceneManager.CreateScene("CrewNameTests_Empty_" + Time.frameCount);
            SceneManager.SetActiveScene(empty);
            Scene store = SceneManager.GetSceneByName(SceneName);
            if (store.IsValid() && store.isLoaded) yield return SceneManager.UnloadSceneAsync(store);
        }

        static GameManager Gm { get { return GameManager.Instance; } }

        [UnityTest]
        public IEnumerator SavedName_IsShownAboveTheCrewMember()
        {
            CharacterAppearance look = CharacterAppearance.Presets[2].Clone();
            look.characterName = "Dana Ruiz";
            look.Save(0); // what Save & Apply does in the CharacterEditor
            Gm.GoToHuddle();
            yield return null;
            CrewMember p1 = Gm.CrewInSlot(0);
            Assert.AreEqual("Dana Ruiz", p1.CharacterName);
            Assert.AreEqual("Dana Ruiz", p1.TagName, "the name above the head");
            Assert.AreEqual("P1", p1.DisplayName, "the slot name stays for the feed and cards");
        }

        [UnityTest]
        public IEnumerator NoName_ShowsTheSlot()
        {
            PlayerPrefs.DeleteKey(Key);
            Gm.GoToHuddle();
            yield return null;
            Assert.AreEqual("", Gm.CrewInSlot(0).CharacterName);
            Assert.AreEqual("P1", Gm.CrewInSlot(0).TagName);
        }

        [UnityTest]
        public IEnumerator LanPlayersName_ComesWithTheirLook()
        {
            Gm.GoToHuddle();
            yield return null;
            CharacterAppearance theirs = CharacterAppearance.Presets[1].Clone();
            theirs.characterName = "Remote Rita";
            CrewIdentity id = new CrewIdentity { slot = 1, details = new CrewDetails(), appearanceJson = JsonUtility.ToJson(theirs), money = 5 };
            CrewMember p2 = CrewMember.Spawn(Gm.WorldRoot, Vector3.zero, 1, null, id);
            Assert.AreEqual("Remote Rita", p2.TagName);

            // The roster a LAN client receives carries the same look, so every PC shows the name.
            var roster = new System.Collections.Generic.List<CrewIdentity> { id };
            using (var r = new System.IO.BinaryReader(new System.IO.MemoryStream(CrewIdentity.EncodeRoster(roster))))
            {
                r.ReadByte();
                CrewIdentity received = CrewIdentity.DecodeRoster(r)[0];
                CrewMember shown = CrewMember.Spawn(Gm.WorldRoot, Vector3.zero, 1, null, received);
                Assert.AreEqual("Remote Rita", shown.TagName);
            }
        }
    }
}
