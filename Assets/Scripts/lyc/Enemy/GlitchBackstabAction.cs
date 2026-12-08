using UnityEngine;

namespace Asylum.Enemies
{
    [RequireComponent(typeof(EnemyPatrolBrain))]
    public class GlitchBackstabAction : EnemyActionState
    {
        [Min(.1f)] public float maxDistance = 3;
        [Range(0, 360)] public float backAngle = 120;
        [Min(0)] public float cooldown = 10;
        [Min(0)] public float windupSeconds = .3f;
        [Header("Immediate close-range kill")]
        [Tooltip("近距離直接擊殺的世界距離（公尺）；不需背後角度、點位抽選或背刺冷卻。0 關閉此保底機制。仍檢查遮擋與監視器使用狀態。")]
        [Min(0)] public float proximityKillDistance = 1;
        private EnemyPatrolBrain brain;
        private EnemyTarget victim;
        private float readyAt, elapsed;

        private void Awake() => brain = GetComponent<EnemyPatrolBrain>();
        private void Update()
        {
            if (brain == null || !brain.isActiveAndEnabled || proximityKillDistance <= 0 ||
                brain.Action == EnemyAction.Vent || brain.Action == EnemyAction.Departed || brain.Action == EnemyAction.ReturnToSpawn) return;
            var nearby = FindVictim(brain, true);
            if (nearby != null) brain.TryCaptureNearby(nearby, this);
        }

        public override bool CanEnter(EnemyPatrolBrain brain) => Time.time >= readyAt && FindVictim(brain) != null;

        private bool Eligible(EnemyPatrolBrain brain, EnemyTarget target, bool proximity = false)
        {
            if (target == null || !target.isActiveAndEnabled || !target.alive) return false;
            var player = target.GetComponentInParent<PlayerInfo>();
            if (player != null && player.Object != null && player.Object.IsValid && player.isUsingMonitor) return false;
            if (!proximity)
            {
                int room = EnemyRoomVolume.FindRoom(brain.transform.position);
                bool sameOrAdjacent = room > 0 && target.CurrentRoom == room;
                if (!sameOrAdjacent) foreach (var point in brain.points)
                    if (point != null && !point.IsVent && point.id == room && point.IsAdjacentRoom(target.CurrentRoom)) { sameOrAdjacent = true; break; }
                if (!sameOrAdjacent) return false;
            }
            Vector3 toKiller = brain.transform.position - target.NavigationPosition;
            if (proximity)
            {
                if (toKiller.sqrMagnitude > proximityKillDistance * proximityKillDistance) return false;
            }
            else
            {
                toKiller.y = 0;
                if (toKiller.sqrMagnitude < .0001f || toKiller.sqrMagnitude > maxDistance * maxDistance) return false;
                Vector3 forward = target.sightPoint != null ? target.sightPoint.forward : target.transform.forward;
                forward.y = 0;
                if (forward.sqrMagnitude < .0001f) forward = target.transform.forward;
                if (Vector3.Angle(forward, toKiller) < 180 - backAngle * .5f) return false;
            }
            Vector3 origin = brain.eye != null ? brain.eye.position : brain.transform.position + Vector3.up * 1.5f;
            return !Physics.Linecast(origin, target.SightPosition, brain.obstructionMask, QueryTriggerInteraction.Ignore);
        }

        private EnemyTarget FindVictim(EnemyPatrolBrain brain, bool proximity = false)
        {
            EnemyTarget best = null;
            float distance = float.PositiveInfinity;
            foreach (var target in EnemyTarget.Active)
            {
                if (!Eligible(brain, target, proximity)) continue;
                float d = (target.NavigationPosition - brain.transform.position).sqrMagnitude;
                if (d < distance) { distance = d; best = target; }
            }
            return best;
        }

        public override void Enter(EnemyPatrolBrain brain)
        {
            victim = FindVictim(brain);
            elapsed = 0;
            readyAt = Time.time + Mathf.Max(0, cooldown);
        }
        public override bool Tick(EnemyPatrolBrain brain, float deltaTime)
        {
            if (!Eligible(brain, victim)) return true;
            Vector3 direction = victim.NavigationPosition - brain.transform.position;
            direction.y = 0;
            if (direction.sqrMagnitude > .001f) brain.transform.rotation = Quaternion.LookRotation(direction);
            elapsed += deltaTime;
            if (elapsed < Mathf.Max(0, windupSeconds)) return false;
            // Capture replaces this action with the brain's usual capture/return-to-spawn flow.
            return !brain.TryCaptureDuringAction(victim);
        }
        public override void Exit(EnemyPatrolBrain brain, bool cancelled) => victim = null;
    }
}
