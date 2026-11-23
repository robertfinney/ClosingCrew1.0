using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// The main menu's backdrop (Style Guide improvement 9, Studio Director approved): a dim, misty silhouette of the
    /// store at night. The store front glows warm (the safe zone), the red neon pylon and the sodium lamps glow through
    /// a cold ground mist, and two tileable mist layers drift slowly across it. Painted once into textures in code
    /// (no asset), then drawn behind the menu each repaint with no allocations.
    /// </summary>
    public static class MenuBackdrop
    {
        public const int Width = 768, Height = 432;
        const int MistW = 256, MistH = 128;

        static Texture2D scene, mist;

        // Colours from the night look: cold blue-grey mist, warm 2700 K interior, sodium lamps, red neon.
        static readonly Color SkyTop = new Color(0.020f, 0.020f, 0.035f);
        static readonly Color SkyLow = new Color(0.075f, 0.080f, 0.100f);
        static readonly Color Ground = new Color(0.035f, 0.033f, 0.040f);
        static readonly Color Building = new Color(0.016f, 0.015f, 0.020f);
        static readonly Color Warm = new Color(1.00f, 0.66f, 0.34f);
        static readonly Color Sodium = new Color(1.00f, 0.62f, 0.30f);
        static readonly Color Neon = new Color(1.00f, 0.14f, 0.10f);
        static readonly Color MistCol = new Color(0.55f, 0.60f, 0.64f);
        static readonly float[] Lamps = { 0.05f, 0.27f, 0.73f, 0.95f };

        /// <summary>The painted store scene (built on first use).</summary>
        public static Texture2D Scene { get { if (scene == null) Build(); return scene; } }

        /// <summary>The tileable drifting mist layer (built on first use).</summary>
        public static Texture2D Mist { get { if (mist == null) Build(); return mist; } }

        /// <summary>Draws the backdrop over the whole virtual screen (w x h), then a darkening veil for the buttons.</summary>
        public static void Draw(float w, float h)
        {
            if (Event.current.type != EventType.Repaint) return;
            Rect full = new Rect(0f, 0f, w, h);
            GUI.DrawTexture(full, Scene, ScaleMode.ScaleAndCrop);
            Color old = GUI.color;
            float t = Time.unscaledTime;
            // Two mist layers drifting at different speeds and scales (Repeat-wrapped UVs, no allocation).
            GUI.color = new Color(1f, 1f, 1f, 0.30f);
            GUI.DrawTextureWithTexCoords(new Rect(0f, h * 0.38f, w, h * 0.62f), Mist, new Rect(t * 0.006f, 0f, 1.6f, 1f));
            GUI.color = new Color(1f, 1f, 1f, 0.22f);
            GUI.DrawTextureWithTexCoords(new Rect(0f, h * 0.52f, w, h * 0.48f), Mist, new Rect(-t * 0.011f + 0.37f, 0.5f, 2.3f, 1f));
            // A veil down the centre keeps the buttons and title readable; the sides stay visible.
            GUI.color = new Color(0f, 0f, 0f, 0.42f);
            GUI.DrawTexture(new Rect(w * 0.30f, 0f, w * 0.40f, h), UiSkin.Soft, ScaleMode.StretchToFill);
            GUI.color = old;
        }

        static void Build()
        {
            scene = Paint();
            mist = PaintMist();
        }

        // ------------------------------------------------------------------ painting

        /// <summary>Pixel colour at (u, v): u left to right, v top to bottom, both 0-1.</summary>
        public static Color Sample(float u, float v)
        {
            const float horizon = 0.64f;
            Color c = v < horizon ? Color.Lerp(SkyTop, SkyLow, Mathf.Pow(v / horizon, 1.6f)) : Ground;

            // The store: a wide, low block across the middle, with a stepped parapet.
            float roof = 0.44f + (u > 0.30f && u < 0.70f ? -0.03f : 0f);
            bool inStore = u > 0.12f && u < 0.88f && v > roof && v < horizon;
            if (inStore)
            {
                c = Building;
                // The lit store front: a band of warm windows and the doors, the safe zone.
                if (v > horizon - 0.075f && v < horizon - 0.012f)
                {
                    float pane = u * 26f;
                    float mullion = Mathf.Repeat(pane, 1f);
                    float lit = Hash(Mathf.FloorToInt(pane), 7); // some panes lit brighter, some dim (shelves behind)
                    bool glass = mullion > 0.16f && v > horizon - 0.068f && (u < 0.46f || u > 0.54f || v > horizon - 0.058f);
                    if (glass) c = Color.Lerp(Building, Warm, 0.16f + 0.30f * lit + 0.08f * Noise(u * 60f, v * 40f));
                }
            }

            // The neon pylon on the right: a pole and a sign box glowing red.
            if (Mathf.Abs(u - 0.83f) < 0.004f && v > 0.30f && v < horizon) c = Building;
            // A dark sign box edged with a thin neon tube, and one glowing tube across it (not a flat red block).
            bool signBox = u > 0.775f && u < 0.885f && v > 0.255f && v < 0.315f;
            if (signBox)
            {
                c = Color.Lerp(Building, Neon, 0.08f);
                bool edge = u < 0.779f || u > 0.881f || v < 0.260f || v > 0.310f;
                if (edge) c = Color.Lerp(Neon, Color.white, 0.15f) * 0.85f;
            }
            if (u > 0.79f && u < 0.87f && Mathf.Abs(v - 0.285f) < 0.005f) c = Color.Lerp(Neon, Color.white, 0.4f);

            // Parked cars: low rounded shapes in the lot.
            for (int i = 0; i < 5; i++)
            {
                float cx = 0.06f + i * 0.215f + (i % 2) * 0.03f;
                float du = (u - cx) / 0.055f, dv = (v - 0.745f) / 0.030f;
                if (du * du + dv * dv * (dv < 0f ? 1.8f : 0.6f) < 1f && v < 0.77f) c = Color.Lerp(Ground, Building, 0.8f);
            }

            // Street lamps: poles, heads and sodium cones down to light pools on the ground.
            float[] lamps = Lamps;
            for (int i = 0; i < lamps.Length; i++)
            {
                float lu = lamps[i];
                if (Mathf.Abs(u - lu) < 0.0025f && v > 0.36f && v < 0.80f) c = Building;
                if (Mathf.Abs(u - lu) < 0.012f && Mathf.Abs(v - 0.36f) < 0.005f) c = Color.Lerp(Sodium, Color.white, 0.5f);
            }

            // Light: glows and pools added on top, so the mist reads as lit air.
            Color light = Color.black;
            for (int i = 0; i < lamps.Length; i++)
            {
                float lu = lamps[i];
                light += Sodium * (0.50f * Blob(u, v, lu, 0.36f, 0.035f, 0.035f));                     // lamp head halo
                if (v > 0.36f) light += Sodium * (0.22f * Cone(u, v, lu, 0.36f, 0.80f, 0.11f));        // cone through the mist
                light += Sodium * (0.30f * Blob(u, v, lu, 0.80f, 0.12f, 0.035f));                      // pool on the ground
            }
            light += Neon * (0.55f * Blob(u, v, 0.83f, 0.285f, 0.09f, 0.06f));                         // neon halo
            light += Neon * (0.16f * Blob(u, v, 0.83f, 0.72f, 0.14f, 0.05f));                          // its red wash on the asphalt
            light += Warm * (0.16f * Blob(u, v, 0.50f, horizon - 0.02f, 0.40f, 0.05f));                // store front spill
            light += Warm * (0.18f * Blob(u, v, 0.50f, horizon + 0.06f, 0.36f, 0.05f));                // on the lot in front

            // Ground mist: fractal noise, thick near the ground, thin up high, lit by the light above.
            float n = Fbm(u * 7f, v * 3.5f);
            float band = Mathf.Clamp01(1f - Mathf.Abs(v - 0.66f) / 0.22f);
            float m = Mathf.Clamp01(band * (0.35f + 0.65f * n)) * 0.85f;
            Color litMist = MistCol * 0.16f + light;
            c = Color.Lerp(c, litMist, m);
            c += light * (1f - m) * 0.55f;

            // Vignette.
            float dx = (u - 0.5f) / 0.75f, dy = (v - 0.5f) / 0.62f;
            c *= Mathf.Lerp(1f, 0.35f, Mathf.Clamp01(dx * dx + dy * dy));
            c.a = 1f;
            return c;
        }

        static Texture2D Paint()
        {
            Texture2D t = new Texture2D(Width, Height, TextureFormat.RGBA32, false) { name = "Menu Backdrop", hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            Color32[] px = new Color32[Width * Height];
            for (int y = 0; y < Height; y++)
            {
                float v = 1f - (y + 0.5f) / Height; // texture rows run bottom-up
                for (int x = 0; x < Width; x++) px[y * Width + x] = Sample((x + 0.5f) / Width, v);
            }
            t.SetPixels32(px);
            t.Apply(false, true);
            return t;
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

        // ------------------------------------------------------------------ shapes and noise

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
