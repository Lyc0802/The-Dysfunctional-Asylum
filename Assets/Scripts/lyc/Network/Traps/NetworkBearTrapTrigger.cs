using Fusion;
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
    private Quaternion initialRotation1;
    private Quaternion initialRotation2;
    [SerializeField] private AudioSource audioSource;


    private void Awake()
    {
        if (Trap_1 != null) initialRotation1 = Trap_1.transform.localRotation;
        if (Trap_2 != null) initialRotation2 = Trap_2.transform.localRotation;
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

        activationPending = false;
        ready = true;
        ApplyPose();
    }

    // Retains the original UnityEvent method name. Call on State Authority only,
    // matching NetworkRockFall's host-only activation entry points.
    public void Trap_activate()
    {
        if (!ready || !isActiveAndEnabled || !HasStateAuthority || IsActivated) return;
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
        if (!ready || !isActiveAndEnabled || !HasStateAuthority || IsActivated) return;
        if ((targetLayers.value & (1 << other.gameObject.layer)) == 0) return;
        if (other.transform.IsChildOf(Object.transform)) return;
        Trap_activate();
        RPC_PlayAudio();
        // Damage/death handling is intentionally unspecified, as in the original.
    }

    public override void FixedUpdateNetwork()
    {
        if (!ready || !isActiveAndEnabled || !HasStateAuthority) return;
        if (activationPending)
        {
            IsActivated = true;
            activationPending = false;
            RPC_PlaySnap();
        }

        if (IsActivated)
            CloseProgress = Mathf.MoveTowards(CloseProgress, 1f, Runner.DeltaTime / CloseDuration);

        ApplyPose();
    }

    public override void Render()
    {
        if (ready && isActiveAndEnabled) ApplyPose();
    }

    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    private void RPC_PlaySnap()
    {
        if (TryGetComponent<AudioSource>(out var source)) source.Play();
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
        audioSource.Play();
    }
}
