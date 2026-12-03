using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace ClosingCrew.EditorTools
{
    /// <summary>
    /// Review captures of the boss size class (LEV-61):
    ///   BossLineup.png             the five bosses facing the camera in their idle pose, beside a crew member for scale
    ///   Boss_&lt;Kind&gt;_States.png      per boss, facing the camera (top row) and in profile (bottom row): the Attack clip's
    ///                              hit frame (EnemyStats.hitDelay), HeavyCharge (the wind-up loop), HeavyAttack (the
    ///                              landing, its shockwave / breath out) and Stunned
    /// Every frame is posed as the game poses it (EnemyRig.DampLean, DampChain, the breath laid along the facing).
    /// </summary>
    public static partial class EnemyPipelineCapture
    {
        public static GameObject LoadBoss(BossKind k) { return AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPipelineBuilder.BossPrefabPath(k)); }

        /// <summary>Half the width each boss needs in a lineup (tentacles, crater, tail), in BossKind order.</summary>
        static readonly float[] BossHalfWidth = { 2.9f, 2.3f, 1.4f, 1.6f, 1.8f };

        /// <summary>Clip frame of a boss state, as the game shows it.</summary>
        static float BossFrame(BossKind k, string state, AnimationClip clip)
        {
            switch (state)
            {
                case "Attack": return EnemyStats.ForBoss(k).hitDelay;   // the hit frame
                case "HeavyCharge": return clip.length * 0.25f;          // the wind-up at a tremble peak
                case "HeavyAttack": return 0.25f;                        // just after the landing: the shockwave / breath out
                case "Stunned": return clip.length * 0.5f;
                default: return 0f;
            }
        }

        static AnimationClip BossClip(BossKind k, string state)
        {
            return AssetDatabase.LoadAssetAtPath<AnimationClip>(EnemyPipelineBuilder.AnimDir + "/" + EnemyPipelineBuilder.BossClipName(k, state) + ".anim");
        }

        /// <summary>Poses a placed boss at a clip frame for direction d, damped as EnemyController does in game.</summary>
        static void PoseBoss(GameObject go, BossKind k, string state, CharacterDirection d)
        {
            EnemyRig rig = go.GetComponentInChildren<EnemyRig>();
            SetDirection(rig, d);
            AnimationClip clip = BossClip(k, state);
            clip.SampleAnimation(rig.gameObject, BossFrame(k, state, clip));
            EnemyController.EnemyState st = state == "Attack" ? EnemyController.EnemyState.Attack : state == "Walk" ? EnemyController.EnemyState.Walk : EnemyController.EnemyState.Idle;
            rig.DampLean(EnemyController.LeanFor(rig.look.type, EnemySize.Boss, st, d));
            rig.DampChain(EnemyController.ChainSwingFor(rig.look.type, st, d));
        }

        /// <summary>The five bosses facing the camera, idle, with a crew member at the left for scale.</summary>
        static void BossLineup()
        {
            const float ppu = 100f;
            const int w = 2600, h = 900;
            Camera cam = MakeCamera(h / 2f / ppu, new Color(0.11f, 0.09f, 0.07f));
            List<GameObject> made = new List<GameObject>();
            float ground = -h / 2f / ppu + 0.7f, x = -w / 2f / ppu + 1f;
            GameObject crew = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterPipelineBuilder.PrefabDir + "/Character1.prefab");
            if (crew != null)
            {
                GameObject c = (GameObject)PrefabUtility.InstantiatePrefab(crew);
                c.transform.position = cam.transform.right * x + cam.transform.up * ground;
                c.GetComponentInChildren<CharacterBillboard>().Apply(cam);
                made.Add(c);
            }
            x += 0.9f;
            foreach (BossKind k in (BossKind[])System.Enum.GetValues(typeof(BossKind)))
            {
                x += BossHalfWidth[(int)k];
                GameObject go = Place(LoadBoss(k), cam, x, ground);
                PoseBoss(go, k, "Idle", CharacterDirection.Down);
                made.Add(go);
                x += BossHalfWidth[(int)k] + 0.4f;
            }
            Save(cam, w, h, "BossLineup.png");
            foreach (GameObject g in made) Object.DestroyImmediate(g);
            Object.DestroyImmediate(cam.gameObject);
        }

        static readonly string[] BossStateFrames = { "Attack", "HeavyCharge", "HeavyAttack", "Stunned" };

        /// <summary>Cell width per boss (its heavy attack's reach: the 11-unit tentacle storm ring, the 10-unit breath).</summary>
        static readonly float[] BossCellWidth = { 13f, 9f, 8f, 12f, 16f };

        /// <summary>One boss: 4 states (Attack hit frame, HeavyCharge, HeavyAttack, Stunned) facing the camera, then in profile.</summary>
        static void BossStates(BossKind k)
        {
            const float ppu = 60f, cellH = 9.5f;
            float cellW = BossCellWidth[(int)k];
            int cols = BossStateFrames.Length, rows = 2;
            int w = Mathf.RoundToInt(cols * cellW * ppu), h = Mathf.RoundToInt(rows * cellH * ppu);
            Camera cam = MakeCamera(h / 2f / ppu, new Color(0.11f, 0.09f, 0.07f));
            List<GameObject> made = new List<GameObject>();
            for (int r = 0; r < rows; r++)
            {
                CharacterDirection d = r == 0 ? CharacterDirection.Down : CharacterDirection.Right;
                for (int c = 0; c < cols; c++)
                {
                    // the lizard's profile breath reaches 10 units ahead: it stands at the back of its cell
                    float x = (c - (cols - 1) / 2f) * cellW + (k == BossKind.Lizard && r == 1 ? -cellW * 0.32f : 0f);
                    float y = h / 2f / ppu - (r + 1) * cellH + 2.2f;
                    GameObject go = Place(LoadBoss(k), cam, x, y);
                    go.transform.Find("Shadow").gameObject.SetActive(false);
                    PoseBoss(go, k, BossStateFrames[c], d);
                    made.Add(go);
                }
            }
            Save(cam, w, h, "Boss_" + k + "_States.png");
            foreach (GameObject g in made) Object.DestroyImmediate(g);
            Object.DestroyImmediate(cam.gameObject);
        }
    }
}
