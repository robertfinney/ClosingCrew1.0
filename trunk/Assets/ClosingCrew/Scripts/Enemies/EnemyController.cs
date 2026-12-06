using UnityEngine;

namespace ClosingCrew
{
    /// <summary>Per-type combat tuning. Lock times equal the type's Attack / Dodge clip lengths (asserted by tests).</summary>
    [System.Serializable]
    public struct EnemyStats
    {
        public float maxHealth, moveSpeed, damage, attackRange, attackCooldown, attackLockTime, hitDelay;
        public float dodgeDuration, dodgeSpeedMultiplier, dodgeCooldown, dodgeChance, aggroRange, attackArc;

        public static EnemyStats For(EnemyType t)
        {
            switch (t)
            {
                case EnemyType.Zombie:
                    return new EnemyStats { maxHealth = 5f, moveSpeed = 2.6f, damage = 1f, attackRange = 1.25f, attackCooldown = 1.2f, attackLockTime = 0.6f, hitDelay = 0.3f,
                        dodgeDuration = 0.4f, dodgeSpeedMultiplier = 2f, dodgeCooldown = 3f, dodgeChance = 0.15f, aggroRange = 11f, attackArc = 110f };
                case EnemyType.Alien:
                    return new EnemyStats { maxHealth = 5f, moveSpeed = 4.2f, damage = 2f, attackRange = 1.5f, attackCooldown = 1.1f, attackLockTime = 0.45f, hitDelay = 0.18f,
                        dodgeDuration = 0.3f, dodgeSpeedMultiplier = 3.2f, dodgeCooldown = 1.6f, dodgeChance = 0.55f, aggroRange = 14f, attackArc = 100f };
                case EnemyType.Demon:
                    return new EnemyStats { maxHealth = 12f, moveSpeed = 3.6f, damage = 3f, attackRange = 1.65f, attackCooldown = 1.3f, attackLockTime = 0.6f, hitDelay = 0.28f,
                        dodgeDuration = 0.35f, dodgeSpeedMultiplier = 2.6f, dodgeCooldown = 2.2f, dodgeChance = 0.3f, aggroRange = 13f, attackArc = 140f };
                case EnemyType.TentacleBeast:
                    return new EnemyStats { maxHealth = 10f, moveSpeed = 3f, damage = 2f, attackRange = 2.1f, attackCooldown = 1.2f, attackLockTime = 0.6f, hitDelay = 0.3f,
                        dodgeDuration = 0.4f, dodgeSpeedMultiplier = 2.2f, dodgeCooldown = 2.6f, dodgeChance = 0.2f, aggroRange = 9f, attackArc = 160f };
                // Giant worm: rears back and lunges far, ducks into its hole to dodge. Health, speed, damage, attack
                // interval and aggro come from GameConfig.GiantWorm so a balance pass there reaches the review scene and AI
                // (eval D13).
                case EnemyType.GiantWorm:
                    return FromDef(GameConfig.GiantWorm, new EnemyStats { attackRange = 1.6f, attackLockTime = 0.6f, hitDelay = 0.34f,
                        dodgeDuration = 0.45f, dodgeSpeedMultiplier = 2f, dodgeCooldown = 2.6f, dodgeChance = 0.25f, attackArc = 100f });
                // Synthetic robot: a slow, heavy piston punch / blade thrust and a quick servo side-step (balance from
                // GameConfig.SyntheticRobot).
                case EnemyType.Robot:
                    return FromDef(GameConfig.SyntheticRobot, new EnemyStats { attackRange = 1.45f, attackLockTime = 0.55f, hitDelay = 0.27f,
                        dodgeDuration = 0.3f, dodgeSpeedMultiplier = 2.8f, dodgeCooldown = 2.4f, dodgeChance = 0.25f, attackArc = 110f });
                // The boss-only types (LEV-61) have no regular stats: they are their boss.
                case EnemyType.Werewolf:
                case EnemyType.Bigfoot:
                case EnemyType.Lizard:
                    return ForBoss(EnemyAppearance.BossKindOf(t));
                default:
                    return new EnemyStats { maxHealth = 6f, moveSpeed = 3.8f, damage = 1.5f, attackRange = 1.4f, attackCooldown = 1f, attackLockTime = 0.45f, hitDelay = 0.15f,
                        dodgeDuration = 0.35f, dodgeSpeedMultiplier = 3f, dodgeCooldown = 2f, dodgeChance = 0.35f, aggroRange = 12f, attackArc = 120f };
            }
        }

        /// <summary>The stats of an appearance: its boss's for the boss size class, its type's otherwise.</summary>
        public static EnemyStats For(EnemyAppearance a)
        {
            return a != null && a.IsBoss ? ForBoss(a.BossKind) : For(a != null ? a.type : EnemyType.Human);
        }

