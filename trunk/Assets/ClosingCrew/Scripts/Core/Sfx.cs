using System.Collections.Generic;
using UnityEngine;

namespace ClosingCrew
{
    // New ids go at the end: LAN sends the id as a byte.
    public enum SfxId { Swing, Hit, Pickup, Error, Complete, LevelUp, Alarm, Cash, Death, Shot, DeathFemale, GameOver }

    /// <summary>
    /// Game sound effects. Each SfxId loads Resources/Audio/Sfx/&lt;SfxId&gt;.wav (clips copied from
    /// ThirdParty/Universal Sound FX); if a clip is missing, a procedurally generated placeholder is used instead.
    /// Sources: Swing = WHOOSH_Air_Fast_Subtle_RR1, Hit = IMPACT_Punch_03, Pickup = POP_Mouth,
    /// Error = UI_Error_Double_Tone_01, Complete = UI_Notification_Bright_Plucks_01,
    /// LevelUp = MUSIC_EFFECT_Solo_Xylophone_Positive_02, Alarm = ALARM_Intrusion_01_loop,
    /// Cash = CASH_REGISTER_Cha-ching_02, Death = GROAN_Male_Hurt_Long, Shot = ZAP_Bright_02,
    /// DeathFemale = VOICE_Female_36yo_Scream_15, GameOver = MUSIC_EFFECT_Platform_Negative_01 (YOU LOSE screen).
    /// </summary>
    public static class Sfx
    {
        const int Rate = 44100;
        static AudioSource source;
        static readonly Dictionary<SfxId, AudioClip> clips = new Dictionary<SfxId, AudioClip>();

        public static void ResetStatics()
        {
            source = null;
            clips.Clear();
        }

        public static void Init(GameObject host)
        {
            source = host.GetComponent<AudioSource>();
            if (source == null) source = host.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            clips.Clear();
            clips[SfxId.Swing] = Make("swing", 0.08f, t => Noise() * (1f - t) * 0.25f);
            clips[SfxId.Hit] = Make("hit", 0.1f, t => (Noise() * 0.6f + Sq(110f, t)) * (1f - t) * 0.4f);
            clips[SfxId.Pickup] = Make("pickup", 0.12f, t => Sine(Mathf.Lerp(500f, 900f, t), t) * (1f - t) * 0.3f);
            clips[SfxId.Error] = Make("error", 0.25f, t => Sq(90f, t) * 0.25f);
            clips[SfxId.Complete] = Make("complete", 0.22f, t => Sine(t < 0.5f ? 660f : 990f, t) * 0.3f);
            clips[SfxId.LevelUp] = Make("levelup", 0.5f, t => Sine(t < 0.33f ? 523f : (t < 0.66f ? 659f : 784f), t) * 0.3f);
            clips[SfxId.Alarm] = Make("alarm", 0.8f, t => Sq(Mathf.Repeat(t * 4f, 1f) < 0.5f ? 440f : 330f, t) * 0.15f);
            clips[SfxId.Cash] = Make("cash", 0.2f, t => Sine(1320f, t) * (1f - t) * 0.3f);
            clips[SfxId.Death] = Make("death", 0.5f, t => Sq(Mathf.Lerp(200f, 50f, t), t) * (1f - t) * 0.3f);
            clips[SfxId.Shot] = Make("shot", 0.12f, t => Sine(Mathf.Lerp(1800f, 300f, t), t) * (1f - t) * 0.3f);
            clips[SfxId.GameOver] = Make("gameover", 1.2f, t => Sine(t < 0.33f ? 392f : (t < 0.66f ? 330f : 262f), t) * (1f - t) * 0.3f);
            clips[SfxId.DeathFemale] = Make("death_female", 0.5f, t => Sq(Mathf.Lerp(400f, 100f, t), t) * (1f - t) * 0.3f);

            // Prefer the recorded clips from the Universal Sound FX pack.
            foreach (SfxId id in System.Enum.GetValues(typeof(SfxId)))
            {
                AudioClip recorded = Resources.Load<AudioClip>(ResourceFolder + id);
                if (recorded != null) clips[id] = recorded;
            }
        }

        public const string ResourceFolder = "Audio/Sfx/";

        /// <summary>The death sound for a crew member's body type (female crew scream, male crew groan).</summary>
        public static SfxId DeathFor(BodyType body)
        {
            return body == BodyType.Female ? SfxId.DeathFemale : SfxId.Death;
        }

        public static void Play(SfxId id, float volume = 1f)
        {
            if (Net.IsHost) NetFx.Sound(id, volume); // LAN clients hear the host's sounds too
            if (source == null) return;
            AudioClip clip;
            if (clips.TryGetValue(id, out clip) && clip != null) source.PlayOneShot(clip, volume * GameSettings.SfxVolume); // OPTIONS: sound effects volume
        }

        static float phase;

        static float Noise() { return Random.value * 2f - 1f; }

        static float Sine(float freq, float t)
        {
            phase += freq / Rate;
            return Mathf.Sin(phase * Mathf.PI * 2f);
        }

        static float Sq(float freq, float t)
        {
            phase += freq / Rate;
            return Mathf.Repeat(phase, 1f) < 0.5f ? 1f : -1f;
        }

        static AudioClip Make(string name, float seconds, System.Func<float, float> wave)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds * Rate));
            float[] data = new float[n];
            phase = 0f;
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(wave((float)i / n), -1f, 1f);
            AudioClip clip = AudioClip.Create("cc_" + name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
