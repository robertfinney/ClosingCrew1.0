using UnityEngine;

namespace ClosingCrew
{
    /// <summary>"Assist Customers": a confused customer needs help finding a product.</summary>
    public class AssistTask : TaskZone
    {
        public const float AssistTime = 1.5f;
        public const float AssistRadius = 1.8f;

        public Customer customer;

        public override bool IsAvailable { get { return !completed && customer != null && customer.NeedsHelp; } }

        /// <summary>The "Assist customer" task a customer who can't find their product waits at.</summary>
        public static AssistTask Create(Customer c)
        {
            GameObject go = Art.Empty("AssistTask", c.transform, c.transform.position);
            AssistTask a = go.AddComponent<AssistTask>();
            a.customer = c;
            a.label = "Assist customer";
            a.kind = "assist";
            a.duration = AssistTime;
            a.radius = AssistRadius;
            return a;
        }

        protected override void OnCompleted(CrewMember crew)
        {
            if (customer != null) customer.Assisted();
            Destroy(gameObject);
        }
    }
}