        /// <summary>
        /// A work-day-3 boss body (LEV-61). Health, speed, damage, attack interval and aggro come from the GameConfig boss
        /// def, the reach from its BossDef; bosses never dodge. attackLockTime is the boss's Attack clip length and
        /// hitDelay its hit frame (the brain lands the regular attack after hitDelay, then keeps the boss planted for
        /// BossDef.recoverTime).
        /// </summary>
        public static EnemyStats ForBoss(BossKind k)
        {
            EnemyDef def = GameConfig.Boss(k);
            EnemyStats s = new EnemyStats { attackRange = def.boss.reach, attackArc = 160f, dodgeDuration = 0.3f, dodgeSpeedMultiplier = 1.5f, dodgeCooldown = 4f, dodgeChance = 0f };
            switch (k)
            {
                case BossKind.TentacleBeast: s.attackLockTime = 1f; s.hitDelay = 0.5f; break;   // tentacle lash
                case BossKind.Worm: s.attackLockTime = 0.9f; s.hitDelay = 0.45f; break;         // lunging bite
                case BossKind.Werewolf: s.attackLockTime = 0.7f; s.hitDelay = 0.32f; break;     // claw swipe
                case BossKind.Bigfoot: s.attackLockTime = 1f; s.hitDelay = 0.5f; break;         // haymaker
                default: s.attackLockTime = 1.1f; s.hitDelay = 0.55f; break;                    // tail sweep
            }
            return FromDef(def, s);
        }

        /// <summary>The body's attack and dodge tuning, with the prototype's balance (health, speed, damage, attack
        /// interval, aggro range) taken from the night-event EnemyDef.</summary>
        static EnemyStats FromDef(EnemyDef def, EnemyStats s)
        {
            s.maxHealth = def.health;
            s.moveSpeed = def.speed;
            s.damage = def.damage;
            s.attackCooldown = def.attackInterval;
            s.aggroRange = def.aggroRange;
            return s;
        }
    }

    /// <summary>
    /// Agency for a generated enemy prefab (Enemy Generator Pipeline):
    ///   Idle            nothing to do (or Hold mode)
    ///   8-axis movement camera-relative on the isometric ground; in AI mode it chases the nearest crew / customer
    ///   Attack          a melee strike (weapon, claws, talons, tentacles, a worm's lunge-bite or a robot's punch / blade)
    ///                   that hits Crew and Customer Health in an arc
    ///   Dodge           a short invulnerable dash; AI dodges a crew member's swing aimed at it (chance per type)
    /// Control modes: AI (the game), Player (keyboard + mouse, for human review: WASD, left click, space), Scripted
    /// (tests and the Enemy Evaluator Agent, through ScriptedCharacterInput), Hold (stand still for review), Puppet (the
    /// game's night events: the prototype <see cref="Enemy"/> paths, targets and deals damage, this body animates,
    /// faces, flashes, dodges away from crew swings and dies; see EnemyPrefabSet).
    /// Drives the Animator parameters Speed, MoveSpeed, Dead and the Attack / Dodge triggers, and turns the rig to the 8
    /// screen directions (face, side profile, back of head) exactly like CrewMemberInput. Never uses CrewMemberInput.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [DisallowMultipleComponent]
    public class EnemyController : MonoBehaviour
    {
        public enum ControlMode { AI, Player, Scripted, Hold, Puppet }
        public enum EnemyState { Idle, Walk, Attack, Dodge, Dead }

        public static readonly int SpeedParam = Animator.StringToHash("Speed");
        public static readonly int MoveSpeedParam = Animator.StringToHash("MoveSpeed");
        public static readonly int AttackParam = Animator.StringToHash("Attack");
        public static readonly int DodgeParam = Animator.StringToHash("Dodge");
        public static readonly int DeadParam = Animator.StringToHash("Dead");
        public const float HitFlashTime = 0.18f;
        /// <summary>A19: a corpse holds this long before it fades out...</summary>
        public const float CorpseHold = 4f;
        /// <summary>...over this long (alpha 1 to 0).</summary>
        public const float CorpseFadeTime = 0.6f;
        /// <summary>A19: in the game an Enemy removes its body this long after death (Enemy.OnDied, host; LAN clients
        /// lose it with the host's despawn), so the fade has to finish by then.</summary>
        public const float GameCorpseLinger = 1.5f;

        [Header("Control")]
        public ControlMode mode = ControlMode.AI;

        [Header("Rig")]
        public EnemyRig rig;
        public Animator animator;
        public Health health;

        [Header("Type")]
        public EnemyType enemyType;
        [Tooltip("Regular, or the boss size class (a work-day-3 boss body, LEV-61).")]
        public EnemySize size = EnemySize.Regular;
        public EnemyStats stats = EnemyStats.For(EnemyType.Human);
        [Tooltip("Puppet bodies: the footprint the brain's NavMeshAgent takes (0 = leave the agent as the brain made it). " +
                 "The bosses' bodies are huge, so their agents are sized with them.")]
        public float navRadius;
        public float navHeight;
        [Tooltip("Seconds after death before the enemy is destroyed (0 = stays down, e.g. in the review scene).")]
        public float despawnDelay = 5f;
        [Tooltip("Max degrees per second the AI may turn while an attack winds up (the swing is telegraphed and dodgeable).")]
        public float windUpTurnRate = 90f;
        /// <summary>Puppet bodies that never hop away from crew swings (the work-day-3 bosses).</summary>
        public bool neverDodges;

