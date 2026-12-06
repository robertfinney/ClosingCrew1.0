using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ClosingCrew
{
    /// <summary>
    /// Shoppers are "woefully ignorant to the dangers" (GDD rule 3): they keep shopping no matter what.
    /// Walk in, take products from stocked shelves, queue at a checkout lane, pay, leave.
    /// </summary>
    public class Customer : MonoBehaviour
    {
        public static readonly List<Customer> All = new List<Customer>();

        public const float MaxHealth = 4f;
        public const float SpeedMin = 2.4f, SpeedMax = 3.2f;
        public const int ShelvesMin = 1, ShelvesMax = 3;       // shelves visited per trip
        public const float PickTime = 1.2f;                    // at each shelf
        public const int ItemsPerShelfMin = 1, ItemsPerShelfMax = 2;
        public const float HelpChance = 0.35f;                 // asks for help after finding a shelf empty
        public const float HelpWait = 15f;                     // then gives up and checks out with what they have
        public const int MaxEmptyShelves = 3;                  // stops shopping after this many empty shelves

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
        /// <summary>The 2D hand basket (Item Generator Pipeline), or null when the basket is today's red box.</summary>
        SpriteRenderer basketSprite;
        /// <summary>The basket's billboard, and the body rig whose facing it mirrors (LEV-33 N2).</summary>
        ItemCard basketCard;
        CharacterRig basketRig;
        /// <summary>The first basket products peeking over the rim (D7 / I9), children of the basket card; null until used.</summary>
        readonly SpriteRenderer[] peeks = new SpriteRenderer[PeekSlots];
        public readonly List<ProductDef> basket = new List<ProductDef>();
        /// <summary>Each basket product's cosmetic variant (1-3), in step with <see cref="basket"/>.</summary>
        public readonly List<byte> basketVariants = new List<byte>();
        /// <summary>The shirt and skin colours rolled at spawn (sent to LAN clients).</summary>
        public int shirt, skin;

        /// <summary>Screen offset of the customer's right fist from their feet (world units), measured on the Enemy1 rig.</summary>
        public static readonly Vector2 Fist = new Vector2(0.23f, 0.83f);
        /// <summary>Where the basket's base hangs: under the fist, dropped by the handle height so the handle's peak sits
        /// in the fist (a little above its centre, so the fingers close over the wire).</summary>
        public static readonly Vector2 BasketHand = new Vector2(Fist.x, Fist.y + 0.03f - ItemCatalog.BasketHandleHeight);
        /// <summary>The basket card's slide toward the camera: past the body card's 0.5 so it is drawn over the body.</summary>
        public const float BasketBias = 0.6f;

        /// <summary>How many of the basket's products peek out of it (D7 / I9).</summary>
        public const int PeekSlots = 2;
        /// <summary>Peeking products in the basket card's sprite space (world units at size 1, before the card's pitch
        /// stretch), so they follow the hand and are never mirrored with the shopper's facing. One art unit of
        /// generate_item_parts.py basket() is BasketHandleHeight / 78.</summary>
        static readonly float[] PeekX = { -0.08f, 0.08f };
        /// <summary>The top of the basket's back wall (art y -54): at least half of each product shows above it.</summary>
        static readonly float PeekRim = ItemCatalog.BasketHandleHeight * 54f / 78f;
        /// <summary>The highest a product's sprite top reaches (a little above the handle's peak, 0.468, like bottles
        /// sticking out of a real basket) and the tallest a
        /// peeking product is drawn, so a bottle and a box both fit between the floor and the handle.</summary>
        const float PeekTop = 0.58f, PeekHeight = 0.36f;
        /// <summary>A peeking product's size against its shelf sprite (shrunk further when it would be taller than
        /// <see cref="PeekHeight"/>), and the share of it shown above the back wall: the front wall and the dark inside
        /// of the back wall hide everything below the rim, so the product is raised until this much clears it.</summary>
        const float PeekSize = 0.85f, PeekShown = 0.65f;

        /// <summary>The basket's sprite renderer (null when drawn as the old box).</summary>
        public SpriteRenderer BasketSprite { get { return basketSprite; } }

        /// <summary>A shopper holds a basket from spawn until they pay, give up or die.</summary>
        static bool HoldsBasket(State s)
        {
            return s == State.ToShelf || s == State.Picking || s == State.NeedHelp || s == State.ToCheckout || s == State.Queued;
        }

        /// <summary>
        /// Shows the basket. The 2D basket is held while shopping (basket_empty until something is in it); the old
        /// box fallback only shows when it holds something, as before.
        /// </summary>
        void RefreshBasket(State s)
        {
            if (basketVisual == null) return;
            bool show = basketSprite != null
                ? HoldsBasket(s) || (basket.Count > 0 && s != State.Dead && s != State.Abducted)
                : basket.Count > 0 && s != State.Dead;
            if (basketVisual.gameObject.activeSelf != show) basketVisual.gameObject.SetActive(show);
            if (show && basketSprite != null)
            {
                // The real products peek out of the empty (open) basket; the full sprite's drawn tops are only the
                // fallback when no product has art.
                int peeking = RefreshPeeks();
                Sprite want = ItemSprites.Basket(basket.Count == 0 || peeking > 0);
                if (want != null && basketSprite.sprite != want) basketSprite.sprite = want;
            }
        }

        int shownBasket = -1;

        /// <summary>A cheap fingerprint of the basket's first products and their variants (the ones that can show).</summary>
        int BasketSignature()
        {
            int h = basket.Count;
            for (int i = 0; i < basket.Count && i < PeekSlots; i++)
                h = h * 31 + (basket[i] != null ? basket[i].GetHashCode() : 0) * 7 + BasketVariant(i);
            return h;
        }

        /// <summary>Shows the first <see cref="PeekSlots"/> products (their world sprite in their variant) behind the
        /// basket's front, the rest of each hidden by its walls. Returns how many show.</summary>
        int RefreshPeeks()
        {
            int shown = 0;
            for (int i = 0; i < PeekSlots; i++)
            {
                Sprite s = i < basket.Count ? PeekArt(basket[i], BasketVariant(i)) : null;
                SpriteRenderer r = peeks[i];
                if (s == null)
                {
                    if (r != null && r.gameObject.activeSelf) r.gameObject.SetActive(false);
                    continue;
                }
                shown++;
                if (r == null)
                {
                    GameObject go = new GameObject("Peek" + i);
                    go.transform.SetParent(basketSprite.transform, false);
                    r = peeks[i] = go.AddComponent<SpriteRenderer>();
                    r.sharedMaterial = basketSprite.sharedMaterial;
                    r.sortingOrder = basketSprite.sortingOrder - 1; // behind the basket, inside its SortingGroup
                }
                if (r.sprite == s && r.gameObject.activeSelf) continue;
                r.sprite = s;
                float h = s.bounds.size.y;
                float size = h > 0f ? Mathf.Min(PeekSize, PeekHeight / h) : PeekSize;
                float top = Mathf.Min(PeekTop - 0.03f * i, PeekRim + h * size * PeekShown);
                r.transform.localScale = new Vector3(size, size, size);
                r.transform.localPosition = new Vector3(PeekX[i], top - h * size - s.bounds.min.y * size, 0f);
                r.gameObject.SetActive(true);
            }
            return shown;
        }

        static Sprite PeekArt(ProductDef p, byte variant)
        {
            Sprite s = ItemSprites.World(p, variant);
            return s != null ? s : ItemSprites.Icon(p, variant);
        }

        /// <summary>Basket product i's peeking sprite, or null when slot i shows nothing.</summary>
        public SpriteRenderer PeekSprite(int i)
        {
            SpriteRenderer r = i >= 0 && i < PeekSlots ? peeks[i] : null;
            return r != null && r.gameObject.activeSelf ? r : null;
        }

        /// <summary>The cosmetic variant of basket item i (0 when unknown).</summary>
        public byte BasketVariant(int i) { return i >= 0 && i < basketVariants.Count ? basketVariants[i] : ItemSprites.NoVariant; }

        void AddToBasket(ProductDef p, byte variant)
        {
            basket.Add(p);
            basketVariants.Add(variant);
        }

        void ClearBasket()
        {
            basket.Clear();
            basketVariants.Clear();
        }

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

        /// <summary>The customer's sprite body (a friendly NPC on the crew rig), or null on the primitive fallback.</summary>
        public EnemyController Body { get; private set; }
        /// <summary>The look drawn from the customer's seed (identical on the host and LAN clients).</summary>
        public EnemyAppearance Look { get; private set; }

        /// <summary>Clean, light shirt colours that set customers apart from the dark, ragged mob (Style Guide item e) and
        /// from the crew: every one is at least 40 degrees of hue from the crew red #8A1A14, so none darkens toward it
        /// (Juice2 A11: sand, wheat, sage, teal, lavender, bone, sky, straw).</summary>
        public static readonly Color[] CleanShirts =
        {
            Hex(0xC9B98A), Hex(0xD9C27A), Hex(0xA8B07A), Hex(0x7FA3A8),
            Hex(0x9C8FB0), Hex(0xE2DCC4), Hex(0x8FB0C8), Hex(0xB8AC7A),
        };

        static Color Hex(int rgb) { return new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f); }

        /// <summary>Per-customer build (Juice2 A44): height and width multipliers on the sprite body, drawn from the
        /// look's seed so the host and LAN clients agree.</summary>
        public const float HeightMin = 0.92f, HeightMax = 1.08f, WidthMin = 0.9f, WidthMax = 1.15f;

        /// <summary>
        /// A friendly customer (Style Guide Agent item e): a random human on the crew rig, with a random body, skin, eyes,
        /// hair and facial hair, and clean NPC clothes in a bright shirt colour. Never torn, armed or masked like enemy
        /// humans. The generated sprite body faces and animates by the direction it moves, exactly like the crew and the
        /// enemies. shirtIndex and skinIndex (0-255 each) are the look's seed. A LAN client passes the host's values, so
        /// the customer looks the same on every PC. -1 rolls them.
        /// </summary>
        public static Customer Spawn(Transform parent, Vector3 position, Vector3 entry, Vector3 exit, int shirtIndex = -1, int skinIndex = -1)
        {
            int si = shirtIndex >= 0 ? shirtIndex & 255 : Random.Range(0, 256);
            int ki = skinIndex >= 0 ? skinIndex & 255 : Random.Range(0, 256);
            System.Random rng = new System.Random(si * 256 + ki + 911);
            EnemyAppearance look;
            float width;
            EnemyController body = SpawnBody(parent, position, rng, out look, out width);
            GameObject go;
            Transform visual = null;
            if (body != null)
            {
                go = body.gameObject;
                go.name = "Customer";
            }
            else
            {
                // No generated bodies (prefab set missing): the old primitive customer.
                go = Art.Empty("Customer", parent, position);
                Color[] shirts = { new Color(0.4f, 0.3f, 0.3f), new Color(0.25f, 0.3f, 0.4f), new Color(0.35f, 0.35f, 0.25f), new Color(0.5f, 0.4f, 0.3f), new Color(0.3f, 0.25f, 0.35f) };
                visual = Art.Empty("Visual", go.transform, position).transform;
                Art.Prim(PrimitiveType.Capsule, "Body", visual, new Vector3(0f, 0.85f, 0f), new Vector3(0.7f, 0.65f, 0.6f), shirts[si % shirts.Length], false);
                Art.Prim(PrimitiveType.Sphere, "Head", visual, new Vector3(0f, 1.6f, 0f), new Vector3(0.45f, 0.45f, 0.45f), CrewDetails.SkinColors[ki % CrewDetails.SkinColors.Length], false);
            }
            Customer c = go.AddComponent<Customer>();
            c.shirt = si;
            c.skin = ki;
            c.Body = body;
            c.Look = look;
            Sprite basketArt = ItemSprites.Basket(true);
            if (basketArt != null)
            {
                // Held at the hand on the screen-right side, in front of the body card (it slides up to 0.5 toward the camera).
                c.basketSprite = ItemSprites.Card("Basket", go.transform, Vector3.zero, basketArt, BasketBias);
                ItemCard card = c.basketSprite.GetComponent<ItemCard>();
                // Sorts the basket and its peeking products as one card, the products always behind the basket's front.
                c.basketSprite.gameObject.AddComponent<SortingGroup>();
                card.followScreen = true;
                card.screenOffset = BasketHand;
                card.Place();
                c.basketCard = card;
                c.basketRig = go.GetComponentInChildren<CharacterRig>();
                c.basketVisual = c.basketSprite.transform;
            }
            else c.basketVisual = Art.Box("Basket", go.transform, new Vector3(0.42f, 0.72f, 0.12f), new Vector3(0.36f, 0.24f, 0.44f), Art.DeepRed, false).transform;
            c.basketVisual.gameObject.SetActive(false);
            c.health = go.GetComponent<Health>();
            if (c.health == null) c.health = go.AddComponent<Health>();
            c.health.team = Team.Customer;
            c.health.visual = visual;
            c.health.Init(MaxHealth);
            c.health.Died += c.OnDied;
            c.mover = go.AddComponent<NavMover>();
            c.mover.Init(Random.Range(SpeedMin, SpeedMax));
            if (body != null)
            {
                UnityEngine.AI.NavMeshAgent agent = go.GetComponent<UnityEngine.AI.NavMeshAgent>();
                if (agent != null) agent.updateRotation = false; // the sprite body faces by itself; keep the root upright
                body.SetMode(EnemyController.ControlMode.Puppet);
            }
            c.entryPoint = entry;
            c.exitPoint = exit;
            c.shelvesToVisit = Random.Range(ShelvesMin, ShelvesMax + 1);
            c.ChooseShelf();
            BlobShadow.Attach(c.transform, 1.0f * width); // Style Guide item t: soft contact shadow, as wide as the build (A44)
            return c;
        }

        static EnemyController SpawnBody(Transform parent, Vector3 position, System.Random rng, out EnemyAppearance look, out float width)
        {
            look = null;
            width = 1f;
            EnemyPrefabSet set = EnemyPrefabSet.Load();
            GameObject[] options = set != null ? set.mob : null;
            if (options == null || options.Length == 0) return null;
            GameObject prefab = options[rng.Next(options.Length)];
            if (prefab == null) return null;
            GameObject go = Instantiate(prefab, position, Quaternion.identity, parent);
            EnemyController body = go.GetComponent<EnemyController>();
            if (body == null || body.rig == null) { Destroy(go); return null; }
            look = FriendlyLook(rng);
            body.rig.ApplyLook(look);
            DressClean(body.rig, look, CleanShirts[rng.Next(CleanShirts.Length)]);
            // A44: a build of their own, drawn after the shirt so every earlier draw (and so the look) is unchanged. The
            // seed is the host's shirt/skin pair, so every PC rolls the same build. CharacterRig.Facing keeps |x|.
            float height = Mathf.Lerp(HeightMin, HeightMax, (float)rng.NextDouble());
            width = Mathf.Lerp(WidthMin, WidthMax, (float)rng.NextDouble());
            Transform card = body.rig.transform;
            Vector3 s = card.localScale;
            card.localScale = new Vector3(s.x * width, s.y * height, s.z);
            return body;
        }

        /// <summary>A random human in clean, everyday clothes: no tears, weapons, goggles or sunglasses.</summary>
        public static EnemyAppearance FriendlyLook(System.Random rng)
        {
            EnemyAppearance a = EnemyAppearance.RandomNpc(EnemyType.Human, rng);
            a.variant = "Customer";
            a.torn = false;
            a.weapon = EnemyWeapon.None;
            a.headGear = EnemyHeadGear.None;
            return a;
        }

        static readonly Dictionary<Color, Material> shirtMaterials = new Dictionary<Color, Material>();

        /// <summary>The shirt's parts (torso and sleeves; forearms for long sleeves) get a clean recolour material.</summary>
        static void DressClean(EnemyRig rig, EnemyAppearance look, Color tint)
        {
            Material m;
            if (!shirtMaterials.TryGetValue(tint, out m) || m == null)
            {
                Shader sh = Resources.Load<Shader>("ClosingCrewSpriteRecolor");
                if (sh == null) return;
                m = new Material(sh) { name = "Customer Shirt", hideFlags = HideFlags.DontSave };
                m.SetColor("_Tint", tint);
                shirtMaterials[tint] = m;
            }
            bool longSleeves = look.top == EnemyTop.LongSleeve || look.top == EnemyTop.Hoodie;
            foreach (string slot in longSleeves
                ? new[] { "Torso", "Sleeve_L", "Sleeve_R", "Forearm_L", "Forearm_R" }
                : new[] { "Torso", "Sleeve_L", "Sleeve_R" })
            {
                SpriteRenderer r = rig.Part(slot);
                if (r != null) r.sharedMaterial = m;
            }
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

        /// <summary>
        /// Keeps the basket in the right fist when the body mirrors: a shopper facing screen-left carries it on the
        /// screen-left side (LEV-33 N2). Runs on every peer, since facing is derived locally from movement.
        /// </summary>
        void LateUpdate()
        {
            if (basketCard == null) return;
            // Products can be added or removed without a state change (picking, LAN sync, staging): refresh the
            // basket sprite and its peeking products whenever the contents change, on every peer.
            int sig = BasketSignature();
            if (sig != shownBasket) { shownBasket = sig; RefreshBasket(state); }
            float x = BasketHand.x * (basketRig != null ? basketRig.Facing : 1);
            if (basketCard.screenOffset.x != x)
            {
                basketCard.screenOffset = new Vector2(x, BasketHand.y);
                basketCard.Place();
            }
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
                    if (mover.Near(shelfSpot, 0.8f)) { state = State.Picking; timer = PickTime; mover.Stop(); }
                    break;
                case State.Picking:
                    timer -= Time.deltaTime;
                    if (target != null) mover.Face(target.transform.position);
                    if (timer <= 0f)
                    {
                        int want = Random.Range(ItemsPerShelfMin, ItemsPerShelfMax + 1);
                        int got = 0;
                        for (int i = 0; i < want; i++)
                        {
                            ProductDef p;
                            byte v;
                            if (target != null && target.TakeUnit(out p, out v)) { AddToBasket(p, v); got++; }
                        }
                        if (got == 0)
                        {
                            emptyVisits++;
                            if (Random.value < HelpChance) { BeginNeedHelp(); break; }
                        }
                        shelvesToVisit--;
                        if (shelvesToVisit > 0 && emptyVisits < MaxEmptyShelves) ChooseShelf();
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
                    // From work day 3, customers stuck in a long checkout queue give up and walk out without paying.
                    float patience = Difficulty.CheckoutPatience(Difficulty.Day);
                    queueTime += Time.deltaTime;
                    if (patience > 0f && queueTime > patience)
                    {
                        lane.queue.Remove(this);
                        lane = null;
                        ClearBasket();
                        state = State.Leaving;
                        entered = true;
                        GameManager.Post("A customer got tired of waiting at checkout and walked out!");
                        break;
                    }
                    Vector3 q = lane.QueuePosition(this);
                    mover.MoveTo(q);
                    if (state == State.ToCheckout && mover.Near(q, 2f)) state = State.Queued;
                    break;
                case State.Leaving:
                    mover.MoveTo(exitPoint);
                    if (mover.Near(exitPoint, 1.5f)) Destroy(gameObject);
                    break;
            }
            RefreshBasket(state);
        }

        float queueTime;

        void BeginNeedHelp()
        {
            state = State.NeedHelp;
            timer = Difficulty.HelpWait(Difficulty.Day); // later days: less patient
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
            AddToBasket(GameConfig.AllProducts[Random.Range(0, GameConfig.AllProducts.Length)], ItemSprites.RollVariant());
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
            ClearBasket();
            lane = null;
            state = State.Leaving;
            entered = true;
            RefreshBasket(state);
        }

        public void Abduct()
        {
            if (!IsAbductable) return;
            if (lane != null) lane.Remove(this);
            lane = null;
            ClearBasket();
            ClearAssist();
            mover.Disable();
            state = State.Abducted;
            RefreshBasket(state);
            GameManager.Post("A customer was beamed up by the alien ship!");
        }

        // ---------------------------------------------------------------- LAN

        public byte NetState { get { return (byte)state; } }
        public float NetHealth { get { return health != null ? health.current : 0f; } }

        /// <summary>LAN client: the host's state for this customer (basket, dead or abducted).</summary>
        /// <param name="variants">Each item's variant, in step with items (null: not sent).</param>
        public void ApplyNet(byte netState, List<ProductDef> items, float currentHealth, List<byte> variants = null)
        {
            State s = (State)netState;
            ClearBasket();
            for (int i = 0; i < items.Count; i++) AddToBasket(items[i], variants != null && i < variants.Count ? variants[i] : ItemSprites.NoVariant);
            RefreshBasket(s);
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
            ClearBasket();
            ClearAssist();
            state = State.Dead;
            RefreshBasket(state);
            LieDown();
            Sfx.Play(SfxId.Death, 0.6f);
            Destroy(gameObject, 4f);
        }
    }
}
