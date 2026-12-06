using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// A surface a character can be drawn on: the in-game sprite rig (SpriteRenderers) or the
    /// CharacterEditor's UI preview (Images). Both share the same bone and slot names.
    /// </summary>
    public interface ICharacterPartView
    {
        /// <summary>World units per art unit for bone offsets (1 for the rig, pixels-per-unit for UI).</summary>
        float BoneUnit { get; }
        Transform Bone(string name);
        /// <summary>The transform of the sprite/image drawn for a slot (child of its bone).</summary>
        Transform PartTransform(string slot);
        void SetPart(string slot, Sprite sprite, Color color);
    }

    /// <summary>The 8 screen directions a crew member can face (screen-relative, not world).</summary>
    public enum CharacterDirection { Down, DownRight, Right, UpRight, Up, UpLeft, Left, DownLeft }

    /// <summary>Which head art a direction shows: the face, the side profile, or the back of the head.</summary>
    public enum HeadView { Front, Side, Back }

    /// <summary>
    /// Applies a CharacterAppearance to a view. Owns the rig definition: which slot sits on which bone,
    /// its draw order, and whether it is tinted by skin / eye / hair colour or drawn in fixed uniform colours.
    /// </summary>
    public static class CharacterLook
    {
        public enum Tint { None, Skin, Eye, Hair }

        public struct SlotDef
        {
            public string slot, bone, sprite;
            public int order;
            public Tint tint;
            public float shade;

            public SlotDef(string slot, string bone, string sprite, int order, Tint tint, float shade = 1f)
            {
                this.slot = slot; this.bone = bone; this.sprite = sprite; this.order = order; this.tint = tint; this.shade = shade;
            }
        }

        /// <summary>Bone parents, root first. "Visual" is the rig root (feet).</summary>
        public static readonly string[][] Bones =
        {
            new[] { "Bob", "Visual" }, new[] { "Hips", "Bob" }, new[] { "Torso", "Hips" }, new[] { "Neck", "Torso" }, new[] { "Head", "Neck" },
            new[] { "UpperArm_L", "Torso" }, new[] { "Forearm_L", "UpperArm_L" }, new[] { "Hand_L", "Forearm_L" },
            new[] { "UpperArm_R", "Torso" }, new[] { "Forearm_R", "UpperArm_R" }, new[] { "Hand_R", "Forearm_R" },
            new[] { "Thigh_L", "Hips" }, new[] { "Shin_L", "Thigh_L" }, new[] { "Foot_L", "Shin_L" },
            new[] { "Thigh_R", "Hips" }, new[] { "Shin_R", "Thigh_R" }, new[] { "Foot_R", "Shin_R" },
        };

        /// <summary>Limb slots whose sprites stretch with the body's limb scale. Only the sprite is scaled, never the
        /// bone: scaling a bone would also shrink every child bone offset and lift the feet off the ground.</summary>
        public static readonly string[] LimbBones = { "UpperArm_L", "Forearm_L", "UpperArm_R", "Forearm_R", "Thigh_L", "Shin_L", "Thigh_R", "Shin_R" };

        public const float BackShade = 0.72f;

        /// <summary>Darkest-Dungeon-style heroic proportions: the head (with eyes, hair, facial hair) and the
        /// hands are enlarged so faces, eye colour and grip still read at gameplay camera zoom (eval D1 / S-A1).</summary>
        public const float HeadScale = 1.18f;
        public const float HandScale = 1.2f;

        /// <summary>Side-view x scale of the front-view armor and hips sprites over the profile torso (Juice2 A7): the
        /// armor stays a little wider than the ~70-unit torso so it still covers it, the hips match the waist.</summary>
        public const float ProfileArmorX = 0.74f;
        public const float ProfileHipsX = 0.8f;

        /// <summary>Armor piece name of the profile torso art (R5 / A7): an ItemDefinition piece "side", or the character
        /// library's "&lt;torso armor sprite&gt;_side" (armor_vest_side, armor_riot_side). Drawn in torso_m_side's frame.</summary>
        public const string ArmorSidePiece = "side";

        /// <summary>Back-to-front draw order inside the character's SortingGroup for the default (Down, facing the
        /// camera, feet to the right) view: the far (rig "_R") arm and shoulder behind the torso, the near arm and both legs
        /// in front of the torso and hips. Other directions re-layer the
        /// limbs at runtime, see <see cref="OrderFor"/>.</summary>
        public static readonly SlotDef[] Slots =
        {
            new SlotDef("HairBack", "Head", null, 0, Tint.Hair),
            new SlotDef("UpperArm_R", "UpperArm_R", "upperarm", 1, Tint.Skin, BackShade),
            new SlotDef("Forearm_R", "Forearm_R", "forearm", 1, Tint.Skin, BackShade),
            new SlotDef("Sleeve_R", "UpperArm_R", "sleeve", 2, Tint.None, BackShade),
            new SlotDef("Item", "Hand_R", null, 3, Tint.None),
            new SlotDef("Hand_R", "Hand_R", "hand", 4, Tint.Skin, BackShade),
            new SlotDef("Weapon", "Hand_R", null, 5, Tint.None), // far arm: over the fist (R5b), see OrderFor
            new SlotDef("Hips", "Hips", "hips", 8, Tint.None),
            new SlotDef("Thigh_R", "Thigh_R", "thigh", 9, Tint.None),
            new SlotDef("Shin_R", "Shin_R", "shin", 9, Tint.None),
            new SlotDef("Foot_R", "Foot_R", "shoe", 10, Tint.None),
            new SlotDef("Thigh_L", "Thigh_L", "thigh", 11, Tint.None),
            new SlotDef("Shin_L", "Shin_L", "shin", 11, Tint.None),
            new SlotDef("Foot_L", "Foot_L", "shoe", 12, Tint.None),
            new SlotDef("Neck", "Neck", "neck", 13, Tint.Skin),
            new SlotDef("Torso", "Torso", null, 14, Tint.None),
            new SlotDef("Armor", "Torso", null, 15, Tint.None),
            new SlotDef("Head", "Head", "head", 16, Tint.Skin),
            new SlotDef("Eye_L", "Head", "iris", 17, Tint.Eye),
            new SlotDef("Eye_R", "Head", "iris", 17, Tint.Eye),
            new SlotDef("FacialHair", "Head", null, 18, Tint.Hair),
            new SlotDef("HairFront", "Head", null, 19, Tint.Hair),
            new SlotDef("UpperArm_L", "UpperArm_L", "upperarm", 25, Tint.Skin),
            new SlotDef("Forearm_L", "Forearm_L", "forearm", 25, Tint.Skin),
            new SlotDef("Sleeve_L", "UpperArm_L", "sleeve", 26, Tint.None),
            new SlotDef("Hand_L", "Hand_L", "hand", 29, Tint.Skin),
        };

        // ---------------------------------------------------------------- 8-way facing

        /// <summary>
        /// Rig-space facts per screen direction. The rig is drawn facing screen-right and mirrored (CharacterRig.Facing)
        /// for screen-left, so in rig space the leading side is always +x (the "_R" bones).
        ///   Down / Up:            front / back view turned toward the feet's side (Facing): the far arm and shoulder
        ///                         are behind the torso exactly as on the matching diagonal; both legs stay in front of the hips.
        ///   Down-diagonal, side:  the character's near shoulder and hip (rig "_L", on the trailing side) are in front of
        ///                         the torso and hips, the far ones (rig "_R", leading side) behind. E.g. moving down-right
        ///                         the character's right arm and right leg are in front, the left arm and left leg behind.
        ///   Up-diagonal, Up:      seen from behind, so the near side flips to the leading side (rig "_R").
        /// Mirrored for feet facing left, e.g. moving up with feet facing right the left arm is behind the torso,
        /// with feet facing left the right arm is.
        /// </summary>
        public static HeadView ViewOf(CharacterDirection d)
        {
            switch (d)
            {
                case CharacterDirection.Right:
                case CharacterDirection.Left: return HeadView.Side;
                case CharacterDirection.Up:
                case CharacterDirection.UpRight:
                case CharacterDirection.UpLeft: return HeadView.Back;
                default: return HeadView.Front;
            }
        }

        /// <summary>Screen vector (x right, y up) to the nearest of the 8 directions.</summary>
        public static CharacterDirection DirectionFromScreen(Vector2 v)
        {
            if (v.sqrMagnitude < 1e-6f) return CharacterDirection.Down;
            float a = Mathf.Repeat(Mathf.Atan2(v.x, -v.y) * Mathf.Rad2Deg, 360f); // 0 = down, 90 = right
            return (CharacterDirection)(Mathf.RoundToInt(a / 45f) % 8);
        }

        /// <summary>Limb bones whose walk swing is damped when the stride points at / away from the camera.</summary>
        public static readonly string[] SwingBones = { "UpperArm_L", "Forearm_L", "UpperArm_R", "Forearm_R", "Thigh_L", "Shin_L", "Foot_L", "Thigh_R", "Shin_R", "Foot_R" };

        /// <summary>How much of the (side-on) walk cycle's limb rotation to keep: the stride swings in the picture
        /// plane only when walking sideways; toward / away from the camera it is mostly foreshortened.</summary>
        public static float WalkSwingFor(CharacterDirection d)
        {
            switch (ViewOf(d))
            {
                case HeadView.Side: return 1f;
                default: return HasFarLeg(d) ? 0.7f : 0.35f;
            }
        }

        /// <summary>True when the far-side leg is drawn behind the hips (every direction but straight Up / Down).
        /// The far arm and shoulder are behind the torso in every direction.</summary>
        public static bool HasFarLeg(CharacterDirection d) { return d != CharacterDirection.Down && d != CharacterDirection.Up; }

        /// <summary>The rig side ("_L" or "_R") nearest the camera.</summary>
        public static string NearSide(CharacterDirection d)
        {
            return ViewOf(d) == HeadView.Back ? "_R" : "_L";
        }

        static string SideOf(string slot)
        {
            if (slot == "Weapon" || slot == "Item") return "_R"; // held in Hand_R
            if (slot.StartsWith("Eye")) return null;             // eyes are head parts, not limbs
            if (slot.EndsWith("_L")) return "_L";
            if (slot.EndsWith("_R")) return "_R";
            return null;
        }

        static bool IsLeg(string slot) { return slot.StartsWith("Thigh") || slot.StartsWith("Shin") || slot.StartsWith("Foot"); }

        /// <summary>
        /// Draw order of a slot when facing direction d:
        ///   0 HairBack | 1-5 far arm (behind torso) | 6-7 far leg (behind hips) | 8 Hips | 9-12 legs in front of the hips
        ///   | 13 Neck, 14 Torso, 15 Armor, 16-19 head | 20-24 / 25-29 arms in front of the torso (near arm on top).
        /// Inside an arm block: upper arm & forearm, sleeve, weapon, item, hand. In the far arm (behind the body) the
        /// weapon goes over the fist instead (R5b): with the 12-unit A18 contour the shaded far fist hid most of a small
        /// weapon facing Down (Box Cutter 20 % shown, 9 mm 58 %). The near fist still wraps the grip.
        /// </summary>
        public static int OrderFor(string slot, CharacterDirection d)
        {
            string side = SideOf(slot);
            if (side == null) return OrderOf(slot); // head, torso, hips, neck: fixed
            bool near = side == NearSide(d);
            bool behind = !near && (!IsLeg(slot) || HasFarLeg(d));
            if (IsLeg(slot))
            {
                int b = behind ? 6 : near ? 11 : 9;
                return b + (slot.StartsWith("Foot") ? 1 : 0);
            }
            int arm = behind ? 1 : near ? 25 : 20;
            if (slot.StartsWith("Sleeve")) return arm + 1;
            if (behind)
            {
                if (slot == "Item") return arm + 2;
                if (slot.StartsWith("Hand")) return arm + 3;
                if (slot == "Weapon") return arm + 4;
            }
            if (slot == "Weapon") return arm + 2;
            if (slot == "Item") return arm + 3;
            if (slot.StartsWith("Hand")) return arm + 4;
            return arm; // upper arm, forearm
        }

        /// <summary>Colour multiplier of a limb slot facing d: <see cref="BackShade"/> for the far arm (and the far leg
        /// on a 3/4-turned body), 1 for everything else. Armor pieces on the limbs (ArmorDress) are shaded the same.</summary>
        public static float ShadeFor(string slot, CharacterDirection d)
        {
            string side = SideOf(slot);
            if (side == null || slot == "Weapon" || slot == "Item") return 1f;
            return side != NearSide(d) && (!IsLeg(slot) || HasFarLeg(d)) ? BackShade : 1f;
        }

        /// <summary>Head/hair/facial sprite names for a view ("&lt;front name&gt;_side" / "_back").</summary>
        static Sprite ViewSprite(CharacterPartLibrary lib, string front, HeadView v)
        {
            if (string.IsNullOrEmpty(front)) return null;
            if (v == HeadView.Front) return lib.Get(front);
            Sprite s = lib.Get(front + (v == HeadView.Side ? "_side" : "_back"));
            return s != null ? s : lib.Get(front); // library built before the head views existed
        }

        /// <summary>
        /// Turns a sprite rig to one of 8 screen directions: swaps the head, hair, facial hair, eyes and torso to the
        /// front / side-profile / back-of-head art, re-layers arms and legs so the near limbs overlap the body and the
        /// far limbs tuck behind it, shades the far limbs, and narrows the body in profile.
        /// Mirroring for screen-left directions is CharacterRig.Facing's job.
        /// </summary>
        public static void ApplyDirection(CharacterRig rig, CharacterAppearance a, CharacterPartLibrary lib, CharacterDirection d)
        {
            if (rig == null || a == null || lib == null) return;
            HeadView v = ViewOf(d);
            if (lib.Get("head_side") == null) v = HeadView.Front; // library predates head views

            CharacterPartLibrary.BodyLayout layout = lib.Layout(a.body);
            string torso = layout != null ? layout.torsoSprite : "torso_m";
            string hairFront = CharacterPartLibrary.HairFrontSprite(a.hairStyle);
            string hairBack = CharacterPartLibrary.HairBackSprite(a.hairStyle);
            string facial = CharacterPartLibrary.FacialSprite(a.facialHair);
            Color hair = TintColor(Tint.Hair, a, lib), skin = TintColor(Tint.Skin, a, lib), eye = TintColor(Tint.Eye, a, lib);

            rig.SetPart("Head", v == HeadView.Front ? lib.Get("head") : lib.Get(v == HeadView.Side ? "head_side" : "head_back"), skin);
            rig.SetPart("HairFront", ViewSprite(lib, hairFront, v), hair);
            // Side: the hanging long hair / afro mass sits behind the head. Back: the back-of-head hair already covers it.
            rig.SetPart("HairBack", v == HeadView.Back ? null : ViewSprite(lib, hairBack, v), hair);
            rig.SetPart("FacialHair", v == HeadView.Back ? null : ViewSprite(lib, facial, v), hair);
            rig.SetPart("Eye_L", v == HeadView.Front ? lib.Get("iris") : null, eye);
            rig.SetPart("Eye_R", v == HeadView.Back ? null : lib.Get("iris"), eye);
            Transform eyeR = rig.PartTransform("Eye_R");
            if (eyeR != null) eyeR.localPosition = v == HeadView.Side ? (Vector3)lib.eyeSide : (Vector3)lib.eyeRight;
            Sprite torsoSprite = v == HeadView.Back ? lib.Get(torso + "_back") : v == HeadView.Side ? lib.Get(torso + "_side") : null;
            bool profileTorso = v == HeadView.Side && torsoSprite != null; // Juice2 A7: real profile art, not a squashed front
            rig.SetPart("Torso", torsoSprite != null ? torsoSprite : lib.Get(torso), Color.white);

            // Layering + far-limb shading.
            bool farSide = HasFarLeg(d); // diagonal / side: 3/4-turned body
            for (int i = 0; i < Slots.Length; i++)
            {
                SlotDef s = Slots[i];
                SpriteRenderer r = rig.Part(s.slot);
                if (r == null) continue;
                r.sortingOrder = OrderFor(s.slot, d);
                string side = SideOf(s.slot);
                if (side == null || s.slot == "Weapon" || s.slot == "Item") continue;
                float shade = ShadeFor(s.slot, d);
                Color c = TintColor(s.tint, a, lib) * shade;
                c.a = 1f;
                rig.SetPart(s.slot, r.sprite, c);
            }

            // Body width: a profile is narrow (shoulders and hips stack), a 3/4 diagonal is slightly narrower. With the
            // profile torso art (torso_m_side / torso_f_side, ~70 art units deep) the torso is drawn at full width and
            // the arms and legs sit inside it, so a side-on crew member keeps >= 75 % of the front view's width (A7).
            // Libraries built before the profile art fall back to the old squashed front torso.
            float bodyX = profileTorso ? 1f : v == HeadView.Side ? 0.62f : farSide ? 0.9f : 1f;
            float shoulderX = profileTorso ? 0.45f : v == HeadView.Side ? 0.2f : farSide ? 0.85f : 1f;
            float hipX = profileTorso ? 0.5f : v == HeadView.Side ? 0.35f : farSide ? 0.9f : 1f;
            foreach (string part in new[] { "Torso", "Armor", "Hips" })
            {
                Transform t = rig.PartTransform(part);
                if (t == null) continue;
                // In profile the front-view armor and hips are squeezed to the profile torso's depth (~70 of ~100 units).
                float x = !profileTorso ? (part == "Hips" ? Mathf.Max(bodyX, 0.7f) : bodyX)
                    : part == "Armor" ? ProfileArmorX : part == "Hips" ? ProfileHipsX : 1f;
                t.localScale = new Vector3(x, 1f, 1f);
            }
            if (layout != null)
            {
                foreach (string bone in new[] { "UpperArm_L", "UpperArm_R", "Thigh_L", "Thigh_R" })
                {
                    Transform b = rig.Bone(bone);
                    Vector2 o;
                    if (b == null || !layout.TryGet(bone, out o)) continue;
                    float k = bone.StartsWith("Upper") ? shoulderX : hipX;
                    b.localPosition = new Vector3(o.x * k, o.y, b.localPosition.z);
                }
            }

            // LEV-65: the worn armor over every body part it covers (head, arms, legs), for this direction.
            ArmorDress.Apply(rig, d);
            // Juice2 A7 (R5): real profile armor art over the profile torso instead of the front sprite at 0.74.
            FitProfileArmor(rig);

            // No ground ring under crew or staff: the user removed it (2026-12-06). Crew are told apart by a slot-coloured
            // shoulder patch instead (Q1, R5); CrewSlotPatch adds it to rigs that belong to a CrewMember only.
            CrewSlotPatch.Ensure(rig);
        }

        /// <summary>The worn armor's profile torso sprite (R5 / A7), or null when it has none: the catalog item's
        /// <see cref="ArmorSidePiece"/> piece first, then the character library's "&lt;front sprite&gt;_side".</summary>
        public static Sprite ProfileArmorSprite(CharacterRig rig)
        {
            Sprite front = rig != null ? rig.ArmorTorsoSprite : null;
            if (front == null) return null;
            Sprite s = rig.ArmorDefinition != null ? rig.ArmorDefinition.Piece(ArmorSidePiece) : null;
            if (s == null && rig.library != null) s = rig.library.Get(front.name + "_side");
            return s;
        }

        /// <summary>
        /// In the side views with the profile torso, puts the armor's profile art on the Armor slot at full width, or
        /// squeezes the front art to <see cref="ProfileArmorX"/> when there is none (R5 / A7). Other views are left as
        /// ApplyDirection and ArmorDress set them. Safe to call again after the gear is re-dressed: ArmorDress puts the
        /// front sprite back, and CrewSlotPatch calls this when it sees the Armor sprite change.
        /// </summary>
        public static void FitProfileArmor(CharacterRig rig)
        {
            SpriteRenderer armor = rig != null ? rig.Part("Armor") : null;
            if (armor == null || !armor.enabled) return;
            SpriteRenderer torso = rig.Part("Torso");
            bool profileTorso = rig.View == HeadView.Side && torso != null && torso.sprite != null && torso.sprite.name.EndsWith("_side");
            if (!profileTorso) return;
            Sprite side = ProfileArmorSprite(rig);
            if (side != null && armor.sprite != side) rig.SetPart("Armor", side, Color.white);
            armor.transform.localScale = new Vector3(side != null ? 1f : ProfileArmorX, 1f, 1f);
        }

        public static void Apply(ICharacterPartView view, CharacterAppearance a, CharacterPartLibrary lib)
        {
            if (view == null || a == null || lib == null) return;
            CharacterPartLibrary.BodyLayout layout = lib.Layout(a.body);
            ApplyBody(view, layout);
            for (int i = 0; i < Slots.Length; i++)
            {
                SlotDef s = Slots[i];
                string spriteName = s.sprite;
                switch (s.slot)
                {
                    case "HairBack": spriteName = CharacterPartLibrary.HairBackSprite(a.hairStyle); break;
                    case "HairFront": spriteName = CharacterPartLibrary.HairFrontSprite(a.hairStyle); break;
                    case "FacialHair": spriteName = CharacterPartLibrary.FacialSprite(a.facialHair); break;
                    case "Torso": spriteName = layout != null ? layout.torsoSprite : "torso_m"; break;
                    case "Armor":
                    case "Weapon":
                    case "Item": continue; // gear is driven by CrewMemberInput
                }
                Color c = TintColor(s.tint, a, lib) * s.shade;
                c.a = 1f;
                view.SetPart(s.slot, lib.Get(spriteName), c);
            }
        }

        public static Color TintColor(Tint t, CharacterAppearance a, CharacterPartLibrary lib)
        {
            switch (t)
            {
                case Tint.Skin: return lib.Skin(a.skin);
                case Tint.Eye: return lib.Eye(a.eyes);
                case Tint.Hair: return lib.Hair(a.hairColor);
                default: return Color.white;
            }
        }

        /// <summary>Positions bones for the male (taller) or female (shorter) body.</summary>
        public static void ApplyBody(ICharacterPartView view, CharacterPartLibrary.BodyLayout layout)
        {
            if (layout == null) return;
            float u = view.BoneUnit;
            for (int i = 0; i < layout.bones.Count; i++)
            {
                Transform b = view.Bone(layout.bones[i].name);
                if (b == null) continue;
                Vector2 o = layout.bones[i].offset * u;
                b.localPosition = new Vector3(o.x, o.y, 0f);
            }
            for (int i = 0; i < Bones.Length; i++)
            {
                Transform b = view.Bone(Bones[i][0]);
                if (b != null) b.localScale = Vector3.one;
            }
            for (int i = 0; i < LimbBones.Length; i++)
            {
                Transform p = view.PartTransform(LimbBones[i]);
                if (p != null) p.localScale = new Vector3(1f, layout.limbScale, 1f);
            }
            Transform head = view.Bone("Head");
            if (head != null) head.localScale = Vector3.one * HeadScale;
            foreach (string hand in new[] { "Hand_L", "Hand_R" })
            {
                Transform p = view.PartTransform(hand);
                if (p != null) p.localScale = Vector3.one * HandScale;
            }
        }

        public static string BoneOf(string slot)
        {
            for (int i = 0; i < Slots.Length; i++) if (Slots[i].slot == slot) return Slots[i].bone;
            return null;
        }

        public static int OrderOf(string slot)
        {
            for (int i = 0; i < Slots.Length; i++) if (Slots[i].slot == slot) return Slots[i].order;
            return 0;
        }
    }
}
