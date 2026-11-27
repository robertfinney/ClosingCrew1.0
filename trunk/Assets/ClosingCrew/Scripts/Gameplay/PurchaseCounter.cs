using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// Crew members spend their own money here to buy products (one at a time). The money counts
    /// toward the day's current sales. Insufficient funds = negative audio/visual feedback.
    /// </summary>
    public class PurchaseCounter : MonoBehaviour
    {
        public static PurchaseCounter Instance;
        public const float Reach = 1.8f;
        public float radius = Reach;

        void OnEnable() { Instance = this; }
        void OnDisable() { if (Instance == this) Instance = null; }

        public bool InRange(Vector3 p) { return Art.FlatDistance(p, transform.position) <= radius; }

        public void TryBuy(CrewMember crew)
        {
            ProductDef p = GameConfig.AllProducts[Mathf.Clamp(crew.shopIndex, 0, GameConfig.AllProducts.Length - 1)];
            if (crew.money < p.price)
            {
                Sfx.Play(SfxId.Error);
                crew.FlashError("Not enough money for " + p.name + " ($" + p.price + ")");
                return;
            }
            crew.money -= p.price;
            GameManager gm = GameManager.Instance;
            if (gm != null) gm.AddSales(p.price);
            Sfx.Play(SfxId.Cash);
            crew.ReceiveProduct(p);
        }
    }
}
