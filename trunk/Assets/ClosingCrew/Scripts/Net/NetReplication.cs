using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// The host's game state, 20 times a second, as LAN clients see it:
    /// [Snapshot][host time][game-wide state][sounds + feed lines][crew][objects][tasks].
    /// Blocks are length-prefixed so a client can skip one it can't place yet (a crew member it hasn't spawned).
    /// </summary>
    public static class NetReplication
    {
        static float lastApplied = float.MinValue;

        public static void ResetStatics() { lastApplied = float.MinValue; }

        /// <summary>Host: the snapshot to send.</summary>
        public static byte[] BuildSnapshot(GameManager gm)
        {
            using (MemoryStream ms = new MemoryStream(4096))
            using (BinaryWriter w = new BinaryWriter(ms, Encoding.UTF8))
            {
                w.Write((byte)NetMsg.Snapshot);
                w.Write(Time.unscaledTime);
                gm.WriteNetGlobals(w);
                NetFx.Write(w);

                int n = 0;
                int total = gm.Crew.Count + gm.Staff.Count; // players, then hired staff
                for (int i = 0; i < total; i++) if ((i < gm.Crew.Count ? gm.Crew[i] : gm.Staff[i - gm.Crew.Count]) != null) n++;
                w.Write((byte)Mathf.Min(255, n));
                using (MemoryStream block = new MemoryStream(128))
                using (BinaryWriter bw = new BinaryWriter(block, Encoding.UTF8))
                {
                    int written = 0;
                    for (int i = 0; i < total && written < 255; i++)
                    {
                        CrewMember c = i < gm.Crew.Count ? gm.Crew[i] : gm.Staff[i - gm.Crew.Count];
                        if (c == null) continue;
                        written++;
                        block.SetLength(0);
                        c.WriteNet(bw);
                        bw.Flush();
                        w.Write((ushort)block.Length);
                        w.Write(block.GetBuffer(), 0, (int)block.Length);
                    }
                }

                NetEntities.Write(w);
                NetEntities.WriteTasks(w);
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
            NetFx.Read(r);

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
            gm.OnSnapshotApplied();

            if (gm.WorldRoot == null) return;
            NetEntities.Read(r, gm, serverTime);
            NetEntities.ReadTasks(r);
        }
    }

    /// <summary>
    /// Sounds and feed lines the host played since the last snapshot. Clients play and show them, so every
    /// "EVENT: ..." line, register ding and alarm reaches every player (the client's own simulation is off).
    /// </summary>
    public static class NetFx
    {
        const int MaxPerSnapshot = 64;
        static readonly List<string> lines = new List<string>();
        static readonly List<KeyValuePair<byte, byte>> sounds = new List<KeyValuePair<byte, byte>>();

        public static void ResetStatics() { lines.Clear(); sounds.Clear(); }
        public static void Clear() { lines.Clear(); sounds.Clear(); }

        public static void Line(string text) { if (lines.Count < MaxPerSnapshot) lines.Add(text ?? ""); }

        public static void Sound(SfxId id, float volume)
        {
            if (sounds.Count < MaxPerSnapshot) sounds.Add(new KeyValuePair<byte, byte>((byte)id, (byte)Mathf.RoundToInt(Mathf.Clamp01(volume) * 255f)));
        }

        public static void Write(BinaryWriter w)
        {
            w.Write((byte)lines.Count);
            for (int i = 0; i < lines.Count; i++) w.Write(lines[i]);
            w.Write((byte)sounds.Count);
            for (int i = 0; i < sounds.Count; i++) { w.Write(sounds[i].Key); w.Write(sounds[i].Value); }
            Clear();
        }

        public static void Read(BinaryReader r)
        {
            int n = r.ReadByte();
            for (int i = 0; i < n; i++) GameManager.Post(r.ReadString());
            int s = r.ReadByte();
            for (int i = 0; i < s; i++)
            {
                SfxId id = (SfxId)r.ReadByte();
                float volume = r.ReadByte() / 255f;
                Sfx.Play(id, volume);
            }
        }
    }
}
