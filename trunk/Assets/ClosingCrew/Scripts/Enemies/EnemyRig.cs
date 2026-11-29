using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// The 2D cutout rig of a generated enemy. It is a <see cref="CharacterRig"/> (same bones, part renderers, hit flash,
    /// mirroring, 8-way direction and walk-swing damping as crew members) dressed by <see cref="EnemyLook"/> from an
    /// <see cref="EnemyAppearance"/> instead of the crew's CharacterLook. Tentacle beasts add 8 x 3 tentacle bones; giant
    /// worms add a 6-ring segment chain with a head and two jaws, a tail hump and an earth mound.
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

        /// <summary>The worm's ring and head bones, looked up once: DampChain runs every frame for every worm, so it
        /// must not allocate (eval D8).</summary>
        public Transform[] WormChainBones()
        {
            if (wormChain == null || wormChain.Length != EnemyLook.WormChainNames.Length)
            {
                wormChain = new Transform[EnemyLook.WormChainNames.Length];
                for (int i = 0; i < wormChain.Length; i++) wormChain[i] = Bone(EnemyLook.WormChainNames[i]);
            }
            return wormChain;
        }
    }
}
