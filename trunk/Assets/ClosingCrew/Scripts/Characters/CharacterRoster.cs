using System;
using System.Collections.Generic;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// The player's saved crew members (the character roster), in PlayerPrefs. The Character Editor's EXPORT adds to it;
    /// the roster screen picks one, and PROCEED makes it P1's crew member (CharacterAppearance slot 0), which the game
    /// and LAN games already use. An older single saved look (slot 0) becomes the first roster entry.
    /// </summary>
    public static class CharacterRoster
    {
        const string Key = "ClosingCrew.Roster";

        [Serializable]
        class Data
        {
            public List<CharacterAppearance> characters = new List<CharacterAppearance>();
            public int selected;
        }

        static Data data;

        public static int Count { get { Load(); return data.characters.Count; } }

        /// <summary>The selected entry, or -1 when the roster is empty.</summary>
        public static int SelectedIndex { get { Load(); return data.characters.Count == 0 ? -1 : Mathf.Clamp(data.selected, 0, data.characters.Count - 1); } }

        public static CharacterAppearance Get(int i)
        {
            Load();
            return i >= 0 && i < data.characters.Count ? data.characters[i].Clone() : null;
        }

        public static CharacterAppearance Selected { get { return Get(SelectedIndex); } }

        /// <summary>A crew member's name for lists ("Unnamed" when it has none).</summary>
        public static string DisplayName(CharacterAppearance a)
        {
            return a == null || string.IsNullOrEmpty(a.characterName) ? "Unnamed" : a.characterName;
        }

        /// <summary>Adds a character (selected) and returns its index.</summary>
        public static int Add(CharacterAppearance look)
        {
            Load();
            data.characters.Add(look.Clone());
            data.selected = data.characters.Count - 1;
            Save();
            return data.selected;
        }

        /// <summary>Replaces a character (EXPORT again in the same Character Editor session).</summary>
        public static void Replace(int i, CharacterAppearance look)
        {
            Load();
            if (i < 0 || i >= data.characters.Count) return;
            data.characters[i] = look.Clone();
            data.selected = i;
            Save();
        }

        public static void Delete(int i)
        {
            Load();
            if (i < 0 || i >= data.characters.Count) return;
            data.characters.RemoveAt(i);
            data.selected = Mathf.Clamp(i, 0, Mathf.Max(0, data.characters.Count - 1)); // the next one down, or the last
            Save();
        }

        public static void Select(int i)
        {
            Load();
            if (i < 0 || i >= data.characters.Count) return;
            data.selected = i;
            Save();
        }

        static void Load()
        {
            if (data != null) return;
            string json = PlayerPrefs.GetString(Key, "");
            if (!string.IsNullOrEmpty(json))
            {
                try { data = JsonUtility.FromJson<Data>(json); }
                catch (ArgumentException) { data = null; }
            }
            if (data == null)
            {
                data = new Data();
                CharacterAppearance existing; // the one look saved before there was a roster
                if (CharacterAppearance.TryLoad(0, out existing)) data.characters.Add(existing);
            }
            if (data.characters == null) data.characters = new List<CharacterAppearance>();
            data.characters.RemoveAll(c => c == null);
        }

        static void Save()
        {
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(data));
            PlayerPrefs.Save();
        }

        /// <summary>Re-reads PlayerPrefs next time (domain reload off, tests).</summary>
        public static void ResetStatics() { data = null; }
    }
}
