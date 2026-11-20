using System.IO;
using System.Text;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// The host's game state, 20 times a second, as LAN clients see it:
    /// [Snapshot][host time][game-wide state][crew count][per crew: length + block].
    /// Every block is length-prefixed so a client can skip one it can't place yet (a crew member it hasn't spawned).
    /// </summary>
    public static class NetReplication
    {
        static float lastApplied = float.MinValue;

        public static void ResetStatics() { lastApplied = float.MinValue; }

        /// <summary>Host: the snapshot to send.</summary>
        public static byte[] BuildSnapshot(GameManager gm)
        {
            using (MemoryStream ms = new MemoryStream(1024))
            using (BinaryWriter w = new BinaryWriter(ms, Encoding.UTF8))
            {
                w.Write((byte)NetMsg.Snapshot);
                w.Write(Time.unscaledTime);
                gm.WriteNetGlobals(w);

                int n = 0;
                for (int i = 0; i < gm.Crew.Count; i++) if (gm.Crew[i] != null) n++;
                w.Write((byte)n);
                using (MemoryStream block = new MemoryStream(128))
                using (BinaryWriter bw = new BinaryWriter(block, Encoding.UTF8))
                {
                    for (int i = 0; i < gm.Crew.Count; i++)
                    {
                        CrewMember c = gm.Crew[i];
                        if (c == null) continue;
                        block.SetLength(0);
                        c.WriteNet(bw);
                        bw.Flush();
                        w.Write((ushort)block.Length);
                        w.Write(block.GetBuffer(), 0, (int)block.Length);
                    }
                }
                w.Flush();
                return ms.ToArray();
            }
        }

        /// <summary>Client: applies a snapshot (the message type byte is already read).</summary>
        public static void ApplySnapshot(GameManager gm, BinaryReader r)
        {
            float serverTime = r.ReadSingle();
            if (serverTime <= lastApplied) return; // never go back in time
            lastApplied = serverTime;
            NetClock.Observe(serverTime);
            gm.ReadNetGlobals(r);

            int n = r.ReadByte();
            for (int i = 0; i < n; i++)
            {
                int length = r.ReadUInt16();
                long end = r.BaseStream.Position + length;
                int slot = r.ReadByte();
                CrewMember c = gm.CrewInSlot(slot);
                if (c != null && c.IsReplica) c.ReadNet(r, serverTime);
                r.BaseStream.Position = end;
            }
        }
    }
}
