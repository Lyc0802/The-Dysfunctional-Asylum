using Fusion;
using UnityEngine;

[DisallowMultipleComponent, RequireComponent(typeof(VentFire))]
public class NetworkVentFire : NetworkBehaviour
{
    [Networked] public NetworkBool IsFiring { get; private set; }
    [Networked] private TickTimer burnUntil { get; set; }
    [Networked] private TickTimer cooldownUntil { get; set; }
    [Networked] private int activation { get; set; }
    [Networked] private int completed { get; set; }
    private VentFire fire;
    private int observed, applied;
    public float RemainingCooldownSeconds => Object != null && Object.IsValid
        ? IsFiring ? 0 : cooldownUntil.RemainingTime(Runner) ?? 0
        : (fire != null ? fire : GetComponent<VentFire>()).RemainingCooldownSeconds;
    public bool IsCoolingDown => RemainingCooldownSeconds > 0;
    private void Awake() => fire = GetComponent<VentFire>();
    public override void Spawned()
    {
        observed = activation; applied = completed;
        if (IsFiring) fire.BeginNetworkBurst(Elapsed());
        else fire.CancelBurst();
    }
    [ContextMenu("Fire Burst (Play Mode)")]
    public void Fire()
    {
        if (fire == null) fire = GetComponent<VentFire>();
        if (Object == null || !Object.IsValid) { fire.Fire(); return; }
        if (HasStateAuthority) StartBurst(); else RPC_Fire();
    }
    public void Open() => Fire();
    // Synchronous authority result for callers that charge only successful activations.
    public bool TryFire()
    {
        if (fire == null) fire = GetComponent<VentFire>();
        if (!isActiveAndEnabled) return false;
        if (Object == null || !Object.IsValid) return fire.TryFire();
        return HasStateAuthority && StartBurst();
    }
    public void SetOpen(bool value) { if (value) Fire(); }
    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    private void RPC_Fire() => StartBurst();
    private bool StartBurst()
    {
        if (!isActiveAndEnabled || IsFiring || !cooldownUntil.ExpiredOrNotRunning(Runner) || !fire.isActiveAndEnabled) return false;
        activation++; IsFiring = true;
        burnUntil = TickTimer.CreateFromSeconds(Runner, VentFire.BurnSeconds);
        cooldownUntil = TickTimer.CreateFromSeconds(Runner, VentFire.BurnSeconds + fire.CooldownSeconds);
        observed = activation; fire.BeginNetworkBurst(0);
        return true;
    }
    public override void FixedUpdateNetwork()
    {
        if (!HasStateAuthority || !IsFiring || !burnUntil.Expired(Runner)) return;
        IsFiring = false; completed = activation; applied = activation;
        fire.FinishBurst(true);
    }
    public override void Render()
    {
        if (observed != activation)
        {
            observed = activation;
            // A late join must not replay an old damage pulse.
            if (!IsFiring) { applied = completed; fire.CancelBurst(); return; }
            fire.BeginNetworkBurst(Elapsed());
        }
        if (!HasStateAuthority && observed > 0 && applied != observed && (completed >= observed || burnUntil.Expired(Runner)))
        {
            applied = observed;
            // Current AI is local on each peer; real player deaths belong to State Authority.
            fire.FinishBurst(false);
        }
    }
    private float Elapsed() => Mathf.Clamp(VentFire.BurnSeconds - (burnUntil.RemainingTime(Runner) ?? 0), 0, VentFire.BurnSeconds);
    public override void Despawned(NetworkRunner runner, bool hasState) => fire.CancelBurst();
}
