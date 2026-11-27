using System.Collections.Generic;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// "Checkout Customers" and "Check IDs for Liquor Sales": a crew member standing at the register
    /// rings up the customer at the front of the queue. Sales go to the work day's current sales.
    /// </summary>
    public class CheckoutLane : TaskZone
    {
        public static readonly List<CheckoutLane> Lanes = new List<CheckoutLane>();
        public const float CheckoutTime = 1.5f;
        public const float LiquorCheckoutTime = 3f; // ID check

        public Vector3 queueStart;
        public Vector3 queueStep = new Vector3(0f, 0f, 1.2f);
        public readonly List<Customer> queue = new List<Customer>();

        Customer currentHead;

        protected override void OnEnable() { base.OnEnable(); Lanes.Add(this); }
        protected override void OnDisable() { base.OnDisable(); Lanes.Remove(this); }

        Customer Head
        {
            get
            {
                queue.RemoveAll(c => c == null || c.IsDead);
                return queue.Count > 0 ? queue[0] : null;
            }
        }

        public override bool IsAvailable
        {
            get
            {
                Customer h = Head;
                return h != null && h.AtQueueSpot;
            }
        }

        public override string Label
        {
            get
            {
                Customer h = Head;
                if (h == null) return "Register";
                return h.HasLiquor ? "Check ID + checkout ($" + h.BasketTotal + ")" : "Checkout customer ($" + h.BasketTotal + ")";
            }
        }

        public Vector3 QueuePosition(Customer c)
        {
            int i = queue.IndexOf(c);
            if (i < 0) i = queue.Count;
            return queueStart + queueStep * i;
        }

        public void Enqueue(Customer c)
        {
            if (!queue.Contains(c)) queue.Add(c);
        }

        public void Remove(Customer c)
        {
            queue.Remove(c);
        }

        void Update()
        {
            if (!Net.Simulates) return; // LAN client: lane progress comes from the host
            Customer h = Head;
            if (h != currentHead)
            {
                currentHead = h;
                progress = 0f;
                if (h != null) duration = h.HasLiquor ? LiquorCheckoutTime : CheckoutTime;
            }
        }

        protected override void OnCompleted(CrewMember crew)
        {
            Customer h = Head;
            if (h == null) return;
            int total = h.BasketTotal;
            GameManager gm = GameManager.Instance;
            if (gm != null) gm.AddSales(total);
            Sfx.Play(SfxId.Cash, 0.8f);
            if (h.HasLiquor) GameManager.Post("ID checked. Liquor sale approved.");
            queue.Remove(h);
            h.CheckedOut();
        }
    }
}
