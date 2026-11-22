using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ClosingCrew.Tests
{
    /// <summary>
    /// Style Guide pipeline (Documentation/Agents/28-30): the code-drawn UI skin, fonts, HUD portraits, event banner
    /// text and the review hooks.
    /// </summary>
    public class StyleGuideTests
    {
        const string ScenePath = "Assets/ClosingCrew/Scenes/ClosingCrew.unity";
        const string SceneName = "ClosingCrew";

        [UnitySetUp]
        public IEnumerator SetUp()
        {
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
            if (GameManager.Instance != null) Object.Destroy(GameManager.Instance.gameObject);
            yield return null;
            Scene empty = SceneManager.CreateScene("StyleGuideTests_Empty_" + Time.frameCount);
            SceneManager.SetActiveScene(empty);
            Scene store = SceneManager.GetSceneByName(SceneName);
            if (store.IsValid() && store.isLoaded) yield return SceneManager.UnloadSceneAsync(store);
        }

        [Test]
        public void FontsAlwaysResolve()
        {
            Assert.IsNotNull(UiSkin.TitleFont, "title font");
            Assert.IsNotNull(UiSkin.GameOverFont, "game over font");
            Assert.IsNotNull(UiSkin.BodyFont, "body font");
            Assert.IsNotNull(UiSkin.BodyBoldFont, "bold font");
        }

        [Test]
        public void StyleGuideFontFilesAreUsed()
        {
            Assert.IsTrue(UiSkin.HasStyleFonts, "font files in Art/Fonts/Resources/UiFonts");
            Assert.AreEqual("Kingthings Serifique", UiSkin.TitleFont.name);
            Assert.AreEqual("BLOODY", UiSkin.GameOverFont.name);
            Assert.AreEqual("PTSerif-Regular", UiSkin.BodyFont.name);
            Assert.AreEqual("PTSerif-Bold", UiSkin.BodyBoldFont.name);
        }

        [Test]
        public void EveryEventHasABannerTitleAndAQuotedFlavourLine()
        {
            foreach (NightEvent e in System.Enum.GetValues(typeof(NightEvent)))
            {
                Assert.IsFalse(string.IsNullOrEmpty(GameConfig.EventTitle(e)), e + " title");
                string d = GameConfig.EventDescription(e);
                Assert.IsTrue(d.StartsWith("“") && d.EndsWith("”"), e + " flavour line is in quotation marks: " + d);
            }
            Assert.AreEqual("“The fog has teeth tonight. Keep the doors closed...”", GameConfig.EventDescription(NightEvent.Mist));
        }

        [Test]
        public void ButtonSetsAreNineSlicedForAnySize()
        {
            foreach (UiButtonSet set in System.Enum.GetValues(typeof(UiButtonSet)))
            {
                Sprite s = UiSkin.FrameSprite(set);
                Assert.IsNotNull(s, set + " sprite");
                Assert.Greater(s.border.x, 0f, set + " has a 9-slice border");
            }
            foreach (UiTone t in System.Enum.GetValues(typeof(UiTone)))
                Assert.AreNotEqual(UiSkin.Rule(t), UiSkin.Body(t), t + " has distinct rule and fill");
        }

        [UnityTest]
        public IEnumerator EventBannerTextShrinksToFitFourEvents()
        {
            yield return null;
            GUIStyle style = new GUIStyle { font = UiSkin.BodyBoldFont, fontSize = 34, alignment = TextAnchor.MiddleCenter };
            Rect r = new Rect(0, 0, 340, 60);
            int one = UiSkin.FitSize("THE MIST", style, r, 34);
            int four = UiSkin.FitSize("THE MIST\nZOMBIE OUTBREAK\nEF4 TORNADO\nGROCERY WAR", style, r, 34);
            Assert.Less(four, one, "more event lines use a smaller size in the same banner");
            style.fontSize = four;
            Vector2 size = style.CalcSize(new GUIContent("THE MIST\nZOMBIE OUTBREAK\nEF4 TORNADO\nGROCERY WAR"));
            Assert.LessOrEqual(size.x, r.width + 0.5f);
            Assert.LessOrEqual(size.y, r.height + 2f);
        }

        [UnityTest]
        public IEnumerator PortraitRendersForASavedLook()
        {
            string json = JsonUtility.ToJson(CharacterAppearance.Presets[0]);
            Assert.IsNull(HudPortraits.Get(json), "queued on first request, not rendered inside OnGUI");
            Texture t = null;
            for (int i = 0; i < 10 && t == null; i++) { yield return null; t = HudPortraits.Get(json); }
            Assert.IsNotNull(t, "portrait rendered within a few frames");
            Assert.AreEqual(192, t.width);
            Assert.AreSame(t, HudPortraits.Get(json), "cached, not re-rendered");
        }

        [UnityTest]
        public IEnumerator RosterGetsStyleFrames()
        {
            GameManager.Instance.OpenRoster(false);
            yield return null;
            Assert.IsNotNull(GameManager.Instance.Roster);
            Button proceed = GameManager.Instance.Roster.transform.Find("Proceed").GetComponent<Button>();
            Assert.IsNotNull(proceed.transform.Find(UiSkin.FrameName), "PROCEED has the menu-set frame");
            foreach (Text t in GameManager.Instance.Roster.GetComponentsInChildren<Text>(true))
                Assert.IsTrue(t.font == UiSkin.BodyFont || t.font == UiSkin.BodyBoldFont, t.name + " uses PT Serif");
        }

        [UnityTest]
        public IEnumerator ReviewHooksReachNightAndGameOver()
        {
            GameManager gm = GameManager.Instance;
            gm.GoToHuddle();
            yield return null;
            gm.StartWorkDay();
            gm.SetDayElapsedForReview(GameConfig.DaytimeLength + 1f);
            yield return null;
            yield return null;
            Assert.AreEqual(DayPhase.Nighttime, gm.Phase);
            gm.ForceDefeatForReview("test");
            Assert.AreEqual(GameState.Defeat, gm.State);
        }
    }
}
