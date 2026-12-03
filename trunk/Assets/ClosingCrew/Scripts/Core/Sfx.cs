using System.Collections.Generic;
using UnityEngine;

namespace ClosingCrew
{
    // New ids go at the end: LAN sends the id as a byte.
    public enum SfxId { Swing, Hit, Pickup, Error, Complete, LevelUp, Alarm, Cash, Death, Shot, DeathFemale, GameOver, CountdownTick, CountdownGo,
        RoarTentacleBeast, RoarWorm, RoarWerewolf, RoarBigfoot, RoarLizard, BossSlam,
        GunPistol, GunSmg, GunRifle, GunShotgun, RocketLaunch, Explosion, Flame, BowRelease, Splat }

    /// <summary>
    /// Game sound effects. Each SfxId loads Resources/Audio/Sfx/&lt;SfxId&gt;.wav plus any numbered variants
    /// (&lt;SfxId&gt;_2.wav, &lt;SfxId&gt;_3.wav, ...), clips copied from ThirdParty/Universal Sound FX. With several
    /// variants, Play picks one at random (never the same one twice in a row). If no clip is found, a procedurally
    /// generated placeholder is used instead.
    /// Sources: Swing = WHOOSH_Air_Fast_Subtle_RR1..RR3, Hit = IMPACT_Punch_03 / 02 / 07 / 09 / 10, Pickup = POP_Mouth,
    /// Error = UI_Error_Double_Tone_01, Complete = UI_Notification_Bright_Plucks_01,
    /// LevelUp = MUSIC_EFFECT_Solo_Xylophone_Positive_02, Alarm = UI_Notification_Double_Ding_Reverb_01 (alert chime),
    /// Cash = CASH_REGISTER_Cha-ching_02, Death = GROAN_Male_Hurt_Long, Shot = ZAP_Bright_02,
    /// DeathFemale = VOICE_Female_36yo_Scream_15, GameOver = MUSIC_EFFECT_Platform_Negative_01 (YOU LOSE screen),
    /// CountdownTick = UI_Beep_Single_Clean_Distinct (3, 2, 1), CountdownGo = UI_Beep_Double_Clean_Up ("Go!").
    /// Boss roars (work day 3), one per boss: RoarTentacleBeast = MONSTER_Growl_Deep_01_Long, RoarWorm = MONSTER_Squeel_Deep,
    /// RoarWerewolf = ANIMAL_Wolf_Howl_02_echo, RoarBigfoot = MONSTER_Roar_01, RoarLizard = ANIMAL_Dragon_Growl_02;
    /// BossSlam (a boss's heavy attack landing) = THUD_Deep_Noisy_01.
    /// Weapons: GunPistol = FIREARM_Handgun_B_FS92_9mm_Fire RR1/RR2, GunSmg = FIREARM_Assault_Rifle_Model_01_Fire_Single RR1/RR2,
    /// GunRifle = FIREARM_Sniper_Rifle_Model_01_Fire_Single, GunShotgun = FIREARM_Shotgun_Model_01 / 03_Fire_Single,
    /// RocketLaunch = ROCKET_Launch_Deep_Short, Explosion = EXPLOSION_Medium_Burst_with_Falling_Debris,
    /// Flame = THRUSTER_Flickering_Flame_loop, BowRelease = BOW_Release_Arrow / _Large, Splat = GORE_Deep_Long_Squish_01.
    /// </summary>
    public static class Sfx
    {
        const int Rate = 44100;
        static AudioSource source;
        static readonly Dictionary<SfxId, AudioClip> clips = new Dictionary<SfxId, AudioClip>();
        static readonly Dictionary<SfxId, List<AudioClip>> variants = new Dictionary<SfxId, List<AudioClip>>();
        static readonly Dictionary<SfxId, int> lastVariant = new Dictionary<SfxId, int>();

        public static void ResetStatics()
        {
            source = null;
            clips.Clear();
            variants.Clear();
            lastVariant.Clear();
        }

