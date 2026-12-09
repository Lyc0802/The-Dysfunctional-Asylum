using System;
using System.Collections.Generic;
using UnityEngine;

namespace Asylum.Enemies
{
    [Serializable] public class PatrolConnection
    {
        public EnemyPatrolPoint destination;
        public PatrolDirection direction;
        [Min(0)] public float weight = 1;
        public PatrolConnection(EnemyPatrolPoint point, PatrolDirection kind, float value)
        { destination = point; direction = kind; weight = value; }
    }

    public class EnemyPatrolPoint : MonoBehaviour
    {
        [Range(1, 15)] public int id = 1;
        [Min(0)] public float baseWaitSeconds = 3;
        [Min(0)] public float arrivalRadius = .25f;
        public List<PatrolConnection> connections = new List<PatrolConnection>();
        [Tooltip("At the patrol point. Its destination is the start of the vent corridor.")]
        public VentTeleportPoint entrancePortal;
        [Tooltip("At the end of the corridor. Its destination is on the exit room NavMesh.")]
        public VentTeleportPoint exitPortal;
        [Tooltip("With portals: optional corridor waypoints before the exit portal. Older routes end on walkable ground in the exit room.")]
        public Transform[] ventRoute = Array.Empty<Transform>();
        public bool UsesPortals => entrancePortal != null || exitPortal != null;
        public bool AllowsTraversal(GameObject actor) => !UsesPortals ||
            (entrancePortal != null && entrancePortal.Allows(actor) && exitPortal != null && exitPortal.Allows(actor));
        public bool IsVent => id > 10;
        public bool IsTerminal => id == 10;
        private void Start()
        {
            if (IsVent && entrancePortal != null && exitPortal != null && GetComponent<VentFootstepLoop>() == null)
                gameObject.AddComponent<VentFootstepLoop>();
        }
        public int EntryRoom => IsVent ? LinkedRoom(PatrolDirection.Backward) : id;
        public int ExitRoom => LinkedRoom(PatrolDirection.Forward);
        private int LinkedRoom(PatrolDirection direction)
        {
            foreach (var link in connections)
                if (link.direction == direction && link.destination != null) return link.destination.id;
            return 0;
        }
        public bool IsAdjacentRoom(int room)
        {
            // A vent exit is not a line-of-sight connection.
            if (IsVent) return false;
            foreach (var link in connections)
                if (link.destination != null && !link.destination.IsVent && link.destination.id != id && link.destination.id == room) return true;
            return false;
        }
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = IsVent ? Color.cyan : Color.yellow;
            Gizmos.DrawWireSphere(transform.position, arrivalRadius);
            foreach (var link in connections)
                if (link.destination != null) Gizmos.DrawLine(transform.position, link.destination.transform.position);
        }
    }
}
