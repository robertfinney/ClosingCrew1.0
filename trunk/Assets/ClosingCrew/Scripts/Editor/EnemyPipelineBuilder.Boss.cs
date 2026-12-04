using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace ClosingCrew.EditorTools
{
    /// <summary>
    /// The boss size class (LEV-61): the five work-day-3 bosses as first-class enemies.
    ///   Clips      Idle, Walk, Attack, HeavyCharge, HeavyAttack, Stunned, Death per boss ("Boss_&lt;Kind&gt;_&lt;State&gt;"):
    ///              Attack = EnemyStats.attackLockTime long with its hit at hitDelay; HeavyCharge and Stunned loop. Every
    ///              HeavyAttack shows its shockwave (Impact) or the lizard's spray and scorch; every Stunned carries the
    ///              stun cue (StunCue: dazed eyes and circling stars, LEV-71 D2).
    ///   Controller Boss.controller: the regular parameters (Speed, MoveSpeed, Attack, Dodge, Dead) plus HeavyCharge (bool),
    ///              HeavyAttack (trigger) and Stunned (bool), which the boss brain (Enemy.Boss.cs) sets; one override
    ///              controller per boss (Boss_&lt;Kind&gt;.overrideController). Bosses never dodge: their Dodge state plays Idle.
    ///   Prefabs    Prefabs/Enemy/Boss_&lt;Kind&gt;.prefab built at full size (5-6.5 units tall): collider, NavMeshAgent footprint
    ///              (EnemyController.navRadius / navHeight), aura, shadow and billboard probe sized with the body.
    /// </summary>
    public static partial class EnemyPipelineBuilder
    {
        public const string BossControllerPath = AnimDir + "/Boss.controller";
        public static readonly string[] BossStates = { "Idle", "Walk", "Attack", "HeavyCharge", "HeavyAttack", "Stunned", "Death" };

        /// <summary>Boss parts are big (2.5-3.5x a regular enemy's pixels): imported with high-quality compression instead of
        /// uncompressed so the five bosses' textures stay a reasonable share of a WebGL build's memory.</summary>
        public const TextureImporterCompression BossTextureCompression = TextureImporterCompression.CompressedHQ;

        static bool IsBossPart(string sprite) { return sprite.StartsWith("boss_"); }

        /// <summary>LEV-71 D16: the import max size of every boss part. boss_parts.py keeps every part within 2048 px (MAX_PX),
        /// so this never downsizes the source; it pins the limit instead of relying on the importer default.</summary>
        public const int BossMaxTextureSize = 2048;

        /// <summary>LEV-71 D16: boss effect sprites (name prefixes): soft gradients and glows, which band first under block
        /// compression, so they import uncompressed. They are small (the impact and breath are stored at half scale,
        /// EnemyLook.BossFxScale): together ~5 MB with the scorch wedge and the stun cue. The lizard's large full-scale
        /// throat and frill glows (boss_lizard_throat*, boss_lizard_frill*, ~15 MB uncompressed) stay CompressedHQ.</summary>
        public static readonly string[] BossEffectSprites = { "boss_impact", "boss_lizard_breath", "boss_lizard_scorch", "boss_stun_", "boss_eye_glow" };

        public static bool IsBossEffect(string sprite)
        {
            foreach (string p in BossEffectSprites)
                if (sprite.StartsWith(p)) return true;
            return false;
        }

        /// <summary>The compression a part sprite imports with: regular parts and boss effects uncompressed, other boss
        /// parts BossTextureCompression.</summary>
        public static TextureImporterCompression PartCompression(string sprite)
        {
            return IsBossPart(sprite) && !IsBossEffect(sprite) ? BossTextureCompression : TextureImporterCompression.Uncompressed;
        }

        public static string BossClipName(BossKind k, string state) { return "Boss_" + k + "_" + state; }
        public static string BossPrefabName(BossKind k) { return "Boss_" + k; }
        public static string BossPrefabPath(BossKind k) { return PrefabDir + "/" + BossPrefabName(k) + ".prefab"; }

        /// <summary>The shadow under each boss (boss_shadow is 3.3 units wide at scale 1), in BossKind order.</summary>
        static readonly float[] BossShadowScale = { 1.7f, 1.5f, 0.95f, 1.05f, 1.25f };

        // ---------------------------------------------------------------- clips + controllers

        static Dictionary<BossKind, RuntimeAnimatorController> BuildBossAnimations()
        {
            Dictionary<BossKind, AnimationClip[]> clips = new Dictionary<BossKind, AnimationClip[]>();
            foreach (BossKind k in (BossKind[])Enum.GetValues(typeof(BossKind)))
            {
                Dictionary<string, string> paths = PathsFor(EnemyLook.BonesFor(EnemyAppearance.BossPreset(k)));
                EnemyStats st = EnemyStats.ForBoss(k);
                switch (k)
                {
                    case BossKind.TentacleBeast: clips[k] = BeastBossClips(paths, st); break;
                    case BossKind.Worm: clips[k] = WormBossClips(paths, st); break;
                    case BossKind.Werewolf: clips[k] = WerewolfClips(paths, st); break;
                    case BossKind.Bigfoot: clips[k] = BigfootClips(paths, st); break;
                    default: clips[k] = LizardClips(paths, st); break;
                }
            }

            AnimationClip[] baseClips = clips[BossKind.TentacleBeast];
            AssetDatabase.DeleteAsset(BossControllerPath);
            AnimatorController ac = AnimatorController.CreateAnimatorControllerAtPath(BossControllerPath);
            ac.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ac.AddParameter(new AnimatorControllerParameter { name = "MoveSpeed", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
            ac.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            ac.AddParameter("Dodge", AnimatorControllerParameterType.Trigger);
            ac.AddParameter("Dead", AnimatorControllerParameterType.Bool);
            ac.AddParameter(Enemy.HeavyChargeParam, AnimatorControllerParameterType.Bool);
            ac.AddParameter(Enemy.HeavyAttackParam, AnimatorControllerParameterType.Trigger);
            ac.AddParameter(Enemy.StunnedParam, AnimatorControllerParameterType.Bool);
            AnimatorStateMachine sm = ac.layers[0].stateMachine;
            AnimatorState sIdle = State(sm, "Idle", baseClips[0], new Vector3(300, 0));
            AnimatorState sWalk = State(sm, "Walk", baseClips[1], new Vector3(550, 0));
            AnimatorState sAttack = State(sm, "Attack", baseClips[2], new Vector3(150, 200));
            AnimatorState sDodge = State(sm, "Dodge", baseClips[0], new Vector3(400, 200));     // bosses never dodge: Idle
            AnimatorState sDeath = State(sm, "Death", baseClips[6], new Vector3(650, 200));
            AnimatorState sCharge = State(sm, "HeavyCharge", baseClips[3], new Vector3(150, 400));
            AnimatorState sHeavy = State(sm, "HeavyAttack", baseClips[4], new Vector3(400, 400));
            AnimatorState sStun = State(sm, "Stunned", baseClips[5], new Vector3(650, 400));
            sm.defaultState = sIdle;
            sWalk.speedParameterActive = true;
            sWalk.speedParameter = "MoveSpeed";

            Link(sIdle, sWalk, 0.15f, t => t.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed"));
            Link(sWalk, sIdle, 0.15f, t => t.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed"));
            // Any State, in priority order: death, the heavy attack landing, the regular attack, a dodge.
            AnyState(sm, sDeath, "Dead", false, 0.1f);
            Link(sDeath, sIdle, 0.2f, t => t.AddCondition(AnimatorConditionMode.IfNot, 0f, "Dead"));
            AnyState(sm, sHeavy, Enemy.HeavyAttackParam, false, 0.04f);
            AnyState(sm, sAttack, "Attack", true, 0.05f);
            AnyState(sm, sDodge, "Dodge", false, 0.03f);
            foreach (AnimatorState s in new[] { sAttack, sDodge })
            {
                AnimatorStateTransition t = s.AddTransition(sIdle);
                t.hasExitTime = true;
                t.exitTime = 1f;
                t.duration = 0.08f;
            }
            // The charge: the boss rears up (or dives) over the crossfade, then holds its wind-up loop. It ends in the heavy
            // attack (the trigger, above), or back in Idle if the charge stops without one.
            foreach (AnimatorState s in new[] { sIdle, sWalk, sAttack, sStun })
                Link(s, sCharge, 0.3f, t => t.AddCondition(AnimatorConditionMode.If, 0f, Enemy.HeavyChargeParam));
            Link(sCharge, sIdle, 0.2f, t =>
            {
                t.AddCondition(AnimatorConditionMode.IfNot, 0f, Enemy.HeavyChargeParam);
                t.AddCondition(AnimatorConditionMode.IfNot, 0f, Enemy.StunnedParam);
            });
            // The heavy attack plays out in full, then the boss is stunned while Stunned holds.
            AnimatorStateTransition toStun = sHeavy.AddTransition(sStun);
            toStun.hasExitTime = true;
            toStun.exitTime = 1f;
            toStun.duration = 0.15f;
            toStun.AddCondition(AnimatorConditionMode.If, 0f, Enemy.StunnedParam);
            AnimatorStateTransition heavyDone = sHeavy.AddTransition(sIdle);
            heavyDone.hasExitTime = true;
            heavyDone.exitTime = 1f;
            heavyDone.duration = 0.15f;
            heavyDone.AddCondition(AnimatorConditionMode.IfNot, 0f, Enemy.StunnedParam);
            foreach (AnimatorState s in new[] { sIdle, sWalk, sAttack })   // a stun that starts without the landing (LAN join)
                Link(s, sStun, 0.2f, t => t.AddCondition(AnimatorConditionMode.If, 0f, Enemy.StunnedParam));
            Link(sStun, sIdle, 0.25f, t => t.AddCondition(AnimatorConditionMode.IfNot, 0f, Enemy.StunnedParam));
            EditorUtility.SetDirty(ac);

            Dictionary<BossKind, RuntimeAnimatorController> result = new Dictionary<BossKind, RuntimeAnimatorController>();
            foreach (BossKind k in (BossKind[])Enum.GetValues(typeof(BossKind)))
            {
                string path = AnimDir + "/" + BossPrefabName(k) + ".overrideController";
                AssetDatabase.DeleteAsset(path);
                AnimatorOverrideController oc = new AnimatorOverrideController(ac) { name = BossPrefabName(k) };
                AnimationClip[] own = clips[k];
                for (int i = 0; i < baseClips.Length; i++) oc[baseClips[i]] = own[i];
                AssetDatabase.CreateAsset(oc, path);
                result[k] = oc;
            }
            return result;
        }

        /// <summary>One boss's seven clips, in <see cref="BossStates"/> order.</summary>
        static AnimationClip[] BossClipSet(BossKind k, Dictionary<string, string> paths, Action<ClipBuilder> idle, Action<ClipBuilder> walk,
            Action<ClipBuilder> attack, Action<ClipBuilder> charge, Action<ClipBuilder> heavy, Action<ClipBuilder> stunned, Action<ClipBuilder> death)
        {
            return new[]
            {
                Clip(BossClipName(k, "Idle"), true, paths, idle),
                Clip(BossClipName(k, "Walk"), true, paths, walk),
                Clip(BossClipName(k, "Attack"), false, paths, attack),
                Clip(BossClipName(k, "HeavyCharge"), true, paths, charge),
                Clip(BossClipName(k, "HeavyAttack"), false, paths, heavy),
                Clip(BossClipName(k, "Stunned"), true, paths, stunned),
                Clip(BossClipName(k, "Death"), false, paths, death),
            };
        }

        /// <summary>The heavy attack's shockwave: the Impact ring bursts out to the attack's radius, holds, then is gone.</summary>
        static void ImpactBurst(ClipBuilder b, float at, float radius)
        {
            float s = EnemyLook.ImpactScale(radius);
            b.Scale("Impact", 0f, 0f, at, 0f, at + 0.04f, s * 0.6f, at + 0.2f, s, at + 0.42f, s * 1.05f, at + 0.45f, 0f);
        }

        /// <summary>A short tremble: value v jittering by +-amp at an even step through a loop of length len.</summary>
        static float[] Tremble(float len, float v, float amp, int n = 4)
        {
            float[] tv = new float[(n + 1) * 2];
            for (int i = 0; i <= n; i++)
            {
                tv[i * 2] = len * i / n;
                tv[i * 2 + 1] = i == n || i % 2 == 0 ? v : v + (i % 4 == 1 ? amp : -amp);
            }
            return tv;
        }

        /// <summary>Scale of the stun star ring (StunFx) while it shows: the stars are drawn at a crew member's scale.</summary>
        public const float StunFxScale = 1.6f;

        /// <summary>LEV-71 D2: the stun cue every Stunned clip carries, so "hit it now" reads in every facing: the dazed eyes
        /// (StunEyes) and the star ring (StunFx, at <see cref="StunFxScale"/>) shown for the whole loop, its four stars
        /// (StunStar1..4) circling a level ellipse about once a second, orbit = its half-width in StunFx units, the stars
        /// at the front of the ring (lower on screen) drawn larger. Only the Stunned clips key these bones, so everywhere
        /// else they are back at their hidden rest. The eyeless worm has no dazed eyes (dazedEyes false).</summary>
        static void StunCue(ClipBuilder b, float len, float orbit, bool dazedEyes = true)
        {
            b.Scale("StunFx", 0f, StunFxScale, len, StunFxScale);
            if (dazedEyes) b.Scale("StunEyes", 0f, 1f, len, 1f);
            int turns = Mathf.Max(1, Mathf.RoundToInt(len)), n = turns * 8;
            for (int s = 1; s <= EnemyLook.StunStars; s++)
            {
                float[] x = new float[(n + 1) * 2], y = new float[(n + 1) * 2], sc = new float[(n + 1) * 2];
                for (int i = 0; i <= n; i++)
                {
                    float a = 2f * Mathf.PI * ((float)i / n * turns + (s - 1f) / EnemyLook.StunStars);
                    x[i * 2] = y[i * 2] = sc[i * 2] = len * i / n;
                    x[i * 2 + 1] = Mathf.Cos(a) * orbit;
                    y[i * 2 + 1] = Mathf.Sin(a) * orbit * 0.32f;
                    sc[i * 2 + 1] = 1f - 0.25f * Mathf.Sin(a);
                }
                b.PosX(EnemyLook.StunStar(s), x).PosY(EnemyLook.StunStar(s), y).Scale(EnemyLook.StunStar(s), sc);
            }
        }

        // ---------------------------------------------------------------- Colossal Tentacle Beast

        static float BR(string t, int k) { return EnemyLook.BossTentacleRest[t][k - 1]; }

        /// <summary>Keys a tentacle's three segments to absolute angles at each time.</summary>
        static void Tentacle(ClipBuilder b, string t, float[] times, float[] s1, float[] s2, float[] s3)
        {
            float[][] segs = { s1, s2, s3 };
            for (int k = 0; k < 3; k++)
            {
                float[] tv = new float[times.Length * 2];
                for (int i = 0; i < times.Length; i++) { tv[i * 2] = times[i]; tv[i * 2 + 1] = segs[k][i]; }
                b.Rot(EnemyLook.Segment(t, k + 1), tv);
            }
        }

        /// <summary>A left tentacle's angles mirrored onto its right twin.</summary>
        static float[] M(float[] a) { float[] m = new float[a.Length]; for (int i = 0; i < a.Length; i++) m[i] = -a[i]; return m; }

        static float[] Fill(int n, float v) { float[] a = new float[n]; for (int i = 0; i < n; i++) a[i] = v; return a; }

        static AnimationClip[] BeastBossClips(Dictionary<string, string> paths, EnemyStats st)
        {
            string[] T = EnemyLook.Tentacles;
            float lock_ = st.attackLockTime, hit = st.hitDelay;
            return BossClipSet(BossKind.TentacleBeast, paths,
                b =>
                {
                    // the colossus heaves; its legs shift, its raised arms coil and sway
                    b.PosY("Bob", 0f, 0f, 1.2f, -0.04f, 2.4f, 0f).ScaleY("Torso", 0f, 1f, 1.2f, 1.03f, 2.4f, 1f).Rot("Torso", 0f, -1.5f, 1.2f, 1.5f, 2.4f, -1.5f);
                    for (int i = 0; i < T.Length; i++)
                    {
                        bool leg = EnemyLook.IsLegTentacle(T[i]);
                        for (int k = 1; k <= 3; k++) b.Wave(EnemyLook.Segment(T[i], k), 2.4f, BR(T[i], k), leg ? 2.5f : 6f + k * 3f, i * 0.9f + k * 0.8f);
                    }
                },
                b =>
                {
                    // four legs stride in pairs; the body rolls; the arms sway
                    b.PosY("Bob", 0f, 0f, 0.3f, 0.06f, 0.6f, 0f, 0.9f, 0.06f, 1.2f, 0f).Rot("Torso", 0f, -3f, 0.6f, 3f, 1.2f, -3f);
                    for (int i = 0; i < T.Length; i++)
                    {
                        bool leg = EnemyLook.IsLegTentacle(T[i]);
                        float phase = leg ? (i % 2 == 0 ? 0f : Mathf.PI) + (i >= 2 ? Mathf.PI * 0.5f : 0f) : i * 1.1f;
                        for (int k = 1; k <= 3; k++) b.Wave(EnemyLook.Segment(T[i], k), 1.2f, BR(T[i], k), leg ? 18f - k * 3f : 7f, phase + k * 0.9f);
                    }
                },
                b =>
                {
                    // tentacle lash: the two leading arms rear back, then whip down on the target (the hit at hitDelay)
                    float w = hit * 0.6f, f = hit + 0.15f;
                    b.Rot("Torso", 0f, 0f, w, 6f, hit, -10f, f, -4f, lock_, 0f).PosY("Bob", 0f, 0f, w, 0.06f, hit, -0.08f, lock_, 0f);
                    Tentacle(b, "TArmA_R", new[] { 0f, w, hit, f, lock_ }, new[] { BR("TArmA_R", 1), 165f, 60f, 48f, BR("TArmA_R", 1) },
                        new[] { BR("TArmA_R", 2), BR("TArmA_R", 2) + 30f, -20f, -10f, BR("TArmA_R", 2) }, new[] { BR("TArmA_R", 3), BR("TArmA_R", 3) + 30f, -30f, -14f, BR("TArmA_R", 3) });
                    Tentacle(b, "TArmB_R", new[] { 0f, w + 0.02f, hit + 0.03f, f + 0.03f, lock_ }, new[] { BR("TArmB_R", 1), 140f, 38f, 46f, BR("TArmB_R", 1) },
                        new[] { BR("TArmB_R", 2), BR("TArmB_R", 2) + 24f, -16f, -6f, BR("TArmB_R", 2) }, new[] { BR("TArmB_R", 3), BR("TArmB_R", 3) + 24f, -24f, -10f, BR("TArmB_R", 3) });
                    foreach (string t in new[] { "TArmA_L", "TArmB_L" })
                        b.Rot(EnemyLook.Segment(t, 1), 0f, BR(t, 1), w, BR(t, 1) - 14f, hit, BR(t, 1) + 10f, lock_, BR(t, 1));
                },
                b =>
                {
                    // tentacle storm wind-up (loop): the body rears up and swells, every arm rises straight up and trembles,
                    // the legs brace wide
                    const float L = 0.6f;
                    b.PosY("Bob", 0f, 0.25f, 0.3f, 0.27f, L, 0.25f).ScaleY("Torso", 0f, 1.08f, 0.3f, 1.1f, L, 1.08f).Rot("Torso", Tremble(L, 0f, 1.5f));
                    float[][] arm = { new[] { -178f, -12f, -16f }, new[] { -150f, -20f, -24f } };
                    for (int a = 0; a < 2; a++)
                    {
                        string l = a == 0 ? "TArmA_L" : "TArmB_L", r = a == 0 ? "TArmA_R" : "TArmB_R";
                        for (int k = 1; k <= 3; k++)
                        {
                            b.Rot(EnemyLook.Segment(l, k), Tremble(L, arm[a][k - 1], 3f + k));
                            b.Rot(EnemyLook.Segment(r, k), Tremble(L, -arm[a][k - 1], -(3f + k)));
                        }
                    }
                    foreach (string t in T)
                        if (EnemyLook.IsLegTentacle(t)) b.Rot(EnemyLook.Segment(t, 1), 0f, BR(t, 1) + (BR(t, 1) < 0f ? -8f : 8f), L, BR(t, 1) + (BR(t, 1) < 0f ? -8f : 8f));
                },
                b =>
                {
                    // tentacle storm: every arm slams down and out in a ring, the body drops and squashes, the shockwave
                    // spreads to the attack's radius; then it sags into the stun
                    float[] t = { 0f, 0.1f, 0.45f, 0.8f };
                    Tentacle(b, "TArmA_L", t, new[] { -178f, -42f, -40f, -25f }, new[] { -12f, 6f, 4f, 10f }, new[] { -16f, 10f, 8f, 14f });
                    Tentacle(b, "TArmA_R", t, new[] { 178f, 42f, 40f, 25f }, new[] { 12f, -6f, -4f, -10f }, new[] { 16f, -10f, -8f, -14f });
                    Tentacle(b, "TArmB_L", t, new[] { -150f, -62f, -60f, -45f }, new[] { -20f, 10f, 8f, 12f }, new[] { -24f, 12f, 10f, 16f });
                    Tentacle(b, "TArmB_R", t, new[] { 150f, 62f, 60f, 45f }, new[] { 20f, -10f, -8f, -12f }, new[] { 24f, -12f, -10f, -16f });
                    foreach (string l in T)
                    {
                        if (!EnemyLook.IsLegTentacle(l)) continue;
                        float s = BR(l, 1) < 0f ? -1f : 1f;
                        b.Rot(EnemyLook.Segment(l, 1), 0f, BR(l, 1) + s * 8f, 0.1f, BR(l, 1) + s * 14f, 0.8f, BR(l, 1) + s * 12f);
                    }
                    b.PosY("Bob", 0f, 0.25f, 0.1f, -0.35f, 0.45f, -0.3f, 0.8f, -0.3f).ScaleY("Torso", 0f, 1.08f, 0.1f, 0.86f, 0.3f, 0.95f, 0.8f, 0.92f);
                    ImpactBurst(b, 0.04f, GameConfig.BossTentacleBeast.boss.heavyRadius);
                },
                b =>
                {
                    // stunned (loop): slumped low, every arm hanging limp on the ground, legs splayed, swaying dazed; a
                    // spiral over each of its eight eyes and stars circling its crown (the ring held level against the sway)
                    const float L = 2f;
                    b.PosY("Bob", 0f, -0.3f, 1f, -0.34f, L, -0.3f).ScaleY("Torso", 0f, 0.92f, L, 0.92f).Rot("Torso", 0f, -3f, 1f, 3f, L, -3f);
                    b.Rot("StunFx", 0f, 3f, 1f, -3f, L, 3f);
                    StunCue(b, L, 1f);
                    float[][] arm = { new[] { -25f, 10f, 14f }, new[] { -45f, 12f, 16f } };
                    for (int a = 0; a < 2; a++)
                    {
                        string l = a == 0 ? "TArmA_L" : "TArmB_L", r = a == 0 ? "TArmA_R" : "TArmB_R";
                        for (int k = 1; k <= 3; k++)
                        {
                            b.Wave(EnemyLook.Segment(l, k), L, arm[a][k - 1], 3f, a + k * 0.7f);
                            b.Wave(EnemyLook.Segment(r, k), L, -arm[a][k - 1], -3f, a + k * 0.7f + 0.5f);
                        }
                    }
                    foreach (string l in T)
                        if (EnemyLook.IsLegTentacle(l)) b.Rot(EnemyLook.Segment(l, 1), 0f, BR(l, 1) + (BR(l, 1) < 0f ? -12f : 12f), L, BR(l, 1) + (BR(l, 1) < 0f ? -12f : 12f));
                },
                b =>
                {
                    // collapse: the body sinks to the ground, the legs splay flat, the arms flop down
                    b.PosY("Bob", 0f, 0f, 0.4f, -0.5f, 1f, -1f, 1.4f, -1f).Rot("Hips", 0f, 0f, 0.5f, -12f, 1.4f, -18f).ScaleY("Torso", 0f, 1f, 1.4f, 0.82f);
                    foreach (string t in T)
                    {
                        float s = BR(t, 1) < 0f ? -1f : 1f;
                        if (EnemyLook.IsLegTentacle(t))
                        {
                            b.Rot(EnemyLook.Segment(t, 1), 0f, BR(t, 1), 1.4f, BR(t, 1) + s * 55f);
                            b.Rot(EnemyLook.Segment(t, 2), 0f, BR(t, 2), 1.4f, BR(t, 2) + s * 15f);
                        }
                        else
                        {
                            bool upper = t.StartsWith("TArmA");
                            b.Rot(EnemyLook.Segment(t, 1), 0f, BR(t, 1), 0.5f, s * (upper ? 110f : 100f), 1.4f, s * (upper ? 70f : 95f));
                            b.Rot(EnemyLook.Segment(t, 2), 0f, BR(t, 2), 1.4f, -s * 15f);
                            b.Rot(EnemyLook.Segment(t, 3), 0f, BR(t, 3), 1.4f, -s * 15f);
                        }
                    }
                });
        }

        // ---------------------------------------------------------------- Colossal Worm

        /// <summary>Keys the Colossal Worm's nine rings and its head through rest + offset[k] at each time (10 offsets).</summary>
        static void BossWormPose(ClipBuilder b, float[] times, params float[][] offsets)
        {
            int n = EnemyLook.BossWormSegments;
            for (int k = 1; k <= n + 1; k++)
            {
                float rest = k <= n ? EnemyLook.BossWormRest[k - 1] : EnemyLook.BossWormHeadRest;
                float[] tv = new float[times.Length * 2];
                for (int i = 0; i < times.Length; i++)
                {
                    tv[i * 2] = times[i];
                    tv[i * 2 + 1] = rest + offsets[i][k - 1];
                }
                b.Rot(k <= n ? EnemyLook.WormSeg(k) : "WormHead", tv);
            }
        }

        /// <summary>Ring offsets f(k) for k = 1..9 plus the head offset (10 values).</summary>
        static float[] Rings(Func<int, float> f, float head)
        {
            float[] o = new float[EnemyLook.BossWormSegments + 1];
            for (int k = 1; k <= EnemyLook.BossWormSegments; k++) o[k - 1] = f(k);
            o[EnemyLook.BossWormSegments] = head;
            return o;
        }

        /// <summary>The offsets that straighten the column (every ring and the head at 0).</summary>
        static float[] Straight()
        {
            float[] o = new float[EnemyLook.BossWormSegments + 1];
            for (int k = 0; k < EnemyLook.BossWormSegments; k++) o[k] = -EnemyLook.BossWormRest[k];
            o[EnemyLook.BossWormSegments] = -EnemyLook.BossWormHeadRest;
            return o;
        }

        static AnimationClip[] WormBossClips(Dictionary<string, string> paths, EnemyStats st)
        {
            int n = EnemyLook.BossWormSegments;
            float lock_ = st.attackLockTime, hit = st.hitDelay;
            return BossClipSet(BossKind.Worm, paths,
                b =>
                {
                    b.PosY("Bob", 0f, 0f, 1.2f, -0.02f, 2.4f, 0f).ScaleY("WormMound", 0f, 1f, 1.2f, 1.02f, 2.4f, 1f).ScaleY("WormTail", 0f, 1f, 1.2f, 0.95f, 2.4f, 1f);
                    for (int k = 1; k <= n; k++) b.Wave(EnemyLook.WormSeg(k), 2.4f, EnemyLook.BossWormRest[k - 1], 1.6f + k * 0.4f, -k * 0.6f);
                    b.Wave("WormHead", 2.4f, EnemyLook.BossWormHeadRest, 4f, -(n + 1) * 0.6f);
                    b.Wave("WormJawA", 2.4f, EnemyLook.WormJawRest + 4f, 5f, 0f).Wave("WormJawB", 2.4f, -EnemyLook.WormJawRest - 4f, -5f, 0f);
                },
                b =>
                {
                    // burrowing along: the column sways, the crater and the breaching hump heave
                    b.PosY("Bob", 0f, 0f, 0.3f, 0.03f, 0.6f, 0f, 0.9f, 0.03f, 1.2f, 0f)
                        .ScaleY("WormMound", 0f, 1f, 0.3f, 1.08f, 0.6f, 1f, 0.9f, 1.08f, 1.2f, 1f)
                        .ScaleY("WormTail", 0f, 1.08f, 0.6f, 0.85f, 1.2f, 1.08f);
                    for (int k = 1; k <= n; k++) b.Wave(EnemyLook.WormSeg(k), 1.2f, EnemyLook.BossWormRest[k - 1], 5f + k * 0.8f, -k * 0.8f);
                    b.Wave("WormHead", 1.2f, EnemyLook.BossWormHeadRest - 3f, 7f, -(n + 1) * 0.8f);
                    b.Wave("WormJawA", 1.2f, EnemyLook.WormJawRest + 3f, 3f, 0f, 2).Wave("WormJawB", 1.2f, -EnemyLook.WormJawRest - 3f, -3f, 0f, 2);
                },
                b =>
                {
                    // lunging bite: rears back with the tusks spread, lunges down on the target (hitDelay), snaps shut
                    float w = hit * 0.66f, f = hit + 0.17f;
                    float[] t = { 0f, w, hit, f, lock_ };
                    BossWormPose(b, t, new float[n + 1], Rings(k => 4f + k, 14f), Rings(k => -(6f + k * 1.2f), -24f), Rings(k => -(3f + k * 0.6f), -10f), new float[n + 1]);
                    WormJaws(b, t, new[] { 0f, 34f, -8f, -2f, 0f });
                    b.PosY("Bob", 0f, 0f, w, -0.03f, hit, 0.06f, f, 0.03f, lock_, 0f).ScaleY("WormMound", 0f, 1f, hit, 1.06f, lock_, 1f);
                },
                b =>
                {
                    // eruption wind-up (loop): dived into its crater (the straightened column pulled down under the lip),
                    // the hump sunk, the broken earth churning. The head, maw and tusks are gone with it (LEV-71 D14: squashed
                    // flat they poked through the lip as a red-and-white sliver); only the churning crater shows.
                    const float L = 0.8f;
                    float[] straight = Straight();
                    BossWormPose(b, new[] { 0f, L }, straight, straight);
                    WormJaws(b, new[] { 0f, L }, new[] { -4f, -4f });
                    b.Scale("WormHead", 0f, 0f, L, 0f);
                    b.ScaleY("Bob", 0f, 0.1f, L, 0.1f).PosY("Bob", 0f, -0.12f, L, -0.12f)
                        .ScaleY("WormMound", 0f, 1.18f, 0.2f, 1.32f, 0.4f, 1.18f, 0.6f, 1.3f, L, 1.18f).ScaleX("WormMound", 0f, 1.06f, L, 1.06f)
                        .ScaleY("WormTail", 0f, 0.25f, L, 0.25f);
                },
                b =>
                {
                    // eruption: bursts up out of the ground at the target (the brain warps it there), maw to the sky, the
                    // earth thrown up in a ring; then it sags into the stun
                    float[] t = { 0f, 0.12f, 0.3f, 0.5f, 0.9f };
                    float[] straight = Straight();
                    float[] up = Straight();
                    up[n] = -EnemyLook.BossWormHeadRest + 20f;
                    BossWormPose(b, t, straight, up, Rings(k => 2f + k * 0.6f, 10f), Rings(k => -(1f + k * 0.4f), 0f), new float[n + 1]);
                    WormJaws(b, t, new[] { -4f, 40f, 30f, 10f, 0f });
                    b.Scale("WormHead", 0f, 0f, 0.05f, 0f, 0.12f, 1f, 0.9f, 1f); // the maw bursts out of the ground with the body
                    b.ScaleY("Bob", 0f, 0.1f, 0.12f, 1.14f, 0.3f, 0.94f, 0.5f, 1.03f, 0.9f, 1f).PosY("Bob", 0f, -0.12f, 0.12f, 0.08f, 0.3f, 0f, 0.9f, 0f)
                        .ScaleY("WormMound", 0f, 1.18f, 0.12f, 1.45f, 0.3f, 1.1f, 0.5f, 1f, 0.9f, 1f).ScaleX("WormMound", 0f, 1.06f, 0.3f, 1f, 0.9f, 1f)
                        .ScaleY("WormTail", 0f, 0.25f, 0.12f, 0.25f, 0.3f, 0.7f, 0.5f, 1f, 0.9f, 1f);
                    ImpactBurst(b, 0.04f, GameConfig.BossWorm.boss.heavyRadius);
                },
                b =>
                {
                    // stunned (loop): flopped over the crater lip, the head flat on the ground and the tusks splayed wide
                    // (LEV-71 D2: it read as its Attack pose), swaying; stars circle over its head
                    const float L = 2f;
                    float[] slump = Rings(k => -(1.2f + k * 1.6f), -58f);
                    float[] sway = Rings(k => -(1.2f + k * 1.6f) * 1.06f - 1f, -54f);
                    BossWormPose(b, new[] { 0f, 1f, L }, slump, sway, slump);
                    WormJaws(b, new[] { 0f, 1f, L }, new[] { 30f, 36f, 30f });
                    b.PosY("Bob", 0f, -0.08f, 1f, -0.1f, L, -0.08f);
                    StunCue(b, L, 0.8f, false);
                },
                b =>
                {
                    // recoils, then crashes down forward across the ground and lies there, the maw slack
                    float[] t = { 0f, 0.25f, 0.7f, 1f, 1.4f };
                    float[] fall = { -8f, -12f, -16f, -14f, -10f, -8f, -6f, -4f, -2f, -20f };
                    float[] bounce = new float[n + 1];
                    for (int i = 0; i <= n; i++) bounce[i] = fall[i] * 0.92f;
                    BossWormPose(b, t, new float[n + 1], Rings(k => 3f, 10f), fall, bounce, fall);
                    WormJaws(b, t, new[] { 0f, 22f, 12f, 18f, 16f });
                    b.PosY("Bob", 0f, 0f, 0.25f, 0.03f, 0.7f, -0.15f, 1f, -0.1f, 1.4f, -0.15f)
                        .ScaleY("WormMound", 0f, 1f, 0.7f, 1.12f, 1.4f, 1.05f).ScaleY("WormTail", 0f, 1f, 1.4f, 0.5f);
                });
        }

        // ---------------------------------------------------------------- the humanoid bosses
        // Rotations are authored the way they read in profile (+z swings a limb forward, toward the facing). Symmetric
        // poses (a crouch, both arms overhead) mirror L and R so they also read facing the camera; EnemyRig.DampLean
        // flattens the body lean facing / backing the camera (EnemyController.LeanFor).

        /// <summary>A humanoid death: the knees buckle and the waist folds, then the body topples forward and settles on
        /// the ground. drop = how far Bob falls (the hip height less half the body's thickness).</summary>
        static void BossFall(ClipBuilder b, float len, float drop)
        {
            float a = len * 0.15f, c = len * 0.38f, d = len * 0.62f, e = len * 0.8f;
            b.Rot("Hips", 0f, 0f, a, -8f, c, -50f, d, -88f, e, -92f, len, -90f)
                .PosY("Bob", 0f, 0f, a, -drop * 0.2f, c, -drop * 0.55f, d, -drop, e, -drop * 0.96f, len, -drop)
                .Rot("Torso", 0f, 0f, a, -14f, c, -10f, len, 0f)
                .Rot("Head", 0f, 0f, a, -16f, c, -8f, len, -10f)
                .Rot("UpperArm_R", 0f, 0f, a, 30f, c, 100f, d, 150f, len, 160f).Rot("UpperArm_L", 0f, 0f, a, -20f, c, 80f, d, 120f, len, 125f)
                .Rot("Forearm_R", 0f, 0f, c, 20f, len, 10f).Rot("Forearm_L", 0f, 0f, c, 26f, len, 18f)
                .Rot("Thigh_R", 0f, 0f, a, 40f, c, 30f, d, 10f, len, 8f).Rot("Shin_R", 0f, 0f, a, -70f, c, -40f, d, -12f, len, -8f)
                .Rot("Thigh_L", 0f, 0f, a, 26f, c, 16f, d, -4f, len, -6f).Rot("Shin_L", 0f, 0f, a, -54f, c, -26f, d, -6f, len, -4f);
        }

        static AnimationClip[] WerewolfClips(Dictionary<string, string> paths, EnemyStats st)
        {
            float lock_ = st.attackLockTime, hit = st.hitDelay;
            return BossClipSet(BossKind.Werewolf, paths,
                b => b
                    // hunched and panting, the head sniffing, the claws twitching, bow-legged on its toes
                    .PosY("Bob", 0f, -0.02f, 0.5f, -0.05f, 1f, -0.02f, 1.5f, -0.05f, 2f, -0.02f)
                    .Rot("Torso", 0f, -8f, 1f, -10f, 2f, -8f).ScaleY("Torso", 0f, 1f, 0.5f, 1.02f, 1f, 1f, 1.5f, 1.02f, 2f, 1f)
                    .Rot("Head", 0f, 8f, 0.6f, 3f, 1.2f, 10f, 2f, 8f)
                    .Rot("UpperArm_R", 0f, 8f, 1f, 11f, 2f, 8f).Rot("UpperArm_L", 0f, -8f, 1f, -11f, 2f, -8f)
                    .Rot("Forearm_R", 0f, 10f, 1f, 14f, 2f, 10f).Rot("Forearm_L", 0f, -10f, 1f, -14f, 2f, -10f)
                    .Rot("Hand_R", 0f, 0f, 0.7f, 8f, 1.4f, 0f, 2f, 0f).Rot("Hand_L", 0f, 0f, 0.9f, -8f, 1.6f, 0f, 2f, 0f)
                    .Rot("Thigh_R", 0f, 8f, 2f, 8f).Rot("Shin_R", 0f, -10f, 2f, -10f).Rot("Thigh_L", 0f, -8f, 2f, -8f).Rot("Shin_L", 0f, 10f, 2f, 10f),
                b => b
                    // a loping, ground-eating stride, arms swinging low
                    .Rot("Thigh_R", 0f, 30f, 0.2f, 0f, 0.4f, -26f, 0.6f, 0f, 0.8f, 30f)
                    .Rot("Thigh_L", 0f, -26f, 0.2f, 0f, 0.4f, 30f, 0.6f, 0f, 0.8f, -26f)
                    .Rot("Shin_R", 0f, -8f, 0.2f, -6f, 0.4f, -16f, 0.6f, -44f, 0.8f, -8f)
                    .Rot("Shin_L", 0f, -16f, 0.2f, -44f, 0.4f, -8f, 0.6f, -6f, 0.8f, -16f)
                    .Rot("UpperArm_R", 0f, -24f, 0.2f, 0f, 0.4f, 26f, 0.6f, 0f, 0.8f, -24f)
                    .Rot("UpperArm_L", 0f, 26f, 0.2f, 0f, 0.4f, -24f, 0.6f, 0f, 0.8f, 26f)
                    .Rot("Forearm_R", 0f, 14f, 0.4f, 26f, 0.8f, 14f).Rot("Forearm_L", 0f, 26f, 0.4f, 14f, 0.8f, 26f)
                    .Rot("Torso", 0f, -12f, 0.2f, -15f, 0.4f, -12f, 0.6f, -15f, 0.8f, -12f).Rot("Head", 0f, 10f, 0.4f, 6f, 0.8f, 10f)
                    .PosY("Bob", 0f, -0.04f, 0.2f, 0.05f, 0.4f, -0.04f, 0.6f, 0.05f, 0.8f, -0.04f),
                b =>
                {
                    // claw swipe: the right arm cocks back, then rakes forward and up across the target (hitDelay)
                    float w = hit * 0.45f, f = hit + 0.13f;
                    b.Rot("UpperArm_R", 0f, 8f, w, -60f, hit, 120f, f, 70f, lock_, 8f)
                        .Rot("Forearm_R", 0f, 10f, w, 60f, hit, -10f, f, 6f, lock_, 10f)
                        .Rot("Hand_R", 0f, 0f, w, 20f, hit, -20f, lock_, 0f)
                        .Rot("UpperArm_L", 0f, -8f, w, 30f, hit, -30f, lock_, -8f)
                        .Rot("Torso", 0f, -8f, w, 4f, hit, -22f, f, -14f, lock_, -8f).Rot("Head", 0f, 8f, w, 2f, hit, 14f, lock_, 8f)
                        .PosY("Bob", 0f, -0.02f, w, 0.03f, hit, -0.1f, lock_, -0.02f)
                        .Rot("Thigh_R", 0f, 8f, hit, 30f, lock_, 8f).Rot("Thigh_L", 0f, -8f, hit, -24f, lock_, -8f);
                },
                b =>
                {
                    // pounce wind-up (loop): a sprinter's coil (LEV-71 D9: it read like the landing): lower than the landing
                    // crouch, the body squashed and the head tucked, both arms pulled in and back past the hips, the whole
                    // body quivering hard
                    const float L = 0.5f;
                    b.PosY("Bob", Tremble(L, -0.62f, 0.04f)).ScaleY("Torso", Tremble(L, 0.9f, 0.015f)).Rot("Torso", Tremble(L, -22f, 3f))
                        .Rot("Head", 0f, -12f, L, -12f)
                        .Rot("Thigh_R", 0f, 55f, L, 55f).Rot("Shin_R", 0f, -95f, L, -95f).Rot("Foot_R", 0f, 40f, L, 40f)
                        .Rot("Thigh_L", 0f, -55f, L, -55f).Rot("Shin_L", 0f, 95f, L, 95f).Rot("Foot_L", 0f, -40f, L, -40f)
                        .Rot("UpperArm_R", Tremble(L, -50f, 4f)).Rot("UpperArm_L", Tremble(L, 30f, -4f))
                        .Rot("Forearm_R", 0f, -35f, L, -35f).Rot("Forearm_L", 0f, 35f, L, 35f);
                },
                b =>
                {
                    // pounce landing (the brain warps it to the landing point): drops out of the air claws first, crashes
                    // down with both arms thrown forward and wide and the claws planted on the ground either side (LEV-71
                    // D9: distinct from the coiled charge), the shockwave spreads; then it sags into the stun
                    b.PosY("Bob", 0f, 1f, 0.1f, -0.5f, 0.35f, -0.3f, 0.7f, -0.15f)
                        .Rot("Torso", 0f, -10f, 0.1f, -26f, 0.35f, -22f, 0.7f, -24f).Rot("Head", 0f, 20f, 0.1f, 10f, 0.7f, -4f)
                        .Rot("UpperArm_R", 0f, 140f, 0.1f, 45f, 0.35f, 40f, 0.7f, 30f).Rot("UpperArm_L", 0f, -140f, 0.1f, -45f, 0.35f, -40f, 0.7f, -30f)
                        .Rot("Forearm_R", 0f, -20f, 0.1f, 20f, 0.7f, 16f).Rot("Forearm_L", 0f, 20f, 0.1f, -20f, 0.7f, -16f)
                        .Rot("Thigh_R", 0f, 60f, 0.1f, 50f, 0.35f, 36f, 0.7f, 18f).Rot("Shin_R", 0f, -90f, 0.1f, -85f, 0.35f, -60f, 0.7f, -26f)
                        .Rot("Thigh_L", 0f, -60f, 0.1f, -50f, 0.35f, -36f, 0.7f, -18f).Rot("Shin_L", 0f, 90f, 0.1f, 85f, 0.35f, 60f, 0.7f, 26f);
                    ImpactBurst(b, 0.06f, GameConfig.BossWerewolf.boss.heavyRadius);
                },
                b =>
                {
                    // stunned (loop): slumped forward, head hanging, arms dangling, knees sagging, swaying; the torso sags
                    // (ScaleY: the slump shows facing the camera too), dazed eyes, stars circling its head, the ring held
                    // level against the lean (LEV-71 D2)
                    const float L = 1.6f;
                    b.ScaleY("Torso", 0f, 0.9f, 0.8f, 0.87f, L, 0.9f).Rot("StunFx", 0f, 24f, 0.8f, 30f, L, 24f);
                    StunCue(b, L, 0.75f);
                    b.PosY("Bob", 0f, -0.15f, 0.8f, -0.19f, L, -0.15f).Rot("Torso", 0f, -24f, 0.8f, -30f, L, -24f).Rot("Head", 0f, -25f, 0.8f, -16f, L, -25f)
                        .Rot("UpperArm_R", 0f, 6f, 0.8f, 2f, L, 6f).Rot("UpperArm_L", 0f, -6f, 0.8f, -2f, L, -6f)
                        .Rot("Forearm_R", 0f, 0f, L, 0f).Rot("Forearm_L", 0f, 0f, L, 0f)
                        .Rot("Thigh_R", 0f, 18f, L, 18f).Rot("Shin_R", 0f, -26f, L, -26f).Rot("Thigh_L", 0f, -18f, L, -18f).Rot("Shin_L", 0f, 26f, L, 26f);
                },
                b => BossFall(b, 1.2f, 1.7f));
        }

        static AnimationClip[] BigfootClips(Dictionary<string, string> paths, EnemyStats st)
        {
            float lock_ = st.attackLockTime, hit = st.hitDelay;
            return BossClipSet(BossKind.Bigfoot, paths,
                b => b
                    // stooped, chest heaving, the long arms swinging a little, head turning
                    .PosY("Bob", 0f, 0f, 1.2f, -0.03f, 2.4f, 0f)
                    .Rot("Torso", 0f, -6f, 1.2f, -8f, 2.4f, -6f).ScaleY("Torso", 0f, 1f, 1.2f, 1.025f, 2.4f, 1f)
                    .Rot("Head", 0f, 6f, 0.8f, 10f, 1.6f, 2f, 2.4f, 6f)
                    .Rot("UpperArm_R", 0f, 4f, 1.2f, 7f, 2.4f, 4f).Rot("UpperArm_L", 0f, -4f, 1.2f, -7f, 2.4f, -4f)
                    .Rot("Forearm_R", 0f, 6f, 2.4f, 6f).Rot("Forearm_L", 0f, -6f, 2.4f, -6f),
                b => b
                    // a heavy plod, the arms swinging long, the body rocking
                    .Rot("Thigh_R", 0f, 22f, 0.275f, 0f, 0.55f, -18f, 0.825f, 0f, 1.1f, 22f)
                    .Rot("Thigh_L", 0f, -18f, 0.275f, 0f, 0.55f, 22f, 0.825f, 0f, 1.1f, -18f)
                    .Rot("Shin_R", 0f, -6f, 0.275f, -4f, 0.55f, -10f, 0.825f, -34f, 1.1f, -6f)
                    .Rot("Shin_L", 0f, -10f, 0.275f, -34f, 0.55f, -6f, 0.825f, -4f, 1.1f, -10f)
                    .Rot("UpperArm_R", 0f, -20f, 0.55f, 20f, 1.1f, -20f).Rot("UpperArm_L", 0f, 20f, 0.55f, -20f, 1.1f, 20f)
                    .Rot("Forearm_R", 0f, 8f, 0.55f, 16f, 1.1f, 8f).Rot("Forearm_L", 0f, 16f, 0.55f, 8f, 1.1f, 16f)
                    .Rot("Torso", 0f, -8f, 0.275f, -11f, 0.55f, -8f, 0.825f, -11f, 1.1f, -8f)
                    .PosY("Bob", 0f, -0.03f, 0.275f, 0.04f, 0.55f, -0.03f, 0.825f, 0.04f, 1.1f, -0.03f),
                b =>
                {
                    // haymaker: winds the right arm far back, then swings it round into the target (hitDelay)
                    float w = hit * 0.6f, f = hit + 0.2f;
                    b.Rot("UpperArm_R", 0f, 4f, w, -70f, hit, 100f, f, 60f, lock_, 4f)
                        .Rot("Forearm_R", 0f, 6f, w, 40f, hit, -5f, f, 10f, lock_, 6f)
                        .Rot("UpperArm_L", 0f, -4f, w, 24f, hit, -30f, lock_, -4f)
                        .Rot("Torso", 0f, -6f, w, 10f, hit, -18f, f, -12f, lock_, -6f).Rot("Head", 0f, 6f, w, 0f, hit, 10f, lock_, 6f)
                        .PosY("Bob", 0f, 0f, w, 0.04f, hit, -0.12f, lock_, 0f)
                        .Rot("Thigh_R", 0f, 0f, hit, 22f, lock_, 0f).Rot("Thigh_L", 0f, 0f, hit, -18f, lock_, 0f);
                },
                b =>
                {
                    // ground pound wind-up (loop): rears up with both fists high overhead, roaring at the sky, trembling
                    const float L = 0.6f;
                    b.PosY("Bob", 0f, 0.08f, L, 0.08f).Rot("Torso", Tremble(L, 10f, 1.5f)).Rot("Head", 0f, 12f, L, 12f)
                        .Rot("UpperArm_R", Tremble(L, 165f, 3f)).Rot("UpperArm_L", Tremble(L, -165f, -3f))
                        .Rot("Forearm_R", 0f, 40f, L, 40f).Rot("Forearm_L", 0f, -40f, L, -40f)
                        .Rot("Thigh_R", 0f, 8f, L, 8f).Rot("Thigh_L", 0f, -8f, L, -8f);
                },
                b =>
                {
                    // ground pound: both fists slam the ground, it hunches into the blow, the shockwave spreads
                    b.PosY("Bob", 0f, 0.08f, 0.1f, -0.45f, 0.4f, -0.4f, 0.8f, -0.3f)
                        .Rot("Torso", 0f, 10f, 0.1f, -30f, 0.4f, -28f, 0.8f, -22f).Rot("Head", 0f, 12f, 0.1f, -10f, 0.8f, -18f)
                        .Rot("UpperArm_R", 0f, 165f, 0.1f, 25f, 0.4f, 22f, 0.8f, 6f).Rot("UpperArm_L", 0f, -165f, 0.1f, -25f, 0.4f, -22f, 0.8f, -6f)
                        .Rot("Forearm_R", 0f, 40f, 0.1f, 0f, 0.8f, 2f).Rot("Forearm_L", 0f, -40f, 0.1f, 0f, 0.8f, -2f)
                        .Rot("Thigh_R", 0f, 8f, 0.1f, 30f, 0.8f, 20f).Rot("Shin_R", 0f, 0f, 0.1f, -50f, 0.8f, -30f)
                        .Rot("Thigh_L", 0f, -8f, 0.1f, -30f, 0.8f, -20f).Rot("Shin_L", 0f, 0f, 0.1f, 50f, 0.8f, 30f);
                    ImpactBurst(b, 0.06f, GameConfig.BossBigfoot.boss.heavyRadius);
                },
                b =>
                {
                    // stunned (loop): sagging on bent knees, head lolling, arms hanging to the ground; the torso sags, dazed
                    // eyes, stars circling its head (LEV-71 D2)
                    const float L = 1.8f;
                    b.ScaleY("Torso", 0f, 0.9f, 0.9f, 0.87f, L, 0.9f).Rot("StunFx", 0f, 22f, 0.9f, 28f, L, 22f);
                    StunCue(b, L, 0.8f);
                    b.PosY("Bob", 0f, -0.3f, 0.9f, -0.34f, L, -0.3f).Rot("Torso", 0f, -22f, 0.9f, -28f, L, -22f).Rot("Head", 0f, -20f, 0.6f, -12f, 1.2f, -26f, L, -20f)
                        .Rot("UpperArm_R", 0f, 4f, 0.9f, 0f, L, 4f).Rot("UpperArm_L", 0f, -4f, 0.9f, 0f, L, -4f)
                        .Rot("Forearm_R", 0f, 0f, L, 0f).Rot("Forearm_L", 0f, 0f, L, 0f)
                        .Rot("Thigh_R", 0f, 20f, L, 20f).Rot("Shin_R", 0f, -30f, L, -30f).Rot("Thigh_L", 0f, -20f, L, -20f).Rot("Shin_L", 0f, 30f, L, 30f);
                },
                b => BossFall(b, 1.4f, 1.3f));
        }

        static AnimationClip[] LizardClips(Dictionary<string, string> paths, EnemyStats st)
        {
            float lock_ = st.attackLockTime, hit = st.hitDelay;
            float[] tail = EnemyLook.LizardTailRest;
            Action<ClipBuilder, float, float, float> tailSway = (b, len, amp, phase) =>
            {
                for (int k = 0; k < tail.Length; k++) b.Wave(EnemyLook.LizardTail[k], len, tail[k], amp * (0.6f + 0.25f * k), phase - k * 0.7f);
            };
            return BossClipSet(BossKind.Lizard, paths,
                b =>
                {
                    // breathing, the head scanning, the tail sweeping slowly behind it
                    b.PosY("Bob", 0f, 0f, 1.3f, -0.03f, 2.6f, 0f).ScaleY("Torso", 0f, 1f, 1.3f, 1.02f, 2.6f, 1f)
                        .Rot("Head", 0f, 0f, 0.9f, 5f, 1.8f, -4f, 2.6f, 0f).Rot("Torso", 0f, -3f, 1.3f, -5f, 2.6f, -3f)
                        .Rot("UpperArm_R", 0f, 6f, 1.3f, 9f, 2.6f, 6f).Rot("UpperArm_L", 0f, -6f, 1.3f, -9f, 2.6f, -6f)
                        .Rot("Forearm_R", 0f, 14f, 2.6f, 14f).Rot("Forearm_L", 0f, -14f, 2.6f, -14f);
                    tailSway(b, 2.6f, 4f, 0f);
                },
                b =>
                {
                    // heavy stomping steps (the body dips on each footfall), the tail swinging for balance
                    b.Rot("Thigh_R", 0f, 18f, 0.325f, 0f, 0.65f, -16f, 0.975f, 0f, 1.3f, 18f)
                        .Rot("Thigh_L", 0f, -16f, 0.325f, 0f, 0.65f, 18f, 0.975f, 0f, 1.3f, -16f)
                        .Rot("Shin_R", 0f, -6f, 0.325f, -4f, 0.65f, -8f, 0.975f, -30f, 1.3f, -6f)
                        .Rot("Shin_L", 0f, -8f, 0.325f, -30f, 0.65f, -6f, 0.975f, -4f, 1.3f, -8f)
                        .Rot("UpperArm_R", 0f, -8f, 0.65f, 12f, 1.3f, -8f).Rot("UpperArm_L", 0f, 12f, 0.65f, -8f, 1.3f, 12f)
                        .Rot("Torso", 0f, -6f, 0.325f, -9f, 0.65f, -6f, 0.975f, -9f, 1.3f, -6f)
                        .PosY("Bob", 0f, -0.07f, 0.16f, 0.02f, 0.325f, 0f, 0.65f, -0.07f, 0.81f, 0.02f, 0.975f, 0f, 1.3f, -0.07f);
                    tailSway(b, 1.3f, 8f, 0f);
                },
                b =>
                {
                    // tail sweep: twists away raising the tail high, then lashes it down and round (hitDelay), claws out
                    float w = hit * 0.64f, f = hit + 0.1f;
                    b.Rot("Torso", 0f, -3f, w, 10f, hit, -12f, f, -8f, lock_, -3f).Rot("Hips", 0f, 0f, w, 8f, hit, -8f, lock_, 0f)
                        .Rot("Head", 0f, 0f, w, 8f, hit, -6f, lock_, 0f)
                        .Rot("UpperArm_R", 0f, 6f, w, -20f, hit, 50f, lock_, 6f).Rot("Forearm_R", 0f, 14f, hit, -6f, lock_, 14f)
                        .Rot("Tail_1", 0f, tail[0], w, -15f, hit, 55f, f, 48f, lock_, tail[0])
                        .Rot("Tail_2", 0f, tail[1], w + 0.05f, -10f, hit + 0.05f, 30f, lock_, tail[1])
                        .Rot("Tail_3", 0f, tail[2], w + 0.1f, -30f, hit + 0.07f, 20f, lock_, tail[2])
                        .Rot("Tail_4", 0f, tail[3], w + 0.15f, -40f, hit + 0.11f, 25f, lock_, tail[3])
                        .PosY("Bob", 0f, 0f, w, 0.04f, hit, -0.08f, lock_, 0f);
                },
                b =>
                {
                    // spray wind-up (loop): the tell is in front (LEV-71 D3): it pulls its head back and up, the throat sac
                    // swells and pulses, glowing through the cracks, the frill flares out and lights up, the arms spread and
                    // the tail lifts higher
                    const float L = 0.6f;
                    b.PosY("Bob", 0f, 0.06f, L, 0.06f).Rot("Torso", Tremble(L, 6f, 1.5f)).Rot("Neck", 0f, 6f, L, 6f).Rot("Head", 0f, 14f, L, 14f)
                        .Rot("UpperArm_R", 0f, 35f, L, 35f).Rot("UpperArm_L", 0f, -35f, L, -35f)
                        .Rot("Forearm_R", 0f, 30f, L, 30f).Rot("Forearm_L", 0f, -30f, L, -30f)
                        .Rot("Tail_1", 0f, tail[0] - 8f, L, tail[0] - 8f)
                        .Scale("ThroatGlow", 0f, 0.95f, 0.15f, 1.12f, 0.3f, 0.95f, 0.45f, 1.12f, L, 0.95f)
                        .Scale("FrillGlow", Tremble(L, 1f, 0.04f));
                },
                b =>
                {
                    // the spray: thrusts its head forward and spits a fan of burning sap blobs that lands on the cone (the
                    // spray is aimed at the cone's far ground edge every frame, EnemyRig.AimBreath), the ground scorching
                    // under it (Scorch, LEV-71 D4); the throat empties and the frill folds as it pours out; then it sags
                    // into the stun
                    b.PosY("Bob", 0f, 0.06f, 0.08f, 0f, 1f, -0.1f)
                        .Rot("Torso", 0f, 6f, 0.08f, -10f, 0.8f, -8f, 1f, -10f).Rot("Neck", 0f, 6f, 0.08f, -6f, 1f, -4f).Rot("Head", 0f, 14f, 0.08f, -8f, 0.8f, -6f, 1f, -14f)
                        .Rot("UpperArm_R", 0f, 35f, 0.08f, 20f, 1f, 8f).Rot("UpperArm_L", 0f, -35f, 0.08f, -20f, 1f, -8f)
                        .Scale("Breath", 0f, 0f, 0.06f, 1f, 0.25f, 0.92f, 0.45f, 1.05f, 0.65f, 0.95f, 0.75f, 1f, 0.95f, 0f, 1f, 0f)
                        .Scale("Scorch", 0f, 0f, 0.06f, 0f, 0.14f, 1f, 0.9f, 1f, 1f, 0f)
                        .Scale("ThroatGlow", 0f, 1.12f, 0.3f, 0.9f, 0.7f, 0.5f, 0.95f, 0f, 1f, 0f)
                        .Scale("FrillGlow", 0f, 1f, 0.5f, 0.9f, 0.95f, 0f, 1f, 0f);
                },
                b =>
                {
                    // stunned (loop): slumped, snout hanging to the ground, the tail dropped limp to the ground, the torso
                    // sagging; dazed eyes, stars circling its head, the ring held level against the lean (LEV-71 D2)
                    const float L = 1.8f;
                    b.ScaleY("Torso", 0f, 0.92f, 0.9f, 0.89f, L, 0.92f).Rot("StunFx", 0f, 18f, 0.9f, 21f, L, 18f);
                    StunCue(b, L, 0.8f);
                    b.PosY("Bob", 0f, -0.2f, 0.9f, -0.24f, L, -0.2f).Rot("Torso", 0f, -12f, 0.9f, -15f, L, -12f).Rot("Neck", 0f, -6f, L, -6f)
                        .Rot("Head", 0f, -25f, 0.9f, -18f, L, -25f)
                        .Rot("UpperArm_R", 0f, 4f, L, 4f).Rot("UpperArm_L", 0f, -4f, L, -4f)
                        .Rot("Thigh_R", 0f, 18f, L, 18f).Rot("Shin_R", 0f, -28f, L, -28f).Rot("Thigh_L", 0f, -18f, L, -18f).Rot("Shin_L", 0f, 28f, L, 28f)
                        .Rot("Tail_1", 0f, 44f, L, 44f).Rot("Tail_2", 0f, 18f, L, 18f).Rot("Tail_3", 0f, 0f, L, 0f).Rot("Tail_4", 0f, 0f, L, 0f);
                },
                b =>
                {
                    BossFall(b, 1.5f, 1.85f);
                    b.Rot("Tail_1", 0f, tail[0], 1.5f, 10f).Rot("Tail_3", 0f, tail[2], 1.5f, 0f).Rot("Tail_4", 0f, tail[3], 1.5f, 0f);
                });
        }

        // ---------------------------------------------------------------- the boss prefab

        public static GameObject BuildBossPrefab(BossKind kind, EnemyAppearance look, EnemyPartLibrary lib, RuntimeAnimatorController controller)
        {
            EnemyStats stats = EnemyStats.ForBoss(kind);
            float height = EnemyAppearance.BossHeight(kind), radius = EnemyAppearance.BossRadius(kind);
            GameObject root = new GameObject(BossPrefabName(kind));
            CharacterController cc = root.AddComponent<CharacterController>();
            cc.center = new Vector3(0f, height / 2f, 0f);
            cc.height = height;
            cc.radius = radius;
            cc.stepOffset = 0.4f;
            cc.minMoveDistance = 0f;
            Health health = root.AddComponent<Health>();
            health.team = Team.Enemy;
            health.Init(stats.maxHealth);

            GameObject shadow = Child("Shadow", root.transform);
            shadow.transform.localPosition = new Vector3(0f, 0.01f, 0f);
            shadow.transform.localRotation = Quaternion.Euler(90f, 45f, 0f);
            shadow.transform.localScale = Vector3.one * BossShadowScale[(int)kind];
            SpriteRenderer sr = shadow.AddComponent<SpriteRenderer>();
            sr.sprite = lib.Get("boss_shadow");
            sr.sortingOrder = -10;

            Animator animator;
            EnemyRig rig = BuildRig(root, look, lib, controller, out animator);
            CharacterBillboard billboard = rig.GetComponent<CharacterBillboard>();
            billboard.probeHalfWidth = radius;   // the card is as wide as the body
            billboard.depthBias = 1.2f;

            EnemyController ec = root.AddComponent<EnemyController>();
            ec.rig = rig;
            ec.animator = animator;
            ec.health = health;
            ec.enemyType = look.type;
            ec.size = EnemySize.Boss;
            ec.stats = stats;
            ec.mode = EnemyController.ControlMode.AI;
            ec.neverDodges = true;
            ec.navRadius = radius;
            ec.navHeight = height;

            foreach (CrewMemberInput crew in root.GetComponentsInChildren<CrewMemberInput>(true)) UnityEngine.Object.DestroyImmediate(crew);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, BossPrefabPath(kind));
            UnityEngine.Object.DestroyImmediate(root);
            return prefab;
        }

        // ---------------------------------------------------------------- review scene: the boss row

        /// <summary>Distance between bosses in the review row, and the row's depth behind the regular grid.</summary>
        public const float BossSpacing = 9f, BossRowBehind = 8f;

        /// <summary>Position of boss k in the review scene: one row behind the regular grid (so a 6.5-unit body never hides
        /// the smaller enemies), spaced so each boss and its scale crew member fill the review camera.</summary>
        public static Vector3 BossGridPosition(int k)
        {
            Vector3 right = Quaternion.Euler(0f, 45f, 0f) * Vector3.right;
            Vector3 fwd = Quaternion.Euler(0f, 45f, 0f) * Vector3.forward;
            return right * ((k - 2) * BossSpacing) + fwd * ((ReviewRows - 1) / 2f * 2.6f + BossRowBehind);
        }

        /// <summary>The bosses (selectable after the 21 regular enemies, Tab), each with a generated crew member standing
        /// beside it for scale.</summary>
        static void AddBossRow(EnemyReviewDirector director, List<GameObject> bosses, Material strip)
        {
            Vector3 right = Quaternion.Euler(0f, 45f, 0f) * Vector3.right;
            GameObject row = GameObject.CreatePrimitive(PrimitiveType.Cube);
            row.name = "Row - Bosses";
            UnityEngine.Object.DestroyImmediate(row.GetComponent<Collider>());
            row.transform.position = BossGridPosition(2) + Vector3.up * 0.005f;
            row.transform.rotation = Quaternion.Euler(0f, 45f, 0f);
            row.transform.localScale = new Vector3(BossSpacing * bosses.Count + 2f, 0.01f, 7f);
            row.GetComponent<MeshRenderer>().sharedMaterial = strip;

            GameObject crewPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterPipelineBuilder.PrefabDir + "/Character1.prefab");
            for (int k = 0; k < bosses.Count; k++)
            {
                GameObject e = (GameObject)PrefabUtility.InstantiatePrefab(bosses[k]);
                e.transform.position = BossGridPosition(k);
                EnemyController ec = e.GetComponent<EnemyController>();
                ec.mode = EnemyController.ControlMode.Hold;
                ec.despawnDelay = 0f;
                director.enemies.Add(ec);
                if (crewPrefab == null) continue;
                GameObject crew = (GameObject)PrefabUtility.InstantiatePrefab(crewPrefab);
                crew.name = "Scale Crew (" + BossPrefabName((BossKind)k) + ")";
                crew.transform.position = BossGridPosition(k) - right * (EnemyAppearance.BossRadius((BossKind)k) * 2f + 1f);
                crew.GetComponent<CrewMemberInput>().inputMode = CrewMemberInput.InputMode.None;
                director.scaleCrew.Add(crew.GetComponent<Health>());
            }
        }
    }
}
