using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace ClosingCrew.EditorTools
{
    /// <summary>
    /// Registers the generated crew prefabs (Prefabs/Characters/Character1..5) for the runtime-built game:
    /// writes Resources/CrewPrefabSet, which CrewBody loads to give every player crew member a generated sprite body.
    /// Character Pipeline > Build All calls this; it can also run on its own.
    /// Batch: Unity.exe -batchmode -projectPath trunk -executeMethod ClosingCrew.EditorTools.CrewPrefabSetBuilder.RegisterBatch -quit
    /// </summary>
    public static class CrewPrefabSetBuilder
    {
        public const string AssetPath = "Assets/Resources/" + CrewPrefabSet.ResourcePath + ".asset";

        [MenuItem("Closing Crew/Character Pipeline/Register Crew For Game", false, 42)]
        public static void Register()
        {
            List<GameObject> prefabs = new List<GameObject>();
            for (int i = 1; i <= 5; i++)
            {
                GameObject p = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterPipelineBuilder.PrefabDir + "/Character" + i + ".prefab");
                if (p != null) prefabs.Add(p);
            }
            Register(prefabs);
            AssetDatabase.SaveAssets();
            Debug.Log("[CharacterPipeline] Registered " + prefabs.Count + " crew prefabs for the game in " + AssetPath);
        }

        public static void Register(List<GameObject> prefabs)
        {
            if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
            CrewPrefabSet set = AssetDatabase.LoadAssetAtPath<CrewPrefabSet>(AssetPath);
            if (set == null)
            {
                set = ScriptableObject.CreateInstance<CrewPrefabSet>();
                AssetDatabase.CreateAsset(set, AssetPath);
            }
            set.characters = prefabs.ToArray();
            set.characterEditor = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterPipelineBuilder.EditorPrefabPath); // the main menu's Character Editor
            EditorUtility.SetDirty(set);
        }

        public static void RegisterBatch()
        {
            try { Register(); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }
    }
}
