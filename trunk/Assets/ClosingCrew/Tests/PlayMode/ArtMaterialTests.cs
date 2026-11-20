using NUnit.Framework;
using UnityEngine;

namespace ClosingCrew.Tests
{
    /// <summary>
    /// Runtime primitives (carts, boxes, the alien ship, the tornado...) were magenta in player builds: their base
    /// material was the primitive's built-in Standard material, which URP can't draw. They now use a URP Lit material
    /// asset shipped in Resources, so its shader is always in the build.
    /// </summary>
    public class ArtMaterialTests
    {
        [Test]
        public void BaseMaterial_IsTheShippedUrpLitAsset()
        {
            Material asset = Resources.Load<Material>(Art.BaseMaterialResource);
            Assert.IsNotNull(asset, "Assets/Resources/" + Art.BaseMaterialResource + ".mat exists (Closing Crew > Create Art Base Material)");
            Assert.AreEqual("Universal Render Pipeline/Lit", asset.shader.name);
            Art.ResetStatics();
            Material tinted = Art.Mat(new Color(0.2f, 0.4f, 0.6f));
            Assert.AreEqual("Universal Render Pipeline/Lit", tinted.shader.name, "every Art material is URP Lit");
            Color c = tinted.GetColor("_BaseColor");
            Assert.AreEqual(0.2f, c.r, 0.002f);
            Assert.AreEqual(0.4f, c.g, 0.002f);
            Assert.AreEqual(0.6f, c.b, 0.002f);
            GameObject cart = Art.Box("Probe", null, Vector3.zero, Vector3.one, Color.red, false);
            Assert.AreEqual("Universal Render Pipeline/Lit", cart.GetComponent<Renderer>().sharedMaterial.shader.name);
            Object.Destroy(cart);
        }
    }
}
