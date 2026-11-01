using System.Collections.Generic;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// Anything that can be struck by an attack: characters, product pallets, product boxes.
    /// Hit detection is distance/arc based so no physics layers are required.
    /// </summary>
    public abstract class Hittable : MonoBehaviour
    {
        public static readonly List<Hittable> All = new List<Hittable>();

        public Team team = Team.Neutral;

        protected virtual void OnEnable() { All.Add(this); }
        protected virtual void OnDisable() { All.Remove(this); }

        public virtual bool Targetable { get { return true; } }
        public virtual float HitRadius { get { return 0.5f; } }

        public abstract void ReceiveHit(float damage, Team attackerTeam, CrewMember attacker);
    }
}
