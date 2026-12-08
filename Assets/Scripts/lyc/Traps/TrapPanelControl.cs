using TMPro;
using UnityEngine;

[DisallowMultipleComponent]
public class TrapPanelControl : MonoBehaviour
{
    public TrapControlPanel panel;
    public int index;
    public TrapPanelKind kind;
    public string number;
    public NetworkVentSnare snare;
    public NetworkVentFire fire;
    public NetworkDoorSlide door;
    public NetworkRockFall rock;
    public TMP_Text status;
    public Renderer indicator;
    public Material idleMaterial, activeMaterial, busyMaterial, unwiredMaterial;
    private float pressedUntil;
    public bool IsLever => kind == TrapPanelKind.Door || kind == TrapPanelKind.VentSnare;
    public bool IsOn => panel != null && panel.ReadSwitch(index);
    public bool LeverUp => kind == TrapPanelKind.Door ? !IsOn : IsOn;
    public bool IsBusy => kind == TrapPanelKind.Rockfall ? rock != null && !rock.CanArmFromPanel :
        kind == TrapPanelKind.VentFire && fire != null &&
        (fire.IsCoolingDown || (fire.Object != null && fire.Object.IsValid ? (bool)fire.IsFiring : fire.GetComponent<VentFire>().IsFiring));
    public Fusion.NetworkBehaviour Target => kind == TrapPanelKind.Door ? door : kind == TrapPanelKind.Rockfall ? rock : kind == TrapPanelKind.VentSnare ? (Fusion.NetworkBehaviour)snare : fire;
    public bool IsWired => Target != null;
    public bool IsAvailable => IsWired && (panel == null || !panel.IsNetworked ||
        Target.Object != null && Target.Object.IsValid && Target.Runner == panel.Runner);

    [ContextMenu("Press / Toggle (Play Mode)")]
    public void Activate()
    {
        if (!Application.isPlaying || panel == null || !isActiveAndEnabled) return;
        if (IsLever) SetSwitch(!IsOn);
        else if (!IsBusy) { pressedUntil = Time.time + .18f; panel.Press(index); }
    }
    public void SetSwitch(bool value)
    {
        if (Application.isPlaying && isActiveAndEnabled && panel != null && IsLever) panel.SetSwitch(index, value);
    }
    public void SetLeverUp(bool up) => SetSwitch(kind == TrapPanelKind.Door ? !up : up);
    private void LateUpdate()
    {
        bool busy = IsBusy;
        bool on = IsLever && IsOn;
        bool noPower = !busy && !on && panel != null && !panel.CanAffordActivation(index);
        if (status != null)
        {
            if (!IsWired) status.text = "NOT WIRED";
            else if (!IsAvailable) status.text = "OFFLINE";
            else if (noPower) status.text = "NO POWER";
            else if (kind == TrapPanelKind.Door) status.text = on ? door.IsAtPanelTarget ? "CLOSED" : "CLOSING" : door.IsAtPanelTarget ? "OPEN" : "OPENING";
            else if (kind == TrapPanelKind.Rockfall) status.text = rock.Armed ? "ARMED " + Mathf.CeilToInt(rock.RemainingTriggerSeconds) + "s" :
                rock.Falling ? "FALLING" : rock.RemainingCooldownSeconds > 0 ? "COOLDOWN" : busy ? "IN USE" : "READY";
            else if (kind == TrapPanelKind.VentFire && fire.IsCoolingDown) status.text = "COOLDOWN " + Mathf.CeilToInt(fire.RemainingCooldownSeconds) + "s";
            else status.text = busy ? "FIRING" : IsLever ? on ? "ON" : "OFF" : "READY";
        }
        if (indicator != null)
            indicator.sharedMaterial = !IsWired || noPower ? unwiredMaterial : busy ? busyMaterial : on || Time.time < pressedUntil ? activeMaterial : idleMaterial;
    }
}
