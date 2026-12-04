using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// The 2D cutout rig of a generated enemy. It is a <see cref="CharacterRig"/> (same bones, part renderers, hit flash,
    /// mirroring, 8-way direction and walk-swing damping as crew members) dressed by <see cref="EnemyLook"/> from an
    /// <see cref="EnemyAppearance"/> instead of the crew's CharacterLook. Tentacle beasts add 8 x 3 tentacle bones; giant
    /// worms add a 6-ring segment chain with a head and two jaws, a tail hump and an earth mound. Bosses (LEV-61) are the
    /// same rig on their own layouts: the Colossal Worm's chain has 9 rings, the Titan Lizard adds a tail, its throat and
    /// frill glow, its breath and a ground scorch, and every boss has a ground Impact bone and a stun cue
    /// (EnemyLook.Boss.cs).
    /// </summary>
    public class EnemyRig : CharacterRig
    {
        public EnemyPartLibrary enemyLibrary;
        public EnemyAppearance look = new EnemyAppearance();

        protected override void Awake()
        {
            if (enemyLibrary != null) ApplyLook(look);
        }

        protected override void OnDirectionChanged()
        {
            EnemyLook.Dress(this, look, enemyLibrary, Direction);
        }

        /// <summary>Enemies are never dressed as crew members: anything that treats this rig as a CharacterRig and
        /// applies a crew appearance (e.g. a CharacterEditor bound to it) re-applies the enemy look instead (eval D10).</summary>
        public override void ApplyAppearance(CharacterAppearance a)
        {
            ApplyLook(look);
        }

        /// <summary>Positions the body and dresses every part for the current direction.</summary>
        public void ApplyLook(EnemyAppearance a)
        {
            if (a == null || enemyLibrary == null) return;
            look = a.Clone();
            footLine = float.NaN; // the body may have changed: measure the standing feet again
            if (library == null) library = enemyLibrary.crewParts;
            EnemyLook.ApplyBody(this, look, enemyLibrary);
            EnemyLook.Dress(this, look, enemyLibrary, Direction);
        }

        /// <summary>Giant worm: scales the animated z rotation of its ring chain and head by k (call after the pose is
        /// evaluated, like <see cref="CharacterRig.DampLimbSwing"/>). Facing or backing the camera the side-on S-curve and
        /// lunge are foreshortened, so the worm rears straight up at the viewer.</summary>
        public void DampChain(float k)
        {
            if (k >= 0.999f || look == null || look.type != EnemyType.GiantWorm) return;
            Transform[] chain = WormChainBones();
            for (int i = 0; i < chain.Length; i++)
            {
                Transform b = chain[i];
                if (b == null) continue;
                Vector3 e = b.localEulerAngles;
                e.z = Mathf.DeltaAngle(0f, e.z) * k;
                b.localEulerAngles = e;
            }
        }

        /// <summary>Robot attack: Robot_Attack is authored as a right-arm thrust; when the thrust side for the current
        /// direction is the left arm (<see cref="EnemyLook.ThrustSide"/>: the near arm on the front diagonals and in
        /// profile, where the Stalker's blade is on the left forearm) this mirrors the pose onto the left arm and the
        /// braced legs with it (call after the pose is evaluated). Each right / left pair swaps its offset from the robot
        /// rest pose, so the mirrored thrust starts, connects and ends on the authored timing. Returns true if it
        /// mirrored.</summary>
        public bool MirrorThrust()
        {
            if (look == null || look.type != EnemyType.Robot || EnemyLook.ThrustSide(Direction) != "_L") return false;
            Transform[] pairs = ThrustBones();
            float[] rest = EnemyLook.RobotThrustRest;
            for (int i = 0; i + 1 < pairs.Length; i += 2)
            {
                Transform r = pairs[i], l = pairs[i + 1];
                if (r == null || l == null) continue;
                Vector3 er = r.localEulerAngles, el = l.localEulerAngles;
                float rz = Mathf.DeltaAngle(0f, er.z), lz = Mathf.DeltaAngle(0f, el.z);
                er.z = rest[i] + (lz - rest[i + 1]);
                el.z = rest[i + 1] + (rz - rest[i]);
                r.localEulerAngles = er;
                l.localEulerAngles = el;
            }
            return true;
        }

        /// <summary>The body bones a humanoid boss leans with (the order is the hierarchy, root first), then the stun
        /// cue's star orbit (LEV-71 D2: StunFx hangs from the neck and its Stunned key counter-rotates the body's lean, so
        /// it is damped with the lean and stays level in every view).</summary>
        public static readonly string[] LeanBones = { "Hips", "Torso", "Neck", "Head", "StunFx" };

        Transform[] leanBones;

        /// <summary>Humanoid bosses: scales the animated z rotation of the body bones by k (call after the pose is
        /// evaluated; see EnemyController.LeanFor). Allocation-free.</summary>
        public void DampLean(float k)
        {
            if (k >= 0.999f || look == null || !look.IsBoss || !look.IsHumanoid) return;
            if (leanBones == null)
            {
                leanBones = new Transform[LeanBones.Length];
                for (int i = 0; i < LeanBones.Length; i++) leanBones[i] = Bone(LeanBones[i]);
            }
            for (int i = 0; i < leanBones.Length; i++)
            {
                Transform b = leanBones[i];
                if (b == null) continue;
                Vector3 e = b.localEulerAngles;
                e.z = Mathf.DeltaAngle(0f, e.z) * k;
                b.localEulerAngles = e;
            }
        }

        /// <summary>Titan Lizard: re-aims its spray from the mouth to the far ground edge of its cone for the current pose
        /// (call after the pose is evaluated and damped; LEV-71 D4: the head moves in the clips, the cone does not). Other
        /// enemies: nothing.</summary>
        public void AimBreath()
        {
            if (look == null || !look.IsBoss || look.type != EnemyType.Lizard) return;
            EnemyLook.PlaceBreath(this, Direction);
        }

        float footLine = float.NaN;

        /// <summary>True once <see cref="MeasureFootLine"/> has run for the current look.</summary>
        public bool HasFootLine { get { return !float.IsNaN(footLine); } }

        /// <summary>The standing foot line in card space (the Visual's local y): the lowest point of the drawn feet,
        /// measured by <see cref="MeasureFootLine"/> while standing. 0 (the feet line by construction) until then.</summary>
        public float FootLine { get { return HasFootLine ? footLine : 0f; } }

        /// <summary>Records <see cref="FootLine"/> from the drawn feet (call after a standing pose is evaluated).</summary>
        public void MeasureFootLine()
        {
            float low = Mathf.Min(CardMinY(Part("Foot_L")), CardMinY(Part("Foot_R")));
            if (low < float.MaxValue) footLine = low;
        }

        /// <summary>Robot death (LEV-56): Robot_Death is one in-plane topple for every view. In profile it falls forward
        /// along the ground line (eval D2); facing, backing the camera or on a diagonal the same topple lays it on its
        /// side, where the front-view shoulders and the Enforcer's pauldron reach further than the profile body (up to
        /// 0.16 below the ground). This lifts Bob just enough that no drawn part ends below <see cref="FootLine"/>, at
        /// least by atLeast, so the corpse rests on its shoulder instead of sinking into the floor (call after the pose
        /// is evaluated). Returns the lift applied. The game passes 0 every frame: a lift held from the fall would float the
        /// lying corpse. Robots only; 0 otherwise.</summary>
        public float RestOnGround(float atLeast)
        {
            if (look == null || look.type != EnemyType.Robot) return 0f;
            Transform bob = Bone("Bob");
            if (bob == null) return 0f;
            float low = float.MaxValue;
            for (int i = 0; i < parts.Count; i++)
            {
                if (parts[i].slot == "Backlight") continue; // the aura is off on death, and is a ground glow anyway
                low = Mathf.Min(low, CardMinY(parts[i].renderer));
            }
            float lift = low < float.MaxValue ? Mathf.Max(atLeast, FootLine - low) : atLeast;
            if (lift <= 0f) return 0f;
            Vector3 p = bob.localPosition; // Bob is a child of the Visual, so its local y is card space
            p.y += lift;
            bob.localPosition = p;
            return lift;
        }

        /// <summary>Lowest y of a drawn part's sprite rect in card space; float.MaxValue when the part is not drawn.
        /// Allocation-free: RestOnGround runs every frame for every dead robot.</summary>
        float CardMinY(SpriteRenderer r)
        {
            if (r == null || !r.enabled || r.sprite == null || !r.gameObject.activeInHierarchy) return float.MaxValue;
            Bounds b = r.sprite.bounds;
            Transform t = r.transform;
            float low = float.MaxValue;
            for (int i = 0; i < 4; i++)
            {
                Vector3 c = new Vector3(i % 2 == 0 ? b.min.x : b.max.x, i < 2 ? b.min.y : b.max.y, 0f);
                low = Mathf.Min(low, transform.InverseTransformPoint(t.TransformPoint(c)).y);
            }
            return low;
        }

        Transform[] thrustBones;

        /// <summary>The robot thrust bone pairs, looked up once: MirrorThrust runs every attacking frame, so it must not
        /// allocate.</summary>
        Transform[] ThrustBones()
        {
            if (thrustBones == null)
            {
                thrustBones = new Transform[EnemyLook.RobotThrustPairs.Length];
                for (int i = 0; i < thrustBones.Length; i++) thrustBones[i] = Bone(EnemyLook.RobotThrustPairs[i]);
            }
            return thrustBones;
        }

        Transform[] wormChain;

        /// <summary>The worm's ring and head bones (6 rings, or the Colossal Worm's 9), looked up once: DampChain runs every
        /// frame for every worm, so it must not allocate (eval D8).</summary>
        public Transform[] WormChainBones()
        {
            string[] names = EnemyLook.WormChainFor(look);
            if (wormChain == null || wormChain.Length != names.Length)
            {
                wormChain = new Transform[names.Length];
                for (int i = 0; i < wormChain.Length; i++) wormChain[i] = Bone(names[i]);
            }
            return wormChain;
        }
    }
}
