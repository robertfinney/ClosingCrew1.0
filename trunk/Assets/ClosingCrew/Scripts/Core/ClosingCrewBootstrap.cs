using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// Drop this on an empty GameObject in a scene (the ClosingCrew scene already has one) to run the
    /// prototype. Everything else - camera, lights, store, HUD - is created at runtime.
    /// </summary>
    public class ClosingCrewBootstrap : MonoBehaviour
    {
        /// <summary>
        /// Clears static registries so the game also works with "Enter Play Mode Options"
        /// (domain reload disabled).
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            GameManager.ResetStatics();
            CameraRig.ResetStatics();
            Art.ResetStatics();
            Sfx.ResetStatics();
            ShoppingCart.ResetStatics();
            Hittable.All.Clear();
            TaskZone.All.Clear();
            ProductContainer.Containers.Clear();
            ProductBox.Boxes.Clear();
            ProductPallet.Pallets.Clear();
            Cardboard.All.Clear();
            ShoppingCart.All.Clear();
            CheckoutLane.Lanes.Clear();
            Customer.All.Clear();
            Enemy.All.Clear();
            LootDrop.All.Clear();
            ThrownBottle.All.Clear();
            FirePatch.All.Clear();
            CharacterPickup.All.Clear();
            Net.ResetStatics();
            NetSession.ResetStatics();
            NetClock.ResetStatics();
            NetReplication.ResetStatics();
            NetEntities.ResetStatics();
            NetFx.ResetStatics();
            Projectile.All.Clear();
            Truck.All.Clear();
            AlienShip.All.Clear();
            Tornado.All.Clear();
            RivalVan.All.Clear();
            Baler.Instance = null;
            PurchaseCounter.Instance = null;
            StoreStructure.Instance = null;
        }

        void Awake()
        {
            if (GameManager.Instance == null)
            {
                GameObject go = new GameObject("ClosingCrew GameManager");
                go.AddComponent<GameManager>();
            }
        }
    }
}
