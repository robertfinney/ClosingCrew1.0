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
            // -ccDevelopment: a development build for diagnosing browser crashes (function names in stack traces,
            // managed exceptions with C# stacks). The project's own settings are put back afterwards.
            bool dev = System.Array.IndexOf(args, "-ccDevelopment") >= 0;
            // -ccSymbols: a release build plus a symbols file, so a browser crash's wasm addresses can be named.
            bool symbols = System.Array.IndexOf(args, "-ccSymbols") >= 0;
            WebGLExceptionSupport exceptions = PlayerSettings.WebGL.exceptionSupport;
            WebGLDebugSymbolMode symbolMode = PlayerSettings.WebGL.debugSymbolMode;
            if (dev) PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.FullWithStacktrace;
            if (symbols) PlayerSettings.WebGL.debugSymbolMode = WebGLDebugSymbolMode.External;
            bool ok;
            try { ok = BuildPlayer(path, dev ? BuildOptions.Development : BuildOptions.None, BuildTarget.WebGL); }
            finally
            {
                PlayerSettings.WebGL.exceptionSupport = exceptions;
                PlayerSettings.WebGL.debugSymbolMode = symbolMode;
            }
            if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
        }

        static void Build(string path, BuildOptions buildOptions, BuildTarget target = BuildTarget.StandaloneWindows64)
        {
            bool ok = BuildPlayer(path, buildOptions, target);
            if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
        }

        static bool BuildPlayer(string path, BuildOptions buildOptions, BuildTarget target)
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
            return ok;
        }

        /// <summary>The Android package name (replaces the URP template's placeholder id).</summary>
        public const string AndroidPackage = "com.closingcrew.game";

        /// <summary>
        /// An Android phone / tablet build (APK, ARM64, IL2CPP, landscape). Touch controls are the first player's input on
        /// mobile (TouchControls). Batch mode:
        /// -executeMethod ClosingCrew.EditorTools.BuildTools.BuildAndroid -ccBuildPath "path/to/Closing Crew rN Android/ClosingCrew.apk"
        /// Install on a connected phone with: adb install -r &lt;apk&gt;, then adb shell monkey -p com.closingcrew.game 1
        /// </summary>
        [MenuItem("Closing Crew/Build Android APK", false, 41)]
        public static void BuildAndroid()
        {
            string path = null;
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-ccBuildPath") path = args[i + 1];
            if (string.IsNullOrEmpty(path)) path = "../Builds/Closing Crew Android/ClosingCrew.apk";
            ConfigureAndroid();
            bool ok = BuildPlayer(path, BuildOptions.None, BuildTarget.Android);
            if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
        }

        /// <summary>The Android player settings the mobile build needs (saved with the project).</summary>
        public static void ConfigureAndroid()
        {
            UnityEditor.Build.NamedBuildTarget android = UnityEditor.Build.NamedBuildTarget.Android;
            PlayerSettings.SetApplicationIdentifier(android, AndroidPackage);
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64; // every current phone; 32-bit is gone from Play
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            // Landscape only: the HUD and the isometric view are laid out for a wide screen.
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            EditorUserBuildSettings.buildAppBundle = false; // an APK that installs straight onto a phone
            // Vulkan pre-rotation drew UI-only screens (the roster) into the panel's portrait 1080 px on a Galaxy S23+,
            // leaving the rest of the landscape screen stale. Render landscape and let Android rotate.
            PlayerSettings.vulkanEnablePreTransform = false;
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Closing Crew/Build LAN Test Player", false, 40)]
        public static void BuildLanTestPlayer() { Build(LanTestPath, BuildOptions.None); }
    }
}
