using UnityEngine;

namespace Asylum.Enemies
{
    // Retain the authored attack animation/events, then wait for the shared victim recovery.
    public class FreddyCaptureAction : EnemyTimedAction
    {
        private float remaining;

        public override bool CanCapture(EnemyTarget target)
        {
            var player = target.GetComponentInParent<PlayerInfo>();
            return player == null || player.Object == null || !player.Object.IsValid || !player.isUsingMonitor;
        }

        public override void Enter(EnemyPatrolBrain brain)
        {
            base.Enter(brain);
            remaining = Mathf.Max(duration, GlitchBackstabSkill.BeginAICapture(
                brain.CapturedTarget, brain.transform, PCPlayerCharacter.Freddy));
        }
        public override bool Tick(EnemyPatrolBrain brain, float deltaTime)
        {
            remaining -= deltaTime;
            return remaining <= 0;
        }
    }
}