        public EnemyState State { get; private set; }
        public Vector3 WorldFacing { get; private set; }
        public bool IsDodging { get { return dodgeTimer > 0f; } }
        public bool IsDead { get { return health != null && health.IsDead; } }
        public bool IsBoss { get { return size == EnemySize.Boss; } }
        public Health Target { get; private set; }
        public int HitsLanded { get; private set; }
        public int DodgesStarted { get; private set; }

        public event System.Action<EnemyController, string> Message;

        ICharacterInput input;
        CharacterController cc;
        float verticalVelocity;
        float dodgeTimer, dodgeCooldownTimer;
        Vector3 dodgeDir;
        float attackCooldownTimer, attackLock, pendingHitTimer;
        float hitFlash, retargetTimer, deadTimer;
        bool deathFxPlayed;
        Enemy gameEnemy;
        bool gameEnemyChecked;
        // Crew attackers per Health: the sprite crew (CrewMemberInput) or the prototype game's CrewMember.
        readonly System.Collections.Generic.Dictionary<Health, Component> crewCache = new System.Collections.Generic.Dictionary<Health, Component>();
        readonly System.Collections.Generic.HashSet<Component> swingsSeen = new System.Collections.Generic.HashSet<Component>();
        Vector3 lastPosition;
        UnityEngine.AI.NavMeshAgent agent;
        System.Random rng;

        public ScriptedCharacterInput Scripted { get { return input as ScriptedCharacterInput; } }

        void Awake()
        {
            cc = GetComponent<CharacterController>();
            cc.minMoveDistance = 0f;
            if (rig == null) rig = GetComponentInChildren<EnemyRig>();
            if (animator == null && rig != null) animator = rig.GetComponent<Animator>();
            if (health == null) health = GetComponent<Health>();
            if (health != null)
            {
                health.team = Team.Enemy;
                health.Init(stats.maxHealth);
                health.Damaged += OnDamaged;
                health.Died += OnDied;
            }
            rng = new System.Random(name.GetHashCode() ^ UnityEngine.Random.Range(int.MinValue, int.MaxValue));
            WorldFacing = -Flat(CrewMemberInput.ToWorld(Vector2.up), Vector3.forward); // spawn facing the camera
            SetMode(mode);
        }

        /// <summary>Switches who drives the enemy. Player takes the keyboard + mouse (one enemy at a time).</summary>
        public void SetMode(ControlMode m)
        {
            mode = m;
            switch (m)
            {
                case ControlMode.Player: input = new PlayerCharacterInput(PlayerInputSource.KeyboardMouse()); break;
                case ControlMode.Scripted: input = new ScriptedCharacterInput(); break;
                default: input = null; break;
            }
            if (m == ControlMode.Puppet)
            {
                // The brain moves the transform (NavMeshAgent or straight line) and destroys the corpse itself.
                if (cc != null) cc.enabled = false;
                despawnDelay = 0f;
                lastPosition = transform.position;
                agent = GetComponent<UnityEngine.AI.NavMeshAgent>();
                SizeAgent(agent);
            }
        }

        /// <summary>Gives the brain's NavMeshAgent this body's footprint (bosses: radius 1-1.4, height = the body).</summary>
        public void SizeAgent(UnityEngine.AI.NavMeshAgent a)
        {
            if (a == null || navRadius <= 0f) return;
            a.radius = navRadius;
            a.height = navHeight > 0f ? navHeight : a.height;
        }

        /// <summary>Puppet: the brain swings at a point (the prototype Enemy applies the damage itself).</summary>
        public void PuppetAttack(Vector3 targetPoint)
        {
            if (IsDead || dodgeTimer > 0f) return;
            Face(targetPoint - transform.position);
            attackLock = stats.attackLockTime;
            Trigger(AttackParam);
            State = EnemyState.Attack;
        }

        /// <summary>Puppet: turn toward a point (standing at a wall or a target).</summary>
        public void PuppetFace(Vector3 point)
        {
            if (attackLock <= 0f && dodgeTimer <= 0f) Face(point - transform.position);
        }

