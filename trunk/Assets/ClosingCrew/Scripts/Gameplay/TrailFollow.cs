using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// Keeps a world-space particle trail on its moving target. When the target is gone, the trail stops emitting
    /// and destroys itself once its last particles have faded.
    /// </summary>
    public class TrailFollow : MonoBehaviour
    {
        public Transform target;
        ParticleSystem ps;
        bool released;

        void Awake() { ps = GetComponent<ParticleSystem>(); }

        void LateUpdate()
        {
            if (released) return;
            if (target != null) { transform.position = target.position; return; }
            released = true;
            if (ps == null) { Destroy(gameObject); return; }
            ParticleSystem.MainModule m = ps.main;
            m.stopAction = ParticleSystemStopAction.Destroy;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            Destroy(gameObject, 1f); // backstop
        }
    }
}
