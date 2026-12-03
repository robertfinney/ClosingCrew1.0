using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// The generated enemy prefabs (Prefabs/Enemy/Enemy1..21) as the game's night events use them. It lives in
    /// Resources so the runtime-built game can load it (<see cref="Load"/>). Closing Crew > Enemy Pipeline > Build All
    /// writes it. Each prototype EnemyDef maps to a set of prefabs; the prototype <see cref="Enemy"/> keeps the gameplay
    /// (pathing, store assault, ambush, loot, XP) and the prefab is its body.
    /// </summary>
    [CreateAssetMenu(menuName = "Closing Crew/Enemy Prefab Set", fileName = "EnemyPrefabSet")]
    public class EnemyPrefabSet : ScriptableObject
    {
        public const string ResourcePath = "EnemyPrefabSet";

        [Tooltip("Panicked mob: NPC humans (each spawn gets a random NPC look).")]
        public GameObject[] mob = new GameObject[0];
        [Tooltip("Rival store crew.")]
        public GameObject[] rivals = new GameObject[0];
        [Tooltip("Zombie outbreak (each spawn gets a random torn-clothes look).")]
        public GameObject[] zombies = new GameObject[0];
        [Tooltip("Alien invasion troopers.")]
        public GameObject[] aliens = new GameObject[0];
        [Tooltip("Mist ambushers.")]
        public GameObject[] beasts = new GameObject[0];
        [Tooltip("Hell on Earth demons (climb out of the fiery portals).")]
        public GameObject[] demons = new GameObject[0];
        [Tooltip("Giant Worms (burst out of holes in the ground).")]
        public GameObject[] worms = new GameObject[0];
        [Tooltip("Robot Uprising synthetic robots.")]
        public GameObject[] robots = new GameObject[0];
        [Tooltip("Work-day-3 bosses, one prefab per BossKind in order: TentacleBeast, Worm, Werewolf, Bigfoot, Lizard " +
                 "(Enemy Generator Pipeline, boss size class). Built at full size: the game never scales them.")]
        public GameObject[] bosses = new GameObject[0];

        static EnemyPrefabSet cached;
        static bool looked;

        /// <summary>The set in Resources, or null (the game then falls back to the prototype's primitive enemies).</summary>
        public static EnemyPrefabSet Load()
        {
            if (!looked || cached == null)
            {
                looked = true;
                cached = Resources.Load<EnemyPrefabSet>(ResourcePath);
            }
            return cached;
        }

        /// <summary>The generated prefab for a boss, or null while the pipeline has not built it.</summary>
        public GameObject BossPrefab(BossKind k)
        {
            int i = (int)k;
            return bosses != null && i < bosses.Length ? bosses[i] : null;
        }

        /// <summary>
        /// Until a boss's generated prefab exists, an existing enemy prefab stands in for it (scaled up by
        /// <see cref="BossDef.standInScale"/>): the giant tentacle beast and worm use their small cousins; the werewolf,
        /// Bigfoot and the lizard use the demons.
        /// </summary>
        GameObject[] StandIn(BossKind k)
        {
            switch (k)
            {
                case BossKind.TentacleBeast: return Pick(beasts, 2);
                case BossKind.Worm: return Pick(worms, 0);
                case BossKind.Werewolf: return Pick(demons, 2);
                case BossKind.Bigfoot: return Pick(demons, 1);
                default: return Pick(demons, 0);
            }
        }

        static GameObject[] Pick(GameObject[] set, int i)
        {
            if (set == null || set.Length == 0) return null;
            return new[] { set[Mathf.Clamp(i, 0, set.Length - 1)] };
        }

        /// <summary>True when a boss would spawn with a stand-in body (its generated prefab is missing).</summary>
        public static bool IsStandIn(EnemyDef def)
        {
            if (def == null || def.boss == null) return false;
            EnemyPrefabSet set = Load();
            return set == null || set.BossPrefab(def.boss.kind) == null;
        }

        /// <summary>The prefabs for a prototype enemy definition (null or empty: none).</summary>
        public GameObject[] For(EnemyDef def)
        {
            if (def != null && def.boss != null)
            {
                GameObject made = BossPrefab(def.boss.kind);
                return made != null ? new[] { made } : StandIn(def.boss.kind);
            }
            if (def == GameConfig.Protester) return mob;
            if (def == GameConfig.RivalCrew) return rivals;
            if (def == GameConfig.Zombie) return zombies;
            if (def == GameConfig.AlienTrooper) return aliens;
            if (def == GameConfig.TentacleBeast) return beasts;
            if (def == GameConfig.Demon) return demons;
            if (def == GameConfig.GiantWorm) return worms;
            if (def == GameConfig.SyntheticRobot) return robots;
            return null;
        }

        /// <summary>Mob members and zombies get a fresh random look per spawn so a horde is not a crowd of clones.</summary>
        public static bool RandomizesLook(EnemyDef def) { return def == GameConfig.Protester || def == GameConfig.Zombie; }
    }
}
