using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>A lobby heard on the LAN.</summary>
    public class LanLobby
    {
        public string address; // LAN: the host's IP; online: the session id
        public LobbyBeacon beacon;
        public float lastSeen;
        public bool online;
    }

    /// <summary>
    /// LAN lobby discovery over UDP broadcast (no package or account needed). The host broadcasts a
    /// <see cref="LobbyBeacon"/> every second on <see cref="GameConfig.NetDiscoveryPort"/>; the browse screen listens
    /// and lists every lobby heard in the last few seconds.
    /// </summary>
    public class LanDiscovery : IDisposable
    {
        UdpClient socket;
        readonly bool hosting;
        float nextBeacon;
        public readonly List<LanLobby> Lobbies = new List<LanLobby>();
        public string Error { get; private set; }

        LanDiscovery(bool host) { hosting = host; }

        /// <summary>The host side: call <see cref="Announce"/> every frame with the lobby's current beacon.</summary>
        public static LanDiscovery Host()
        {
            LanDiscovery d = new LanDiscovery(true);
            try
            {
                d.socket = new UdpClient(AddressFamily.InterNetwork);
                d.socket.EnableBroadcast = true;
            }
            catch (Exception e) { d.Error = e.Message; }
            return d;
        }

        /// <summary>The browse side: call <see cref="Poll"/> every frame.</summary>
        public static LanDiscovery Listen()
        {
            LanDiscovery d = new LanDiscovery(false);
            try
            {
                UdpClient u = new UdpClient(AddressFamily.InterNetwork);
                u.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                u.Client.Bind(new IPEndPoint(IPAddress.Any, GameConfig.NetDiscoveryPort));
                d.socket = u;
            }
            catch (Exception e) { d.Error = "Can't listen for LAN games: " + e.Message; }
            return d;
        }

        public void Announce(LobbyBeacon beacon)
        {
            if (!hosting || socket == null || Time.unscaledTime < nextBeacon) return;
            nextBeacon = Time.unscaledTime + GameConfig.NetBeaconInterval;
            byte[] data = beacon.Encode();
            List<IPAddress> targets = BroadcastAddresses();
            for (int i = 0; i < targets.Count; i++)
            {
                try { socket.Send(data, data.Length, new IPEndPoint(targets[i], GameConfig.NetDiscoveryPort)); }
                catch (Exception) { } // a down interface is not an error for the others
            }
        }

        public void Poll()
        {
            if (hosting || socket == null) return;
            try
            {
                while (socket.Available > 0)
                {
                    IPEndPoint from = new IPEndPoint(IPAddress.Any, 0);
                    byte[] data = socket.Receive(ref from);
                    LobbyBeacon b = LobbyBeacon.Decode(data);
                    if (b != null) Heard(from.Address.ToString(), b, Time.unscaledTime);
                }
            }
            catch (Exception e) { Error = e.Message; }
            Expire(Time.unscaledTime);
        }

        /// <summary>Records a beacon (public for tests).</summary>
        public void Heard(string address, LobbyBeacon b, float now)
        {
            for (int i = 0; i < Lobbies.Count; i++)
            {
                if (Lobbies[i].address == address && Lobbies[i].beacon.port == b.port)
                {
                    Lobbies[i].beacon = b;
                    Lobbies[i].lastSeen = now;
                    return;
                }
            }
            Lobbies.Add(new LanLobby { address = address, beacon = b, lastSeen = now });
        }

        public void Expire(float now)
        {
            for (int i = Lobbies.Count - 1; i >= 0; i--)
                if (now - Lobbies[i].lastSeen > GameConfig.NetBeaconTimeout) Lobbies.RemoveAt(i);
        }

        public void Dispose()
        {
            if (socket != null) { try { socket.Close(); } catch (Exception) { } }
            socket = null;
        }

        /// <summary>255.255.255.255 plus each interface's subnet broadcast (some routers drop the global one).</summary>
        static List<IPAddress> BroadcastAddresses()
        {
            List<IPAddress> list = new List<IPAddress> { IPAddress.Broadcast };
#if UNITY_WEBGL && !UNITY_EDITOR
            return list; // no network interfaces in a browser (see NetAddress.LocalIPv4)
#endif
            try
            {
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    foreach (UnicastIPAddressInformation ua in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily != AddressFamily.InterNetwork || ua.IPv4Mask == null) continue;
                        byte[] ip = ua.Address.GetAddressBytes();
                        byte[] mask = ua.IPv4Mask.GetAddressBytes();
                        if (ip.Length != 4 || mask.Length != 4) continue;
                        byte[] bc = new byte[4];
                        for (int k = 0; k < 4; k++) bc[k] = (byte)(ip[k] | ~mask[k]);
                        IPAddress a = new IPAddress(bc);
                        if (!list.Contains(a)) list.Add(a);
                    }
                }
            }
            catch (Exception) { }
            return list;
        }
    }

    /// <summary>This machine's LAN addresses, shown on the multiplayer screen so a host can read them out.</summary>
    public static class NetAddress
    {
        /// <summary>
        /// Active, non-loopback, non-link-local IPv4 addresses, best first: an interface with a gateway, then
        /// private LAN ranges (192.168.x, 10.x, 172.16-31.x). Empty when there is no network connection.
        /// </summary>
        public static List<string> LocalIPv4()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            // A browser has no network interfaces to list: in the WebGL player these calls aren't compiled in, so they
            // halt the game (an uncatchable "null function"), not throw. The browser build plays online only anyway.
            return new List<string>();
#else
            List<KeyValuePair<int, string>> found = new List<KeyValuePair<int, string>>();
            try
            {
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback || ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                    IPInterfaceProperties props = ni.GetIPProperties();
                    bool gateway = false;
                    foreach (GatewayIPAddressInformation g in props.GatewayAddresses)
                        if (g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any)) gateway = true;
                    foreach (UnicastIPAddressInformation ua in props.UnicastAddresses)
                        AddCandidate(found, ua.Address, gateway);
                }
            }
            catch (Exception) { }

            if (found.Count == 0)
            {
                try { foreach (IPAddress a in Dns.GetHostAddresses(Dns.GetHostName())) AddCandidate(found, a, false); }
                catch (Exception) { }
            }

            found.Sort((a, b) => b.Key.CompareTo(a.Key));
            List<string> result = new List<string>();
            for (int i = 0; i < found.Count; i++) if (!result.Contains(found[i].Value)) result.Add(found[i].Value);
            return result;
