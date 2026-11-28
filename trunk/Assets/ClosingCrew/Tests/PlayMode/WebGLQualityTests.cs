using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace ClosingCrew.Tests
{
    /// <summary>
    /// The WebGL build must use the same quality level (and so the same URP asset) as the Windows build. On the
    /// "Mobile" level the WebGL player drew none of the URP Lit geometry: the map, the store and its props were
    /// missing while sprites and labels still showed (r22 WebGL).
    /// </summary>
    public class WebGLQualityTests
    {
        [Test]
        public void WebGL_UsesTheSameQualityLevelAsStandalone()
        {
            string path = Path.Combine(Application.dataPath, "../ProjectSettings/QualitySettings.asset");
            Assert.IsTrue(File.Exists(path), "QualitySettings.asset not found");
            string text = File.ReadAllText(path);
            Match web = Regex.Match(text, @"\n\s+WebGL: (\d+)"), pc = Regex.Match(text, @"\n\s+Standalone: (\d+)");
            Assert.IsTrue(web.Success && pc.Success, "per-platform default quality entries not found");
            Assert.AreEqual(pc.Groups[1].Value, web.Groups[1].Value,
                "WebGL uses a different quality level than Windows; on the Mobile level the WebGL build renders no map or store");
        }
    }
}
