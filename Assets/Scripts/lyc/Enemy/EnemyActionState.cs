using UnityEngine;

namespace Asylum.Enemies
{
    // Add a subclass as a component on the enemy; the brain owns transitions.
    public abstract class EnemyActionState : MonoBehaviour
    {
        [SerializeField] private string actionId = "Custom";
        public string ActionId { get => actionId; set => actionId=value; }
        public virtual bool CanEnter(EnemyPatrolBrain brain) => true;
        public virtual bool CanCapture(EnemyTarget target) => true;
        public abstract void Enter(EnemyPatrolBrain brain);
        // Return true to finish and resume navigation safely.
        public abstract bool Tick(EnemyPatrolBrain brain, float deltaTime);
        public abstract void Exit(EnemyPatrolBrain brain, bool cancelled);
    }
}
