using UnityEngine;
using UnityEngine.AI;

namespace Asylum.Enemies
{
    [RequireComponent(typeof(EnemyPatrolBrain),typeof(NavMeshAgent))]
    public class FreddyEnemy : MonoBehaviour
    {
        public Animator animator;
        private EnemyPatrolBrain brain;
        private NavMeshAgent agent;
        private bool hasMove;
        private void Awake()
        {
            brain=GetComponent<EnemyPatrolBrain>(); agent=GetComponent<NavMeshAgent>();
            if(animator==null) animator=GetComponentInChildren<Animator>();
            if(animator!=null)
            {
                animator.applyRootMotion=false;
                foreach(var parameter in animator.parameters)
                    if(parameter.name=="move" && parameter.type==AnimatorControllerParameterType.Bool) hasMove=true;
            }
        }
        private void LateUpdate()
        {
            if(animator==null || !hasMove) return;
            bool moving=brain.NetworkView != null && brain.NetworkView.IsRemoteProxy ? (bool)brain.NetworkView.Moving : brain.Action==EnemyAction.Vent ||
                (brain.Action!=EnemyAction.Custom && agent.enabled && agent.isOnNavMesh && agent.velocity.sqrMagnitude>.01f);
            animator.SetBool("move",moving);
        }
    }
}
