using System.Collections.Generic;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// Dresses an <see cref="EnemyRig"/> from an <see cref="EnemyAppearance"/> for one of the 8 screen directions.
    /// Enemies keep the crew rig (CharacterLook.Bones / Slots) so humans and zombies inherit every crew feature: front,
    /// side-profile and back-of-head views, near/far limb layering and far-limb shading, narrow profile bodies. Enemy-only
    /// anatomy goes on extra slots (teeth, head gear / horns, demon spikes, forearm overlays, beast eyes, mouths and
    /// tentacles). Sorting orders are the crew orders doubled, so enemy-only parts slot in between them.
    /// Giant worms add their own bone chain (6 ring segments, head, two jaws) plus a breaching tail hump and an earth
    /// mound on the ground; robots are humanoid frames on the crew skeleton with a glowing chest core slot.
    /// The boss size class (LEV-61) is in EnemyLook.Boss.cs.
    /// </summary>
    public static partial class EnemyLook
    {
        public struct ExtraSlot
        {
            public string slot, bone;
            public ExtraSlot(string slot, string bone) { this.slot = slot; this.bone = bone; }
        }

        public const int MaxBeastEyes = 8;
        public const int MaxBeastMouths = 4;

        /// <summary>The tentacle beast's 8 tentacles: 4 legs that carry the body, 4 arms out of its flanks.</summary>
        public static readonly string[] Tentacles = { "TLegA_L", "TLegB_L", "TLegB_R", "TLegA_R", "TArmA_L", "TArmB_L", "TArmB_R", "TArmA_R" };

        /// <summary>Rest angles (z degrees) of each tentacle's three segments; clips animate around these.</summary>
        public static readonly Dictionary<string, float[]> TentacleRest = new Dictionary<string, float[]>
        {
            { "TLegA_L", new[] { -34f, 16f, 18f } }, { "TLegB_L", new[] { -14f, 12f, 16f } },
            { "TLegB_R", new[] { 14f, -12f, -16f } }, { "TLegA_R", new[] { 34f, -16f, -18f } },
            { "TArmA_L", new[] { -62f, -22f, -24f } }, { "TArmB_L", new[] { -38f, -18f, -26f } },
            { "TArmB_R", new[] { 38f, 18f, 26f } }, { "TArmA_R", new[] { 62f, 22f, 24f } },
        };

        public static string Segment(string tentacle, int k) { return tentacle + "_" + k; }

        public static bool IsLegTentacle(string t) { return t.StartsWith("TLeg"); }

        /// <summary>The giant worm's ring segments, WormSeg_1 (base, on Hips) to WormSeg_6 (neck, carries WormHead).</summary>
        public const int WormSegments = 6;

        /// <summary>Rest angles (z degrees) of the worm's ring segments, base to neck: an S-curve rearing forward (+x is
        /// the way it faces). Clips animate around these; front / back views damp them (see EnemyController.ChainSwingFor).</summary>
        public static readonly float[] WormRest = { 8f, 6f, -4f, -12f, -14f, -12f };
        public const float WormHeadRest = -12f;
        /// <summary>Rest angle of the jaws (WormJawA opens with +z, WormJawB with -z).</summary>
        public const float WormJawRest = 4f;

        // Static names so per-frame code never builds strings (eval D8).
        static readonly string[] WormSegNames = { "WormSeg_1", "WormSeg_2", "WormSeg_3", "WormSeg_4", "WormSeg_5", "WormSeg_6" };
        static readonly string[] WormSegOverNames = { "WormSegOver_1", "WormSegOver_2", "WormSegOver_3", "WormSegOver_4", "WormSegOver_5", "WormSegOver_6" };

        /// <summary>The worm bones that bend its body: the ring segments, then the head. Shared, do not modify.</summary>
        public static readonly string[] WormChainNames = { "WormSeg_1", "WormSeg_2", "WormSeg_3", "WormSeg_4", "WormSeg_5", "WormSeg_6", "WormHead" };

        public static string WormSeg(int k) { return k >= 1 && k <= WormSegments ? WormSegNames[k - 1] : "WormSeg_" + k; }
        public static string WormSegOver(int k) { return k >= 1 && k <= WormSegments ? WormSegOverNames[k - 1] : "WormSegOver_" + k; }

        /// <summary>Ring art size of segment k: thick at the base, thinner toward the neck.</summary>
        public static string WormSegSize(int k) { return k <= 2 ? "a" : k <= 4 ? "b" : "c"; }
        /// <summary>Chitin spine sprite for ring k (lamprey). Rings 1 and 2 are both size a; ring 2 has its own seed so the
        /// two base rings do not repeat (LEV-58).</summary>
        public static string WormSpines(int k) { return k == 2 ? "worm_spines_a2" : "worm_spines_" + WormSegSize(k); }

        /// <summary>The worm bones that bend its body: the ring segments, then the head (no allocation).</summary>
        public static string[] WormChain() { return WormChainNames; }

        /// <summary>The worm bones that bend a worm's body for its size class (6 rings, or the Colossal Worm's 9).</summary>
        public static string[] WormChainFor(EnemyAppearance a) { return a != null && a.IsBoss ? BossWormChainNames : WormChainNames; }

        /// <summary>Ring segments of a worm for its size class.</summary>
        public static int WormSegmentsFor(EnemyAppearance a) { return a != null && a.IsBoss ? BossWormSegments : WormSegments; }

        public static string WormMawKey(WormMaw m)
        {
            switch (m)
            {
                case WormMaw.LampreyRings: return "lamprey";
                case WormMaw.Mandibles: return "mandible";
                default: return "petal";
            }
        }

        public static string RobotKey(RobotHead h)
        {
            switch (h)
            {
                case RobotHead.MonoEye: return "mono";
                case RobotHead.SkullFaceplate: return "skull";
                default: return "visor";
            }
        }

        /// <summary>Bone parents for the enemy rig of a type in its regular size (the boss-only types: as bosses).</summary>
        public static List<string[]> BonesFor(EnemyType type)
        {
            return BonesFor(type, EnemyAppearance.IsBossOnlyType(type) ? EnemySize.Boss : EnemySize.Regular);
        }

        public static List<string[]> BonesFor(EnemyAppearance a) { return BonesFor(a.type, a.size); }

        /// <summary>Bone parents for the enemy rig of a type and size class: the crew skeleton, plus 8 x 3 tentacle bones for
        /// the beast, or the giant worm's mound, tail, ring chain (6 rings, 9 for the Colossal Worm), head and two jaws;
        /// bosses add their effect bones (EnemyLook.Boss.cs).</summary>
        public static List<string[]> BonesFor(EnemyType type, EnemySize size)
        {
            List<string[]> b = new List<string[]>(CharacterLook.Bones);
            bool boss = size == EnemySize.Boss;
            int rings = boss ? BossWormSegments : WormSegments;
            if (type == EnemyType.TentacleBeast)
            {
                foreach (string t in Tentacles)
                {
                    b.Add(new[] { Segment(t, 1), IsLegTentacle(t) ? "Hips" : "Torso" });
                    b.Add(new[] { Segment(t, 2), Segment(t, 1) });
                    b.Add(new[] { Segment(t, 3), Segment(t, 2) });
                }
            }
            if (type == EnemyType.GiantWorm)
            {
                b.Add(new[] { "WormMound", "Visual" }); // on the ground, not bobbing with the body
                b.Add(new[] { "WormTail", "Visual" });
                for (int k = 1; k <= rings; k++) b.Add(new[] { WormSeg(k), k == 1 ? "Hips" : WormSeg(k - 1) });
                b.Add(new[] { "WormHead", WormSeg(rings) });
                b.Add(new[] { "WormJawA", "WormHead" });
                b.Add(new[] { "WormJawB", "WormHead" });
            }
            if (boss) AddBossBones(b, type);
            else b.Add(new[] { DeathFxBone, "Visual" }); // Juice2 A20: the ash / ember heap, on the ground (not bobbing)
            return b;
        }

        /// <summary>Slots every enemy rig has on top of the crew slots (regular size; the boss-only types as bosses).</summary>
        public static List<ExtraSlot> ExtraSlotsFor(EnemyType type)
        {
            return ExtraSlotsFor(type, EnemyAppearance.IsBossOnlyType(type) ? EnemySize.Boss : EnemySize.Regular);
        }

        public static List<ExtraSlot> ExtraSlotsFor(EnemyAppearance a) { return ExtraSlotsFor(a.type, a.size); }

        /// <summary>Slots every enemy rig of a type and size class has on top of the crew slots.</summary>
        public static List<ExtraSlot> ExtraSlotsFor(EnemyType type, EnemySize size)
        {
            int rings = size == EnemySize.Boss ? BossWormSegments : WormSegments;
            List<ExtraSlot> s = new List<ExtraSlot>
            {
                new ExtraSlot("Backlight", "Visual"), new ExtraSlot("Face", "Head"), new ExtraSlot("HeadGear", "Head"), new ExtraSlot("Spikes", "Torso"),
                new ExtraSlot("ForearmOver_L", "Forearm_L"), new ExtraSlot("ForearmOver_R", "Forearm_R"),
            };
            if (size != EnemySize.Boss && DeathFxSprite(type) != null) s.Add(new ExtraSlot(DeathFxBone, DeathFxBone));
            if (type == EnemyType.TentacleBeast)
            {
                for (int i = 1; i <= MaxBeastEyes; i++) s.Add(new ExtraSlot("BeastEye_" + i, "Torso"));
                for (int i = 1; i <= MaxBeastMouths; i++) s.Add(new ExtraSlot("BeastMouth_" + i, "Torso"));
                foreach (string t in Tentacles)
                    for (int k = 1; k <= 3; k++) s.Add(new ExtraSlot(Segment(t, k), Segment(t, k)));
            }
            if (type == EnemyType.GiantWorm)
            {
                s.Add(new ExtraSlot("WormMoundBack", "WormMound"));
                s.Add(new ExtraSlot("WormMound", "WormMound"));
                s.Add(new ExtraSlot("WormTail", "WormTail"));
                s.Add(new ExtraSlot("WormTailDirt", "WormTail"));
                for (int k = 1; k <= rings; k++)
                {
                    s.Add(new ExtraSlot(WormSeg(k), WormSeg(k)));
                    s.Add(new ExtraSlot(WormSegOver(k), WormSeg(k))); // chitin spines (fixed colours)
                }
                s.Add(new ExtraSlot("WormHead", "WormHead"));
                s.Add(new ExtraSlot("WormMaw", "WormHead"));        // throat + teeth (fixed colours)
                s.Add(new ExtraSlot("WormJawA", "WormJawA"));
                s.Add(new ExtraSlot("WormJawB", "WormJawB"));
            }
            if (type == EnemyType.Robot) s.Add(new ExtraSlot("Core", "Torso"));
            if (size == EnemySize.Boss) AddBossSlots(s, type);
            return s;
        }

        // ---------------------------------------------------------------- sprite names

        public static string ShoeSprite(EnemyShoes s)
        {
            switch (s)
            {
                case EnemyShoes.Sneakers: return "shoe_sneakers";
                case EnemyShoes.Boots: return "shoe_boots";
                case EnemyShoes.Loafers: return "shoe_loafers";
                case EnemyShoes.RaiderBoots: return "shoe_raiderboots";
                case EnemyShoes.DressShoes: return "shoe_dress";
                default: return null;
            }
        }

        /// <summary>Garment key of a clothing top in the generated art ("tshirt", "hoodie"...), null when bare.</summary>
        public static string TopKey(EnemyTop t)
        {
            switch (t)
            {
                case EnemyTop.TShirt: return "tshirt";
                case EnemyTop.LongSleeve: return "longsleeve";
                case EnemyTop.Hoodie: return "hoodie";
                case EnemyTop.RaiderArmor: return "raider";
                case EnemyTop.AgentSuit: return "suit";
                default: return null;
            }
        }

        public static string BottomKey(EnemyBottom b)
        {
            switch (b)
            {
                case EnemyBottom.Khakis: return "khakis";
                case EnemyBottom.Jeans: return "jeans";
                case EnemyBottom.RaiderPants: return "raider";
                case EnemyBottom.SuitPants: return "suit";
                default: return null;
            }
        }

        public static bool LongSleeves(EnemyTop t) { return t == EnemyTop.LongSleeve || t == EnemyTop.Hoodie || t == EnemyTop.AgentSuit; }

        public static string HairSprite(EnemyHairStyle h)
        {
            if ((int)h <= (int)EnemyHairStyle.RecedingHairline) return CharacterPartLibrary.HairFrontSprite((HairStyle)(int)h);
            if (h == EnemyHairStyle.BaldingSpiky) return "hair_baldingspiky";
            if (h == EnemyHairStyle.Caterpillar) return "hair_caterpillar";
            return null;
        }

        public static string HairBackSprite(EnemyHairStyle h)
        {
            return (int)h <= (int)EnemyHairStyle.RecedingHairline ? CharacterPartLibrary.HairBackSprite((HairStyle)(int)h) : null;
        }

        public static string HeadSprite(EnemyAppearance a)
        {
            switch (a.type)
            {
                case EnemyType.Zombie: return "head_zombie";
                case EnemyType.Alien: return "head_alien_" + a.alienHead.ToString().ToLowerInvariant();
                case EnemyType.Demon: return "head_demon";
                case EnemyType.TentacleBeast: return null;
                case EnemyType.GiantWorm: return "worm_head_" + WormMawKey(a.wormMaw);
                case EnemyType.Robot: return "robot_head_" + RobotKey(a.robotHead);
                default: return "head";
            }
        }

        public static string EyeSprite(EnemyAppearance a)
        {
            switch (a.type)
            {
                case EnemyType.Zombie: return "eye_zombie";
                case EnemyType.Alien: return "eye_alien";
                case EnemyType.Demon: return "eye_demon";
                case EnemyType.TentacleBeast: return "beast_eye";
                case EnemyType.GiantWorm: return null; // eyeless
                case EnemyType.Robot: return "robot_eye_" + RobotKey(a.robotHead);
                default: return "iris";
            }
        }

        static string EyeKey(EnemyType t) { return t == EnemyType.Alien ? "alien" : t == EnemyType.Demon ? "demon" : "human"; }

        public static string HornSprite(DemonHorns h) { return h == DemonHorns.None ? null : "horns_" + h.ToString().ToLowerInvariant(); }

        public static string LayoutName(EnemyAppearance a)
        {
            if (a.IsBoss) return BossPrefix(a.type);
            switch (a.type)
            {
                case EnemyType.Alien: return "alien";
                case EnemyType.Demon: return "demon";
                case EnemyType.TentacleBeast: return "beast";
                case EnemyType.GiantWorm: return "worm";
                case EnemyType.Robot: return a.robotFrame == RobotFrame.Heavy ? "robot_heavy" : a.robotFrame == RobotFrame.Lean ? "robot_lean" : "robot";
                default: return a.body == BodyType.Female ? "female" : "male";
            }
        }

        /// <summary>The view variant of a part: "&lt;name&gt;_side" / "&lt;name&gt;_back", falling back to the front art.
        /// Back-of-head hair for crew styles also falls back the way CharacterLook does.</summary>
        static Sprite ViewSprite(EnemyPartLibrary lib, string front, HeadView v)
        {
            if (string.IsNullOrEmpty(front)) return null;
            if (v == HeadView.Front) return lib.Get(front);
            Sprite s = lib.Get(front + (v == HeadView.Side ? "_side" : "_back"));
            return s != null ? s : lib.Get(front);
        }

        static Sprite Exact(EnemyPartLibrary lib, string front, HeadView v)
        {
            if (string.IsNullOrEmpty(front)) return null;
            return lib.Get(v == HeadView.Front ? front : front + (v == HeadView.Side ? "_side" : "_back"));
        }

        // ---------------------------------------------------------------- layering

        static string SideOf(string slot)
        {
            if (slot == "Weapon" || slot == "Item") return "_R";
            if (slot.StartsWith("Eye") || slot.StartsWith("Beast")) return null;
            if (slot.StartsWith("T") && (slot.Contains("_L_") || slot.Contains("_R_"))) return slot.Contains("_L_") ? "_L" : "_R";
            if (slot.EndsWith("_L")) return "_L";
            if (slot.EndsWith("_R")) return "_R";
            return null;
        }

        static bool IsLeg(string slot) { return slot.StartsWith("Thigh") || slot.StartsWith("Shin") || slot.StartsWith("Foot") || slot.StartsWith("TLeg"); }

        /// <summary>Sorting order of a slot inside the enemy's SortingGroup (crew orders x2; extras in between), with the
        /// boss size class's own layers.</summary>
        public static int OrderFor(string slot, CharacterDirection d, EnemyAppearance a)
        {
            if (a != null && a.IsBoss)
            {
                if (slot.StartsWith("Worm")) return BossWormOrder(slot, d);
                int boss = BossOrder(slot, d, a);
                if (boss != int.MinValue) return boss;
            }
            return OrderFor(slot, d);
        }

        /// <summary>Sorting order of a slot inside the enemy's SortingGroup (crew orders x2; extras in between).</summary>
        public static int OrderFor(string slot, CharacterDirection d)
        {
            switch (slot)
            {
                case "Backlight": return -2;               // the inked ground mark behind everything (Juice2 A13)
                case DeathFxBone: return 60;               // the ash / ember heap over the collapsed body (Juice2 A20)
                case "Spikes": return 31;                  // over armor
                case "Face": return 37;                    // teeth over facial hair, under the hair line
                case "HeadGear": return 39;                // glasses, goggles, horns over hair
            }
            if (slot.StartsWith("Worm")) return WormOrder(slot, d);
            if (slot == "Core") return 29;                 // robot chest glow: over the torso plates, under armor
            if (slot.StartsWith("BeastEye")) return 33;
            if (slot.StartsWith("BeastMouth")) return 35;
            if (slot.StartsWith("ForearmOver")) return CharacterLook.OrderFor("Forearm" + slot.Substring(11), d) * 2 + 1;
            if (slot.StartsWith("TLeg") || slot.StartsWith("TArm"))
            {
                // Facing / backing the camera the beast is symmetric: every arm grows out from behind the body and
                // every leg hangs in front of its base (eval D2). Diagonals and profiles layer near over far.
                if (!CharacterLook.HasFarLeg(d)) return slot.StartsWith("TLeg") ? 43 : 3;
                bool near = SideOf(slot) == CharacterLook.NearSide(d);
                if (slot.StartsWith("TLeg")) return near ? 43 : 5;
                return near ? 45 : 3;
            }
            return CharacterLook.OrderFor(slot, d) * 2;
        }

        /// <summary>Giant worm layering: the trailing hump behind the worm (in front of it when it moves away from the
        /// camera), the hole, rings stacked base to neck (each ring's spines just over it), head, maw, jaws (behind the
        /// head seen from the back), and the broken-earth lip in front of the base.</summary>
        static int WormOrder(string slot, CharacterDirection d)
        {
            bool back = CharacterLook.ViewOf(d) == HeadView.Back;
            switch (slot)
            {
                case "WormTail": return back ? 56 : 0;
                case "WormTailDirt": return back ? 57 : 1;
                case "WormMoundBack": return 2;
                case "WormHead": return 40;
                case "WormMaw": return 42;
                case "WormJawA":
                case "WormJawB": return back ? 38 : 44;
                case "WormMound": return 50;
            }
            int k;
            if (slot.StartsWith("WormSegOver_") && int.TryParse(slot.Substring(12), out k)) return 11 + 4 * k;
            if (slot.StartsWith("WormSeg_") && int.TryParse(slot.Substring(8), out k)) return 10 + 4 * k;
            return 10;
        }

        // ---------------------------------------------------------------- body layout

        struct BodyDims
        {
            public List<CharacterPartLibrary.BoneOffset> bones;
            public float limbScale, limbWidth, headScale;
            public string torso;
        }

        static BodyDims Dims(EnemyAppearance a, EnemyPartLibrary lib)
        {
            BodyDims d = new BodyDims { bones = new List<CharacterPartLibrary.BoneOffset>(), limbScale = 1f, limbWidth = 1f, headScale = CharacterLook.HeadScale };
            if (a.UsesCrewHead)
            {
                CharacterPartLibrary.BodyLayout l = lib.crewParts != null ? lib.crewParts.Layout(a.body) : null;
                if (l != null) { d.bones = l.bones; d.limbScale = l.limbScale; }
                return d;
            }
            EnemyPartLibrary.Layout e = lib.GetLayout(LayoutName(a));
            if (e != null) { d.bones = e.bones; d.limbScale = e.limbScale; d.limbWidth = e.limbWidth; d.headScale = e.headScale; d.torso = e.torsoSprite; }
            return d;
        }

        static bool TryGet(List<CharacterPartLibrary.BoneOffset> bones, string name, out Vector2 o)
        {
            for (int i = 0; i < bones.Count; i++) if (bones[i].name == name) { o = bones[i].offset; return true; }
            o = Vector2.zero;
            return false;
        }

        /// <summary>Positions the bones for the enemy's body (crew male / female, alien, demon, beast) and scales limbs.</summary>
        public static void ApplyBody(EnemyRig rig, EnemyAppearance a, EnemyPartLibrary lib)
        {
            BodyDims d = Dims(a, lib);
            foreach (CharacterPartLibrary.BoneOffset b in d.bones)
            {
                Transform t = rig.Bone(b.name);
                if (t != null) t.localPosition = new Vector3(b.offset.x, b.offset.y, 0f);
            }
            foreach (string[] b in BonesFor(a.type))
            {
                Transform t = rig.Bone(b[0]);
                if (t != null) t.localScale = Vector3.one;
            }
            foreach (string limb in CharacterLook.LimbBones)
            {
                Transform p = rig.PartTransform(limb);
                if (p != null) p.localScale = new Vector3(d.limbWidth, d.limbScale, 1f);
            }
            foreach (string over in new[] { "Sleeve_L", "Sleeve_R", "ForearmOver_L", "ForearmOver_R" })
            {
                Transform p = rig.PartTransform(over);
                float w = Mathf.Max(1f, d.limbWidth * 0.9f); // pauldrons and spikes do not shrink on thin aliens
                if (p != null) p.localScale = new Vector3(w, over.StartsWith("Forearm") ? d.limbScale : 1f, 1f);
            }
            Transform head = rig.Bone("Head");
            if (head != null) head.localScale = Vector3.one * d.headScale;
            // The death heap rests at scale 0 (the Animator's default value); only the Death clip grows it (Juice2 A20).
            Transform deathFx = rig.Bone(DeathFxBone);
            if (deathFx != null) deathFx.localScale = Vector3.zero;
            Transform bob = rig.Bone("Bob");
            if (bob != null) bob.localScale = Vector3.one * Mathf.Clamp(a.bodyScale, 0.8f, 1.2f); // variant height (S-A3)
            // Boss hands are drawn at their full size; the crew's enlarged hands are a gameplay-zoom aid for small bodies.
            float hand = a.IsBoss ? 1f : a.type == EnemyType.Alien ? 1.05f : a.type == EnemyType.Robot ? 1.1f : CharacterLook.HandScale;
            foreach (string h in new[] { "Hand_L", "Hand_R" })
            {
                Transform p = rig.PartTransform(h);
                if (p != null) p.localScale = Vector3.one * hand;
            }
            if (a.type == EnemyType.TentacleBeast)
            {
                Dictionary<string, float[]> rests = TentacleRestFor(a);
                foreach (string t in Tentacles)
                {
                    float[] rest = rests[t];
                    for (int k = 1; k <= 3; k++)
                    {
                        Transform b = rig.Bone(Segment(t, k));
                        if (b == null) continue;
                        // segment lengths 58 / 52 art units; the colossal beast's come from its layout
                        if (k > 1 && !a.IsBoss) b.localPosition = new Vector3(0f, k == 2 ? -0.29f : -0.26f, 0f);
                        b.localRotation = Quaternion.Euler(0f, 0f, rest[k - 1]);
                    }
                }
            }
            if (a.type == EnemyType.GiantWorm)
            {
                // Segment and head offsets come from the "worm" / "boss_worm" layout; the rest pose rears in an S-curve.
                int rings = WormSegmentsFor(a);
                float[] rests = a.IsBoss ? BossWormRest : WormRest;
                for (int k = 1; k <= rings; k++)
                {
                    Transform b = rig.Bone(WormSeg(k));
                    if (b != null) b.localRotation = Quaternion.Euler(0f, 0f, rests[k - 1]);
                }
                Transform h = rig.Bone("WormHead");
                if (h != null) h.localRotation = Quaternion.Euler(0f, 0f, a.IsBoss ? BossWormHeadRest : WormHeadRest);
                Transform ja = rig.Bone("WormJawA"), jb = rig.Bone("WormJawB");
                if (ja != null) ja.localRotation = Quaternion.Euler(0f, 0f, WormJawRest);
                if (jb != null) jb.localRotation = Quaternion.Euler(0f, 0f, -WormJawRest);
            }
            if (a.IsBoss) ApplyBossBody(rig, a);
        }

        // ---------------------------------------------------------------- dressing

        /// <summary>Sets every part's sprite and colour for direction d, layers and shades the limbs, and narrows the
        /// body in profile. Mirroring for screen-left directions is CharacterRig.Facing's job.</summary>
        public static void Dress(EnemyRig rig, EnemyAppearance a, EnemyPartLibrary lib, CharacterDirection d)
        {
            if (rig == null || a == null || lib == null) return;
            HeadView v = CharacterLook.ViewOf(d);
            Color skin = WarmSkin(lib.SkinColorOf(a.skin), a.skin), eye = WarmEye(lib.EyeColorOf(a.eyes), a), hair = lib.HairColorOf(a.hairColor);
            Color white = Color.white;
            Dictionary<string, KeyValuePair<Sprite, Color>> set = new Dictionary<string, KeyValuePair<Sprite, Color>>();
            System.Action<string, Sprite, Color> S = (slot, sp, c) => set[slot] = new KeyValuePair<Sprite, Color>(sp, c);
            BodyDims dims = Dims(a, lib);
            string g = a.body == BodyType.Female ? "f" : "m";
            string back = v == HeadView.Back ? "_back" : "";
            string torn = a.torn ? "_torn" : "";

            if (a.type == EnemyType.TentacleBeast && a.IsBoss) DressBossBeast(rig, a, lib, v, skin, eye, S);
            else if (a.type == EnemyType.GiantWorm && a.IsBoss) DressBossWorm(rig, a, lib, v, skin, S);
            else if (EnemyAppearance.IsBossOnlyType(a.type)) DressBossBody(rig, a, lib, d, skin, eye, S);
            else if (a.type == EnemyType.TentacleBeast)
            {
                S("Torso", ViewSprite(lib, "beast_body", v), skin);
                S("HairFront", ViewSprite(lib, HairSprite(a.hairStyle), v), hair);
                foreach (string t in Tentacles)
                    for (int k = 1; k <= 3; k++) S(Segment(t, k), lib.Get(k == 1 ? "tentacle_a" : k == 2 ? "tentacle_b" : "tentacle_c"), skin);
                for (int i = 0; i < MaxBeastEyes; i++) PlaceBeastFeature(rig, "BeastEye_" + (i + 1), i < a.eyeCount && i < lib.beastEyes.Count ? lib.beastEyes[i] : (Vector2?)null, v, lib.Get("beast_eye"), eye, S);
                for (int i = 0; i < MaxBeastMouths; i++) PlaceBeastFeature(rig, "BeastMouth_" + (i + 1), i < a.mouthCount && i < lib.beastMouths.Count ? lib.beastMouths[i] : (Vector2?)null, v, lib.Get("beast_mouth"), white, S);
            }
            else if (a.type == EnemyType.GiantWorm) DressWorm(rig, a, lib, v, skin, S);
            else if (a.type == EnemyType.Robot) DressRobot(rig, a, lib, d, back, skin, eye, dims, S);
            else
            {
                // ---- skin: neck, arms, hands
                S("Neck", lib.Get(a.type == EnemyType.Alien ? "neck_alien" : a.type == EnemyType.Demon ? "neck_demon" : "neck"), skin);
                string hand = a.type == EnemyType.Alien ? "hand_alien" : a.type == EnemyType.Demon ? "hand_talon" : "hand";
                foreach (string s in new[] { "_L", "_R" })
                {
                    S("UpperArm" + s, lib.Get("upperarm"), skin);
                    S("Forearm" + s, lib.Get("forearm"), skin);
                    S("Hand" + s, lib.Get(hand), skin);
                }

                // ---- torso, sleeves, armor
                string topKey = TopKey(a.top);
                if (topKey != null)
                {
                    string tear = topKey == "raider" || topKey == "suit" ? "" : torn;
                    S("Torso", lib.Get("torso_" + topKey + "_" + g + tear + back), white);
                    if (a.top == EnemyTop.TShirt) foreach (string s in new[] { "_L", "_R" }) S("Sleeve" + s, lib.Get("sleeve_tshirt" + tear), white);
                    else if (LongSleeves(a.top))
                    {
                        foreach (string s in new[] { "_L", "_R" })
                        {
                            S("UpperArm" + s, null, white); // covered by the sleeve
                            S("Sleeve" + s, lib.Get("sleeve_" + topKey + tear), white);
                            S("Forearm" + s, lib.Get("forearmsleeve_" + topKey + tear), white);
                        }
                    }
                    else if (a.top == EnemyTop.RaiderArmor)
                    {
                        foreach (string s in new[] { "_L", "_R" })
                        {
                            S("Sleeve" + s, lib.Get("sleeve_raider"), white);
                            S("ForearmOver" + s, lib.Get("bracer_raider"), white);
                        }
                    }
                }
                else
                {
                    Sprite bare = lib.Get(dims.torso + back);
                    S("Torso", bare != null ? bare : lib.Get(dims.torso), skin);
                }
                if (a.top == EnemyTop.ObsidianArmor)
                {
                    S("Armor", lib.Get("armor_obsidian" + back), white);
                    foreach (string s in new[] { "_L", "_R" }) S("Sleeve" + s, lib.Get("sleeve_obsidian"), white);
                }
                else if (a.top == EnemyTop.SpikedChainBandolier) S("Armor", lib.Get("armor_bandolier" + back), white);

                // ---- hips, legs, feet
                string bottomKey = BottomKey(a.bottom);
                if (bottomKey != null)
                {
                    string tear = bottomKey == "khakis" || bottomKey == "jeans" ? torn : "";
                    S("Hips", lib.Get("hips_" + bottomKey + tear), white);
                    foreach (string s in new[] { "_L", "_R" })
                    {
                        S("Thigh" + s, lib.Get("thigh_" + bottomKey + tear), white);
                        S("Shin" + s, lib.Get("shin_" + bottomKey + tear), white);
                    }
                }
                else
                {
                    if (a.top == EnemyTop.ObsidianArmor) S("Hips", lib.Get("hips_obsidian"), white);
                    else S("Hips", lib.Get(a.type == EnemyType.Alien ? "hips_alien" : "hips_bare"), skin);
                    foreach (string s in new[] { "_L", "_R" })
                    {
                        S("Thigh" + s, lib.Get("thigh_bare"), skin);
                        S("Shin" + s, lib.Get("shin_bare"), skin);
                    }
                }
                string shoe = ShoeSprite(a.shoes);
                foreach (string s in new[] { "_L", "_R" })
                {
                    if (shoe != null) S("Foot" + s, lib.Get(shoe), white);
                    else S("Foot" + s, lib.Get(a.type == EnemyType.Alien ? "foot_alien" : a.type == EnemyType.Demon ? "foot_talon" : "shoe"), skin);
                }

                // ---- head: face / profile / back of head
                string head = HeadSprite(a);
                Sprite headSprite = a.type == EnemyType.Zombie && v == HeadView.Back ? lib.Get("head_back") : ViewSprite(lib, head, v);
                S("Head", headSprite, skin);
                string eyeSprite = EyeSprite(a);
                Sprite eyeSide = lib.Get(eyeSprite + "_side");
                S("Eye_L", v == HeadView.Front ? lib.Get(eyeSprite) : null, eye);
                S("Eye_R", v == HeadView.Back ? null : v == HeadView.Side && eyeSide != null ? eyeSide : lib.Get(eyeSprite), eye);
                string key = EyeKey(a.type);
                Transform el = rig.PartTransform("Eye_L"), er = rig.PartTransform("Eye_R");
                if (el != null) el.localPosition = lib.Eye(key + ".L");
                if (er != null)
                {
                    er.localPosition = lib.Eye(key + (v == HeadView.Side ? ".Side" : ".R"));
                    // The alien's tilted almond is drawn as a left eye; the right eye mirrors it.
                    er.localScale = new Vector3(a.type == EnemyType.Alien && v == HeadView.Front ? -1f : 1f, 1f, 1f);
                }

                if (a.UsesCrewHead || a.type == EnemyType.Demon)
                {
                    string front = HairSprite(a.hairStyle);
                    S("HairFront", ViewSprite(lib, front, v), hair);
                    S("HairBack", v == HeadView.Back ? null : ViewSprite(lib, HairBackSprite(a.hairStyle), v), hair);
                }
                if (a.UsesCrewHead && v != HeadView.Back) S("FacialHair", ViewSprite(lib, CharacterPartLibrary.FacialSprite(a.facialHair), v), hair);
                if (v != HeadView.Back)
                {
                    if (a.type == EnemyType.Zombie) S("Face", Exact(lib, "teeth_zombie", v == HeadView.Side ? HeadView.Side : HeadView.Front), white);
                    if (a.type == EnemyType.Demon) S("Face", Exact(lib, "teeth_demon", v == HeadView.Side ? HeadView.Side : HeadView.Front), white);
                }
                if (a.headGear == EnemyHeadGear.Sunglasses && v != HeadView.Back) S("HeadGear", ViewSprite(lib, "glasses_agent", v), white);
                if (a.headGear == EnemyHeadGear.RaiderGoggles) S("HeadGear", ViewSprite(lib, "goggles_raider", v), white);
                if (a.type == EnemyType.Demon)
                {
                    S("HeadGear", ViewSprite(lib, HornSprite(a.horns), v), white);
                    S("Spikes", lib.Has("spikes_torso" + back) ? lib.Get("spikes_torso" + back) : lib.Get("spikes_torso"), white);
                    S("ForearmOver_L", lib.Get("spikes_arm"), white); // asymmetric: one arm only
                }
                if (a.weapon == EnemyWeapon.SpikedPipe) S("Weapon", lib.Get("weapon_spikedpipe"), white);
                if (a.weapon == EnemyWeapon.Baton) S("Weapon", lib.Get("weapon_baton"), white);
            }

            // ---- the ground mark (Juice2 A13: replaces the airbrushed halo): an inked ground shadow at the feet with a hue
            // rim in the type's colour, sized to the footprint. EnemyController hides it on death (a living threat).
            S("Backlight", lib.Get("backlight"), Aura(a.type));
            Transform aura = rig.PartTransform("Backlight");
            if (aura != null && a.IsBoss) PlaceBossAura(aura, a.type);
            else if (aura != null)
            {
                float markWidth = GroundMarkWidth(a);
                aura.localScale = new Vector3(markWidth, markWidth, 1f);
                aura.localPosition = Vector3.zero;
            }

            // ---- the family death heap (Juice2 A20): drawn at every rest; the Death clip scales its bone up from 0.
            if (!a.IsBoss && DeathFxSprite(a.type) != null) S(DeathFxBone, lib.Get(DeathFxSprite(a.type)), white);

            // ---- apply: every slot not set is hidden; far limbs shaded; layered for the direction.
            string nearSide = CharacterLook.NearSide(d);
            bool farLegs = CharacterLook.HasFarLeg(d);
            foreach (CharacterRig.NamedPart p in rig.parts)
            {
                if (p.renderer == null) continue;
                KeyValuePair<Sprite, Color> sc;
                bool has = set.TryGetValue(p.slot, out sc);
                Color c = has ? sc.Value : Color.white;
                string side = SideOf(p.slot);
                bool symmetricTentacle = p.slot.StartsWith("T") && side != null && !farLegs; // D2: no lopsided shading
                if (side != null && side != nearSide && p.slot != "Weapon" && p.slot != "Item" && (!IsLeg(p.slot) || farLegs) && !symmetricTentacle)
                {
                    c *= CharacterLook.BackShade;
                    c.a = 1f;
                }
                rig.SetPart(p.slot, has ? sc.Key : null, c);
                p.renderer.sortingOrder = OrderFor(p.slot, d, a);
            }
            Transform w = rig.PartTransform("Weapon");
            if (w != null) w.localRotation = Quaternion.Euler(0f, 0f, -30f);

            // ---- body width: a profile is narrow, a 3/4 diagonal slightly narrower (as CharacterLook). Boss torsos and
            // armour have their own profile art, so only their front-on hips are narrowed in profile.
            if (a.IsHumanoid)
            {
                float bodyX = v == HeadView.Side ? 0.62f : farLegs ? 0.9f : 1f;
                float artX = a.IsBoss && v == HeadView.Side ? 1f : bodyX;
                float shoulderX = v == HeadView.Side ? 0.2f : farLegs ? 0.85f : 1f;
                float hipX = v == HeadView.Side ? 0.35f : farLegs ? 0.9f : 1f;
                foreach (string part in new[] { "Torso", "Armor", "Hips", "Spikes" })
                {
                    Transform t = rig.PartTransform(part);
                    if (t != null) t.localScale = new Vector3(part == "Hips" ? Mathf.Max(bodyX, 0.7f) : artX, 1f, 1f);
                }
                foreach (string bone in new[] { "UpperArm_L", "UpperArm_R", "Thigh_L", "Thigh_R" })
                {
                    Transform b = rig.Bone(bone);
                    Vector2 o;
                    if (b == null || !TryGet(dims.bones, bone, out o)) continue;
                    float k = bone.StartsWith("Upper") ? shoulderX : hipX;
                    b.localPosition = new Vector3(o.x * k, o.y, b.localPosition.z);
                }
            }
            else if (a.type == EnemyType.TentacleBeast)
            {
                Transform t = rig.PartTransform("Torso");
                if (t != null) t.localScale = new Vector3(v == HeadView.Side ? 0.85f : 1f, 1f, 1f);
            }
        }

        /// <summary>Giant worm: tinted flesh rings, head and petal jaws; fixed-colour maw, spines, pincers and earth.
        /// Front: the maw faces the camera and the jaws flank it (left / right, mirrored). Side: the maw opens forward and
        /// the jaws are its upper / lower lips. Back: the back of the head, the jaws peeking out behind it. The trailing
        /// hump breaches the ground behind the worm (toward the camera when it moves away).</summary>
        static void DressWorm(EnemyRig rig, EnemyAppearance a, EnemyPartLibrary lib, HeadView v, Color flesh, System.Action<string, Sprite, Color> S)
        {
            Color white = Color.white;
            for (int k = 1; k <= WormSegments; k++)
            {
                string size = WormSegSize(k);
                S(WormSeg(k), lib.Get("worm_seg_" + size), flesh);
                S(WormSegOver(k), a.spines ? lib.Get(WormSpines(k)) : null, white);
            }
            string maw = WormMawKey(a.wormMaw);
            S("WormHead", ViewSprite(lib, "worm_head_" + maw, v), flesh);
            S("WormMaw", v == HeadView.Back ? null : Exact(lib, "worm_maw_" + maw, v), white);

            // Jaws: petals are flesh, mandible pincers chitin (fixed); the lamprey has none.
            Sprite jaw = v == HeadView.Side ? lib.Get("worm_jaw_" + maw + "_side") : lib.Get("worm_jaw_" + maw);
            Color jawColor = a.wormMaw == WormMaw.Mandibles ? white : flesh;
            S("WormJawA", jaw, jawColor);
            S("WormJawB", jaw, jawColor);
            Transform ja = rig.Bone("WormJawA"), jb = rig.Bone("WormJawB");
            Transform pa = rig.PartTransform("WormJawA"), pb = rig.PartTransform("WormJawB");
            if (v == HeadView.Side)
            {
                if (ja != null) ja.localPosition = lib.Eye("worm.JawSideUpper");
                if (jb != null) jb.localPosition = lib.Eye("worm.JawSideLower");
                if (pb != null) pb.localScale = new Vector3(1f, -1f, 1f); // the lower lip mirrors the upper
            }
            else
            {
                Vector2 h = lib.Eye("worm.JawFront");
                if (ja != null) ja.localPosition = h;
                if (jb != null) jb.localPosition = new Vector3(-h.x, h.y, 0f);
                if (pb != null) pb.localScale = new Vector3(-1f, 1f, 1f); // the right jaw mirrors the left
            }
            if (pa != null) pa.localScale = Vector3.one;

            S("WormTail", lib.Get("worm_tail"), flesh);
            S("WormTailDirt", lib.Get("worm_tail_dirt"), white);
            Vector3 tail = v == HeadView.Side ? new Vector3(-0.42f, 0.03f, 0f) : v == HeadView.Back ? new Vector3(-0.2f, -0.06f, 0f) : new Vector3(-0.28f, 0.06f, 0f);
            foreach (string t in new[] { "WormTail", "WormTailDirt" })
            {
                Transform p = rig.PartTransform(t);
                if (p != null) p.localPosition = tail;
            }
            S("WormMoundBack", lib.Get("worm_mound_back"), white);
            S("WormMound", lib.Get("worm_mound"), white);
        }

        /// <summary>Synthetic robot: plating (tinted steel / gunmetal / chrome) on every part, its frame's torso, claw
        /// hands, pauldrons on the heavy frame, the arm blade, the dark plating band, and glowing eyes and chest core tinted by the eye colour.
        /// Visor and mono-eye heads have one eye (a band / a slit); the skull faceplate has two.</summary>
        static void DressRobot(EnemyRig rig, EnemyAppearance a, EnemyPartLibrary lib, CharacterDirection d, string back, Color plate, Color glow, BodyDims dims, System.Action<string, Sprite, Color> S)
        {
            HeadView v = CharacterLook.ViewOf(d);
            S("Neck", lib.Get("robot_neck"), plate);
            foreach (string s in new[] { "_L", "_R" })
            {
                S("UpperArm" + s, lib.Get("robot_upperarm"), plate);
                S("Forearm" + s, lib.Get("robot_forearm"), plate);
                S("Hand" + s, lib.Get("robot_hand"), plate);
                S("Thigh" + s, lib.Get("robot_thigh"), plate);
                S("Shin" + s, lib.Get("robot_shin"), plate);
                S("Foot" + s, lib.Get("robot_foot"), plate);
                if (a.robotFrame == RobotFrame.Heavy) S("Sleeve" + s, lib.Get("robot_pauldron"), plate);
            }
            Sprite torso = lib.Get(dims.torso + back);
            S("Torso", torso != null ? torso : lib.Get(dims.torso), plate);
            S("Hips", lib.Get("robot_hips"), plate);
            S("Core", v == HeadView.Front ? lib.Get("robot_core") : null, glow);
            if (a.weapon == EnemyWeapon.ArmBlade) S(BladeSlot(d), lib.Get("robot_armblade"), Color.white);
            if (a.plateBand) S("Armor", lib.Has(BandSprite + back) ? lib.Get(BandSprite + back) : lib.Get(BandSprite), RobotBand(plate));

            string key = RobotKey(a.robotHead);
            S("Head", ViewSprite(lib, "robot_head_" + key, v), plate);
            Sprite eyeFront = lib.Get("robot_eye_" + key), eyeSide = lib.Get("robot_eye_" + key + "_side");
            if (eyeSide == null) eyeSide = eyeFront;
            bool pair = a.robotHead == RobotHead.SkullFaceplate;
            S("Eye_L", v == HeadView.Front ? eyeFront : null, glow);
            S("Eye_R", v == HeadView.Side ? eyeSide : v == HeadView.Front && pair ? eyeFront : null, glow);
            Transform el = rig.PartTransform("Eye_L"), er = rig.PartTransform("Eye_R");
            if (el != null) el.localPosition = lib.Eye("robot_" + key + ".L");
            if (er != null)
            {
                er.localPosition = lib.Eye("robot_" + key + (v == HeadView.Side ? ".Side" : ".R"));
                er.localScale = Vector3.one;
            }
        }

        /// <summary>The robot plating band art (drawn for the lean frame, the only one that wears it), shown in the free
        /// Armor slot so it scales with the torso in profile.</summary>
        public const string BandSprite = "robot_band_lean";

        /// <summary>How much darker a robot's plating band is than the rest of its plating (tint multiplier).</summary>
        public const float RobotBandShade = 0.42f;

        /// <summary>The tint of a robot's plating band: its plating colour darkened by <see cref="RobotBandShade"/> (eval D5:
        /// a dark waist band breaks up the Stalker's pale chrome body so it no longer reads as an alien Grey).</summary>
        public static Color RobotBand(Color plate)
        {
            Color c = plate * RobotBandShade;
            c.a = 1f;
            return c;
        }

        /// <summary>The forearm that carries the robot arm blade for direction d: the right forearm facing or backing the
        /// camera, the near forearm on diagonals and in profile, where the far arm is drawn behind the torso and would
        /// hide the blade (eval D6).</summary>
        public static string BladeSlot(CharacterDirection d)
        {
            return "ForearmOver" + ThrustSide(d);
        }

        /// <summary>The rig side ("_L" or "_R") whose arm makes the robot attack thrust for direction d: the arm that
        /// carries the blade (<see cref="BladeSlot"/>), so the Stalker's stab always shows its blade; bladeless robots
        /// thrust with the same arm, the near one on diagonals and in profile (LEV-54).</summary>
        public static string ThrustSide(CharacterDirection d)
        {
            return CharacterLook.HasFarLeg(d) ? CharacterLook.NearSide(d) : "_R";
        }

        /// <summary>The bone pairs (right, left) the robot Attack clip drives asymmetrically: the thrusting arm and the
        /// braced legs. <see cref="EnemyRig.MirrorThrust"/> swaps them when the thrust side is "_L".</summary>
        public static readonly string[] RobotThrustPairs = { "UpperArm_R", "UpperArm_L", "Forearm_R", "Forearm_L", "Thigh_R", "Thigh_L" };

        /// <summary>The robot rest angle of each <see cref="RobotThrustPairs"/> bone (the first and last key of
        /// Robot_Attack and the Robot_Idle pose; asserted by tests). The mirror swaps each pair's offsets from rest, so the
        /// mirrored thrust starts and ends in the same rest pose as the authored one.</summary>
        public static readonly float[] RobotThrustRest = { 4f, -4f, 16f, 16f, 3f, -3f };

        /// <summary>Hue of the ground mark's rim per type (Juice2 A13: was the halo tint at 0.12-0.26 alpha; now opaque,
        /// and the tint multiplies the mark's ink, which stays ink). Warm and ember for the living and the damned, bile
        /// for the dead, a small cold accent for aliens only; the purples and steel blues are 30 % less saturated and
        /// pulled warm (Juice2 A46).</summary>
        public static Color Aura(EnemyType t)
        {
            switch (t)
            {
                case EnemyType.Human: return new Color(0.78f, 0.21f, 0.1f);           // fire red #C8361A: a hostile mob
                case EnemyType.Zombie: return new Color(0.56f, 0.7f, 0.42f);          // bile green
                case EnemyType.Alien: return new Color(0.5f, 0.85f, 0.95f);           // the one cold accent (aliens)
                case EnemyType.Demon: return new Color(0.94f, 0.49f, 0.11f);          // ember #F07C1C
                case EnemyType.TentacleBeast: return new Color(0.68f, 0.5f, 0.72f);   // muted mauve (was violet 0.75/0.45/0.95)
                case EnemyType.GiantWorm: return new Color(0.95f, 0.72f, 0.42f);      // dusty ochre
                case EnemyType.Robot: return new Color(0.8f, 0.8f, 0.76f);            // warm steel (was ice blue)
                case EnemyType.Werewolf: return new Color(0.86f, 0.84f, 0.76f);       // bone moonlight (was cold blue)
                case EnemyType.Bigfoot: return new Color(0.72f, 0.86f, 0.5f);         // deep-forest green
                case EnemyType.Lizard: return new Color(1f, 0.62f, 0.22f);            // molten amber, like its glowing throat
                default: return new Color(0.91f, 0.86f, 0.74f);                       // bone #E8DBBD
            }
        }

        /// <summary>Width of the regular ground mark (x 1.1 units) per body: wider under the wide bodies.</summary>
        public static float GroundMarkWidth(EnemyAppearance a)
        {
            switch (a.type)
            {
                case EnemyType.Alien: return 0.9f;
                case EnemyType.Demon: return 1.25f;
                case EnemyType.TentacleBeast: return 1.45f;
                case EnemyType.GiantWorm: return 1.35f;
                case EnemyType.Robot: return a.robotFrame == RobotFrame.Heavy ? 1.25f : 1.05f;
                default: return 1f;
            }
        }

        /// <summary>The bone (and slot) of the family death heap.</summary>
        public const string DeathFxBone = "DeathFx";

        /// <summary>The family death heap sprite (Juice2 A20): aliens crumble to ash, demons burn down to embers; null for
        /// the families whose death is all in the pose.</summary>
        public static string DeathFxSprite(EnemyType t)
        {
            return t == EnemyType.Alien ? "death_ash" : t == EnemyType.Demon ? "death_embers" : null;
        }

        /// <summary>Juice2 A46: the saturated purple and cyan eye glows lose 30 % saturation (Small cold accents stay on
        /// aliens, whose eyes are black anyway).</summary>
        public static Color WarmEye(Color c, EnemyAppearance a)
        {
            if (a.type == EnemyType.Alien || (a.eyes != EnemyEyeColor.Purple && a.eyes != EnemyEyeColor.Cyan)) return c;
            return Desaturate(c, 0.3f);
        }

        /// <summary>Juice2 A46: the giant worm's bruise purple flesh is the warm #6E4A6A.</summary>
        public static Color WarmSkin(Color c, EnemySkinColor s)
        {
            return s == EnemySkinColor.WormBruise ? new Color(0.431f, 0.29f, 0.416f) : c;
        }

        static Color Desaturate(Color c, float by)
        {
            float h, sat, val;
            Color.RGBToHSV(c, out h, out sat, out val);
            Color r = Color.HSVToRGB(h, sat * (1f - by), val);
            r.a = c.a;
            return r;
        }

        static void PlaceBeastFeature(EnemyRig rig, string slot, Vector2? at, HeadView v, Sprite sprite, Color c, System.Action<string, Sprite, Color> S, float sideShift = 0.04f)
        {
            Transform t = rig.PartTransform(slot);
            if (at == null || v == HeadView.Back) { S(slot, null, c); return; }
            Vector2 p = at.Value;
            if (v == HeadView.Side)
            {
                if (p.x < -0.02f) { S(slot, null, c); return; } // far half of the body is out of view
                p.x = p.x * 0.85f + sideShift;                   // follows the 0.85-wide profile body (eval D11)
            }
            if (t != null) t.localPosition = new Vector3(p.x, p.y, 0f);
            S(slot, sprite, c);
        }
    }
}
