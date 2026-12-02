using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// Player options from the main menu's OPTIONS screen, saved in PlayerPrefs.
    /// Master volume scales everything the game plays (AudioListener.volume); sound effects volume scales only
    /// <see cref="Sfx"/>; music volume scales only the score (<see cref="Music"/>). All run 0-1; master and sound
    /// effects start at 1, music at <see cref="DefaultMusicVolume"/> (50%).
    /// </summary>
    public static class GameSettings
    {
        const string MasterKey = "ClosingCrew.Options.MasterVolume";
        const string SfxKey = "ClosingCrew.Options.SfxVolume";
        const string MusicKey = "ClosingCrew.Options.MusicVolume";
        public const float DefaultMusicVolume = 0.5f;

        static bool loaded;
        static float master = 1f, sfx = 1f, music = DefaultMusicVolume;

        public static float MasterVolume
        {
            get { Load(); return master; }
            set
            {
                Load();
                master = Mathf.Clamp01(value);
                AudioListener.volume = master;
                PlayerPrefs.SetFloat(MasterKey, master);
            }
        }

        public static float SfxVolume
        {
            get { Load(); return sfx; }
            set
            {
                Load();
                sfx = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(SfxKey, sfx);
            }
        }

        public static float MusicVolume
        {
            get { Load(); return music; }
            set
            {
                Load();
                music = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(MusicKey, music);
            }
        }

        /// <summary>Applies the saved volumes (the game calls this at startup).</summary>
        public static void Apply()
        {
            Load();
            AudioListener.volume = master;
        }

        /// <summary>Writes the options to disk (on leaving the OPTIONS screen; slider drags only set them).</summary>
        public static void Save() { PlayerPrefs.Save(); }

        static void Load()
        {
            if (loaded) return;
            loaded = true;
            master = Mathf.Clamp01(PlayerPrefs.GetFloat(MasterKey, 1f));
            sfx = Mathf.Clamp01(PlayerPrefs.GetFloat(SfxKey, 1f));
            music = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicKey, DefaultMusicVolume));
        }

        /// <summary>Forgets the cached values so they're read from PlayerPrefs again (domain reload off, tests).</summary>
        public static void ResetStatics() { loaded = false; master = 1f; sfx = 1f; music = DefaultMusicVolume; }
    }
}