        public static void Init(GameObject host)
        {
            source = host.GetComponent<AudioSource>();
            if (source == null) source = host.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            clips.Clear();
            variants.Clear();
            lastVariant.Clear();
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
            clips[SfxId.CountdownTick] = Make("countdown_tick", 0.12f, t => Sine(880f, t) * (1f - t) * 0.3f);
            foreach (SfxId gun in new[] { SfxId.GunPistol, SfxId.GunSmg, SfxId.GunRifle, SfxId.GunShotgun })
                clips[gun] = Make("gun", 0.15f, t => Noise() * (1f - t) * (1f - t) * 0.5f);
            clips[SfxId.RocketLaunch] = Make("rocket", 0.4f, t => Noise() * (1f - t) * 0.3f);
            clips[SfxId.Explosion] = Make("explosion", 0.7f, t => (Noise() * 0.7f + Sine(Mathf.Lerp(70f, 25f, t), t) * 0.3f) * (1f - t) * 0.6f);
            clips[SfxId.Flame] = Make("flame", 0.3f, t => Noise() * 0.2f);
            clips[SfxId.BowRelease] = Make("bow", 0.15f, t => Sine(Mathf.Lerp(300f, 120f, t), t) * (1f - t) * 0.3f);
            clips[SfxId.Splat] = Make("splat", 0.2f, t => Noise() * (1f - t) * 0.35f);
            clips[SfxId.BossSlam] = Make("boss_slam", 0.5f, t => (Noise() * 0.5f + Sine(Mathf.Lerp(80f, 30f, t), t)) * (1f - t) * 0.5f);
            foreach (SfxId roar in new[] { SfxId.RoarTentacleBeast, SfxId.RoarWorm, SfxId.RoarWerewolf, SfxId.RoarBigfoot, SfxId.RoarLizard })
                clips[roar] = Make("roar", 1.2f, t => (Noise() * 0.4f + Sq(Mathf.Lerp(90f, 55f, t), t) * 0.6f) * Mathf.Sin(t * Mathf.PI) * 0.35f);
            clips[SfxId.CountdownGo] = Make("countdown_go", 0.35f, t => Sine(t < 0.4f ? 1046f : 1568f, t) * (1f - t * 0.6f) * 0.35f);
            clips[SfxId.DeathFemale] = Make("death_female", 0.5f, t => Sq(Mathf.Lerp(400f, 100f, t), t) * (1f - t) * 0.3f);

            // Prefer the recorded clips (and their variants) from the Universal Sound FX pack.
            foreach (SfxId id in System.Enum.GetValues(typeof(SfxId)))
            {
                List<AudioClip> recorded = LoadRecorded(id);
                if (recorded.Count > 0) variants[id] = recorded;
            }
        }

        public const string ResourceFolder = "Audio/Sfx/";

        /// <summary>The recorded clips for an id: &lt;SfxId&gt;, then &lt;SfxId&gt;_2, &lt;SfxId&gt;_3, ... until one is missing.</summary>
        public static List<AudioClip> LoadRecorded(SfxId id)
        {
            List<AudioClip> list = new List<AudioClip>();
            AudioClip first = Resources.Load<AudioClip>(ResourceFolder + id);
            if (first == null) return list;
            list.Add(first);
            for (int n = 2; ; n++)
            {
                AudioClip next = Resources.Load<AudioClip>(ResourceFolder + id + "_" + n);
                if (next == null) break;
                list.Add(next);
            }
            return list;
        }

        /// <summary>A random variant for the id (not the one played last time when there is a choice).</summary>
        static AudioClip Pick(SfxId id)
        {
            List<AudioClip> list;
            if (variants.TryGetValue(id, out list) && list.Count > 0)
            {
                int last;
                bool hasLast = lastVariant.TryGetValue(id, out last);
                int i = Random.Range(0, list.Count);
                if (hasLast && list.Count > 1 && i == last) i = (i + 1 + Random.Range(0, list.Count - 1)) % list.Count;
                lastVariant[id] = i;
                return list[i];
            }
            AudioClip clip;
            return clips.TryGetValue(id, out clip) ? clip : null;
        }

        /// <summary>The death sound for a crew member's body type (female crew scream, male crew groan).</summary>
        public static SfxId DeathFor(BodyType body)
        {
            return body == BodyType.Female ? SfxId.DeathFemale : SfxId.Death;
        }

        public static void Play(SfxId id, float volume = 1f)
        {
            if (Net.IsHost) NetFx.Sound(id, volume); // LAN clients hear the host's sounds too
            if (source == null) return;
            AudioClip clip = Pick(id);
            if (clip != null) source.PlayOneShot(clip, volume * GameSettings.SfxVolume); // OPTIONS: sound effects volume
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
