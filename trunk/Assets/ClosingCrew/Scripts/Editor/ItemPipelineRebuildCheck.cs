using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;

namespace ClosingCrew.EditorTools
{
    /// <summary>
    /// N4 (LEV-45): Build All must be deterministic. Runs Build All twice and fails when the second run changes any file
    /// it writes (prefabs, definitions, library, clips, controllers, FX sprites, review materials, ItemReview.unity, and
    /// their .meta files). The first run may still migrate files written by an older builder; the second must be a no-op.
    /// Batch: Unity.exe -batchmode -projectPath trunk -executeMethod ClosingCrew.EditorTools.ItemPipelineRebuildCheck.CheckBatch -quit
    /// </summary>
    public static class ItemPipelineRebuildCheck
    {
        [MenuItem("Closing Crew/Item Pipeline/Check Build All Is Deterministic", false, 71)]
        public static void Check()
        {
            ItemPipelineBuilder.BuildAll();
            Dictionary<string, string> first = Snapshot();
            ItemPipelineBuilder.BuildAll();
            List<string> changed = Compare(first, Snapshot());
            if (changed.Count > 0)
                throw new Exception("[ItemPipeline] A second Build All changed " + changed.Count + " file(s):\n" + string.Join("\n", changed.ToArray()));
            Debug.Log("[ItemPipeline] Build All is deterministic: a second run left all " + first.Count + " generated files unchanged");
        }

        public static void CheckBatch()
        {
            try { Check(); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        /// <summary>The folders and files Build All writes (project-relative).</summary>
        public static readonly string[] Outputs =
        {
            ItemPipelineBuilder.ProductPrefabDir, ItemPipelineBuilder.WeaponPrefabDir, ItemPipelineBuilder.ArmorPrefabDir,
            ItemPipelineBuilder.DefinitionDir, ItemPipelineBuilder.AnimDir, ItemPipelineBuilder.FxDir, ItemPipelineBuilder.PartsDir,
            ItemPipelineBuilder.LibraryPath, ItemPipelineBuilder.ScenePath,
            ItemPipelineBuilder.ArtDir + "/ReviewGround.mat", ItemPipelineBuilder.ArtDir + "/ReviewRow.mat",
        };

        /// <summary>Path -> SHA-1 of every output file and its .meta.</summary>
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

        /// <summary>The files added, removed or changed between two snapshots, sorted.</summary>
        public static List<string> Compare(Dictionary<string, string> before, Dictionary<string, string> after)
        {
            List<string> changed = new List<string>();
            foreach (KeyValuePair<string, string> kv in before)
            {
                string h;
                if (!after.TryGetValue(kv.Key, out h)) changed.Add("removed " + kv.Key);
                else if (h != kv.Value) changed.Add("changed " + kv.Key);
            }
            foreach (string k in after.Keys)
                if (!before.ContainsKey(k)) changed.Add("added " + k);
            changed.Sort(StringComparer.Ordinal);
            return changed;
        }
    }
}
