using System.Collections.Generic;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// A playable crew member. GDD agency: idle, 8-axis movement, attack, dodge, proximity-triggered
    /// actions, pickup/equip (E), use item (1-3; hold to throw a throwable product). Gains XP from kills and
    /// levels up (Health, Movement Speed).
    /// </summary>
    public class CrewMember : MonoBehaviour
    {
        public int slot;
        public PlayerInputSource input;
        public Health health;
        public bool frozen;

        // Inventory
        public readonly List<WeaponDef> weapons = new List<WeaponDef>();
        public int weaponIndex;
        public ArmorDef armor;
        public readonly ProductDef[] items = new ProductDef[3];
        public int money;
        public int shopIndex;

        // Progression
        public int level = 1;
        public int xp;
        public float baseSpeed = GameConfig.CrewBaseSpeed;
        public string levelUpText;
        public float levelUpUntil;

        // Carrying
        public ProductBox carriedBox;
        public int carriedCardboard;
        public ShoppingCart pushedCart;

        // Feedback
        public string errorText;
        public float errorUntil;
        public TaskZone currentTask;

        CharacterController cc;
        /// <summary>The generated crew sprite body (null on the prototype's primitive look).</summary>
        public CrewBody Body { get; private set; }
        /// <summary>Raised for one-shot actions the body animates ("Pickup", "UseItem").</summary>
        public event System.Action<CrewMember, string> Acted;
        Transform visual;
        Transform weaponPivot;
        Transform carryPoint;
        GameObject weaponModel;
        GameObject armorModel;
        GameObject cardboardModel;
        Vector3 facing = Vector3.forward;
        float verticalVelocity;
        float attackCooldown;
        float swingTimer;
        float dodgeTimer;
        float dodgeCooldown;
        Vector3 dodgeDir;
        float speedBonus;
        float speedBonusUntil;
        readonly float[] itemHold = { -1f, -1f, -1f }; // seconds an item key has been held; -1 = not holding

        public Vector3 Facing { get { return facing; } }
        /// <summary>True during a melee swing (enemies read it to evade follow-up swings).</summary>
        public bool IsSwinging { get { return swingTimer > 0f; } }
        public bool IsDodging { get { return dodgeTimer > 0f; } }
        public bool IsAlive { get { return health != null && !health.IsDead; } }
        public string DisplayName { get { return "P" + (slot + 1); } }
        public WeaponDef CurrentWeapon { get { return weapons.Count == 0 ? GameConfig.BoxCutter : weapons[Mathf.Clamp(weaponIndex, 0, weapons.Count - 1)]; } }
        public int XpToNext { get { return 3 + level * 3; } }
        public float MoveSpeed
        {
            get
            {
                float s = baseSpeed * (1f + (Time.time < speedBonusUntil ? speedBonus : 0f));
                if (carriedBox != null) s *= 0.9f;
                if (pushedCart != null) s *= 0.9f;
                return s;
            }
        }

        public static CrewMember Spawn(Transform parent, Vector3 position, int slot, PlayerInputSource input)
        {
            position.y = 0f;
            GameObject go = Art.Empty("Crew P" + (slot + 1), parent, position);
            CrewMember c = go.AddComponent<CrewMember>();
            c.slot = slot;
            c.input = input;
            CrewDetails details = SaveData.LoadDetails(slot);
            // The generated crew sprite (Character Generator Pipeline); the primitive look is the fallback.
            c.Body = CrewBody.Attach(c, slot, details);
            if (c.Body != null) c.carryPoint = Art.Empty("CarryPoint", go.transform, position + Vector3.up * 2.3f).transform;
            else c.visual = CrewLook.Build(go.transform, details, Art.SlotColors[slot % Art.SlotColors.Length], out c.weaponPivot, out c.carryPoint);
            c.cc = go.AddComponent<CharacterController>();
            c.cc.center = new Vector3(0f, 1f, 0f);
            c.cc.height = 2f;
            c.cc.radius = 0.4f;
            c.cc.stepOffset = 0.3f;
            c.health = go.AddComponent<Health>();
            c.health.team = Team.Crew;
            c.health.visual = c.visual;
            c.health.Init(GameConfig.CrewBaseHealth);
            c.health.Died += c.OnDied;
            c.money = SaveData.LoadMoney(slot);
            c.ResetGear();
            return c;
        }

        /// <summary>Every crew member starts with a box cutter as their default melee weapon.</summary>
        public void ResetGear()
        {
            weapons.Clear();
            weapons.Add(GameConfig.BoxCutter);
            weaponIndex = 0;
            armor = null;
            for (int i = 0; i < items.Length; i++) items[i] = null;
            RefreshEquipmentVisuals();
        }

        void Update()
        {
            if (!IsAlive || input == null) return;
            if (!Net.Simulates) return; // LAN client: the host moves every crew member
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.Paused) return;

            // Kill plane: walking off the ground would otherwise fall forever (and take carried boxes along).
            if (transform.position.y < -5f && gm.Layout != null) Teleport(gm.Layout.huddlePoint);

            if (frozen || gm.State != GameState.Playing)
            {
                ApplyGravityOnly();
                return;
            }

            float dt = Time.deltaTime;
            attackCooldown -= dt;
            dodgeCooldown -= dt;

            // Movement (camera-relative 8-axis)
            Vector3 move = CameraRig.ToWorld(input.Move);
            if (dodgeTimer > 0f)
            {
                dodgeTimer -= dt;
                Move(dodgeDir * MoveSpeed * 3f * dt);
                if (dodgeTimer <= 0f) health.invulnerable = false;
            }
            else
            {
                Move(move * MoveSpeed * dt);
                if (input.DodgePressed && dodgeCooldown <= 0f)
                {
                    dodgeDir = move.sqrMagnitude > 0.01f ? move.normalized : facing;
                    dodgeTimer = 0.2f;
                    dodgeCooldown = 0.8f;
                    health.invulnerable = true;
                    Sfx.Play(SfxId.Swing, 0.6f);
                }
            }

            // Facing: aim input wins, otherwise movement direction
            Vector3 aim;
            if (input.TryGetAim(transform.position, out aim)) facing = aim;
            else if (move.sqrMagnitude > 0.01f) facing = move.normalized;
            if (visual != null) visual.rotation = Quaternion.Slerp(visual.rotation, Quaternion.LookRotation(facing), 1f - Mathf.Exp(-20f * dt));

            // Weapon cycling: Q on keyboard (the mouse wheel zooms the camera), shoulder buttons on a gamepad.
            // At the service desk Q cycles the shop instead.
            PurchaseCounter counter = PurchaseCounter.Instance;
            bool atCounter = counter != null && counter.InRange(transform.position);
            int scroll = input.WeaponScroll;
            if (scroll == 0 && input.IsKeyboardMouse && !atCounter && input.ShopCyclePressed) scroll = 1;
            if (scroll != 0 && weapons.Count > 1)
            {
                weaponIndex = (weaponIndex + scroll + weapons.Count) % weapons.Count;
                RefreshEquipmentVisuals();
            }

            // Attack (drops a carried box instead of swinging)
            if (input.AttackHeld && attackCooldown <= 0f && dodgeTimer <= 0f)
            {
                if (carriedBox != null) DropBox();
                else Attack();
            }

            for (int i = 0; i < items.Length; i++)
                UpdateItemKey(i, input.ItemPressed(i), input.ItemHeld(i), dt);

            if (atCounter && input.ShopCyclePressed) shopIndex = (shopIndex + 1) % GameConfig.AllProducts.Length;
            if (input.InteractPressed)
            {
                if (atCounter && pushedCart == null) counter.TryBuy(this);
                else Interact();
            }

            AutoInteractions();
            WorkTasks(dt);
            AnimateSwing(dt);
        }

        void ApplyGravityOnly()
        {
            Move(Vector3.zero);
        }

        void Move(Vector3 horizontal)
        {
            if (cc == null || !cc.enabled) return;
            verticalVelocity = cc.isGrounded ? -1f : verticalVelocity - 20f * Time.deltaTime;
            cc.Move(horizontal + Vector3.up * verticalVelocity * Time.deltaTime);
        }

        public void Teleport(Vector3 p)
        {
            if (cc != null) cc.enabled = false;
            transform.position = p;
            verticalVelocity = 0f;
            if (cc != null) cc.enabled = true;
        }

        // ---------------------------------------------------------------- Combat

        void Attack()
        {
            WeaponDef w = CurrentWeapon;
            attackCooldown = w.cooldown;
            swingTimer = 0.15f;
            GameManager gm = GameManager.Instance;
            Transform world = gm != null ? gm.WorldRoot : null;
            if (w.ranged)
            {
                Projectile.Fire(world, transform.position + Vector3.up * 1f + facing * 0.6f, facing, w.damage, w.range, Team.Crew, this);
                Sfx.Play(SfxId.Shot, 0.7f);
                return;
            }
            Sfx.Play(SfxId.Swing, 0.5f);

            Hittable nearestObject = null;
            float nearestObjectD = float.MaxValue;
            float halfArc = w.arc * 0.5f;
            for (int i = Hittable.All.Count - 1; i >= 0; i--)
            {
                if (i >= Hittable.All.Count) continue;
                Hittable h = Hittable.All[i];
                if (h == null || h.gameObject == gameObject || !h.Targetable) continue;
                if (!GameConfig.CanHit(Team.Crew, h.team)) continue;
                Vector3 to = h.transform.position - transform.position;
                to.y = 0f;
                float d = to.magnitude;
                if (d > w.range + h.HitRadius) continue;
                if (d > 0.3f && Vector3.Angle(facing, to) > halfArc) continue;
                if (h.team == Team.Neutral)
                {
                    // Store objects (pallets / boxes): only the closest one per swing.
                    if (d < nearestObjectD) { nearestObjectD = d; nearestObject = h; }
                }
                else h.ReceiveHit(w.damage, Team.Crew, this);
            }
            if (nearestObject != null) nearestObject.ReceiveHit(w.damage, Team.Crew, this);
        }

        void AnimateSwing(float dt)
        {
            if (weaponPivot == null) return;
            if (swingTimer > 0f)
            {
                swingTimer -= dt;
                float t = 1f - Mathf.Clamp01(swingTimer / 0.15f);
                weaponPivot.localRotation = Quaternion.Euler(0f, Mathf.Lerp(-70f, 70f, t), 0f);
            }
            else weaponPivot.localRotation = Quaternion.identity;
        }

        public void GainXp(int amount)
        {
            if (!IsAlive) return;
            xp += amount;
            while (xp >= XpToNext)
            {
                xp -= XpToNext;
                float oldHp = health.max;
                float oldSpeed = baseSpeed;
                level++;
                health.max += 2f;
                health.Heal(2f);
                baseSpeed += 0.25f;
                levelUpText = DisplayName + " reached LEVEL " + level + "\nHealth " + oldHp + " -> " + health.max + "\nMove Speed " + oldSpeed.ToString("0.00") + " -> " + baseSpeed.ToString("0.00");
                levelUpUntil = Time.time + 3f;
                Sfx.Play(SfxId.LevelUp);
            }
        }

        void OnDied(Health h, CrewMember killer)
        {
            if (carriedBox != null) DropBox();
            DropCardboard();
            ReleaseCart();
            ResetGear(); // GDD: die and lose all gear
            for (int i = 0; i < itemHold.Length; i++) itemHold[i] = -1f;
            if (cc != null) cc.enabled = false; // the body no longer blocks corridors
            if (visual != null)
            {
                visual.localScale = Vector3.one;
                visual.rotation = Quaternion.LookRotation(facing) * Quaternion.Euler(-90f, 0f, 0f);
                visual.localPosition = new Vector3(0f, 0.35f, 0f);
            }
            Sfx.Play(SfxId.Death);
            GameManager.Post(DisplayName + " has died!");
        }

        // ---------------------------------------------------------------- Items

        public void ReceiveProduct(ProductDef p)
        {
            for (int i = 0; i < items.Length; i++)
            {
                if (items[i] == null)
                {
                    items[i] = p;
                    Sfx.Play(SfxId.Pickup, 0.6f);
                    return;
                }
            }
            Consume(p); // no empty slot: consumed immediately
        }

        /// <summary>
        /// One item key, one frame. Most products are used the moment the key goes down. A throwable product
        /// (Vodka) is drunk on a tap, and thrown at the aim point once the key is held for ThrowHoldTime.
        /// </summary>
        public void UpdateItemKey(int i, bool pressed, bool held, float dt)
        {
            if (i < 0 || i >= items.Length) return;
            if (pressed)
            {
                if (items[i] != null && items[i].throwable) itemHold[i] = 0f;
                else { UseItem(i); return; }
            }
            if (itemHold[i] < 0f) return;
            if (items[i] == null) { itemHold[i] = -1f; return; }
            if (held)
            {
                itemHold[i] += dt;
                if (itemHold[i] >= GameConfig.ThrowHoldTime)
                {
                    itemHold[i] = -1f;
                    ThrowItem(i, ThrowTarget());
                }
            }
            else
            {
                itemHold[i] = -1f;
                UseItem(i);
            }
        }

        /// <summary>0-1 while a throwable item key is held (the HUD fills the slot with it).</summary>
        public float ThrowCharge(int i)
        {
            if (i < 0 || i >= items.Length || itemHold[i] < 0f) return 0f;
            return Mathf.Clamp01(itemHold[i] / GameConfig.ThrowHoldTime);
        }

        public void UseItem(int i)
        {
            if (items[i] == null) return;
            ProductDef p = items[i];
            items[i] = null;
            itemHold[i] = -1f;
            Consume(p);
            if (Acted != null) Acted(this, "UseItem");
        }

        /// <summary>The mouse cursor's ground point, or straight ahead on a gamepad, kept within throwing range.</summary>
        Vector3 ThrowTarget()
        {
            Vector3 point;
            Vector3 to = facing * GameConfig.ThrowRange * 0.75f;
            if (input != null && input.TryGetAimPoint(transform.position, out point)) to = Art.Flat(point - transform.position);
            float d = Mathf.Clamp(to.magnitude, GameConfig.ThrowMinRange, GameConfig.ThrowRange);
            Vector3 dir = to.sqrMagnitude > 0.01f ? to.normalized : facing;
            return transform.position + dir * d;
        }

        /// <summary>Throws a throwable product from slot i at a ground point. False if the slot can't be thrown.</summary>
        public bool ThrowItem(int i, Vector3 target)
        {
            if (i < 0 || i >= items.Length || items[i] == null || !items[i].throwable) return false;
            ProductDef p = items[i];
            items[i] = null;
            itemHold[i] = -1f;
            Vector3 to = Art.Flat(target - transform.position);
            if (to.sqrMagnitude > 0.01f) facing = to.normalized;
            GameManager gm = GameManager.Instance;
            ThrownBottle.Throw(gm != null ? gm.WorldRoot : null, transform.position + facing * 0.6f, target, p, this);
            Sfx.Play(SfxId.Swing, 0.8f);
            if (Acted != null) Acted(this, "UseItem");
            GameManager.Post(DisplayName + " threw " + p.name + "!");
            return true;
        }

        void Consume(ProductDef p)
        {
            if (p.heal > 0f) health.Heal(p.heal);
            if (p.tempHealth > 0f) health.AddTemp(p.tempHealth, p.tempDuration);
            if (p.speedBonus > 0f)
            {
                speedBonus = Mathf.Max(Time.time < speedBonusUntil ? speedBonus : 0f, p.speedBonus);
                speedBonusUntil = Time.time + p.speedDuration;
            }
            Sfx.Play(SfxId.Pickup);
            GameManager.Post(DisplayName + " consumed " + p.name + " (" + p.EffectText + ")");
        }

        public void FlashError(string msg)
        {
            errorText = msg;
            errorUntil = Time.time + 2f;
        }

        // ---------------------------------------------------------------- Interaction

        void Interact()
        {
            // Release a cart first
            if (pushedCart != null) { ReleaseCart(); return; }

            // Loot pickup
            LootDrop bestLoot = null;
            float bestD = 1.8f;
            for (int i = 0; i < LootDrop.All.Count; i++)
            {
                LootDrop l = LootDrop.All[i];
                if (l == null) continue;
                float d = Art.FlatDistance(l.transform.position, transform.position);
                if (d < bestD) { bestD = d; bestLoot = l; }
            }
            if (bestLoot != null) { PickUpLoot(bestLoot); return; }

            // Grab a cart
            ShoppingCart bestCart = null;
            bestD = 2f;
            for (int i = 0; i < ShoppingCart.All.Count; i++)
            {
                ShoppingCart c = ShoppingCart.All[i];
                if (c == null || c.parked || c.pusher != null) continue;
                float d = Art.FlatDistance(c.transform.position, transform.position);
                if (d < bestD) { bestD = d; bestCart = c; }
            }
            if (bestCart != null)
            {
                pushedCart = bestCart;
                bestCart.Grab(this);
                Sfx.Play(SfxId.Pickup, 0.5f);
            }
        }

        void PickUpLoot(LootDrop l)
        {
            if (Acted != null) Acted(this, "Pickup");
            switch (l.kind)
            {
                case LootKind.Weapon:
                    weapons.Add(l.weapon);
                    weaponIndex = weapons.Count - 1;
                    GameManager.Post(DisplayName + " picked up a " + l.weapon.name + ".");
                    break;
                case LootKind.Armor:
                    if (armor != null)
                    {
                        GameManager gm = GameManager.Instance;
                        LootDrop.Spawn(gm != null ? gm.WorldRoot : null, transform.position + facing, LootKind.Armor, null, armor, null);
                    }
                    armor = l.armor;
                    GameManager.Post(DisplayName + " equipped " + l.armor.name + ".");
                    break;
                case LootKind.Product:
                    bool hasSlot = false;
                    for (int i = 0; i < items.Length; i++) if (items[i] == null) hasSlot = true;
                    if (!hasSlot) { FlashError("Item slots full (use 1-3)"); Sfx.Play(SfxId.Error); return; }
                    ReceiveProduct(l.product);
                    break;
            }
            Sfx.Play(SfxId.Pickup);
            RefreshEquipmentVisuals();
            Destroy(l.gameObject);
            l.enabled = false;
        }

        public void ReleaseCart()
        {
            if (pushedCart != null) pushedCart.Release();
            pushedCart = null;
        }

        void AutoInteractions()
        {
            // Pick up a product box by walking into it
            if (carriedBox == null && carriedCardboard == 0)
            {
                for (int i = 0; i < ProductBox.Boxes.Count; i++)
                {
                    ProductBox b = ProductBox.Boxes[i];
                    if (b == null || b.state != BoxState.Loose) continue;
                    if (Art.FlatDistance(b.transform.position, transform.position) <= 1.1f)
                    {
                        carriedBox = b;
                        b.PickUp(carryPoint);
                        if (Acted != null) Acted(this, "Pickup");
                        Sfx.Play(SfxId.Pickup, 0.6f);
                        break;
                    }
                }
            }

            // Put a carried box on the edge of a nearby container
            if (carriedBox != null)
            {
                for (int i = 0; i < ProductContainer.Containers.Count; i++)
                {
                    ProductContainer c = ProductContainer.Containers[i];
                    if (c == null || !c.CanStage) continue;
                    if (Art.FlatDistance(c.Anchor, transform.position) <= c.radius)
                    {
                        ProductBox b = carriedBox;
                        carriedBox = null;
                        c.Stage(b);
                        Sfx.Play(SfxId.Pickup, 0.6f);
                        break;
                    }
                }
            }

            // Put a carried box on a nearby cart (GDD: moving near a cart while carrying a box loads it).
            // A shelf with room wins, so the box goes straight where it is needed.
            if (carriedBox != null)
            {
                ShoppingCart bestCart = null;
                float bestD = ShoppingCart.LoadRadius;
                for (int i = 0; i < ShoppingCart.All.Count; i++)
                {
                    ShoppingCart c = ShoppingCart.All[i];
                    if (c == null || !c.CanLoad) continue;
                    float d = Art.FlatDistance(c.transform.position, transform.position);
                    if (d <= bestD) { bestD = d; bestCart = c; }
                }
                if (pushedCart != null && pushedCart.CanLoad) bestCart = pushedCart; // your own cart first
                if (bestCart != null)
                {
                    ProductBox b = carriedBox;
                    carriedBox = null;
                    bestCart.Load(b);
                    Sfx.Play(SfxId.Pickup, 0.6f);
                }
            }

            // Pick up flattened cardboard (up to 3)
            if (carriedBox == null && carriedCardboard < 3)
            {
                for (int i = Cardboard.All.Count - 1; i >= 0; i--)
                {
                    Cardboard cb = Cardboard.All[i];
                    if (cb == null || !cb.enabled) continue;
                    if (cb.cart != null) continue; // cardboard on a cart stays there until the cart reaches the baler
                    if (Art.FlatDistance(cb.transform.position, transform.position) <= 1.1f)
                    {
                        carriedCardboard++;
                        cb.enabled = false; // leaves the registry immediately
                        Destroy(cb.gameObject);
                        Sfx.Play(SfxId.Pickup, 0.5f);
                        RefreshEquipmentVisuals();
                        if (carriedCardboard >= 3) break;
                    }
                }
            }

            // Deliver cardboard to the baler
            Baler baler = Baler.Instance;
            if (carriedCardboard > 0 && baler != null && Art.FlatDistance(baler.Anchor, transform.position) <= baler.radius + 0.5f)
            {
                baler.Deposit(carriedCardboard);
                carriedCardboard = 0;
                RefreshEquipmentVisuals();
            }

            // Carried cardboard lands on the lower shelf of a cart within reach: your own cart first, then the
            // closest one with room. The baler (above) takes it first when both are in reach.
            if (carriedCardboard > 0) LoadCardboardOnCart();
        }

        void LoadCardboardOnCart()
        {
            ShoppingCart cart = pushedCart != null && pushedCart.CanTakeCardboard ? pushedCart : null;
            if (cart == null)
            {
                float bestD = ShoppingCart.CardboardReach;
                for (int i = 0; i < ShoppingCart.All.Count; i++)
                {
                    ShoppingCart c = ShoppingCart.All[i];
                    if (c == null || !c.CanTakeCardboard) continue;
                    float d = Art.FlatDistance(c.transform.position, transform.position);
                    if (d <= bestD) { bestD = d; cart = c; }
                }
            }
            if (cart == null) return;
            GameManager gm = GameManager.Instance;
            int moved = 0;
            while (carriedCardboard > 0 && cart.CanTakeCardboard)
            {
                cart.LoadCardboard(Cardboard.Spawn(gm != null ? gm.WorldRoot : null, cart.transform.position));
                carriedCardboard--;
                moved++;
            }
            if (moved == 0) return;
            Sfx.Play(SfxId.Pickup, 0.5f);
            RefreshEquipmentVisuals();
        }

        void DropBox()
        {
            if (carriedBox == null) return;
            GameManager gm = GameManager.Instance;
            ProductBox b = carriedBox;
            carriedBox = null;
            // Never drop inside a collider (baler, car, wall): the day needs every box back.
            Vector3 drop = transform.position + facing * 1.4f;
            if (DropBlocked(drop)) drop = transform.position - facing * 1.4f;
            if (DropBlocked(drop)) drop = transform.position;
            b.Drop(gm != null ? gm.WorldRoot : null, drop);
            attackCooldown = 0.3f;
        }

        static bool DropBlocked(Vector3 p)
        {
            return Physics.CheckBox(new Vector3(p.x, 0.5f, p.z), new Vector3(0.35f, 0.4f, 0.35f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
        }

        void DropCardboard()
        {
            GameManager gm = GameManager.Instance;
            for (int i = 0; i < carriedCardboard; i++)
                Cardboard.Spawn(gm != null ? gm.WorldRoot : null, transform.position + new Vector3(Random.Range(-0.8f, 0.8f), 0f, Random.Range(-0.8f, 0.8f)));
            carriedCardboard = 0;
            RefreshEquipmentVisuals();
        }

        void WorkTasks(float dt)
        {
            currentTask = null;
            if (dodgeTimer > 0f) return;
            TaskZone best = null;
            float bestD = float.MaxValue;
            for (int i = 0; i < TaskZone.All.Count; i++)
            {
                TaskZone t = TaskZone.All[i];
                if (t == null || !t.IsAvailable) continue;
                float d = Art.FlatDistance(t.Anchor, transform.position);
                if (d <= t.radius && d < bestD) { bestD = d; best = t; }
            }
            if (best != null)
            {
                currentTask = best;
                best.Work(dt, this);
            }
        }

        // ---------------------------------------------------------------- Visuals

        void RefreshEquipmentVisuals()
        {
            if (health != null) health.damageReduction = armor != null ? armor.reduction : 0f;
            if (Body != null) Body.SetGear(CurrentWeapon, armor);
            if (weaponPivot != null)
            {
                if (weaponModel != null) Destroy(weaponModel);
                WeaponDef w = CurrentWeapon;
                float len = w.ranged ? 0.8f : Mathf.Clamp(w.range * 0.45f, 0.3f, 1.1f);
                weaponModel = Art.Box("Weapon", weaponPivot, new Vector3(0.45f, 0f, 0.3f + len * 0.5f), new Vector3(w.ranged ? 0.15f : 0.08f, w.ranged ? 0.15f : 0.08f, len), w.color, false);
            }

            if (armorModel != null) Destroy(armorModel);
            if (armor != null && visual != null)
                armorModel = Art.Box("Armor", visual, new Vector3(0f, 1.05f, 0f), new Vector3(0.86f, 0.5f, 0.68f), armor.color, false);

            if (cardboardModel != null) Destroy(cardboardModel);
            if (carriedCardboard > 0 && carryPoint != null)
                cardboardModel = Art.Box("CarriedCardboard", carryPoint, Vector3.zero, new Vector3(0.9f, 0.08f * carriedCardboard, 0.7f), Art.Cardboard, false);
        }
    }
}
