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
            foreach (string bone in EnemyLook.WormChain())
            {
                Transform b = Bone(bone);
                if (b == null) continue;
                Vector3 e = b.localEulerAngles;
                e.z = Mathf.DeltaAngle(0f, e.z) * k;
                b.localEulerAngles = e;
            }
        }
    }
}
