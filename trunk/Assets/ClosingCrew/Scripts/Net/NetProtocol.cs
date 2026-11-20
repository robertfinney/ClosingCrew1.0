using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace ClosingCrew
{
    /// <summary>Message types sent on the single "cc" named message (first byte).</summary>
    public enum NetMsg : byte
    {
        WorldStart = 1, // H->C: your slot, the map and the world seed
    }

    /// <summary>The connection payload a client sends when joining (checked by the host's connection approval).</summary>
    public class JoinRequest
    {
        public int version = GameConfig.NetProtocolVersion;
        public string passwordHash = "";
        public string playerName = "";
        public int eye, skin, hairStyle, hairColor, facialHair;
        public string appearanceJson = "";
        public int money;

        public byte[] Encode()
        {
            using (MemoryStream ms = new MemoryStream())
            using (BinaryWriter w = new BinaryWriter(ms, Encoding.UTF8))
            {
                w.Write(NetProtocol.Magic);
                w.Write(version);
                w.Write(passwordHash ?? "");
                w.Write(NetProtocol.Clip(playerName, GameConfig.NetMaxNameLength));
                w.Write(eye); w.Write(skin); w.Write(hairStyle); w.Write(hairColor); w.Write(facialHair);
                w.Write(appearanceJson ?? "");
                w.Write(money);
                w.Flush();
                return ms.ToArray();
            }
        }

        /// <summary>Null if the payload isn't a Closing Crew join request.</summary>
        public static JoinRequest Decode(byte[] data)
        {
            if (data == null || data.Length < 8) return null;
            try
            {
                using (MemoryStream ms = new MemoryStream(data))
                using (BinaryReader r = new BinaryReader(ms, Encoding.UTF8))
                {
                    if (r.ReadInt32() != NetProtocol.Magic) return null;
                    JoinRequest q = new JoinRequest();
                    q.version = r.ReadInt32();
                    if (q.version != GameConfig.NetProtocolVersion) return q; // the rest may be laid out differently
                    q.passwordHash = r.ReadString();
                    q.playerName = r.ReadString();
                    q.eye = r.ReadInt32(); q.skin = r.ReadInt32(); q.hairStyle = r.ReadInt32(); q.hairColor = r.ReadInt32(); q.facialHair = r.ReadInt32();
                    q.appearanceJson = r.ReadString();
                    q.money = r.ReadInt32();
                    return q;
                }
            }
            catch (Exception) { return null; }
        }

        public CrewDetails Details()
        {
            CrewDetails d = new CrewDetails { eye = eye, skin = skin, hairStyle = hairStyle, hairColor = hairColor, facialHair = facialHair };
            d.Cycle(0, 0); d.Cycle(1, 0); d.Cycle(2, 0); d.Cycle(3, 0); d.Cycle(4, 0); // clamp
            return d;
        }
    }

    /// <summary>H->C after approval: which crew slot the client plays and how to build the same store.</summary>
    public struct WorldStart
    {
        public int slot;
        public int mapIndex;
        public int seed;

        public byte[] Encode()
        {
            using (MemoryStream ms = new MemoryStream())
            using (BinaryWriter w = new BinaryWriter(ms))
            {
                w.Write((byte)NetMsg.WorldStart);
                w.Write(slot); w.Write(mapIndex); w.Write(seed);
                w.Flush();
                return ms.ToArray();
            }
        }

        public static WorldStart Decode(BinaryReader r)
        {
            return new WorldStart { slot = r.ReadInt32(), mapIndex = r.ReadInt32(), seed = r.ReadInt32() };
        }
    }

    /// <summary>The UDP beacon a host broadcasts on the LAN so clients can list its lobby.</summary>
    public class LobbyBeacon
    {
        public int version = GameConfig.NetProtocolVersion;
        public ushort port = GameConfig.NetGamePort;
        public bool isPrivate;
        public int players;
        public int maxPlayers = GameConfig.MaxPlayers;
        public bool open = true; // false once the work day has started
        public string name = "";

        public byte[] Encode()
        {
            using (MemoryStream ms = new MemoryStream())
            using (BinaryWriter w = new BinaryWriter(ms, Encoding.UTF8))
            {
                w.Write(NetProtocol.BeaconMagic);
                w.Write(version);
                w.Write(port);
                w.Write(isPrivate);
                w.Write((byte)players);
                w.Write((byte)maxPlayers);
                w.Write(open);
                w.Write(NetProtocol.Clip(name, GameConfig.NetMaxNameLength));
                w.Flush();
                return ms.ToArray();
            }
        }

        /// <summary>Null for anything that isn't a Closing Crew beacon.</summary>
        public static LobbyBeacon Decode(byte[] data)
        {
            if (data == null || data.Length < 8) return null;
            try
            {
                using (MemoryStream ms = new MemoryStream(data))
                using (BinaryReader r = new BinaryReader(ms, Encoding.UTF8))
                {
                    if (r.ReadInt32() != NetProtocol.BeaconMagic) return null;
                    LobbyBeacon b = new LobbyBeacon();
                    b.version = r.ReadInt32();
                    b.port = r.ReadUInt16();
                    b.isPrivate = r.ReadBoolean();
                    b.players = r.ReadByte();
                    b.maxPlayers = r.ReadByte();
                    b.open = r.ReadBoolean();
                    b.name = r.ReadString();
                    return b;
                }
            }
            catch (Exception) { return null; }
        }
    }

    public static class NetProtocol
    {
        public const int Magic = 0x57524343;       // "CCRW"
        public const int BeaconMagic = 0x42524343; // "CCRB"
        public const string MessageName = "cc";

        public static string Clip(string s, int max)
        {
            if (string.IsNullOrEmpty(s)) return "";
            s = s.Trim();
            return s.Length > max ? s.Substring(0, max) : s;
        }

        /// <summary>The password never crosses the network in plain text. An empty password hashes to "".</summary>
        public static string HashPassword(string password)
        {
            if (string.IsNullOrEmpty(password)) return "";
            using (SHA256 sha = SHA256.Create())
            {
                byte[] h = sha.ComputeHash(Encoding.UTF8.GetBytes("ClosingCrew:" + password));
                StringBuilder sb = new StringBuilder(h.Length * 2);
                for (int i = 0; i < h.Length; i++) sb.Append(h[i].ToString("x2"));
                return sb.ToString();
            }
        }

        /// <summary>
        /// The host's connection approval (GDD Procedures: a private lobby needs the host's password).
        /// Returns null to approve, otherwise the reason the client sees.
        /// </summary>
        public static string Approve(JoinRequest request, bool isPrivate, string passwordHash, bool lobbyOpen, int players)
        {
            if (request == null) return "Not a Closing Crew game.";
            if (request.version != GameConfig.NetProtocolVersion)
                return "Version mismatch (host " + GameConfig.NetProtocolVersion + ", you " + request.version + "). Update the game.";
            if (isPrivate && request.passwordHash != passwordHash) return "Wrong password.";
            if (!lobbyOpen) return "The work day has already started.";
            if (players >= GameConfig.MaxPlayers) return "The lobby is full (" + GameConfig.MaxPlayers + " players).";
            return null;
        }
    }
}
