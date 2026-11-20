using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// The generated crew prefabs (Prefabs/Characters/Character1..5, Character Generator Pipeline) as the game uses
    /// them. It lives in Resources so the runtime-built game can load it; Closing Crew > Character Pipeline > Build All
    /// (and Register Crew For Game) write it. Without it the game falls back to the prototype's primitive crew.
    /// </summary>
    [CreateAssetMenu(menuName = "Closing Crew/Crew Prefab Set", fileName = "CrewPrefabSet")]
    public class CrewPrefabSet : ScriptableObject
    {
        public const string ResourcePath = "CrewPrefabSet";

        public GameObject[] characters = new GameObject[0];
        [Tooltip("Prefabs/UI/CharacterEditor: the main menu's Character Editor uses the same prefab as the CharacterReview scene.")]
        public GameObject characterEditor;

        static CrewPrefabSet cached;

        public static CrewPrefabSet Load()
        {
            if (cached == null) cached = Resources.Load<CrewPrefabSet>(ResourcePath);
            return cached;
        }
    }
}
