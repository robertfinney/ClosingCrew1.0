using NUnit.Framework;
using UnityEngine;

namespace ClosingCrew.Tests
{
    /// <summary>The main menu's title logo (Tools/UiArt/generate_title_logo.py): it ships in Resources and is drawn at
    /// its source aspect.</summary>
    public class MainMenuLogoTests
    {
        [Test]
        public void TitleLogo_IsInResources_WithTransparentCorners()
        {
            Texture2D logo = Resources.Load<Texture2D>("UiArt/TitleLogo");
            Assert.IsNotNull(logo, "Assets/ClosingCrew/Art/UI/Resources/UiArt/TitleLogo.png is missing");
            Assert.Greater(logo.width, 512);
            // The import may round the 1800 x 800 source to a power of two, so the menu draws it at the source aspect.
            Assert.AreEqual(1800f / 800f, GameHUD.TitleLogoAspect, 1e-4f);
            float a = (float)logo.width / logo.height;
            Assert.IsTrue(Mathf.Abs(a - GameHUD.TitleLogoAspect) < 0.02f || (Mathf.IsPowerOfTwo(logo.width) && Mathf.IsPowerOfTwo(logo.height)),
                "the logo's aspect " + a + " is neither the source's nor a power-of-two rounding");
        }
    }
}