        void PuppetUpdate(float dt)
        {
            if (agent == null) agent = GetComponent<UnityEngine.AI.NavMeshAgent>();
            Vector3 delta = transform.position - lastPosition;
            delta.y = 0f;
            float speedNow = dt > 0f ? delta.magnitude / dt : 0f;
            if (dodgeTimer > 0f)
            {
                dodgeTimer -= dt;
                Displace(dodgeDir * stats.moveSpeed * stats.dodgeSpeedMultiplier * dt);
                if (dodgeTimer <= 0f && health != null) health.invulnerable = false;
                speedNow = 0f;
            }
            else
            {
                if (speedNow > 0.2f && attackLock <= 0f) WorldFacing = delta.normalized;
                Vector3 away;
                // The prototype crew's hit lands as the swing starts, so the body evades the follow-up swings instead.
                if (Net.Simulates && !neverDodges && NewSwingAimedAtMe(out away) && dodgeCooldownTimer <= 0f && attackLock <= 0f)
                {
                    Vector3 a = away.sqrMagnitude > 0.0001f ? away.normalized : -WorldFacing;
                    Vector3 side = Vector3.Cross(Vector3.up, a) * (rng.NextDouble() < 0.5 ? 1f : -1f);
                    StartDodge((side + a * 0.6f).normalized);
                    WorldFacing = -a; // keep facing the attacker while hopping away
                }
            }
            lastPosition = transform.position;
            UpdateFacingVisual();
            UpdateAnimator(speedNow);
            UpdateState(speedNow > 0.2f);
            if (rig != null) rig.limbSwing = LimbSwingFor(enemyType, State, rig.Direction);
        }

        void Displace(Vector3 offset)
        {
            if (agent != null && agent.enabled && agent.isOnNavMesh) agent.Move(offset);
            else transform.position += offset;
        }

        public ScriptedCharacterInput UseScriptedInput()
        {
            SetMode(ControlMode.Scripted);
            return Scripted;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            dodgeCooldownTimer -= dt;
            attackCooldownTimer -= dt;
            attackLock -= dt;
            UpdateHitFlash(dt);
            UpdatePendingHit(dt);

            if (IsDead)
            {
                Move(Vector3.zero);
                State = EnemyState.Dead;
                UpdateAnimator(0f);
                if (!deathFxPlayed) PlayDeathFx();
                UpdateRobotSparks(dt);
                // R2 / D3: a game enemy's Puppet body has despawnDelay 0 (its Enemy removes it), so the fade used to
                // be skipped and the corpse popped out. It fades here too; only the removal stays with the Enemy.
                if (despawnDelay > 0f || IsGameCorpse)
                {
                    deadTimer += dt;
                    UpdateCorpseFade();
                    if (despawnDelay > 0f && deadTimer >= despawnDelay) Destroy(gameObject);
                }
                return;
            }

            if (mode == ControlMode.Puppet)
            {
                PuppetUpdate(dt);
                return;
            }

            Vector3 move = Vector3.zero;
            bool wantAttack = false, wantDodge = false;
            GameManager gm = GameManager.Instance;
            bool paused = gm != null && gm.State != GameState.Playing; // like the prototype Enemy: only act during play
            if (mode == ControlMode.AI && !paused) Think(dt, out move, out wantAttack, out wantDodge);
            else if (input != null)
            {
                move = CrewMemberInput.ToWorld(Vector2.ClampMagnitude(input.Move, 1f));
                wantAttack = input.AttackHeld;
                wantDodge = input.DodgePressed;
            }

            float speedNow = 0f;
            if (dodgeTimer > 0f)
            {
                dodgeTimer -= dt;
                speedNow = stats.moveSpeed * stats.dodgeSpeedMultiplier;
                Move(dodgeDir * speedNow);
                if (dodgeTimer <= 0f && health != null) health.invulnerable = false;
            }
            else
            {
                float factor = attackLock > 0f ? 0.25f : 1f;
                speedNow = stats.moveSpeed * factor * move.magnitude;
                Move(move * stats.moveSpeed * factor);
                if (move.sqrMagnitude > 0.0001f && attackLock <= 0f) WorldFacing = move.normalized;
                if (wantDodge && dodgeCooldownTimer <= 0f) StartDodge(move);
                else if (wantAttack && attackCooldownTimer <= 0f && attackLock <= 0f) StartAttack();
            }

            UpdateFacingVisual();
            UpdateAnimator(speedNow);
            UpdateState(move.sqrMagnitude > 0.0001f);
            if (rig != null) rig.limbSwing = LimbSwingFor(enemyType, State, rig.Direction);

            ScriptedCharacterInput s = input as ScriptedCharacterInput;
            if (s != null) s.ConsumePresses();
        }

        /// <summary>How much animated limb rotation survives for a state and view. Walk is damped toward / away from the
        /// camera like the crew. A zombie's forward reach is a profile pose, so facing / backing the camera its arms are
        /// foreshortened in every state, not only while walking (eval D3).</summary>
        public static float LimbSwingFor(EnemyType type, EnemyState state, CharacterDirection d)
        {
            if (type == EnemyType.TentacleBeast || type == EnemyType.GiantWorm || state == EnemyState.Dead || state == EnemyState.Dodge) return 1f;
            if (state == EnemyState.Walk || type == EnemyType.Zombie) return CharacterLook.WalkSwingFor(d);
            return 1f;
        }

