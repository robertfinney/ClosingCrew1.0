using UnityEngine;

namespace ClosingCrew
{
    /// <summary>A product held in one of the three item slots and used with 1-3.</summary>
    [CreateAssetMenu(menuName = "Closing Crew/Character Item", fileName = "Item")]
    public class CharacterItemData : ScriptableObject
    {
        public string displayName = "Energy Drink";
        public Sprite sprite;
        public float heal;
        public float speedBonus;
        public float speedDuration;
    }
}
