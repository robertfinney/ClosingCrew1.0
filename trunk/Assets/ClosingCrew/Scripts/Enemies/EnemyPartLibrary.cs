using System;
using System.Collections.Generic;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// Every enemy-only sprite part, palette and body layout the Enemy Generation Agent produced. Human and zombie
    /// enemies also draw crew parts (heads, hair, facial hair, limbs) from <see cref="crewParts"/>.
    /// Built by Closing Crew > Enemy Pipeline > Build All from Art/Enemies/Parts/parts.json
    /// (Tools/EnemyArt/generate_enemy_parts.py). Palette arrays are indexed by the matching enemy enum.
    /// </summary>
    [CreateAssetMenu(menuName = "Closing Crew/Enemy Part Library", fileName = "EnemyPartLibrary")]
    public class EnemyPartLibrary : ScriptableObject
    {
        [Serializable]
        public class Layout
        {
            public string name;
            public float limbScale = 1f;
            public float limbWidth = 1f;
            public float headScale = 1f;
            public string torsoSprite;
            public List<CharacterPartLibrary.BoneOffset> bones = new List<CharacterPartLibrary.BoneOffset>();

            public bool TryGet(string bone, out Vector2 offset)
            {
                for (int i = 0; i < bones.Count; i++)
                    if (bones[i].name == bone) { offset = bones[i].offset; return true; }
                offset = Vector2.zero;
                return false;
            }
        }

        [Serializable]
        public struct NamedPoint { public string name; public Vector2 point; }

        public CharacterPartLibrary crewParts;
        public List<CharacterPartLibrary.NamedSprite> sprites = new List<CharacterPartLibrary.NamedSprite>();
        public List<Layout> layouts = new List<Layout>();
        /// <summary>Eye positions relative to the Head bone, keyed "&lt;head&gt;.L", ".R", ".Side" (human, demon, alien,
        /// robot_visor / robot_mono / robot_skull, boss_werewolf / boss_bigfoot / boss_lizard), plus the giant worm's jaw
        /// hinges relative to WormHead ("worm.JawFront", "worm.JawSideUpper", "worm.JawSideLower"; "boss_worm.*").</summary>
        public List<NamedPoint> eyes = new List<NamedPoint>();
        /// <summary>Tentacle-beast eye and mouth sockets relative to the Torso bone; the first N are used.</summary>
        public List<Vector2> beastEyes = new List<Vector2>();
        public List<Vector2> beastMouths = new List<Vector2>();
        /// <summary>The Colossal Tentacle Beast's sockets (boss size class), relative to its Torso bone.</summary>
        public List<Vector2> bossBeastEyes = new List<Vector2>();
        public List<Vector2> bossBeastMouths = new List<Vector2>();

        public Color[] eyeColors =
        {
            Hex("#3a6aa8"), Hex("#5a3418"), Hex("#7a7034"), Hex("#3e7a3a"), Hex("#7a8088"),   // crew: blue brown hazel green grey
            Hex("#101014"), Hex("#d8221a"), Hex("#e8801c"), Hex("#ecd02a"), Hex("#8a3ac0"),   // black red orange yellow purple
            Hex("#46c8ff"),                                                                   // cyan: robot glow (eval D5)
        };
        public Color[] skinColors =
        {
            Hex("#e8c8b0"), Hex("#4a3022"), Hex("#b0805a"), Hex("#6e4630"), Hex("#c89a6a"), Hex("#e8cc98"), Hex("#f0bcb0"), // crew
            Hex("#8e9a86"),  // corpse gray (zombie): grey-green, bloodless
            Hex("#a4aab0"),  // alien gray
            Hex("#ece8e2"), Hex("#a42418"), Hex("#6a3e24"), Hex("#4e3a36"),                   // demon: pale white, red, brown, black (lifted off the ground, eval D1)
            Hex("#b4b2ac"), Hex("#6c6e72"), Hex("#505258"), Hex("#94502c"),                   // beast: light gray, dark gray, charcoal, rust (eval D1)
            Hex("#c8a46a"), Hex("#a8342a"), Hex("#80508a"),                                   // giant worm flesh: sand, blood red, bruise purple
            Hex("#8e9aa8"), Hex("#5e656e"), Hex("#c8d0da"),                                   // robot plating: steel, gunmetal, chrome
            Hex("#6e665e"), Hex("#7a5230"), Hex("#626238"),                                   // bosses: werewolf fur, Bigfoot fur, lizard hide (mossy green-brown, LEV-71 D3)
        };

        Dictionary<string, Sprite> cache;

        public static Color Hex(string hex)
        {
            Color c;
            return ColorUtility.TryParseHtmlString(hex, out c) ? c : Color.magenta;
        }

        /// <summary>An enemy part, falling back to the crew part library (heads, hair, limbs, crew weapons).</summary>
        public Sprite Get(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (cache == null || cache.Count != sprites.Count)
            {
                cache = new Dictionary<string, Sprite>();
                for (int i = 0; i < sprites.Count; i++)
                    if (!string.IsNullOrEmpty(sprites[i].name)) cache[sprites[i].name] = sprites[i].sprite;
            }
            Sprite s;
            if (cache.TryGetValue(name, out s)) return s;
            return crewParts != null ? crewParts.Get(name) : null;
        }

        public bool Has(string name) { return Get(name) != null; }

        public Layout GetLayout(string name)
        {
            for (int i = 0; i < layouts.Count; i++) if (layouts[i].name == name) return layouts[i];
            return null;
        }

        public Vector2 Eye(string key)
        {
            for (int i = 0; i < eyes.Count; i++) if (eyes[i].name == key) return eyes[i].point;
            return Vector2.zero;
        }

        public Color EyeColorOf(EnemyEyeColor e) { return Pick(eyeColors, (int)e); }
        public Color SkinColorOf(EnemySkinColor s) { return Pick(skinColors, (int)s); }
        public Color HairColorOf(HairColor h) { return crewParts != null ? crewParts.Hair(h) : Color.gray; }

        static Color Pick(Color[] a, int i) { return a != null && i >= 0 && i < a.Length ? a[i] : Color.magenta; }
    }
}
