using System.Collections.Generic;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// The boss size class's rigs (LEV-61), drawn by Tools/EnemyArt/boss_parts.py at full world size (5-6.5 units):
    ///   Colossal Tentacle Beast  the beast rig (8 x 3-segment tentacles) on the "boss_beast" layout, its own rest pose
    ///   Colossal Worm            the worm chain with 9 ring segments, hooked tusks for jaws, a crater around its base
    ///   Giant Werewolf, Bigfoot  the crew skeleton with boss limbs; profile art (torso, head, legs, feet) and profile bone
    ///   Titan Lizard             offsets ("&lt;layout&gt;_side"); the lizard adds a 4-segment tail (TailRoot, Tail_1..4),
    ///                            its dorsal plates and their glow (Plates, PlatesGlow) and its breath (Breath)
    /// Every boss has an "Impact" bone on the ground for its heavy attack's shockwave. Effect bones (Impact, Breath,
    /// PlatesGlow) rest at scale 0; the boss clips scale them in.
    /// </summary>
    public static partial class EnemyLook
    {
        /// <summary>The Colossal Worm's ring segments (WormSeg_1..9).</summary>
        public const int BossWormSegments = 9;

        /// <summary>Rest angles of the Colossal Worm's rings, base to neck, and its head: a long S-curve rearing forward.</summary>
        public static readonly float[] BossWormRest = { 5f, 4f, 2f, -2f, -5f, -8f, -9f, -8f, -6f };
        public const float BossWormHeadRest = -8f;

        static readonly string[] BossWormChainNames = { "WormSeg_1", "WormSeg_2", "WormSeg_3", "WormSeg_4", "WormSeg_5", "WormSeg_6", "WormSeg_7", "WormSeg_8", "WormSeg_9", "WormHead" };

        /// <summary>Rest angles of the Colossal Tentacle Beast's tentacles: the legs splay wider than the regular beast's,
        /// the upper arms rear up and curl in over the body, the lower arms reach out and hook up (boss_parts.py
        /// BOSS_TENTACLE_REST).</summary>
        public static readonly Dictionary<string, float[]> BossTentacleRest = new Dictionary<string, float[]>
        {
            { "TLegA_L", new[] { -48f, 22f, 24f } }, { "TLegB_L", new[] { -20f, 14f, 20f } },
            { "TLegB_R", new[] { 20f, -14f, -20f } }, { "TLegA_R", new[] { 48f, -22f, -24f } },
            { "TArmA_L", new[] { -122f, -26f, -28f } }, { "TArmB_L", new[] { -82f, -20f, -32f } },
            { "TArmB_R", new[] { 82f, 20f, 32f } }, { "TArmA_R", new[] { 122f, 26f, 28f } },
        };

        /// <summary>The rest angles of a beast's tentacles for its size class.</summary>
        public static Dictionary<string, float[]> TentacleRestFor(EnemyAppearance a) { return a != null && a.IsBoss ? BossTentacleRest : TentacleRest; }

        /// <summary>The Titan Lizard's tail chain (Tail_1 hangs from TailRoot on the Hips) and its rest angles: it droops
        /// to the ground behind the lizard and curls back up at the tip.</summary>
        public static readonly string[] LizardTail = { "Tail_1", "Tail_2", "Tail_3", "Tail_4" };
        public static readonly float[] LizardTailRest = { 30f, 12f, -14f, -18f };

        /// <summary>Effect bones: at rest scale 0 (hidden); the boss clips scale them in.</summary>
        public static readonly string[] BossFxBones = { "Impact", "Breath", "PlatesGlow" };

        /// <summary>Soft effects (fire, dust) are stored at half scale with halved strokes (boss_parts.py FX_SCALE).</summary>
        public const float BossFxScale = 0.5f;

        /// <summary>World radius of the boss_impact shockwave ring at Impact scale 1 (the clips scale it to the heavy
        /// attack's radius: <see cref="ImpactScale"/>).</summary>
        public const float ImpactSpriteRadius = 0.75f;

        /// <summary>World length of the boss_lizard_breath cone, mouth to tip, at part scale 1.</summary>
        public const float BreathSpriteLength = 2.45f;

        /// <summary>Impact bone scale that spreads the shockwave ring to a world radius.</summary>
        public static float ImpactScale(float radius) { return radius / ImpactSpriteRadius; }

        /// <summary>The art prefix of a boss ("boss_beast", "boss_worm", "boss_werewolf", "boss_bigfoot", "boss_lizard").</summary>
        public static string BossPrefix(EnemyType t)
        {
            switch (t)
            {
                case EnemyType.TentacleBeast: return "boss_beast";
                case EnemyType.GiantWorm: return "boss_worm";
                case EnemyType.Werewolf: return "boss_werewolf";
                case EnemyType.Bigfoot: return "boss_bigfoot";
                default: return "boss_lizard";
            }
        }

        static void AddBossBones(List<string[]> b, EnemyType type)
        {
            b.Add(new[] { "Impact", "Visual" }); // on the ground, not bobbing with the body
            if (type != EnemyType.Lizard) return;
            b.Add(new[] { "TailRoot", "Hips" });
            b.Add(new[] { "Tail_1", "TailRoot" });
            for (int k = 2; k <= LizardTail.Length; k++) b.Add(new[] { LizardTail[k - 1], LizardTail[k - 2] });
            b.Add(new[] { "PlatesGlow", "Torso" });
            b.Add(new[] { "Breath", "Head" });
        }

        static void AddBossSlots(List<ExtraSlot> s, EnemyType type)
        {
            s.Add(new ExtraSlot("Impact", "Impact"));
            if (type != EnemyType.Lizard) return;
            foreach (string t in LizardTail) s.Add(new ExtraSlot(t, t));
            s.Add(new ExtraSlot("Plates", "Torso"));
            s.Add(new ExtraSlot("PlatesGlow", "PlatesGlow"));
            s.Add(new ExtraSlot("Breath", "Breath"));
        }

        /// <summary>Boss bone rest poses: the effect bones hidden, the lizard's tail drooping.</summary>
        static void ApplyBossBody(EnemyRig rig, EnemyAppearance a)
        {
            foreach (string fx in BossFxBones)
            {
                Transform t = rig.Bone(fx);
                if (t != null) t.localScale = Vector3.zero;
            }
            if (a.type != EnemyType.Lizard) return;
            Transform root = rig.Bone("TailRoot");
            if (root != null) root.localRotation = Quaternion.identity;
            for (int k = 0; k < LizardTail.Length; k++)
            {
                Transform t = rig.Bone(LizardTail[k]);
                if (t != null) t.localRotation = Quaternion.Euler(0f, 0f, LizardTailRest[k]);
            }
        }

        // ---------------------------------------------------------------- layering

        /// <summary>Sorting orders of the boss-only slots, or int.MinValue for the shared rules.</summary>
        static int BossOrder(string slot, CharacterDirection d, EnemyAppearance a)
        {
            bool back = CharacterLook.ViewOf(d) == HeadView.Back;
            switch (slot)
            {
                case "Impact": return -4;                                    // a ground decal, behind the aura
                case "Plates": return back ? 31 : 26;                        // over the back, behind the torso and head from the front
                case "PlatesGlow": return back ? 32 : 27;
                case "Breath": return back ? -1 : 60;                        // in front of everything, behind it moving away
                case "Hips": return a.type == EnemyType.Werewolf ? 25 : int.MinValue; // the shorts over the tops of the thighs
            }
            if (slot.StartsWith("Tail_")) return back ? 47 : 3;              // toward the camera seen from behind, else behind it all
            return int.MinValue;
        }

        /// <summary>The Colossal Worm's layering: as the regular worm's, with its nine rings below the head.</summary>
        static int BossWormOrder(string slot, CharacterDirection d)
        {
            bool back = CharacterLook.ViewOf(d) == HeadView.Back;
            switch (slot)
            {
                case "WormTail": return back ? 76 : 0;
                case "WormTailDirt": return back ? 77 : 1;
                case "WormMoundBack": return 2;
                case "WormHead": return 60;
                case "WormMaw": return 62;
                case "WormJawA":
                case "WormJawB": return back ? 58 : 64;
                case "WormMound": return 70;
            }
            int k;
            if (slot.StartsWith("WormSegOver_") && int.TryParse(slot.Substring(12), out k)) return 11 + 4 * k;
            if (slot.StartsWith("WormSeg_") && int.TryParse(slot.Substring(8), out k)) return 10 + 4 * k;
            return 10;
        }

        // ---------------------------------------------------------------- dressing

        static Sprite ProfileSprite(EnemyPartLibrary lib, string name, bool profile)
        {
            Sprite s = profile ? lib.Get(name + "_side") : null;
            return s != null ? s : lib.Get(name);
        }

        /// <summary>Giant Werewolf, Bigfoot, Titan Lizard: boss limbs on the crew skeleton. Facing / backing the camera the
        /// legs and feet are drawn front-on; on the diagonals and in profile they use their profile art (the werewolf's
        /// digitigrade legs, every boss's feet) and the profile joints; in profile the torso and head are profile art
        /// and the head juts forward (BossViewBones).</summary>
        static void DressBossBody(EnemyRig rig, EnemyAppearance a, EnemyPartLibrary lib, CharacterDirection d, Color skin, Color eye, System.Action<string, Sprite, Color> S)
        {
            HeadView v = CharacterLook.ViewOf(d);
            bool profileLegs = CharacterLook.HasFarLeg(d);
            string p = BossPrefix(a.type);
            Color white = Color.white;
            S("Neck", lib.Get(p + "_neck"), skin);
            foreach (string s in new[] { "_L", "_R" })
            {
                S("UpperArm" + s, lib.Get(p + "_upperarm"), skin);
                S("Forearm" + s, lib.Get(p + "_forearm"), skin);
                S("Hand" + s, lib.Get(p + "_hand"), skin);
                S("Thigh" + s, ProfileSprite(lib, p + "_thigh", profileLegs), skin);
                S("Shin" + s, ProfileSprite(lib, p + "_shin", profileLegs), skin);
                S("Foot" + s, ProfileSprite(lib, p + "_foot", profileLegs), skin);
            }
            S("Torso", ViewSprite(lib, p + "_torso", v), skin);
            S("Head", ViewSprite(lib, p + "_head", v), skin);

            // Eyes: a glowing almond (werewolf), small deep-set eyes (Bigfoot), a lidded slit (lizard). The right eye mirrors
            // the left facing the camera; in profile only the near eye shows.
            string eyeArt = a.type == EnemyType.Werewolf ? "boss_eye_glow" : a.type == EnemyType.Bigfoot ? "boss_eye_small" : "boss_eye_slit";
            Sprite eyeFront = lib.Get(eyeArt), eyeSide = lib.Get(eyeArt + "_side");
            if (eyeSide == null) eyeSide = eyeFront;
            S("Eye_L", v == HeadView.Front ? eyeFront : null, eye);
            S("Eye_R", v == HeadView.Back ? null : v == HeadView.Side ? eyeSide : eyeFront, eye);
            Transform el = rig.PartTransform("Eye_L"), er = rig.PartTransform("Eye_R");
            if (el != null) { el.localPosition = lib.Eye(p + ".L"); el.localScale = Vector3.one; }
            if (er != null)
            {
                er.localPosition = lib.Eye(p + (v == HeadView.Side ? ".Side" : ".R"));
                er.localScale = new Vector3(v == HeadView.Front ? -1f : 1f, 1f, 1f);
            }
            if (v != HeadView.Back)
            {
                if (a.type == EnemyType.Werewolf) S("Face", Exact(lib, "boss_werewolf_fangs", v), white);
                if (a.type == EnemyType.Lizard) S("Face", Exact(lib, "boss_lizard_teeth", v), white);
            }

            if (a.type == EnemyType.Werewolf)
            {
                S("Hips", lib.Get("boss_werewolf_hips"), white);           // torn denim shorts
                S("Armor", ViewSprite(lib, "boss_werewolf_rags", v), white); // the shredded shirt
            }
            if (a.type == EnemyType.Lizard)
            {
                for (int k = 1; k <= LizardTail.Length; k++) S(LizardTail[k - 1], lib.Get("boss_lizard_tail_" + k), skin);
                S("Plates", ViewSprite(lib, "boss_lizard_plates", v), white);
                S("PlatesGlow", ViewSprite(lib, "boss_lizard_plates_glow", v), white);
                S("Breath", lib.Get("boss_lizard_breath"), white);
                // The tail trails behind: full length in profile, foreshortened on the diagonals, mostly hidden behind the
                // body facing the camera (and over it, toward the camera, seen from behind).
                Transform root = rig.Bone("TailRoot");
                if (root != null) root.localScale = new Vector3(v == HeadView.Side ? 1f : profileLegs ? 0.75f : 0.4f, 1f, 1f);
                PlaceBreath(rig, d);
            }
            BossViewBones(rig, a, lib, d);
        }

        /// <summary>Profile joints from the "&lt;layout&gt;_side" layout: the head and neck (and the lizard's breath) in
        /// profile only, the shins and feet (the werewolf's digitigrade legs) on the diagonals too. Every other view gets
        /// the base layout's joints back.</summary>
        static void BossViewBones(EnemyRig rig, EnemyAppearance a, EnemyPartLibrary lib, CharacterDirection d)
        {
            string name = LayoutName(a);
            EnemyPartLibrary.Layout baseLayout = lib.GetLayout(name), side = lib.GetLayout(name + "_side");
            if (baseLayout == null || side == null) return;
            bool profile = CharacterLook.ViewOf(d) == HeadView.Side, profileLegs = CharacterLook.HasFarLeg(d);
            foreach (CharacterPartLibrary.BoneOffset o in side.bones)
            {
                Transform t = rig.Bone(o.name);
                if (t == null) continue;
                bool leg = o.name.StartsWith("Shin") || o.name.StartsWith("Foot");
                Vector2 at;
                if (leg ? profileLegs : profile) at = o.offset;
                else if (!baseLayout.TryGet(o.name, out at)) continue;
                t.localPosition = new Vector3(at.x, at.y, t.localPosition.z);
            }
        }

        /// <summary>Lays the lizard's breath cone along its facing for direction d. The cone lies on the ground in the world
        /// (BossDef.heavyRadius long), so in the picture it points along the screen direction of the facing and its length
        /// is foreshortened by the camera pitch (sin 40 = 0.64) toward / away from the camera. Rig space is screen space
        /// (the billboard keeps the card's proportions on screen); screen-left directions are mirrored by the rig.</summary>
        public static void PlaceBreath(EnemyRig rig, CharacterDirection d)
        {
            Transform t = rig.PartTransform("Breath");
            if (t == null) return;
            float angle, fore;
            BreathAim(d, out angle, out fore);
            float k = GameConfig.BossLizard.boss.heavyRadius / BreathSpriteLength;
            t.localRotation = Quaternion.Euler(0f, 0f, angle);
            t.localScale = new Vector3(k * fore, k, 1f);
        }

        /// <summary>The breath's screen angle (degrees, 0 = rig +x) and length foreshortening for a facing.</summary>
        public static void BreathAim(CharacterDirection d, out float angle, out float foreshorten)
        {
            const float pitchSin = 0.643f; // sin 40: how much of a ground length toward the camera shows on screen
            switch (d)
            {
                case CharacterDirection.Down: angle = -90f; foreshorten = pitchSin; return;
                case CharacterDirection.Up: angle = 90f; foreshorten = pitchSin; return;
                case CharacterDirection.DownRight:
                case CharacterDirection.DownLeft: angle = -Mathf.Atan2(pitchSin, 1f) * Mathf.Rad2Deg; foreshorten = Mathf.Sqrt(0.5f + 0.5f * pitchSin * pitchSin); return;
                case CharacterDirection.UpRight:
                case CharacterDirection.UpLeft: angle = Mathf.Atan2(pitchSin, 1f) * Mathf.Rad2Deg; foreshorten = Mathf.Sqrt(0.5f + 0.5f * pitchSin * pitchSin); return;
                default: angle = 0f; foreshorten = 1f; return;
            }
        }

        /// <summary>Colossal Tentacle Beast: the beast's dressing with the boss's body, tentacles and sockets.</summary>
        static void DressBossBeast(EnemyRig rig, EnemyAppearance a, EnemyPartLibrary lib, HeadView v, Color skin, Color eye, System.Action<string, Sprite, Color> S)
        {
            S("Torso", ViewSprite(lib, "boss_beast_body", v), skin);
            foreach (string t in Tentacles)
                for (int k = 1; k <= 3; k++) S(Segment(t, k), lib.Get(k == 1 ? "boss_tentacle_a" : k == 2 ? "boss_tentacle_b" : "boss_tentacle_c"), skin);
            for (int i = 0; i < MaxBeastEyes; i++)
                PlaceBeastFeature(rig, "BeastEye_" + (i + 1), i < a.eyeCount && i < lib.bossBeastEyes.Count ? lib.bossBeastEyes[i] : (Vector2?)null, v, lib.Get("boss_beast_eye"), eye, S, BossBeastSideShift);
            for (int i = 0; i < MaxBeastMouths; i++)
                PlaceBeastFeature(rig, "BeastMouth_" + (i + 1), i < a.mouthCount && i < lib.bossBeastMouths.Count ? lib.bossBeastMouths[i] : (Vector2?)null, v, lib.Get("boss_beast_mouth"), Color.white, S, BossBeastSideShift);
        }

        /// <summary>How far the Colossal Tentacle Beast's eyes and mouths shift toward its leading side in profile.</summary>
        const float BossBeastSideShift = 0.04f * 2.75f;

        /// <summary>Colossal Worm: the worm's dressing with nine rings, the boss head and four-ring maw, hooked tusks for jaws
        /// (ivory, fixed), the big breaching hump and the crater (fixed earth).</summary>
        static void DressBossWorm(EnemyRig rig, EnemyAppearance a, EnemyPartLibrary lib, HeadView v, Color flesh, System.Action<string, Sprite, Color> S)
        {
            Color white = Color.white;
            for (int k = 1; k <= BossWormSegments; k++)
            {
                S(WormSeg(k), lib.Get("boss_worm_seg_" + BossWormSegSize(k)), flesh);
                S(WormSegOver(k), null, white);
            }
            S("WormHead", ViewSprite(lib, "boss_worm_head", v), flesh);
            S("WormMaw", v == HeadView.Back ? null : Exact(lib, "boss_worm_maw", v), white);
            Sprite tusk = v == HeadView.Side ? lib.Get("boss_worm_jaw_side") : lib.Get("boss_worm_jaw");
            S("WormJawA", tusk, white);
            S("WormJawB", tusk, white);
            Transform ja = rig.Bone("WormJawA"), jb = rig.Bone("WormJawB");
            Transform pa = rig.PartTransform("WormJawA"), pb = rig.PartTransform("WormJawB");
            if (v == HeadView.Side)
            {
                if (ja != null) ja.localPosition = lib.Eye("boss_worm.JawSideUpper");
                if (jb != null) jb.localPosition = lib.Eye("boss_worm.JawSideLower");
                if (pb != null) pb.localScale = new Vector3(1f, -1f, 1f); // the lower tusk mirrors the upper
            }
            else
            {
                Vector2 h = lib.Eye("boss_worm.JawFront");
                if (ja != null) ja.localPosition = h;
                if (jb != null) jb.localPosition = new Vector3(-h.x, h.y, 0f);
                if (pb != null) pb.localScale = new Vector3(-1f, 1f, 1f); // the right tusk mirrors the left
            }
            if (pa != null) pa.localScale = Vector3.one;

            S("WormTail", lib.Get("boss_worm_tail"), flesh);
            S("WormTailDirt", lib.Get("boss_worm_tail_dirt"), white);
            Vector3 tail = v == HeadView.Side ? new Vector3(-1.4f, 0.04f, 0f) : v == HeadView.Back ? new Vector3(-0.8f, -0.1f, 0f) : new Vector3(-1.05f, 0.1f, 0f);
            foreach (string t in new[] { "WormTail", "WormTailDirt" })
            {
                Transform p = rig.PartTransform(t);
                if (p != null) p.localPosition = tail;
            }
            S("WormMoundBack", lib.Get("boss_worm_crater_back"), white);
            S("WormMound", lib.Get("boss_worm_crater"), white);
        }

        /// <summary>Ring art size of the Colossal Worm's segment k: thick at the base, thinner toward the neck.</summary>
        public static string BossWormSegSize(int k) { return k <= 3 ? "a" : k <= 6 ? "b" : "c"; }

        /// <summary>Boss auras: sized to the body (the backlight sprite is 1.1 x 1.31 units at scale 1).</summary>
        static void PlaceBossAura(Transform aura, EnemyType t)
        {
            switch (t)
            {
                case EnemyType.TentacleBeast: aura.localScale = new Vector3(4f, 3.6f, 1f); aura.localPosition = new Vector3(0f, 0.55f, 0f); break;
                case EnemyType.GiantWorm: aura.localScale = new Vector3(2.6f, 4.4f, 1f); aura.localPosition = new Vector3(0f, 0.45f, 0f); break;
                case EnemyType.Werewolf: aura.localScale = new Vector3(2.9f, 3.6f, 1f); aura.localPosition = new Vector3(0f, 0.35f, 0f); break;
                case EnemyType.Bigfoot: aura.localScale = new Vector3(3.1f, 4f, 1f); aura.localPosition = new Vector3(0f, 0.3f, 0f); break;
                default: aura.localScale = new Vector3(3.4f, 4.6f, 1f); aura.localPosition = new Vector3(0f, 0.35f, 0f); break;
            }
        }
    }
}
