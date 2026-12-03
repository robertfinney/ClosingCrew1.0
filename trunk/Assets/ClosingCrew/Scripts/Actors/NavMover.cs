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

        public void Init(float moveSpeed)
        {
            speed = moveSpeed;
            NavMeshHit hit;
            if (NavMesh.SamplePosition(transform.position, out hit, 4f, NavMesh.AllAreas))
            {
                transform.position = hit.position;
                agent = gameObject.AddComponent<NavMeshAgent>();
                agent.speed = speed;
                agent.angularSpeed = 720f;
                agent.acceleration = 30f;
                agent.stoppingDistance = 0.2f;
                agent.radius = 0.35f;
                agent.height = 1.8f;
                agent.autoBraking = true;
                agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;
            }
        }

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
            if (NavMesh.SamplePosition(point, out hit, 4f, NavMesh.AllAreas)) point = hit.position;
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
