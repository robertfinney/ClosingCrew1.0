using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ClosingCrew.Tests
{
    /// <summary>
    /// The character roster: SINGLEPLAYER / MULTIPLAYER (LAN) open it; it lists the saved crew members (headshot + name)
    /// with CREATE NEW, DELETE, PROCEED and BACK, previews the selected one, and EXPORT in the Character Editor adds to it.
    /// </summary>
    public class RosterTests
    {
        const string ScenePath = "Assets/ClosingCrew/Scenes/ClosingCrew.unity";
        const string SceneName = "ClosingCrew";
        const string RosterKey = "ClosingCrew.Roster";
        const string SlotKey = "ClosingCrew.P0.appearance";
        string savedRoster, savedSlot;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            savedRoster = PlayerPrefs.GetString(RosterKey, null);
            savedSlot = PlayerPrefs.GetString(SlotKey, null);
            PlayerPrefs.DeleteKey(RosterKey);
            PlayerPrefs.DeleteKey(SlotKey);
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
            if (savedRoster == null) PlayerPrefs.DeleteKey(RosterKey); else PlayerPrefs.SetString(RosterKey, savedRoster);
            if (savedSlot == null) PlayerPrefs.DeleteKey(SlotKey); else PlayerPrefs.SetString(SlotKey, savedSlot);
            PlayerPrefs.Save();
            CharacterRoster.ResetStatics();
            if (GameManager.Instance != null) Object.Destroy(GameManager.Instance.gameObject);
            yield return null;
            Scene empty = SceneManager.CreateScene("RosterTests_Empty_" + Time.frameCount);
            SceneManager.SetActiveScene(empty);
            Scene store = SceneManager.GetSceneByName(SceneName);
            if (store.IsValid() && store.isLoaded) yield return SceneManager.UnloadSceneAsync(store);
        }

        static GameManager Gm { get { return GameManager.Instance; } }
        static Button Btn(string name) { return Gm.Roster.transform.Find(name).GetComponent<Button>(); }
        static Transform List { get { return Gm.Roster.transform.Find("Roster/Viewport/Content"); } }
        static string Shown { get { return Gm.Roster.transform.Find("Name").GetComponent<Text>().text; } }

        static CharacterAppearance Look(int preset, string name)
        {
            CharacterAppearance a = CharacterAppearance.Presets[preset].Clone();
            a.characterName = name;
            return a;
        }

        [UnityTest]
        public IEnumerator EmptyRoster_ShowsCreateNew_AndCantProceed()
        {
            Gm.OpenRoster(false);
            yield return null;
            Assert.AreEqual(GameState.Roster, Gm.State);
            Assert.IsTrue(Gm.Roster.gameObject.activeInHierarchy);
            Assert.AreEqual(0, List.childCount);
            Assert.IsFalse(Btn("Proceed").interactable, "nobody to proceed with");
            Assert.IsFalse(Btn("Delete").interactable);
            Assert.IsTrue(Gm.Roster.transform.Find("PreviewFrame/Empty").gameObject.activeSelf);
        }

        [UnityTest]
        public IEnumerator Roster_ListsCrewMembers_WithHeadshotsAndNames_AndPreviewsTheFirst()
        {
            CharacterRoster.Add(Look(0, "Dana Ruiz"));
            CharacterRoster.Add(Look(2, "Mae Okafor"));
            Gm.OpenRoster(false);
            yield return null;
            Assert.AreEqual(2, List.childCount);
            for (int i = 0; i < 2; i++)
            {
                Transform entry = List.GetChild(i);
                Assert.IsNotNull(entry.GetComponent<Button>(), "each crew member is a button");
                Transform shot = entry.Find("Headshot");
                Assert.IsNotNull(shot, "with a headshot");
                Assert.IsNotNull(shot.GetComponent<RectMask2D>());
                Assert.Greater(shot.GetComponentsInChildren<Image>().Length, 3, "the headshot is drawn from the character's parts");
                Assert.AreEqual(0, shot.GetComponentsInChildren<Canvas>(true).Length, "flattened, so the list clips it");
                Text name = entry.Find("Name").GetComponent<Text>();
                Assert.Greater(name.rectTransform.anchoredPosition.x, shot.GetComponent<RectTransform>().anchoredPosition.x, "the name is right of the headshot");
            }
            Assert.AreEqual("Dana Ruiz", List.GetChild(0).Find("Name").GetComponent<Text>().text);
            Assert.AreEqual("Mae Okafor", List.GetChild(1).Find("Name").GetComponent<Text>().text);
            Assert.AreEqual(0, CharacterRoster.SelectedIndex, "the first crew member is selected");
            Assert.AreEqual("Dana Ruiz", Shown, "and previewed");
            Assert.IsTrue(Btn("Proceed").interactable);

            List.GetChild(1).GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(1, CharacterRoster.SelectedIndex);
            Assert.AreEqual("Mae Okafor", Shown);
            UICharacterPreview big = Gm.Roster.transform.Find("PreviewFrame/Preview").GetComponent<UICharacterPreview>();
            Assert.AreEqual("hair_afro", big.Part("HairFront").sprite.name, "the preview wears the selected look");
        }

        [UnityTest]
        public IEnumerator Delete_AsksOnce_ThenRemovesTheSelectedCrewMember()
        {
            CharacterRoster.Add(Look(0, "Dana Ruiz"));
            CharacterRoster.Add(Look(2, "Mae Okafor"));
            Gm.OpenRoster(false);
            yield return null;
            Btn("Delete").onClick.Invoke();
            Assert.AreEqual(2, CharacterRoster.Count, "the first click only asks");
            Assert.IsTrue(Gm.Roster.DeleteArmed);
            Assert.AreEqual("CONFIRM DELETE", Btn("Delete").GetComponentInChildren<Text>().text);
            Btn("Delete").onClick.Invoke();
            yield return null;
            Assert.AreEqual(1, CharacterRoster.Count);
            Assert.AreEqual("Mae Okafor", CharacterRoster.Get(0).characterName);
            Assert.AreEqual(1, List.childCount);
            Assert.AreEqual("Mae Okafor", Shown);
        }

        [UnityTest]
        public IEnumerator CreateNew_OpensTheEditor_AndExportAddsToTheRoster()
        {
            CharacterRoster.Add(Look(0, "Dana Ruiz"));
            Gm.OpenRoster(true);
            yield return null;
            Btn("CreateNew").onClick.Invoke();
            yield return null;
            Assert.AreEqual(GameState.CharacterCreator, Gm.State);
            CharacterEditor e = Gm.MenuEditor;
            e.nameField.text = "New Hire";
            e.transform.Find("SaveAndApply").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(2, CharacterRoster.Count, "EXPORT adds a new crew member");
            e.transform.Find("Close").GetComponent<Button>().onClick.Invoke();
            yield return null;
            Assert.AreEqual(GameState.Roster, Gm.State, "CLOSE returns to the roster");
            Assert.IsTrue(Gm.Roster.Multiplayer, "still the multiplayer roster");
            Assert.AreEqual(2, List.childCount, "a new selectable crew member button");
            Assert.AreEqual("New Hire", List.GetChild(1).Find("Name").GetComponent<Text>().text);
            Assert.AreEqual("New Hire", Shown, "the new hire is selected");
        }

        [UnityTest]
        public IEnumerator Proceed_Singleplayer_GoesToTheTeamHuddle_AsTheSelectedCrewMember()
        {
            CharacterRoster.Add(Look(0, "Dana Ruiz"));
            CharacterRoster.Add(Look(2, "Mae Okafor"));
            Gm.OpenRoster(false);
            yield return null;
            List.GetChild(1).GetComponent<Button>().onClick.Invoke();
            Btn("Proceed").onClick.Invoke();
            yield return null;
            Assert.AreEqual(GameState.Huddle, Gm.State, "the team huddle, where gamepads join (local co-op)");
            Assert.AreEqual("Mae Okafor", Gm.CrewInSlot(0).TagName);
            Assert.AreEqual(HairStyle.Afro, Gm.CrewInSlot(0).Body.rig.appearance.hairStyle);
            Assert.IsFalse(Gm.Roster.gameObject.activeInHierarchy);
            Gm.StartWorkDay(); // START WORK DAY in the huddle
            yield return null;
            Assert.AreEqual(GameState.Playing, Gm.State);
            Assert.AreEqual("Mae Okafor", Gm.CrewInSlot(0).TagName);
        }

        [UnityTest]
        public IEnumerator Proceed_Multiplayer_OpensTheLanMenu_AndItsBackReturnsToTheRoster()
        {
            CharacterRoster.Add(Look(3, "Lan Player"));
            Gm.OpenRoster(true);
            yield return null;
            Btn("Proceed").onClick.Invoke();
            yield return null;
            Assert.AreEqual(GameState.Multiplayer, Gm.State, "HOST GAME / BROWSE / JOIN BY IP / BACK");
            CharacterAppearance p1;
            Assert.IsTrue(CharacterAppearance.TryLoad(0, out p1));
            Assert.AreEqual("Lan Player", p1.characterName, "the crew member a LAN game sends");
            Gm.OpenRoster(true); // the multiplayer menu's BACK
            yield return null;
            Assert.AreEqual(GameState.Roster, Gm.State);
            Assert.IsTrue(Gm.Roster.Multiplayer);
            Assert.AreEqual("Lan Player", Shown);
        }

        [UnityTest]
        public IEnumerator Back_ReturnsToTheMainMenu()
        {
            Gm.OpenRoster(false);
            yield return null;
            Btn("Back").onClick.Invoke();
            yield return null;
            Assert.AreEqual(GameState.MainMenu, Gm.State);
            Assert.IsFalse(Gm.Roster.gameObject.activeInHierarchy);
        }

        [Test]
        public void ExistingSavedCharacter_BecomesTheFirstRosterEntry()
        {
            CharacterAppearance old = Look(4, "From Before");
            old.Save(0);
            CharacterRoster.ResetStatics();
            Assert.AreEqual(1, CharacterRoster.Count);
            Assert.AreEqual("From Before", CharacterRoster.Get(0).characterName);
        }
    }
}
