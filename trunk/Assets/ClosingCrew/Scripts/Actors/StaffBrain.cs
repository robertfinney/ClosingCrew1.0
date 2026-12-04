using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace ClosingCrew
{
    /// <summary>
    /// The mind of a hired NPC crew member ("staff"). The body is an ordinary <see cref="CrewMember"/> whose
    /// <see cref="PlayerInputSource"/> is a bot that reads this brain, so staff walk, carry, push carts, swing, work
    /// task zones and use items through exactly the same code as the players.
    ///   Work    the checklist: stock shelves (fetch boxes, open them, unload, flatten), break down pallets, bale
    ///           cardboard, collect carts, work any task zone (checkout, closing chores); fights enemies that come close
    ///   Attack  hunts the nearest enemy anywhere on the map (works when there are none)
    ///   Follow  walks in the leader's retinue: staggered rows behind them with a little organic jitter; fights enemies
    ///           near the leader
    ///   Hold    stays where it was told, fighting only what comes into reach
    /// The host runs it; LAN clients only see the result (and the command, for the HUD).
    /// </summary>
    public class StaffBrain : MonoBehaviour
    {
        public CrewMember crew;
        public StaffCommand command = StaffCommand.Work;
        /// <summary>The crew member being followed (Follow).</summary>
        public CrewMember leader;
        public Vector3 holdPoint;

        /// <summary>What it is doing right now ("Working: Checkout", "Fighting Frenzied Zombie", ...) for tests and the HUD.</summary>
        public string Activity { get; private set; } = "";

        enum Goal { None, StageBox, Bale, Corral, Task, Pallet, OpenBox, FlattenBox, FetchBox, Cardboard, FetchCart }

        // This frame's controls.
        int thinkFrame = -1;
        Vector2 move;
        bool attack, sprint, interact;
        int itemPress = -1;
        Vector3 aim;
        bool hasAim;

        // The current work goal.
        Goal goal;
        Object goalObject;
        Vector3 goalPoint;
        float decideTimer;

        // Path following.
        NavMeshPath path;
        readonly Vector3[] corners = new Vector3[32];
        int cornerCount, corner;
        Vector3 pathGoal = new Vector3(9999f, 0f, 9999f);
        float pathTimer;
        Vector3 lastPos;
        float stuckTime, unstickTime;
        Vector3 unstickDir;

        // Retinue heading (smoothed leader motion) and this member's own jitter in the formation.
        Vector3 heading = Vector3.back;
        Vector3 leaderLast;
        Vector2 jitter;
        float seed;

        /// <summary>Which brain is working a box, cart, pallet or cardboard sheet, so staff spread out.</summary>
        static readonly Dictionary<Object, StaffBrain> claims = new Dictionary<Object, StaffBrain>();

        public static StaffBrain Attach(CrewMember c, StaffCommand cmd)
        {
            StaffBrain b = c.gameObject.AddComponent<StaffBrain>();
            b.crew = c;
            b.command = cmd;
            b.holdPoint = c.transform.position;
            System.Random r = new System.Random(c.slot * 7919 + 17);
            b.jitter = new Vector2((float)r.NextDouble() - 0.5f, (float)r.NextDouble() - 0.5f) * 0.7f;
            b.seed = (float)r.NextDouble() * 10f;
            b.lastPos = c.transform.position;
            return b;
        }

        /// <summary>Gives an order. Follow needs the leader; Hold holds where the crew member stands now.</summary>
        public void Command(StaffCommand cmd, CrewMember by)
        {
            command = cmd;
            leader = cmd == StaffCommand.Follow ? by : null;
            if (cmd == StaffCommand.Hold) holdPoint = transform.position;
            if (leader != null) { leaderLast = leader.transform.position; heading = Flat(leader.Facing, Vector3.forward).normalized; }
            goal = Goal.None;
            Release();
        }

        void OnDisable() { Release(); }

        // ---------------------------------------------------------------- controls (read by the bot input)

        public Vector2 Move { get { Think(); return move; } }
        public bool AttackHeld { get { Think(); return attack; } }
        public bool SprintHeld { get { Think(); return sprint; } }
        public bool InteractPressed { get { Think(); return interact; } }
        public bool ItemPressed(int i) { Think(); return itemPress == i; }
        /// <summary>Next weapon when the one in hand is out of ammo and there is another to use.</summary>
        public int WeaponScroll { get { return crew != null && crew.weapons.Count > 1 && crew.AmmoFor(crew.CurrentWeapon) == 0 ? 1 : 0; } }
        public bool TryGetAim(out Vector3 dir) { Think(); dir = aim; return hasAim; }

        void Think()
        {
            if (thinkFrame == Time.frameCount) return;
            thinkFrame = Time.frameCount;
            move = Vector2.zero;
            attack = sprint = interact = false;
            itemPress = -1;
            hasAim = false;
            if (crew == null || !crew.IsAlive || !Net.Simulates) { Release(); Activity = crew != null && !crew.IsAlive ? "Down" : ""; return; }

            if (command == StaffCommand.Follow && (leader == null || !leader.IsAlive)) { command = StaffCommand.Work; leader = null; }
            Heal();
            Enemy e = PickEnemy();
            if (e != null) { Fight(e); return; }
            switch (command)
            {
                case StaffCommand.Follow: Follow(); break;
                case StaffCommand.Hold: Hold(); break;
                default: Work(); break;
            }
        }

        void Heal()
        {
            Health h = crew.health;
            if (h == null || h.current >= h.max * GameConfig.StaffHealBelow) return;
            for (int i = 0; i < crew.items.Length; i++)
            {
                ProductDef p = crew.items[i];
                if (p != null && p.heal > 0f && !p.throwable) { itemPress = i; return; }
            }
        }

        // ---------------------------------------------------------------- fighting

        float Reach { get { WeaponDef w = crew.CurrentWeapon; return w.ranged ? w.range * 0.85f : w.range + 0.2f; } }

        Enemy PickEnemy()
        {
            float range;
            switch (command)
            {
                case StaffCommand.Attack: range = 80f; break;
                case StaffCommand.Hold: range = Reach + 1.5f; break;
                default: range = GameConfig.StaffEngageRange; break;
            }
            Vector3 p = transform.position;
            Enemy best = null;
            float bestD = range;
            for (int i = 0; i < Enemy.All.Count; i++)
            {
                Enemy e = Enemy.All[i];
                if (e == null || !e.IsAlive) continue;
                float d = Art.FlatDistance(p, e.transform.position);
                if (d >= bestD) continue;
                if (command == StaffCommand.Follow && leader != null && Art.FlatDistance(leader.transform.position, e.transform.position) > GameConfig.StaffLeashRange) continue;
                bestD = d;
                best = e;
            }
            return best;
        }

        void Fight(Enemy e)
        {
            Vector3 to = Flat(e.transform.position - transform.position, crew.Facing);
            float d = to.magnitude;
            aim = d > 0.01f ? to / d : crew.Facing;
            hasAim = true;
            WeaponDef w = crew.CurrentWeapon;
            float want = w.ranged ? w.range * 0.6f : Mathf.Max(0.9f, w.range * 0.7f);
            bool mayMove = command != StaffCommand.Hold || Art.FlatDistance(holdPoint, transform.position) < 2.5f;
            if (d > want && mayMove) SteerTo(e.transform.position, want * 0.8f);
            attack = d <= Reach + 0.4f;
            Activity = "Fighting " + e.def.name;
        }

        // ---------------------------------------------------------------- following and holding

        /// <summary>
        /// The spot in the leader's retinue for the follower at index k: rows of three behind the leader, every other row
        /// shifted half a gap (staggered), each member nudged by its own small offset and a slow sway so the group never
        /// looks like a grid.
        /// </summary>
        public static Vector3 FormationSpot(Vector3 leaderPos, Vector3 heading, int k, Vector2 jitter, float sway)
        {
            float gap = GameConfig.StaffFollowSpacing;
            int row = k / 3, col = k % 3;
            float side = (col - 1) * gap + (row % 2 == 1 ? gap * 0.5f : 0f);
            float back = gap * 1.2f + row * gap;
            Vector3 right = Vector3.Cross(Vector3.up, heading);
            return leaderPos - heading * (back + jitter.y) + right * (side + jitter.x + sway);
        }

        void Follow()
        {
            Vector3 lp = leader.transform.position;
            Vector3 moved = Flat(lp - leaderLast, Vector3.zero);
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            if (moved.magnitude / dt > 0.5f) heading = Vector3.Slerp(heading, moved.normalized, 1f - Mathf.Exp(-6f * dt)).normalized;
            leaderLast = lp;

            int k = 0;
            GameManager gm = GameManager.Instance;
            if (gm != null)
                for (int i = 0; i < gm.Staff.Count; i++)
                {
                    CrewMember s = gm.Staff[i];
                    if (s == null || s == crew || !s.IsAlive || s.Brain == null) continue;
                    if (s.Brain.command == StaffCommand.Follow && s.Brain.leader == leader && s.slot < crew.slot) k++;
                }
            Vector3 spot = FormationSpot(lp, heading, k, jitter, Mathf.Sin(Time.time * 0.4f + seed) * 0.25f);
            NavMeshHit hit;
            if (NavMesh.SamplePosition(spot, out hit, 2f, NavMesh.AllAreas)) spot = hit.position;
            float d = Art.FlatDistance(spot, transform.position);
            if (d > 0.6f) SteerTo(spot, 0.4f);
            sprint = d > 5f;
            Activity = "Following " + leader.TagName;
        }

        void Hold()
        {
            if (Art.FlatDistance(holdPoint, transform.position) > 0.6f) SteerTo(holdPoint, 0.4f);
            Activity = "Holding";
        }

        // ---------------------------------------------------------------- work

        void Work()
        {
            decideTimer -= Time.deltaTime;
            if (decideTimer <= 0f || !GoalStillValid()) { decideTimer = 0.75f; ChooseGoal(); }
            DoGoal();
        }

        bool GoalStillValid()
        {
            switch (goal)
            {
                case Goal.None: return false;
                case Goal.StageBox: return crew.carriedBox != null && goalObject != null && ((ProductContainer)goalObject).CanStage;
                case Goal.Bale: return crew.carriedCardboard > 0 && Baler.Instance != null;
                case Goal.Corral: return crew.pushedCart != null;
                case Goal.Task: return goalObject != null && ((TaskZone)goalObject).IsAvailable && crew.carriedBox == null;
                case Goal.Pallet: return goalObject != null;
                case Goal.OpenBox: return goalObject != null && ((ProductBox)goalObject).state == BoxState.StagedSealed;
                case Goal.FlattenBox: return goalObject != null && ((ProductBox)goalObject).state == BoxState.StagedEmpty;
                case Goal.FetchBox: return goalObject != null && crew.carriedBox == null && ((ProductBox)goalObject).state == BoxState.Loose;
                case Goal.Cardboard: return goalObject != null && ((Cardboard)goalObject).enabled && crew.carriedCardboard < GameConfig.CardboardCarryMax;
                case Goal.FetchCart:
                    ShoppingCart c = goalObject as ShoppingCart;
                    return c != null && !c.parked && (c.pusher == null || c.pusher == crew) && crew.pushedCart == null;
            }
            return false;
        }

        void ChooseGoal()
        {
            Release();
            goal = Goal.None;
            goalObject = null;
            Vector3 p = transform.position;

            // Finish what is in hand first.
            if (crew.carriedBox != null)
            {
                ProductContainer best = null;
                float bestD = float.MaxValue;
                foreach (ProductContainer c in ProductContainer.Containers)
                {
                    if (c == null || !c.CanStage) continue;
                    float d = Art.FlatDistance(p, c.Anchor);
                    if (d < bestD) { bestD = d; best = c; }
                }
                if (best != null) Set(Goal.StageBox, best, best.Anchor);
                return;
            }
            if (crew.carriedCardboard > 0 && Baler.Instance != null) { Set(Goal.Bale, Baler.Instance, Baler.Instance.Anchor); return; }
            if (crew.pushedCart != null)
            {
                Vector3 corral = ShoppingCart.CorralPoint;
                float bestD = float.MaxValue;
                foreach (Vector3 c in ShoppingCart.Corrals) { float d = Art.FlatDistance(p, c); if (d < bestD) { bestD = d; corral = c; } }
                Set(Goal.Corral, null, corral);
                return;
            }

            // Otherwise the cheapest job: distance plus a small bias per kind, skipping things another member has taken.
            float score = float.MaxValue;
            foreach (TaskZone t in TaskZone.All)
            {
                if (t == null || !t.IsAvailable) continue;
                float s = Art.FlatDistance(p, t.Anchor) + (Claimed(t) ? 4f : 0f);
                if (s < score) { score = s; Set(Goal.Task, t, t.Anchor); }
            }
            foreach (ProductPallet pl in ProductPallet.Pallets)
            {
                if (pl == null) continue;
                float s = Art.FlatDistance(p, pl.transform.position) + (Claimed(pl) ? 3f : 0.5f);
                if (s < score) { score = s; Set(Goal.Pallet, pl, pl.transform.position); }
            }
            bool roomOnShelves = false;
            foreach (ProductContainer c in ProductContainer.Containers) if (c != null && c.CanStage) { roomOnShelves = true; break; }
            foreach (ProductBox b in ProductBox.Boxes)
            {
                if (b == null || Claimed(b)) continue;
                Goal g = b.state == BoxState.StagedSealed ? Goal.OpenBox : b.state == BoxState.StagedEmpty ? Goal.FlattenBox
                       : b.state == BoxState.Loose && roomOnShelves ? Goal.FetchBox : Goal.None;
                if (g == Goal.None) continue;
                float s = Art.FlatDistance(p, b.transform.position) + (g == Goal.FetchBox ? 2f : 1f);
                if (s < score) { score = s; Set(g, b, b.transform.position); }
            }
            if (crew.carriedCardboard < GameConfig.CardboardCarryMax)
                foreach (Cardboard cb in Cardboard.All)
                {
                    if (cb == null || !cb.enabled || cb.cart != null || Claimed(cb)) continue;
                    float s = Art.FlatDistance(p, cb.transform.position) + 3f;
                    if (s < score) { score = s; Set(Goal.Cardboard, cb, cb.transform.position); }
                }
            int parked = 0;
            foreach (ShoppingCart c in ShoppingCart.All) if (c != null && c.parked) parked++;
            if (parked < Mathf.Min(GameConfig.CartsToCollect, ShoppingCart.All.Count))
                foreach (ShoppingCart c in ShoppingCart.All)
                {
                    if (c == null || c.parked || c.pusher != null || Claimed(c)) continue;
                    float s = Art.FlatDistance(p, c.transform.position) + 6f;
                    if (s < score) { score = s; Set(Goal.FetchCart, c, c.transform.position); }
                }
            // Boxes, carts and cardboard are one member's job; task zones and pallets can be shared (others prefer free ones).
            if (goalObject != null) claims[goalObject] = this;
        }

        void Set(Goal g, Object o, Vector3 point) { goal = g; goalObject = o; goalPoint = point; }

        void DoGoal()
        {
            Vector3 p = transform.position;
            switch (goal)
            {
                case Goal.StageBox:
                    ProductContainer pc = (ProductContainer)goalObject;
                    SteerTo(pc.Anchor, pc.radius * 0.5f);
                    Activity = "Stocking " + pc.Label;
                    break;
                case Goal.Bale:
                    SteerTo(Baler.Instance.Anchor, Baler.Instance.radius * 0.5f);
                    Activity = "Baling cardboard";
                    break;
                case Goal.Corral:
                    SteerTo(goalPoint, 1f);
                    Activity = "Returning a cart";
                    break;
                case Goal.Task:
                    TaskZone t = (TaskZone)goalObject;
                    if (Art.FlatDistance(p, t.Anchor) > t.radius * 0.6f) SteerTo(t.Anchor, t.radius * 0.4f);
                    Activity = "Working: " + t.Label;
                    break;
                case Goal.Pallet:
                case Goal.OpenBox:
                case Goal.FlattenBox:
                    Component target = (Component)goalObject;
                    Vector3 to = Flat(target.transform.position - p, crew.Facing);
                    float d = to.magnitude;
                    float reach = Mathf.Max(0.9f, crew.CurrentWeapon.ranged ? 1.5f : crew.CurrentWeapon.range * 0.7f);
                    if (d > reach) SteerTo(target.transform.position, reach * 0.8f);
                    else
                    {
                        aim = d > 0.01f ? to / d : crew.Facing;
                        hasAim = true;
                        attack = true;
                    }
                    Activity = goal == Goal.Pallet ? "Breaking down a pallet" : goal == Goal.OpenBox ? "Opening a box" : "Flattening a box";
                    break;
                case Goal.FetchBox:
                case Goal.Cardboard:
                    SteerTo(((Component)goalObject).transform.position, 0.3f);
                    Activity = goal == Goal.FetchBox ? "Fetching a box" : "Picking up cardboard";
                    break;
                case Goal.FetchCart:
                    ShoppingCart cart = (ShoppingCart)goalObject;
                    float cd = Art.FlatDistance(p, cart.transform.position);
                    if (cd <= GameConfig.CartGrabReach * 0.8f && !LootInReach()) interact = true;
                    else SteerTo(cart.transform.position, GameConfig.CartGrabReach * 0.6f);
                    Activity = "Collecting a cart";
                    break;
                default:
                    Activity = "Idle";
                    break;
            }
        }

        bool LootInReach()
        {
            for (int i = 0; i < LootDrop.All.Count; i++)
                if (LootDrop.All[i] != null && Art.FlatDistance(LootDrop.All[i].transform.position, transform.position) < LootDrop.PickupReach) return true;
            return false;
        }

        bool Claimed(Object o)
        {
            StaffBrain b;
            return o != null && claims.TryGetValue(o, out b) && b != null && b != this && b.isActiveAndEnabled && b.crew != null && b.crew.IsAlive;
        }

        void Release()
        {
            if (claims.Count == 0) return;
            List<Object> mine = null;
            foreach (KeyValuePair<Object, StaffBrain> kv in claims) if (kv.Value == this || kv.Value == null || kv.Key == null) (mine ?? (mine = new List<Object>())).Add(kv.Key);
            if (mine != null) foreach (Object o in mine) claims.Remove(o);
        }

        // ---------------------------------------------------------------- steering

        /// <summary>Walks toward a point along the NavMesh (a fresh path every 0.4 s), as a camera-relative stick.</summary>
        void SteerTo(Vector3 target, float stopDist)
        {
            Vector3 p = transform.position;
            float remaining = Art.FlatDistance(p, target);
            if (remaining <= stopDist) return;
            float dt = Time.deltaTime;

            pathTimer -= dt;
            if (pathTimer <= 0f || (Flat(target - pathGoal, Vector3.zero)).sqrMagnitude > 1f)
            {
                pathTimer = 0.4f;
                pathGoal = target;
                cornerCount = 0;
                corner = 1;
                if (path == null) path = new NavMeshPath();
                NavMeshHit a, b;
                NavMeshQueryFilter regular = NavMover.Regular; // not the boss NavMesh
                if (NavMesh.SamplePosition(p, out a, 2f, regular) && NavMesh.SamplePosition(target, out b, 2f, regular)
                    && NavMesh.CalculatePath(a.position, b.position, regular, path) && path.status != NavMeshPathStatus.PathInvalid)
                    cornerCount = path.GetCornersNonAlloc(corners);
            }
            Vector3 next = target;
            if (cornerCount > 1)
            {
                while (corner < cornerCount - 1 && Art.FlatDistance(p, corners[corner]) < 0.5f) corner++;
                next = corners[Mathf.Min(corner, cornerCount - 1)];
                if (corner >= cornerCount - 1) next = target;
            }
            Vector3 dir = Flat(next - p, Vector3.zero);
            if (dir.sqrMagnitude < 1e-4f) return;
            dir.Normalize();

            // Unstick: no progress for a second and a half while trying to move, so sidestep briefly.
            if (unstickTime > 0f) { unstickTime -= dt; dir = (dir * 0.3f + unstickDir).normalized; }
            else if (Art.FlatDistance(p, lastPos) < 0.6f * dt) { stuckTime += dt; if (stuckTime > 1.5f) { stuckTime = 0f; unstickTime = 0.6f; unstickDir = Vector3.Cross(Vector3.up, dir) * (Random.value < 0.5f ? 1f : -1f); } }
            else stuckTime = 0f;
            lastPos = p;

            float speed = remaining < 1.2f ? Mathf.Clamp(remaining / 1.2f, 0.35f, 1f) : 1f;
            dir *= speed;
            move = new Vector2(Vector3.Dot(dir, CameraRig.FlatRight), Vector3.Dot(dir, CameraRig.FlatForward));
        }

        static Vector3 Flat(Vector3 v, Vector3 fallback)
        {
            v.y = 0f;
            return v.sqrMagnitude < 1e-6f ? fallback : v;
        }

        /// <summary>Tests: forget every claim (between scenes).</summary>
        public static void ResetStatics() { claims.Clear(); }
    }
}
