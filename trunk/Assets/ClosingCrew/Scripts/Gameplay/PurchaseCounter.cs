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

        /// <summary>Products, then HIRE CREW MEMBER as the last entry (Q / next cycles through them).</summary>
        public static int Entries { get { return GameConfig.AllProducts.Length + 1; } }
        public static bool IsHireEntry(int shopIndex) { return shopIndex == GameConfig.AllProducts.Length; }

        public void TryBuy(CrewMember crew)
        {
            if (IsHireEntry(crew.shopIndex))
            {
                GameManager g = GameManager.Instance;
                if (g != null) g.TryHire(crew);
                return;
            }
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
