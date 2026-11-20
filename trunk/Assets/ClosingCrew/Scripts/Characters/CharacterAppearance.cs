using System;
using UnityEngine;

namespace ClosingCrew
{
    public enum BodyType { Male, Female }
    public enum EyeColor { Blue, Brown, Hazel, Green, Grey }
    public enum SkinColor { White, Black, LightBrown, DarkBrown, Tan, LightYellow, LightPink }
    public enum HairStyle { Bald, Shaved, Mohawk, CrewCut, LongHair, CornRows, Afro, RecedingHairline }
    public enum HairColor { White, Grey, Steel, Blonde, DirtyBlonde, Brown, Black, Charcoal, Red, Green, Blue, Pink, Purple }
    public enum FacialHairStyle { Shaved, ShortBeard, LongBeard, Stubble, Goatee, Mustache, Hungarian, Handlebar, English, Imperial }

    /// <summary>
    /// Every player-chosen crew member element from the Character Generator Pipeline. The store uniform
    /// (red short-sleeved shirt, khaki pants) is fixed and therefore not part of the appearance.
    /// </summary>
    [Serializable]
    public class CharacterAppearance
    {
        public BodyType body = BodyType.Male;
        public EyeColor eyes = EyeColor.Brown;
        public SkinColor skin = SkinColor.Tan;
        public HairStyle hairStyle = HairStyle.CrewCut;
        public HairColor hairColor = HairColor.Black;
        public FacialHairStyle facialHair = FacialHairStyle.Stubble;
        /// <summary>The crew member's name, typed in the CharacterEditor ("" = none yet). Saved with the look.</summary>
        public string characterName = "";

        public const int MaxNameLength = 24;

        /// <summary>A name as it's stored: trimmed, one line, at most <see cref="MaxNameLength"/> characters.</summary>
        public static string CleanName(string value)
        {
            if (string.IsNullOrEmpty(value)) return "";
            string s = value.Replace((char)10, ' ').Replace((char)13, ' ').Trim();
            return s.Length > MaxNameLength ? s.Substring(0, MaxNameLength).TrimEnd() : s;
        }

        public CharacterAppearance Clone() { return (CharacterAppearance)MemberwiseClone(); }

        public bool SameAs(CharacterAppearance o)
        {
            return o != null && body == o.body && eyes == o.eyes && skin == o.skin && hairStyle == o.hairStyle
                   && hairColor == o.hairColor && facialHair == o.facialHair
                   && (characterName ?? "") == (o.characterName ?? "");
        }

        public static CharacterAppearance Random(System.Random rng)
        {
            return new CharacterAppearance
            {
                body = Pick<BodyType>(rng), eyes = Pick<EyeColor>(rng), skin = Pick<SkinColor>(rng),
                hairStyle = Pick<HairStyle>(rng), hairColor = Pick<HairColor>(rng), facialHair = Pick<FacialHairStyle>(rng),
            };
        }

        static T Pick<T>(System.Random rng) where T : Enum
        {
            Array values = Enum.GetValues(typeof(T));
            return (T)values.GetValue(rng.Next(values.Length));
        }

        /// <summary>Spaces a PascalCase enum name for UI ("DirtyBlonde" -> "Dirty Blonde").</summary>
        public static string Label(Enum value)
        {
            string s = value.ToString();
            System.Text.StringBuilder b = new System.Text.StringBuilder(s.Length + 4);
            for (int i = 0; i < s.Length; i++)
            {
                if (i > 0 && char.IsUpper(s[i]) && !char.IsUpper(s[i - 1])) b.Append(' ');
                b.Append(s[i]);
            }
            return b.ToString();
        }

        // ---------------------------------------------------------------- persistence (GDD: player details carry over)

        static string Key(int slot) { return "ClosingCrew.P" + slot + ".appearance"; }

        public void Save(int slot)
        {
            PlayerPrefs.SetString(Key(slot), JsonUtility.ToJson(this));
            PlayerPrefs.Save();
        }

        public static bool TryLoad(int slot, out CharacterAppearance appearance)
        {
            appearance = null;
            string json = PlayerPrefs.GetString(Key(slot), "");
            if (string.IsNullOrEmpty(json)) return false;
            try
            {
                appearance = JsonUtility.FromJson<CharacterAppearance>(json);
                return appearance != null;
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        /// <summary>The five generated crew members (Character1..Character5).</summary>
        public static CharacterAppearance[] Presets
        {
            get
            {
                return new[]
                {
                    new CharacterAppearance { body = BodyType.Male, eyes = EyeColor.Brown, skin = SkinColor.Tan, hairStyle = HairStyle.CrewCut, hairColor = HairColor.Black, facialHair = FacialHairStyle.Stubble },
                    new CharacterAppearance { body = BodyType.Female, eyes = EyeColor.Green, skin = SkinColor.LightPink, hairStyle = HairStyle.LongHair, hairColor = HairColor.Red, facialHair = FacialHairStyle.Shaved },
                    new CharacterAppearance { body = BodyType.Male, eyes = EyeColor.Hazel, skin = SkinColor.DarkBrown, hairStyle = HairStyle.Afro, hairColor = HairColor.Charcoal, facialHair = FacialHairStyle.ShortBeard },
                    new CharacterAppearance { body = BodyType.Female, eyes = EyeColor.Blue, skin = SkinColor.LightBrown, hairStyle = HairStyle.CornRows, hairColor = HairColor.Purple, facialHair = FacialHairStyle.Shaved },
                    new CharacterAppearance { body = BodyType.Male, eyes = EyeColor.Grey, skin = SkinColor.White, hairStyle = HairStyle.RecedingHairline, hairColor = HairColor.Grey, facialHair = FacialHairStyle.Handlebar },
                };
            }
        }
    }
}
