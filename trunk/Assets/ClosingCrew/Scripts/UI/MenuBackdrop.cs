using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// The main menu's backdrop (Style Guide improvement 9, Studio Director approved): the store at night in the ink
    /// style. A brick front with a striped awning over the lit windows, the "Shop N Drop" neon pylon, sodium street lamps,
    /// parked cars and a hatched moon, every shape edged in ink (#15110C) with hatching in its shadow, through a warm-grey
    /// ground mist. Painted in code (no asset) on a 1920x1080 canvas, then drawn behind the menu each repaint with no
    /// allocations; two tileable mist layers drift across it.
    /// Layout (Juice pass 2, A6): no backdrop edge sits behind the tagline band (y 402-480 of the 1080-high menu). The
    /// roofline runs behind the first button and the raised parapet sits left of the text.
    /// Round 2 (R8, D15/D8): above 1080p the menu gets its own copy painted at the screen's resolution (up to 2160p), so
    /// the ink stays crisp instead of being stretched bilinearly. Painting runs on worker threads (time-sliced on WebGL)
    /// and the picture fades in when it is ready, so the menu never stalls on it. Release() frees the textures.
    /// </summary>
    public static class MenuBackdrop
    {
        /// <summary>The canvas every shape is laid out on, and the size of Scene.</summary>
        public const int Width = 1920, Height = 1080;
        const int MistW = 256, MistH = 128;
        const int AirStep = 4;              // the smooth light and mist are sampled every 4 canvas px and interpolated
        const float MaxScale = 2f;          // the screen copy is painted at up to 2x the canvas (3840x2160)
        const float ScaleSlack = 0.04f;     // within 4 % of the canvas or the painted copy, the texture is used as is
        const float SliceMs = 10f;          // main-thread paint budget per frame where there are no worker threads
        const float FadeIn = 0.4f;          // seconds for the painted scene to fade in over the menu's dark fill

        static Texture2D scene, crisp, mist;
        static float crispScale, shownAt = -1f;
        static PaintJob job;
        static readonly System.Diagnostics.Stopwatch clock = new System.Diagnostics.Stopwatch();

        // The ink palette (Documentation/Agents/28-StyleGuideGenerationAgent.md) and the night look: warm 2700 K interior,
        // sodium lamps, the neon sign's red, a warm-grey mist.
        static readonly Color Ink = new Color(0.082f, 0.067f, 0.047f);      // #15110C
        static readonly Color PoleInk = new Color(0.039f, 0.035f, 0.031f);  // #0A0908
        static readonly Color SkyTop = new Color(0.020f, 0.020f, 0.035f);
        static readonly Color SkyLow = new Color(0.080f, 0.070f, 0.080f);
        static readonly Color Wall = new Color(0.300f, 0.225f, 0.165f);
        static readonly Color WallDark = new Color(0.135f, 0.105f, 0.085f);
        static readonly Color Cornice = new Color(0.380f, 0.300f, 0.220f);
        static readonly Color Ground = new Color(0.050f, 0.046f, 0.048f);
        static readonly Color LotLine = new Color(0.196f, 0.183f, 0.157f);
        static readonly Color Warm = new Color(1.00f, 0.66f, 0.34f);
        static readonly Color Sodium = new Color(1.00f, 0.62f, 0.30f);
        static readonly Color Neon = new Color(1.00f, 0.227f, 0.165f);      // #FF3A2A
        static readonly Color NeonCore = new Color(1.00f, 0.93f, 0.88f);    // the white-hot core of the tube
        static readonly Color MistCol = new Color(0.55f, 0.54f, 0.50f);     // warm grey, as the in-game mist (A4, D15)
        static readonly Color Bone = new Color(0.91f, 0.86f, 0.74f);        // #E8DBBD
        static readonly Color CrewRed = new Color(0.54f, 0.10f, 0.08f);     // #8A1A14
        static readonly Color Metal = new Color(0.13f, 0.11f, 0.10f);
        static readonly Color Enamel = new Color(0.20f, 0.035f, 0.030f);
        static readonly Color MoonCol = new Color(0.60f, 0.55f, 0.44f);
        static readonly Color Tyre = new Color(0.04f, 0.035f, 0.035f);
        static readonly Color Hub = new Color(0.20f, 0.19f, 0.18f);
        static readonly Color CarGlass = new Color(0.05f, 0.05f, 0.06f);
        static readonly Color[] CarCols =
        {
            new Color(0.32f, 0.07f, 0.05f), new Color(0.15f, 0.17f, 0.16f), new Color(0.42f, 0.37f, 0.29f),
            new Color(0.14f, 0.11f, 0.085f), new Color(0.24f, 0.06f, 0.05f),
        };
        static readonly float[] Lamps = { 0.05f, 0.21f, 0.95f };                    // lamp-head u (the lens is at v 0.36)
        static readonly float[] Cars = { 0.12f, 0.305f, 0.49f, 0.735f, 0.875f };    // car-centre u, clear of the lamp poles
        static readonly Vector3[] Craters = { new Vector3(-14f, -12f, 10f), new Vector3(16f, 10f, 7f), new Vector3(-6f, 22f, 6f) };

        const float Horizon = 0.64f, Roof = 0.487f, ParapetTop = 0.462f;
        const float SignX0 = 1469f, SignX1 = 1718f, SignY0 = 196f, SignY1 = 389f; // the neon sign box, in pixels
        // The moon sits below and right of the roster's header plate (x 40-1240, y 26-138) when the roster shows this
        // picture, and left of the title logo (x >= 487) on the menu (D8).
        const float MoonX = 330f, MoonY = 215f, MoonR = 50f;

        /// <summary>The painted store scene on the 1920x1080 canvas (painted on first use; the roster shows it too).</summary>
        public static Texture2D Scene
        {
            get
            {
                if (scene == null)
                {
                    if (job != null && job.Scale == 1f) { job.Finish(); Install(job); }
                    else { var j = new PaintJob(1f); j.Finish(); Install(j); }
                }
                return scene;
            }
        }

        /// <summary>The tileable drifting mist layer (built on first use).</summary>
        public static Texture2D Mist { get { if (mist == null) mist = PaintMist(); return mist; } }

        /// <summary>Frees the painted textures (about 8 MB at 1080p, 41 MB at 4K) and stops any paint in progress. Call it
        /// when leaving the menu and the roster; the next Draw or Scene paints the picture again.</summary>
        public static void Release()
        {
            if (job != null) { job.Cancel(); job = null; }
            if (scene != null) Object.Destroy(scene);
            if (crisp != null) Object.Destroy(crisp);
            if (mist != null) Object.Destroy(mist);
            scene = crisp = mist = null;
            shownAt = -1f;
        }

        /// <summary>Draws the backdrop over the whole virtual screen (w x h), then a darkening veil for the buttons. Until
        /// the picture is painted, only the mist and the veil draw over the menu's dark fill; then it fades in.</summary>
        public static void Draw(float w, float h)
        {
            if (Event.current.type != EventType.Repaint) return;
            Texture2D t = Ready();
            Rect full = new Rect(0f, 0f, w, h);
            Color old = GUI.color;
            float now = Time.unscaledTime;
            if (t != null)
            {
                if (shownAt < 0f) shownAt = now;
                GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01((now - shownAt) / FadeIn));
                GUI.DrawTexture(full, t, ScaleMode.ScaleAndCrop);
            }
            // Two mist layers drifting at different speeds and scales (Repeat-wrapped UVs, no allocation).
            GUI.color = new Color(1f, 1f, 1f, 0.24f);
            GUI.DrawTextureWithTexCoords(new Rect(0f, h * 0.42f, w, h * 0.58f), Mist, new Rect(now * 0.006f, 0f, 1.6f, 1f));
            GUI.color = new Color(1f, 1f, 1f, 0.18f);
            GUI.DrawTextureWithTexCoords(new Rect(0f, h * 0.55f, w, h * 0.45f), Mist, new Rect(-now * 0.011f + 0.37f, 0.5f, 2.3f, 1f));
            // A veil down the centre keeps the buttons and title readable; the sides stay visible.
            GUI.color = new Color(0f, 0f, 0f, 0.42f);
            GUI.DrawTexture(new Rect(w * 0.30f, 0f, w * 0.40f, h), UiSkin.Soft, ScaleMode.StretchToFill);
            GUI.color = old;
        }

        /// <summary>Advances the paint and returns the texture to draw now (null until the first one is ready). The canvas
        /// copy is painted first; above 1080p a copy at the screen's resolution follows and replaces it on screen.</summary>
        static Texture2D Ready()
        {
            // ScaleAndCrop covers the screen, so the texture is 1:1 with the screen at the larger of the two ratios.
            float need = Mathf.Clamp(Mathf.Max(Screen.width / (float)Width, Screen.height / (float)Height), 1f, MaxScale);
            bool hi = need > 1f + ScaleSlack;
            if (job == null)
            {
                if (scene == null && crisp == null) job = new PaintJob(1f);
                else if (hi && (crisp == null || Mathf.Abs(crispScale - need) > ScaleSlack)) job = new PaintJob(need);
            }
            if (job != null)
            {
                job.Step(SliceMs);
                if (job.Done) Install(job);
            }
            if (!hi && scene != null && crisp != null) { Object.Destroy(crisp); crisp = null; } // the window shrank
            if (hi && crisp != null) return crisp;
            return scene != null ? scene : crisp;
        }

        static void Install(PaintJob j)
        {
            if (j == job) job = null;
            if (j.Scale == 1f)
            {
                if (scene != null) Object.Destroy(scene);
                scene = j.Upload("Menu Backdrop");
            }
            else
            {
                if (crisp != null) Object.Destroy(crisp);
                crisp = j.Upload("Menu Backdrop (screen)");
                crispScale = j.Scale;
            }
        }

        // ------------------------------------------------------------------ painting

        /// <summary>Pixel colour at (u, v) of the canvas: u left to right, v top to bottom, both 0-1.</summary>
        public static Color Sample(float u, float v)
        {
            float x = u * Width, y = v * Height;
            Color c = Base(x, y, 1f, out float ink);
            Air(u, v, out Color light, out float m);
            return Compose(c, ink, light, m, u, v, Mathf.FloorToInt(x), Mathf.FloorToInt(y));
        }

        /// <summary>Mist, light, vignette and film grain over the inked shapes. Ink keeps most of its weight in the mist
        /// and takes little of the light, so the edges stay crisp.</summary>
        static Color Compose(Color c, float ink, Color light, float m, float u, float v, int ix, int iy)
        {
            float mm = m * (1f - 0.5f * ink);
            c = Color.Lerp(c, MistCol * 0.16f + light, mm);
            c += light * ((1f - mm) * 0.55f * (1f - 0.8f * ink));
            float dx = (u - 0.5f) / 0.75f, dy = (v - 0.5f) / 0.62f;
            c *= Mathf.Lerp(1f, 0.35f, Mathf.Clamp01(dx * dx + dy * dy));
            float g = (Hash(ix + 1013, iy + 7919) - 0.5f) * 0.03f;
            c.r += g; c.g += g; c.b += g;
            c.a = 1f;
            return c;
        }

        /// <summary>The smooth part of the picture at (u, v): the added light (lamp halos and cones, the neon glow, the
        /// store's spill, the moon) and the ground-mist amount.</summary>
        static void Air(float u, float v, out Color light, out float m)
        {
            light = Color.black;
            for (int i = 0; i < Lamps.Length; i++)
            {
                float lu = Lamps[i];
                light += Sodium * (0.55f * Blob(u, v, lu, 0.36f, 0.03f, 0.04f));                       // lamp head halo
                if (v > 0.36f) light += Sodium * (0.20f * Cone(u, v, lu, 0.37f, 0.80f, 0.10f));        // cone through the mist
                light += Sodium * (0.30f * Blob(u, v, lu, 0.80f, 0.11f, 0.035f));                      // pool on the ground
            }
            const float su = (SignX0 + SignX1) * 0.5f / Width, sv = (SignY0 + SignY1) * 0.5f / Height;
            light += Neon * (0.45f * Blob(u, v, su, sv, 0.10f, 0.13f));                                // neon halo
            light += Neon * (0.16f * Blob(u, v, su, 0.72f, 0.13f, 0.05f));                             // its red wash on the asphalt
            light += Warm * (0.16f * Blob(u, v, 0.50f, Horizon - 0.03f, 0.40f, 0.06f));                // store front spill
            light += Warm * (0.20f * Blob(u, v, 0.50f, Horizon + 0.06f, 0.38f, 0.05f));                // on the lot in front
            light += MoonCol * (0.10f * Blob(u, v, MoonX / Width, MoonY / Height, 0.07f, 0.12f));     // moon halo
            light += Warm * (0.05f * Blob(u, v, 0.50f, Horizon, 0.70f, 0.18f));                        // warm haze on the horizon
            // Ground mist: fractal noise, thick near the ground and thin up high.
            float n = Fbm(u * 7f, v * 3.5f);
            float band = Mathf.Clamp01(1f - Mathf.Abs(v - 0.68f) / 0.20f);
            m = Mathf.Clamp01(band * (0.35f + 0.65f * n)) * 0.55f;
        }

        /// <summary>The inked shapes at canvas point (x, y), before light and mist. s is texture pixels per canvas pixel:
        /// every edge is antialiased over one texture pixel, so a 2x paint keeps lines as sharp as the 1080p one. ink is
        /// how much of the pixel is ink line.</summary>
        static Color Base(float x, float y, float s, out float ink)
        {
            ink = 0f;
            float u = x / Width, v = y / Height, hy = Horizon * Height;
            float sv = v / Horizon;
            Color c = v < Horizon ? Color.Lerp(SkyTop, SkyLow, sv * Mathf.Sqrt(sv)) : Color.Lerp(Ground, Ground * 0.7f, (v - Horizon) / 0.36f);

            // Stars: sparse, and kept out of the title column.
            if (v < 0.42f && Mathf.Abs(u - 0.5f) > 0.24f)
            {
                int cx = Mathf.FloorToInt(x / 28f), cy = Mathf.FloorToInt(y / 28f);
                if (Hash(cx + 91, cy + 17) < 0.07f)
                {
                    float sx = cx * 28 + 4 + Hash(cx, cy + 5) * 20f, sy = cy * 28 + 4 + Hash(cx + 3, cy) * 20f;
                    float d = Mathf.Sqrt((x - sx) * (x - sx) + (y - sy) * (y - sy));
                    c = Color.Lerp(c, Bone, 0.25f * Hash(cx + 7, cy + 7) * Mathf.Clamp01((1.6f - d) * s));
                }
            }

            // The moon: a bone disc hatched on its shadow side, three craters, inked.
            if (Mathf.Abs(x - MoonX) < MoonR + 2f && Mathf.Abs(y - MoonY) < MoonR + 2f)
            {
                float d = Mathf.Sqrt((x - MoonX) * (x - MoonX) + (y - MoonY) * (y - MoonY)) - MoonR;
                if (d < 1f)
                {
                    float nx = (x - MoonX) / MoonR, ny = (y - MoonY) / MoonR, lit = Mathf.Clamp01(0.62f - 0.75f * nx + 0.45f * ny);
                    Color col = Color.Lerp(MoonCol * 0.45f, MoonCol, lit);
                    for (int i = 0; i < Craters.Length; i++)
                    {
                        Vector3 k = Craters[i];
                        float dc = Mathf.Sqrt((x - MoonX - k.x) * (x - MoonX - k.x) + (y - MoonY - k.y) * (y - MoonY - k.y)) - k.z;
                        col = Fill(col, col * 0.78f, dc, s);
                        col = Line(col, Ink, Mathf.Abs(dc), 1.2f, s, ref ink);
                    }
                    if (lit < 0.55f && Hatch(x, -y, 6f)) col = Color.Lerp(col, Ink, 0.25f + 0.4f * (0.55f - lit));
                    c = Inked(c, col, d, 3f, s, ref ink);
                }
            }

            // The store: one block with a low parapet on the left, a moonlit cornice, brick courses hatched in the shadow
            // under the roof, a striped awning, the lit windows and the double doors.
            float roofY = Roof * Height, x0 = 0.10f * Width, x1 = 0.90f * Width;
            if (x > x0 - 2f && x < x1 + 2f && y > ParapetTop * Height - 2f && y < hy + 6f)
            {
                float dStore = Mathf.Min(SdBox(x, y, x0, roofY, x1, hy + 4f, 0f), SdBox(x, y, 0.11f * Width, ParapetTop * Height, 0.22f * Width, roofY + 2f, 0f));
                if (dStore < 1f)
                {
                    float t = Mathf.Clamp01((y - roofY) / (hy - roofY));
                    Color col = Color.Lerp(WallDark, Wall, Mathf.Pow(t, 1.4f));
                    if (Mathf.Repeat(y, 10f) < 1.2f) col = Color.Lerp(col, Ink, 0.14f);                      // brick courses
                    if (t < 0.6f && Hatch(x, y, 6f)) col = Color.Lerp(col, Ink, 0.25f * (1f - t / 0.6f) + 0.1f); // hatch under the roof
                    float capY = y < roofY ? ParapetTop * Height : roofY;
                    if (y - capY < 12f) col = Color.Lerp(Cornice, WallDark, (y - capY) / 14f);
                    if (y - capY < 3.5f) col = Color.Lerp(col, Bone, 0.30f);                                 // moonlit lip
                    col = Line(col, Ink, Mathf.Abs(y - capY - 12f), 2f, s, ref ink);
                    col = Line(col, Ink, Mathf.Abs(x - 0.10f * Width), 2.2f, s, ref ink);                    // pilasters between the bays
                    col = Line(col, Ink, Mathf.Abs(x - 0.22f * Width), 2.2f, s, ref ink);
                    col = Line(col, Ink, Mathf.Abs(x - 0.34f * Width), 2.2f, s, ref ink);
                    col = Line(col, Ink, Mathf.Abs(x - 0.66f * Width), 2.2f, s, ref ink);
                    col = Line(col, Ink, Mathf.Abs(x - 0.78f * Width), 2.2f, s, ref ink);
                    col = Line(col, Ink, Mathf.Abs(x - 0.90f * Width), 2.2f, s, ref ink);

                    // Awning: crew-red and bone stripes with a scalloped hem, dim at the top, lit from below.
                    const float sw = 24f;
                    float aT = hy - 0.098f * Height, aB = hy - 0.080f * Height, f = Mathf.Repeat(x - x0, sw) / sw;
                    float hem = aB + 7f * Mathf.Sqrt(Mathf.Max(0f, 1f - (2f * f - 1f) * (2f * f - 1f)));
                    if (x > 0.12f * Width && x < 0.88f * Width && y > aT - 2f && y < hem + 2f)
                    {
                        float dA = Mathf.Max(SdBox(x, y, 0.12f * Width, aT, 0.88f * Width, hem + 10f, 0f), y - hem);
                        Color a = Mathf.FloorToInt((x - x0) / sw) % 2 == 0 ? CrewRed : Bone;
                        a *= Mathf.Lerp(0.30f, 0.62f, Mathf.Clamp01((y - aT) / (hem - aT)));
                        if (f < 0.06f || f > 0.94f) a = Color.Lerp(a, Ink, 0.5f);
                        col = Inked(col, a, dA, 2.5f, s, ref ink);
                    }

                    // Windows: warm glass with stocked shelves behind, ink mullions; the double doors in the middle.
                    float wT = hy - 0.072f * Height, wB = hy - 0.012f * Height, dT = hy - 0.078f * Height;
                    bool isDoor = x > 0.465f * Width && x < 0.535f * Width;
                    float gT = isDoor ? dT : wT, gB = isDoor ? hy : wB;
                    if (y > gT - 3f && y < gB + 3f && x > 0.12f * Width - 3f && x < 0.88f * Width + 3f)
                    {
                        int pane = Mathf.FloorToInt(x / (Width / 26f));
                        Color g = Color.Lerp(Warm * 0.22f, Warm, 0.30f + 0.40f * Hash(pane, 7) + 0.10f * Noise(x / 32f, y / 27f));
                        int row = Mathf.FloorToInt((y - gT) / 22f), item = Mathf.FloorToInt(x / 7f);
                        float yy = Mathf.Repeat(y - gT, 22f);
                        if (!isDoor && row > 0)
                        {
                            if (yy > 19f - (5f + Hash(item, row) * 11f) && yy < 19f && Mathf.Repeat(x, 7f) > 1f)
                                g = Color.Lerp(g, Warm * (0.12f + 0.22f * Hash(item + 31, row)), 0.75f); // stock on the shelves
                            if (yy >= 19f && yy < 21.5f) g *= 0.30f;                                    // shelf edge
                        }
                        float ad = Mathf.Abs(x - 0.5f * Width);
                        if (isDoor && Mathf.Abs(y - (gT + gB) * 0.5f) < 2.5f && ad > 12f && ad < 50f) g *= 0.35f; // push bars
                        float dG = SdBox(x, y, isDoor ? 0.465f * Width : 0.12f * Width, gT, isDoor ? 0.535f * Width : 0.88f * Width, gB, 0f);
                        col = Inked(col, g, dG, 3f, s, ref ink);
                        if (y > gT && y < gB && !isDoor) col = Line(col, Ink, Mathf.Abs(Mathf.Repeat(x, Width / 26f) - 1f), 3f, s, ref ink);
                        if (isDoor) col = Line(col, Ink, ad, 4f, s, ref ink);
                    }
                    c = Inked(c, col, dStore, 3f, s, ref ink);
                }
            }

            // Parking-lot lines, then the cars with their contact shadows.
            if (y > hy + 30f && y < 0.775f * Height)
            {
                float lx = Mathf.Repeat(x - 0.04f * Width - (y - hy) * 0.18f, 0.1075f * Width);
                c = Line(c, LotLine, Mathf.Abs(lx - 6f), 4f, s, ref ink);
            }
            for (int i = 0; i < Cars.Length; i++)
            {
                float cx = Cars[i] * Width, by = 0.770f * Height;
                if (Mathf.Abs(x - cx) > 122f || y < by - 92f || y > by + 14f) continue;
                float ds = SdEllipse(x, y, cx, by + 2f, 118f, 10f);
                if (ds < 0f) c = Color.Lerp(c, Ink, 0.55f * Mathf.Clamp01(-ds / 6f));
                // Body, cabin and wheels form one inked silhouette.
                float dBody = SdBox(x, y, cx - 104f, by - 52f, cx + 104f, by - 12f, 14f);
                float tilt = (y - (by - 88f)) * 0.42f;
                float dCab = SdBox(x, y, cx - 62f - tilt * 0.3f, by - 88f, cx + 46f + tilt, by - 46f, 12f);
                float dW1 = Mathf.Sqrt((x - cx + 64f) * (x - cx + 64f) + (y - by + 14f) * (y - by + 14f)) - 18f;
                float dW2 = Mathf.Sqrt((x - cx - 64f) * (x - cx - 64f) + (y - by + 14f) * (y - by + 14f)) - 18f;
                float dCar = Mathf.Min(Mathf.Min(dBody, dCab), Mathf.Min(dW1, dW2));
                if (dCar >= 1f) continue;
                Color body = CarCols[i];
                Color k = Color.Lerp(body * 0.55f, body, Mathf.Clamp01((by - 12f - y) / 70f));
                if (dBody > -6f && y < by - 40f) k = Color.Lerp(k, Sodium, 0.30f);                                 // sodium rim on the shoulder
                float dGlass = SdBox(x, y, cx - 55f - tilt * 0.3f, by - 82f, cx + 40f + tilt, by - 52f, 8f);
                k = Inked(k, Color.Lerp(CarGlass, Sodium * 0.45f, Mathf.Clamp01((by - 52f - y) / 34f) * 0.7f), dGlass, 2f, s, ref ink);
                if (y > by - 82f && y < by - 52f) k = Line(k, Ink, Mathf.Abs(x - cx + 8f), 2.5f, s, ref ink);        // door pillar
                if (dBody < 0f && dBody > -40f && y > by - 46f && Hatch(x, y, 6f)) k = Color.Lerp(k, Ink, 0.25f);    // hatched lower flank
                float dw = Mathf.Min(dW1, dW2);
                if (dw < 1f) { k = Fill(k, Tyre, dw, s); k = Fill(k, Hub, dw + 11f, s); }
                c = Inked(c, k, dCar, 2.5f, s, ref ink);
            }

            // Street lamps: a 3 px pole (ink with a warm rim on the store side), a curved arm, and an angled cobra head
            // with a sodium rim over its glowing lens.
            for (int i = 0; i < Lamps.Length; i++)
            {
                float hx = Lamps[i] * Width;
                if (Mathf.Abs(x - hx) > 64f) continue;
                float dir = Lamps[i] < 0.5f ? 1f : -1f, ly = 0.36f * Height, px = hx - dir * 34f, side = (x - px) * dir;
                if (Mathf.Abs(x - px) < 3f && y > ly - 24f && y < 0.80f * Height)
                {
                    c = Color.Lerp(c, PoleInk, Mathf.Clamp01((2.5f - Mathf.Abs(x - px)) * s));
                    if (side > 0.5f && side < 2f) c = Color.Lerp(PoleInk, Sodium, 0.45f);
                    ink = 1f;
                }
                if (Mathf.Abs(x - px) < 9f && y > 0.80f * Height - 10f && y < 0.80f * Height) { c = PoleInk; ink = 1f; } // base plate
                float dArm = Mathf.Min(SdSeg(x, y, px, ly - 22f, px + dir * 14f, ly - 30f), SdSeg(x, y, px + dir * 14f, ly - 30f, hx - dir * 12f, ly - 10f));
                c = Line(c, PoleInk, dArm, 3f, s, ref ink);
                if (dArm < 2f) ink = 1f;
                float ang = dir * 10f * Mathf.Deg2Rad, rx = x - hx, ry = y - (ly - 6f), cs = Mathf.Cos(ang), sn = Mathf.Sin(ang);
                float qx = rx * cs + ry * sn, qy = -rx * sn + ry * cs;
                float dHead = Mathf.Max(SdEllipse(qx, qy, 0f, 0f, 22f, 9f), qy - 4f);
                if (dHead < 1f) c = Inked(c, qy < -4f ? Color.Lerp(Metal, Sodium, 0.35f) : Metal, dHead, 2f, s, ref ink);
                c = Fill(c, Color.Lerp(Sodium, Color.white, 0.6f), SdEllipse(x, y, hx, ly + 1f, 15f, 4.5f), s); // the lens
            }

            // The neon pylon: two posts and an enamel sign box with a neon border and "Shop N Drop" in tube lettering.
            if (y > SignY1 && y < hy + 4f)
            {
                for (int i = 0; i < 2; i++)
                {
                    float ppx = i == 0 ? SignX0 + 46f : SignX1 - 46f, dp = Mathf.Abs(x - ppx) - 4f;
                    if (dp >= 1f) continue;
                    c = Fill(c, PoleInk, dp, s);
                    if (x < ppx - 1f && x > ppx - 4f) c = Color.Lerp(PoleInk, Warm, 0.30f);
                    ink = 1f;
                }
            }
            if (x > SignX0 - 2f && x < SignX1 + 2f && y > SignY0 - 2f && y < SignY1 + 2f)
            {
                float dSign = SdBox(x, y, SignX0, SignY0, SignX1, SignY1, 12f);
                if (dSign < 1f)
                {
                    float tube = Mathf.Abs(SdBox(x, y, SignX0 + TubeInset, SignY0 + TubeInset, SignX1 - TubeInset, SignY1 - TubeInset, 8f));
                    Vector4[] segs = NeonSegments;
                    for (int i = 0; i < segs.Length; i++) tube = Mathf.Min(tube, SdSeg(x, y, segs[i].x, segs[i].y, segs[i].z, segs[i].w));
                    Color k = Enamel + Neon * (0.14f + 0.55f * Mathf.Exp(-tube / 6f));       // the tubes light the enamel around them
                    k = Color.Lerp(k, Neon, Mathf.Clamp01((TubeHalf - tube) * s + 0.5f));   // the red tube
                    k = Color.Lerp(k, NeonCore, Mathf.Clamp01((1.1f - tube) * s + 0.5f));   // its white-hot 2 px core
                    c = Inked(c, k, dSign, 4f, s, ref ink);
                }
            }
            return c;
        }

        /// <summary>One paint of the picture at s texture pixels per canvas pixel: the smooth air on a coarse grid, then
        /// the inked shapes per texture pixel. Runs on worker threads where the platform has them, else a few rows per
        /// Step on the main thread. Only plain maths runs off the main thread; Upload makes the texture.</summary>
        sealed class PaintJob
        {
            public readonly float Scale;
            readonly int w, h, gw, gh;
            readonly Color32[] px;
            readonly Color[] airLight;
            readonly float[] airMist;
            int airRow, row;            // progress when sliced on the main thread
            Task task;                  // the worker paint, or null when sliced
            volatile bool cancelled;

            public PaintJob(float scale)
            {
                Scale = scale;
                w = Mathf.RoundToInt(Width * scale); h = Mathf.RoundToInt(Height * scale);
                gw = Width / AirStep + 1; gh = Height / AirStep + 1;
                px = new Color32[w * h];
                airLight = new Color[gw * gh];
                airMist = new float[gw * gh];
                _ = NeonSegments; // lays the lettering out here, on the main thread, before any worker reads it
                if (Application.platform != RuntimePlatform.WebGLPlayer && SystemInfo.processorCount > 1)
                    task = Task.Run(() => { Parallel.For(0, gh, AirRow); Parallel.For(0, h, Row); });
            }

            public bool Done { get { return task != null ? task.IsCompleted && !task.IsFaulted : airRow >= gh && row >= h; } }

            public void Cancel() { cancelled = true; }

            /// <summary>Paints for up to budget ms on the main thread (nothing to do when a worker paints).</summary>
            public void Step(float budget)
            {
                if (task != null && !Fallback()) return;
                clock.Restart();
                while ((airRow < gh || row < h) && clock.Elapsed.TotalMilliseconds < budget)
                {
                    if (airRow < gh) AirRow(airRow++);
                    else Row(row++);
                }
            }

            /// <summary>Paints whatever is left now.</summary>
            public void Finish()
            {
                if (task != null)
                {
                    try { task.Wait(); return; }
                    catch (System.AggregateException) { Fallback(); }
                }
                while (airRow < gh) AirRow(airRow++);
                while (row < h) Row(row++);
            }

            /// <summary>If the worker failed, logs it and switches to painting on the main thread from the top.</summary>
            bool Fallback()
            {
                if (!task.IsFaulted) return false;
                Debug.LogException(task.Exception);
                task = null; airRow = row = 0;
                return true;
            }

            public Texture2D Upload(string name)
            {
                Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = name, hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                t.SetPixels32(px);
                t.Apply(false, true); // no CPU copy kept
                return t;
            }

            void AirRow(int j)
            {
                for (int i = 0; i < gw; i++)
                {
                    Air(i * AirStep / (float)Width, j * AirStep / (float)Height, out Color l, out float m);
                    airLight[j * gw + i] = l; airMist[j * gw + i] = m;
                }
            }

            void Row(int y)
            {
                if (cancelled) return;
                float cy = (y + 0.5f) / Scale, v = cy / Height;
                float fy = cy / AirStep;
                int j0 = Mathf.Min(gh - 2, (int)fy);
                float ty = fy - j0;
                int o = (h - 1 - y) * w; // texture rows run bottom-up
                for (int x = 0; x < w; x++)
                {
                    float cx = (x + 0.5f) / Scale, fx = cx / AirStep;
                    int i0 = Mathf.Min(gw - 2, (int)fx), a = j0 * gw + i0, b = a + gw;
                    float tx = fx - i0;
                    Color light = Color.Lerp(Color.Lerp(airLight[a], airLight[a + 1], tx), Color.Lerp(airLight[b], airLight[b + 1], tx), ty);
                    float m0 = airMist[a] + (airMist[a + 1] - airMist[a]) * tx, m1 = airMist[b] + (airMist[b + 1] - airMist[b]) * tx;
                    Color c = Base(cx, cy, Scale, out float ink);
                    px[o + x] = Compose(c, ink, light, m0 + (m1 - m0) * ty, cx / Width, v, x, y);
                }
            }
        }

        static Texture2D PaintMist()
        {
            Texture2D t = new Texture2D(MistW, MistH, TextureFormat.RGBA32, false) { name = "Menu Mist", hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            Color32[] px = new Color32[MistW * MistH];
            for (int y = 0; y < MistH; y++)
                for (int x = 0; x < MistW; x++)
                {
                    float n = TileFbm(x / (float)MistW, y / (float)MistH, 6, 3);
                    float a = Mathf.Clamp01((n - 0.38f) * 2.2f);
                    a *= Mathf.Sin(Mathf.PI * (y + 0.5f) / MistH); // fades out at the top and bottom edges
                    px[y * MistW + x] = new Color(MistCol.r, MistCol.g, MistCol.b, a);
                }
            t.SetPixels32(px);
            t.Apply(false, true);
            return t;
        }

        // ------------------------------------------------------------------ the neon lettering

        const float TubeInset = 13f;    // the border tube's centre line, in from the sign's edge
        const float TubeHalf = 3.3f;    // half the lit width of a tube (the 2 px white-hot core included)
        const float SignPad = 0.06f;    // clear space inside the border tube, as a share of the sign's width and height
        const float Leading = 1.52f;    // line top to line top, in cap heights ("Shop N"'s p descender clears "Drop")
        const float GlyphGap = 0.2f, GlyphSpace = 0.42f; // gaps in cap heights

        static Vector4[] neonSegs;

        /// <summary>The sign's tube lettering as line segments in canvas pixels: "Shop N" over "Drop". Both lines are
        /// centred on their visible strokes, and the block is scaled to fit inside the border tube with SignPad clear
        /// space all round (D15: "Shop N" used to touch the top tube and crowd the frame).</summary>
        static Vector4[] NeonSegments
        {
            get
            {
                if (neonSegs != null) return neonSegs;
                var top = new List<Vector4>();
                var bottom = new List<Vector4>();
                LayoutLine(top, "Shop N", 0f);
                LayoutLine(bottom, "Drop", Leading);
                Bounds(top, out float tx0, out float ty0, out float tx1, out float ty1);
                Bounds(bottom, out float bx0, out float by0, out float bx1, out float by1);
                float bw = Mathf.Max(tx1 - tx0, bx1 - bx0), y0 = Mathf.Min(ty0, by0), y1 = Mathf.Max(ty1, by1);
                // The room for the strokes' centre lines: inside the border tube, less the padding and a tube's half width.
                float inX = TubeInset + 2f * TubeHalf + SignPad * (SignX1 - SignX0), inY = TubeInset + 2f * TubeHalf + SignPad * (SignY1 - SignY0);
                float unit = Mathf.Min((SignX1 - SignX0 - 2f * inX) / bw, (SignY1 - SignY0 - 2f * inY) / (y1 - y0));
                float cx = (SignX0 + SignX1) * 0.5f, cy = (SignY0 + SignY1) * 0.5f, my = (y0 + y1) * 0.5f;
                var segs = new List<Vector4>();
                Place(segs, top, cx - (tx0 + tx1) * 0.5f * unit, cy - my * unit, unit);
                Place(segs, bottom, cx - (bx0 + bx1) * 0.5f * unit, cy - my * unit, unit);
                neonSegs = segs.ToArray();
                return neonSegs;
            }
        }

        /// <summary>Lays a line of glyphs out from x 0 with its cap top at top, in cap heights.</summary>
        static void LayoutLine(List<Vector4> segs, string text, float top)
        {
            float x = 0f;
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == ' ') { x += GlyphSpace; continue; }
                x += Glyph(segs, text[i], x, top) + (i < text.Length - 1 && text[i + 1] != ' ' ? GlyphGap : 0f);
            }
        }

        static void Bounds(List<Vector4> segs, out float x0, out float y0, out float x1, out float y1)
        {
            x0 = y0 = float.MaxValue; x1 = y1 = float.MinValue;
            foreach (Vector4 s in segs)
            {
                x0 = Mathf.Min(x0, Mathf.Min(s.x, s.z)); x1 = Mathf.Max(x1, Mathf.Max(s.x, s.z));
                y0 = Mathf.Min(y0, Mathf.Min(s.y, s.w)); y1 = Mathf.Max(y1, Mathf.Max(s.y, s.w));
            }
        }

        static void Place(List<Vector4> into, List<Vector4> segs, float ox, float oy, float unit)
        {
            foreach (Vector4 s in segs) into.Add(new Vector4(ox + s.x * unit, oy + s.y * unit, ox + s.z * unit, oy + s.w * unit));
        }

        /// <summary>Adds one glyph's tube strokes at (x, top) in cap heights (y down; a descender reaches 1.3) and returns
        /// its advance.</summary>
        static float Glyph(List<Vector4> segs, char ch, float x, float top)
        {
            switch (ch)
            {
                case 'S': Arc(segs, x, top, 0.28f, 0.25f, 0.25f, -25f, -270f); Arc(segs, x, top, 0.28f, 0.75f, 0.25f, -90f, 155f); return 0.56f;
                case 'h': Seg(segs, x, top, 0f, 0f, 0f, 1f); Arc(segs, x, top, 0.21f, 0.62f, 0.21f, 180f, 360f); Seg(segs, x, top, 0.42f, 0.62f, 0.42f, 1f); return 0.42f;
                case 'o': Arc(segs, x, top, 0.27f, 0.70f, 0.28f, 0f, 360f); return 0.55f;
                case 'p': Seg(segs, x, top, 0f, 0.42f, 0f, 1.3f); Arc(segs, x, top, 0.25f, 0.70f, 0.26f, 0f, 360f); return 0.51f;
                case 'N': Seg(segs, x, top, 0f, 1f, 0f, 0f); Seg(segs, x, top, 0f, 0f, 0.58f, 1f); Seg(segs, x, top, 0.58f, 1f, 0.58f, 0f); return 0.58f;
                case 'D': Seg(segs, x, top, 0f, 0f, 0f, 1f); Seg(segs, x, top, 0f, 0f, 0.18f, 0f); Seg(segs, x, top, 0f, 1f, 0.18f, 1f); Arc(segs, x, top, 0.18f, 0.5f, 0.5f, -90f, 90f); return 0.68f;
                case 'r': Seg(segs, x, top, 0f, 0.42f, 0f, 1f); Arc(segs, x, top, 0.25f, 0.68f, 0.25f, 180f, 290f); return 0.36f;
                default: return 0.5f;
            }
        }

        static void Seg(List<Vector4> segs, float x, float top, float ax, float ay, float bx, float by)
        {
            segs.Add(new Vector4(x + ax, top + ay, x + bx, top + by));
        }

        static void Arc(List<Vector4> segs, float x, float top, float cx, float cy, float r, float a0, float a1)
        {
            const int n = 16;
            for (int i = 0; i < n; i++)
            {
                float t0 = (a0 + (a1 - a0) * i / n) * Mathf.Deg2Rad, t1 = (a0 + (a1 - a0) * (i + 1) / n) * Mathf.Deg2Rad;
                Seg(segs, x, top, cx + r * Mathf.Cos(t0), cy + r * Mathf.Sin(t0), cx + r * Mathf.Cos(t1), cy + r * Mathf.Sin(t1));
            }
        }

        // ------------------------------------------------------------------ ink, shapes and noise
        // Distances and widths are in canvas pixels; s is texture pixels per canvas pixel, so the antialiased edge is
        // always one texture pixel wide.

        /// <summary>Fills a shape (signed distance d, negative inside) with 1 px antialiasing.</summary>
        static Color Fill(Color c, Color col, float d, float s) { return Color.Lerp(c, col, Mathf.Clamp01(0.5f - d * s)); }

        /// <summary>Fills a shape and inks its inside edge w wide.</summary>
        static Color Inked(Color c, Color col, float d, float w, float s, ref float ink)
        {
            float a = Mathf.Clamp01(0.5f - d * s);
            c = Color.Lerp(c, col, a);
            float k = a * Mathf.Clamp01((d + w) * s + 0.5f);
            if (k > ink) ink = k;
            return Color.Lerp(c, Ink, k);
        }

        /// <summary>A line w wide where d is the distance to its centre; ink-coloured lines count as ink.</summary>
        static Color Line(Color c, Color col, float d, float w, float s, ref float ink)
        {
            float k = Mathf.Clamp01((w * 0.5f - d) * s + 0.5f);
            if (col == Ink && k > ink) ink = k;
            return Color.Lerp(c, col, k);
        }

        /// <summary>Diagonal hatching at the given pitch in px (a third of each period is line).</summary>
        static bool Hatch(float x, float y, float pitch) { return Mathf.Repeat(x + y, pitch) < pitch * 0.34f; }

        static float SdBox(float x, float y, float x0, float y0, float x1, float y1, float r)
        {
            float qx = Mathf.Abs(x - (x0 + x1) * 0.5f) - (x1 - x0) * 0.5f + r, qy = Mathf.Abs(y - (y0 + y1) * 0.5f) - (y1 - y0) * 0.5f + r;
            float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
            return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
        }

        static float SdSeg(float x, float y, float ax, float ay, float bx, float by)
        {
            float px = x - ax, py = y - ay, dx = bx - ax, dy = by - ay;
            float t = Mathf.Clamp01((px * dx + py * dy) / (dx * dx + dy * dy));
            px -= dx * t; py -= dy * t;
            return Mathf.Sqrt(px * px + py * py);
        }

        static float SdEllipse(float x, float y, float cx, float cy, float rx, float ry)
        {
            float dx = (x - cx) / rx, dy = (y - cy) / ry;
            return (Mathf.Sqrt(dx * dx + dy * dy) - 1f) * Mathf.Min(rx, ry);
        }

        static float Blob(float u, float v, float cu, float cv, float ru, float rv)
        {
            float du = (u - cu) / ru, dv = (v - cv) / rv;
            return Mathf.Exp(-(du * du + dv * dv));
        }

        /// <summary>A soft downward cone of light from (cu, top) widening to half-width w at the bottom.</summary>
        static float Cone(float u, float v, float cu, float top, float bottom, float w)
        {
            float k = Mathf.Clamp01((v - top) / (bottom - top));
            float half = Mathf.Lerp(0.004f, w, k);
            float d = Mathf.Abs(u - cu) / half;
            return Mathf.Clamp01(1f - d * d) * (1f - 0.5f * k);
        }

        static float Hash(int x, int y)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263;
                h = (h ^ (h >> 13)) * 1274126177;
                return ((h ^ (h >> 16)) & 0x7fffffff) / (float)0x7fffffff;
            }
        }

        static float Noise(float x, float y) { return Lattice(x, y, 0, 0); }

        /// <summary>Value noise; when wx/wy are above 0 the lattice wraps, so the noise tiles.</summary>
        static float Lattice(float x, float y, int wx, int wy)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            int x1 = x0 + 1, y1 = y0 + 1;
            if (wx > 0) { x0 = ((x0 % wx) + wx) % wx; x1 = ((x1 % wx) + wx) % wx; }
            if (wy > 0) { y0 = ((y0 % wy) + wy) % wy; y1 = ((y1 % wy) + wy) % wy; }
            float a = Mathf.Lerp(Hash(x0, y0), Hash(x1, y0), fx);
            float b = Mathf.Lerp(Hash(x0, y1), Hash(x1, y1), fx);
            return Mathf.Lerp(a, b, fy);
        }

        static float Fbm(float x, float y)
        {
            float s = 0f, amp = 0.5f;
            for (int o = 0; o < 4; o++) { s += amp * Noise(x, y); x *= 2.03f; y *= 2.03f; amp *= 0.5f; }
            return s / 0.9375f;
        }

        /// <summary>Tileable fractal noise over the unit square (cellsX x cellsY base cells).</summary>
        static float TileFbm(float u, float v, int cellsX, int cellsY)
        {
            float s = 0f, amp = 0.5f;
            for (int o = 0; o < 4; o++)
            {
                int f = 1 << o;
                s += amp * Lattice(u * cellsX * f, v * cellsY * f, cellsX * f, cellsY * f);
                amp *= 0.5f;
            }
            return s / 0.9375f;
        }
    }
}
