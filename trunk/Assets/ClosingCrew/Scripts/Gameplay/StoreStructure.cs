using System.Collections.Generic;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// The grocery store building: 10000 health and 10 damage states (every 1000 HP).
    /// Each state darkens/scorches the walls, tilts wall segments and adds rubble; at 0 it collapses.
    /// </summary>
    public class StoreStructure : MonoBehaviour
    {
        public static StoreStructure Instance;
        public const int DamageStates = 10;  // the last one is collapse
        public const float HealthPerState = GameConfig.StoreMaxHealth / DamageStates;

        public float health = GameConfig.StoreMaxHealth;
        public Bounds bounds;
        public readonly List<Transform> wallVisuals = new List<Transform>();
        public readonly List<Vector3> attackPoints = new List<Vector3>();

        /// <summary>On a generated map: the store's voxel building. Damage states then blast its real walls
        /// instead of tilting primitive wall boxes, and state 10 brings it down.</summary>
        public DestructibleBuilding voxelBuilding;
        int blastedStates;

        Material wallMaterial;
        Color pristine = new Color(0.55f, 0.52f, 0.48f);
        Color ruined = new Color(0.12f, 0.05f, 0.04f);
        int lastState;
        Transform rubbleRoot;

        void OnEnable() { Instance = this; }
        void OnDisable() { if (Instance == this) Instance = null; }

        public int DamageState
        {
            get
            {
                if (health <= 0f) return 10;
                return Mathf.Clamp(10 - Mathf.CeilToInt(health / HealthPerState), 0, 9);
            }
        }

        public Material WallMaterial
        {
            get
            {
                if (wallMaterial == null) wallMaterial = Art.NewMaterial(pristine);
                return wallMaterial;
            }
        }

        public void Init()
        {
            rubbleRoot = Art.Empty("Rubble", transform, transform.position).transform;
            lastState = DamageState;
            ApplyState(lastState);
        }

        public void Damage(float amount)
        {
            if (health <= 0f || amount <= 0f) return;
            health = Mathf.Max(0f, health - amount);
            CheckState();
        }

        /// <summary>LAN client: the host's store health; the walls show its damage state.</summary>
        public void SetReplicatedHealth(float h)
        {
            health = h;
            int s = DamageState;
            if (s == lastState) return;
            lastState = s;
            ApplyState(s);
        }

        public void Repair(float amount)
        {
            if (health <= 0f) return;
            health = Mathf.Min(GameConfig.StoreMaxHealth, health + amount);
            CheckState();
        }

        void CheckState()
        {
            int s = DamageState;
            if (s == lastState) return;
            if (s > lastState)
            {
                GameManager.Post(s >= 10 ? "THE GROCERY STORE HAS COLLAPSED!" : "The store is taking damage! (damage state " + s + "/10)");
                Sfx.Play(SfxId.Alarm, 0.5f);
            }
            lastState = s;
            ApplyState(s);
        }

        void ApplyState(int s)
        {
            if (voxelBuilding != null)
            {
                while (blastedStates < s && blastedStates < 10)
                {
                    blastedStates++;
                    for (int k = 0; k < 3; k++) voxelBuilding.DamageAt(RandomWallPoint(), 1.6f);
                }
                if (s >= 10 && !voxelBuilding.Collapsed) voxelBuilding.Collapse();
                return;
            }
            float t = s / 10f;
            Art.SetColor(WallMaterial, Color.Lerp(pristine, ruined, t));
            for (int i = 0; i < wallVisuals.Count; i++)
            {
                Transform w = wallVisuals[i];
                if (w == null) continue;
                float tilt = (i % 3 == 0) ? s * 1.2f : 0f;
                w.localRotation = Quaternion.Euler(tilt, 0f, (i % 2 == 0 ? -1f : 1f) * tilt * 0.5f);
                if (s >= 10) w.localScale = new Vector3(1f, 0.15f, 1f);
                else w.localScale = Vector3.one;
            }
            if (rubbleRoot == null) return;
            int want = s * 5;
            while (rubbleRoot.childCount < want)
            {
                Vector3 p = new Vector3(Random.Range(bounds.min.x, bounds.max.x), 0f, Random.Range(bounds.min.z, bounds.max.z));
                if (Random.value < 0.5f) p.x = Random.value < 0.5f ? bounds.min.x : bounds.max.x;
                else p.z = Random.value < 0.5f ? bounds.min.z : bounds.max.z;
                float sz = Random.Range(0.3f, 0.9f);
                GameObject r = Art.Box("Rubble", rubbleRoot, rubbleRoot.InverseTransformPoint(p + Vector3.up * sz * 0.4f), Vector3.one * sz, Color.Lerp(Art.DarkGray, Art.Brown, Random.value), false);
                r.transform.rotation = Random.rotation;
            }
        }

        /// <summary>A random point on the outer walls (for voxel damage).</summary>
        Vector3 RandomWallPoint()
        {
            float y = Random.Range(0.4f, 3.6f);
            switch (Random.Range(0, 4))
            {
                case 0: return new Vector3(Random.Range(bounds.min.x, bounds.max.x), y, bounds.min.z + 0.25f);
                case 1: return new Vector3(Random.Range(bounds.min.x, bounds.max.x), y, bounds.max.z - 0.25f);
                case 2: return new Vector3(bounds.min.x + 0.25f, y, Random.Range(bounds.min.z, bounds.max.z));
                default: return new Vector3(bounds.max.x - 0.25f, y, Random.Range(bounds.min.z, bounds.max.z));
            }
        }

        public Vector3 NearestAttackPoint(Vector3 from)
        {
            Vector3 best = bounds.center;
            float bestD = float.MaxValue;
            for (int i = 0; i < attackPoints.Count; i++)
            {
                float d = (attackPoints[i] - from).sqrMagnitude;
                if (d < bestD) { bestD = d; best = attackPoints[i]; }
            }
            return best;
        }
    }
}
