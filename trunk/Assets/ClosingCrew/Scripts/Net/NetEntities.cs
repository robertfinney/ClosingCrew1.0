using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>The kinds of runtime-spawned objects a LAN client sees. The numbers are part of the protocol.</summary>
    public enum NetKind : byte
    {
        Enemy = 1, Customer = 2, Pallet = 3, Box = 4, Cardboard = 5, Cart = 6, Loot = 7, Bottle = 8,
        Fire = 9, Projectile = 10, Truck = 11, Ship = 12, Tornado = 13, Van = 14, Assist = 15, Portal = 16, WormHole = 17, Trap = 18, Merchant = 19,
    }

    /// <summary>The network id of a runtime-spawned object (host: assigned when first seen; client: from the host).</summary>
    public class NetEntity : MonoBehaviour
    {
        public ushort id;
        public NetKind kind;
    }

    /// <summary>
    /// Replicates every runtime-spawned object (enemies, customers, boxes, carts, loot, events...) from the host to
    /// LAN clients. The host finds them in the game's own registries each snapshot, so no spawn site had to change:
    /// [spawns: id, kind, position, spawn args][despawns: id][states: id, length, position, yaw (half), scale (half), kind state].
    /// A client builds each object with the same Spawn() the host used, then only shows it (its simulation is off).
    /// </summary>
    public static class NetEntities
    {
        // Host
        static ushort nextId = 1;
        static readonly Dictionary<ushort, NetEntity> sent = new Dictionary<ushort, NetEntity>();
        static readonly List<KeyValuePair<MonoBehaviour, NetKind>> live = new List<KeyValuePair<MonoBehaviour, NetKind>>();
        static readonly HashSet<ushort> seen = new HashSet<ushort>();
        static readonly List<NetEntity> spawns = new List<NetEntity>();
        static readonly List<ushort> despawns = new List<ushort>();

        // Client
        static readonly Dictionary<ushort, NetEntity> shown = new Dictionary<ushort, NetEntity>();
        static readonly List<ProductDef> netBasket = new List<ProductDef>();
        static readonly List<byte> netBasketVariants = new List<byte>();
        static readonly byte[] netUnits = new byte[GameConfig.ContainerCapacity];

        public static void ResetStatics()
        {
            nextId = 1;
            sent.Clear();
            shown.Clear();
            unitsFor.Clear();
            unitsSentLast.Clear();
            unitsRound = 0;
        }

        /// <summary>Host: send every live object again (a client joined, or the world was rebuilt).</summary>
        public static void ResendAll() { sent.Clear(); unitsFor.Clear(); }

        /// <summary>Client: the world was rebuilt, so everything shown is gone.</summary>
        public static void ClientReset() { shown.Clear(); }

        public static int ShownCount { get { return shown.Count; } }

        public static NetEntity Shown(ushort id)
        {
            NetEntity e;
            return shown.TryGetValue(id, out e) && e != null ? e : null;
        }

        // ------------------------------------------------------------------ host

        static void Gather()
        {
            live.Clear();
            // Order matters: a customer before its assist task, so a client can attach the task.
            Add(Enemy.All, NetKind.Enemy);
            Add(Customer.All, NetKind.Customer);
            Add(ProductPallet.Pallets, NetKind.Pallet);
            Add(ProductBox.Boxes, NetKind.Box);
            Add(Cardboard.All, NetKind.Cardboard);
            Add(ShoppingCart.All, NetKind.Cart);
            Add(LootDrop.All, NetKind.Loot);
            Add(ThrownBottle.All, NetKind.Bottle);
            Add(FirePatch.All, NetKind.Fire);
            Add(Projectile.All, NetKind.Projectile);
            Add(Truck.All, NetKind.Truck);
            Add(AlienShip.All, NetKind.Ship);
            Add(Tornado.All, NetKind.Tornado);
            Add(RivalVan.All, NetKind.Van);
            Add(HellPortal.All, NetKind.Portal);
            Add(WormHole.All, NetKind.WormHole);
            Add(BananaTrap.All, NetKind.Trap);
            Add(MerchantCaravan.All, NetKind.Merchant);
            for (int i = 0; i < TaskZone.All.Count; i++)
            {
                AssistTask a = TaskZone.All[i] as AssistTask;
                if (a != null && a.customer != null) live.Add(new KeyValuePair<MonoBehaviour, NetKind>(a, NetKind.Assist));
            }
        }

        static void Add<T>(List<T> list, NetKind kind) where T : MonoBehaviour
        {
            for (int i = 0; i < list.Count; i++)
                if (list[i] != null && list[i].isActiveAndEnabled) live.Add(new KeyValuePair<MonoBehaviour, NetKind>(list[i], kind));
        }

        /// <summary>Host: writes this snapshot's spawns, despawns and states.</summary>
        public static void Write(BinaryWriter w)
        {
            Gather();
            seen.Clear();
            spawns.Clear();
            despawns.Clear();
            for (int i = 0; i < live.Count; i++)
            {
                MonoBehaviour m = live[i].Key;
                NetEntity e = m.GetComponent<NetEntity>();
                if (e == null || e.kind != live[i].Value)
                {
                    if (e == null) e = m.gameObject.AddComponent<NetEntity>();
                    e.id = nextId++;
                    if (nextId == 0) nextId = 1;
                    e.kind = live[i].Value;
                }
                seen.Add(e.id);
                if (!sent.ContainsKey(e.id)) { sent[e.id] = e; spawns.Add(e); }
            }
            foreach (KeyValuePair<ushort, NetEntity> kv in sent) if (!seen.Contains(kv.Key)) despawns.Add(kv.Key);
            for (int i = 0; i < despawns.Count; i++) sent.Remove(despawns[i]);

            w.Write((ushort)spawns.Count);
            for (int i = 0; i < spawns.Count; i++)
            {
                NetEntity e = spawns[i];
                w.Write(e.id);
                w.Write((byte)e.kind);
                WriteVector(w, e.transform.position);
                WriteSpawn(w, e);
            }
            w.Write((ushort)despawns.Count);
            for (int i = 0; i < despawns.Count; i++) w.Write(despawns[i]);

            w.Write((ushort)live.Count);
            using (MemoryStream block = new MemoryStream(64))
            using (BinaryWriter bw = new BinaryWriter(block, Encoding.UTF8))
            {
                for (int i = 0; i < live.Count; i++)
                {
                    NetEntity e = live[i].Key.GetComponent<NetEntity>();
                    block.SetLength(0);
                    Transform t = e.transform;
                    WriteVector(bw, t.position);
                    bw.Write(Mathf.FloatToHalf(t.eulerAngles.y)); // half floats: ~0.25 deg / ~0.001 scale is plenty
                    bw.Write(Mathf.FloatToHalf(t.lossyScale.x));
                    WriteState(bw, e);
                    bw.Flush();
                    w.Write(e.id);
                    WriteLength(w, (int)block.Length);
                    w.Write(block.GetBuffer(), 0, (int)block.Length);
                }
            }
        }

        static void WriteSpawn(BinaryWriter w, NetEntity e)
        {
            switch (e.kind)
            {
                case NetKind.Enemy:
                    Enemy en = e.GetComponent<Enemy>();
                    w.Write(NetDefs.Enemy(en.def));
                    w.Write(en.Ambusher);
                    w.Write((short)en.Variant);
                    w.Write(en.Look != null ? JsonUtility.ToJson(en.Look) : "");
                    w.Write(en.Elite);
                    break;
                case NetKind.Customer:
                    Customer c = e.GetComponent<Customer>();
                    w.Write((byte)c.shirt);
                    w.Write((byte)c.skin);
                    break;
                case NetKind.Loot:
                    LootDrop l = e.GetComponent<LootDrop>();
                    w.Write((byte)l.kind);
                    w.Write(l.kind == LootKind.Weapon ? NetDefs.Weapon(l.weapon) : l.kind == LootKind.Armor ? NetDefs.Armor(l.armor) : l.kind == LootKind.Ammo ? (byte)l.ammoKind : NetDefs.Product(l.product));
                    w.Write(l.variant);
                    break;
                case NetKind.Bottle:
                    w.Write(NetDefs.Product(GameConfig.Vodka)); // only Vodka can be thrown
                    break;
                case NetKind.Merchant:
                    e.GetComponent<MerchantCaravan>().WriteSpawn(w);
                    break;
                case NetKind.Projectile:
                    Projectile pr = e.GetComponent<Projectile>();
                    w.Write((byte)(pr != null ? pr.Style : ProjectileStyle.Shock));
                    w.Write(e.transform.forward.x); w.Write(e.transform.forward.z);
                    break;
                case NetKind.Assist:
                    AssistTask a = e.GetComponent<AssistTask>();
                    NetEntity owner = a.customer != null ? a.customer.GetComponent<NetEntity>() : null;
                    w.Write(owner != null ? owner.id : (ushort)0);
                    break;
            }
        }

        static void WriteState(BinaryWriter w, NetEntity e)
        {
            switch (e.kind)
            {
                case NetKind.Merchant:
                    e.GetComponent<MerchantCaravan>().WriteState(w);
                    break;
                case NetKind.Enemy:
                    Enemy en = e.GetComponent<Enemy>();
                    Health h = en.GetComponent<Health>();
                    Vector3 f = en.NetFacing;
                    w.Write(f.x); w.Write(f.z);
                    w.Write(h != null ? h.current : 0f);
                    w.Write(h != null ? h.max : 1f);
                    w.Write(en.attacks);
                    w.Write(en.Slipping);
                    if (en.IsBoss) en.WriteBossNet(w);
                    break;
                case NetKind.Customer:
                    Customer c = e.GetComponent<Customer>();
                    w.Write(c.NetState);
                    w.Write(c.NetHealth);
                    w.Write((byte)c.basket.Count);
                    for (int i = 0; i < c.basket.Count; i++) { w.Write(NetDefs.Product(c.basket[i])); w.Write(c.BasketVariant(i)); }
                    break;
                case NetKind.Pallet:
                    w.Write((byte)Mathf.Max(0, e.GetComponent<ProductPallet>().hitsRemaining));
                    break;
                case NetKind.Box:
                    w.Write((byte)e.GetComponent<ProductBox>().state);
                    break;
                case NetKind.Cart:
                    ShoppingCart cart = e.GetComponent<ShoppingCart>();
                    int pusherSlot = cart.pusher != null ? Mathf.Clamp(cart.pusher.slot, 0, 126) : 127;
                    w.Write((byte)((cart.parked ? 1 : 0) | (pusherSlot << 1)));
                    w.Write((byte)(Mathf.Min(cart.load.Count, 15) | (Mathf.Min(cart.cardboard.Count, 15) << 4)));
                    break;
                case NetKind.Fire:
                    w.Write(e.GetComponent<FirePatch>().remaining);
                    break;
                case NetKind.Ship:
                    w.Write(e.GetComponent<AlienShip>().Leaving);
                    break;
                case NetKind.Assist:
                    AssistTask a = e.GetComponent<AssistTask>();
                    w.Write(a.progress);
                    w.Write(a.IsAvailable);
                    break;
            }
        }

        // ------------------------------------------------------------------ client

        /// <summary>Client: applies the entity section of a snapshot taken at serverTime.</summary>
        public static void Read(BinaryReader r, GameManager gm, float serverTime)
        {
            Transform root = gm.WorldRoot;
            int nSpawn = r.ReadUInt16();
            for (int i = 0; i < nSpawn; i++)
            {
                ushort id = r.ReadUInt16();
                NetKind kind = (NetKind)r.ReadByte();
                Vector3 p = ReadVector(r);
                GameObject go = ReadSpawn(r, kind, p, gm);
                if (go == null || root == null) { if (go != null) Object.Destroy(go); continue; }
                NetEntity old;
                if (shown.TryGetValue(id, out old) && old != null) Object.Destroy(old.gameObject); // sent again (a resend)
                NetEntity e = go.GetComponent<NetEntity>() ?? go.AddComponent<NetEntity>();
                e.id = id;
                e.kind = kind;
                MakeReplica(go, kind);
                shown[id] = e;
            }

            int nDespawn = r.ReadUInt16();
            for (int i = 0; i < nDespawn; i++)
            {
                ushort id = r.ReadUInt16();
                NetEntity e;
                if (shown.TryGetValue(id, out e))
                {
                    shown.Remove(id);
                    if (e != null)
                    {
                        if (e.kind == NetKind.Loot) { LootDrop l = e.GetComponent<LootDrop>(); if (l != null) l.OnNetDespawn(); } // picked up: the Pickup clip
                        e.gameObject.SetActive(false); // leaves every registry this frame
                        Object.Destroy(e.gameObject);
                    }
                }
            }

            int nState = r.ReadUInt16();
            for (int i = 0; i < nState; i++)
            {
                ushort id = r.ReadUInt16();
                int length = ReadLength(r);
                long end = r.BaseStream.Position + length;
                NetEntity e = Shown(id);
                if (e != null)
                {
                    Vector3 p = ReadVector(r);
                    float yaw = Mathf.HalfToFloat(r.ReadUInt16());
                    float scale = Mathf.HalfToFloat(r.ReadUInt16());
                    NetReplica rep = e.GetComponent<NetReplica>();
                    if (rep != null) rep.Push(serverTime, p, Quaternion.Euler(0f, yaw, 0f));
                    if (Mathf.Abs(e.transform.localScale.x - scale) > 0.001f) e.transform.localScale = Vector3.one * scale;
                    ReadState(r, e, gm);
                }
                r.BaseStream.Position = end;
            }
        }

        static GameObject ReadSpawn(BinaryReader r, NetKind kind, Vector3 p, GameManager gm)
        {
            Transform root = gm.WorldRoot;
            switch (kind)
            {
                case NetKind.Enemy:
                {
                    EnemyDef def = NetDefs.Enemy(r.ReadByte()) ?? GameConfig.Zombie;
                    bool ambusher = r.ReadBoolean();
                    int variant = r.ReadInt16();
                    string json = r.ReadString();
                    EnemyAppearance look = null;
                    if (json.Length > 0) { try { look = JsonUtility.FromJson<EnemyAppearance>(json); } catch (System.Exception) { } }
                    bool elite = r.ReadBoolean();
                    if (root == null) return null;
                    Enemy spawned = Enemy.Spawn(root, p, def, ambusher, variant, look);
                    if (elite) spawned.MakeElite();
                    return spawned.gameObject;
                }
                case NetKind.Customer:
                {
                    int shirt = r.ReadByte(), skin = r.ReadByte();
                    return root != null ? Customer.Spawn(root, p, p, p, shirt, skin).gameObject : null;
                }
                case NetKind.Pallet: return root != null ? ProductPallet.Spawn(root, p).gameObject : null;
                case NetKind.Box: return root != null ? ProductBox.Spawn(root, p).gameObject : null;
                case NetKind.Cardboard: return root != null ? Cardboard.Spawn(root, p).gameObject : null;
                case NetKind.Cart: return root != null ? ShoppingCart.Spawn(root, p).gameObject : null;
                case NetKind.Loot:
                {
                    LootKind lk = (LootKind)r.ReadByte();
                    byte def = r.ReadByte();
                    byte variant = r.ReadByte();
                    if (root == null) return null;
                    if (lk == LootKind.Ammo) return LootDrop.SpawnAmmo(root, p, (AmmoKind)def).gameObject;
                    return LootDrop.Spawn(root, p, lk, lk == LootKind.Weapon ? NetDefs.Weapon(def) : null,
                        lk == LootKind.Armor ? NetDefs.Armor(def) : null, lk == LootKind.Product ? NetDefs.Product(def) : null, variant).gameObject;
                }
                case NetKind.Bottle:
                {
                    ProductDef product = NetDefs.Product(r.ReadByte()) ?? GameConfig.Vodka;
                    return root != null ? ThrownBottle.Throw(root, p, p + Vector3.forward, product, null).gameObject : null;
                }
                case NetKind.Fire: return root != null ? FirePatch.Ignite(root, p, null, false).gameObject : null;
                case NetKind.Projectile:
                {
                    ProjectileStyle style = (ProjectileStyle)r.ReadByte();
                    Vector3 fwd = new Vector3(r.ReadSingle(), 0f, r.ReadSingle());
                    return root != null ? Projectile.FireReplica(root, p, fwd, style).gameObject : null; // D19: flash at the shooter's muzzle
                }
                case NetKind.Truck: return root != null ? Truck.Spawn(root, p, p, p, new Vector3[0]).gameObject : null;
                case NetKind.Ship: return root != null && gm.Layout != null ? AlienShip.Spawn(root, gm.Layout).gameObject : null;
                case NetKind.Tornado: return root != null && gm.Layout != null ? Tornado.Spawn(root, gm.Layout).gameObject : null;
                case NetKind.Van: return root != null ? RivalVan.Build(root, p).gameObject : null;
                case NetKind.Portal: return root != null ? HellPortal.Spawn(root, p, 0).gameObject : null;
                case NetKind.WormHole: return root != null ? WormHole.Spawn(root, p, 0).gameObject : null;
                case NetKind.Trap: return root != null ? BananaTrap.Drop(root, p).gameObject : null;
                case NetKind.Merchant:
                {
                    MerchantCaravan mc = MerchantCaravan.ReadSpawn(r, root, p);
                    return mc != null ? mc.gameObject : null;
                }
                case NetKind.Assist:
                {
                    NetEntity owner = Shown(r.ReadUInt16());
                    Customer c = owner != null ? owner.GetComponent<Customer>() : null;
                    return c != null ? AssistTask.Create(c).gameObject : null;
                }
            }
            return null;
        }

        /// <summary>Client: the object only shows the host's state; its own movement and physics are off.</summary>
        static void MakeReplica(GameObject go, NetKind kind)
        {
            UnityEngine.AI.NavMeshAgent agent = go.GetComponent<UnityEngine.AI.NavMeshAgent>();
            if (agent != null) agent.enabled = false;
            foreach (Rigidbody rb in go.GetComponentsInChildren<Rigidbody>()) rb.isKinematic = true;
            if (kind == NetKind.Assist) return; // rides on its customer
            NetReplica rep = go.GetComponent<NetReplica>() ?? go.AddComponent<NetReplica>();
            rep.rotate = true;
        }

        static void ReadState(BinaryReader r, NetEntity e, GameManager gm)
        {
            switch (e.kind)
            {
                case NetKind.Merchant:
                {
                    MerchantCaravan mc = e.GetComponent<MerchantCaravan>();
                    if (mc != null) mc.ReadState(r);
                    break;
                }
                case NetKind.Enemy:
                {
                    Vector3 f = new Vector3(r.ReadSingle(), 0f, r.ReadSingle());
                    float cur = r.ReadSingle(), max = r.ReadSingle();
                    byte attacks = r.ReadByte();
                    Enemy en = e.GetComponent<Enemy>();
                    bool slipping = r.ReadBoolean();
                    if (en != null) en.ApplyNetSlip(slipping);
                    if (en != null && en.IsBoss) en.ReadBossNet(r);
                    if (en != null) en.ApplyNet(f, cur, max, attacks);
                    break;
                }
                case NetKind.Customer:
                {
                    byte state = r.ReadByte();
                    float hp = r.ReadSingle();
                    int n = r.ReadByte();
                    netBasket.Clear();
                    netBasketVariants.Clear();
                    for (int i = 0; i < n; i++)
                    {
                        ProductDef p = NetDefs.Product(r.ReadByte());
                        byte v = r.ReadByte();
                        if (p != null) { netBasket.Add(p); netBasketVariants.Add(v); }
                    }
                    Customer c = e.GetComponent<Customer>();
                    if (c != null) c.ApplyNet(state, netBasket, hp, netBasketVariants);
                    break;
                }
                case NetKind.Pallet:
                {
                    ProductPallet p = e.GetComponent<ProductPallet>();
                    int hits = r.ReadByte();
                    if (p != null) p.ApplyNet(hits);
                    break;
                }
                case NetKind.Box:
                {
                    ProductBox b = e.GetComponent<ProductBox>();
                    BoxState s = (BoxState)r.ReadByte();
                    if (b != null) b.ApplyNetState(s);
                    break;
                }
                case NetKind.Cart:
                {
                    ShoppingCart c = e.GetComponent<ShoppingCart>();
                    int a = r.ReadByte(), b = r.ReadByte();
                    bool parked = (a & 1) != 0;
                    int pusher = a >> 1;
                    int load = b & 15, cardboard = b >> 4;
                    if (c == null) break;
                    c.parked = parked;
                    c.pusher = pusher == 127 ? null : gm.CrewInSlot(pusher);
                    c.netLoad = load;
                    c.netCardboard = cardboard;
                    break;
                }
                case NetKind.Fire:
                {
                    FirePatch f = e.GetComponent<FirePatch>();
                    float remaining = r.ReadSingle();
                    if (f != null) f.remaining = remaining;
                    break;
                }
                case NetKind.Ship:
                {
                    AlienShip s = e.GetComponent<AlienShip>();
                    bool leaving = r.ReadBoolean();
                    if (s != null) s.ApplyNet(leaving);
                    break;
                }
                case NetKind.Assist:
                {
                    AssistTask a = e.GetComponent<AssistTask>();
                    float progress = r.ReadSingle();
                    bool available = r.ReadBoolean();
                    if (a != null) { a.progress = progress; a.netAvailable = available; }
                    break;
                }
            }
        }

        // ------------------------------------------------------------------ stable tasks

        /// <summary>
        /// Tasks built with the world (shelves, registers, the baler, expired products) and the closing chores. Both
        /// machines create them in the same order and never destroy them, so they are matched by position in this list.
        /// </summary>
        static readonly List<TaskZone> stable = new List<TaskZone>();

        static List<TaskZone> StableTasks()
        {
            stable.Clear();
            for (int i = 0; i < TaskZone.All.Count; i++)
                if (TaskZone.All[i] != null && !(TaskZone.All[i] is AssistTask)) stable.Add(TaskZone.All[i]);
            return stable;
        }

        /// <summary>The units byte that means "this shelf's units are as last sent" (a shelf holds far fewer).</summary>
        public const byte UnitsUnchanged = 255;

        // Host: each stable task's shelf units as last sent ([0] = count), so an unchanged shelf costs one byte.
        // Snapshots are never acknowledged, so a shelf is also resent every NetShelfRefreshSnapshots snapshots
        // (round robin): a client that skipped one (no world yet) catches up. A joiner gets all of them (ResendAll).
        static readonly List<TaskZone> unitsFor = new List<TaskZone>();
        static readonly List<byte[]> unitsSent = new List<byte[]>();
        static readonly HashSet<TaskZone> unitsSentLast = new HashSet<TaskZone>();
        static int unitsRound;

        /// <summary>Host: whether the last snapshot carried this shelf's units.</summary>
        public static bool UnitsSentLast(TaskZone t) { return unitsSentLast.Contains(t); }

        static bool UnitsChanged(int index, TaskZone t, byte[] units, int count)
        {
            while (unitsFor.Count <= index) unitsFor.Add(null);
            while (unitsSent.Count <= index) unitsSent.Add(new byte[GameConfig.ContainerCapacity + 1]);
            byte[] last = unitsSent[index];
            bool changed = unitsFor[index] != t || last[0] != count;
            for (int u = 0; u < count && !changed; u++) changed = last[u + 1] != units[u];
            if (!changed) return false;
            unitsFor[index] = t;
            last[0] = (byte)count;
            System.Array.Copy(units, 0, last, 1, count);
            return true;
        }

        public static void WriteTasks(BinaryWriter w)
        {
            List<TaskZone> tasks = StableTasks();
            unitsSentLast.Clear();
            w.Write((ushort)tasks.Count);
            using (MemoryStream block = new MemoryStream(64))
            using (BinaryWriter bw = new BinaryWriter(block, Encoding.UTF8))
            {
                for (int i = 0; i < tasks.Count; i++)
                {
                    TaskZone t = tasks[i];
                    block.SetLength(0);
                    bw.Write(t.progress);
                    bw.Write(t.duration);
                    bw.Write(t.completed);
                    bw.Write(t.IsAvailable);
                    bw.Write(t.Label ?? "");
                    ProductContainer c = t as ProductContainer;
                    Baler b = t as Baler;
                    bw.Write((byte)(c != null ? 1 : b != null ? 2 : 0));
                    if (c != null)
                    {
                        bw.Write((byte)c.stock); bw.Write(c.everFilled); bw.Write((byte)c.unloadedUnits);
                        int units = c.WriteNetUnits(netUnits); // each unit on the shelf: product and variant
                        bool refresh = i % GameConfig.NetShelfRefreshSnapshots == unitsRound;
                        if (UnitsChanged(i, t, netUnits, units) || refresh)
                        {
                            bw.Write((byte)units);
                            bw.Write(netUnits, 0, units);
                            unitsSentLast.Add(t);
                        }
                        else bw.Write(UnitsUnchanged);
                    }
                    if (b != null) { bw.Write((byte)Mathf.Min(255, b.pending)); bw.Write((short)b.bales); }
                    bw.Flush();
                    w.Write((ushort)block.Length);
                    w.Write(block.GetBuffer(), 0, (int)block.Length);
                }
            }
            unitsRound = (unitsRound + 1) % GameConfig.NetShelfRefreshSnapshots;
        }

        public static void ReadTasks(BinaryReader r)
        {
            List<TaskZone> tasks = StableTasks();
            int n = r.ReadUInt16();
            for (int i = 0; i < n; i++)
            {
                int length = r.ReadUInt16();
                long end = r.BaseStream.Position + length;
                if (i < tasks.Count)
                {
                    TaskZone t = tasks[i];
                    t.progress = r.ReadSingle();
                    t.duration = r.ReadSingle();
                    bool completed = r.ReadBoolean();
                    t.netAvailable = r.ReadBoolean();
                    t.netLabel = r.ReadString();
                    if (completed) t.ApplyNetCompleted();
                    int type = r.ReadByte();
                    ProductContainer c = t as ProductContainer;
                    Baler b = t as Baler;
                    if (type == 1 && c != null)
                    {
                        c.ApplyNet(r.ReadByte(), r.ReadBoolean(), r.ReadByte());
                        int units = r.ReadByte();
                        if (units != UnitsUnchanged)
                        {
                            units = Mathf.Min(units, netUnits.Length);
                            for (int u = 0; u < units; u++) netUnits[u] = r.ReadByte();
                            c.ApplyNetUnits(netUnits, units);
                        }
                    }
                    else if (type == 2 && b != null) b.ApplyNet(r.ReadByte(), r.ReadInt16());
                }
                r.BaseStream.Position = end;
            }
        }

        /// <summary>A state block's length: one byte, or 255 followed by a ushort for a long block.</summary>
        static void WriteLength(BinaryWriter w, int length)
        {
            if (length < 255) w.Write((byte)length);
            else { w.Write((byte)255); w.Write((ushort)length); }
        }

        static int ReadLength(BinaryReader r)
        {
            int n = r.ReadByte();
            return n < 255 ? n : r.ReadUInt16();
        }

        static void WriteVector(BinaryWriter w, Vector3 v) { w.Write(v.x); w.Write(v.y); w.Write(v.z); }
        static Vector3 ReadVector(BinaryReader r) { return new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); }
    }
}
