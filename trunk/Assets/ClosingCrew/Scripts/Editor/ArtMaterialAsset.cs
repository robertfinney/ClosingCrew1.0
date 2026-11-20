using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace ClosingCrew.EditorTools
{
    /// <summary>
    /// Keeps <c>Assets/Resources/ArtBaseMaterial.mat</c>: a copy of the render pipeline's default material (URP Lit)
    /// that <see cref="Art"/> tints for every primitive the game builds at runtime (carts, boxes, the alien ship...).
    /// Without a material asset the URP Lit shader isn't in a player build, and a player's primitives get Unity's
    /// built-in Standard material, which URP draws magenta.
    /// </summary>
    public static class ArtMaterialAsset
    {
        public const string Path = "Assets/Resources/" + Art.BaseMaterialResource + ".mat";

        [MenuItem("Closing Crew/Create Art Base Material", false, 22)]
        public static void EnsureMenu() { Debug.Log("[ClosingCrew] " + (Ensure() ? "Art base material ready: " : "Couldn't create ") + Path); }

        /// <summary>Creates the material if it's missing. False if no URP default material is available.</summary>
        public static bool Ensure()
        {
            if (AssetDatabase.LoadAssetAtPath<Material>(Path) != null) return true;
            RenderPipelineAsset rp = GraphicsSettings.defaultRenderPipeline;
            Material source = rp != null ? rp.defaultMaterial : null;
            Material m;
            if (source != null) m = new Material(source);
            else
            {
                Shader s = Shader.Find("Universal Render Pipeline/Lit");
                if (s == null) return false;
                m = new Material(s);
            }
            m.name = Art.BaseMaterialResource;
            if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
            AssetDatabase.CreateAsset(m, Path);
            AssetDatabase.SaveAssets();
            return true;
        }
    }
}
