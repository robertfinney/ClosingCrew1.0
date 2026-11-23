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

        // ---------------------------------------------------------------- shock rifle (item p)

        /// <summary>
        /// The green energy bolt: a crackling orb head, jagged arcs flickering around it, green sparks shed into a
        /// trail and a flickering green light. Attach to the moving projectile.
        /// </summary>
        public static void BuildShockBolt(Transform bolt)
        {
            ParticleSystem head = System(bolt, "Orb", "electric_orb", 2, 2, true, false);
            ParticleSystem.MainModule m = head.main;
            m.startLifetime = 0.1f;
            m.startSpeed = 0f;
            m.startSize = new ParticleSystem.MinMaxCurve(0.75f, 0.95f);
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            m.startColor = new ParticleSystem.MinMaxGradient(ShockCore, ShockGreen);
            ParticleSystem.EmissionModule e = head.emission;
            e.rateOverTime = 40f;
            Frames(head, true);
            head.Play();

            ParticleSystem arcs = System(bolt, "Arcs", "electric_arcs", 4, 2, true, false);
            m = arcs.main;
            m.startLifetime = 0.07f;
            m.startSpeed = 0f;
            m.startSize = new ParticleSystem.MinMaxCurve(0.9f, 1.5f);
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            m.startColor = ShockGreen;
            e = arcs.emission;
            e.rateOverTime = 34f;
            Frames(arcs, true);
            arcs.Play();

            // The spark trail lives beside the bolt, not under it, so its sparks fade out instead of popping when the bolt goes (D3).
            ParticleSystem trail = System(bolt.parent != null ? bolt.parent : bolt, "Sparks", "electric_sparks", 4, 1, true, true);
            trail.transform.position = bolt.position;
            if (bolt.parent != null) trail.gameObject.AddComponent<TrailFollow>().target = bolt;
            m = trail.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.35f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 2.5f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.32f);
            m.startColor = new ParticleSystem.MinMaxGradient(ShockGreen, ShockCore);
            m.gravityModifier = 0.2f;
            ParticleSystem.ShapeModule sh = trail.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = 0.15f;
            e = trail.emission;
            e.rateOverTime = 70f;
            ParticleSystem.ColorOverLifetimeModule col = trail.colorOverLifetime;
            col.enabled = true;
            col.color = Fade(ShockGreen);
            Frames(trail, true);
            trail.Play();

            GameObject lg = new GameObject("Bolt Light");
            lg.transform.SetParent(bolt, false);
            Light l = lg.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = ShockGreen;
            l.range = 4.5f;
            l.intensity = 4f;
            l.shadows = LightShadows.None;
            lg.AddComponent<LightFlicker>().baseIntensity = 4f;
        }

        /// <summary>
        /// The shock rifle's muzzle flash (Juice plan, improvement 6): one frame-burst of the energy orb and a 0.07 s
        /// green light where the bolt leaves the gun. Runs on the host and on LAN clients (both spawn the bolt).
        /// </summary>
        public static void MuzzleFlash(Transform parent, Vector3 at)
        {
            GameObject go = new GameObject("Muzzle Flash");
            go.transform.SetParent(parent, false);
            go.transform.position = at;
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
            flash.Play();
            GameObject lg = new GameObject("Muzzle Light");
            lg.transform.SetParent(go.transform, false);
            Light l = lg.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = ShockGreen;
            l.range = 3.5f;
            l.intensity = 6f;
            l.shadows = LightShadows.None;
            Object.Destroy(lg, 0.07f);
            Object.Destroy(go, 0.3f);
        }

        /// <summary>A short green burst where a bolt hits or fizzles out (destroys itself).</summary>
        public static void ShockImpact(Transform parent, Vector3 at)
        {
            GameObject go = new GameObject("Shock Impact");
            go.transform.SetParent(parent, false);
            go.transform.position = at;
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
            col.color = Fade(ShockGreen);
            Frames(sparks, true);
            sparks.Play();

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
            col.color = Fade(ShockCore);
            e = flash.emission;
            e.rateOverTime = 0f;
            e.SetBursts(new[] { new ParticleSystem.Burst(0f, 2) });
            Frames(flash, true);
            flash.Play();
            Object.Destroy(go, 0.8f);
        }

        // ---------------------------------------------------------------- vodka fire (item q)

        /// <summary>
        /// The burning Vodka as animated 2D fire sprites: flipbook flames rising across the spill, with embers.
        /// Returns the flame and ember systems, so the fire can thin out as it burns down.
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
            Gradient g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            Frames(flames, false, 1f); // play the whole 16-frame cycle over each flame's life
            ParticleSystemRenderer r = flames.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.VerticalBillboard; // stays upright from the isometric camera
            r.pivot = new Vector3(0f, 0.45f, 0f); // flame base on the ground (sheet pivot: bottom centre)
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
            col.color = Fade(Color.white);
            Frames(embers, true);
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
    }
}
