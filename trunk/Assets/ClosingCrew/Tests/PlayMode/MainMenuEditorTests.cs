using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ClosingCrew.Tests
{
    /// <summary>
    /// The main menu's CHARACTER EDITOR is the CharacterEditor prefab from the CharacterReview scene: one new character
    /// at a time (no P1-P4 choice), EXPORT saves it as P1's crew member, CLOSE returns to the main menu.
    /// </summary>
    public class MainMenuEditorTests
    {
        const string ScenePath = "Assets/ClosingCrew/Scenes/ClosingCrew.unity";
        const string SceneName = "ClosingCrew";
        const string Key = "ClosingCrew.P0.appearance";
        const string RosterKey = "ClosingCrew.Roster";
        string savedLook, savedRoster;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            savedLook = PlayerPrefs.GetString(Key, null);
            savedRoster = PlayerPrefs.GetString(RosterKey, null);
            PlayerPrefs.DeleteKey(RosterKey);
            CharacterRoster.ResetStatics();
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
            if (savedRoster == null) PlayerPrefs.DeleteKey(RosterKey);
            else PlayerPrefs.SetString(RosterKey, savedRoster);
            CharacterRoster.ResetStatics();
            PlayerPrefs.Save();
            if (GameManager.Instance != null) Object.Destroy(GameManager.Instance.gameObject);
            yield return null;
            Scene empty = SceneManager.CreateScene("MainMenuEditorTests_Empty_" + Time.frameCount);
            SceneManager.SetActiveScene(empty);
            Scene store = SceneManager.GetSceneByName(SceneName);
            if (store.IsValid() && store.isLoaded) yield return SceneManager.UnloadSceneAsync(store);
        }

        static GameManager Gm { get { return GameManager.Instance; } }

        [UnityTest]
        public IEnumerator CharacterEditorButton_OpensTheCharacterReviewEditor_OnOneNewCharacter()
        {
            CharacterAppearance old = CharacterAppearance.Presets[3].Clone();
            old.characterName = "Old Name";
            old.Save(0);

            Gm.OpenCharacterCreator();
            yield return null;
            Assert.AreEqual(GameState.CharacterCreator, Gm.State);
            CharacterEditor e = Gm.MenuEditor;
            Assert.IsNotNull(e, "the CharacterEditor prefab is registered for the game (Resources/CrewPrefabSet)");
            Assert.IsTrue(e.gameObject.activeInHierarchy);
            Assert.AreEqual(6, e.submenus.Count, "the same editor: every submenu");
            Assert.Greater(e.options.Count, 40, "with its preview buttons");
            Assert.IsNotNull(e.preview, "and its character preview");
            Assert.AreEqual(0, e.playerSlot);
            Assert.AreEqual("", e.appearance.characterName, "a new character, not the saved one");
            Assert.IsTrue(e.appearance.SameAs(NewCharacter()), "starts from the default look");

            foreach (Text t in e.GetComponentsInChildren<Text>(true))
                for (int p = 1; p <= GameConfig.MaxPlayers; p++)
                    Assert.AreNotEqual("P" + p, t.text.Trim(), "no P1-P4 choice in the Character Editor");
            Assert.AreEqual("EXPORT", e.transform.Find("SaveAndApply").GetComponentInChildren<Text>(true).text);

            // Make the character and export it.
            e.nameField.text = "Mae Okafor";
            e.options.Find(o => o.category == CharacterEditor.Category.HairStyle && o.value == (int)HairStyle.Mohawk).button.onClick.Invoke();
            e.options.Find(o => o.category == CharacterEditor.Category.Body && o.value == (int)BodyType.Female).button.onClick.Invoke();
            int before = CharacterRoster.Count;
            e.transform.Find("SaveAndApply").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(before + 1, CharacterRoster.Count, "EXPORT adds the character to the roster");
            CharacterAppearance saved = CharacterRoster.Selected;
            Assert.AreEqual("Mae Okafor", saved.characterName);
            Assert.AreEqual(HairStyle.Mohawk, saved.hairStyle);
            Assert.AreEqual(BodyType.Female, saved.body);
            e.transform.Find("SaveAndApply").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(before + 1, CharacterRoster.Count, "exporting again updates the same roster entry");

            // CLOSE goes back to the main menu.
            e.transform.Find("Close").GetComponent<Button>().onClick.Invoke();
            yield return null;
            Assert.AreEqual(GameState.MainMenu, Gm.State);
            Assert.IsFalse(e.gameObject.activeInHierarchy);

            // Picked from the roster, the exported character is the one P1 plays.
            Gm.OpenRoster(false);
            yield return null;
            Gm.Roster.Select(CharacterRoster.Count - 1); // the roster opens on its first entry; pick the new one
            Gm.ProceedFromRoster();
            yield return null;
            Assert.AreEqual("Mae Okafor", Gm.CrewInSlot(0).TagName);
            Assert.AreEqual(HairStyle.Mohawk, Gm.CrewInSlot(0).Body.rig.appearance.hairStyle);
            Gm.OpenMainMenu();
            yield return null;

            // Opening it again starts another new character.
            Gm.OpenCharacterCreator();
            yield return null;
            Assert.AreSame(e, Gm.MenuEditor, "one editor, reused");
            Assert.AreEqual("", e.appearance.characterName);
            Assert.AreEqual("", e.nameField.text);
        }

        [UnityTest]
        public IEnumerator LeavingTheScreen_HidesTheEditor()
        {
            Gm.OpenCharacterCreator();
            yield return null;
            CharacterEditor e = Gm.MenuEditor;
            Assert.IsTrue(e.gameObject.activeInHierarchy);
            Gm.OpenHowToPlay();
            yield return null;
            Assert.IsFalse(e.gameObject.activeInHierarchy, "the canvas never covers another screen");
        }

        static CharacterAppearance NewCharacter()
        {
            CharacterAppearance a = CharacterAppearance.Presets[0].Clone();
            a.characterName = "";
            return a;
        }
    }
}
