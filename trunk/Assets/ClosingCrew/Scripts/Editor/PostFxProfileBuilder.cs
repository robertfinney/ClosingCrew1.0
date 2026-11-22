using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ClosingCrew.EditorTools
{
    /// <summary>
    /// Bakes the Closing Crew post-processing VolumeProfile (Style Guide Batch 4, item v; LEV-14b) to
    /// Assets/ClosingCrew/Art/PostFx/Resources/ClosingCrewPostFx.asset. The values live in
    /// <see cref="PostFxProfileFactory"/> (runtime assembly), shared with the in-memory fallback in <see cref="PostFx"/>.
    /// Because the asset sits in Resources it ships in every build, so URP's "strip unused post processing variants"
    /// keeps the bloom, grain, vignette and chromatic aberration shaders.
    /// Everything here is typed as ScriptableObject, so this assembly needs no URP reference.
    /// Batch: Unity -batchmode -quit -projectPath trunk -executeMethod ClosingCrew.EditorTools.PostFxProfileBuilder.BuildBatch
    /// </summary>
    public static class PostFxProfileBuilder
    {
        public const string Folder = "Assets/ClosingCrew/Art/PostFx/Resources";
        public const string AssetPath = Folder + "/" + PostFxProfileFactory.ResourcePath + ".asset";

        [MenuItem("Closing Crew/Style Guide/Build Post FX Profile")]
        public static void BuildMenu()
        {
            ScriptableObject p = Build();
            EditorGUIUtility.PingObject(p);
            Debug.Log("[ClosingCrew] Post FX profile written to " + AssetPath);
        }

        /// <summary>Entry point for -executeMethod. Exits with 1 on failure so CI notices.</summary>
        public static void BuildBatch()
        {
            try
            {
                Build();
                Debug.Log("[ClosingCrew] Post FX profile written to " + AssetPath);
            }
            catch (System.Exception e)
            {
                Debug.LogException(e);
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        /// <summary>Creates the profile asset, or updates it in place (keeps its GUID), and saves it.</summary>
        public static ScriptableObject Build()
        {
            EnsureFolder(Folder);
            ScriptableObject profile = AssetDatabase.LoadAssetAtPath<ScriptableObject>(AssetPath);
            if (profile == null)
            {
                profile = PostFxProfileFactory.CreateProfile();
                AssetDatabase.CreateAsset(profile, AssetPath);
            }

            ScriptableObject[] parts = PostFxProfileFactory.Configure(profile);
            for (int i = 0; i < parts.Length; i++)
            {
                ScriptableObject c = parts[i];
                if (c == null) continue;
                // Same flags URP's profile editor uses for override sub-assets.
                c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
                if (!AssetDatabase.Contains(c)) AssetDatabase.AddObjectToAsset(c, profile);
                EditorUtility.SetDirty(c);
            }
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(AssetPath);
            return profile;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }

    /// <summary>
    /// Safety net: if the profile is missing when a player build starts, bake it first, otherwise URP would strip the
    /// post shaders and the game would ship with no post-processing.
    /// </summary>
    class PostFxProfileBuildCheck : IPreprocessBuildWithReport
    {
        public int callbackOrder { get { return 0; } }

        public void OnPreprocessBuild(BuildReport report)
        {
            if (AssetDatabase.LoadAssetAtPath<ScriptableObject>(PostFxProfileBuilder.AssetPath) != null) return;
            Debug.LogWarning("[ClosingCrew] " + PostFxProfileBuilder.AssetPath + " was missing; building it now.");
            PostFxProfileBuilder.Build();
        }
    }
}
