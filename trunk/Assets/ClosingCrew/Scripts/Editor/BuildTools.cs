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

        [MenuItem("Closing Crew/Build LAN Test Player", false, 40)]
        public static void BuildLanTestPlayer()
        {
            List<string> scenes = new List<string>();
            foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes) if (s.enabled) scenes.Add(s.path);
            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = scenes.ToArray(),
                locationPathName = LanTestPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            bool ok = report.summary.result == BuildResult.Succeeded;
            Debug.Log("[ClosingCrew] LAN test player " + (ok ? "built: " + LanTestPath : "build failed: " + report.summary.result));
            if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
        }
    }
}
