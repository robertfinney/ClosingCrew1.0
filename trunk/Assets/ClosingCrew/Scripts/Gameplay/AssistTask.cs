using UnityEngine;

namespace ClosingCrew
{
    /// <summary>"Assist Customers": a confused customer needs help finding a product.</summary>
    public class AssistTask : TaskZone
    {
        public Customer customer;

        public override bool IsAvailable { get { return !completed && customer != null && customer.NeedsHelp; } }

        protected override void OnCompleted(CrewMember crew)
        {
            if (customer != null) customer.Assisted();
            Destroy(gameObject);
        }
    }
}
