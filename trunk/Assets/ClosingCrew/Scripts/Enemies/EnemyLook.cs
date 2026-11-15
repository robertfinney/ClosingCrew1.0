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
    /// </summary>
    public static class EnemyLook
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

        /// <summary>Bone parents for the enemy rig of a type: the crew skeleton, plus 8 x 3 tentacle bones for the beast.</summary>
        public static List<string[]> BonesFor(EnemyType type)
        {
            List<string[]> b = new List<string[]>(CharacterLook.Bones);
            if (type == EnemyType.TentacleBeast)
            {
                foreach (string t in Tentacles)
                {
                    b.Add(new[] { Segment(t, 1), IsLegTentacle(t) ? "Hips" : "Torso" });
                    b.Add(new[] { Segment(t, 2), Segment(t, 1) });
                    b.Add(new[] { Segment(t, 3), Segment(t, 2) });
                }
            }
            return b;
        }

        /// <summary>Slots every enemy rig has on top of the crew slots.</summary>
        public static List<ExtraSlot> ExtraSlotsFor(EnemyType type)
        {
            List<ExtraSlot> s = new List<ExtraSlot>
            {
                new ExtraSlot("Backlight", "Bob"), new ExtraSlot("Face", "Head"), new ExtraSlot("HeadGear", "Head"), new ExtraSlot("Spikes", "Torso"),
                new ExtraSlot("ForearmOver_L", "Forearm_L"), new ExtraSlot("ForearmOver_R", "Forearm_R"),
            };
            if (type == EnemyType.TentacleBeast)
            {
                for (int i = 1; i <= MaxBeastEyes; i++) s.Add(new ExtraSlot("BeastEye_" + i, "Torso"));
                for (int i = 1; i <= MaxBeastMouths; i++) s.Add(new ExtraSlot("BeastMouth_" + i, "Torso"));
                foreach (string t in Tentacles)
                    for (int k = 1; k <= 3; k++) s.Add(new ExtraSlot(Segment(t, k), Segment(t, k)));
            }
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
                default: return "iris";
            }
        }

        static string EyeKey(EnemyType t) { return t == EnemyType.Alien ? "alien" : t == EnemyType.Demon ? "demon" : "human"; }

        public static string HornSprite(DemonHorns h) { return h == DemonHorns.None ? null : "horns_" + h.ToString().ToLowerInvariant(); }

        public static string LayoutName(EnemyAppearance a)
        {
            switch (a.type)
            {
                case EnemyType.Alien: return "alien";
                case EnemyType.Demon: return "demon";
                case EnemyType.TentacleBeast: return "beast";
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

        /// <summary>Sorting order of a slot inside the enemy's SortingGroup (crew orders x2; extras in between).</summary>
        public static int OrderFor(string slot, CharacterDirection d)
        {
            switch (slot)
            {
                case "Backlight": return -2;               // aura behind everything (eval D1)
                case "Spikes": return 31;                  // over armor
                case "Face": return 37;                    // teeth over facial hair, under the hair line
                case "HeadGear": return 39;                // glasses, goggles, horns over hair
            }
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
            Transform bob = rig.Bone("Bob");
            if (bob != null) bob.localScale = Vector3.one * Mathf.Clamp(a.bodyScale, 0.8f, 1.2f); // variant height (S-A3)
            float hand = a.type == EnemyType.Alien ? 1.05f : CharacterLook.HandScale;
            foreach (string h in new[] { "Hand_L", "Hand_R" })
            {
                Transform p = rig.PartTransform(h);
                if (p != null) p.localScale = Vector3.one * hand;
            }
            if (a.type == EnemyType.TentacleBeast)
            {
                foreach (string t in Tentacles)
                {
                    float[] rest = TentacleRest[t];
                    for (int k = 1; k <= 3; k++)
                    {
                        Transform b = rig.Bone(Segment(t, k));
                        if (b == null) continue;
                        if (k > 1) b.localPosition = new Vector3(0f, k == 2 ? -0.29f : -0.26f, 0f); // segment lengths 58 / 52 art units
                        b.localRotation = Quaternion.Euler(0f, 0f, rest[k - 1]);
                    }
                }
            }
        }

        // ---------------------------------------------------------------- dressing

        /// <summary>Sets every part's sprite and colour for direction d, layers and shades the limbs, and narrows the
        /// body in profile. Mirroring for screen-left directions is CharacterRig.Facing's job.</summary>
        public static void Dress(EnemyRig rig, EnemyAppearance a, EnemyPartLibrary lib, CharacterDirection d)
        {
            if (rig == null || a == null || lib == null) return;
            HeadView v = CharacterLook.ViewOf(d);
            Color skin = lib.SkinColorOf(a.skin), eye = lib.EyeColorOf(a.eyes), hair = lib.HairColorOf(a.hairColor);
            Color white = Color.white;
            Dictionary<string, KeyValuePair<Sprite, Color>> set = new Dictionary<string, KeyValuePair<Sprite, Color>>();
            System.Action<string, Sprite, Color> S = (slot, sp, c) => set[slot] = new KeyValuePair<Sprite, Color>(sp, c);
            BodyDims dims = Dims(a, lib);
            string g = a.body == BodyType.Female ? "f" : "m";
            string back = v == HeadView.Back ? "_back" : "";
            string torn = a.torn ? "_torn" : "";

            if (a.type == EnemyType.TentacleBeast)
            {
                S("Torso", ViewSprite(lib, "beast_body", v), skin);
                S("HairFront", ViewSprite(lib, HairSprite(a.hairStyle), v), hair);
                foreach (string t in Tentacles)
                    for (int k = 1; k <= 3; k++) S(Segment(t, k), lib.Get(k == 1 ? "tentacle_a" : k == 2 ? "tentacle_b" : "tentacle_c"), skin);
                for (int i = 0; i < MaxBeastEyes; i++) PlaceBeastFeature(rig, "BeastEye_" + (i + 1), i < a.eyeCount && i < lib.beastEyes.Count ? lib.beastEyes[i] : (Vector2?)null, v, lib.Get("beast_eye"), eye, S);
                for (int i = 0; i < MaxBeastMouths; i++) PlaceBeastFeature(rig, "BeastMouth_" + (i + 1), i < a.mouthCount && i < lib.beastMouths.Count ? lib.beastMouths[i] : (Vector2?)null, v, lib.Get("beast_mouth"), white, S);
            }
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

            // ---- aura: a faint per-type backlight so every enemy separates from the dark ground (eval D1)
            S("Backlight", lib.Get("backlight"), Aura(a.type));
            Transform aura = rig.PartTransform("Backlight");
            if (aura != null)
            {
                bool beast = a.type == EnemyType.TentacleBeast;
                // Centred on the torso (not the legs): humanoid ~2 units tall, alien ~2.4, demon ~2.2; beast on its body mass.
                bool alien = a.type == EnemyType.Alien, demon = a.type == EnemyType.Demon;
                aura.localScale = beast ? new Vector3(1.15f, 0.8f, 1f) : alien ? new Vector3(0.75f, 1.45f, 1f) : demon ? new Vector3(1.1f, 1.35f, 1f) : new Vector3(0.95f, 1.25f, 1f);
                aura.localPosition = new Vector3(0f, beast ? 0.45f : alien ? 0.4f : demon ? 0.32f : 0.28f, 0f);
            }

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
                p.renderer.sortingOrder = OrderFor(p.slot, d);
            }
            Transform w = rig.PartTransform("Weapon");
            if (w != null) w.localRotation = Quaternion.Euler(0f, 0f, -30f);

            // ---- body width: a profile is narrow, a 3/4 diagonal slightly narrower (as CharacterLook).
            if (a.type != EnemyType.TentacleBeast)
            {
                float bodyX = v == HeadView.Side ? 0.62f : farLegs ? 0.9f : 1f;
                float shoulderX = v == HeadView.Side ? 0.2f : farLegs ? 0.85f : 1f;
                float hipX = v == HeadView.Side ? 0.35f : farLegs ? 0.9f : 1f;
                foreach (string part in new[] { "Torso", "Armor", "Hips", "Spikes" })
                {
                    Transform t = rig.PartTransform(part);
                    if (t != null) t.localScale = new Vector3(part == "Hips" ? Mathf.Max(bodyX, 0.7f) : bodyX, 1f, 1f);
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
            else
            {
                Transform t = rig.PartTransform("Torso");
                if (t != null) t.localScale = new Vector3(v == HeadView.Side ? 0.85f : 1f, 1f, 1f);
            }
        }

        /// <summary>Aura tint per type (alpha = strength). Cool for the undead / alien, ember for demons, bile for beasts.</summary>
        public static Color Aura(EnemyType t)
        {
            switch (t)
            {
                case EnemyType.Zombie: return new Color(0.55f, 0.8f, 0.45f, 0.16f);
                case EnemyType.Alien: return new Color(0.5f, 0.85f, 0.95f, 0.18f);
                case EnemyType.Demon: return new Color(1f, 0.35f, 0.15f, 0.26f);
                case EnemyType.TentacleBeast: return new Color(0.75f, 0.45f, 0.95f, 0.22f);
                default: return new Color(1f, 0.85f, 0.6f, 0.12f);
            }
        }

        static void PlaceBeastFeature(EnemyRig rig, string slot, Vector2? at, HeadView v, Sprite sprite, Color c, System.Action<string, Sprite, Color> S)
        {
            Transform t = rig.PartTransform(slot);
            if (at == null || v == HeadView.Back) { S(slot, null, c); return; }
            Vector2 p = at.Value;
            if (v == HeadView.Side)
            {
                if (p.x < -0.02f) { S(slot, null, c); return; } // far half of the body is out of view
                p.x = p.x * 0.85f + 0.04f;                       // follows the 0.85-wide profile body (eval D11)
            }
            if (t != null) t.localPosition = new Vector3(p.x, p.y, 0f);
            S(slot, sprite, c);
        }
    }
}
