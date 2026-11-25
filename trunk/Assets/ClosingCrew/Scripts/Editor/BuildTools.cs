using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ClosingCrew.EditorTools
{
    /// <summary>
    /// Builds a Windows player for the two-process LAN test (NetSmoke). Batch mode:
    /// Unity.exe -batchmode -quit -projectPath trunk -executeMethod ClosingCrew.EditorTools.BuildTools.BuildLanTestPlayer
    /// </summary>
    public static class BuildTools
    {
        public const string LanTestPath = "Builds/LanTest/ClosingCrew.exe";

        /// <summary>
        /// A release Windows build. Batch mode: -executeMethod ClosingCrew.EditorTools.BuildTools.BuildWindowsRelease
        /// -ccBuildPath "path/to/Closing Crew rN/Closing Crew.exe"
        /// </summary>
        public static void BuildWindowsRelease()
        {
            string path = null;
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-ccBuildPath") path = args[i + 1];
            if (string.IsNullOrEmpty(path)) path = "../Builds/Closing Crew/Closing Crew.exe";
            Build(path, BuildOptions.None);
        }

        /// <summary>
        /// A release WebGL build into a folder (index.html + Build/). Batch mode:
        /// -executeMethod ClosingCrew.EditorTools.BuildTools.BuildWebGLRelease -ccBuildPath "path/to/Closing Crew rN"
        /// The browser can't open LAN sockets, so the WebGL build is single-player / local co-op only.
        /// </summary>
        public static void BuildWebGLRelease()
        {
            string path = null;
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-ccBuildPath") path = args[i + 1];
            if (string.IsNullOrEmpty(path)) path = "../Builds/Closing Crew WebGL";
            // Brotli-compressed files with a JavaScript fallback: the build runs from any static web server,
            // including ones that don't send Content-Encoding headers for .br files.
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
            PlayerSettings.WebGL.decompressionFallback = true;
            Build(path, BuildOptions.None, BuildTarget.WebGL);
        }

        static void Build(string path, BuildOptions buildOptions, BuildTarget target = BuildTarget.StandaloneWindows64)
        {
            ArtMaterialAsset.Ensure(); // runtime primitives need it in the build (else magenta)
            List<string> scenes = new List<string>();
            foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes) if (s.enabled) scenes.Add(s.path);
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes.ToArray(),
                locationPathName = path,
                target = target,
                options = buildOptions,
            });
            bool ok = report.summary.result == BuildResult.Succeeded;
            Debug.Log("[ClosingCrew] " + target + " build " + (ok ? "done: " + path + " (" + report.summary.totalSize / (1024 * 1024) + " MB)" : "failed: " + report.summary.result));
            if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
        }

        [MenuItem("Closing Crew/Build LAN Test Player", false, 40)]
        public static void BuildLanTestPlayer() { Build(LanTestPath, BuildOptions.None); }
    }
}
