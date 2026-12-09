using Fusion;
using UnityEngine;

public enum TrapPanelKind { Door, Rockfall, VentSnare, VentFire }

/// <summary>Commands for the room 10 panel. Machine components own their actual state.</summary>
[DisallowMultipleComponent]
public class TrapControlPanel : NetworkBehaviour
{
    public TrapPanelControl[] controls;
    [Header("Timing (seconds)")]
    [Min(.01f)] public float rockTriggerSeconds = 10;
    [Min(0), Tooltip("落石落地後的冷卻秒數，從下一次拉起或面板啟動套用。")]
    public float rockCooldownSeconds = 10;
    [Min(0), Tooltip("每條通風管噴火結束後的冷卻秒數。修改後從下一次啟動套用；0 可取消冷卻。")]
    public float ventFireCooldownSeconds = 10;
    [Header("Power (% of maximum battery; each active machine is charged separately)")]
    [Min(0)] public float doorDrainPercentPerSecond = .15f;
    [Min(0)] public float ventSnareDrainPercentPerSecond = .15f;
    [Min(0)] public float rockActivationCostPercent = 2;
    [Min(0)] public float ventFireActivationCostPercent = 2;
    public bool IsNetworked => Object != null && Object.IsValid;
    // Only explicit panel starts acquire ownership. Reading a manually enabled trap never does.
    private uint poweredControls;

    private void Awake()
    {
        if (controls == null) return;
        foreach (var control in controls)
        {
            if (control == null) continue;
            if (control.fire != null) control.fire.GetComponent<VentFire>().SetCooldownSettings(this);
            if (control.rock != null) control.rock.SetCooldownSettings(this);
        }
    }

    public bool ReadSwitch(int index)
    {
        if (!TryGet(index, out var control)) return false;
        if (control.kind == TrapPanelKind.Door) return control.door != null && control.door.WantsClosed;
        if (control.kind == TrapPanelKind.VentSnare && control.snare != null)
            return control.snare.Object != null && control.snare.Object.IsValid
                ? (bool)control.snare.IsOpen : control.snare.GetComponent<VentSnare>().IsOpen;
        return false;
    }

    public void SetSwitch(int index, bool value)
    {
        if (!TryGet(index, out var control) || !control.IsLever) return;
        if (!IsNetworked) ApplySwitch(index, value);
        else if (HasStateAuthority) ApplySwitch(index, value);
        else RPC_SetSwitch(index, value);
    }

    public void Press(int index)
    {
        if (!TryGet(index, out var control) || control.IsLever) return;
        if (!IsNetworked || HasStateAuthority) ApplyPress(index);
        else RPC_Press(index);
    }

    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    private void RPC_SetSwitch(int index, NetworkBool value) => ApplySwitch(index, value);
    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    private void RPC_Press(int index) => ApplyPress(index);

    private void ApplySwitch(int index, bool value)
    {
        if (!TryGet(index, out var control) || !control.IsLever) return;
        if (!CanCommand(control.Target) || value && (!isActiveAndEnabled || !control.Target.isActiveAndEnabled)) return;
        uint bit = 1u << index;
        if (value)
        {
            bool alreadyOn = control.kind == TrapPanelKind.Door ? control.door.PanelHoldingClosed : ReadSwitch(index);
            if (alreadyOn) return;
            if (!CanAffordActivation(index)) return;
            poweredControls |= bit;
        }
        else poweredControls &= ~bit;
        if (control.kind == TrapPanelKind.VentSnare)
        {
            control.snare.SetOpen(value);
        }
        else if (control.kind == TrapPanelKind.Door) control.door.SetPanelClosed(value);
    }

    private void ApplyPress(int index)
    {
        if (!isActiveAndEnabled || !TryGet(index, out var control) || control.IsLever) return;
        if (!CanCommand(control.Target) || control.IsBusy || !CanAffordActivation(index)) return;
        var battery = Battery;
        if (battery != null && !battery.HasStateAuthority) return;
        float cost = battery != null ? battery.MaxBattery * CostPercent(control) / 100f : 0;
        // Reserve before invoking effects/events; a rejected activation is refunded.
        if (battery != null) battery.AddBattery(-cost);
        bool started = false;
        if (control.kind == TrapPanelKind.VentFire && CanCommand(control.fire))
        {
            control.fire.GetComponent<VentFire>().SetCooldownSettings(this);
            started = control.fire.TryFire();
        }
        else if (control.kind == TrapPanelKind.Rockfall && CanCommand(control.rock))
        {
            control.rock.SetCooldownSettings(this);
            started = control.rock.ArmFromPanel(rockTriggerSeconds);
        }
        if (!started && battery != null) battery.AddBattery(cost);
    }

    private GameManager Battery
    {
        get
        {
            var battery = GameManager.Instance;
            return battery != null && battery.Object != null && battery.Object.IsValid &&
                (!IsNetworked || battery.Runner == Runner) ? battery : null;
        }
    }

    private float CostPercent(TrapPanelControl control) => Mathf.Max(0, control.kind == TrapPanelKind.Door ? doorDrainPercentPerSecond :
        control.kind == TrapPanelKind.VentSnare ? ventSnareDrainPercentPerSecond :
        control.kind == TrapPanelKind.Rockfall ? rockActivationCostPercent : ventFireActivationCostPercent);

    public bool CanAffordActivation(int index)
    {
        if (!TryGet(index, out var control)) return false;
        var battery = Battery;
        // Standalone editor testing retains its local controls without creating another battery pool.
        if (battery == null) return !IsNetworked;
        return control.IsLever ? battery.currentBattery > 0 : battery.currentBattery >= battery.MaxBattery * CostPercent(control) / 100f;
    }

    private void Update() { if (!IsNetworked) DrainPower(Time.deltaTime); }
    public override void FixedUpdateNetwork() { if (HasStateAuthority) DrainPower(Runner.DeltaTime); }

    private void DrainPower(float deltaTime)
    {
        var battery = Battery;
        if (battery == null) { if (IsNetworked) ReleasePoweredControls(); return; }
        if (!battery.HasStateAuthority) return;
        float rate = 0;
        for (int i = 0; controls != null && i < controls.Length && i < 32; i++)
        {
            if ((poweredControls & (1u << i)) == 0) continue;
            if (!TryGet(i, out var control)) { poweredControls &= ~(1u << i); continue; }
            bool active = control.Target != null && control.Target.isActiveAndEnabled &&
                (control.kind == TrapPanelKind.Door ? control.door.PanelHoldingClosed : ReadSwitch(i));
            if (!active) { ApplySwitch(i, false); poweredControls &= ~(1u << i); continue; }
            rate += CostPercent(control);
        }
        if (rate > 0) battery.AddBattery(-battery.MaxBattery * rate / 100f * deltaTime);
        if (battery.currentBattery <= 0) ReleasePoweredControls();
    }

    private void ReleasePoweredControls()
    {
        for (int i = 0; i < 32; i++) if ((poweredControls & (1u << i)) != 0) ApplySwitch(i, false);
        poweredControls = 0;
    }

    private void OnDisable()
    {
        if (Application.isPlaying && (!IsNetworked || HasStateAuthority)) ReleasePoweredControls();
    }

    private bool CanCommand(NetworkBehaviour target) => target != null &&
        (!IsNetworked || target.Object != null && target.Object.IsValid && target.Runner == Runner && target.HasStateAuthority);
    private bool TryGet(int index, out TrapPanelControl control)
    {
        control = controls != null && index >= 0 && index < controls.Length && index < 32 ? controls[index] : null;
        return control != null && control.panel == this;
    }
}
