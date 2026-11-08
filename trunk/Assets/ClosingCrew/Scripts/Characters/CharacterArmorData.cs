using UnityEngine;

namespace ClosingCrew
{
    /// <summary>Armor worn over the uniform shirt; reduces incoming damage.</summary>
    [CreateAssetMenu(menuName = "Closing Crew/Character Armor", fileName = "Armor")]
    public class CharacterArmorData : ScriptableObject
    {
        public string displayName = "Safety Vest";
        public Sprite sprite;
        [Range(0f, 0.9f)] public float damageReduction = 0.2f;
    }
}
