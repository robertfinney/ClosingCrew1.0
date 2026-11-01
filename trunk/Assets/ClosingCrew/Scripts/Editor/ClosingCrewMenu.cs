using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ClosingCrew.EditorTools
{
    /// <summary>
    /// Editor helpers: open/play the prototype scene, or regenerate it if the scene file is missing.
    /// </summary>
    public static class ClosingCrewMenu
    {
        const string ScenePath = "Assets/ClosingCrew/Scenes/ClosingCrew.unity";

        [MenuItem("Closing Crew/Open Prototype Scene", false, 1)]
        static void OpenScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
            {
                CreateScene();
                return;
            }
            EditorSceneManager.OpenScene(ScenePath);
        }

        [MenuItem("Closing Crew/Play Prototype", false, 2)]
        static void Play()
        {
            OpenScene();
            if (SceneManager.GetActiveScene().path == ScenePath) EditorApplication.isPlaying = true;
        }

        [MenuItem("Closing Crew/Rebuild Prototype Scene (fallback)", false, 20)]
        static void CreateScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GameObject go = new GameObject("ClosingCrew Bootstrap");
            go.AddComponent<ClosingCrewBootstrap>();
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuildSettings();
            Debug.Log("[ClosingCrew] Created " + ScenePath + " and added it to Build Profiles / Build Settings.");
        }

        [MenuItem("Closing Crew/Add Scene To Build Settings", false, 21)]
        static void AddToBuildSettings()
        {
            List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            scenes.RemoveAll(s => s.path == ScenePath);
            scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
