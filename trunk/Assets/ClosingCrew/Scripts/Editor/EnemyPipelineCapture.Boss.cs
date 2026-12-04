using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ClosingCrew.EditorTools
{
    /// <summary>
    /// Review captures of the boss size class (LEV-61):
    ///   BossLineup.png             the five bosses facing the camera in their idle pose, beside a crew member for scale
    ///   Boss_&lt;Kind&gt;_States.png      per boss, facing the camera (top row) and in profile (bottom row): the Attack clip's
    ///                              hit frame (EnemyStats.hitDelay), HeavyCharge (the wind-up loop), HeavyAttack (the
    ///                              landing, its shockwave / breath out) and Stunned, each column labelled under the sheet
    ///   Boss_GameplayZoom_Ortho12.png  each boss at the game camera (orthographic size 12, 1920 x 1080 per panel) on the
    ///                              outdoor ground colour, charging its heavy attack (60 %) at two crew members, with its
    ///                              BossTelegraph danger zone on the ground (LEV-71 D11)
    /// Every frame is posed as the game poses it (EnemyRig.DampLean, DampChain, DampLimbSwing, the breath laid along the
    /// facing).
    /// </summary>
    public static partial class EnemyPipelineCapture
    {
        public static GameObject LoadBoss(BossKind k) { return AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPipelineBuilder.BossPrefabPath(k)); }

        /// <summary>Half the width each boss needs in a lineup (tentacles, crater, tail), in BossKind order.</summary>
        static readonly float[] BossHalfWidth = { 2.9f, 2.3f, 1.4f, 1.6f, 1.8f };

        /// <summary>Clip frame of a boss state, as the game shows it.</summary>
        static float BossFrame(BossKind k, string state, AnimationClip clip)
        {
            switch (state)
            {
                case "Attack": return EnemyStats.ForBoss(k).hitDelay;   // the hit frame
                case "HeavyCharge": return clip.length * 0.25f;          // the wind-up at a tremble peak
                case "HeavyAttack": return 0.25f;                        // just after the landing: the shockwave / breath out
                case "Stunned": return clip.length * 0.5f;
                default: return 0f;
            }
        }

        static AnimationClip BossClip(BossKind k, string state)
        {
            return AssetDatabase.LoadAssetAtPath<AnimationClip>(EnemyPipelineBuilder.AnimDir + "/" + EnemyPipelineBuilder.BossClipName(k, state) + ".anim");
        }

        /// <summary>The EnemyController state a boss's body is in while the game shows a boss clip (LEV-71 D15). A boss body
        /// is a puppet (EnemyController.ControlMode.Puppet): PuppetAttack sets the attack lock (Attack) and the brain's
        /// mover walks it (Walk); while it charges, lands the heavy attack and is stunned, Enemy.Boss stops the mover and
        /// no attack lock is running, so EnemyController.UpdateState reports Idle. The damping (LeanFor, ChainSwingFor,
        /// LimbSwingFor) is therefore the Idle damping in those states, exactly as in game.</summary>
        public static EnemyController.EnemyState BossGameState(string state)
        {
            switch (state)
            {
                case "Attack": return EnemyController.EnemyState.Attack;
                case "Walk": return EnemyController.EnemyState.Walk;
                case "Death":
                case "Dead": return EnemyController.EnemyState.Dead;
                default: return EnemyController.EnemyState.Idle; // Idle, HeavyCharge, HeavyAttack, Stunned
            }
        }

        /// <summary>Poses a placed boss at a clip frame for direction d, damped as EnemyController does in game.</summary>
        static void PoseBoss(GameObject go, BossKind k, string state, CharacterDirection d)
        {
            EnemyRig rig = go.GetComponentInChildren<EnemyRig>();
            SetDirection(rig, d);
            AnimationClip clip = BossClip(k, state);
            clip.SampleAnimation(rig.gameObject, BossFrame(k, state, clip));
            EnemyController.EnemyState st = BossGameState(state);
            rig.DampLimbSwing(EnemyController.LimbSwingFor(rig.look.type, st, d));
            rig.DampLean(EnemyController.LeanFor(rig.look.type, EnemySize.Boss, st, d));
            rig.DampChain(EnemyController.ChainSwingFor(rig.look.type, st, d));
            rig.AimBreath(); // as EnemyController.LateUpdate (LEV-71 D4)
        }

        /// <summary>The five bosses facing the camera, idle, with a crew member at the left for scale.</summary>
        static void BossLineup()
        {
            const float ppu = 100f;
            const int w = 2600, h = 900;
            Camera cam = MakeCamera(h / 2f / ppu, new Color(0.11f, 0.09f, 0.07f));
            List<GameObject> made = new List<GameObject>();
            float ground = -h / 2f / ppu + 0.7f, x = -w / 2f / ppu + 1f;
            GameObject crew = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterPipelineBuilder.PrefabDir + "/Character1.prefab");
            if (crew != null)
            {
                GameObject c = (GameObject)PrefabUtility.InstantiatePrefab(crew);
                c.transform.position = cam.transform.right * x + cam.transform.up * ground;
                c.GetComponentInChildren<CharacterBillboard>().Apply(cam);
                made.Add(c);
            }
            x += 0.9f;
            foreach (BossKind k in (BossKind[])System.Enum.GetValues(typeof(BossKind)))
            {
                x += BossHalfWidth[(int)k];
                GameObject go = Place(LoadBoss(k), cam, x, ground);
                PoseBoss(go, k, "Idle", CharacterDirection.Down);
                made.Add(go);
                x += BossHalfWidth[(int)k] + 0.4f;
            }
            Save(cam, w, h, "BossLineup.png");
            foreach (GameObject g in made) Object.DestroyImmediate(g);
            Object.DestroyImmediate(cam.gameObject);
        }

        public static readonly string[] BossStateFrames = { "Attack", "HeavyCharge", "HeavyAttack", "Stunned" };

        /// <summary>The label under each column of a Boss_&lt;Kind&gt;_States.png sheet (BossStateFrames order).</summary>
        public static readonly string[] BossStateLabels = { "Attack (hit frame)", "HeavyCharge", "HeavyAttack (landing)", "Stunned" };

        /// <summary>Cell width per boss (its heavy attack's reach: the 11-unit tentacle storm ring, the 10-unit breath).</summary>
        static readonly float[] BossCellWidth = { 13f, 9f, 8f, 12f, 16f };

        /// <summary>Cell height per boss, and how far its feet stand above the cell's bottom edge (LEV-71 D15). The Titan
        /// Lizard's breath is a 10-unit spray fan (about +/-25 degrees) from a mouth ~5 units up: in profile its lower edge
        /// reaches below the feet and its upper edge ~10 units above them, and facing the camera it runs ~1.5 units below
        /// the feet, so its cells are taller with the feet 4 units up (it was clipped by the bottom of the image).</summary>
        public static readonly float[] BossCellHeight = { 9.5f, 9.5f, 9.5f, 9.5f, 13f };
        public static readonly float[] BossFootLift = { 2.2f, 2.2f, 2.2f, 2.2f, 4f };

        /// <summary>Height of the label strip under a state sheet (world units).</summary>
        const float BossLabelStrip = 0.9f;

        /// <summary>One boss: 4 states (Attack hit frame, HeavyCharge, HeavyAttack, Stunned) facing the camera, then in
        /// profile, with the state names under the columns.</summary>
        static void BossStates(BossKind k)
        {
            const float ppu = 60f;
            float cellW = BossCellWidth[(int)k], cellH = BossCellHeight[(int)k], lift = BossFootLift[(int)k];
            int cols = BossStateFrames.Length, rows = 2;
            int w = Mathf.RoundToInt(cols * cellW * ppu), h = Mathf.RoundToInt((rows * cellH + BossLabelStrip) * ppu);
            Camera cam = MakeCamera(h / 2f / ppu, new Color(0.11f, 0.09f, 0.07f));
            List<GameObject> made = new List<GameObject>();
            for (int r = 0; r < rows; r++)
            {
                CharacterDirection d = r == 0 ? CharacterDirection.Down : CharacterDirection.Right;
                for (int c = 0; c < cols; c++)
                {
                    // the lizard's profile breath reaches 10 units ahead: it stands at the back of its cell
                    float x = (c - (cols - 1) / 2f) * cellW + (k == BossKind.Lizard && r == 1 ? -cellW * 0.32f : 0f);
                    float y = h / 2f / ppu - (r + 1) * cellH + lift;
                    GameObject go = Place(LoadBoss(k), cam, x, y);
                    go.transform.Find("Shadow").gameObject.SetActive(false);
                    PoseBoss(go, k, BossStateFrames[c], d);
                    made.Add(go);
                }
            }
            for (int c = 0; c < cols; c++)
                made.Add(CaptureLabel(cam, BossStateLabels[c], (c - (cols - 1) / 2f) * cellW, -h / 2f / ppu + BossLabelStrip * 0.5f, 0.5f));
            WarmFonts(cam);
            Save(cam, w, h, "Boss_" + k + "_States.png");
            foreach (GameObject g in made) Object.DestroyImmediate(g);
            Object.DestroyImmediate(cam.gameObject);
        }

        /// <summary>A camera-facing text label centred (x, y) world units right of / above the centre of the camera's view,
        /// 5 units in front of the plane the camera is aimed at (TextMesh with the built-in font, as ItemReviewDirector's
        /// plates).</summary>
        static GameObject CaptureLabel(Camera cam, string text, float x, float y, float lineHeight)
        {
            GameObject go = new GameObject("Label - " + text);
            go.transform.position = cam.transform.position + cam.transform.forward * 35f + cam.transform.right * x + cam.transform.up * y;
            go.transform.rotation = cam.transform.rotation;
            TextMesh tm = go.AddComponent<TextMesh>();
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            tm.font = font;
            tm.fontSize = 64;
            tm.characterSize = lineHeight * 10f / 64f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = new Color(0.86f, 0.8f, 0.68f);
            tm.text = text;
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (font != null) mr.sharedMaterial = font.material;
            mr.sortingOrder = 100;
            return go;
        }

        /// <summary>Dynamic fonts fill their glyph atlas on the first render: render once off-screen before the capture.</summary>
        static void WarmFonts(Camera cam)
        {
            RenderTexture rt = new RenderTexture(64, 64, 24);
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
        }

        public const string BossGameplayZoomFile = "Boss_GameplayZoom_Ortho12.png";

        /// <summary>Charge progress shown on the telegraph in the gameplay-zoom capture.</summary>
        public const float BossGameplayZoomCharge = 0.6f;

        /// <summary>LEV-71 D11: each boss at the game camera (orthographic size 12, one 1920 x 1080 panel per boss, panels
        /// in BossKind order, 3 x 2) on the outdoor ground colour of GameplayZoom_Ortho12.png: charging its heavy attack at
        /// 60 % toward two crew members, its real BossTelegraph (Enemy.Boss.cs: the dark-red zone and the bright fill grown to
        /// 60 %) on the ground where the game puts it (around itself, on the target, or a cone along its facing). A
        /// directional light stands in for the night lighting so the lit telegraph keeps its colours; there is no lot
        /// geometry, store or night grade.</summary>
        static void BossGameplayZoom()
        {
            const int pw = 1920, ph = 1080, gridCols = 3, gridRows = 2;
            Camera cam = MakeCamera(12f, new Color(0.12f, 0.13f, 0.12f));
            List<GameObject> made = new List<GameObject>();
            GameObject lightGo = new GameObject("Capture Light");
            Light light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1f;
            lightGo.transform.rotation = Quaternion.Euler(55f, -30f, 0f);
            made.Add(lightGo);
            GameObject holder = new GameObject("Boss Telegraphs");
            made.Add(holder);
            Vector3 right = Flat(cam.transform.right), toward = -Flat(cam.transform.forward); // screen right / down on the ground
            Vector3 aim = (right + toward * 1.2f).normalized;                                  // reads screen down-right
            GameObject crewA = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterPipelineBuilder.PrefabDir + "/Character1.prefab");
            GameObject crewB = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterPipelineBuilder.PrefabDir + "/Character2.prefab");
            if (crewB == null) crewB = crewA;

            Texture2D sheet = new Texture2D(pw * gridCols, ph * gridRows, TextureFormat.RGB24, false);
            Color32[] bg = new Color32[sheet.width * sheet.height];
            Color32 bgc = cam.backgroundColor;
            for (int i = 0; i < bg.Length; i++) bg[i] = bgc;
            sheet.SetPixels32(bg);

            BossKind[] kinds = (BossKind[])System.Enum.GetValues(typeof(BossKind));
            for (int i = 0; i < kinds.Length; i++)
            {
                BossKind k = kinds[i];
                BossDef b = GameConfig.Boss(k).boss;
                Vector3 at = new Vector3(i * 80f, 0f, 0f);  // far apart: one boss per panel
                Vector3 a = at + aim * Mathf.Min(3.4f, b.heavyRadius * 0.7f);
                Vector3 c = at + toward * 2.8f - right * 2.6f;
                Vector3 point = b.heavyShape == BossHeavyShape.AtTarget ? a : at;
                Vector3 focus = b.heavyShape == BossHeavyShape.Cone ? at + aim * b.heavyRadius * 0.45f : (at + point) * 0.5f;
                cam.transform.position = focus - cam.transform.forward * 40f;

                GameObject boss = PlaceOnGround(LoadBoss(k), cam, at);
                PoseBoss(boss, k, "HeavyCharge", ScreenDirection(cam, a - at));
                made.Add(boss);
                if (crewA != null) made.Add(PlaceCrew(crewA, cam, a, at));
                if (crewB != null) made.Add(PlaceCrew(crewB, cam, c, at));
                BossTelegraph t = BossTelegraph.Create(holder.transform, b);
                t.Show(true, point, aim, BossGameplayZoomCharge);
                made.Add(CaptureLabel(cam, b.title + " - " + b.heavyName + ", charge " + Mathf.RoundToInt(BossGameplayZoomCharge * 100f) + " %", 0f, 11f, 0.6f));
                WarmFonts(cam);

                RenderTexture rt = new RenderTexture(pw, ph, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                sheet.ReadPixels(new Rect(0, 0, pw, ph), (i % gridCols) * pw, (gridRows - 1 - i / gridCols) * ph);
                RenderTexture.active = null;
                cam.targetTexture = null;
                Object.DestroyImmediate(rt);
            }
            sheet.Apply();
            File.WriteAllBytes(Path.Combine(OutDir, BossGameplayZoomFile), sheet.EncodeToPNG());
            Object.DestroyImmediate(sheet);
            foreach (GameObject g in made) if (g != null) Object.DestroyImmediate(g);
            Object.DestroyImmediate(cam.gameObject);
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v.normalized; }

        /// <summary>The 8-way direction a ground vector reads as on screen (as the game picks a body's facing).</summary>
        static CharacterDirection ScreenDirection(Camera cam, Vector3 ground)
        {
            return CharacterLook.DirectionFromScreen(new Vector2(Vector3.Dot(ground, cam.transform.right), Vector3.Dot(ground, cam.transform.up)));
        }

        /// <summary>A boss prefab standing on the ground at a world point (Place() puts bodies in the picture plane).</summary>
        static GameObject PlaceOnGround(GameObject prefab, Camera cam, Vector3 at)
        {
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.transform.position = at;
            EnemyRig rig = go.GetComponentInChildren<EnemyRig>();
            rig.GetComponent<CharacterBillboard>().Apply(cam);
            rig.GetComponent<Animator>().enabled = false;
            rig.ApplyLook(rig.look);
            return go;
        }

        /// <summary>A crew member standing on the ground at a world point, facing the boss.</summary>
        static GameObject PlaceCrew(GameObject prefab, Camera cam, Vector3 at, Vector3 boss)
        {
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.transform.position = at;
            go.GetComponentInChildren<CharacterBillboard>().Apply(cam);
            CharacterRig rig = go.GetComponentInChildren<CharacterRig>();
            if (rig != null)
            {
                CharacterDirection d = ScreenDirection(cam, boss - at);
                rig.Facing = d == CharacterDirection.Left || d == CharacterDirection.UpLeft || d == CharacterDirection.DownLeft ? -1 : 1;
                rig.Direction = d;
            }
            return go;
        }
    }
}
