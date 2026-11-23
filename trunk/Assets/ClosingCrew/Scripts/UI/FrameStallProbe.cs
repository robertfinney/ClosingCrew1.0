using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace ClosingCrew
{
    /// <summary>
    /// Review-only stall probe for the frame-rate check (<see cref="StyleGuidePerf"/>). It splits each main-thread frame
    /// into phases and, on any frame slower than <see cref="StallSeconds"/>, records where the time went and what was
    /// alive, so an intermittent stall can be pinned to physics, scripts, rendering or "other" (GPU/present wait,
    /// OnGUI, GC, OS). Phases come from two probe behaviours at the extreme execution orders plus the render pipeline's
    /// context callbacks. GPU and render-thread times come from FrameTimingManager when Frame Timing Stats is on.
    /// Only created by the perf run; normal play never has it.
    /// </summary>
    public static class FrameStallProbe
    {
        public const float StallSeconds = 0.2f;
        const int MaxRecords = 12;

        static readonly Stopwatch clock = Stopwatch.StartNew();
        static double Now { get { return clock.Elapsed.TotalSeconds; } }

        static int frame = -1;
        static double frameStart, fixedStart, fixedTotal, updateStart, lateEnd, renderStart, renderTotal;
        static int fixedSteps, gcAtStart, logsThisFrame;
        static string lastLog = "";
        static bool running;
        static GameObject probes;

        public static readonly List<string> Records = new List<string>();
        /// <summary>The scenario being measured, written into each record.</summary>
        public static string Scenario = "";
        public static int StallCount { get; private set; }

        public static void Begin()
        {
            if (running) return;
            running = true;
            Records.Clear();
            StallCount = 0;
            frame = -1;
            probes = new GameObject("Frame Stall Probe");
            Object.DontDestroyOnLoad(probes);
            probes.AddComponent<FrameStallProbeEarly>();
            probes.AddComponent<FrameStallProbeLate>();
            RenderPipelineManager.beginContextRendering += OnBeginRender;
            RenderPipelineManager.endContextRendering += OnEndRender;
            Application.logMessageReceivedThreaded += OnLog;
        }

        public static void End()
        {
            if (!running) return;
            running = false;
            RenderPipelineManager.beginContextRendering -= OnBeginRender;
            RenderPipelineManager.endContextRendering -= OnEndRender;
            Application.logMessageReceivedThreaded -= OnLog;
            if (probes != null) Object.Destroy(probes);
        }

        /// <summary>Called at the first probe event of each frame: closes the previous frame.</summary>
        static void Touch()
        {
            int f = Time.frameCount;
            if (f == frame) return;
            double t = Now;
            if (frame >= 0) Close(t);
            frame = f;
            frameStart = t;
            fixedTotal = 0; fixedSteps = 0; updateStart = 0; lateEnd = 0; renderTotal = 0;
            gcAtStart = System.GC.CollectionCount(0);
            logsThisFrame = 0;
        }

        static void Close(double end)
        {
            double total = end - frameStart;
            if (total < StallSeconds) return;
            StallCount++;
            if (Records.Count >= MaxRecords) return;
            double scripts = lateEnd > updateStart && updateStart > 0 ? lateEnd - updateStart : 0;
            double pre = updateStart > 0 ? updateStart - frameStart - fixedTotal : 0; // physics simulation, input, animation set-up
            double other = total - fixedTotal - pre - scripts - renderTotal;
            FrameTiming[] ft = new FrameTiming[1];
            FrameTimingManager.CaptureFrameTimings();
            uint got = FrameTimingManager.GetLatestTimings(1, ft);
            string gpu = got > 0 ? ", FrameTiming (latest): main " + ft[0].cpuMainThreadFrameTime.ToString("0.0") + " ms, render thread " + ft[0].cpuRenderThreadFrameTime.ToString("0.0") + " ms, GPU " + ft[0].gpuFrameTime.ToString("0.0") + " ms" : ", FrameTiming: n/a";
            StringBuilder sb = new StringBuilder();
            sb.Append(Scenario).Append(", frame ").Append(frame).Append(": **").Append((total * 1000).ToString("0")).Append(" ms** = physics/FixedUpdate ")
              .Append((fixedTotal * 1000).ToString("0.0")).Append(" ms (").Append(fixedSteps).Append(" steps), physics simulation before Update ").Append((pre * 1000).ToString("0.0")).Append(" ms, scripts Update..LateUpdate ")
              .Append((scripts * 1000).ToString("0.0")).Append(" ms, rendering ").Append((renderTotal * 1000).ToString("0.0"))
              .Append(" ms, other (OnGUI, GPU/present wait, GC, OS) ").Append((other * 1000).ToString("0.0")).Append(" ms")
              .Append(gpu)
              .Append("; GC collections ").Append(System.GC.CollectionCount(0) - gcAtStart)
              .Append(", log messages ").Append(logsThisFrame)
              .Append(", enemies ").Append(Enemy.All.Count).Append(", fires ").Append(FirePatch.All.Count)
              .Append(", loot ").Append(LootDrop.All.Count).Append(", projectiles ").Append(Projectile.All.Count);
            if (logsThisFrame > 0) sb.Append(", last log: \"").Append(lastLog).Append('"');
            Records.Add(sb.ToString());
        }

        internal static void EarlyFixed() { Touch(); fixedStart = Now; }
        internal static void LateFixed() { fixedTotal += Now - fixedStart; fixedSteps++; }
        internal static void EarlyUpdate() { Touch(); updateStart = Now; }
        internal static void LateLate() { lateEnd = Now; }
        static void OnBeginRender(ScriptableRenderContext c, List<Camera> cams) { Touch(); renderStart = Now; }
        static void OnEndRender(ScriptableRenderContext c, List<Camera> cams) { renderTotal += Now - renderStart; }

        static void OnLog(string message, string stack, LogType type)
        {
            logsThisFrame++;
            lastLog = (type + ": " + message).Replace('\n', ' ');
            if (lastLog.Length > 160) lastLog = lastLog.Substring(0, 160);
        }
    }

    [DefaultExecutionOrder(-32000)]
    public class FrameStallProbeEarly : MonoBehaviour
    {
        void FixedUpdate() { FrameStallProbe.EarlyFixed(); }
        void Update() { FrameStallProbe.EarlyUpdate(); }
    }

    [DefaultExecutionOrder(32000)]
    public class FrameStallProbeLate : MonoBehaviour
    {
        void FixedUpdate() { FrameStallProbe.LateFixed(); }
        void LateUpdate() { FrameStallProbe.LateLate(); }
    }
}
