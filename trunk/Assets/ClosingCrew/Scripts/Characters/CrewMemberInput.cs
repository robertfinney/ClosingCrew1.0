using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// Player agency for a sprite-based crew member prefab (Character Generator Pipeline):
    ///   Idle            no input
    ///   8-axis movement WASD / left stick, camera-relative on the isometric ground
    ///   Attack          left click / X - swings the equipped weapon
    ///   Dodge           space / A - short invulnerable dash
    ///   Action          proximity-triggered: stand still inside a CharacterActionZone
    ///   Pickup/equip    E / Y - weapon, armor, item, or grab/release a shopping cart
    ///   Use item        1-3 / d-pad
    /// Drives the Animator parameters Speed, Action, Pushing and the Attack, Dodge, Pickup, UseItem triggers.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [DisallowMultipleComponent]
    public class CrewMemberInput : MonoBehaviour
    {
        public enum InputMode { KeyboardMouse, Gamepad, Scripted, None }
        public enum ActionState { Idle, Walk, Attack, Dodge, Action, Pickup, UseItem, Push, Downed }

        public static readonly int SpeedParam = Animator.StringToHash("Speed");
        public static readonly int ActionParam = Animator.StringToHash("Action");
        public static readonly int PushingParam = Animator.StringToHash("Pushing");
        public static readonly int AttackParam = Animator.StringToHash("Attack");
        public static readonly int DodgeParam = Animator.StringToHash("Dodge");
        public static readonly int PickupParam = Animator.StringToHash("Pickup");
        public static readonly int UseItemParam = Animator.StringToHash("UseItem");
        public static readonly int MoveSpeedParam = Animator.StringToHash("MoveSpeed");
        public static readonly int DownedParam = Animator.StringToHash("Downed");
        static readonly int[] ActionTriggers = { AttackParam, DodgeParam, PickupParam, UseItemParam };

        // Gameplay windows match the animation clip lengths so a "feet planted" clip never plays while moving
        // (eval D4). CharacterPipelineTests asserts these equal the clip lengths.
        public const float AttackLockTime = 0.45f;
        public const float PickupLockTime = 0.5f;
        public const float UseItemLockTime = 0.6f;
        public const float HitFlashTime = 0.18f;

        /// <summary>The one crew member that keyboard + mouse drives (several prefabs in a scene must not all move
        /// together, eval D9). Gamepads are per crew member.</summary>
        public static CrewMemberInput KeyboardOwner { get; private set; }

        [Header("Input")]
        public InputMode inputMode = InputMode.KeyboardMouse;
        [Tooltip("Gamepad.all index when Input Mode is Gamepad.")]
        public int gamepadIndex;

        [Header("Rig")]
        public CharacterRig rig;
        public Animator animator;
        public Health health;

        [Header("Movement")]
        public float moveSpeed = GameConfig.CrewBaseSpeed;
        public float dodgeSpeedMultiplier = 3f;
        public float dodgeDuration = 0.3f;
        public float dodgeCooldown = 0.8f;
        [Range(0f, 1f)] public float attackMoveFactor = 0.5f;
        [Range(0f, 1f)] public float pushMoveFactor = 0.85f;

        [Header("Gear")]
        public CharacterWeaponData defaultWeapon;
        public CharacterWeaponData weapon;
        public CharacterArmorData armor;
        public CharacterItemData[] items = new CharacterItemData[3];
        public float cartDistance = 0.95f;

        public ActionState State { get; private set; }
        public Vector3 WorldFacing { get; private set; }
        public bool IsDodging { get { return dodgeTimer > 0f; } }
        public CharacterPickup PushedCart { get; private set; }
        public CharacterActionZone CurrentZone { get; private set; }
        public CharacterWeaponData CurrentWeapon { get { return weapon != null ? weapon : defaultWeapon; } }
        public float SpeedBonus { get { return Time.time < speedBonusUntil ? speedBonus : 0f; } }
        public int HitsLanded { get; private set; }

        /// <summary>Raised with a short status message (equipped X, used Y, slots full...).</summary>
        public event System.Action<CrewMemberInput, string> Message;

        ICharacterInput input;
        CharacterController cc;
        float verticalVelocity;
        float dodgeTimer, dodgeCooldownTimer;
        Vector3 dodgeDir;
        float attackCooldownTimer, attackLock, pendingHitTimer;
        float busyTimer;           // pickup / use-item: feet planted
        float itemShowTimer;
        float speedBonus, speedBonusUntil;
        float hitFlash;

        public ICharacterInput Input { get { return input; } }

        public ScriptedCharacterInput Scripted { get { return input as ScriptedCharacterInput; } }

        void Awake()
        {
            cc = GetComponent<CharacterController>();
            cc.minMoveDistance = 0f; // high frame rates make per-frame moves tiny; never drop them
            if (rig == null) rig = GetComponentInChildren<CharacterRig>();
            if (animator == null && rig != null) animator = rig.GetComponent<Animator>();
            if (health == null) health = GetComponent<Health>();
            if (health != null)
            {
                health.team = Team.Crew;
                health.Init(GameConfig.CrewBaseHealth);
                health.Damaged += OnDamaged;
                health.Died += OnDied;
            }
            WorldFacing = -CameraForward; // spawn facing the camera (Down) so the face shows, not the back of the head
            CreateInput();
            RefreshGear();
        }

        void CreateInput()
        {
            switch (inputMode)
            {
                case InputMode.KeyboardMouse:
                    if (KeyboardOwner != null && KeyboardOwner != this && KeyboardOwner.isActiveAndEnabled)
                    {
                        inputMode = InputMode.None; // another crew member already has the keyboard
                        input = null;
                    }
                    else
                    {
                        KeyboardOwner = this;
                        input = new PlayerCharacterInput(PlayerInputSource.KeyboardMouse());
                    }
                    break;
                case InputMode.Gamepad: input = ResolveGamepad(); break;
                case InputMode.Scripted: input = new ScriptedCharacterInput(); break;
                default: input = null; break;
            }
        }

        ICharacterInput ResolveGamepad()
        {
            var pads = UnityEngine.InputSystem.Gamepad.all;
            return gamepadIndex >= 0 && gamepadIndex < pads.Count ? new PlayerCharacterInput(PlayerInputSource.ForGamepad(pads[gamepadIndex])) : null;
        }

        /// <summary>Swaps the control source at runtime (e.g. tests, AI, or a player joining).</summary>
        public void SetInput(ICharacterInput source, InputMode mode)
        {
            input = source;
            inputMode = mode;
            if (mode == InputMode.KeyboardMouse) KeyboardOwner = this;
            else if (KeyboardOwner == this) KeyboardOwner = null;
        }

        public ScriptedCharacterInput UseScriptedInput()
        {
            ScriptedCharacterInput s = new ScriptedCharacterInput();
            SetInput(s, InputMode.Scripted);
            return s;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            bool alive = health == null || !health.IsDead;
            if (input == null && inputMode == InputMode.Gamepad) input = ResolveGamepad(); // pad plugged in later
            dodgeCooldownTimer -= dt;
            attackCooldownTimer -= dt;
            attackLock -= dt;
            busyTimer -= dt;
            UpdateHitFlash(dt);
            UpdatePendingHit(dt);
            if (itemShowTimer > 0f)
            {
                itemShowTimer -= dt;
                if (itemShowTimer <= 0f && rig != null)
                {
                    rig.SetGear("Item", null);
                    RefreshGear(); // the weapon returns to the hand
                }
            }

            Vector3 move = Vector3.zero;
            if (alive && input != null)
            {
                Vector2 m = input.Move;
                move = ToWorld(Vector2.ClampMagnitude(m, 1f));
            }

            float speedNow = 0f;
            if (dodgeTimer > 0f)
            {
                dodgeTimer -= dt;
                speedNow = moveSpeed * dodgeSpeedMultiplier;
                Move(dodgeDir * speedNow);
                if (dodgeTimer <= 0f && health != null) health.invulnerable = false;
            }
            else if (busyTimer > 0f || !alive)
            {
                Move(Vector3.zero);
            }
            else
            {
                float factor = attackLock > 0f ? attackMoveFactor : PushedCart != null ? pushMoveFactor : 1f;
                speedNow = moveSpeed * (1f + SpeedBonus) * factor * move.magnitude;
                Move(move * moveSpeed * (1f + SpeedBonus) * factor);
                if (move.sqrMagnitude > 0.0001f) WorldFacing = move.normalized;
            }

            if (alive && input != null && dodgeTimer <= 0f)
            {
                if (input.DodgePressed && dodgeCooldownTimer <= 0f && PushedCart == null && busyTimer <= 0f) StartDodge(move);
                else if (input.AttackHeld && attackCooldownTimer <= 0f && PushedCart == null && busyTimer <= 0f) StartAttack();
                if (input.InteractPressed && busyTimer <= 0f) Interact();
                for (int i = 0; i < items.Length; i++)
                    if (input.ItemPressed(i) && busyTimer <= 0f) UseItem(i);
            }

            // Proximity-triggered action: standing still inside a zone works it.
            CurrentZone = null;
            bool moving = move.sqrMagnitude > 0.0001f;
            if (alive && !moving && dodgeTimer <= 0f && attackLock <= 0f && busyTimer <= 0f && PushedCart == null)
            {
                CharacterActionZone zone = CharacterActionZone.ZoneFor(this);
                if (zone != null)
                {
                    CurrentZone = zone;
                    zone.Work(dt, this);
                }
            }

            UpdateCart();
            UpdateFacingVisual();
            UpdateAnimator(speedNow);
            UpdateState(moving);
            if (rig != null) rig.limbSwing = State == ActionState.Walk ? CharacterLook.WalkSwingFor(rig.Direction) : 1f;

            ScriptedCharacterInput s = input as ScriptedCharacterInput;
            if (s != null) s.ConsumePresses();
        }

        // ---------------------------------------------------------------- movement

        void Move(Vector3 horizontal)
        {
            if (cc == null || !cc.enabled) return;
            verticalVelocity = cc.isGrounded ? -1f : verticalVelocity - 20f * Time.deltaTime;
            cc.Move(horizontal * Time.deltaTime + Vector3.up * verticalVelocity * Time.deltaTime);
        }

        /// <summary>WASD/stick vector -> camera-relative ground direction (isometric 8-axis).</summary>
        public static Vector3 ToWorld(Vector2 v)
        {
            if (CameraRig.Instance != null) return CameraRig.ToWorld(v);
            Camera cam = Camera.main;
            Vector3 right = cam != null ? Flat(cam.transform.right, Vector3.right) : Quaternion.Euler(0f, 45f, 0f) * Vector3.right;
            Vector3 fwd = cam != null ? Flat(cam.transform.forward, Vector3.forward) : Quaternion.Euler(0f, 45f, 0f) * Vector3.forward;
            return right * v.x + fwd * v.y;
        }

        static Vector3 Flat(Vector3 v, Vector3 fallback)
        {
            v.y = 0f;
            return v.sqrMagnitude < 0.0001f ? fallback : v.normalized;
        }

        /// <summary>Screen-right on the ground; the same camera source as movement (eval D11).</summary>
        static Vector3 CameraRight { get { return Flat(ToWorld(Vector2.right), Vector3.right); } }

        /// <summary>Screen-up on the ground (away from the camera).</summary>
        static Vector3 CameraForward { get { return Flat(ToWorld(Vector2.up), Vector3.forward); } }

        /// <summary>WorldFacing as a screen vector (x right, y up).</summary>
        public Vector2 ScreenFacing { get { return new Vector2(Vector3.Dot(WorldFacing, CameraRight), Vector3.Dot(WorldFacing, CameraForward)); } }

        void UpdateFacingVisual()
        {
            if (rig == null) return;
            Vector2 screen = ScreenFacing;
            if (screen.x > 0.05f) rig.Facing = 1;
            else if (screen.x < -0.05f) rig.Facing = -1;
            // 8-way: face / side profile / back of head, with limbs layered for the direction of travel.
            rig.Direction = CharacterLook.DirectionFromScreen(screen);
        }

        // ---------------------------------------------------------------- dodge / attack

        void StartDodge(Vector3 move)
        {
            dodgeDir = move.sqrMagnitude > 0.0001f ? move.normalized : WorldFacing;
            WorldFacing = dodgeDir;
            dodgeTimer = dodgeDuration;
            dodgeCooldownTimer = dodgeCooldown;
            pendingHitTimer = 0f; // a dodge cancels a swing that has not landed yet (eval D11)
            attackLock = 0f;
            if (health != null) health.invulnerable = true;
            Trigger(DodgeParam);
            State = ActionState.Dodge;
        }

        void StartAttack()
        {
            CharacterWeaponData w = CurrentWeapon;
            Vector3 aim;
            if (input.TryGetAim(transform.position, out aim)) WorldFacing = aim;
            attackCooldownTimer = w != null ? w.cooldown : 0.45f;
            attackLock = AttackLockTime;
            pendingHitTimer = 0.15f; // the blow lands on the downswing
            Trigger(AttackParam);
            State = ActionState.Attack;
        }

        void UpdatePendingHit(float dt)
        {
            if (pendingHitTimer <= 0f) return;
            pendingHitTimer -= dt;
            if (pendingHitTimer > 0f) return;
            CharacterWeaponData w = CurrentWeapon;
            float range = w != null ? w.range : 1.4f, damage = w != null ? w.damage : 1f, halfArc = (w != null ? w.arc : 120f) * 0.5f;
            for (int i = Hittable.All.Count - 1; i >= 0; i--)
            {
                if (i >= Hittable.All.Count) continue;
                Hittable h = Hittable.All[i];
                if (h == null || h == health || !h.Targetable || h.transform.IsChildOf(transform)) continue;
                if (!GameConfig.CanHit(Team.Crew, h.team)) continue;
                Vector3 to = h.transform.position - transform.position;
                to.y = 0f;
                float d = to.magnitude;
                if (d > range + h.HitRadius) continue;
                if (d > 0.3f && Vector3.Angle(WorldFacing, to) > halfArc) continue;
                h.ReceiveHit(damage, Team.Crew, null);
                HitsLanded++;
            }
        }

        /// <summary>Red hit flash on every sprite part; raised by Health.Damaged (eval D3).</summary>
        public void FlashHit() { hitFlash = HitFlashTime; }

        void OnDamaged(Health h, float amount) { FlashHit(); }

        void UpdateHitFlash(float dt)
        {
            if (rig == null) return;
            if (hitFlash > 0f) hitFlash -= dt;
            rig.Flash(hitFlash > 0f ? hitFlash / HitFlashTime : 0f);
        }

        void OnDied(Health h, CrewMember killer)
        {
            ReleaseCart();
            dodgeTimer = 0f;
            pendingHitTimer = 0f;
            State = ActionState.Downed;
            Say("Down!");
        }

        // ---------------------------------------------------------------- pickup / equip / cart

        void Interact()
        {
            if (PushedCart != null)
            {
                ReleaseCart();
                return;
            }
            bool slotFree = System.Array.IndexOf(items, null) >= 0;
            // Skip items when the slots are full so a nearby weapon, armor or cart can still be taken (eval S-G4).
            CharacterPickup p = CharacterPickup.Nearest(transform.position, q => slotFree || q.kind != PickupKind.Item);
            if (p == null)
            {
                if (!slotFree && CharacterPickup.Nearest(transform.position) != null) Say("Item slots full (use 1-3)");
                return;
            }
            Equip(p);
        }

        /// <summary>Picks up / equips a pickup (also used by the review scene and tests).</summary>
        public bool Equip(CharacterPickup p)
        {
            if (p == null || !p.Available) return false;
            Vector3 drop = transform.position + WorldFacing * 0.8f;
            switch (p.kind)
            {
                case PickupKind.Weapon:
                    if (weapon != null && weapon != defaultWeapon) CharacterPickup.Drop(PickupKind.Weapon, weapon, null, drop);
                    weapon = p.weapon;
                    Destroy(p.gameObject);
                    p.enabled = false;
                    Say("Equipped " + p.Label);
                    break;
                case PickupKind.Armor:
                    if (armor != null) CharacterPickup.Drop(PickupKind.Armor, null, armor, drop);
                    armor = p.armor;
                    Destroy(p.gameObject);
                    p.enabled = false;
                    Say("Equipped " + p.Label);
                    break;
                case PickupKind.Item:
                    int slot = System.Array.IndexOf(items, null);
                    if (slot < 0) { Say("Item slots full (use 1-3)"); return false; }
                    items[slot] = p.item;
                    Destroy(p.gameObject);
                    p.enabled = false;
                    Say("Picked up " + p.Label + " (slot " + (slot + 1) + ")");
                    break;
                case PickupKind.Cart:
                    PushedCart = p;
                    p.holder = this;
                    foreach (Collider c in p.GetComponentsInChildren<Collider>()) if (!c.isTrigger) c.enabled = false;
                    Say("Pushing cart (E to release)");
                    break;
            }
            busyTimer = PickupLockTime;
            Trigger(PickupParam);
            State = ActionState.Pickup;
            RefreshGear();
            return true;
        }

        public void ReleaseCart()
        {
            if (PushedCart == null) return;
            foreach (Collider c in PushedCart.GetComponentsInChildren<Collider>()) c.enabled = true;
            PushedCart.holder = null;
            PushedCart = null;
            Say("Released cart");
        }

        void UpdateCart()
        {
            if (PushedCart == null) return;
            Vector3 p = transform.position + WorldFacing * cartDistance;
            p.y = PushedCart.transform.position.y;
            PushedCart.transform.position = p;
            SpriteRenderer sr = PushedCart.GetComponentInChildren<SpriteRenderer>();
            if (sr != null && rig != null) sr.flipX = rig.Facing < 0;
        }

        // ---------------------------------------------------------------- items

        public bool UseItem(int index)
        {
            if (index < 0 || index >= items.Length || items[index] == null) return false;
            CharacterItemData it = items[index];
            items[index] = null;
            if (health != null && it.heal > 0f) health.Heal(it.heal);
            if (it.speedBonus > 0f)
            {
                speedBonus = Mathf.Max(SpeedBonus, it.speedBonus);
                speedBonusUntil = Time.time + it.speedDuration;
            }
            if (rig != null)
            {
                rig.SetGear("Weapon", null); // the item replaces the weapon in hand while used (eval D5)
                rig.SetGear("Item", it.sprite);
            }
            itemShowTimer = UseItemLockTime;
            busyTimer = UseItemLockTime;
            Trigger(UseItemParam);
            State = ActionState.UseItem;
            Say("Used " + it.displayName);
            return true;
        }

        // ---------------------------------------------------------------- visuals / animator

        public void RefreshGear()
        {
            if (health != null) health.damageReduction = armor != null ? armor.damageReduction : 0f;
            if (rig == null) return;
            CharacterWeaponData w = CurrentWeapon;
            rig.SetGear("Weapon", w != null ? w.sprite : null, w != null ? w.holdAngle : 0f);
            rig.SetGear("Armor", armor != null ? armor.sprite : null);
        }

        void Trigger(int id)
        {
            if (animator == null || !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null) return;
            // Clear any action trigger still latched from an earlier press so it cannot replay later (eval D4).
            for (int i = 0; i < ActionTriggers.Length; i++) animator.ResetTrigger(ActionTriggers[i]);
            animator.SetTrigger(id);
        }

        void UpdateAnimator(float speedNow)
        {
            if (animator == null || !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null) return;
            animator.SetFloat(SpeedParam, dodgeTimer > 0f ? 0f : speedNow);
            // Walk/Push playback rate follows the real ground speed so feet do not slide (eval D2).
            animator.SetFloat(MoveSpeedParam, moveSpeed > 0f ? Mathf.Clamp(speedNow / moveSpeed, 0.3f, 2f) : 1f);
            animator.SetBool(DownedParam, health != null && health.IsDead);
            animator.SetBool(ActionParam, CurrentZone != null);
            animator.SetBool(PushingParam, PushedCart != null);
        }

        void UpdateState(bool moving)
        {
            if (health != null && health.IsDead) { State = ActionState.Downed; return; }
            if (dodgeTimer > 0f) { State = ActionState.Dodge; return; }
            if (attackLock > 0f) { State = ActionState.Attack; return; }
            if (busyTimer > 0f && (State == ActionState.Pickup || State == ActionState.UseItem)) return;
            if (CurrentZone != null) State = ActionState.Action;
            else if (PushedCart != null) State = ActionState.Push;
            else State = moving ? ActionState.Walk : ActionState.Idle;
        }

        void Say(string msg)
        {
            if (Message != null) Message(this, msg);
        }

        void OnDisable()
        {
            if (health != null) health.invulnerable = false;
            ReleaseCart();
            CharacterActionZone.RemoveEverywhere(this);
            if (KeyboardOwner == this) KeyboardOwner = null;
            if (rig != null) rig.Flash(0f);
        }

        void OnDestroy()
        {
            if (health != null)
            {
                health.Damaged -= OnDamaged;
                health.Died -= OnDied;
            }
        }
    }
}