        /// <summary>How much of a giant worm's animated body curve survives for a state and view (see
        /// <see cref="EnemyRig.DampChain"/>): full in profile, mostly straightened facing / backing the camera, a little on
        /// the diagonals. The dodge and the death fold the column down into its hole rather than leaning it side-on, so
        /// they are never damped (damped, a dead worm facing the camera would still stand nearly full height). Other
        /// types: 1.</summary>
        public static float ChainSwingFor(EnemyType type, EnemyState state, CharacterDirection d)
        {
            if (type != EnemyType.GiantWorm || state == EnemyState.Dead || state == EnemyState.Dodge) return 1f;
            if (CharacterLook.ViewOf(d) == HeadView.Side) return 1f;
            return CharacterLook.HasFarLeg(d) ? 0.75f : 0.45f;
        }

        /// <summary>How much of a humanoid boss's animated body lean (Hips, Torso, Neck, Head) survives for a view (see
        /// <see cref="EnemyRig.DampLean"/>). The boss clips lean the body forward and back the way it reads in profile; facing
        /// or backing the camera that lean is toward / away from the viewer, so drawn in the picture plane it would tip the
        /// whole body sideways. Death is never damped (the topple is the fall). Other enemies: 1.</summary>
        public static float LeanFor(EnemyType type, EnemySize size, EnemyState state, CharacterDirection d)
        {
            if (size != EnemySize.Boss || !EnemyAppearance.IsBossOnlyType(type) || state == EnemyState.Dead) return 1f;
            if (CharacterLook.ViewOf(d) == HeadView.Side) return 1f;
            return CharacterLook.HasFarLeg(d) ? 0.7f : 0.35f;
        }

        /// <summary>Seconds a worm's body-curve damping takes to swing fully between views or states (eval D10: no
        /// one-frame snap when it dies or turns).</summary>
        public const float ChainBlendTime = 0.2f;

        float chainSwing = -1f; // < 0: not set yet, start at the target

        /// <summary>The body-curve damping applied on the last frame (giant worms; 1 for other types).</summary>
        public float ChainSwing { get { return chainSwing < 0f ? 1f : chainSwing; } }

        /// <summary>After the Animator has posed the rig: a robot thrusts with the arm that carries its blade (the near arm
        /// on diagonals and in profile, LEV-54), and a dead robot rests on the ground line in every view instead of
        /// sinking a shoulder into it (LEV-56; the standing foot line is measured once while it idles); a worm's body
        /// curve is foreshortened for the view, easing toward the target so a death or a turn does not snap the curve in
        /// one frame.</summary>
        void LateUpdate()
        {
            if (rig == null || animator == null || !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null) return;
            if (IsBoss)
            {
                rig.DampLean(LeanFor(enemyType, size, State, rig.Direction));
                rig.AimBreath(); // LEV-71 D4: the lizard's spray ends on its cone's far edge whatever the head does
            }
            if (enemyType == EnemyType.Robot)
            {
                // Each frame lifts only what that frame's pose needs (LEV-56 merge): holding the largest lift of the
                // fall kept a mid-topple lift under the lying corpse, so it hovered (Trooper facing: 0.24 above the line).
                if (State == EnemyState.Dead) { rig.RestOnGround(0f); return; }
                if (State == EnemyState.Attack) rig.MirrorThrust();
                else if (State == EnemyState.Idle && !rig.HasFootLine) rig.MeasureFootLine();
                return;
            }
            if (enemyType != EnemyType.GiantWorm) return;
            float target = ChainSwingFor(enemyType, State, rig.Direction);
            chainSwing = chainSwing < 0f ? target : Mathf.MoveTowards(chainSwing, target, Time.deltaTime / ChainBlendTime);
            rig.DampChain(chainSwing);
        }

        // ---------------------------------------------------------------- AI

        void Think(float dt, out Vector3 move, out bool attack, out bool dodge)
        {
            move = Vector3.zero;
            attack = false;
            dodge = false;
            retargetTimer -= dt;
            if (retargetTimer <= 0f || Target == null || Target.IsDead || !Target.isActiveAndEnabled)
            {
                retargetTimer = 0.5f;
                Target = FindTarget();
            }
            if (Target == null) return;

            Vector3 to = Target.transform.position - transform.position;
            to.y = 0f;
            float d = to.magnitude;

            // Dodge any crew member's swing aimed at us as it starts (once per swing; eval D6: not only the target's).
            Vector3 threat;
            // Swings seen while committed to our own attack are consumed, never dodged late (after they already landed).
            if (NewSwingAimedAtMe(out threat) && dodgeCooldownTimer <= 0f && attackLock <= 0f)
            {
                dodge = true;
                Vector3 away = threat.sqrMagnitude > 0.0001f ? threat.normalized : -WorldFacing;
                Vector3 side = Vector3.Cross(Vector3.up, away) * (rng.NextDouble() < 0.5 ? 1f : -1f);
                move = (side + away * 0.6f).normalized; // sidestep and back off
                return;
            }

            if (attackLock > 0f)
            {
                // Winding up / recovering: feet planted (no slide) and the swing only turns slowly (eval D5).
                if (d > 0.01f) WorldFacing = Vector3.RotateTowards(WorldFacing, to / d, windUpTurnRate * Mathf.Deg2Rad * dt, 0f);
                return;
            }
            if (d > stats.attackRange * 0.85f) move = to / Mathf.Max(d, 0.001f);
            else
            {
                if (d > 0.01f) WorldFacing = to / d;
                attack = true;
            }
        }

