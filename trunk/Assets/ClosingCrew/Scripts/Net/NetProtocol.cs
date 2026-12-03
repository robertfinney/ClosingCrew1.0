using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>Message types sent on the single "cc" named message (first byte).</summary>
    public enum NetMsg : byte
    {
        WorldStart = 1, // H->C: your slot, the map and the world seed
        CrewRoster = 2, // H->C: every crew member's slot and look (sent whenever the crew changes)
        Snapshot = 3,   // H->C: 20 times a second, the game state everyone sees
        Input = 4,      // C->H: every frame, the client player's controls
    }

    /// <summary>Stable indices for weapons, armor and products on the wire (0 = none).</summary>
    public static class NetDefs
    {
        public static readonly WeaponDef[] Weapons = GameConfig.AllWeapons; // append only: the first five are the originals
        public static readonly ArmorDef[] Armors = GameConfig.AllArmors;
        public static readonly EnemyDef[] Enemies = { GameConfig.Protester, GameConfig.AlienTrooper, GameConfig.TentacleBeast, GameConfig.Zombie, GameConfig.RivalCrew, GameConfig.Demon, GameConfig.GiantWorm, GameConfig.SyntheticRobot,
            GameConfig.BossTentacleBeast, GameConfig.BossWorm, GameConfig.BossWerewolf, GameConfig.BossBigfoot, GameConfig.BossLizard };
        public static byte Enemy(EnemyDef e) { return Id(Enemies, e); }
        public static EnemyDef Enemy(byte id) { return Def(Enemies, id); }

        public static byte Id<T>(T[] table, T def) where T : class
        {
            if (def == null) return 0;
            for (int i = 0; i < table.Length; i++) if (table[i] == def) return (byte)(i + 1);
            return 0;
        }

        public static T Def<T>(T[] table, byte id) where T : class
        {
            return id > 0 && id <= table.Length ? table[id - 1] : null;
        }

        public static byte Weapon(WeaponDef w) { return Id(Weapons, w); }
        public static byte Armor(ArmorDef a) { return Id(Armors, a); }
        public static byte Product(ProductDef p) { return Id(GameConfig.AllItems, p); } // shelf products first, then crafting items
        public static WeaponDef Weapon(byte id) { return Def(Weapons, id); }
        public static ArmorDef Armor(byte id) { return Def(Armors, id); }
        public static ProductDef Product(byte id) { return Def(GameConfig.AllItems, id); }
    }

    /// <summary>
    /// One frame of a client player's controls. Held controls are sent as they are; presses are sent as counters
    /// that only go up, so a lost or merged frame never loses a press (the host replays one press per frame).
    /// </summary>
    public struct InputFrame
    {
        public const int Presses = 8;
        public const int Dodge = 0, Interact = 1, ShopCycle = 2, Item0 = 3, Item1 = 4, Item2 = 5, ScrollUp = 6, ScrollDown = 7;

        public Vector2 move;
        public bool hasAim, hasAimPoint, attackHeld, keyboardMouse;
        public bool item0Held, item1Held, item2Held, sprintHeld;
        public Vector3 aimDir, aimPoint;
        public byte[] counters; // Presses long
        /// <summary>Bumped for each hotbar drag that swaps two item slots; swapPair = from * 3 + to (the latest swap).</summary>
        public byte swapSeq, swapPair;
        /// <summary>Bumped for each order given to a staff member from the HUD menu: the staff slot and the StaffCommand.</summary>
        public byte staffSeq, staffSlot, staffCommand;
        /// <summary>Bumped for each u-boat cart action from the HUD panel: the cart, the CartAction and its argument.</summary>
        public byte cartSeq, cartIndex, cartAction, cartArg;

        public bool ItemHeld(int i) { return i == 0 ? item0Held : i == 1 ? item1Held : i == 2 && item2Held; }

        public byte[] Encode()
        {
            using (MemoryStream ms = new MemoryStream(64))
            using (BinaryWriter w = new BinaryWriter(ms))
            {
                w.Write((byte)NetMsg.Input);
                w.Write(move.x); w.Write(move.y);
                int flags = (hasAim ? 1 : 0) | (hasAimPoint ? 2 : 0) | (attackHeld ? 4 : 0) | (keyboardMouse ? 8 : 0)
                          | (item0Held ? 16 : 0) | (item1Held ? 32 : 0) | (item2Held ? 64 : 0) | (sprintHeld ? 128 : 0);
                w.Write((byte)flags);
                w.Write(aimDir.x); w.Write(aimDir.z);
                w.Write(aimPoint.x); w.Write(aimPoint.y); w.Write(aimPoint.z);
                for (int i = 0; i < Presses; i++) w.Write(counters != null && i < counters.Length ? counters[i] : (byte)0);
                w.Write(swapSeq); w.Write(swapPair);
                w.Write(staffSeq); w.Write(staffSlot); w.Write(staffCommand);
                w.Write(cartSeq); w.Write(cartIndex); w.Write(cartAction); w.Write(cartArg);
                w.Flush();
                return ms.ToArray();
            }
        }

        public static InputFrame Decode(BinaryReader r)
        {
            InputFrame f = new InputFrame();
            f.move = Vector2.ClampMagnitude(new Vector2(r.ReadSingle(), r.ReadSingle()), 1f);
            int flags = r.ReadByte();
            f.hasAim = (flags & 1) != 0; f.hasAimPoint = (flags & 2) != 0; f.attackHeld = (flags & 4) != 0; f.keyboardMouse = (flags & 8) != 0;
            f.item0Held = (flags & 16) != 0; f.item1Held = (flags & 32) != 0; f.item2Held = (flags & 64) != 0; f.sprintHeld = (flags & 128) != 0;
            f.aimDir = new Vector3(r.ReadSingle(), 0f, r.ReadSingle());
            f.aimPoint = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            f.counters = r.ReadBytes(Presses);
            f.swapSeq = r.ReadByte(); f.swapPair = r.ReadByte();
            f.staffSeq = r.ReadByte(); f.staffSlot = r.ReadByte(); f.staffCommand = r.ReadByte();
            f.cartSeq = r.ReadByte(); f.cartIndex = r.ReadByte(); f.cartAction = r.ReadByte(); f.cartArg = r.ReadByte();
            return f;
        }
    }

    /// <summary>Who is on the crew and how each one looks, so a client can spawn the same crew members.</summary>
    public class CrewIdentity
    {
        public int slot;
        public CrewDetails details;
        public string appearanceJson = "";
        public int money;

        /// <summary>A crew slot played on this PC: its look and money from this PC's save data.</summary>
        public static CrewIdentity ForLocalSlot(int slot)
        {
            CrewIdentity id = new CrewIdentity { slot = slot, details = SaveData.LoadDetails(slot), money = SaveData.LoadMoney(slot) };
            CharacterAppearance look;
            if (CharacterAppearance.TryLoad(slot, out look)) id.appearanceJson = JsonUtility.ToJson(look);
            return id;
        }

        public static CrewIdentity FromJoin(int slot, JoinRequest q)
        {
            return new CrewIdentity { slot = slot, details = q.Details(), appearanceJson = q.appearanceJson ?? "", money = q.money };
        }

        public void Write(BinaryWriter w)
        {
            w.Write((byte)slot);
            CrewDetails d = details ?? new CrewDetails();
            w.Write((byte)d.eye); w.Write((byte)d.skin); w.Write((byte)d.hairStyle); w.Write((byte)d.hairColor); w.Write((byte)d.facialHair);
            w.Write(appearanceJson ?? "");
            w.Write(money);
        }

        public static CrewIdentity Read(BinaryReader r)
        {
            CrewIdentity id = new CrewIdentity { slot = r.ReadByte() };
            CrewDetails d = new CrewDetails { eye = r.ReadByte(), skin = r.ReadByte(), hairStyle = r.ReadByte(), hairColor = r.ReadByte(), facialHair = r.ReadByte() };
            d.Cycle(0, 0); d.Cycle(1, 0); d.Cycle(2, 0); d.Cycle(3, 0); d.Cycle(4, 0);
            id.details = d;
            id.appearanceJson = r.ReadString();
            id.money = r.ReadInt32();
            return id;
        }

        public static byte[] EncodeRoster(System.Collections.Generic.List<CrewIdentity> roster)
        {
            using (MemoryStream ms = new MemoryStream())
            using (BinaryWriter w = new BinaryWriter(ms, Encoding.UTF8))
            {
                w.Write((byte)NetMsg.CrewRoster);
                w.Write((byte)roster.Count);
                for (int i = 0; i < roster.Count; i++) roster[i].Write(w);
                w.Flush();
                return ms.ToArray();
            }
        }

        public static System.Collections.Generic.List<CrewIdentity> DecodeRoster(BinaryReader r)
        {
            int n = r.ReadByte();
            var list = new System.Collections.Generic.List<CrewIdentity>(n);
            for (int i = 0; i < n; i++) list.Add(Read(r));
            return list;
        }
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
