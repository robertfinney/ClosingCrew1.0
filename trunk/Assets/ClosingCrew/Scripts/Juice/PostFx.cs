using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ClosingCrew
{
    /// <summary>The mood <see cref="PostFx"/> is showing or blending toward.</summary>
    public struct PostFxMood
    {
        public DayPhase phase;
        public bool mist;
        public PostFxMood(DayPhase phase, bool mist) { this.phase = phase; this.mist = mist; }
    }

    /// <summary>
    /// Runtime post-processing (Style Guide Batch 4, item v; LEV-14b). One global Volume with a runtime copy of
    /// Resources/ClosingCrewPostFx (built by Closing Crew/Style Guide/Build Post FX Profile), so the asset is never
    /// edited in play mode.
    ///  - <see cref="Ensure"/> creates it and turns post-processing on for the (runtime-created) game camera.
    ///  - <see cref="SetMood"/> blends the grade per day phase and mist over <see cref="MoodBlendSeconds"/>.
    ///  - <see cref="Pulse"/> is a short tinted vignette and chromatic kick for hits, damage and explosions.
    ///  - On the Mobile quality level (Juice pass 2, A42) it uses a cheaper setup: quarter-resolution 3-pass bloom, FXAA
    ///    instead of SMAA, no resting chromatic aberration, and deeper blob shadows to stand in for the PC tier's SSAO.
    /// Uses unscaled time (keeps working through hit-stop and pause) and allocates nothing per frame; when no blend
    /// or pulse is running it writes nothing.
    /// </summary>
    public class PostFx : MonoBehaviour
    {
        public static PostFx Instance { get; private set; }

        public const float MoodBlendSeconds = 1.5f;
        const string EnabledKey = "ClosingCrew.Options.PostFx";

        /// <summary>Settings-menu toggle (saved). Off sets the volume weight to 0 and turns camera post-processing off,
        /// so it costs nothing on slow PCs.</summary>
        public static bool Enabled
        {
            get { return PlayerPrefs.GetInt(EnabledKey, 1) != 0; }
            set
            {
                PlayerPrefs.SetInt(EnabledKey, value ? 1 : 0);
                if (Instance != null) Instance.ApplyEnabled();
            }
        }

        public Volume Volume { get; private set; }
        /// <summary>The runtime copy of the profile (never the asset).</summary>
        public VolumeProfile Profile { get; private set; }
        public Camera Cam { get; private set; }
        /// <summary>The mood being shown, or blended toward.</summary>
        public PostFxMood CurrentMood { get; private set; }
        /// <summary>0 at the start of a mood change, 1 once it has fully arrived.</summary>
        public float MoodBlend { get; private set; }
        /// <summary>Strength of the running hit pulse (0 when none).</summary>
        public float PulseAmount { get; private set; }
        /// <summary>
        /// Extra vignette for tension (Juice plan, improvement 7): a red breath while a local crew member is below 25 %
        /// health, and a faint one during closing. 0 when calm.
        /// </summary>
        public float Danger { get; private set; }
        public const float LowHealthFraction = 0.25f;
        /// <summary>True while the Mobile quality level's cheaper setup is applied.</summary>
        public bool MobileTier { get; private set; }
        /// <summary>Extra blob-shadow strength on the Mobile tier (shared material 0.82 -> 0.98), standing in for SSAO.</summary>
        public const float MobileBlobBoost = 0.2f;
        static readonly int BlobBoostId = Shader.PropertyToID("_ClosingCrewBlobBoost");
        /// <summary>The graded values applied this frame (before the pulse).</summary>
        public PostFxMoodValues Applied { get { return current; } }

        ColorAdjustments color;
        SplitToning split;
        Bloom bloom;
        Vignette vignette;
        FilmGrain grain;
        ChromaticAberration chroma;

        PostFxMoodValues from, to, current;
        float restingChromatic = PostFxProfileFactory.BaseChromatic;
        float blendStart = -100f;
        float blendSeconds = MoodBlendSeconds;
        Color pulseTint = Color.red;
        float pulseStrength, pulseSeconds, pulseStart;
        bool dirty = true;

        public static void ResetStatics() { Instance = null; }

        /// <summary>Creates the global volume (once) and turns post-processing on for <paramref name="cam"/>.</summary>
        public static PostFx Ensure(Camera cam)
        {
            if (Instance == null)
            {
                GameObject go = new GameObject("PostFx");
                Instance = go.AddComponent<PostFx>();
                Instance.Build();
            }
            Instance.Bind(cam);
            return Instance;
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
        }

        void Build()
        {
            ScriptableObject asset = Resources.Load<VolumeProfile>(PostFxProfileFactory.ResourcePath);
            VolumeProfile copy;
            if (asset != null)
            {
                // Instantiate copies the list but not the components (they are sub-assets), so copy those too or the
                // blend would write into the asset.
                copy = Instantiate((VolumeProfile)asset);
                for (int i = 0; i < copy.components.Count; i++) copy.components[i] = Instantiate(copy.components[i]);
            }
            else
            {
                Debug.LogWarning("[ClosingCrew] Resources/" + PostFxProfileFactory.ResourcePath + " missing (run Closing Crew/Style Guide/Build Post FX Profile); using an in-memory profile. Its post shaders may be stripped from builds.");
                copy = (VolumeProfile)PostFxProfileFactory.CreateProfile();
            }
            copy.name = "ClosingCrewPostFx (runtime)";
            copy.hideFlags = HideFlags.DontSave;
            Profile = copy;

            Volume = gameObject.AddComponent<Volume>();
            Volume.isGlobal = true;
            Volume.priority = 10f;
            Volume.profile = copy; // assigning .profile (not sharedProfile) keeps it ours

            copy.TryGet(out color);
            copy.TryGet(out split);
            copy.TryGet(out bloom);
            copy.TryGet(out vignette);
            copy.TryGet(out grain);
            copy.TryGet(out chroma);

            CurrentMood = new PostFxMood(DayPhase.Daytime, false);
            current = from = to = PostFxMoodValues.For(DayPhase.Daytime, false);
            MoodBlend = 1f;
            dirty = true;
        }

        void Bind(Camera cam)
        {
            if (cam == null) cam = Camera.main;
            Cam = cam;
            ApplyTier();
            ApplyEnabled();
        }

        /// <summary>Picks the PC or Mobile setup for the running quality level (A42).</summary>
        void ApplyTier()
        {
            MobileTier = PostFxProfileFactory.IsMobileTier;
            if (Profile != null) restingChromatic = PostFxProfileFactory.ApplyTier(Profile, MobileTier);
            Shader.SetGlobalFloat(BlobBoostId, MobileTier ? MobileBlobBoost : 0f);
            dirty = true;
        }

        void ApplyEnabled()
        {
            bool on = Enabled;
            if (Volume != null) Volume.weight = on ? 1f : 0f;
            if (Cam == null) return;
            UniversalAdditionalCameraData data = Cam.GetUniversalAdditionalCameraData();
            if (data == null) return;
            data.renderPostProcessing = on;
            data.volumeLayerMask |= 1 << gameObject.layer;
            // SMAA Low is about 0.1 ms at 1080p and, unlike FXAA, leaves the sprite and voxel texels crisp. Mobile GPUs
            // pay more for SMAA's three passes, so that tier uses single-pass FXAA (A42).
            AntialiasingMode aa = MobileTier ? AntialiasingMode.FastApproximateAntialiasing : AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasing = on ? aa : AntialiasingMode.None;
            data.antialiasingQuality = AntialiasingQuality.Low;
            data.dithering = on; // hides banding in the dark fog gradients; free
        }

        /// <summary>Blends to the grade for <paramref name="phase"/> (and mist) over <see cref="MoodBlendSeconds"/>.
        /// Calling it again with the same mood does nothing.</summary>
        public void SetMood(DayPhase phase, bool mist) { SetMood(phase, mist, MoodBlendSeconds); }

        /// <summary>Blends to a mood over <paramref name="seconds"/> (the day -> night -> closing fades are slower).</summary>
        public void SetMood(DayPhase phase, bool mist, float seconds)
        {
            PostFxMood m = new PostFxMood(phase, mist);
            if (m.phase == CurrentMood.phase && m.mist == CurrentMood.mist) return;
            CurrentMood = m;
            from = current;
            to = PostFxMoodValues.For(phase, mist);
            blendStart = Time.unscaledTime;
            blendSeconds = Mathf.Max(0.01f, seconds);
            MoodBlend = 0f;
            dirty = true;
        }

        /// <summary>Jumps straight to a mood (loading a day, joining a LAN game).</summary>
        public void SnapMood(DayPhase phase, bool mist)
        {
            CurrentMood = new PostFxMood(phase, mist);
            current = from = to = PostFxMoodValues.For(phase, mist);
            MoodBlend = 1f;
            dirty = true;
        }

        /// <summary>
        /// A short vignette tint and chromatic kick. <paramref name="strength"/> 0..1 (0.3 a light hit, 0.6 heavy
        /// damage, 1 an explosion). A weaker pulse never cuts a stronger running one short.
        /// </summary>
        public void Pulse(Color tint, float strength, float seconds)
        {
            strength = Mathf.Clamp01(strength);
            seconds = Mathf.Max(0.05f, seconds);
            if (strength < PulseAmount) return;
            pulseTint = tint;
            pulseStrength = strength;
            pulseSeconds = seconds;
            pulseStart = Time.unscaledTime;
            PulseAmount = strength;
            dirty = true;
        }

        /// <summary>Static shortcut so gameplay code needn't null-check.</summary>
        public static void Hit(Color tint, float strength, float seconds)
        {
            if (Instance != null) Instance.Pulse(tint, strength, seconds);
        }

        void Update()
        {
            float now = Time.unscaledTime;
            if (MoodBlend < 1f)
            {
                MoodBlend = Mathf.Clamp01((now - blendStart) / blendSeconds);
                float s = MoodBlend * MoodBlend * (3f - 2f * MoodBlend);
                current = PostFxMoodValues.Lerp(from, to, s);
                dirty = true;
            }
            if (pulseStrength > 0f)
            {
                float t = (now - pulseStart) / pulseSeconds;
                if (t >= 1f) { pulseStrength = 0f; PulseAmount = 0f; }
                else { float k = 1f - t; PulseAmount = pulseStrength * k * k; }
                dirty = true;
            }
            float danger = DangerNow(now);
            if (danger > 0.001f || Danger > 0.001f) { Danger = danger; dirty = true; }
            if (dirty) { Apply(); dirty = false; }
        }

        /// <summary>The tension vignette: lowest local crew health and the closing phase. No allocations.</summary>
        static float DangerNow(float now)
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State != GameState.Playing) return 0f;
            float lowest = 1f;
            for (int i = 0; i < gm.Crew.Count; i++)
            {
                CrewMember c = gm.Crew[i];
                if (c == null || !c.IsAlive || c.health == null || !Net.IsLocalSlot(c.slot)) continue;
                lowest = Mathf.Min(lowest, c.health.current / Mathf.Max(1f, c.health.max));
            }
            float breath = 0.5f + 0.5f * Mathf.Sin(now * 3.2f);
            float d = 0f;
            if (lowest < LowHealthFraction) d = 0.1f * (0.6f + 0.4f * breath);
            if (gm.Phase == DayPhase.Closing) d = Mathf.Max(d, 0.04f * breath);
            return d;
        }

        void Apply()
        {
            float p = PulseAmount;
            if (color != null)
            {
                color.postExposure.value = current.postExposure;
                color.contrast.value = current.contrast;
                color.saturation.value = current.saturation;
                color.colorFilter.value = current.colorFilter;
            }
            if (split != null)
            {
                split.shadows.value = current.shadows;
                split.highlights.value = current.highlights;
            }
            if (bloom != null) bloom.intensity.value = current.bloom;
            if (grain != null) grain.intensity.value = Mathf.Clamp01(current.grain + 0.1f * p);
            if (vignette != null)
            {
                vignette.intensity.value = Mathf.Clamp01(current.vignette + 0.22f * p + Danger);
                Color baseTint = Color.Lerp(current.vignetteColor, new Color(0.35f, 0f, 0f), Mathf.Clamp01(Danger * 6f));
                vignette.color.value = Color.Lerp(baseTint, pulseTint * 0.7f, Mathf.Clamp01(p * 1.4f));
            }
            if (chroma != null) chroma.intensity.value = Mathf.Clamp01(restingChromatic + 0.55f * p);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (Profile != null)
            {
                for (int i = 0; i < Profile.components.Count; i++) if (Profile.components[i] != null) Destroy(Profile.components[i]);
                Destroy(Profile);
            }
        }
    }
}