        /// <summary>True once per crew swing that starts within reach and faces us; away = direction away from it.</summary>
        bool NewSwingAimedAtMe(out Vector3 away)
        {
            away = Vector3.zero;
            bool found = false;
            for (int i = 0; i < Hittable.All.Count; i++)
            {
                Health h = Hittable.All[i] as Health;
                if (h == null || h.team != Team.Crew || h.IsDead) continue;
                Component crew;
                if (!crewCache.TryGetValue(h, out crew))
                {
                    crew = h.GetComponent<CrewMemberInput>();
                    if (crew == null) crew = h.GetComponent<CrewMember>();
                    crewCache[h] = crew;
                }
                if (crew == null) continue;
                Vector3 facing;
                if (!Swinging(crew, out facing)) { swingsSeen.Remove(crew); continue; }
                if (!swingsSeen.Add(crew)) continue; // already judged this swing
                Vector3 to = transform.position - crew.transform.position;
                to.y = 0f;
                if (to.magnitude > 2.6f || Vector3.Angle(facing, to) > 70f) continue;
                if (rng.NextDouble() >= stats.dodgeChance) continue;
                away = to;
                found = true;
            }
            return found;
        }

        static bool Swinging(Component crew, out Vector3 facing)
        {
            CrewMemberInput sprite = crew as CrewMemberInput;
            if (sprite != null) { facing = sprite.WorldFacing; return sprite.State == CrewMemberInput.ActionState.Attack; }
            CrewMember proto = crew as CrewMember;
            if (proto != null) { facing = proto.Facing; return proto.IsSwinging; }
            facing = Vector3.zero;
            return false;
        }

        Health FindTarget()
        {
            Health best = null;
            float bestD = stats.aggroRange;
            for (int i = 0; i < Hittable.All.Count; i++)
            {
                Health h = Hittable.All[i] as Health;
                if (h == null || h.IsDead || h == health) continue;
                if (h.team != Team.Crew && h.team != Team.Customer) continue;
                Vector3 to = h.transform.position - transform.position;
                to.y = 0f;
                float d = to.magnitude - (h.team == Team.Crew ? 1.5f : 0f); // prefer crew, like the prototype's enemies
                if (d < bestD) { bestD = d; best = h; }
            }
            return best;
        }

        // ---------------------------------------------------------------- movement

        void Move(Vector3 horizontal)
        {
            if (cc == null || !cc.enabled) return;
            verticalVelocity = cc.isGrounded ? -1f : verticalVelocity - 20f * Time.deltaTime;
            cc.Move(horizontal * Time.deltaTime + Vector3.up * verticalVelocity * Time.deltaTime);
        }

        static Vector3 Flat(Vector3 v, Vector3 fallback)
        {
            v.y = 0f;
            return v.sqrMagnitude < 0.0001f ? fallback : v.normalized;
        }

        static Vector3 CameraRight { get { return Flat(CrewMemberInput.ToWorld(Vector2.right), Vector3.right); } }
        static Vector3 CameraForward { get { return Flat(CrewMemberInput.ToWorld(Vector2.up), Vector3.forward); } }

        /// <summary>WorldFacing as a screen vector (x right, y up).</summary>
        public Vector2 ScreenFacing { get { return new Vector2(Vector3.Dot(WorldFacing, CameraRight), Vector3.Dot(WorldFacing, CameraForward)); } }

        void UpdateFacingVisual()
        {
            if (rig == null) return;
            Vector2 screen = ScreenFacing;
            if (screen.x > 0.05f) rig.Facing = 1;
            else if (screen.x < -0.05f) rig.Facing = -1;
            rig.Direction = CharacterLook.DirectionFromScreen(screen);
        }

        /// <summary>Faces a world direction now (review / tests).</summary>
        public void Face(Vector3 worldDir)
        {
            worldDir.y = 0f;
            if (worldDir.sqrMagnitude < 0.0001f) return;
            WorldFacing = worldDir.normalized;
            UpdateFacingVisual();
        }

        // ---------------------------------------------------------------- attack / dodge

        void StartDodge(Vector3 move)
        {
            dodgeDir = move.sqrMagnitude > 0.0001f ? move.normalized : -WorldFacing; // no direction: hop back
            dodgeTimer = stats.dodgeDuration;
            dodgeCooldownTimer = stats.dodgeCooldown;
            pendingHitTimer = 0f;
            attackLock = 0f;
            if (health != null) health.invulnerable = true;
            Trigger(DodgeParam);
            State = EnemyState.Dodge;
            DodgesStarted++;
            Say("Dodge");
        }

