using UnityEngine;
using UnityEngine.Events;

namespace Asylum.Enemies
{
    public class EnemyTimedAction : EnemyActionState
    {
        [Min(0)] public float duration = 1;
        public Animator animator;
        public string animationTrigger = "";
        public UnityEvent onEnter = new UnityEvent();
        public UnityEvent onExit = new UnityEvent();
        private float elapsed;
        public override void Enter(EnemyPatrolBrain brain)
        {
            elapsed=0;
            if(animator!=null && !string.IsNullOrEmpty(animationTrigger))
            {
                var networkAnimator = GetComponent<Fusion.NetworkMecanimAnimator>();
                if (networkAnimator != null && networkAnimator.Object != null && networkAnimator.Object.IsValid)
                    networkAnimator.SetTrigger(animationTrigger);
                else animator.SetTrigger(animationTrigger);
            }
            onEnter.Invoke();
        }
        public override bool Tick(EnemyPatrolBrain brain,float deltaTime)
        { elapsed+=deltaTime; return elapsed>=Mathf.Max(0,duration); }
        public override void Exit(EnemyPatrolBrain brain,bool cancelled)
        {
            if(cancelled && animator!=null && !string.IsNullOrEmpty(animationTrigger)) animator.ResetTrigger(animationTrigger);
            onExit.Invoke();
        }
    }
}
