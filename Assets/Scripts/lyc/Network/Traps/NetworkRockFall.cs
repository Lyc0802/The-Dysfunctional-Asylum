using Fusion;
using UnityEngine;

/// <summary>
/// Attach to Rock_Fall_Trigger with its trigger collider and kinematic Rigidbody.
/// Uses the parent trap's NetworkObject. Only the Host decides triggers and falling.
/// </summary>
[DisallowMultipleComponent]
public class NetworkRockFall : NetworkBehaviour
{
    public NetworkRockGrab ropeGrab;
    [Min(0f)] public float secondsPerLiftedMeter = 5f;
    [Min(0f), Tooltip("Control-panel lift multiplier; the trigger window remains the requested number of seconds.")]
    public float panelLiftHeightMultiplier = 2f;
    public LayerMask triggerLayers = ~0;
    [Min(0.01f)] public float fallSpeed = 12f;
    [Min(0f), Tooltip("未綁定總控面板時使用的冷卻秒數。")]
    public float cooldownSeconds = 10f;

    [Networked] public NetworkBool IsArmed { get; private set; }
    [Networked] public NetworkBool IsFalling { get; private set; }
    [Networked] private TickTimer TriggerTimer { get; set; }
    [Networked] private TickTimer CooldownTimer { get; set; }
    [Networked] private float RecoverySeconds { get; set; }

    private bool ready;
    private bool triggerPending;
    private bool localArmed, localFalling;
    private float localDeadline, localCooldown;
    private float localRecoverySeconds;
    private TrapControlPanel cooldownSettings;
    public float CooldownSeconds => Mathf.Max(0, cooldownSettings != null ? cooldownSettings.rockCooldownSeconds : cooldownSeconds);
    public void SetCooldownSettings(TrapControlPanel settings) => cooldownSettings = settings;
    public bool Armed => ready ? (bool)IsArmed : localArmed;
    public bool Falling => ready ? (bool)IsFalling : localFalling;
    public float RemainingTriggerSeconds => ready ? IsArmed ? TriggerTimer.RemainingTime(Runner) ?? 0f : 0f : localArmed ? Mathf.Max(0, localDeadline - Time.time) : 0;
    public float RemainingCooldownSeconds => ready ? CooldownTimer.RemainingTime(Runner) ?? 0f : Mathf.Max(0, localCooldown - Time.time);
    public bool CanPull => isActiveAndEnabled && !Falling && RemainingCooldownSeconds <= 0;
    public bool CanArmFromPanel => CanPull && !Armed && ropeGrab != null &&
        (!ready || ropeGrab.Ready) &&
        !ropeGrab.IsPulling && !ropeGrab.IsHandleOccupied;

    public bool ArmFromPanel(float seconds)
    {
        if (!CanArmFromPanel || float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds <= 0) return false;
        bool networked = Object != null && Object.IsValid;
        if (networked && (!ready || !HasStateAuthority)) return false;
        float height = secondsPerLiftedMeter > 0 ? seconds / secondsPerLiftedMeter : ropeGrab.maxLiftHeight;
        height *= Mathf.Max(0f, panelLiftHeightMultiplier);
        if (!ropeGrab.SetPanelHeight(height)) return false;
        triggerPending = false;
        if (networked) { RecoverySeconds = CooldownSeconds; IsArmed = true; TriggerTimer = TickTimer.CreateFromSeconds(Runner, seconds); }
        else { localRecoverySeconds = CooldownSeconds; localArmed = true; localDeadline = Time.time + seconds; }
        return true;
    }

    public override void Spawned()
    {
        if (ropeGrab == null || ropeGrab.Object != Object)
        {
            Debug.LogError("Assign NetworkRockGrab under the same NetworkObject.", this);
            enabled = false;
            return;
        }
        ready = true;
        localArmed = localFalling = false; localCooldown = 0;
    }

    // Host-only entry points called by NetworkRockGrab, not by local grab events.
    public void Set_timer()
    {
        if (!ready || !HasStateAuthority || !CanPull || IsArmed) return;
        float height = ropeGrab.LiftedHeight;
        RecoverySeconds = CooldownSeconds;
        IsArmed = height > 0f;
        TriggerTimer = IsArmed
            ? TickTimer.CreateFromSeconds(Runner, height * Mathf.Max(0f, secondsPerLiftedMeter))
            : TickTimer.None;
    }

    public void Interrupted()
    {
        if (!ready || !HasStateAuthority) return;
        IsArmed = false;
        TriggerTimer = TickTimer.None;
        triggerPending = false;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!Armed || ropeGrab == null || ready && !HasStateAuthority) return;
        if ((triggerLayers.value & (1 << other.gameObject.layer)) == 0) return;
        // Exclude the entire trap, including decorative ropes and pulleys.
        var owner = ropeGrab.GetComponentInParent<NetworkObject>();
        if (owner != null && other.transform.IsChildOf(owner.transform)) return;
        triggerPending = true;
    }

    private void Update()
    {
        if (ready || Object != null && Object.IsValid || ropeGrab == null) return;
        if (localArmed && (triggerPending || Time.time >= localDeadline))
        {
            localArmed = false; localFalling = true;
            if (ropeGrab.Rock.TryGetComponent<AudioSource>(out var source)) source.Play();
            var room = GetComponentInParent<RockTrapRoom>(); if (room != null) room.TriggerRoomDeaths(transform.position);
        }
        triggerPending = false;
        if (!localFalling) return;
        ropeGrab.MoveLocalRock(-Mathf.Max(.01f, fallSpeed) * Time.deltaTime);
        if (ropeGrab.CurrentLiftedHeight <= 0) { localFalling = false; localCooldown = Time.time + localRecoverySeconds; }
    }

    public override void FixedUpdateNetwork()
    {
        if (!ready || !HasStateAuthority || !ropeGrab.Ready) return;
        if (IsArmed && (triggerPending || TriggerTimer.Expired(Runner)))
        {
            IsArmed = false;
            IsFalling = true;
            RPC_PlayFall();
            TriggerTimer = TickTimer.None;
            var room=GetComponentInParent<RockTrapRoom>();
            if(room!=null) room.TriggerRoomDeaths(transform.position);
        }
        triggerPending = false;
        if (!IsFalling) return;

        ropeGrab.MoveRock(-Mathf.Max(0.01f, fallSpeed) * Runner.DeltaTime);
        if (ropeGrab.LiftedHeight <= 0f)
        {
            IsFalling = false;
            CooldownTimer = TickTimer.CreateFromSeconds(Runner, RecoverySeconds);
        }
    }

    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    private void RPC_PlayFall()
    {
        if (ropeGrab != null && ropeGrab.Rock != null &&
            ropeGrab.Rock.TryGetComponent<AudioSource>(out var source)) source.Play();
    }

    private void OnDisable()
    {
        triggerPending = false;
        localArmed = false;
        if (ready && Object != null && Object.IsValid && HasStateAuthority) Interrupted();
    }

    public override void Despawned(NetworkRunner runner, bool hasState)
    {
        ready = false;
        triggerPending = false;
        localArmed = localFalling = false; localCooldown = 0;
    }
}
