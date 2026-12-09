using Fusion;
using UnityEngine;
using UnityEngine.AI;

namespace Asylum.Enemies
{
    [DisallowMultipleComponent, RequireComponent(typeof(NetworkObject), typeof(NetworkTransform), typeof(EnemyPatrolBrain))]
    public class NetworkEnemy : NetworkBehaviour
    {
        [Networked] public int GroupIndex { get; private set; }
        [Networked] public int SpawnPointId { get; private set; }
        [Networked] public int BaseLevel { get; private set; }
        [Networked] public int EffectiveLevel { get; private set; }
        [Networked] public EnemyAction Action { get; private set; }
        [Networked] public int Room { get; private set; }
        [Networked] public int CurrentPointId { get; private set; }
        [Networked] public int TargetPointId { get; private set; }
        [Networked] public NetworkString<_64> ActionId { get; private set; }
        [Networked] public NetworkBool Moving { get; private set; }
        [Networked] public int DeathCount { get; private set; }
        public bool IsNetworked => Object != null && Object.IsValid;
        public bool IsRemoteProxy => IsNetworked && !HasStateAuthority;
        private EnemyPatrolBrain brain;
        private NavMeshAgent agent;
        private NetworkTransform networkTransform;
        private EnemyTestSpawner spawner;

        private void Awake()
        {
            brain = GetComponent<EnemyPatrolBrain>(); agent = GetComponent<NavMeshAgent>();
            networkTransform = GetComponent<NetworkTransform>(); brain.NetworkView = this;
        }
        public void Initialize(EnemyTestSpawner owner, int group, EnemyPatrolPoint spawn, int level)
        {
            spawner = owner; GroupIndex = group; SpawnPointId = spawn.id;
            BaseLevel = EffectiveLevel = level;
        }
        public override void Spawned()
        {
            if (spawner == null) spawner = EnemyTestSpawner.FindFor(Runner);
            if (spawner == null || !spawner.ConfigureNetworkInstance(brain, GroupIndex, SpawnPointId, BaseLevel))
            {
                Debug.LogError("Network enemy needs its scene patrol spawner and spawn point.", this);
                brain.enabled = false; agent.enabled = false; return;
            }
            spawner.RegisterNetworkEnemy(brain);
            brain.enabled = HasStateAuthority; agent.enabled = HasStateAuthority;
            if (!HasStateAuthority) ApplyPresentation();
        }
        public override void FixedUpdateNetwork()
        {
            if (!HasStateAuthority) return;
            Action = brain.Action; Room = brain.CurrentRoom;
            CurrentPointId = brain.CurrentPoint != null ? brain.CurrentPoint.id : 0;
            TargetPointId = brain.TargetPoint != null ? brain.TargetPoint.id : 0;
            ActionId = brain.CurrentActionId;
            BaseLevel = brain.BaseAILevel; EffectiveLevel = brain.EffectiveAILevel;
            Moving = brain.Action == EnemyAction.Vent || agent.enabled && agent.isOnNavMesh && agent.velocity.sqrMagnitude > .01f;
            DeathCount = GetComponent<EnemyDeathRespawn>().DeathCount;
        }
        public override void Render() { if (!HasStateAuthority) ApplyPresentation(); }
        private void ApplyPresentation() => brain.ApplyNetworkPresentation(Action, Room, CurrentPointId, TargetPointId, ActionId.ToString(), BaseLevel);
        public void Teleport()
        {
            if (IsNetworked && HasStateAuthority) networkTransform.Teleport(transform.position, transform.rotation);
        }
        public void Depart()
        {
            if (IsNetworked && HasStateAuthority) Runner.Despawn(Object);
        }
        public void PlayVentTransitionAudio(Vector3 exteriorPosition)
        {
            if (!IsNetworked || !HasStateAuthority) return;
            int clip = VentTransitionAudio.ChooseClipIndex();
            if (clip >= 0) RPC_VentSound(clip, exteriorPosition);
        }
        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        private void RPC_VentSound(int clip, Vector3 position) => VentTransitionAudio.Play(clip, position, false);
        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            if (spawner != null) spawner.UnregisterNetworkEnemy(brain);
        }
    }
}
