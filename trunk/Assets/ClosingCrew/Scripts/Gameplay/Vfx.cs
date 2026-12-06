using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ClosingCrew
{
    /// <summary>
    /// Runtime VFX built from the Style Guide Generation Agent's ink-style sprite sheets
    /// (Tools/VfxArt/generate_vfx.py, rendered into Art/VFX/Resources): the 2D fire flipbook for burning Vodka (item q)
    /// and the green electrical energy for the Alien Shock Rifle bolt (item p). Built from Particle Systems with shared
    /// materials; if a sheet is missing, a soft glow stands in, so the game never breaks.
    /// The shock rifle's effects (impact burst, muzzle flash, the bolt's orb / arcs / light and its spark trail) are
    /// pooled (D11, improvement 12): built once, then reused. A pooled effect stays under the parent it last played in
    /// (the world root), so it dies with the world; the pool skips dead entries.
    /// Juice pass 2 (LEV-85): the warm muzzle flash of every other gun (A5), the inked hit spark (A12), the shock
    /// effects' dark edge ring (A3), an enemy death's ink ring and corpse splat (A19), and the Mobile budget (A47:
    /// no bolt light, half the trail and fire particles, at most <see cref="MobileFlashLights"/> flash lights at once).
    /// </summary>
    public static class Vfx
    {
        public struct Sheet
        {
            public Texture2D texture;
            public int columns, rows;
            public bool IsArt { get { return texture != null && texture != UiSkin.Soft; } }
        }

        static readonly Dictionary<string, Sheet> sheets = new Dictionary<string, Sheet>();
        static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();

        public static readonly Color ShockGreen = new Color(0.25f, 1f, 0.5f);
        public static readonly Color ShockCore = new Color(0.9f, 1f, 0.94f);
        /// <summary>A5: the warm muzzle light, #FFB050.</summary>
        public static readonly Color MuzzleWarm = new Color(1f, 0.69f, 0.31f);
        /// <summary>A19: the splat left under a corpse, #3E0806 (blood) and #2A3A1C (zombie ichor).</summary>
        public static readonly Color SplatBlood = new Color(0.243f, 0.031f, 0.024f);
        public static readonly Color SplatZombie = new Color(0.165f, 0.227f, 0.11f);

        /// <summary>A3: the additive (energy) intensity. Was 1.6, which blew the shock orbs out to white discs under bloom.</summary>
        public const float AdditiveIntensity = 1f;
        /// <summary>A47: flash lights (muzzle, hit) allowed at once on the Mobile tier, on top of the scene's own lights.</summary>
        public const int MobileFlashLights = 2;

        // Colour-over-lifetime gradients, built once (building a system allocates no gradients).
        static readonly ParticleSystem.MinMaxGradient FadeGreen = Fade(ShockGreen);
        static readonly ParticleSystem.MinMaxGradient FadeCore = Fade(ShockCore);
        static readonly ParticleSystem.MinMaxGradient FadeWhite = Fade(Color.white);
        static readonly ParticleSystem.MinMaxGradient FlameFade = FlameAlpha();
        // A12: the hit spark cools from its sprite's #FFE27A to #C8361A (warm), or from bone to aged gold (cold:
        // metal on metal, e.g. a robot), fading out over the last half.
        static readonly ParticleSystem.MinMaxGradient SparkWarm = Cool(Color.white, new Color(0.784f, 0.212f, 0.102f));
        static readonly ParticleSystem.MinMaxGradient SparkCold = Cool(new Color(0.91f, 0.86f, 0.74f), new Color(0.54f, 0.416f, 0.227f));
        static readonly ParticleSystem.MinMaxGradient SplatFade = Hold(0.85f);

        /// <summary>A47: true on the Mobile quality level (WebGL, Android, iPhone), where the VFX budget is halved.</summary>
        public static bool Mobile { get { return PostFxProfileFactory.IsMobileTier; } }

        // A47: flash lights lit right now (counted on every tier, capped on Mobile).
        static int litFlashes;

        internal static bool TakeFlashLight()
        {
            if (Mobile && litFlashes >= MobileFlashLights) return false;
            litFlashes++;
            return true;
        }

        internal static void GiveFlashLight() { if (litFlashes > 0) litFlashes--; }

        /// <summary>Flash lights lit right now (tests and the perf overlay).</summary>
        public static int LitFlashLights { get { return litFlashes; } }

        // ---------------------------------------------------------------- particle budget (R2 / A47)

        /// <summary>A47: live particles allowed at once on the Mobile tier (the 10/10 bar: at most 150 with 30 enemies).</summary>
        public const int MobileParticleBudget = 150;

        // Effects playing right now (pooled, added on Play, dropped on Release) and the fires' own systems
        // (BuildFire: vodka, Molotov, hell-portal rim), which are not pooled.
        static readonly List<VfxPooled> playing = new List<VfxPooled>();
        static readonly List<ParticleSystem> fires = new List<ParticleSystem>();

        internal static void Playing(VfxPooled p) { if (!playing.Contains(p)) playing.Add(p); }
        internal static void Stopped(VfxPooled p) { playing.Remove(p); }

        /// <summary>
        /// A47: particles alive right now in every Vfx effect and fire, on any tier (tests, the perf overlay and
        /// -ccStylePerf can log it). FlamePuff's smoke and flame cards are sprites, not particles: they are capped by
        /// their own pools (64 smoke, 48 flame cards).
        /// </summary>
        public static int LiveParticles
        {
            get
            {
                int n = 0;
                for (int i = playing.Count - 1; i >= 0; i--)
                {
                    VfxPooled p = playing[i];
                    if (p == null) { playing.RemoveAt(i); continue; }
                    for (int k = 0; k < p.systems.Length; k++) if (p.systems[k] != null) n += p.systems[k].particleCount;
                }
                for (int i = fires.Count - 1; i >= 0; i--)
                {
                    if (fires[i] == null) { fires.RemoveAt(i); continue; }
                    n += fires[i].particleCount;
                }
                return n;
            }
        }

        /// <summary>The most live particles seen since the last <see cref="ResetPeakParticles"/> (the Mobile frame-rate
        /// capture logs it next to the fps).</summary>
        public static int PeakParticles { get; private set; }

        public static void ResetPeakParticles() { PeakParticles = 0; }

        /// <summary>
        /// A47: how many of <paramref name="wanted"/> new particles fit right now: all of them on PC; on Mobile only up
        /// to <see cref="MobileParticleBudget"/> live particles. A cosmetic burst over budget shrinks or skips (gameplay
        /// effects never ask). Also tracks <see cref="PeakParticles"/>.
        /// </summary>
        public static int Budget(int wanted)
        {
            int live = LiveParticles;
            if (live + wanted > PeakParticles) PeakParticles = live + Mathf.Max(0, wanted);
            if (!Mobile) return wanted;
            return Mathf.Clamp(MobileParticleBudget - live, 0, wanted);
        }

        /// <summary>A47: true when <paramref name="wanted"/> more particles fit the Mobile budget (always on PC).</summary>
        public static bool Afford(int wanted) { return Budget(wanted) >= wanted; }

        public static Sheet Get(string name, int columns, int rows)
        {
            Sheet s;
            if (sheets.TryGetValue(name, out s) && s.texture != null) return s;
            Texture2D t = Resources.Load<Texture2D>(name);
            s = t != null ? new Sheet { texture = t, columns = columns, rows = rows } : new Sheet { texture = UiSkin.Soft, columns = 1, rows = 1 };
            sheets[name] = s;
            return s;
        }

        /// <summary>A shared material for a sheet: additive (energy) or alpha-blended (fire).</summary>
        public static Material Mat(string name, bool additive, Sheet s)
        {
            string key = name + (additive ? "+" : "a");
            Material m;
            if (materials.TryGetValue(key, out m) && m != null) return m;
            Shader sh = Resources.Load<Shader>(additive ? "ClosingCrewGlow" : "ClosingCrewParticleAlpha");
            if (sh == null) return null;
            m = new Material(sh) { name = "Vfx " + key, hideFlags = HideFlags.DontSave };
            m.SetTexture("_MainTex", s.texture);
            if (additive) { m.SetColor("_Color", Color.white); m.SetFloat("_Intensity", AdditiveIntensity); }
            materials[key] = m;
            return m;
        }

        /// <summary>A configured particle system child (not playing until Play), with the sheet's flipbook set up.</summary>
        public static ParticleSystem System(Transform parent, string name, string sheetName, int cols, int rows, bool additive, bool worldSpace)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = ps.main;
            main.simulationSpace = worldSpace ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
            main.playOnAwake = false;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = 64;
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = false;
            Sheet s = Get(sheetName, cols, rows);
            if (s.IsArt && (s.columns > 1 || s.rows > 1))
            {
                ParticleSystem.TextureSheetAnimationModule tsa = ps.textureSheetAnimation;
                tsa.enabled = true;
                tsa.numTilesX = s.columns;
                tsa.numTilesY = s.rows;
            }
            ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = Mat(sheetName, additive, s);
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.sortMode = ParticleSystemSortMode.YoungestInFront;
            return ps;
        }

        static void Frames(ParticleSystem ps, bool randomFrame, float cycles = 1f)
        {
            ParticleSystem.TextureSheetAnimationModule tsa = ps.textureSheetAnimation;
            if (!tsa.enabled) return;
            int n = tsa.numTilesX * tsa.numTilesY;
            if (randomFrame)
            {
                tsa.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
                tsa.startFrame = new ParticleSystem.MinMaxCurve(0f, n - 1);
            }
            tsa.cycleCount = Mathf.Max(1, Mathf.RoundToInt(cycles));
        }

        /// <summary>A one-shot burst: the system stops by itself after its t = 0 bursts, so the pool can tell when it is done.</summary>
        static void OneShot(ParticleSystem ps)
        {
            ParticleSystem.MainModule m = ps.main;
            m.loop = false;
            m.duration = 0.1f;
        }

        // ---------------------------------------------------------------- pool (D11, improvement 12)

        internal enum Kind { Impact, Muzzle, BoltHead, Trail, MuzzleWarm, HitSpark, InkRing, Splat }

        static readonly Stack<VfxPooled>[] pools = NewPools(8);

        static Stack<VfxPooled>[] NewPools(int n)
        {
            Stack<VfxPooled>[] p = new Stack<VfxPooled>[n];
            for (int i = 0; i < n; i++) p[i] = new Stack<VfxPooled>();
            return p;
        }

        /// <summary>A pooled effect of this kind moved under parent, or null (build a new one). Skips entries that died with their world.</summary>
        static VfxPooled Take(Kind kind, Transform parent)
        {
            if (parent == null) return null; // a parentless effect would outlive the world: not pooled
            Stack<VfxPooled> s = pools[(int)kind];
            while (s.Count > 0)
            {
                VfxPooled p = s.Pop();
                if (p == null) continue;
                if (p.transform.parent != parent) p.transform.SetParent(parent, false);
                return p;
            }
            return null;
        }

        static VfxPooled Pooled(GameObject go, Kind kind, params ParticleSystem[] systems)
        {
            VfxPooled p = go.AddComponent<VfxPooled>();
            p.kind = kind;
            p.systems = systems;
            return p;
        }

        /// <summary>Back into the pool (hidden, still under its world). Parentless effects are destroyed instead.</summary>
        internal static void Release(VfxPooled p)
        {
            if (p == null || p.inPool) return;
            Stopped(p);
            if (p.transform.parent == null) { Object.Destroy(p.gameObject); return; }
            p.inPool = true;
            p.gameObject.SetActive(false);
            pools[(int)p.kind].Push(p);
        }

        /// <summary>Pooled effects still alive (tests: 0 once the world is gone).</summary>
        public static int PooledCount
        {
            get
            {
                int n = 0;
                for (int k = 0; k < pools.Length; k++)
                    foreach (VfxPooled p in pools[k]) if (p != null) n++;
                return n;
            }
        }

        /// <summary>Drops every pooled entry (the effects themselves die with their world).</summary>
        public static void ClearPool()
        {
            for (int k = 0; k < pools.Length; k++) pools[k].Clear();
            playing.Clear();
            fires.Clear();
        }

        // ---------------------------------------------------------------- shock rifle (item p)

        /// <summary>
        /// The green energy bolt: a crackling orb head, jagged arcs flickering around it, green sparks shed into a
        /// trail and a flickering green light. Attach to the moving projectile. Pooled when the bolt has a parent:
        /// hand the head back with <see cref="ReleaseShockBolt"/> before destroying the bolt.
        /// </summary>
        public static void BuildShockBolt(Transform bolt)
        {
            Transform world = bolt.parent;
            VfxPooled head = Take(Kind.BoltHead, world != null ? bolt : null);
            if (head == null) head = BuildBoltHead(bolt);
            head.transform.localPosition = Vector3.zero;
            head.Play(bolt.position);
            // A47: no bolt light on Mobile (pixelLightCount 2; the muzzle flash keeps its light). Checked per bolt, so a
            // quality change in the options applies to the next shot.
            Light boltLight = head.GetComponentInChildren<Light>(true);
            if (boltLight != null) boltLight.gameObject.SetActive(!Mobile);

            // The spark trail lives beside the bolt, not under it, so its sparks fade out instead of popping when the bolt goes (D3).
            VfxPooled trail = Take(Kind.Trail, world);
            if (trail == null) trail = BuildTrail(world != null ? world : bolt, world == null);
            trail.target = world != null ? bolt : null;
            ParticleSystem.EmissionModule te = trail.systems[0].emission;
            te.rateOverTime = Mobile ? TrailRateMobile : TrailRate; // A47
            trail.Play(bolt.position);
        }

        /// <summary>A47: the bolt's spark trail rate on PC and on Mobile.</summary>
        public const float TrailRate = 70f, TrailRateMobile = 35f;

        /// <summary>A3: the orb's rate and size (were 40 / s at 0.75-0.95: about four white discs on top of each other).</summary>
        public const float OrbRate = 20f, OrbSizeMin = 0.55f, OrbSizeMax = 0.7f;

        /// <summary>
        /// A3: the dark-green (#0A3A1C) jagged ring under an additive shock effect. Alpha-blended, so it stays dark
        /// under bloom and gives the green energy the ink edge everything else has. Drawn behind the additive layers.
        /// </summary>
        static ParticleSystem EdgeRing(Transform parent, float size, float life, bool burst)
        {
            ParticleSystem ring = System(parent, "Edge", "shock_ring", 2, 1, false, false);
            ParticleSystem.MainModule m = ring.main;
            m.startLifetime = life;
            m.startSpeed = 0f;
            m.startSize = size;
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            m.startColor = Color.white;
            m.maxParticles = 4;
            ParticleSystem.EmissionModule e = ring.emission;
            if (burst)
            {
                e.rateOverTime = 0f;
                e.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
                Frames(ring, false); // whole ring, then the broken ring
                OneShot(ring);
            }
            else
            {
                e.rateOverTime = OrbRate;
                Frames(ring, true);
            }
            ring.GetComponent<ParticleSystemRenderer>().sortingFudge = 10f; // behind the additive orb (larger = further back)
            return ring;
        }

        static VfxPooled BuildBoltHead(Transform bolt)
        {
            GameObject go = new GameObject("Bolt Fx");
            go.transform.SetParent(bolt, false);
            ParticleSystem edge = EdgeRing(go.transform, 0.85f, 0.1f, false);
            ParticleSystem head = System(go.transform, "Orb", "electric_orb", 2, 2, true, false);
            ParticleSystem.MainModule m = head.main;
            m.startLifetime = 0.1f;
            m.startSpeed = 0f;
            m.startSize = new ParticleSystem.MinMaxCurve(OrbSizeMin, OrbSizeMax);
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            m.startColor = new ParticleSystem.MinMaxGradient(ShockCore, ShockGreen);
            ParticleSystem.EmissionModule e = head.emission;
            e.rateOverTime = OrbRate;
            Frames(head, true);

            ParticleSystem arcs = System(go.transform, "Arcs", "electric_arcs", 4, 2, true, false);
            m = arcs.main;
            m.startLifetime = 0.07f;
            m.startSpeed = 0f;
            m.startSize = new ParticleSystem.MinMaxCurve(0.9f, 1.5f);
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            m.startColor = ShockGreen;
            e = arcs.emission;
            e.rateOverTime = 34f;
            Frames(arcs, true);

            GameObject lg = new GameObject("Bolt Light");
            lg.transform.SetParent(go.transform, false);
            Light l = lg.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = ShockGreen;
            l.range = 4.5f;
            l.intensity = 4f;
            l.shadows = LightShadows.None;
            lg.AddComponent<LightFlicker>().baseIntensity = 4f;

            VfxPooled p = Pooled(go, Kind.BoltHead, edge, head, arcs);
            p.held = true; // lives as long as its bolt
            return p;
        }

        static VfxPooled BuildTrail(Transform parent, bool underBolt)
        {
            ParticleSystem trail = System(parent, "Sparks", "electric_sparks", 4, 1, true, true);
            ParticleSystem.MainModule m = trail.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.35f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 2.5f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.32f);
            m.startColor = new ParticleSystem.MinMaxGradient(ShockGreen, ShockCore);
            m.gravityModifier = 0.2f;
            ParticleSystem.ShapeModule sh = trail.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = 0.15f;
            ParticleSystem.EmissionModule e = trail.emission;
            e.rateOverTime = Mobile ? TrailRateMobile : TrailRate;
            ParticleSystem.ColorOverLifetimeModule col = trail.colorOverLifetime;
            col.enabled = true;
            col.color = FadeGreen;
            Frames(trail, true);
            VfxPooled p = Pooled(trail.gameObject, Kind.Trail, trail);
            p.held = underBolt; // no world to fade in: it dies with its bolt (as before)
            return p;
        }

        /// <summary>
        /// Hands a bolt's pooled orb / arcs / light back to the pool before the bolt is destroyed (the host's
        /// Projectile). A bolt destroyed without it (LAN client snapshot) just takes its head along; the pool skips it.
        /// </summary>
        public static void ReleaseShockBolt(Transform bolt)
        {
            if (bolt == null || bolt.parent == null) return;
            for (int i = 0; i < bolt.childCount; i++)
            {
                VfxPooled p = bolt.GetChild(i).GetComponent<VfxPooled>();
                if (p == null || p.kind != Kind.BoltHead) continue;
                p.StopAndClear();
                p.transform.SetParent(bolt.parent, false);
                Release(p);
                return;
            }
        }

        /// <summary>
        /// The shock rifle's muzzle flash (Juice plan, improvement 6): one frame-burst of the energy orb and a 0.07 s
        /// green light where the bolt leaves the gun. Runs on the host and on LAN clients (both spawn the bolt).
        /// </summary>
        public static void MuzzleFlash(Transform parent, Vector3 at)
        {
            VfxPooled p = Take(Kind.Muzzle, parent);
            if (p == null) p = BuildMuzzleFlash(parent);
            p.Play(at);
        }

        /// <summary>
        /// A5: the muzzle flash for a projectile style. Only the shock rifle keeps the green energy flash; every
        /// pistol, SMG, rifle, shotgun and rocket gets the warm inked star (size 0.6, pellets 0.8, rockets 1.0;
        /// 50 ms) and a 40 ms #FFB050 light (intensity 3, range 3). Bows and thrown weapons have no flash.
        /// </summary>
        public static void MuzzleFlash(Transform parent, Vector3 at, ProjectileStyle style)
        {
            if (style == ProjectileStyle.Shock) { MuzzleFlash(parent, at); return; }
            float size = WarmMuzzleSize(style);
            if (size <= 0f) return;
            VfxPooled p = Take(Kind.MuzzleWarm, parent);
            if (p == null) p = BuildWarmMuzzle(parent);
            ParticleSystem.MainModule m = p.systems[0].main;
            m.startSize = size;
            p.Play(at);
        }

        /// <summary>A5: the warm flash's size for a style (0 = no flash: bows, crossbows, knives, avocados).</summary>
        public static float WarmMuzzleSize(ProjectileStyle style)
        {
            switch (style)
            {
                case ProjectileStyle.Bullet: return 0.6f;
                case ProjectileStyle.Pellet: return 0.8f;
                case ProjectileStyle.Rocket: return 1f;
            }
            return 0f;
        }

        static VfxPooled BuildWarmMuzzle(Transform parent)
        {
            GameObject go = new GameObject("Muzzle Flash Warm");
            go.transform.SetParent(parent, false);
            ParticleSystem flash = WarmStar(go.transform, 0.6f, 0.05f);
            GameObject lg = new GameObject("Muzzle Light");
            lg.transform.SetParent(go.transform, false);
            Light l = lg.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = MuzzleWarm;
            l.range = 3f;
            l.intensity = 3f;
            l.shadows = LightShadows.None;
            l.enabled = false;
            VfxPooled p = Pooled(go, Kind.MuzzleWarm, flash);
            p.flashLight = l;
            p.lightTime = 0.04f;
            return p;
        }

        /// <summary>One inked warm star (muzzle_warm), alpha-blended so its ink edge survives bloom.</summary>
        static ParticleSystem WarmStar(Transform parent, float size, float life)
        {
            ParticleSystem flash = System(parent, "Flash", "muzzle_warm", 2, 2, false, false);
            ParticleSystem.MainModule m = flash.main;
            m.startLifetime = life;
            m.startSpeed = 0f;
            m.startSize = size;
            m.startRotation = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
            m.startColor = Color.white;
            m.maxParticles = 2;
            ParticleSystem.EmissionModule e = flash.emission;
            e.rateOverTime = 0f;
            e.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
            Frames(flash, true);
            OneShot(flash);
            flash.GetComponent<ParticleSystemRenderer>().sortingFudge = -10f; // over the body it flashes on
            return flash;
        }

        static VfxPooled BuildMuzzleFlash(Transform parent)
        {
            GameObject go = new GameObject("Muzzle Flash");
            go.transform.SetParent(parent, false);
            ParticleSystem edge = EdgeRing(go.transform, 1.3f, 0.08f, true);
            ParticleSystem flash = System(go.transform, "Flash", "electric_orb", 2, 2, true, false);
            ParticleSystem.MainModule m = flash.main;
            m.startLifetime = 0.08f;
            m.startSpeed = 0f;
            m.startSize = 1.2f;
            m.startColor = ShockCore;
            m.maxParticles = 2;
            ParticleSystem.EmissionModule e = flash.emission;
            e.rateOverTime = 0f;
            e.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
            Frames(flash, true);
            OneShot(flash);
            GameObject lg = new GameObject("Muzzle Light");
            lg.transform.SetParent(go.transform, false);
            Light l = lg.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = ShockGreen;
            l.range = 3.5f;
            l.intensity = 6f;
            l.shadows = LightShadows.None;
            l.enabled = false;
            VfxPooled p = Pooled(go, Kind.Muzzle, edge, flash);
            p.flashLight = l;
            p.lightTime = 0.07f;
            return p;
        }

        /// <summary>A short green burst where a bolt hits or fizzles out (returns itself to the pool when done).</summary>
        public static void ShockImpact(Transform parent, Vector3 at)
        {
            VfxPooled p = Take(Kind.Impact, parent);
            if (p == null) p = BuildShockImpact(parent);
            // A47: past the Mobile particle budget the burst sheds sparks (the ring and the flash always play)
            ParticleSystem.EmissionModule e = p.systems[1].emission;
            e.SetBurst(0, new ParticleSystem.Burst(0f, (short)Budget(Mobile ? ImpactSparksMobile : ImpactSparks)));
            p.Play(at);
        }

        /// <summary>Sparks in a shock impact burst on PC and on Mobile (A47).</summary>
        public const int ImpactSparks = 22, ImpactSparksMobile = 12;

        static VfxPooled BuildShockImpact(Transform parent)
        {
            GameObject go = new GameObject("Shock Impact");
            go.transform.SetParent(parent, false);
            // A3: the ink edge ring swells from 1.4 to 2.5 under the flash and breaks up as it goes
            ParticleSystem edge = EdgeRing(go.transform, 1.4f, 0.16f, true);
            ParticleSystem.SizeOverLifetimeModule grow = edge.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 2.5f / 1.4f));
            ParticleSystem.ColorOverLifetimeModule edgeFade = edge.colorOverLifetime;
            edgeFade.enabled = true;
            edgeFade.color = FadeWhite;
            ParticleSystem sparks = System(go.transform, "Burst", "electric_sparks", 4, 1, true, true);
            ParticleSystem.MainModule m = sparks.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.45f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(3f, 7f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.2f, 0.4f);
            m.startColor = new ParticleSystem.MinMaxGradient(ShockGreen, ShockCore);
            m.gravityModifier = 0.6f;
            ParticleSystem.ShapeModule sh = sparks.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = 0.1f;
            ParticleSystem.EmissionModule e = sparks.emission;
            e.rateOverTime = 0f;
            e.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)(Mobile ? ImpactSparksMobile : ImpactSparks)) }); // A47
            ParticleSystem.ColorOverLifetimeModule col = sparks.colorOverLifetime;
            col.enabled = true;
            col.color = FadeGreen;
            Frames(sparks, true);
            OneShot(sparks);

            ParticleSystem flash = System(go.transform, "Flash", "electric_orb", 2, 2, true, false);
            m = flash.main;
            m.startLifetime = 0.16f;
            m.startSpeed = 0f;
            m.startSize = 1.8f;
            m.startColor = ShockCore;
            ParticleSystem.SizeOverLifetimeModule size = flash.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.6f, 1f, 1.4f));
            col = flash.colorOverLifetime;
            col.enabled = true;
            col.color = FadeCore;
            e = flash.emission;
            e.rateOverTime = 0f;
            e.SetBursts(new[] { new ParticleSystem.Burst(0f, 2) });
            Frames(flash, true);
            OneShot(flash);
            return Pooled(go, Kind.Impact, edge, sparks, flash);
        }

        // ---------------------------------------------------------------- hit spark (A12)

        /// <summary>A12: sparks per hit on PC and on Mobile (A47).</summary>
        public const int HitSparks = 8, HitSparksMobile = 5;

        /// <summary>A hit spark with the warm (fire) palette.</summary>
        public static void HitSpark(Transform parent, Vector3 at) { HitSpark(parent, at, true); }

        /// <summary>
        /// A12: the impact of a landed melee, bullet, arrow or knife hit, and a robot's death sparks (A20, called by
        /// name from the Enemy Generation Agent's work). Eight inked shards streak out at 3-5 m/s and cool from #FFE27A
        /// to #C8361A over 120-200 ms (warm), or from bone to aged gold (cold: metal), under a 60 ms inked star
        /// flash (size 0.5). Pooled; runs on the host and on LAN clients alike.
        /// </summary>
        public static void HitSpark(Transform parent, Vector3 at, bool warm)
        {
            VfxPooled p = Take(Kind.HitSpark, parent);
            if (p == null) p = BuildHitSpark(parent);
            ParticleSystem sparks = p.systems[0];
            ParticleSystem.ColorOverLifetimeModule col = sparks.colorOverLifetime;
            col.color = warm ? SparkWarm : SparkCold;
            ParticleSystem.MainModule m = sparks.main;
            m.startColor = warm ? Color.white : new Color(0.91f, 0.86f, 0.74f);
            ParticleSystem.EmissionModule e = sparks.emission;
            e.SetBurst(0, new ParticleSystem.Burst(0f, (short)Budget(Mobile ? HitSparksMobile : HitSparks))); // A47: shrinks past the Mobile budget
            p.Play(at);
        }

        static VfxPooled BuildHitSpark(Transform parent)
        {
            GameObject go = new GameObject("Hit Spark");
            go.transform.SetParent(parent, false);
            ParticleSystem sparks = System(go.transform, "Sparks", "hit_spark", 4, 1, false, true);
            ParticleSystem.MainModule m = sparks.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.12f, 0.2f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(3f, 5f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.22f);
            m.startColor = Color.white;
            m.gravityModifier = 0.5f;
            m.maxParticles = HitSparks;
            ParticleSystem.ShapeModule sh = sparks.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = 0.05f;
            ParticleSystem.EmissionModule e = sparks.emission;
            e.rateOverTime = 0f;
            e.SetBursts(new[] { new ParticleSystem.Burst(0f, HitSparks) });
            ParticleSystem.ColorOverLifetimeModule col = sparks.colorOverLifetime;
            col.enabled = true;
            col.color = SparkWarm;
            ParticleSystem.SizeOverLifetimeModule size = sparks.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.4f));
            Frames(sparks, true);
            OneShot(sparks);
            ParticleSystemRenderer r = sparks.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch; // the shards streak along their flight (sheet drawn pointing +x)
            r.velocityScale = 0.04f;
            r.lengthScale = 1.6f;
            r.sortingFudge = -10f;
            ParticleSystem flash = WarmStar(go.transform, 0.5f, 0.06f);
            return Pooled(go, Kind.HitSpark, sparks, flash);
        }

        // ---------------------------------------------------------------- deaths (A19)

        /// <summary>
        /// A19: an enemy death's ink ring: a jagged #15110C ring lying on the floor that swells from 0.6 to 2.0 (times
        /// <paramref name="scale"/>) and breaks up over 0.3 s. Pooled.
        /// </summary>
        public static void InkRing(Transform parent, Vector3 at, float scale = 1f)
        {
            VfxPooled p = Take(Kind.InkRing, parent);
            if (p == null) p = BuildInkRing(parent);
            ParticleSystem.MainModule m = p.systems[0].main;
            m.startSize = 0.6f * scale;
            p.Play(at);
        }

        static VfxPooled BuildInkRing(Transform parent)
        {
            GameObject go = new GameObject("Ink Ring");
            go.transform.SetParent(parent, false);
            ParticleSystem ring = System(go.transform, "Ring", "ink_ring", 2, 1, false, false);
            ParticleSystem.MainModule m = ring.main;
            m.startLifetime = 0.3f;
            m.startSpeed = 0f;
            m.startSize = 0.6f;
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            m.startColor = Color.white;
            m.maxParticles = 1;
            ParticleSystem.EmissionModule e = ring.emission;
            e.rateOverTime = 0f;
            e.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
            ParticleSystem.SizeOverLifetimeModule size = ring.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f, 0f, 8f), new Keyframe(1f, 2f / 0.6f)));
            ParticleSystem.ColorOverLifetimeModule col = ring.colorOverLifetime;
            col.enabled = true;
            col.color = FadeWhite;
            Frames(ring, false);
            OneShot(ring);
            ring.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.HorizontalBillboard; // flat on the floor
            return Pooled(go, Kind.InkRing, ring);
        }

        /// <summary>
        /// A19: the splat left under a corpse, seen from above (ink_splat: a bone fill tinted to
        /// <paramref name="color"/> under a heavy ink edge), lying on the floor for 8 s (4 s on Mobile) and fading over
        /// the last 15 %.
        /// Drawn with the scorch decals, under the bodies. Pooled.
        /// </summary>
        public static void InkSplat(Transform parent, Vector3 at, Color color, float scale = 1f)
        {
            VfxPooled p = Take(Kind.Splat, parent);
            if (p == null) p = BuildInkSplat(parent);
            ParticleSystem.MainModule m = p.systems[0].main;
            m.startColor = color;
            m.startSize = new ParticleSystem.MinMaxCurve(1.1f * scale, 1.45f * scale);
            float life = Mobile ? SplatLifeMobile : SplatLife; // A47: half as many splats lying around on Mobile
            m.startLifetime = life;
            p.maxAge = life + 0.5f;
            p.Play(at);
        }

        /// <summary>A19: how long a corpse splat lies on the floor (A47: 4 s on Mobile).</summary>
        public const float SplatLife = 8f, SplatLifeMobile = 4f;

        static VfxPooled BuildInkSplat(Transform parent)
        {
            GameObject go = new GameObject("Ink Splat");
            go.transform.SetParent(parent, false);
            ParticleSystem splat = System(go.transform, "Splat", "ink_splat", 2, 2, false, true);
            ParticleSystem.MainModule m = splat.main;
            m.startLifetime = SplatLife;
            m.startSpeed = 0f;
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            m.maxParticles = 1;
            m.duration = SplatLife;
            m.loop = false;
            ParticleSystem.EmissionModule e = splat.emission;
            e.rateOverTime = 0f;
            e.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
            ParticleSystem.ColorOverLifetimeModule col = splat.colorOverLifetime;
            col.enabled = true;
            col.color = SplatFade;
            Frames(splat, true);
            ParticleSystemRenderer r = splat.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            r.sortingOrder = FirePatch.ScorchSortingOrder;
            if (r.sharedMaterial != null) r.sharedMaterial.renderQueue = FirePatch.ScorchRenderQueue; // under the bodies, like the scorch
            VfxPooled p = Pooled(go, Kind.Splat, splat);
            p.maxAge = SplatLife + 0.5f;
            return p;
        }

        // ---------------------------------------------------------------- vodka fire (item q)

        /// <summary>
        /// The burning Vodka as animated 2D fire sprites: flipbook flames rising across the spill, with embers.
        /// Returns the flame and ember systems, so the fire can thin out as it burns down.
        /// Not pooled: the FirePatch owns its systems (it thins them out) and destroys them with the fire.
        /// </summary>
        public static ParticleSystem[] BuildFire(Transform fire, float radius)
        {
            ParticleSystem flames = System(fire, "Flames", "fire_flipbook", 4, 4, false, true);
            ParticleSystem.MainModule m = flames.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.1f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.4f);
            m.startSize = new ParticleSystem.MinMaxCurve(radius * 0.7f, radius * 1.05f);
            m.startColor = Color.white;
            m.maxParticles = Mobile ? FireMaxMobile : FireMax; // A47
            ParticleSystem.ShapeModule sh = flames.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Circle;
            sh.radius = radius * 0.7f;
            sh.rotation = new Vector3(90f, 0f, 0f);
            ParticleSystem.EmissionModule e = flames.emission;
            e.rateOverTime = 16f;
            ParticleSystem.ColorOverLifetimeModule col = flames.colorOverLifetime;
            col.enabled = true;
            col.color = FlameFade;
            Frames(flames, false, 1f); // play the whole 16-frame cycle over each flame's life
            ParticleSystemRenderer r = flames.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.VerticalBillboard; // stays upright from the isometric camera
            r.pivot = new Vector3(0f, 0.45f, 0f); // flame base on the ground (sheet pivot: bottom centre)
            r.sortingOrder = FirePatch.FlameSortingOrder; // always over the scorch decal on the ground
            flames.Play();

            ParticleSystem embers = System(fire, "Embers", "fire_embers", 4, 1, false, true);
            m = embers.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.3f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(1f, 2.4f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.55f, 0.15f), new Color(1f, 0.9f, 0.4f));
            m.gravityModifier = -0.15f;
            sh = embers.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Circle;
            sh.radius = radius * 0.8f;
            sh.rotation = new Vector3(90f, 0f, 0f);
            m.maxParticles = Mobile ? 10 : 24;
            e = embers.emission;
            e.rateOverTime = Mobile ? 6f : 12f; // A47: half the embers on Mobile
            col = embers.colorOverLifetime;
            col.enabled = true;
            col.color = FadeWhite;
            Frames(embers, true);
            embers.GetComponent<ParticleSystemRenderer>().sortingOrder = FirePatch.FlameSortingOrder;
            embers.Play();
            fires.Add(flames); // A47: counted in LiveParticles
            fires.Add(embers);
            return new[] { flames, embers };
        }

        /// <summary>A47: the most flame cards one fire shows at once, on PC and on Mobile.</summary>
        public const int FireMax = 40, FireMaxMobile = 20;

        /// <summary>From a colour to another, fading out over the second half.</summary>
        static ParticleSystem.MinMaxGradient Cool(Color from, Color to)
        {
            Gradient g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(from, 0f), new GradientColorKey(to, 0.7f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.5f), new GradientAlphaKey(0f, 1f) });
            return new ParticleSystem.MinMaxGradient(g);
        }

        /// <summary>Full alpha until <paramref name="hold"/> of the life, then a fade to nothing.</summary>
        static ParticleSystem.MinMaxGradient Hold(float hold)
        {
            Gradient g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, hold), new GradientAlphaKey(0f, 1f) });
            return new ParticleSystem.MinMaxGradient(g);
        }

        static ParticleSystem.MinMaxGradient Fade(Color c)
        {
            Gradient g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(c, 0f), new GradientColorKey(c, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
            return new ParticleSystem.MinMaxGradient(g);
        }

        static ParticleSystem.MinMaxGradient FlameAlpha()
        {
            Gradient g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
            return new ParticleSystem.MinMaxGradient(g);
        }
    }

    /// <summary>
    /// A pooled shock-rifle effect (<see cref="Vfx"/>): plays, then hands itself back to the pool once its particles
    /// have finished. The spark trail follows its bolt and fades out when the bolt is gone; a bolt's head is held
    /// until <see cref="Vfx.ReleaseShockBolt"/>. No allocations per frame.
    /// </summary>
    public class VfxPooled : MonoBehaviour
    {
        /// <summary>The spark trail's bolt (null once it is gone or for other effects).</summary>
        public Transform target;
        internal Vfx.Kind kind;
        internal ParticleSystem[] systems;
        internal Light flashLight;
        internal float lightTime;
        internal bool held;
        internal bool inPool;
        /// <summary>Backstop: never playing longer than this (a corpse splat lies for 8 s).</summary>
        internal float maxAge = 2f;
        float age;
        bool following;
        bool lightCounted;

        /// <summary>Starts (or restarts) the effect at a world position.</summary>
        internal void Play(Vector3 at)
        {
            inPool = false;
            Vfx.Playing(this); // A47: counted in Vfx.LiveParticles until released
            age = 0f;
            following = target != null;
            transform.position = at;
            if (flashLight != null)
            {
                // A47: on Mobile at most Vfx.MobileFlashLights flashes light up at once; the rest flash unlit.
                if (!lightCounted) lightCounted = Vfx.TakeFlashLight();
                flashLight.enabled = lightCounted;
            }
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            for (int i = 0; i < systems.Length; i++)
            {
                systems[i].Clear(false);
                systems[i].Play(false);
            }
        }

        internal void StopAndClear()
        {
            for (int i = 0; i < systems.Length; i++) systems[i].Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        void LateUpdate()
        {
            if (following)
            {
                if (target != null) { transform.position = target.position; return; }
                following = false;
                for (int i = 0; i < systems.Length; i++) systems[i].Stop(false, ParticleSystemStopBehavior.StopEmitting);
                age = 0f;
            }
            if (held) return;
            age += Time.deltaTime;
            if (lightCounted && age >= lightTime) PutOutLight();
            if (age < 0.1f) return; // let the t = 0 bursts fire first
            if (age < maxAge) // backstop: never held longer than maxAge
                for (int i = 0; i < systems.Length; i++)
                    if (systems[i] != null && systems[i].IsAlive(false)) return;
            Vfx.Release(this);
        }

        void PutOutLight()
        {
            if (flashLight != null) flashLight.enabled = false;
            if (!lightCounted) return;
            lightCounted = false;
            Vfx.GiveFlashLight();
        }

        // A pooled flash released or destroyed with its world mid-flash still hands its light back.
        void OnDisable() { PutOutLight(); }

        void OnDestroy() { Vfx.Stopped(this); }
    }
}
