using UnityEngine;
using UnityEngine.Events;

namespace Asylum.Enemies
{
    [DisallowMultipleComponent]
    public class EnemyDeathRespawn : MonoBehaviour
    {
        public UnityEvent onDeath=new UnityEvent();
        public UnityEvent onRespawn=new UnityEvent();
        public bool IsProcessing { get; private set; }
        public int DeathCount { get; private set; }

        public static EnemyDeathRespawn FromCollider(Collider other)
        {
            var brain = other.GetComponentInParent<EnemyPatrolBrain>();
            if (brain == null) return null;
            return brain.TryGetComponent<EnemyDeathRespawn>(out var lifecycle)
                ? lifecycle : brain.gameObject.AddComponent<EnemyDeathRespawn>();
        }

        public static EnemyDeathRespawn FindTouchingEnemy(Collider trigger)
        {
            if (trigger == null || !trigger.enabled) return null;
            Bounds bounds = trigger.bounds;
            foreach (var other in Physics.OverlapBox(bounds.center, bounds.extents,
                         Quaternion.identity, Physics.AllLayers, QueryTriggerInteraction.Collide))
            {
                var enemy = FromCollider(other);
                if (enemy != null && Physics.ComputePenetration(trigger, trigger.transform.position,
                    trigger.transform.rotation, other, other.transform.position, other.transform.rotation,
                    out _, out _)) return enemy;
            }
            return null;
        }
        public bool DieAndRespawn()
        {
            var brain=GetComponent<EnemyPatrolBrain>();
            if(IsProcessing || brain==null || !brain.CanRespawn) return false;
            IsProcessing=true;
            try
            {
                DeathCount++;
                onDeath.Invoke();
                if(brain==null || !brain.RespawnAfterDeath()) return false;
                onRespawn.Invoke(); return true;
            }
            finally { IsProcessing=false; }
        }
    }
}
