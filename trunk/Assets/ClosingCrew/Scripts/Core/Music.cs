using UnityEngine;

namespace ClosingCrew
{
    public enum MusicTrack { None, SynthwaveFunk, DarkAmbient, MenuAmbient }

    /// <summary>
    /// The score (Resources/Audio/Score), every track looping at <see cref="Volume"/>:
    /// - Main menu (and its OPTIONS, roster, character editor, how to play and multiplayer screens): the lemonmusiclab
    ///   dark ambient soundscape, fading out when the team huddle begins.
    /// - Work day daytime: the synthwave funk track (trimmed to a 96-beat loop with no dead air at the end); when the day
    ///   turns to night it fades out and the dark ambient track fades in, looping through nighttime and closing and on
    ///   under the success / game over screen until the next work day is set (the day-transition curtain, the next
    ///   huddle, or a restarted day), where it fades out. Each work day's synthwave starts from the top.
    /// The old track always fades out before the new one fades in. The OPTIONS MUSIC slider
    /// (<see cref="GameSettings.MusicVolume"/>) scales the score and nothing else.
    /// The track follows <see cref="GameManager"/>'s state and phase, so a LAN client hears what the host's day is doing.
    /// </summary>
    public class Music : MonoBehaviour
    {
        public const string SynthwaveFunkPath = "Audio/Score/mariokhol-synthwave-funk-5291-loop";
        public const string DarkAmbientPath = "Audio/Score/mariokhol-dark-ambient-sci-fi-documentary-268026";
        public const string MenuAmbientPath = "Audio/Score/lemonmusiclab-dark-ambient-soundscape-505384";
        public const float Volume = 0.5f;
        public const float FadeOutSeconds = 2.5f;
        public const float FadeInSeconds = 2.5f;

        public static Music Instance { get; private set; }

        /// <summary>The track the game wants right now (it may still be fading in).</summary>
        public MusicTrack Wanted { get; private set; }

        static readonly MusicTrack[] Tracks = { MusicTrack.SynthwaveFunk, MusicTrack.DarkAmbient, MusicTrack.MenuAmbient };
        readonly AudioSource[] sources = new AudioSource[Tracks.Length];
        readonly float[] levels = new float[Tracks.Length]; // fade levels 0..Volume, before the MUSIC slider

        public static void ResetStatics() { Instance = null; }

        void Awake()
        {
            Instance = this;
            sources[0] = MakeSource(SynthwaveFunkPath);
            sources[1] = MakeSource(DarkAmbientPath);
            sources[2] = MakeSource(MenuAmbientPath);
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

        static int IndexOf(MusicTrack t) { return System.Array.IndexOf(Tracks, t); }

        /// <summary>The source playing a track (null for None).</summary>
        public AudioSource SourceFor(MusicTrack t)
        {
            int i = IndexOf(t);
            return i >= 0 ? sources[i] : null;
        }

        /// <summary>A track's fade level, 0..<see cref="Volume"/> (the source's volume before the MUSIC slider).</summary>
        public float Level(MusicTrack t)
        {
            int i = IndexOf(t);
            return i >= 0 ? levels[i] : 0f;
        }

        /// <summary>What should be playing for the game's state.</summary>
        public static MusicTrack TrackFor(GameManager gm)
        {
            if (gm == null) return MusicTrack.None;
            if (gm.InDayTransition || gm.DayCurtain > 0f) return MusicTrack.None; // the next work day is being set
            switch (gm.State)
            {
                case GameState.MainMenu:
                case GameState.Options:
                case GameState.Roster:
                case GameState.CharacterCreator:
                case GameState.HowToPlay:
                case GameState.Multiplayer: return MusicTrack.MenuAmbient;
                case GameState.Playing: return gm.Phase == DayPhase.Daytime ? MusicTrack.SynthwaveFunk : MusicTrack.DarkAmbient;
                case GameState.Victory:
                case GameState.Defeat: return MusicTrack.DarkAmbient;
                default: return MusicTrack.None; // the team huddle
            }
        }

        void Update()
        {
            Wanted = TrackFor(GameManager.Instance);
            float dt = Time.unscaledDeltaTime; // the pause menu stops time, not the music
            int want = IndexOf(Wanted);
            bool othersSilent = true;
            for (int i = 0; i < sources.Length; i++)
            {
                if (i == want) continue;
                AudioSource s = sources[i];
                if (!s.isPlaying) { levels[i] = 0f; continue; }
                levels[i] = Mathf.MoveTowards(levels[i], 0f, Volume / FadeOutSeconds * dt);
                if (levels[i] > 0f) othersSilent = false;
                else s.Stop();
            }
            if (want >= 0 && sources[want].clip != null && othersSilent) // the old track fades out first
            {
                AudioSource s = sources[want];
                if (!s.isPlaying) { levels[want] = 0f; s.time = 0f; s.Play(); }
                levels[want] = Mathf.MoveTowards(levels[want], Volume, Volume / FadeInSeconds * dt);
            }
            float slider = GameSettings.MusicVolume; // OPTIONS: music volume
            for (int i = 0; i < sources.Length; i++) sources[i].volume = levels[i] * slider;
        }
    }
}
