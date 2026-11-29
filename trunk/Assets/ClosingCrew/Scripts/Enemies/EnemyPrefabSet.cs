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

        /// <summary>The prefabs for a prototype enemy definition (null or empty: none).</summary>
        public GameObject[] For(EnemyDef def)
        {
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
