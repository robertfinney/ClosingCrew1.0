using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// The generated maps (Prefabs/Maps/Map1..N, Map Generator Pipeline) as the game uses them. It lives in Resources so
    /// the runtime-built game can load it; Closing Crew > Map Pipeline > Build All writes it. Each work day is played on
    /// one of these maps (<see cref="MapStoreBuilder"/>); without the set the game falls back to the prototype store.
    /// </summary>
    [CreateAssetMenu(menuName = "Closing Crew/Map Prefab Set", fileName = "MapPrefabSet")]
    public class MapPrefabSet : ScriptableObject
    {
        public const string ResourcePath = "MapPrefabSet";

        public GameObject[] maps = new GameObject[0];

        [Tooltip("The voxel atlas material (Build All sets it); gameplay props sample its tiles (Style Guide item f).")]
        public Material atlas;

        /// <summary>The atlas material: the assigned one, or the one the first map uses.</summary>
        public Material Atlas
        {
            get
            {
                if (atlas != null) return atlas;
                foreach (GameObject m in maps)
                {
                    if (m == null) continue;
                    foreach (MeshRenderer r in m.GetComponentsInChildren<MeshRenderer>(true))
                        if (r.sharedMaterial != null && r.sharedMaterial.name.StartsWith("VoxelAtlas")) return atlas = r.sharedMaterial;
                }
                return null;
            }
        }

        static MapPrefabSet cached;

        public static MapPrefabSet Load()
        {
            if (cached == null) cached = Resources.Load<MapPrefabSet>(ResourcePath);
            return cached;
        }
    }
}
