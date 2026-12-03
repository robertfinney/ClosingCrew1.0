using System;
using System.Collections.Generic;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>Enemy types. Append only: prefabs serialise the int. The first <see cref="EnemyAppearance.RegularTypeCount"/>
    /// come in the regular size (3 variants each); Werewolf, Bigfoot and Lizard exist only in the boss size class
    /// (LEV-61), where the tentacle beast and the giant worm also have a colossal form.</summary>
    public enum EnemyType { Human, Zombie, Alien, Demon, TentacleBeast, GiantWorm, Robot, Werewolf, Bigfoot, Lizard }

    /// <summary>Size class (LEV-61). A boss is a first-class enemy drawn at 2.5-3.5x a crew member's height (its own art,
    /// layout, clips and Animator Controller), never a regular enemy scaled up.</summary>
    public enum EnemySize { Regular, Boss }

    /// <summary>Enemy eye colours. The first five match the crew's <see cref="EyeColor"/> (same order). Append only:
    /// prefabs serialise the int. Cyan is a bright robot glow (the crew's iris blue is too dark to glow, eval D5).</summary>
    public enum EnemyEyeColor { Blue, Brown, Hazel, Green, Grey, Black, Red, Orange, Yellow, Purple, Cyan }

    /// <summary>Enemy skin colours. The first seven match the crew's <see cref="SkinColor"/> (same order).</summary>
    public enum EnemySkinColor
    {
        White, Black, LightBrown, DarkBrown, Tan, LightYellow, LightPink,
        CorpseGray, AlienGray, PaleWhite, DemonRed, DemonBrown, DemonBlack, LightGray, DarkGray, Charcoal, Rust,
        WormSand, WormBlood, WormBruise, RobotSteel, RobotGunmetal, RobotChrome,
        WerewolfFur, BigfootFur, LizardHide,
    }

    /// <summary>Enemy hair styles. The first eight match the crew's <see cref="HairStyle"/> (same order).</summary>
    public enum EnemyHairStyle { Bald, Shaved, Mohawk, CrewCut, LongHair, CornRows, Afro, RecedingHairline, BaldingSpiky, Caterpillar, None }

    /// <summary>Upper-body uniform. None of these is the crew's red store shirt.</summary>
    public enum EnemyTop { None, TShirt, LongSleeve, Hoodie, RaiderArmor, AgentSuit, ObsidianArmor, SpikedChainBandolier }
    public enum EnemyBottom { None, Khakis, Jeans, RaiderPants, SuitPants }
    public enum EnemyShoes { None, Sneakers, Boots, Loafers, RaiderBoots, DressShoes }
    public enum EnemyHeadGear { None, Sunglasses, RaiderGoggles }
    public enum DemonHorns { None, Ram, Bull, Gazelle }
    public enum AlienHead { Dome, Elongated, Ridged }
    public enum EnemyWeapon { None, SpikedPipe, Baton, ArmBlade }
    /// <summary>Giant worm maw: petal jaws opening in four flaps, lamprey rings of teeth, or mandible pincers.</summary>
    public enum WormMaw { PetalJaws, LampreyRings, Mandibles }
    /// <summary>Synthetic robot head: visor helmet, mono-eye dome, or skull faceplate.</summary>
    public enum RobotHead { Visor, MonoEye, SkullFaceplate }
    /// <summary>Synthetic robot frame (its body layout): trooper, heavy (broad, thick limbs, pauldrons), lean (long, narrow).</summary>
    public enum RobotFrame { Trooper, Heavy, Lean }

    /// <summary>
    /// Every element of one generated enemy (Enemy Generator Pipeline). Human and zombie enemies use the Character
    /// Generator Pipeline's elements (body, eye, skin, hair style/colour, facial hair) plus non-crew clothing.
    /// <see cref="Validate"/> checks an appearance against the pipeline document's rules for its type.
    /// </summary>
    [Serializable]
    public class EnemyAppearance
    {
        public EnemyType type = EnemyType.Human;
        [Tooltip("Regular, or the boss size class (2.5-3.5x a crew member, its own art and clips).")]
        public EnemySize size = EnemySize.Regular;
        public string variant = "";
        public BodyType body = BodyType.Male;
        public EnemyEyeColor eyes = EnemyEyeColor.Brown;
        public EnemySkinColor skin = EnemySkinColor.Tan;
        public EnemyHairStyle hairStyle = EnemyHairStyle.CrewCut;
        public HairColor hairColor = HairColor.Black;
        public FacialHairStyle facialHair = FacialHairStyle.Shaved;
        public EnemyTop top = EnemyTop.TShirt;
        public EnemyBottom bottom = EnemyBottom.Jeans;
        public EnemyShoes shoes = EnemyShoes.Sneakers;
        [Tooltip("Zombie clothing: torn and bloody.")]
        public bool torn;
        public EnemyHeadGear headGear = EnemyHeadGear.None;
        public EnemyWeapon weapon = EnemyWeapon.None;
        public DemonHorns horns = DemonHorns.None;
        public AlienHead alienHead = AlienHead.Dome;
        [Range(0, 8)] public int tentacles;
        [Range(0, 8)] public int eyeCount = 2;
        [Range(0, 4)] public int mouthCount = 1;
        [Tooltip("Uniform body scale on top of the type's layout (variant silhouettes, e.g. alien heights).")]
        [Range(0.8f, 1.2f)] public float bodyScale = 1f;
        [Tooltip("Giant worm: the maw (petal jaws, lamprey rings of teeth, mandible pincers).")]
        public WormMaw wormMaw = WormMaw.PetalJaws;
        [Tooltip("Giant worm: chitin spines along the ring segments.")]
        public bool spines;
        [Tooltip("Synthetic robot: head (visor helmet, mono-eye dome, skull faceplate).")]
        public RobotHead robotHead = RobotHead.Visor;
        [Tooltip("Synthetic robot: frame (trooper, heavy, lean).")]
        public RobotFrame robotFrame = RobotFrame.Trooper;
        [Tooltip("Synthetic robot: a dark armoured waist band breaking up the plating (eval D5: the pale Stalker read as an alien Grey).")]
        public bool plateBand;

        public EnemyAppearance Clone() { return (EnemyAppearance)MemberwiseClone(); }

        public bool IsHumanoid { get { return type != EnemyType.TentacleBeast && type != EnemyType.GiantWorm; } }

        public bool IsBoss { get { return size == EnemySize.Boss; } }

        /// <summary>The boss this appearance is (bosses only; see <see cref="BossKindOf"/>).</summary>
        public BossKind BossKind { get { return BossKindOf(type); } }

        /// <summary>Uses the crew head, hair and facial hair art (humans and zombies).</summary>
        public bool UsesCrewHead { get { return type == EnemyType.Human || type == EnemyType.Zombie; } }

        public string DisplayName { get { return IsBoss ? "Boss · " + variant : Label(type) + " · " + variant; } }

        public static string Label(Enum e) { return CharacterAppearance.Label(e); }

        // ---------------------------------------------------------------- the pipeline document's rules

        public static readonly EnemyTop[] NpcTops = { EnemyTop.TShirt, EnemyTop.LongSleeve, EnemyTop.Hoodie };
        public static readonly EnemyBottom[] NpcBottoms = { EnemyBottom.Khakis, EnemyBottom.Jeans };
        public static readonly EnemyShoes[] NpcShoes = { EnemyShoes.Sneakers, EnemyShoes.Boots, EnemyShoes.Loafers };

        public static readonly EnemyEyeColor[] DemonEyes = { EnemyEyeColor.Red, EnemyEyeColor.Orange, EnemyEyeColor.Yellow, EnemyEyeColor.Black };
        public static readonly EnemySkinColor[] DemonSkins = { EnemySkinColor.PaleWhite, EnemySkinColor.DemonRed, EnemySkinColor.DemonBrown, EnemySkinColor.DemonBlack };
        public static readonly EnemyHairStyle[] DemonHair = { EnemyHairStyle.Bald, EnemyHairStyle.Mohawk, EnemyHairStyle.LongHair, EnemyHairStyle.BaldingSpiky };
        public static readonly EnemyTop[] DemonUniforms = { EnemyTop.ObsidianArmor, EnemyTop.SpikedChainBandolier, EnemyTop.None };
        public static readonly DemonHorns[] DemonHornKinds = { DemonHorns.Ram, DemonHorns.Bull, DemonHorns.Gazelle };

        public static readonly EnemyEyeColor[] BeastEyes = { EnemyEyeColor.Purple, EnemyEyeColor.Orange, EnemyEyeColor.Red, EnemyEyeColor.Blue };
        public static readonly EnemySkinColor[] BeastSkins = { EnemySkinColor.LightGray, EnemySkinColor.DarkGray, EnemySkinColor.Charcoal, EnemySkinColor.Rust };
        public static readonly EnemyHairStyle[] BeastHair = { EnemyHairStyle.Caterpillar, EnemyHairStyle.None };

        public static readonly EnemySkinColor[] WormSkins = { EnemySkinColor.WormSand, EnemySkinColor.WormBlood, EnemySkinColor.WormBruise };

        /// <summary>Robot glows: saturated, bright colours only. The crew's iris blue is not one (eval D5: the Stalker's
        /// blue core read as a dark dot), so the robot blue is Cyan.</summary>
        public static readonly EnemyEyeColor[] RobotEyes = { EnemyEyeColor.Red, EnemyEyeColor.Orange, EnemyEyeColor.Yellow, EnemyEyeColor.Cyan };
        public static readonly EnemySkinColor[] RobotPlating = { EnemySkinColor.RobotSteel, EnemySkinColor.RobotGunmetal, EnemySkinColor.RobotChrome };
        public static readonly EnemyWeapon[] RobotWeapons = { EnemyWeapon.None, EnemyWeapon.ArmBlade };

        static bool In<T>(T v, IList<T> set) { return set.IndexOf(v) >= 0; }

        static bool IsCrewEye(EnemyEyeColor e) { return (int)e <= (int)EnemyEyeColor.Grey; }
        static bool IsCrewSkin(EnemySkinColor s) { return (int)s <= (int)EnemySkinColor.LightPink; }
        static bool IsCrewHair(EnemyHairStyle h) { return (int)h <= (int)EnemyHairStyle.RecedingHairline; }

        /// <summary>Every way this appearance breaks the Enemy Generator Pipeline rules for its type (empty = valid).</summary>
        public List<string> Validate()
        {
            List<string> e = new List<string>();
            if (plateBand && type != EnemyType.Robot) e.Add("only robots have a plating band");
            ValidateSize(e);
            switch (type)
            {
                case EnemyType.Human:
                    if (!IsCrewEye(eyes)) e.Add("human eyes must be a crew eye colour");
                    if (!IsCrewSkin(skin)) e.Add("human skin must be a crew skin colour");
                    if (!IsCrewHair(hairStyle)) e.Add("human hair must be a crew hair style");
                    bool npc = In(top, NpcTops) && In(bottom, NpcBottoms) && In(shoes, NpcShoes);
                    bool raider = top == EnemyTop.RaiderArmor && bottom == EnemyBottom.RaiderPants && shoes == EnemyShoes.RaiderBoots;
                    bool agent = top == EnemyTop.AgentSuit && bottom == EnemyBottom.SuitPants && shoes == EnemyShoes.DressShoes && headGear == EnemyHeadGear.Sunglasses;
                    if (!npc && !raider && !agent) e.Add("human uniform must be NPC clothing, a raider outfit, or a secret-agent suit with sunglasses");
                    if (torn) e.Add("only zombie clothing is torn");
                    break;
                case EnemyType.Zombie:
                    if (!IsCrewEye(eyes)) e.Add("zombie eyes must be a crew eye colour");
                    if (skin != EnemySkinColor.CorpseGray) e.Add("zombie skin must be corpse gray");
                    if (!IsCrewHair(hairStyle)) e.Add("zombie hair must be a crew hair style");
                    if (!In(top, NpcTops) || !In(bottom, NpcBottoms) || !In(shoes, NpcShoes)) e.Add("zombie uniform must be NPC clothing");
                    if (!torn) e.Add("zombie clothing must be torn and bloody");
                    break;
                case EnemyType.Alien:
                    if (eyes != EnemyEyeColor.Black) e.Add("alien eyes must be black");
                    if (skin != EnemySkinColor.AlienGray) e.Add("alien skin must be gray");
                    if (hairStyle != EnemyHairStyle.None) e.Add("aliens have no hair");
                    if (top != EnemyTop.None || bottom != EnemyBottom.None || shoes != EnemyShoes.None) e.Add("aliens wear no uniform");
                    break;
                case EnemyType.Demon:
                    if (!In(eyes, DemonEyes)) e.Add("demon eyes must be red, orange, yellow or black");
                    if (!In(skin, DemonSkins)) e.Add("demon skin must be pale white, red, brown or black");
                    if (!In(hairStyle, DemonHair)) e.Add("demon hair must be bald, mohawk, long or balding with spikes");
                    if (!In(top, DemonUniforms) || bottom != EnemyBottom.None || shoes != EnemyShoes.None) e.Add("demon uniform must be obsidian armor, a spiked chain bandolier or none");
                    if (!In(horns, DemonHornKinds)) e.Add("demons need ram, bull or gazelle horns");
                    if (eyes == EnemyEyeColor.Black && skin == EnemySkinColor.DemonBlack) e.Add("black eyes on black skin do not read (eval D1)");
                    break;
                case EnemyType.TentacleBeast:
                    if (!In(eyes, BeastEyes)) e.Add("beast eyes must be purple, orange, red or blue");
                    if (!In(skin, BeastSkins)) e.Add("beast skin must be light gray, dark gray, charcoal or rust");
                    if (!In(hairStyle, BeastHair)) e.Add("beast hair must be caterpillar or none");
                    if (top != EnemyTop.None || bottom != EnemyBottom.None || shoes != EnemyShoes.None) e.Add("beasts wear no uniform");
                    if (tentacles != 8) e.Add("beasts have 8 tentacles");
                    if (eyeCount < 4 || eyeCount > 8) e.Add("beasts have 4-8 eyes");
                    if (mouthCount < 1 || mouthCount > 4) e.Add("beasts have 1-4 mouths");
                    break;
                case EnemyType.GiantWorm:
                    if (!In(skin, WormSkins)) e.Add("worm flesh must be sand, blood red or bruise purple");
                    if (hairStyle != EnemyHairStyle.None) e.Add("worms have no hair");
                    if (top != EnemyTop.None || bottom != EnemyBottom.None || shoes != EnemyShoes.None) e.Add("worms wear no uniform");
                    if (eyeCount != 0) e.Add("giant worms are eyeless");
                    if (mouthCount != 1) e.Add("a giant worm has one maw");
                    if (tentacles != 0) e.Add("worms have no tentacles");
                    if (headGear != EnemyHeadGear.None || horns != DemonHorns.None || weapon != EnemyWeapon.None) e.Add("worms carry no gear, horns or weapons");
                    break;
                case EnemyType.Robot:
                    if (!In(eyes, RobotEyes)) e.Add("robot eyes must glow red, orange, yellow or cyan");
                    if (!In(skin, RobotPlating)) e.Add("robot plating must be steel, gunmetal or chrome");
                    if (hairStyle != EnemyHairStyle.None) e.Add("robots have no hair");
                    if (top != EnemyTop.None || bottom != EnemyBottom.None || shoes != EnemyShoes.None) e.Add("robots wear no clothing: the plating is the body");
                    if (!In(weapon, RobotWeapons)) e.Add("a robot's only weapon is its arm blade");
                    if (headGear != EnemyHeadGear.None || horns != DemonHorns.None) e.Add("robots wear no head gear or horns");
                    if (tentacles != 0) e.Add("robots have no tentacles");
                    break;
                case EnemyType.Werewolf:
                    ValidateBossBody(e, "the werewolf", EnemySkinColor.WerewolfFur, WerewolfEyes, "a glowing yellow or orange");
                    if (top != EnemyTop.None || bottom != EnemyBottom.None || shoes != EnemyShoes.None) e.Add("the werewolf wears only the scraps of the clothes it burst out of, not a uniform");
                    if (!torn) e.Add("the werewolf's clothes are torn scraps");
                    break;
                case EnemyType.Bigfoot:
                    ValidateBossBody(e, "Bigfoot", EnemySkinColor.BigfootFur, BigfootEyes, "brown, black or orange");
                    if (top != EnemyTop.None || bottom != EnemyBottom.None || shoes != EnemyShoes.None || torn) e.Add("Bigfoot wears no clothing");
                    break;
                case EnemyType.Lizard:
                    ValidateBossBody(e, "the lizard", EnemySkinColor.LizardHide, LizardEyes, "a glowing yellow or orange");
                    if (top != EnemyTop.None || bottom != EnemyBottom.None || shoes != EnemyShoes.None || torn) e.Add("the lizard wears no clothing");
                    break;
            }
            return e;
        }

        // ---------------------------------------------------------------- the boss size class (LEV-61)

        /// <summary>Enemy types with regular-size variants (Enemy1..21 are 7 types x 3 variants, in enum order).</summary>
        public const int RegularTypeCount = 7;

        public static bool IsRegularType(EnemyType t) { return (int)t < RegularTypeCount; }

        /// <summary>Types that come in the boss size class, in <see cref="BossKind"/> order.</summary>
        public static readonly EnemyType[] BossTypes = { EnemyType.TentacleBeast, EnemyType.GiantWorm, EnemyType.Werewolf, EnemyType.Bigfoot, EnemyType.Lizard };

        public static bool IsBossType(EnemyType t) { return Array.IndexOf(BossTypes, t) >= 0; }

        /// <summary>Types that exist only as bosses.</summary>
        public static bool IsBossOnlyType(EnemyType t) { return t == EnemyType.Werewolf || t == EnemyType.Bigfoot || t == EnemyType.Lizard; }

        public static EnemyType TypeOf(BossKind k) { return BossTypes[(int)k]; }

        public static BossKind BossKindOf(EnemyType t)
        {
            int i = Array.IndexOf(BossTypes, t);
            if (i < 0) throw new ArgumentException(t + " has no boss form");
            return (BossKind)i;
        }

        /// <summary>World height of each boss, feet to the top of the body (a crew member is about 2), in BossKind order:
        /// Colossal Tentacle Beast 5.0, Colossal Worm 6.0 (rising out of its crater), Giant Werewolf 5.0, Bigfoot 5.5,
        /// Titan Lizard 6.5.</summary>
        public static readonly float[] BossHeights = { 5f, 6f, 5f, 5.5f, 6.5f };

        /// <summary>NavMeshAgent / CharacterController radius of each boss (its footprint), in BossKind order.</summary>
        public static readonly float[] BossRadii = { 1.4f, 1.2f, 1f, 1.2f, 1.3f };

        public static float BossHeight(BossKind k) { return BossHeights[(int)k]; }
        public static float BossRadius(BossKind k) { return BossRadii[(int)k]; }

        public static readonly EnemyEyeColor[] WerewolfEyes = { EnemyEyeColor.Yellow, EnemyEyeColor.Orange };
        public static readonly EnemyEyeColor[] BigfootEyes = { EnemyEyeColor.Brown, EnemyEyeColor.Black, EnemyEyeColor.Orange };
        public static readonly EnemyEyeColor[] LizardEyes = { EnemyEyeColor.Yellow, EnemyEyeColor.Orange };

        /// <summary>The boss size class's rules (part of <see cref="Validate"/>).</summary>
        void ValidateSize(List<string> e)
        {
            if (size == EnemySize.Boss)
            {
                if (!IsBossType(type)) e.Add("only the tentacle beast, giant worm, werewolf, Bigfoot and lizard come in the boss size class");
                if (Mathf.Abs(bodyScale - 1f) > 0.001f) e.Add("a boss is drawn at its full size: its body scale stays 1");
            }
            else if (IsBossOnlyType(type)) e.Add("the " + Label(type).ToLowerInvariant() + " is a boss: it only comes in the boss size class");
            if (size != EnemySize.Boss || !IsBossType(type)) return;
            switch (type)
            {
                case EnemyType.TentacleBeast:
                    if (eyeCount != 8) e.Add("the colossal tentacle beast has 8 eyes");
                    if (mouthCount < 3 || mouthCount > 4) e.Add("the colossal tentacle beast has 3-4 mouths");
                    break;
                case EnemyType.GiantWorm:
                    if (wormMaw != WormMaw.LampreyRings) e.Add("the colossal worm's maw has rings of teeth");
                    break;
            }
        }

        /// <summary>Rules shared by the boss-only bodies (werewolf, Bigfoot, lizard): no crew hair, gear or weapons.</summary>
        void ValidateBossBody(List<string> e, string what, EnemySkinColor skinOf, IList<EnemyEyeColor> eyeSet, string eyeRule)
        {
            if (skin != skinOf) e.Add(what + " skin must be " + Label(skinOf).ToLowerInvariant());
            if (!In(eyes, eyeSet)) e.Add(what + " eyes must be " + eyeRule);
            if (hairStyle != EnemyHairStyle.None) e.Add(what + " has no crew hair style: its fur / hide is its body");
            if (headGear != EnemyHeadGear.None || horns != DemonHorns.None || weapon != EnemyWeapon.None) e.Add(what + " carries no gear, horns or weapons");
            if (tentacles != 0) e.Add(what + " has no tentacles");
            if (facialHair != FacialHairStyle.Shaved) e.Add(what + " has no crew facial hair");
        }

        // ---------------------------------------------------------------- random NPC looks (event hordes)

        static T PickOf<T>(System.Random rng, IList<T> set) { return set[rng.Next(set.Count)]; }

        /// <summary>A random, valid NPC human or zombie: any crew body, eyes, hair and facial hair (skin too for humans),
        /// in random NPC clothing; zombies get corpse-gray skin and torn, bloody clothes. Used so event hordes vary.</summary>
        public static EnemyAppearance RandomNpc(EnemyType type, System.Random rng)
        {
            CharacterAppearance crew = CharacterAppearance.Random(rng);
            EnemyAppearance a = new EnemyAppearance
            {
                type = type == EnemyType.Zombie ? EnemyType.Zombie : EnemyType.Human,
                variant = type == EnemyType.Zombie ? "Horde Zombie" : "Mob Member",
                body = crew.body,
                eyes = (EnemyEyeColor)(int)crew.eyes,
                skin = type == EnemyType.Zombie ? EnemySkinColor.CorpseGray : (EnemySkinColor)(int)crew.skin,
                hairStyle = (EnemyHairStyle)(int)crew.hairStyle,
                hairColor = crew.hairColor,
                facialHair = crew.body == BodyType.Female ? FacialHairStyle.Shaved : crew.facialHair,
                top = PickOf(rng, NpcTops), bottom = PickOf(rng, NpcBottoms), shoes = PickOf(rng, NpcShoes),
                torn = type == EnemyType.Zombie,
            };
            return a;
        }

        // ---------------------------------------------------------------- the 21 generated enemies (Enemy1..Enemy21)

        static EnemyAppearance Human(string v, BodyType b, EnemyEyeColor eye, EnemySkinColor s, EnemyHairStyle h, HairColor hc, FacialHairStyle f,
            EnemyTop t, EnemyBottom bo, EnemyShoes sh, EnemyHeadGear g = EnemyHeadGear.None, EnemyWeapon w = EnemyWeapon.None)
        {
            return new EnemyAppearance
            {
                type = EnemyType.Human, variant = v, body = b, eyes = eye, skin = s, hairStyle = h, hairColor = hc, facialHair = f,
                top = t, bottom = bo, shoes = sh, headGear = g, weapon = w,
            };
        }

        static EnemyAppearance Zombie(string v, BodyType b, EnemyEyeColor eye, EnemyHairStyle h, HairColor hc, FacialHairStyle f, EnemyTop t, EnemyBottom bo, EnemyShoes sh)
        {
            EnemyAppearance a = Human(v, b, eye, EnemySkinColor.CorpseGray, h, hc, f, t, bo, sh);
            a.type = EnemyType.Zombie;
            a.torn = true;
            return a;
        }

        static EnemyAppearance Alien(string v, AlienHead head, float scale)
        {
            return new EnemyAppearance
            {
                type = EnemyType.Alien, variant = v, eyes = EnemyEyeColor.Black, skin = EnemySkinColor.AlienGray, hairStyle = EnemyHairStyle.None,
                top = EnemyTop.None, bottom = EnemyBottom.None, shoes = EnemyShoes.None, alienHead = head, bodyScale = scale,
            };
        }

        static EnemyAppearance Demon(string v, EnemyEyeColor eye, EnemySkinColor s, EnemyHairStyle h, HairColor hc, EnemyTop uniform, DemonHorns horns)
        {
            return new EnemyAppearance
            {
                type = EnemyType.Demon, variant = v, eyes = eye, skin = s, hairStyle = h, hairColor = hc, top = uniform,
                bottom = EnemyBottom.None, shoes = EnemyShoes.None, horns = horns,
            };
        }

        static EnemyAppearance Beast(string v, EnemyEyeColor eye, EnemySkinColor s, EnemyHairStyle h, int eyes, int mouths)
        {
            return new EnemyAppearance
            {
                type = EnemyType.TentacleBeast, variant = v, eyes = eye, skin = s, hairStyle = h, hairColor = HairColor.Charcoal,
                top = EnemyTop.None, bottom = EnemyBottom.None, shoes = EnemyShoes.None, tentacles = 8, eyeCount = eyes, mouthCount = mouths,
            };
        }

        static EnemyAppearance Worm(string v, EnemySkinColor flesh, WormMaw maw, bool spines, float scale)
        {
            return new EnemyAppearance
            {
                type = EnemyType.GiantWorm, variant = v, eyes = EnemyEyeColor.Black, skin = flesh, hairStyle = EnemyHairStyle.None,
                top = EnemyTop.None, bottom = EnemyBottom.None, shoes = EnemyShoes.None, eyeCount = 0, mouthCount = 1,
                wormMaw = maw, spines = spines, bodyScale = scale,
            };
        }

        static EnemyAppearance Robot(string v, EnemyEyeColor eye, EnemySkinColor plating, RobotHead head, RobotFrame frame, EnemyWeapon w, float scale, bool band = false)
        {
            return new EnemyAppearance
            {
                type = EnemyType.Robot, variant = v, eyes = eye, skin = plating, hairStyle = EnemyHairStyle.None,
                top = EnemyTop.None, bottom = EnemyBottom.None, shoes = EnemyShoes.None, robotHead = head, robotFrame = frame, weapon = w, bodyScale = scale, plateBand = band,
            };
        }

        /// <summary>The 21 generated enemies: 7 types x 3 variants, in prefab order (Enemy1..Enemy21).</summary>
        public static EnemyAppearance[] Presets
        {
            get
            {
                return new[]
                {
                    Human("Looter", BodyType.Male, EnemyEyeColor.Brown, EnemySkinColor.LightBrown, EnemyHairStyle.Shaved, HairColor.Black, FacialHairStyle.ShortBeard,
                        EnemyTop.Hoodie, EnemyBottom.Jeans, EnemyShoes.Sneakers),
                    Human("Raider", BodyType.Male, EnemyEyeColor.Grey, EnemySkinColor.Tan, EnemyHairStyle.Mohawk, HairColor.Red, FacialHairStyle.Stubble,
                        EnemyTop.RaiderArmor, EnemyBottom.RaiderPants, EnemyShoes.RaiderBoots, EnemyHeadGear.RaiderGoggles, EnemyWeapon.SpikedPipe),
                    Human("Secret Agent", BodyType.Female, EnemyEyeColor.Green, EnemySkinColor.DarkBrown, EnemyHairStyle.CornRows, HairColor.Black, FacialHairStyle.Shaved,
                        EnemyTop.AgentSuit, EnemyBottom.SuitPants, EnemyShoes.DressShoes, EnemyHeadGear.Sunglasses, EnemyWeapon.Baton),

                    Zombie("Shambler", BodyType.Male, EnemyEyeColor.Blue, EnemyHairStyle.CrewCut, HairColor.Brown, FacialHairStyle.Stubble,
                        EnemyTop.TShirt, EnemyBottom.Khakis, EnemyShoes.Sneakers),
                    Zombie("Screamer", BodyType.Female, EnemyEyeColor.Hazel, EnemyHairStyle.LongHair, HairColor.DirtyBlonde, FacialHairStyle.Shaved,
                        EnemyTop.LongSleeve, EnemyBottom.Jeans, EnemyShoes.Boots),
                    Zombie("Rotter", BodyType.Male, EnemyEyeColor.Grey, EnemyHairStyle.RecedingHairline, HairColor.Grey, FacialHairStyle.LongBeard,
                        EnemyTop.Hoodie, EnemyBottom.Khakis, EnemyShoes.Loafers),

                    Alien("Dome Grey", AlienHead.Dome, 0.92f),
                    Alien("Tallhead", AlienHead.Elongated, 1.0f),
                    Alien("Ridgeback", AlienHead.Ridged, 1.1f),

                    Demon("Warlord", EnemyEyeColor.Red, EnemySkinColor.DemonRed, EnemyHairStyle.Bald, HairColor.Black, EnemyTop.ObsidianArmor, DemonHorns.Ram),
                    Demon("Chainbearer", EnemyEyeColor.Yellow, EnemySkinColor.DemonBlack, EnemyHairStyle.Mohawk, HairColor.Red, EnemyTop.SpikedChainBandolier, DemonHorns.Bull),
                    Demon("Hollow", EnemyEyeColor.Orange, EnemySkinColor.PaleWhite, EnemyHairStyle.BaldingSpiky, HairColor.Charcoal, EnemyTop.None, DemonHorns.Gazelle),

                    Beast("Watcher", EnemyEyeColor.Purple, EnemySkinColor.Charcoal, EnemyHairStyle.Caterpillar, 6, 2),
                    Beast("Maw", EnemyEyeColor.Blue, EnemySkinColor.LightGray, EnemyHairStyle.None, 4, 1),
                    Beast("Abomination", EnemyEyeColor.Red, EnemySkinColor.Rust, EnemyHairStyle.Caterpillar, 8, 4),

                    Worm("Sandmaw", EnemySkinColor.WormSand, WormMaw.PetalJaws, false, 1.0f),
                    Worm("Lamprey", EnemySkinColor.WormBlood, WormMaw.LampreyRings, true, 0.95f),
                    Worm("Gnasher", EnemySkinColor.WormBruise, WormMaw.Mandibles, false, 1.1f),

                    Robot("Trooper", EnemyEyeColor.Red, EnemySkinColor.RobotSteel, RobotHead.Visor, RobotFrame.Trooper, EnemyWeapon.None, 1.0f),
                    Robot("Enforcer", EnemyEyeColor.Orange, EnemySkinColor.RobotGunmetal, RobotHead.MonoEye, RobotFrame.Heavy, EnemyWeapon.None, 1.12f),
                    Robot("Stalker", EnemyEyeColor.Cyan, EnemySkinColor.RobotChrome, RobotHead.SkullFaceplate, RobotFrame.Lean, EnemyWeapon.ArmBlade, 1.04f, true),
                };
            }
        }

        static EnemyAppearance BossBody(EnemyType t, string v, EnemyEyeColor eye, EnemySkinColor s, bool torn = false)
        {
            return new EnemyAppearance
            {
                type = t, size = EnemySize.Boss, variant = v, eyes = eye, skin = s, hairStyle = EnemyHairStyle.None, facialHair = FacialHairStyle.Shaved,
                top = EnemyTop.None, bottom = EnemyBottom.None, shoes = EnemyShoes.None, torn = torn, eyeCount = 2, mouthCount = 1,
            };
        }

        /// <summary>The five work-day-3 bosses, one variant each, in <see cref="BossKind"/> order (Prefabs/Enemy/Boss_&lt;Kind&gt;).</summary>
        public static EnemyAppearance[] BossPresets
        {
            get
            {
                EnemyAppearance beast = Beast("Colossal Tentacle Beast", EnemyEyeColor.Orange, EnemySkinColor.DarkGray, EnemyHairStyle.None, 8, 3);
                beast.size = EnemySize.Boss;
                EnemyAppearance worm = Worm("Colossal Worm", EnemySkinColor.WormBlood, WormMaw.LampreyRings, false, 1f);
                worm.size = EnemySize.Boss;
                return new[]
                {
                    beast,
                    worm,
                    BossBody(EnemyType.Werewolf, "Giant Werewolf", EnemyEyeColor.Yellow, EnemySkinColor.WerewolfFur, true),
                    BossBody(EnemyType.Bigfoot, "Bigfoot", EnemyEyeColor.Orange, EnemySkinColor.BigfootFur),
                    BossBody(EnemyType.Lizard, "Titan Lizard", EnemyEyeColor.Yellow, EnemySkinColor.LizardHide),
                };
            }
        }

        public static EnemyAppearance BossPreset(BossKind k) { return BossPresets[(int)k]; }
    }
}
