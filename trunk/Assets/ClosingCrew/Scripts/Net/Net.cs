using System.Collections.Generic;

namespace ClosingCrew
{
    public enum NetMode { Offline, Host, Client }

    /// <summary>
    /// LAN play mode (GDD Technical Strategy: client-hosted listen server on Unity Netcode for GameObjects).
    /// The host (and an offline game) runs the simulation. A client is a replica: it sends its input up and
    /// shows the state the host sends down, so every simulation step is skipped while <see cref="Simulates"/> is false.
    /// </summary>
    public static class Net
    {
        public static NetMode Mode { get; private set; }

        /// <summary>True offline and on the host: this machine runs the game. False on a LAN client.</summary>
        public static bool Simulates { get { return Mode != NetMode.Client; } }

        /// <summary>True in a LAN game (host or client).</summary>
        public static bool IsNetworked { get { return Mode != NetMode.Offline; } }

        public static bool IsHost { get { return Mode == NetMode.Host; } }
        public static bool IsClient { get { return Mode == NetMode.Client; } }

        /// <summary>Crew slots played on this machine (offline: every joined slot).</summary>
        public static readonly List<int> LocalSlots = new List<int>();

        public static void SetMode(NetMode mode) { Mode = mode; }

        public static bool IsLocalSlot(int slot) { return !IsNetworked || LocalSlots.Contains(slot); }

        public static void ResetStatics()
        {
            Mode = NetMode.Offline;
            LocalSlots.Clear();
        }
    }
}
