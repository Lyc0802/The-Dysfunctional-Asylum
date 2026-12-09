using UnityEngine;
using UnityEngine.Events;

namespace Asylum.Enemies
{
    public class CommanderRallyAction : EnemyActionState
    {
        [Min(1)] public int levelBonus = 2;
        [Min(.01f)] public float boostSeconds = 10;
        [Min(0)] public float castSeconds = 1;
        public UnityEvent onCast = new UnityEvent();
        private float elapsed;

        private void Awake()
        {
            var brain = GetComponent<EnemyPatrolBrain>();
            if (brain != null) brain.ignorePlayers = true;
        }

        public override void Enter(EnemyPatrolBrain brain)
        {
            elapsed = 0;
            EnemyAILevelBoost.Apply(levelBonus, boostSeconds);
            onCast.Invoke();
        }
        public override bool Tick(EnemyPatrolBrain brain, float deltaTime)
        {
            elapsed += deltaTime;
            return elapsed >= Mathf.Max(0, castSeconds);
        }
        public override void Exit(EnemyPatrolBrain brain, bool cancelled) { }
    }
}
