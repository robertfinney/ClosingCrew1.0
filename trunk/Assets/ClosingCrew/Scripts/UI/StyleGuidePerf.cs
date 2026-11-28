using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// Style Guide pipeline frame-rate check (Evaluator and Revisor agents, PDF item 9: "perform efficiently and don't
    /// heavily impact the frame rate"). A player build launched with <c>-ccStylePerf &lt;file.md&gt;</c> plays a work
    /// day with vsync off and measures the average fps, the 1 % low (the 99th-percentile frame time) and the worst frame
    /// over fixed windows: day, night, night with the mist, the same with post-processing off, a heavy night's loot
    /// (LEV-39: the same drops with their Animators and ItemVisual on, then off) and the mist with many enemies. It
    /// writes a Markdown table, then quits.
    /// Each scenario is repeatable (N3): Random is seeded before it, the director's random and escalation events are
    /// suppressed, and only the events the scenario names are triggered.
    /// </summary>
    public class StyleGuidePerf : MonoBehaviour
    {
        string file;
        readonly List<float> frames = new List<float>(4096);
        readonly StringBuilder md = new StringBuilder();
        const int Seed = 20261123;

        /// <summary>Seeds Random for scenario n, so the same scenario spawns the same things on every run.</summary>
        static void SeedScenario(int n) { Random.InitState(Seed + n * 7919); }

        public static void StartIfRequested()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-ccStylePerf" && !Net.IsNetworked && FindAnyObjectByType<StyleGuidePerf>() == null)
                {
                    GameObject go = new GameObject("Style Guide Perf");
                    DontDestroyOnLoad(go);
                    go.AddComponent<StyleGuidePerf>().file = args[i + 1];
                }
        }

        IEnumerator Start()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            yield return new WaitForSecondsRealtime(3f);
            GameManager gm = GameManager.Instance;
            if (gm == null) { Application.Quit(); yield break; }
            md.AppendLine("| Scenario | Avg fps | 1 % low fps | Avg frame ms | Worst frame ms | Frames |");
            md.AppendLine("|---|---|---|---|---|---|");

            SeedScenario(0); // also picks the same map and store layout every run
            gm.GoToHuddle();
            if (gm.Director != null) gm.Director.suppressRandomEvents = true; // no random night or escalation events
            yield return new WaitForSecondsRealtime(2f);
            SeedScenario(1);
            gm.StartWorkDay();
            yield return new WaitForSeconds(4f);
            yield return Measure("Day, store interior (post-processing on)", 8f);

            SeedScenario(2);
            gm.SetDayElapsedForReview(GameConfig.DaytimeLength + 0.5f);
            yield return new WaitForSeconds(2f);
            yield return Measure("Night, store interior", 8f);

            SeedScenario(3);
            if (gm.Director != null && !gm.Director.active.Contains(NightEvent.Mist)) gm.Director.Trigger(NightEvent.Mist);
            yield return new WaitForSeconds(4f);
            yield return Measure("Night + mist (5 lit sheets, reveal)", 8f);

            SeedScenario(4);
            bool post = PostFx.Enabled;
            PostFx.Enabled = false;
            yield return new WaitForSeconds(1f);
            yield return Measure("Night + mist, post-processing OFF (baseline)", 8f);
            PostFx.Enabled = post;
            yield return new WaitForSeconds(1f);

            // Loot A/B (LEV-39): every drop is its item's prefab with an Animator and an ItemVisual Update. The same
            // drops are measured as shipped, then with both switched off; the difference is their per-frame cost.
            SeedScenario(6);
            Vector3 lootAt = gm.Crew.Count > 0 && gm.Crew[0] != null ? gm.Crew[0].transform.position : Vector3.zero;
            SpawnTimer lootSpawns = new SpawnTimer();
            List<LootDrop> loot = new List<LootDrop>(HeavyNightLoot);
            for (int i = 0; i < HeavyNightLoot; i++)
            {
                lootSpawns.Begin();
                loot.Add(SpawnFieldLoot(gm.WorldRoot, lootAt, i));
                lootSpawns.End();
            }
            yield return new WaitForSeconds(1f);
            yield return Measure("Night + mist + " + HeavyNightLoot + " loot drops (Animator + ItemVisual each)", 8f);
            float animatedMs = lastAvgMs;
            SetLootAnimation(loot, false);
            yield return new WaitForSeconds(1f);
            yield return Measure("Night + mist + " + HeavyNightLoot + " loot drops, Animators and ItemVisual off (baseline)", 8f);
            float delta = animatedMs - lastAvgMs;
            notes.Add("Loot A/B: " + HeavyNightLoot + " drops' Animators and ItemVisual cost " + delta.ToString("0.000") + " ms a frame (" +
                      (delta * 1000f / HeavyNightLoot).ToString("0.0") + " us a drop)");
            foreach (LootDrop l in loot) if (l != null) Destroy(l.gameObject); // the stress row below runs without them
            yield return new WaitForSeconds(1f);

            SeedScenario(5);
            Vector3 c0 = gm.Crew.Count > 0 && gm.Crew[0] != null ? gm.Crew[0].transform.position : Vector3.zero;
            // The crew can't die here: 30 zombies and 6 fires would otherwise end the day mid-measurement, and the Game
            // Over screen and the world restart that follows would be measured as a "stress" frame.
            foreach (CrewMember c in gm.Crew) if (c != null && c.health != null) c.health.invulnerable = true;
            // Per-spawn cost (D11, improvement 12): each Enemy.Spawn and FirePatch.Ignite timed on its own.
            SpawnTimer enemies = new SpawnTimer(), fires = new SpawnTimer();
            for (int i = 0; i < 30; i++)
            {
                enemies.Begin();
                Enemy.Spawn(gm.WorldRoot, c0 + Quaternion.Euler(0f, i * 12f, 0f) * Vector3.forward * (8f + i % 5), GameConfig.Zombie, false);
                enemies.End();
            }
            for (int i = 0; i < 6; i++)
            {
                fires.Begin();
                FirePatch.Ignite(gm.WorldRoot, c0 + Quaternion.Euler(0f, i * 60f, 0f) * Vector3.forward * 5f, null, false);
                fires.End();
            }
            yield return new WaitForSeconds(1f);
            yield return Measure("Night + mist + 30 enemies + 6 fires (stress)", 8f);
            md.AppendLine();
            md.AppendLine("| Per-spawn cost | Spawns | Avg ms | Max ms | First ms |");
            md.AppendLine("|---|---|---|---|---|");
            md.AppendLine(enemies.Row("Enemy.Spawn (zombie, pre-warmed bodies: " + Enemy.PrewarmPerPrefab + " per prefab)"));
            md.AppendLine(fires.Row("FirePatch.Ignite"));
            md.AppendLine(lootSpawns.Row("LootDrop.Spawn (instantiates the item's prefab, no pool)"));

            md.AppendLine();
            md.AppendLine("Resolution " + Screen.width + "x" + Screen.height + ", vsync off, " + SystemInfo.graphicsDeviceName + ", " + SystemInfo.processorType + ".");
            md.AppendLine();
            foreach (string n in notes) md.AppendLine("- " + n);
            FrameStallProbe.End();
            md.AppendLine();
            md.AppendLine("Frames slower than " + (FrameStallProbe.StallSeconds * 1000f).ToString("0") + " ms from the first window on: " + FrameStallProbe.StallCount);
            foreach (string r in FrameStallProbe.Records) md.AppendLine("- " + r);
            try
            {
                string dir = Path.GetDirectoryName(file);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(file, md.ToString());
            }
            catch (System.Exception e) { Debug.LogWarning("[ClosingCrew] Perf report not written: " + e.Message); }
            Application.Quit();
        }

        /// <summary>Stopwatch timing of single spawn calls: average, worst and first, in milliseconds.</summary>
        sealed class SpawnTimer
        {
            readonly System.Diagnostics.Stopwatch watch = new System.Diagnostics.Stopwatch();
            int count;
            double total, max, first;

            public void Begin() { watch.Restart(); }

            public void End()
            {
                watch.Stop();
                double ms = watch.Elapsed.TotalMilliseconds;
                if (count == 0) first = ms;
                count++;
                total += ms;
                if (ms > max) max = ms;
            }

            public string Row(string label)
            {
                double avg = count > 0 ? total / count : 0.0;
                return "| " + label + " | " + count + " | " + avg.ToString("0.00") + " | " + max.ToString("0.00") + " | " + first.ToString("0.00") + " |";
            }
        }

        readonly List<string> notes = new List<string>();

        /// <summary>Loot on the lot at once in the loot rows: about twice a hard night's peak (drops last 60 s).</summary>
        public const int HeavyNightLoot = 60;
        /// <summary>The loot field's outer radius around the crew (world units).</summary>
        public const float LootFieldRadius = 12f;

        /// <summary>
        /// Drop <paramref name="i"/> of the loot field: a sunflower spiral around <paramref name="center"/>, in
        /// <see cref="LootDrop.Roll"/>'s kind shares (5 products, 3 weapons, 2 armor in every 10), cycling the items.
        /// </summary>
        public static LootDrop SpawnFieldLoot(Transform parent, Vector3 center, int i)
        {
            float r = LootFieldRadius * Mathf.Sqrt(((i % HeavyNightLoot) + 1f) / HeavyNightLoot);
            Vector3 at = center + Quaternion.Euler(0f, i * 137.5f, 0f) * Vector3.forward * r;
            int k = i % 10;
            if (k < 5) return LootDrop.Spawn(parent, at, LootKind.Product, null, null, GameConfig.AllProducts[i % GameConfig.AllProducts.Length]);
            if (k < 8) return LootDrop.Spawn(parent, at, LootKind.Weapon, i % 4 == 3 ? GameConfig.ShockRifle : GameConfig.MeleeDrops[i % GameConfig.MeleeDrops.Length], null, null);
            ArmorDef[] armor = { GameConfig.SafetyVest, GameConfig.RiotArmor, GameConfig.AlienPlating };
            return LootDrop.Spawn(parent, at, LootKind.Armor, null, armor[i % armor.Length], null);
        }

        /// <summary>The loot A/B switch: each drop's item Animator and ItemVisual (glow pulse) on or off.</summary>
        public static void SetLootAnimation(List<LootDrop> loot, bool on)
        {
            foreach (LootDrop l in loot)
            {
                ItemVisual v = l != null && l.Item != null ? l.Item.visual : null;
                if (v == null) continue;
                if (v.animator != null) v.animator.enabled = on;
                v.enabled = on;
            }
        }

        /// <summary>Average frame time of the last <see cref="Measure"/> window, in milliseconds.</summary>
        float lastAvgMs;


        IEnumerator Measure(string label, float seconds)
        {
            frames.Clear();
            FrameStallProbe.Begin();
            FrameStallProbe.Scenario = label;
            GameManager gm = GameManager.Instance;
            GameState startState = gm != null ? gm.State : GameState.Playing;
            bool stateChanged = false;
            int gcBefore = System.GC.CollectionCount(0);
            float worstAt = 0f, worstSoFar = 0f, startTime = Time.realtimeSinceStartup;
            float end = startTime + seconds;
            while (Time.realtimeSinceStartup < end)
            {
                yield return null;
                float dt = Time.unscaledDeltaTime;
                if (dt > worstSoFar) { worstSoFar = dt; worstAt = Time.realtimeSinceStartup - startTime; }
                frames.Add(dt);
                if (gm != null && gm.State != startState) stateChanged = true;
            }
            FrameStallProbe.Scenario = "between scenarios (after " + label + ")";
            int gcs = System.GC.CollectionCount(0) - gcBefore;
            notes.Add(label + ": worst frame at " + worstAt.ToString("0.00") + " s, " + gcs + " GC collections" + (stateChanged ? ", **the game left " + startState + " during the window**" : ""));
            if (frames.Count == 0) yield break;
            float sum = 0f, worst = 0f;
            foreach (float f in frames) { sum += f; if (f > worst) worst = f; }
            List<float> sorted = new List<float>(frames);
            sorted.Sort();
            float p99 = sorted[Mathf.Clamp(Mathf.CeilToInt(sorted.Count * 0.99f) - 1, 0, sorted.Count - 1)];
            float avg = sum / frames.Count;
            lastAvgMs = avg * 1000f;
            md.AppendLine("| " + label + " | " + (1f / avg).ToString("0") + " | " + (1f / p99).ToString("0") + " | " + (avg * 1000f).ToString("0.00") + " | " +
                          (worst * 1000f).ToString("0.0") + " | " + frames.Count + " |");
        }
    }
}
