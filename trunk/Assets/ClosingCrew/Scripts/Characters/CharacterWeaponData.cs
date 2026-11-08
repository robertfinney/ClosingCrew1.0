using UnityEngine;

namespace ClosingCrew
{
    /// <summary>A melee weapon a crew member can pick up and equip (E). Held in the front hand.</summary>
    [CreateAssetMenu(menuName = "Closing Crew/Character Weapon", fileName = "Weapon")]
    public class CharacterWeaponData : ScriptableObject
    {
        public string displayName = "Box Cutter";
        public Sprite sprite;
        public float damage = 1f;
        public float range = 1.4f;
        [Tooltip("Total swing arc in degrees, centred on the facing direction.")]
        public float arc = 120f;
        public float cooldown = 0.45f;
        [Tooltip("Rotation of the weapon sprite in the hand at rest (degrees).")]
        public float holdAngle = -25f;
    }
}
