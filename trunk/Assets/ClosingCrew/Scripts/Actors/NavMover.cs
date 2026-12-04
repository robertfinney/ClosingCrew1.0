using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace ClosingCrew
{
    /// <summary>
    /// Moves an NPC with a NavMeshAgent when a runtime-baked NavMesh is available,
    /// otherwise falls back to straight-line movement so nothing breaks if the bake fails.
    /// </summary>
    public class NavMover : MonoBehaviour
    {
        NavMeshAgent agent;
        public float speed = 3f;
        Vector3 lastDestination = new Vector3(9999f, 0f, 9999f);

        /// <summary>Starts moving at <paramref name="moveSpeed"/>. A boss paths on the boss NavMesh
        /// (<see cref="BakeBossMesh"/>) so its 1-1.4 body keeps clear of cars and walls; anything else on the regular one.</summary>
        public void Init(float moveSpeed, bool boss = false)
        {
            speed = moveSpeed;
            bool bossMesh = boss && BossMeshReady;
            NavMeshHit hit;
            if (Sample(transform.position, bossMesh ? BossAgentTypeId : 0, bossMesh ? 8f : 4f, out hit))
            {
                transform.position = hit.position;
                agent = gameObject.AddComponent<NavMeshAgent>();
                if (bossMesh)
                {
                    agent.enabled = false;
                    agent.agentTypeID = BossAgentTypeId;
                    agent.radius = BossAgentRadius;
                    agent.height = BossAgentHeight;
                    agent.enabled = true;
                    agent.Warp(hit.position);
                }
                else
                {
                    agent.radius = 0.35f;
                    agent.height = 1.8f;
                }
                agent.speed = speed;
                agent.angularSpeed = 720f;
                agent.acceleration = 30f;
                agent.stoppingDistance = 0.2f;
                agent.autoBraking = true;
                agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;
            }
        }

        // ---------------------------------------------------------------- the boss NavMesh

        /// <summary>The boss agent type's footprint: the widest boss (1.4) and the tallest (6.5).</summary>
        public const float BossAgentRadius = 1.4f, BossAgentHeight = 6.5f;
        static int bossAgentTypeId = -1;
        static NavMeshDataInstance bossMesh;

        /// <summary>The boss agent type, created at runtime (no project-settings entry needed).</summary>
        public static int BossAgentTypeId
        {
            get
            {
                if (bossAgentTypeId == -1 || NavMesh.GetSettingsByID(bossAgentTypeId).agentTypeID != bossAgentTypeId)
                    bossAgentTypeId = NavMesh.CreateSettings().agentTypeID;
                return bossAgentTypeId;
            }
        }

        /// <summary>True when the boss NavMesh has been baked for the current level.</summary>
        public static bool BossMeshReady { get { return bossMesh.valid; } }

        /// <summary>
        /// Bakes the boss NavMesh over the same physics colliders as the level's regular NavMeshSurface: either every
        /// collider under <paramref name="root"/>, or every collider inside <paramref name="volume"/>. Paths on it keep a
        /// boss's centre <see cref="BossAgentRadius"/> from walls and cars, so a gap narrower than its body is closed.
        /// Replaces the previous level's boss mesh.
        /// </summary>
        public static void BakeBossMesh(Transform root, Bounds? volume = null)
        {
            if (bossMesh.valid) bossMesh.Remove();
            bossMesh = default(NavMeshDataInstance);
            try
            {
                NavMeshBuildSettings basis = NavMesh.GetSettingsByID(0);
                NavMeshBuildSettings settings = NavMesh.GetSettingsByID(BossAgentTypeId);
                settings.agentTypeID = BossAgentTypeId;
                settings.agentRadius = BossAgentRadius;
                settings.agentHeight = BossAgentHeight;
                settings.agentClimb = basis.agentClimb;
                settings.agentSlope = basis.agentSlope;
                var sources = new List<NavMeshBuildSource>();
                var markups = new List<NavMeshBuildMarkup>();
                Bounds bounds;
                if (volume.HasValue)
                {
                    bounds = volume.Value;
                    NavMeshBuilder.CollectSources(bounds, ~0, NavMeshCollectGeometry.PhysicsColliders, 0, markups, sources);
                }
                else
                {
                    NavMeshBuilder.CollectSources(root, ~0, NavMeshCollectGeometry.PhysicsColliders, 0, markups, sources);
                    bounds = new Bounds(root.position, Vector3.zero);
                    foreach (Collider c in root.GetComponentsInChildren<Collider>()) bounds.Encapsulate(c.bounds);
                    bounds.Expand(1f);
                }
                NavMeshData data = NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity);
                if (data != null) bossMesh = NavMesh.AddNavMeshData(data);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[ClosingCrew] Boss NavMesh bake failed; bosses will path on the regular NavMesh. " + e.Message);
            }
        }

        /// <summary>
        /// The regular (crew, customer, enemy) NavMesh only. Since the boss NavMesh is baked alongside it, a query without
        /// an agent type is ambiguous: CalculatePath fails ("could not determine ... which agent type") and SamplePosition
        /// can snap onto the boss mesh. Use this for every NavMesh query that isn't a boss's.
        /// </summary>
        public static NavMeshQueryFilter Regular { get { return new NavMeshQueryFilter { agentTypeID = 0, areaMask = NavMesh.AllAreas }; } }

        static bool Sample(Vector3 point, int agentTypeId, float range, out NavMeshHit hit)
        {
            var filter = new NavMeshQueryFilter { agentTypeID = agentTypeId, areaMask = NavMesh.AllAreas };
            return NavMesh.SamplePosition(point, out hit, range, filter);
        }

        /// <summary>True when the agent has reached the end of a path that stops short of its destination (the
        /// target is somewhere its body doesn't fit, such as inside the store for a boss).</summary>
        public bool BlockedShort
        {
            get
            {
                return AgentReady && !agent.pathPending && agent.pathStatus == NavMeshPathStatus.PathPartial
                    && agent.remainingDistance <= agent.stoppingDistance + 0.5f;
            }
        }

        /// <summary>The agent type this mover paths with (0: the regular one).</summary>
        public int AgentTypeId { get { return agent != null ? agent.agentTypeID : 0; } }

        bool AgentReady { get { return agent != null && agent.enabled && agent.isOnNavMesh; } }

        public void SetSpeed(float s)
        {
            speed = s;
            if (agent != null) agent.speed = s;
        }

        public void MoveTo(Vector3 destination)
        {
            destination.y = 0f;
            if (AgentReady)
            {
                if (agent.isStopped) agent.isStopped = false;
                if ((lastDestination - destination).sqrMagnitude > 0.09f)
                {
                    lastDestination = destination;
                    agent.SetDestination(destination);
                }
                return;
            }
            Vector3 to = destination - transform.position;
            to.y = 0f;
            float step = speed * Time.deltaTime;
            if (to.magnitude <= step) transform.position = new Vector3(destination.x, transform.position.y, destination.z);
            else transform.position += to.normalized * step;
            if (to.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(to.normalized);
        }

        public void Stop()
        {
            if (AgentReady)
            {
                agent.isStopped = true;
                agent.ResetPath();
                lastDestination = new Vector3(9999f, 0f, 9999f);
            }
        }

        public void Face(Vector3 point)
        {
            Vector3 d = point - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.001f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d.normalized), 10f * Time.deltaTime);
        }

        /// <summary>Jumps straight to a point (a boss's pounce or eruption), staying on the NavMesh.</summary>
        public void Warp(Vector3 point)
        {
            point.y = 0f;
            NavMeshHit hit;
            if (Sample(point, AgentTypeId, 4f, out hit)) point = hit.position;
            if (AgentReady) { agent.Warp(point); lastDestination = new Vector3(9999f, 0f, 9999f); }
            else transform.position = point;
        }

        public void Disable()
        {
            if (agent != null) agent.enabled = false;
        }

        public bool Near(Vector3 point, float tolerance)
        {
            return Art.FlatDistance(transform.position, point) <= tolerance;
        }
    }
}
