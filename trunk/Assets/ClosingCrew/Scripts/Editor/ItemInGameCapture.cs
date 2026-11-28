using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ClosingCrew.EditorTools
{
    /// <summary>
    /// Item Generator Pipeline in-game captures (I4, LEV-34): enters Play Mode on the ClosingCrew scene and lets
    /// <see cref="ItemInGameCaptureRunner"/> stage and shoot the HUD hotbar, the service desk variant strip, a customer
    /// carrying the basket, a loaded cart and night loot on Map1's lot. Output: Documentation/Pipelines/Items/Captures/InGame_*.png.
    /// The HUD is IMGUI, so the Game view must be visible (set it to 1920x1080); batch mode renders no Game view.
    /// Windowed batch (no -batchmode): Unity.exe -projectPath trunk -executeMethod ClosingCrew.EditorTools.ItemInGameCapture.CaptureAllBatch
    /// </summary>
    [InitializeOnLoad]
    public static class ItemInGameCapture
    {
        const string ScenePath = "Assets/ClosingCrew/Scenes/ClosingCrew.unity";
        const string PendingKey = "ClosingCrew.ItemInGameCapture.Pending";
        const string ExitKey = "ClosingCrew.ItemInGameCapture.ExitWhenDone";
        const string FailedKey = "ClosingCrew.ItemInGameCapture.Failed";
        static string OutDir { get { return Path.GetFullPath(Path.Combine(Application.dataPath, "../../Documentation/Pipelines/Items/Captures")); } }

        static ItemInGameCapture() { EditorApplication.playModeStateChanged += OnPlayModeChanged; }

        [MenuItem("Closing Crew/Item Pipeline/Capture In-Game Images (Play Mode)", false, 72)]
        public static void CaptureAll() { Begin(false); }

        public static void CaptureAllBatch()
        {
            if (Application.isBatchMode)
            {
                Debug.LogError("[ItemPipeline] In-game captures need the Game view (IMGUI HUD): run without -batchmode");
                EditorApplication.Exit(1);
                return;
            }
            EditorApplication.delayCall += () => Begin(true); // after the editor has finished loading
        }

        static void Begin(bool exitWhenDone)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[ItemPipeline] Stop Play Mode before the in-game captures");
                if (exitWhenDone) EditorApplication.Exit(1);
                return;
            }
            if (!exitWhenDone && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(OutDir);
            foreach (string old in Directory.GetFiles(OutDir, "InGame_*.png")) File.Delete(old);
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            SessionState.SetBool(PendingKey, true); // survives the domain reload on entering Play Mode
            SessionState.SetBool(ExitKey, exitWhenDone);
            SessionState.SetBool(FailedKey, false);
            EditorApplication.isPlaying = true;
        }

        static void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(PendingKey, false))
            {
                SessionState.SetBool(PendingKey, false);
                ItemInGameCaptureRunner.Begin(OutDir);
                EditorApplication.update += WaitForRunner;
            }
            else if (change == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(ExitKey, false))
            {
                SessionState.SetBool(ExitKey, false);
                EditorApplication.Exit(SessionState.GetBool(FailedKey, false) ? 1 : 0);
            }
        }

        static void WaitForRunner()
        {
            if (!EditorApplication.isPlaying) { EditorApplication.update -= WaitForRunner; return; } // stopped by hand
            if (!ItemInGameCaptureRunner.Finished) return;
            EditorApplication.update -= WaitForRunner;
            string error = ItemInGameCaptureRunner.Error;
            SessionState.SetBool(FailedKey, error != null);
            if (error != null) Debug.LogError("[ItemPipeline] In-game captures failed: " + error);
            else Debug.Log("[ItemPipeline] In-game captures written to " + OutDir);
            EditorApplication.isPlaying = false;
        }
    }
}
