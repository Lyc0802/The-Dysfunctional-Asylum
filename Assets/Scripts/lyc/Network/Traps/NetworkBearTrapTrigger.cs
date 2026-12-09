using Fusion;
using Asylum.Enemies;
using UnityEngine;

/// <summary>
/// Place under the trap's NetworkObject and replace bear_trap_trigger.
/// The Host decides collisions; all peers display the replicated closing progress.
/// </summary>
[DisallowMultipleComponent]
public class NetworkBearTrapTrigger : NetworkBehaviour
{
    public GameObject Trap_1;
    public GameObject Trap_2;
    [SerializeField] private LayerMask targetLayers = ~0;

    [Networked] public NetworkBool IsActivated { get; private set; }
    [Networked] public float CloseProgress { get; private set; }

    private const float CloseDuration = 0.5f;
    private bool ready;
    private bool activationPending;
    private EnemyDeathRespawn victim;
    private int capturedDeathCount;
    private TickTimer killTimer;
    private Quaternion initialRotation1;
    private Quaternion initialRotation2;
    private bool initialPoseCaptured;
    [SerializeField] private AudioSource audioSource;


    private void Awake()
    {
        CaptureInitialPose();
    }

    private bool CaptureInitialPose()
    {
        if (initialPoseCaptured) return true;
        if (Trap_1 == null || Trap_2 == null || Trap_1 == Trap_2) return false;
        initialRotation1 = Trap_1.transform.localRotation;
        initialRotation2 = Trap_2.transform.localRotation;
        return initialPoseCaptured = true;
    }

    public override void Spawned()
    {
        if (!isActiveAndEnabled) return;
        if (Trap_1 == null || Trap_2 == null || Trap_1 == Trap_2)
        {
            Debug.LogError("Assign two different trap jaws to NetworkBearTrapTrigger.", this);
            enabled = false;
            return;
        }

        CaptureInitialPose();
        activationPending = false;
        victim = null;
        killTimer = TickTimer.None;
        ready = true;
        ApplyPose();
    }

    public void ResetForRound()
    {
        if (Object == null || !Object.IsValid || !HasStateAuthority) return;
        IsActivated = false;
        CloseProgress = 0;
        activationPending = false;
        victim = null;
        capturedDeathCount = 0;
        killTimer = TickTimer.None;
        if (CaptureInitialPose()) ApplyPose();
        RPC_StopAudio();
    }

    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    private void RPC_StopAudio()
    {
        if (audioSource == null) audioSource = GetComponent<AudioSource>();
        if (audioSource != null) audioSource.Stop();
    }

    // Retains the original UnityEvent method name. Call on State Authority only,
    // matching NetworkRockFall's host-only activation entry points.
    public void Trap_activate()
    {
        if (!ready || !isActiveAndEnabled || !HasStateAuthority || IsActivated || activationPending) return;
        QueueActivation(EnemyDeathRespawn.FindTouchingEnemy(GetComponent<Collider>()));
    }

    private void QueueActivation(EnemyDeathRespawn enemy)
    {
        victim = enemy;
        if (enemy != null) capturedDeathCount = enemy.DeathCount;
        activationPending = true;
    }

    private void OnCollisionEnter(Collision collision)
    {
        TryActivate(collision.collider);
    }

    private void OnTriggerEnter(Collider other)
    {
        TryActivate(other);
    }

    private void TryActivate(Collider other)
    {
        if (!ready || !isActiveAndEnabled || !HasStateAuthority || IsActivated || activationPending) return;
        if (other == null || !other.enabled || EnemyDeathRespawn.IsVRPlayerCollider(other)) return;
        var shape = GetComponent<Collider>();
        if (shape != null && !shape.bounds.Intersects(other.bounds)) return;
        if (other.transform.IsChildOf(Object.transform)) return;
        var enemy = EnemyDeathRespawn.FromCollider(other);
        if (enemy != null || (targetLayers.value & (1 << other.gameObject.layer)) != 0)
            QueueActivation(enemy);
    }

    public override void FixedUpdateNetwork()
    {
        if (!ready || !isActiveAndEnabled || !HasStateAuthority) return;
        if (activationPending)
        {
            IsActivated = true;
            activationPending = false;
            killTimer = TickTimer.CreateFromSeconds(Runner, CloseDuration);
            RPC_PlayAudio();
        }

        if (victim != null && killTimer.Expired(Runner))
        {
            var captured = victim;
            victim = null;
            if (captured.DeathCount == capturedDeathCount) captured.DieAndRespawn();
        }

        if (IsActivated)
            CloseProgress = Mathf.MoveTowards(CloseProgress, 1f, Runner.DeltaTime / CloseDuration);

        ApplyPose();
    }

    public override void Render()
    {
        if (ready && isActiveAndEnabled) ApplyPose();
    }

    private void ApplyPose()
    {
        Quaternion closedRotation = Quaternion.Euler(0f, 90f, 0f);
        Trap_1.transform.localRotation = Quaternion.Slerp(initialRotation1, closedRotation, CloseProgress);
        Trap_2.transform.localRotation = Quaternion.Slerp(initialRotation2, closedRotation, CloseProgress);
    }

    private void OnDisable() => activationPending = false;

    public override void Despawned(NetworkRunner runner, bool hasState)
    {
        ready = false;
        activationPending = false;
    }

    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    public void RPC_PlayAudio()
    {
        if (audioSource == null) audioSource = GetComponent<AudioSource>();
        if (audioSource != null) audioSource.Play();
    }
}
