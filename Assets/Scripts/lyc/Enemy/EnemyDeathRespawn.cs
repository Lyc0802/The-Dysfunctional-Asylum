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
        public bool DieAndRespawn()
        {
            var brain=GetComponent<EnemyPatrolBrain>();
            if(IsProcessing || brain==null || !brain.CanRespawn) return false;
            IsProcessing=true;
            try
            {
                onDeath.Invoke();
                if(brain==null || !brain.RespawnAfterDeath()) return false;
                onRespawn.Invoke(); return true;
            }
            finally { IsProcessing=false; }
        }
    }
}
