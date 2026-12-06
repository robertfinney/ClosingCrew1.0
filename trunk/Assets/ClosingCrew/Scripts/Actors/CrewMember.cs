using System.Collections.Generic;
using System.IO;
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
        /// <summary>Ammo carried, by <see cref="AmmoKind"/> (shared by every weapon that fires it).</summary>
        public readonly int[] ammo = new int[GameConfig.AmmoKinds];
        public int weaponIndex;
        public ArmorDef armor;
        public readonly ProductDef[] items = new ProductDef[GameConfig.CrewItemSlots];
        /// <summary>Each item slot's cosmetic product variant (1-3; 0 = not rolled, shown as 1). Stats never depend on it.</summary>
        public readonly byte[] itemVariants = new byte[GameConfig.CrewItemSlots];
        public int money;
        public int shopIndex;
        /// <summary>The merchant caravan offer this crew member is looking at (Q / next cycles it).</summary>
        public int merchantIndex;

        // Progression
        public int level = 1;
        public int xp;
        public float baseSpeed = GameConfig.CrewBaseSpeed;
        /// <summary>Fast-walk stamina (see <see cref="ClosingCrew.Stamina"/>).</summary>
        public readonly Stamina stamina = new Stamina();
        /// <summary>True while fast walking (Left Shift): MoveSpeed is scaled from base 5 to 8.</summary>
        public bool IsSprinting { get; private set; }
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
        /// <summary>Where a carried box or cardboard stack is held (it rides above the head).</summary>
        public Transform CarryPoint { get { return carryPoint; } }
        /// <summary>Height of the carry point over the feet.</summary>
        public const float CarryHeight = 2.3f;
        /// <summary>Furthest a carried load reaches across the ground from the carry point: half the diagonal of the
        /// 0.9 x 0.7 cardboard stack (0.57; the 0.7 x 0.7 box is 0.49) plus a small gap.</summary>
        const float CarryReach = 0.62f;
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
        /// <summary>The item slot (0-2) touched last: its key was pressed, it got a product, or a product was dragged
        /// into it. Picking up a product with every slot full swaps it with the product here.</summary>
        public int lastItemSlot;

        public Vector3 Facing { get { return facing; } }
        /// <summary>True during a melee swing (enemies read it to evade follow-up swings).</summary>
        public bool IsSwinging { get { return swingTimer > 0f; } }
        public bool IsDodging { get { return dodgeTimer > 0f; } }
        public bool IsAlive { get { return health != null && !health.IsDead; } }
        /// <summary>The look and money this crew member was spawned with (sent to LAN clients).</summary>
        public CrewIdentity Identity { get; private set; }
        /// <summary>A LAN client's copy of a crew member the host runs.</summary>
        public bool IsReplica { get; private set; }
        public bool HasBox { get { return carriedBox != null || replicaHasBox; } }
        public bool IsPushingCart { get { return pushedCart != null || replicaPushing; } }
        /// <summary>The task being worked, or null.</summary>
        public string TaskLabel { get { return currentTask != null ? currentTask.Label : string.IsNullOrEmpty(replicaTask) ? null : replicaTask; } }

        // What a LAN client knows about state that refers to objects the host runs.
        bool replicaHasBox, replicaPushing;
        string replicaTask;
        readonly float[] replicaCharge = new float[3];
        byte pickupActs, useActs;
        byte swings;
        /// <summary>Counts attacks (wraps at 256). The sprite body plays Attack each time it changes, so every swing
        /// animates even when frames are long or swings come back to back; LAN snapshots carry it.</summary>
        public byte Swings { get { return swings; } }
        public string DisplayName { get { return IsStaff && !string.IsNullOrEmpty(CharacterName) ? CharacterName : "P" + (slot + 1); } }
        /// <summary>A hired NPC crew member (slot <see cref="GameConfig.StaffSlotBase"/> and up).</summary>
        public bool IsStaff { get { return slot >= GameConfig.StaffSlotBase; } }
        /// <summary>The NPC's brain (host / offline; null for players and on LAN clients).</summary>
        public StaffBrain Brain { get; set; }
        /// <summary>The staff member's current order: the brain's on the host, the replicated one on a LAN client.</summary>
        public StaffCommand StaffOrder { get { return Brain != null ? Brain.command : replicaOrder; } }
        StaffCommand replicaOrder;
        /// <summary>The name typed in the CharacterEditor ("" if none). In a LAN game it comes from the player's own PC.</summary>
        public string CharacterName { get; set; }
        /// <summary>What's shown above the head: the character's name, or P1-P4 when it has none.</summary>
        public string TagName { get { return string.IsNullOrEmpty(CharacterName) ? DisplayName : CharacterName; } }

        static string NameIn(CrewIdentity id)
        {
            if (id == null || string.IsNullOrEmpty(id.appearanceJson)) return "";
            try
            {
                CharacterAppearance look = JsonUtility.FromJson<CharacterAppearance>(id.appearanceJson);
                return look != null ? CharacterAppearance.CleanName(look.characterName) : "";
            }
            catch (System.Exception) { return ""; }
        }
        public WeaponDef CurrentWeapon { get { return weapons.Count == 0 ? GameConfig.BoxCutter : weapons[Mathf.Clamp(weaponIndex, 0, weapons.Count - 1)]; } }

        /// <summary>Rounds left for a weapon (-1: it needs no ammo).</summary>
        public int AmmoFor(WeaponDef w) { return w == null || w.ammo == AmmoKind.None ? -1 : ammo[(int)w.ammo]; }

        /// <summary>Adds ammo up to the carry limit; returns how much was taken.</summary>
        public int AddAmmo(AmmoKind kind, int amount)
        {
            if (kind == AmmoKind.None || amount <= 0) return 0;
            int k = (int)kind;
            int before = ammo[k];
            ammo[k] = Mathf.Min(GameConfig.AmmoMax[k], ammo[k] + amount);
            return ammo[k] - before;
        }
        public int XpToNext { get { return GameConfig.XpToNext(level); } }
        public float MoveSpeed
        {
            get
            {
                float s = baseSpeed * (1f + (Time.time < speedBonusUntil ? speedBonus : 0f));
                if (IsSprinting) s *= GameConfig.CrewSprintSpeed / GameConfig.CrewBaseSpeed;
                if (HasBox) s *= 0.9f;
                if (IsPushingCart) s *= 0.9f;
                if (armor != null) s *= armor.speedMultiplier; // full plate is heavy
                return s;
            }
        }

        /// <param name="identity">The look and money to use (a LAN player's, sent from their PC). Null = this PC's
        /// save data for the slot, as before.</param>
        public static CrewMember Spawn(Transform parent, Vector3 position, int slot, PlayerInputSource input, CrewIdentity identity = null)
        {
            position.y = 0f;
            GameObject go = Art.Empty("Crew P" + (slot + 1), parent, position);
            CrewMember c = go.AddComponent<CrewMember>();
            c.slot = slot;
            c.input = input;
            CrewDetails details = identity != null && identity.details != null ? identity.details : SaveData.LoadDetails(slot);
            c.Identity = identity ?? CrewIdentity.ForLocalSlot(slot);
            c.CharacterName = NameIn(c.Identity); // the saved look carries the name
            // The generated crew sprite (Character Generator Pipeline); the primitive look is the fallback.
            c.Body = CrewBody.Attach(c, slot, details, identity != null ? identity.appearanceJson ?? "" : null);
            if (c.Body != null)
            {
                c.carryPoint = Art.Empty("CarryPoint", go.transform, position + Vector3.up * CarryHeight).transform;
                CharacterBillboard card = c.Body.rig != null ? c.Body.rig.GetComponent<CharacterBillboard>() : null;
                if (card != null) card.Applied += c.KeepCarryInFrontOf;
            }
            else c.visual = CrewLook.Build(go.transform, details, Art.SlotColors[slot % Art.SlotColors.Length], out c.weaponPivot, out c.carryPoint);
            c.cc = go.AddComponent<CharacterController>();
            c.cc.center = new Vector3(0f, 1f, 0f);
            c.cc.height = 2f;
            c.cc.radius = 0.4f;
            c.cc.stepOffset = 0.3f;
            // Unity's default ignores moves under 1 mm, so at very high frame rates (vsync off, headless) every
            // frame's step was dropped and crew members crawled. Unity recommends 0.
            c.cc.minMoveDistance = 0f;
            c.health = go.AddComponent<Health>();
            c.health.team = Team.Crew;
            c.health.visual = c.visual;
            c.health.Init(GameConfig.CrewBaseHealth);
            c.health.Died += c.OnDied;
            c.money = identity != null ? identity.money : SaveData.LoadMoney(slot);
            c.ResetGear();
            BlobShadow.Attach(c.transform, 1.15f); // Style Guide item t: soft contact shadow
            return c;
        }

        /// <summary>Every crew member starts with a box cutter as their default melee weapon.</summary>
        public void ResetGear()
        {
            weapons.Clear();
            weapons.Add(GameConfig.BoxCutter);
            weaponIndex = 0;
            armor = null;
            System.Array.Clear(ammo, 0, ammo.Length);
            for (int i = 0; i < items.Length; i++) { items[i] = null; itemVariants[i] = ItemSprites.NoVariant; }
            RefreshEquipmentVisuals();
        }

        /// <summary>
        /// The sprite body is an upright card slid toward the camera by its billboard, so a load held over the feet
        /// sat partly behind the card: the head was drawn over the back of a box or cardboard stack and the load's
        /// front corner over the head. After the card is placed each frame, the carry point slides along the view
        /// axis (no on-screen movement in the orthographic view) until the whole load is in front of the card, so it
        /// is drawn cleanly over the head.
        /// </summary>
        void KeepCarryInFrontOf(CharacterBillboard card)
        {
            if (carryPoint == null) return;
            Vector3 rest = transform.position + Vector3.up * CarryHeight;
            Vector3 fwd = card.ViewForward;
            Vector3 flat = new Vector3(fwd.x, 0f, fwd.z);
            if (flat.sqrMagnitude < 1e-4f) { carryPoint.position = rest; return; }
            float cosPitch = Mathf.Clamp(Vector3.Dot(fwd, flat.normalized), 0.2f, 1f);
            carryPoint.position = rest - fwd * (card.CurrentBias + CarryReach / cosPitch);
        }

        void Update()
        {
            if (!IsAlive || input == null) return;
            if (!Net.Simulates) return; // LAN client: the host moves every crew member
            GameManager gm = GameManager.Instance;
            if (gm == null || (gm.Paused && !Net.IsNetworked)) return;

            // Kill plane: walking off the ground would otherwise fall forever (and take carried boxes along).
            if (transform.position.y < -5f && gm.Layout != null) Teleport(gm.Layout.huddlePoint);

            // In a LAN game the host's open menu stops only the host's own players; LAN players keep going.
            if (frozen || gm.State != GameState.Playing || (gm.Paused && !input.remote))
            {
                IsSprinting = stamina.Step(false, false, Time.deltaTime, Time.time); // recovers, never sprints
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
                IsSprinting = stamina.Step(false, false, dt, Time.time);
                dodgeTimer -= dt;
                Move(dodgeDir * MoveSpeed * GameConfig.DodgeSpeedMultiplier * dt);
                if (dodgeTimer <= 0f) health.invulnerable = false;
            }
            else
            {
                IsSprinting = stamina.Step(input.SprintHeld, move.sqrMagnitude > 0.01f, dt, Time.time);
                Move(move * MoveSpeed * dt);
                if (input.DodgePressed && dodgeCooldown <= 0f && stamina.TrySpend(GameConfig.DodgeStaminaCost, Time.time))
                {
                    dodgeDir = move.sqrMagnitude > 0.01f ? move.normalized : facing;
                    dodgeTimer = GameConfig.DodgeDuration;
                    dodgeCooldown = GameConfig.DodgeCooldown;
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
            MerchantCaravan merchant = IsStaff ? null : MerchantCaravan.Near(transform.position);
            if (scroll == 0 && input.CyclesWithOneButton && !atCounter && merchant == null && input.ShopCyclePressed) scroll = 1;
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
            int swapA, swapB;
            if (input.TakeSwap(out swapA, out swapB)) SwapItems(swapA, swapB); // a LAN player dragged on their hotbar
            int staffSlot;
            StaffCommand order;
            if (input.TakeStaffCommand(out staffSlot, out order) && gm != null) gm.CommandStaff(staffSlot, order, this); // a LAN player's staff menu

            if (atCounter && input.ShopCyclePressed) shopIndex = (shopIndex + 1) % PurchaseCounter.Entries; // products, then hiring
            if (merchant != null && !atCounter && input.ShopCyclePressed && merchant.offers.Count > 0) merchantIndex = (merchantIndex + 1) % merchant.offers.Count;
            if (input.InteractPressed)
            {
                if (merchant != null && !atCounter && pushedCart == null) merchant.Buy(this, merchantIndex); // paid from this crew member's own money
                else if (atCounter && pushedCart == null && !IsStaff) counter.TryBuy(this);
                else Interact();
            }

            AutoInteractions();
            WorkTasks(dt);
            TickCraft(dt);
            int cartIdx, cartArg;
            CartAction cartAct;
            if (input.TakeCartAction(out cartIdx, out cartAct, out cartArg)) DoCartAction(cartIdx, cartAct, cartArg); // a LAN player's cart panel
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

        /// <summary>Review captures and tests only (Item Generator Pipeline I4): carries and selects a weapon, wears an
        /// armor, and updates the body's gear as a pickup does.</summary>
        public void EquipForReview(WeaponDef weapon, ArmorDef wear)
        {
            if (weapon != null)
            {
                if (!weapons.Contains(weapon)) weapons.Add(weapon);
                weaponIndex = weapons.IndexOf(weapon);
            }
            armor = wear;
            RefreshEquipmentVisuals();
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
            if (w.ammo != AmmoKind.None)
            {
                int k = (int)w.ammo;
                if (ammo[k] <= 0)
                {
                    attackCooldown = 0.4f;
                    FlashError("Out of " + GameConfig.AmmoNames[k] + " (ammo boxes: service desk, loot)");
                    Sfx.Play(SfxId.Error, 0.4f);
                    return;
                }
                ammo[k]--;
            }
            swingTimer = 0.15f;
            swings++;
            if (meleeHitSwing == swings) { meleeHitCount = 0; meleeHitKill = false; } // the byte wrapped onto an old landed swing: start afresh
            GameManager gm = GameManager.Instance;
            Transform world = gm != null ? gm.WorldRoot : null;
            if (w.cls == WeaponClass.Flame) { FlameCone(w, world); return; }
            if (w.ranged)
            {
                Vector3 muzzle = MuzzlePoint;
                int n = Mathf.Max(1, w.pellets);
                for (int i = 0; i < n; i++)
                {
                    // Pellets fan out evenly across the spread (with a little jitter); a single shot strays within it.
                    float a = 0f;
                    if (w.spread > 0f)
                        a = n == 1 ? Random.Range(-0.5f, 0.5f) * w.spread : Mathf.Lerp(-0.5f, 0.5f, (i + 0.2f + Random.value * 0.6f) / n) * w.spread;
                    Projectile.Fire(world, muzzle, Quaternion.Euler(0f, a, 0f) * facing, w.damage, w.range, Team.Crew, this,
                                    Projectile.StyleFor(w), w.projectileSpeed, w.explodeRadius, w.explodeDamage);
                }
                Sfx.Play(w.sound, 0.7f);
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
                else MeleeHit(h, w.damage);
            }
            if (nearestObject != null) nearestObject.ReceiveHit(w.damage, Team.Crew, this);
            if (meleeHitSwing == swings) PlayMeleeHitFx(); // R2 / D4: this swing's landed hits (Health.ReceiveMeleeHit), once
        }

        /// <summary>Where this crew member's shots leave the gun (host and LAN clients: the muzzle flash, D19).</summary>
        public Vector3 MuzzlePoint { get { return transform.position + Vector3.up * 1f + facing * 0.6f; } }

        // ---------------------------------------------------------------- melee feedback (A12, R2 / D4)

        /// <summary>R2 / A12: the striker's shake for a landed melee swing, and for one that kills. The visible shake
        /// is trauma squared times ScreenShake.MaxOffset (0.35): 0.3 is about 0.03 units (2-3 px at ortho 7), 0.4 about
        /// 0.056. ScreenShake.MeleeHit (0.12, 0.005 units) could not be seen.</summary>
        public const float MeleeShake = 0.3f, MeleeKillShake = 0.4f;
        /// <summary>Melee hits of one swing sent to LAN clients (each gets its spark; the rest of a wide sweep share them).</summary>
        public const int NetMeleeHits = 3;

        readonly Vector3[] meleeHitPoints = new Vector3[NetMeleeHits];
        int meleeHitCount;
        bool meleeHitKill;
        // The swing (swings counter) the hits above belong to, and on LAN clients the last one played.
        byte meleeHitSwing;
        bool meleeNetSeen;

        /// <summary>A melee blow on a body: a Health takes it as a melee hit (its feedback is this swing's), anything
        /// else as a plain hit.</summary>
        void MeleeHit(Hittable h, float damage)
        {
            Health hh = h as Health;
            if (hh != null) hh.ReceiveMeleeHit(damage, this);
            else h.ReceiveHit(damage, Team.Crew, this);
        }

        /// <summary>
        /// R2 / D4: Health.ReceiveMeleeHit reports a blow of this crew member's current swing that drew damage: where
        /// its spark flies and whether it killed. Host only; the swing's hits go to LAN clients in the snapshot.
        /// </summary>
        public void NoteMeleeHit(Vector3 at, bool killed)
        {
            if (meleeHitSwing != swings) { meleeHitSwing = swings; meleeHitCount = 0; meleeHitKill = false; }
            if (meleeHitCount < NetMeleeHits) meleeHitPoints[meleeHitCount++] = at;
            meleeHitKill |= killed;
        }

        /// <summary>
        /// A12 / R2: the feedback of this swing's landed hits, played once per swing and the same on every PC (the host
        /// right after the swing, LAN clients when the snapshot brings it): an inked hit spark at each hit, this crew
        /// member's own hit-stop (40 ms, 70 ms when the swing killed) and, on the PC that plays this crew member only,
        /// a <see cref="MeleeShake"/> (<see cref="MeleeKillShake"/>). Hit-stop is per Animator, never Time.timeScale.
        /// </summary>
        void PlayMeleeHitFx()
        {
            if (meleeHitCount == 0) return;
            GameManager gm = GameManager.Instance;
            Transform world = gm != null && gm.WorldRoot != null ? gm.WorldRoot : transform.parent;
            for (int i = 0; i < meleeHitCount; i++) Vfx.HitSpark(world, meleeHitPoints[i], true);
            if (Body != null && Body.rig != null) Body.rig.HitStop(meleeHitKill ? CharacterRig.KillHitStopTime : CharacterRig.AttackerHitStopTime);
            if (Net.IsLocalSlot(slot)) ScreenShake.Add(meleeHitKill ? MeleeKillShake : MeleeShake);
        }

        float nextFlameSound;

        /// <summary>The flamethrower: a short cone of fire that burns every enemy in it, a little each shot.</summary>
        void FlameCone(WeaponDef w, Transform world)
        {
            if (Time.time >= nextFlameSound) { Sfx.Play(SfxId.Flame, 0.45f); nextFlameSound = Time.time + 0.6f; }
            FlamePuff.Burst(world, transform.position + Vector3.up * 1f + facing * 0.6f, facing, w.range);
            float halfArc = w.arc * 0.5f;
            for (int i = Hittable.All.Count - 1; i >= 0; i--)
            {
                if (i >= Hittable.All.Count) continue;
                Hittable h = Hittable.All[i];
                if (h == null || h.gameObject == gameObject || !h.Targetable || h.team == Team.Neutral || !GameConfig.CanHit(Team.Crew, h.team)) continue;
                Vector3 to = h.transform.position - transform.position;
                to.y = 0f;
                if (to.magnitude > w.range + h.HitRadius) continue;
                if (to.magnitude > 0.3f && Vector3.Angle(facing, to) > halfArc) continue;
                h.ReceiveHit(w.damage, Team.Crew, this);
            }
        }

        void AnimateSwing(float dt)
        {
            // The swing window runs out whether or not there is a primitive weapon model: the sprite crew have none,
            // and IsSwinging used to stay true after their first swing (so only that swing animated).
            if (swingTimer > 0f) swingTimer -= dt;
            if (weaponPivot == null) return;
            if (swingTimer > 0f)
            {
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
                health.max += GameConfig.LevelUpHealth;
                health.Heal(health.max); // a new level restores full health
                baseSpeed += GameConfig.LevelUpSpeed;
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
            Sfx.Play(Body != null ? Sfx.DeathFor(Body.bodyType) : SfxId.Death);
            GameManager.Post(DisplayName + " has died!");
        }

        // ---------------------------------------------------------------- Items

        /// <param name="variant">The unit's cosmetic variant (1-3) when it already has one (loot); 0 rolls one (a purchase).</param>
        public void ReceiveProduct(ProductDef p, int variant = 0)
        {
            for (int i = 0; i < items.Length; i++)
            {
                if (items[i] == null)
                {
                    items[i] = p;
                    itemVariants[i] = variant > 0 ? (byte)ItemSprites.Shown(variant) : ItemSprites.RollVariant();
                    lastItemSlot = i;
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
                lastItemSlot = i;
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
            if (IsReplica) return i >= 0 && i < replicaCharge.Length ? replicaCharge[i] : 0f;
            if (i < 0 || i >= items.Length || itemHold[i] < 0f) return 0f;
            return Mathf.Clamp01(itemHold[i] / GameConfig.ThrowHoldTime);
        }

        public void UseItem(int i)
        {
            if (items[i] == null) return;
            ProductDef p = items[i];
            if (p.ingredient) { itemHold[i] = -1f; FlashError(p.name + ": craft with it at a u-boat cart in the back room"); return; }
            if (p.throwOnly) { itemHold[i] = -1f; ThrowItem(i, ThrowTarget()); return; } // a Molotov is thrown, never drunk
            items[i] = null;
            itemVariants[i] = ItemSprites.NoVariant;
            itemHold[i] = -1f;
            if (p.trap)
            {
                GameManager g = GameManager.Instance;
                BananaTrap.Drop(g != null ? g.WorldRoot : transform.parent, transform.position + facing * 1.2f);
                GameManager.Post(DisplayName + " dropped a banana peel.");
                RaiseActed("UseItem");
                return;
            }
            Consume(p);
            if (p.leaves != null) { items[i] = p.leaves; itemVariants[i] = 1; lastItemSlot = i; } // the peel stays in hand
            RaiseActed("UseItem");
        }

        /// <summary>The first empty item slot, or -1.</summary>
        public int FreeItemSlot()
        {
            for (int i = 0; i < items.Length; i++) if (items[i] == null) return i;
            return -1;
        }

        // ---------------------------------------------------------------- Crafting (u-boat carts)

        /// <summary>The armor that was taped up with duct tape (its bonus lasts while it is worn).</summary>
        public ArmorDef TapedArmor { get; set; }
        /// <summary>The recipe being made at a u-boat cart (host), or null.</summary>
        public Recipe Crafting { get; private set; }
        UBoatCart craftCart;
        float craftTimer;
        float replicaCraft;
        /// <summary>0-1 through the current recipe (0 when not crafting).</summary>
        public float CraftProgress { get { return IsReplica ? replicaCraft : Crafting != null ? Mathf.Clamp01(1f - craftTimer / Mathf.Max(0.01f, Crafting.seconds)) : 0f; } }

        /// <summary>Host: starts making a recipe at a cart (stay in reach for its seconds).</summary>
        public bool StartCraft(Recipe r, UBoatCart cart)
        {
            if (r == null || cart == null || Crafting != null || !cart.InReach(transform.position)) return false;
            string missing = r.Missing(this, cart);
            if (missing.Length > 0) { FlashError("Can't craft: " + missing); Sfx.Play(SfxId.Error); return false; }
            Crafting = r;
            craftCart = cart;
            craftTimer = r.seconds;
            Sfx.Play(SfxId.Pickup, 0.5f);
            return true;
        }

        void TickCraft(float dt)
        {
            if (Crafting == null) return;
            if (craftCart == null || !IsAlive || !craftCart.InReach(transform.position))
            {
                Crafting = null;
                FlashError("Crafting stopped: stay at the u-boat cart");
                return;
            }
            craftTimer -= dt;
            if (craftTimer > 0f) return;
            Recipe r = Crafting;
            Crafting = null;
            r.Apply(this, craftCart);
        }

        /// <summary>Host: a u-boat cart action (this PC's HUD, or a LAN player's through their input).</summary>
        public void DoCartAction(int cartIndex, CartAction action, int arg)
        {
            UBoatCart cart = UBoatCart.All.Find(x => x != null && x.index == cartIndex);
            if (cart == null) return;
            switch (action)
            {
                case CartAction.Take: cart.Take(this, arg); break;
                case CartAction.Store: cart.Store(this, (StoreFrom)Mathf.Clamp(arg, 0, 4)); break;
                case CartAction.Craft: if (arg >= 0 && arg < Recipe.All.Length) StartCraft(Recipe.All[arg], cart); break;
            }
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
            itemVariants[i] = ItemSprites.NoVariant;
            itemHold[i] = -1f;
            Vector3 to = Art.Flat(target - transform.position);
            if (to.sqrMagnitude > 0.01f) facing = to.normalized;
            GameManager gm = GameManager.Instance;
            ThrownBottle.Throw(gm != null ? gm.WorldRoot : null, transform.position + facing * 0.6f, target, p, this);
            Sfx.Play(SfxId.Swing, 0.8f);
            RaiseActed("UseItem");
            GameManager.Post(DisplayName + " threw " + p.name + "!");
            return true;
        }

        /// <summary>
        /// Drops the product in slot i at the crew member's feet as loot, keeping its variant (picking it up again
        /// gives back the same unit). False when the slot is empty. No key is bound to it yet.
        /// </summary>
        public bool DropItem(int i)
        {
            if (i < 0 || i >= items.Length || items[i] == null) return false;
            ProductDef p = items[i];
            int v = ItemSprites.Shown(itemVariants[i]);
            items[i] = null;
            itemVariants[i] = ItemSprites.NoVariant;
            itemHold[i] = -1f;
            GameManager gm = GameManager.Instance;
            LootDrop.Spawn(gm != null ? gm.WorldRoot : null, transform.position + facing, LootKind.Product, null, null, p, v);
            return true;
        }

        /// <summary>
        /// Swaps the products (and their variants) in item slots a and b; either may be empty. The hotbar's drag and
        /// drop calls it (a LAN player's drag reaches the host through their input). b becomes the last slot touched.
        /// </summary>
        public bool SwapItems(int a, int b)
        {
            if (a < 0 || b < 0 || a >= items.Length || b >= items.Length || a == b) return false;
            if (items[a] == null && items[b] == null) return false;
            ProductDef p = items[a];
            items[a] = items[b];
            items[b] = p;
            byte v = itemVariants[a];
            itemVariants[a] = itemVariants[b];
            itemVariants[b] = v;
            itemHold[a] = itemHold[b] = -1f;
            lastItemSlot = b;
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
            float bestD = LootDrop.PickupReach;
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
            bestD = GameConfig.CartGrabReach;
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
            RaiseActed("Pickup");
            switch (l.kind)
            {
                case LootKind.Weapon:
                    int owned = weapons.IndexOf(l.weapon);
                    if (owned < 0) { weapons.Add(l.weapon); owned = weapons.Count - 1; } // a second copy is just its ammo
                    weaponIndex = owned;
                    int loaded = AddAmmo(l.weapon.ammo, l.weapon.ammo != AmmoKind.None ? GameConfig.AmmoPerBox[(int)l.weapon.ammo] : 0);
                    GameManager.Post(DisplayName + " picked up a " + l.weapon.name + (loaded > 0 ? " (+" + loaded + " " + GameConfig.AmmoNames[(int)l.weapon.ammo] + ")" : "") + ".");
                    break;
                case LootKind.Ammo:
                    int got = AddAmmo(l.ammoKind, GameConfig.AmmoPerBox[(int)l.ammoKind]);
                    GameManager.Post(DisplayName + " picked up " + got + " " + GameConfig.AmmoNames[(int)l.ammoKind] + ".");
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
                    if (!hasSlot)
                    {
                        // Every slot full: the product in the last slot touched goes on the ground in its place.
                        int s = Mathf.Clamp(lastItemSlot, 0, items.Length - 1);
                        ProductDef old = items[s];
                        int oldVariant = ItemSprites.Shown(itemVariants[s]);
                        items[s] = l.product;
                        itemVariants[s] = (byte)ItemSprites.Shown(l.variant);
                        itemHold[s] = -1f;
                        GameManager gmSwap = GameManager.Instance;
                        LootDrop.Spawn(gmSwap != null ? gmSwap.WorldRoot : null, transform.position + facing, LootKind.Product, null, null, old, oldVariant);
                        GameManager.Post(DisplayName + " swapped " + old.name + " for " + l.product.name + ".");
                    }
                    else ReceiveProduct(l.product, l.variant);
                    break;
            }
            Sfx.Play(SfxId.Pickup);
            LootDrop.FeelGold(this, 0.4f); // LEV-22: weak gold pulse for the local player
            RefreshEquipmentVisuals();
            l.Collect(); // the item's prefab plays its Pickup clip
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
                    if (Art.FlatDistance(b.transform.position, transform.position) <= GameConfig.CarryPickupReach)
                    {
                        carriedBox = b;
                        b.PickUp(carryPoint);
                        RaiseActed("Pickup");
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
            if (carriedBox == null && carriedCardboard < GameConfig.CardboardCarryMax)
            {
                for (int i = Cardboard.All.Count - 1; i >= 0; i--)
                {
                    Cardboard cb = Cardboard.All[i];
                    if (cb == null || !cb.enabled) continue;
                    if (cb.cart != null) continue; // cardboard on a cart stays there until the cart reaches the baler
                    if (Art.FlatDistance(cb.transform.position, transform.position) <= GameConfig.CarryPickupReach)
                    {
                        carriedCardboard++;
                        cb.enabled = false; // leaves the registry immediately
                        Destroy(cb.gameObject);
                        Sfx.Play(SfxId.Pickup, 0.5f);
                        RefreshEquipmentVisuals();
                        if (carriedCardboard >= GameConfig.CardboardCarryMax) break;
                    }
                }
            }

            // Deliver cardboard to the baler
            Baler baler = Baler.Instance;
            if (carriedCardboard > 0 && baler != null && Art.FlatDistance(baler.Anchor, transform.position) <= baler.radius + GameConfig.BalerDepositExtra)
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

        /// <summary>Shows the carried weapon and armor on the body again (and the armor's damage reduction) after the
        /// gear was set directly, e.g. carried into the next work day.</summary>
        public void RefreshEquipment() { RefreshEquipmentVisuals(); }

        void RefreshEquipmentVisuals()
        {
            if (health != null) health.damageReduction = armor != null ? Mathf.Min(0.8f, armor.reduction + (TapedArmor == armor ? GameConfig.DuctTapeBonus : 0f)) : 0f;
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

        // ---------------------------------------------------------------- LAN

        void RaiseActed(string action)
        {
            if (action == "Pickup") pickupActs++;
            else if (action == "UseItem") useActs++;
            if (Acted != null) Acted(this, action);
        }

        /// <summary>LAN client: this crew member is shown, not simulated. The host's snapshots move it.</summary>
        public void MakeReplica()
        {
            IsReplica = true;
            if (cc != null) cc.enabled = false;
            if (GetComponent<NetReplica>() == null) gameObject.AddComponent<NetReplica>();
        }

        /// <summary>Host: everything a LAN client shows about this crew member (read back by <see cref="ReadNet"/>).</summary>
        public void WriteNet(BinaryWriter w)
        {
            w.Write((byte)slot);
            Vector3 p = transform.position;
            w.Write(p.x); w.Write(p.y); w.Write(p.z);
            w.Write(facing.x); w.Write(facing.z);
            w.Write(health.current); w.Write(health.max); w.Write(health.temp);
            int flags = (health.invulnerable ? 1 : 0) | (swingTimer > 0f ? 2 : 0) | (dodgeTimer > 0f ? 4 : 0) | (frozen ? 8 : 0)
                      | (carriedBox != null ? 16 : 0) | (pushedCart != null ? 32 : 0);
            w.Write((byte)flags);
            w.Write((byte)weapons.Count);
            for (int i = 0; i < weapons.Count; i++) w.Write(NetDefs.Weapon(weapons[i]));
            w.Write((byte)weaponIndex);
            w.Write(NetDefs.Armor(armor));
            for (int i = 0; i < items.Length; i++) { w.Write(NetDefs.Product(items[i])); w.Write(itemVariants[i]); }
            w.Write(money);
            w.Write((byte)shopIndex);
            w.Write((byte)merchantIndex);
            w.Write((short)level);
            w.Write((short)xp);
            w.Write(baseSpeed);
            w.Write(speedBonus);
            w.Write(Mathf.Max(0f, speedBonusUntil - Time.time));
            w.Write((byte)carriedCardboard);
            float errorLeft = Mathf.Max(0f, errorUntil - Time.time);
            w.Write(errorLeft > 0f ? errorText ?? "" : "");
            w.Write(errorLeft);
            float levelLeft = Mathf.Max(0f, levelUpUntil - Time.time);
            w.Write(levelLeft > 0f ? levelUpText ?? "" : "");
            w.Write(levelLeft);
            w.Write(currentTask != null ? currentTask.Label ?? "" : "");
            for (int i = 0; i < 3; i++) w.Write((byte)Mathf.RoundToInt(ThrowCharge(i) * 255f));
            w.Write(pickupActs);
            w.Write(useActs);
            w.Write(swings);
            // R2 / D4: the last swing that landed, with up to NetMeleeHits spark points and whether it killed.
            w.Write(meleeHitSwing);
            w.Write((byte)(meleeHitCount | (meleeHitKill ? 128 : 0)));
            for (int i = 0; i < meleeHitCount; i++) { w.Write(meleeHitPoints[i].x); w.Write(meleeHitPoints[i].y); w.Write(meleeHitPoints[i].z); }
            w.Write(stamina.current);
            w.Write((byte)StaffOrder);
            // Ammo: only the kinds carried (count, then kind + rounds), to keep the snapshot small.
            int kinds = 0;
            for (int i = 1; i < ammo.Length; i++) if (ammo[i] > 0) kinds++;
            w.Write((byte)kinds);
            for (int i = 1; i < ammo.Length; i++) if (ammo[i] > 0) { w.Write((byte)i); w.Write((byte)Mathf.Clamp(ammo[i], 0, 255)); }
            // Crafting progress (7 bits) and taped armor (top bit) share a byte.
            w.Write((byte)(Mathf.RoundToInt(CraftProgress * 127f) | (armor != null && TapedArmor == armor ? 128 : 0)));
        }

        /// <summary>R2 / D4, LAN client: the host's last landed swing. A new one plays the same feedback as on the host
        /// (PlayMeleeHitFx); the first snapshot only takes note, so a client joining late does not replay an old hit.</summary>
        void ReadNetMeleeHits(BinaryReader r)
        {
            byte hitSwing = r.ReadByte();
            int packed = r.ReadByte();
            int n = Mathf.Min(packed & 127, NetMeleeHits);
            for (int i = 0; i < n; i++) meleeHitPoints[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            for (int i = n; i < (packed & 127); i++) { r.ReadSingle(); r.ReadSingle(); r.ReadSingle(); }
            bool fresh = meleeNetSeen && hitSwing != meleeHitSwing;
            meleeNetSeen = true;
            meleeHitSwing = hitSwing;
            meleeHitCount = n;
            meleeHitKill = (packed & 128) != 0;
            if (fresh) PlayMeleeHitFx();
        }

        /// <summary>LAN client: applies a crew member's state from the host's snapshot taken at serverTime.</summary>
        public void ReadNet(BinaryReader r, float serverTime)
        {
            Vector3 p = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            Vector3 f = new Vector3(r.ReadSingle(), 0f, r.ReadSingle());
            if (f.sqrMagnitude > 0.0001f) facing = f.normalized;
            NetReplica replica = GetComponent<NetReplica>();
            if (replica != null) replica.Push(serverTime, p, Quaternion.identity);
            else transform.position = p;
            if (visual != null) visual.rotation = Quaternion.LookRotation(facing);

            float cur = r.ReadSingle(), max = r.ReadSingle(), temp = r.ReadSingle();
            int flags = r.ReadByte();
            health.SetReplicated(cur, max, temp, (flags & 1) != 0);
            swingTimer = (flags & 2) != 0 ? 0.15f : 0f;
            dodgeTimer = (flags & 4) != 0 ? GameConfig.DodgeDuration : 0f;
            frozen = (flags & 8) != 0;
            replicaHasBox = (flags & 16) != 0;
            replicaPushing = (flags & 32) != 0;

            bool gearChanged = false;
            int nWeapons = r.ReadByte();
            if (nWeapons != weapons.Count) gearChanged = true;
            List<WeaponDef> ws = new List<WeaponDef>(nWeapons);
            for (int i = 0; i < nWeapons; i++)
            {
                WeaponDef wd = NetDefs.Weapon(r.ReadByte()) ?? GameConfig.BoxCutter;
                ws.Add(wd);
                if (i >= weapons.Count || weapons[i] != wd) gearChanged = true;
            }
            int wi = r.ReadByte();
            if (wi != weaponIndex) gearChanged = true;
            ArmorDef a = NetDefs.Armor(r.ReadByte());
            if (a != armor) gearChanged = true;
            for (int i = 0; i < items.Length; i++) { items[i] = NetDefs.Product(r.ReadByte()); itemVariants[i] = r.ReadByte(); }
            money = r.ReadInt32();
            shopIndex = r.ReadByte();
            merchantIndex = r.ReadByte();
            level = r.ReadInt16();
            xp = r.ReadInt16();
            baseSpeed = r.ReadSingle();
            speedBonus = r.ReadSingle();
            speedBonusUntil = Time.time + r.ReadSingle();
            int cardboard = r.ReadByte();
            if (cardboard != carriedCardboard) gearChanged = true;
            carriedCardboard = cardboard;
            errorText = r.ReadString();
            errorUntil = Time.time + r.ReadSingle();
            levelUpText = r.ReadString();
            levelUpUntil = Time.time + r.ReadSingle();
            replicaTask = r.ReadString();
            for (int i = 0; i < 3; i++) replicaCharge[i] = r.ReadByte() / 255f;
            byte pick = r.ReadByte(), use = r.ReadByte();
            if (pick != pickupActs && Acted != null) Acted(this, "Pickup");
            if (use != useActs && Acted != null) Acted(this, "UseItem");
            pickupActs = pick;
            useActs = use;
            byte newSwings = r.ReadByte();
            if (newSwings != swings && CurrentWeapon.cls == WeaponClass.Flame) // the host's flamethrower burst, shown here
            {
                GameManager g = GameManager.Instance;
                FlamePuff.Burst(g != null ? g.WorldRoot : null, transform.position + Vector3.up * 1f + facing * 0.6f, facing, CurrentWeapon.range);
            }
            swings = newSwings;
            ReadNetMeleeHits(r);
            stamina.SetReplicated(r.ReadSingle(), Time.time);
            replicaOrder = (StaffCommand)Mathf.Clamp(r.ReadByte(), 0, 3);
            System.Array.Clear(ammo, 0, ammo.Length);
            int kinds = r.ReadByte();
            for (int i = 0; i < kinds; i++) { int k = r.ReadByte(); int n = r.ReadByte(); if (k > 0 && k < ammo.Length) ammo[k] = n; }
            int packed = r.ReadByte();
            replicaCraft = (packed & 127) / 127f;
            bool taped = (packed & 128) != 0;

            TapedArmor = taped ? a : null;
            if (gearChanged)
            {
                weapons.Clear();
                weapons.AddRange(ws);
                weaponIndex = wi;
                armor = a;
                RefreshEquipmentVisuals();
            }
        }
    }
}
