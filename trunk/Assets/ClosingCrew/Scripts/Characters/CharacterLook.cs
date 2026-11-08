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

        /// <summary>Back-to-front draw order inside the character's SortingGroup.</summary>
        public static readonly SlotDef[] Slots =
        {
            new SlotDef("HairBack", "Head", null, 0, Tint.Hair),
            new SlotDef("UpperArm_L", "UpperArm_L", "upperarm", 1, Tint.Skin, BackShade),
            new SlotDef("Forearm_L", "Forearm_L", "forearm", 1, Tint.Skin, BackShade),
            new SlotDef("Hand_L", "Hand_L", "hand", 2, Tint.Skin, BackShade),
            new SlotDef("Sleeve_L", "UpperArm_L", "sleeve", 2, Tint.None, BackShade),
            new SlotDef("Thigh_L", "Thigh_L", "thigh", 3, Tint.None, BackShade),
            new SlotDef("Shin_L", "Shin_L", "shin", 3, Tint.None, BackShade),
            new SlotDef("Foot_L", "Foot_L", "shoe", 4, Tint.None, BackShade),
            new SlotDef("Hips", "Hips", "hips", 5, Tint.None),
            new SlotDef("Thigh_R", "Thigh_R", "thigh", 6, Tint.None),
            new SlotDef("Shin_R", "Shin_R", "shin", 6, Tint.None),
            new SlotDef("Foot_R", "Foot_R", "shoe", 7, Tint.None),
            new SlotDef("Neck", "Neck", "neck", 8, Tint.Skin),
            new SlotDef("Torso", "Torso", null, 9, Tint.None),
            new SlotDef("Armor", "Torso", null, 10, Tint.None),
            new SlotDef("Head", "Head", "head", 11, Tint.Skin),
            new SlotDef("Eye_L", "Head", "iris", 12, Tint.Eye),
            new SlotDef("Eye_R", "Head", "iris", 12, Tint.Eye),
            new SlotDef("FacialHair", "Head", null, 13, Tint.Hair),
            new SlotDef("HairFront", "Head", null, 14, Tint.Hair),
            new SlotDef("UpperArm_R", "UpperArm_R", "upperarm", 20, Tint.Skin),
            new SlotDef("Sleeve_R", "UpperArm_R", "sleeve", 21, Tint.None),
            new SlotDef("Forearm_R", "Forearm_R", "forearm", 20, Tint.Skin),
            new SlotDef("Weapon", "Hand_R", null, 22, Tint.None),
            new SlotDef("Item", "Hand_R", null, 23, Tint.None),
            new SlotDef("Hand_R", "Hand_R", "hand", 24, Tint.Skin),
        };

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
