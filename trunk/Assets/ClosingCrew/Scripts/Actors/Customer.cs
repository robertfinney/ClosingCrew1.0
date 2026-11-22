using System.Collections.Generic;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// Shoppers are "woefully ignorant to the dangers" (GDD rule 3): they keep shopping no matter what.
    /// Walk in, take products from stocked shelves, queue at a checkout lane, pay, leave.
    /// </summary>
    public class Customer : MonoBehaviour
    {
        public static readonly List<Customer> All = new List<Customer>();

        enum State { ToShelf, Picking, NeedHelp, ToCheckout, Queued, Leaving, Abducted, Dead }

        State state;
        NavMover mover;
        Health health;
        ProductContainer target;
        Vector3 shelfSpot;
        CheckoutLane lane;
        Vector3 exitPoint;
        Vector3 entryPoint;
        bool entered;
        float timer;
        int shelvesToVisit;
        int emptyVisits;
        AssistTask assist;
        Transform basketVisual;
        public readonly List<ProductDef> basket = new List<ProductDef>();
        /// <summary>The shirt and skin colours rolled at spawn (sent to LAN clients).</summary>
        public int shirt, skin;

        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }

        public bool IsDead { get { return state == State.Dead || health == null || health.IsDead; } }
        public bool NeedsHelp { get { return state == State.NeedHelp; } }
        public bool HasItems { get { return basket.Count > 0 && state != State.Dead && state != State.Abducted; } }
        public bool IsAbductable { get { return state != State.Dead && state != State.Abducted; } }

        public int BasketTotal
        {
            get
            {
                int t = 0;
                for (int i = 0; i < basket.Count; i++) t += basket[i].price;
                return t;
            }
        }

        public bool HasLiquor
        {
            get
            {
                for (int i = 0; i < basket.Count; i++) if (basket[i].liquor) return true;
                return false;
            }
        }

        public bool AtQueueSpot
        {
            get { return state == State.Queued && lane != null && lane.queue.Count > 0 && lane.queue[0] == this && mover.Near(lane.QueuePosition(this), 1.4f); }
        }

        /// <param name="shirtIndex">A LAN client passes the host's rolled colours; -1 rolls them (as before).</param>
        public static Customer Spawn(Transform parent, Vector3 position, Vector3 entry, Vector3 exit, int shirtIndex = -1, int skinIndex = -1)
        {
            GameObject go = Art.Empty("Customer", parent, position);
            Color[] shirts = { new Color(0.4f, 0.3f, 0.3f), new Color(0.25f, 0.3f, 0.4f), new Color(0.35f, 0.35f, 0.25f), new Color(0.5f, 0.4f, 0.3f), new Color(0.3f, 0.25f, 0.35f) };
            Transform visual = Art.Empty("Visual", go.transform, position).transform;
            int si = shirtIndex >= 0 ? shirtIndex % shirts.Length : Random.Range(0, shirts.Length);
            Art.Prim(PrimitiveType.Capsule, "Body", visual, new Vector3(0f, 0.85f, 0f), new Vector3(0.7f, 0.65f, 0.6f), shirts[si], false);
            int ki = skinIndex >= 0 ? skinIndex % CrewDetails.SkinColors.Length : Random.Range(0, CrewDetails.SkinColors.Length);
            Art.Prim(PrimitiveType.Sphere, "Head", visual, new Vector3(0f, 1.6f, 0f), new Vector3(0.45f, 0.45f, 0.45f), CrewDetails.SkinColors[ki], false);
            Customer c = go.AddComponent<Customer>();
            c.shirt = si;
            c.skin = ki;
            c.basketVisual = Art.Box("Basket", visual, new Vector3(0.4f, 0.7f, 0.2f), new Vector3(0.35f, 0.25f, 0.45f), Art.DeepRed, false).transform;
            c.basketVisual.gameObject.SetActive(false);
            c.health = go.AddComponent<Health>();
            c.health.team = Team.Customer;
            c.health.visual = visual;
            c.health.Init(4f);
            c.health.Died += c.OnDied;
            c.mover = go.AddComponent<NavMover>();
            c.mover.Init(Random.Range(2.4f, 3.2f));
            c.entryPoint = entry;
            c.exitPoint = exit;
            c.shelvesToVisit = Random.Range(1, 4);
            c.ChooseShelf();
            BlobShadow.Attach(c.transform, 1.0f); // Style Guide item t: soft contact shadow
            return c;
        }

        void ChooseShelf()
        {
            List<ProductContainer> list = ProductContainer.Containers;
            target = null;
            if (list.Count == 0) { state = State.Leaving; return; }
            // Prefer stocked shelves.
            int start = Random.Range(0, list.Count);
            for (int i = 0; i < list.Count; i++)
            {
                ProductContainer c = list[(start + i) % list.Count];
                if (c != null && c.stock > 0) { target = c; break; }
            }
            if (target == null) target = list[start];
            shelfSpot = target.BrowseSpot();
            state = State.ToShelf;
        }

        void Update()
        {
            if (!Net.Simulates) return; // LAN client: position and state come from the host
            if (state == State.Dead) return;
            if (state == State.Abducted)
            {
                transform.position += Vector3.up * 5f * Time.deltaTime;
                transform.Rotate(0f, 360f * Time.deltaTime, 0f);
                if (transform.position.y > 12f) Destroy(gameObject);
                return;
            }

            GameManager gm = GameManager.Instance;
            bool closing = gm != null && gm.Phase == DayPhase.Closing;
            if (closing && (state == State.ToShelf || state == State.Picking || state == State.NeedHelp))
                FinishShopping();

            // Enter through the front door before heading anywhere inside.
            if (!entered && state != State.Leaving)
            {
                mover.MoveTo(entryPoint);
                if (mover.Near(entryPoint, 1.2f)) entered = true;
                return;
            }

            switch (state)
            {
                case State.ToShelf:
                    if (target == null) { ChooseShelf(); break; }
                    mover.MoveTo(shelfSpot);
                    if (mover.Near(shelfSpot, 0.8f)) { state = State.Picking; timer = 1.2f; mover.Stop(); }
                    break;
                case State.Picking:
                    timer -= Time.deltaTime;
                    if (target != null) mover.Face(target.transform.position);
                    if (timer <= 0f)
                    {
                        int want = Random.Range(1, 3);
                        int got = 0;
                        for (int i = 0; i < want; i++)
                        {
                            ProductDef p;
                            if (target != null && target.TakeUnit(out p)) { basket.Add(p); got++; }
                        }
                        if (got == 0)
                        {
                            emptyVisits++;
                            if (Random.value < 0.35f) { BeginNeedHelp(); break; }
                        }
                        shelvesToVisit--;
                        if (shelvesToVisit > 0 && emptyVisits < 3) ChooseShelf();
                        else FinishShopping();
                    }
                    break;
                case State.NeedHelp:
                    timer -= Time.deltaTime;
                    mover.Stop();
                    if (timer <= 0f) { ClearAssist(); FinishShopping(); }
                    break;
                case State.ToCheckout:
                case State.Queued:
                    if (lane == null) { FinishShopping(); break; }
                    Vector3 q = lane.QueuePosition(this);
                    mover.MoveTo(q);
                    if (state == State.ToCheckout && mover.Near(q, 2f)) state = State.Queued;
                    break;
                case State.Leaving:
                    mover.MoveTo(exitPoint);
                    if (mover.Near(exitPoint, 1.5f)) Destroy(gameObject);
                    break;
            }
            if (basketVisual != null) basketVisual.gameObject.SetActive(basket.Count > 0);
        }

        void BeginNeedHelp()
        {
            state = State.NeedHelp;
            timer = 15f;
            assist = AssistTask.Create(this);
        }

        void ClearAssist()
        {
            if (assist != null) Destroy(assist.gameObject);
            assist = null;
        }

        /// <summary>Called by AssistTask: crew helped them find a product from the back.</summary>
        public void Assisted()
        {
            assist = null;
            basket.Add(GameConfig.AllProducts[Random.Range(0, GameConfig.AllProducts.Length)]);
            GameManager.Post("Customer assisted.");
            FinishShopping();
        }

        void FinishShopping()
        {
            ClearAssist();
            if (basket.Count == 0 || CheckoutLane.Lanes.Count == 0)
            {
                state = State.Leaving;
                entered = true;
                return;
            }
            CheckoutLane best = null;
            for (int i = 0; i < CheckoutLane.Lanes.Count; i++)
            {
                CheckoutLane l = CheckoutLane.Lanes[i];
                if (l == null) continue;
                if (best == null || l.queue.Count < best.queue.Count) best = l;
            }
            lane = best;
            if (lane != null) lane.Enqueue(this);
            state = State.ToCheckout;
        }

        public void CheckedOut()
        {
            basket.Clear();
            lane = null;
            state = State.Leaving;
            entered = true;
        }

        public void Abduct()
        {
            if (!IsAbductable) return;
            if (lane != null) lane.Remove(this);
            lane = null;
            basket.Clear();
            ClearAssist();
            mover.Disable();
            state = State.Abducted;
            GameManager.Post("A customer was beamed up by the alien ship!");
        }

        // ---------------------------------------------------------------- LAN

        public byte NetState { get { return (byte)state; } }
        public float NetHealth { get { return health != null ? health.current : 0f; } }

        /// <summary>LAN client: the host's state for this customer (basket, dead or abducted).</summary>
        public void ApplyNet(byte netState, List<ProductDef> items, float currentHealth)
        {
            State s = (State)netState;
            basket.Clear();
            basket.AddRange(items);
            if (basketVisual != null) basketVisual.gameObject.SetActive(basket.Count > 0 && s != State.Dead);
            if (health != null) health.SetReplicated(currentHealth, health.max, 0f, false);
            if (s == State.Dead && state != State.Dead) LieDown();
            state = s;
        }

        void LieDown()
        {
            if (mover != null) mover.Disable();
            if (health != null && health.visual != null)
            {
                health.visual.localScale = Vector3.one;
                health.visual.localRotation = Quaternion.Euler(90f, 0f, 0f);
                health.visual.localPosition = new Vector3(0f, 0.3f, 0f);
            }
        }

        void OnDied(Health h, CrewMember killer)
        {
            if (lane != null) lane.Remove(this);
            lane = null;
            basket.Clear();
            ClearAssist();
            state = State.Dead;
            LieDown();
            Sfx.Play(SfxId.Death, 0.6f);
            Destroy(gameObject, 4f);
        }
    }
}
