using System;
using System.Collections.Generic;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// Every sprite part, colour palette and body layout the Character Generation Agent produced.
    /// Built by Closing Crew > Character Pipeline > Build All from Art/Characters/Parts/parts.json.
    /// Palette arrays are indexed by the matching appearance enum.
    /// </summary>
    [CreateAssetMenu(menuName = "Closing Crew/Character Part Library", fileName = "CharacterPartLibrary")]
    public class CharacterPartLibrary : ScriptableObject
    {
        [Serializable]
        public struct NamedSprite { public string name; public Sprite sprite; }

        [Serializable]
        public struct BoneOffset { public string name; public Vector2 offset; }

        [Serializable]
        public class BodyLayout
        {
            public BodyType body;
            public float limbScale = 1f;
            public string torsoSprite = "torso_m";
            public List<BoneOffset> bones = new List<BoneOffset>();

            public bool TryGet(string bone, out Vector2 offset)
            {
                for (int i = 0; i < bones.Count; i++)
                    if (bones[i].name == bone) { offset = bones[i].offset; return true; }
                offset = Vector2.zero;
                return false;
            }
        }

        /// <summary>How much of a sprite's height is empty (transparent) above its art, 0-1. Measured from the PNGs.</summary>
        [Serializable]
        public struct SpriteTop { public string name; public float topInset; }

        public List<NamedSprite> sprites = new List<NamedSprite>();
        [Tooltip("Written by Closing Crew > Character Pipeline > Measure Sprite Tops (and Build All).")]
        public List<SpriteTop> spriteTops = new List<SpriteTop>();

        Dictionary<string, float> topCache;

        /// <summary>The empty share of a sprite's height above its art (0 if unmeasured).</summary>
        public float TopInset(Sprite s)
        {
            if (s == null) return 0f;
            if (topCache == null || topCache.Count != spriteTops.Count)
            {
                topCache = new Dictionary<string, float>();
                for (int i = 0; i < spriteTops.Count; i++) topCache[spriteTops[i].name] = spriteTops[i].topInset;
            }
            float inset;
            return topCache.TryGetValue(s.name, out inset) ? inset : 0f;
        }
        public List<BodyLayout> bodies = new List<BodyLayout>();
        public Vector2 eyeLeft = new Vector2(-0.05f, 0.2175f);
        public Vector2 eyeRight = new Vector2(0.05f, 0.2175f);
        /// <summary>The one visible eye of the side-profile head (Eye_R moves here in profile).</summary>
        public Vector2 eyeSide = new Vector2(0.0825f, 0.2175f);

        public Color[] eyeColors =
        {
            Hex("#3a6aa8"), Hex("#5a3418"), Hex("#7a7034"), Hex("#3e7a3a"), Hex("#7a8088"), // Hazel green-brown (eval S-A4)
        };
        public Color[] skinColors =
        {
            Hex("#e8c8b0"), Hex("#4a3022"), Hex("#b0805a"), Hex("#6e4630"), Hex("#c89a6a"), Hex("#e8cc98"), Hex("#f0bcb0"),
        };
        public Color[] hairColors =
        {
            Hex("#e8e4dc"), Hex("#8a8884"), Hex("#6a7480"), Hex("#d8b868"), Hex("#a8905a"), Hex("#5a3a22"), Hex("#1e1a18"),
            Hex("#3a3836"), Hex("#a8381e"), Hex("#3a7a3a"), Hex("#2a4a9a"), Hex("#d0708a"), Hex("#6a3a8a"),
        };

        Dictionary<string, Sprite> cache;

        public static Color Hex(string hex)
        {
            Color c;
            return ColorUtility.TryParseHtmlString(hex, out c) ? c : Color.magenta;
        }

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
            return cache.TryGetValue(name, out s) ? s : null;
        }

        public BodyLayout Layout(BodyType body)
        {
            for (int i = 0; i < bodies.Count; i++) if (bodies[i].body == body) return bodies[i];
            return bodies.Count > 0 ? bodies[0] : null;
        }

        public Color Eye(EyeColor e) { return Pick(eyeColors, (int)e); }
        public Color Skin(SkinColor s) { return Pick(skinColors, (int)s); }
        public Color Hair(HairColor h) { return Pick(hairColors, (int)h); }

        static Color Pick(Color[] a, int i) { return a != null && i >= 0 && i < a.Length ? a[i] : Color.magenta; }

        // Sprite names produced by Tools/CharacterArt/generate_parts.py
        public static string HairFrontSprite(HairStyle h)
        {
            switch (h)
            {
                case HairStyle.Bald: return "hair_bald";
                case HairStyle.Shaved: return "hair_shaved";
                case HairStyle.Mohawk: return "hair_mohawk";
                case HairStyle.CrewCut: return "hair_crewcut";
                case HairStyle.LongHair: return "hair_long";
                case HairStyle.CornRows: return "hair_cornrows";
                case HairStyle.Afro: return "hair_afro";
                default: return "hair_receding";
            }
        }

        public static string HairBackSprite(HairStyle h)
        {
            if (h == HairStyle.LongHair) return "hairback_long";
            if (h == HairStyle.Afro) return "hairback_afro";
            return null;
        }

        public static string FacialSprite(FacialHairStyle f)
        {
            switch (f)
            {
                case FacialHairStyle.Shaved: return "facial_shaved";
                case FacialHairStyle.ShortBeard: return "facial_shortbeard";
                case FacialHairStyle.LongBeard: return "facial_longbeard";
                case FacialHairStyle.Stubble: return "facial_stubble";
                case FacialHairStyle.Goatee: return "facial_goatee";
                case FacialHairStyle.Mustache: return "facial_mustache";
                case FacialHairStyle.Hungarian: return "facial_hungarian";
                case FacialHairStyle.Handlebar: return "facial_handlebar";
                case FacialHairStyle.English: return "facial_english";
                default: return "facial_imperial";
            }
        }
    }
}
