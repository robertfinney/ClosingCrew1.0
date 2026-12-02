using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ClosingCrew.Tests
{
    /// <summary>The score: synthwave funk by day, dark ambient through night, closing and the end screens.</summary>
    public class MusicTests
    {
        const string ScenePath = "Assets/ClosingCrew/Scenes/ClosingCrew.unity";
        const float Timeout = 60f;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#else
            yield return SceneManager.LoadSceneAsync("ClosingCrew", LoadSceneMode.Single);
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
        }

        static GameManager Gm { get { return GameManager.Instance; } }
        static Music M { get { return Music.Instance; } }

        static IEnumerator WaitFor(MusicTrack t)
        {
            AudioSource s = M.SourceFor(t);
            float start = Time.realtimeSinceStartup;
            while (!(s.isPlaying && Mathf.Approximately(M.Level(t), Music.Volume)))
            {
                if (Time.realtimeSinceStartup - start > Timeout) Assert.Fail("Timed out waiting for " + t + " at full volume");
                yield return null;
            }
        }

        [Test]
        public void ScoreClipsLoad_AndLoop()
        {
            Assert.IsNotNull(M, "GameManager did not add the Music component");
            foreach (MusicTrack t in new[] { MusicTrack.SynthwaveFunk, MusicTrack.DarkAmbient, MusicTrack.MenuAmbient })
            {
                Assert.IsNotNull(M.SourceFor(t).clip, t + " clip missing");
                Assert.IsTrue(M.SourceFor(t).loop, t + " should loop");
            }
            AudioClip synth = M.SourceFor(MusicTrack.SynthwaveFunk).clip;
            Assert.AreEqual(68.10f, synth.length, 0.05f, "the synthwave loop is trimmed to 96 beats, no dead air at the end");
        }

        [UnityTest]
        public IEnumerator MusicSlider_ScalesOnlyTheScore()
        {
            float savedMusic = GameSettings.MusicVolume, savedSfx = GameSettings.SfxVolume;
            try
            {
                GameSettings.MusicVolume = 1f;
                Gm.GoToHuddle();
                yield return null;
                Gm.StartWorkDay();
                yield return WaitFor(MusicTrack.SynthwaveFunk);
                AudioSource s = M.SourceFor(MusicTrack.SynthwaveFunk);
                Assert.AreEqual(Music.Volume, s.volume, 0.0001f, "full slider: 0.5");
                float master = AudioListener.volume;

                GameSettings.MusicVolume = 0.4f;
                yield return null;
                Assert.AreEqual(Music.Volume * 0.4f, s.volume, 0.0001f, "the MUSIC slider scales the score");
                Assert.AreEqual(savedSfx, GameSettings.SfxVolume, "and leaves the sound effects alone");
                Assert.AreEqual(master, AudioListener.volume, 0.0001f, "and the master volume");

                GameSettings.SfxVolume = 0.1f;
                yield return null;
                Assert.AreEqual(Music.Volume * 0.4f, s.volume, 0.0001f, "the sound effects slider leaves the score alone");
            }
            finally
            {
                GameSettings.MusicVolume = savedMusic;
                GameSettings.SfxVolume = savedSfx;
                PlayerPrefs.Save();
            }
        }

        [UnityTest]
        public IEnumerator PauseMenu_OpensOptions_AndBackReturnsToPause()
        {
            Gm.GoToHuddle();
            yield return null;
            Gm.StartWorkDay();
            yield return null;
            Gm.OpenPauseOptions();
            Assert.IsFalse(GameHUD.PauseOptionsOpen, "OPTIONS only opens from the PAUSED menu");

            Gm.SetPaused(true);
            Gm.OpenPauseOptions();
            yield return null;
            Assert.IsTrue(GameHUD.PauseOptionsOpen);
            Assert.AreEqual(GameState.Playing, Gm.State, "the work day stays behind the menu");
            Assert.IsTrue(Gm.Paused);

            Gm.ClosePauseOptions(); // BACK
            yield return null;
            Assert.IsFalse(GameHUD.PauseOptionsOpen);
            Assert.IsTrue(Gm.Paused, "BACK returns to PAUSED");

            Gm.OpenPauseOptions();
            Gm.SetPaused(false); // RESUME (or the day ending) closes it too
            Assert.IsFalse(GameHUD.PauseOptionsOpen);
        }

        [UnityTest]
        public IEnumerator Day_Night_Defeat_Restart_FollowTheScore()
        {
            Assert.AreEqual(GameState.MainMenu, Gm.State);
            yield return WaitFor(MusicTrack.MenuAmbient); // the main menu's ambient soundscape
            Gm.OpenOptions();
            yield return null;
            Assert.AreEqual(MusicTrack.MenuAmbient, M.Wanted, "the menu track carries on through OPTIONS");
            Gm.CloseOptions();
            yield return null;
            Gm.GoToHuddle();
            yield return null;
            Assert.AreEqual(MusicTrack.None, M.Wanted, "the menu track fades out when the team huddle begins");
            yield return null;
            Assert.IsTrue(M.Level(MusicTrack.MenuAmbient) < Music.Volume, "fading out");
            float start = Time.realtimeSinceStartup;
            while (M.SourceFor(MusicTrack.MenuAmbient).isPlaying)
            {
                if (Time.realtimeSinceStartup - start > Timeout) Assert.Fail("the menu track never faded out");
                yield return null;
            }

            Gm.StartWorkDay();
            for (int i = 0; i < Gm.Crew.Count; i++) Gm.Crew[i].health.invulnerable = true;
            if (Gm.Store != null) Gm.Store.health = 1e6f;
            yield return WaitFor(MusicTrack.SynthwaveFunk);
            Assert.IsFalse(M.SourceFor(MusicTrack.DarkAmbient).isPlaying);

            Gm.SetDayElapsedForReview(GameConfig.DaytimeLength + 1f); // nightfall
            yield return null;
            Assert.AreEqual(MusicTrack.DarkAmbient, M.Wanted);
            yield return null;
            Assert.IsFalse(M.SourceFor(MusicTrack.DarkAmbient).isPlaying, "the synthwave fades out before the dark ambient comes in");
            yield return WaitFor(MusicTrack.DarkAmbient);
            Assert.IsFalse(M.SourceFor(MusicTrack.SynthwaveFunk).isPlaying, "the synthwave stopped once faded out");

            Gm.SetDayElapsedForReview(GameConfig.ClosingStart + 1f); // closing keeps the dark ambient
            yield return null;
            Assert.AreEqual(MusicTrack.DarkAmbient, M.Wanted);

            Gm.ForceDefeatForReview("test");
            yield return null;
            Assert.AreEqual(MusicTrack.DarkAmbient, M.Wanted, "game over keeps the dark ambient");
            Assert.IsTrue(M.SourceFor(MusicTrack.DarkAmbient).isPlaying);

            Gm.ProceedFromEndScreen(); // RESTART: work day 1 begins anew in daytime
            yield return null;
            yield return null;
            Assert.AreEqual(GameState.Playing, Gm.State);
            Assert.AreEqual(MusicTrack.SynthwaveFunk, M.Wanted);
            yield return WaitFor(MusicTrack.SynthwaveFunk);
            Assert.IsFalse(M.SourceFor(MusicTrack.DarkAmbient).isPlaying, "the dark ambient faded out for the new day");
        }
    }
}
