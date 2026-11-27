using UnityEngine;

namespace ClosingCrew
{
    /// <summary>"Share Expired Products": pulling expired stock gives the crew member a free product.</summary>
    public class ExpiredProductTask : TaskZone
    {
        protected override void OnCompleted(CrewMember crew)
        {
            base.OnCompleted(crew);
            if (crew != null)
            {
                ProductDef p = GameConfig.AllProducts[Random.Range(0, GameConfig.ExpiredProductPool)];
                crew.ReceiveProduct(p);
                GameManager.Post(crew.DisplayName + " shared an expired " + p.name + ".");
            }
        }
    }
}
