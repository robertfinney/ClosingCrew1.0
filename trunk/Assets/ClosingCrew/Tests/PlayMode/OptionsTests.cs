using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ClosingCrew.Tests
{
    /// <summary>
    /// Main menu OPTIONS: a master volume (everything the game plays) and a sound effects volume (Sfx only), saved in
    /// PlayerPrefs and applied at startup.
    /// </summary>
    public class OptionsTests
    {
        const string ScenePath = "Assets/ClosingCrew/Scenes/ClosingCrew.unity";
        const string SceneName = "ClosingCrew";
        const string MasterKey = "ClosingCrew.Options.MasterVolume";
        const string SfxKey = "ClosingCrew.Options.SfxVolume";
        const string MusicKey = "ClosingCrew.Options.MusicVolume";
        float? savedMaster, savedSfx, savedMusic;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            savedMaster = PlayerPrefs.HasKey(MasterKey) ? PlayerPrefs.GetFloat(MasterKey) : (float?)null;
            savedSfx = PlayerPrefs.HasKey(SfxKey) ? PlayerPrefs.GetFloat(SfxKey) : (float?)null;
            savedMusic = PlayerPrefs.HasKey(MusicKey) ? PlayerPrefs.GetFloat(MusicKey) : (float?)null;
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
            if (savedMaster.HasValue) PlayerPrefs.SetFloat(MasterKey, savedMaster.Value); else PlayerPrefs.DeleteKey(MasterKey);
            if (savedSfx.HasValue) PlayerPrefs.SetFloat(SfxKey, savedSfx.Value); else PlayerPrefs.DeleteKey(SfxKey);
            if (savedMusic.HasValue) PlayerPrefs.SetFloat(MusicKey, savedMusic.Value); else PlayerPrefs.DeleteKey(MusicKey);
            PlayerPrefs.Save();
            GameSettings.ResetStatics();
            AudioListener.volume = 1f;
            if (GameManager.Instance != null) Object.Destroy(GameManager.Instance.gameObject);
            yield return null;
            Scene empty = SceneManager.CreateScene("OptionsTests_Empty_" + Time.frameCount);
            SceneManager.SetActiveScene(empty);
            Scene store = SceneManager.GetSceneByName(SceneName);
            if (store.IsValid() && store.isLoaded) yield return SceneManager.UnloadSceneAsync(store);
        }

        static GameManager Gm { get { return GameManager.Instance; } }

        [UnityTest]
        public IEnumerator OptionsScreen_SetsMasterAndSoundEffectsVolume_AndSavesThem()
        {
            Gm.OpenOptions();
            yield return null;
            Assert.AreEqual(GameState.Options, Gm.State);

            GameSettings.MasterVolume = 0.4f;
            Assert.AreEqual(0.4f, AudioListener.volume, 0.0001f, "master volume scales everything the game plays");
            GameSettings.SfxVolume = 0.25f;
            Assert.AreEqual(0.4f, AudioListener.volume, 0.0001f, "the sound effects slider leaves the master alone");
            Assert.AreEqual(0.25f, GameSettings.SfxVolume, 0.0001f);
            GameSettings.MasterVolume = 3f;
            Assert.AreEqual(1f, GameSettings.MasterVolume, "volumes are 0-100%");
            GameSettings.SfxVolume = -1f;
            Assert.AreEqual(0f, GameSettings.SfxVolume);
            GameSettings.MasterVolume = 0.6f;
            GameSettings.SfxVolume = 0.3f;
            GameSettings.MusicVolume = 0.7f;
            Assert.AreEqual(0.6f, AudioListener.volume, 0.0001f, "the music slider leaves the master alone");
            Assert.AreEqual(0.3f, GameSettings.SfxVolume, 0.0001f, "and the sound effects");
            GameSettings.MusicVolume = 2f;
            Assert.AreEqual(1f, GameSettings.MusicVolume);
            GameSettings.MusicVolume = 0.7f;

            Gm.CloseOptions();
            yield return null;
            Assert.AreEqual(GameState.MainMenu, Gm.State, "BACK returns to the main menu");
            Assert.AreEqual(0.6f, PlayerPrefs.GetFloat(MasterKey), 0.0001f, "saved");
            Assert.AreEqual(0.3f, PlayerPrefs.GetFloat(SfxKey), 0.0001f, "saved");
            Assert.AreEqual(0.7f, PlayerPrefs.GetFloat(MusicKey), 0.0001f, "saved");

            // Next launch: the saved volumes are applied at startup.
            GameSettings.ResetStatics();
            AudioListener.volume = 1f;
            GameSettings.Apply();
            Assert.AreEqual(0.6f, AudioListener.volume, 0.0001f);
            Assert.AreEqual(0.3f, GameSettings.SfxVolume, 0.0001f);
            Assert.AreEqual(0.7f, GameSettings.MusicVolume, 0.0001f);
        }

        [Test]
        public void Defaults_AreFullVolume()
        {
            PlayerPrefs.DeleteKey(MasterKey);
            PlayerPrefs.DeleteKey(SfxKey);
            PlayerPrefs.DeleteKey(MusicKey);
            GameSettings.ResetStatics();
            Assert.AreEqual(1f, GameSettings.MasterVolume);
            Assert.AreEqual(1f, GameSettings.SfxVolume);
            Assert.AreEqual(0.5f, GameSettings.MusicVolume, "the music starts at 50%");
        }
    }
}
