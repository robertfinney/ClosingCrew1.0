using System.Collections.Generic;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// The host's clock as a LAN client sees it. Clients draw the world <see cref="Delay"/> seconds behind the newest
    /// snapshot so there are always two snapshots to blend between (smooth movement at 20 snapshots a second).
    /// </summary>
    public static class NetClock
    {
        public const float Delay = 0.1f;
        static float offset;
        static bool synced;

        /// <summary>Client: a snapshot stamped with the host's time arrived.</summary>
        public static void Observe(float serverTime)
        {
            float o = serverTime - Time.unscaledTime;
            if (!synced || Mathf.Abs(o - offset) > 0.5f) { offset = o; synced = true; }
            else offset = Mathf.Lerp(offset, o, 0.05f);
        }

        public static float ServerNow { get { return Time.unscaledTime + offset; } }
        public static float RenderTime { get { return ServerNow - Delay; } }

        public static void ResetStatics() { offset = 0f; synced = false; }
    }

    /// <summary>
    /// LAN client: moves an object the host runs between the positions the host sent, drawn slightly in the past
    /// (<see cref="NetClock.RenderTime"/>). A gap bigger than <see cref="SnapDistance"/> (a teleport) snaps instead.
    /// </summary>
    public class NetReplica : MonoBehaviour
    {
        public const float SnapDistance = 6f;

        struct Sample { public float t; public Vector3 p; public Quaternion r; }
        readonly List<Sample> samples = new List<Sample>(8);
        /// <summary>Also blend rotation (off for crew members, whose facing is drawn by their body).</summary>
        public bool rotate;

        public void Push(float serverTime, Vector3 position, Quaternion rotation)
        {
            if (samples.Count > 0 && serverTime <= samples[samples.Count - 1].t) return; // old or repeated
            if (samples.Count > 0 && (position - samples[samples.Count - 1].p).sqrMagnitude > SnapDistance * SnapDistance) samples.Clear();
            if (samples.Count == 0)
            {
                transform.position = position;
                if (rotate) transform.rotation = rotation;
            }
            samples.Add(new Sample { t = serverTime, p = position, r = rotation });
            while (samples.Count > 2 && samples[1].t < NetClock.RenderTime - 1f) samples.RemoveAt(0);
        }

        /// <summary>Jumps to a point now and forgets the older samples (a warp the host made, such as a boss's pounce).</summary>
        public void Snap(Vector3 position)
        {
            samples.Clear();
            position.y = transform.position.y;
            transform.position = position;
        }

        void Update()
        {
            if (samples.Count == 0) return;
            float rt = NetClock.RenderTime;
            Sample a = samples[0], b = samples[samples.Count - 1];
            if (rt <= a.t) { Apply(a.p, a.r); return; }
            if (rt >= b.t) { Apply(b.p, b.r); return; } // no extrapolation: wait for the next snapshot
            for (int i = 0; i < samples.Count - 1; i++)
            {
                if (samples[i + 1].t >= rt)
                {
                    a = samples[i];
                    b = samples[i + 1];
                    break;
                }
            }
            float k = b.t > a.t ? (rt - a.t) / (b.t - a.t) : 1f;
            Apply(Vector3.Lerp(a.p, b.p, k), Quaternion.Slerp(a.r, b.r, k));
        }

        void Apply(Vector3 p, Quaternion r)
        {
            transform.position = p;
            if (rotate) transform.rotation = r;
        }
    }
}
