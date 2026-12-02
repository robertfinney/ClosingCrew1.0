using UnityEngine;

namespace ClosingCrew
{
    public enum MusicTrack { None, SynthwaveFunk, DarkAmbient }

    /// <summary>
    /// The score (Resources/Audio/Score). The synthwave funk track loops through the daytime of a work day; when the
    /// day turns to night it fades out and the dark ambient track fades in, looping through nighttime and closing and
    /// on under the success / game over screen until the next work day is set (the day-transition curtain, the next
    /// huddle, or a restarted day), where it fades out. Each work day's synthwave starts from the top.
    /// The OPTIONS MUSIC slider (<see cref="GameSettings.MusicVolume"/>) scales the score and nothing else.
    /// The track follows <see cref="GameManager"/>'s state and phase, so a LAN client hears what the host's day is doing.
    /// </summary>
    public class Music : MonoBehaviour
    {
        public const string SynthwaveFunkPath = "Audio/Score/mariokhol-synthwave-funk-5291";
        public const string DarkAmbientPath = "Audio/Score/mariokhol-dark-ambient-sci-fi-documentary-268026";
        public const float Volume = 0.5f;
        public const float FadeOutSeconds = 2.5f;
        public const float FadeInSeconds = 2.5f;

        public static Music Instance { get; private set; }

        /// <summary>The track the game wants right now (it may still be fading in).</summary>
        public MusicTrack Wanted { get; private set; }

        AudioSource synthwave, dark;
        float synthwaveLevel, darkLevel; // fade levels 0..Volume, before the MUSIC slider

        /// <summary>A track's fade level, 0..<see cref="Volume"/> (the source's volume before the MUSIC slider).</summary>
        public float Level(MusicTrack t)
        {
            return t == MusicTrack.SynthwaveFunk ? synthwaveLevel : (t == MusicTrack.DarkAmbient ? darkLevel : 0f);
        }

        public static void ResetStatics() { Instance = null; }

        void Awake()
        {
            Instance = this;
            synthwave = MakeSource(SynthwaveFunkPath);
            dark = MakeSource(DarkAmbientPath);
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        AudioSource MakeSource(string path)
        {
            AudioSource s = gameObject.AddComponent<AudioSource>();
            s.clip = Resources.Load<AudioClip>(path);
            s.loop = true;
            s.playOnAwake = false;
            s.spatialBlend = 0f;
            s.volume = 0f;
            return s;
        }

        /// <summary>The source playing a track (null for None).</summary>
        public AudioSource SourceFor(MusicTrack t)
        {
            return t == MusicTrack.SynthwaveFunk ? synthwave : (t == MusicTrack.DarkAmbient ? dark : null);
        }

        /// <summary>What should be playing for the game's state.</summary>
        public static MusicTrack TrackFor(GameManager gm)
        {
            if (gm == null) return MusicTrack.None;
            if (gm.InDayTransition || gm.DayCurtain > 0f) return MusicTrack.None; // the next work day is being set
            switch (gm.State)
            {
                case GameState.Playing: return gm.Phase == DayPhase.Daytime ? MusicTrack.SynthwaveFunk : MusicTrack.DarkAmbient;
                case GameState.Victory:
                case GameState.Defeat: return MusicTrack.DarkAmbient;
                default: return MusicTrack.None;
            }
        }

        void Update()
        {
            Wanted = TrackFor(GameManager.Instance);
            float dt = Time.unscaledDeltaTime; // the pause menu stops time, not the music
            AudioSource want = SourceFor(Wanted);
            bool othersSilent = true;
            othersSilent &= FadeOut(synthwave, ref synthwaveLevel, want, dt);
            othersSilent &= FadeOut(dark, ref darkLevel, want, dt);
            if (want != null && want.clip != null && othersSilent) // the old track fades out first
            {
                if (want == synthwave) FadeIn(synthwave, ref synthwaveLevel, dt);
                else FadeIn(dark, ref darkLevel, dt);
            }
            float slider = GameSettings.MusicVolume; // OPTIONS: music volume
            synthwave.volume = synthwaveLevel * slider;
            dark.volume = darkLevel * slider;
        }

        static void FadeIn(AudioSource s, ref float level, float dt)
        {
            if (!s.isPlaying) { level = 0f; s.time = 0f; s.Play(); }
            level = Mathf.MoveTowards(level, Volume, Volume / FadeInSeconds * dt);
        }

        /// <summary>Fades a track that isn't wanted; true once it is silent (stopped).</summary>
        static bool FadeOut(AudioSource s, ref float level, AudioSource want, float dt)
        {
            if (s == want) return true;
            if (!s.isPlaying) { level = 0f; return true; }
            level = Mathf.MoveTowards(level, 0f, Volume / FadeOutSeconds * dt);
            if (level > 0f) return false;
            s.Stop();
            return true;
        }
    }
}
