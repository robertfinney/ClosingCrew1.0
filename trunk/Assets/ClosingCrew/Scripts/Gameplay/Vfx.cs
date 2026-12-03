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

        // Colour-over-lifetime gradients, built once (building a system allocates no gradients).
        static readonly ParticleSystem.MinMaxGradient FadeGreen = Fade(ShockGreen);
        static readonly ParticleSystem.MinMaxGradient FadeCore = Fade(ShockCore);
        static readonly ParticleSystem.MinMaxGradient FadeWhite = Fade(Color.white);
        static readonly ParticleSystem.MinMaxGradient FlameFade = FlameAlpha();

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
            if (additive) { m.SetColor("_Color", Color.white); m.SetFloat("_Intensity", 1.6f); }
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

        internal enum Kind { Impact, Muzzle, BoltHead, Trail }

        static readonly Stack<VfxPooled>[] pools = { new Stack<VfxPooled>(), new Stack<VfxPooled>(), new Stack<VfxPooled>(), new Stack<VfxPooled>() };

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

            // The spark trail lives beside the bolt, not under it, so its sparks fade out instead of popping when the bolt goes (D3).
            VfxPooled trail = Take(Kind.Trail, world);
            if (trail == null) trail = BuildTrail(world != null ? world : bolt, world == null);
            trail.target = world != null ? bolt : null;
            trail.Play(bolt.position);
        }

        static VfxPooled BuildBoltHead(Transform bolt)
        {
            GameObject go = new GameObject("Bolt Fx");
            go.transform.SetParent(bolt, false);
            ParticleSystem head = System(go.transform, "Orb", "electric_orb", 2, 2, true, false);
            ParticleSystem.MainModule m = head.main;
            m.startLifetime = 0.1f;
            m.startSpeed = 0f;
            m.startSize = new ParticleSystem.MinMaxCurve(0.75f, 0.95f);
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            m.startColor = new ParticleSystem.MinMaxGradient(ShockCore, ShockGreen);
            ParticleSystem.EmissionModule e = head.emission;
            e.rateOverTime = 40f;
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

            VfxPooled p = Pooled(go, Kind.BoltHead, head, arcs);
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
            e.rateOverTime = 70f;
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

        static VfxPooled BuildMuzzleFlash(Transform parent)
        {
            GameObject go = new GameObject("Muzzle Flash");
            go.transform.SetParent(parent, false);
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
            VfxPooled p = Pooled(go, Kind.Muzzle, flash);
            p.flashLight = l;
            p.lightTime = 0.07f;
            return p;
        }

        /// <summary>A short green burst where a bolt hits or fizzles out (returns itself to the pool when done).</summary>
        public static void ShockImpact(Transform parent, Vector3 at)
        {
            VfxPooled p = Take(Kind.Impact, parent);
            if (p == null) p = BuildShockImpact(parent);
            p.Play(at);
        }

        static VfxPooled BuildShockImpact(Transform parent)
        {
            GameObject go = new GameObject("Shock Impact");
            go.transform.SetParent(parent, false);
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
            e.SetBursts(new[] { new ParticleSystem.Burst(0f, 22) });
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
            return Pooled(go, Kind.Impact, sparks, flash);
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
            m.maxParticles = 40;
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
            e = embers.emission;
            e.rateOverTime = 12f;
            col = embers.colorOverLifetime;
            col.enabled = true;
            col.color = FadeWhite;
            Frames(embers, true);
            embers.GetComponent<ParticleSystemRenderer>().sortingOrder = FirePatch.FlameSortingOrder;
            embers.Play();
            return new[] { flames, embers };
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
        float age;
        bool following;

        /// <summary>Starts (or restarts) the effect at a world position.</summary>
        internal void Play(Vector3 at)
        {
            inPool = false;
            age = 0f;
            following = target != null;
            transform.position = at;
            if (flashLight != null) flashLight.enabled = true;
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
            if (flashLight != null && flashLight.enabled && age >= lightTime) flashLight.enabled = false;
            if (age < 0.1f) return; // let the t = 0 bursts fire first
            if (age < 2f) // backstop: never held longer than 2 s
                for (int i = 0; i < systems.Length; i++)
                    if (systems[i] != null && systems[i].IsAlive(false)) return;
            Vfx.Release(this);
        }
    }
}