        void StartAttack()
        {
            Vector3 aim;
            if (input != null && input.TryGetAim(transform.position, out aim)) WorldFacing = aim;
            attackCooldownTimer = stats.attackCooldown;
            attackLock = stats.attackLockTime;
            pendingHitTimer = stats.hitDelay;
            Trigger(AttackParam);
            State = EnemyState.Attack;
        }

        void UpdatePendingHit(float dt)
        {
            if (pendingHitTimer <= 0f) return;
            pendingHitTimer -= dt;
            if (pendingHitTimer > 0f || IsDead || !Net.Simulates) return;
            float halfArc = stats.attackArc * 0.5f;
            for (int i = Hittable.All.Count - 1; i >= 0; i--)
            {
                if (i >= Hittable.All.Count) continue;
                Hittable h = Hittable.All[i];
                if (h == null || h == health || !h.Targetable || h.transform.IsChildOf(transform)) continue;
                if (!GameConfig.CanHit(Team.Enemy, h.team)) continue;
                Vector3 to = h.transform.position - transform.position;
                to.y = 0f;
                float d = to.magnitude;
                if (d > stats.attackRange + h.HitRadius) continue;
                if (d > 0.3f && Vector3.Angle(WorldFacing, to) > halfArc) continue;
                h.ReceiveHit(stats.damage, Team.Enemy, null);
                HitsLanded++;
            }
        }

        /// <summary>White-then-cream hit flash (A29) and a hit-stop on this enemy's rig: 50 ms for a light hit, 80 ms
        /// for a heavy one (LAN clients via Health.SetReplicated, which reports the same amount).</summary>
        void OnDamaged(Health h, float amount)
        {
            hitFlash = HitFlashTime;
            if (rig == null) return;
            rig.Flash(1f);
            rig.HitStop(IsHeavyHit(amount, h != null ? h.max : stats.maxHealth) ? CharacterRig.HeavyHitStopTime : CharacterRig.HitStopTime);
        }

        /// <summary>A29: a heavy hit takes a quarter of the body's health, or 2 or more.</summary>
        public static bool IsHeavyHit(float amount, float maxHealth)
        {
            return amount >= Mathf.Min(2f, Mathf.Max(0.01f, maxHealth * 0.25f));
        }

        // ---------------------------------------------------------------- death (A19)

        /// <summary>
        /// A19: the death puff, played once when the body goes down: three smoke puffs (FlamePuff.Smoke, pooled,
        /// size 0.15 to 0.45 over 0.6 s), a 0.3 s ink ring on the floor and an ink splat under the corpse (#3E0806,
        /// zombies #2A3A1C). Triggered by the health reaching 0, which LAN clients get in the snapshot, so every PC
        /// plays it at the same place; the random bits (puff drift, splat frame) are cosmetic only.
        /// R2 / A20: a robot also throws cold (metal) hit sparks from the chest as it goes down, and again when it
        /// lands (<see cref="RobotLandSparkTime"/>). R2 / A47: on Mobile, past the particle budget, one puff instead of three.
        /// </summary>
        void PlayDeathFx()
        {
            deathFxPlayed = true;
            Transform world = transform.parent;
            if (world == null) return;
            float scale = IsBoss ? 2.5f : 1f;
            Vector3 p = transform.position;
            Vector3 floor = new Vector3(p.x, p.y + 0.03f, p.z);
            Vfx.InkSplat(world, floor, enemyType == EnemyType.Zombie ? Vfx.SplatZombie : Vfx.SplatBlood, scale);
            Vfx.InkRing(world, floor + Vector3.up * 0.02f, scale);
            int puffs = Vfx.Afford(Vfx.HitSparksMobile * 2) ? 3 : 1;
            for (int i = 0; i < puffs; i++)
            {
                float a = i * 2.1f + Random.Range(-0.4f, 0.4f);
                FlamePuff.Smoke(world, p + new Vector3(Mathf.Cos(a) * 0.25f * scale, 0.5f, Mathf.Sin(a) * 0.25f * scale));
            }
            if (enemyType == EnemyType.Robot)
            {
                Vfx.HitSpark(world, p + Vector3.up * 0.9f * scale, false);
                robotSparkTimer = RobotLandSparkTime;
            }
        }

        /// <summary>A20: seconds into a robot's 0.6 s death clip when it hits the floor (the second burst of sparks).</summary>
        public const float RobotLandSparkTime = 0.45f;
        float robotSparkTimer;

        void UpdateRobotSparks(float dt)
        {
            if (robotSparkTimer <= 0f) return;
            robotSparkTimer -= dt;
            if (robotSparkTimer > 0f || transform.parent == null) return;
            Vfx.HitSpark(transform.parent, transform.position + Vector3.up * 0.25f * (IsBoss ? 2.5f : 1f), false);
        }

