using UnityEngine;

namespace ClosingCrew
{
    public enum GearSlot { Weapon, Armor }

    /// <summary>
    /// How a weapon or armor item sits on the crew rig (Item Generator Pipeline): its gear sprite, the grip point inside
    /// that sprite and the hold angle on the Weapon bone. Weapons go on the rig's Weapon bone, armor overlays the Armor
    /// bone. Built onto Prefabs/Weapons and Prefabs/Armor by Closing Crew > Item Pipeline > Build All; CrewBody.SetGear
    /// reads it (Batch 3).
    /// </summary>
    [DisallowMultipleComponent]
    public class GearMount : MonoBehaviour
    {
        public GearSlot slot;
        [Tooltip("gear_<ID> from Art/Items/Parts: drawn on the crew rig's Weapon or Armor bone.")]
        public Sprite gearSprite;
        [Tooltip("Grip point of the gear sprite, normalised (its imported pivot): the hand or the armor bone sits here.")]
        public Vector2 gripPivot = new Vector2(0.5f, 0.5f);
        [Tooltip("Rotation of the gear sprite on the Weapon bone at rest (degrees). Armor is never rotated.")]
        public float holdAngle;

        /// <summary>The crew rig's part slot ("Weapon" or "Armor").</summary>
        public string RigSlot { get { return slot == GearSlot.Weapon ? "Weapon" : "Armor"; } }

        /// <summary>Shows this gear on a crew rig (armor also over the head, arms and legs it covers, LEV-65).</summary>
        public void ApplyTo(CharacterRig rig)
        {
            if (rig == null) return;
            rig.SetGear(RigSlot, gearSprite, slot == GearSlot.Weapon ? holdAngle : 0f);
            if (slot != GearSlot.Armor) return;
            ItemPickup p = GetComponent<ItemPickup>();
            rig.DressArmor(p != null ? p.definition : null, gearSprite);
        }

        /// <summary>Removes whatever gear a rig shows in a slot.</summary>
        public static void Clear(CharacterRig rig, GearSlot slot)
        {
            if (rig == null) return;
            rig.SetGear(slot == GearSlot.Weapon ? "Weapon" : "Armor", null);
            if (slot == GearSlot.Armor) rig.DressArmor(null, null);
        }

        /// <summary>Fills the mount from an item definition (gear sprite, its pivot, the catalog hold angle).</summary>
        public void Set(ItemDefinition d)
        {
            if (d == null) return;
            slot = d.kind == ItemKind.Armor ? GearSlot.Armor : GearSlot.Weapon;
            gearSprite = d.gearSprite;
            holdAngle = slot == GearSlot.Weapon ? d.gearAngle : 0f;
            gripPivot = PivotOf(gearSprite);
        }

        /// <summary>A sprite's pivot normalised to 0..1 of its rect (0.5, 0.5 when there is no sprite).</summary>
        public static Vector2 PivotOf(Sprite s)
        {
            if (s == null || s.rect.width <= 0f || s.rect.height <= 0f) return new Vector2(0.5f, 0.5f);
            return new Vector2(s.pivot.x / s.rect.width, s.pivot.y / s.rect.height);
        }
    }
}
