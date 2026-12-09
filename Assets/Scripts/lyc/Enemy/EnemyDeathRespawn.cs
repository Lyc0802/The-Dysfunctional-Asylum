using UnityEngine;
using UnityEngine.Events;
using Fusion;
using UnityEngine.SceneManagement;

namespace Asylum.Enemies
{
    [DisallowMultipleComponent]
    public class EnemyDeathRespawn : MonoBehaviour
    {
        public UnityEvent onDeath=new UnityEvent();
        public UnityEvent onRespawn=new UnityEvent();
        public bool IsProcessing { get; private set; }
        public int DeathCount { get; private set; }
        public bool CanRespawn
        {
            get
            {
                if (!isActiveAndEnabled || IsProcessing) return false;
                var player = GetComponent<PlayerInfo>();
                if (player != null) return CanRespawnPlayer(player);
                var brain = GetComponent<EnemyPatrolBrain>();
                var network = GetComponentInParent<NetworkObject>();
                return brain != null && brain.CanRespawn &&
                    (network == null || !network.IsValid || network.HasStateAuthority);
            }
        }

        private static bool CanRespawnPlayer(PlayerInfo player)
        {
            var game = GameManager.Instance;
            return player != null && player.gameObject.activeInHierarchy && player.Object != null && player.Object.IsValid &&
                player.Device == DeviceType.PC && game != null && game.CanKillPlayerFromTrap(player);
        }

        public static EnemyDeathRespawn ForPlayer(PlayerInfo player)
        {
            if (!CanRespawnPlayer(player)) return null;
            return player.TryGetComponent<EnemyDeathRespawn>(out var lifecycle)
                ? lifecycle : player.gameObject.AddComponent<EnemyDeathRespawn>();
        }

        public static EnemyDeathRespawn FromCollider(Collider other)
        {
            if (other == null) return null;
            var player = other.GetComponentInParent<PlayerInfo>();
            if (player != null) return ForPlayer(player);
            var brain = other.GetComponentInParent<EnemyPatrolBrain>();
            if (brain == null) return null;
            return brain.TryGetComponent<EnemyDeathRespawn>(out var lifecycle)
                ? lifecycle : brain.gameObject.AddComponent<EnemyDeathRespawn>();
        }

        public static bool IsVRPlayerCollider(Collider other)
        {
            if (other == null) return false;
            var player = other.GetComponentInParent<PlayerInfo>();
            if (player != null) return player.Device == DeviceType.VR;
            // The local VR rig is instantiated separately from its network PlayerInfo.
            // These markers also cover hands/vehicles before their owner is assigned.
            return other.GetComponentInParent<Vehicle>() != null || other.GetComponentInParent<RigAnchor>() != null;
        }

        public static EnemyDeathRespawn FindTouchingEnemy(Collider trigger)
        {
            if (trigger == null || !trigger.enabled) return null;
            Bounds bounds = trigger.bounds;
            foreach (var other in Physics.OverlapBox(bounds.center, bounds.extents,
                         Quaternion.identity, Physics.AllLayers, QueryTriggerInteraction.Collide))
            {
                if (other.gameObject.scene.GetPhysicsScene() != trigger.gameObject.scene.GetPhysicsScene()) continue;
                var enemy = FromCollider(other);
                if (enemy != null && Physics.ComputePenetration(trigger, trigger.transform.position,
                    trigger.transform.rotation, other, other.transform.position, other.transform.rotation,
                    out _, out _)) return enemy;
            }
            return null;
        }
        public bool DieAndRespawn()
        {
            if(!CanRespawn) return false;
            var brain=GetComponent<EnemyPatrolBrain>();
            var player=GetComponent<PlayerInfo>();
            IsProcessing=true;
            try
            {
                DeathCount++;
                onDeath.Invoke();
                if (player != null)
                {
                    var game = GameManager.Instance;
                    if (game == null || !game.TryKillPlayerFromTrap(player)) return false;
                }
                else if(brain==null || !brain.RespawnAfterDeath()) return false;
                onRespawn.Invoke(); return true;
            }
            finally { IsProcessing=false; }
        }
    }
}
