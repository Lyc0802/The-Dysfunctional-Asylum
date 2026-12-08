using UnityEngine;

namespace Asylum.Enemies
{
    public class GlitchCaptureAction : EnemyActionState
    {
        private float remaining;

        public override bool CanCapture(EnemyTarget target)
        {
            var player = target.GetComponentInParent<PlayerInfo>();
            return player == null || player.Object == null || !player.Object.IsValid || !player.isUsingMonitor;
        }

        public override void Enter(EnemyPatrolBrain brain) =>
            remaining = GlitchBackstabSkill.BeginAICapture(brain.CapturedTarget, brain.transform);

        public override bool Tick(EnemyPatrolBrain brain, float deltaTime)
        {
            remaining -= deltaTime;
            return remaining <= 0;
        }

        // The shared service owns player recovery, even if a trap kills this enemy during the attack.
        public override void Exit(EnemyPatrolBrain brain, bool cancelled) { }
    }
}
