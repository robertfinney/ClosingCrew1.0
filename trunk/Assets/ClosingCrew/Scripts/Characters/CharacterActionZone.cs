using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace ClosingCrew
{
    /// <summary>
    /// Proximity-triggered action (GDD: actions happen by standing near a task, no button).
    /// A trigger collider tracks crew members inside it; a crew member standing still inside works the
    /// action: it plays the Action animation and the progress fills over duration seconds.
    /// Co-op: every crew member working the zone adds progress, so two crew finish twice as fast
    /// (GDD: the crew works together to close the store).
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class CharacterActionZone : MonoBehaviour
    {
        public static readonly List<CharacterActionZone> All = new List<CharacterActionZone>();

        public string label = "Stock Shelf";
        public float duration = 2f;
        public bool repeatable = true;
        public float progress;
        public bool completed;
        public UnityEvent<CrewMemberInput> onCompleted = new UnityEvent<CrewMemberInput>();

        readonly HashSet<CrewMemberInput> inside = new HashSet<CrewMemberInput>();

        public bool IsAvailable { get { return isActiveAndEnabled && !completed; } }
        public float Progress01 { get { return duration <= 0f ? 1f : Mathf.Clamp01(progress / duration); } }
        public int Occupants { get { Prune(); return inside.Count; } }

        void Reset()
        {
            Collider c = GetComponent<Collider>();
            c.isTrigger = true;
        }

        void Awake()
        {
            GetComponent<Collider>().isTrigger = true;
            // Trigger messages need a Rigidbody on one side; CharacterControllers have none.
            Rigidbody rb = GetComponent<Rigidbody>();
            if (rb == null) rb = gameObject.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
        }

        void OnEnable() { All.Add(this); }

        void OnDisable()
        {
            All.Remove(this);
            inside.Clear();
        }

        void OnTriggerEnter(Collider other)
        {
            CrewMemberInput c = other.GetComponentInParent<CrewMemberInput>();
            if (c != null) inside.Add(c);
        }

        void OnTriggerExit(Collider other)
        {
            CrewMemberInput c = other.GetComponentInParent<CrewMemberInput>();
            if (c != null) inside.Remove(c);
        }

        public bool Contains(CrewMemberInput c) { return c != null && c.isActiveAndEnabled && inside.Contains(c); }

        /// <summary>Destroyed or disabled crew never get OnTriggerExit; drop them (eval D8).</summary>
        void Prune() { inside.RemoveWhere(c => c == null || !c.isActiveAndEnabled); }

        public void Remove(CrewMemberInput c) { inside.Remove(c); }

        /// <summary>Called when a crew member is disabled or destroyed.</summary>
        public static void RemoveEverywhere(CrewMemberInput c)
        {
            for (int i = 0; i < All.Count; i++) if (All[i] != null) All[i].Remove(c);
        }

        /// <summary>The available zone a crew member is standing in, or null.</summary>
        public static CharacterActionZone ZoneFor(CrewMemberInput c)
        {
            for (int i = 0; i < All.Count; i++)
                if (All[i] != null && All[i].IsAvailable && All[i].Contains(c)) return All[i];
            return null;
        }

        public void Work(float dt, CrewMemberInput worker)
        {
            if (!IsAvailable) return;
            progress += dt;
            if (progress < duration) return;
            progress = 0f;
            if (!repeatable) completed = true;
            onCompleted.Invoke(worker);
        }
    }
}
