using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;

namespace ClosingCrew.EditorTools
{
    /// <summary>
    /// N4 (LEV-46): the Map Pipeline's Build All must be deterministic. Runs Build All twice and fails when the second run
    /// changes any file it writes (map prefabs, prop meshes, atlas / lamp / tint materials, the atlas import settings,
    /// MapPrefabSet, MapReview.unity, and their .meta files). The first run may still migrate files written by an older
    /// builder; the second must be a no-op.
    /// Batch: Unity.exe -batchmode -projectPath trunk -executeMethod ClosingCrew.EditorTools.MapPipelineRebuildCheck.CheckBatch -quit
    /// </summary>
    public static class MapPipelineRebuildCheck
    {
        [MenuItem("Closing Crew/Map Pipeline/Check Build All Is Deterministic", false, 82)]
        public static void Check()
        {
            MapPipelineBuilder.BuildAll();
            Dictionary<string, string> first = Snapshot();
            MapPipelineBuilder.BuildAll();
            List<string> changed = ItemPipelineRebuildCheck.Compare(first, Snapshot());
            if (changed.Count > 0)
                throw new Exception("[MapPipeline] A second Build All changed " + changed.Count + " file(s):\n" + string.Join("\n", changed.ToArray()));
            Debug.Log("[MapPipeline] Build All is deterministic: a second run left all " + first.Count + " generated files unchanged");
        }

        public static void CheckBatch()
        {
            try { Check(); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        /// <summary>The folders and files Build All writes (project-relative).</summary>
        public static readonly string[] Outputs =
        {
            MapPipelineBuilder.MaterialDir, MapPipelineBuilder.PropDir, MapPipelineBuilder.PrefabDir,
            MapPipelineBuilder.AtlasPath, MapPipelineBuilder.PrefabSetPath, MapPipelineBuilder.ScenePath,
        };

        /// <summary>Path -> SHA-1 of every output file and its .meta (compared with ItemPipelineRebuildCheck.Compare).</summary>
        public static Dictionary<string, string> Snapshot()
        {
            Dictionary<string, string> hashes = new Dictionary<string, string>();
            using (SHA1 sha = SHA1.Create())
            {
                foreach (string o in Outputs)
                {
                    List<string> files = new List<string>();
                    if (Directory.Exists(o)) files.AddRange(Directory.GetFiles(o, "*", SearchOption.AllDirectories));
                    else if (File.Exists(o)) { files.Add(o); if (File.Exists(o + ".meta")) files.Add(o + ".meta"); }
                    foreach (string f in files)
                        hashes[f.Replace('\\', '/')] = Convert.ToBase64String(sha.ComputeHash(File.ReadAllBytes(f)));
                }
            }
            return hashes;
        }
    }
}