#endif
        }

        static void AddCandidate(List<KeyValuePair<int, string>> found, IPAddress a, bool gateway)
        {
            if (a.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(a)) return;
            byte[] b = a.GetAddressBytes();
            if (b[0] == 169 && b[1] == 254) return; // link-local: no DHCP, not reachable
            int score = (gateway ? 2 : 0) + (IsPrivate(b) ? 1 : 0);
            found.Add(new KeyValuePair<int, string>(score, a.ToString()));
        }

        public static bool IsPrivate(byte[] b)
        {
            return b[0] == 10 || (b[0] == 192 && b[1] == 168) || (b[0] == 172 && b[1] >= 16 && b[1] <= 31);
        }

        /// <summary>The line shown on the multiplayer screen and in the host's huddle.</summary>
        public static string Describe(List<string> addresses)
        {
            if (addresses == null || addresses.Count == 0) return "No network connection";
            return "Your IP: " + string.Join("  /  ", addresses.ToArray()) + "  (port " + GameConfig.NetGamePort + ")";
        }

        /// <summary>True for a dotted IPv4 address such as 192.168.1.42.</summary>
        public static bool IsValidIPv4(string s)
        {
            IPAddress a;
            if (string.IsNullOrEmpty(s) || s.Split('.').Length != 4) return false;
            return IPAddress.TryParse(s.Trim(), out a) && a.AddressFamily == AddressFamily.InterNetwork;
        }
    }
}