        /// <summary>
        /// A19: the corpse holds, then fades out over <see cref="CorpseFadeTime"/> and is gone by the time it is
        /// removed: after <see cref="CorpseHold"/> on its own (despawnDelay), or by <see cref="GameCorpseLinger"/> in
        /// the game. Driven by each PC's own death timer, which starts at the replicated health reaching 0, so it
        /// looks the same on every LAN client; nothing extra goes over the network.
        /// </summary>
        void UpdateCorpseFade()
        {
            if (rig == null) return;
            float end = CorpseEnd();
            float start = Mathf.Max(0f, Mathf.Min(CorpseHold, end - CorpseFadeTime));
            rig.SetFade(1f - Mathf.Clamp01((deadTimer - start) / Mathf.Max(0.01f, end - start)));
        }

        /// <summary>A19: when the corpse is removed (seconds after death). A game enemy's body: at
        /// <see cref="GameCorpseLinger"/> (hold 0.9 s, fade 0.6 s), whatever its despawnDelay (Puppet bodies have 0).</summary>
        public float CorpseEnd()
        {
            float end = despawnDelay > 0f ? Mathf.Min(despawnDelay, CorpseHold + CorpseFadeTime) : CorpseHold + CorpseFadeTime;
            return IsGameCorpse ? Mathf.Min(end, GameCorpseLinger) : end;
        }

        /// <summary>R2 / D3: this body belongs to a game <see cref="Enemy"/>, which removes it
        /// <see cref="GameCorpseLinger"/> after death (host; LAN clients with the host's despawn).</summary>
        public bool IsGameCorpse
        {
            get
            {
                if (!gameEnemyChecked) { gameEnemy = GetComponent<Enemy>(); gameEnemyChecked = true; } // asked only once dead, long after Enemy.Spawn added it
                return gameEnemy != null;
            }
        }

        void UpdateHitFlash(float dt)
        {
            if (rig == null) return;
            if (hitFlash > 0f) hitFlash -= dt;
            rig.Flash(hitFlash > 0f ? hitFlash / HitFlashTime : 0f);
        }

        void OnDied(Health h, CrewMember killer)
        {
            if (cc != null) cc.enabled = false; // a corpse is not an obstacle (eval D4)
            SetAura(false); // the aura marks a living threat
            dodgeTimer = 0f;
            pendingHitTimer = 0f;
            attackLock = 0f;
            deadTimer = 0f;
            if (health != null) health.invulnerable = false;
            State = EnemyState.Dead;
            Say("Down");
        }

        /// <summary>Back to full health and standing (review scene reset).</summary>
        public void Revive()
        {
            if (health != null) { health.Init(stats.maxHealth); health.invulnerable = false; }
            if (cc != null) cc.enabled = true;
            SetAura(true);
            dodgeTimer = 0f;
            dodgeCooldownTimer = 0f;
            attackLock = 0f;
            attackCooldownTimer = 0f;
            pendingHitTimer = 0f;
            hitFlash = 0f;
            deadTimer = 0f;
            deathFxPlayed = false;
            robotSparkTimer = 0f;
            if (rig != null) rig.SetFade(1f);
            retargetTimer = 0f;
            verticalVelocity = 0f;
            chainSwing = -1f;
            Target = null;
            swingsSeen.Clear();
            if (rig != null) rig.Flash(0f);
            State = EnemyState.Idle;
            if (animator != null && animator.isActiveAndEnabled)
            {
                animator.SetBool(DeadParam, false);
                if (IsBoss) { animator.SetBool(Enemy.HeavyChargeParam, false); animator.SetBool(Enemy.StunnedParam, false); animator.ResetTrigger(Enemy.HeavyAttackParam); }
                animator.Play("Idle", 0, 0f);
            }
        }

        void SetAura(bool on)
        {
            SpriteRenderer aura = rig != null ? rig.Part("Backlight") : null;
            if (aura != null) aura.gameObject.SetActive(on);
        }

        void Trigger(int id)
        {
            if (animator == null || !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null) return;
            animator.ResetTrigger(AttackParam);
            animator.ResetTrigger(DodgeParam);
            animator.SetTrigger(id);
        }

        void UpdateAnimator(float speedNow)
        {
            if (animator == null || !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null) return;
            animator.SetFloat(SpeedParam, dodgeTimer > 0f ? 0f : speedNow);
            animator.SetFloat(MoveSpeedParam, stats.moveSpeed > 0f ? Mathf.Clamp(speedNow / stats.moveSpeed, 0.3f, 2f) : 1f);
            animator.SetBool(DeadParam, IsDead);
        }

        void UpdateState(bool moving)
        {
            if (IsDead) { State = EnemyState.Dead; return; }
            if (dodgeTimer > 0f) { State = EnemyState.Dodge; return; }
            if (attackLock > 0f) { State = EnemyState.Attack; return; }
            State = moving ? EnemyState.Walk : EnemyState.Idle;
        }

        void Say(string msg)
        {
            if (Message != null) Message(this, msg);
        }

        void OnDisable()
        {
            if (health != null) health.invulnerable = false;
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
