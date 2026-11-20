using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// Player Details (eye, skin, hair color, hair style, facial hair) from the old IMGUI character creator. The Character Editor now saves a CharacterAppearance instead; these remain as the fallback for older saves.
    /// </summary>
    public class CrewDetails
    {
        public static readonly string[] EyeNames = { "Brown", "Blue", "Green", "Hazel", "Gray" };
        public static readonly Color[] EyeColors = { new Color(0.3f, 0.18f, 0.08f), new Color(0.2f, 0.4f, 0.85f), new Color(0.2f, 0.6f, 0.25f), new Color(0.55f, 0.45f, 0.2f), new Color(0.6f, 0.6f, 0.65f) };
        public static readonly string[] SkinNames = { "Porcelain", "Fair", "Tan", "Olive", "Brown", "Deep" };
        public static readonly Color[] SkinColors = { new Color(0.98f, 0.87f, 0.8f), new Color(0.93f, 0.76f, 0.63f), new Color(0.82f, 0.62f, 0.45f), new Color(0.7f, 0.55f, 0.38f), new Color(0.5f, 0.33f, 0.2f), new Color(0.3f, 0.19f, 0.12f) };
        public static readonly string[] HairStyleNames = { "Bald", "Buzz Cut", "Mohawk", "Long", "Top Knot" };
        public static readonly string[] HairColorNames = { "Black", "Brown", "Blonde", "Red", "Gray", "Neon Blue" };
        public static readonly Color[] HairColors = { new Color(0.05f, 0.05f, 0.05f), new Color(0.3f, 0.18f, 0.08f), new Color(0.85f, 0.72f, 0.4f), new Color(0.6f, 0.18f, 0.08f), new Color(0.6f, 0.6f, 0.6f), new Color(0.1f, 0.4f, 0.9f) };
        public static readonly string[] FacialHairNames = { "None", "Mustache", "Goatee", "Full Beard" };

        public int eye, skin, hairStyle, hairColor, facialHair;

        public void Cycle(int field, int delta)
        {
            switch (field)
            {
                case 0: eye = Wrap(eye + delta, EyeNames.Length); break;
                case 1: skin = Wrap(skin + delta, SkinNames.Length); break;
                case 2: hairStyle = Wrap(hairStyle + delta, HairStyleNames.Length); break;
                case 3: hairColor = Wrap(hairColor + delta, HairColorNames.Length); break;
                case 4: facialHair = Wrap(facialHair + delta, FacialHairNames.Length); break;
            }
        }

        static int Wrap(int v, int n) { return ((v % n) + n) % n; }
    }

    /// <summary>
    /// PlayerPrefs persistence. Per the GDD persistence table, money and player details carry between
    /// work days; store funds carry between successful work days.
    /// </summary>
    public static class SaveData
    {
        static string Key(int slot, string field) { return "ClosingCrew.P" + slot + "." + field; }

        public static CrewDetails LoadDetails(int slot)
        {
            CrewDetails d = new CrewDetails();
            d.eye = PlayerPrefs.GetInt(Key(slot, "eye"), slot % CrewDetails.EyeNames.Length);
            d.skin = PlayerPrefs.GetInt(Key(slot, "skin"), (slot * 2 + 1) % CrewDetails.SkinNames.Length);
            d.hairStyle = PlayerPrefs.GetInt(Key(slot, "hairStyle"), (slot + 1) % CrewDetails.HairStyleNames.Length);
            d.hairColor = PlayerPrefs.GetInt(Key(slot, "hairColor"), slot % CrewDetails.HairColorNames.Length);
            d.facialHair = PlayerPrefs.GetInt(Key(slot, "facialHair"), slot % CrewDetails.FacialHairNames.Length);
            d.Cycle(0, 0); d.Cycle(1, 0); d.Cycle(2, 0); d.Cycle(3, 0); d.Cycle(4, 0); // clamp stale values
            return d;
        }

        public static void SaveDetails(int slot, CrewDetails d)
        {
            PlayerPrefs.SetInt(Key(slot, "eye"), d.eye);
            PlayerPrefs.SetInt(Key(slot, "skin"), d.skin);
            PlayerPrefs.SetInt(Key(slot, "hairStyle"), d.hairStyle);
            PlayerPrefs.SetInt(Key(slot, "hairColor"), d.hairColor);
            PlayerPrefs.SetInt(Key(slot, "facialHair"), d.facialHair);
            PlayerPrefs.Save();
        }

        public static int LoadMoney(int slot) { return Mathf.Clamp(PlayerPrefs.GetInt(Key(slot, "money"), 0), 0, GameConfig.MaxMoney); }

        public static void SaveMoney(int slot, int money)
        {
            PlayerPrefs.SetInt(Key(slot, "money"), Mathf.Clamp(money, 0, GameConfig.MaxMoney));
            PlayerPrefs.Save();
        }

        public static int LoadStoreFunds() { return PlayerPrefs.GetInt("ClosingCrew.StoreFunds", 0); }

        public static void SaveStoreFunds(int funds)
        {
            PlayerPrefs.SetInt("ClosingCrew.StoreFunds", Mathf.Max(0, funds));
            PlayerPrefs.Save();
        }
    }
}
