using System.Collections.Generic;
using UnityEngine;

namespace ClosingCrew
{
    public enum SfxId { Swing, Hit, Pickup, Error, Complete, LevelUp, Alarm, Cash, Death, Shot }

    /// <summary>
    /// Procedurally generated placeholder sound effects (no audio assets required).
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
