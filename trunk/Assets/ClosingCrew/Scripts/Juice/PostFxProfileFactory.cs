using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ClosingCrew
{
    /// <summary>
    /// Builds the Closing Crew post-processing VolumeProfile (Style Guide Batch 4, item v; LEV-14b): a Darkest Dungeon
    /// grade, warm sodium light in cold dark fog, crushed blacks, gentle grain, a strong vignette and restrained bloom
    /// that only catches HDR lights (neon, lamps, fire).
    /// It lives in the runtime assembly (which references URP) so both the editor builder
    /// (Editor/PostFxProfileBuilder.cs, which bakes it to Resources) and <see cref="PostFx"/> (fallback when the asset
    /// is missing) share one set of values. The editor assembly only sees ScriptableObject, so it needs no URP reference.
    ///
    /// Cost: tonemapping, colour adjustments, split toning and lift/gamma/gain are all baked into URP's single colour
    /// grading LUT (one small pass), and vignette, grain and chromatic aberration are folded into the uber pass.
    /// The only real extra cost is bloom: half resolution, Dual filter, 4 iterations, no high quality filtering.
    /// The Mobile quality level gets its own cheaper setup (Juice pass 2, A42): see <see cref="ApplyTier"/>.
    /// </summary>
    public static class PostFxProfileFactory
    {
        /// <summary>Resources path (no extension) of the baked profile.</summary>
        public const string ResourcePath = "ClosingCrewPostFx";

        /// <summary>Resting chromatic aberration (pulses kick it up from here).</summary>
        public const float BaseChromatic = 0.04f;

        /// <summary>Film-grain response: lower puts more grain on mid-tones, so it shows at 100 % zoom (A41).</summary>
        public const float GrainResponse = 0.6f;

        /// <summary>Bloom passes on PC and on the Mobile quality level (A42).</summary>
        public const int BloomIterationsPC = 4, BloomIterationsMobile = 3;

        /// <summary>Index of the Mobile quality level in ProjectSettings/QualitySettings.asset (Android, iPhone and WebGL default to it).</summary>
        public const int MobileQualityLevel = 0;

        static int tierLevel = int.MinValue;
        static bool tierMobile;

        /// <summary>
        /// True when the running quality level is the Mobile tier. Read on every hit, spark and splat (Vfx.Mobile), so
        /// the answer is cached per quality level: QualitySettings.names allocates a new array on each call (D17).
        /// </summary>
        public static bool IsMobileTier
        {
            get
            {
                int level = QualitySettings.GetQualityLevel();
                if (level != tierLevel)
                {
                    tierLevel = level;
                    tierMobile = level == MobileQualityLevel;
                    if (!tierMobile)
                    {
                        string[] names = QualitySettings.names;
                        tierMobile = level >= 0 && level < names.Length && names[level] == "Mobile";
                    }
                }
                return tierMobile;
            }
        }

        /// <summary>
        /// Per-tier settings on a (runtime) profile. Mobile: quarter-resolution bloom with 3 passes and no resting
        /// chromatic aberration (URP then skips it in the uber pass until a hit pulse kicks it); grade, vignette and
        /// grain are kept. PC: half resolution, 4 passes. Returns the resting chromatic aberration for the tier.
        /// </summary>
        public static float ApplyTier(ScriptableObject profileObject, bool mobile)
        {
            VolumeProfile p = (VolumeProfile)profileObject;
            Bloom bloom;
            if (p.TryGet(out bloom))
            {
                bloom.downscale.Override(mobile ? BloomDownscaleMode.Quarter : BloomDownscaleMode.Half);
                bloom.maxIterations.Override(mobile ? BloomIterationsMobile : BloomIterationsPC);
            }
            FilmGrain grain;
            if (p.TryGet(out grain)) grain.response.Override(GrainResponse); // also on profiles baked before A41
            float chromatic = mobile ? 0f : BaseChromatic;
            ChromaticAberration ca;
            if (p.TryGet(out ca)) ca.intensity.Override(chromatic);
            return chromatic;
        }

        /// <summary>A new in-memory profile with every override set (Daytime mood).</summary>
        public static ScriptableObject CreateProfile()
        {
            VolumeProfile p = ScriptableObject.CreateInstance<VolumeProfile>();
            p.name = "ClosingCrewPostFx";
            Configure(p);
            return p;
        }

        /// <summary>
        /// Adds (or resets) every override on <paramref name="profileObject"/> (a VolumeProfile) and returns the
        /// components so the editor can save them as sub-assets.
        /// </summary>
        public static ScriptableObject[] Configure(ScriptableObject profileObject)
        {
            VolumeProfile p = (VolumeProfile)profileObject;

            // Neutral rather than ACES: the voxel atlas and the character sprites are hand-picked palettes, and ACES
            // shifts their hues (reds go orange, blues go purple) and darkens and desaturates everything by about a
            // stop. Neutral only rolls off the HDR highlights; the crushed blacks and contrast come from the grade
            // below, where they can be tuned per mood.
            Tonemapping tone = Get<Tonemapping>(p);
            tone.mode.Override(TonemappingMode.Neutral);

            PostFxMoodValues day = PostFxMoodValues.For(DayPhase.Daytime, false);

            ColorAdjustments color = Get<ColorAdjustments>(p);
            color.postExposure.Override(day.postExposure);
            color.contrast.Override(day.contrast);
            color.saturation.Override(day.saturation);
            color.colorFilter.Override(day.colorFilter);
            color.hueShift.Override(0f);

            // Cold shadows (fog, night sky), warm highlights (sodium lamps, fire).
            SplitToning split = Get<SplitToning>(p);
            split.shadows.Override(day.shadows);
            split.highlights.Override(day.highlights);
            split.balance.Override(-10f);

            // Slightly deepened blacks. Tuned on Windows against the captures: -0.05 crushed the inked sprites and the
            // dark voxel tones into solid black, so the lift is gentle and the gamma is neutral.
            LiftGammaGain lgg = Get<LiftGammaGain>(p);
            lgg.lift.Override(new Vector4(1f, 1f, 1f, -0.015f));
            lgg.gamma.Override(new Vector4(1f, 1f, 1f, 0f));
            lgg.gain.Override(new Vector4(1f, 1f, 1f, 0f));

            // Restrained bloom: threshold 1 so only HDR emissives (neon, lamps, fire, the shock rifle) glow.
            Bloom bloom = Get<Bloom>(p);
            bloom.threshold.Override(1.0f);
            bloom.intensity.Override(day.bloom);
            bloom.scatter.Override(0.6f);
            bloom.clamp.Override(32f);
            bloom.tint.Override(new Color(1f, 0.93f, 0.82f));
            bloom.highQualityFiltering.Override(false);
            bloom.filter.Override(BloomFilterMode.Dual);
            bloom.downscale.Override(BloomDownscaleMode.Half);
            bloom.maxIterations.Override(BloomIterationsPC);

            Vignette vig = Get<Vignette>(p);
            vig.color.Override(day.vignetteColor);
            vig.center.Override(new Vector2(0.5f, 0.5f));
            vig.intensity.Override(day.vignette);
            vig.smoothness.Override(0.45f);
            vig.rounded.Override(false);

            FilmGrain grain = Get<FilmGrain>(p);
            grain.type.Override(FilmGrainLookup.Thin2);
            grain.intensity.Override(day.grain);
            grain.response.Override(GrainResponse); // A41: 0.75 hid the grain; 0.6 still favours the shadows

            // Subtle at rest; PostFx.Pulse kicks it for hits and explosions.
            ChromaticAberration ca = Get<ChromaticAberration>(p);
            ca.intensity.Override(BaseChromatic);

            ScriptableObject[] all = new ScriptableObject[p.components.Count];
            for (int i = 0; i < all.Length; i++) all[i] = p.components[i];
            p.isDirty = true;
            return all;
        }

        static T Get<T>(VolumeProfile p) where T : VolumeComponent
        {
            T c;
            if (!p.TryGet(out c)) c = p.Add<T>(false);
            c.active = true;
            return c;
        }
    }

    /// <summary>The graded values one mood blends toward. Pure data, so EditMode tests can check the moods.</summary>
    public struct PostFxMoodValues
    {
        public float postExposure, contrast, saturation, vignette, grain, bloom;
        public Color colorFilter, shadows, highlights, vignetteColor;

        /// <summary>
        /// Day: warm and slightly muted. Night: cold, darker, stronger vignette (the lamps stay warm through the
        /// highlights). Closing: a red cast and a blood-dark vignette. Mist: more desaturated, lower contrast, a warm
        /// grey (A4: the old cold blue-grey drowned the sodium palette).
        /// </summary>
        public static PostFxMoodValues For(DayPhase phase, bool mist)
        {
            PostFxMoodValues v;
            switch (phase)
            {
                case DayPhase.Nighttime:
                    // The night lighting is already dark; the grade adds mood (cold, desaturated) without crushing it.
                    v.postExposure = 0.3f; v.contrast = 10f; v.saturation = -16f;
                    v.colorFilter = new Color(0.95f, 0.96f, 1f); // less blue: the store reads warm against the cold outside (D6)
                    v.shadows = new Color(0.42f, 0.46f, 0.56f);
                    v.highlights = new Color(0.64f, 0.5f, 0.36f); // warm sodium and interior pools against cold shadows (D6)
                    v.vignette = 0.42f; v.vignetteColor = new Color(0.01f, 0.015f, 0.04f);
                    v.grain = 0.32f; v.bloom = 0.8f; // A41: 0.26 -> 0.32
                    break;
                case DayPhase.Closing:
                    v.postExposure = 0.2f; v.contrast = 12f; v.saturation = -10f;
                    v.colorFilter = new Color(1f, 0.84f, 0.8f);
                    v.shadows = new Color(0.52f, 0.44f, 0.46f);
                    v.highlights = new Color(0.6f, 0.5f, 0.44f);
                    v.vignette = 0.46f; v.vignetteColor = new Color(0.16f, 0.015f, 0.015f);
                    v.grain = 0.34f; v.bloom = 0.85f; // A41: 0.28 -> 0.34
                    break;
                default: // Daytime
                    v.postExposure = 0.12f; v.contrast = 8f; v.saturation = -6f;
                    v.colorFilter = new Color(1f, 0.97f, 0.92f);
                    v.shadows = new Color(0.46f, 0.48f, 0.53f);
                    v.highlights = new Color(0.55f, 0.51f, 0.46f);
                    v.vignette = 0.34f; v.vignetteColor = Color.black;
                    v.grain = 0.25f; v.bloom = 0.55f; // A41: 0.18 -> 0.25, visible at 100 % zoom
                    break;
            }
            if (mist)
            {
                v.postExposure += 0.05f;
                v.contrast -= 2f;   // evaluation D1: a flatter grade hid the mist
                v.saturation -= 8f;
                v.colorFilter = Color.Lerp(v.colorFilter, new Color(0.92f, 0.9f, 0.86f), 0.5f); // A4: was (0.86, 0.9, 0.92)
                v.shadows = Color.Lerp(v.shadows, new Color(0.52f, 0.51f, 0.49f), 0.4f);       // A4: warm grey, was (0.5, 0.52, 0.55)
                v.vignette += 0.04f;
                v.grain += 0.04f;
            }
            return v;
        }

        public static PostFxMoodValues Lerp(PostFxMoodValues a, PostFxMoodValues b, float t)
        {
            PostFxMoodValues v;
            v.postExposure = Mathf.Lerp(a.postExposure, b.postExposure, t);
            v.contrast = Mathf.Lerp(a.contrast, b.contrast, t);
            v.saturation = Mathf.Lerp(a.saturation, b.saturation, t);
            v.vignette = Mathf.Lerp(a.vignette, b.vignette, t);
            v.grain = Mathf.Lerp(a.grain, b.grain, t);
            v.bloom = Mathf.Lerp(a.bloom, b.bloom, t);
            v.colorFilter = Color.Lerp(a.colorFilter, b.colorFilter, t);
            v.shadows = Color.Lerp(a.shadows, b.shadows, t);
            v.highlights = Color.Lerp(a.highlights, b.highlights, t);
            v.vignetteColor = Color.Lerp(a.vignetteColor, b.vignetteColor, t);
            return v;
        }
    }
}
