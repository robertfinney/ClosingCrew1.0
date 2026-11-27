using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// The root of every item prefab (Prefabs/Items, Prefabs/Weapons, Prefabs/Armor): which <see cref="ItemDefinition"/>
    /// it is and its <see cref="ItemVisual"/>. <see cref="Collect"/> plays the Pickup clip and removes the item.
    /// </summary>
    [DisallowMultipleComponent]
    public class ItemPickup : MonoBehaviour
    {
        public ItemDefinition definition;
        public ItemVisual visual;
        [Tooltip("Flat distance within which a crew member can take the item.")]
        public float pickupRadius = 1.2f;

        public bool Collected { get; private set; }
        public string Id { get { return definition != null ? definition.id : null; } }

        /// <summary>True when a point (a crew member's feet) is within <see cref="pickupRadius"/> on the ground plane.</summary>
        public bool InReach(Vector3 point)
        {
            Vector3 d = point - transform.position;
            d.y = 0f;
            return d.sqrMagnitude <= pickupRadius * pickupRadius;
        }

        /// <summary>Plays the Pickup clip once, then destroys the item (unless destroy is false).</summary>
        public void Collect(bool destroy = true)
        {
            if (Collected) return;
            Collected = true;
            if (visual != null)
            {
                visual.SetGlow(false);
                visual.PlayPickup(true);
            }
            if (destroy) Destroy(gameObject, visual != null ? ItemVisual.PickupLength + 0.05f : 0f);
        }
    }
}
