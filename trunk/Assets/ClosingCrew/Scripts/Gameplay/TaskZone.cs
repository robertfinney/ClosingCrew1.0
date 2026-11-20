using System.Collections.Generic;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// A proximity-triggered store task. A crew member standing inside the radius works on it;
    /// a progress bar fills over 1-5 seconds and the task completes (GDD "Procedures").
    /// A crew member works one task at a time.
    /// </summary>
    public class TaskZone : MonoBehaviour
    {
        public static readonly List<TaskZone> All = new List<TaskZone>();

        public string label = "Task";
        public string kind = "";
        public float duration = 2f;
        public float radius = 1.6f;
        public bool repeatable;
        public bool completed;
        public float progress;
        public GameObject dirtVisual;
        public Vector3 anchorOffset;

        // LAN client: what the host says about this task (a client can't work out availability on its own).
        public bool netAvailable;
        public string netLabel;
        public bool ShownAvailable { get { return Net.Simulates ? IsAvailable : netAvailable; } }
        public string ShownLabel { get { return Net.Simulates || netLabel == null ? Label : netLabel; } }

        /// <summary>LAN client: the host finished this task (its dirt or mess goes away).</summary>
        public void ApplyNetCompleted()
        {
            if (completed) return;
            completed = true;
            if (dirtVisual != null) Destroy(dirtVisual);
        }

        protected virtual void OnEnable() { All.Add(this); }
        protected virtual void OnDisable() { All.Remove(this); }

        public virtual bool IsAvailable { get { return !completed; } }
        public virtual string Label { get { return label; } }
        public Vector3 Anchor { get { return transform.position + anchorOffset; } }
        public float Progress01 { get { return duration <= 0f ? 1f : Mathf.Clamp01(progress / duration); } }

        public void Work(float dt, CrewMember crew)
        {
            if (!IsAvailable) return;
            progress += dt;
            if (progress >= duration)
            {
                progress = 0f;
                if (!repeatable) completed = true;
                Sfx.Play(SfxId.Complete, 0.6f);
                OnCompleted(crew);
            }
        }

        protected virtual void OnCompleted(CrewMember crew)
        {
            if (dirtVisual != null) Destroy(dirtVisual);
        }

        public static TaskZone Create(string name, Transform parent, Vector3 position, string label, string kind, float duration, float radius)
        {
            GameObject go = Art.Empty(name, parent, position);
            TaskZone t = go.AddComponent<TaskZone>();
            t.label = label;
            t.kind = kind;
            t.duration = duration;
            t.radius = radius;
            return t;
        }
    }
}
