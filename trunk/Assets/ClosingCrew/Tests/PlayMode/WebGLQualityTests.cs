using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace ClosingCrew.Tests
{
    /// <summary>
    /// The WebGL build's URP renderer must not use the plain Forward rendering path. With Forward, the WebGL player drew
    /// none of the URP Lit geometry (map, store, props) while sprites and labels still showed (r22 WebGL); Forward+
    /// renders it. Follows the chain the build uses: WebGL's default quality level, that level's URP asset, the asset's
    /// first renderer.
    /// </summary>
    public class WebGLQualityTests
    {
        static string Root => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        static string AssetByGuid(string guid)
        {
            foreach (string meta in Directory.GetFiles(Path.Combine(Root, "Assets"), "*.asset.meta", SearchOption.AllDirectories))
                if (File.ReadAllText(meta).Contains("guid: " + guid)) return meta.Substring(0, meta.Length - 5);
            return null;
        }

        [Test]
        public void WebGL_RendererIsNotPlainForward()
        {
            string quality = File.ReadAllText(Path.Combine(Root, "ProjectSettings/QualitySettings.asset"));
            Match web = Regex.Match(quality, @"\n\s+WebGL: (\d+)");
            Assert.IsTrue(web.Success, "no WebGL default quality entry");
            MatchCollection pipelines = Regex.Matches(quality, @"customRenderPipeline: \{fileID: \d+, guid: ([0-9a-f]+)");
            int level = int.Parse(web.Groups[1].Value);
            Assert.Less(level, pipelines.Count, "WebGL's quality level has no URP asset");
            string rpAsset = AssetByGuid(pipelines[level].Groups[1].Value);
            Assert.IsNotNull(rpAsset, "WebGL's URP asset not found");
            Match renderer = Regex.Match(File.ReadAllText(rpAsset), @"m_RendererDataList:\s*\n\s*- \{fileID: \d+, guid: ([0-9a-f]+)");
            Assert.IsTrue(renderer.Success, "WebGL's URP asset lists no renderer");
            string rendererAsset = AssetByGuid(renderer.Groups[1].Value);
            Assert.IsNotNull(rendererAsset, "WebGL's renderer asset not found");
            Match mode = Regex.Match(File.ReadAllText(rendererAsset), @"m_RenderingMode: (\d+)");
            Assert.IsTrue(mode.Success, "renderer has no rendering mode");
            Assert.AreNotEqual("0", mode.Groups[1].Value,
                Path.GetFileName(rendererAsset) + " uses plain Forward; the WebGL build then renders no map or store (use Forward+)");
        }
    }
}
